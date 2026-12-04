"""Correlate observations without translating guesses into verified APK rules."""

import bisect
import json
from pathlib import Path


def read_jsonl(path):
    path = Path(path)
    if not path.is_file():
        return []
    records = []
    for line in path.read_text(encoding="utf-8").splitlines():
        try:
            records.append(json.loads(line))
        except json.JSONDecodeError:
            continue
    return sorted(records, key=lambda item: item["time"])


def write_jsonl(path, records):
    with Path(path).open("w", encoding="utf-8") as output:
        for record in records:
            output.write(json.dumps(record, ensure_ascii=False) + "\n")


def contents(rope):
    return tuple((flower["color"], flower["hidden"]) for flower in rope["flowers"])


def board_key(board):
    progress = board.get("progress") or {}
    return board["status"], progress.get("collected"), tuple(
        (rope["target"], rope["locked"], contents(rope)) for rope in board["ropes"])


def infer_transfer(before, after):
    if not before or not after or len(before["ropes"]) != len(after["ropes"]):
        return None
    first, last = before["ropes"], after["ropes"]
    if any(a["target"] is None or a["target"] != b["target"] for a, b in zip(first, last)):
        return None
    old, new = [contents(rope) for rope in first], [contents(rope) for rope in last]
    changed = [i for i, (a, b) in enumerate(zip(old, new)) if a != b]
    if len(changed) != 2:
        return None
    source, dest = sorted(changed, key=lambda i: len(new[i]) - len(old[i]))
    cut = len(new[source])
    segment = old[source][cut:]
    if segment and old[source][:cut] == new[source] and old[dest] + segment == new[dest]:
        return {"source_rope": source + 1, "flower_index": cut + 1, "destination_rope": dest + 1,
                "flowers": [{"color": c, "hidden": h} for c, h in segment], "source": "visual_diff"}
    return None


def touch_target(board, start, end):
    if not board or not board["ropes"] or start is None or end is None:
        return None
    if not (.34 <= start[1] <= .78 and .31 <= end[1] <= .79):
        return None
    ropes = board["ropes"]
    source = min(range(len(ropes)), key=lambda i: abs(ropes[i]["x"] - start[0]))
    destination = min(range(len(ropes)), key=lambda i: abs(ropes[i]["x"] - end[0]))
    if abs(ropes[source]["x"] - start[0]) > .077 or abs(ropes[destination]["x"] - end[0]) > .077:
        return None
    index = round((start[1] * 1181 - 461) / 77)
    if not 0 <= index < len(ropes[source]["flowers"]):
        return None
    return {"source_rope": source + 1, "flower_index": index + 1, "destination_rope": destination + 1,
            "source": "touch_geometry"}


def in_order_moves(touches):
    open_touches = {}
    for event in touches:
        slot = event.get("slot", 0)
        if event["phase"] == "down":
            open_touches[slot] = event
        elif event["phase"] == "up" and slot in open_touches:
            start = open_touches.pop(slot)
            yield dict(time=event["time"], start_time=start["time"], start=start["position"],
                       end=event["position"], source="touch")


def integer(value):
    return value if isinstance(value, int) and not isinstance(value, bool) else None


def steps(session):
    boards = read_jsonl(session / "board_states.jsonl")
    touches = read_jsonl(session / "touch_events.jsonl")
    logs = read_jsonl(session / "raw_game_log.jsonl")
    frames = read_jsonl(session / "detected_objects.jsonl")
    times = [board["time"] for board in boards]
    move_logs = [log for log in logs if log["event"] == "tiles_move"]
    hints = list(in_order_moves(touches))
    used = set()
    traces, events = [], []

    def emit(kind, when, confidence, sources, **details):
        events.append(dict(event=kind, time=when, confidence=confidence, sources=sources,
                           verified=False, **details))

    def vicinity(when):
        i = bisect.bisect_right(times, when)
        before = boards[i - 1] if i and when - times[i - 1] <= 20 else None
        after = boards[i] if i < len(boards) and times[i] - when <= 3.0 else None
        return before, after

    for log in move_logs:
        when = log["time"]
        data = log["data"]
        result = data.get("move_result_info", {})
        move = data.get("move_tiles_info", {})
        target = data.get("target_tiles_info", {})
        old = data.get("level_current_info", {})
        src = move.get("before_coordinate") or []
        dst = target.get("after_coordinate") or []
        native_link = result.get("is_link")
        accepted = native_link if isinstance(native_link, bool) else (
            bool(native_link) if native_link in (0, 1) else None)
        index = min((i for i, hint in enumerate(hints) if i not in used and
                     abs(hint["time"] - when) <= .9), key=lambda i: abs(hints[i]["time"] - when), default=None)
        hint = hints[index] if index is not None else None
        if index is not None:
            used.add(index)
        before, after = vicinity(when)
        evidence = ["apk_log"] + (["touch"] if hint else [])
        trace = dict(time=when, source=evidence, accepted=accepted, selection={
            "source_rope": src[0] if len(src) >= 2 else None,
            "flower_index": src[1] if len(src) >= 2 else None,
            "destination_rope": dst[0] if len(dst) >= 2 else None, "source": "apk_log"},
            touch=hint, before_time=before["time"] if before else None, after_time=after["time"] if after else None,
            level=data.get("level_num"), layout_id=data.get("level_unique_id"))
        traces.append(trace)
        if len(src) >= 2:
            emit("segment_selection", when, "high", evidence, selection=trace["selection"])
        if accepted is not None:
            emit("accepted_move" if accepted else "rejected_move", when, "high", evidence,
                 selection=trace["selection"], unchanged_observed=(board_key(before) == board_key(after))
                 if before and after else None)
        if accepted:
            emit("flower_transfer", when, "high", evidence, count=move.get("tile_total_num"))
            if (move.get("question_tile_num") or 0) > 0:
                emit("hidden_transfer", when, "high", evidence, masked_count=move["question_tile_num"])
            if result.get("is_finished_order"):
                emit("collection", when, "high", evidence, before_collected=old.get("finished_orders_num"),
                     orders_remaining_before=old.get("left_orders_num"), count_lower_bound=1)
            if result.get("after_possible_moves") == 0 and not result.get("is_finished_order"):
                emit("no_legal_moves", when, "high", evidence)
            if len(src) >= 2 and src[1] > 1 and not result.get("is_finished_order"):
                anchor = hint["start_time"] if hint else when
                earlier, _ = vicinity(anchor)
                rope_index, retained = src[0] - 1, src[1] - 1
                if earlier and 0 <= rope_index < len(earlier["ropes"]):
                    old_rope = earlier["ropes"][rope_index]
                    old_flowers = old_rope["flowers"]
                    if len(old_flowers) > retained and old_flowers[retained - 1]["hidden"]:
                        for visible in boards[bisect.bisect_left(times, when + .15):bisect.bisect_right(times, when + 1.8)]:
                            if len(visible["ropes"]) != len(earlier["ropes"]):
                                continue
                            new_rope = visible["ropes"][rope_index]
                            new_flowers = new_rope["flowers"]
                            if old_rope["target"] != new_rope["target"] or len(new_flowers) != retained:
                                continue
                            flower = new_flowers[-1]
                            if not flower["hidden"] and flower["color"] is not None and (
                                    contents(old_rope)[:retained - 1] == contents(new_rope)[:-1]):
                                emit("hidden_reveal", when, "medium", evidence + ["visual_diff"],
                                     source_rope=src[0], flower_index=retained,
                                     revealed_color=flower["color"], visible_at=visible["time"])
                                break

    for i, hint in enumerate(hints):
        if i in used:
            continue
        before, after = vicinity(hint["time"])
        transfer = infer_transfer(before, after)
        selection = touch_target(before, hint["start"], hint["end"])
        status = None
        if transfer and selection and all(transfer[k] == selection[k] for k in selection if k != "source"):
            status = True
            emit("accepted_move", hint["time"], "medium", ["touch", "visual_diff"], selection=transfer)
            emit("flower_transfer", hint["time"], "medium", ["touch", "visual_diff"], count=len(transfer["flowers"]))
        if selection:
            emit("segment_selection", hint["time"], "medium", ["touch", "vision"], selection=selection)
            traces.append(dict(time=hint["time"], source=["touch", "vision"], accepted=status,
                               selection=transfer or selection, touch=hint,
                               before_time=before["time"] if before else None,
                               after_time=after["time"] if after else None))

    for log in logs:
        data, when = log["data"], log["time"]
        event = log["event"]
        if event == "new_rope_appear":
            method = data.get("appear_method")
            operation = "add_rope" if method in {"prop", "add_rope", "prop_add_rope", "coin_exchange"} else "incoming_column"
            existing = next((item for item in reversed(events) if item["event"] == "add_rope" and
                             abs(when - item["time"]) <= .5), None) if operation == "add_rope" else None
            if existing is not None:
                existing.update(empty=data.get("is_empty_rope"), method=method)
            else:
                emit(operation, when, "high", ["apk_log"], empty=data.get("is_empty_rope"), method=method)
        if event == "prop_use":
            name = data.get("prop_name", "").lower()
            kind = {"undo": "undo", "hint": "hint", "tips": "hint", "add_rope": "add_rope",
                    "extra_rope": "add_rope", "rope": "add_rope"}.get(name)
            if kind:
                emit(kind, when, "high", ["apk_log"], charges_left=data.get("prop_left"))
        if event in {"level_finish", "level_end", "game_finish", "game_over"}:
            outcome = data.get("result") or data.get("game_result")
            if outcome in {"win", "success", "won", "lose", "fail", "lost"}:
                emit("win" if outcome in {"win", "won", "success"} else "lose", when, "high", ["apk_log"])
        if event == "btn_click" and data.get("source") == "reset_confirm_dlg" and data.get("btn_name") == "confirm_btn":
            emit("restart_requested", when, "high", ["apk_log"])

    for before, after in zip(boards, boards[1:]):
        when = after["time"]
        prior = before.get("progress") or {}
        later = after.get("progress") or {}
        a, b = integer(prior.get("collected")), integer(later.get("collected"))
        nearby = [item for item in events if abs(when - item["time"]) < 2]
        recent_collections = [item for item in events if item["event"] == "collection" and
                              -.8 <= when - item["time"] <= 4]
        if after["status"] == "result" and before["status"] != "result":
            final_collection = next((item for item in reversed(events) if item["event"] == "collection" and
                                     item.get("orders_remaining_before") == 1 and
                                     -.8 <= when - item["time"] <= 18), None)
            if final_collection or (a is not None and a == prior["goal"] - 1 and any(
                    item["event"] == "collection" for item in nearby)):
                earlier_cups = integer(final_collection.get("before_collected")) if final_collection else None
                emit("win", when, "high", ["vision", "apk_log"],
                     after_progress=prior.get("goal") or (earlier_cups + 1 if earlier_cups is not None else None))
            else:
                emit("result_overlay", when, "medium", ["vision"])
        if after["status"] == "deadlock" and before["status"] != "deadlock" and not any(
                item["event"] == "no_legal_moves" for item in nearby):
            emit("no_legal_moves", when, "medium", ["vision"])
        if a is not None and b is not None:
            matched_collection = None
            if b == a + 1:
                # The progress label may settle seconds after telemetry, once the flying pot arrives.
                matching = [item for item in events if item["event"] == "collection"
                            and item.get("before_collected") == a and "visible_at" not in item
                            and -.8 <= when - item["time"] <= 6.5]
                if matching:
                    matched_collection = max(matching, key=lambda item: item["time"])
                    matched_collection["visible_at"] = when
                    matched_collection["after_collected"] = b
                    matched_collection["sources"] = list(dict.fromkeys(matched_collection["sources"] + ["vision"]))
            if b > a and matched_collection is None and not any(item["event"] == "collection" for item in nearby):
                emit("collection", when, "medium", ["vision"], delta=b - a)
            native_arrival = any(item["event"] == "incoming_column" for item in nearby)
            if matched_collection and not native_arrival:
                native_arrival = any(item["event"] == "incoming_column" and
                                     abs(item["time"] - matched_collection["time"]) <= 1 for item in events)
            if b == a + 1 and not native_arrival:
                targets = [rope["target"] for rope in before["ropes"]]
                new = [rope["target"] for rope in after["ropes"]]
                if len(new) == len(targets) and None not in targets + new and new and new != targets:
                    positions = [index for index in range(len(targets))
                                 if targets[:index] + targets[index + 1:] == new[:-1]]
                    if len(positions) == 1:
                        emit("incoming_column", when, "medium", ["visual_diff"], target=new[-1])
            if b - a > 1:
                emit("cascade_or_multiple_collection_candidate", when, "low", ["visual_diff"], delta=b - a)
            if b == 0 < a:
                requested = any(item["event"] == "restart_requested" and
                                -1.0 <= item["time"] - before["time"] <= when - before["time"] and
                                when - item["time"] <= 90 for item in events)
                if requested:
                    emit("restart", when, "high", ["vision", "apk_log"])
        old = {rope.get("id"): rope for rope in before["ropes"]}
        unlocked = []
        for rope in after["ropes"]:
            previous = old.get(rope.get("id"))
            if previous is None or previous["target"] != rope["target"]:
                continue
            if previous["locked"] is True and rope["locked"] is False:
                unlocked.append(rope["id"])
            if recent_collections and contents(previous) and len(contents(previous)) == len(contents(rope)):
                for x, y in zip(previous["flowers"], rope["flowers"]):
                    if x["hidden"] and not y["hidden"] and y["color"] is not None:
                        emit("hidden_reveal_candidate", when, "low", ["visual_diff"],
                             rope_id=rope["id"], index=y["index"] + 1, revealed_color=y["color"])
        if unlocked and recent_collections:
            emit("multiple_unlock_candidate" if len(unlocked) > 1 else "unlock", when, "medium",
                 ["visual_diff", "apk_log"], ropes=unlocked)
        transfer = infer_transfer(before, after)
        if transfer and not any(abs(trace["time"] - when) < 2 for trace in traces):
            traces.append(dict(time=when, source=["visual_diff"], accepted=None, selection=transfer,
                               before_time=before["time"], after_time=after["time"]))
            emit("flower_transfer_candidate", when, "low", ["visual_diff"], selection=transfer)

    for frame in frames:
        if any(obj["kind"] == "capacity_toast" and obj.get("appeared") for obj in frame["objects"]):
            emit("capacity_rejection_indicator", frame["time"], "medium", ["vision"])
    return sorted(traces, key=lambda item: item["time"]), sorted(events, key=lambda item: item["time"])


def analyze_session(session):
    session = Path(session)
    traces, events = steps(session)
    write_jsonl(session / "move_trace.jsonl", traces)
    write_jsonl(session / "mechanic_events.jsonl", events)
    board_times = [row["time"] for row in read_jsonl(session / "board_states.jsonl")]
    evidence = []
    for event in events:
        split = bisect.bisect_left(board_times, event["time"])
        evidence.append({**event, "before_time": board_times[split - 1] if split else None,
                         "after_time": board_times[split] if split < len(board_times) else None,
                         "review_status": "unreviewed"})
    write_jsonl(session / "mechanism_evidence.jsonl", evidence)
    return {"move_traces": len(traces), "mechanic_events": len(events)}
