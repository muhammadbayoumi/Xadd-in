"""#1132 step 3, round 6 (stage 5 round 5, R5-1): the contrast of the values' looks in Pile types, from the drawn pixels.

    python -I contrast.py <capture folder>

In Pile types at 1100 x 640: P1's Diameter (typed), Cover (inherited) and Pile count (derived), and the CSL tube counts
of P1 and P4 (derived: the mock's fallback). The cells are found by the grid's lines in Clay light, whose colour is the
record's GRID; the layout is the same in Clay dark, so the same cells are read there. The line above P1 is the header's,
drawn in another colour, so P1 is taken as tall as P2. Text is drawn with ClearType, so a stem's edges are coloured: the
text's colour is, of the pixels in Clay's warm greys (red at least green, green at least blue, red within 16 of blue), the
darkest in light and the lightest in dark: the core of a stem, drawn whole at 150 %. The cell's own colour is its most
common one. Contrast is WCAG 2's.
"""
import collections
import pathlib
import sys

from PIL import Image

GRID = (217, 216, 213)
# Pile types' cells between the lines found, from the left: the row header with Type (the line between them is drawn in
# the row header's own colour, so it is not found), the delete column, Diameter, Cover, Cage length, Pile count, Bottom
# cover, CSL tube count, Test pile.
CELLS = {"P1 Diameter (typed)": (1, 2), "P1 Cover (inherited)": (1, 3), "P1 Pile count (derived)": (1, 5),
         "P1 CSL tube count (derived)": (1, 7), "P4 CSL tube count (derived)": (4, 7)}


def runs(values):
    out = []
    for v in values:
        if out and v - out[-1][-1] <= 1:
            out[-1].append(v)
        else:
            out.append([v])
    return [r[0] for r in out]


def relative(c):
    def channel(v):
        v /= 255
        return v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4
    r, g, b = (channel(x) for x in c)
    return 0.2126 * r + 0.7152 * g + 0.0722 * b


def ratio(a, b):
    la, lb = sorted((relative(a), relative(b)), reverse=True)
    return (la + 0.05) / (lb + 0.05)


def main(folder):
    folder = pathlib.Path(folder)
    light = Image.open(folder / "RebarX-clay-light-1132-pile-types-1100x640.png").convert("RGB")
    w, h = light.size
    p = light.load()
    # The grid's lines: long runs of GRID down a column and across a row.
    xs = runs([x for x in range(w) if sum(1 for y in range(h) if p[x, y] == GRID) > 90])
    ys = runs([y for y in range(h) if sum(1 for x in range(w) if p[x, y] == GRID) > 400])
    print("vertical", xs)
    print("horizontal", ys)
    for theme in ("light", "dark"):
        image = Image.open(folder / ("RebarX-clay-%s-1132-pile-types-1100x640.png" % theme)).convert("RGB")
        q = image.load()
        bands = [(2 * ys[1] - ys[2], ys[1])] + list(zip(ys[1:], ys[2:]))
        for name, (row, column) in CELLS.items():
            x0, x1 = xs[column] + 2, xs[column + 1] - 1
            y0, y1 = bands[row - 1][0] + 2, bands[row - 1][1] - 1
            pixels = [q[x, y] for x in range(x0, x1) for y in range(y0, y1)]
            ground = collections.Counter(pixels).most_common(1)[0][0]
            grey = [c for c in pixels if c[0] >= c[1] >= c[2] and c[0] - c[2] <= 16 and c != ground]
            pick = min if theme == "light" else max
            ink = pick(grey, key=relative)
            print("%-5s %-26s ink %s on %s: %.2f:1" % (theme, name, ink, ground, ratio(ink, ground)))


if __name__ == "__main__":
    main(sys.argv[1])
