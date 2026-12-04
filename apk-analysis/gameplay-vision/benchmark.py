"""Evaluate labeled existing captures without adding the holdouts to the template library."""

import argparse
from collections import Counter
import json
from pathlib import Path
import re
import tempfile
import time

import cv2
import numpy as np

from analysis import analyze_session, write_jsonl, read_jsonl
from device import parse_log
from vision import Detector, Library, ROOT, REFERENCES, image


def ratio(numerator, denominator):
    return round(numerator / denominator, 4) if denominator else None


def scores(tp, actual, predicted):
    return dict(tp=tp, expected=actual, predicted=predicted, precision=ratio(tp, predicted),
                recall=ratio(tp, actual))


def benchmark(reference_dir, archive=None):
    labels = json.loads((ROOT / "benchmark_labels.json").read_text(encoding="utf-8"))
    colors = labels["color_key"]
    detector = Detector(Library(reference_dir, archive=archive))
    template_files = set(detector.library.spec["progress"].values())
    template_files.update(entry[0] for key in ("flowers", "pots", "ui")
                          for entry in detector.library.spec[key].values())
    totals = Counter()
    rows = []
    for name, progress, target_letters, strings in labels["frames"]:
        path = reference_dir / f"WIFI480-M24-{name}.png"
        if not path.is_file():
            continue
        if path.name in template_files:
            raise ValueError(f"Benchmark holdout overlaps its training sample: {path.name}")
        expected = [[colors[letter] for letter in row] for row in strings]
        expected_targets = [colors[letter] for letter in target_letters]
        original = image(path)
        cases = {"native": original,
                 "stream_scaled": cv2.resize(original, (584, 1280), interpolation=cv2.INTER_AREA),
                 "scaled_dimmed": np.uint8(cv2.resize(original, (486, 1063), interpolation=cv2.INTER_AREA) * .83)}
        for mode, frame in cases.items():
            start = time.perf_counter()
            objects, board = detector.detect(frame)
            elapsed = (time.perf_counter() - start) * 1000
            ropes = board["ropes"]
            actual = [[flower["color"] for flower in rope["flowers"]] for rope in ropes]
            targets = [rope["target"] for rope in ropes]
            tp = sum(min(len(a), len(b)) for a, b in zip(actual, expected))
            colors_tp = sum(c == d for a, b in zip(actual, expected) for c, d in zip(a, b))
            pot_tp = sum(a == b for a, b in zip(targets, expected_targets))
            progress_ok = (board.get("progress") or {}).get("collected") == progress
            board_ok = actual == expected and targets == expected_targets and progress_ok
            vals = {"frames": 1, "boards": int(board_ok), "flower_tp": tp, "flower_color_tp": colors_tp,
                    "flower_expected": sum(map(len, expected)), "flower_predicted": sum(map(len, actual)),
                    "pot_tp": pot_tp, "pot_expected": len(expected_targets), "pot_predicted": len(targets),
                    "rope_count": int(len(actual) == len(expected)), "progress": int(progress_ok),
                    "orders_tp": sum(a == b for a, b in zip(actual, expected)),
                    "ui_expected": 4, "ui_tp": sum(obj["kind"] in {"undo", "hint", "add_rope", "restart"}
                                                 for obj in objects)}
            totals.update({(mode, key): value for key, value in vals.items()})
            rows.append(dict(sample=name, mode=mode, ms=round(elapsed, 2), exact_board=board_ok,
                             expected=expected, actual=actual, expected_targets=expected_targets,
                             actual_targets=targets, progress=board.get("progress")))
    result = {}
    for mode in sorted({mode for mode, _ in totals}):
        value = {key: amount for (group, key), amount in totals.items() if group == mode}
        result[mode] = dict(frames=value["frames"], board_state_accuracy=ratio(value["boards"], value["frames"]),
                            exact_rope_count_accuracy=ratio(value["rope_count"], value["frames"]),
                            progress_accuracy=ratio(value["progress"], value["frames"]),
                            exact_flower_order_per_rope=ratio(value["orders_tp"], value["pot_expected"]),
                            flowers=scores(value["flower_tp"], value["flower_expected"], value["flower_predicted"]),
                            flower_color=scores(value["flower_color_tp"], value["flower_expected"], value["flower_predicted"]),
                            pot_class_and_target=scores(value["pot_tp"], value["pot_expected"], value["pot_predicted"]),
                            control_recall=ratio(value["ui_tp"], value["ui_expected"]),
                            median_detection_ms=round(float(np.median([r["ms"] for r in rows if r["mode"] == mode])), 2))
    if not rows:
        raise RuntimeError("No labeled APK captures were found.")
    return {"vision": result, "frames": rows, "events": event_benchmark(detector, reference_dir, labels),
            "assets": detector.library.inventory,
            "unmeasured": ["Main 23", "hidden masks", "locks", "special mechanics", "physical touch alignment"]}


def event_benchmark(detector, reference_dir, labels):
    board_cases = [
        ("before-collect", "recollect-settled", {"collection", "incoming_column"}),
        ("dead-5", "dead-repeat", {"no_legal_moves"}),
        ("recollect-settled", "hint", set())
    ]
    relevant = {"collection", "incoming_column", "no_legal_moves"}
    observed = Counter()
    with tempfile.TemporaryDirectory() as directory:
        directory = Path(directory)
        for first, last, expected in board_cases:
            names = [reference_dir / f"WIFI480-M24-{name}.png" for name in (first, last)]
            if not all(path.is_file() for path in names):
                continue
            boards = [dict(detector.detect(image(path))[1], time=100. + index) for index, path in enumerate(names)]
            write_jsonl(directory / "board_states.jsonl", boards)
            analyze_session(directory)
            actual = {event["event"] for event in read_jsonl(directory / "mechanic_events.jsonl")} & relevant
            observed.update(dict(tp=len(actual & expected), expected=len(expected), predicted=len(actual), pairs=1))
        write_jsonl(directory / "board_states.jsonl", [])
        logfile = reference_dir / "WIFI480-M24-logcat-filtered.txt"
        logs, expected_moves = [], []
        if logfile.is_file():
            for stamp, source, index, destination, accepted in labels["touch_log_cases"]:
                for line in logfile.read_text(encoding="utf-8-sig").splitlines():
                    if f" {stamp}." not in line or "event_name=tiles_move" not in line:
                        continue
                    log = parse_log(re.sub(r"^\S+ \S+", str(200. + len(logs)), line))
                    if log:
                        logs.append(log)
                        expected_moves.append((source, index, destination, accepted))
                        break
        write_jsonl(directory / "raw_game_log.jsonl", logs)
        analyze_session(directory)
        moves = read_jsonl(directory / "move_trace.jsonl")
        correct = Counter()
        for move, (source, index, destination, accepted) in zip(moves, expected_moves):
            selected = move["selection"]
            correct.update(source=int(selected["source_rope"] == source),
                           cut=int(selected["flower_index"] == index),
                           destination=int(selected["destination_rope"] == destination),
                           outcome=int(move["accepted"] is accepted))
    return {"visual_event_pairs": observed["pairs"],
            "visual_events": scores(observed["tp"], observed["expected"], observed["predicted"]),
            "native_log_cases": len(expected_moves),
            "native_log_accuracy": {key: ratio(correct[key], len(expected_moves))
                                    for key in ("source", "cut", "destination", "outcome")}}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--references", type=Path, default=REFERENCES)
    parser.add_argument("--output", type=Path)
    parser.add_argument("--archive", type=Path)
    args = parser.parse_args()
    report = benchmark(args.references, args.archive)
    if args.output:
        args.output.parent.mkdir(parents=True, exist_ok=True)
        args.output.write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8")
    print(json.dumps({key: report[key] for key in ("vision", "events", "unmeasured")}, indent=2))


if __name__ == "__main__":
    main()
