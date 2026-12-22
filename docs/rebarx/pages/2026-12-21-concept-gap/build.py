"""RebarX: the window next to concept v26 and the approved data entry page, screen by screen, and the gaps with their
issues (#1289; #1357 part 2). Revision 3, 2026-12-21 night, after PR #1375's gate; revisions 1 (morning) and 2
(evening) stay beside it as rev-1.html and rev-2.html, unchanged, linked from the strip at the top. Revision 3 replaces
the pictures: #1375's gate found the gallery's Drawing states drew on a bare canvas (Clay light's paper, 96 DPI) and
Calculate inactive, where Excel draws the window's canvas at its DPI and Calculate active.

The owner, 2026-12-21: «شكل اللوحة بعيد عن concept جدا خصوصا فى ادخال البيانات والعرض» (#1289), and after trying the
path in Excel: «كمان شكل window بعيد تماما عن اللشكل فى concept» (#1357 -7913114203).

Pictures:
  concept-*.webp  concept v26 (docs/rebarx/pages/2026-12-16-piles-module-concept-v26/v26.html), as revision 1 took them;
  mock-a-cage.webp  the approved data entry page's mock A (docs/rebarx/pages/2026-12-21-data-entry, option A of Q1),
                 rendered by headless Edge at 2x in light (--blink-settings=preferredColorScheme=1), its Cage panel only;
  r3-*.webp        main at 3ee8da68 (#1375 merged) through the gallery's "data" states (RebarX given the host's store,
                 result sheets and hashing, its canvases the window's), Clay light,
                 1100x640 logical at 150 %, run on a hidden desktop (docs/platform/pages/2026-12-18-window-audit/
                 hidden-run.ps1), scaled to 1320 px wide;
  now-*.webp       revision 2's, kept for rev-2.html; today-*.webp revision 1's, kept for rev-1.html.

usage: python -I build.py <out folder> [<gallery shots folder> <mock folder>]
  With the two folders, the new pictures are copied in (the gallery's scaled to 1320 px); without them, the page is
  written from the pictures already in <out folder>/shots.
"""
import html
import os
import re
import sys

OUT = sys.argv[1]
SHOTS = os.path.join(OUT, "shots")

NOW = {  # gallery capture -> name here
    "RebarX-clay-light-no-element.png": "r3-start.webp",
    "RebarX-clay-light-data-pile-types.png": "r3-pile-types.webp",
    "RebarX-clay-light-data-new-pile-types.png": "r3-pile-types-new.webp",
    "RebarX-clay-light-data-cage.png": "r3-cage.webp",
    "RebarX-clay-light-data-new-cage.png": "r3-cage-new.webp",
    "RebarX-clay-light-data-piles.png": "r3-piles.webp",
    "RebarX-clay-light-data-pile-caps.png": "r3-pile-caps.webp",
    "RebarX-clay-light-data-settings.png": "r3-settings.webp",
    "RebarX-clay-light-data-drawing.png": "r3-drawing.webp",
    "RebarX-clay-light-data-sheet-2.png": "r3-sheet-2.webp",
}
MOCK = {"mock-a-cage.png": "mock-a-cage.webp"}

if len(sys.argv) > 3:
    from PIL import Image
    os.makedirs(SHOTS, exist_ok=True)
    for src, dst in NOW.items():
        im = Image.open(os.path.join(sys.argv[2], src)).convert("RGB")
        im = im.resize((1320, round(im.height * 1320 / im.width)), Image.LANCZOS)
        im.save(os.path.join(SHOTS, dst), quality=90, method=6)
    for src, dst in MOCK.items():
        Image.open(os.path.join(sys.argv[3], src)).convert("RGB").save(os.path.join(SHOTS, dst), quality=92, method=6)

# The screens: (id, title, concept picture or None, mock A picture or None, today's pictures with their captions, text).
SCREENS = [
    ("cage", "Cage", "concept-cage.webp", "mock-a-cage.webp",
     [("r3-cage.webp", "with the samples"), ("r3-cage-new.webp", "a workbook just given its tables")],
     "Still the furthest screen. Today the three zone tables list every pile type at once, Type and No. typed on each "
     "row. Mock A, the approved page the owner pasted on #1357: the P1 · P2 · P3 row with the type's line (Ø, cover, "
     "cage length, piles), «Longitudinal zones» with «+ Add zone», units in every header, one italic From–to column, "
     "× at each row's end and «* New zone». Since revision 1: every table takes data (Add zone, the «*» row, ×, #1285), "
     "and the headings paint their names instead of red boxes (#1367). One type at a time is in flight (#1299)."),
    ("pile-types", "Pile types", "concept-pile-types.webp", None,
     [("r3-pile-types.webp", "with the samples"), ("r3-pile-types-new.webp", "a workbook just given its tables")],
     "Takes data since revision 1: Add pile type above the table, the «*» row, ×; empty, it says «No pile types yet.» "
     "with its Add. Missing against v26: units in the headers, the results on each row (Steel per pile, Total (t), the "
     "Checks badge) and the typed / inherited / derived legend; the grid keeps Windows' blue selection and ▸ row header."),
    ("piles", "Piles", "concept-piles.webp", None, [("r3-piles.webp", "with the samples")],
     "Close: Add pile, the «*» row and × came with #1285. Missing: units in the headers, × at each row's end (v26), the "
     "page's line on units, and the side pane's Plan tab."),
    ("pile-caps", "Pile caps", None, None, [("r3-pile-caps.webp", "with the samples")],
     "Concept v26 draws no Pile caps page. Its table is a plain grid, as Piles' is, with the same gaps of look."),
    ("settings", "Settings", "concept-settings.webp", None, [("r3-settings.webp", "with the samples")],
     "The nearest screen, and it takes typing since #1300 and #1343: a value typed goes to the Settings sheet. Missing: "
     "v26's reference card (the code edition, the bar mass formula), the fixed badge on Minimum lap, and the side pane's "
     "laps and cover sketch."),
    ("drawing", "Drawing pane", None, None,
     [("r3-drawing.webp", "opened as Calculate opens it, on its drawings"), ("r3-sheet-2.webp", "on Sheet 2")],
     "Opened beside Pile types as Calculate opens it, on the window's own canvas at its DPI (#1375's gate). «Drawing» "
     "shows twice (the tab, then the toolbar's title); the type is a bare full-width drop-down; the spiral's turns are "
     "drawn densely over the cage's length, and at 144 DPI the elevation alone fills the pane's height, so the three "
     "sections are reached only by scrolling. v26 draws the pane on Pile types, Cage and Piles with the zone labels left "
     "and right and the three sections in one row. Sheet 2 opens fitted whole: the zoom the coordinator saw in Excel "
     "(#1357 fault e) is not reproduced on the window's canvas either, and its steps are asked for."),
    ("start", "Start (first open)", "concept-start.webp", None, [("r3-start.webp", "no element yet")],
     "Unchanged since revision 1: v26 draws an icon over the heading and Choose element as the filled button; today "
     "both buttons are plain."),
    ("bar-schedule", "Bar schedule (Output)", "concept-bar-schedule.webp", None, [],
     "Not in the window: Calculate writes the RebarX BBS sheet in Excel. #1097, the page under Output, is this lane's "
     "next, after this comparison (GLM builds it)."),
    ("issues", "Issues (side pane)", "concept-issues.webp", None, [],
     "Not in the window. The owner chose on 2026-12-21: build the findings view first (#870), each core Error on its cell "
     "and in a findings list; planned by data entry 4. Until then the Drawing pane names the types left out (#1358)."),
]

# The gaps: (no, kind, gap, state, issues). Revision 1's twelve, with what changed and where each is kept now.
GAPS = [
    ("1", "entry", "Nothing typed in the window reached Excel; no Add, no «*» line.",
     "Closed: #1285 (Add, the «*» row, ×, live follow), #1300 and #1343 (Settings takes typing), #1337 (keys reach the "
     "window in Excel), #1367 (after Add the keys go to the new row; the headings paint).", "#1277"),
    ("2", "entry", "Cage edits every type at once: Type and No. typed on every zone row, three long tables.",
     "In flight: #1346 merged (row filter, page-filled columns); #1364 (filter, fill and rebind, GLM); 1299c, the "
     "type row, this lane, through mbi-design first.", "#1299"),
    ("3", "entry", "No lists: Type, Bar, Cap and the option columns are free cells in the window.",
     "Partly: Settings' Bar sizes (#1353). The window's list cells (1301c) wait for #1364.", "#1301"),
    ("4", "entry", "Typed, inherited and derived values look alike: no legend, no units in the headers, From and To "
     "two editable-looking columns where mock A has one italic From–to.", "Filed.", "#1377"),
    ("5", "entry", "The grid looks like Windows: blue selection in every table at once, the ▸ row header, × right "
     "after the key, a bare «*», grids narrower than the page; Tab stops on × and the read-only columns, so a value "
     "typed there is lost (#1357 fault c).", "Filed, with two questions for the owner: where × goes, and whether Tab "
     "skips the cells that take no input.", "#1377"),
    ("6", "display", "The input pages show no results: Steel per pile, Total (t), Checks; the zones' turns, lengths, bars "
     "and clear spacing.", "Filed; design first.", "#1378"),
    ("7", "display", "The Drawing pane: «Drawing» twice, a bare type list, dense spiral turns, the sections below the "
     "fold (the elevation fills the pane's height at 144 DPI).",
     "Filed; re-checked on the window's canvas. Sheet 2's zoom (#1357 fault e) not reproduced; steps asked for.", "#1379"),
    ("8", "display", "No Issues tab and no error count; Calculate is a line of text in the status line, not the "
     "concept's filled button.",
     "Decided by the owner on 2026-12-21: the findings view first (#870), planned by data entry 4; #526 holds the "
     "status line's action.", "#870"),
    ("9", "display", "No Bar schedule page under Output.", "This lane's next, after the comparison; GLM builds it.",
     "#1097"),
    ("10", "display", "No zone strip on Cage.", "Comes with one type at a time (#1299 -7916798055).", "#1299"),
    ("11", "display", "Piles has no site plan.", "Filed.", "#1380"),
    ("12", "display", "Small: Start's icon and filled button, the breadcrumb and type title, the INPUT chip, «+» on Add, "
     "Settings' reference card and sketch.", "Filed.", "#1380"),
]

ORDER = [
    ("Cage one type at a time (gaps 2 and 10)", "in flight: #1364, then the type row (1299c) through mbi-design."),
    ("The grid and its values (gaps 4 and 5)", "#1377, once the owner answers its two questions; one platform pass."),
    ("Lists (gap 3)", "1301c, after #1364."),
    ("Issues and findings (gap 8)", "#870, the owner's choice B."),
    ("Results in the pages (gap 6)", "#1378, its design first: the first of «العرض»."),
    ("The Drawing pane (gap 7)", "#1379."),
    ("Bar schedule page (gap 9)", "#1097, this lane, GLM."),
    ("Site plan and the small ones (gaps 11 and 12)", "#1380, last: they add, they do not block."),
]

assert [g[0] for g in GAPS] == [str(i) for i in range(1, len(GAPS) + 1)]
for _, _, c, m, ts, _ in SCREENS:
    for f in [x for x in (c, m) if x] + [t for t, _ in ts]:
        assert os.path.exists(os.path.join(SHOTS, f)), f
assert all(os.path.exists(os.path.join(OUT, f)) for f in ("rev-1.html", "rev-2.html")), "revisions 1 and 2 stay beside this one"
e = html.escape
REPO = "https://github.com/muhammadbayoumi/Xadd-in/issues/"


def linked(text):
    """Escapes the text and links each #number to its issue or pull request (GitHub sends a PR's issue URL on)."""
    return re.sub(r"#(\d{3,5})(?!\d)", lambda m: f'<a href="{REPO}{m.group(1)}">#{m.group(1)}</a>', e(text))


def fig(f, cap):
    return f'<figure><img src="shots/{f}" alt="{e(cap)}" loading="lazy"><figcaption>{e(cap)}</figcaption></figure>'


def col(label, body):
    return f'<div class="col"><p class="lab">{linked(label)}</p>{body}</div>'


def today(title, ts):
    return col("Main today (3ee8da68)", "".join(fig(t, title + ", " + cap + ", main today") for t, cap in ts)
               if ts else '<div class="none">Not in the window</div>')


def pairs(title, c, m, ts):
    """A screen's pictures. With mock A, two rows of two, so each is large enough to read: mock A beside today's first
    picture, then the concept beside the rest; without it, one row of the concept and today's."""
    concept = col("Concept v26", fig(c, title + ", concept v26")) if c else ""
    if not m:
        return f'<div class="pair">{concept}{today(title, ts)}</div>'
    return (f'<div class="pair two">{col("Mock A, approved (#1291)", fig(m, title + ", mock A"))}{today(title, ts[:1])}</div>'
            f'<div class="pair two">{concept}{today(title, ts[1:])}</div>')


screens = "".join(
    f'<section class="scr" id="{sid}"><h3>{e(title)}</h3>{pairs(title, c, m, ts)}<p>{linked(text)}</p></section>'
    for sid, title, c, m, ts, text in SCREENS)

rows = "".join(
    f'<tr><td class="n">{n}</td><td><span class="k {k}">{"Data entry" if k == "entry" else "Display"}</span></td>'
    f'<td>{linked(g)}</td><td>{linked(s)}</td><td>{linked(i)}</td></tr>' for n, k, g, s, i in GAPS)

order = "".join(f'<li><b>{e(t)}</b> · {linked(why)}</li>' for t, why in ORDER)

page = f"""<!DOCTYPE html>
<html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>RebarX window against the concept</title>
<meta name="claude:search" content="The RebarX window as built today next to its concept and the approved data entry page, screen by screen, with each gap's state and the issue that holds it, and the order of work. Revision 2; revision 1 is kept beside it.">
<style>
:root{{color-scheme:light dark;--bg:light-dark(#dff1f7,#06222e);--card:light-dark(#fff,#0d3242);--ink:light-dark(#06222e,#e6f3f8);--mute:light-dark(#3d5a66,#9fbccb);--hot:#ff2e7e;--line:light-dark(#b9d9e4,#1d4a5c)}}
:root[data-theme=light]{{color-scheme:light}}:root[data-theme=dark]{{color-scheme:dark}}
*{{box-sizing:border-box;min-width:0}}
body{{margin:0;background:var(--bg);color:var(--ink);font:16px/1.55 Inter,system-ui,sans-serif;overflow-x:clip}}
main{{max-width:1240px;margin:auto;padding:24px 16px 64px}}
h1,h2,h3{{font-family:"Space Grotesk",Inter,sans-serif;font-weight:500;line-height:1.1}}
h1{{font-size:clamp(30px,5vw,46px);margin:.2em 0}}h2{{font-size:28px;margin-top:48px}}h3{{font-size:22px;margin:0 0 10px}}
.lead{{font-size:18px;max-width:70ch}}.q{{color:var(--hot);font-weight:600}}
a{{color:inherit}}
.revs{{display:flex;gap:10px;flex-wrap:wrap;font-size:14px;margin-bottom:8px}}.revs span,.revs a{{padding:3px 10px;border-radius:12px;border:1px solid var(--line)}}.revs span{{background:var(--hot);color:#fff;border-color:var(--hot)}}
.scroll{{overflow-x:auto}}nav.scroll{{display:flex;gap:14px;white-space:nowrap;padding:8px 0;border-bottom:1px solid var(--line)}}
nav a{{color:var(--ink)}}
.scr{{background:var(--card);border-radius:10px;padding:16px;margin:18px 0}}
.pair{{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(100%,420px),1fr));gap:16px;align-items:start}}.pair.two+.pair.two{{margin-top:12px}}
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
<div class="revs"><span>Revision 3 · night · after the gate of <a href="{REPO}1375">#1375</a></span><a href="rev-2.html">Revision 2 · evening</a><a href="rev-1.html">Revision 1 · morning</a></div>
<p class="small">RebarX · <a href="{REPO}1289">#1289</a> · <a href="{REPO}1357">#1357</a> part 2 · 2026-12-21 · main at 3ee8da68 against concept v26 and mock A</p>
<h1>Typing now reaches Excel; Cage is still furthest from the concept, and one type at a time is in flight</h1>
<p class="lead">The owner: <bdi class="q" dir="rtl">«كمان شكل window بعيد تماما عن اللشكل فى concept»</bdi>. Since this morning gap 1 is closed, and every page takes data. Revision 3 redraws the pictures as Excel draws them: the window's own drawing canvas at its DPI, and Calculate active (the gate of <a href="{REPO}1375">#1375</a>). Each of the other eleven gaps now has its issue; two questions about the grid wait for the owner (<a href="{REPO}1377">#1377</a>): where × goes, and whether Tab skips the cells that take no input.</p>
<nav class="scroll"><a href="#gaps">Gaps</a><a href="#order">Order</a><a href="#cage">Cage</a><a href="#pile-types">Pile types</a><a href="#piles">Piles</a><a href="#pile-caps">Pile caps</a><a href="#settings">Settings</a><a href="#drawing">Drawing pane</a><a href="#start">Start</a><a href="#bar-schedule">Bar schedule</a><a href="#issues">Issues</a></nav>
<h2 id="gaps">The gaps, and where each is kept</h2>
<div class="scroll"><table class="stack"><thead><tr><th>#</th><th>Kind</th><th>Gap</th><th>State</th><th>Issue</th></tr></thead><tbody>{rows}</tbody></table></div>
<h2 id="order">Order of work</h2>
<ol>{order}</ol>
<h2>Screen by screen</h2>
{screens}
<p class="small">Concept v26: docs/rebarx/pages/2026-12-16-piles-module-concept-v26/v26.html, rendered by headless Edge. Mock A: docs/rebarx/pages/2026-12-21-data-entry, rendered by headless Edge in light. Main today: the gallery's RebarX "data" states (<a href="{REPO}1375">PR #1375</a>) on a hidden desktop; the sample data is the gallery's, so the concept's values differ from today's. Built by docs/rebarx/pages/2026-12-21-concept-gap/build.py.</p>
</main></body></html>
"""
with open(os.path.join(OUT, "index.html"), "w", encoding="utf-8") as fh:
    fh.write(page)
print("wrote", os.path.join(OUT, "index.html"), len(GAPS), "gaps,", len(SCREENS), "screens")
