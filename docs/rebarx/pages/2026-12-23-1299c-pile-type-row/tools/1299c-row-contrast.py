"""WCAG contrast of every pair Cage's pile-type row draws (#1299c, stage 4), per Oxygen pack and look.

Reads the packs from the generated C# (OxygenTokens.g.cs), composes each role over what it is drawn on as
ChoiceRowColours.From does (PackColours.Over), and prints a JSON list and a table. Thresholds: WCAG 2.2 1.4.3 (text,
4.5:1) and 1.4.11 (a component's boundary or state, and the focus indicator, 3:1).
"""
import json, re, sys

SRC = sys.argv[1]
text = open(SRC, encoding="utf-8").read()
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


RED = (255, 255, 0, 0)  # DataGridView's error glyph (error.bmp): its red circle; the «!» inside it is white
rows = []


def pair(theme, look, what, fg, bg, need):
    r = ratio(fg, bg)
    rows.append({"theme": theme, "look": look, "pair": what, "fg": hexs(fg), "bg": hexs(bg), "ratio": round(r, 2),
                 "needs": need, "passes": r >= need})


for pid in ("clay.light", "clay.dark", "supabase.light", "supabase.dark"):
    v = packs[pid]
    bg = over((255, 0, 0, 0), v["background"])
    words = over(bg, v["mutedForeground"])
    strong = over(bg, v["foreground"])
    edge = over(bg, v["input"])
    fill = strong
    hover = over(bg, v["accent"])
    hover_words = over(hover, v["foreground"])
    track = over(bg, v["muted"])
    track_words = over(track, v["mutedForeground"])
    raised = over(track, v["card"])
    raised_edge = over(track, v["borderControlHover"])
    raised_words = over(raised, v["foreground"])
    focus = over(bg, v["ring"])
    for look in ("A", "B"):
        pair(pid, look, "label, note and line (muted-foreground) on the ground", words, bg, 4.5)
    pair(pid, "A", "a choice at rest: words on the ground", words, bg, 4.5)
    pair(pid, "A", "the chosen choice: words (background) on its fill (foreground)", bg, fill, 4.5)
    pair(pid, "A", "a choice under the pointer: words (foreground) on accent", hover_words, hover, 4.5)
    pair(pid, "A", "the group's edge (input) against the ground", edge, bg, 3.0)
    pair(pid, "A", "the chosen state: its fill against the ground", fill, bg, 3.0)
    pair(pid, "A", "the chosen state: its fill against a choice under the pointer", fill, hover, 3.0)
    pair(pid, "A", "the focus ring (ring) against the chosen fill it sits on", focus, fill, 3.0)
    # The band (4ae567c5): 1 DIP of the ground inside the ring, so the ring meets the band, and the band meets the fill.
    pair(pid, "A", "the focus ring (ring) against its band (background)", focus, bg, 3.0)
    pair(pid, "A", "the focus band (background) against the chosen fill inside it", bg, fill, 3.0)
    pair(pid, "B", "the focus ring (ring) against its band (background)", focus, bg, 3.0)
    pair(pid, "B", "the focus band (background) against the raised choice inside it", bg, raised, 3.0)
    pair(pid, "A", "the error glyph's circle on the chosen fill", RED, fill, 3.0)
    pair(pid, "A", "the error glyph's circle on the ground", RED, bg, 3.0)
    pair(pid, "B", "a choice at rest: words on the track (muted)", track_words, track, 4.5)
    pair(pid, "B", "a choice under the pointer: words (foreground) on the track", strong, track, 4.5)
    pair(pid, "B", "the chosen choice: words (foreground) on the raised choice (card)", raised_words, raised, 4.5)
    pair(pid, "B", "the track against the ground", track, bg, 3.0)
    pair(pid, "B", "the chosen state: the raised choice (card) against the track", raised, track, 3.0)
    pair(pid, "B", "the chosen state: its edge (border-control-hover) against the track", raised_edge, track, 3.0)
    # The ring is drawn on the choice's outer 2 DIP, where the track lies; the raised choice starts Inset inside it, and
    # the band covers its edge (stage 5 round 1, optional: the ring never touches the raised choice).
    pair(pid, "B", "the focus ring (ring) against the track it sits on", focus, track, 3.0)
    pair(pid, "B", "the error glyph's circle on the raised choice", RED, raised, 3.0)
    pair(pid, "B", "the error glyph's circle on the track", RED, track, 3.0)

# The contrast theme, simulated with this machine's SystemColors (Window, WindowText, Highlight, HighlightText).
W, T, H, HT = (255, 255, 255, 255), (255, 0, 0, 0), (255, 0, 0x78, 0xD7), (255, 255, 255, 255)
pair("contrast (this machine)", "A", "words (WindowText) on Window", T, W, 4.5)
pair("contrast (this machine)", "A", "the chosen choice: HighlightText on Highlight", HT, H, 4.5)
pair("contrast (this machine)", "A", "the chosen state: Highlight against Window", H, W, 3.0)
pair("contrast (this machine)", "A", "the focus ring (WindowText) against Highlight", T, H, 3.0)
pair("contrast (this machine)", "A", "the focus ring (WindowText) against its band (Window)", T, W, 3.0)
pair("contrast (this machine)", "A", "the focus band (Window) against Highlight inside it", W, H, 3.0)
pair("contrast (this machine)", "A", "the error glyph's circle on Highlight", RED, H, 3.0)
pair("contrast (this machine)", "A", "the error glyph's circle on Window", RED, W, 3.0)

# The tooltip is Windows' own (ToolTip, not owner-drawn), the same in every pack: its face and words read from the
# gallery's long-mark pictures (cap5, Clay light and dark: face #F9F9F9, words #575757).
pair("every pack (Windows' tooltip)", "A", "the tooltip's words on its face", (255, 0x57, 0x57, 0x57), (255, 0xF9, 0xF9, 0xF9), 4.5)
json.dump(rows, open(sys.argv[2], "w", encoding="utf-8"), indent=1)
for r in rows:
    print("%-24s %s %-78s %s on %s  %5.2f  %s" % (r["theme"], r["look"], r["pair"], r["fg"], r["bg"], r["ratio"],
                                                 "ok" if r["passes"] else "FAILS %.1f" % r["needs"]))
