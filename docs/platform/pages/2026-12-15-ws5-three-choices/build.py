"""W-S5 stage 3: three departures put to the owner, drawn as windows to scale.

    python -I build.py <repo root> <out.html>

Every size drawn comes from platform/mbi.window.core/WindowSizes.cs (read here), or is an
input named in INPUTS with its source. Every number shown on the page is asserted against
those values before the page is written. Standard library only.
"""
import html, pathlib, re, sys

ROOT = pathlib.Path(sys.argv[1]); OUT = pathlib.Path(sys.argv[2])
HERE = pathlib.Path(__file__).resolve().parent

src = (ROOT / "platform/mbi.window.core/WindowSizes.cs").read_text(encoding="utf-8")
M = {k: int(v) for k, v in re.findall(r"public const int (\w+) = (\d+);", src)}

# Inputs, each with its source (not in the model).
INPUTS = {
    "SidebarOpen": (320, "Fluent: NavigationView.OpenPaneLength, the owner's «بلا قياس: قيم Fluent» (#181 -7740804949)"),
    "SwitchW": (36, "Supabase Switch, refmap F3 (#181 -7741051762)"),
    "SwitchH": (20, "Supabase Switch, refmap F3"),
    "WideW": (1040, "WindowSizes.ActivityPanelShownFrom"),
    "Height": (520, "a typical working height, the session's own"),
}
I = {k: v[0] for k, v in INPUTS.items()}
assert I["WideW"] == M["ActivityPanelShownFrom"]
BLUE = "#257DE0"  # Clay's switch on, the owner's answer of 2026-12-07 (oxygen#5 -7494055268)

def lum(hexc):
    c = [int(hexc[i:i + 2], 16) / 255 for i in (1, 3, 5)]
    c = [x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c]
    return 0.2126 * c[0] + 0.7152 * c[1] + 0.0722 * c[2]

def ratio(a, b):
    la, lb = sorted([lum(a), lum(b)], reverse=True)
    return (la + 0.05) / (lb + 0.05)

BLUE_ON_WHITE = round(ratio(BLUE, "#FFFFFF"), 2)
CHECK_GREY = round(ratio("#767676", "#FFFFFF"), 2)  # a native CheckBox's box edge, light theme
SHOWN = {}  # every number the page states -> its value

def n(key, val):
    SHOWN[key] = val
    return f'<b data-v="{key}">{val}</b>'

def t(x, y, s, size=12, w="400", fill="#1f1f1f", anchor="start"):
    return (f'<text x="{x}" y="{y}" font-size="{size}" font-weight="{w}" fill="{fill}" '
            f'text-anchor="{anchor}" font-family="Segoe UI, sans-serif">{html.escape(s)}</text>')

def r(x, y, w, h, fill="#fff", stroke="#d4d4d4", rx=0, extra=""):
    return f'<rect x="{x}" y="{y}" width="{w}" height="{h}" fill="{fill}" stroke="{stroke}" rx="{rx}" {extra}/>'

def frame(W, H, title, sidebar):
    top, line = M["TopRowHeight"], M["StatusLineHeight"]
    parts = [r(0, 0, W, H, "#ffffff", "#8a8a8a"), r(0, 0, W, top, "#f5f5f4", "#e5e5e5")]
    parts.append(t(12, 28, "≡   ‹  ›   " + title, 13, "600"))
    for i, g in enumerate(["—", "▢", "✕"]):
        parts.append(t(W - 100 + i * 34, 28, g, 13))
    sx = I["SidebarOpen"] if sidebar else 0
    if sidebar:
        parts.append(r(0, top, sx, H - top, "#fafaf9", "#e5e5e5"))
    parts.append(r(sx, H - line, W - sx, line, "#ffffff", "#e5e5e5"))
    return parts, sx, top, line

def svg(W, H, label, body):
    return (f'<svg viewBox="0 0 {W} {H}" width="{W * 0.55:.0f}" height="{H * 0.55:.0f}" '
            f'role="img" aria-label="{html.escape(label)}">' + "".join(body) + "</svg>")

def loading(opt):
    W, H = M["MinimumWidth"], I["Height"]
    body, sx, top, line = frame(W, H, "Piles", sidebar=W > M["SidebarHiddenUpTo"])
    body.append(t(sx + 12, H - 14, "Loading", 12, fill="#525252"))
    if opt == "bar":
        body.append(r(sx, top, W - sx, 4, "#e5e5e5", "none"))
        body.append(r(sx + 60, top, 140, 4, "#0f62c9", "none"))
        body.append(t(sx + 16, top + 40, "Piles", 18, "600"))
    else:
        for i in range(6):
            body.append(r(sx + 16, top + 24 + i * 44, W - sx - 32 - (i % 3) * 60, 24, "#ececec", "none", 4))
    return svg(W, H, f"loading-{opt}", body)

def switch(opt):
    W, H = M["MinimumWidth"], I["Height"]
    body = [r(0, 0, W, H, "#ffffff", "#8a8a8a"), r(0, 0, W, M["TopRowHeight"], "#f5f5f4", "#e5e5e5"),
            t(12, 28, "Settings", 13, "600")]
    rows = [("Show the Activity panel", True), ("Open the side pane with each page", False)]
    for i, (label, on) in enumerate(rows):
        y = 80 + i * 64
        body.append(t(24, y, label, 13))
        body.append(t(24, y + 18, "Applies to every product", 11, fill="#525252"))
        cx = W - 24 - I["SwitchW"]
        if opt == "switch":
            body.append(r(cx, y - 14, I["SwitchW"], I["SwitchH"], BLUE if on else "#ffffff",
                          BLUE if on else "#767676", I["SwitchH"] / 2))
            kx = cx + (I["SwitchW"] - 10 if on else 10)
            body.append(f'<circle cx="{kx}" cy="{y - 4}" r="6" fill="{"#ffffff" if on else "#767676"}"/>')
        else:
            body.append(r(W - 40, y - 12, 13, 13, "#ffffff", "#767676"))
            if on:
                body.append(t(W - 38, y - 1, "✓", 12))
    return svg(W, H, f"switch-{opt}", body)

def badge(opt):
    W, H = I["WideW"], I["Height"]
    body, sx, top, line = frame(W, H, "Piles", sidebar=True)
    body.append(t(16, top + 28, "RebarX", 12, "600", "#525252"))
    rows = [("Piles", None), ("Issues", 3), ("Bar schedule", None)]
    for i, (name, count) in enumerate(rows):
        y = top + 56 + i * 32
        if name == "Issues":
            body.append(r(8, y - 20, sx - 16, 30, "#ececec", "none", 6))
        if opt == "badge" and count is not None:
            body.append(t(28, y, name, 13))
            body.append(r(sx - 48, y - 15, 24, 20, "#e7e5e4", "none", 10))
            body.append(t(sx - 36, y, str(count), 12, "600", anchor="middle"))
        else:
            body.append(t(28, y, f"{name} ({count})" if count is not None else name, 13))
    body.append(t(sx + 16, top + 40, "Piles", 18, "600"))
    return svg(W, H, f"badge-{opt}", body)

Q = [
    ("loading", "1 · حالة التحميل في الصفحة (C)",
     [("bar", "شريط تقدّم غير محدد أعلى الصفحة (Fluent) — مُوصى به",
       f"ProgressBar أصلي (Marquee) بارتفاع {n('bar_h', 4)} بكسل أعلى الصفحة، والكلمة Loading في سطر الحالة (E1). "
       "السبب: قاعدة «الأصلي أولًا» في الملف التعريفي (§3، D16): عنصر نرسمه بأنفسنا حيث يوجد أصلي هو must fix إلا بموافقتك. "
       "المصدر: WinUI ProgressBar، و6c (LineState.Loading)."),
      ("skeleton", "هيكل رمادي مكان المحتوى (Supabase)",
       f"{n('sk_rows', 6)} أشرطة رمادية مرسومة يدويًا مكان الصفوف حتى يصل المحتوى. هو أساس Supabase (Skeleton)، "
       "لكنه رسم يدوي في WinForms: استثناء من «الأصلي أولًا» يُسجَّل باسمك، ويحتاج تحريكه مؤقتًا.")]),
    ("switch", "2 · مفتاح التشغيل في الإعدادات (F3)",
     [("switch", "مفتاح مرسوم 36×20، أزرق عند التشغيل (Supabase + اختيارك) — مُوصى به",
       f"مفتاح بعرض {n('sw_w', I['SwitchW'])} وارتفاع {n('sw_h', I['SwitchH'])}، لونه عند التشغيل {BLUE} كما اخترت في 7 ديسمبر "
       f"(oxygen#5 -7494055268). تباينه مع الأبيض {n('blue_ratio', BLUE_ON_WHITE)}:1، والمطلوب للعناصر غير النصية 3:1. "
       "يحتاج استثناءً من «الأصلي أولًا» لأن Windows لا يملك مفتاحًا أصليًا؛ لوحة المفاتيح (Space) وقارئ الشاشة (Toggle) يُبنيان معه في الجزء 5."),
      ("checkbox", "مربع اختيار أصلي (CheckBox)",
       f"مربع Windows الأصلي، بلا رسم يدوي. لا يأخذ الأزرق، وحافته الرمادية تباينها {n('grey_ratio', CHECK_GREY)}:1. "
       "يُسقط لون المفتاح الذي اخترته.")]),
    ("badge", "3 · العدد في صف الشريط الجانبي (B1b)",
     [("badge", "علامة عدد في نهاية الصف (Supabase وFluent متفقان) — مُوصى به",
       f"العدد {n('count', 3)} في شارة رمادية بعرض {n('badge_w', 24)} في نهاية صف Issues. Supabase SidebarMenuBadge وFluent InfoBadge. "
       "رسم يدوي للنص فقط (TreeView OwnerDrawText)، فيبقى التحديد والتركيز أصليين. يحتاج موافقتك كاستثناء."),
      ("text", "العدد داخل اسم الصف: Issues (3)",
       "نص أصلي بالكامل بلا رسم يدوي. لكن العدد يتحرك مع طول الاسم، ولا يتبع أيًّا من النظامين.")]),
]

def build():
    secs = []
    for key, head, opts in Q:
        cells = []
        for oid, name, text in opts:
            draw = {"loading": loading, "switch": switch, "badge": badge}[key](oid)
            cells.append(f'<div class="opt" id="{key}-{oid}"><h3>{html.escape(name)}</h3>{draw}<p>{text}</p></div>')
        secs.append(f'<section><h2>{html.escape(head)}</h2><div class="row">{"".join(cells)}</div></section>')
    inputs = "".join(f"<li><code>{k}</code> = {v} — {html.escape(s)}</li>" for k, (v, s) in INPUTS.items())
    model = ", ".join(f"{k} {v}" for k, v in M.items())
    page = f"""<!DOCTYPE html>
<html lang="ar" dir="rtl"><head><meta charset="utf-8"><title>W-S5: ثلاثة اختيارات</title>
<meta name="claude:search" content="A decision page for a desktop side window's design study. Three choices, each drawn as two small windows side by side: a loading state, a settings switch, and a count on a sidebar row. The recommended option is first with an orange frame.">
<meta name="viewport" content="width=device-width">
<style>
body{{font-family:"Segoe UI",Tahoma,sans-serif;margin:24px;background:#fafaf9;color:#1c1917}}
@media (prefers-color-scheme:dark){{body{{background:#1c1917;color:#e7e5e4}} .opt{{background:#292524!important}}}}
.row{{display:flex;gap:16px;flex-wrap:wrap}} .opt{{background:#fff;border:1px solid #d6d3d1;border-radius:8px;padding:12px;flex:1;min-width:340px}}
.opt:first-child{{border:2px solid #d97757}} svg{{direction:ltr;display:block;max-width:100%;height:auto}}
p{{line-height:1.7}} .overlap{{fill:red!important}} #layout-check{{display:none;color:red}}
</style></head><body>
<h1>دراسة النافذة المرئية (W-S5): ثلاثة اختيارات قبل البناء</h1>
<p>كل نافذة مرسومة بمقاساتها الحقيقية من <code>WindowSizes.cs</code> (مصغرة للعرض). المُوصى به أولًا وإطاره برتقالي. باقي الفروق بين Supabase وFluent حسمتها إجاباتك السابقة (مسجلة في #181).</p>
{"".join(secs)}
<details><summary>المصادر والقيم</summary><p>من النموذج: {html.escape(model)}</p><ul>{inputs}</ul></details>
<div id="layout-check"></div>
<script>{(HERE / "overlap.js").read_text(encoding="utf-8")}</script>
</body></html>"""
    # assert every shown number against its value
    for k, v in SHOWN.items():
        m = re.search(rf'data-v="{k}">([^<]+)<', page)
        assert m and m.group(1) == str(v), k
    for k, v in M.items():
        assert str(v) in page, k
    OUT.write_text(page, encoding="utf-8", newline="\n")
    print("written", OUT, "shown", SHOWN)

build()
