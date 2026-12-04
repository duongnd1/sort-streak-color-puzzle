"""Index an existing asset pack and decode selected sprite templates in memory."""

from collections import Counter
import io
from pathlib import Path
import re
import struct
import sys
import zipfile

import cv2
import numpy as np

HERE = Path(__file__).resolve().parent
GAME = HERE.parent.parent / "Sort Streak Color Puzzle"
JUICE = "assets/assets/sprites/juice_sort/"
COLORS = ("blue", "cyan", "green", "lavender", "orange", "pink", "purple", "red", "teal", "yellow")


def default_archive():
    return next(GAME.glob("*.xapk"), None)


def archive_templates(archive):
    if archive is None:
        return {}, {"source": None, "reason": "No local XAPK found"}
    dependencies = HERE / ".tools/python"
    if dependencies.is_dir():
        sys.path.insert(0, str(dependencies))
    try:
        from texture2ddecoder import decode_astc
    except ImportError:
        return {}, {"source": Path(archive).name, "reason": "Install texture2ddecoder for ASTC templates"}
    selections = {}
    for color in COLORS:
        selections[f"flower:{color}"] = JUICE + f"flower_{color}.png.import"
        selections[f"pot:{color}"] = JUICE + f"pot_{color}.png.import"
        selections[f"rope:{color}"] = JUICE + f"rope_{color}_top.png.import"
    selections.update({
        "pot:neutral": JUICE + "pot_park.png.import",
        "rope:neutral": JUICE + "rope_park_top.png.import",
        "hidden_flower": JUICE + "gp_flower_question.png.import",
        "ice": JUICE + "frozen_ice_cube.png.import",
        "sunlight": JUICE + "sunlight_sunlight.png.import",
        "undo": "assets/assets/sprites/prop_btn_undo.png.import",
        "hint": "assets/assets/sprites/prop_btn_hint.png.import",
        "add_rope": "assets/assets/sprites/prop_btn_rope.png.import",
        "wood_lock_body": JUICE + "wood_door/body.png.import",
        "wood_lock_clasp": JUICE + "wood_door/clasp.png.import",
    })
    textures, inventory, missing = {}, {}, []
    with zipfile.ZipFile(archive) as xapk:
        with zipfile.ZipFile(io.BytesIO(xapk.read("assetPackInstallTime.apk"))) as pack:
            assets = set(pack.namelist())
            types = Counter(Path(name).suffix for name in assets)
            for name, source in selections.items():
                if source not in assets:
                    missing.append(name)
                    continue
                remap = pack.read(source).decode("utf-8", errors="replace")
                match = re.search(r'path\.astc="res://([^"]+)"', remap)
                if not match or "assets/" + match[1] not in assets:
                    missing.append(name)
                    continue
                data = pack.read("assets/" + match[1])
                if len(data) < 52 or data[:4] != b"GST2":
                    missing.append(name)
                    continue
                width, height, _, image_format = struct.unpack_from("<HHII", data, 40)
                size = ((width + 3) // 4) * ((height + 3) // 4) * 16
                if image_format != 35 or not (0 < width <= 2048 and 0 < height <= 2048) or len(data) < 52 + size:
                    missing.append(name)
                    continue
                bgra = np.frombuffer(decode_astc(data[52:52 + size], width, height, 4, 4),
                                     dtype=np.uint8).reshape(height, width, 4)
                textures[name] = bgra
                inventory[name] = dict(original=source.removesuffix(".import"), width=width, height=height)
            has_recipe = "assets/assets/game/juice_sunlight_pot_recipes.json" in assets
    return textures, dict(source=Path(archive).name, pack_texture_count=types[".ctex"],
                          reused_templates=inventory, unresolved_templates=missing + ["lock", "lock_condition"],
                          recipe_config_available=has_recipe, recipe_visual_model=False)


def sprite_variant(sprite, side, cut=54):
    resized = cv2.resize(sprite, (side, side), interpolation=cv2.INTER_AREA)
    offset = (side - cut) // 2
    resized = resized[offset:offset + cut, offset:offset + cut]
    mask = resized[:, :, 3] >= 225
    return resized[:, :, :3].astype(np.float32), mask


def color_similarity(candidate, variant):
    model, mask = variant
    if candidate.shape != model.shape or mask.sum() < 30:
        return 0.
    diff = candidate[mask].astype(np.float32) - model[mask]
    absolute = float(np.median(np.mean(np.abs(diff), axis=1)))
    return max(0., 1. - absolute / 115.)
