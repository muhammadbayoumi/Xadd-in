"""#1377 task 3's pictures: one image per state and theme, the builds in rows, the two sizes side by side. A copy of task 2's
(../task2/compose.py), with task 3's TableEditor states.

    python -I compose.py --capture <main> --capture <main with #1665> --builds builds.json --states states.txt --out shots

Every picture comes from a gallery capture (mbi.gallery --capture, after capture_patch.py), read through its
capture.json: a picture that is not "captured" and "settled" stops the run, and so do captures taken at more than
one display scale or holding different states. builds.json names each row: its label and the tree it was built
from, main's commit and the PR heads merged into it. Each image keeps its theme's share of the capture's pixels (Clay light three quarters, as #1377's stage-6 page
did, Clay dark half) and is saved as WebP. shots.json names, for each image, the capture files it was made of.
"""
from __future__ import annotations

import argparse
import json
import pathlib
import sys

from PIL import Image, ImageDraw, ImageFont

SCALE = {"clay-light": 0.75, "clay-dark": 0.5}
GAP = 24
PAD = 12
LABEL = 40
BACKDROP = (222, 222, 222)
INK = (60, 60, 60)
# The TableEditor scenarios' states, as tools/gallery/TableEditorScenarios.cs names them, and the short name each
# image takes.
EDITOR = {
    "Piles, normal list": "editor-piles",
    "Longitudinal zones, From and To derived": "editor-zones",
    "Pile types, italic Cover and Pile count": "editor-pile-types",
}


def name_of(state: str):
    for theme in SCALE:
        if state.startswith(theme + "-"):
            return theme, state[len(theme) + 1:]
        if state.endswith(", " + theme):
            return theme, EDITOR[state[: -len(theme) - 2]]
    raise SystemExit("no theme in the state: " + state)


def read(folder: pathlib.Path):
    log = json.loads((folder / "capture.json").read_text(encoding="utf-8"))
    scales = {m["scalePercent"] for m in log["monitors"] if m.get("primary")}
    pictures = {}
    for record in log["scenarios"]:
        if record["result"] != "captured" or not record["settled"]:
            raise SystemExit("not settled: %s / %s" % (folder.name, record["file"]))
        pictures[(record["state"], record["size"])] = record
    return pictures, scales


def width_of(size: str) -> int:
    return int(size.split("x")[0])


def compose(rows, labels, sizes, scale_percent, factor):
    font = ImageFont.truetype("C:/Windows/Fonts/segoeui.ttf", 26)
    left_w = max(r[0].width for r in rows)
    right_w = max(r[1].width for r in rows)
    width = PAD + left_w + GAP + right_w + PAD
    height = PAD + sum(LABEL + max(a.height, b.height) for a, b in rows) + GAP * (len(rows) - 1) + PAD
    sheet = Image.new("RGB", (width, height), BACKDROP)
    draw = ImageDraw.Draw(sheet)
    y = PAD
    for (left, right), label in zip(rows, labels):
        draw.text((PAD + 6, y), "%s · %s at %d %%" % (label, sizes[0].replace("x", " × "), scale_percent), fill=INK, font=font)
        draw.text((PAD + left_w + GAP + 6, y), "%s at %d %%" % (sizes[1].replace("x", " × "), scale_percent), fill=INK, font=font)
        y += LABEL
        sheet.paste(left.convert("RGB"), (PAD, y))
        sheet.paste(right.convert("RGB"), (PAD + left_w + GAP, y))
        y += max(left.height, right.height) + GAP
    return sheet.resize((round(width * factor), round(height * factor)), Image.LANCZOS)


def main(argv):
    parser = argparse.ArgumentParser()
    parser.add_argument("--capture", action="append", required=True)
    parser.add_argument("--builds", required=True)
    parser.add_argument("--states", required=True)
    parser.add_argument("--out", required=True)
    args = parser.parse_args(argv)
    builds = json.loads(pathlib.Path(args.builds).read_text(encoding="utf-8"))
    folders = [pathlib.Path(c) for c in args.capture]
    if len(folders) != len(builds):
        raise SystemExit("one capture per build: %d captures, %d builds" % (len(folders), len(builds)))
    read_all = [read(f) for f in folders]
    scales = set().union(*(s for _, s in read_all))
    if len(scales) != 1:
        raise SystemExit("the captures ran at more than one scale: %r" % sorted(scales))
    scale_percent = scales.pop()
    keys = set(read_all[0][0])
    for pictures, _ in read_all[1:]:
        if set(pictures) != keys:
            raise SystemExit("the captures hold different states")
    states = [s.strip() for s in pathlib.Path(args.states).read_text(encoding="utf-8").splitlines() if s.strip()]
    out = pathlib.Path(args.out)
    out.mkdir(parents=True, exist_ok=True)
    made = {}
    for state in states:
        theme, short = name_of(state)
        sizes = sorted((size for s, size in keys if s == state), key=width_of, reverse=True)
        if len(sizes) != 2:
            raise SystemExit("%s: %d sizes captured, 2 wanted" % (state, len(sizes)))
        rows, sources = [], []
        for folder, (pictures, _), build in zip(folders, read_all, builds):
            records = [pictures[(state, size)] for size in sizes]
            rows.append([Image.open(folder / r["file"]) for r in records])
            sources.append({"build": build["label"], "tree": build["tree"],
                            "files": [{"file": r["file"], "size": r["size"]} for r in records]})
        name = theme + "-" + short + ".webp"
        image = compose(rows, [b["label"] for b in builds], sizes, scale_percent, SCALE[theme])
        image.save(out / name, "WEBP", quality=78, method=6)
        made[name] = {"theme": theme, "state": state, "scale": scale_percent, "composedAt": SCALE[theme],
                      "width": image.width, "height": image.height, "from": sources}
    (out / "shots.json").write_text(json.dumps(made, indent=1, ensure_ascii=False) + "\n", encoding="utf-8")
    total = sum((out / n).stat().st_size for n in made)
    print("%d images, %.2f MB, at %d %%" % (len(made), total / 1e6, scale_percent))


if __name__ == "__main__":
    main(sys.argv[1:])
