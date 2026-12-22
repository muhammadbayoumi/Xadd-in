"""Compose #1132 step 3's pictures for its owner page: one image per state and theme, its two sizes side by side.

    python -I compose.py --capture <folder> --capture-b <folder> --capture-c <folder> --capture-before <folder> --out shots

Every picture comes from a gallery capture (mbi.gallery --capture) of the mock branch mock/1132-step3-columns, read
through its capture.json: a picture that is not "captured" and "settled" stops the run, and so do two captures at
different display scales. --capture holds every "-1132-" state with Q1's option A, the recommended one; --capture-b and
--capture-c hold the Settings page's Drawing sheet rows and Design and code with options B and C (MBIX_Q1). Each image is the 1100x640
picture with the 600x400 one beside it, scaled by its theme's SCALE and saved as WebP; the full-size captures stay where
they were taken. It writes shots.json, which names, for each image, the capture files it was made of, their sizes, the
scale the capture ran at and Q1's option, for build.py.
"""
from __future__ import annotations

import argparse
import json
import pathlib
import sys

from PIL import Image, ImageDraw, ImageFont

# The owner chooses from Clay light's pictures, so they keep three quarters of the capture's pixels. Clay dark is there
# to be checked, at half.
SCALE = {"clay-light": 0.75}
SCALE_ELSE = 0.5
GAP = 24
PAD = 12
BACKDROP = (222, 222, 222)
SIZES = ("1100x640", "600x400")

# The gallery's "-1132-" states (tools/gallery/RebarXScenarios.cs on the mock branch, Mock1132), in the page's order.
STATES = [
    "settings-new-design", "settings-new-detailing", "settings-new-sheet",
    "settings-blank-design", "settings-blank-detailing", "settings-blank-sheet",
    "settings-problems-top", "settings-problems-design", "settings-problems-detailing", "settings-problems-sheet",
    "pile-types", "pile-types-problems", "piles",
    # Round 2 (#1132 -7958658008): a workbook made before #1132, the editor open, the read in progress.
    "old-top", "old-design", "old-pile-types", "settings-editing", "settings-loading",
    "settings-sheet-filled", "settings-notes-editing", "old-piles",
    # Round 4 (#1132 stage 5 round 3, F1, F3): a named project's Design and code, from #1534's first row.
    "settings-filled-design",
    # Round 5 (#1132 stage 5 round 4, R4-1): a pick other than a list's first, and a refused title.
    "settings-picked-detailing", "settings-picked-sheet", "settings-refused-sheet", "settings-new-top",
]
# The marked states, Clay light only: numbered markers for the reference sheet.
MARKED = ["marked-settings-top", "marked-settings-design", "marked-settings-detailing", "marked-settings-sheet",
          "marked-settings-problems", "marked-pile-types", "marked-piles"]
# #1504's before: the same problems states with today's column fit (MBIX_1504=before).
BEFORE = ["settings-problems-top", "settings-problems-design"]
# Q1's options B and C: the Drawing sheet's rows, blank, as option A's settings-blank-sheet shows them.
# Round 4 (#1132 stage 5 round 3, F1): each option's Drawing sheet rows and its Design and code.
# Round 5 (#1132 stage 5 round 4, R4-1): each option's other title picked, and a title it refuses.
Q1_STATES = ["settings-blank-sheet", "settings-new-design", "settings-new-top", "settings-picked-sheet", "settings-refused-sheet"]


def read_captures(folder):
    folder = pathlib.Path(folder)
    log = json.loads((folder / "capture.json").read_text(encoding="utf-8"))
    scales = {m["scalePercent"] for m in log["monitors"] if m.get("primary")}
    pictures = {}
    for record in log["scenarios"]:
        if record["result"] != "captured" or not record["settled"]:
            raise SystemExit("not settled: " + record["file"])
        pictures[(record["state"], record["size"])] = (folder / record["file"], record)
    return pictures, scales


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
    parser.add_argument("--capture", required=True)
    parser.add_argument("--capture-b", required=True)
    parser.add_argument("--capture-c", required=True)
    parser.add_argument("--capture-before", required=True)
    parser.add_argument("--out", required=True)
    args = parser.parse_args(argv)
    runs = {"A": read_captures(args.capture), "B": read_captures(args.capture_b), "C": read_captures(args.capture_c),
            "before": read_captures(args.capture_before)}
    scales = set().union(*(s for _, s in runs.values()))
    if len(scales) != 1:
        raise SystemExit("the captures ran at more than one scale: %r" % sorted(scales))
    scale = scales.pop()
    wanted = [("A", theme, state) for state in STATES for theme in ("clay-light", "clay-dark")]
    wanted += [("A", "clay-light", state) for state in MARKED]
    wanted += [(q, theme, state) for q in ("B", "C") for state in Q1_STATES for theme in ("clay-light", "clay-dark")]
    wanted += [("before", theme, state) for state in BEFORE for theme in ("clay-light", "clay-dark")]
    out = pathlib.Path(args.out)
    out.mkdir(parents=True, exist_ok=True)
    made = {}
    for q1, theme, state in wanted:
        pictures = runs[q1][0]
        full = theme + "-1132-" + state
        parts = []
        for size in SIZES:
            key = (full, size)
            if key not in pictures:
                raise SystemExit("no capture of %s at %s (Q1 %s)" % (full, size, q1))
            parts.append(pictures[key])
        images = [Image.open(path) for path, _ in parts]
        labels = ["%s logical px at %d %%" % (size.replace("x", " \u00d7 "), scale) for size in SIZES]
        name = theme + "-" + state + ("" if q1 == "A" else "-before" if q1 == "before" else "-q1" + q1.lower()) + ".webp"
        factor = SCALE.get(theme, SCALE_ELSE)
        composed = compose(images[0], images[1], labels, factor)
        composed.save(out / name, "WEBP", quality=78, method=6)
        made[name] = {
            "theme": theme, "state": state, "q1": q1, "scale": scale, "composedAt": factor,
            "width": composed.width, "height": composed.height,
            "from": [{"file": path.name, "size": record["size"], "markers": record.get("markers", 0)} for path, record in parts],
        }
    (out / "shots.json").write_text(json.dumps(made, indent=1, ensure_ascii=False), encoding="utf-8")
    total = sum((out / n).stat().st_size for n in made)
    print("%d images, %.1f MB, at %d %%" % (len(made), total / 1e6, scale))


if __name__ == "__main__":
    main(sys.argv[1:])
