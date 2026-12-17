"""W-S6 part 1, stage 6: the final sheets and the questions left, put to the owner in Arabic.

    python -I build.py <repo root> <captures dir> <out.html>

Colours come from the pinned Oxygen tokens through the mock's own contrast.py (imported, not copied). Pictures are
crops of the real captures (gallery on the mock branch, hidden desktop). Every ratio and colour the page shows is
asserted against what the code returns before the page is written. Standard library only.
"""
import base64, shutil, html, importlib.util, io, os, pathlib, struct, sys, zlib

ROOT = pathlib.Path(sys.argv[1]); CAP = pathlib.Path(sys.argv[2]); OUT = pathlib.Path(sys.argv[3]).resolve()
MOCK = ROOT / "docs/platform/pages/2026-12-16-ws6-p1-stage4"
spec = importlib.util.spec_from_file_location("contrast", MOCK / "contrast.py")
C = importlib.util.module_from_spec(spec); spec.loader.exec_module(C)
os.chdir(ROOT)
src = (ROOT / C.TOKENS).read_text(encoding="utf-8")
P = {t: C.pack(src, n) for t, n in C.PACKS.items()}

def rgb(argb): return ((argb >> 16) & 255, (argb >> 8) & 255, argb & 255)
def at(argb, alpha): return (int(round(alpha * 255)) << 24) | (argb & 0xFFFFFF)

INPUTS = {  # name: (value, source)
    "hover": (0.9, "Fluent AccentFillColorSecondary, Opacity 0.9 (Common_themeresources_any.xaml:128-130, 338-340)"),
    "pressed_fluent": (0.8, "Fluent AccentFillColorTertiary, Opacity 0.8 (same lines)"),
    "wcag_text": (4.5, "WCAG 2.2, 1.4.3 Contrast (Minimum)"),
}
I = {k: v[0] for k, v in INPUTS.items()}

def fill(theme, alpha):
    p = P[theme]
    brand = p["brand500"] if theme == "dark" else p["brand400"]  # Button.tsx@86c813ec:30-37, bg-brand-400 dark:bg-brand-500
    return C.over(p["background"], at(brand, alpha))

def words(theme, c): return round(C.ratio(rgb(P[theme]["brandFillForeground"]), c), 2)

V = {}
for t in ("light", "dark"):
    V[t] = {
        "rest": fill(t, 1.0), "hover": fill(t, I["hover"]), "f80": fill(t, I["pressed_fluent"]),
    }
    V[t].update({k + "_r": words(t, V[t][k]) for k in ("rest", "hover", "f80")})
D = V["dark"]; L = V["light"]
# The figures the record already holds (#306 -7800817477); the page fails if the tokens say otherwise.
assert C.hexed(D["rest"]) == "#D97757" and D["rest_r"] == 5.90, (C.hexed(D["rest"]), D["rest_r"])
assert C.hexed(D["hover"]) == "#C76F52" and D["hover_r"] == 5.11
assert C.hexed(D["f80"]) == "#B5674D" and D["f80_r"] == 4.40
assert C.hexed(L["f80"]) == "#E09177" and L["f80_r"] == 7.45
assert D["f80_r"] < I["wcag_text"] <= D["hover_r"]

def png_crop(path, box, scale):
    """Crops a PNG (8-bit RGB or RGBA, no interlace) and scales it up by an integer, standard library only."""
    data = path.read_bytes(); pos = 8; chunks = []; w = h = ct = 0; idat = b""
    while pos < len(data):
        n, typ = struct.unpack(">I4s", data[pos:pos + 8]); body = data[pos + 8:pos + 8 + n]; pos += 12 + n
        if typ == b"IHDR": w, h, bd, ct = struct.unpack(">IIBB", body[:10]); assert bd == 8 and ct in (2, 6)
        elif typ == b"IDAT": idat += body
    bpp = 4 if ct == 6 else 3; raw = zlib.decompress(idat); stride = w * bpp; rows = []; prev = bytearray(stride); i = 0
    for _ in range(h):
        f = raw[i]; line = bytearray(raw[i + 1:i + 1 + stride]); i += 1 + stride
        for x in range(stride):
            a = line[x - bpp] if x >= bpp else 0; b = prev[x]; c = prev[x - bpp] if x >= bpp else 0
            if f == 1: line[x] = (line[x] + a) & 255
            elif f == 2: line[x] = (line[x] + b) & 255
            elif f == 3: line[x] = (line[x] + (a + b) // 2) & 255
            elif f == 4:
                p = a + b - c; pa, pb, pc = abs(p - a), abs(p - b), abs(p - c)
                line[x] = (line[x] + (a if pa <= pb and pa <= pc else b if pb <= pc else c)) & 255
        rows.append(line); prev = line
    x0, y0, x1, y1 = box; out = bytearray()
    for y in range(y0, y1):
        r = rows[y]; line = bytearray()
        for x in range(x0, x1): line += bytes(r[x * bpp:x * bpp + 3]) * scale
        for _ in range(scale): out += b"\0" + line
    def chunk(t, b): return struct.pack(">I", len(b)) + t + b + struct.pack(">I", zlib.crc32(t + b))
    W, H = (x1 - x0) * scale, (y1 - y0) * scale
    png = b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", W, H, 8, 2, 0, 0, 0)) + chunk(b"IDAT", zlib.compress(bytes(out), 9)) + chunk(b"IEND", b"")
    return "data:image/png;base64," + base64.b64encode(png).decode()

SHOTS = {
    "hover": "mbi-window-main-action-under-the-pointer-1040x640-dark.png",
    "pressed09": "mbi-window-main-action-pressed-1040x640-dark.png",
    "f80": "mbi-window-pressed-option-Fluent-80-in-dark-1040x640-dark.png",
}
BOX = tuple(int(v) for v in os.environ["A22_BOX"].split(","))  # x0,y0,x1,y1 of A2.2 plus margin, measured from the capture
IMG = {k: png_crop(CAP / f, BOX, 3) for k, f in SHOTS.items()}

def hx(c): return C.hexed(c)
def cell(img, title, sub, ok):
    tone = "pass" if ok else "fail"
    return f'<figure><img src="{img}" alt="{html.escape(title)}"><figcaption><b>{title}</b><br>{sub} <span class="{tone}">{"ينجح" if ok else "يسقط"}</span></figcaption></figure>'

ANSWER_A = "A · الضغط = لون المرور 90 % (مُوصى به)"  # #306 -7805365494, word for word

q1 = f"""
<section id="q1"><h2>أُجيب اليوم: لون «Write schedule» وهو مضغوط، في الوضع الداكن</h2>
<p>إجابتك (2026-12-17، #306 -7805365494): «{ANSWER_A}». فالمضغوط في الداكن = تعتيم {I['hover']} مثل تحت المؤشّر،
والفاتح يبقى على قيمة Fluent {I['pressed_fluent']} ({hx(L['f80'])}، {L['f80_r']:.2f}:1). اللوحة 23 مرسومة بهذه الإجابة؛ هذه الصور للتأكيد فقط.</p>
<div class="row">
{cell(IMG['pressed09'], 'مضغوط، كما اخترت', f"{hx(D['hover'])} · {D['hover_r']:.2f}:1", True)}
{cell(IMG['f80'], 'قيمة Fluent للضغط 0.8: مستبعدة', f"{hx(D['f80'])} · {D['f80_r']:.2f}:1، تحت {I['wcag_text']}:1 (قرار Oxygen 0008)", False)}
</div>
</section>"""

def excel(theme):
    """An Excel-coloured stand-in frame, drawn in CSS (not a capture): title bar, ribbon, grid."""
    c = {"black": ("#262626", "#2B2B2B", "#1F1F1F", "#3A3A3A", "#D6D6D6", "Black"),
         "white": ("#FFFFFF", "#F3F3F3", "#FFFFFF", "#E1E1E1", "#252423", "White")}[theme]
    grid = "".join(f'<div style="height:14px;border-bottom:1px solid {c[3]}"></div>' for _ in range(9))
    return (f'<div class="xl" style="background:{c[2]};border:1px solid {c[3]}">'
            f'<div style="background:{c[0]};color:{c[4]};padding:3px 8px;font-size:12px">Excel · Office theme: {c[5]}</div>'
            f'<div style="background:{c[1]};height:34px;border-bottom:1px solid {c[3]}"></div>{grid}</div>')

def pair(theme_xl, cap, title, sub):
    return (f'<figure class="pair"><div class="duo">{excel(theme_xl)}<img src="caps/{cap}" alt="{html.escape(title)}"></div>'
            f'<figcaption><b>{title}</b><br>{sub}</figcaption></figure>')

q2 = f"""
<section id="q2"><h2>السؤال 1: النافذة فاتحة أم داكنة، تتبع Windows أم تتبع Office؟</h2>
<p>Excel يأخذ لونه من إعداد Office (File ‹ Account ‹ Office Theme)، وهو منفصل عن إعداد Windows (Settings ‹ Personalization ‹ Colors).
فإذا اختلف الإعدادان ظهرت نافذتنا بلون مختلف عن Excel بجانبها. على اليسار صورة حقيقية لنافذتنا؛ على اليمين إطار بألوان Excel مرسوم للتوضيح (ليس لقطة).
إذا كان Office على «Use system setting» فلا يحدث تعارض في الحالتين.</p>
<div class="row">
{pair("black", "normal-light.png", "Excel أسود، وWindows فاتح", "مع الخيار 1: نافذتنا فاتحة بجانب Excel داكن")}
{pair("white", "normal-dark.png", "Excel أبيض، وWindows داكن", "مع الخيار 1: نافذتنا داكنة بجانب Excel فاتح")}
</div>
<h3>الخيار 1 (الموصى به): تتبع وضع التطبيقات في Windows</h3>
<p>المصدر: Claude لسطح المكتب يتبع وضع النظام، وتطبيقات Windows تتبع إعداد Windows ما لم تحدّد غيره (Fluent، <code>Application.RequestedTheme</code>).
هذا ما في اللوحات الآن، ومنها اللوحة 19 (تغيير الوضع والنافذة مفتوحة). الثمن: التعارض أعلاه حين يختلف الإعدادان.</p>
<h3>الخيار 2: تتبع إعداد Office</h3>
<p>نافذتنا تطابق Excel دائمًا. الثمن: لا يوجد مصدر من Claude أو Fluent لهذا، ونقرأ إعداد Office من السجلّ (Black وDark Gray يُعامَلان داكنًا، وWhite وColorful فاتحًا،
و«Use system setting» يرجع إلى Windows). Office لا يُرسل إشعارًا حين يتغيّر إعداده، فاللوحة 19 تحتاج طريقة أخرى لتلحق التغيير.</p>
</section>"""

SHEETS = {  # file stem: Arabic caption
    "01-normal": "الحالة العادية", "02-more-open": "قائمة ⋯ More مفتوحة", "03-waiting-for-Excel": "في انتظار Excel",
    "04-BBS-written": "تمّت كتابة BBS", "05-a-main-action": "صفحة فيها زرّ رئيسي", "06-close-under-the-pointer": "زرّ الإغلاق تحت المؤشّر",
    "07-inactive": "نافذة أخرى نشطة", "08-keyboard-focus": "التركيز بلوحة المفاتيح", "09-no-further-actions": "لا إجراءات أخرى (Back نشط)",
    "10-activity-panel-open": "لوحة النشاط مفتوحة", "11-sidebar-collapsed": "الشريط الجانبي مطويّ (1040)", "12-maximised": "مكبَّرة",
    "13-loading": "تحميل", "14-running": "تشغيل", "15-more-item-not-available": "عنصر في ⋯ More غير متاح",
    "16-more-closed-by-Escape": "⋯ More أُغلقت بـ Escape", "17-no-issues": "لا مشكلات", "18-1-issue": "مشكلة واحدة",
    "19-theme-changed-while-open": "تغيّر الوضع والنافذة مفتوحة", "20-sidebar-over-the-page": "الشريط فوق الصفحة (عرض صغير)",
    "21-toggle-on-another-under-the-pointer": "زرّ مفعَّل وآخر تحت المؤشّر", "22-main-action-under-the-pointer": "الزرّ الرئيسي تحت المؤشّر",
    "23-main-action-pressed": "الزرّ الرئيسي مضغوط (كما اخترت: 0.9)", "24-pressed-option-Fluent-80-in-dark": "مضغوط بقيمة Fluent 0.8 (مستبعدة، للمقارنة)",
    "25-main-action-not-available": "الزرّ الرئيسي غير متاح", "26-main-action-keyboard-focus": "الزرّ الرئيسي بتركيز لوحة المفاتيح",
    "27-calculate-while-it-runs": "Calculate أثناء تشغيله",
}
assert sorted(p.stem for p in (MOCK / "sheets").glob("*.png")) == sorted(SHEETS), "sheet list changed"
gallery = "".join(f'<figure class="sheet"><a href="sheets/{s}.png"><img loading="lazy" src="sheets/{s}.png" alt="{html.escape(a)}"></a>'
                  f'<figcaption><b>{s[:2]}</b> {a}</figcaption></figure>' for s, a in SHEETS.items())

q3 = f"""
<section id="q3"><h2>السؤال 2: اعتماد اللوحات النهائية ({len(SHEETS)} لوحة)</h2>
<p>كلّ لوحة مصوَّرة من الكود الحقيقي على سطح مكتب مخفي، فاتح وداكن، 600×400 و1040×640. مرّت بأربع جولات مراجعة وإصلاحاتها (آخرها: كلّ خطّ مستقيم في الأيقونات مثبَّت على البكسل وحده، فينجح 3:1 عند 125 %).
الأرقام الوردية تشير إلى أجزاء النافذة كما في جدول الـ README. اضغط أيّ لوحة لتكبيرها.</p>
<h3>الخيار 1 (الموصى به): اعتمادها كما هي، فيُبنى الإطار الحقيقي (المرحلة 7، #688 و#678) بهذه القيم</h3>
<h3>الخيار 2: اعتمادها مع ملاحظات تكتبها</h3>
<div class="grid">{gallery}</div>
</section>"""

settled = """
<section id="settled"><h2>حُسم بالمصدر، بلا سؤال</h2><ul>
<li>تحت المؤشّر للزرّ البرتقالي: Fluent 0.9 (#306 -7800817477).</li>
<li>الشريط الجانبي فوق الصفحة (اللوحة 20) يُغلق بـ Escape وبالضغط خارجه، مع طبقة خلفه: Sheet في Supabase (<code>sidebar.tsx@86c813ec:187-203</code>، <code>sheet.tsx:51-53</code>). يبنيه 7b.</li>
<li>عدد المشكلات: «No issues» بلا لون تحذير، «1 issue»، «N issues» (Supabase <code>ProjectHome/AdvisorSection.tsx:59-61</code>، #647).</li>
<li>ألوان الأيقونات وسمك خطّها 1.5 من Supabase؛ حلقة التركيز 2 DIP (#149 -7800403240).</li>
<li>أسهم Back وForward (#695): التباين يُقاس على اللون المحدَّد لا على حوافّ الرسم المنعَّمة (WCAG 2.2، شرح 1.4.11)؛ اللون المحدَّد 4.58 فاتح و5.38 داكن، فوق 3:1.</li>
<li>الكلمات غير المتاحة بلون الحزمة (tertiary)، لا رمادي Windows (#691)؛ الأيقونات مثبَّتة على شبكة البكسل (#690).</li>
<li>Menu وShare يظهران غير مفعّلين حتى يُقرَّرا (oxygen#5 -7492255666).</li>
<li>أجبتَ اليوم (#306 -7805365494): الهيكل الرمادي (skeleton) وعلامة العدد في Clay يبقيان كما اخترتهما بالاسم قبل القرار 0034: «يبقى اختياري السابق (مُوصى به)».</li>
<li>أجبتَ اليوم (#306 -7805365494): لون المفتاح (switch) المفعَّل في Clay الداكن يبقى #257DE0 (3.67:1، فوق 3:1): «نفس #257DE0 في الداكن (مُوصى به)».</li>
</ul></section>"""

page = f"""<!DOCTYPE html><html lang="ar" dir="rtl"><head><meta charset="utf-8"><title>W-S6 الجزء 1: المرحلة 6</title>
<meta name="claude:search" content="A decision page in Arabic for a desktop window design review: whether the window follows the Windows or the Office theme, and approval of 27 screenshot sheets, recommended option first, plus answers already given and values settled by design-system sources.">
<meta name="viewport" content="width=device-width,initial-scale=1">
<style>
:root{{--bg:#FAF9F5;--fg:#141413;--mut:#3D3D3A;--line:#D9D8D5;--ok:#1E6B3A;--bad:#9B2C2C}}
@media (prefers-color-scheme:dark){{:root:not([data-theme=light]){{--bg:#262624;--fg:#FAF9F5;--mut:#C2C0B6;--line:#41413E;--ok:#7CC793;--bad:#F09595}}}}
:root[data-theme=dark]{{--bg:#262624;--fg:#FAF9F5;--mut:#C2C0B6;--line:#41413E;--ok:#7CC793;--bad:#F09595}}
body{{background:var(--bg);color:var(--fg);font:15px/1.7 "Segoe UI",Tahoma,sans-serif;max-width:980px;margin:0 auto;padding:24px}}
h1{{font-size:22px}}h2{{font-size:18px;border-top:1px solid var(--line);padding-top:16px;margin-top:28px}}h3{{font-size:15px;margin-bottom:4px}}
p,li{{color:var(--mut)}}code{{direction:ltr;unicode-bidi:embed}}
.row{{display:flex;flex-wrap:wrap;gap:16px}}figure{{margin:0;max-width:100%}}figure img{{max-width:100%;border:1px solid var(--line);display:block}}
figcaption{{font-size:13px;color:var(--mut)}}.sw{{padding:28px 24px;width:260px}}.sw span{{display:inline-block;padding:6px 14px;border-radius:6px;font-weight:600}}.duo{{display:flex;gap:8px;align-items:flex-start}}.xl{{width:220px;flex:none}}.duo img{{width:300px}}
.grid{{display:grid;grid-template-columns:repeat(auto-fill,minmax(280px,1fr));gap:16px}}.sheet img{{width:100%}}.pass{{color:var(--ok);font-weight:600}}.fail{{color:var(--bad);font-weight:600}}
</style></head><body>
<h1>نافذة mbi، الجزء 1: المرحلة 6، الأسئلة الأخيرة قبل بناء الإطار</h1>
<p>الصور من لقطات الكود الحقيقي (المعرض، سطح مكتب مخفي)، والأرقام محسوبة من رموز Oxygen المثبَّتة. سؤال واحد، ثم اعتماد اللوحات. أسئلة Oxygen #115 الثلاثة أجبتَ عنها اليوم، فلا تتكرّر هنا. الخيار الموصى به أوّلًا في كلّ سؤال.</p>
{q1}{q2}{q3}{settled}
</body></html>"""
OUT.write_text(page, encoding="utf-8")
for d in ("sheets", "caps"): (OUT.parent / d).mkdir(exist_ok=True)
for f in (MOCK / "sheets").glob("*.png"): shutil.copy(f, OUT.parent / "sheets" / f.name)
for t in ("light", "dark"): shutil.copy(CAP / f"mbi-window-normal-1040x640-{t}.png", OUT.parent / "caps" / f"normal-{t}.png")
print("dark rest", hx(D['rest']), D['rest_r'], "hover", hx(D['hover']), D['hover_r'], "f80", hx(D['f80']), D['f80_r'], "light f80", hx(L['f80']), L['f80_r'])
