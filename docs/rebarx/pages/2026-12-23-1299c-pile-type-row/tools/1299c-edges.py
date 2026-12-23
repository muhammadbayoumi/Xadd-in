"""Must fix 2's check: read the drawn edges of looks A and B from the pictures and compare them with the tokens.

For each theme, A's group edge is read at the top, bottom and left of the group, away from the rounded corners
(x 700 and 742 for the top and bottom; for the left, the first edge to the left of x 700 at y 141), and B's raised
choice's edge the same way (x 648, and the first edge to the left of it at y 141). An edge passes when every pixel of
the run is the token's own colour, so its contrast is the token's own. Until round 8 the left was the first edge to the
right of x 625; round 8's label, at 12.5 DIP, moves A's group to x 623, so the left is now found from inside."""
import json
import pathlib
import sys

from PIL import Image

TOKENS = {  # from 1299c-row-contrast.json (OxygenTokens.g.cs): A's input, B's border-control-hover
    "clay-light": {"a": "#8C8B89", "b": "#73726C"},
    "clay-dark": {"a": "#706F69", "b": "#9C9A92"},
    "mint-light": {"a": "#808080", "b": "#696969"},
    "mint-dark": {"a": "#6B6C6B", "b": "#989A99"},
}


def hexc(c):
    return "#%02X%02X%02X" % c


def runs(px):
    out = []
    for c in px:
        if out and out[-1][0] == c:
            out[-1][1] += 1
        else:
            out.append([c, 1])
    return [(hexc(c), n) for c, n in out]


def edge_runs(r, token):
    return [n for c, n in r if c == token]


folder = pathlib.Path(sys.argv[1])
out = {}
for theme, tokens in TOKENS.items():
    out[theme] = {}
    for look, cols in (("a", (700, 742)), ("b", (648,))):
        im = Image.open(folder / f"RebarX-{theme}-row-{look}-three-types-1100x640.png").convert("RGB")
        token = tokens[look]
        widths = []
        for x in cols:
            r = runs([im.getpixel((x, y)) for y in range(112, 172)])
            widths += edge_runs(r, token)
        r = runs([im.getpixel((x, 141)) for x in range(cols[0], 560, -1)])
        widths += edge_runs(r, token)[:1]
        out[theme][look] = {"token": token, "edge widths (px)": widths}
        print(theme, look, token, widths)
pathlib.Path(sys.argv[2]).write_text(json.dumps(out, indent=1), encoding="utf-8")
