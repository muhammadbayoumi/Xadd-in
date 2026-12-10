"""Builds #180's stage 4 sheets from ./pictures and ../stage-3/pictures (MOCK, never merges).

Run from this folder: python -I build_sheets.py   -> sheet-1-rows.html, sheet-2-sizes.html, sheet-3-dialogs.html,
sheet-4-platform.html. Render each with headless Edge, 1960 px wide, scale factor 1, at the height of its content:
  msedge --headless=new --hide-scrollbars --force-device-scale-factor=1 --allow-file-access-from-files
         --window-size=1960,<height> --screenshot=<sheet>.png file:///<this folder>/<sheet>.html

Pictures: Excel's development build of this branch at ba31c4c, at 150 % (144 DPI), Office theme White unless a picture
names another, captured 2026-12-09 and 2026-12-10. The button's label is "StationX" (the live file's label key, the
default from 0f293f7 on). How each state is reached: the stage 4 post on #180, and the mock's own comment in
mbiXaddin/mbiXRibbon.cs ("MOCK (#180, stages 3 and 4)"). Ribbon strips come from Excel's window (PrintWindow); tips,
popups and dialogs from the screen (BitBlt with CAPTUREBLT); the six dialogs at their own size from the gallery
(mbi.gallery --capture, stage 3). The Windows user name and the account initials are covered by grey boxes marked
"hidden". Each numbered marker is a row of the stage 4 reference sheet on #180 (stage 2's map, plus rows 44 to 46).
"""
import html
import os
import struct

HERE = os.path.dirname(os.path.abspath(__file__))

CSS = """
body{margin:0;padding:20px;font-family:'Segoe UI',sans-serif;background:#fff;color:#1b1b1b;width:1920px}
h1{font-size:26px;font-weight:600;margin:0 0 4px} .sub{font-size:15px;color:#555;margin:0 0 14px}
h2{font-size:21px;font-weight:600;margin:24px 0 8px}
.fig{position:relative;display:inline-block;border:1px solid #c8c8c8;line-height:0;overflow:visible}
.fig img{display:block} .crop{overflow:hidden;position:relative}
.mk{position:absolute;width:28px;height:28px;line-height:28px;border-radius:14px;background:#c4005a;color:#fff;
    font-size:14px;font-weight:700;text-align:center;box-shadow:0 0 0 2px #fff,0 1px 4px rgba(0,0,0,.45)}
.cap{font-size:15px;color:#333;margin:4px 0 14px;line-height:1.35} .cap b{color:#000}
.grid{display:grid;gap:10px 28px;align-items:start}
table{border-collapse:collapse;font-size:15px;margin:8px 0 6px} th,td{border:1px solid #cfcfcf;padding:6px 10px;
    text-align:left;vertical-align:top} th{background:#f3f3f3;font-weight:600}
.lab{font-size:15px;font-weight:600;padding-top:8px}
.note{font-size:15px;color:#333;margin:8px 0 14px;line-height:1.35;max-width:1500px}
"""

SUB = ("Excel's development build at 150 % (144 DPI), Office theme White unless named, 2026-12-09 and 2026-12-10. "
       "Each magenta marker is a row of the stage 4 reference sheet on #180. The user name and the account initials "
       "are hidden.")


def size(path):
    with open(os.path.join(HERE, path), 'rb') as f:
        head = f.read(24)
    return struct.unpack('>II', head[16:24])


def _marks(marks, scale):
    return ''.join(f'<span class="mk" style="left:{round(x * scale) - 14}px;top:{round(y * scale) - 14}px">'
                   f'{html.escape(str(n))}</span>' for n, x, y in marks)


def fig(path, scale=1.0, marks=()):
    """A picture at `scale`, with markers (number, x, y) placed at source-pixel coordinates."""
    w, h = size(path)
    dw, dh = round(w * scale), round(h * scale)
    return (f'<div class="fig" style="width:{dw}px;height:{dh}px"><img src="{path}" '
            f'style="width:{dw}px;height:{dh}px">{_marks(marks, scale)}</div>')


def crop(path, x, y, w, h, scale=1.0, marks=()):
    """The part (x, y, w, h) of a picture at `scale`; marker coordinates are relative to the part."""
    W, H = size(path)
    return (f'<div class="fig" style="width:{round(w * scale)}px;height:{round(h * scale)}px">'
            f'<div class="crop" style="width:{round(w * scale)}px;height:{round(h * scale)}px">'
            f'<img src="{path}" style="position:absolute;left:{-round(x * scale)}px;top:{-round(y * scale)}px;'
            f'width:{round(W * scale)}px;height:{round(H * scale)}px"></div>{_marks(marks, scale)}</div>')


def cell(figure, caption):
    return f'<div>{figure}<p class="cap">{caption}</p></div>'


def page(title, body):
    return (f'<!DOCTYPE html><html><head><meta charset="utf-8"><title>{html.escape(title)}</title><style>{CSS}</style>'
            f'</head><body><h1>{html.escape(title)}</h1><p class="sub">{SUB}</p>{body}</body></html>')


P = 'pictures/'
S3 = '../stage-3/pictures/'

# In every row picture the button's tip box ends near x 312; its markers sit just right of it.
ROWS = [
    ('r09-ready.png', [(15, 292, 62), (20, 118, 70), (21, 118, 122), (18, 118, 183), (22, 336, 214), (24, 336, 250)],
     '<b>Row 9, ready</b>: enabled. «Opens StationX, for bridge geometry along a road.» No image until the owner '
     'picks one (rows 4, 20 and 32 to 35), so Office draws the label alone.'),
    ('r03-update-needed.png', [(3, 118, 122), (25, 336, 250)],
     '<b>Row 3, a required update</b>: dimmed. «Opens StationX after you update mbiX add-in.»'),
    ('r04-switched-off.png', [(3, 118, 122), (26, 336, 250)],
     '<b>Row 4, switched off remotely</b>: dimmed. The switch row\'s own reason, else «Opens StationX when it\'s '
     'switched back on.»'),
    ('r05-failed.png', [(3, 118, 122), (27, 336, 258)],
     '<b>Row 5, failed for the session</b>: dimmed. «Opens StationX after you restart Excel; if it still fails, '
     'reinstall mbiX add-in.» The longest tip: three lines.'),
    ('r05r-retry-pending.png', [(28, 336, 250)],
     '<b>Row 5 with a retry pending (#274)</b>: enabled. «Tries once more to start StationX, which didn\'t start '
     'last time.»'),
    ('r06-opening.png', [(3, 118, 122), (29, 336, 250)],
     '<b>Row 6, opening</b>: dimmed, the label kept. «Opening StationX...» Caught during a real press '
     '(the mock held row 6 for 8 s).'),
    ('r07-plan-check.png', [(3, 118, 122), (30, 336, 250)],
     '<b>Row 7, checking the plan</b>: dimmed. «Opens StationX once your plan is checked.» Not in phase 1: every '
     'StationX capability is Free, and Free never locks (design 2.7).'),
    ('r08-plan-teaser.png', [(31, 336, 250)],
     '<b>Row 8, a higher plan needed</b>: enabled. «Shows the plans that include StationX.» Not in phase 1.'),
]

sheet1 = page(
    '#180 stage 4 · 1: the Module toggle, and the StationX button in every row',
    '<h2>RateX: the Module toggle</h2>'
    + cell(fig(P + 'r01-02-group-hidden.png', 0.95, [(10, 185, 75), (19, 246, 10)]),
           '<b>Rows 1 and 2 of design 2.5.5</b> (a Dark module in a public build; a switch set to hide, which only '
           'D-M4 B or C allows): no StationX group (row 19), so no Module toggle (row 10) and no Module tab.')
    + cell(fig(P + 'after-start.png', 0.95, [(5, 300, 73), (6, 250, 44), (12, 246, 10)]),
           '<b>Every other row, after Excel starts</b>: the toggle sits after Repository, released, and the Module '
           'tab is hidden: nothing is remembered across restarts.')
    + '<h2>The Module tab: the StationX button in every row (design 2.5.5, row 5 as #274 amended it)</h2>'
    + '<div class="grid" style="grid-template-columns:repeat(2,700px)">'
    + ''.join(cell(fig(P + f, 1.0, m), c) for f, m, c in ROWS) + '</div>'
    + '<p class="note">Each tip was opened by hovering the button. Its title is the button\'s label in every row '
      '(row 22).</p>'
    + '<h2>Row 18 beside row 21\'s label: one group, one button, the same word</h2>'
    + '<div class="grid" style="grid-template-columns:340px 420px">'
    + cell(crop(P + 'w1920-module.png', 0, 0, 330, 212, 1.0, [(21, 142, 123), (18, 142, 184)]),
           '<b>Ours</b>: the button «StationX» in the group «StationX».')
    + cell(crop(P + 'late-answer-over-book2.png', 980, 150, 120, 195, 1.0),
           '<b>Office\'s own Home tab</b>, in the same Excel: the button «Add-ins» in the group «Add-ins».')
    + '</div><p class="note">Microsoft\'s ribbon guideline (Windows 7 Ribbons, Group labels) asks for a label on every '
      'group unless it holds a single command whose label would be the same: there a label is not required, and '
      'not barred. Office\'s own Home tab keeps it. Supabase is silent. The study keeps «StationX» on the group.</p>',
)

WIDTHS = [
    ('w1920-ratex.png', [(5, 300, 58)], '<b>1,920 px</b>, Excel maximized: every group open, the Module toggle '
     'pressed (the Module tab shown).'),
    ('w1843-ratex.png', [], '<b>1,843 px</b>: Hydrocarbon and Energy Hub collapses (still open at 1,845).'),
    ('w1783-ratex.png', [], '<b>1,783 px</b>: Resources and Procurement collapse (open at 1,785).'),
    ('w1643-ratex.png', [], '<b>1,643 px</b>: Region collapses (open at 1,645).'),
    ('w1485-ratex.png', [(2, 108, 70)], '<b>1,485 px</b>: the Profile group collapses (open at 1,487) into one '
     'button. Office labels it with the group\'s label, which is the Windows user name (hidden; known, #225), and '
     'gives it a generic picture. No other group collapses before the clip.'),
    ('w1289-ratex.png', [], '<b>1,289 px</b>: RateX no longer fits; Office clips it behind a scroll button '
     '(it fits at 1,290).'),
]

sheet2 = page(
    '#180 stage 4 · 2: sizes, where Office collapses the Profile and StationX groups',
    '<p class="note">Excel restored at each width: the window\'s visible width, in physical pixels at 150 %. Each '
    'change was found by narrowing 20 px at a time, then halving each step that changed the ribbon down to 2 px '
    '(1 px near the clip). Measured on the mock, which shows the Module toggle. 100 % comes later, as the owner '
    'chose.</p>'
    + '<h2>RateX</h2>'
    + ''.join(cell(fig(P + f, 0.75, m), c) for f, m, c in WIDTHS)
    + cell(fig(P + 'w1400-profile-popup.png', 1.0, [(2, 112, 76), (5, 305, 226)]),
           '<b>1,400 px, the collapsed Profile group opened</b>: its popup holds Premium, the data button, '
           'Repository and the Module toggle (pressed), with the group\'s label under them.')
    + '<h2>The Module tab</h2>'
    + cell(fig(P + 'w1920-module.png', 0.75, [(17, 160, 123)]),
           '<b>1,920 px</b>: the StationX group, one large button (row 17: a tab with one command).')
    + '<div class="grid" style="grid-template-columns:auto auto">'
    + cell(fig(P + 'w0437-module.png', 1.0, [(2, 122, 100)]),
           '<b>437 px</b>: the StationX group is still open (it never collapses); Office shortens the tab names and '
           'adds a scroll button.')
    + cell(fig(P + 'w0435-ribbon-hidden.png', 1.0),
           '<b>435 px</b>: Office hides the ribbon, on RateX and on the Module tab alike (also at 400).') + '</div>'
    + """<h2>The widths (150 %)</h2><table>
<tr><th>Still as before at</th><th>Changed at</th><th>RateX</th><th>The Module tab</th></tr>
<tr><td>1,845</td><td>1,843</td><td>Hydrocarbon and Energy Hub collapses</td><td rowspan="5">the StationX group stays open</td></tr>
<tr><td>1,785</td><td>1,783</td><td>Resources and Procurement collapse</td></tr>
<tr><td>1,645</td><td>1,643</td><td>Region collapses</td></tr>
<tr><td>1,487</td><td>1,485</td><td>Profile collapses: the Module toggle moves into its popup</td></tr>
<tr><td>1,290</td><td>1,289</td><td>Office clips the tab behind a scroll button</td></tr>
<tr><td>437</td><td>435</td><td colspan="2">Office hides the ribbon</td></tr>
</table><p class="note">Each pair: the last width that still looked like the line above, and the first that
changed. Swept from 1,920 down to 400. The tab names were not swept: they are Office's.</p>""",
)

THEMES = [('white', 'White'), ('colorful', 'Colorful'), ('darkgray', 'Dark Gray'), ('black', 'Black')]
# Each dialog's right edge in the 1100 x 1008 picture: markers sit just outside it.
EDGE = {'info': 828, 'warning': 905, 'error': 962}
KIND = {'info': 39, 'warning': 40, 'error': 41}


def dialog_cell(kind, theme):
    path = P + f'dlg-{kind}-{theme}.png'
    marks = []
    if theme == 'white':
        marks = [(36, EDGE[kind], 372), (KIND[kind], EDGE[kind], 466)]
    elif theme == 'black' and kind == 'info':
        marks = [(43, EDGE[kind], 372)]
    return f'<div>{fig(path, 0.4, marks)}</div>'


rows3 = ''.join(f'<div class="lab">{label}</div>' + ''.join(dialog_cell(k, t) for k in ('info', 'warning', 'error'))
                for t, label in THEMES)
rows3 += ('<div class="lab">Use system setting<br><span style="font-weight:400">(Windows in dark mode)</span></div>'
          + f'<div>{fig(P + "dlg-info-system.png", 0.4)}</div><div></div><div></div>')

GALLERY = [
    ('d1-placeholder.png', 39, '<b>Placeholder</b> (Information), M1\'s load.'),
    ('d2-first-start-failure.png', 40, '<b>First failure</b> (Warning): one retry (row 28).'),
    ('d3-files-missing-or-damaged.png', 41, '<b>Files missing or damaged</b> (Error).'),
    ('d4-files-of-another-version.png', 41, '<b>Files of another version</b> (Error).'),
    ('d5-failed-start.png', 41, '<b>Any other cause</b> (Error), no cause line.'),
    ('d6-open-failed.png', 42, '<b>Loaded, its window failed to open</b> (Error).'),
]


def gallery_cell(f, n, c):
    w, _ = size(S3 + f)
    return cell(fig(S3 + f, 0.6, [(n, w - 16, 16)]), c)


sheet3 = page(
    '#180 stage 4 · 3: the dialogs, over Excel in every Office theme, and in the gallery',
    '<h2>Over Excel, in each of Office\'s themes</h2>'
    + '<p class="note">Excel narrowed to 1,100 px so that nothing covers the dialog. Information: M1\'s placeholder. '
      'Warning: the first start failure. Error: the failure for the session with the longest cause, «Its files don\'t '
      'match this version of mbiX add-in.» The dialogs stay light in every theme (row 43): following Office\'s theme '
      'is outside phase 1. The Warning tone, #F0A400, is 2.10:1 on white, so its title, OK label and icon fail '
      'WCAG 2.2 AA (#301).</p>'
    + '<div class="grid" style="grid-template-columns:150px repeat(3,440px)">'
    + '<div></div><div class="lab">Information</div><div class="lab">Warning</div><div class="lab">Error</div>'
    + rows3 + '</div>'
    + '<h2>At their own size: the six dialogs in the gallery, 150 % (stage 3)</h2>'
    + '<p class="note">The small numbers on dashed outlines are the gallery\'s own capture markers (1 the dialog, '
      '2 its OK button), not rows of the reference sheet. 100 % comes later, as the owner chose; 200 % needs the '
      'Virtual Display Driver (#172).</p>'
    + '<div class="grid" style="grid-template-columns:repeat(3,auto)">'
    + ''.join(gallery_cell(f, n, c) for f, n, c in GALLERY) + '</div>',
)

sheet4 = page(
    '#180 stage 4 · 4: platform states',
    '<h2>Protected View (a workbook marked as downloaded from the internet)</h2>'
    + cell(fig(P + 'pv-ratex.png', 0.85, [(5, 300, 150), (46, 735, 36)]),
           '<b>RateX in a Protected View window</b>: Excel leaves the add-in\'s controls live; the toggle works.')
    + cell(fig(P + 'pv-module.png', 0.85, [(15, 300, 132), (21, 116, 190), (46, 735, 36)]),
           '<b>The Module tab there</b>: shown by the toggle, the button enabled as its row says. M1\'s press needs no '
           'workbook (b3 leaves it null), so no row is added. What StationX may do with a protected or read-only '
           'workbook belongs to the StationX window\'s study (#182).')
    + '<h2>A press, from the button to its answer (row 9, then row 6, then M1\'s placeholder)</h2>'
    + '<div class="grid" style="grid-template-columns:repeat(3,auto)">'
    + cell(fig(P + 'r09-ready.png', 0.8), '<b>1.</b> Ready.')
    + cell(fig(P + 'r06-opening.png', 0.8, [(29, 336, 250)]), '<b>2.</b> Pressed: opening, dimmed.')
    + cell(fig(P + 'dlg-info-white.png', 0.36, [(39, 828, 466)]), '<b>3.</b> The answer, owned by Excel.')
    + '</div>'
    + '<h2>The tip left open while the state changes (row 9 to row 3 under the pointer)</h2>'
    + '<div class="grid" style="grid-template-columns:repeat(2,700px)">'
    + cell(fig(P + 'tip-open-before.png', 1.0, [(24, 336, 250)]), '<b>Before</b>: row 9, its tip open.')
    + cell(fig(P + 'tip-open-after.png', 1.0, [(3, 118, 122), (44, 336, 250)]),
           '<b>After</b>: the button dims at once, but Office keeps the open tip\'s words until it closes; the next '
           'hover reads row 3\'s.')
    + '</div>'
    + '<h2>An answer that arrives after the user moved on (pressed in Book1, then Ctrl+N)</h2>'
    + cell(fig(P + 'late-answer-over-book2.png', 0.55, [(45, 912, 440), (39, 912, 530), (15, 392, 124)]),
           '<b>The placeholder shows over Book2</b>, the window in front when it arrived, not over Book1 where the '
           'button was pressed. Book2 shows the Module tab too (the toggle and the tab are the same in every window), '
           'but opens on Home: selecting a tab acts on one window.')
    + '<h2>Excel busy, or in cell-edit mode (row 14)</h2>'
    + cell(fig(S3 + 'e1-ratex-cell-edit.png', 0.75, [(14, 300, 58)]),
           '<b>Cell-edit mode</b> (F2 in A1, stage 3): Excel neither greys nor blocks the add-in\'s controls, and the '
           'toggle shows or hides the tab while the cell stays in edit mode. During a recalculation a press waits in '
           'Excel\'s queue. If the write ever fails, the toggle springs back to match its tab (accepted 2026-12-09).')
    + """<h2>The profile's other states, not drawn, and why</h2><table>
<tr><th>State</th><th>What these surfaces do</th></tr>
<tr><td>A read-only workbook</td><td>As in Protected View: the press needs no workbook, so the button keeps its row.</td></tr>
<tr><td>The workbook closed or switched while a window is open</td><td>M1's only window is the placeholder dialog, owned by the Excel window in front when it opens (the late answer above). The StationX window's own case belongs to #182.</td></tr>
<tr><td>Office's theme changed while a window is open</td><td>M1's only windows are modal dialogs. While one is open, Excel's window takes no clicks (stage 3), so the theme can change only through Windows, under "Use system setting". The dialogs are light in every theme (sheet 3), so nothing in them changes.</td></tr>
<tr><td>A module switched off remotely while its window is open</td><td>The placeholder dialog stays until OK. Behind it the button takes row 4 (sheet 1); a tip open at that moment keeps its words until it closes (row 44).</td></tr>
<tr><td>The first run, before setup has finished</td><td>The first-run reduction hides RateX's groups, the Profile group with the toggle among them, and skips the Module tab (design 2.5.5, <code>ShouldReduceTab</code>), so StationX can't be reached until setup finishes. Not drawn: reaching it resets the owner's own setup. SP-M6 checks it in M1's manual script.</td></tr>
<tr><td>Offline, inside the licence's grace period and after it</td><td>The switch rows come from the last sync's local copy (design 2.5.4: the reader runs after the offline prime), and Free never locks (design 2.7). Every StationX capability is Free in phase 1, so the button keeps its row inside the grace and after it; rows 7 and 8 don't occur.</td></tr>
<tr><td>The window moved to a display at another scale</td><td>The ribbon is Office's. The dialogs have no per-monitor DPI handling (#88, item 9). A second scale needs the Virtual Display Driver, which the owner installs (#172).</td></tr>
<tr><td>A Windows contrast theme</td><td>The ribbon follows it (Office's). The dialog family draws its own colours and has no contrast-theme support (#88, item 7). Not drawn: it needs Windows switched to a contrast theme, a system setting.</td></tr>
</table>""",
)

SHEETS = [('sheet-1-rows', sheet1), ('sheet-2-sizes', sheet2), ('sheet-3-dialogs', sheet3),
          ('sheet-4-platform', sheet4)]
if __name__ == '__main__':
    for name, text in SHEETS:
        with open(os.path.join(HERE, name + '.html'), 'w', encoding='utf-8', newline='\n') as f:
            f.write(text)
        print('wrote', name + '.html')
