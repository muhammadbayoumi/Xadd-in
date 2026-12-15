"""Builds the RebarX concept page's six files.

    python -I build.py <repo> <this folder>

- v1.html to v4.html are copied unchanged from the earlier folders, each with its hash pinned. The owner's rule keeps
  every version as it was.
- v5.html is v4 with the owner's comments on it of 2026-12-15, on the artifact: RebarX is one sidebar row whose pages
  stay hidden until an element is chosen («كنت اقصد انهمم لن يظهروا طالما لم يتم اختيار العنصر»); the first page offers
  Choose element, a drop-down list with Pile first («Create the tables ودا هيتغير ويبق choose Element (drop list)»),
  and Recognize this workbook, which finds the element from the workbook's tables («هيتعرف على woorkbook كاملا»); and
  the zone strip joins the plan («اريد اضافة الجزء 11 ضمن الخطة», #310 issuecomment-7746445570). Like v4, it is v1's
  page with a review layer (review-v5.html), and every number the review states is asserted below.
- index.html is shell.html, the version switcher, with v5 first.
"""
import hashlib
import json
import os
import re
import shutil
import sys

REPO, OUT = sys.argv[1], sys.argv[2]
HERE = os.path.dirname(os.path.abspath(__file__))
PAGES = os.path.join(REPO, "docs", "rebarx", "pages")
PINNED = {
    "v1.html": ("2026-12-07-piles-module-concept/index.html",
                "0eac853b5ef1dfcfdf412fac96976197c1d74f3601b0d1d7a2cb33960186f86c"),
    "v2.html": ("2026-12-15-piles-module-concept-v2/v2.html",
                "3a7ca1747d70caa117666b1ede08f22cdc446a4e0ccaf83aff8ef0e1939485b3"),
    "v3.html": ("2026-12-15-piles-module-concept-v3/v3.html",
                "e48fc23ed903c4fb7028b6c869d17d865a2c4753a212d62165a65ba93b2ff404"),
    "v4.html": ("2026-12-15-piles-module-concept-v4/v4.html",
                "d351bb65ca56af6c1ade060861556b8dceb9b6cfb84a4d6a61940965f0a69ee3"),
}


def read(*parts):
    with open(os.path.join(REPO, *parts), encoding="utf-8") as f:
        return f.read()


copies = {}
for name, (path, sha) in PINNED.items():
    with open(os.path.join(PAGES, *path.split("/")), "rb") as f:
        data = f.read().replace(b"\r\n", b"\n")
    assert hashlib.sha256(data).hexdigest() == sha, name + " changed: the owner's rule keeps every version as it was"
    copies[name] = data
    with open(os.path.join(OUT, name), "wb") as f:
        f.write(data)

# the facts the review states, read from the repository
sizes_cs = read("platform", "mbi.window.core", "WindowSizes.cs")
sizes = {k: int(v) for k, v in re.findall(r"public const int (\w+) = (\d+);", sizes_cs)}
assert (sizes["TopRowHeight"], sizes["StatusLineHeight"], sizes["SidebarHiddenUpTo"], sizes["SidePaneNarrowest"]) == \
    (45, 40, 700, 280), sizes
tables_cs = read("modules", "rebarx", "mbi.rebarx.ui", "RebarXTables.cs")
named = dict(re.findall(r'\[PileTables\.(\w+)\] = \("([^"]+)"', tables_cs))
for k, v in {"StockLength": "Stock length", "LapLongitudinal": "Longitudinal lap", "LapSpiral": "Spiral lap",
             "LapRing": "Ring lap", "MinClearSpacing": "Minimum clear spacing", "Diameter": "Diameter",
             "Cover": "Cover", "CageLength": "Cage length", "PileCount": "Pile count", "From": "From", "To": "To"}.items():
    assert named[k] == v, (k, named[k])
assert '[PileTables.CageLength] = ("Cage length", Millimetres)' in tables_cs
model = read("tools", "rebarx", "pile_model.py")
assert "one turn is the exact helix" in model and 'shape="ring", code=None' in model
shell_md = read("docs", "stationx", "design-shell.md")
assert "insert and delete rows" in shell_md

I = "https://github.com/muhammadbayoumi/Xadd-in/issues/"


def src(n, c=None):
    return '<a href="%s%d%s">#%d%s</a>' % (I, n, "#issuecomment-%d" % c if c else "", n, " -%d" % c if c else "")


def blob(path, label=None):
    return '<a href="https://github.com/muhammadbayoumi/Xadd-in/blob/main/%s">%s</a>' % (path, label or path.split("/")[-1])


REVIEW = [
    dict(sel=".a2", st="dev", t="إطار النافذة وأجزاؤه",
         x="الأجزاء كما رُسمت باقية بأسمائها (A وB وC وD وE). تغيّرت مقاساتها في W-S5: الصف العلوي %d بدل 44، وسطر الحالة %d بدل 27، والشريط الجانبي 320 والمضغوط 48 بدل 236 و58، ويختفي الشريط عند %d وأقل." % (sizes["TopRowHeight"], sizes["StatusLineHeight"], sizes["SidebarHiddenUpTo"]),
         s=src(181, 7740804949) + " · " + blob("platform/mbi.window.core/WindowSizes.cs")),
    dict(sel="#dLook", st="dev", t="الشكلان Clay وMint",
         x="الشكلان باقيان، ويختار المستخدم بينهما في Settings. ألوانهما الآن من حزم Oxygen، فاتحة وداكنة، والخط Segoe UI في واجهات WinForms (D9) بدل Poppins وInter. بأي شكل تفتح النافذة أول مرة لم يُقرر.",
         s="oxygen 0025 · 0026 · 0027"),
    dict(sel="#dWidth", st="dev", t="العرض: واسع ومتوسط وضيق",
         x="صار للعرض قاعدة واحدة من W-S5: يختفي الشريط الجانبي عند %d وأقل، ويضيق الجزء الجانبي إلى %d." % (sizes["SidebarHiddenUpTo"], sizes["SidePaneNarrowest"]),
         s=src(181, 7740804949)),
    dict(sel='[data-pg="types"]', st="in", t="RebarX في الشريط الجانبي",
         x="الاسم RebarX (كان Piles في v1). زرها في تبويب Module بجانب StationX، والضغط عليه يفتح النافذة فقط.",
         s=src(310, 7741476173)),
    dict(sel='[data-pg="types"]', first=True, st="new", t="صف واحد حتى يُختار العنصر",
         x="لا تظهر صفحات RebarX تحت صفها (الأنواع، والقفص، والجدول، والرسم، والأخطاء) حتى يُختار العنصر أو يُتعرَّف على الـ workbook. بعدها تظهر كما في v1. قرارك في تعليقك على v4.",
         s="artifact comment, 2026-12-15"),
    dict(sel="#chooseEl", first=True, st="new", t="Choose element: قائمة منسدلة",
         x="حلّ محل «Create the tables». القائمة فيها Pile الآن، وتزيد مع الخطط القادمة. اختيار Pile ينشئ جداوله الستة.",
         s="artifact comment, 2026-12-15 · " + src(310, 7741555038)),
    dict(sel="#recog", first=True, st="new", t="Recognize this workbook",
         x="يقرأ الـ workbook كله، لا شيتًا واحدًا، ويحدد عنصره من جداوله: Pile اليوم من جداول RebarX الستة، وPile cap مثلًا لاحقًا. يجد الجداول بأسمائها (P2). إن نقص بعضها يعرض إنشاء الناقص فقط (#479).",
         s="artifact comment, 2026-12-15 · " + src(310, 7741555038)),
    dict(sel=".empty0", first=True, st="open", t="فعلان في الحالة الفارغة",
         x="تصميم النافذة (الجزء 6c2) يعطي الحالة الفارغة فعلًا واحدًا، والجزء 6e2 يقرر مكان الثاني. طلبك فعلان في الحالة نفسها، فيُعرض على جلسة النافذة.",
         s=src(306, 7741492319)),
    dict(sel=".side .gh", st="not", t="Price analysis وLog وETL في الشريط",
         x="أماكن لوحدات وأدوات أخرى، رُسمت لتملأ الشريط. ليست من خطة RebarX.", s=""),
    dict(sel=".it .n.bad", st="dev", t="عدد الأخطاء على صف Checks",
         x="صار «علامة في نهاية الصف» كما اخترتَ في W-S5.", s=src(181, 7741202976)),
    dict(sel='#acts [data-act="Write schedule"]', pg="cage", st="dev", t="زر Write schedule",
         x="صار «احسب» (Calculate) الفعل الرئيسي في A2: يقرأ الجداول الستة، ويبني الجدول، ويكتب ورقة «RebarX BBS» في مكانها، ويعيد الرسم. اسم الورقة في v1 كان «Piles schedule».",
         s=src(310, 7741555038) + " · " + src(310, 7651189388)),
    dict(sel='#acts [data-act="Export DXF"]', pg="cage", st="not", t="زر Export DXF",
         x="تصدير DXF وCAD وطباعة الرسم بعد مراجعتك، خارج المرحلة الأولى.", s=src(310) + " (Out of scope)"),
    dict(sel=".fields", pg="cage", st="in", t="حقول النوع: القطر والغطاء وطول القفص وعدد الخوازيق",
         x="هي أعمدة جدول RebarX_PileTypes: Diameter وCover وCage length وPile count. تغيّرت الوحدة: طول القفص بالمليمتر في الجدول، وفي v1 بالمتر.",
         s=blob("modules/rebarx/mbi.rebarx.ui/RebarXTables.cs")),
    dict(sel='[data-k="stock"]', pg="cage", st="dev", t="طول السيخ والوصلات الثلاث",
         x="انتقلت إلى جدول RebarX_Settings، صف واحد للمصنف كله لا لكل نوع: Stock length (12000 عند الإنشاء)، وLongitudinal lap وSpiral lap وRing lap فارغة حتى يكتبها المهندس، ومعها Minimum clear spacing (100).",
         s=src(310, 7584260191)),
    dict(sel=".strip", pg="cage", st="in", t="شريط المناطق حسب العمق",
         x="دخل الخطة بكلمتك: «اريد اضافة الجزء 11 ضمن الخطة». هو جزء من R4، في صفحة الإدخال فوق جداول المناطق، ويرسم From وTo من جداول المناطق لكل نوع سيخ على محور عمق واحد. مقاساته وألوانه تُحدَّد مع تصميم R4.",
         s=src(310, 7746445570)),
    dict(sel=".main .tbl", pg="cage", st="dev", t="جداول المناطق: الطول، ومن–إلى، والإضافة والحذف",
         x="المناطق محفوظة في الجداول بـ From وTo، ومفتاحها (Type, From). v1 تكتب الطول وتحسب من–إلى، وهذه الطريقة يمكن أن تبقى في النافذة لأن الجدول يحفظ From وTo منها. الإضافة والحذف في محرر الجدول (TableEditor).",
         s=src(310, 7584260191) + " · " + blob("docs/stationx/design-shell.md")),
    dict(sel=".main .tbl td.n:nth-child(6)", pg="cage", st="not", t="الأعمدة المحسوبة داخل جداول المناطق",
         x="المسافة الصافية، وعدد اللفات، وطول الحلزون، وعدد الأسياخ، والحلقات، وطول القص: ليست في الخطة داخل الإدخال. النتائج مكانها ورقة BBS والرسم. يمكن اقتراحها لـ R4.",
         s=""),
    dict(sel=".main .tbl", pg="cage", st="open", t="الإدخال في الاتجاهين، ومتى",
         x="ما يُكتب في النافذة يُكتب في Excel، وما يُكتب في Excel يظهر في النافذة. هل يدخل المرحلة الأولى أم بعدها: سؤالك المفتوح (SH-2 وSH-4، 25.5 إلى 36 يومًا).",
         s=src(310, 7741759646) + " · " + src(310, 7741555038)),
    dict(sel="#live", pg="cage", st="not", t="إعادة الحساب مع كل تعديل",
         x="الحساب الحي مؤجَّل إلى ما بعد المرحلة الأولى، ويُعرض عليك وقتها. في المرحلة الأولى يحسب زر «احسب».",
         s=src(310) + " (Out of scope)"),
    dict(sel=".main .card:last-child", pg="cage", st="not", t="بطاقة الحديد لكل خازوق",
         x="ليست في الخطة داخل الصفحة. الأوزان في ورقة BBS: حسب القطر وحسب نوع الخازوق.", s=src(310, 7651189388)),
    dict(sel=".main .tbl", pg="types", st="open", t="صفحة أنواع الخوازيق",
         x="جدول RebarX_PileTypes موجود. أما صفحة تعرض الأنواع وتفتح كل نوع، وطريقة الانتقال بين P1 وP2 وP3، فلم تُقرر.", s=""),
    dict(sel=".main .tbl", pg="schedule", st="dev", t="صفحة جدول التسليح",
         x="«قائمة الأسياخ» جزء من محتوى R4. الورقة «RebarX BBS» بالأعمدة المعتادة والوزن، وسلسلة علامات لكل نوع (P1-01)، وكل نوع كامل أو غائب. رمز شكل الحلقة ما زال مفتوحًا كما كان في v1.",
         s=src(310, 7651189388)),
    dict(sel=".sheet", pg="drawing", st="not", t="لوحة DXF وطبقاتها وورق A1",
         x="التصدير والطباعة بعد مراجعتك، خارج المرحلة الأولى.", s=src(310) + " (Out of scope)"),
    dict(sel=".main .find", pg="checks", st="dev", t="صفحة Checks",
         x="صارت قائمة أخطاء بجانب الرسم، وكل خطأ يذكر خليته: الجدول والصف والعمود. للقواعد أرقام ثابتة مثل Z-01. «الخطأ يمنع ما يغذّيه فقط» باقٍ: النوع الذي فيه خطأ لا يُرسم ولا يُكتب.",
         s=src(310) + " (Done 3) · " + src(310, 7690109669)),
    dict(sel=".main .find .btn", pg="checks", st="open", t="زر «Go to …» على كل خطأ",
         x="ماذا يحدث عند الضغط على خطأ لم يُقرر. تحديد خلية في Excel من النافذة يحتاج طبقة التحرير، فالنافذة تذكر الخلية بدلًا من ذلك.",
         s=src(310) + " (Out of scope)"),
    dict(sel="#ptabs", st="dev", t="الجزء الجانبي وتبويباته وسحب عرضه",
         x="الجزء الجانبي 320 بلا سحب (W-S5). تبويب Drawing باقٍ. تبويبا Details وHelp ليسا في الخطة.",
         s=src(181, 7740804949)),
    dict(sel=".drw", tab="drawing", st="dev", t="الرسم الطولي والقطاعات",
         x="قاعدة القطاعات باقية: قطاع حيث يتغير ما يُرى. تغيّر الرسم في R2: نسبة 4 إلى 1 بدل «ليس بمقياس»، والحلزون بخطوته الحقيقية، نصفه الأمامي متصل والخلفي متقطع، والخطوة مكتوبة بجانبه، والحرف خارج الوجهين، والمناسيب والعنوان وملاحظة المقياس.",
         s=src(310, 7690109669) + " · " + src(474)),
    dict(sel=".pbody .note", tab="details", st="in", t="الحلزون الدقيق",
         x="النموذج يحسب اللفة بالحلزون الدقيق √((πd)²+B²)، كما كتبت v1.", s=blob("tools/rebarx/pile_model.py")),
    dict(sel=".status", st="in", t="سطر الحالة",
         x="هو E، تحت الصفحة. ارتفاعه %d." % sizes["StatusLineHeight"], s=src(181, 7740804949)),
    dict(st="open", t="أسماء الجداول حين يأتي عنصر ثانٍ",
         x="كل عنصر قادم يحتاج جداول بأسماء خاصة به حتى يُعرف من الـ workbook. RebarX_Settings مثلًا اسمه لا يذكر العنصر. يُقرر هذا حين يُخطَّط للعنصر الثاني.",
         s=""),
    dict(st="new", t="الجداول الستة في المصنف هي النسخة الوحيدة",
         x="RebarX_Settings وPileTypes والمناطق الثلاثة وPiles. النافذة محرر لها، وExcel طريق ثانٍ للكميات الكبيرة. عناوين الأعمدة كلمات، والوحدات في سطر الوصف.",
         s=src(310, 7584260191) + " · " + src(310, 7741555038)),
    dict(st="new", t="ثلاثة استثناءات اخترتها في W-S5",
         x="هيكل رمادي أثناء التحميل، ومفتاح مرسوم أزرق، وعلامة العدد في نهاية الصف.", s=src(181, 7741202976)),
]
assert len([r for r in REVIEW if r.get("sel")]) == 29

with open(os.path.join(HERE, "review-v5.html"), encoding="utf-8") as f:
    add = f.read()
part = lambda name: add.split("<!--%s-->" % name)[1].split("<!--/%s-->" % name)[0]  # noqa: E731
css, html, js = part("CSS"), part("HTML"), part("JS")
assert js.count("/*REVIEW*/null") == 1
js = js.replace("/*REVIEW*/null", json.dumps(REVIEW, ensure_ascii=False))

v5 = copies["v1.html"].decode("utf-8")
for old, new in [
    ("<title>Piles module concept</title>", "<title>Piles module concept v5, 2026-12-15</title>"),
    ('content="A concept of a pile cage', 'content="Version 5, the first concept with its first open and its review: a concept of a pile cage'),
    ('<button class="it" data-pg="types"><i class="ph"></i><span>Piles</span></button>',
     '<button class="it" data-pg="types"><i class="ph"></i><span>RebarX</span></button>'),
    ("$('#crumb').textContent='Xadd-in / Modules / Piles'", "$('#crumb').textContent='Xadd-in / Modules / RebarX'"),
    ("</style>", css + "</style>"),
    ("<span>· inside mbi-window as drawn on 2026-12-07 · example data, not a project · governs nothing</span>",
     "<span>· v5: v1 with its first open and its review · example data, not a project · governs nothing</span>"),
    ("</main>\n</div>", "</main>\n" + html + "</div>"),
    ("sync();render();layout();say('Ready · '+P[cur].mark+' calculated');\n}",
     "sync();render();layout();say('Ready · '+P[cur].mark+' calculated');\n" + js + "}"),
]:
    assert v5.count(old) == 1, old
    v5 = v5.replace(old, new)
with open(os.path.join(OUT, "v5.html"), "w", encoding="utf-8", newline="\n") as f:
    f.write(v5)
shutil.copyfile(os.path.join(HERE, "shell.html"), os.path.join(OUT, "index.html"))
print("v1 to v4 (unchanged), v5.html, index.html written to", OUT)
