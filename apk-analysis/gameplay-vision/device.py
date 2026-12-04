"""Read-only ADB sources. The capture transport has no input or audio socket."""

import json
import os
import re
import shutil
import socket
import subprocess
import threading
import time
import uuid
from pathlib import Path

import av

PACKAGE = "com.oakever.sortparade"
NO_WINDOW = getattr(subprocess, "CREATE_NO_WINDOW", 0)
EVENTS = {"tiles_move", "new_rope_appear", "prop_use", "btn_click", "level_start",
          "level_end", "level_finish", "game_finish", "game_over", "level_restart"}
NUMERIC = {"level_num", "level_index", "chapter_index", "prop_left", "prop_num", "is_empty_rope",
           "before_empty_rope_num", "before_possible_moves", "before_total_rope_num", "finished_orders_num",
           "left_orders_num", "after_empty_rope_num", "after_possible_moves", "is_finished_order", "is_link",
           "question_tile_num", "tile_total_num", "tile_type_num"}
LABELS = {"level_type", "difficulty_level", "prop_name", "appear_method", "btn_name", "source", "result",
          "game_result", "level_data_source", "level_unique_id"}
NESTED = {"level_current_info", "move_result_info", "move_tiles_info", "target_tiles_info"}
LOG_PATTERN = re.compile(r"^\s*(\d+\.\d+).*?event_name=([a-z_]+),\s*params=")
TOUCH_PATTERN = re.compile(r"\[\s*(\d+\.\d+)\]\s+.*?\b(EV_ABS|EV_SYN)\s+(\S+)\s+(\S+)")


class Device:
    def __init__(self, serial=None, adb=None):
        local = Path(os.getenv("LOCALAPPDATA", "")) / "Android/Sdk/platform-tools/adb.exe"
        self.adb = str(adb or shutil.which("adb") or local)
        if not serial:
            output = self.run("devices", "-l", device=False)
            serials = [fields[0] for line in output.splitlines() if len(fields := line.split()) >= 2
                       and fields[1] == "device"]
            primary = [item for item in serials if not item.endswith("._adb-tls-connect._tcp")]
            if len(serials) == 1:
                serial = serials[0]
            elif len(primary) == 1 and len(serials) == 2:
                if self.identity(primary[0]) == self.identity(next(item for item in serials if item != primary[0])):
                    serial = primary[0]
            if not serial:
                raise RuntimeError("No single authorized ADB device. Supply -Serial when several are connected.")
        self.serial = serial

    def identity(self, serial):
        return self.run("-s", serial, "shell", "getprop", "ro.serialno", device=False).strip() or serial

    def command(self, *args, device=True):
        return [self.adb] + (["-s", self.serial] if device else []) + list(args)

    def run(self, *args, device=True, timeout=8):
        result = subprocess.run(self.command(*args, device=device), capture_output=True, text=True,
                                encoding="utf-8", errors="replace", timeout=timeout, creationflags=NO_WINDOW)
        if result.returncode:
            raise RuntimeError(f"ADB command failed ({args[0]}): {result.stderr.strip()}")
        return result.stdout

    def start(self, *args, **kwargs):
        return subprocess.Popen(self.command(*args), stdin=subprocess.DEVNULL, stdout=subprocess.PIPE,
                                stderr=subprocess.DEVNULL, creationflags=NO_WINDOW, **kwargs)

    def foreground(self):
        state = self.run("shell", "dumpsys", "activity", "activities", timeout=4)
        return any(PACKAGE + "/com.godot.game.GodotApp" in line
                   for line in state.splitlines() if "topResumedActivity" in line or "mResumedActivity" in line)

    def build(self):
        data = self.run("shell", "dumpsys", "package", PACKAGE)
        build = re.search(r"versionCode=(\d+)", data)
        version = re.search(r"versionName=([\d.]+)", data)
        if not build or int(build[1]) != 480:
            raise RuntimeError("Sort Parade build 480 is required for the current vision profile.")
        return {"package": PACKAGE, "build": int(build[1]), "version": version[1] if version else None}


def get_touch_axes(data):
    for block in re.split(r"(?=add device)", data):
        if "INPUT_PROP_DIRECT" not in block or "ABS_MT_TRACKING_ID" not in block:
            continue
        match = re.search(r"/dev/input/event\d+", block)
        bounds = [re.search(key + r".*?min (-?\d+), max (-?\d+)", block)
                  for key in ("ABS_MT_POSITION_X", "ABS_MT_POSITION_Y")]
        if match and all(bounds):
            return match[0], [(int(bound[1]), int(bound[2])) for bound in bounds]
    return None


class TouchParser:
    def __init__(self, axes, offset):
        self.axes, self.offset = axes, offset
        self.alignment = "input_monotonic_aligned"
        self.slot = 0
        self.contacts = {}

    def parse(self, line, received=None):
        match = TOUCH_PATTERN.search(line)
        if not match:
            return []
        timestamp, group, code, value = match.groups()
        if group == "EV_SYN":
            if code == "SYN_DROPPED":
                self.contacts.clear()
                return []
            if code != "SYN_REPORT":
                return []
            native_time = float(timestamp)
            if received is not None and abs(native_time + self.offset - received) > 1.5:
                self.offset = received - native_time
                self.alignment = "input_host_receipt_estimate"
            records = []
            for slot, point in tuple(self.contacts.items()):
                if "phase" not in point or any(axis not in point for axis in ("x", "y")):
                    continue
                phase = point.pop("phase")
                position = [min(1., max(0., (point[axis] - low) / max(1, high - low)))
                            for axis, (low, high) in zip(("x", "y"), self.axes)]
                records.append(dict(time=native_time + self.offset, device_time=native_time,
                                    phase=phase, slot=slot, position=position, clock=self.alignment))
                if phase == "up":
                    self.contacts.pop(slot)
            return records
        if code == "ABS_MT_SLOT":
            self.slot = int(value, 16)
        elif code == "ABS_MT_TRACKING_ID":
            if value.lower() in {"ffffffff", "-1"}:
                if self.slot in self.contacts:
                    self.contacts[self.slot]["phase"] = "up"
            else:
                self.contacts[self.slot] = {"phase": "down"}
        elif code in {"ABS_MT_POSITION_X", "ABS_MT_POSITION_Y"} and self.slot in self.contacts:
            point = self.contacts[self.slot]
            point["x" if code.endswith("_X") else "y"] = int(value, 16)
            point.setdefault("phase", "move")
        return []


def sanitize_log(data):
    safe = {}
    for key, value in data.items():
        if key in NUMERIC and isinstance(value, (int, bool)):
            safe[key] = value
        elif key in LABELS and isinstance(value, str) and re.fullmatch(r"[A-Za-z0-9_.-]{1,96}", value):
            safe[key] = value
        elif key in {"before_coordinate", "after_coordinate"} and isinstance(value, list) and len(value) == 2:
            if all(isinstance(item, int) and 0 <= item <= 100 for item in value):
                safe[key] = value
        elif key in NESTED and isinstance(value, (str, dict)):
            try:
                payload = json.loads(value) if isinstance(value, str) else value
                if isinstance(payload, dict):
                    safe[key] = sanitize_log(payload)
            except json.JSONDecodeError:
                pass
    return safe


def parse_log(line):
    match = LOG_PATTERN.search(line)
    if not match or match[2] not in EVENTS:
        return None
    try:
        payload, _ = json.JSONDecoder().raw_decode(line[match.end():])
    except json.JSONDecodeError:
        return None
    if not isinstance(payload, dict):
        return None
    return dict(time=float(match[1]), event=match[2], data=sanitize_log(payload), source="apk_log")


def end_process(proc):
    if proc and proc.poll() is None:
        proc.terminate()
        try:
            proc.wait(timeout=2)
        except subprocess.TimeoutExpired:
            proc.kill()
            proc.wait(timeout=2)
    if proc and proc.stdout:
        proc.stdout.close()


class Capture:
    """Use an official scrcpy server in raw-stream, video-only mode."""
    def __init__(self, device, server, version, on_frame, stopped, max_size):
        self.device, self.server, self.version = device, Path(server), version
        self.on_frame, self.stopped, self.max_size = on_frame, stopped, max_size
        self.port = self.worker = self.stream = None
        self.problem = None
        self.session_id = f"{(uuid.uuid4().int & 0x7fffffff):08x}"
        self.remote = f"/data/local/tmp/gameplay-vision-{self.session_id}.jar"

    def run(self):
        try:
            if not self.server.is_file():
                raise RuntimeError(f"scrcpy server missing at {self.server}")
            self.device.run("push", "-Z", str(self.server), self.remote, timeout=20)
            self.port = int(self.device.run("forward", "tcp:0", f"localabstract:scrcpy_{self.session_id}").strip())
            self.worker = self.device.start("shell", f"CLASSPATH={self.remote}", "app_process", "/",
                                            "com.genymobile.scrcpy.Server", self.version, "tunnel_forward=true",
                                            "audio=false", "control=false", "raw_stream=true", "cleanup=true",
                                            f"scid={self.session_id}", f"max_size={self.max_size}",
                                            "max_fps=24", "video_bit_rate=4000000")
            decoder = av.CodecContext.create("h264", "r")
            deadline = time.monotonic() + 12
            while not self.stopped.is_set() and time.monotonic() < deadline:
                try:
                    with socket.create_connection(("127.0.0.1", self.port), timeout=.8) as stream:
                        self.stream = stream
                        stream.settimeout(.4)
                        connected = False
                        while not self.stopped.is_set():
                            try:
                                data = stream.recv(65536)
                            except TimeoutError:
                                if not connected and time.monotonic() >= deadline:
                                    break
                                continue
                            if not data:
                                if connected:
                                    raise RuntimeError("scrcpy video stream disconnected.")
                                break
                            connected = True
                            for packet in decoder.parse(data):
                                for frame in decoder.decode(packet):
                                    self.on_frame(time.time(), frame.to_ndarray(format="bgr24"))
                        if connected:
                            return
                except ConnectionRefusedError:
                    pass
                if self.worker.poll() is not None:
                    break
                time.sleep(.2)
            if not self.stopped.is_set():
                raise RuntimeError("No H.264 frames received from scrcpy. Check the connection and unlock the device.")
        except (OSError, ValueError, RuntimeError, subprocess.TimeoutExpired) as exc:
            self.problem = str(exc)
            self.stopped.set()
        finally:
            self.close()

    def close(self):
        end_process(self.worker)
        if self.port is not None:
            try:
                self.device.run("forward", "--remove", f"tcp:{self.port}")
            except (RuntimeError, subprocess.TimeoutExpired):
                pass
        try:
            self.device.run("shell", "rm", "-f", self.remote, timeout=4)
        except (RuntimeError, subprocess.TimeoutExpired):
            pass


class Foreground:
    def __init__(self, device, stopped):
        self.device, self.stopped = device, stopped
        self.ok = False

    def run(self):
        while not self.stopped.is_set():
            try:
                self.ok = self.device.foreground()
            except (RuntimeError, subprocess.TimeoutExpired):
                self.ok = False
            self.stopped.wait(.65)


def daemon(target):
    thread = threading.Thread(target=target, daemon=True)
    thread.start()
    return thread
