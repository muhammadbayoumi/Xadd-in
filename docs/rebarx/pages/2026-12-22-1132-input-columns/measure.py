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

Round 6 (#1132 stage 5 round 5, R5-2): Q1's line counts and B's cut Sources were typed on the page; now they are measured.
- A row is a band between two horizontal gridlines with the column lines drawn down it: a heading between two sections
  has none, and neither has a grid's header. A grid's first row starts at its header's lower edge, which Windows draws
  in its own grey, so that edge counts as a gridline. A band less than ROW tall is a row cut by the view's edge, and is
  left out.
- "titles": in each option's Drawing sheet states (blank, picked, refused), the tallest row of the last section in view,
  which is Drawing sheet's, and the lines of text in its Value and its Unit. In these states no other row of Drawing
  sheet is taller than one line, so a row of more than one line is the Test pile title's.
- "cuts": in Design and code from its top (settings-new-top) and at its new rows (settings-new-design), the top of each
  row whose Source is cut: its text ends in DataGridView's ellipsis, three dots on the baseline, so the last 9 px of its
  ink stand no more than 4 px tall, where a letter or a digit stands taller. build.py compares the options row by row.
- Where every row of Drawing sheet in view is one line, the tallest row is any of them; the one picked is the first that
  holds the most lines in Unit, and its counts stand for every row's.
"""
import argparse
import json
import pathlib
import sys

from PIL import Image

# The colour the record's gridlines are drawn in, in Clay light, read from the captures.
GRID = (217, 216, 213)
# The colour Windows draws a grid header's edges in, read from the captures.
HEADER_EDGE = (160, 160, 160)
# A row of one line is 42 px tall at 150 %; a band shorter than this is a row the view cuts.
ROW = 30
SIZES = ("1100x640", "600x400")
# DataGridView ends a cut text with an ellipsis: three dots on the baseline. Capture pixels at 150 %.
DOTS_WIDTH, DOTS_HEIGHT = 9, 4
# Ink: darker than the cell's own ground by this much in luminance (text is drawn at 4.5:1 or more; gridlines are not).
INK = 60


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


def luminance(rgb) -> float:
    return 0.299 * rgb[0] + 0.587 * rgb[1] + 0.114 * rgb[2]


def rows(png: pathlib.Path) -> tuple:
    """The record's rows in view, top to bottom: (top, bottom) between horizontal gridlines, and the vertical gridlines."""
    image = Image.open(png).convert("RGB")
    pixels = image.load()
    width, height = image.size
    lines = gridlines(png)
    left, right = lines[0] + 2, lines[1] - 2
    ys = [y for y in range(height)
          if any(sum(1 for x in range(left, right) if pixels[x, y] == edge) > 0.9 * (right - left) for edge in (GRID, HEADER_EDGE))]
    edges = []
    for y in ys:
        if edges and y - edges[-1][-1] <= 1:
            edges[-1].append(y)
        else:
            edges.append([y])
    tops = [run[-1] for run in edges]
    bands = []
    for top, bottom in zip(tops, tops[1:]):
        inside = range(top + 2, bottom - 1)
        if bottom - top >= ROW and all(sum(1 for y in inside if pixels[x, y] == GRID) > 0.9 * len(inside) for x in lines[1:4]):
            bands.append((top, bottom))
    return image, pixels, lines, bands


def text_lines(pixels, x0: int, x1: int, top: int, bottom: int) -> int:
    """Lines of text in a cell: runs of pixel rows that hold ink, apart by at least one row with none."""
    ground = luminance(pixels[x0 + 1, top + 3])
    inked = [any(luminance(pixels[x, y]) < ground - INK for x in range(x0 + 3, x1 - 2)) for y in range(top + 2, bottom - 1)]
    count, previous = 0, False
    for row in inked:
        if row and not previous:
            count += 1
        previous = row
    return count


def last_ink(pixels, x0: int, x1: int, top: int, bottom: int) -> int:
    """The rightmost x that holds ink in a cell, or -1."""
    ground = luminance(pixels[x0 + 1, top + 3])
    for x in range(x1 - 2, x0 + 2, -1):
        if any(luminance(pixels[x, y]) < ground - INK for y in range(top + 3, bottom - 2)):
            return x
    return -1


def title_row(png: pathlib.Path) -> dict:
    _, pixels, lines, bands = rows(png)
    # The last section in view: the bands that touch, counted back from the last.
    section = [bands[-1]]
    for band in reversed(bands[:-1]):
        if section[0][0] - band[1] > 3:
            break
        section.insert(0, band)
    tallest = max(bottom - top for top, bottom in section)
    tall = [band for band in section if band[1] - band[0] >= tallest - 2]
    top, bottom = max(tall, key=lambda band: text_lines(pixels, lines[2], lines[3], *band))
    return {"row": bottom - top, "value": text_lines(pixels, lines[1], lines[2], top, bottom),
            "unit": text_lines(pixels, lines[2], lines[3], top, bottom)}


def ends_in_dots(pixels, x0: int, x1: int, top: int, bottom: int) -> bool:
    """Whether a cell's text ends in an ellipsis: its last DOTS_WIDTH px of ink no taller than DOTS_HEIGHT."""
    end = last_ink(pixels, x0, x1, top, bottom)
    if end < 0:
        return False
    ground = luminance(pixels[x0 + 1, top + 3])
    ys = [y for x in range(end - DOTS_WIDTH + 1, end + 1) for y in range(top + 3, bottom - 2)
          if luminance(pixels[x, y]) < ground - INK]
    return max(ys) - min(ys) <= DOTS_HEIGHT


def cut_sources(png: pathlib.Path) -> dict:
    _, pixels, lines, bands = rows(png)
    cut = [top for top, bottom in bands if ends_in_dots(pixels, lines[3], lines[4], top, bottom)]
    return {"rows": [top for top, _ in bands], "cut": cut}


def main(argv):
    parser = argparse.ArgumentParser()
    for name in ("--capture", "--capture-b", "--capture-c", "--out"):
        parser.add_argument(name, required=True)
    args = parser.parse_args(argv)
    folders = {"A": args.capture, "B": args.capture_b, "C": args.capture_c}

    def png(folder, state, size):
        return pathlib.Path(folder) / ("RebarX-clay-light-1132-%s-%s.png" % (state, size))

    sources = {"A": (args.capture, "settings-new-design"), "B": (args.capture_b, "settings-new-design"),
               "C": (args.capture_c, "settings-new-design"), "A-named": (args.capture, "settings-filled-design")}
    # Round 5 (#1132 stage 5 round 4, R4-1): a pick other than a list's first, and a refused title, under each option.
    sources["A-picked-detailing"] = (args.capture, "settings-picked-detailing")
    for key, folder in folders.items():
        sources[key + "-picked"] = (folder, "settings-picked-sheet")
        sources[key + "-refused"] = (folder, "settings-refused-sheet")
        # Round 6 (R5-5): Design and code from its top.
        sources[key + "-top"] = (folder, "settings-new-top")
    states = {key: {size: gridlines(png(folder, state, size)) for size in SIZES} for key, (folder, state) in sources.items()}
    # Round 6 (R5-2): the title row's lines, and the cut Sources.
    titles = {"%s-%s" % (key, state): {size: title_row(png(folder, "settings-" + state, size)) for size in SIZES}
              for key, folder in folders.items() for state in ("blank-sheet", "picked-sheet", "refused-sheet")}
    cuts = {"%s-%s" % (key, state): {size: cut_sources(png(folder, "settings-new-" + state, size)) for size in SIZES}
            for key, folder in folders.items() for state in ("top", "design")}
    pathlib.Path(args.out).write_text(json.dumps({"grid": GRID, "states": states, "titles": titles, "cuts": cuts}, indent=1),
                                      encoding="utf-8")
    for key in states:
        print(key, states[key])
    for key in titles:
        print(key, titles[key])
    for key in cuts:
        print(key, {size: (len(value["rows"]), value["cut"]) for size, value in cuts[key].items()})


if __name__ == "__main__":
    main(sys.argv[1:])
