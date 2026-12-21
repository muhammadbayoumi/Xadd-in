"""#1290's review page: RebarX's A1 approval sheet as main's merged code draws it for the sample pile, with numbered
markers, each saying what the code draws today and what the records still list as open.

    python build.py <work> <page folder>

<work> holds what harness/ wrote (facts.json, sheet.pdf, sheet.dxf, tab-*.png). The builder rasterises the PDF with
PyMuPDF, cuts the crops, and writes index.html and img/ into <page folder>. Every number on the page is read from
facts.json, from the DXF, or derived from them here; the builder asserts the derived ones before it writes.
"""
import collections
import html
import json
import pathlib
import sys

import pymupdf
from PIL import Image

WORK, OUT = pathlib.Path(sys.argv[1]), pathlib.Path(sys.argv[2])
IMG = OUT / "img"
IMG.mkdir(parents=True, exist_ok=True)
F = json.loads((WORK / "facts.json").read_text(encoding="utf-8"))
W, H = F["sheet.w"], F["sheet.h"]
assert (W, H) == (841, 594)

# ---- derived numbers, each asserted -------------------------------------------------------------------------------
CAP_PER_EM = 1434 / 2048                     # Segoe UI sCapHeight / unitsPerEm (SheetCad.CapHeightPerEm)
ex = F["elevation.exaggeration"]
e_ratio = F["sheet.elevation_ratio"]
along = round(e_ratio / ex, 2)
assert abs(along - 93.75) < 1e-9 and abs(ex - 4 / 15) < 1e-12
scene_label_dip = [l for l in F["elevation.layers"] if l["id"] == "annotation"][0]["sizes"]
assert scene_label_dip == ["11Device"], scene_label_dip
em_scene = 11 * F["label_dip_to_mm"]
cap = lambda em: round(em * CAP_PER_EM, 2)
caps = {"scene": cap(em_scene), "bbs": cap(2.5), "title": cap(3.5), "elev": cap(5)}
assert caps == {"scene": 2.04, "bbs": 1.75, "title": 2.45, "elev": 3.5}, caps
bars = F["bars"]
assert len(bars) == F["sheet.bbs_rows"] - 1
kg = round(sum(b["kgTotal"] for b in bars), 1)
sections = [(F[f"section{i}.letter"], F[f"section{i}.at_mm"]) for i in range(int(F["pile.sections"]))]
sec_bars = [sum(l["kinds"].get("Marker", 0) for l in F[f"section{i}.layers"]) for i in range(len(sections))]
elev_texts = [t for l in F["elevation.layers"] for t in l["texts"]]
dims = sum(l["kinds"].get("Dimension", 0) for k in F if k.endswith(".layers") for l in F[k])
assert dims == 0
spiral_lines = [l for l in F["elevation.layers"] if l["id"] == "spiral"][0]["kinds"]["Polyline"]
top, bot = F["sheet.elevation_paper_top"], F["sheet.elevation_paper_bottom"]
ext = F["elevation.extents"]
mm_per_m = (top - bot) / (ext[3] - ext[1])
assert abs(mm_per_m - 1000 / along) < 1e-6
world_to_paper = lambda y: top - (ext[3] - y) * mm_per_m
lap_from, lap_to = F["lap0.from"], F["lap0.to"]
bar_m = round(80 * F["label_dip_to_mm"] * F["section_ratio_for_bar"] / 1000, 3) if "section_ratio_for_bar" in F else round(80 * F["label_dip_to_mm"] * F["sheet.section_ratio"] / 1000, 3)
assert bar_m == 0.529, bar_m   # the 80-DIP Symbol the harness placed, at the sections' ratio

# The DXF that SheetCad wrote: entities and layers.
lines = (WORK / "sheet.dxf").read_text(encoding="utf-8", errors="replace").splitlines()
ents, layers, inside, cur = collections.Counter(), collections.Counter(), False, None
for c, v in zip(lines[0::2], lines[1::2]):
    c, v = c.strip(), v.strip()
    if c == "2" and v == "ENTITIES":
        inside = True
        continue
    if inside and c == "0" and v == "ENDSEC":
        break
    if inside and c == "0":
        cur = v
        ents[v] += 1
    if inside and c == "8" and cur:
        layers[v] += 1
        cur = None

# ---- pictures -----------------------------------------------------------------------------------------------------
page = pymupdf.open(WORK / "sheet.pdf")[0]
full = page.get_pixmap(dpi=110, alpha=False)
full.save(IMG / "sheet.png")
hi = page.get_pixmap(dpi=300, alpha=False)
hi.save(WORK / "sheet-300.png")
big = Image.open(WORK / "sheet-300.png")
K = 300 / 25.4
CROPS = {
    "corner": ("زاوية اللوحة: الإطار وشبكة المراجع وعلامة التوسيط", (0, 470, 130, 594)),
    "elev-top": ("أعلى الـ Elevation: الهامة ومستوى الصفر وقطع A", (20, 355, 190, 440)),
    "elev-lap": ("منتصف الـ Elevation: منطقة الوصلة وتغيّر التسليح", (20, 230, 190, 350)),
    "elev-foot": ("أسفل الـ Elevation وعنوانه", (20, 170, 190, 240)),
    "sections": ("المقاطع A و B و C ومقياس الرسم", (200, 480, 570, 584)),
    "bbs": ("جدول تفريد الحديد (BBS)", (200, 370, 420, 460)),
    "column": ("العمود الأيمن: سهم الشمال واللوحة الفارغة وجدول العنوان", (670, 10, 841, 594)),
}
for name, (_, (x0, y0, x1, y1)) in CROPS.items():
    c = big.crop((round(x0 * K), round((H - y1) * K), round(x1 * K), round((H - y0) * K)))
    c.thumbnail((2000, 2000))                    # the longest side at most 2000 px
    c.save(IMG / f"z-{name}.png")
for p in sorted([*WORK.glob("tab-elevation.png"), *WORK.glob("tab-section-*.png")]):
    Image.open(p).save(IMG / p.name)

# ---- markers: (n, x mm, y mm, title, today, open) -----------------------------------------------------------------
cx = F["sheet.column_x"]
S0, S2 = F["sheet.section0_rect"], F["sheet.section2_rect"]
b0 = F["sheet.bbs_top_left"]
lap_y = world_to_paper(-(lap_from + lap_to) / 2000)
M = [
    (1, 13, 300, "الإطار",
     f"خط واحد سميك 0.5 مم على بُعد {F['sheet.margin']:g} مم من حافة الورق (<code>SheetFrame.Build</code>).",
     "لا شيء مفتوح: الهامش 10 مم قرار #1118."),
    (2, 5, 460, "شبكة المراجع وعلامات التوسيط",
     "16 عمودًا (1 إلى 16) و12 صفًا (A إلى M دون I) كل 50 مم، وأربع علامات توسيط (<code>SheetFrame.BuildGrid</code>، ISO 5457).",
     "لا شيء مفتوح."),
    (3, cx + 75, 300, "العمود الأيمن (150 مم): فارغ",
     f"main لا يرسم أي بلوك في العمود (من x = {cx:g} مم). البلوكات في PR #1269 (مهمة #1263) ولم تُدمج.",
     "ترتيب المالك من أسفل لأعلى (#1106 -7891703007): العنوان، المقاول، مصمم المقاول، استشاري المالك، مصمم المالك، PMO، اسم المشروع، المالك، المراجعات، المراجع، الملاحظات، مخطط الموقع. كل بلوك إطار مستقل، وارتفاعه يتبع محتواه، وإظهاره وترتيبه من Settings لكل مشروع."),
    (4, cx + 20, 30, "جدول العنوان (Title block)",
     f"ليس في main رسّام له. رسمه الـ harness من قيم <code>TitleBlock</code> في <code>SheetTable</code>: ثلاثة صفوف، رقم اللوحة <code>{F['title.number']}</code>، والحالة {F['title.status']}.",
     "صفوف #1106 الثلاثة: DRAWING؛ DRAWN و REVIEW و APPROVAL و DATE؛ DRAWING NUMBER مع SCALE و SHEET n OF m. التاريخ و SHEET n OF m ليسا في <code>TitleBlock</code> (هما من اللوحة نفسها). بلوك كود رقم اللوحة الاختياري (البند 6) يغيّر قاعدة #1184."),
    (5, cx + 75, 150, "بلوكات الأطراف (المقاول، المصمم، الاستشاري، PMO، المالك)",
     "لا تُرسم. جداولها (الأطراف والمراجعات والمراجع) مهمة #1264، مفتوحة.",
     "كل بلوك فيه أكثر من شعار، والاسم بالعربي والإنجليزي، وسطر عنوان. الشعارات: مجلد Logos بجوار الملف ولا يوجد primitive صورة بعد (#1267). الأسماء العربية: كاتب الـ PDF يكتبها حروفًا منفصلة ومعكوسة، بلا تشكيل ولا اتجاه من اليمين (#1265)."),
    (6, cx + 75, 260, "جدول المراجعات",
     "لا يُرسم.",
     "ينمو لأعلى، رأسه (REV, DATE, DESCRIPTION, APP) في الأسفل والأحدث فوقه. أعمدته اختيار (BY, CHK, APP). لا يوجد صندوق ختم (إجابة Q2 على #1106)."),
    (7, cx + 75, 340, "جدول المراجع",
     "لا يُرسم.",
     "عمودان: النوع (DWG) ورقم المستند."),
    (8, cx + 75, 420, "الملاحظات",
     "لا تُرسم. سطور المستخدم موجودة في <code>ProjectNotes.Lines</code>، وملف الـ CAD يكتب نظام الإحداثيات كبيانات (<code>MBI_COORDINATE_SYSTEM</code>) لا كنص.",
     "الملاحظات تكتب نظام الإحداثيات من إعداد #1206، تحت ملاحظات النموذج. ما هي ملاحظات النموذج الثابتة (الغطاء، الرتبة، الوصلات…)؟ لم تُحدَّد."),
    (9, cx + 110, 559, "مخطط الموقع وسهم الشمال",
     "سهم الشمال <code>Symbol</code> من main، وضعه الـ harness. مخطط الموقع (Key plan) لا يُرسم؛ في الـ core فقط <code>KeyPlanScale</code> لاختيار مقياسه.",
     "مخطط الموقع في أعلى العمود مع سهم الشمال (#1106 البند 8)."),
    (10, 160, 300, "الـ Elevation",
     f"<code>ElevationScene</code>: الخرسانة، الهامة بخطوط كسر، {spiral_lines} خطًا للحلزون، {int(F['pile.rings'])} حلقات، الحديد الرئيسي، منطقة وصلة واحدة، وعلامات القطع A و B و C.",
     "#1230: رمز لكل سيخ رئيسي بجانب الخازوق عند مستوياته الحقيقية، بعلامته في دائرة، وسطر (العدد، القطر، الطول)، وبعده الوصلة بخطين متقطعين وبُعد. #1279: الحديد يبدأ من أعلى الـ Projection داخل الهامة. #1222: القفص يُركَّب على قطع بطول السيخ الرئيسي."),
    (11, 32, F["sheet.elevation_paper_bottom"] - 8, "مقياس الـ Elevation",
     f"المشهد مرسوم بتشويه رأسي {ex:.2f}: على الورق 1:{e_ratio:g} عرضًا و 1:{along:g} طولًا. النص أسفله يقول «drawn 4× as tall as wide». عنوان المنظر وضعه الـ harness.",
     "إجراء يحتاج قرارًا (من الجلسة، لا من سجل): هل يُطبع الـ Elevation بمقياس واحد حقيقي، أم بمقياسين مكتوبين كما الآن، أم بخطوط كسر تختصر الطول؟"),
    (12, 52, world_to_paper(-3), "المناسيب على الـ Elevation",
     "تُكتب أعماقًا من أعلى القفص بالمتر: 0.00 و 3.00 و 10.00 و 18.00، وفوقها CAP TOP −1.000 و SOFFIT −2.500 كمناسيب.",
     "إجراء يحتاج قرارًا: أعماق من أعلى القفص أم مناسيب حقيقية (مثل منسوب الهامة)؟ مكتوب الآن بطريقتين على نفس الرسم."),
    (13, 170, world_to_paper(0.6), "الهامة و «SEE DETAIL 1»",
     "الهامة ترسم بخطوط كسر، ونصها «SEE DETAIL 1»، لكن لا يوجد Detail 1 على اللوحة.",
     "#1230: أماكن التفاصيل (A/B/C) معلّقة. أين يُرسم تفصيل الهامة وبأي مقياس؟"),
    (14, 150, world_to_paper(-6), "علامات الحديد على الـ Elevation",
     "نصوص المناطق فقط: " + "، ".join(f"<code>{html.escape(t)}</code>" for t in elev_texts if "H" in t and "@" in t or t.endswith("H25")) + ". لا تظهر علامة BBS (مثل P1-01) على الرسم.",
     "#1230: علامة كل سيخ في دائرة على leader، كما في BBS."),
    (15, 105, lap_y, "منطقة الوصلة والوصلات بين الأقفاص",
     f"مستطيل مظلل واحد من {lap_from:,.0f} إلى {lap_to:,.0f} مم (وصلة الحديد الرئيسي). لا بُعد ولا نص.",
     "#1214: مناطق الحلزون تلتقي بلا وصلة (نفس القطر أو لا). #1222: لا يعبر الحلزون وصلة قفصين، وحلزون القفص العلوي يغطي منطقة الوصلة؛ أي قطعة تأخذ السيخ الكامل مدخل من المهندس."),
    (16, 133, world_to_paper(-1.5), "الحلزون في الطباعة",
     f"{spiral_lines} خطًا بخط أسود على مقياس 1:{along:g} طولًا: تتلاصق في الطباعة وتصبح كتلة سوداء (انظر المقطع المكبّر).",
     "إجراء يحتاج قرارًا: رسم الحلزون كاملًا، أم بعض اللفات مع ملاحظة الخطوة (pitch)؟"),
    (17, S0[2] - 6, S0[3] - 6, "المقاطع A و B و C",
     "، ".join(f"{l} عند {a:,.0f} مم: {n} سيخًا" for (l, a), n in zip(sections, sec_bars)) + f". مقياس 1:{F['sheet.section_ratio']:g}.",
     "#1230: رمز الحلزون والحلقة فوق كل مقطع (الخطوة، القطر، الطول)."),
    (18, S2[2] - 6, S2[3] - 6, "ما ينقص المقاطع",
     "لا علامات أسياخ، ولا قطر، ولا بُعد للغطاء، ولا نص على المقطع نفسه.",
     "أي بيانات تُكتب على المقطع؟ لم يحددها سجل بعد."),
    (19, 40, 250, "الأبعاد",
     f"لا يوجد أي <code>Dimension</code> في المشاهد ({dims}).",
     "#1230: بُعد طول الوصلة (lap 2,000). أي أبعاد أخرى (قطر الخازوق، الغطاء، أطوال المناطق)؟ لم تُحدد."),
    (20, b0[0] - 0.5, b0[1] - 30, "جدول تفريد الحديد (BBS)",
     f"ليس في main من يضعه على اللوحة. رسمه الـ harness من أسياخ الجدول في <code>SheetTable</code>: {len(bars)} علامات، {kg:,.1f} كجم. أكواد الأشكال ({', '.join(sorted({b['shape'] for b in bars}))}) بلا رسم شكل.",
     "إجراء يحتاج قرارًا: أعمدة BBS على اللوحة، ورسم الشكل بجانب كوده، وهل الجدول على كل لوحة أم لوحة مستقلة؟"),
    (21, b0[0] + 160, b0[1] - 4, "ارتفاع النص",
     f"ارتفاع الحرف الكبير في الـ PDF: نص المشاهد {caps['scene']} مم، الجدول {caps['bbs']} مم، العناوين {caps['title']} مم، عنوان الـ Elevation {caps['elev']} مم.",
     "#1261: قرار المالك 3.5 مم = ارتفاع الحرف الكبير. الـ PDF والشاشة يعاملانه كـ em فيطبع 0.7 منه؛ ملف CAD يطبعه 3.5 فعلًا."),
    (22, 494, 507, "مقياس الرسم (Scale bar)",
     f"<code>Symbol</code> من main في viewport بمقياس 1:25: يكتب «{bar_m} m»، لأن طوله يُحسب من 80 بكسل شاشة لا من طول مستدير.",
     "إجراء يحتاج قرارًا: طول مستدير (0.5 m أو 1 m) لكل مقياس على الورق."),
    (23, S0[0] + 8, S0[1] - 5, "عناوين المناظر",
     "ليست في main؛ كتبها الـ harness (SECTION A-A 1:25 …).",
     "شكل العنوان (خط تحت العنوان، المقياس، رقم المرجع) لم يُحدد."),
]
for m in M:
    assert 0 < m[1] < W and 0 < m[2] < H, m[:3]
CROP_OF = {}
for n, x, y, *_ in M:
    CROP_OF[n] = [k for k, (_, (x0, y0, x1, y1)) in CROPS.items() if x0 <= x <= x1 and y0 <= y <= y1]

# ---- page ---------------------------------------------------------------------------------------------------------
e = html.escape
def pins(x0, y0, x1, y1):
    out = []
    for n, x, y, t, *_ in M:
        if x0 <= x <= x1 and y0 <= y <= y1:
            out.append(f'<a class="pin" href="#m{n}" style="left:{(x - x0) / (x1 - x0) * 100:.2f}%;top:{(y1 - y) / (y1 - y0) * 100:.2f}%" title="{e(t)}">{n}</a>')
    return "".join(out)

rows = "".join(
    f'<tr id="m{n}"><td class="n">{n}</td><td><b>{t}</b></td><td>{today}</td><td>{op}</td>'
    f'<td class="c">{"، ".join(CROPS[c][0].split(":")[0] for c in CROP_OF[n]) or "اللوحة كاملة"}</td></tr>'
    for n, x, y, t, today, op in M)
crops = "".join(
    f'<figure class="crop"><div class="stage"><img src="img/z-{k}.png" alt="{e(cap_)}" width="{Image.open(IMG / f'z-{k}.png').width}" height="{Image.open(IMG / f'z-{k}.png').height}">{pins(*box)}</div><figcaption>{e(cap_)}</figcaption></figure>'
    for k, (cap_, box) in CROPS.items())
bbs_rows = "".join(f"<tr><td>{b['mark']}</td><td>{b['role']}</td><td>{b['shape']}</td><td>{b['bar']:g}</td><td>{b['length']:,}</td><td>{b['perPile']}</td><td>{b['total']}</td><td>{b['kgTotal']:,.1f}</td></tr>" for b in bars)
tab_secs = "".join(f'<figure class="tabsec"><img src="img/tab-section-{i}.png" alt="مقطع {l}"><figcaption>مقطع {l} عند {a:,.0f} مم</figcaption></figure>' for i, (l, a) in enumerate(sections))
cad_layers = "".join(f"<li><code>{e(k)}</code> {v}</li>" for k, v in sorted(layers.items()))
cad_ents = "، ".join(f"{k} {v}" for k, v in ents.most_common())
N = len(M) + 2

doc = f"""<!DOCTYPE html>
<html lang="ar" dir="rtl">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>RebarX: مراجعة لوحة A1</title>
<meta name="claude:search" content="A review page for an engineering drawing tool's A1 approval sheet of a reinforced concrete pile: the whole printed sheet and zoomed crops with numbered markers on the frame, title block, views, levels, bar marks, schedule, text height and scale bar. A table in Arabic beside the markers says what the code draws today and what is still open for each element.">
<link rel="preconnect" href="https://fonts.googleapis.com">
<link href="https://fonts.googleapis.com/css2?family=IBM+Plex+Sans+Arabic:wght@400;600&display=swap" rel="stylesheet">
<style>
:root{{color-scheme:light dark;--bg:light-dark(#ffffff,#0a0d18);--ink:light-dark(#111,#eef);--zone:light-dark(#eef2ff,#151a2c);--strip:#1240e0;--pin:#d0182f;--line:light-dark(#c9d0e6,#2a3150)}}
:root[data-theme=light]{{color-scheme:light}}:root[data-theme=dark]{{color-scheme:dark}}
*{{box-sizing:border-box;min-width:0}}
body{{margin:0;background:var(--bg);color:var(--ink);font:16px/1.6 "IBM Plex Sans Arabic",system-ui,sans-serif;overflow-x:clip}}
header{{background:var(--strip);color:#fff;padding:20px 16px}}
header h1{{margin:0 auto;max-width:1240px;font-size:clamp(26px,4vw,40px);line-height:1.15}}
header p{{margin:8px auto 0;max-width:1240px}}
main{{max-width:1240px;margin:0 auto;padding:16px}}
h2{{font-size:24px;line-height:1.25;margin:32px 0 8px}}
code{{font-family:Consolas,monospace;font-size:.92em;direction:ltr;unicode-bidi:isolate}}
.stage{{position:relative;direction:ltr;background:#fff;border:1px solid var(--line)}}
.stage img{{display:block;width:100%;height:auto}}
.pin{{position:absolute;transform:translate(-50%,-50%);width:26px;height:26px;border-radius:50%;background:var(--pin);color:#fff;font:600 13px/26px system-ui;text-align:center;text-decoration:none;box-shadow:0 0 0 2px #fff;opacity:.88}}
.pin:focus-visible{{outline:3px solid var(--strip)}}
.crops{{display:grid;grid-template-columns:repeat(auto-fit,minmax(320px,1fr));gap:14px}}
.crop{{margin:0}}figcaption{{font-size:14px;margin-top:4px}}
.scroll{{overflow-x:auto}}
table{{border-collapse:collapse;width:100%;font-size:15px}}
th,td{{border-bottom:1px solid var(--line);padding:8px 6px;text-align:start;vertical-align:top}}
th{{background:var(--zone)}}
td.n{{font-weight:600;color:var(--pin);width:2.5em}}td.c{{font-size:13.5px;opacity:.85}}
tr:target{{background:var(--zone)}}
.tab{{display:grid;grid-template-columns:minmax(0,1fr) minmax(0,1fr);gap:12px}}
.tab img{{width:100%;height:auto;display:block}}.tabsec{{margin:0 0 8px}}
.note{{border-inline-start:4px solid var(--pin);padding-inline-start:10px}}
.ltr{{direction:ltr;text-align:left}}
#layout-check{{font-size:13px;opacity:.8}}
@media(max-width:600px){{table{{font-size:13px}}.stack thead{{display:none}}.stack tr{{display:grid;padding-block:10px}}.stack td{{display:flow-root;border:0;padding:3px 0;padding-inline-start:8em;text-align:start}}.stack td::before{{content:attr(data-l);float:inline-start;width:7.5em;margin-inline-start:-8em;white-space:normal}}.tab{{grid-template-columns:1fr}}.pin{{width:20px;height:20px;font-size:11px;line-height:20px}}}}
</style><script>new MutationObserver(()=>{{for(const c of document.querySelectorAll('.stack td:not([data-l])')){{let i=0,p=c;while(p=p.previousElementSibling)i+=p.colSpan;c.dataset.l=c.closest('table').rows[0].cells[i]?.textContent||''}}}}).observe(document,{{childList:true,subtree:true}})</script></head>
<body>
<header><h1>لوحة RebarX بمقاس A1: ما يرسمه الكود اليوم، وما زال مفتوحًا</h1>
<p>{len(M)} علامة على اللوحة واثنتان على تبويب Drawing. علّق على كل رقم في #1290: «رقم: إضافة / تعديل / حذف / قرار».</p></header>
<main>
<p>هذه طباعة حقيقية: الخازوق التجريبي P1 (قطر {F['pile.diameter_mm']:,.0f} مم، قفص {F['pile.cage_mm']:,.0f} مم، {F['pile.piles']:g} خازوقًا تحت PC1) مرسوم بمشاهد main (<code>PileDrawings</code>) ومكتوب بـ <code>SheetPdf</code> (#1256) على ورقة A1، ثم محوّل إلى صورة. main ليس فيه بعدُ من يرتب لوحة RebarX (PR #1266 و #1269 مفتوحان)، فوضع الـ harness المناظر وجدول BBS وجدول العنوان بنفسه من قطع main؛ كل ما وضعه مذكور تحت علامته.</p>

<h2>اللوحة كاملة</h2>
<div class="stage" id="sheet"><img src="img/sheet.png" alt="لوحة A1 كاملة كما طبعها SheetPdf" width="{full.width}" height="{full.height}">{pins(0, 0, W, H)}</div>

<h2>مقاطع مكبّرة (300 dpi)</h2>
<div class="crops">{crops}</div>

<h2>العلامات</h2>
<div class="scroll"><table class="stack"><thead><tr><th>#</th><th>العنصر</th><th>ما يرسمه الكود اليوم</th><th>المفتوح في السجلات</th><th>يظهر في</th></tr></thead><tbody>{rows}
<tr id="m{len(M) + 1}"><td class="n">{len(M) + 1}</td><td><b>تبويب Drawing: تداخل نصين</b></td><td>في لوحة النافذة الضيقة يتداخل «SEE DETAIL 1» مع «SOFFIT −2.500» فوق الهامة. على الورق لا يتداخلان.</td><td>لا سجل له بعد.</td><td class="c">تبويب Drawing</td></tr>
<tr id="m{len(M) + 2}"><td class="n">{len(M) + 2}</td><td><b>تبويب Drawing: لا BBS ولا لوحة</b></td><td>التبويب يعرض الـ Elevation ومقطعًا لكل قطع ({len(sections)}). الـ BBS في جدول Excel (<code>RebarX_BBS</code>) لا في التبويب. عرض اللوحة نفسها على الشاشة هو #1168 (PR #1266).</td><td>#1168؛ R4 (محتوى RebarX في النافذة).</td><td class="c">تبويب Drawing</td></tr>
</tbody></table></div>

<h2>تبويب Drawing لنفس الخازوق (Clay فاتح)</h2>
<div class="tab"><figure class="tabsec"><img src="img/tab-elevation.png" alt="Elevation في التبويب"><figcaption>الـ Elevation (لوحة 480 بكسل) · العلامتان {len(M) + 1} و {len(M) + 2}</figcaption></figure><div>{tab_secs}</div></div>

<h2>BBS كما يحسبه الـ core</h2>
<div class="scroll ltr"><table><thead><tr><th>Mark</th><th>Role</th><th>Shape</th><th>Ø</th><th>Length</th><th>No/pile</th><th>Total</th><th>kg</th></tr></thead><tbody>{bbs_rows}</tbody></table></div>
<p>المجموع {kg:,.1f} كجم.</p>

<h2>ملف CAD من نفس اللوحة (#1252)</h2>
<p>كتب <code>SheetCad</code> نفس اللوحة DXF ({F['dxf.bytes']:,.0f} بايت) و DWG ({F['dwg.bytes']:,.0f} بايت)، والـ PDF {F['pdf.bytes']:,.0f} بايت. العناصر: {cad_ents}. النص في CAD بارتفاع الحرف الكبير (#1261)، فيظهر أكبر من الـ PDF بنحو 1.43 مرة.</p>
<details><summary>الطبقات ({len(layers)})</summary><ul class="ltr">{cad_layers}</ul></details>

<p id="layout-check"></p>
<p class="note">ما لم يُطبع هنا: الشعارات (#1267) والأسماء العربية (#1265) لأن main لا يرسمها بعد. أعد البناء: <code>docs/rebarx/pages/2026-12-21-sheet-review/README.md</code>.</p>
</main>
<script>
{{
  const out=document.getElementById('layout-check');
  const check=()=>{{
    const bad=[];
    document.querySelectorAll('.stage').forEach((s,si)=>{{
      const r=s.getBoundingClientRect();if(!r.width)return;
      const ps=[...s.querySelectorAll('.pin')].map(p=>[p.textContent,p.getBoundingClientRect()]);
      ps.forEach(([n,b])=>{{if(b.left<r.left-14||b.right>r.right+14||b.top<r.top-14||b.bottom>r.bottom+14)bad.push('pin '+n+' outside picture '+si)}});
      for(let i=0;i<ps.length;i++)for(let j=i+1;j<ps.length;j++){{const a=ps[i][1],b=ps[j][1];if(a.left<b.right&&b.left<a.right&&a.top<b.bottom&&b.top<a.bottom)bad.push('pins '+ps[i][0]+' and '+ps[j][0]+' overlap in picture '+si)}}
    }});
    out.textContent=bad.length?'layout: '+bad.join('; '):'layout: clean, no marker overlaps another or leaves its picture';
  }};
  addEventListener('load',check);new ResizeObserver(check).observe(document.body);
}}
</script>
</body>
</html>
"""
(OUT / "index.html").write_text(doc, encoding="utf-8")
print("markers", N, "| sheet", len(M), "| page", OUT / "index.html")
