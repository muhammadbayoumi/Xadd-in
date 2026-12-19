"""#149 stage 5 item 3: the canvas's focus question, A (the window's ring) against B (Windows' cue).

Every number on the page comes from the code: the palettes (the mock's DrawingPalettes.cs), Oxygen's `ring`
(platform/mbi.platform/DesignSystem/Generated/OxygenTokens.g.cs), the ring's widths (the mock's DrawingCanvas.cs).
The pictures are the real canvas, drawn off-screen by `mbi.gallery --render` (sheets 18 and 19).

    python -I build.py --repo <Xadd-in root> --mock <mock worktree> --pics <render folder> --out index.html > question.json
"""
import argparse, base64, html, json, os, re, sys

ap = argparse.ArgumentParser()
ap.add_argument("--repo", required=True)
ap.add_argument("--mock", required=True)
ap.add_argument("--pics", required=True)
ap.add_argument("--out", required=True)
a = ap.parse_args()


def read(root, rel):
    with open(os.path.join(root, rel), encoding="utf-8") as f:
        return f.read()


# ---- the model -----------------------------------------------------------------------------------------
palettes_cs = read(a.mock, "platform/mbi.platform/Drawing/DrawingPalettes.cs")
canvas_cs = read(a.mock, "platform/mbi.platform/Drawing/DrawingCanvas.cs")
tokens_cs = read(a.repo, "platform/mbi.platform/DesignSystem/Generated/OxygenTokens.g.cs")


def palette(name):
    body = re.search(r"public static DrawingPalette " + name + r"\(\)(.*?)\n        }\n", palettes_cs, re.S).group(1)
    bg, ink, sel = re.search(r'new DrawingPalette\(Hex\("(#\w+)"\), Hex\("(#\w+)"\), Hex\("(#\w+)"\)', body).groups()
    roles = dict((k, v.upper()) for k, v in re.findall(r'\["(drawing\.[\w.-]+)"\] = Hex\("(#\w+)"\)', body))
    return {"bg": bg.upper(), "ink": ink.upper(), "sel": sel.upper(), "roles": roles}


def token(pack, name):
    body = re.search(r"Pack " + pack + r" = new Pack\((.*?)\)\);", tokens_cs, re.S).group(1)
    return int(re.search(r"\b" + name + r": 0x(\w{8})", body).group(1), 16)


def rgb(h):
    h = h.lstrip("#")
    return tuple(int(h[i:i + 2], 16) for i in (0, 2, 4))


def lum(c):
    def ch(v):
        v /= 255
        return v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4
    r, g, b = (ch(v) for v in rgb(c))
    return 0.2126 * r + 0.7152 * g + 0.0722 * b


def contrast(x, y):
    l1, l2 = sorted((lum(x), lum(y)), reverse=True)
    return (l1 + 0.05) / (l2 + 0.05)


def over(argb, under):
    al = (argb >> 24) / 255
    top = ((argb >> 16) & 255, (argb >> 8) & 255, argb & 255)
    return "#%02X%02X%02X" % tuple(round(al * t + (1 - al) * u) for t, u in zip(top, rgb(under)))


ring_dip = float(re.search(r"FocusRingDip = ([\d.]+)f", canvas_cs).group(1))
halo_dip = float(re.search(r"FocusHaloDip = ([\d.]+)f", canvas_cs).group(1))
assert "FromArgb(0xB3, palette.Ink)" in canvas_cs, "the mock's ring is no longer the ink at 0xB3"

themes = {}
for theme, pal_name, pack in (("light", "Light", "ClayLight"), ("dark", "Dark", "ClayDark")):
    p = palette(pal_name)
    ring = token(pack, "ring")
    bg_tok = "#%06X" % (token(pack, "background") & 0xFFFFFF)
    fg_tok = "#%06X" % (token(pack, "foreground") & 0xFFFFFF)
    assert bg_tok == p["bg"], (theme, bg_tok, p["bg"])
    assert fg_tok == p["ink"], (theme, fg_tok, p["ink"])
    assert "#%06X" % (ring & 0xFFFFFF) == p["ink"] and ring >> 24 == 0xB3, (theme, hex(ring))
    on_bg = over(ring, p["bg"])
    # without a halo the ring can lie on any role; with it, it always lies on the background
    worst_role, worst = min(((r, contrast(over(ring, c), c)) for r, c in p["roles"].items()), key=lambda t: t[1])
    # Windows' cue: ink/background dots, 1 device px, each dot against the colour next to it
    themes[theme] = {
        "bg": p["bg"], "ring_hex": on_bg, "ring_alpha": round((ring >> 24) / 255 * 100),
        "ring_on_bg": round(contrast(on_bg, p["bg"]), 2),
        "worst_role": worst_role, "worst_role_hex": p["roles"][worst_role], "ring_on_worst": round(worst, 2),
        "native_ink_on_bg": round(contrast(p["ink"], p["bg"]), 2),
        "ink": p["ink"], "spiral": p["roles"]["drawing.spiral"],
    }

dpis = (96, 144, 192)
native_dip = [round(96 / d, 2) for d in dpis]          # one device pixel, in DIP
ring_px = [ring_dip * d / 96 for d in dpis]
halo_px = [halo_dip * d / 96 for d in dpis]

# ---- the page ------------------------------------------------------------------------------------------
shown = []          # every number shown, with the value it was put from


def n(v, fmt="{:.2f}"):
    s = fmt.format(v)
    shown.append((s, v))
    return s


L, D = themes["light"], themes["dark"]


def png(name):
    with open(os.path.join(a.pics, name), "rb") as f:
        return "data:image/png;base64," + base64.b64encode(f.read()).decode()


def strip(label, ring_w, halo_w, native, t):
    """A cross-section of the edge at 200 %: drawing | halo | ring, or Windows' dotted line, in device px × 8."""
    k = 8
    x = 10
    parts = []
    if native:
        parts.append((x, 1 * k, t["ink"], "1 px dotted"))
    else:
        parts.append((x, halo_w * k, t["bg"], "halo %s px" % n(halo_w, "{:.0f}")))
        parts.append((x + halo_w * k, ring_w * k, t["ring_hex"], "ring %s px" % n(ring_w, "{:.0f}")))
    rects = "".join(
        '<rect x="%g" y="20" width="%g" height="40" fill="%s" stroke="#999" stroke-width="0.5"/>' % (px, w, c) for px, w, c, _ in parts)
    texts = "".join('<text x="%g" y="%d" font-size="11">%s</text>' % (px, 78 + 14 * i, html.escape(t)) for i, (px, w, c, t) in enumerate(parts))
    return ('<svg viewBox="0 0 200 110" width="200" height="110" aria-label="%s">'
            '<rect x="0" y="20" width="10" height="40" fill="%s"/>%s'
            '<text x="0" y="12" font-size="11">%s</text>%s</svg>') % (html.escape(label), t["spiral"], rects, html.escape(label), texts)


rows_native = " · ".join("%d %%: %s DIP" % (d * 100 // 96, n(v)) for d, v in zip(dpis, native_dip))
page = f"""<!DOCTYPE html>
<html lang="en" dir="ltr"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>#149 · The canvas's keyboard focus: the window's ring or Windows' cue</title>
<meta name="claude:search" content="A decision page for a drawing canvas in an Excel add-in: two ways to show keyboard focus, a 2 DIP ring with a halo against the native dotted focus rectangle. Side-by-side renders in light and dark at three display scales, with contrast ratios for each option.">
<style>
:root{{color-scheme:light dark;--bg:#FAF9F5;--fg:#141413;--mut:#3D3D3A;--card:#fff;--line:#1F1E1D26}}
@media (prefers-color-scheme:dark){{:root{{--bg:#262624;--fg:#FAF9F5;--mut:#C2C0B6;--card:#30302E;--line:#DEDCD126}}}}
body{{background:var(--bg);color:var(--fg);font:15px/1.5 "Segoe UI",system-ui,sans-serif;margin:0 auto;max-width:1100px;padding:24px}}
h1{{font-size:22px}} h2{{font-size:18px;margin-top:32px}} .mut{{color:var(--mut)}}
.opt{{background:var(--card);border:1px solid var(--line);border-radius:8px;padding:16px;margin:16px 0}}
.rec{{border:2px solid #D97757}} table{{border-collapse:collapse}} td,th{{border:1px solid var(--line);padding:4px 8px;text-align:left}}
img{{max-width:100%;border:1px solid var(--line)}} svg{{background:#fff;border:1px solid var(--line)}} svg text{{fill:#141413}}
svg text.overlap{{fill:#d00}} #layout-check{{white-space:pre;font-size:13px;color:var(--mut)}} html[data-layout=to-fix] #layout-check{{color:#d00}}
</style></head><body>
<h1>#149 · The canvas's keyboard focus</h1>
<p class="mut">Stage 5 of the drawing canvas (#149 issuecomment-7800130670, item 3) found that the focus cue W-S6 agreed for the canvas
(«native cues», -7769712782) can't be used on a drawing. This page shows both options, drawn by the real canvas (sheets 18 and 19 of
<code>mbi.gallery --render</code>), in light and dark, at 100, 150 and 200 %. Rows A are the window's ring; rows B are Windows' cue.</p>

<h2>A · The window's ring, with a halo (recommended)</h2>
<div class="opt rec">
<p>The ring is the window's own focus ring (<code>WindowRenderer.DrawFocus</code>, W-S6): {n(ring_dip, "{:.0f}")} DIP in Oxygen's <code>ring</code>,
which is the foreground at {n(L["ring_alpha"], "{:.0f}")} % opacity. It is drawn whenever the canvas has <b>keyboard</b> focus, with no Alt needed. With a selection, it goes round the selected bar;
with none, it runs round the canvas's edge. Under it there is a {n(halo_dip, "{:.0f}")} DIP background halo on each side, the same knockout as the selection's halo the owner chose in #623.</p>
<table><tr><th></th><th>light</th><th>dark</th></tr>
<tr><td>Ring against the background (WCAG 2.4.11 / 1.4.11, 3:1)</td><td>{n(L["ring_on_bg"])}:1</td><td>{n(D["ring_on_bg"])}:1</td></tr>
<tr><td>Without the halo, the ring on its weakest role</td><td>{n(L["ring_on_worst"])}:1 ({L["worst_role"]})</td><td>{n(D["ring_on_worst"])}:1 ({D["worst_role"]})</td></tr>
<tr><td>Ring width at 100 / 150 / 200 %</td><td colspan="2">{" / ".join(n(v, "{:.0f}") for v in ring_px)} px</td></tr></table>
<p>{strip("A at 200 %: drawing | halo | ring", ring_px[2], halo_px[2], False, L)}</p>
<p class="mut">Sources: WCAG 2.2, 2.4.7 (focus is visible) and 2.4.11 (it is not hidden); Fluent's focus visuals, two-tone, a primary brush over a
secondary one (learn.microsoft.com, guidelines-for-visualfeedback); the window's ring (W-S6's mock, Supabase accessibility.mdx:28,75-78); #623 (the halo).
The window and the canvas then share one rule: a {n(ring_dip, "{:.0f}")} DIP ring, on keyboard focus only.</p>
</div>

<h2>B · Windows' cue (W-S6's agreement today)</h2>
<div class="opt">
<p><code>ControlPaint.DrawFocusRectangle</code>: a dotted line one device pixel wide, ink and background, at the edge or round the selected bar's box.
It shows only while <code>ShowFocusCues</code> is true, which in Windows' default setting is only after Alt is pressed.</p>
<table><tr><th></th><th>light</th><th>dark</th></tr>
<tr><td>Line width</td><td colspan="2">{rows_native}</td></tr>
<tr><td>Ink dots against the background</td><td>{n(L["native_ink_on_bg"])}:1</td><td>{n(D["native_ink_on_bg"])}:1</td></tr>
<tr><td>Visible on keyboard focus</td><td colspan="2">only after Alt</td></tr></table>
<p>{strip("B at 200 %: drawing | dotted line", 0, 0, True, L)}</p>
<p class="mut">Its colours pass, but a one-pixel dotted line is too thin to see beside 0.5–2 DIP bars, and it is hidden until Alt (critique, #149 -7800130670 item 3).</p>
</div>

<h2>The real canvas · a bar selected with the Right arrow (sheet 18)</h2>
<img alt="Sheet 18: focus with a selection, A and B" src="{png("18-focus-choice-selection.png")}">
<h2>The real canvas · nothing selected (sheet 19)</h2>
<img alt="Sheet 19: focus with nothing selected, A and B" src="{png("19-focus-choice-edge.png")}">
<div id="layout-check"></div>
<script>{read(os.path.dirname(os.path.abspath(__file__)), "overlap.js")}</script>
</body></html>"""

# every number shown was put from a value above; nothing on the page is typed
for s, v in shown:
    assert s in page, s
assert L["ring_on_bg"] >= 3.0 and D["ring_on_bg"] >= 3.0

with open(a.out, "w", encoding="utf-8") as f:
    f.write(page)

question = [{
    "id": "focus",
    "arabic": "التركيز بلوحة المفاتيح على لوحة الرسم: حلقة النافذة أم مؤشر ويندوز؟",
    "question": "Keyboard focus on the canvas: the window's ring, or Windows' cue?",
    "options": [
        {"label": "حلقة النافذة مع هالة (مُوصى به)",
         "description": f"A {ring_dip:.0f} DIP ring in Oxygen's ring (the window's own), over a {halo_dip:.0f} DIP background halo, drawn on keyboard focus with no Alt: "
                        f"{L['ring_on_bg']:.2f}:1 light, {D['ring_on_bg']:.2f}:1 dark against what lies under it; without the halo it would drop to {L['ring_on_worst']:.2f}:1 on {L['worst_role']}. "
                        f"Round the selected bar, or the canvas's edge. Window and canvas share one rule. WCAG 2.4.7/2.4.11; Fluent's two-tone focus; #623's halo. Section A."},
        {"label": "مؤشر ويندوز الأصلي",
         "description": f"ControlPaint.DrawFocusRectangle: a dotted line 1 device px ({native_dip[0]:.2f}–{native_dip[2]:.2f} DIP), ink on background "
                        f"{L['native_ink_on_bg']:.2f}:1 / {D['native_ink_on_bg']:.2f}:1, shown only after Alt (ShowFocusCues). W-S6's agreement today. Section B."},
    ],
}]
sys.stdout.reconfigure(encoding="utf-8")
json.dump(question, sys.stdout, ensure_ascii=False, indent=1)
print("\n" + json.dumps(themes), file=sys.stderr)
