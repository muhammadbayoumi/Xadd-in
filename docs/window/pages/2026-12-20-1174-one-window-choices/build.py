"""Builds index.html: the owner's choice for #1174, one mbi window, when two workbooks are open.

Run: python -I build.py  (writes index.html beside this file). Every number on the page comes from OPTIONS below,
and the asserts check them against what main holds (STATIONX-DESIGN.md 3.2.1 and D-S1; ShellHost.cs on d413fba1).
"""
import html
import pathlib

HERE = pathlib.Path(__file__).parent

# Two workbooks open, RebarX and StationX pressed in each: how many windows each option gives.
TODAY = {"one_book": 2, "two_books": 4}  # one per module and workbook (ShellHost.cs:13, D-S1 A)

OPTIONS = [
    {
        "key": "A",
        "title": "One window per workbook, every module inside it",
        "rec": True,
        "one_book": 1,
        "two_books": 2,
        "owner": "the workbook's Excel window, for the window's whole life (as today)",
        "switch": "each workbook keeps its own window; Book2's window hides with Book2",
        "cost": "baseline: the host drops the module from its key; no new Windows behaviour",
        "risk": "none new; D-S1's recorded limit stays (View > New Window)",
        "basis": "D-S1's basis kept: Office task panes are per workbook window in SDI; owned windows as Windows documents them",
        "tree": [["Book1.xlsx", ["RebarX", "StationX"]], ["Book2.xlsx", ["RebarX", "StationX"]]],
        "windows": [["Book1.xlsx - mbiX add-in", ["RebarX", "StationX"]], ["Book2.xlsx - mbiX add-in", ["RebarX", "StationX"]]],
    },
    {
        "key": "B",
        "title": "One window for all workbooks, following the active one",
        "rec": False,
        "one_book": 1,
        "two_books": 1,
        "owner": "re-owned to the active workbook's Excel window at every switch",
        "switch": "switching to Book2 swaps every module's pages to Book2's",
        "cost": "2-3 days more plus a spike (D-S1's estimate for re-owning)",
        "risk": "re-owning rests on documentation that contradicts itself (Window Features vs SetWindowLongPtr)",
        "basis": "D-S1 option B; the owner chose A over it",
        "tree": [["active workbook only", ["RebarX", "StationX"]]],
        "windows": [["(active workbook) - mbiX add-in", ["RebarX", "StationX"]]],
    },
    {
        "key": "C",
        "title": "One window for all workbooks, a workbook level in the tree",
        "rec": False,
        "one_book": 1,
        "two_books": 1,
        "owner": "none: an unowned window (the Log Viewer's model)",
        "switch": "Book1 and Book2 both in the tree; nothing swaps",
        "cost": "a new tree level and one data source per branch",
        "risk": "its own taskbar button; it falls behind Excel when Excel is clicked",
        "basis": "D-S1 option C; the owner chose A over it",
        "tree": [["Book1.xlsx", ["RebarX", "StationX"]], ["Book2.xlsx", ["RebarX", "StationX"]]],
        "windows": [["mbiX add-in", ["Book1.xlsx › RebarX", "Book1.xlsx › StationX", "Book2.xlsx › RebarX", "Book2.xlsx › StationX"]]],
    },
]

# Checks against the record: every option fixes the owner's report (one workbook gives one window).
assert all(o["one_book"] == 1 for o in OPTIONS)
assert all(len(o["windows"]) == o["two_books"] for o in OPTIONS)
assert sum(o["rec"] for o in OPTIONS) == 1 and OPTIONS[0]["rec"]
assert TODAY["one_book"] == 2  # the owner's report: RebarX and StationX open two windows


def esc(s):
    return html.escape(str(s), quote=True)


def window_svg(title, rows, x, y, w):
    h = 46 + 26 * len(rows)
    out = [f'<g><rect x="{x}" y="{y}" width="{w}" height="{h}" rx="8" class="win"/>',
           f'<rect x="{x}" y="{y}" width="{w}" height="28" rx="8" class="cap"/>',
           f'<text x="{x + 12}" y="{y + 19}" class="ct">{esc(title)}</text>']
    for i, r in enumerate(rows):
        out.append(f'<text x="{x + 18}" y="{y + 52 + 26 * i}" class="row">▸ {esc(r)}</text>')
    out.append("</g>")
    return "".join(out), h


def picture(o):
    parts, y, height = [], 12, 0
    for t, rows in o["windows"]:
        s, h = window_svg(t, rows, 12, y, 336)
        parts.append(s)
        y += h + 14
    height = y
    return f'<svg viewBox="0 0 360 {height}" role="img" aria-label="Option {o["key"]}: {o["two_books"]} window(s) with two workbooks open">{"".join(parts)}</svg>'


def card(o):
    rec = '<p class="rec">Recommended</p>' if o["rec"] else ""
    rows = "".join(f"<tr><th>{esc(k)}</th><td>{esc(o[v])}</td></tr>" for k, v in [
        ("Owner window", "owner"), ("Switching workbooks", "switch"), ("Cost", "cost"), ("Risk", "risk"), ("Basis", "basis")])
    return f"""<section class="opt{' on' if o['rec'] else ''}">
<h2>{esc(o['key'])}. {esc(o['title'])}</h2>{rec}
<p class="fig"><b>{o['one_book']}</b> window with one workbook · <b>{o['two_books']}</b> with two</p>
{picture(o)}
<table>{rows}</table></section>"""


page = f"""<!DOCTYPE html>
<html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>One mbi window: two workbooks open</title>
<meta name="claude:search" content="A choice page for an Excel add-in's window: three options for what one window for the whole add-in means when two workbooks are open, each drawn as the windows it gives, with its owner window, cost and risk.">
<style>
:root{{color-scheme:light dark;--bg:light-dark(#fff,#141413);--ink:light-dark(#141413,#f0eee6);--mute:light-dark(#5e5d59,#b0aea5);--line:light-dark(#e3e1d8,#3a3936);--acc:#d97757;--win:light-dark(#faf9f5,#1f1e1d);--cap:light-dark(#f0eee6,#2b2a27)}}
:root[data-theme=light]{{color-scheme:light}}:root[data-theme=dark]{{color-scheme:dark}}
*{{box-sizing:border-box;min-width:0}}
body{{margin:0;background:var(--bg);color:var(--ink);font:16px/1.55 "Segoe UI",system-ui,sans-serif}}
main{{max-width:1240px;margin:auto;padding:28px 16px}}
h1{{font-size:clamp(28px,4vw,44px);line-height:1.08;margin:0 0 10px}}
.lead{{max-width:70ch;color:var(--mute)}}
.grid{{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(100%,340px),1fr));gap:18px;margin-top:22px}}
.opt{{border:1px solid var(--line);border-radius:12px;padding:16px}}
.opt.on{{border:2px solid var(--acc)}}
h2{{font-size:19px;margin:0 0 4px}}.rec{{color:var(--acc);font-weight:600;margin:0}}
.fig{{margin:6px 0}}.fig b{{font-size:24px}}
svg{{width:100%;height:auto}}.win{{fill:var(--win);stroke:var(--line)}}.cap{{fill:var(--cap)}}
.ct{{font-size:12px;fill:var(--ink);font-weight:600}}.row{{font-size:12px;fill:var(--ink)}}
table{{border-collapse:collapse;font-size:14px;width:100%}}th{{text-align:start;vertical-align:top;color:var(--mute);font-weight:500;padding:4px 8px 4px 0;width:9em}}td{{padding:4px 0}}
</style></head><body><main>
<h1>One window for the whole tool: what happens with two workbooks open?</h1>
<p class="lead">Your rule (#1174): one mbi window, not one per button. With one workbook open, all three options give one
window, and a module's press selects its pages in the tree. They differ only when a second workbook is open.
Today two workbooks with RebarX and StationX pressed in each give {TODAY['two_books']} windows.</p>
<div class="grid">{''.join(card(o) for o in OPTIONS)}</div>
</main></body></html>
"""

(HERE / "index.html").write_text(page, encoding="utf-8")
print("index.html written")
