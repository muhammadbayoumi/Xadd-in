"""RebarX: the window on main next to concept v26, screen by screen, and the gaps ranked (#1289, 2026-12-21).

The owner, 2026-12-21, after trying the path in Excel: «شكل اللوحة بعيد عن concept جدا خصوصا فى ادخال البيانات والعرض».

Pictures:
  concept-*.webp  concept v26 (docs/rebarx/pages/2026-12-16-piles-module-concept-v26/v26.html), Clay light, rendered by
                 headless Edge at 1500x1000 with the review pins hidden, the window element only;
  today-*.webp     main at c9bf942d through the gallery (tools/gallery, RebarXScenarios, Clay light, 1100x640 logical at
                 150 %), run on a hidden desktop (docs/platform/pages/2026-12-18-window-audit/hidden-run.ps1), scaled to
                 1320 px wide. The empty tables and the Drawing tab open were study-only scenarios added locally, not merged.

usage: python -I build.py <out folder> [<concept shots folder> <gallery shots folder>]
  With the two shot folders, the pictures are copied in (today's scaled to 1320 px); without them, the page is written
  from the pictures already in <out folder>/shots.
"""
import html
import os
import sys

OUT = sys.argv[1]
SHOTS = os.path.join(OUT, "shots")

CONCEPT = {  # file in the concept folder -> name here
    "concept-first-open.png": "concept-start.webp",
    "concept-types.png": "concept-pile-types.webp",
    "concept-cage.png": "concept-cage.webp",
    "concept-piles.png": "concept-piles.webp",
    "concept-settings.png": "concept-settings.webp",
    "concept-schedule.png": "concept-bar-schedule.webp",
    "concept-cage-tab-issues.png": "concept-issues.webp",
}
TODAY = {
    "RebarX-clay-light-no-element.png": "today-start.webp",
    "RebarX-clay-light-drawing-pile-types.png": "today-pile-types.webp",
    "RebarX-clay-light-empty-pile-types.png": "today-pile-types-empty.webp",
    "RebarX-clay-light-drawing-cage.png": "today-cage.webp",
    "RebarX-clay-light-empty-cage.png": "today-cage-empty.webp",
    "RebarX-clay-light-piles.png": "today-piles.webp",
    "RebarX-clay-light-drawing-piles.png": "today-piles-drawing.webp",
    "RebarX-clay-light-settings.png": "today-settings.webp",
}

if len(sys.argv) > 3:
    from PIL import Image
    os.makedirs(SHOTS, exist_ok=True)
    for src, dst in CONCEPT.items():
        Image.open(os.path.join(sys.argv[2], src)).convert("RGB").save(os.path.join(SHOTS, dst), quality=90, method=6)
    for src, dst in TODAY.items():
        im = Image.open(os.path.join(sys.argv[3], src)).convert("RGB")
        im = im.resize((1320, round(im.height * 1320 / im.width)), Image.LANCZOS)
        im.save(os.path.join(SHOTS, dst), quality=90, method=6)

# The screens, side by side: (id, title, concept picture, today's pictures, what differs).
SCREENS = [
    ("start", "Start (first open)", "concept-start.webp", ["today-start.webp"],
     "Close. The concept draws an icon over the heading and Choose element as the primary (filled) button; today both "
     "buttons are plain. The gallery has no workbook to create in, so Choose element shows inactive there; its menu holds "
     "one item, Pile (RebarXContent.cs:80). The menu open could not be captured: the gallery's ShowMenu takes only a "
     "window button, not a page choice."),
    ("pile-types", "Pile types", "concept-pile-types.webp", ["today-pile-types.webp", "today-pile-types-empty.webp"],
     "Today: a bare grid, no Add, units missing from the headers, no results (steel per pile, total, checks), Windows' "
     "blue cell selection, a row-header column and an unlabelled × column after Type. Empty, the table says "
     "«[words pending #296]» and offers nothing to press. The concept: New pile type above the table, units in every "
     "header, Steel per pile, Total (t) and a Checks badge per row, the typed / inherited ↓ / derived legend, and the side "
     "pane drawing every column of the type."),
    ("cage", "Cage", "concept-cage.webp", ["today-cage.webp", "today-cage-empty.webp"],
     "The largest gap. Today the three zone tables list every type at once, and Type and No. are typed on each row. The "
     "concept edits one type at a time: a P1 · P2 · P3 picker, the type's card (diameter, cover, cage length, piles, bar "
     "length, laps, inherited values dashed), the zone strip down the depth, one zone table at a time under "
     "Longitudinal · Spiral · Rings, Add zone and Copy zones from…, and the zone's results (turns, length, bars, clear "
     "spacing), then Steel per pile."),
    ("piles", "Piles", "concept-piles.webp", ["today-piles.webp", "today-piles-drawing.webp"],
     "The grid is close: the same columns. Missing: Add pile, the «*» New pile line, × at the row's end, the page's one "
     "line on units, and the side pane's Plan tab (the site plan, the selected pile marked). Today's pane shows the "
     "selected type's elevation instead."),
    ("settings", "Settings", "concept-settings.webp", ["today-settings.webp"],
     "The nearest screen: the same three sections, Column · Value · Unit · Source. Missing: the reference card "
     "(the code edition, the bar mass formula), the fixed badge on Minimum lap, and the side pane's laps and cover "
     "sketch. The owner has asked for a new split of Settings (#1291)."),
    ("bar-schedule", "Bar schedule (Output)", "concept-bar-schedule.webp", [],
     "Not in the window today: Calculate writes the RebarX BBS sheet in Excel, and the window has no Output page for it. "
     "The concept shows the schedule, the summary and the two mass tables under Output › Bar schedule, with Copy."),
    ("issues", "Issues (side pane)", "concept-issues.webp", [],
     "Not in the window today: the side pane has one tab, Drawing. The concept has Drawing · Details · Help · Issues, "
     "Issues with its count and each issue's rule id, and the status line reads «inputs changed · 1 error» beside a "
     "filled Calculate button. Today the status line holds «Calculate · inputs changed» as grey text."),
]

# The gaps, ranked: data entry first, then display. (no, kind, gap, what it takes, in flight)
GAPS = [
    ("1", "entry", "Nothing typed in the window reaches Excel, and there is no way to add a row: no Add button, no «*» "
     "line; an empty table says «[words pending #296]».",
     "An Excel table store and change signal, the table wired to EditService, then RebarX: Add <thing> above each "
     "table, the «*» line, × per row, Settings editable, live follow at 150 ms, the empty words the owner chose.",
     "Yes: #1277, parts 1 (#1278, PR #1283), 2 (#1280, PR #1282) and 3 (#1285, waits for both)."),
    ("2", "entry", "Cage edits every type at once: Type and No. typed by hand on every zone row, three long tables.",
     "A pile-type picker on Cage that narrows the three zone tables to one type; a new zone takes the type and the next "
     "No. by itself; the type's card above. Platform: a filtered TableView; RebarX: the picker and the defaults.",
     "Partly: #1291 studies the zone page (owner: one page). Not built, no task."),
    ("3", "entry", "No lists: Type, Bar, Cap and the option columns are free cells in the window.",
     "Choice cells in the window's grid, fed from the referenced table (Type from Pile types, Cap from Pile caps) and "
     "the schema's options; Excel's in-cell lists already exist (ExcelTableSheet).",
     "Study only: #1291 (data validation). Not built."),
    ("4", "entry", "Typed, inherited and derived values look alike: italics only, no legend, no units in the headers; "
     "derived cells (From, To) look editable.",
     "The concept's legend and styles (inherited dashed, derived grey and read-only), units in the headers "
     "(Diameter (mm), Easting (m)).",
     "No."),
    ("5", "entry", "The grid looks like Windows: blue cell selection, a ▸ row-header column, the × column without a "
     "heading right after the key.",
     "The window's pack for selection (accent stripe on the row), no row header, × at the row's end. The × place is "
     "an owner's choice: #147 «(a) After the key, fixed» against concept v16 «the same × at the end of each row».",
     "No. Needs the owner's pick on ×."),
    ("6", "display", "The results are not in the input pages: no Steel per pile, Total (t) or Checks on Pile types; no "
     "turns, length, bars or clear spacing on the zones; no Steel per pile on Cage.",
     "Read-only derived columns from the core's calculation, recomputed when a value changes (needs gap 1's live "
     "follow).",
     "No."),
    ("7", "display", "The Drawing pane is closed when a page opens; open, it holds a bare P1 drop-down, an elevation "
     "crowded with spiral lines at the pane's width, and the sections stacked below the fold.",
     "The pane open with Drawing on Pile types, Cage and Piles; the elevation with its zone labels left and right and the "
     "section marks; the three sections in one row with captions; the picker follows the page's type.",
     "No (T6b is merged; #1167 is the Output Drawing page)."),
    ("8", "display", "No Issues tab and no error count: the status line shows «Calculate · inputs changed» as grey text.",
     "Issues as a side-pane tab with its count and rule ids, the error count in the status line, Calculate drawn as the "
     "filled button.",
     "No (#526 holds the status-bar action)."),
    ("9", "display", "No Bar schedule page under Output: the BBS is seen only on the Excel sheet.",
     "The page reading RebarX_BBS, the summary and the two mass tables, as the concept draws them.",
     "Filed, not started: #1097."),
    ("10", "display", "No zone strip on Cage (the depth bar of the three bar types).",
     "A strip drawn from the zones of the chosen type; comes with gap 2.", "No."),
    ("11", "display", "Piles has no site plan (the concept's Plan tab).",
     "A plan drawn from Easting and Northing, the selected pile marked, in the side pane.", "No."),
    ("12", "display", "Small: no icon and no filled Choose element on Start; no breadcrumb or «Cage · P1 Ø1200» title; "
     "no INPUT chip naming the table a page writes; Settings has no reference card or sketch.",
     "Each a few lines once the pieces above exist; Settings follows #1291's split.", "Settings: #1291."),
]

ORDER = [
    ("1", "Finish #1277 (gap 1)", "already building; without it nothing else on the page can be tried in Excel."),
    ("2", "Cage one type at a time (gaps 2 and 10)", "the owner's «ادخال البيانات» first, and the screen furthest from the "
     "concept; take #1291's answer on the zone page into it."),
    ("3", "Lists and validation (gap 3)", "from #1291; cuts typing errors where the owner types the most."),
    ("4", "Look of the grid and values (gaps 4 and 5)", "one platform pass; the × place goes to the owner first."),
    ("5", "Results in the pages, and Issues (gaps 6 and 8)", "the first of «العرض»: what the owner reads while typing."),
    ("6", "Drawing pane (gap 7)", "the drawing is there; it needs the layout the concept drew."),
    ("7", "Bar schedule page (gap 9)", "#1097, already filed."),
    ("8", "Site plan and the small ones (gaps 11 and 12)", "last: they add, they do not block."),
]

assert [g[0] for g in GAPS] == [str(i) for i in range(1, len(GAPS) + 1)]
for _, _, c, t, _ in SCREENS:
    for f in [c] + t:
        assert os.path.exists(os.path.join(SHOTS, f)), f
e = html.escape


def fig(f, cap):
    return f'<figure><img src="shots/{f}" alt="{e(cap)}" loading="lazy"><figcaption>{e(cap)}</figcaption></figure>'


screens = "".join(
    f'<section class="scr" id="{sid}"><h3>{e(title)}</h3><div class="pair">'
    f'<div class="col"><p class="lab">Concept v26</p>{fig(c, title + ", concept v26")}</div>'
    f'<div class="col"><p class="lab">Main today</p>'
    + ("".join(fig(t, title + (", empty" if "empty" in t else ", drawing pane open" if "drawing" in t else "") + ", main today") for t in ts)
       if ts else '<div class="none">Not in the window</div>')
    + f'</div></div><p>{e(text)}</p></section>'
    for sid, title, c, ts, text in SCREENS)

rows = "".join(
    f'<tr><td class="n">{n}</td><td><span class="k {k}">{"Data entry" if k == "entry" else "Display"}</span></td>'
    f'<td>{e(g)}</td><td>{e(w)}</td><td>{e(f)}</td></tr>' for n, k, g, w, f in GAPS)

order = "".join(f'<li><b>{e(t)}</b> · {e(why)}</li>' for _, t, why in ORDER)

page = f"""<!DOCTYPE html>
<html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>RebarX window against the concept</title>
<meta name="claude:search" content="A side-by-side comparison of the RebarX window as built today and its concept page, screen by screen, with the gaps numbered and ranked, data entry first, and a recommended order of work. Screenshots in two columns, a ranked table, a numbered list.">
<style>
:root{{color-scheme:light dark;--bg:light-dark(#dff1f7,#06222e);--card:light-dark(#fff,#0d3242);--ink:light-dark(#06222e,#e6f3f8);--mute:light-dark(#3d5a66,#9fbccb);--hot:#ff2e7e;--line:light-dark(#b9d9e4,#1d4a5c)}}
:root[data-theme=light]{{color-scheme:light}}:root[data-theme=dark]{{color-scheme:dark}}
*{{box-sizing:border-box;min-width:0}}
body{{margin:0;background:var(--bg);color:var(--ink);font:16px/1.55 Inter,system-ui,sans-serif;overflow-x:clip}}
main{{max-width:1240px;margin:auto;padding:24px 16px 64px}}
h1,h2,h3{{font-family:"Space Grotesk",Inter,sans-serif;font-weight:500;line-height:1.1}}
h1{{font-size:clamp(30px,5vw,46px);margin:.2em 0}}h2{{font-size:28px;margin-top:48px}}h3{{font-size:22px;margin:0 0 10px}}
.lead{{font-size:18px;max-width:70ch}}.q{{color:var(--hot);font-weight:600}}
.scroll{{overflow-x:auto}}nav.scroll{{display:flex;gap:14px;white-space:nowrap;padding:8px 0;border-bottom:1px solid var(--line)}}
nav a{{color:var(--ink)}}
.scr{{background:var(--card);border-radius:10px;padding:16px;margin:18px 0}}
.pair{{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(100%,420px),1fr));gap:16px}}
.lab{{margin:0 0 6px;font-weight:600;color:var(--mute)}}
figure{{margin:0 0 10px}}img{{width:100%;height:auto;border:1px solid var(--line);border-radius:6px;display:block}}
figcaption{{font-size:13px;color:var(--mute)}}
.none{{display:grid;place-items:center;min-height:200px;border:2px dashed var(--hot);border-radius:6px;font-weight:600;color:var(--hot)}}
table{{border-collapse:collapse;width:100%;background:var(--card)}}th,td{{text-align:start;vertical-align:top;padding:8px;border-bottom:1px solid var(--line);font-size:15px}}
td.n{{font-weight:700;font-size:18px}}.k{{font-size:13px;padding:2px 8px;border-radius:10px;white-space:nowrap}}
.k.entry{{background:var(--hot);color:#fff}}.k.display{{border:1px solid var(--mute)}}
ol li{{margin:6px 0}}.small{{font-size:13px;color:var(--mute)}}
@media(max-width:600px){{table{{font-size:13px}}.stack thead{{display:none}}.stack tr{{display:grid;padding-block:10px}}.stack td{{display:flow-root;border:0;padding:3px 0;padding-inline-start:8em;text-align:start}}.stack td::before{{content:attr(data-l);float:inline-start;width:7.5em;margin-inline-start:-8em;white-space:normal}}.stack td:empty{{display:none}}}}
</style>
<link rel="stylesheet" href="https://fonts.googleapis.com/css2?family=Inter:wght@400;600&family=Space+Grotesk:wght@500&display=swap">
<script>new MutationObserver(()=>{{for(const c of document.querySelectorAll('.stack td:not([data-l])')){{let i=0,p=c;while(p=p.previousElementSibling)i+=p.colSpan;c.dataset.l=c.closest('table').rows[0].cells[i]?.textContent||''}}}}).observe(document,{{childList:true,subtree:true}})</script>
</head><body><main>
<p class="small">RebarX · #1289 · 2026-12-21 · main at c9bf942d against concept v26</p>
<h1>The window is furthest from the concept on Cage, and nothing typed in it reaches Excel yet</h1>
<p class="lead">The owner: <bdi class="q" dir="rtl">«شكل اللوحة بعيد عن concept جدا خصوصا فى ادخال البيانات والعرض»</bdi>. Twelve gaps, six in data entry and six in display. #1277 already covers the first, the biggest: without it nothing can be typed. The recommended next build is Cage, one pile type at a time.</p>
<nav class="scroll"><a href="#gaps">Gaps</a><a href="#order">Order</a><a href="#start">Start</a><a href="#pile-types">Pile types</a><a href="#cage">Cage</a><a href="#piles">Piles</a><a href="#settings">Settings</a><a href="#bar-schedule">Bar schedule</a><a href="#issues">Issues</a></nav>
<h2 id="gaps">The gaps, ranked</h2>
<div class="scroll"><table class="stack"><thead><tr><th>#</th><th>Kind</th><th>Gap</th><th>What it takes</th><th>In flight</th></tr></thead><tbody>{rows}</tbody></table></div>
<h2 id="order">Recommended order</h2>
<ol>{order}</ol>
<h2>Screen by screen</h2>
{screens}
<p class="small">Concept v26: docs/rebarx/pages/2026-12-16-piles-module-concept-v26/v26.html, rendered by headless Edge. Main today: the gallery's RebarX scenarios on a hidden desktop; the sample data is the gallery's, so the concept's values differ from today's. Built by docs/rebarx/pages/2026-12-21-concept-gap/build.py.</p>
</main></body></html>
"""
with open(os.path.join(OUT, "index.html"), "w", encoding="utf-8") as fh:
    fh.write(page)
print("wrote", os.path.join(OUT, "index.html"), len(GAPS), "gaps,", len(SCREENS), "screens")
