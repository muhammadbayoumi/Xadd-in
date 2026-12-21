"""RebarX data entry study (#1291, 2026-12-21): one page for the three zone tables, lists in place of typing, and a
Settings split with its sources.

Everything the page says about a table, a column, a unit, an option, a range or a check is read from the code on
main, never typed here:
  - modules/rebarx/mbi.rebarx.ui/RebarXTables.cs     the seven tables, their columns, headers, units, required flags;
  - modules/rebarx/mbi.rebarx.ui/RebarXSettings.cs   today's four Settings sections;
  - modules/rebarx/mbi.rebarx.core/Inputs.cs         the option enums, the defaults;
  - modules/rebarx/mbi.rebarx.core/PileScheduleBuilder.cs   the V-01 ranges and the severities of V-04 and C-03;
  - modules/rebarx/mbi.rebarx.core/Issues.cs         the rule ids;
  - docs/rebarx/pages/2026-12-16-piles-module-concept-v26/v26.html   the concept's example type P1 (the mock-ups' rows).
The proposal (which column takes which list, which group a setting goes to) is the study's input, given by name; the
builder stops if it names a column the code does not hold, or leaves one out.

usage: python -I build.py <repo> <out.html>
"""
import html
import json
import os
import re
import sys

REPO, OUT = sys.argv[1], sys.argv[2]
UI = os.path.join(REPO, "modules", "rebarx", "mbi.rebarx.ui")
CORE = os.path.join(REPO, "modules", "rebarx", "mbi.rebarx.core")
HERE = os.path.dirname(os.path.abspath(__file__))


def read(*p):
    with open(os.path.join(*p), encoding="utf-8") as f:
        return f.read()


def line_of(text, needle):
    i = text.index(needle)
    return text.count("\n", 0, i) + 1


tables_cs = read(UI, "RebarXTables.cs")
settings_cs = read(UI, "RebarXSettings.cs")
content_cs = read(UI, "RebarXContent.cs")
inputs_cs = read(CORE, "Inputs.cs")
builder_cs = read(CORE, "PileScheduleBuilder.cs")
issues_cs = read(CORE, "Issues.cs")
sheet_cs = read(REPO, "mbiXaddin", "PlatformBridge", "ExcelTableSheet.cs")
choice_cs = read(REPO, "platform", "mbi.platform", "Editing", "TableSheetDraft.cs")
editor_cs = read(REPO, "platform", "mbi.platform", "Window", "Table", "TableEditor.cs")
v26 = read(REPO, "docs", "rebarx", "pages", "2026-12-16-piles-module-concept-v26", "v26.html")

# ---- the code's names ------------------------------------------------------------------------------------------
pile_tables = dict(re.findall(r'public const string (\w+) = "(\w+)";', inputs_cs))
local_names = {"Zone": "Zone", "Length": "Length", "ProjectName": "Project", "DrawnBy": "DrawnBy",
               "CheckedBy": "CheckedBy", "ApprovedBy": "ApprovedBy", "Notes": "ProjectNotes"}
for k, v in local_names.items():
    assert re.search(r'public const string %s = "%s";' % (k, v), tables_cs), k

named = {}
for key, header, unit in re.findall(r'\[(PileTables\.\w+|\w+)\] = \("([^"]+)", (\w+|null)\)', tables_cs):
    core = key.split(".")[-1]
    core = pile_tables.get(core, core) if key.startswith("PileTables.") else local_names.get(core, core)
    named[core] = (header, {"Millimetres": "mm", "BarDiameters": "Ø", "Metres": "m", "null": None}[unit])


def words(name):
    return name[0] + "".join(" " + c.lower() if c.isupper() else c for c in name[1:])


enums = {}
for name, body in re.findall(r"public enum (\w+)\s*\{(.*?)\}", inputs_cs, re.S):
    members = re.findall(r"(\w+) = (\d+),", body)
    enums[name] = [m for m, _ in sorted(members, key=lambda m: int(m[1]))]
SHAPE_NAME = re.search(r'case BarShapeReference\.Bs8666Of2005:\s*return "([^"]+)"', read(CORE, "Results.cs")).group(1)


def choices(enum):
    return [SHAPE_NAME] if enum == "BarShapeReference" else [words(m) for m in enums[enum]]


# Each table's columns, in order, as Add(...) lists them.
order = ["Settings", "Types", "Longitudinal", "Spiral", "Rings", "Piles", "Caps"]
starts = [tables_cs.index("Add(PileTables.%s," % t) for t in order] + [tables_cs.index("All = new ReadOnlyCollection")]
TABLES = []
for i, t in enumerate(order):
    block = tables_cs[starts[i]:starts[i + 1]]
    cols = []
    if "ZoneColumns(" in block:
        cols += [("Mark", None, "Type", ""), ("Number", None, "Zone", ""), ("Number", None, "Length", "")]
    for kind, enum, ref, tail in re.findall(r"\b(Mark|Number|Text|Option<(\w+)>)\((?:PileTables|RebarXTables)?\.?(\w+)((?:[^()]|\([^()]*\))*)\)", block):
        if ref in ("Settings", "Types", "Longitudinal", "Spiral", "Rings", "Piles", "Caps"):
            continue
        cols.append((kind.split("<")[0], enum or None, ref, tail))
    out = []
    for kind, enum, ref, tail in cols:
        core = local_names.get(ref, ref)
        core = pile_tables.get(core, core)
        if kind == "Option":
            header, unit = words(core), None
        else:
            header, unit = named[core]
        required = kind in ("Mark", "Number") and "required: false" not in tail
        out.append(dict(core=core, kind=kind, enum=enum, header=header, unit=unit, required=required,
                        choices=choices(enum) if enum else None))
    TABLES.append(dict(id=pile_tables[t], name="RebarX_" + pile_tables[t], sheet="RebarX " + words(pile_tables[t]),
                       cols=out, line=line_of(tables_cs, "Add(PileTables.%s," % t)))
TBY = {t["id"]: t for t in TABLES}
assert [len(t["cols"]) for t in TABLES] == [22, 5, 5, 5, 5, 8, 2], [len(t["cols"]) for t in TABLES]


def col(table, core):
    m = [c for c in TBY[table]["cols"] if c["core"] == core]
    assert len(m) == 1, (table, core)
    return m[0]


# ---- the core's checks ---------------------------------------------------------------------------------------------
consts = {}
for line in re.findall(r"private const double ([^;]+);", builder_cs):
    for part in line.split(","):
        k, v = [s.strip() for s in part.split("=")]
        consts[k] = v
consts["MaxCage"] = re.search(r"public const double MaxCageLength = (\d+);", inputs_cs).group(1)
consts["MaxProjection"] = consts["MaxLap"]
num = {k: float(v) for k, v in consts.items() if re.fullmatch(r"-?[\d.]+", v)}
rule_ids = dict(re.findall(r'public const string (\w+) = "([A-Z]-\d+)";', issues_cs))


def severity(rule):
    return re.search(r"Add\(PileRules\.%s, IssueSeverity\.(\w+)" % rule, builder_cs).group(1)


SEV = {r: severity(r) for r in ("UnknownType", "UnknownCap", "ValueImpossible", "TypeMarkRepeated", "PileMarkRepeated", "CapNameRepeated")}
assert SEV["UnknownType"] == "Error" and SEV["UnknownCap"] == "Warning", SEV


def rng(lo, hi, whole=False, lo_excl=False):
    a = num[lo] if lo in num else float(lo)
    b = num[hi] if hi in num else float(hi)
    f = lambda x: ("{:,.0f}".format(x) if x == int(x) else str(x))
    return "%s %s … %s%s" % ("&gt;" if lo_excl else "≥", f(a), f(b), ", whole" if whole else "")


# ---- the proposal, by column ---------------------------------------------------------------------------------------
# kind: ref (another table's keys), opt (a fixed option set), bars (the project's bar sizes), range, key, text, auto.
REF_TYPE = ("ref", "RebarX_PileTypes[Type]", "V-04 " + SEV["UnknownType"])
P = {
    ("PileTypes", "Type"): ("key", "unique, the bar marks start with it", rule_ids["TypeMarkRepeated"] + " " + SEV["TypeMarkRepeated"]),
    ("PileTypes", "Diameter"): ("range", rng("0", "MaxDiameter", lo_excl=True), "V-01 Error"),
    ("PileTypes", "Cover"): ("range", rng("0", "MaxCover"), "V-01 Error"),
    ("PileTypes", "CageLength"): ("range", rng("0", "MaxCage", lo_excl=True), "V-01 Error"),
    ("PileTypes", "PileCount"): ("range", rng("0", "MaxPiles", whole=True), "V-01 Error"),
    ("Piles", "Pile"): ("key", "unique", rule_ids["PileMarkRepeated"] + " " + SEV["PileMarkRepeated"]),
    ("Piles", "Type"): REF_TYPE,
    ("Piles", "X"): ("range", "any number", "none"),
    ("Piles", "Y"): ("range", "any number", "none"),
    ("Piles", "CutOff"): ("range", rng("MinLevel", "MaxLevel"), "V-01 Error"),
    ("Piles", "Toe"): ("range", rng("MinLevel", "MaxLevel"), "V-01 Error"),
    ("Piles", "OnKeyPlan"): ("opt", None, "V-01 Error"),
    ("Piles", "Cap"): ("ref", "RebarX_PileCaps[Cap]", "C-03 " + SEV["UnknownCap"]),
    ("PileCaps", "Cap"): ("key", "unique", rule_ids["CapNameRepeated"] + " " + SEV["CapNameRepeated"]),
    ("PileCaps", "Thickness"): ("range", rng("0", "MaxThickness", lo_excl=True), "V-01 Error"),
}
for z in ("LongitudinalZones", "SpiralZones", "RingZones"):
    P[(z, "Type")] = REF_TYPE
    P[(z, "Zone")] = ("auto", "next number of the type", "none")
    P[(z, "Length")] = ("range", "&gt; 0, up to the cage", "Z-01 Error")
    P[(z, "Bar")] = ("bars", "the project's bar sizes; the core takes " + rng("MinBar", "MaxBar"), "V-01 Error")
P[("LongitudinalZones", "Count")] = ("range", rng("1", "MaxCount", whole=True), "V-01 Error")
P[("SpiralZones", "Pitch")] = ("range", "&gt; the bar, up to {:,.0f}".format(num["MaxPitch"]), "V-01 Error")
P[("RingZones", "Spacing")] = ("range", "&gt; the bar, up to the cage", "V-01 Error")
S = "Settings"
for c in ("SizeChangeLapBar", "SizeChangeLapPosition", "AddedBarsStart", "LapClearSpacing", "RingDistribution",
          "SpiralEndTurns", "CutLengthRounding", "BarShapeReference", "KeyPlanPiles"):
    P[(S, c)] = ("opt", None, "V-01 Error")
P[(S, "StockLength")] = ("range", rng("MinStock", "MaxStock"), "V-01 Error")
for c in ("LapLongitudinal", "LapSpiral", "LapRing"):
    P[(S, c)] = ("range", rng("0", "MaxLap") + " Ø; the lap ≥ {:,.0f} mm".format(float(re.search(r"MinimumLap = (\d+)", inputs_cs).group(1))), "V-01, K-03 Error")
P[(S, "MinClearSpacing")] = ("range", rng("0", "MaxMinSpacing"), "V-01 Error")
P[(S, "Cover")] = ("range", rng("0", "MaxCover"), "V-01 Error")
P[(S, "Projection")] = ("range", rng("0", "MaxProjection") + " Ø", "V-01 Error")
P[(S, "Embedment")] = ("range", rng("0", "MaxEmbedment"), "V-01 Error")
for c in ("Project", "DrawnBy", "CheckedBy", "ApprovedBy", "ProjectNotes"):
    P[(S, c)] = ("text", "free text", "none")

all_cols = {(t["id"], c["core"]) for t in TABLES for c in t["cols"]}
assert set(P) == all_cols, (set(P) ^ all_cols)

KIND = {"ref": ("قائمة من جدول آخر", "List from another table"), "opt": ("قائمة ثابتة", "Fixed list"),
        "bars": ("قائمة الأقطار", "Bar sizes list"), "range": ("مدى رقمي", "Number range"),
        "key": ("مفتاح فريد", "Unique key"), "text": ("نص حر", "Free text"), "auto": ("تلقائي", "Automatic")}
counts = {}
for (t, c), (k, _, _) in P.items():
    counts[k] = counts.get(k, 0) + 1
n_lists_today = sum(1 for t in TABLES for c in t["cols"] if c["choices"])
assert n_lists_today == counts["opt"]

# ---- the Settings groups ------------------------------------------------------------------------------------------
today_sections = []
for title_const, body in re.findall(r"new RecordSection\((\w+), \w+, new\[\]\s*\{(.*?)\}\)", settings_cs, re.S):
    title = re.search(r'%s = "([^"]+)"' % title_const, settings_cs).group(1)
    rows = []
    if "RecordRow.Fixed(MinimumLapLabel" in body:
        rows.append("Minimum lap")
    for ref in re.findall(r"Row\((?:PileTables|RebarXTables)\.(\w+)", body):
        core = pile_tables.get(local_names.get(ref, ref), local_names.get(ref, ref))
        rows.append(col("Settings", core)["header"])
    today_sections.append((title, rows))
assert [t for t, _ in today_sections] == ["From the code", "Bars", "Project specs", "Drawing sheet"]

H = lambda c: col("Settings", c)["header"]
GROUPS = {
    "A": [
        ("Design and code", "التصميم والكود: يحدده المهندس من الكود ومن رسومات التصميم", "ACI 315R-18, Part A",
         ["BarShapeReference", "#Bar sizes", "#Minimum lap", "LapLongitudinal", "LapSpiral", "LapRing", "Cover",
          "MinClearSpacing", "LapClearSpacing", "SpiralEndTurns", "Projection", "Embedment"]),
        ("Detailing and fabrication", "التفريد والتصنيع: يقرره المُفرِّد والمورّد", "ACI 315R-18, Part B",
         ["StockLength", "CutLengthRounding", "SizeChangeLapBar", "SizeChangeLapPosition", "AddedBarsStart", "RingDistribution"]),
        ("Drawing sheet", "اللوحة: بيانات المشروع في الختم والملاحظات ومسقط الخوازيق", "BS 8666 schedule header; Revit Project Information",
         ["KeyPlanPiles", "Project", "DrawnBy", "CheckedBy", "ApprovedBy", "ProjectNotes"]),
    ],
    "B": [
        ("Code", "الكود", "the owner's words", ["BarShapeReference", "#Minimum lap", "LapLongitudinal", "LapSpiral", "LapRing",
                                                 "MinClearSpacing", "LapClearSpacing", "SpiralEndTurns"]),
        ("User preferences", "تفضيلات المستخدم", "the owner's words",
         ["StockLength", "CutLengthRounding", "SizeChangeLapBar", "SizeChangeLapPosition", "AddedBarsStart", "RingDistribution", "KeyPlanPiles"]),
        ("Project", "المشروع", "the owner's words", ["Cover", "Projection", "Embedment", "Project", "DrawnBy", "CheckedBy", "ApprovedBy", "ProjectNotes"]),
    ],
}
settings_cores = [c["core"] for c in TBY["Settings"]["cols"]]
for opt, groups in GROUPS.items():
    placed = [r for g in groups for r in g[3] if not r.startswith("#")]
    assert sorted(placed) == sorted(settings_cores), (opt, set(placed) ^ set(settings_cores))
today_rows = sorted(r for _, rows in today_sections for r in rows if r != "Minimum lap")
assert today_rows == sorted(c["header"] for c in TBY["Settings"]["cols"]), "today's sections hold every Settings column"


def group_rows(rows):
    out = []
    for r in rows:
        if r == "#Minimum lap":
            out.append('Minimum lap <span class="tag">fixed</span>')
        elif r == "#Bar sizes":
            out.append('Bar sizes <span class="tag new">new, Q3</span>')
        else:
            out.append(html.escape(H(r)))
    return out


# ---- the concept's P1 (the mock-ups' rows) -------------------------------------------------------------------------
p1 = re.search(r"\{mark:'P1',D:(\d+),cover:(\d+),cage:(\d+),count:(\d+).*?long:\[(.*?)\],spiral:\[(.*?)\],rings:\[(.*?)\]\}", v26)
D, COVER, CAGE, COUNT = (int(p1.group(i)) for i in range(1, 5))


def zones(src, a, b):
    rows, top = [], 0
    for m in re.finditer(r"\{len:(\d+),(\w+):(\d+),(\w+):(\d+)\}", src):
        ln = int(m.group(1))
        vals = {m.group(2): int(m.group(3)), m.group(4): int(m.group(5))}
        rows.append(dict(len=ln, frm=top, to=top + ln, a=vals[a], b=vals[b]))
        top += ln
    return rows


ZL = zones(p1.group(5), "n", "d")
ZS = zones(p1.group(6), "d", "pitch")
ZR = zones(p1.group(7), "d", "sp")
for z in (ZL, ZS, ZR):
    assert z[-1]["to"] == CAGE, "the concept's P1 zones cover its cage"

f0 = lambda x: "{:,.0f}".format(x)

ZONE_TABLES = [("LongitudinalZones", "Longitudinal zones", ZL, ("Count", "Bar")),
               ("SpiralZones", "Spiral zones", ZS, ("Bar", "Pitch")),
               ("RingZones", "Ring zones", ZR, ("Bar", "Spacing"))]


def hdr(table, core):
    c = col(table, core)
    return c["header"] + (" (%s)" % c["unit"] if c["unit"] else "")


def zone_grid(table, rows, cols, with_type, list_cells):
    """One zone table as the window would draw it: Add above (per #1277), «*» line, × per row."""
    th = (['<th>%s</th>' % hdr(table, "Type")] if with_type else []) + [
        '<th>%s</th>' % hdr(table, "Zone"), '<th class="n">%s</th>' % hdr(table, "Length"),
        '<th class="n d">From–to (mm)</th>'] + ['<th class="n">%s</th>' % hdr(table, c) for c in cols] + ['<th></th>']
    body = []
    for i, r in enumerate(rows):
        vals = [r["a"], r["b"]]
        cells = []
        if with_type:
            cells.append('<td class="t">P1%s</td>' % (' <i class="dd">▾</i>' if list_cells else ""))
        cells.append('<td class="%s">%d</td>' % ("auto" if not with_type else "", i + 1))
        cells.append('<td class="n">%s</td>' % f0(r["len"]))
        cells.append('<td class="n d">%s–%s</td>' % (f0(r["frm"]), f0(r["to"])))
        for c, v in zip(cols, vals):
            lst = list_cells and c == "Bar"
            cells.append('<td class="n">%s%s</td>' % (f0(v), ' <i class="dd">▾</i>' if lst else ""))
        cells.append('<td class="x">×</td>')
        body.append("<tr>%s</tr>" % "".join(cells))
    span = len(th)
    body.append('<tr class="star"><td colspan="%d">* New zone</td></tr>' % span)
    return "<table class=\"grid\"><thead><tr>%s</tr></thead><tbody>%s</tbody></table>" % ("".join(th), "".join(body))


def mock_a():
    parts = ['<div class="wbar"><span>RebarX › Piles › <b>Cage</b></span></div>',
             '<div class="wbody"><div class="pick"><span class="lbl">Pile type</span>'
             '<span class="seg on">P1</span><span class="seg">P2</span><span class="seg">P3</span></div>'
             '<p class="card">P1 · Ø%s · cover %s mm · cage %s mm · %s piles</p>' % (f0(D), COVER, f0(CAGE), COUNT)]
    for table, title, rows, cols in ZONE_TABLES:
        parts.append('<div class="th"><b>%s</b><span class="btn">+ Add zone</span></div>' % title)
        parts.append(zone_grid(table, rows, cols, False, True))
    parts.append("</div>")
    return "".join(parts)


def mock_b():
    parts = ['<div class="wbar"><span>RebarX › Piles › <b>Cage</b></span></div><div class="wbody">']
    for table, title, rows, cols in ZONE_TABLES:
        parts.append('<div class="th"><b>%s</b><span class="btn">+ Add zone</span></div>' % title)
        parts.append(zone_grid(table, rows, cols, True, True))
    parts.append('<p class="more">… and the rows of P2 and P3 under P1\'s, in each table</p></div>')
    return "".join(parts)


def mock_c():
    letters = "ABCDEFGHIJKLMNOPQ"
    head = ['<tr><td class="rh"></td>' + "".join('<td class="ch">%s</td>' % l for l in letters) + "</tr>"]
    grid = {}
    grid[(1, 0)] = ("RebarX Cage", "title")
    grid[(2, 0)] = ("Each zone of a type's bars, numbered from the top of the cage …", "desc")
    c0 = 0
    for table, title, rows, cols in ZONE_TABLES:
        hs = ["Type", "No.", "Length"] + [col(table, c)["header"] for c in cols]
        grid[(3, c0)] = (title, "cap")
        for j, h in enumerate(hs):
            grid[(4, c0 + j)] = (h, "hd")
        for i, r in enumerate(rows):
            for j, v in enumerate(["P1", str(i + 1), f0(r["len"]), f0(r["a"]), f0(r["b"])]):
                grid[(5 + i, c0 + j)] = (v, "num" if j > 1 else "")
        c0 += len(hs) + 1
    trs = []
    for r in range(1, 9):
        tds, skip = ['<td class="rh">%d</td>' % r], 0
        for c in range(len(letters)):
            if skip:
                skip -= 1
                continue
            v, cls = grid.get((r, c), ("", ""))
            if cls in ("title", "desc"):
                tds.append('<td class="%s" colspan="%d">%s</td>' % (cls, len(letters), html.escape(v)))
                break
            if cls == "cap":
                tds.append('<td class="%s" colspan="5">%s</td>' % (cls, html.escape(v)))
                skip = 4
                continue
            tds.append('<td class="%s">%s</td>' % (cls, html.escape(v)))
        trs.append("<tr>%s</tr>" % "".join(tds))
    tabs = '<div class="xtabs"><span>RebarX Pile types</span><span class="on">RebarX Cage</span><span>RebarX Piles</span><span>…</span></div>'
    return '<div class="xl"><table>%s%s</table>%s</div>' % ("".join(head), "".join(trs), tabs)


# What one new zone row asks the user to type, by option: the zone tables' columns, less what the page fills.
zone_cols = len(TBY["LongitudinalZones"]["cols"])
assert zone_cols == 5
typed_a = zone_cols - 2           # Type from the picker, No. the next number
typed_b = zone_cols               # Type chosen from the list, No. typed
rows_shown = {"A": sum(len(z) for _, _, z, _ in ZONE_TABLES)}

# ---- today's state, with file:line ---------------------------------------------------------------------------------
cage_line = line_of(content_cs, "[CagePage] = new[]")
stack_line = line_of(content_cs, "private Control MakeTables(")
validation_line = line_of(sheet_cs, "The list is a typing aid only (design 4.2.3)")
alert_line = line_of(sheet_cs, "xlValidAlertWarning")
inline_eq_line = line_of(choice_cs, 'StartsWith("=", StringComparison.Ordinal)')
combo_line = line_of(editor_cs, "if (spec.Type != ColumnType.Choice) return TextColumn(spec.Header);")
TODAY = [
    ("The seven tables and their columns", "modules/rebarx/mbi.rebarx.ui/RebarXTables.cs:%d-%d" % (TABLES[0]["line"], line_of(tables_cs, "All = new ReadOnlyCollection")),
     "سبعة جداول، %d عمودًا. كل جدول في ورقة Excel خاصة به." % len(all_cols)),
    ("Cage page in the window", "modules/rebarx/mbi.rebarx.ui/RebarXContent.cs:%d, :%d" % (cage_line, stack_line),
     "صفحة Cage في النافذة تجمع الجداول الثلاثة بالفعل، واحدًا تحت الآخر، لكل الأنواع معًا (اختيار المالك 2026-12-20، ‎#310 -7881533718). في Excel هي ثلاث أوراق: RebarX Longitudinal zones وRebarX Spiral zones وRebarX Ring zones."),
    ("Columns that refer to another table", "RebarXTables.cs:%d, :%d, :%d" % (line_of(tables_cs, "private static Column[] ZoneColumns"), line_of(tables_cs, "Mark(PileTables.Type),\n                Number(PileTables.X"), line_of(tables_cs, "Mark(PileTables.Cap, required: false)")),
     "خمسة أعمدة تشير إلى جدول آخر: Type في جداول المناطق الثلاثة وفي Piles، وCap في Piles. كلها اليوم نص حر (Mark)، بلا قائمة لا في Excel ولا في النافذة."),
    ("In-cell lists Excel has today", "mbiXaddin/PlatformBridge/ExcelTableSheet.cs:%d-%d" % (validation_line, alert_line),
     "قوائم Excel موجودة فقط لأعمدة الخيارات (%d عمودًا)، بنمط Warning وتسمح بالفراغ: «typing aid only» حسب design 4.2.3." % n_lists_today),
    ("A list from a range is refused today", "platform/mbi.platform/Editing/TableSheetDraft.cs:%d" % inline_eq_line,
     "ChoiceLists.Inline يرفض قائمة تبدأ بـ «=»، فلا يستطيع اليوم أن يشير إلى عمود جدول آخر: هذا تغيير في المنصة."),
    ("The window's grid", "platform/mbi.platform/Window/Table/TableEditor.cs:%d" % combo_line,
     "النافذة تعرض عمود Choice كقائمة منسدلة لخياراته الثابتة؛ لا تعرف قائمة تأتي من جدول آخر."),
    ("Settings today", "modules/rebarx/mbi.rebarx.ui/RebarXSettings.cs:%d-%d" % (line_of(settings_cs, "new RecordSection(CodeTitle"), line_of(settings_cs, "Row(RebarXTables.Notes)")),
     "أربعة أقسام: " + "، ".join("%s (%d)" % (t, len(r)) for t, r in today_sections) + ". في Excel صف واحد من %d عمودًا." % len(settings_cores)),
]

# ---- the validation table's rows ---------------------------------------------------------------------------------
vrows = []
for t in TABLES:
    for c in t["cols"]:
        k, src, guard = P[(t["id"], c["core"])]
        if k == "opt":
            src = " · ".join(c["choices"])
        excel_today = "list, Warning" if c["choices"] else "none"
        if k in ("ref", "bars", "opt"):
            excel_new = "list, Stop (Q2)"
            window = "drop-down, list only"
        elif k == "range":
            excel_new = "number between, Stop (Q2)" if src != "any number" else "number"
            window = "number, refused out of range"
        elif k == "key":
            excel_new = "none (the check)"
            window = "typed; a repeat marked"
        elif k == "auto":
            excel_new = "none"
            window = "filled by Add zone"
        else:
            excel_new = "none"
            window = "typed"
        vrows.append(dict(table=t["id"], header=c["header"] + (" (%s)" % c["unit"] if c["unit"] else ""), kind=k,
                          src=src, today=excel_today, excel=excel_new, window=window, guard=guard,
                          req="yes" if c["required"] else ""))

lists_after = counts["ref"] + counts["opt"] + counts["bars"]
facts = dict(columns=len(all_cols), lists_today=n_lists_today, lists_after=lists_after, counts=counts,
             typed_a=typed_a, typed_b=typed_b, P1=dict(D=D, cover=COVER, cage=CAGE, count=COUNT),
             zones=[len(ZL), len(ZS), len(ZR)], groups={k: [len(g[3]) for g in v] for k, v in GROUPS.items()},
             today_sections=[(t, len(r)) for t, r in today_sections])
assert lists_after == 5 + 10 + 3, lists_after

# ---- the page ----------------------------------------------------------------------------------------------------
E = html.escape


def vtable():
    head = "<tr><th>Table</th><th>Column</th><th>النوع</th><th>Source of the list or range</th><th>Excel today</th><th>Excel proposed</th><th>Window proposed</th><th>The check (guard)</th></tr>"
    rows = []
    for r in vrows:
        rows.append('<tr class="k-%s"><td>%s</td><td><b>%s</b></td><td>%s</td><td>%s</td><td>%s</td><td>%s</td><td>%s</td><td>%s</td></tr>' % (
            r["kind"], E(r["table"]), E(r["header"]), KIND[r["kind"]][0], r["src"], r["today"], r["excel"], r["window"], E(r["guard"])))
    return '<div class="scroll"><table class="v stack"><thead>%s</thead><tbody>%s</tbody></table></div>' % (head, "".join(rows))


def groups_html(opt):
    cards = []
    for title, ar, src, rows in GROUPS[opt]:
        lis = "".join("<li>%s</li>" % r for r in group_rows(rows))
        cards.append('<div class="grp"><h4>%s</h4><p class="ar" dir="rtl">%s</p><ul>%s</ul><p class="src">%s</p></div>' % (E(title), E(ar), lis, E(src)))
    return "".join(cards)


def today_groups_html():
    cards = []
    for title, rows in today_sections:
        lis = "".join("<li>%s</li>" % E(r) for r in rows)
        cards.append('<div class="grp"><h4>%s</h4><ul>%s</ul></div>' % (E(title), lis))
    return "".join(cards)


tpl = read(HERE, "template.html")
page = (tpl.replace("{{TODAY}}", "".join('<tr><td>%s</td><td><code>%s</code></td><td dir="rtl">%s</td></tr>' % (E(a), E(b), E(c)) for a, b, c in TODAY))
        .replace("{{MOCK_A}}", mock_a()).replace("{{MOCK_B}}", mock_b()).replace("{{MOCK_C}}", mock_c())
        .replace("{{VTABLE}}", vtable())
        .replace("{{GROUPS_A}}", groups_html("A")).replace("{{GROUPS_B}}", groups_html("B")).replace("{{GROUPS_C}}", today_groups_html())
        .replace("{{FACTS}}", json.dumps(facts, ensure_ascii=False)))
for k, v in {"COLUMNS": len(all_cols), "LISTS_TODAY": n_lists_today, "LISTS_AFTER": lists_after, "REFS": counts["ref"],
             "OPTS": counts["opt"], "BARS": counts["bars"], "RANGES": sum(1 for v in P.values() if v[0] == "range" and v[1] != "any number"), "TYPED_A": typed_a,
             "TYPED_B": typed_b, "ZONE_COLS": zone_cols, "P1_ROWS": rows_shown["A"], "SETTINGS_COLS": len(settings_cores),
             "MIN_BAR": f0(num["MinBar"]), "MAX_BAR": f0(num["MaxBar"])}.items():
    page = page.replace("{{%s}}" % k, str(v))
left = re.findall(r"\{\{\w+\}\}", page)
assert not left, left
with open(OUT, "w", encoding="utf-8") as f:
    f.write(page)
print(json.dumps(facts, ensure_ascii=False, indent=1))
