"""W-S6 part 1, stage 3: three questions put to the owner, drawn as windows to scale.

    python -I build.py <repo root> <tokens .g.cs> <out.html>

Sizes come from platform/mbi.window.core/WindowSizes.cs, colours from Oxygen's generated
OxygenTokens.g.cs (the unpinned d242716c copy the W-S7 mock carries), both read here. Every
other number is an input in INPUTS with its source. Every number the page shows is asserted
against its value before the page is written. Standard library only.
"""
import html, pathlib, re, sys

ROOT = pathlib.Path(sys.argv[1]); TOK = pathlib.Path(sys.argv[2]); OUT = pathlib.Path(sys.argv[3])
HERE = pathlib.Path(__file__).resolve().parent

src = (ROOT / "platform/mbi.window.core/WindowSizes.cs").read_text(encoding="utf-8")
M = {k: int(v) for k, v in re.findall(r"public const int (\w+) = (\d+);", src)}

tok = TOK.read_text(encoding="utf-8")
def pack(name):
    body = tok.split(f"public static readonly Pack {name} = new Pack(")[1].split("));")[0]
    return {k: int(v, 16) for k, v in re.findall(r"(\w+): 0x([0-9A-F]{8})", body)}
CLAY_DARK, CLAY_LIGHT = pack("ClayDark"), pack("ClayLight")

INPUTS = {
    "Desktop": (1920, "the owner's display width, profile section 4 (RateX's widths)"),
    "DesktopH": (1040, "the work area under a 40-px taskbar, the session's own"),
    "WinH": (640, "a typical working height, the session's own"),
    "IconBtn": (32, "an icon button's width in A, the session's own: stage 4 measures it"),
    "CaptionBtn": (46, "a caption button's width, Claude's (#234), reference map A3 (#181 -7741051762)"),
    "Pad": (8, "A's inner padding at each end, the session's own"),
    "ArwHide": (8, "SPI_GETMINIMIZEDMETRICS iArrange on the owner's machine, 2026-12-16: 0x8 = ARW_HIDE"),
}
I = {k: v[0] for k, v in INPUTS.items()}
WIDE = M["ActivityPanelShownFrom"]

def hexc(argb):
    return "#%06X" % (argb & 0xFFFFFF)

def over(argb, bg):
    a = (argb >> 24) / 255
    ch = lambda v, s: round(((bg >> s) & 255) + a * (((v >> s) & 255) - ((bg >> s) & 255)))
    return "#%02X%02X%02X" % (ch(argb, 16), ch(argb, 8), ch(argb, 0))

def lum(h):
    c = [int(h[i:i + 2], 16) / 255 for i in (1, 3, 5)]
    c = [x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c]
    return 0.2126 * c[0] + 0.7152 * c[1] + 0.0722 * c[2]

def ratio(a, b):
    la, lb = sorted([lum(a), lum(b)], reverse=True)
    return round((la + 0.05) / (lb + 0.05), 2)

BG_D = hexc(CLAY_DARK["background"]); FG_D = hexc(CLAY_DARK["foreground"])
BG_L = hexc(CLAY_LIGHT["background"]); FG_L = hexc(CLAY_LIGHT["foreground"])
MUTED_L = hexc(CLAY_LIGHT["tertiaryForeground"])
BORDER_D = over(CLAY_DARK["border"], CLAY_DARK["background"])
BORDER_L = over(CLAY_LIGHT["border"], CLAY_LIGHT["background"])
DESK = "#3A6EA5"  # the desktop behind, a neutral picture colour, not a value the window uses

ICONS = 4  # A1.1 menu, A1.2 sidebar, A1.3 back, A1.4 forward (WindowButtons A1.1-A1.4)
RIGHT_ICONS = 2  # A2.4 Activity, A2.5 More (#526)
def title_room(w):
    return w - 2 * I["Pad"] - (ICONS + RIGHT_ICONS) * I["IconBtn"] - 3 * I["CaptionBtn"]
ROOM_MIN, ROOM_WIDE = title_room(M["MinimumWidth"]), title_room(WIDE)

SHOWN = {}
def n(key, val):
    SHOWN[key] = val
    return f'<b data-v="{key}">{val}</b>'

def t(x, y, s, size=12, w="400", fill=FG_L, anchor="start"):
    return (f'<text x="{x}" y="{y}" font-size="{size}" font-weight="{w}" fill="{fill}" '
            f'text-anchor="{anchor}" font-family="Segoe UI, sans-serif">{html.escape(s)}</text>')

def r(x, y, w, h, fill="#fff", stroke="none", rx=0, sw=1):
    return f'<rect x="{x}" y="{y}" width="{w}" height="{h}" fill="{fill}" stroke="{stroke}" stroke-width="{sw}" rx="{rx}"/>'

def svg(W, H, label, body, scale):
    return (f'<svg viewBox="0 0 {W} {H}" width="{W * scale:.0f}" height="{H * scale:.0f}" '
            f'role="img" aria-label="{html.escape(label)}">' + "".join(body) + "</svg>")

def toprow(x, y, w, title, bg, fg, muted, extra=None):
    """A: A1's four icons, the title, A2.4 and A2.5, then A3's three caption buttons."""
    h = M["TopRowHeight"] - 1
    out = [r(x, y, w, h, bg)]
    glyphs = ["≡", "◧", "‹", "›"]
    for i, g in enumerate(glyphs):
        out.append(t(x + I["Pad"] + i * I["IconBtn"] + 16, y + 28, g, 15, fill=fg, anchor="middle"))
    tx = x + I["Pad"] + ICONS * I["IconBtn"] + 6
    if extra == "product":
        out.append(t(tx, y + 28, "RebarX  ›", 13, "400", muted))
        tx += 78
    out.append(t(tx, y + 28, title + " ⌄", 13, "600", fg))
    if extra == "workbook":
        out.append(t(tx + 112, y + 28, "·  Book1.xlsx", 13, "400", muted))
    cap = x + w - 3 * I["CaptionBtn"]
    for i, g in enumerate(["☰", "⋯"]):
        out.append(t(cap - (RIGHT_ICONS - i) * I["IconBtn"] + 16, y + 28, g, 14, fill=fg, anchor="middle"))
    for i, g in enumerate(["—", "▢", "✕"]):
        out.append(t(cap + i * I["CaptionBtn"] + 23, y + 28, g, 12, fill=fg, anchor="middle"))
    out.append(r(x, y + h, w, 1, BORDER_L))
    return out

def window(x, y, w, h, title="Bar schedule"):
    out = [r(x, y, w, h, BG_L, "#8a8a8a")]
    out += toprow(x, y, w, title, BG_L, FG_L, MUTED_L)
    line = M["StatusLineHeight"]
    out.append(r(x, y + h - line, w, line, BG_L, BORDER_L))
    out.append(t(x + 12, y + h - 15, "Calculate · inputs changed", 12, fill=FG_L))
    return out

# ---- 1 · minimise --------------------------------------------------------------------
def desktop(opt):
    D, DH, S = I["Desktop"], I["DesktopH"], 40
    body = [r(0, 0, D, DH + S, DESK)]
    body.append(r(0, 0, D, DH, "#e8e8e6", "#8a8a8a"))  # Excel, maximised
    body.append(t(24, 40, "Excel · Book1.xlsx", 36, "600", "#1f1f1f"))
    body.append(t(24, 100, "Ribbon: RebarX", 32, "400", "#1f1f1f"))
    taskbar = [r(0, DH, D, S, "#202020"), r(D / 2 - 60, DH + 4, 48, 32, "#3b7a3b", rx=4),
               t(D / 2 - 36, DH + 27, "X", 16, "600", "#ffffff", "middle")]
    wx, wy, ww = 440, 200, WIDE
    if opt == "hide":
        body.append(r(wx, wy, ww, I["WinH"], "none", "#d97757", sw=3))
        body.append(t(wx + ww / 2, wy + I["WinH"] / 2, "after ⎯ : the window is off screen", 44, "600", "#7f2c28", "middle"))
        body.append(t(wx + ww / 2, wy + I["WinH"] / 2 + 60, "RebarX on the ribbon brings it back as it was", 40, "400", "#1f1f1f", "middle"))
    elif opt == "owner":
        body = [r(0, 0, D, DH + S, DESK)]
        body.append(t(D / 2, DH / 2, "after ⎯ : Excel and the window both go to the taskbar", 48, "600", "#ffffff", "middle"))
        body.append(t(D / 2, DH / 2 + 70, "Excel's taskbar button brings both back", 40, "400", "#ffffff", "middle"))
    else:
        body.append(r(wx, wy, ww, I["WinH"], "none", "#d97757", sw=3))
        body.append(t(wx + ww / 2, wy + I["WinH"] / 2, "after ⎯ : the window goes to its own taskbar button", 44, "600", "#1f1f1f", "middle"))
        taskbar += [r(D / 2 + 4, DH + 4, 48, 32, "#d97757", rx=4), t(D / 2 + 28, DH + 27, "R", 16, "600", "#141413", "middle")]
    return svg(D, DH + S, f"minimise-{opt}", body + taskbar, 0.3)

# ---- 2 · names in A ------------------------------------------------------------------
def names(opt):
    rows = []
    gap = 24
    y = 0
    for w in (M["MinimumWidth"], WIDE):
        rows += toprow(0, y, w, "Bar schedule", BG_L, FG_L, MUTED_L, extra={"none": None, "workbook": "workbook", "product": "product"}[opt])
        rows.append(r(0, y, w, M["TopRowHeight"], "none", "#8a8a8a"))
        y += M["TopRowHeight"] + gap
    return svg(WIDE, y - gap, f"names-{opt}", rows, 0.6)

# ---- 3 · dark title bar --------------------------------------------------------------
def edge(opt):
    W, H = M["MinimumWidth"], 300
    pad = 30
    stroke = {"dark": "#2B2B2B", "token": BORDER_D, "none": "#C8C8C8"}[opt]
    body = [r(0, 0, W + 2 * pad, H + 2 * pad, DESK)]
    body.append(r(pad, pad, W, H, BG_D, stroke, rx=8, sw=2))
    body += toprow(pad + 2, pad + 2, W - 4, "Bar schedule", BG_D, FG_D, hexc(CLAY_DARK["tertiaryForeground"]))
    body.append(t(pad + 20, pad + 120, "Clay dark", 13, "400", FG_D))
    return svg(W + 2 * pad, H + 2 * pad, f"edge-{opt}", body, 0.6)

Q = [
    ("minimise", "1 · زر التصغير ⎯ لنافذة بلا زر في شريط المهام",
     "النافذة مملوكة لنافذة الـ workbook وليس لها زر في شريط المهام (ShellWindow.cs:73). "
     f"على جهازك يخفي Windows أي نافذة مصغّرة خارج الشاشة (iArrange = {n('arw', I['ArwHide'])}، ARW_HIDE، مقيس اليوم). "
     "وAlt+Tab لا يعرض النوافذ المملوكة. فالسؤال: أين تذهب النافذة، وكيف ترجع؟",
     [("hide", "تختفي، وزر المنتج في الشريط يرجعها كما كانت — مُوصى به",
       "سلوك Windows نفسه بلا كود جديد: زر RebarX في الـ ribbon يرجّع النافذة المصغّرة كما كانت، مكبّرة أو لا "
       "(ShellHost.cs:125-127، موجود على main). وتصغير Excel نفسه يخفيها معه ويرجعها معه (سلوك النوافذ المملوكة في Windows). "
       f"خطافات جديدة في ShellWindow: {n('hooks_hide', 0)}. المصدر: قياس اليوم + ShellHost؛ التوصية من الجلسة."),
      ("owner", "تصغّر Excel معها، وزر Excel في شريط المهام يرجعهما",
       "ضغطة ⎯ تصغّر نافذة الـ workbook المالكة، فتختفي النافذتان، ويرجعهما زر Excel. "
       f"تحتاج خطافًا جديدًا في ShellWindow لـ WM_SYSCOMMAND حتى يعمل Alt+Space ← Minimize بنفس الطريقة: {n('hooks_owner', 1)} "
       "يُطلب من مسار الـ shell (#303). عيبها: المستخدم أراد إبعاد النافذة فقط فاختفى Excel كله."),
      ("taskbar", "زر خاص بها في شريط المهام، مثل نافذة Claude",
       "النافذة تأخذ WS_EX_APPWINDOW فيظهر لها زر في شريط المهام وفي Alt+Tab، وتصغّر إليه. "
       f"تعكس قرارًا قائمًا: «بلا زر في شريط المهام» (STATIONX-DESIGN.md 3.2.2): {n('decisions', 1)} قرار يُعاد فتحه مع مسار الـ shell. "
       "ومع عدة workbooks يظهر زر لكل نافذة.")]),
    ("names", "2 · اسم المنتج واسم الـ workbook في الصف العلوي (A)",
     "اليوم يذهب الاسمان إلى نص الـ Form فقط، فيقرؤهما قارئ الشاشة. الصف العلوي يرسم عنوان الصفحة وسهمه (A2.1). "
     f"مساحة العنوان في A بعد الأزرار: {n('room_min', ROOM_MIN)} عند عرض {n('w_min', M['MinimumWidth'])}، "
     f"و{n('room_wide', ROOM_WIDE)} عند {n('w_wide', WIDE)}.",
     [("none", "لا يُرسمان؛ يبقيان في نص الـ Form فقط — مُوصى به",
       "مثل صف Claude العلوي الذي نسخناه (#234، قاعدة 0029): أزرار ثم عنوان الصفحة، بلا اسم للتطبيق. "
       "النافذة تقف فوق الـ workbook الذي يملكها، فمكانها يقول لأي ملف هي. المساحة كلها للعنوان."),
      ("workbook", "اسم الـ workbook باهتًا بعد العنوان",
       "«Bar schedule ⌄ · Book1.xlsx». يفيد إذا فتحت نافذتين لملفين. "
       "يأخذ من مساحة العنوان، فيُقصّ أولًا عند 600، وإعادة التسمية أثناء الفتح تنتظر #595."),
      ("product", "اسم المنتج قبل العنوان",
       "«RebarX › Bar schedule ⌄». يكرر ما يقوله الشريط الجانبي (مجموعة RebarX في B1b) حين يظهر، "
       "ويأخذ من مساحة العنوان عند 600 حيث الشريط الجانبي مخفي.")]),
    ("edge", "3 · الإطار الداكن: هل نضع خصائص DWM تحت الشريط المرسوم؟",
     "الشريط العلوي نرسمه نحن (القرار 0028)، لكن Windows يرسم حافة النافذة (1 بكسل) وظلها. "
     f"في Clay الداكن خلفية النافذة {BG_D}. H1 لم يضع أي خاصية DWM بالاتفاق؛ القرار لـ W-S6.",
     [("dark", "DWMWA_USE_IMMERSIVE_DARK_MODE يتبع الثيم — مُوصى به",
       "حين يكون الثيم داكنًا نطلب من Windows حافة داكنة؛ وحين يكون فاتحًا لا نطلب شيئًا. "
       "يحترم إعداد المستخدم «إظهار لون التمييز على الحواف». هذا ما يوصي به Microsoft للتطبيقات التي ترسم شريطها "
       "(Apply Windows themes, learn.microsoft.com). يعمل على Windows 11 وأحدث إصدارات Windows 10."),
      ("token", "لون الحافة من Oxygen (DWMWA_BORDER_COLOR)",
       f"الحافة بلون حدود Clay الداكن مركّبًا على الخلفية: {n('border_d', BORDER_D)}. تطابق تام مع حدود الأجزاء، "
       "لكنه يلغي لون التمييز الذي قد يختاره المستخدم، ويعمل على Windows 11 فقط (build 22000)."),
      ("none", "لا شيء",
       "يرسم Windows حافته الفاتحة الافتراضية حول نافذة داكنة. صفر كود، لكن خط فاتح يحيط بالنافذة في الثيم الداكن.")]),
]

def build():
    draw = {"minimise": desktop, "names": names, "edge": edge}
    secs = []
    for key, head, intro, opts in Q:
        cells = []
        for oid, name, text in opts:
            cells.append(f'<div class="opt" id="{key}-{oid}"><h3>{html.escape(name)}</h3>{draw[key](oid)}<p>{text}</p></div>')
        secs.append(f'<section><h2>{html.escape(head)}</h2><p>{intro}</p><div class="row">{"".join(cells)}</div></section>')
    inputs = "".join(f"<li><code>{k}</code> = {v}: {html.escape(s)}</li>" for k, (v, s) in INPUTS.items())
    model = ", ".join(f"{k} {v}" for k, v in M.items())
    page = f"""<!DOCTYPE html>
<html lang="ar" dir="rtl"><head><meta charset="utf-8"><title>W-S6 الجزء 1: ثلاثة أسئلة</title>
<meta name="claude:search" content="A decision page for the drawn frame of a desktop side window. Three questions, each with three options drawn side by side: where minimise sends a window with no taskbar button, whether the top row shows the product and file names, and how the window edge looks in a dark theme. The recommended option is first with an orange frame.">
<meta name="viewport" content="width=device-width">
<style>
body{{font-family:"Segoe UI",Tahoma,sans-serif;margin:24px;background:#fafaf9;color:#1c1917}}
@media (prefers-color-scheme:dark){{body{{background:#1c1917;color:#e7e5e4}} .opt{{background:#292524!important}}}}
.row{{display:flex;flex-direction:column;gap:16px}} .opt{{background:#fff;border:1px solid #d6d3d1;border-radius:8px;padding:12px;flex:1;min-width:360px}}
.opt:first-child{{border:2px solid #d97757}} svg{{direction:ltr;display:block;width:100%;max-width:1000px;height:auto}}
p{{line-height:1.7}} .overlap{{fill:red!important}} #layout-check{{color:red;white-space:pre}}
</style></head><body>
<h1>النافذة (W-S6، الجزء 1): ثلاثة أسئلة قبل بناء الإطار المرسوم</h1>
<p>كل نافذة مرسومة بمقاساتها من <code>WindowSizes.cs</code> وألوان Clay من Oxygen (نسخة d242716c، غير مثبّتة بعد)، مصغّرة للعرض. المُوصى به أولًا وإطاره برتقالي.</p>
{"".join(secs)}
<details><summary>المصادر والقيم</summary><p>من النموذج: {html.escape(model)}</p><ul>{inputs}</ul>
<p>Clay: الخلفية الداكنة {BG_D}، الفاتحة {BG_L}، الحدود الفاتحة مركّبة {BORDER_L}. Alt+Tab والنوافذ المملوكة: Raymond Chen, «Which windows appear in the Alt+Tab list?» (The Old New Thing, 2007-10-08).</p></details>
<div id="layout-check" hidden></div>
<script>{(HERE / "overlap.js").read_text(encoding="utf-8")}</script>
</body></html>"""
    for k, v in SHOWN.items():
        m = re.search(rf'data-v="{k}">([^<]+)<', page)
        assert m and m.group(1) == str(v), (k, m and m.group(1), v)
    assert ROOM_MIN == M["MinimumWidth"] - 16 - 6 * 32 - 138 and ROOM_MIN > 0
    OUT.write_text(page, encoding="utf-8", newline="\n")
    print("written", OUT)
    print("Q1:", "hide hooks", SHOWN["hooks_hide"], "| owner hooks", SHOWN["hooks_owner"], "| taskbar decisions", SHOWN["decisions"])
    print("Q2: title room", ROOM_MIN, "at", M["MinimumWidth"], "and", ROOM_WIDE, "at", WIDE)
    print("Q3: Clay dark bg", BG_D, "border over bg", BORDER_D)

build()
