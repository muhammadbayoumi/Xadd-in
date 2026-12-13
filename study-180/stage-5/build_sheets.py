"""Builds #180's stage 5 sheets from ./pictures (MOCK, never merges).

Run from this folder: python -I build_sheets.py   -> sheet-5-words.html, sheet-6-presses.html, sheet-7-access.html,
sheet-8-update.html. Sheet 8 (row 59) comes from picture session 4 at 19b9f72, 2026-12-13, and names its own build.
Render each with headless Edge, 1960 px wide, scale factor 1, at the height of its content (as stage 4's sheets).

Pictures: Excel's development build of the mock at 4069a53, which draws the StationX button through main's
ModuleButtonView (b1, 15fb382) with the study's words; at 150 % (144 DPI) and Office theme White unless a picture names
another; picture session 3, 2026-12-12, 08:36 to 09:19. Tips, popups and dialogs come from the screen (BitBlt with
CAPTUREBLT), the two width frames from Excel's window (PrintWindow). The Windows user name and the account initials are
covered by grey boxes marked "hidden". Each numbered marker is a row of the stage 5 reference sheet on #180.
"""
import html
import os
import struct

HERE = os.path.dirname(os.path.abspath(__file__))

CSS = """
body{margin:0;padding:20px;font-family:'Segoe UI',sans-serif;background:#fff;color:#1b1b1b;width:1920px}
h1{font-size:26px;font-weight:600;margin:0 0 4px} .sub{font-size:15px;color:#555;margin:0 0 14px;max-width:1880px}
h2{font-size:21px;font-weight:600;margin:24px 0 8px}
.fig{position:relative;display:inline-block;border:1px solid #c8c8c8;line-height:0;overflow:visible}
.fig img{display:block} .crop{overflow:hidden;position:relative}
.mk{position:absolute;min-width:28px;height:28px;line-height:28px;padding:0 4px;box-sizing:border-box;border-radius:14px;
    background:#c4005a;color:#fff;font-size:14px;font-weight:700;text-align:center;
    box-shadow:0 0 0 2px #fff,0 1px 4px rgba(0,0,0,.45)}
.cap{font-size:15px;color:#333;margin:4px 0 14px;line-height:1.35} .cap b{color:#000}
.grid{display:grid;gap:10px 28px;align-items:start}
table{border-collapse:collapse;font-size:15px;margin:8px 0 6px} th,td{border:1px solid #cfcfcf;padding:6px 10px;
    text-align:left;vertical-align:top} th{background:#f3f3f3;font-weight:600}
.note{font-size:15px;color:#333;margin:8px 0 14px;line-height:1.35;max-width:1500px}
code{font-family:Consolas,monospace;font-size:14px}
"""

SUB = ("Excel's development build of the mock at 4069a53, drawing the button through main's ModuleButtonView with the "
       "study's words; 150 % (144 DPI) and Office theme White unless named; picture session 3, 2026-12-12. Each magenta "
       "marker is a row of the stage 5 reference sheet on #180. The user name and the account initials are hidden.")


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


def grid(cols, cells):
    return f'<div class="grid" style="grid-template-columns:{cols}">{"".join(cells)}</div>'


def page(title, body, sub=SUB):
    return (f'<!DOCTYPE html><html><head><meta charset="utf-8"><title>{html.escape(title)}</title><style>{CSS}</style>'
            f'</head><body><h1>{html.escape(title)}</h1><p class="sub">{sub}</p>{body}</body></html>')


P = 'pictures/'
TIP = lambda n: [(n, 40, 215)]          # the tip box in a 600 x 340 tip picture
BTN = lambda n: [(n, 118, 84)]          # beside the button in the same pictures
DLG = lambda n: [(n, 230, 312)]         # the dialog's corner in a 1,100 px picture at 150 %

# ---------------------------------------------------------------------------------------------- sheet 5
sheet5 = page("Sheet 5 · The button's words, drawn through main's part", f"""
<p class="note">Review 1 (R4) asked the mock to draw each row through <code>ModuleButtonView</code>, the part b4 calls.
Every tip's title is the label, "StationX", and its body the row's sentence: b4's amendment to the part. The rows not
shown here (1, 2, 7 and 8) are on stage 4's sheet 1; rows 7 and 8 leave the words to approve (R15).</p>
{grid('repeat(3, 600px)', [
    cell(fig(P + 'r09-tip.png', 1.0, TIP(24)), '<b>Row 9, ready.</b> "Opens StationX, for bridge geometry along a road."'),
    cell(fig(P + 'r03-tip.png', 1.0, TIP(25) + BTN(3)), '<b>Row 3, a required update.</b> Main\'s shared words, '
         '<code>RequiredUpdateCopy.ButtonTip</code>, as on the License, Data and Icons buttons (R5). They replace the '
         'row 3 sentence approved on 2026-12-09, so they are drawn for your review; a change goes through #296 U4.'),
    cell(fig(P + 'r04-tip.png', 1.0, TIP(26) + BTN(3)), '<b>Row 4, switched off, no reason sent.</b> The default '
         'sentence: "Opens StationX when it\'s switched back on."'),
    cell(fig(P + 'r04-arabic.png', 1.0, TIP(52)), '<b>Row 4 with an Arabic reason.</b> An English Office lays every tip out '
         'left to right: each Arabic run reads right to left, but the runs stand left to right around "StationX", so the '
         'sentence reads out of order from the right edge (row 52, R6; review 2, F1). Office in a right-to-left display '
         'language wasn\'t drawn (review 3, N4).'),
    cell(fig(P + 'r05-tip.png', 1.0, TIP(27) + BTN(3)), '<b>Row 5, failed for the session.</b> Unavailable; three '
         'lines, the longest tip.'),
    cell(fig(P + 'r05r-tip.png', 1.0, TIP(28)), '<b>Row 5 with a retry pending</b> (#274). Available, with its own '
         'words: a state <code>ModuleButtonView</code> gains in b4 (R4).'),
    cell(fig(P + 'r06-tip.png', 1.0, TIP(29) + BTN(3)), '<b>Row 6, opening.</b> Unavailable, the label kept. Whether a '
         'real load lets Office repaint it is SP-M4\'s measure (R19).'),
    cell(fig(P + 's100-r09-tip.png', 1.0, [(55, 36, 108)]), '<b>Row 9 at 100 %</b> (96 DPI), the scale changed while '
         'Excel ran.'),
    cell(fig(P + 's100-r05-tip.png', 1.0, [(55, 36, 108)]), '<b>Row 5 at 100 %.</b> Office draws the tip at the new '
         'scale; nothing in it is the add-in\'s drawing.'),
])}
{grid('600px 1fr', [
    cell(fig(P + 'r04-long.png', 1.0, TIP(52)), '<b>Row 4 with a reason at the limit:</b> 1,024 characters, the last '
         'one an ellipsis (<code>RibbonText.Clamp</code>, R6). Office wraps it to the screen\'s height and keeps the '
         'title.'),
    '<div class="note"><b>How each row is reached.</b> The live file names the row; the mock gives '
    '<code>ModuleButtonView.From</code> the inputs b4\'s command would: row 3 <code>blocked</code>; row 4 a switch '
    '<code>Off</code> with the row\'s reason; row 5 <code>Failed</code>, and 5r <code>Failed</code> with '
    '<code>retryPending</code>; row 6 <code>Loading</code>; row 9 a <code>Ready</code> runtime with access '
    '<code>Enabled</code>. The mock\'s comment in <code>mbiXaddin/mbiXRibbon.cs</code> lists the keys.</div>',
])}
""")

# ---------------------------------------------------------------------------------------------- sheet 6
sheet6 = page("Sheet 6 · Every press answered, wherever it comes from", f"""
{grid('repeat(3, 550px)', [
    cell(fig(P + 'placeholder-again.png', 0.5, DLG(47)), '<b>A quick second press</b> after closing the placeholder '
         'opens it again: StationX\'s command takes no click throttle (row 47, R10).'),
    cell(fig(P + 'openfail-again.png', 0.5, DLG(37)), '<b>A second failed open</b> gets its dialog again: every failed '
         'press is answered (row 37, R1).'),
    cell(fig(P + 'press-no-workbook.png', 0.5, DLG('46b')), '<b>Pressed with no workbook open.</b> Answered: the press '
         'needs none (row 46b).'),
    cell(fig(P + 'press-in-edit.png', 0.5, DLG(57)), '<b>Pressed while B2 is being edited</b> ("Edit" in the status '
         'bar, R18). The press runs and its dialog opens, owned by Excel\'s window (row 57, R7).'),
    cell(fig(P + 'press-in-recalc.png', 0.5, DLG(57)), '<b>Pressed mid-recalculation</b> (59 volatile formulas, '
         '"Calculating" in the status bar). The dialog opens at once; Excel finishes the recalculation after OK '
         '(row 57).'),
    cell(fig(P + 'press-protected-view.png', 0.5, DLG('46a')), '<b>Pressed from a Protected View window, the only '
         'window open.</b> Office leaves the button live; the dialog opens over the window, owned by Excel (rows 46a '
         'and 46b).'),
])}
{grid('550px 1fr', [
    cell(fig(P + 'late-answer-behind.png', 0.5, [('45a', 640, 380)]), '<b>A late answer after the user moved to '
         'another app</b> (Calculator, 10 seconds into the opening). The dialog opens over Excel but stays behind '
         'the app in front, and Excel\'s taskbar button doesn\'t flash: the user meets the answer on returning to Excel '
         '(row 45a, R24).'),
    '<div class="note"><b>Who owns each dialog.</b> Read with <code>GetWindow(GW_OWNER)</code> for the press in cell '
    'edit, the press from Protected View and the late answer: Excel\'s visible window each time. In the other presses '
    'the dialog opened centred over Excel, in front of it. The path where Excel refuses <code>Application.Hwnd</code> '
    'and the dialog is left unowned (<code>DialogHelper.GetExcelOwner</code>) wasn\'t met in any of these busy states; '
    'the code already records that trade-off and why it logs at Debug (<code>DialogHelper.cs:363-368</code>). No '
    'finding. <b>The button behind an open answer</b> reads dimmed in the cell-edit and late-answer pictures and '
    'ready in the others, though the mock draws row 9 before each dialog: Office repaints the ribbon late. Whether '
    'it repaints at OK, in cell edit above all, is SP-M4\'s measure (#127; rows 29 and 57).</div>',
])}
<h2>The toggle inside the folded Profile group, and row 12 side by side</h2>
{grid('500px 500px 1fr', [
    cell(fig(P + 'popup-toggle-on.png', 0.75, [(56, 318, 226)]), '<b>The Module toggle pressed inside the folded '
         'Profile popup</b> (a 1,100 px window)...'),
    cell(fig(P + 'popup-toggle-off.png', 0.75, [(56, 248, 66)]), '...hides the tab and closes the popup; RateX stays '
         'selected (row 56, R24). Only the release is drawn, not the press that shows the tab from the popup.'),
    '',
])}
{grid('830px 1fr', [
    cell(fig(P + 'restart-tab-kept.png', 0.75, [(12, 262, 66)]), '<b>Row 12\'s alternative (R12): the tab kept across '
         'a restart</b>, simulated. Excel opens on Home, the Module tab already there.'),
    '<table><tr><th></th><th>Kept, as Microsoft and Supabase do</th><th>Hidden at every start, as Repository: the owner\'s rule '
    'and the study\'s answer</th></tr>'
    '<tr><td>Basis</td><td>Microsoft: "Make the ribbon state persist across program instances" (cmd-ribbons.md:319). '
    'Studio keeps its feature previews in localStorage (<code>FeaturePreviewContext.tsx@86c813ec:62-65</code>, '
    '<code>:84</code>)</td><td>The owner\'s rule: "The Module tab toggle is never remembered" (STATIONX-DESIGN.md:1687). '
    'Design 2.5.2: "nothing is stored, so no toggle is remembered across restarts" (:523); Repository beside it '
    'behaves so</td></tr>'
    '<tr><td>Presses to StationX after each start</td><td>2: Module, StationX</td><td>3: RateX, Module (which selects '
    'the tab), StationX; 4 when Profile is folded</td></tr>'
    '<tr><td>Picture</td><td>This one</td><td>Stage 4, sheet 1, "after start"</td></tr></table>',
])}
""")

# ---------------------------------------------------------------------------------------------- sheet 7
UIA = """<table>
<tr><th>Read with</th><th>StationX, row 5 (dimmed)</th><th>Office's own Paste (dimmed), for comparison</th></tr>
<tr><td>UI Automation, the button (<code>NetUIRibbonButton</code>)</td><td>name "StationX"; enabled: no; full
description: its tip, "Opens StationX after you restart Excel; if it still fails, reinstall mbiX add-in."; access key
"Alt, Y 2, Y"</td><td>name "Paste"; enabled: no; full description: its tip, "Add content on the Clipboard to your
document."; access key none</td></tr>
<tr><td>MSAA, the button</td><td>push button; unavailable, focused, focusable; shortcut "Alt, Y 2, Y"</td><td>split
button; unavailable; shortcut Ctrl+V</td></tr>
<tr><td>UI Automation, the focused element (<code>NetUIProxyButton</code>)</td><td>enabled: yes; no description</td>
<td>enabled: yes; no description</td></tr>
<tr><td>UI Automation, the Error dialog (row 41)</td><td colspan="2">a window with no name (its title bar text is
empty), one pane, one button "OK". The title and the message aren't exposed</td></tr>
</table>"""

WIDTHS = """<table>
<tr><th>Step (the first width of the next, narrower layout)</th><th>150 %, no toggle (row 1)</th><th>150 %, toggle
(row 9)</th><th>100 %, no toggle</th><th>100 %, toggle</th></tr>
<tr><td>1. "mbiX add-in" folds, into Office's default blue circle (#226)</td><td>1,800 (1,200)</td><td>1,875 (1,250)</td>
<td>1,203 to 1,198</td><td>1,253 to 1,249</td></tr>
<tr><td>2. Hydrocarbon and Energy Hub folds</td><td>1,678 (1,119)</td><td>1,755 (1,170)</td><td>1,125 to 1,121</td>
<td>1,177 to 1,171</td></tr>
<tr><td>3. Resources and Procurement fold</td><td>1,618 (1,079)</td><td>1,695 (1,130)</td><td>1,078</td><td>1,128</td></tr>
<tr><td>4. Region folds</td><td>1,478 (985)</td><td>1,553 (1,035)</td><td>985</td><td>1,035</td></tr>
<tr><td>5. Profile folds, the Module toggle into its popup; narrower windows scroll the groups</td><td>1,320 (880)</td>
<td>1,397 (931)</td><td>883</td><td>933</td></tr>
<tr><td>The ribbon hides</td><td>435 (290)</td><td>435 (290)</td><td colspan="2">below 400, not reached</td></tr>
</table>"""

sheet7 = page("Sheet 7 · Keyboard, assistive technology, themes, scale and widths", f"""
<h2>Keyboard</h2>
{grid('825px 1fr', [
    cell(fig(P + 'keytips-tabs-module.png', 0.75, [(48, 28, 28)]), '<b>Alt.</b> Office gives the add-in\'s tabs '
         'Y-KeyTips: RateX Y1, Module Y2, Help Y3.'),
    cell(fig(P + 'keytips-tabs-nomodule.png', 0.75, [(48, 28, 28)]), '<b>Without the Module tab</b> Help keeps Y3: '
         'nothing shifts.'),
    cell(fig(P + 'keytips-module-button.png', 0.75, [(48, 28, 28)]), '<b>Alt, Y2.</b> The StationX button\'s KeyTip '
         'is Office\'s "Y". The Module toggle\'s, noted in the session as Y4, is in no picture. The add-in assigns none, against Microsoft\'s "Assign access '
         'keys to all ribbon tabs and commands" and its rule against keys that start with J, Y or Z (cmd-ribbons.md:571, '
         ':588): filed as its own issue (row 48).'),
    cell(fig(P + 'focus-dimmed.png', 0.75, [(49, 112, 70)]), '<b>Arrow-key focus on the dimmed button</b> (row 5). '
         'Focus reaches it, and Office opens no tip on keyboard focus, so a keyboard user who can see doesn\'t learn '
         'the reason. UI Automation reads the reason as the button\'s full description (below, row 50); no screen '
         'reader was run.'),
])}
<h2>What assistive technology reads (rows 50 and 51)</h2>
{UIA}
<p class="note">The button exposes what Office's own dimmed buttons expose: the dimmed state and the tip, on the button
itself; the focus proxy reads the same for both. No finding. The dialogs expose only "OK": a screen reader meets an
unnamed window. That is #88 item 1 (High), measured here on the module dialogs and posted there; b4's dialogs take
the family as it stands (row 36).</p>
<h2>Themes (rows 43 and 54)</h2>
{grid('repeat(4, 420px)', [
    cell(crop(P + 'contrast-r09-ribbon.png', 0, 0, 560, 220, 0.75, [(54, 120, 84)]), '<b>Night sky</b>, a Windows '
         'contrast theme: Office draws row 9\'s label in the theme\'s text colour...'),
    cell(crop(P + 'contrast-r05-ribbon.png', 0, 0, 560, 220, 0.75, [(54, 120, 84)]), '...and row 5\'s in its disabled '
         'colour.'),
    cell(crop(P + 'contrast-info.png', 190, 270, 720, 350, 0.58, [(54, 40, 40)]), '<b>The dialogs under Night '
         'sky</b> keep their own light colours: #88 item 7 (no high-contrast support), measured here.'),
    cell(crop(P + 'contrast-error.png', 190, 270, 720, 350, 0.58, [(54, 40, 40)]), 'Error, under Night sky. The '
         'Warning is the same (pictures folder).'),
    cell(crop(P + 'sysdark-warning.png', 190, 270, 720, 350, 0.58, [(43, 40, 40)]), '<b>Office on "Use system '
         'setting", Windows dark</b> (R20): Excel dark, the Warning light.'),
    cell(crop(P + 'sysdark-error.png', 190, 270, 720, 350, 0.58, [(43, 40, 40)]), 'The same for the Error.'),
    cell(crop(P + 'syslight-warning.png', 190, 270, 720, 350, 0.58, [(43, 40, 40)]), '<b>Windows light:</b> Excel '
         'and the dialogs light. Information and Error: pictures folder.'),
    cell(crop(P + 'syslight-info.png', 190, 270, 720, 350, 0.58, [(43, 40, 40)]), 'Information, Windows light.'),
])}
<h2>Display scale (row 55)</h2>
{grid('repeat(4, 420px)', [
    cell(crop(P + 's100-info.png', 340, 330, 420, 260, 1.0, [(55, 20, 20)]), '<b>Information at 100 %</b>, set while '
         'Excel ran.'),
    cell(crop(P + 's100-warning.png', 300, 330, 500, 260, 0.84, [(55, 20, 20)]), 'Warning at 100 %.'),
    cell(crop(P + 's100-error.png', 300, 330, 500, 260, 0.84, [(55, 20, 20)]), 'Error at 100 %.'),
    cell(crop(P + 's100-live-info.png', 340, 320, 420, 260, 1.0, [(55, 20, 20)]), 'The first press after the change '
         '(Office on "Use system setting"): drawn crisply at the new scale, because each dialog is made at its press. '
         'A dialog left open across the change isn\'t drawn; #88 item 9 applies to it (row 55; review 2, F4).'),
])}
<h2>Where Office folds RateX's groups (row 53)</h2>
<p class="note">Window widths in physical pixels on a 1,920 px screen, in brackets the logical pixels at 150 %; the
Console group hidden, as in a public build (R2). The Module toggle costs about 50 logical pixels, so each step comes
that much sooner. A maximized Excel is 1,280 logical pixels wide here, so every group stays open with or without the
toggle, by 30 logical pixels with it. The toggle had no image (row 4): its step is measured again once the images are
picked, before the widths go into the profile (review 2, O5).</p>
{WIDTHS}
{grid('940px 940px', [
    cell(fig(P + 'width150-r09-w1877.png', 0.5, [(53, 1500, 60)]), '<b>1,877 px, row 9:</b> every group open, the '
         'toggle in its own column of Profile.'),
    cell(fig(P + 'width150-r09-w1875.png', 0.5, [(53, 1470, 60)]), '<b>1,875 px:</b> "mbiX add-in" folds first.'),
])}
""")

# ---------------------------------------------------------------------------------------------- sheet 8
SUB8 = ("Excel's development build of the mock at 19b9f72 (main's code at 1787aba with the study's controls), 150 % "
        "(144 DPI), Office theme White, the Developer layout; picture session 4, 2026-12-13. Ribbons are from Excel's "
        "window (PrintWindow), tips from the screen (BitBlt). Each magenta marker is a row of the stage 5 reference sheet "
        "on #180. The Windows user name is hidden.")
RIB = 940 / 1920                        # a 1,920 px ribbon picture in a 940 px column
TOG = lambda n: [(n, 250, 108)]         # under the Module toggle in a ribbon picture
TIP8 = lambda n, x: [(n, x, 130)]       # beside the tip in a 1,100 x 420 tip picture

sheet8 = page("Sheet 8 · Row 59: the Module toggle and button under a required update", f"""
<p class="note">Review 3 (N2) asked for the toggle under a required update. The mock's <code>update=</code> key
publishes one through main's own state, with a fake version (9.9.9.9), so main's latch and its sweep act on it as on a
real one. The sweep is the product's own behaviour, so row 59 records it and proposes nothing. The update button was
never pressed: under a required update a press runs a real check and installs any newer build without asking.</p>
{grid('940px 940px', [
    cell(fig(P + 'r59-a-ready.png', RIB, TOG(5)), '<b>Before:</b> row 9, ready. The Module toggle and every control '
         'are live.'),
    cell(fig(P + 'r59-b-required.png', RIB, TOG(59)), '<b>A required update.</b> Main\'s sweep dims every enabled '
         'control but the update button and the setup group, the Module toggle with them (row 59). License and Data '
         'switch to their locked words. The folded groups, "mbiX add-in" (which holds the update button) and '
         '"Console", are Office\'s own group buttons and stay live.'),
    cell(fig(P + 'r59-c-toggle-tip.png', 0.85, [(59, 520, 230)]),'<b>The dimmed toggle keeps its ready tip</b>, '
         '"Shows the Module tab and takes you to it." The plain controls the sweep dims keep tips that describe a '
         'control that works: noted on #296 under U4 (row 59).'),
    cell(fig(P + 'r59-e-button-tip.png', 0.85, TIP8(25, 340)), '<b>The Module tab under the lock.</b> The mock '
         'shows the tab through its own key; in the product, a tab shown before the lock. The file still names row 9, '
         'yet the button shows row 3\'s words, "Locked — update the add-in first", taken from main\'s latch after the '
         'latch has seen the update (rows 25 and 59; review 4, P2).'),
    cell(fig(P + 'r59-h-installing.png', RIB, TOG(59)), '<b>RateX during the install</b> (<code>update=installing'
         '</code>): License and Data show their ready labels, "Premium" and "No Changes", while the sweep keeps them '
         'dimmed. That is #322, drawn. The toggle stays dimmed, and Office draws it unpressed although the Module '
         'tab is shown: it can\'t hide the tab until the release (row 59).'),
    cell(fig(P + 'r59-g-installing-tip.png', 0.85, TIP8(25, 340)), '<b>The button during the install:</b> the same '
         'to the pixel as the lock above, since only the latch decides what the Module tab shows: the flag drops, the '
         'latch holds (row 25). RateX, at its left, taken 20 s later, shows the install.'),
    cell(fig(P + 'r59-i-released.png', RIB, TOG(59)), '<b>The release</b> (<code>update=uptodate</code>): every '
         'control comes back. The toggle comes back enabled, pressed because the tab is shown: it has no '
         '<code>Enabled</code> owner, so the release restores it (row 59).'),
    cell(fig(P + 'r59-j-released-tip.png', 0.85, TIP8(24, 340)), '<b>The button after the release:</b> row 9\'s '
         'ready words again.'),
])}
""", SUB8)

SHEETS = [('sheet-5-words', sheet5), ('sheet-6-presses', sheet6), ('sheet-7-access', sheet7), ('sheet-8-update', sheet8)]
if __name__ == '__main__':
    for name, text in SHEETS:
        with open(os.path.join(HERE, name + '.html'), 'w', encoding='utf-8', newline='\n') as f:
            f.write(text)
        print('wrote', name + '.html')
