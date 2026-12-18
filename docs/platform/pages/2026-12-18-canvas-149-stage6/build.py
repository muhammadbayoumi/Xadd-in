"""#149 stage 6: the owner's confirmation of the drawing canvas, with its three open choices.

Every number on the page comes from the mock's code (the model): the palettes (DrawingPalettes.cs), the fill's alpha and
the line patterns (SceneRenderer.cs). The pictures are the real canvas, drawn off-screen by `mbi.gallery --render`.
Only the inputs are typed: the 3.10 target (the owner's #623 answer) and the lift's 12 % (the round-2 critique).

    python -I build.py --mock <mock worktree> --pics <render folder> --out index.html > question.json
"""
import argparse, base64, html, io, json, os, re, sys

from PIL import Image

ap = argparse.ArgumentParser()
ap.add_argument("--mock", required=True)
ap.add_argument("--pics", required=True)
ap.add_argument("--out", required=True)
a = ap.parse_args()
HERE = os.path.dirname(os.path.abspath(__file__))


def read(root, rel):
    with open(os.path.join(root, rel), encoding="utf-8") as f:
        return f.read()


palettes_cs = read(a.mock, "platform/mbi.platform/Drawing/DrawingPalettes.cs")
renderer_cs = read(a.mock, "platform/mbi.platform/Drawing/SceneRenderer.cs")

# ---- the model ---------------------------------------------------------------------------------------------
TARGET = 3.10          # input: the owner's margin, #623 -7799821637
LIFT = 0.12            # input: the lift's share of ink, round-2 critique -7800624138


def body_of(name):
    return re.search(r"private static DrawingPalette " + name + r"\(string \w+\)(.*?)\n        }\n", palettes_cs, re.S).group(1)


def arg_of(public):
    return re.search(r"public static DrawingPalette " + public + r"\(\) => \w+\(\"(#\w+)\"\);", palettes_cs).group(1).upper()


def palette(name, arg_name, arg):
    body = body_of(name)
    bg, ink, sel = re.search(r'new DrawingPalette\(Hex\("(#\w+)"\), Hex\("(#\w+)"\), Hex\("(#\w+)"\)', body).groups()
    roles = {}
    for k, v in re.findall(r'\["(drawing\.[\w.-]+)"\] = Hex\(([^)]+)\)', body):
        roles[k] = arg if v == arg_name else v.strip('"').upper()
    return {"bg": bg.upper(), "ink": ink.upper(), "sel": sel.upper(), "roles": roles}


def rgb(h):
    h = h.lstrip("#")
    return tuple(int(h[i:i + 2], 16) for i in (0, 2, 4))


def hexof(c):
    return "#%02X%02X%02X" % c


def lum(c):
    def ch(v):
        v /= 255
        return v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4
    r, g, b = (ch(v) for v in rgb(c))
    return 0.2126 * r + 0.7152 * g + 0.0722 * b


def contrast(x, y):
    l1, l2 = sorted((lum(x), lum(y)), reverse=True)
    return (l1 + 0.05) / (l2 + 0.05)


alpha = int(re.search(r"FillAlpha = (\d+);", renderer_cs).group(1))


def over(top, under, al=alpha / 255):
    return hexof(tuple(round(al * t + (1 - al) * u) for t, u in zip(rgb(top), rgb(under))))


def pattern(name):
    return [int(x) for x in re.search(r"float\[\] " + name + r" = \{ ([\d, ]+) \};", renderer_cs).group(1).split(", ")]


STROKES = [r for r in ("drawing.alignment", "drawing.bar.1", "drawing.bar.2", "drawing.ring", "drawing.spiral", "drawing.structure",
                       "drawing.section-cut", "drawing.annotation")]   # the outline sits at the tint's edge, not on it


def on_tint(p):
    tint = over(p["roles"]["drawing.concrete.area"], p["bg"])
    ratios = {r: contrast(p["roles"][r], tint) for r in STROKES if r in p["roles"]}
    worst = min(ratios, key=ratios.get)
    return tint, ratios, worst


light = palette("Light", "concrete", arg_of("Light"))
light_m = palette("Light", "concrete", arg_of("LightMargin"))
dark = palette("Dark", "area", arg_of("Dark"))
dark_l = palette("Dark", "area", arg_of("DarkLifted"))

# Q1: the smallest uniform darkening of today's light concrete, hue kept, that reaches the target
base = rgb(light["roles"]["drawing.concrete"])
f = 1.0
while contrast(hexof(tuple(round(v * f) for v in base)), light["bg"]) < TARGET:
    f -= 0.001
margin_hex = hexof(tuple(round(v * f) for v in base))
assert margin_hex == light_m["roles"]["drawing.concrete"], (margin_hex, light_m["roles"]["drawing.concrete"])

q1 = {}
for key, p in (("keep", light), ("margin", light_m)):
    tint, ratios, worst = on_tint(p)
    q1[key] = {"hex": p["roles"]["drawing.concrete"], "on_bg": contrast(p["roles"]["drawing.concrete"], p["bg"]),
               "tint": tint, "worst": worst, "worst_ratio": ratios[worst]}

# Q2: dark, the recess against the lift; the lift's fill is the colour whose 35 % over the paper is LIFT of ink
lift_tint = over(dark["ink"], dark["bg"], LIFT)
lift_fill_tint = over(dark_l["roles"]["drawing.concrete.area"], dark["bg"])
assert max(abs(x - y) for x, y in zip(rgb(lift_tint), rgb(lift_fill_tint))) <= 1, (lift_tint, lift_fill_tint)
q2 = {}
for key, p in (("recess", dark), ("lift", dark_l)):
    tint, ratios, worst = on_tint(p)
    q2[key] = {"tint": tint, "tint_on_bg": contrast(tint, p["bg"]), "worst": worst, "worst_ratio": ratios[worst],
               "best_ratio": max(ratios.values()), "outline_on_bg": contrast(p["roles"]["drawing.concrete"], p["bg"])}

# Q3: the patterns, in device pixels
phantom, dashdot = pattern("Phantom"), pattern("DashDot")

# ---- the page ------------------------------------------------------------------------------------------------
shown = []


def n(v, fmt="{:.2f}"):
    s = fmt.format(v)
    shown.append((s, v))
    return s


def img(name, jpeg=False):
    path = os.path.join(a.pics, name)
    if not jpeg:
        with open(path, "rb") as fh:
            return "data:image/png;base64," + base64.b64encode(fh.read()).decode()
    im = Image.open(path).convert("RGB")
    buf = io.BytesIO()
    im.save(buf, "JPEG", quality=88)
    return "data:image/jpeg;base64," + base64.b64encode(buf.getvalue()).decode()


def crop_pair(name, rows, label):
    """A 4x crop of the section's left edge, 320x310 DIP at 200 %, from two rows of a choice sheet, side by side."""
    sizes, dpis = [(280, 310), (320, 310), (320, 700)], [96, 144, 192]
    tiles = [(w * d // 96, h * d // 96) for (w, h) in sizes for d in dpis]
    sheet = Image.open(os.path.join(a.pics, name)).convert("RGB")
    line_h = max(t[1] for t in tiles) + 22 + 16
    col = 5                                                   # 320x310 at 192 dpi
    x0 = 150 + sum(t[0] + 16 for t in tiles[:col])
    out = Image.new("RGB", (2 * 4 * 70 + 16, 4 * 70), (222, 222, 222))
    for i, r in enumerate(rows):
        y0 = 40 + r * line_h + 22
        tw, th = tiles[col]
        tile = sheet.crop((x0, y0, x0 + tw, y0 + th))
        bg = tile.getpixel((2, 2))
        cy = th // 2
        left = next(x for x in range(tw) if max(abs(a - b) for a, b in zip(tile.getpixel((x, cy)), bg)) > 30)
        part = tile.crop((left - 20, cy - 35, left + 50, cy + 35)).resize((280, 280), Image.NEAREST)
        out.paste(part, (i * (280 + 16), 0))
    buf = io.BytesIO()
    out.save(buf, "PNG")
    return "data:image/png;base64," + base64.b64encode(buf.getvalue()).decode()


def dashes(label, pat, colour, y):
    x, parts, k = 10.0, [], 3
    on = True
    while x < 290:
        for d in pat:
            if on and x < 290:
                parts.append('<line x1="%.1f" y1="%d" x2="%.1f" y2="%d" stroke="%s" stroke-width="2"/>' % (x, y, min(x + d * k, 290), y, colour))
            x += d * k
            on = not on
    return "".join(parts) + '<text x="300" y="%d" font-size="12">%s</text>' % (y + 4, html.escape(label))


def swatch(label, fill, y):
    return ('<rect x="10" y="%d" width="40" height="24" fill="%s" stroke="#999" stroke-width="0.5"/>'
            '<text x="60" y="%d" font-size="12">%s</text>') % (y, fill, y + 16, html.escape(label))


ph = " ".join(str(d) for d in phantom)
dd = " ".join(str(d) for d in dashdot)
K, M = q1["keep"], q1["margin"]
R, Li = q2["recess"], q2["lift"]

q1_svg = ('<svg viewBox="0 0 460 70" width="460" height="70" aria-label="Q1 swatches">'
          + swatch("A  %s on the paper: %s:1 · its tint %s" % (M["hex"], n(M["on_bg"]), M["tint"]), M["hex"], 6)
          + swatch("B  %s on the paper: %s:1 · its tint %s" % (K["hex"], n(K["on_bg"]), K["tint"]), K["hex"], 38) + "</svg>")
q2_svg = ('<svg viewBox="0 0 460 70" width="460" height="70" aria-label="Q2 swatches" style="background:%s">' % dark["bg"]
          + swatch("A  recess %s" % R["tint"], R["tint"], 6).replace('font-size="12"', 'font-size="12" style="fill:#FAF9F5"')
          + swatch("B  lift %s" % Li["tint"], Li["tint"], 38).replace('font-size="12"', 'font-size="12" style="fill:#FAF9F5"') + "</svg>")
q3_svg = ('<svg viewBox="0 0 560 60" width="560" height="60" aria-label="Q3 patterns">'
          + dashes("A  phantom: %s px" % ph, phantom, light["roles"]["drawing.structure"], 18)
          + dashes("B  dash-dot: %s px" % dd, dashdot, light["roles"]["drawing.structure"], 44) + "</svg>")

page = f"""<!DOCTYPE html>
<html lang="en" dir="ltr"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>#149 · Stage 6: the drawing canvas, three choices and a confirmation</title>
<meta name="claude:search" content="A stage-6 design confirmation page for a drawing canvas in an Excel add-in: three colour and line-pattern choices with WCAG contrast numbers, and renders of the canvas in light and dark at three scales.">
<style>
:root{{color-scheme:light dark;--bg:#FAF9F5;--fg:#141413;--mut:#3D3D3A;--card:#fff;--line:#1F1E1D26}}
@media (prefers-color-scheme:dark){{:root{{--bg:#262624;--fg:#FAF9F5;--mut:#C2C0B6;--card:#30302E;--line:#DEDCD126}}}}
body{{background:var(--bg);color:var(--fg);font:15px/1.5 "Segoe UI",system-ui,sans-serif;margin:0 auto;max-width:1150px;padding:24px}}
h1{{font-size:22px}} h2{{font-size:18px;margin-top:32px}} .mut{{color:var(--mut)}}
.opt{{background:var(--card);border:1px solid var(--line);border-radius:8px;padding:16px;margin:16px 0}}
.rec{{border:2px solid #D97757}} table{{border-collapse:collapse}} td,th{{border:1px solid var(--line);padding:4px 8px;text-align:left}}
img{{max-width:100%;border:1px solid var(--line)}} svg{{background:#fff;border:1px solid var(--line)}} svg text{{fill:#141413}}
svg text.overlap{{fill:#d00}} #layout-check{{white-space:pre;font-size:13px;color:var(--mut)}} html[data-layout=to-fix] #layout-check{{color:#d00}}
</style></head><body>
<h1>#149 · The drawing canvas, stage 6</h1>
<p class="mut">The canvas that will show RebarX's drawings in the window, drawn by the real code off-screen (light and dark, panes 280–320 DIP wide,
at 100, 150 and 200 %). Already settled and drawn here: your four stage-3 choices (#149, page PR #617), the selection's halo and the 3.10:1 dark margin
(#623), and the window's focus ring (-7800403240). The independent critique's findings are fixed: the ring is the only focus cue, the fit takes the labels in,
and straight lines sit on whole pixels, so on screen each colour keeps its full contrast. To keep that on curves at 100 %, a 1 DIP circle is drawn 2 pixels wide, so pile outlines read a little heavier than grid lines. Three choices are left, then your confirmation.</p>

<h2>1 · Light concrete: the 3.10 margin too? (#672)</h2>
<div class="opt rec"><b>A · Darken it to 3.10 (recommended)</b>: {M["hex"]}, {n(M["on_bg"])}:1 on the paper. The smallest darkening, hue kept,
that reaches the {n(TARGET)} you set for the dark roles (#623). The lines on it still pass: the weakest, {M["worst"]}, is {n(M["worst_ratio"])}:1 on its tint.</div>
<div class="opt"><b>B · Keep it</b>: {K["hex"]}, {n(K["on_bg"])}:1, passing 3:1 by {n(K["on_bg"] - 3, "{:.2f}")}; weakest line on its tint {n(K["worst_ratio"])}:1.
The same rounding risk the margin closed in dark.</div>
<p>{q1_svg}</p>
<p>Magnified 4×, the section's edge at 200 %: left B (today), right A (3.10).</p>
<img alt="Light concrete, 4x: today and 3.10" src="{crop_pair("20-concrete-choices.png", (0, 1), "light")}">

<h2>2 · Dark concrete: recessed or lifted?</h2>
<div class="opt rec"><b>A · Recess (recommended)</b>: the area {R["tint"]}, {n(R["tint_on_bg"])}:1 against the background; its outline carries the edge
at {n(R["outline_on_bg"])}:1. Every line on it keeps at least {n(R["worst_ratio"])}:1 ({R["worst"]}).</div>
<div class="opt"><b>B · Lift</b>: the area {Li["tint"]} ({n(LIFT * 100, "{:.0f}")} % ink), {n(Li["tint_on_bg"])}:1 against the background, easier to see as an area,
but the lines on it drop to {n(Li["worst_ratio"])}:1 ({Li["worst"]}), under 3:1.</div>
<p>{q2_svg}</p>
<img alt="Sheet 20: the section in four palettes" src="{img("20-concrete-choices.png")}">
<img alt="Sheet 21: the piles in four palettes" src="{img("21-concrete-choices-piles.png")}">

<h2>3 · Partly blocked (what can't yet be confirmed): its line pattern</h2>
<div class="opt rec"><b>A · Phantom line (recommended)</b>: a long dash and two short ones ({ph} device px), ISO 128-2 type 05, with the note saying why.
Its own pattern: no other line on the canvas uses it.</div>
<div class="opt"><b>B · Dash-dot</b> ({dd} px): the same pattern as the alignment lines, so the two differ by colour alone (#616).</div>
<p>{q3_svg}</p>
<img alt="Sheet 12: blocked as a phantom line" src="{img("12-partly-blocked.png")}">
<img alt="Sheet 12b: blocked as dash-dot" src="{img("12b-partly-blocked-dashdot.png")}">

<h2>4 · The canvas as a whole</h2>
<p>Confirming it starts the permanent build, test-first: C1 the renderer, then C2 (the focus ring, the empty and failure messages with a link reached by keyboard,
hover, the zoom cap), C3 and C4, each gated and merged hidden until RebarX's R4 shows it in the window.</p>
<img alt="Sheet 01: RebarX's elevation" src="{img("01-normal-elevation.png", True)}">
<img alt="Sheet 07: a selection with its halo" src="{img("07-selection.png", True)}">
<img alt="Sheet 08: keyboard focus with a selection" src="{img("08-focus-with-selection.png", True)}">
<img alt="Sheet 03: piles on the grid" src="{img("03-normal-piles-on-grid.png", True)}">
<img alt="Sheet 11: an empty scene" src="{img("11-empty-scene.png", True)}">
<img alt="Sheet 13: a failed draw" src="{img("13-draw-failure.png", True)}">
<p class="mut">Seen by the critique and left as designed: the focus ring's halo cuts a 2 DIP channel through the concrete round a selected bar (sheet 08), as the #623 halo does.
In a Windows contrast theme every line is drawn in the system's text colour, so bars differ by width and pattern only. Carried, not the canvas's: the elevation's dense spiral
and its labels are RebarX's scene (#674).</p>
<div id="layout-check"></div>
<script>{read(HERE, "overlap.js")}</script>
</body></html>"""

for s, v in shown:
    assert s in page, s
for hx in (M["hex"], K["hex"], M["tint"], K["tint"], R["tint"], Li["tint"]):
    assert hx in page, hx
assert M["on_bg"] >= TARGET > K["on_bg"] and R["worst_ratio"] >= 3 > Li["worst_ratio"], (M, K, R, Li)

with open(a.out, "w", encoding="utf-8") as fh:
    fh.write(page)

question = [
    {"id": "q1", "question": "Light concrete (#672): apply the 3.10 margin?", "options": [
        {"label": "هامش 3.10 للخرسانة الفاتحة (مُوصى به)",
         "description": f"{M['hex']}, {M['on_bg']:.2f}:1 on the paper (smallest darkening, hue kept, to your #623 margin); weakest line on its tint {M['worst_ratio']:.2f}:1. Section 1 A."},
        {"label": "إبقاؤها كما هي",
         "description": f"{K['hex']}, {K['on_bg']:.2f}:1, passing 3:1 by {K['on_bg'] - 3:.2f}; the rounding risk stays. Section 1 B."}]},
    {"id": "q2", "question": "Dark concrete: recessed or lifted?", "options": [
        {"label": "تغميق المساحة (مُوصى به)",
         "description": f"Area {R['tint']} ({R['tint_on_bg']:.2f}:1 to the background), outline {R['outline_on_bg']:.2f}:1; every line on it ≥ {R['worst_ratio']:.2f}:1. Section 2 A."},
        {"label": "تفتيح المساحة",
         "description": f"Area {Li['tint']} ({LIFT * 100:.0f} % ink, {Li['tint_on_bg']:.2f}:1), easier to see, but lines on it drop to {Li['worst_ratio']:.2f}:1 ({Li['worst']}). Section 2 B."}]},
    {"id": "q3", "question": "Partly blocked: which line pattern?", "options": [
        {"label": "خط الشبح ISO (مُوصى به)",
         "description": f"Long dash, two short ({ph} px), ISO 128-2 type 05; no other line uses it. Section 3 A."},
        {"label": "شرطة ونقطة",
         "description": f"{dd} px, the alignment lines' pattern: the two differ by colour alone (#616). Section 3 B."}]},
    {"id": "q4", "question": "The canvas as drawn: confirm and build?", "options": [
        {"label": "اعتماد وبدء البناء (مُوصى به)", "description": "C1 renderer, then C2–C4, test-first, merged hidden until R4. Section 4."},
        {"label": "تعديلات أولاً", "description": "Name the change; the sheets are redrawn and shown again before any build."}]},
]
sys.stdout.reconfigure(encoding="utf-8")
json.dump(question, sys.stdout, ensure_ascii=False, indent=1)
print("\n" + json.dumps({"q1": q1, "q2": q2, "phantom": phantom, "dashdot": dashdot}), file=sys.stderr)
