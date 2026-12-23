"""Compose #1438's pictures for its owner page: one image per state and theme, its two sizes side by side.

    python -I compose.py --capture <folder> [--capture <folder> ...] --out shots

Every picture comes from a gallery capture (mbi.gallery --capture), read through its capture.json: a picture that
is not "captured" and "settled" stops the run. A later --capture folder replaces an earlier one's picture of the same
state. Each image is the 1100x640 picture with the 600x400 one beside it, scaled by its theme's SCALE and saved as WebP;
the full-size captures stay where they were taken. It writes shots.json, which names, for each image, the capture files
it was made of, their sizes and the scale the capture ran at, for build.py.
"""
from __future__ import annotations

import argparse
import json
import pathlib
import sys

from PIL import Image, ImageDraw, ImageFont

# The owner chooses from Clay light's pictures, so they keep three quarters of the capture's pixels: a word in them is
# drawn about as large as in the window itself. The other themes are there to be checked, at half.
SCALE = {"clay-light": 0.75}
SCALE_ELSE = 0.5
GAP = 24
PAD = 12
BACKDROP = (222, 222, 222)
SIZES = ("1100x640", "600x400")

# The states are the gallery's "-issues" scenarios (tools/gallery/RebarXScenarios.cs, Issues): "list" is the bare
# "-issues" state, every other one is "-issues-<state>". The q states and the marked ones are the mock-up's only.
LOOKS = ["list", "empty", "long", "checking", "failed", "failed-none", "press", "press-expanded", "gone", "many", "counts",
         "today-failed", "failed-values", "q1b", "q1b-detail", "q1c", "q1c-wide", "q2b", "q2c", "q2d", "q3b", "q3b-counts", "q3c", "q3c-stock",
         "q4b", "native", "native-focused", "hover", "q6b"]
# Round 2's behaviour states, drawn in Clay light only: what they show does not change with the look.
BEHAVIOUR = ["note-edit", "note-hidden", "press-keyless", "no-answer", "thousand", "tick", "tick-fixed", "tick-none", "saved",
             "keys", "keys-shift-tab", "keys-enter", "keys-space", "keys-check-again", "many-edit",
             # Round 4's asks (round 5): the note's x from the keys, tables never read, the two notes from real edits.
             "keys-no-answer-x", "never-read", "note-hidden-real", "cage-note",
             # Round 8: concept v26's difference 8, its two options (the UI lane's read, #1599 -7975100398).
             "d8a", "d8b"]
MARKED = ["marked", "empty-marked", "checking-marked", "failed-marked"]
# The tab's own states in the other themes the window draws, to be checked.
OWN = ["list", "empty", "long", "checking", "failed", "failed-none", "failed-values", "native", "native-focused", "today-failed", "q2c", "q2d", "hover", "q6b"]
# The focused row's ring in the contrast theme (round 3, A M2).
CONTRAST_ONLY = ["tick", "tick-fixed"]
OTHERS = ["mint-light", "mint-dark", "contrast"]


def wanted():
    for state in LOOKS:
        for theme in ("clay-light", "clay-dark"):
            yield theme, state
    for state in BEHAVIOUR + MARKED:
        yield "clay-light", state
    for theme in OTHERS:
        for state in OWN:
            yield theme, state
    for state in CONTRAST_ONLY:
        yield "contrast", state


def capture_state(theme: str, state: str) -> str:
    return theme + "-issues" + ("" if state == "list" else "-" + state)


def read_captures(folders):
    pictures, scales = {}, set()
    for folder in folders:
        folder = pathlib.Path(folder)
        log = json.loads((folder / "capture.json").read_text(encoding="utf-8"))
        for monitor in log["monitors"]:
            if monitor.get("primary"):
                scales.add(monitor["scalePercent"])
        for record in log["scenarios"]:
            key = (record["state"], record["size"])
            # A picture that did not settle is never used, and it hides an earlier folder's picture of the same state, so
            # a state the page wants stops the run in main (round 4: thousand-edit's 600x400 did not settle).
            if record["result"] != "captured" or not record["settled"]:
                pictures.pop(key, None)
                continue
            pictures[key] = (folder / record["file"], record)
    if len(scales) != 1:
        raise SystemExit("the captures ran at more than one scale: %r" % sorted(scales))
    return pictures, scales.pop()


def compose(left: Image.Image, right: Image.Image, labels, scale: float) -> Image.Image:
    font = ImageFont.truetype("C:/Windows/Fonts/segoeui.ttf", 26)
    label_h = 40
    w = PAD + left.width + GAP + right.width + PAD
    h = PAD + label_h + max(left.height, right.height) + PAD
    sheet = Image.new("RGB", (w, h), BACKDROP)
    draw = ImageDraw.Draw(sheet)
    draw.text((PAD + 6, PAD), labels[0], fill=(60, 60, 60), font=font)
    draw.text((PAD + left.width + GAP + 6, PAD), labels[1], fill=(60, 60, 60), font=font)
    sheet.paste(left.convert("RGB"), (PAD, PAD + label_h))
    sheet.paste(right.convert("RGB"), (PAD + left.width + GAP, PAD + label_h))
    return sheet.resize((round(w * scale), round(h * scale)), Image.LANCZOS)


def main(argv):
    parser = argparse.ArgumentParser()
    parser.add_argument("--capture", action="append", required=True)
    parser.add_argument("--out", required=True)
    args = parser.parse_args(argv)
    pictures, scale = read_captures(args.capture)
    out = pathlib.Path(args.out)
    out.mkdir(parents=True, exist_ok=True)
    made = {}
    for theme, state in wanted():
        full = capture_state(theme, state)
        parts = []
        for size in SIZES:
            key = (full, size)
            if key not in pictures:
                raise SystemExit("no capture of %s at %s" % (full, size))
            parts.append(pictures[key])
        images = [Image.open(path) for path, _ in parts]
        labels = ["%s logical px at %d %%" % (size.replace("x", " \u00d7 "), scale) for size in SIZES]
        name = theme + "-" + state + ".webp"
        factor = SCALE.get(theme, SCALE_ELSE)
        composed = compose(images[0], images[1], labels, factor)
        composed.save(out / name, "WEBP", quality=78, method=6)
        made[name] = {
            "theme": theme, "state": state, "scale": scale, "composedAt": factor, "width": composed.width, "height": composed.height,
            "from": [{"file": path.name, "folder": path.parent.name, "size": record["size"], "markers": record.get("markers", 0)}
                     for path, record in parts],
        }
    (out / "shots.json").write_text(json.dumps(made, indent=1, ensure_ascii=False), encoding="utf-8")
    total = sum((out / n).stat().st_size for n in made)
    print("%d images, %.1f MB, at %d %%" % (len(made), total / 1e6, scale))


if __name__ == "__main__":
    main(sys.argv[1:])
