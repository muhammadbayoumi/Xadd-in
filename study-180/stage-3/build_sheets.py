"""Builds #180's stage 3 sheets from the pictures in ./pictures (MOCK, never merges).

Run from this folder: python -I build_sheets.py   -> sheet-1-placement.html, sheet-2-busy-and-order.html,
sheet-3-words.html. Render each with headless Edge, 1960 px wide, scale factor 1:
  msedge --headless=new --hide-scrollbars --force-device-scale-factor=1 --allow-file-access-from-files
         --window-size=1960,<height> --screenshot=<sheet>.png file:///<this folder>/<sheet>.html
  heights used: sheet-1 1520, sheet-2 2060, sheet-3 2520.

Pictures: Excel's development build at 150 % (144 DPI), Office theme Colorful, the mock at 0f293f7 and its parent,
captured 2026-12-09. Ribbon strips come from Excel's window (PrintWindow), tooltips from the screen (BitBlt with
CAPTUREBLT), dialogs from the gallery (mbi.gallery --capture). The Windows user name in RateX's Profile group and
the account initials are covered by grey boxes marked "hidden".
"""
import html

CSS = """
body{margin:0;padding:20px;font-family:'Segoe UI',sans-serif;background:#fff;color:#1b1b1b;width:1920px}
h1{font-size:26px;font-weight:600;margin:0 0 4px} .sub{font-size:15px;color:#555;margin:0 0 18px}
h2{font-size:21px;font-weight:600;margin:26px 0 8px;display:flex;align-items:center;gap:10px}
.tag{display:inline-block;font-size:14px;font-weight:600;padding:2px 9px;border-radius:12px;background:#e8f0fe;color:#1a4fa0}
.tag.alt{background:#fdf0e1;color:#8a4b00}
.pic{margin:6px 0 4px;border:1px solid #c8c8c8;display:block}
.cap{font-size:15px;color:#333;margin:0 0 14px} .cap b{color:#000}
.n{display:inline-block;min-width:26px;height:26px;line-height:26px;border-radius:13px;background:#c4005a;color:#fff;
   font-size:14px;font-weight:700;text-align:center;margin-right:8px}
table{border-collapse:collapse;font-size:15px;margin:8px 0 6px;width:100%} th,td{border:1px solid #cfcfcf;padding:7px 10px;
   text-align:left;vertical-align:top} th{background:#f3f3f3;font-weight:600}
.row{display:flex;gap:24px;align-items:flex-start;flex-wrap:wrap} .cell{flex:0 0 auto}
.note{font-size:14px;color:#555;margin-top:10px}
"""


def page(title, sub, body):
    return (f'<!DOCTYPE html><html><head><meta charset="utf-8"><title>{html.escape(title)}</title><style>{CSS}</style>'
            f'</head><body><h1>{html.escape(title)}</h1><p class="sub">{sub}</p>{body}</body></html>')


def pic(n, src, caption, width=None):
    w = f' style="width:{width}px"' if width else ''
    return f'<img class="pic" src="pictures/{src}"{w}><p class="cap"><span class="n">{n}</span>{caption}</p>'


SUB = "Excel's development build, 150 % (144 DPI), Office theme Colorful, 2026-12-09. The user name is hidden."

sheet1 = page(
    "#180 stage 3, row 17: where StationX lives",
    SUB,
    '<h2><span class="tag">A</span> The owner\'s design (2026-12-01): a Module tab, hidden until the Module toggle shows it</h2>'
    + pic(1, "a1-ratex-module-toggle-on.png", "<b>RateX</b>, the Module toggle on: it sits in the Profile group after Repository, in a column of its own.")
    + pic(2, "a2-module-tab.png", "<b>The Module tab</b>, where the toggle takes you: one group, StationX, holding one button, \"StationX\" (no image until the owner picks it).")
    + '<h2><span class="tag alt">B</span> Microsoft\'s alternative: no tab of its own; the StationX group on RateX</h2>'
    + pic(3, "b1-ratex-stationx-group.png", "<b>RateX</b> with the StationX group between \"Hydrocarbon and Energy Hub\" and \"mbiX add-in\". No Module toggle, no Module tab.")
    + """<h2>Deciding measurements</h2><table>
<tr><th></th><th>A: the Module tab</th><th>B: the group on RateX</th></tr>
<tr><td>Presses to StationX, first use after Excel starts</td><td>3: RateX, Module, StationX</td><td>2: RateX, StationX</td></tr>
<tr><td>Presses, later uses in the same session</td><td>2: Module, StationX</td><td>2: RateX, StationX</td></tr>
<tr><td>After a restart</td><td>the tab is hidden again: nothing is remembered (design 2.5.2)</td><td>always there</td></tr>
<tr><td>RateX's free width at 1920 px, 150 %</td><td>128 px (the toggle adds a 76 px column to Profile)</td><td>108 px (the group is 96 px)</td></tr>
<tr><td>The next module (RebarX, #231)</td><td>its own group on the Module tab (design 2.1)</td><td>another group on RateX, or a move to a Module tab later</td></tr>
<tr><td>Microsoft, <i>Using tabs</i></td><td>"Don't have tabs with only a few commands": phase 1 holds one. The exception, "strongly related to a specific task and adding the tab greatly simplifies an overly complex Home tab", fits its first half</td><td>follows it</td></tr>
<tr><td>Supabase</td><td>silent: no ribbon</td><td>silent</td></tr>
<tr><td>What it waits for</td><td>a mandate row in Oxygen's mandates file, which does not exist yet (profile §2)</td><td>nothing</td></tr>
</table>""",
)

sheet2 = page(
    "#180 stage 3, row 14 and the tab order",
    SUB,
    '<h2>Row 14: the Module toggle while Excel is in cell-edit mode (F2 in A1)</h2>'
    + pic(1, "e1-ratex-cell-edit.png", "<b>RateX in cell-edit mode.</b> Excel greys none of the add-in's controls: the toggle stays live.")
    + pic(2, "e2-toggle-on-during-cell-edit.png", "<b>The toggle pressed on during cell-edit mode.</b> The Module tab appears and takes you to it; the status bar still reads \"Edit\" and the formula bar's Cancel and Enter stay lit. Pressed off the same way, the tab left and the cell stayed in edit mode.")
    + '<h2>The tab order with both optional tabs shown (SP-M3)</h2>'
    + pic(3, "o1-tab-order-repository-and-module.png", "<b>Repository and Module both on:</b> File, Home, RateX, Repository, Module, Insert. Both tabs sit before Insert, in the order the designer adds them.")
    + pic(4, "o2-ratex-both-toggles-on.png", "<b>RateX with both toggles on.</b> (Repository shows its hover outline: the pointer was on it.)"),
)

TIPS = [
    ("9", "yes", "Opens StationX, for bridge geometry along a road."),
    ("3", "no", "Opens StationX after you update mbiX add-in."),
    ("4", "no", "The switch row's reason, or: Opens StationX when it's switched back on."),
    ("5", "no", "Opens StationX after you restart Excel; if it still fails, reinstall mbiX add-in."),
    ("5r", "yes", "Tries once more to start StationX, which didn't start last time."),
    ("6", "no", "Opening StationX..."),
    ("7", "no", "Opens StationX once your plan is checked."),
    ("8", "yes", "Shows the plans that include StationX."),
]
tips = "".join(f"<tr><td>{r}</td><td>{e}</td><td>StationX</td><td>{html.escape(t)}</td><td>{len(t)}</td></tr>" for r, e, t in TIPS)
sheet3 = page(
    "#180 stage 3: the words (the button reads \"StationX\", the owner's word of 2026-12-09)",
    SUB,
    '<h2>The two tips as Excel draws them</h2><div class="row">'
    + '<div class="cell">' + pic(1, "t2-module-toggle-tip.png", "<b>The Module toggle</b>: Module / Shows the Module tab and takes you to it.") + '</div>'
    + '<div class="cell">' + pic(2, "t1-stationx-button-tip.png", "<b>The StationX button, row 9</b>: StationX / Opens StationX, for bridge geometry along a road.") + '</div></div>'
    + '<h2>The button\'s tip in every row (design 2.5.5, row 5 as #274 amended it)</h2>'
    + '<table><tr><th>Row</th><th>Enabled</th><th>Tip title</th><th>Tip text</th><th>Characters</th></tr>' + tips + '</table>'
    + '<h2>The six dialogs (gallery, 150 %)</h2><div class="row">'
    + "".join('<div class="cell">' + pic(i + 3, f, c) + '</div>' for i, (f, c) in enumerate([
        ("d1-placeholder.png", "<b>Placeholder</b> (Info), M1's first load."),
        ("d2-first-start-failure.png", "<b>First failure</b> (Warning): the button stays enabled for one retry (row 5r)."),
        ("d3-files-missing-or-damaged.png", "<b>Second failure, files missing or damaged</b> (Error)."),
        ("d4-files-of-another-version.png", "<b>Second failure, files of another version</b> (Error)."),
        ("d5-failed-start.png", "<b>Second failure, any other cause</b> (Error)."),
        ("d6-open-failed.png", "<b>Loaded, but its window failed to open</b> (Error)."),
    ])) + '</div>',
)

for name, text in [("sheet-1-placement", sheet1), ("sheet-2-busy-and-order", sheet2), ("sheet-3-words", sheet3)]:
    open(name + ".html", "w", encoding="utf-8", newline="\n").write(text)
    print("wrote", name + ".html")
