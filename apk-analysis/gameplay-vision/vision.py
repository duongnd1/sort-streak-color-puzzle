"""Read-only screen recognition for the APK. Boxes are normalized to the frame."""

import json
from pathlib import Path

import cv2
import numpy as np
from scipy.optimize import linear_sum_assignment
from assets import archive_templates, color_similarity, default_archive, sprite_variant

ROOT = Path(__file__).resolve().parent
REFERENCES = ROOT.parent / "runtime-480-main23-24"
WIDTH, HEIGHT = 540, 1181


def image(path):
    data = cv2.imdecode(np.fromfile(path, dtype=np.uint8), cv2.IMREAD_COLOR)
    if data is None:
        raise ValueError(f"Unreadable image: {path}")
    return data


def rect(cx, cy, width, height):
    x, y = round(cx - width / 2), round(cy - height / 2)
    return x, y, x + width, y + height


def crop(frame, box):
    x0, y0, x1, y1 = box
    return frame[max(0, y0):y1, max(0, x0):x1]


def gray(frame):
    return cv2.cvtColor(frame, cv2.COLOR_BGR2GRAY)


def normalized(frame):
    return cv2.resize(frame, (WIDTH, HEIGHT), interpolation=cv2.INTER_AREA)


def object_at(kind, color, box, score, **extra):
    normalized_box = [round(v / (WIDTH if i % 2 == 0 else HEIGHT), 5) for i, v in enumerate(box)]
    x0, y0, x1, y1 = normalized_box
    return dict(kind=kind, color=color, box=normalized_box,
                position=[round((x0 + x1) / 2, 5), round((y0 + y1) / 2, 5)],
                confidence=round(float(score), 3), source="vision", **extra)


def features(patch):
    patch = cv2.resize(patch, (24, 24), interpolation=cv2.INTER_AREA)
    hsv = cv2.cvtColor(patch, cv2.COLOR_BGR2HSV)
    sy, sx = np.ogrid[-11.5:12.5, -11.5:12.5]
    disk = (sx * sx + sy * sy) < 126
    saturation = hsv[:, :, 1][disk]
    mask = np.uint8(disk & (hsv[:, :, 1] > 62))
    hist = cv2.calcHist([hsv], [0], mask, [30], [0, 180]).ravel()
    hist = (hist + np.roll(hist, 1) * .28 + np.roll(hist, -1) * .28)
    hist /= max(1, hist.sum())
    lab = cv2.cvtColor(patch, cv2.COLOR_BGR2LAB).astype(np.float32)[disk]
    return hist, lab, float(np.mean(saturation > 62))


def compare(sample, reference):
    hist, lab, saturation = sample
    ref_hist, ref_lab, ref_saturation = reference
    hue = float(np.sqrt(hist * ref_hist).sum())
    chroma = float(np.mean(np.abs(lab[:, 1:] - ref_lab[:, 1:])))
    light = float(np.mean(np.abs(lab[:, 0] - ref_lab[:, 0])))
    if ref_saturation < .18:
        hue = 1.0 - saturation
    return .49 * hue + .35 * max(0, 1 - chroma / 48) + .16 * max(0, 1 - light / 66)


class Library:
    def __init__(self, reference_dir=REFERENCES, sprites=None, archive=None):
        self.directory = Path(reference_dir)
        self.spec = json.loads((ROOT / "catalog.json").read_text(encoding="utf-8"))
        frames = {}

        def frame(name):
            if name not in frames:
                path = self.directory / name
                frames[name] = normalized(image(path)) if path.is_file() else None
            return frames[name]

        def reference(entry):
            name, *box = entry
            data = frame(name)
            box = tuple(round(v / 2) for v in box)
            return (box, gray(crop(data, box))) if data is not None else (box, None)

        self.anchor = reference(self.spec["anchor"])[1]
        self.anchor_variants = []
        for name, x, _ in self.spec["pots"].values():
            data = frame(name)
            if data is not None:
                self.anchor_variants.append(gray(crop(data, rect(x / 2, 381, 25, 16))))
        self.ui = {name: reference(entry) for name, entry in self.spec["ui"].items()}
        self.samples = {"flower": {}, "pot": {}}
        for kind, key, size in [("flower", "flowers", (54, 54)), ("pot", "pots", (60, 36))]:
            for color, (name, x, y) in self.spec[key].items():
                data = frame(name)
                if data is not None:
                    self.samples[kind][color] = features(crop(data, rect(x / 2, y / 2, *size)))
        self.progress = {}
        self.digits = {}
        self.slash = None
        for value, name in self.spec["progress"].items():
            data = frame(name)
            if data is not None:
                patch = crop(data, (239, 269, 299, 289))
                ink = self.progress_ink(patch)
                self.progress[int(value)] = ink
                glyphs = self.glyphs(ink)
                if len(glyphs) == 4:
                    self.digits[str(value)] = glyphs[0]
                    if value == "0":
                        self.slash = glyphs[1]
        self.sprites = []
        textures, self.inventory = archive_templates(archive or default_archive())
        flower_keys = [key for key in textures if key.startswith("flower:")]
        self.original_flowers = {key.split(":")[1]: [sprite_variant(textures[key], side)
                                  for side in (62, 68, 74)] for key in flower_keys}
        self.original_markers = {name: [sprite_variant(textures[name], side) for side in (62, 68, 74)]
                                 for name in ("hidden_flower", "ice", "sunlight") if name in textures}
        self.wood_lock_hsv = None
        if "wood_lock_body" in textures:
            door = textures["wood_lock_body"]
            palette = cv2.cvtColor(door[:, :, :3].copy(), cv2.COLOR_BGR2HSV)
            self.wood_lock_hsv = np.median(palette[door[:, :, 3] > 220], axis=0)
            unresolved = [name for name in self.inventory.get("unresolved_templates", [])
                          if name not in {"lock", "lock_condition"}]
            self.inventory["unresolved_templates"] = unresolved + ["other_lock_visuals"]
        if sprites is not None:
            manifest = Path(sprites)
            for entry in json.loads(manifest.read_text(encoding="utf-8")):
                path = manifest.parent / entry["path"]
                data = image(path)
                width = entry.get("width", 54)
                height = entry.get("height", 54)
                data = cv2.resize(data, (width, height), interpolation=cv2.INTER_AREA)
                self.sprites.append((entry, gray(data)))
        if self.anchor is None or not self.samples["flower"]:
            raise ValueError(f"Missing reference images in {self.directory}. Use --references with the runtime captures.")

    @staticmethod
    def progress_ink(patch):
        hsv = cv2.cvtColor(patch, cv2.COLOR_BGR2HSV)
        return ((hsv[:, :, 1] > 140) & (hsv[:, :, 2] < 166)).astype(np.uint8)

    @staticmethod
    def glyphs(mask):
        _, _, stats, _ = cv2.connectedComponentsWithStats(mask)
        return [mask[y:y+h, x:x+w] for x, y, w, h, area in sorted(stats[1:], key=lambda item: item[0])
                if 4 <= w <= 13 and 10 <= h <= 16 and area >= 24]

    @staticmethod
    def glyph_score(unknown, reference):
        scaled = cv2.resize(unknown, (reference.shape[1], reference.shape[0]), interpolation=cv2.INTER_NEAREST)
        return float((scaled & reference).sum()) / max(1, (scaled | reference).sum())

    def best(self, kind, patch):
        sample = features(patch)
        if kind == "flower" and sample[2] < .27:
            return None, 0.0
        if not self.samples[kind]:
            return None, 0.0
        color, score = max(((name, compare(sample, model))
                            for name, model in self.samples[kind].items()), key=lambda item: item[1])
        if kind == "flower" and ("teal" in self.original_flowers) and score < .85:
            teal = max(color_similarity(patch, entry) for entry in self.original_flowers["teal"])
            if teal >= .90 and teal > score:
                return "teal", teal
        return color, score

    def read_progress(self, frame):
        sample = self.progress_ink(crop(frame, (239, 269, 299, 289)))
        if not self.progress or sample.sum() < 20:
            return None
        score, value = max((float((sample & model).sum()) / max(1, (sample | model).sum()), value)
                           for value, model in self.progress.items())
        if score >= .68:
            return {"collected": value, "goal": 10, "confidence": round(float(score), 3), "source": "vision"}
        glyphs = self.glyphs(sample)
        if self.slash is None or len(self.digits) < 10 or not 3 <= len(glyphs) <= 5:
            return None
        divider = max(range(1, len(glyphs) - 1), key=lambda index: self.glyph_score(glyphs[index], self.slash))
        scores = [self.glyph_score(glyphs[divider], self.slash)]
        text = []
        for index, glyph in enumerate(glyphs):
            if index == divider:
                text.append("/")
                continue
            confidence, number = max((self.glyph_score(glyph, reference), number)
                                     for number, reference in self.digits.items())
            scores.append(confidence)
            text.append(number)
        collected, goal = map(int, "".join(text).split("/"))
        if min(scores) >= .76 and goal in (8, 10) and collected <= goal:
            return {"collected": collected, "goal": goal, "confidence": round(min(scores), 3), "source": "vision"}
        return None


class Detector:
    def __init__(self, library):
        self.library = library

    def anchors(self, frame):
        template = self.library.anchor_variants[0]
        height, width = template.shape
        top = 357
        roi = frame[top:414]
        match = np.maximum.reduce([cv2.matchTemplate(roi, variant, cv2.TM_CCOEFF_NORMED)
                                  for variant in self.library.anchor_variants])
        hits = []
        while len(hits) < 12:
            _, score, _, (x, y) = cv2.minMaxLoc(match)
            if score < .75:
                break
            hits.append((round(x + width / 2), round(top + y + height / 2 + 5), score))
            match[:, max(0, x - 29):x + 30] = -1
        if not hits:
            return []
        median = np.median([y for _, y, _ in hits])
        return sorted(hit for hit in hits if abs(hit[1] - median) < 6)

    def find_ui(self, frame):
        output = []
        for kind, (box, template) in self.library.ui.items():
            if template is None:
                continue
            x0, y0, x1, y1 = box
            pad = 12 if kind in {"deadlock", "result", "capacity_toast"} else 6
            left, top = max(0, x0 - pad), max(0, y0 - pad)
            roi = frame[top:y1 + pad, left:x1 + pad]
            _, score, _, (x, y) = cv2.minMaxLoc(cv2.matchTemplate(roi, template, cv2.TM_CCOEFF_NORMED))
            if score >= (.73 if kind in {"deadlock", "result", "capacity_toast"} else .68):
                output.append(object_at(kind, None, (left + x, top + y, left + x + x1 - x0,
                                                       top + y + y1 - y0), score))
        for entry, template in self.library.sprites:
            x0, y0, x1, y1 = entry.get("roi", [0, 0, WIDTH, HEIGHT])
            region = frame[y0:y1, x0:x1]
            height, width = template.shape
            if region.shape[0] < height or region.shape[1] < width:
                continue
            match = cv2.matchTemplate(region, template, cv2.TM_CCOEFF_NORMED)
            for _ in range(entry.get("limit", 24)):
                _, score, _, (x, y) = cv2.minMaxLoc(match)
                if score < entry.get("min_score", .82):
                    break
                output.append(object_at(entry["kind"], entry.get("color"),
                                        (x0 + x, y0 + y, x0 + x + width, y0 + y + height), score,
                                        condition=entry.get("condition"), template_source="asset"))
                match[max(0, y-height//2):y+height//2+1, max(0, x-width//2):x+width//2+1] = -1
        return output

    def wood_lock(self, frame, hsv, x, y):
        palette = self.library.wood_lock_hsv
        if palette is None:
            return 0., None
        scores = []
        for offset in (54, 131, 203, 365, 444):
            band = crop(hsv, rect(x, y + offset, 44, 26))
            near_wood = np.abs(band.astype(np.int16) - palette) <= (7, 59, 59)
            scores.append(float(np.mean(near_wood.all(axis=2))))
        strength = sorted(scores)[1]
        if strength < .68:
            return strength, None
        badge_box = rect(x, y + 292, 32, 32)
        badge = crop(hsv, badge_box)
        if np.mean(badge[:, :, 1] > 170) >= .4:
            color, confidence = self.library.best("flower", crop(frame, badge_box))
            return strength, {"type": "collect_color", "color": color if confidence >= .50 else None}
        ink = np.uint8((badge[:, :, 2] < 125) & (badge[:, :, 1] > 70))
        _, _, stats, _ = cv2.connectedComponentsWithStats(ink)
        components = [row for row in stats[1:] if row[3] >= 15 and row[4] >= 65]
        condition = {"type": "collect_count", "remaining": None}
        if len(components) == 1 and self.library.digits:
            xx, yy, ww, hh, _ = components[0]
            glyph = ink[yy:yy + hh, xx:xx + ww]
            match, number = max((self.library.glyph_score(glyph, ref), number)
                                for number, ref in self.library.digits.items())
            if match >= .64 and number != "0":
                condition["remaining"] = int(number)
        elif not components:
            condition["type"] = "unknown"
        return strength, condition

    def detect(self, source):
        frame = normalized(source)
        mono = gray(frame)
        objects = self.find_ui(mono)
        ui = {obj["kind"] for obj in objects}
        if "result" in ui:
            return objects, dict(status="result", ropes=[], progress=None, source="vision", complete=False)
        anchors = self.anchors(mono)
        hsv_frame = cv2.cvtColor(frame, cv2.COLOR_BGR2HSV)
        ropes = []
        for x, y, strength in anchors:
            pot_box = rect(x, y - 42, 60, 36)
            color, score = self.library.best("pot", crop(frame, pot_box))
            if score < .53:
                color = None
            anchor_box = rect(x, y, 29, 28)
            rope = dict(x=round(x / WIDTH, 5), target=color, neutral=(color == "neutral" if color else None),
                        target_source="vision" if color else None, flowers=[], capacity=None, capacity_source=None,
                        locked=None, lock_condition=None, empty=None, source="vision", confidence=round(strength, 3))
            objects.append(object_at("rope", color, anchor_box, strength, rope=len(ropes)))
            objects.append(object_at("pot", color, pot_box, score, rope=len(ropes)))
            wood_score, condition = self.wood_lock(frame, hsv_frame, x, y)
            if wood_score >= .68:
                rope.update(locked=True, lock_source="vision", lock_condition=condition, contents_occluded=True)
                objects.append(object_at("lock", None, rect(x, y + 278, 65, 525), wood_score,
                                         rope=len(ropes), condition=condition, template_source="original_wood"))
                ropes.append(rope)
                continue
            for index in range(8):
                cy = round(y + 77 + index * 77)
                box = rect(x, cy, 54, 54)
                if box[3] > 914:
                    break
                covered = any(item["kind"] in {"hidden_flower", "question_mark"}
                              and abs((item["box"][0] + item["box"][2]) / 2 * WIDTH - x) < 24
                              and abs((item["box"][1] + item["box"][3]) / 2 * HEIGHT - cy) < 27 for item in objects)
                patch = crop(frame, box)
                color, score = self.library.best("flower", patch)
                variant = self.library.original_markers.get("hidden_flower")
                if not covered and variant and score < .73:
                    mask_score = max(color_similarity(patch, candidate) for candidate in variant)
                    pixels = crop(hsv_frame, box)
                    dark_gray = np.mean((pixels[:, :, 1] < 55) & (pixels[:, :, 2] < 150))
                    if mask_score >= .85 and dark_gray >= .31:
                        covered = True
                        objects.append(object_at("hidden_flower", None, box, mask_score, rope=len(ropes),
                                                 index=index, template_source="original_sprite"))
                if covered:
                    color, score = None, max(score, .82)
                if not covered and score < .52:
                    if index == 0:
                        rope["empty"] = features(patch)[2] < .12
                    break
                rope["empty"] = False
                flower = dict(index=index, color=color, hidden=covered, confidence=round(score, 3), source="vision")
                if color in self.library.original_flowers:
                    flower["original_sprite_score"] = round(color_similarity(
                        patch, self.library.original_flowers[color][1]), 3)
                if not covered:
                    for special in ("ice", "sunlight"):
                        marker = self.library.original_markers.get(special)
                        if marker:
                            variants = marker[1:2] if score >= .85 else marker
                            marker_score = max(color_similarity(patch, entry) for entry in variants)
                            if marker_score >= .95:
                                objects.append(object_at(special, None, box, marker_score, rope=len(ropes),
                                                         index=index, template_source="original_sprite"))
                rope["flowers"].append(flower)
                objects.append(object_at("flower", color, box, score, rope=len(ropes), index=index, hidden=covered))
            locks = [item for item in objects if item["kind"] in {"lock", "lock_condition"}
                     and abs((item["box"][0] + item["box"][2]) / 2 * WIDTH - x) < 34]
            if locks:
                rope["locked"] = True
                rope["lock_condition"] = next((item.get("condition") for item in locks if item.get("condition")), None)
            elif any(entry["kind"] == "lock" for entry, _ in self.library.sprites):
                rope["locked"] = False if strength >= .85 and color is not None else None
            elif self.library.wood_lock_hsv is not None and wood_score < .22 and rope["flowers"]:
                rope["locked"] = False
            rope["lock_source"] = "vision" if rope["locked"] is not None else None
            ropes.append(rope)
        progress = self.library.read_progress(frame)
        return objects, dict(ropes=ropes, progress=progress, source="vision", complete=False,
                             visible_board=bool(ropes), status="deadlock" if "deadlock" in ui else
                             "board" if ropes else "unknown", warnings=[] if ropes else ["no_board_anchors"])


def center(obj):
    x0, y0, x1, y1 = obj["box"]
    return (x0 + x1) / 2, (y0 + y1) / 2


class Tracker:
    """Association of visible screen locations; an ID is not proof of identity during a transfer."""
    def __init__(self):
        self.previous = []
        self.next_id = 1

    def update(self, objects, board):
        previous = self.previous
        used = set()
        if previous and objects:
            costs = np.full((len(previous), len(objects)), 10.0)
            for i, a in enumerate(previous):
                ax, ay = center(a)
                for j, b in enumerate(objects):
                    if (a["kind"], a["color"]) == (b["kind"], b["color"]):
                        bx, by = center(b)
                        if a["kind"] in {"rope", "pot"}:
                            costs[i, j] = np.hypot((ax - bx) * .48, ay - by)
                        else:
                            costs[i, j] = np.hypot((ax - bx) * 1.8, ay - by)
            for i, j in zip(*linear_sum_assignment(costs)):
                if costs[i, j] < .085:
                    objects[j]["id"] = previous[i]["id"]
                    used.add(previous[i]["id"])
        for obj in objects:
            if "id" not in obj:
                obj["id"] = self.next_id
                self.next_id += 1
                obj["appeared"] = True
            if obj["kind"] == "rope" and "rope" in obj:
                board["ropes"][obj["rope"]]["id"] = obj["id"]
            elif obj["kind"] == "flower" and "rope" in obj:
                board["ropes"][obj["rope"]]["flowers"][obj["index"]]["id"] = obj["id"]
        self.previous = [dict(obj) for obj in objects]
        return [obj["id"] for obj in previous if obj["id"] not in used]
