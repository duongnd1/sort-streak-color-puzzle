"""Live observer and offline import for a gameplay session."""

import argparse
from fractions import Fraction
import json
from pathlib import Path
import queue
import shutil
import subprocess
import threading
import time

import av
import cv2
import numpy as np

from analysis import analyze_session, board_key, infer_transfer
from device import (Capture, Device, Foreground, PACKAGE, TouchParser, daemon, end_process,
                    get_touch_axes, parse_log)
from vision import Detector, Library, ROOT, REFERENCES

WINDOW = "APK Gameplay Analyzer | D overlay | Q stop"


def save(path, payload):
    tmp = path.with_suffix(".tmp")
    tmp.write_text(json.dumps(payload, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    tmp.replace(path)


def append(path, payload):
    with path.open("a", encoding="utf-8") as output:
        output.write(json.dumps(payload, ensure_ascii=False) + "\n")


class Recording:
    def __init__(self, directory, detector, config=None, write_video=True):
        from vision import Tracker
        self.directory, self.detector = directory, detector
        self.tracker = Tracker()
        self.config = config or {}
        self.write_video = write_video
        self.container = self.video = self.start_time = None
        self.frames = self.boards = self.moves = 0
        self.display_event = "Waiting for board"
        self.last_move = None
        self.last_native_move_at = 0
        self.touch_origin = self.touch_position = None
        self.layout = {}
        self.candidate = self.settled = None
        self.latest = None
        self.last_detection = 0
        self.ui = None

    def attach_context(self, board):
        if self.layout:
            board["runtime_context"] = dict(self.layout, source="apk_log")
        initial = self.config.get("initial_ropes")
        if not initial or self.config.get("layout_id") != self.layout.get("layout_id"):
            return
        if len(initial) != len(board["ropes"]):
            return
        for model, actual in zip(initial, board["ropes"]):
            actual_colors = [flower["color"] for flower in actual["flowers"]]
            if model.get("visible_flowers") != actual_colors or model.get("target") != actual["target"]:
                return
        for model, actual in zip(initial, board["ropes"]):
            if isinstance(model.get("capacity"), int):
                actual.update(capacity=model["capacity"], capacity_source="config")
            if model.get("lock_condition") and actual["locked"] is True:
                actual.update(lock_condition=model["lock_condition"], lock_condition_source="config")

    def update_context(self, log):
        data = log["data"]
        if data.get("level_unique_id"):
            self.layout = {"layout_id": data["level_unique_id"], "level": data.get("level_num"),
                           "pool": data.get("level_data_source")}
        if log["event"] == "tiles_move":
            self.last_native_move_at = log["time"]
            info = data.get("move_result_info", {})
            result = info.get("is_link")
            if result in (0, 1):
                self.moves += 1
                self.display_event = "Accepted move" if result else "Rejected move"
            source = data.get("move_tiles_info", {}).get("before_coordinate") or []
            dest = data.get("target_tiles_info", {}).get("after_coordinate") or []
            if len(source) == len(dest) == 2:
                self.last_move = (source[0] - 1, source[1] - 1, dest[0] - 1)
            if info.get("is_finished_order"):
                self.display_event = "Collection"
        elif log["event"] == "new_rope_appear":
            self.display_event = "Incoming column"
        elif log["event"] == "prop_use":
            self.display_event = "Aid: " + str(data.get("prop_name", "unknown"))

    def stabilize(self, now):
        if self.candidate is None:
            return
        first, board = self.candidate
        if now - first < .40:
            return
        self.candidate = None
        if self.settled is not None and board_key(self.settled) == board_key(board):
            return
        previous = self.settled
        self.settled = board
        self.boards += 1
        if board["status"] == "deadlock":
            self.display_event = "No legal moves"
        elif board["status"] == "result":
            self.display_event = "Result overlay"
        elif previous is not None:
            transfer = infer_transfer(previous, board)
            if transfer and abs(now - self.last_native_move_at) > 1.5:
                self.last_move = tuple(transfer[name] - 1 for name in
                                       ("source_rope", "flower_index", "destination_rope"))
                self.display_event = "Transfer candidate (visual)"
        append(self.directory / "board_states.jsonl", {**board, "confirmed_at": now})

    def consume(self, when, source, foreground):
        if not foreground or source.shape[0] <= source.shape[1]:
            self.latest = self.candidate = self.ui = None
            return
        if when - self.last_detection < .095:
            return
        self.last_detection = when
        objects, board = self.detector.detect(source)
        kinds = {obj["kind"] for obj in objects}
        controls = len(kinds & {"undo", "hint", "add_rope", "restart"})
        gameplay = board["status"] == "result" or (controls >= 2 and len(board["ropes"]) >= 2)
        frame = cv2.resize(source, (540, 1180), interpolation=cv2.INTER_AREA)
        if not gameplay:
            self.latest = self.candidate = self.ui = None
            if "capacity_toast" in kinds and controls >= 2 and self.settled is not None:
                vanished = self.tracker.update(objects, board)
                append(self.directory / "detected_objects.jsonl",
                       dict(time=when, objects=objects, disappeared_ids=vanished))
            return
        if board["status"] == "result":
            frame[100:1040, :] = (26, 26, 26)
        else:
            # Keep the playfield and level number. Mask account/header areas in the saved video.
            frame[:100, :190] = (26, 26, 26)
            frame[:100, 350:] = (26, 26, 26)
        vanished = self.tracker.update(objects, board)
        board["time"] = when
        board["analysis_frame"] = self.frames
        self.attach_context(board)
        append(self.directory / "detected_objects.jsonl", dict(time=when, frame=self.frames,
               objects=objects, disappeared_ids=vanished))
        if self.candidate is None or board_key(self.candidate[1]) != board_key(board):
            self.candidate = (when, board)
        self.stabilize(when)
        if self.write_video:
            self.record_frame(when, frame)
        else:
            self.frames += 1
        self.ui = (frame, objects, board)
        self.latest = when

    def record_frame(self, when, frame):
        if not self.container:
            self.start_time = when
            self.container = av.open(str(self.directory / "gameplay.mp4"), mode="w",
                                     options={"movflags": "+faststart"})
            self.video = self.container.add_stream("libx264", rate=12)
            self.video.width, self.video.height = frame.shape[1], frame.shape[0]
            self.video.pix_fmt = "yuv420p"
            self.video.options = {"preset": "ultrafast", "crf": "23"}
            self.video.codec_context.time_base = Fraction(1, 1000)
            self.last_pts = -1
        packet = av.VideoFrame.from_ndarray(frame, format="bgr24")
        packet.pts = max(self.last_pts + 1, round((when - self.start_time) * 1000))
        self.last_pts = packet.pts
        packet.time_base = Fraction(1, 1000)
        for part in self.video.encode(packet):
            self.container.mux(part)
        self.frames += 1

    def close(self):
        if self.container:
            for part in self.video.encode():
                self.container.mux(part)
            self.container.close()

    def draw(self, overlay):
        if not self.ui:
            screen = np.full((1180, 540, 3), 24, dtype=np.uint8)
            cv2.putText(screen, "Waiting for recognized APK screen", (20, 65),
                        cv2.FONT_HERSHEY_SIMPLEX, .65, (205, 220, 228), 1)
            return screen
        screen, objects, board = self.ui
        frame = screen.copy()
        if not overlay:
            return frame
        h, w = frame.shape[:2]
        for obj in objects:
            x0, y0, x1, y1 = [round(v * (w if i % 2 == 0 else h)) for i, v in enumerate(obj["box"])]
            label = obj.get("color") or obj["kind"]
            if obj["kind"] == "flower":
                label = f"{obj['rope'] + 1}.{obj['index'] + 1} {label}"
                if obj.get("hidden"):
                    label += " hidden"
            elif obj["kind"] == "rope" and "rope" in obj:
                rope = board["ropes"][obj["rope"]]
                label = f"R{rope['id']}" + (f" {rope['lock_condition']}" if rope["lock_condition"] else "")
            color = (65, 195, 245)
            cv2.rectangle(frame, (x0, y0), (x1, y1), color, 1)
            cv2.putText(frame, f"{label} {obj['confidence']:.2f}", (x0, max(10, y0 - 2)),
                        cv2.FONT_HERSHEY_SIMPLEX, .31, color, 1, cv2.LINE_AA)
        if self.last_move:
            src, cut, dst = self.last_move
            if 0 <= src < len(board["ropes"]) and 0 <= dst < len(board["ropes"]):
                x = round(board["ropes"][src]["x"] * w)
                dx = round(board["ropes"][dst]["x"] * w)
                cv2.arrowedLine(frame, (x, min(h - 1, 461 + cut * 77)), (dx, 405), (255, 105, 40), 3)
        if self.touch_origin and self.touch_position:
            start = (round(self.touch_origin[0] * w), round(self.touch_origin[1] * h))
            end = (round(self.touch_position[0] * w), round(self.touch_position[1] * h))
            cv2.circle(frame, start, 10, (250, 155, 65), 2)
            cv2.arrowedLine(frame, start, end, (250, 155, 65), 2)
        cv2.rectangle(frame, (0, 0), (w, 61), (26, 26, 26), -1)
        cv2.putText(frame, f"{self.moves} logged moves | {self.display_event}", (12, 25),
                    cv2.FONT_HERSHEY_SIMPLEX, .56, (235, 235, 235), 1)
        cv2.putText(frame, "D  overlay     Q  stop", (12, 47), cv2.FONT_HERSHEY_SIMPLEX,
                    .43, (190, 215, 220), 1)
        return frame


def collect_lines(proc, callback, stopped):
    while not stopped.is_set():
        raw = proc.stdout.readline()
        if not raw:
            break
        callback(raw.decode("utf-8", "replace"))


def record(args):
    output = args.output
    output.mkdir(parents=True, exist_ok=True)
    ready = output / "ready.json"
    stop_file = output / "stop.request"
    for name in ("touch_events", "raw_game_log", "detected_objects", "board_states"):
        (output / (name + ".jsonl")).touch(exist_ok=False)
    metadata = {"status": "starting", "capture": "scrcpy_video_only", "started": time.time(),
                "raw_log_policy": "allowlisted game telemetry, account fields removed"}
    save(output / "session.json", metadata)
    stopped = threading.Event()
    processes = []
    capture_thread = None
    recorder = None
    capture = None
    foreground_thread = None
    window = False
    try:
        settings = json.loads(args.config.read_text(encoding="utf-8")) if args.config else None
        library = Library(args.references, args.sprites, args.archive)
        save(output / "asset_inventory.json", library.inventory)
        recorder = Recording(output, Detector(library), settings)
        device = Device(args.serial, args.adb)
        metadata.update(device.build())
        guard = Foreground(device, stopped)
        foreground_thread = daemon(guard.run)
        frames, telemetry = queue.Queue(maxsize=2), queue.SimpleQueue()
        live_touches = queue.SimpleQueue()

        def on_frame(when, source):
            if frames.full():
                try:
                    frames.get_nowait()
                except queue.Empty:
                    pass
            frames.put_nowait((when, source))

        capture = Capture(device, args.scrcpy_server, args.scrcpy_version, on_frame, stopped, args.max_size)
        capture_thread = daemon(capture.run)
        touch = get_touch_axes(device.run("shell", "getevent", "-lp"))
        metadata["touch"] = "unavailable"
        if touch:
            before = time.time()
            boot = float(device.run("shell", "cat", "/proc/uptime").split()[0])
            parser = TouchParser(touch[1], (before + time.time()) / 2 - boot)
            proc = device.start("shell", "getevent", "-lt", touch[0])
            processes.append(proc)

            def touch_line(line):
                for entry in parser.parse(line, time.time()):
                    if guard.ok and recorder.latest and entry["time"] >= metadata["started"]:
                        append(output / "touch_events.jsonl", entry)
                        live_touches.put(entry)

            daemon(lambda: collect_lines(proc, touch_line, stopped))
            metadata["touch"] = "configured, physical events pending"
        pid = device.run("shell", "pidof", PACKAGE).strip().split()
        if pid:
            logproc = device.start("logcat", "-T", "1", "-v", "epoch", f"--pid={pid[0]}")
            processes.append(logproc)

            def log_line(line):
                entry = parse_log(line)
                if entry and entry["time"] >= metadata["started"]:
                    append(output / "raw_game_log.jsonl", entry)
                    telemetry.put(entry)

            daemon(lambda: collect_lines(logproc, log_line, stopped))

        if not args.no_preview:
            cv2.namedWindow(WINDOW, cv2.WINDOW_NORMAL)
            cv2.resizeWindow(WINDOW, 420, 915)
            window = True
        deadline = (time.monotonic() + args.seconds) if args.seconds else float("inf")
        received = False
        overlay = True
        while not stopped.is_set() and not stop_file.exists() and time.monotonic() < deadline:
            while not telemetry.empty():
                recorder.update_context(telemetry.get())
            while not live_touches.empty():
                touch_event = live_touches.get()
                if touch_event["phase"] == "down":
                    recorder.touch_origin = touch_event["position"]
                recorder.touch_position = touch_event["position"]
            try:
                when, frame = frames.get(timeout=.055)
                if not received:
                    received = True
                    metadata.update(status="recording", transport_frame_dimensions=list(reversed(frame.shape[:2])))
                    save(ready, {"status": "ready"})
                recorder.consume(when, frame, guard.ok)
            except queue.Empty:
                if guard.ok:
                    recorder.stabilize(time.time())
            if window:
                cv2.imshow(WINDOW, recorder.draw(overlay))
                key = cv2.waitKey(1) & 255
                if key in (ord("d"), ord("D")):
                    overlay = not overlay
                if key in (ord("q"), ord("Q"), 27) or cv2.getWindowProperty(WINDOW, cv2.WND_PROP_VISIBLE) < 1:
                    break
        if not received:
            raise RuntimeError(capture.problem or "No live video frame arrived before stop.")
        if capture.problem:
            metadata["capture_issue"] = capture.problem
        if not recorder.frames:
            metadata["capture_issue"] = metadata.get("capture_issue", "No recognized gameplay frames saved.")
        metadata["status"] = "complete" if recorder.frames and not capture.problem else "partial"
    except (RuntimeError, OSError, ValueError, subprocess.TimeoutExpired, cv2.error) as exc:
        metadata.update(status="error", error=str(exc))
    finally:
        stopped.set()
        for proc in processes:
            end_process(proc)
        if capture_thread:
            capture_thread.join(timeout=8)
        if foreground_thread:
            foreground_thread.join(timeout=1)
        if recorder:
            recorder.close()
            metadata.update(video_frames=recorder.frames, settled_states=recorder.boards,
                            logged_moves=recorder.moves, video_clock_start=recorder.start_time)
        if (output / "touch_events.jsonl").stat().st_size:
            metadata["touch"] = "physical events captured"
        elif processes and metadata["touch"].startswith("configured") and processes[0].poll() not in (None, 0):
            metadata["touch"] = "missing or denied, visual/log fallback"
        metadata.update(ended=time.time(), **analyze_session(output))
        save(output / "session.json", metadata)
        if window:
            cv2.destroyAllWindows()
    print(json.dumps(metadata, ensure_ascii=False))
    return 0 if metadata["status"] == "complete" else 1


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    commands = parser.add_subparsers(dest="command", required=True)
    live = commands.add_parser("live")
    live.add_argument("--output", type=Path, required=True)
    live.add_argument("--references", type=Path, default=REFERENCES)
    live.add_argument("--sprites", type=Path)
    live.add_argument("--archive", type=Path)
    live.add_argument("--config", type=Path)
    live.add_argument("--serial")
    live.add_argument("--adb")
    live.add_argument("--scrcpy-server", type=Path, default=ROOT / ".tools/scrcpy-server-v4.0")
    live.add_argument("--scrcpy-version", default="4.0")
    live.add_argument("--max-size", type=int, default=1280)
    live.add_argument("--seconds", type=float)
    live.add_argument("--no-preview", action="store_true")
    offline = commands.add_parser("analyze")
    offline.add_argument("output", type=Path)
    video = commands.add_parser("video")
    video.add_argument("source", type=Path)
    video.add_argument("output", type=Path)
    video.add_argument("--references", type=Path, default=REFERENCES)
    video.add_argument("--sprites", type=Path)
    video.add_argument("--archive", type=Path)
    review = commands.add_parser("review")
    review.add_argument("session", type=Path)
    review.add_argument("output", type=Path)
    args = parser.parse_args()
    if args.command == "live":
        return record(args)
    if args.command == "video":
        return import_video(args)
    if args.command == "review":
        return review_recorded_session(args.session, args.output)
    if not args.output.is_dir():
        parser.error("Session directory does not exist.")
    metadata_path = args.output / "session.json"
    metadata = json.loads(metadata_path.read_text(encoding="utf-8")) if metadata_path.is_file() else {}
    if metadata.get("status") in {"starting", "recording"}:
        parser.error("Stop the live session before rebuilding its analysis.")
    summary = analyze_session(args.output)
    if metadata:
        save(metadata_path, {**metadata, **summary})
    print(json.dumps(summary, ensure_ascii=False))
    return 0


def import_video(args):
    args.output.mkdir(parents=True, exist_ok=False)
    library = Library(args.references, args.sprites, args.archive)
    save(args.output / "asset_inventory.json", library.inventory)
    recorder = Recording(args.output, Detector(library))
    for name in ("touch_events", "raw_game_log", "detected_objects", "board_states"):
        (args.output / (name + ".jsonl")).touch()
    origin = time.time()
    when = origin
    try:
        with av.open(str(args.source)) as container:
            for index, source in enumerate(container.decode(video=0)):
                when = origin + (source.time if source.time is not None else index / 30)
                recorder.consume(when, source.to_ndarray(format="bgr24"), True)
        recorder.stabilize(when + .41)
    finally:
        recorder.close()
    summary = dict(status="complete" if recorder.frames else "partial", capture="video_import",
                   video_frames=recorder.frames, settled_states=recorder.boards, touch="unavailable",
                   raw_log_policy="No device log for imported video", **analyze_session(args.output))
    save(args.output / "session.json", summary)
    print(json.dumps(summary, ensure_ascii=False))
    return 0 if recorder.frames else 1


def review_recorded_session(session, output):
    metadata = json.loads((session / "session.json").read_text(encoding="utf-8"))
    origin = metadata.get("video_clock_start")
    if metadata.get("status") != "complete" or origin is None:
        raise ValueError("Review requires a stopped recording with a video clock.")
    output.mkdir(parents=True, exist_ok=False)
    for name in ("touch_events.jsonl", "raw_game_log.jsonl"):
        shutil.copyfile(session / name, output / name)
    for name in ("detected_objects.jsonl", "board_states.jsonl"):
        (output / name).touch()
    recorder = Recording(output, Detector(Library()), write_video=False)
    from analysis import read_jsonl
    logs = iter(read_jsonl(output / "raw_game_log.jsonl"))
    entry = next(logs, None)
    when = origin
    decoded = 0
    with av.open(str(session / "gameplay.mp4")) as container:
        for frame in container.decode(video=0):
            if frame.time is None:
                continue
            when = origin + frame.time
            while entry is not None and entry["time"] <= when:
                recorder.update_context(entry)
                entry = next(logs, None)
            recorder.consume(when, frame.to_ndarray(format="bgr24"), True)
            decoded += 1
    recorder.stabilize(when + .41)
    summary = dict(source_video="gameplay.mp4", decoded_frames=decoded,
                   visual_frames=recorder.frames, settled_states=recorder.boards,
                   **analyze_session(output))
    save(output / "review.json", summary)
    print(json.dumps(summary))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
