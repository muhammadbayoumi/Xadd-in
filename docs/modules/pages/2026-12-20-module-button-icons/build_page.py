"""Builds the owner's choice page: StationX's icon, three options, and RebarX's approved mark on its ribbon button.

Every icon on the page is a PNG this script rasterises at the exact pixel size it is shown at (no browser scaling),
so what the owner sees is what Office or the window gets. Run: python build_page.py <out.html>
"""
import base64
import io
import sys

from raster import render
from shapes import OPTIONS, rebarx

BLACK = (0, 0, 0)  # the shipped set's colour: every PNG in Icons/ is pure black (#000) on transparent


def uri(shape, px, stroke, colour=BLACK):
    buf = io.BytesIO()
    render(shape, px, stroke, colour).save(buf, "PNG")
    return "data:image/png;base64," + base64.b64encode(buf.getvalue()).decode()


def img(shape, px, stroke=2, colour=BLACK, css=None):
    css = css or px
    return f'<img src="{uri(shape, px, stroke, colour)}" width="{css}" height="{css}" alt="">'


# Office's ribbon colours per Office theme, approximate (not measured from the owner's Excel).
RIBBONS = [
    ("Office: Colorful / White", "#f3f3f3", "#262626"),
    ("Office: Dark Gray", "#4a4a4a", "#f0f0f0"),
    ("Office: Black", "#262626", "#f0f0f0"),
    ("Windows: contrast theme (Night sky)", "#000000", "#ffffff"),
]
# The mbi window's B1b row icon colour, tertiary foreground over the background (WindowTheme.From), Clay pack, approx.
WINDOWS = [("mbi window, Clay light", "#faf9f5", "#73726c", "#3d3d3a"),
           ("mbi window, Clay dark", "#262624", "#9c9a92", "#e5e4df")]

STATION = {k: f() for k, f in OPTIONS.items()}
REBAR = rebarx()
NAMES = {
    "A": "A · The origin corner (recommended)",
    "B": "B · The axes first",
    "C": "C · The full wireframe",
}
WHY = {
    "A": "A cube's outline; its three edges from the near corner run on past it as z, x and y. Four strokes, so it still reads at 16 px, "
         "and the cube is turned the other way from the common 'box' icon, so it is StationX's own.",
    "B": "A smaller cube with three long axes ending in arrowheads. It says 'coordinates' most plainly, but the arrowheads fill in at 16 px.",
    "C": "Closest to your picture: every edge of the cube, front and back, plus the axes. At 16 and 20 px the middle closes into a blot.",
}


def ribbon_strip(opt, scale):
    px = 32 if scale == 100 else 48
    font = 12 if scale == 100 else 18
    rows = []
    for name, bg, ink in RIBBONS:
        rows.append(
            f'<div class="rib" style="background:{bg};color:{ink};font-size:{font}px">'
            f'<div class="grp" style="border-color:{ink}33"><div class="btn">{img(STATION[opt], px)}<span>StationX</span></div>'
            f'<span class="gl">StationX</span></div>'
            f'<div class="grp" style="border-color:{ink}33"><div class="btn">{img(REBAR, px)}<span>RebarX</span></div>'
            f'<span class="gl">RebarX</span></div>'
            f'<span class="th">{name}</span></div>')
    return "".join(rows)


def small_row(opt):
    cells = []
    for name, bg, ink in RIBBONS[:3]:
        cells.append(f'<div class="sm" style="background:{bg};color:{ink}">'
                     + "".join(f'<figure>{img(STATION[opt], s)}<figcaption>{s}</figcaption></figure>' for s in (16, 20, 32))
                     + "</div>")
    return "".join(cells)


def window_row(opt):
    cells = []
    for name, bg, ink, text in WINDOWS:
        rgb = tuple(int(ink[i:i + 2], 16) for i in (1, 3, 5))
        cells.append(f'<div class="win" style="background:{bg};color:{text}">'
                     f'<div class="tree">{img(STATION[opt], 16, 1.5, rgb)}<span>StationX</span></div>'
                     f'<div class="tree">{img(REBAR, 16, 1.5, rgb)}<span>RebarX</span></div>'
                     f'<span class="th" style="color:{ink}">{name} · 16 px, stroke 1.5</span></div>')
    return "".join(cells)


def zoom(opt):
    return (f'<div class="zoom">' + "".join(
        f'<figure>{img(STATION[opt], s, css=s * 4)}<figcaption>{s} px, ×4</figcaption></figure>' for s in (16, 20, 32))
            + "</div>")


def option_block(opt):
    return f"""
<section class="opt" id="opt-{opt}">
  <div class="hero">{img(STATION[opt], 128)}</div>
  <div class="body">
    <h2>{NAMES[opt]}</h2>
    <p>{WHY[opt]}</p>
    <h3>On the ribbon at 100 % (32 px), beside RebarX's button</h3>
    {ribbon_strip(opt, 100)}
    <h3>On the ribbon at 150 % (48 px)</h3>
    {ribbon_strip(opt, 150)}
    <h3>Small: 16, 20 and 32 px</h3>
    <div class="smrow">{small_row(opt)}</div>
    <h3>In the mbi window's page tree</h3>
    <div class="smrow">{window_row(opt)}</div>
    <h3>Pixel by pixel</h3>
    {zoom(opt)}
  </div>
</section>"""


def page():
    picks = "".join(f'<a href="#opt-{k}" class="pick">{img(STATION[k], 48)}<b>{k}</b></a>' for k in OPTIONS)
    return f"""<!DOCTYPE html>
<html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>StationX and RebarX icons</title>
<meta name="claude:search" content="A choice page for two ribbon button icons: three drawn options for an isometric cube-with-axes icon, and an already approved bar-mesh icon. Each option is shown at real pixel sizes on light, dark, black and contrast ribbon backgrounds and in a sidebar tree. Like an icon design review sheet.">
<style>
:root{{color-scheme:light dark;--bg:light-dark(#ffffff,#0e1116);--ink:light-dark(#10131a,#e8e8e8);--mut:light-dark(#555,#aaa);--line:light-dark(#ddd,#333);--acc:#0a5cff}}
:root[data-theme=light]{{color-scheme:light}}:root[data-theme=dark]{{color-scheme:dark}}
*{{box-sizing:border-box;min-width:0}}
body{{margin:0;background:var(--bg);color:var(--ink);font:16px/1.55 "Segoe UI",system-ui,sans-serif;overflow-x:clip}}
header,section,footer{{max-width:1240px;margin:auto;padding:24px 16px}}
h1{{font-size:40px;line-height:1.05;margin:0 0 12px}}h2{{font-size:26px;margin:0 0 6px}}h3{{font-size:15px;margin:22px 0 8px;color:var(--mut);font-weight:600}}
p{{max-width:70ch}}
img{{image-rendering:pixelated;display:block}}
.picks{{display:flex;gap:16px;flex-wrap:wrap;margin:16px 0}}
.pick{{display:flex;align-items:center;gap:10px;padding:10px 16px;border:2px solid var(--line);border-radius:10px;color:var(--ink);text-decoration:none;background:#f3f3f3}}
.pick b{{color:#10131a;font-size:20px}}.pick:first-child{{border-color:var(--acc)}}
.opt{{display:grid;grid-template-columns:160px minmax(0,1fr);gap:24px;border-top:1px solid var(--line)}}
.hero{{background:#f3f3f3;border-radius:12px;padding:16px;align-self:start}}
.rib{{display:flex;align-items:flex-end;gap:0;padding:6px 10px 2px;flex-wrap:wrap;font-family:"Segoe UI",sans-serif}}
.grp{{display:flex;flex-direction:column;align-items:center;padding:0 14px;border-right:1px solid}}
.btn{{display:flex;flex-direction:column;align-items:center;gap:2px;padding:4px 6px}}
.gl{{opacity:.75;font-size:.85em;padding:2px 0}}
.th{{margin-left:auto;font-size:12px;opacity:.8;align-self:center}}
.smrow{{display:flex;gap:10px;flex-wrap:wrap}}
.sm,.win{{display:flex;gap:16px;align-items:flex-end;padding:10px 14px;border-radius:8px;flex-wrap:wrap}}
.sm figure,.zoom figure{{margin:0;display:flex;flex-direction:column;align-items:center;gap:4px}}
figcaption{{font-size:12px;opacity:.8}}
.win{{flex-direction:column;align-items:stretch;gap:4px;min-width:220px;font-size:14px}}
.tree{{display:flex;gap:8px;align-items:center;height:28px;padding:0 8px}}
.zoom{{display:flex;gap:20px;align-items:flex-end;flex-wrap:wrap;background:#f3f3f3;color:#10131a;padding:14px;border-radius:8px}}
.rebar{{display:grid;grid-template-columns:160px minmax(0,1fr);gap:24px;border-top:1px solid var(--line)}}
.note{{font-size:14px;color:var(--mut)}}
@media(max-width:700px){{.opt,.rebar{{grid-template-columns:1fr}}.hero{{width:160px}}}}
</style></head><body>
<header>
<h1>StationX and RebarX icons</h1>
<p>StationX: three icons drawn from your picture of the cube with its x, y and z axes, simplified to read at 16 px. Option <b>A</b> is recommended.
RebarX: its button takes the mark you approved for the window on #1027 (mesh, outline), so it needs no new choice.</p>
<div class="picks">{picks}</div>
<p class="note">Every icon here is drawn at the exact pixel size shown, in the set's own style: 24-unit grid, stroke 2, round ends, black, as every icon in Xadd-in's ribbon set is.
The picture you sent was used only as the idea; nothing was traced from it.</p>
</header>
{"".join(option_block(k) for k in OPTIONS)}
<section class="rebar" id="rebarx">
  <div class="hero">{img(REBAR, 128)}</div>
  <div class="body">
    <h2>RebarX's button: the approved mark</h2>
    <p>The mesh over broken concrete, option B outline, which you approved on #1027: «اعتمد الايقونة الموصى بها». The ribbon gets it as the window already draws it.</p>
    <div class="smrow">{"".join(f'<div class="sm" style="background:{bg};color:{ink}">' + "".join(f'<figure>{img(REBAR, s)}<figcaption>{s}</figcaption></figure>' for s in (16, 20, 32, 48)) + '</div>' for _, bg, ink in RIBBONS[:3])}</div>
  </div>
</section>
<footer class="note">
<p><b>The dark ribbons and the contrast theme.</b> Every icon in Xadd-in's ribbon set is a black picture, so on the Dark Gray, Black and contrast ribbons these icons are as faint as all the others there today. That is the whole set's behaviour, not these two icons'; it is shown here as it is, not fixed.</p>
<p>The ribbon and window backgrounds here are close to Office's themes and the Clay pack, not read from your Excel; the icons themselves are exact.</p>
</footer>
</body></html>"""


if __name__ == "__main__":
    open(sys.argv[1], "w", encoding="utf-8").write(page())
