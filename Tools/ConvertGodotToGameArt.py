"""
ConvertGodotToGameArt.py
Populates Assets/GameArt/ from sort_streak_kit/assets/ without modifying Assets/assets/:
- Spine 4.2.43: renames .skel -> .skel.bytes, .spine-json -> .json (when no .skel sibling),
  .atlas -> .atlas.txt, copies .png atlas pages & companion textures.
- Audio: copies .mp3/.ogg and decodes .qoa (Quite OK Audio) -> 16-bit PCM .wav.
- Haptics: copies 38 Apple AHAP .json files to Assets/GameArt/Haptics/ and Assets/StreamingAssets/Haptics/.
- Effects: copies effect textures (.png) & curves (.json) to Assets/GameArt/Effects/.
- Sprites: copies sprite textures (.png) & metadata (.json) to Assets/GameArt/Sprites/.
- Fonts: copies .ttf files to Assets/GameArt/Fonts/.
"""
import json
import shutil
import struct
import wave
from pathlib import Path

ROOT = Path(r"E:\Game\duc-asset\Sort Streak Color Puzzle")
SRC = ROOT / "sort_streak_kit" / "assets"
DST = ROOT / "Assets" / "GameArt"
STREAMING_HAPTICS = ROOT / "Assets" / "StreamingAssets" / "Haptics"

# Standard QOA dequantization table (from official QOA specification)
QOA_DEQUANT_TAB = [
    [1, -1, 3, -3, 5, -5, 7, -7],
    [5, -5, 18, -18, 32, -32, 49, -49],
    [16, -16, 53, -53, 95, -95, 147, -147],
    [34, -34, 113, -113, 203, -203, 315, -315],
    [63, -63, 210, -210, 378, -378, 588, -588],
    [104, -104, 345, -345, 621, -621, 966, -966],
    [158, -158, 528, -528, 950, -950, 1477, -1477],
    [228, -228, 760, -760, 1368, -1368, 2128, -2128],
    [316, -316, 1053, -1053, 1895, -1895, 2947, -2947],
    [422, -422, 1405, -1405, 2529, -2529, 3934, -3934],
    [548, -548, 1828, -1828, 3290, -3290, 5117, -5117],
    [696, -696, 2320, -2320, 4176, -4176, 6496, -6496],
    [868, -868, 2893, -2893, 5207, -5207, 8099, -8099],
    [1064, -1064, 3548, -3548, 6386, -6386, 9933, -9933],
    [1286, -1286, 4288, -4288, 7718, -7718, 12005, -12005],
    [1536, -1536, 5120, -5120, 9216, -9216, 14336, -14336],
]


def clamp_s16(v: int) -> int:
    if v < -32768:
        return -32768
    if v > 32767:
        return 32767
    return v


def decode_qoa_to_wav(qoa_path: Path, wav_path: Path) -> int:
    data = qoa_path.read_bytes()
    if len(data) < 16 or data[:4] != b"qoaf":
        raise ValueError(f"Not a valid QOA file: {qoa_path}")
    total_samples = struct.unpack(">I", data[4:8])[0]
    pos = 8
    out_samples = []
    channels = 0
    samplerate = 0

    while pos + 8 <= len(data):
        header = struct.unpack(">Q", data[pos : pos + 8])[0]
        pos += 8
        f_channels = (header >> 56) & 0xFF
        f_samplerate = (header >> 32) & 0xFFFFFF
        f_samples = (header >> 16) & 0xFFFF
        f_size = header & 0xFFFF
        if channels == 0:
            channels = f_channels
            samplerate = f_samplerate

        lms_history = []
        lms_weights = []
        for _ in range(f_channels):
            h = list(struct.unpack(">4h", data[pos : pos + 8]))
            w = list(struct.unpack(">4h", data[pos + 8 : pos + 16]))
            pos += 16
            lms_history.append(h)
            lms_weights.append(w)

        frame_pcm = [0] * (f_samples * f_channels)
        for sample_index in range(0, f_samples, 20):
            for c in range(f_channels):
                slice_val = struct.unpack(">Q", data[pos : pos + 8])[0]
                pos += 8
                scalefactor = (slice_val >> 60) & 0xF
                dequant_row = QOA_DEQUANT_TAB[scalefactor]
                hist = lms_history[c]
                wt = lms_weights[c]
                slice_end = min(sample_index + 20, f_samples)
                for si in range(sample_index, slice_end):
                    predicted = (
                        wt[0] * hist[0]
                        + wt[1] * hist[1]
                        + wt[2] * hist[2]
                        + wt[3] * hist[3]
                    ) >> 13
                    quantized = (slice_val >> 57) & 0x7
                    slice_val = (slice_val << 3) & 0xFFFFFFFFFFFFFFFF
                    dequantized = dequant_row[quantized]
                    reconstructed = clamp_s16(predicted + dequantized)

                    delta = dequantized >> 4
                    for i in range(4):
                        wt[i] += -delta if hist[i] < 0 else delta
                    hist[0], hist[1], hist[2], hist[3] = hist[1], hist[2], hist[3], reconstructed
                    frame_pcm[si * f_channels + c] = reconstructed

        out_samples.extend(frame_pcm)

    wav_path.parent.mkdir(parents=True, exist_ok=True)
    with wave.open(str(wav_path), "wb") as wf:
        wf.setnchannels(channels)
        wf.setsampwidth(2)
        wf.setframerate(samplerate)
        wf.writeframes(struct.pack(f"<{len(out_samples)}h", *out_samples))
    return total_samples


OGG_CRC_TABLE = []
for _ci in range(256):
    _r = _ci << 24
    for _ in range(8):
        _r = ((_r << 1) ^ 0x04C11DB7) & 0xFFFFFFFF if (_r & 0x80000000) else (_r << 1) & 0xFFFFFFFF
    OGG_CRC_TABLE.append(_r)


def _ogg_crc(data: bytes) -> int:
    crc = 0
    for b in data:
        crc = ((crc << 8) ^ OGG_CRC_TABLE[((crc >> 24) ^ b) & 0xFF]) & 0xFFFFFFFF
    return crc


def _make_ogg_page(header_type: int, granule_pos: int, serial: int, seqno: int, packets: list) -> bytes:
    lacing = bytearray()
    body = bytearray()
    for pkt in packets:
        rem = len(pkt)
        while rem >= 255:
            lacing.append(255)
            rem -= 255
        lacing.append(rem)
        body.extend(pkt)
    hdr = struct.pack("<4sBBqIII", b"OggS", 0, header_type, granule_pos, serial, seqno, 0)
    page = bytearray(hdr + bytes([len(lacing)]) + bytes(lacing) + body)
    struct.pack_into("<I", page, 22, _ogg_crc(page))
    return bytes(page)


def convert_godot_rsrc_ogg(src: Path, dst: Path) -> bool:
    """Reconstruct standard Ogg Vorbis stream from Godot 4 RSRC OggPacketSequence."""
    data = src.read_bytes()
    dst.parent.mkdir(parents=True, exist_ok=True)
    if data[:4] == b"OggS":
        copy_if_changed(src, dst)
        return False
    v1 = data.find(b"\x01vorbis")
    if v1 < 24:
        copy_if_changed(src, dst)
        return False
    t_outer, num_pages = struct.unpack_from("<II", data, v1 - 24)
    if t_outer != 30:
        copy_if_changed(src, dst)
        return False
    pos = v1 - 16
    pages = []
    for _ in range(num_pages):
        t_inner, npkts = struct.unpack_from("<II", data, pos)
        if t_inner != 30:
            raise ValueError(f"Expected page array 30 in {src}, got {t_inner}")
        pos += 8
        pkts = []
        for _ in range(npkts):
            tp, plen = struct.unpack_from("<II", data, pos)
            if tp != 31:
                raise ValueError(f"Expected packet PackedByteArray 31 in {src}, got {tp}")
            pos += 8
            pkts.append(data[pos : pos + plen])
            pos += plen
            if plen % 4 != 0:
                pos += 4 - (plen % 4)
        pages.append(pkts)
    granules = None
    for scan in range(pos, min(len(data) - 8, pos + 64), 4):
        vt, cnt = struct.unpack_from("<II", data, scan)
        if cnt == num_pages and scan + 8 + cnt * 8 <= len(data):
            cand = list(struct.unpack_from(f"<{cnt}q", data, scan + 8))
            if cand[0] == 0 and cand[-1] > 0:
                granules = cand
                break
    if granules is None:
        raise ValueError(f"Could not locate granule_positions in {src}")
    out = bytearray()
    serial = 0x5354524B
    for idx, (pkts, gpos) in enumerate(zip(pages, granules)):
        htype = 0
        if idx == 0:
            htype |= 0x02
        if idx == len(pages) - 1:
            htype |= 0x04
        out.extend(_make_ogg_page(htype, gpos, serial, idx, pkts))
    dst.write_bytes(bytes(out))
    return True


def extract_rscc_font(src: Path, dst: Path):
    """Extract raw TTF/OTF bytes from Godot 4 RSCC (ZSTD-compressed FontFile) or copy raw TTF."""
    data = src.read_bytes()
    dst.parent.mkdir(parents=True, exist_ok=True)
    if data[:4] != b"RSCC":
        if not dst.exists() or dst.stat().st_size != len(data):
            dst.write_bytes(data)
        return
    import zstandard
    magic, mode, block_size, read_total = struct.unpack_from("<4sIII", data, 0)
    if mode != 2:
        raise ValueError(f"Unsupported RSCC compression mode {mode} in {src}")
    num_blocks = (read_total + block_size - 1) // block_size
    sizes = struct.unpack_from(f"<{num_blocks}I", data, 16)
    pos = 16 + num_blocks * 4
    dctx = zstandard.ZstdDecompressor()
    out = bytearray()
    for csize in sizes:
        chunk = data[pos : pos + csize]
        pos += csize
        expected = min(block_size, read_total - len(out))
        out.extend(dctx.decompress(chunk, max_output_size=expected))
    raw = bytes(out)
    for off in range(8, min(4096, len(raw) - 12)):
        sig = raw[off : off + 4]
        if sig in (b"\x00\x01\x00\x00", b"OTTO"):
            t, length = struct.unpack_from("<II", raw, off - 8)
            if t == 31 and 1000 < length <= len(raw) - off:
                dst.write_bytes(raw[off : off + length])
                return
    raise ValueError(f"No embedded TrueType/OpenType payload found in {src}")


def normalize_spine_json_file(path: Path):
    """Normalize Godot-exported Spine 4.2 JSON for spine-csharp 4.2 (hash field + inherit casing)."""
    inherit_map = {
        "Normal": "normal",
        "OnlyTranslation": "onlyTranslation",
        "NoRotationOrReflection": "noRotationOrReflection",
        "NoScale": "noScale",
        "NoScaleOrReflection": "noScaleOrReflection",
    }
    try:
        data = json.loads(path.read_text(encoding="utf-8"))
    except Exception:
        return
    if not isinstance(data, dict) or "skeleton" not in data:
        return
    changed = False
    skel = data.get("skeleton")
    if isinstance(skel, dict) and "hash" not in skel:
        skel["hash"] = "normalized"
        changed = True
    for bone in data.get("bones", []):
        if isinstance(bone, dict) and bone.get("inherit") in inherit_map:
            bone["inherit"] = inherit_map[bone["inherit"]]
            changed = True
    if changed:
        path.write_text(json.dumps(data, separators=(",", ":")), encoding="utf-8")


def copy_if_changed(src: Path, dst: Path):
    dst.parent.mkdir(parents=True, exist_ok=True)
    if dst.exists() and dst.stat().st_size == src.stat().st_size:
        return False
    shutil.copy2(src, dst)
    return True


def main():
    stats = {
        "spine_skel": 0,
        "spine_json": 0,
        "spine_atlas": 0,
        "spine_png": 0,
        "spine_skipped_dup_json": 0,
        "audio_copied": 0,
        "audio_qoa_decoded": 0,
        "haptics": 0,
        "effects": 0,
        "sprites": 0,
        "fonts": 0,
    }

    # 1. Spine 4.2.43
    spine_src = SRC / "spine"
    spine_dst = DST / "Spine"
    spine_manifest = []
    for folder in sorted(p for p in spine_src.iterdir() if p.is_dir()):
        # Collect all .skel stems in this folder (and subfolders) to avoid duplicate .spine-json
        skel_stems = {p.with_suffix("") for p in folder.rglob("*.skel")}
        folder_entry = {"folder": folder.name, "rigs": [], "atlases": [], "pma": False}
        for p in sorted(folder.rglob("*")):
            if not p.is_file():
                continue
            rel = p.relative_to(spine_src)
            ext = p.suffix.lower()
            if ext == ".skel":
                out = spine_dst / rel.with_suffix(".skel.bytes")
                copy_if_changed(p, out)
                stats["spine_skel"] += 1
                folder_entry["rigs"].append(str(rel.with_suffix(".skel.bytes")).replace("\\", "/"))
            elif ext == ".spine-json":
                if p.with_suffix("") in skel_stems:
                    stats["spine_skipped_dup_json"] += 1
                    continue
                out = spine_dst / rel.with_suffix(".json")
                copy_if_changed(p, out)
                normalize_spine_json_file(out)
                stats["spine_json"] += 1
                folder_entry["rigs"].append(str(rel.with_suffix(".json")).replace("\\", "/"))
            elif ext == ".json":
                # Could be a Spine JSON (e.g. daily_checkin) or curve metadata
                txt = p.read_text(encoding="utf-8", errors="ignore")[:256]
                if '"skeleton"' in txt and p.with_suffix("") in skel_stems:
                    stats["spine_skipped_dup_json"] += 1
                    continue
                out = spine_dst / rel
                copy_if_changed(p, out)
                if '"skeleton"' in txt:
                    stats["spine_json"] += 1
                    folder_entry["rigs"].append(str(rel).replace("\\", "/"))
            elif ext == ".atlas":
                out = spine_dst / rel.with_suffix(".atlas.txt")
                copy_if_changed(p, out)
                stats["spine_atlas"] += 1
                txt = p.read_text(encoding="utf-8", errors="ignore")[:400]
                if "pma:true" in txt or "pma: true" in txt:
                    folder_entry["pma"] = True
                folder_entry["atlases"].append(str(rel.with_suffix(".atlas.txt")).replace("\\", "/"))
            elif ext == ".png":
                out = spine_dst / rel
                copy_if_changed(p, out)
                stats["spine_png"] += 1
        spine_manifest.append(folder_entry)

    # Save spine manifest for Editor setup & FxShowcase catalog
    (DST / "Spine").mkdir(parents=True, exist_ok=True)
    (DST / "Spine" / "_spine_manifest.json").write_text(
        json.dumps({"count": len(spine_manifest), "folders": spine_manifest}, indent=2, ensure_ascii=False),
        encoding="utf-8",
    )

    # 2. Audio (copy .mp3/.ogg, decode .qoa -> .wav)
    audio_src = SRC / "audio"
    audio_dst = DST / "Audio"
    for p in sorted(audio_src.rglob("*")):
        if not p.is_file():
            continue
        rel = p.relative_to(audio_src)
        ext = p.suffix.lower()
        if ext in (".mp3", ".wav"):
            copy_if_changed(p, audio_dst / rel)
            stats["audio_copied"] += 1
        elif ext == ".ogg":
            convert_godot_rsrc_ogg(p, audio_dst / rel)
            stats["audio_copied"] += 1
        elif ext == ".qoa":
            out_wav = audio_dst / rel.with_suffix(".wav")
            decode_qoa_to_wav(p, out_wav)
            stats["audio_qoa_decoded"] += 1

    # 3. Haptics (38 AHAP JSON files -> GameArt/Haptics & StreamingAssets/Haptics)
    haptic_src = SRC / "haptic"
    for p in sorted(haptic_src.glob("*.json")):
        copy_if_changed(p, DST / "Haptics" / p.name)
        copy_if_changed(p, STREAMING_HAPTICS / p.name)
        stats["haptics"] += 1

    # 4. Effects textures & curves (skip .gdshader, .remap, .res)
    eff_src = SRC / "effect"
    eff_dst = DST / "Effects"
    for p in sorted(eff_src.rglob("*")):
        if not p.is_file():
            continue
        if p.suffix.lower() in (".png", ".json"):
            copy_if_changed(p, eff_dst / p.relative_to(eff_src))
            stats["effects"] += 1

    # 5. Sprites (skip .remap)
    spr_src = SRC / "sprites"
    spr_dst = DST / "Sprites"
    for p in sorted(spr_src.rglob("*")):
        if not p.is_file():
            continue
        if p.suffix.lower() in (".png", ".json"):
            copy_if_changed(p, spr_dst / p.relative_to(spr_src))
            stats["sprites"] += 1

    # 6. Fonts (.ttf — extract raw TTF from Godot RSCC FontFile if compressed)
    font_src = SRC / "fonts"
    font_dst = DST / "Fonts"
    for p in sorted(font_src.glob("*.ttf")):
        extract_rscc_font(p, font_dst / p.name)
        stats["fonts"] += 1

    print("ConvertGodotToGameArt complete:")
    for k, v in stats.items():
        print(f"  {k}: {v}")


if __name__ == "__main__":
    main()
