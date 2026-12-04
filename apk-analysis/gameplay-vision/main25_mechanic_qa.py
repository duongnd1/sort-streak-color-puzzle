"""Targeted fixture for the mislabeled elements in the recorded Main 25 session."""

import json
from pathlib import Path
import sys

import av

from benchmark import scores
from vision import Detector, Library


# Frame times are relative to gameplay.mp4. Coordinates use the APK's displayed one-based indices.
CASES = {
    6.0: ({(1, 1), (3, 2)}, {5: ("collect_color", "orange"), 6: ("collect_count", 2)}),
    46.8: ({(1, 1), (4, 1), (4, 3), (6, 2)}, {5: ("collect_count", 1)}),
    74.7: ({(1, 1), (4, 1)}, {5: ("collect_count", 1)}),
    79.8: ({(1, 1), (4, 1)}, {5: ("collect_count", 1)}),
    94.9: ({(1, 1), (4, 5), (7, 2)}, {}),
    104.65: ({(1, 1), (6, 2), (7, 1), (7, 4)}, {}),
    113.6: ({(6, 2), (7, 1), (7, 4)}, {}),
    114.65: ({(6, 2), (7, 1)}, {}),
    136.4: (set(), {}),
}


def measure(video):
    detector = Detector(Library())
    pending = iter(CASES)
    point = next(pending, None)
    rows = []
    tallies = {name: [0, 0, 0] for name in ("hidden_flower", "wood_lock", "lock_badge")}
    with av.open(str(video)) as container:
        for frame in container.decode(video=0):
            if point is None:
                break
            if frame.time is None or frame.time < point:
                continue
            expected_flower, expected_lock = CASES[point]
            objects, board = detector.detect(frame.to_ndarray(format="bgr24"))
            flowers = {(item["rope"] + 1, item["index"] + 1) for item in objects
                       if item["kind"] == "hidden_flower"}
            locks = {}
            for index, rope in enumerate(board["ropes"], 1):
                if rope["locked"] is not True:
                    continue
                badge = rope.get("lock_condition") or {}
                locks[index] = (badge.get("type"), badge.get("color", badge.get("remaining")))
            for name, expected, predicted in (
                ("hidden_flower", expected_flower, flowers),
                ("wood_lock", set(expected_lock), set(locks)),
                ("lock_badge", set(expected_lock.items()), set(locks.items())),
            ):
                totals = tallies[name]
                totals[0] += len(expected & predicted)
                totals[1] += len(expected)
                totals[2] += len(predicted)
            rows.append({"seconds": point, "hidden": sorted(flowers), "locks": locks})
            point = next(pending, None)
    if len(rows) != len(CASES):
        raise RuntimeError("The source lacks frames from the labeled Main 25 session.")
    return {"frames": len(rows), "metrics": {name: scores(*counts) for name, counts in tallies.items()},
            "results": rows}


if __name__ == "__main__":
    session = Path(sys.argv[1])
    report = measure(session / "gameplay.mp4")
    (session / "main25-elements-qa.json").write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8")
    print(json.dumps(report))
