"""Settings record: every row's cells, measured on a light capture.

usage: python -I -X utf8 rec.py <capture folder> <file> [x for row lines] [y for column lines ...]
Prints the record's vertical lines at each y given, its row lines down x, then each row's cells: ink box, insets from
the cell's lines, the darkest pixel, and the count of exact token pixels.
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import m  # noqa: E402

F = sys.argv[2]
im, px = m.load(F)
W, H = im.size
xrow = int(sys.argv[3]) if len(sys.argv) > 3 else 545
ys = [int(a) for a in sys.argv[4:]]

LINE = {"#D9D8D5", "#A0A0A0", "#E5E5E5"}
TOK = {
    "fg #141413": (0x14, 0x14, 0x13),
    "muted #3D3D3A": (0x3D, 0x3D, 0x3A),
    "tert #73726C": (0x73, 0x72, 0x6C),
    "black #000000": (0, 0, 0),
    "destr600 #7F2C28": (0x7F, 0x2C, 0x28),
}

for y in ys:
    print("vertical lines at y=%d:" % y, [x for x in range(520, W - 60) if m.hx(px[x, y]) in LINE])

# Row lines: runs of a line colour down the column x.
runs = m.runs_y(px, xrow, 100, H - 80)
hl = [r for r in runs if r[2] in LINE and r[1] - r[0] <= 1]
print("row lines down x=%d:" % xrow, [(r[0], r[2]) for r in hl])


def cells(cols, rowlines, names=None):
    """cols: the column lines (x); rowlines: the row lines (y), each row between two."""
    for i, (top, bottom) in enumerate(zip(rowlines, rowlines[1:])):
        label = names[i] if names and i < len(names) else "row %d-%d" % (top, bottom)
        print(label, "(rows %d-%d, pitch %d)" % (top + 1, bottom - 1, bottom - top))
        for left, right in zip(cols, cols[1:]):
            box = (left + 1, top + 1, right - 1, bottom - 1)
            res = m.ink(px, box)
            if res is None:
                print("   col %d-%d: blank, fill %s" % (left, right, m.hx(m.fill_of(px, box))))
                continue
            (ix0, iy0, ix1, iy1), dark, fill = res
            counts = {k: m.exact(px, box, v) for k, v in TOK.items()}
            counts = {k: v for k, v in counts.items() if v}
            print("   col %d-%d: ink x %d-%d y %d-%d | from left line %d, right line - last ink %d | top line to ink top %d, ink bottom to bottom line %d | darkest %s | fill %s | exact %s" % (
                left, right, ix0, ix1, iy0, iy1, ix0 - left, right - ix1, iy0 - top, bottom - iy1, m.hx(dark[0]), m.hx(fill), counts))


if os.environ.get("CELLS"):
    cols = [int(a) for a in os.environ["CELLS"].split(",")]
    rl = [int(a) for a in os.environ["ROWS"].split(",")]
    names = os.environ.get("NAMES", "").split("|") if os.environ.get("NAMES") else None
    cells(cols, rl, names)
