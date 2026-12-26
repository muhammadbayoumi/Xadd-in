# Builds index.html, the owner's page (Arabic), from the pictures in shots/ and the words here.
# Run: python -X utf8 build.py. It stops when a picture is missing or a picture is never shown to the reader.
import html, os, re

HERE = os.path.dirname(os.path.abspath(__file__))
used = set()


def pic(name, alt, small=False):
    out = []
    for pack, cls in (("light", "l"), ("dark", "d")):
        f = f"shots/{pack}-{name}.png"
        assert os.path.exists(os.path.join(HERE, f)), f
        out.append(f'<img class="{cls}" src="{f}" alt="{html.escape(alt)}" loading="lazy">')
    used.add(name)
    return "".join(out)


def step(title, text, *pics):
    figs = "".join(f"<figure>{pic(n, a)}<figcaption>{a}</figcaption></figure>" for n, a in pics)
    return f'<section><div class="say"><h2>{title}</h2>{text}</div><div class="figs">{figs}</div></section>'


COLUMNS = ["Type", "Diameter", "Cover", "Cage length", "Pile count", "Bottom cover"]
ROWS = [["P1", 1200, "", 18000, "", ""], ["P2", 900, "", 14000, "", ""], ["P3", 600, 100, 10000, "", ""]]
SHEETS = ["RebarX Settings", "RebarX Pile types", "RebarX Longitudinal zones", "RebarX Spiral zones", "RebarX Ring zones", "RebarX Piles", "…"]


def excel():
    letters = "ABCDEF"
    head = "<tr><th></th>" + "".join(f"<th>{c}</th>" for c in letters) + "</tr>"
    blank = "<td></td>" * 6
    rows = [f'<tr><th>1</th><td colspan="6"><b>RebarX Pile types</b></td></tr>', '<tr><th>2</th><td colspan="6">One row for each pile type. Its Type starts every bar mark, such as P1-04.</td></tr>', f"<tr><th>3</th>{blank}</tr>"]
    rows.append('<tr class="h"><th>4</th>' + "".join(f"<td>{c}</td>" for c in COLUMNS) + "</tr>")
    for i, r in enumerate(ROWS):
        rows.append(f"<tr><th>{5 + i}</th>" + "".join(f'<td class="{"n" if isinstance(v, int) else ""}">{v}</td>' for v in r) + "</tr>")
    rows.append(f"<tr><th>8</th>{blank}</tr>")
    tabs = "".join(f'<span class="{"on" if s == "RebarX Pile types" else ""}">{s}</span>' for s in SHEETS)
    return f'<div class="xl" dir="ltr"><div class="bar">Tower A.xlsx</div><div class="scroll"><table>{head}{"".join(rows)}</table></div><div class="tabs">{tabs}</div></div>'


STEPS = "".join([
    step("تبدأ من غير جداول",
         "<p>تضغط RebarX في Excel. نافذة Excel اللي ضغطت منها بتتصغّر، ونافذة RebarX تفتح لوحدها وليها زرارها في شريط المهام.</p>"
         "<p>عندك اختيارين: مشروع جديد، أو تفتح مشروع. من <b dir=ltr>Open</b> تختار ملف، أو مصنف مفتوح في Excel، أو كل المصنفات المفتوحة.</p>",
         ("01-start", "أول ما تفتح RebarX"), ("02-start-open", "اختيارات Open لما يكون في Excel مصنفين مفتوحين")),
    step("تكتب المشروع كله وتحفظه من النافذة",
         "<p>الإدخال والحساب والرسم والطباعة كلهم في النافذة. <b dir=ltr>Save</b> فوق بيحفظ ملف Excel واحد للمشروع. أول مرة بس بيسألك عن الاسم والمكان.</p>"
         "<p>الحفظ بيحسب الأول، فجدول الحديد اللي في الملف بيبقى على آخر أرقام. لو الحساب مانفعش، بيتكتب السبب مكانه. وتحت على اليمين مكتوب لو فيه تغييرات لسه ماتحفظتش.</p>",
         ("05-unsaved", "مشروع فيه تغييرات لسه ماتحفظتش"), ("06-saved", "بعد الحفظ")),
])

EXCEL = ("<section><div class='say'><h2>بيانات كتير؟ تكمّل في Excel</h2>"
         "<p>زرار <b dir=ltr>Open in Excel</b> بيفتح ملف المشروع في Excel وفيه كل جداول RebarX، ونافذة RebarX بتتصغّر.</p>"
         "<p>لو المشروع لسه من غير ملف، بيسألك الأول عن اسمه ومكانه.</p></div>"
         f"<div class='figs one'><figure>{excel()}<figcaption>رسم توضيحي لجدول أنواع الخوازيق في Excel، بأسماء الأعمدة الحقيقية</figcaption></figure></div></section>")

AFTER = "".join([
    step("ترجع، فالنافذة تقرا اللي كتبته",
         "<p>تضغط RebarX تاني، أو زرار النافذة في شريط المهام. النافذة بتقرا الجداول وتقولك اتغيّر إيه.</p>"
         "<p>في Excel مش لازم تحفظ قبل ما ترجع. في Civil 3D أو Revit لازم تحفظ الملف في Excel الأول.</p>",
         ("09-back-small", "النافذة بعد الرجوع من Excel")),
    step("كل المشاريع في نافذة واحدة",
         "<p>كل مشروع مفتوح ليه سطر على الشمال وتحته صفحاته، واسم المشروع مكتوب فوق جنب اسم الصفحة. صفحة <b dir=ltr>Projects</b> بتعرضهم كلهم وحالة كل واحد.</p>"
         "<p>كل تعديل وحساب وحفظ وطباعة بيروح لمشروعه هو، مهما كان الملف المفتوح في Excel.</p>",
         ("22-same-names", "تلات مشاريع مفتوحة، اتنين منهم بنفس الاسم فمكتوب جنبهم اسم الفولدر"), ("18-projects", "صفحة المشاريع")),
    step("تقفل من غير ما تخسر شغل",
         "<p>لو قفلت النافذة أو مشروع وفيه تغييرات ماتحفظتش، بتسألك الأول.</p>"
         "<p>ولو قفلت Excel نفسه، النافذة بتقفل معاه من غير سؤال، وشغلك بيرجعلك زي ما سبته أول ما تفتح RebarX تاني. ونفس الكلام لو الجهاز فصل فجأة.</p>",
         ("14-close-two-small", "السؤال لما يكون فيه مشروعين ماتحفظوش"), ("16-recovered-small", "شغل رجع بعد ما Excel اتقفل")),
])

TROUBLE = [
    ("08-blocked-small", "الملف مفتوح في Excel تاني", "النافذة ماتقدرش تكتب عليه. بتقولك تقفله هناك، أو تحفظ باسم تاني. شغلك بيفضل موجود."),
    ("10-back-both-small", "نفس الخانة اتغيّرت في المكانين", "بتاخد قيمة Excel، وتقولك القيمتين، وبزرار واحد ترجّع اللي كتبته."),
    ("23-renamed", "نوع خازوق اتغيّر اسمه في Excel وإنت معدّله هنا", "RebarX مايقدرش يتأكد إن P9 هو P2، فبيسيب الاتنين ويسألك. لحد ما تختار، ممكن الاتنين يتحسبوا في جدول الحديد، والسؤال بيرجع كل ما تفتح الملف."),
    ("17-newer-small", "ملف محفوظ بنسخة أحدث من RebarX", "بيفتح للقراءة بس، وبيقولك السبب."),
    ("19-not-a-project-small", "ملف مافيهوش جداول RebarX", "مابيتفتحش، وصفحة المشاريع بتقولك ليه."),
]
TROUBLES = "".join(f"<figure>{pic(n, t)}<figcaption><b>{t}</b> {w}</figcaption></figure>" for n, t, w in TROUBLE)

OTHER = step("نفس النافذة لمنتج تاني خالص",
             "<p>النافذة مابتعرفش حاجة عن الخوازيق. ده منتج متخيَّل لمجاري الهوا جوه Revit، على جهاز مافيهوش Excel: نفس الشكل والحفظ والمشاريع، وزرار Excel مش موجود.</p>"
             "<p>ولو RebarX اتنقل لـ Civil 3D، ملفاته هو مابتتغيّرش. اللي بيتكتب جديد هو الجزء اللي بيوصّل النافذة بالبرنامج.</p>",
             ("20-other-product", "منتج متخيَّل، DuctX، في نفس النافذة"))

SMALL = "".join(f"<figure>{pic(n, a)}<figcaption>{a}</figcaption></figure>" for n, a in (
    ("01-start-small", "البداية"), ("07-more-small", "Save و Open in Excel بيدخلوا قايمة ⋯"), ("13-close-one-small", "سؤال القفل")))

ORDER = [
    ("الملف نفسه", "8 خطوات: قراية ملف المشروع وكتابته وحفظه بأمان، ونسخة احتياطية. مفيش حاجة بتتغير قدامك."),
    ("RebarX من غير Excel", "4 خطوات: النافذة الجديدة، وفي آخرها زرار RebarX بيفتحها: تبدأ وتكتب وتحسب وتطبع وتحفظ وتفتح ملف."),
    ("Excel رايح جاي", "خطوتين: Open in Excel، والرجوع وقراية اللي اتكتب من المصنف المفتوح."),
]
ORDERS = "".join(f"<li><b>{a}</b><span>{b}</span></li>" for a, b in ORDER)

PAGE = """<!DOCTYPE html>
<html lang="ar" dir="rtl"><head><meta charset="utf-8"><title>ملف مشروع RebarX</title>
<meta name="claude:search" content="A drawn proposal in Arabic for how a RebarX project starts, is saved as one Excel file, is opened again, and moves between the RebarX window and Excel. It shows the window's screens in order, what happens when something goes wrong, the choices the owner made and the build order.">
<meta name="viewport" content="width=device-width,initial-scale=1">
<link rel="stylesheet" href="https://fonts.googleapis.com/css2?family=IBM+Plex+Sans+Arabic:wght@400;500;700&display=swap">
<style>
:root{color-scheme:light dark;--bg:light-dark(#fff,#1b1b1a);--ink:light-dark(#1f1e1d,#f3f1ec);--soft:light-dark(#5d5a55,#b9b5ad);--field:light-dark(#d97757,#c9684a);--on:#1f120c;--wash:light-dark(#f4f1ea,#262624);--line:light-dark(#d9d5cb,#41403c)}
:root[data-theme=light]{color-scheme:light}:root[data-theme=dark]{color-scheme:dark}
*{box-sizing:border-box;min-width:0}
body{margin:0;background:var(--bg);color:var(--ink);font:17px/1.75 "IBM Plex Sans Arabic","Segoe UI",Tahoma,sans-serif;overflow-x:clip}
img{display:block;width:100%;height:auto;border:1px solid var(--line);border-radius:6px}
.d{display:none}@media(prefers-color-scheme:dark){.l{display:none}.d{display:block}}
:root[data-theme=light] .l{display:block}:root[data-theme=light] .d{display:none}:root[data-theme=dark] .l{display:none}:root[data-theme=dark] .d{display:block}
.in{max-width:1240px;margin:auto;padding-inline:max(5vw,16px)}
header{background:var(--field);color:var(--on)}
header .in{display:grid;grid-template-columns:minmax(0,5fr) minmax(0,7fr);gap:clamp(20px,4vw,56px);align-items:end;padding-top:clamp(28px,5vw,60px)}
h1{font-size:clamp(32px,4.6vw,52px);line-height:1.2;margin:0 0 16px;font-weight:700}
header p{margin:0 0 14px;max-width:34em}header .text{padding-bottom:clamp(20px,4vw,48px)}
header img{border-radius:8px 8px 0 0;border-bottom:0}
h2{font-size:clamp(23px,2.6vw,31px);line-height:1.35;margin:0 0 12px;font-weight:700}
section{display:grid;grid-template-columns:minmax(0,4fr) minmax(0,8fr);gap:clamp(18px,3.4vw,48px);padding-block:clamp(28px,4.4vw,60px);border-top:1px solid var(--line)}
section:first-child{border-top:0}
.say p{margin:0 0 12px;max-width:36em}
.figs,.grid{display:grid;gap:22px}.grid{grid-template-columns:repeat(2,minmax(0,1fr))}.three{grid-template-columns:repeat(3,minmax(0,1fr))}
figure{margin:0}figcaption{color:var(--soft);font-size:15px;line-height:1.6;margin-top:8px}figcaption b{color:var(--ink);display:block;font-size:17px}
.band{background:var(--wash);padding-block:clamp(28px,4.4vw,60px)}
.pick{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:22px;margin-top:18px}
.pick>div{background:var(--bg);padding:18px 20px;border-radius:8px}.pick h3{margin:0 0 6px;font-size:19px}.pick p{margin:0}
.new>div{background:var(--wash)}.rec{outline:3px solid var(--field)}.tag{display:inline-block;background:var(--field);color:var(--on);font-weight:500;font-size:14px;padding:0 10px;border-radius:4px;margin-inline-start:8px}
ol{list-style:none;margin:18px 0 0;padding:0;display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:0}
ol li{padding:16px 18px;border-inline-start:1px solid var(--line)}ol li:first-child{border:0;padding-inline-start:0}ol b{display:block;font-size:18px;line-height:1.4;margin-bottom:6px}ol span{color:var(--soft)}
.xl{border:1px solid var(--line);border-radius:6px;overflow:hidden;background:light-dark(#fff,#1f1f1e);font:14px/1.5 "Segoe UI",sans-serif}
.xl .bar{background:#1d6f42;color:#fff;padding:7px 12px;text-align:center}.scroll{overflow-x:auto}
.xl table{border-collapse:collapse;width:100%;min-width:560px}.xl td,.xl th{border:1px solid var(--line);padding:5px 9px;text-align:left;height:31px}.xl th{background:var(--wash);font-weight:400;text-align:center;color:var(--soft)}
.xl .h td{background:light-dark(#e4e0d5,#3a3936);font-weight:600}.xl .n{text-align:right}
.tabs{display:flex;overflow-x:auto;background:var(--wash)}.tabs span{flex:none;padding:6px 12px;border-inline-end:1px solid var(--line)}.tabs .on{background:var(--bg);font-weight:600;border-bottom:3px solid #1d6f42}
footer{padding-block:26px 40px;color:var(--soft);font-size:15px}a{color:inherit}
@media(max-width:820px){header .in,section{grid-template-columns:minmax(0,1fr)}ol{grid-template-columns:minmax(0,1fr)}ol li{border:0;border-top:1px solid var(--line);padding-inline:0}ol li:first-child{border:0}}
@media(max-width:620px){.grid,.three,.pick{grid-template-columns:minmax(0,1fr)}}
</style></head><body>
<header><div class="in"><div class="text"><h1>ملف مشروع RebarX</h1>
<p>تشتغل في نافذة RebarX لوحدها، وكل مشروع بيتحفظ في ملف Excel واحد. Excel بيفتح بس لما تطلبه، والبيانات بتتنقل لما تبدّل بينهم.</p>
<p>وافقت على التصميم ده يوم ٢٦ ديسمبر ٢٠٢٦، ولسه مفيش حاجة منه اتبنت.</p></div><div>@HERO@</div></div></header>
<main><div class="in">@STEPS@@EXCEL@@AFTER@</div>
<div class="band"><div class="in"><h2>لو حصلت مشكلة، النافذة بتقولك السبب</h2><div class="grid">@TROUBLES@</div></div></div>
<div class="in">@OTHER@
<section><div class="say"><h2>في أصغر مقاس للنافذة</h2><p>الزراير اللي مالهاش مكان بتدخل قايمة ⋯، واسم المشروع بيتكتب تحت.</p></div><div class="grid three">@SMALL@</div></section></div>
<div class="band"><div class="in"><h2>اللي اخترته</h2><div class="pick">
<div><h3>الحفظ على طول من غير سؤال</h3><p>ملف المشروع لبيانات RebarX بس. أي حاجة تانية تضيفها فيه مش هتفضل لما النافذة تكتب الملف. ده مكتوب في أول صفحة وفي الملف نفسه، ومن غير ما RebarX يفتّش في الملف.</p></div>
<div><h3>شغلك يرجع لوحده</h3><p>لو قفلت Excel وفيه مشروع ماتحفظش، RebarX مش هيسألك، والمشروع يرجعلك أول ما تفتح RebarX تاني. لو بعتّ الملف لحد قبل كده، هيبقى ناقصه آخر تعديلات.</p></div>
<div><h3>شكل الشاشات</h3><p>موافق عليها زي ما هي مرسومة هنا، وكمان سؤال تغيير الاسم.</p></div>
<div><h3>النافذة هتبقى نافذة ويب، على خطوتين</h3><p>الأول تجربة على شاشتين، وعلى صفحة الخوازيق كاملة برسمها. لو نجحت، الصفحات تتنقل واحدة واحدة، والنافذة الحالية شغّالة لحد ما يخلصوا.</p></div>
<div><h3>كل منتج ليه ملفه</h3><p>المشروع الجديد دايماً بيعمل ملف Excel جديد، حتى لو الملف المفتوح فاضي. RebarX و StationX مابيشتركوش في ملف، ومفيش منتج بيدوّر على جداول التاني.</p></div></div></div></div>
<div class="in"><section style="display:block"><h2>الجديد في شكل النافذة</h2><figure>@NEWS@<figcaption>الأربع حاجات الجديدة كلها في الصورة دي</figcaption></figure><div class="pick new">
<div><h3 dir="ltr">Open in Excel, Save</h3><p>زرارين جداد فوق، جنب زرار الصفحة نفسها.</p></div>
<div><h3 dir="ltr">New, Projects</h3><p>الزرارين دول موجودين على الشمال من غير شغلانة. الأول يعمل مشروع جديد، والتاني يفتح صفحة المشاريع.</p></div>
<div><h3>اسم المشروع فوق</h3><p>بيتكتب قبل اسم الصفحة: <span dir="ltr">Tower A / Pile types</span>.</p></div>
<div><h3>حالة الحفظ تحت</h3><p><span dir="ltr">Unsaved changes</span> أو وقت آخر حفظ. ولو ضغطت عليها بتحفظ.</p></div></div></section>
<section style="display:block"><h2>هيتبني على تلات مراحل</h2><ol>@ORDERS@</ol>
<p>المرحلة الأولى، ومعاها ترتيب كود RebarX من المرحلة التانية، مش محتاجين النافذة، فيقدروا يبدأوا. الباقي يستنى تجربة الشاشتين وصفحة الخوازيق برسمها.</p></section></div></main>
<footer class="in">الصور من نافذة RebarX نفسها في المعرض، ببيانات تجريبية، والشاشات الجديدة مرسومة فوقها. جدول Excel والمنتج DuctX توضيحيين.</footer>
</body></html>
"""

page = PAGE
for key, value in {
    "HERO": pic("05-unsaved", "نافذة RebarX ومشروع مفتوح فيها"), "STEPS": STEPS, "EXCEL": EXCEL, "AFTER": AFTER, "TROUBLES": TROUBLES,
    "NEWS": pic("05-unsaved", "نافذة RebarX بالزراير الجديدة واسم المشروع وحالة الحفظ"), "OTHER": OTHER, "SMALL": SMALL, "ORDERS": ORDERS,
}.items():
    assert page.count(f"@{key}@") == 1, key
    page = page.replace(f"@{key}@", value)
assert not re.search(r"@[A-Z]+@", page)
assert "—" not in page and "–" not in page
with open(os.path.join(HERE, "index.html"), "w", encoding="utf-8", newline="\n") as f:
    f.write(page)
print(len(page), "characters;", len(used), "pictures in light and dark")
