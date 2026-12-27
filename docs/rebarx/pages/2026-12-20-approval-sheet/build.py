"""RebarX phase 2: the approval sheet, its PDF, its CAD file and the Export action (the study on #310's phase 2).

    python -I build.py [<repo> [index.html]]

The owner, 2026-12-20: «الخطة انه اخر المطاف اللوحة تترسم كاد وتتحول pdf للارسال للاعتماد», and later the same day
«انا عاوز انضف طريقة ممكنة حيث ان RebarX هيبقى نواة لبرنامج عملاق مع الوقتت خاص بالتتسليح والبداية هى الخوازيق
المنتج عبارة عن مدخلات يدوية والنتيجة لوحات shopdrawing باعلى كفاءة ممكنة تخرج cad , pdf وويمكن ايضا تحويلها الى
revit».

The sheets themselves are settled (#610 steps 1-11, #660, #736, #755, #788): A1 landscape, the ISO 7200 title block,
three sheets for P1 with the BBS on sheet 3 (#660, Q1 «اعتماد الخيار ب»). This page draws those sheets, from step 11's
builder, as the approval set would print them, and asks what is still open:

    Q1 paper and colour of the approval set;
    Q2 the revision table and the consultant's stamp box;
    Q3 how the PDF is written;
    Q4 what the CAD file holds;
    Q5 the Export button on the Drawing page;
    Q6 the road to Revit.

Every number comes from the model through step 11's builder (P1, example-p1-whole-mm), from probe.py's measurements
of the files it writes from those sheets, or from MEASURED below (nuget.org, 2026-12-20, each with its source). The
option keys are prefixed `ap.`.
"""
import html
import importlib.util
import os
import re
import sys
import tempfile

sys.stdout.reconfigure(encoding="utf-8")
HERE = os.path.dirname(os.path.abspath(__file__))
ARGS = [a for a in sys.argv[1:] if not a.startswith("--")]
REPO = ARGS[0] if ARGS else os.path.abspath(os.path.join(HERE, "..", "..", "..", ".."))
OUT = ARGS[1] if len(ARGS) > 1 else os.path.join(HERE, "index.html")
STEP11 = os.path.join(REPO, "docs", "rebarx", "pages", "2026-12-18-drawing-sheet-arranged")


def _load(name, path, argv):
    saved_argv, saved_out = sys.argv, sys.stdout
    sys.argv = argv
    sys.stdout = open(os.devnull, "w", encoding="utf-8")
    try:
        spec = importlib.util.spec_from_file_location(name, path)
        mod = importlib.util.module_from_spec(spec)
        sys.modules[name] = mod
        spec.loader.exec_module(mod)
    finally:
        sys.stdout.close()
        sys.argv, sys.stdout = saved_argv, saved_out
    return mod


with tempfile.TemporaryDirectory() as scratch:
    s11 = _load("step11", os.path.join(STEP11, "build.py"),
                [os.path.join(STEP11, "build.py"), REPO, os.path.join(scratch, "rebarx-610-step11-index.html")])
probe = _load("approval_probe", os.path.join(HERE, "probe.py"), [os.path.join(HERE, "probe.py")])
s1, s2 = s11.s1, s11.s2
S, N, f = s2.S, s2.N, s2.f
X_RIGHT, RIGHT_W, NOTES_Y, BORDER = s11.X_RIGHT, s11.RIGHT_W, s11.NOTES_Y, s11.BORDER
H, HT = s11.H, s11.HT
ISO_3098 = s2.ISO_SERIES
G = s1.P1                                    # D 1200, cage 18000 (step 1's assert)


def sp(key, value, digits=0):
    return S(key, value, digits, "span")


def nm(text):
    return N(text, "span")


# ---- the sheets, as the owner arranged them -------------------------------------------------------------------------

SHEETS, INFO = s11.BUILT[("Q1", "B")]        # #660: «اعتماد الخيار ب», the BBS on a sheet 3 of its own
assert len(SHEETS) == 3 and INFO["sheets"] == 3
SVG = {s.no: s.svg(f"P1 sheet {s.no} of 3") for s in SHEETS}
GAPS = {s.no: next(g for g in s.free if g[0] == "right") for s in SHEETS}

# ---- what the probe measures: the three sheets written as a PDF and as DXF --------------------------------------------

with tempfile.TemporaryDirectory() as scratch:
    M = probe.measure([SVG[n] for n in (1, 2, 3)], os.path.join(scratch, "rebarx-approval-probe"))
FONT = M["font"]
assert M["not_winansi"] == ["\u2212"], M["not_winansi"]     # the minus of every level below datum
assert not FONT["missing"]

# Measured on nuget.org on 2026-12-20 (the package's lib/ folder for .NET Framework, read from the .nupkg's zip
# directory; licences from each .nuspec). These are the page's inputs.
MEASURED = dict(
    pdfsharp_kib=784,          # PdfSharp-gdi.dll 6.2.4, lib/net462 (the last MIT version)
    pdfsharp_deps_kib=26 + 10 + 13 + 22 + 66,   # PdfSharp.Shared, .System, .Cryptography, System.Security.Cryptography.Pkcs, Logging.Abstractions
    pdfsharp_mit_last=624,     # 6.2.4 (2026-01-06); 6.5.0 (2026-10-14) and 6.5.1 are AGPL-3.0-only
    acadsharp_kib=1507,        # ACadSharp.dll 3.8.67, lib/net48, MIT, writes DXF and DWG AC1014-AC1032
    netdxf_kib=750,            # netDxf.dll 2023.11.10, lib/net48, MIT, DXF only, last published 2025-01-02
)
PAGE_W, PAGE_H = 841.0, 594.0
A3_F = 0.5                                   # A3 is A1 halved twice by area: each side x 0.5 (ISO 216)
THIN, THICK = 0.25, 0.5                      # ISO 128-20, line group 0.5: thin 0.25, thick 0.5
ISO_128_LEAST = 0.13                         # ISO 128-20's thinnest line
assert ISO_3098[0] == 1.8

# ---- the approval additions: the revision table and the stamp box (Q2) -----------------------------------------------

REV_ROWS, REV_H = 5, 7.0                     # five revisions, 7 mm rows (the session's own; the title block's rows are 11.4)
REV_COLS = [("REV", 14.0), ("DATE", 28.0), ("DESCRIPTION", 0.0), ("BY", 22.0), ("CHK", 22.0), ("APP", 22.0)]
STAMP_W, STAMP_H = 130.0, 80.0               # the consultant's stamp box (the session's own)
GAP = 6.0


def rev_table(k, y):
    w_desc = RIGHT_W - sum(w for _, w in REV_COLS)
    cols, x = [], X_RIGHT
    for name, w in REV_COLS:
        w = w or w_desc
        cols.append((name, x, w))
        x += w
    assert abs(x - (X_RIGHT + RIGHT_W)) < 1e-9
    o = [f'<rect x="{f(X_RIGHT)}" y="{f(y)}" width="{f(RIGHT_W)}" height="{f(REV_H * (REV_ROWS + 1))}" class="cellb"/>']
    for i in range(1, REV_ROWS + 1):
        o.append(f'<line x1="{f(X_RIGHT)}" y1="{f(y + i * REV_H)}" x2="{f(X_RIGHT + RIGHT_W)}" y2="{f(y + i * REV_H)}" class="tln" stroke-width="0.25"/>')
    for name, x0, w in cols[1:]:
        o.append(f'<line x1="{f(x0)}" y1="{f(y)}" x2="{f(x0)}" y2="{f(y + REV_H * (REV_ROWS + 1))}" class="tln" stroke-width="0.25"/>')
    for name, x0, w in cols:
        o.append(f'<text x="{f(x0 + 1.5)}" y="{f(y + REV_H - 2.2)}" font-size="{ISO_3098[1]:g}">{name}</text>')
    first = {"REV": S(f"{k}.rev0", 0), "DATE": N("2026-12-18"), "DESCRIPTION": "FIRST ISSUE FOR APPROVAL",
             "BY": "NAME", "CHK": "NAME", "APP": "NAME"}
    for name, x0, w in cols:
        o.append(f'<text x="{f(x0 + 1.5)}" y="{f(y + 2 * REV_H - 2)}" font-size="{H:g}">{first[name]}</text>')
    o.append(f'<text x="{f(X_RIGHT)}" y="{f(y - 1.5)}" font-size="{ISO_3098[1]:g}">REVISIONS</text>')
    return "".join(o)


def stamp_box(k, y):
    x = X_RIGHT + RIGHT_W - STAMP_W
    return (f'<rect x="{f(x)}" y="{f(y)}" width="{f(STAMP_W)}" height="{f(STAMP_H)}" class="cellb"/>'
            f'<text x="{f(x + 2)}" y="{f(y + 5)}" font-size="{ISO_3098[1]:g}">CONSULTANT\'S APPROVAL STAMP</text>')


def additions(no, how):
    """The revision table above the notes, and the stamp box above it, at the foot of the right column's free room.
    `how`: 'both', 'table' or 'none'. Returns the markup and the room it takes (mm)."""
    _, gx, gy, gw, gh = GAPS[no]
    k = f"ap.q2.{how}.{no}"
    if how == "none":
        return "", 0.0
    t_h = REV_H * (REV_ROWS + 1)
    t_y = NOTES_Y - GAP - t_h
    out = rev_table(k, t_y)
    used = GAP + t_h + 4.0                    # 4 mm for the REVISIONS heading
    if how == "both":
        st_y = t_y - 4.0 - GAP - STAMP_H
        out += stamp_box(k, st_y)
        used += GAP + STAMP_H
    assert NOTES_Y - used >= gy and NOTES_Y <= gy + gh + 1e-9, (no, how, used, gy, gh)
    return out, used


ROOM_LEFT = {(how, no): GAPS[no][4] - additions(no, how)[1] for how in ("both", "table", "none") for no in (1, 2, 3)}
assert min(ROOM_LEFT.values()) > 0                     # the additions fit every sheet's free room


def approval(no, how="both", cls="mono"):
    """A sheet as the approval set prints it: the status FOR APPROVAL (a #755 Settings value), the additions."""
    svg = SVG[no].replace("FOR CONSTRUCTION", "FOR APPROVAL")
    extra, _ = additions(no, how)
    cut = svg.rfind("</svg>")
    return svg[:cut].replace("<svg ", f'<svg class="{cls}" ', 1) + extra + svg[cut:]


def nested(svg, x, y, w, h):
    return re.sub(r"^<svg ", f'<svg x="{f(x)}" y="{f(y)}" width="{f(w)}" height="{f(h)}" ', svg)


VB_W, VB_H = PAGE_W + 4, PAGE_H + 32          # Sheet.svg's viewBox

# ---- Q1: paper and colour ---------------------------------------------------------------------------------------------

def q1_figure(L):
    if L == "A":
        return approval(2, "both", "mono")
    if L == "B":
        return approval(2, "both", "paperc")
    k = "ap.q1.C"
    a3w, a3h = VB_W * A3_F, VB_H * A3_F
    W = VB_W + 20 + a3w
    body = (nested(approval(2, "both", "mono").replace('aria-label="P1 sheet 2 of 3"', 'aria-label="A1"'), 0, 0, VB_W, VB_H)
            + nested(approval(2, "both", "mono").replace('aria-label="P1 sheet 2 of 3"', 'aria-label="A3"'), VB_W + 20, 0, a3w, a3h)
            + f'<text x="{f(VB_W + 20)}" y="{f(a3h + 22)}" font-size="14">{nm_svg("A3")}: TEXT {S(k + ".t", H * A3_F, 2)} mm, '
              f'THIN LINE {S(k + ".l", THIN * A3_F, 3)} mm</text>'
            + f'<text x="{f(VB_W + 20)}" y="{f(a3h + 42)}" font-size="14">ISO LEAST: {S(k + ".tl", ISO_3098[0], 1)} mm, '
              f'{S(k + ".ll", ISO_128_LEAST, 2)} mm</text>')
    return f'<svg class="mono" viewBox="0 0 {f(W)} {f(VB_H)}" role="img" aria-label="A1 and A3">{body}</svg>'


# ---- Q4: what the CAD file holds --------------------------------------------------------------------------------------

LAYER_IDS = sorted(set(re.findall(r'new Layer\("([^"]+)"', "".join(
    open(os.path.join(REPO, "modules", "rebarx", "mbi.rebarx.ui", "Drawing", n), encoding="utf-8").read()
    for n in os.listdir(os.path.join(REPO, "modules", "rebarx", "mbi.rebarx.ui", "Drawing")) if n.endswith(".cs")))))
assert LAYER_IDS == ["annotation", "bar.", "cap", "concrete", "lap", "ring", "section-cut", "spiral"], LAYER_IDS
CAD_LAYERS = ["RX-" + i.upper().replace(".", "-N").replace("-", "-").rstrip("-") for i in LAYER_IDS] + [
    "RX-DIMENSION", "RX-SHEET-FRAME", "RX-TITLE", "RX-TABLE"]


def q4_figure(L):
    k = f"ap.q4.{L}"
    if L == "A":
        small = nested(approval(2, "both", "mono"), 0, 0, VB_W * 0.5, VB_H * 0.5)
        rows = "".join(f'<text x="{f(VB_W * 0.5 + 24)}" y="{f(24 + 16 * i)}" font-size="12">{nm_svg(n)}</text>'
                       for i, n in enumerate(CAD_LAYERS))
        cap = (f'<text x="0" y="{f(VB_H * 0.5 + 22)}" font-size="13">{nm_svg("1 UNIT = 1 mm")} OF PAPER · '
               f'{S(k + ".w", PAGE_W)} × {S(k + ".h", PAGE_H)} · THE SAME LINES AS THE PDF</text>')
        W = VB_W * 0.5 + 220
        return f'<svg class="mono" viewBox="0 0 {f(W)} {f(VB_H * 0.5 + 34)}" role="img" aria-label="CAD file A">{small}{rows}{cap}</svg>'
    # B: the elevation at true size cannot fit the sheet's NTS picture: the two lengths to one scale
    true_len, paper_len = G["cage"], s2.ROOM
    span = 760.0
    sc = span / true_len
    o = [f'<line x1="20" y1="40" x2="{f(20 + true_len * sc)}" y2="40" class="bar" stroke-width="6"/>',
         f'<text x="20" y="26" font-size="13">TRUE SIZE IN MODEL SPACE: THE CAGE {S(k + ".tl", true_len)} UNITS LONG</text>',
         f'<line x1="20" y1="100" x2="{f(20 + paper_len * sc)}" y2="100" class="bar" stroke-width="6"/>',
         f'<text x="20" y="86" font-size="13">THE SHEET\'S ELEVATION (NTS): {S(k + ".pl", paper_len)} mm, '
         f'{S(k + ".r", true_len / paper_len, 1)} TIMES SHORTER</text>',
         f'<text x="20" y="140" font-size="13">SECTIONS AT {nm_svg("1:")}{S(k + ".ss", s11.SEC_SCALE)}: '
         f'D {S(k + ".d", G["D"])} UNITS IN MODEL SPACE, {S(k + ".dp", G["D"] / s11.SEC_SCALE)} mm ON THE SHEET</text>']
    return f'<svg viewBox="0 0 800 160" role="img" aria-label="CAD file B">{"".join(o)}</svg>'


def nm_svg(text):
    return f'<tspan data-name="">{html.escape(text)}</tspan>'


# ---- Q5: the Export button on the Drawing page ------------------------------------------------------------------------

def q5_figure(L):
    """The Drawing page's header (concept v15, v20: Drawing under Output, Export on its Sheet tab), drawn at 1 px = 1 DIP."""
    k = f"ap.q5.{L}"
    o = ['<rect x="0" y="0" width="760" height="150" rx="8" class="blk"/>',
         '<text x="16" y="30" font-size="16" font-weight="700">Drawing</text>',
         f'<text x="16" y="54" font-size="13" class="mut">{nm_svg("P1")} · {S(k + ".n", 3)} sheets · {nm_svg("A1")}</text>',
         '<text x="16" y="84" font-size="13">Sheet</text><line x1="16" y1="90" x2="52" y2="90" class="tln" stroke-width="2"/>',
         '<text x="70" y="84" font-size="13" class="mut">Layers</text>']
    if L == "A":
        o += ['<rect x="560" y="16" width="150" height="32" rx="4" class="num"/>',
              '<text x="575" y="37" font-size="14" class="numt">Export PDF</text>',
              '<line x1="676" y1="20" x2="676" y2="44" class="tln"/><text x="684" y="37" font-size="14" class="numt">v</text>',
              '<rect x="520" y="52" width="190" height="68" rx="4" class="tbl"/>',
              '<text x="534" y="74" font-size="13">Export PDF</text>',
              '<text x="534" y="104" font-size="13">Export CAD (DWG + DXF)</text>']
    elif L == "B":
        o += ['<rect x="440" y="16" width="120" height="32" rx="4" class="num"/>',
              '<text x="455" y="37" font-size="14" class="numt">Export PDF</text>',
              '<rect x="570" y="16" width="140" height="32" rx="4" class="tbl"/>',
              '<text x="585" y="37" font-size="14">Export CAD</text>']
    else:
        o += ['<rect x="520" y="16" width="190" height="32" rx="4" class="num"/>',
              '<text x="535" y="37" font-size="14" class="numt">Export all types</text>',
              f'<text x="440" y="74" font-size="13" class="mut">{nm_svg("P1, P2, P3")}: {S(k + ".f", 3)} PDF files</text>']
    return f'<svg viewBox="0 0 760 150" role="img" aria-label="Export {L}">{"".join(o)}</svg>'


# ---- the page -------------------------------------------------------------------------------------------------------

KIB = 1024.0
PDF_KB = M["pdf"] / 1000
SUB_KB = FONT["subset_z"] / 1000
WHOLE_KB = FONT["whole_z"] / 1000
DXF_KB = [n / 1000 for n in M["dxf"]]

REC = {"Q1": "A", "Q2": "A", "Q3": "A", "Q4": "A", "Q5": "A", "Q6": "A"}
NAMES = {"Q1": "ورق مجموعة الاعتماد ولونها", "Q2": "جدول المراجعات وخانة ختم الاستشاري",
         "Q3": "كيف يُكتب الـPDF", "Q4": "ماذا يحمل ملف الـCAD", "Q5": "زر التصدير في صفحة Drawing",
         "Q6": "الطريق إلى Revit"}
TITLE = {
    ("Q1", "A"): f"{nm('A1')} أبيض وأسود، وأوزان الخطوط من {nm('ISO 128-20')}",
    ("Q1", "B"): f"{nm('A1')} بألوان الشاشة",
    ("Q1", "C"): f"صفحة {nm('A3')}: لوحة {nm('A1')} مصغّرة إلى النصف",
    ("Q2", "A"): "جدول مراجعات وخانة ختم للاستشاري",
    ("Q2", "B"): "سطر المراجعة في جدول العنوان وحده",
    ("Q2", "C"): "جدول مراجعات بلا خانة ختم",
    ("Q3", "A"): f"كاتب {nm('PDF')} خاص بنا، والخط مضمَّن جزئيًا",
    ("Q3", "B"): f"مكتبة {nm('PDFsharp')} ({nm('6.2.4')})",
    ("Q3", "C"): "كاتب خاص بنا بخط PDF القياسي، بلا تضمين",
    ("Q4", "A"): "اللوحة كما رُسمت، بمليمترات الورق، DWG وDXF",
    ("Q4", "B"): "الأبعاد الحقيقية في Model space",
    ("Q5", "A"): "زر واحد: Export PDF وفي قائمته Export CAD",
    ("Q5", "B"): "زرّان: Export PDF وExport CAD",
    ("Q5", "C"): "زر واحد يصدّر كل الأنواع",
    ("Q6", "A"): "لاحقًا، من نموذج RebarX ثلاثي الأبعاد: IFC أولًا",
    ("Q6", "B"): "Add-in لـRevit يرسم حديدًا أصليًا",
    ("Q6", "C"): "ملف DWG مربوط داخل Revit فقط",
}


def words(q, L):
    W = {
        ("Q1", "A"): lambda k: f'كل خط أسود على ورق أبيض؛ الخط الرفيع {sp(k + ".th", THIN, 2)} مم والسميك {sp(k + ".tk", THICK, 1)} مم '
                     f'(مجموعة {nm("0.5")} في {nm("ISO 128-20")})، فيُطبع كما هو على أي طابعة أو plotter. النص {sp(k + ".h", H, 1)} و{sp(k + ".ht", HT, 0)} مم كما اخترت (<cite>#610</cite>). '
                     f'التهشير والهالة والأبعاد تأتي من المرحلة الثانية لنواة الرسم (<cite>#141</cite>، «أضف الثلاث»).',
        ("Q1", "B"): lambda k: f'اللوحة نفسها بألوان النافذة (الحلزون، الحلقات، الأبعاد). ملف {nm("PDF")} الملوّن قاسته العيّنة '
                     f'{sp(k + ".kb", M["pdf_colour"] / 1000, 1)} ك.ب. لكن أغلب من يراجع يطبع بالأسود، فتختفي الألوان الفاتحة أو تصير رمادية باهتة.',
        ("Q1", "C"): lambda k: f'الصفحة {nm("A3")} والرسم مصغّر إلى النصف: النص {sp(k + ".t", H * A3_F, 2)} مم، أصغر من أقل ارتفاع في '
                     f'{nm("ISO 3098")} ({sp(k + ".tl", ISO_3098[0], 1)} مم)، والخط الرفيع {sp(k + ".l", THIN * A3_F, 3)} مم، أرفع من أقل خط في '
                     f'{nm("ISO 128-20")} ({sp(k + ".ll", ISO_128_LEAST, 2)} مم). المراجع يستطيع أن يطبع ملف {nm("A1")} على {nm("A3")} بنفسه.',
        ("Q2", "A"): lambda k: f'جدول المراجعات ({sp(k + ".r", REV_ROWS)} صفوف، ارتفاعه {sp(k + ".th", REV_H * (REV_ROWS + 1), 0)} مم) فوق الملاحظات، '
                     f'وفوقه خانة فارغة {sp(k + ".sw", STAMP_W)} × {sp(k + ".sh", STAMP_H)} مم يضع فيها الاستشاري ختمه. '
                     f'يبقيان في المكان نفسه في اللوحات الثلاث، ويبقى في العمود الأيمن من اللوحة {nm("2")} '
                     f'{sp(k + ".left", ROOM_LEFT[("both", 2)])} مم فارغة. خانة الحالة تقرأ FOR APPROVAL (قيمة في Settings، <cite>#755</cite>).',
        ("Q2", "B"): lambda k: f'كما قرّرت الخطوة الثامنة (<cite>#755</cite>): آخر مراجعة فقط في جدول العنوان، بلا تاريخ ما قبلها، والاستشاري يختم أينما وجد مكانًا. '
                     f'العمود الأيمن يبقى فارغًا ({sp(k + ".left", ROOM_LEFT[("none", 2)])} مم في اللوحة {nm("2")}).',
        ("Q2", "C"): lambda k: f'جدول المراجعات وحده ({sp(k + ".th", REV_H * (REV_ROWS + 1), 0)} مم)؛ يبقى {sp(k + ".left", ROOM_LEFT[("table", 2)])} مم فارغة، '
                     f'والاستشاري يختم فوق الرسم.',
        ("Q3", "A"): lambda k: f'نكتب {nm("PDF")} مباشرة من المشهد نفسه الذي ترسمه الشاشة، بلا مكتبة. قاسته العيّنة: اللوحات الثلاث '
                     f'{sp(k + ".kb", PDF_KB, 1)} ك.ب، ومعها خط الشاشة Segoe UI مضمّنًا جزئيًا ({sp(k + ".g", FONT["glyphs"])} حرفًا، '
                     f'حتى {sp(k + ".sub", SUB_KB, 1)} ك.ب)؛ ترخيص الخط يسمح بالتضمين. فتظهر علامة السالب ورموز القطر صحيحة، والعربية ممكنة لاحقًا.',
        ("Q3", "B"): lambda k: f'مكتبة جاهزة: {sp(k + ".kib", MEASURED["pdfsharp_kib"])} ك.ب.ي ومعها {sp(k + ".deps", MEASURED["pdfsharp_deps_kib"])} ك.ب.ي من المكتبات التابعة. '
                     f'آخر إصدار بترخيص MIT هو {nm("6.2.4")}؛ من {nm("6.5.0")} (أكتوبر) صار الترخيص AGPL، فنبقى على نسخة مجمّدة لا تصلها إصلاحات.',
        ("Q3", "C"): lambda k: f'أصغر ملف ({sp(k + ".kb", PDF_KB, 1)} ك.ب)، لكن خط {nm("PDF")} القياسي لا يحمل علامة السالب: في العيّنة طُبع منسوب '
                     f'القطع «?{nm("2.500")}» بدل «−{nm("2.500")}»، وكل منسوب تحت الصفر كذلك، ولا عربية أبدًا.',
        ("Q4", "A"): lambda k: f'الملف هو اللوحة نفسها: وحدة واحدة = مليمتر واحد من الورق، ولكل نوع من الخطوط طبقة باسمه '
                     f'({sp(k + ".n", len(CAD_LAYERS))} طبقة)، فما في {nm("PDF")} هو ما في {nm("CAD")}. يُكتب DWG (الذي تفتحه مكاتب AutoCAD) وDXF معًا بمكتبة ACadSharp '
                     f'(ترخيص MIT، {sp(k + ".kib", MEASURED["acadsharp_kib"])} ك.ب.ي، تُحدَّث شهريًا). قاست العيّنة ملفات DXF للوحات الثلاث: '
                     f'{sp(k + ".d1", DXF_KB[0], 1)} و{sp(k + ".d2", DXF_KB[1], 1)} و{sp(k + ".d3", DXF_KB[2], 1)} ك.ب.',
        ("Q4", "B"): lambda k: f'كل منظر بأبعاده الحقيقية في Model space واللوحات Layouts. لكن الواجهة بلا مقياس كما اخترت (<cite>#610</cite>): '
                     f'القفص {sp(k + ".tl", G["cage"])} مم ورسمه {sp(k + ".pl", s2.ROOM)} مم، فلا تكون بأبعادها الحقيقية إلا إذا رُسمت من جديد. '
                     f'تصلح للمسقط والقطاعات وحدها.',
        ("Q5", "A"): lambda k: f'في تبويب Sheet بصفحة Drawing، حيث وضعتَ Export DXF في الـconcept (<cite>v15</cite>، <cite>v20</cite>): زر واحد Export PDF، '
                     f'وفي قائمته Export CAD. الضغطة تكتب لوحات النوع المفتوح ({sp(k + ".n", 3)} صفحات لـ{nm("P1")}) في ملف واحد باسم رقم اللوحة (<cite>#755</cite>) بجوار الـworkbook. '
                     f'شكل الزر من Fluent (SplitButton)، لأن Claude لا يحمله.',
        ("Q5", "B"): lambda k: 'زرّان متجاوران بالوزن نفسه. أوضح لمن يبحث عن CAD، لكنه يأخذ مكانًا أكبر في الشريط.',
        ("Q5", "C"): lambda k: f'الضغطة تكتب كل الأنواع مرة واحدة ({sp(k + ".n", 3)} ملفات لمشروع فيه {nm("P1, P2, P3")}). أسرع لمشروع جاهز، '
                     f'لكنها تعيد كتابة أنواع لم تتغير.',
        ("Q6", "A"): lambda k: f'Revit يحتاج قضبانًا ثلاثية الأبعاد لا خطوطًا. فلا يأتي من اللوحة بل من نواة RebarX: محور كل سيخ ورقمه وشكله ({nm("BS 8666")}) وطوله. '
                     f'نُبقي النواة جاهزة لذلك من الآن (بلا مدخلات جديدة لاحقًا)، وبعد إصدار لوحة الاعتماد تأتي دراسة خاصة: {nm("IFC4")} '
                     f'(IfcPile وIfcReinforcingBar، معيار مفتوح يقرؤه Revit وTekla وAllplan)، ونقيس في Revit هل يصير حديدًا أصليًا.',
        ("Q6", "B"): lambda k: 'Add-in داخل Revit يقرأ نموذج RebarX ويرسم Rebar أصليًا. أدق نتيجة، لكنه برنامج ثانٍ يُبنى ويُختبر مع كل إصدار سنوي من Revit.',
        ("Q6", "C"): lambda k: 'ملف DWG من المرحلة الثانية يُربط داخل Revit كخطوط ثنائية الأبعاد. متاح بلا عمل إضافي، لكنه ليس حديدًا: لا جداول ولا كميات.',
    }
    return f"<p>{W[(q, L)](f'ap.{q}{L}.w')}</p>"


FIG = {
    "Q1": {L: q1_figure(L) for L in "ABC"},
    "Q2": {"A": approval(2, "both"), "B": approval(2, "none"), "C": approval(2, "table")},
    "Q4": {L: q4_figure(L) for L in "AB"},
    "Q5": {L: q5_figure(L) for L in "ABC"},
}
CASES = {"Q1": "ABC", "Q2": "ABC", "Q3": "ABC", "Q4": "AB", "Q5": "ABC", "Q6": "ABC"}
LETTER_AR = {"A": "أ", "B": "ب", "C": "ج"}


def question_html(q):
    cards = []
    for L in CASES[q]:
        rec = REC[q] == L
        fig = FIG.get(q, {}).get(L)
        cls = "sheet" if q in ("Q1", "Q2") else "detail"
        figs = f'<div class="fig {cls}">{fig}</div>' if fig else ""
        tag = ' <span class="rec">(موصى به)</span>' if rec else ""
        cards.append(f'<div class="{"recd" if rec else ""}" id="{q}-{L}"><h4>{LETTER_AR[L]}. {TITLE[(q, L)]}{tag}</h4>'
                     f'{words(q, L)}{figs}</div>')
    return (f'<section class="band" id="{q}" style="padding-top:0"><div class="wrap"><h2>{N(q, "span")}: {html.escape(NAMES[q])}</h2>'
            f'<div class="opt">{"".join(cards)}</div></div></section>')


INTRO = (f'اللوحات نفسها حُسمت معك خطوة خطوة (<cite>#610</cite>، <cite>#660</cite>): {nm("A1")} أفقي، جدول العنوان بخانات '
         f'{nm("ISO 7200")}، وثلاث لوحات لـ{nm("P1")} والـBBS في الثالثة. هنا تُرسم كما ستُطبع للاعتماد، ويبقى ستة أسئلة. '
         f'العيّنة كتبت اللوحات الثلاث فعلًا {nm("PDF")} متجهيًا ({sp("ap.i.kb", PDF_KB, 1)} ك.ب) وملفات DXF، ومنها كل مقاس في الصفحة.')
PRINCIPLE = ('الطريق الأنظف، كما طلبت: نموذج واحد (نواة RebarX) يُخرج المشاهد، والمشاهد تُرتَّب في لوحات بمقاس الورق، '
             'ثم كاتب رفيع لكل صيغة: PDF وCAD الآن، وRevit لاحقًا من النموذج نفسه لا من اللوحة. لا شيء يُبنى مرتين.')


def page_html():
    tpl = open(os.path.join(STEP11, "template.html"), encoding="utf-8").read()
    head = tpl[:tpl.index("</style>")]
    head = re.sub(r"<title>.*?</title>", "<title>RebarX approval sheet</title>", head, flags=re.S)
    head = re.sub(r'<meta name="claude:search" content="[^"]*">',
                  '<meta name="claude:search" content="A drawn decision page for a reinforcement shop drawing set: '
                  'a pile cage drawn on A1 sheets as an approval submission would print them, with six questions on paper '
                  'and colour, revision and stamp boxes, PDF and CAD export, the export button and a later Revit path. '
                  'Each option is drawn as whole sheets or set out with measured file sizes.">', head)
    css = """
svg.mono,svg.paperc{color-scheme:light}
svg.mono .paper,svg.paperc .paper{fill:#fff}
svg.mono text,svg.mono tspan{fill:#000}
svg.mono [class]{stroke:#000}
svg.mono text[class],svg.mono tspan[class]{stroke:none}
svg.mono .conc,svg.mono .lap,svg.mono .blk,svg.mono .tbl,svg.mono .num{fill:none}
svg.mono .dotk,svg.mono .bard,svg.mono .dimf,svg.mono .dot{fill:#000}
svg.mono line,svg.mono path,svg.mono rect,svg.mono circle{stroke-width:.25}
svg.mono .frame,svg.mono .sblk,svg.mono .conc,svg.mono .pile,svg.mono .cut,svg.mono .bar,svg.mono .brk,svg.mono .cellb{stroke-width:.5}
svg.mono .free,svg.mono .freet,svg.paperc .free,svg.paperc .freet{display:none}
svg.paperc text{fill:#111820}
.principle{font-size:17px;border-inline-start:4px solid var(--acc);padding-inline-start:12px;max-width:90ch}
"""
    body = f"""</style>
</head>
<body>
<p id="layout-check" role="status" hidden></p>
<header class="band top"><div class="wrap">
<h1>RebarX: لوحة الاعتماد، ملف PDF وملف CAD</h1>
<p class="lead">{INTRO}</p>
<p class="principle">{PRINCIPLE}</p>
</div></header>
<main>
{"".join(question_html(q) for q in CASES)}
</main>
<script>
{open(os.path.join(s2.STEP1, "overlap.js"), encoding="utf-8").read()}
</script>
</body>
</html>
"""
    return head + css + body


page = page_html()
found = s2.check(page)
open(OUT, "w", encoding="utf-8", newline="\n").write(page)
print("written", OUT, len(page), "bytes;", len(found), "numbers checked")
print(f"probe: pdf {M['pdf']} B (colour {M['pdf_colour']}), dxf {M['dxf']} B, layers {M['layers']}, "
      f"texts {M['texts']}, lines {M['lines']}, chars {M['chars']!r}")
print(f"font: whole {FONT['whole']} B ({FONT['whole_z']} zipped), subset {FONT['glyphs']} glyphs <= {FONT['subset_z']} B zipped")
print("room left in the right column (mm):", {f"{h}/{n}": round(v, 1) for (h, n), v in ROOM_LEFT.items()})
print("cad layers:", CAD_LAYERS)
