"""#1132 step 3's page: the record's columns in the captures, measured, for build.py.

    python -I measure.py --capture <A> --capture-b <B> --capture-c <C> --out measure.json

Round 4 (#1132 stage 5 round 3, F1). For Design and code at both sizes, under Q1's options A, B and C (the state
settings-new-design) and with a project named (A's settings-filled-design), it writes the x of the record's vertical
gridlines in the Clay light capture, in the capture's own pixels: the left edge, then the lines after Column, Value and
Unit, then the right edge. A gridline is a column of pixels in the record's gridline colour over most of the record's
height. build.py takes each column's width from them and states only what follows.

Round 5 (#1132 stage 5 round 4, R4-1): also Detailing with Ring distribution on its second choice (A's
settings-picked-detailing), and the Drawing sheet with each option's other title picked (settings-picked-sheet) and with
a title it refuses (settings-refused-sheet), so build.py can check that no pick and no refused value moves a column.
"""
import argparse
import json
import pathlib
import sys

from PIL import Image

# The colour the record's gridlines are drawn in, in Clay light, read from the captures.
GRID = (217, 216, 213)
SIZES = ("1100x640", "600x400")


def gridlines(png: pathlib.Path) -> list:
    image = Image.open(png).convert("RGB")
    width, height = image.size
    pixels = image.load()
    top, bottom = int(height * 0.25), int(height * 0.85)
    xs = [x for x in range(width) if sum(1 for y in range(top, bottom) if pixels[x, y] == GRID) > 0.6 * (bottom - top)]
    runs = []
    for x in xs:
        if runs and x - runs[-1][-1] <= 1:
            runs[-1].append(x)
        else:
            runs.append([x])
    lines = [run[0] for run in runs]
    if len(lines) != 5:
        raise SystemExit("%s: %d gridlines, not 5: %r" % (png.name, len(lines), lines))
    return lines


def main(argv):
    parser = argparse.ArgumentParser()
    for name in ("--capture", "--capture-b", "--capture-c", "--out"):
        parser.add_argument(name, required=True)
    args = parser.parse_args(argv)
    sources = {"A": (args.capture, "settings-new-design"), "B": (args.capture_b, "settings-new-design"),
               "C": (args.capture_c, "settings-new-design"), "A-named": (args.capture, "settings-filled-design")}
    # Round 5 (#1132 stage 5 round 4, R4-1): a pick other than a list's first, and a refused title, under each option.
    sources["A-picked-detailing"] = (args.capture, "settings-picked-detailing")
    for key, folder in (("A", args.capture), ("B", args.capture_b), ("C", args.capture_c)):
        sources[key + "-picked"] = (folder, "settings-picked-sheet")
        sources[key + "-refused"] = (folder, "settings-refused-sheet")
    states = {}
    for key, (folder, state) in sources.items():
        states[key] = {size: gridlines(pathlib.Path(folder) / ("RebarX-clay-light-1132-%s-%s.png" % (state, size)))
                       for size in SIZES}
    pathlib.Path(args.out).write_text(json.dumps({"grid": GRID, "states": states}, indent=1), encoding="utf-8")
    for key in states:
        print(key, states[key])


if __name__ == "__main__":
    main(sys.argv[1:])
