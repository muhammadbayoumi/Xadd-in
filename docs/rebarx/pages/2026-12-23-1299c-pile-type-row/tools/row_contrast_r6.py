"""Adds the line's value looks (#1377 Q1 A; #1299 stage 5 round 5's return to stage 4) to the row's contrast file.

The row draws the line in its words colour, muted-foreground over the background (ChoiceRowColours.Words); a typed value
upright in it, a derived one italic in TableEditorColours.DerivedText, an inherited one italic in InheritedText with its
«↓». Both are composed as TableEditorColours.From composes them (PackColours.Over on the background), from the packs in
the generated C# (OxygenTokens.g.cs), with row_contrast.py's own functions; under a contrast theme they are Windows'
WindowText and GrayText, this machine's read from the registry (HKCU\\Control Panel\\Colors), on Window.

Each existing row is kept as it is; the script first recomputes the line's pair, which must match the file's, so both
come from the same colours. Usage: python -I row_contrast_r6.py <OxygenTokens.g.cs> <row-contrast.json> <out.json>
                                     <GrayText r g b> <WindowText r g b> <Window r g b>
"""
import json
import re
import sys

src, base, out = sys.argv[1], sys.argv[2], sys.argv[3]
gray, wtext, window = [tuple(int(x) for x in sys.argv[i:i + 3]) for i in (4, 7, 10)]
text = open(src, encoding="utf-8").read()
packs = {}
for m in re.finditer(r'public static readonly Pack (\w+) = new Pack\(\s*"([\w.]+)".*?new ThemeColors\((.*?)\)\);', text, re.S):
    packs[m.group(2)] = {k: int(v, 16) for k, v in re.findall(r'(\w+):\s*0x([0-9A-Fa-f]{8})', m.group(3))}


def argb(v):
    return ((v >> 24) & 255, (v >> 16) & 255, (v >> 8) & 255, v & 255)


def over(under, top):
    a, r, g, b = argb(top) if isinstance(top, int) else top
    _, ur, ug, ub = argb(under) if isinstance(under, int) else under
    if a == 255:
        return (255, r, g, b)
    f = a / 255.0
    return (255, round(r * f + ur * (1 - f)), round(g * f + ug * (1 - f)), round(b * f + ub * (1 - f)))


def lin(c):
    c = c / 255.0
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def lum(c):
    return 0.2126 * lin(c[1]) + 0.7152 * lin(c[2]) + 0.0722 * lin(c[3])


def ratio(a, b):
    la, lb = lum(a), lum(b)
    return (max(la, lb) + 0.05) / (min(la, lb) + 0.05)


def hexs(c):
    return "#%02X%02X%02X" % (c[1], c[2], c[3])


rows = json.load(open(base, encoding="utf-8"))
LINE = "label, note and line (muted-foreground) on the ground"
DERIVED = "a derived value on the line (muted-foreground, italic) on the ground"
INHERITED = "an inherited value on the line (tertiary-foreground, italic, with its mark) on the ground"
if any(r["pair"] in (DERIVED, INHERITED) for r in rows):
    sys.exit("the file already holds the line's value looks")
added = []


def pair(theme, look, what, fg, bg, need):
    r = ratio(fg, bg)
    added.append({"theme": theme, "look": look, "pair": what, "fg": hexs(fg), "bg": hexs(bg), "ratio": round(r, 2),
                  "needs": need, "passes": r >= need})


for pid in ("clay.light", "clay.dark", "supabase.light", "supabase.dark"):
    v = packs[pid]
    bg = over((255, 0, 0, 0), v["background"])
    words = over(bg, v["mutedForeground"])
    for look in ("A", "B"):
        had = [r for r in rows if r["theme"] == pid and r["look"] == look and r["pair"] == LINE]
        if len(had) != 1 or had[0]["fg"] != hexs(words) or had[0]["bg"] != hexs(bg):
            sys.exit("%s %s: the file's line pair is not this script's colours: %s" % (pid, look, had))
        pair(pid, look, DERIVED, over(bg, v["mutedForeground"]), bg, 4.5)
        pair(pid, look, INHERITED, over(bg, v["tertiaryForeground"]), bg, 4.5)
C = "contrast (this machine)"
had = [r for r in rows if r["theme"] == C and r["pair"] == "words (WindowText) on Window"]
if len(had) != 1 or had[0]["fg"] != hexs((255,) + wtext) or had[0]["bg"] != hexs((255,) + window):
    sys.exit("contrast: the file's words pair is not this machine's WindowText on Window: %s" % had)
pair(C, "A", "a derived value on the line (WindowText, italic) on Window", (255,) + wtext, (255,) + window, 4.5)
pair(C, "A", "an inherited value on the line (GrayText, italic, with its mark) on Window", (255,) + gray, (255,) + window, 4.5)
json.dump(rows + added, open(out, "w", encoding="utf-8"), indent=1)
for r in added:
    print("%-24s %s %-86s %s on %s  %5.2f  %s" % (r["theme"], r["look"], r["pair"], r["fg"], r["bg"], r["ratio"],
                                                 "ok" if r["passes"] else "FAILS %.1f" % r["needs"]))
