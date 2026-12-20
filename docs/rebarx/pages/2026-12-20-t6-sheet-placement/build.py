"""T6, O1 (#1167): where RebarX's A1 sheet and its Export split button live in the mbi window.

    python -I docs/rebarx/pages/2026-12-20-t6-sheet-placement/build.py

Draws the whole window to scale for each option (A recommended, B, C), in Clay light and
Mint light, and writes index.html beside this file. Every size, colour and word the page
draws is read from the repository; only the options themselves are typed here. Before the
page is written the builder checks:

- every number in the page's text is one it put from a value it read (or an option's count);
- every drawn part and every text lies inside its window's frame;
- every text fits the box it is drawn in (measured with Segoe UI from C:/Windows/Fonts,
  as the browser draws it);
- no two texts overlap, and no Export marker overlaps a text;
- the width share and the top row follow the window's own rules.

It exits non-zero, and writes nothing, on any failure. The page also runs the `mbi-ask`
skill's bounding-box pass (overlap.js) when it loads; `checkLayout()` returns its report.
"""
from __future__ import annotations

import html
import pathlib
import re
import sys

from PIL import ImageFont

HERE = pathlib.Path(__file__).resolve().parent
ROOT = HERE.parents[3]
FONTS = pathlib.Path("C:/Windows/Fonts")
FAILURES: list[str] = []


def fail(msg: str) -> None:
    FAILURES.append(msg)


# ---- values read from the repository --------------------------------------------------------------------------------

SOURCES: dict[str, str] = {}


def read(rel: str) -> str:
    return (ROOT / rel).read_text(encoding="utf-8")


def grab(name: str, rel: str, pattern: str, conv=int, group: int = 1):
    """One value from one file, by regex; its source (file:line) is kept for the page's source list."""
    text = read(rel)
    m = re.search(pattern, text, re.S)
    if not m:
        raise SystemExit(f"build: {name} not found in {rel} by /{pattern}/")
    line = text.count("\n", 0, m.start()) + 1
    SOURCES[name] = f"{rel}:{line}"
    return conv(m.group(group))


def const(name: str, rel: str, cname: str, kind: str = "int"):
    return grab(name, rel, rf"const {kind} {cname} = ([\d.]+);", float if kind == "double" else int)


WS = "platform/mbi.window.core/WindowSizes.cs"
SIDEBAR_W = const("sidebar width", WS, "SidebarWidth")
PANE_W = const("side pane width", WS, "SidePaneWidth")
PANE_NARROWEST = const("side pane narrowest", WS, "SidePaneNarrowest")
PAGE_FLOOR = const("page floor", WS, "PageFloor")
SIDEBAR_HIDDEN_UP_TO = const("sidebar hidden up to", WS, "SidebarHiddenUpTo")
TOP_H = const("top row height", WS, "TopRowHeight")
STATUS_H = const("status line height", WS, "StatusLineHeight")
FIRST_OPEN_SHARE = const("first-open share", "platform/mbi.platform/Hosting/PlacementRules.cs", "FirstOpenShare", "double")
WIN_W, WIN_H = grab("window size (RebarX gallery scenario)", "tools/gallery/RebarXScenarios.cs",
                    r"Sizes = \{ ScenarioSize\.Logical\((\d+), (\d+)\) \}", lambda s: s, 0), None
_m = re.search(r"Logical\((\d+), (\d+)\)", WIN_W)
WIN_W, WIN_H = int(_m.group(1)), int(_m.group(2))

PT = "platform/mbi.platform/Window/PageTree.cs"
ROW_H = const("tree row height", PT, "RowHeight")
INSET = const("tree inset", PT, "Inset")
TEXT_PX = const("text size", PT, "TextSize")
INDENT = const("tree indent", PT, "IndentSize")
ICON = const("icon size", "platform/mbi.platform/Window/LucideIcons.cs", "Size")
BLOCK_PAD = const("sidebar block pad", "platform/mbi.platform/Window/Sidebar.cs", "BlockPad")

TR = "platform/mbi.platform/Window/TopRow.cs"
ITEM = const("top row item", TR, "ItemSize")
ITEM_GAP = const("top row item gap", TR, "ItemGap")
START_PAD = const("top row start pad", TR, "StartPad")
DRAG_ROOM = const("top row drag room", TR, "DragRoom")
TEXT_PAD = const("A2.2 text pad", TR, "TextPad")
CAPTION_W = const("caption button width", "platform/mbi.platform/Window/CaptionButtons.cs", "ButtonWidth")
END_PAD = grab("D1.end end pad", TR, r"_end\.Padding = new Padding\(0, 0, Scale\((\d+)\), 0\)")

SP = "platform/mbi.platform/Window/SidePaneParts.cs"
STRIP_H = const("side pane strip height", SP, "StripHeight")
TAB_STRIP_PAD_L = grab("D1 left pad", SP, r"_tabs\.Padding = new Padding\(Px\((\d+)\)")
TAB_PAD = grab("D1 tab pad", SP, r"tab\.Padding = new Padding\(Px\((\d+)\)")
D2_PAD_L = grab("D2 left pad", SP, r"_header\.Padding = new Padding\(Px\((\d+)\)")
D2_PAD_R = grab("D2 right pad", SP, r"_header\.Padding = new Padding\(Px\(\d+\), 0, Px\((\d+)\)")
PAGE_GAP = const("page padding", "platform/mbi.platform/Window/PageArea.cs", "Gap")

# A1 sheet: paper and its three columns (#610 step 1; docs/rebarx/phase2-approval-sheet.md and step 1's builder).
PAPER_W, PAPER_H = grab("A1 paper", "docs/rebarx/phase2-approval-sheet.md", r"A1 landscape, (\d+) × (\d+)",
                        lambda s: s, 0), None
_m = re.search(r"(\d+) × (\d+)", PAPER_W)
PAPER_W, PAPER_H = int(_m.group(1)), int(_m.group(2))
_BS = "docs/rebarx/pages/2026-12-18-drawing-sheet-block-sizes/build.py"
_cols = grab("sheet columns", _BS, r"\(PAPER_W, PAPER_H, IN_H, ELEV_W, MID_W, RIGHT_W\) == \(([\d., ]+)\)", lambda s: s)
_pw, _ph, IN_H, ELEV_W, MID_W, RIGHT_W = (float(v) for v in _cols.split(","))
assert (_pw, _ph) == (PAPER_W, PAPER_H), "step 1's builder and the study agree on the paper"
BORDER = grab("sheet frame", "docs/rebarx/phase2-approval-sheet.md", r"frame (\d+) mm")
TITLE_H = grab("title block height", _BS, r"TITLE_H = s8\.BLOCK_H\s+# (\d+) mm")
assert BORDER + ELEV_W + MID_W + RIGHT_W + BORDER == PAPER_W, "the sheet's columns fill the paper"
assert IN_H + 2 * BORDER == PAPER_H, "the sheet's height is the paper's less its frame"

# Words: RebarX's pages (RebarXContent.cs), the headings (#1096), the window's own words, the Export pair (#1106 Q5).
RC = "modules/rebarx/mbi.rebarx.ui/RebarXContent.cs"
rc = read(RC)
inputs = read("modules/rebarx/mbi.rebarx.core/Inputs.cs")


def words(name: str) -> str:
    """RebarXTables.Words: "PileTypes" reads "Pile types"."""
    return "".join((" " + c.lower()) if i and c.isupper() else c for i, c in enumerate(name))


def table_id(const_name: str) -> str:
    m = re.search(rf'public const string {const_name} = "(\w+)";', inputs)
    if not m:
        raise SystemExit(f"build: PileTables.{const_name} not found")
    return m.group(1)


_tree = re.search(r"var pages = new\[\]\s*\{(.*?)\};", rc, re.S).group(1)
_page_calls = re.findall(r'Page\((\w+)(?:, "([^"]+)")?\)', _tree)
_table_of = {"PileTypesPage": "Types", "PilesPage": "Piles", "PileCapsPage": "Caps", "SettingsPage": "Settings"}
for page_id, _ in _page_calls:
    if page_id != "CagePage" and not re.search(rf"\[{page_id}\] = new\[\] \{{ \(RebarXTables\.\w+", rc):
        raise SystemExit(f"build: {page_id}'s table not found in {RC}")
PAGES = [title or words(table_id(_table_of[pid])) for pid, title in _page_calls]
SOURCES["RebarX pages"] = RC + ":" + str(rc[:rc.index("var pages = new[]")].count("\n") + 1)
assert PAGES == ["Pile types", "Cage", "Piles", "Pile caps", "Settings"], PAGES
GROUP = grab("RebarX group", RC, r'new PageGroup\(GroupId, "(\w+)"', str)
ELEMENT = grab("RebarX element", RC, r'new PageElement\(ElementId, "(\w+)", pages\)', str)
TYPE_HEADER = table_id("Type")
ISSUE_1096 = "#1096"  # Input/Output headings (WindowPage.Section): InputSection = "Input", OutputSection = "Output"
INPUT, OUTPUT = "Input", "Output"
BAR_SCHEDULE, DRAWING = "Bar schedule", "Drawing"  # #1097 (part 2d) and v20 (README:7-9)
_v20 = read("docs/rebarx/pages/2026-12-16-piles-module-concept-v20/README.md")
assert "Drawing comes back under Output" in _v20 and "Expand and its Sheet tab stay" in _v20
SOURCES["v20 Drawing under Output, Expand › Sheet"] = "docs/rebarx/pages/2026-12-16-piles-module-concept-v20/README.md:7"
PANE_TABS_REST = grab("side pane tabs", "docs/rebarx/pages/2026-12-16-piles-module-concept-v26/README.md",
                      r"tab its item names \((Issues, Help, Details)\)", lambda s: s.split(", "))
WW = read("platform/mbi.platform/Window/WindowWords.cs")
B1A = [re.search(rf'case WindowButtons\.{i}Id: return "([^"]+)"', WW).group(1)
       for i in ("New", "Search", "Projects", "Artifacts", "Plugins", "SidebarMore")]
SOURCES["B1a words"] = "platform/mbi.platform/Window/WindowWords.cs:42"
EXPAND = re.search(r'case WindowButtons\.ExpandId: return open \? "Restore" : "(\w+)"', WW).group(1)
MOVE_TO = re.search(r'case WindowButtons\.MoveId: return "([^"]+)"', WW).group(1)
AS = read("docs/rebarx/phase2-approval-sheet.md")
_q5 = re.search(r"one SplitButton, «(Export PDF)», with «(Export CAD \(DWG \+ DXF\))» in its menu", AS)
EXPORT_PDF, EXPORT_CAD = _q5.group(1), _q5.group(2)
SOURCES["Export split words"] = "docs/rebarx/phase2-approval-sheet.md:" + str(AS[:_q5.start()].count("\n") + 1)
_dc = read("platform/mbi.platform/Drawing/DrawingCanvas.cs")
assert "The canvas a module returns as a pane tab's body" in _dc
SOURCES["canvas = pane tab body"] = "platform/mbi.platform/Drawing/DrawingCanvas.cs:15"

# WinForms' own default for ToolStripSplitButton.DropDownButtonWidth (11); not in the repository, which has no split
# button yet (the intake's finding). The session draws the ▾ part 11 + 2 × 4 wide so its glyph has room.
SPLIT_ARROW_W = 11 + 2 * ITEM_GAP
SOURCES["split arrow part"] = "WinForms ToolStripSplitButton.DropDownButtonWidth default 11 (not in the repo)"

# Colours: Oxygen's packs as Xadd-in generates them, laid over the background as WindowTheme.From does.
TOK = "platform/mbi.platform/DesignSystem/Generated/OxygenTokens.g.cs"
_tok = read(TOK)
PACKS = {name: {k: int(v, 16) for k, v in re.findall(r"(\w+):\s*0x([0-9A-Fa-f]{8})", body)}
         for name, body in re.findall(r"public static readonly Pack (\w+) = new Pack\((.*?)\)\);", _tok, re.S)}
SOURCES["pack colours"] = TOK


def over(under: int, top: int) -> str:
    a = (top >> 24) / 255
    ch = [round(((top >> s) & 255) * a + ((under >> s) & 255) * (1 - a)) for s in (16, 8, 0)]
    return "#%02X%02X%02X" % tuple(ch)


def theme(pack: str) -> dict:
    t = PACKS[pack]
    bg = t["background"]
    return {
        "bg": over(bg, bg), "fg": over(bg, t["foreground"]), "border": over(bg, t["border"]),
        "hover": over(bg, t["accent"]), "muted": over(bg, t["mutedForeground"]),
        "icon": over(bg, t["tertiaryForeground"]), "card": over(bg, t["card"]), "skel": over(bg, t["muted"]),
        "mark": over(bg, t["primary"]), "mark_fg": over(bg, t["primaryForeground"]),
    }


LOOKS = [("Clay", "ClayLight", "clay.light"), ("Mint", "SupabaseLight", "supabase.light")]

# ---- the width share and the top row, as the window computes them ---------------------------------------------------


def share(width: int, pane_open: bool, expanded: bool = False) -> tuple[int, int, int]:
    """WidthShare: (sidebar, page, pane) at a width, the sidebar on and the Activity panel closed."""
    pane0 = PANE_W if pane_open else 0
    sidebar = SIDEBAR_W if width > SIDEBAR_HIDDEN_UP_TO and width - SIDEBAR_W - pane0 >= PAGE_FLOOR else 0
    if not pane_open:
        pane = 0
    elif expanded:
        pane = width - sidebar
    else:
        pane = max(PANE_NARROWEST, min(PANE_W, width - sidebar - PAGE_FLOOR))
    page = 0 if expanded else width - sidebar - pane
    return sidebar, page, pane


# ---- measuring text ---------------------------------------------------------------------------------------------------

_FONTS = {}


def font(size: int, bold: bool):
    key = (size, bold)
    if key not in _FONTS:
        _FONTS[key] = ImageFont.truetype(str(FONTS / ("segoeuib.ttf" if bold else "segoeui.ttf")), size)
    return _FONTS[key]


def text_w(s: str, size: int = TEXT_PX, bold: bool = False) -> float:
    return font(size, bold).getlength(s)


# ---- one window -------------------------------------------------------------------------------------------------------

def esc(s: str) -> str:
    return html.escape(s, quote=True)


class Fig:
    def __init__(self, label: str, c: dict):
        self.label, self.c = label, c
        self.out: list[str] = []
        self.texts: list[tuple] = []     # (x0, y0, x1, y1, text)
        self.marks: list[tuple] = []     # (cx, cy, r, n)
        self.parts: list[tuple] = []     # (x0, y0, x1, y1, what)

    def rect(self, x, y, w, h, fill="none", stroke="none", what="", rx=0, dash=None):
        self.parts.append((x, y, x + w, y + h, what or "rect"))
        d = f' stroke-dasharray="{dash}"' if dash else ""
        self.out.append(f'<rect x="{x:.1f}" y="{y:.1f}" width="{w:.1f}" height="{h:.1f}" rx="{rx}" fill="{fill}" '
                        f'stroke="{stroke}"{d}/>')

    def line(self, x0, y0, x1, y1, color, w=1, extra=""):
        self.parts.append((min(x0, x1), min(y0, y1), max(x0, x1), max(y0, y1), "line"))
        self.out.append(f'<path d="M{x0:.1f} {y0:.1f}L{x1:.1f} {y1:.1f}" stroke="{color}" stroke-width="{w}" '
                        f'fill="none"{extra}/>')

    def path(self, d, color, w=1.5, fill="none", box=None):
        if box:
            self.parts.append((*box, "path"))
        self.out.append(f'<path d="{d}" stroke="{color}" stroke-width="{w}" fill="{fill}" stroke-linecap="round" '
                        f'stroke-linejoin="round"/>')

    def text(self, x, yc, s, box, color=None, size=TEXT_PX, bold=False, anchor="start"):
        """A text whose vertical middle is yc; it must fit `box` (x0, y0, x1, y1)."""
        w = text_w(s, size, bold)
        x0 = x if anchor == "start" else x - w / 2 if anchor == "middle" else x - w
        h = size * 1.33
        bb = (x0, yc - h / 2, x0 + w, yc + h / 2)
        if bb[0] < box[0] - 0.5 or bb[2] > box[2] + 0.5 or bb[1] < box[1] - 0.5 or bb[3] > box[3] + 0.5:
            fail(f"{self.label}: '{s}' ({w:.0f} wide) does not fit its box {tuple(round(v) for v in box)}")
        self.texts.append((*bb, s))
        weight = ' font-weight="700"' if bold else ""
        self.out.append(f'<text x="{x:.1f}" y="{yc:.1f}" dominant-baseline="central" text-anchor="{anchor}" '
                        f'font-size="{size}"{weight} fill="{color or self.c["fg"]}">{esc(s)}</text>')
        return w

    def marker(self, cx, cy, n):
        r = 10
        self.marks.append((cx, cy, r, n))
        self.out.append(f'<g class="mk"><circle cx="{cx:.1f}" cy="{cy:.1f}" r="{r}" fill="{self.c["mark"]}" '
                        f'stroke="{self.c["fg"]}" stroke-width="1"/>')
        self.out.append(f'<text x="{cx:.1f}" y="{cy:.1f}" dominant-baseline="central" text-anchor="middle" '
                        f'font-size="12" font-weight="700" fill="{self.c["mark_fg"]}">{n}</text></g>')

    def icon(self, x, y, color):
        """A 16 icon's place (LucideIcons.Size): drawn as a plain rounded square, the icon itself left out."""
        self.rect(x + 2, y + 2, ICON - 4, ICON - 4, stroke=color, rx=3, what="icon")

    def check(self):
        for x0, y0, x1, y1, what in self.parts + [t[:4] + ("text '" + t[4] + "'",) for t in self.texts]:
            if x0 < -0.5 or y0 < -0.5 or x1 > WIN_W + 0.5 or y1 > WIN_H + 0.5:
                fail(f"{self.label}: {what} runs outside the window frame")
        for i, a in enumerate(self.texts):
            for b in self.texts[i + 1:]:
                if min(a[2], b[2]) - max(a[0], b[0]) > 0.5 and min(a[3], b[3]) - max(a[1], b[1]) > 0.5:
                    fail(f"{self.label}: '{a[4]}' overlaps '{b[4]}'")
        for cx, cy, r, n in self.marks:
            if cx - r < 0 or cy - r < 0 or cx + r > WIN_W or cy + r > WIN_H:
                fail(f"{self.label}: marker {n} runs outside the window frame")
            for t in self.texts:
                if min(cx + r, t[2]) - max(cx - r, t[0]) > 0.5 and min(cy + r, t[3]) - max(cy - r, t[1]) > 0.5:
                    fail(f"{self.label}: marker {n} overlaps '{t[4]}'")

    def svg(self, aria: str) -> str:
        return (f'<svg viewBox="0 0 {WIN_W} {WIN_H}" role="img" aria-label="{esc(aria)}" '
                f'font-family="Segoe UI, sans-serif">' + "".join(self.out) + "</svg>")


def split_button(f: Fig, right: float, yc: float, h: float) -> tuple[float, float]:
    """«Export PDF ▾»: the text part and the ▾ part, outlined so its two parts show. Returns (left, right)."""
    c = f.c
    tw = text_w(EXPORT_PDF)
    w = TEXT_PAD + tw + TEXT_PAD + SPLIT_ARROW_W
    x = right - w
    f.rect(x, yc - h / 2, w, h, fill=c["hover"], stroke=c["border"], rx=4, what="split button")
    f.text(x + TEXT_PAD, yc, EXPORT_PDF, (x, yc - h / 2, x + TEXT_PAD + tw + TEXT_PAD, yc + h / 2))
    dx = x + TEXT_PAD + tw + TEXT_PAD
    f.line(dx, yc - h / 2 + 5, dx, yc + h / 2 - 5, c["border"])
    ax = dx + SPLIT_ARROW_W / 2
    f.path(f"M{ax - 3.5:.1f} {yc - 1.5:.1f}L{ax:.1f} {yc + 2:.1f}L{ax + 3.5:.1f} {yc - 1.5:.1f}", c["fg"])
    return x, x + w


def chevron_down(f: Fig, x, yc, color):
    f.path(f"M{x - 4:.1f} {yc - 2:.1f}L{x:.1f} {yc + 2:.1f}L{x + 4:.1f} {yc - 2:.1f}", color)


def top_row(f: Fig, title: str, export: int | None, pane_open: bool) -> None:
    c = f.c
    f.rect(0, 0, WIN_W, TOP_H - 1, fill=c["bg"], what="top row")
    f.line(0, TOP_H - 0.5, WIN_W, TOP_H - 0.5, c["border"])
    item_y = (TOP_H - 1 - ITEM) / 2
    # A1: menu, sidebar toggle, back, forward.
    for i in range(4):
        x = START_PAD + i * (ITEM + ITEM_GAP)
        f.icon(x + (ITEM - ICON) / 2, item_y + (ITEM - ICON) / 2, c["icon"])
    a1 = START_PAD + 4 * (ITEM + ITEM_GAP)
    # A3: minimise, maximise, close.
    cap = WIN_W - 3 * CAPTION_W
    yc = (TOP_H - 1) / 2
    f.line(cap + CAPTION_W / 2 - 5, yc, cap + CAPTION_W / 2 + 5, yc, c["fg"])
    f.rect(cap + CAPTION_W * 1.5 - 5, yc - 5, 10, 10, stroke=c["fg"], what="maximise")
    x3 = cap + CAPTION_W * 2.5
    f.path(f"M{x3 - 5} {yc - 5}L{x3 + 5} {yc + 5}M{x3 + 5} {yc - 5}L{x3 - 5} {yc + 5}", c["fg"], 1)
    # D1.end: Activity toggle and the side pane toggle (checked while the pane shows).
    end_w = 2 * (ITEM + ITEM_GAP) + END_PAD
    end = cap - end_w
    for i in range(2):
        x = end + i * (ITEM + ITEM_GAP)
        if i == 1 and pane_open:
            f.rect(x, item_y, ITEM, ITEM, fill=c["hover"], rx=4, what="pane toggle")
        f.icon(x + (ITEM - ICON) / 2, item_y + (ITEM - ICON) / 2, c["icon"])
    # A2.3 Share and A2.5 More, then A2.2 before them.
    more_r = end
    for i in range(2):
        x = more_r - (2 - i) * (ITEM + ITEM_GAP)
        f.icon(x + (ITEM - ICON) / 2, item_y + (ITEM - ICON) / 2, c["icon"])
    actions_left = more_r - 2 * (ITEM + ITEM_GAP)
    if export:
        left, _ = split_button(f, actions_left - ITEM_GAP, yc, ITEM)
        f.marker(left - 16, yc, export)
        actions_left = left - 32
    # A2.1: the title in bold and its ⌄, in what is left after the room to drag by.
    tw = text_w(title, bold=True)
    room = actions_left - a1 - DRAG_ROOM
    if tw + ITEM_GAP + ITEM > room:
        fail(f"{f.label}: the title '{title}' needs {tw + ITEM_GAP + ITEM:.0f} but A2.1 has {room:.0f}")
    tx = a1 + ITEM_GAP
    f.text(tx, yc, title, (a1, 0, a1 + room, TOP_H - 1), bold=True)
    chevron_down(f, tx + tw + ITEM / 2, yc, c["icon"])


def sidebar(f: Fig, open_page: str) -> None:
    c = f.c
    bottom = WIN_H
    f.rect(0, TOP_H, SIDEBAR_W, bottom - TOP_H, fill=c["bg"], what="sidebar")
    f.line(SIDEBAR_W - 0.5, TOP_H, SIDEBAR_W - 0.5, bottom, c["border"])
    inner_r = SIDEBAR_W - 1
    y = TOP_H + BLOCK_PAD
    for w in B1A:  # B1a: no action yet, drawn inactive
        yc = y + ROW_H / 2
        f.icon(2 * INSET, yc - ICON / 2, c["icon"])
        f.text(2 * INSET + ICON + 8, yc, w, (2 * INSET + ICON + 8, y, inner_r - INSET, y + ROW_H), color=c["icon"])
        y += ROW_H
    y += BLOCK_PAD
    foot = WIN_H - STATUS_H  # B2's foot is as tall as the status line, its line E's
    f.line(0, foot + 0.5, inner_r, foot + 0.5, c["border"])
    yc = foot + 1 + (STATUS_H - 1) / 2
    f.out.append(f'<circle cx="{2 * INSET + 10}" cy="{yc:.1f}" r="10" fill="{c["card"]}" stroke="{c["border"]}"/>')
    f.parts.append((2 * INSET, yc - 10, 2 * INSET + 20, yc + 10, "avatar"))
    # B1b: the tree, #1096's headings, Drawing under Output (v20); rows below its foot scroll.
    rows = [(GROUP, 0, "group"), (ELEMENT, 1, "element"), (INPUT, 2, "heading")]
    rows += [(p, 2, "page") for p in PAGES[:4]]
    rows += [(OUTPUT, 2, "heading"), (BAR_SCHEDULE, 2, "page"), (DRAWING, 2, "page"), ("", 2, "line"),
             (PAGES[4], 2, "page")]
    text_left = 2 * INSET + ICON + 8
    shown = []
    for words_, level, kind in rows:
        if y + ROW_H > foot:
            break
        yc = y + ROW_H / 2
        fill_box = (INSET, y, inner_r - INSET, y + ROW_H)
        if kind == "page" and words_ == open_page:
            f.rect(INSET, y, inner_r - 2 * INSET, ROW_H, fill=c["hover"], rx=6, what="open row")
        if kind == "line":
            f.line(INSET, yc, inner_r - INSET, yc, c["border"])
        else:
            left = text_left + (INDENT * (level - 1) if level >= 2 else 0)
            end = fill_box[2]
            if kind in ("group", "element"):
                chev = fill_box[2] - (2 * INSET - INSET) - ICON
                chevron_down(f, chev + ICON / 2, yc, c["icon"])
                end = chev
            if kind == "group":
                f.icon(2 * INSET, yc - ICON / 2, c["icon"])
            f.text(left, yc, words_, (left, y, end, y + ROW_H),
                   color=c["muted"] if kind == "heading" else c["fg"], bold=kind in ("group", "heading"))
        shown.append(words_)
        y += ROW_H
    for need in (DRAWING, INPUT, OUTPUT) + tuple(PAGES[:4]):
        if need not in shown:
            fail(f"{f.label}: the tree row '{need}' is not shown")
    return shown


def sheet(f: Fig, x, y, w, h, mark: str) -> None:
    """A1 sheet, schematic: the paper, its frame and step 1's three columns, labelled."""
    c = f.c
    s = min(w / PAPER_W, h / PAPER_H)
    sw, sh = PAPER_W * s, PAPER_H * s
    x += (w - sw) / 2
    f.rect(x, y, sw, sh, fill=c["card"], stroke=c["fg"], what="A1 paper")
    b = BORDER * s
    f.rect(x + b, y + b, sw - 2 * b, sh - 2 * b, stroke=c["muted"], what="sheet frame")
    xe, xm, xr = x + b, x + b + ELEV_W * s, x + b + (ELEV_W + MID_W) * s
    top, bot = y + b, y + b + IN_H * s
    f.line(xm, top, xm, bot, c["muted"])
    f.line(xr, top, xr, bot, c["muted"])
    mid_split = top + IN_H * s * 0.55
    f.line(xm, mid_split, xr, mid_split, c["muted"])
    tb = bot - TITLE_H * s
    f.line(xr, tb, x + sw - b, tb, c["muted"])
    size = 12 if sw > 500 else 11
    pile = (xe + (xm - xe) / 2, top + 30, (xm - xe) * 0.18)
    f.rect(pile[0] - pile[2] / 2, pile[1], pile[2], IN_H * s * 0.62, stroke=c["fg"], what="elevation sketch")
    lab = [(xe, top, xm, top + 26, "Elevation"),
           (xm, top, xr, top + 26, "Section A-A"),
           (xm, mid_split, xr, mid_split + 26, "Bar schedule"),
           (xr, top, x + sw - b, top + 26, "Notes"),
           (xr, tb, x + sw - b, tb + 26, "Title block")]
    for x0, y0, x1, y1, words_ in lab:
        f.text((x0 + x1) / 2, (y0 + y1) / 2, words_, (x0 + 2, y0, x1 - 2, y1), size=size, anchor="middle")
    r = min((xr - xm) * 0.12, (mid_split - top) * 0.22)
    f.out.append(f'<circle cx="{(xm + xr) / 2:.1f}" cy="{(top + mid_split) / 2 + 8:.1f}" r="{r:.1f}" fill="none" '
                 f'stroke="{c["fg"]}"/>')
    f.text((xe + xm) / 2, bot - 14, f"A1 sheet · {mark}", (xe + 2, bot - 28, xm - 2, bot), size=size,
           anchor="middle", bold=True)


def scenes(f: Fig, x, y, w, h, mark: str, selected: bool = False) -> None:
    """The working drawing: the type's elevation and one section, schematic."""
    c = f.c
    stroke = c["mark"] if selected else c["fg"]
    ew = min(w * 0.18, 60)
    f.text(x + w * 0.3, y + 12, f"Elevation · {mark}", (x, y, x + w * 0.6, y + 24), size=12, anchor="middle")
    f.rect(x + w * 0.3 - ew / 2, y + 30, ew, h - 40, stroke=stroke, what="elevation")
    if selected:
        f.rect(x + w * 0.3 - ew / 2 - 3, y + 27, ew + 6, h - 34, stroke=c["mark"], dash="4 3", what="selected")
    f.text(x + w * 0.8, y + 12, "Section A-A", (x + w * 0.6, y, x + w, y + 24), size=12, anchor="middle")
    r = min(w * 0.15, 46)
    f.out.append(f'<circle cx="{x + w * 0.8:.1f}" cy="{y + 40 + r:.1f}" r="{r:.1f}" fill="none" stroke="{stroke}"/>')
    f.line(x + w * 0.3 - ew / 2 - 8, y + 40 + r, x + w * 0.3 + ew / 2 + 8, y + 40 + r, c["muted"], 1,
           ' stroke-dasharray="3 3"')


def picker(f: Fig, x, y, right) -> float:
    """The pile type picker above the sheet (a native ComboBox): 'Pile type' and 'P1 ▾'."""
    c = f.c
    yc = y + ITEM / 2
    lw = f.text(x, yc, "Pile type", (x, y, right, y + ITEM), color=c["muted"])
    bx = x + lw + 8
    bw = text_w("P1") + 2 * TEXT_PAD + 20
    f.rect(bx, y, bw, ITEM, fill=c["card"], stroke=c["border"], rx=4, what="picker")
    f.text(bx + TEXT_PAD, yc, "P1", (bx, y, bx + bw - 20, y + ITEM))
    chevron_down(f, bx + bw - 12, yc, c["icon"])
    return y + ITEM + 8


def inner_tabs(f: Fig, x, y, right, chosen: str) -> float:
    """Option C's tabs inside the page, Scenes | Sheet (D16: a native TabControl), drawn as a strip with an underline."""
    c = f.c
    tx = x
    for name in ("Scenes", "Sheet"):
        tw = text_w(name, bold=name == chosen) + 2 * 12
        if name == chosen:
            f.line(tx, y + ROW_H - 1, tx + tw, y + ROW_H - 1, c["fg"], 2)
        f.text(tx + 12, y + ROW_H / 2, name, (tx, y, tx + tw, y + ROW_H), bold=name == chosen,
               color=c["fg"] if name == chosen else c["muted"])
        tx += tw
    f.line(x, y + ROW_H + 0.5, right, y + ROW_H + 0.5, c["border"])
    return y + ROW_H + 12


def table(f: Fig, x, y, w) -> tuple[float, float]:
    """The Pile types page's table, schematic: its first column header and three rows, the first selected."""
    c = f.c
    rh = ROW_H
    f.rect(x, y, w, rh * 4, fill=c["card"], stroke=c["border"], what="table")
    f.text(x + 8, y + rh / 2, TYPE_HEADER, (x, y, x + 80, y + rh), bold=True)
    for i in range(1, 4):
        f.line(x, y + rh * i + 0.5, x + w, y + rh * i + 0.5, c["border"])
    f.line(x + 80, y, x + 80, y + rh * 4, c["border"])
    f.rect(x + 1, y + rh + 1, w - 2, rh - 1, fill=c["hover"], what="selected row")
    f.text(x + 8, y + rh * 1.5, "P1", (x, y + rh, x + 80, y + rh * 2))
    for i in (2, 3):
        f.rect(x + 8, y + rh * i + 11, 40, 10, fill=c["skel"], rx=3, what="cell")
    for i in range(1, 4):
        f.rect(x + 92, y + rh * i + 11, w - 120, 10, fill=c["skel"], rx=3, what="cells")
    return y + rh * 1.5, y + rh * 4


def side_pane(f: Fig, x, w, tabs: list[str], chosen: str, title: str, export: int | None, body: str) -> None:
    c = f.c
    f.rect(x, TOP_H, w, WIN_H - TOP_H, fill=c["bg"], what="side pane")
    f.line(x + 0.5, TOP_H, x + 0.5, WIN_H, c["border"])
    left, right = x + 1, x + w
    # D1: the tabs, then + (Open a tab) and ⤢ (Move to).
    y = TOP_H
    m = (STRIP_H - ITEM) / 2
    tx = left + TAB_STRIP_PAD_L
    for name in tabs:
        tw = text_w(name) + 2 * TAB_PAD
        if name == chosen:
            f.rect(tx, y + m, tw, ITEM, fill=c["hover"], rx=4, what="open tab")
        f.text(tx + TAB_PAD, y + STRIP_H / 2, name, (tx, y + m, tx + tw, y + m + ITEM))
        tx += tw + ITEM_GAP
    for glyph in ("+", "⤢"):
        if tx + ITEM > right - 4:
            fail(f"{f.label}: the side pane's tabs leave no room for + and ⤢")
        f.text(tx + ITEM / 2, y + STRIP_H / 2, glyph, (tx, y + m, tx + ITEM, y + m + ITEM), color=c["icon"],
               anchor="middle")
        tx += ITEM + ITEM_GAP
    # D2: the open tab's title in bold, its ⌄, and its main button at the end.
    y += STRIP_H
    tw = f.text(left + D2_PAD_L, y + STRIP_H / 2, title, (left + D2_PAD_L, y, right - D2_PAD_R, y + STRIP_H), bold=True)
    chevron_down(f, left + D2_PAD_L + tw + ITEM / 2, y + STRIP_H / 2, c["icon"])
    if export:
        sl, _ = split_button(f, right - D2_PAD_R, y + STRIP_H / 2, ITEM)
        f.marker(sl - 16, y + STRIP_H / 2, export)
    # D3: the body.
    y += STRIP_H
    pad = 16
    if body == "scenes":
        scenes(f, left + pad, y + 8, w - 1 - 2 * pad, WIN_H - y - 24, "P1", selected=True)
    elif body == "sheet":
        sheet(f, left + pad, y + 8, w - 1 - 2 * pad, WIN_H - y - 24, "P1")


def page(f: Fig, x, w, body: str, export_in_page: int | None = None) -> None:
    c = f.c
    f.rect(x, TOP_H, w, WIN_H - TOP_H, fill=c["bg"], what="page")
    f.line(x, WIN_H - STATUS_H + 0.5, x + w, WIN_H - STATUS_H + 0.5, c["border"])  # E, the status line, under the page
    left, right = x + PAGE_GAP, x + w - PAGE_GAP
    y = TOP_H + PAGE_GAP
    bottom = WIN_H - STATUS_H - PAGE_GAP
    if body == "sheet":
        y = picker(f, left, y, right)
        sheet(f, left, y, right - left, bottom - y, "P1")
    elif body in ("tabs-sheet", "tabs-scenes"):
        y = inner_tabs(f, left, y, right, "Sheet" if body == "tabs-sheet" else "Scenes")
        if body == "tabs-sheet":
            y = picker(f, left, y, right)
            sheet(f, left, y, right - left, bottom - y, "P1")
        else:
            y = picker(f, left, y, right)
            scenes(f, left, y, right - left, bottom - y, "P1")
    elif body == "table":
        row_y, end = table(f, left, y, right - left)
        f.text(left, end + 20, "Selecting a row selects its drawing,", (left, end + 8, right, end + 32),
               color=c["muted"])
        f.text(left, end + 42, "and a pick in the drawing selects the row.", (left, end + 30, right, end + 54),
               color=c["muted"])
        return row_y


# ---- the options ------------------------------------------------------------------------------------------------------

OPTIONS = [
    {
        "key": "A", "name": "One sheet, one place, one Export", "recommended": True, "exports": 1,
        "figs": [
            dict(sub="Output › Drawing", title=DRAWING, open=DRAWING, export=1, pane=None, body="sheet"),
            dict(sub="Input › Pile types, with the side pane's Drawing tab", title=PAGES[0], open=PAGES[0],
                 export=None, body="table",
                 pane=dict(tabs=[DRAWING] + PANE_TABS_REST, chosen=DRAWING, title=DRAWING, export=None, body="scenes")),
        ],
        "where": "Export sits in A2.2 of Output › Drawing only. The side pane's Drawing tab is the working drawing "
                 "beside the input pages, with the selection crossing both ways, and has no Export. "
                 f"v20's {MOVE_TO} › {EXPAND} › Sheet tab is retired.",
    },
    {
        "key": "B", "name": "Keep v20 exactly", "recommended": False, "exports": 2,
        "figs": [
            dict(sub="Output › Drawing", title=DRAWING, open=DRAWING, export=1, body="sheet",
                 pane=dict(tabs=[DRAWING] + PANE_TABS_REST, chosen=DRAWING, title=DRAWING, export=None, body="scenes")),
            dict(sub=f"Side pane after ⤢ {MOVE_TO} › {EXPAND}, Sheet tab", title=DRAWING, open=DRAWING, export=1,
                 body=None, expanded=True,
                 pane=dict(tabs=[DRAWING, "Sheet"] + PANE_TABS_REST, chosen="Sheet", title="Sheet", export=2,
                           body="sheet")),
        ],
        "where": "Export sits in A2.2 of Output › Drawing, and again on the side pane's Sheet tab, which opens "
                 f"after ⤢ {MOVE_TO} › {EXPAND}. The same sheet shows in two places, each with its own Export.",
    },
    {
        "key": "C", "name": "Tabs inside the Drawing page", "recommended": False, "exports": 1,
        "figs": [
            dict(sub="Output › Drawing, Sheet tab", title=DRAWING, open=DRAWING, export=1, pane=None,
                 body="tabs-sheet"),
            dict(sub="Output › Drawing, Scenes tab", title=DRAWING, open=DRAWING, export=None, pane=None,
                 body="tabs-scenes"),
        ],
        "where": "Export sits in A2.2 while the Drawing page's Sheet tab is open. The scenes move into the page's "
                 "Scenes tab; the side pane has no Drawing tab, so an input page shows no drawing beside it.",
    },
]
REASON = ("One sheet, one place, one Export. The canvas' designed home is a pane tab (DrawingCanvas.cs:15), and the "
          "deliverable sits under Output.")


def draw(fig: dict, look: tuple, opt: dict, n: int) -> tuple[str, Fig]:
    name, _, pid = look
    f = Fig(f"{name} {opt['key']}{n}", theme(look[1]))
    c = f.c
    pane = fig.get("pane")
    expanded = fig.get("expanded", False)
    sb, pg, pn = share(WIN_W, pane is not None, expanded)
    assert sb == SIDEBAR_W, (sb, "the sidebar shows open at this width")
    if not expanded and pg < PAGE_FLOOR:
        fail(f"{f.label}: the page is {pg}, under its floor {PAGE_FLOOR}")
    if sb + pg + pn != WIN_W:
        fail(f"{f.label}: the parts' widths {sb}+{pg}+{pn} do not make the window's {WIN_W}")
    f.rect(0, 0, WIN_W, WIN_H, fill=c["bg"], what="window")
    top_row(f, fig["title"], fig["export"], pane is not None)
    sidebar(f, fig["open"])
    row_y = None
    if pg:
        row_y = page(f, sb, pg, fig["body"])
    if pane:
        side_pane(f, sb + pg, pn, pane["tabs"], pane["chosen"], pane["title"], pane["export"], pane["body"])
    if row_y is not None and pane and pane["body"] == "scenes":
        # The selection crosses both ways: a row of the table and the drawing in the pane.
        x0, x1 = sb + pg - PAGE_GAP - 4, sb + pg + 16 + 40
        y1 = TOP_H + 2 * STRIP_H + 8 + 60
        f.path(f"M{x0:.1f} {row_y:.1f}C{x0 + 30:.1f} {row_y:.1f} {x1 - 30:.1f} {y1:.1f} {x1:.1f} {y1:.1f}", c["mark"],
               2, box=(x0, min(row_y, y1), x1, max(row_y, y1)))
        for (px, py, dx) in ((x0, row_y, 1), (x1, y1, -1)):
            f.path(f"M{px + 7 * dx:.1f} {py - 5:.1f}L{px:.1f} {py:.1f}L{px + 7 * dx:.1f} {py + 5:.1f}", c["mark"], 2)
    f.rect(0.5, 0.5, WIN_W - 1, WIN_H - 1, stroke=c["border"], what="frame edge")
    f.check()
    return f.svg(f"{name} · option {opt['key']} · {fig['sub']}"), f


# ---- the page ---------------------------------------------------------------------------------------------------------

SHOWN: set[str] = set()


def num(v) -> str:
    s = str(v)
    SHOWN.add(s)
    return s


def build() -> str:
    cols = []
    for look in LOOKS:
        name = look[0]
        cells = []
        for opt in OPTIONS:
            figs = []
            for i, fig in enumerate(opt["figs"], 1):
                svg, f = draw(fig, look, opt, i)
                figs.append(f'<figure>{svg}<figcaption>{esc(fig["sub"])}</figcaption></figure>')
            n = opt["exports"]
            c = theme(look[1])
            marks = " ".join(f'<span class="mk" style="background:{c["mark"]};color:{c["mark_fg"]}">{num(i)}</span>'
                             for i in range(1, n + 1))
            badge = '<span class="badge">Recommended</span>' if opt["recommended"] else ""
            reason = (f'<p class="reason">' + esc(REASON).replace("DrawingCanvas.cs:15", "<code>DrawingCanvas.cs:15</code>")
                      + "</p>") if opt["recommended"] else ""
            cells.append(
                f'<section class="opt{" rec" if opt["recommended"] else ""}" id="{name.lower()}-{opt["key"].lower()}">'
                f'<h3>{opt["key"]} · {esc(opt["name"])} {badge}</h3>{reason}'
                + "".join(figs)
                + f'<p class="where"><b>Exports: {num(n)}</b> {marks}. {esc(opt["where"])}</p></section>')
        cols.append(f'<h2>{name} light</h2><div class="grid">{"".join(cells)}</div>')

    sb, pg_open, pn = share(WIN_W, True)
    _, pg_closed, _ = share(WIN_W, False)
    sizes = (f"Each window is drawn to scale at {num(WIN_W)} × {num(WIN_H)} logical px (the RebarX gallery scenario's "
             f"size): sidebar {num(SIDEBAR_W)}, side pane {num(pn)}, page {num(pg_open)} beside the pane or "
             f"{num(pg_closed)} without it, top row {num(TOP_H)}, status line {num(STATUS_H)}, tree rows "
             f"{num(ROW_H)}, page padding {num(PAGE_GAP)}.")
    src = "".join(f"<li>{esc(k)}: <code>{esc(v)}</code></li>" for k, v in sorted(SOURCES.items()))
    template = (HERE / "page.html").read_text(encoding="utf-8")
    page_html = (template.replace("{{SIZES}}", sizes)
                 .replace("{{BODY}}", "".join(cols))
                 .replace("{{SOURCES}}", src)
                 .replace("{{EXPORT_PDF}}", esc(EXPORT_PDF)).replace("{{EXPORT_CAD}}", esc(EXPORT_CAD))
                 .replace("{{OVERLAP}}", (HERE / "overlap.js").read_text(encoding="utf-8")))
    return page_html


# Names, not numbers: a token like A1, A2.2, P1 or D16 is a part's or a paper's name.
NAME = re.compile(r"\b(?:[A-Z]{1,2}\d+(?:\.\d+)*|v\d+|#\d+|O\d|T\d[a-e]?)\b")


def check_numbers(page_html: str) -> int:
    body = re.sub(r"<(script|style|code|cite)\b.*?</\1>", " ", page_html, flags=re.S)
    body = re.sub(r"<[^>]+>", " ", body)
    body = html.unescape(body)
    body = NAME.sub(" ", body)
    found = re.findall(r"\d+(?:\.\d+)?", body)
    for tok in found:
        if tok not in SHOWN:
            fail(f"the number {tok} on the page is tied to no value the builder put")
    return len(found)


def check_external(page_html: str) -> None:
    for m in re.finditer(r'(?:src|href)="(https?:)?//', page_html):
        fail(f"an external request at {m.start()}")
    if "@import" in page_html or "url(http" in page_html:
        fail("an external request in CSS")


def main() -> int:
    page_html = build()
    n = check_numbers(page_html)
    check_external(page_html)
    if FAILURES:
        print("build: page NOT written:", file=sys.stderr)
        for f in FAILURES:
            print("  - " + f, file=sys.stderr)
        return 1
    (HERE / "index.html").write_text(page_html, encoding="utf-8", newline="\n")
    print(f"build: index.html written; {len(LOOKS) * sum(len(o['figs']) for o in OPTIONS)} windows, "
          f"{n} numbers checked, layout clean (no overlaps, all inside the frame, every text fits its box); "
          f"{len(SOURCES)} sources")
    return 0


if __name__ == "__main__":
    sys.exit(main())
