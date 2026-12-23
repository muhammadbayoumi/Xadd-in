"""Adds a typed value on the line (#1299 stage 5 round 6's return to stage 4, reviewer 1's N1) to the row's contrast file.

After round 6 the row draws a typed value on the line upright in the tables' text colour, foreground over the background
(TableEditorColours.Foreground, composed as TableEditorColours.From composes it, PackColours.Over on the background); the
words around the values keep the line's colour, muted-foreground (ChoiceRowColours.Words), whose pair the file already
holds. The packs are read from the generated C# (OxygenTokens.g.cs), as row_contrast_r6.py reads them; under a contrast
theme a typed value is Windows' WindowText on Window, which the file already holds for this machine as the words' pair.

Each existing row is kept as it is; the script first recomputes the line's pair, which must match the file's, so both
come from the same colours. Usage: python -I row_contrast_r7.py <OxygenTokens.g.cs> <row-contrast-r6.json> <out.json>
"""
import json
import re
import sys

src, base, out = sys.argv[1], sys.argv[2], sys.argv[3]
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


def colour(h):
    return (255, int(h[1:3], 16), int(h[3:5], 16), int(h[5:7], 16))


rows = json.load(open(base, encoding="utf-8"))
LINE = "label, note and line (muted-foreground) on the ground"
TYPED = "a typed value on the line (foreground) on the ground"
CT_WORDS = "words (WindowText) on Window"
CT_TYPED = "a typed value on the line (WindowText) on Window"
if any(r["pair"] in (TYPED, CT_TYPED) for r in rows):
    sys.exit("the file already holds a typed value on the line")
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
        pair(pid, look, TYPED, over(bg, v["foreground"]), bg, 4.5)
C = "contrast (this machine)"
had = [r for r in rows if r["theme"] == C and r["pair"] == CT_WORDS]
if len(had) != 1:
    sys.exit("contrast: the file has %d rows for its words pair" % len(had))
pair(C, "A", CT_TYPED, colour(had[0]["fg"]), colour(had[0]["bg"]), 4.5)
json.dump(rows + added, open(out, "w", encoding="utf-8"), indent=1)
for r in added:
    print("%-24s %s %-56s %s on %s  %5.2f  %s" % (r["theme"], r["look"], r["pair"], r["fg"], r["bg"], r["ratio"],
                                                 "ok" if r["passes"] else "FAILS %.1f" % r["needs"]))
