"""The contrast of each piece of Cage's type line on the line's ground, in each pack the window pins (#1299 part c, stage 5
round 6's stage 4): read from the pack tokens the window draws with, as the row and the tables compute their colours.

- the ground: the pack's background (ChoiceRowColours.Background, the grid's Background);
- a typed value: foreground laid over the ground (TableEditorColours.Foreground, round 6 reviewer 1's N1);
- the words, the separators and the dash: muted-foreground laid over the ground (ChoiceRowColours.Words);
- a derived value: muted-foreground (TableEditorColours' derived look);
- an inherited value and its mark: tertiary-foreground (TableEditorColours' inherited look).
WCAG 2.2's ratio, as PackColours.ContrastRatio computes it. A contrast theme draws them all in WindowText on Window, the
system's own pair, so it is not computed here.

Usage: python -I 1299c-line-contrast.py <OxygenTokens.g.cs> <out.txt>
"""
import io
import re
import sys

sys.stdout.reconfigure(encoding="utf-8")
src, out = sys.argv[1], sys.argv[2]
text = io.open(src, encoding="utf-8").read()


def rgba(v):
    return ((v >> 16) & 255, (v >> 8) & 255, v & 255, (v >> 24) & 255)


def over(under, c):
    r, g, b, a = c
    if a == 255:
        return (r, g, b)
    f = a / 255.0
    return tuple(int(round(x * f + u * (1 - f))) for x, u in zip((r, g, b), under))


def lin(v):
    v /= 255.0
    return v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4


def lum(c):
    return 0.2126 * lin(c[0]) + 0.7152 * lin(c[1]) + 0.0722 * lin(c[2])


def ratio(a, b):
    la, lb = lum(a), lum(b)
    return (max(la, lb) + 0.05) / (min(la, lb) + 0.05)


def hexc(c):
    return "#%02X%02X%02X" % c


lines = ["# Cage's type line on its ground, per pack, from the pack tokens (" + src.replace("\\", "/").split("/platform/")[-1]
         + "); WCAG 2.2 ratios, 4.5:1 needed for text"]
for m in re.finditer(r'new Pack\(\s*"([a-z.]+)".*?new ThemeColors\((.*?)\)', text, re.S):
    pack, body = m.group(1), m.group(2)
    tok = {k: int(v, 16) for k, v in re.findall(r"(\w+): 0x([0-9A-F]{8})", body)}
    bg = over((255, 255, 255), rgba(tok["background"]))
    rows = [("typed value (foreground)", over(bg, rgba(tok["foreground"]))),
            ("words, separators, dash (muted-foreground)", over(bg, rgba(tok["mutedForeground"]))),
            ("derived value (muted-foreground)", over(bg, rgba(tok["mutedForeground"]))),
            ("inherited value and mark (tertiary-foreground)", over(bg, rgba(tok["tertiaryForeground"])))]
    for name, c in rows:
        lines.append("%s: %s %s on %s = %.2f:1" % (pack, name, hexc(c), hexc(bg), ratio(c, bg)))
io.open(out, "w", encoding="utf-8", newline="\n").write("\n".join(lines) + "\n")
print("\n".join(lines))
