"""Checks the state of the three-tracks roadmap page.

    python check_state.py <path>

The page beside this file renders state.json, which the sessions edit by hand after each merge, so
this file guards what the page assumes. check(state) returns one English error string per problem,
an empty list when the state is good, and never raises on a missing key or a wrong shape. main loads
the file as UTF-8, prints each error on its own line and exits 1 when there is any; when there is
none it exits 0 and prints nothing.
"""
import json
import sys

TOP = ("updated", "phase", "tracks", "links", "now", "questions")
TRACK = ("id", "name", "goal", "end", "plan", "steps")
STEP = ("id", "name", "state")
LINK = ("step", "waits", "also")
STATES = ("done", "doing", "next", "later", "phase2")
GITHUB = "https://github.com/muhammadbayoumi/"


def q(value):
    """A value inside a message: JSON, so an Arabic value still prints on any console."""
    return json.dumps(value)


def lacks(obj, keys, label, errors):
    """Each key of obj that is missing is one error, never an exception."""
    errors.extend(f'{label} lacks "{key}"' for key in keys if key not in obj)


def rows(obj, key, noun, owner, errors):
    """(label, object) for every object in obj[key]. The label is the object's id when that is a
    string, else its place. A value that is not a list, or an item that is not an object, is reported
    and left out; a missing key is left to lacks()."""
    value = obj.get(key)
    if key in obj and not isinstance(value, list):
        errors.append(f'{owner or "the state"} has "{key}" that is not a list')
    out = []
    for n, item in enumerate(value if isinstance(value, list) else [], 1):
        place = f"{noun} {n}" + (f" of {owner}" if owner else "")
        if isinstance(item, dict):
            named = isinstance(item.get("id"), str) and item["id"]
            out.append((f"{noun} {q(item['id'])}" if named else place, item))
        else:
            errors.append(f"{place} is not an object")
    return out


def linked(obj, label, errors):
    """An object that has a url has a ref too, and its url is on the owner's GitHub."""
    if "url" not in obj:
        return
    if not isinstance(obj.get("ref"), str) or not obj["ref"]:
        errors.append(f"{label} has a url but no ref")
    if not isinstance(obj["url"], str) or not obj["url"].startswith(GITHUB):
        errors.append(f"{label} has a url outside {GITHUB}: {q(obj['url'])}")


def counted(seen, obj, kind, place, errors):
    """The id of obj is a string that no earlier object of its kind has."""
    if "id" not in obj:
        return
    if not isinstance(obj["id"], str):
        errors.append(f"{place} has an id that is not a string: {q(obj['id'])}")
    elif obj["id"] in seen:
        errors.append(f"the {kind} id {q(obj['id'])} is used more than once: {seen[obj['id']]} and {place}")
    else:
        seen[obj["id"]] = place


def known(value, ids, kind, label, field, errors):
    """value is a string and one of the ids; link and now items name steps and tracks by it."""
    if not isinstance(value, str) or value not in ids:
        errors.append(f"{label}: {field} {q(value)} is not a {kind} id")


def check(state: dict) -> list[str]:
    errors = []
    if not isinstance(state, dict):
        return ["the state is not an object"]
    lacks(state, TOP, "the top level", errors)

    track_ids, step_ids = {}, {}
    for n, (label, track) in enumerate(rows(state, "tracks", "track", "", errors), 1):
        lacks(track, TRACK, label, errors)
        counted(track_ids, track, "track", f"track {n}", errors)
        if isinstance(track.get("plan"), dict):
            linked(track["plan"], f"the plan of {label}", errors)
        elif "plan" in track:
            errors.append(f"{label} has a plan that is not an object")
        for step_label, step in rows(track, "steps", "step", label, errors):
            lacks(step, STEP, step_label, errors)
            counted(step_ids, step, "step", label, errors)
            if "state" in step and step["state"] not in STATES:
                errors.append(f"{step_label} has an unknown state: {q(step['state'])}")
            linked(step, step_label, errors)

    for label, item in rows(state, "links", "link", "", errors):
        lacks(item, LINK, label, errors)
        if "step" in item:
            known(item["step"], step_ids, "step", label, "step", errors)
        for n, step_id in enumerate(item["waits"] if isinstance(item.get("waits"), list) else [], 1):
            known(step_id, step_ids, "step", label, f"waits[{n}]", errors)
        if "waits" in item and not isinstance(item["waits"], list):
            errors.append(f"{label} has waits that are not a list")
        if "also" in item and not isinstance(item["also"], str):
            errors.append(f"{label} has an also that is not a string")

    for label, item in rows(state, "now", "now item", "", errors):
        lacks(item, ("track", "text"), label, errors)
        if "track" in item:
            known(item["track"], track_ids, "track", label, "track", errors)
        linked(item, label, errors)

    for label, item in rows(state, "questions", "question", "", errors):
        lacks(item, ("text",), label, errors)
        linked(item, label, errors)
    return errors


def main() -> int:
    if len(sys.argv) != 2:
        sys.exit("usage: python check_state.py <path>")
    try:
        with open(sys.argv[1], encoding="utf-8") as file:
            state = json.load(file)
    except (OSError, ValueError) as problem:
        errors = [f"cannot read {q(sys.argv[1])}: {q(str(problem))}"]
    else:
        errors = check(state)
    for error in errors:
        print(error)
    return 1 if errors else 0


if __name__ == "__main__":
    sys.exit(main())
