"""Builds the RebarX concept page's twenty-seven files.

    python -I build.py <repo> <this folder>

- v1.html to v25.html are copied unchanged from the earlier folders, each with its hash pinned. The owner's rule keeps
  every version as it was.
- v16.html is v15 with the owner's seven notes of 2026-12-16 and two answers:
  (1) New pile type above the Pile types table, as Add pile;
  (2) Recognize leaves the pages, kept on the first open and as «Recognize again» in the More menu («First open and More
      only (Recommended)»); Calculate moves to the status bar («In the status bar»);
  (3, 5) the head and toe sketch leaves the middle; the right pane's Drawing, on Pile types and Cage, draws every column
      of RebarX_PileTypes with its value;
  (4) one way to remove a row: the same x at the end of every row, in Pile types, Piles and the zone tables;
  (6) every check is a row: what it checks, value against limit, result, what a failure does, and its source; the
      Issues tab names each issue's rule, read from Issues.cs;
  (7) Help on the Cage page takes the pane's whole width.
- v17.html is v16 with the owner's answer on #306 (issuecomment-7749688133), given as a screenshot of Claude's own
  window («كما فى الصورة المرفقة screenshoot من claude»): the move button sits in the side pane's tab row (D1.4), not
  in its title, and opens «Move to»: four positions, Expand (Ctrl+Shift+\\), and Move to new window (G6.1 to G6.3).
  Expand behaves as v15 drew it.
- v18.html is v17 with the owner's answer of 2026-12-16 on where the head and toe values live, «حسب ما تعتمد عليه
  (موصى به)»: embedment into the cap, clear space below its top and toe setback in Preferences, which a type may
  override; Ld, the critical section a and the projection P in Pile types; the cap top in Piles, for each pile; the cap
  soffit and depth derived, in the window only. It changes #344's «احفظ تفصيل الرأس والطرف كأعمدة في PileTypes».
- v19.html is v18 with the owner's answer on #553 (2026-12-16), «mm, as the code»: every typed length (cage, stock
  bar, zone length and its depth range, ring spacing) in mm, as RebarXTables.cs gives it; levels and coordinates stay
  in metres.
- v20.html is v19 with the owner's answer of 2026-12-16 on the Drawing page, «الوضع الحالى يبقى كما هو ويضاف له
  الاختيار الموصى A»: Expand and its Sheet tab stay, and Drawing comes back under Output as the sheet Export DXF writes,
  each part drawn (elevation and sections, bar schedule, bar shapes, notes, title block). It also fixes the owner's
  screenshots of the side pane: the descriptions list's first column took 1,091 px and left the text none, and the
  sketches grew with the pane's width. The lengths v19 missed are in mm too.
- v21.html is v20 with the «window only» tag fixed: its class was `win`, the window's own class, so the tag took the
  window's grid and its 600 px height (the owner's screenshot of 2026-12-16). It is `xtw` now, and the builder asserts
  that no tag uses `win`.
- v22.html is v21 with the owner's request of 2026-12-16: Preferences is named Settings and is the list's last item, under
  neither Input nor Output; its tables are split in three, as the owner proposed: from the code (the project's
  reference, bar mass, the 300 mm least lap, clear spacing), bars (stock and laps, and how bars are cut and placed),
  and project specs (cover and the head and toe values). The Excel table stays RebarX_Preferences, as the code names it.
- v23.html is v22 with the owner's answer of 2026-12-16, «Rename to RebarX_Settings»: the Excel table follows the page's
  name. It replaces #310 issuecomment-7747825971; the code still writes RebarX_Preferences until #569 is built.
- v24.html is v23 brought to the code on main after R3 (#563, #586), from the review on #508 (issuecomment-7765387371),
  with the owner's answer of 2026-12-16 on the Drawing page, «المرحلة 2 (مُوصى به)» (#508 issuecomment-7766973941):
  the BBS in BbsSchedule.cs's columns, with the two mass tables and the summary lines; the Excel strips name the code's
  headers, sheets and tables, with Type in the zone tables; P-05 and P-06 as the code raises them for the example, and V-05
  in the rule catalogue; the toe split's rule filed as #592; coordinates to three decimals; the zone help in mm; the
  Drawing page marked Later (phase 2).
- v25.html is v24 with #600 fixed: a review pin opens the side pane's tab its item names. The pin set the page and the
  tab, then rendered, and the render reset the tab to Drawing because the page had changed (the layer's
  `if(page!==last){last=page;F={};tab='drawing'}`); it now renders the page first, then sets the tab and renders again.
- v26.html is v25 with two changes. (1) P-07 (#592, the owner's answer «طول الخازوق (مُوصى به)», issuecomment-7769602871,
  now in Issues.cs): the Issues tab's split card compares each pile's length, cut-off − toe in mm, not its toe level,
  and lists each length with its piles, the shortest first, one subtype per length. (2) The Drawing page's sheet draws
  the elevation and the sections as the owner settled them on #610 (issuecomments 7771150293 and 7778750994): the
  elevation not to scale (NTS), call-outs on the right with leaders, the chain on the left with ticks, CUT-OFF and TOE
  only, each mark as count, type and size, then mark; a section at every change, 1:20, with the ring, the diameter and
  the cover, call-outs on the right. The sheet's scale reads «NTS · 1:20».
- index.html is shell.html, the version switcher, with v26 first.
"""
import hashlib
import json
import math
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
    "v5.html": ("2026-12-15-piles-module-concept-v5/v5.html",
                "a0c952d48808bf60f4bc0a5c531f58932ba43bbe6c67f0e0608a8f03ec2fade0"),
    "v6.html": ("2026-12-15-piles-module-concept-v6/v6.html",
                "1231456af6bcadeab4a4c3f9c3042de2e03174c20c19c2d75f1a76a88ca7ec76"),
    "v7.html": ("2026-12-15-piles-module-concept-v7/v7.html",
                "0691b4bab27f6da0f745cdb3e2deb64ecad544ba8d07b379ab60f9272a155756"),
    "v8.html": ("2026-12-15-piles-module-concept-v8/v8.html",
                "5402231919231ab84dc34d3498b20e532de76669f2057ca644fec412786870d1"),
    "v9.html": ("2026-12-15-piles-module-concept-v9/v9.html",
                "22af7970995ff7b1460964182cbc5f0ff0e582b60557581bc7aeaae867b83435"),
    "v10.html": ("2026-12-15-piles-module-concept-v10/v10.html",
                 "eaf95a43b4a50cbd469c6e0b9784e1889d971a9b3081e21fac4e2c819cb49623"),
    "v11.html": ("2026-12-15-piles-module-concept-v11/v11.html",
                 "ccb6bf9d9329b35954fd48573889f0e62d3e247186d0c9c8831fd65e21160ea2"),
    "v12.html": ("2026-12-15-piles-module-concept-v12/v12.html",
                 "02f67ac8338db2b6dda3af1e687ba9c4a87f1f3ad8705bce7eca524c715ba6f0"),
    "v13.html": ("2026-12-15-piles-module-concept-v13/v13.html",
                 "da0fe4b332ca04f3b640285a0b3d431116219cd2a8c1f87ad89ddfd3ea63a7a4"),
    "v14.html": ("2026-12-15-piles-module-concept-v14/v14.html",
                 "c331074ba9b0af437e25c015177c6c56ce3e3f6f78b7655c7c92f76769641513"),
    "v15.html": ("2026-12-15-piles-module-concept-v15/v15.html",
                 "11c1ea5828114d5d189b50cbf29b349a596eadc7a8b3c85f50c7e170129f4c34"),
    "v25.html": ("2026-12-16-piles-module-concept-v25/v25.html",
                 "e398896b26cbf6c1c59227a4dd65fc847065f8798c7cb9ecbd3eb84b5908d8b1"),
    "v24.html": ("2026-12-16-piles-module-concept-v24/v24.html",
                 "7c76c3a6d5a28b89afb7e4da7b1308caafbc0c4c8f4bdf59f0216f52075f7821"),
    "v23.html": ("2026-12-16-piles-module-concept-v23/v23.html",
                 "8c8c5ae7dd96ceb2d4d20b35842b02e528002304221070b448a6ee26818b036b"),
    "v22.html": ("2026-12-16-piles-module-concept-v22/v22.html",
                 "ea3b1df3dbbb4262a0e486336e78cdd52cf49b1d684df563f31547ff1c4b708c"),
    "v21.html": ("2026-12-16-piles-module-concept-v21/v21.html",
                 "4c87ec7646305679f7afa68a1f6d63f3f76efc1da3f98b32d2356344f59e6fc8"),
    "v20.html": ("2026-12-16-piles-module-concept-v20/v20.html",
                 "71e4e5c64413343d895497251a281888e2ee9e4f8990557a64c794d911f615c7"),
    "v19.html": ("2026-12-16-piles-module-concept-v19/v19.html",
                 "17ce554b556fcec0884040bc16b10d8250b47b3ffe397d65747dd2f9896e4cbf"),
    "v18.html": ("2026-12-16-piles-module-concept-v18/v18.html",
                 "0d6ddae6741167af1aab74c6dfe2dfb2aabe47f132a113b53972b39cc49bb78d"),
    "v17.html": ("2026-12-16-piles-module-concept-v17/v17.html",
                 "ccef5030ddf45b17b99428ac3058b4f38546e1fa8185838b9a5f0b5efef2f29f"),
    "v16.html": ("2026-12-16-piles-module-concept-v16/v16.html",
                 "11136547511ed25fd73df167154fd31b67afee68fb9037f74ae13019c70b068b"),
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
ISSUES_CS_V22 = read("modules", "rebarx", "mbi.rebarx.core", "Issues.cs")
sizes_cs = read("platform", "mbi.window.core", "WindowSizes.cs")
sizes = {k: int(v) for k, v in re.findall(r"public const int (\w+) = (\d+);", sizes_cs)}
assert (sizes["TopRowHeight"], sizes["StatusLineHeight"], sizes["SidebarHiddenUpTo"], sizes["SidePaneNarrowest"]) == \
    (45, 40, 700, 280), sizes
tables_cs = read("modules", "rebarx", "mbi.rebarx.ui", "RebarXTables.cs")
named = dict(re.findall(r'\[PileTables\.(\w+)\] = \("([^"]+)"', tables_cs))
for k, v in {"StockLength": "Stock length", "LapLongitudinal": "Longitudinal lap", "LapSpiral": "Spiral lap",
             "LapRing": "Ring lap", "MinClearSpacing": "Minimum clear spacing", "Diameter": "Diameter",
             "Cover": "Cover", "CageLength": "Cage length", "PileCount": "Pile count"}.items():
    assert named[k] == v, (k, named[k])
# v19: every typed length in mm, every level and coordinate in metres (#553)
for core, unit in (("StockLength", "Millimetres"), ("CageLength", "Millimetres"), ("Pitch", "Millimetres"),
                   ("Spacing", "Millimetres"), ("CutOff", "Metres"), ("Toe", "Metres"), ("X", "Metres")):
    assert re.search(r"\[PileTables\.%s\] = \(\"[^\"]+\", %s\)" % (core, unit), tables_cs), core
# v18: since R1b (#512) a zone types its Length, keyed by Type and No.; From and To are derived
assert '[Zone] = ("No.", null)' in tables_cs and '[Length] = ("Length", Millimetres)' in tables_cs and "PileTables.From]" not in tables_cs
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
    dict(sel="#v15split", pg="cage", tab="issues", st="new", t="P-07: تقسيم النوع حسب طول الخازوق",
         x="تحذير التقسيم يقارن الآن طول كل خازوق (Cut-off − Toe بالمليمتر) لا منسوب الطرف، كما أجبت: P2 فيه A-03 بطول 12,000 مم وB-01 بطول 13,000 مم، فيُقترح P2a وP2b، نوع لكل طول. القاعدة P-07 في الكود الآن.",
         s=src(592, 7769602871) + " · " + blob("modules/rebarx/mbi.rebarx.core/Issues.cs")),
    dict(sel="#v20sheet", pg="drawing", st="new", t="الواجهة والقطاعات كما اتفقنا في #610",
         x="لوحة الرسم ترسم الواجهة بلا مقياس (NTS) والقطاعات 1:20، كما أجبت في الخطوتين الثانية والثالثة: النصوص يمينًا بخطوط إشارة، وسلسلة الأبعاد يسارًا بشرطات، وCUT-OFF وTOE فقط، وكل علامة بالعدد والقطر ثم العلامة؛ وقطاع عند كل تغيّر، بالحلقة والقطر والغطاء.",
         s=src(610, 7771150293) + " · " + src(610, 7778750994)),
    dict(st="new", t="كل علامة تفتح التبويب الذي تذكره",
         x="العلامات التي تشير إلى Issues أو Help كانت تفتح الصفحة وتترك الجزء الجانبي على Drawing، لأن تغيير الصفحة يعيد التبويب إلى Drawing. صارت تفتح الصفحة ثم التبويب.",
         s=src(600)),
    dict(sel="#v24bbs", pg="schedule", st="new", t="جدول BBS كما يكتبه الكود",
         x="الورقة RebarX BBS كما في RebarXBbs.cs: الختم، ثم الملخص (سطوره هي الـ issues نفسها)، ثم الجدول بأعمدة BbsSchedule.cs بالترتيب الذي اخترتَه: Member أولًا، وMass بدل Weight، وC بخانتين، ثم جدولا الكتلة RebarX_MassBySize وRebarX_MassByType.",
         s=src(310, 7651189388) + " · " + blob("modules/rebarx/mbi.rebarx.ui/Results/BbsSchedule.cs") + " · " + blob("modules/rebarx/mbi.rebarx.ui/Results/BbsMasses.cs")),
    dict(sel="#v24issues", pg="cage", tab="issues", st="new", t="P-05 وP-06 كما يرفعهما الكود",
         x="مثال الصفحة يرفع في الكود تحذيرين لم تُظهرهما v23: قفص P2 بطول 14000 مم أطول من المسافة بين Cut-off وToe في A-03 وB-01، والعدد المكتوب لكل نوع غير عدد صفوفه في Piles. وتحذير اختلاف منسوب الطرف ليس له قاعدة في الكود بعد: #592.",
         s=blob("modules/rebarx/mbi.rebarx.core/Issues.cs") + " · " + src(592)),
    dict(sel="#x13v12typed h3", pg="types", tab="help", st="new", t="أسماء أعمدة Excel كما في الكود",
         x="Type وDiameter وCover وCage length وPile count، وفي جداول المناطق Type وNo. وLength ثم Count وBar، أو Bar وPitch، أو Bar وSpacing، والمفتاح (Type, No.). الوحدة في سطر الوصف لا في العنوان. وفوق كل شريط اسم الورقة والجدول.",
         s=blob("modules/rebarx/mbi.rebarx.ui/RebarXTables.cs")),
    dict(sel="#v24later", pg="drawing", st="new", t="Drawing وExport DXF في المرحلة 2",
         x="بإجابتك (2026-12-16): «المرحلة 2 (مُوصى به)». تبقى الصفحة وعليها Later (phase 2). حد R4 الأدنى رسم النافذة والـ BBS والـ issues كما بُنيت.",
         s=src(508, 7766973941)),
    dict(st="new", t="الإحداثيات بثلاث خانات، وأطوال المناطق بالمليمتر في الشرح",
         x="الإحداثيات 0.000 كما في الكود. وشرح المناطق وتلميحات Excel كانت تقول Length (m) وSpacing (m) وFrom–to (m)، وصارت بالمليمتر كما أجبت في #553.",
         s=blob("modules/rebarx/mbi.rebarx.ui/RebarXTables.cs") + " · " + src(553)),
    dict(st="in", t="حدود القيم في الكود",
         x="يرفض الكود: طول السيخ خارج 1000–30000 مم، والوصلة فوق 200 Ø، والمسافة الدنيا فوق 1000 مم، والغطاء فوق 500 مم، والقطر خارج 4–60 مم، والخطوة فوق 2000 مم، والعدد فوق 1000، والمناسيب خارج −1000..10000 م.",
         s=blob("modules/rebarx/mbi.rebarx.core/PileScheduleBuilder.cs")),
    dict(sel="#main .tchip code", pg="settings", st="new", t="الجدول RebarX_Settings",
         x="بإجابتك (2026-12-16): «Rename to RebarX_Settings». الجدول يتبع اسم الصفحة، ويحل محل قرار 2026-12-15 («Preferences»). وبناها الكود في #570.",
         s=src(310, 7761283160) + " · " + src(570)),
    dict(sel="#v22code", pg="settings", st="new", t="Settings بثلاثة أقسام",
         x="بطلبك (2026-12-16): Preferences اسمها Settings، وهي آخر القائمة لا تحت Input ولا Output. وجداولها ثلاثة أقسام كما اقترحتَ: من الكود، والأسياخ، ومواصفات المشروع. والجدول في Excel بقي RebarX_Preferences كما في الكود.",
         s="the owner's request, 2026-12-16 · " + src(310, 7747825971)),
    dict(sel="#v20sheet", pg="drawing", st="new", t="صفحة Drawing تحت Output",
         x="بإجابتك (2026-12-16): «الوضع الحالى يبقى كما هو ويضاف له الاختيار الموصى A». يبقى Expand وتبويب Sheet، وتعود Drawing تحت Output: اللوحة التي يكتبها Export DXF، في كل خانة رسمها: الواجهة بالقطاعات، وجدول الأسياخ، وأشكالها، والملاحظات، والـ title block.",
         s="the owner's answer, 2026-12-16"),
    dict(sel='input[data-k="cage"]', pg="cage", st="new", t="الأطوال بالمليمتر",
         x="بإجابتك على #553: «mm, as the code». طول القفص وطول السيخ وطول كل منطقة ومداها ومسافة الكانات بالمليمتر، كما في RebarXTables.cs. والمناسيب والإحداثيات بالمتر.",
         s="the owner's answer, #553 · " + blob("modules/rebarx/mbi.rebarx.ui/RebarXTables.cs")),
    dict(sel="#v18where", pg="cage", st="new", t="كل قيمة للرأس والطرف حيث تتغير",
         x="بإجابتك (2026-12-16): «حسب ما تعتمد عليه (موصى به)». الدخول في الـ cap والفراغ تحت سطحه ومسافة طرف السيخ في Preferences، ويغيّرها النوع كالغطاء. Ld وa وP في Pile types. منسوب سطح الـ cap في Piles لكل خازوق. أسفل الـ cap وعمقه محسوبان في النافذة فقط. فصار هذا الجدول يقول أين تُكتب كل قيمة بدل أن يكررها. ويغيّر قرار #344 «احفظ تفصيل الرأس والطرف كأعمدة في PileTypes».",
         s="the owner's answer, 2026-12-16 · " + src(344)),
    dict(sel="#v16newtype", pg="types", st="new", t="New pile type فوق الجدول",
         x="ملاحظتك 1: كزر Add pile فوق جدول Piles. وكان في أعلى الصفحة بجانب Recognize وCalculate.",
         s="the owner's note, 2026-12-16"),
    dict(sel="#v16hs svg", pg="types", tab="drawing", st="new", t="كل أعمدة RebarX_PileTypes في الرسم",
         x="ملاحظتاك 3 و5: الرسم كان في الوسط، ومكانه اليمين، وكان ينقصه أعمدة. صار يرسم القطر والغطاء وطول القفص، والأعمدة السبعة: عمق الـ cap، والدخول فيه، والفراغ تحت سطحه، وLd، والقطاع الحرج a، والبروز P، ومسافة طرف السيخ عن الـ Toe. ومعها Cut-off وToe من Piles، ومنسوبا الـ cap المحسوبان. النوع الذي بلا تفصيل رأس يظهر Cage only.",
         s="the owner's notes, 2026-12-16 · " + src(344)),
    dict(sel='[data-v16del="0"]', pg="types", st="new", t="حذف واحد لكل الجداول",
         x="ملاحظتك 4: زر × بالأيقونة نفسها في آخر كل صف، في Pile types وPiles وجداول المناطق. يُعطَّل حيث يمنعه قيد: آخر منطقة أسياخ طولية أو حلزون (Z-02؛ ويجوز ألا يكون للكانات منطقة)، أو آخر نوع. وحذف نوع له خوازيق يقول كم خازوقًا صار بلا نوع (V-04).",
         s="the owner's note, 2026-12-16 · " + blob("modules/rebarx/mbi.rebarx.core/Issues.cs")),
    dict(sel=".pbody .ct", pg="cage", tab="issues", st="new", t="كل فحص بقاعدته وأثره ومصدره",
         x="ملاحظتك 6: كل مشكلة صف فيه رقم القاعدة كما في الكود (Z-01، S-01…)، وما وجدته، وما تفحصه القاعدة، وأثرها إن بقيت (Error يوقف المخرجات التي يغذيها، وWarning يُبلَّغ وتُصنع المخرجات)، ومصدرها. نصوص القواعد مقروءة من Issues.cs.",
         s=blob("modules/rebarx/mbi.rebarx.core/Issues.cs")),
    dict(sel="#v17mv", pg="cage", st="new", t="⤢ في صف التبويبات",
         x="بقرارك على #306: «كما فى الصورة المرفقة screenshoot من claude». ⤢ في صف التبويبات (D1.4) لا في عنوان اللوحة، ويفتح «Move to»: أربعة أماكن، وExpand باختصار Ctrl+Shift+\\، وMove to new window. Expand كما في v15: اللوحة تأخذ النافذة ومعها تبويب Sheet، والضغط ثانيةً يعيد الأجزاء الثلاثة. نطاق الأماكن الأربعة والنافذة الجديدة يُعرض عليك قبل بناء W-S6 part 4.",
         s=src(306, 7749688133)),
    dict(sel="#v15types", pg="cage", st="new", t="Cage واحد ومُختار نوع",
         x="اقتراحي 5: بند Cage واحد في التنقل لكل الأنواع، والنوع يُختار في أعلى الصفحة. فلا يكبر التنقل حين تكثر الأنواع.",
         s="this session's suggestion 5, approved 2026-12-15"),
    dict(sel="#v15zt", pg="cage", st="new", t="جداول المناطق تبويبات",
         x="اقتراحي 5: Longitudinal وSpiral وRings تبويبات بدل ثلاثة جداول مكدّسة. التبويب المختار هو ما يُضاء في رسم القفص، وشريط المناطق فوقها يبقى يُري الثلاثة معًا.",
         s="this session's suggestion 5, approved 2026-12-15"),
    dict(sel="#v14col", pg="cage", tab="help", st="new", t="الوصف يتبع العمود المختار",
         x="اقتراحي 1: الوسط للجداول وحدها، والشرح في Help باليمين. اضغط عنوان عمود أو خلية في الوسط، فيعرض Help اسم العمود ووصفه وتلميحه في Excel، وتحتها رسم الجدول ووصف كل أعمدته. كانت صفحة Cage في v13 نحو 18 شاشة طولًا.",
         s="this session's suggestion 1, approved 2026-12-15"),
    dict(sel="#v14plan", pg="piles", tab="drawing", st="new", t="مسقط الموقع في Piles",
         x="اقتراحي 2: لكل صفحة رسمها في Drawing. في Piles مسقط بكل الخوازيق من Easting وNorthing؛ اضغط خازوقًا فيُختار صفه، ويعرض Details مسقطه ومقطعه.",
         s="this session's suggestion 2, approved 2026-12-15"),
    dict(sel="#v14zones", pg="cage", tab="drawing", st="new", t="التحديد متبادل مع الرسم",
         x="اقتراحي 3: المنطقة المختارة في الجدول مضاءة في رسم القفص، والضغط على منطقة في الرسم يختار صفها ويفتح أرقامها.",
         s="this session's suggestion 3, approved 2026-12-15"),
    dict(sel='.ib[aria-label="More"]', pg="piles", st="new", t="Recognize again في ⋯ More",
         x="بإجابتك (2026-12-16): «First open and ⋯ More only». تصل إلى الصفحات بـ Create أو Recognize، فلا حاجة له فيها. يبقى في أول فتح، وفي ⋯ More باسم «Recognize again» لمّا يتغير الـ workbook من خارج النافذة.",
         s=src(508)),
    dict(sel="#x13v12zspirald", pg="cage", tab="help", st="new", t="التلميح في Excel",
         x="بقرارك على #508: «In the window, with a tooltip in Excel». الوصف الكامل والرسم في النافذة، ولكل عمود يُكتب تلميح في Excel (رسالة الإدخال التي تظهر عند اختيار الخلية)، من الوصف نفسه. عنوانه حتى 32 حرفًا ونصه حتى 255، وهما حدّا Excel لرسالة الإدخال، والـ builder يفحصهما.",
         s=src(508)),
    dict(sel="#v12zspirald .xt.win", pg="cage", tab="help", st="new", t="المحسوب في النافذة فقط",
         x="بقرارك على #508: «In the window only». كل عمود محسوب (مائل) عليه «window only»: يحسبه Calculate ويظهر في النافذة، وليس عمودًا في Excel. وكل عمود يُكتب عليه «Excel».",
         s=src(508)),
    dict(sel="#v11add", pg="piles", st="new", t="جدول Piles ظاهر من جديد",
         x="في v11 انضغط مربع الجدول حتى سطر عناوينه لأن الرسم تحته طويل، فاختفت الصفوف. السبب أن منطقة الصفحة عمود مرن يضغط ما فيه؛ v12 تمنع ذلك لكل ما في الصفحة.",
         s="artifact comment, 2026-12-15"),
    dict(sel="#v12pref", pg="settings", tab="drawing", st="new", t="رسم ووصف Preferences",
         x="خط سيخ بطول السيخ والوصلة بالـ Ø، ومقطع قفص بأقل مسافة صافية والغطاء. وتحته وصف كل قيمة وكل خيار، مأخوذ من شرحها في الكود (Inputs.cs).",
         s=blob("modules/rebarx/mbi.rebarx.core/Inputs.cs")),
    dict(sel="#v12type", pg="types", tab="drawing", st="new", t="رسم ووصف Pile types",
         x="مقطع النوع المفتوح بقطره وغطائه، وارتفاع قفصه، وتحته وصف كل عمود: ما يُكتب، وما يُورث، وما يُحسب.",
         s="artifact comment, 2026-12-15"),
    dict(sel="#v12zspiral", pg="cage", tab="help", st="new", t="رسم ووصف جداول المناطق",
         x="تحت كل جدول مناطق رسم للمناطق على عمق القفص بأرقامها: الأسياخ الطولية، وخطوة الحلزون، ومسافات الكانات. وتحته وصف كل عمود، وأيها يُكتب وأيها يُحسب.",
         s="artifact comment, 2026-12-15"),
    dict(sel="#v11add", pg="piles", st="new", t="إضافة صفوف Piles وحذفها",
         x="بتعليقك: زر Add pile، وصف «*» في آخر الجدول، و× لكل صف، كما يفعل محرر الجداول في تصميم النافذة (TableEditor: إضافة الصفوف وحذفها). الإضافة والحذف يغيّران العدد المعدود في Pile types مباشرة.",
         s="artifact comment, 2026-12-15 · " + blob("docs/stationx/design-shell.md")),
    dict(sel="#v11sk", pg="piles", tab="details", st="new", t="رسم يشرح كل عمود",
         x="مسقط يبيّن Easting وNorthing، ومقطع يبيّن Cut-off وToe على منسوب المشروع، للخازوق المختار في الجدول. وتحته وصف كل عمود، وهل هو مطلوب أم اختياري كما في الكود.",
         s="artifact comment, 2026-12-15 · " + blob("modules/rebarx/mbi.rebarx.ui/RebarXTables.cs")),
    dict(sel='#side .ch[data-pg="settings"]', pg="settings", st="new", t="الاسم: Preferences",
         x="اخترتَه بعد مقارنة البرامج: Revit وTekla يقولان Settings، وSDS2 يقول Job Settings، وCSI (ETABS وSAP2000) يقول Preferences للقيم العامة وOverwrites لكل عنصر. الجدول يتبع الاسم: RebarX_Preferences. في الكود ما زال RebarX_Settings حتى تُبنى إعادة التسمية مع الغطاء والعدد.",
         s=src(310)),
    dict(sel="#levels", st="new", t="المستويات الأربعة",
         x="المشروع، ونوع الخازوق، وداخل الخازوق (المناطق)، وكل خازوق. القيمة في أعلى مستوى تصلح له، والأدنى يكتب ما يختلف. الموروث رمادي بسهم، والمحسوب مائل.",
         s=src(310, 7747486697)),
    dict(sel="#v9cover", pg="settings", st="new", t="الغطاء قيمة للمشروع",
         x="«المشروع، ويغيّره النوع». في Preferences مرة واحدة، والنوع يغيّره في صفحة Cage إن اختلف. يمسّ جدولَي R1، وموعد بنائه يُقرَّر مع الخطة.",
         s=src(310, 7747486697)),
    dict(sel="#v9count", pg="types", st="new", t="عدد الخوازيق من Piles",
         x="«من Piles إن وُجدت صفوف». الصفوف في المثال جزئية، فيظهر الفرق عن العدد المكتوب. وبلا صفوف يبقى العدد المكتوب (#231 -7516569156).",
         s=src(310, 7747486697)),
    dict(sel="#v15split", pg="cage", tab="issues", st="new", t="مناسيب مختلفة داخل النوع",
         x="بكلماتك: «ينبه ويترك الخيار للمستخدم ام ان يقسم او يقترح على المستخدم التقسيم التلقائى». تنبيه، ثم يقسّم المستخدم بنفسه أو يقبل P2a وP2b. لا يتغير شيء بغير اختياره.",
         s=src(310, 7747486697)),
    dict(sel="[data-copyz]", pg="cage", st="open", t="«من» تلقائيًا، ونسخ المناطق",
         x="«من–إلى» محسوبة من أطوال المناطق منذ v1. وزر «Copy zones from…» ينسخ مناطق نوع آخر. الاثنان مقترحان لم تُجب عنهما.",
         s=src(310, 7747486697)),
    dict(sel="#v8cols", pg="types", st="not", t="تفصيل الرأس والطرف: سبعة أعمدة في PileTypes",
         x="بقرارك: «احفظ تفصيل الرأس والطرف كأعمدة في PileTypes». عمق الـ cap، والدخول فيه، والفراغ تحت سطحه، وLd، والقطاع الحرج a، والبروز P، ومسافة طرف السيخ عن الـ Toe. قيمة واحدة لكل نوع، واختيارية: الفارغ Cage only. من الدراسة #344، ولم تدخل R2 إلى R5.",
         s=src(344, 7747280427)),
    dict(sel="#v16hs .ct", pg="cage", tab="drawing", st="not", t="فحص الإرساء وأثره على الكميات",
         x="Ld المطلوب ≤ P − a ≤ المتاح − a. مثال D1: البروز 900 يأخذ طول الخط من 11,925 إلى 12,825، فيصير السيخ قطعتين بوصلة، ويزيد 25.2 م و62.15 كجم للمجموعة. لو فشل الفحص يُحجز التفصيل خارج الإجمالي.",
         s=src(344)),
    dict(sel="#v7ref", pg="settings", st="not", t="المرجع لكل مشروع، ومعادلة الوزن",
         x="اختيارك في #344: المرجع يُختار لكل مشروع، وACI 318-19 مثال الآن. ووزن السيخ بمعادلته μ = ρπd²/4 بدل d²/162 الموجودة اليوم.",
         s=src(344)),
    dict(sel="#main .srcl", pg="settings", st="not", t="مصدر بجانب كل خيار",
         x="سطر رمادي بجانب كل خيار يذكر مصدره، والسهم يفتح نص الفقرة. المكتوب هنا قرارات #231 التي اختارت كل خيار، وACI 318-19 §25.7.3.4 للفات الطرفية في الحلزون. الدراسة تمنع اختراع فقرة.",
         s=src(344)),
    dict(sel="#v7cage", pg="schedule", st="not", t="Cage only",
         x="حين لا يوجد تفصيل للرأس والطرف، يُعلَّم الجدول «Cage only» ويبقى فحص الرأس Not checked. هذا ما يفعله RebarX اليوم دون أن يقوله.",
         s=src(344)),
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
    dict(sel='#side .ch[data-pg="settings"]', pg="settings", st="in", t="صفحة Preferences",
         x="جدول RebarX_Settings موجود منذ R1، صف واحد بأرقام المشروع: طول السيخ 12000، والوصلات فارغة حتى يكتبها المهندس، وأقل مسافة صافية 100، وست خيارات. لم تكن له صفحة في v1 إلى v5.",
         s=src(310, 7584260191)),
    dict(sel='#side .ch[data-pg="piles"]', pg="piles", st="in", t="صفحة Piles",
         x="جدول RebarX_Piles موجود منذ R1، صف لكل خازوق: Pile وType وEasting وNorthing وCut-off وToe. لم تكن له صفحة في v1 إلى v5.",
         s=src(310, 7584260191)),
    dict(sel="#main .tchip", pg="settings", st="new", t="كل صفحة تذكر جدولها",
         x="Input تكتب في جداول RebarX، وOutput تخرج من Calculate. الترتيب في الشريط: Preferences ثم Pile types ثم Cage ثم Piles، ثم Bar schedule وDrawing وChecks. اقتراح يحتاج كلمتك.",
         s="artifact comment, 2026-12-15"),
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
    dict(sel="#ptabs [data-tab=issues] .n", pg="cage", st="dev", t="عدد الأخطاء على تبويب Issues",
         x="صار «علامة في نهاية الصف» كما اخترتَ في W-S5.", s=src(181, 7741202976)),
    dict(sel="#v16calc", pg="cage", st="new", t="Calculate في شريط الحالة",
         x="بإجابتك (2026-12-16): «In the status bar». النافذة تعيد الحساب مع كل تعديل؛ Calculate يكتب ورقة «RebarX BBS» والمشكلات في الـ workbook. يظهر في كل صفحة وكل عرض: «Calculate · inputs changed» حين تتغير المدخلات، و«RebarX BBS written» بعد الكتابة. حلّ محل Write schedule.",
         s=src(310, 7741555038) + " · " + src(310, 7651189388)),
    dict(sel="#v15dxf", pg="cage", tab="sheet", st="not", t="زر Export DXF",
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
    dict(sel=".pbody .sheet", pg="cage", tab="sheet", st="not", t="لوحة DXF وطبقاتها وورق A1",
         x="التصدير والطباعة بعد مراجعتك، خارج المرحلة الأولى.", s=src(310) + " (Out of scope)"),
    dict(sel=".pbody .find", pg="cage", tab="issues", st="dev", t="صفحة Checks",
         x="صارت قائمة أخطاء بجانب الرسم، وكل خطأ يذكر خليته: الجدول والصف والعمود. للقواعد أرقام ثابتة مثل Z-01. «الخطأ يمنع ما يغذّيه فقط» باقٍ: النوع الذي فيه خطأ لا يُرسم ولا يُكتب.",
         s=src(310) + " (Done 3) · " + src(310, 7690109669)),
    dict(sel=".pbody .find .btn", pg="cage", tab="issues", st="open", t="زر «Go to …» على كل خطأ",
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
assert len([r for r in REVIEW if r.get("sel")]) == 73

# Study #344's example D1 (model.js at a581a2b): its inputs, and what its detail() derives from them.
D1 = dict(type="P1", cut=-2.5, toe=-14.5, depth=1200, embed=100, clear=100, setback=75, ld=900, projection=900,
          critical=0, dia=20, qty=12, stock=12000, lap=1200, density=7850, ref="ACI 318-19",
          src=["#231 -7517656844, decision 1", "#231 -7517656844, decision 2", "#231 -7517656844, decision 3",
               "#231 -7550283817, decision 2", "#231 -7550283817, decision 5",
               "#231 -7550283817, decision 6 · ACI 318-19 §25.7.3.4"])
assert len(D1["src"]) == 6  # the six options, in OPTIONS order below


def cut_sum(run, stock, lap):  # model.js cuts(): the pieces' total length, laps included
    n = 1 if run <= stock else -(-(run - lap) // (stock - lap))
    return run + (n - 1) * lap


shaft = round((D1["cut"] - D1["toe"]) * 1000)
room = D1["depth"] - D1["embed"] - D1["clear"]
body = shaft - D1["setback"]
run = body + D1["projection"]
cap_bottom = D1["cut"] - D1["embed"] / 1000
before, after = cut_sum(body, D1["stock"], D1["lap"]), cut_sum(run, D1["stock"], D1["lap"])
rate = D1["density"] * math.pi / 4 * (D1["dia"] / 1000) ** 2
dm = (after - before) * D1["qty"] / 1000
D1["r"] = dict(capBottom=cap_bottom, capTop=cap_bottom + D1["depth"] / 1000, provided=D1["projection"] - D1["critical"],
               available=room - D1["critical"], body=body, run=run, before=before, after=after,
               held=D1["projection"] - D1["critical"] < D1["ld"] or room < D1["projection"],
               dm="%.1f" % dm, dkg="%.2f" % (dm * rate))
# #344's body: "takes each run from 11,925 to 12,825 mm ... each line needs 14,025 mm ... 25.2 m and 62.15 kg"
assert (body, run, after, D1["r"]["dm"], D1["r"]["dkg"]) == (11925, 12825, 14025, "25.2", "62.15"), D1["r"]
assert not D1["r"]["held"] and D1["r"]["available"] == 1000

# The six tables as RebarXTables.cs and Inputs.cs hold them: every header, unit, option and default the page draws.
TABLES_CS = read(REPO, "modules/rebarx/mbi.rebarx.ui/RebarXTables.cs")
INPUTS_CS = read(REPO, "modules/rebarx/mbi.rebarx.core/Inputs.cs")
for h, u in [("Stock length", "Millimetres"), ("Longitudinal lap", "BarDiameters"), ("Spiral lap", "BarDiameters"),
             ("Ring lap", "BarDiameters"), ("Minimum clear spacing", "Millimetres"), ("Pile", "null"),
             ("Type", "null"), ("Easting", "Metres"), ("Northing", "Metres"), ("Cut-off", "Metres"), ("Toe", "Metres")]:
    assert '("%s", %s)' % (h, u) in TABLES_CS, h
assert "DefaultStockLength = 12000;" in INPUTS_CS and "DefaultMinClearSpacing = 100;" in INPUTS_CS
OPTIONS = ["SizeChangeLapBar", "SizeChangeLapPosition", "AddedBarsStart", "LapClearSpacing", "RingDistribution",
           "SpiralEndTurns"]
words = lambda n: re.sub(r"(?<!^)([A-Z])", lambda m: " " + m.group(1).lower(), n)  # noqa: E731  RebarXTables.Words
options = []
for o in OPTIONS:
    assert "Option<%s>(PileTables.%s)" % (o, o) in TABLES_CS, o
    body = INPUTS_CS.split("public enum %s\n" % o)[1].split("}")[0]
    names = sorted(re.findall(r"(\w+) = (\d+),", body), key=lambda m: int(m[1]))
    options.append(dict(h=words(o), choices=[words(n) for n, _ in names]))
assert options[4]["choices"] == ["From top with bottom ring", "Even with both ends", "From top"]
assert "Mark(PileTables.Pile),\n                Mark(PileTables.Type),\n                Number(PileTables.X" in TABLES_CS.replace("\r\n", "\n")
assert 'Coordinate = "0.000"' in TABLES_CS  # v24
TABLES = dict(
    settings=dict(desc="The project's values, one row. A pile type takes its Cover unless it gives its own.", options=options, numbers=[
        dict(h="Stock length", v="12000", u="mm"), dict(h="Longitudinal lap", v="60", u="Ø"),
        dict(h="Spiral lap", v="60", u="Ø"), dict(h="Ring lap", v="60", u="Ø"),
        dict(h="Minimum clear spacing", v="100", u="mm")]),
    piles=dict(desc="One row for each pile. Each row is one pile of its type: a type with rows here is counted from them, and one with none takes its Pile count.",
               headers=["Pile", "Type", "Easting", "Northing", "Cut-off", "Toe", "Cap top"],
               rows=[["A-01", "P1", "512 340.200", "2 731 118.450", "-2.50", "-20.50", "-1.40"],
                     ["A-02", "P1", "512 343.800", "2 731 118.450", "-2.50", "-20.50", "-1.40"],
                     ["A-03", "P2", "512 347.400", "2 731 118.450", "-2.50", "-14.50", "-1.40"],
                     ["B-01", "P2", "512 340.200", "2 731 122.050", "-2.50", "-15.50", "-1.40"],
                     ["B-02", "P3", "512 343.800", "2 731 122.050", "-3.00", "-25.00", "-1.90"]],
               total="A type with rows here is counted from them (R1b, #512); the coordinates place each pile on the drawing's plan."),
)
# v18: the description lines as R1b (#512) writes them
assert ('"The project\'s values, one row. A pile type takes its " + Header(PileTables.Cover)' in TABLES_CS
        and '"One row for each pile. Each row is one pile of its type: a type with rows here is counted from them, and one with none takes its "' in TABLES_CS
        and "+ Header(PileTables.PileCount)" in TABLES_CS)

with open(os.path.join(HERE, "review-v26.html"), encoding="utf-8") as f:
    add = f.read()
part = lambda name: add.split("<!--%s-->" % name)[1].split("<!--/%s-->" % name)[0]  # noqa: E731
css, html, js = part("CSS"), part("HTML"), part("JS")
assert js.count("/*REVIEW*/null") == 1
assert "if(page!==last){last=page;F={};tab='drawing'}" in js and "if(it.tab)tab=it.tab;render();" not in js  # v25: #600
assert "render();if(it.tab&&tab!==it.tab){tab=it.tab;render()}layout();" in js
# v26: P-07 compares lengths, cut-off - toe in mm (#592), and the sheet draws #610's elevation and sections
assert "different toe levels" not in js and js.count("its piles are not all one length (cut-off − toe): ${say26(ks)}") == 3
assert "a>=b?Math.round((a-b)*1000):null" in js and js.count("one type per length") == 2 and "RULES['P-07']" in js
assert "1:50" not in js and "${sheet26(p,c)}" in js and "<small>NTS · 1:20</small>" in js and "<b>Scale</b> NTS, 1:20" in js
assert "ELEVATION ${p.mark} · NTS" in js and "SECTION ${t}–${t}" in js and "${b.each}T${b.d}-${b.mark}" in js
assert "xt win" not in js and "'win','window only'" not in js and ".xt.xtw{" in css  # v21: a tag never takes the window's class
# v22: the least lap Settings shows as fixed is the code's (K-03)
assert "shorter than 300 mm" in ISSUES_CS_V22 and "Table 25.5.2.1" in ISSUES_CS_V22 and "25.7.3.6" in ISSUES_CS_V22
js = js.replace("/*REVIEW*/null", json.dumps(REVIEW, ensure_ascii=False))
assert js.count("/*TABLES*/null") == 1
js = js.replace("/*TABLES*/null", json.dumps(TABLES, ensure_ascii=False))
assert js.count("/*D1*/null") == 1
js = js.replace("/*D1*/null", json.dumps(D1, ensure_ascii=False))
V1 = copies["v1.html"].decode("utf-8")
COVERS = re.findall(r"\{mark:'P\d',D:\d+,cover:(\d+),", V1)
assert COVERS == ["75", "75", "75"], COVERS  # every type's cover is the same, so the project's value is 75
assert js.count("/*COVER*/null") == 1
js = js.replace("/*COVER*/null", "75")
# Which Piles columns are optional, from RebarXTables.cs: Pile and Type are marks; X, Y, Cut-off and Toe are required: false
for core in ("X", "Y", "CutOff", "Toe"):
    assert "Number(PileTables.%s, required: false" % core in TABLES_CS, core
assert "Mark(PileTables.Pile)" in TABLES_CS and "Mark(PileTables.Type)" in TABLES_CS
PDESC = [
    "Required. The pile's own mark, as on the setting-out plan. Each pile has one row, and no two rows share a mark.",
    "Required. A mark from Pile types. It gives the pile its diameter, cage and bars; each row counts as one pile of that type.",
    "Optional. The pile centre's easting on the project grid, in metres. Used for the drawing's plan.",
    "Optional. The pile centre's northing on the project grid, in metres. Used for the drawing's plan.",
    "Optional. The level, in metres on the project datum, where the pile is cut; the cage starts here.",
    "Optional. The level of the pile's bottom, in metres on the project datum. With Cut-off it checks the cage length.",
    "Later (#344). The level of the cap's top over this pile, in metres on the project datum. With Cut-off and the embedment it gives the cap's soffit and depth.",
]
assert js.count("/*PDESC*/null") == 1
js = js.replace("/*PDESC*/null", json.dumps(PDESC, ensure_ascii=False))
# Preferences' descriptions follow Inputs.cs; these are the phrases they rest on
for phrase in ("shorter than 300 mm with one of a type's bars", "a welded ring takes its weld length", "MNL-66",
               "ACI 318-19 §25.7.3.4", "The bars below start one lap above the change", "At the top of that zone, as entered",
               "Each bar alone", "Evenly, as few rings as keep the spacing", "From the zone's top at its spacing alone"):
    assert phrase in INPUTS_CS, phrase
assert "starts every bar mark, such as P1-04" in TABLES_CS
SAME = [("No.", "The zone's number, counted from the top of the cage."),
        ("Length (mm)", "Typed. The zone's length, in mm. It is the only depth typed: From and To follow from the lengths above it."),
        ("From–to (mm)", "Derived. Where the zone starts and ends, in mm, measured down from the top of the cage.")]
V12DESC = dict(
    pref=[("Stock length", "The length of a stock bar, in mm. A longer bar line is cut into stock pieces that lap."),
          ("Longitudinal lap", "The lap of the longitudinal bars, in bar diameters. Shorter than 300 mm with one of a type's bars, it is refused for that type (K-03)."),
          ("Spiral lap", "The lap of the spiral bars, in bar diameters. Under 300 mm it is refused, as the longitudinal lap is."),
          ("Ring lap", "The lap that closes a ring, in bar diameters. A welded ring takes its weld length, so it has no minimum."),
          ("Minimum clear spacing", "The least clear gap between longitudinal bars, in mm; 100 by default, after MNL-66's drilled pier detail."),
          ("Cover", "The clear cover to the cage, in mm, for every type. A type overrides it on its Cage page."),
          ("Size change lap bar", "Where the longitudinal bar size changes between two zones, which bar sets the lap: the larger (default) or the smaller."),
          ("Size change lap position", "Where that lap sits: the bars above run one lap down past the change (default), or the bars below start one lap above it."),
          ("Added bars start", "Where bars added going down start: one lap above the top of the zone that needs them (default), or at that zone's top."),
          ("Lap clear spacing", "How the spacing check counts the bars at a lap: the pair as one bar (default), or each bar alone."),
          ("Ring distribution", "How a zone's rings are spread: from its top at its spacing with a ring at its bottom (default), evenly with a ring at each end, or from its top alone."),
          ("Spiral end turns", "Extra turns at the spiral's top and bottom: one and a half, as ACI 318-19 §25.7.3.4 asks (default), or none, as the workbook."),
          ("Pile embedment into the cap", "Later (#344). How far the pile enters the cap, in mm. The cap's soffit is Cut-off minus this. A type may override it."),
          ("Clear space below the cap top", "Later (#344). The clear space left between the bar ends and the cap's top, in mm. A type may override it."),
          ("Toe setback of the bar end", "Later (#344). How far the bars stop above the pile's toe, in mm. A type may override it.")],
    types=[("Mark", "Typed. The type's mark; it starts every bar mark, such as P1-04."),
           ("Diameter (mm)", "Typed. The pile's diameter."),
           ("Cover (mm)", "Inherited from Preferences, unless the type overrides it: the clear cover from the pile's face to the cage."),
           ("Cage (m)", "Typed. The cage's length, from its top at cut-off down."),
           ("Piles", "Counted from Piles when the type has rows there, else typed. The schedule multiplies by it."),
           ("Steel per pile, Total, Checks", "Derived by Calculate. Not typed."),
           ("Ld · Critical a · Projection P", "Later (#344). The type's required development length, the critical section above the cut-off with its source, and the bars' projection above the cut-off, in mm. Embedment, clear space and toe setback come from Preferences, and a type may override them.")],
    long=SAME + [("Bars", "Typed. How many longitudinal bars run in the zone."),
                 ("Ø (mm)", "Typed. The bar diameter. A change between zones is lapped as Preferences says."),
                 ("Clear spacing (mm)", "Derived. The clear gap between bars around the cage, checked against the minimum.")],
    spiral=SAME + [("Ø (mm)", "Typed. The spiral bar's diameter."),
                   ("Pitch (mm)", "Typed. The height of one turn."),
                   ("Turns", "Derived. The zone's turns, with the end turns at the cage's top and bottom."),
                   ("Length (m)", "Derived. The spiral's bar length in the zone."),
                   ("Bars", "Derived. The stock pieces it is cut into, and the last piece's length.")],
    rings=SAME + [("Ø (mm)", "Typed. The ring bar's diameter."),
                  ("Spacing (mm)", "Typed. The distance between rings, in mm."),
                  ("Rings", "Derived. How many rings, spread as Preferences' ring distribution says."),
                  ("Cut length (mm)", "Derived. One ring's bar: its circumference plus its lap.")],
)
V1H = copies["v1.html"].decode("utf-8")
for t, heads in (("long", ["Bars", "Ø (mm)", "Clear spacing (mm)"]), ("spiral", ["Ø (mm)", "Pitch (mm)", "Turns", "Length (m)", "Bars"]),
                 ("rings", ["Ø (mm)", "Spacing (m)", "Rings", "Cut length (mm)"])):
    v24 = [h.replace("Spacing (m)", "Spacing (mm)") for h in heads]  # v24: the typed spacing in mm, as v19 renames its heading
    assert [h for h, _ in V12DESC[t][3:]] == v24, t  # one description for each column v1's zone table draws
    assert "%s:%s" % (t, json.dumps(heads, ensure_ascii=False).replace('"', "'").replace(", ", ",")) in V1H, t
assert js.count("/*V12DESC*/null") == 1
js = js.replace("/*V12DESC*/null", json.dumps(V12DESC, ensure_ascii=False))
# v13: the Excel tooltip of each typed column, from the same descriptions; Excel's input message takes a title of up to
# 32 characters and a message of up to 255
def tip(d):
    if len(d) <= 255:
        return d
    cut = d[:255].rsplit(". ", 1)[0] + "."
    assert len(cut) <= 255
    return cut
TIPS = {}
for dl, items in (("v12prefd", V12DESC["pref"]), ("v12typed", V12DESC["types"]), ("v12zlongd", V12DESC["long"]),
                  ("v12zspirald", V12DESC["spiral"]), ("v12zringsd", V12DESC["rings"]),
                  ("v11desc", list(zip(TABLES["piles"]["headers"], PDESC)))):
    TIPS[dl] = {}
    for h, d in items:
        if d.startswith("Derived") or d.startswith("Later"):
            continue  # derived values are the window's only (#508 answer 1); later columns are not columns yet
        assert len(h) <= 32, h
        TIPS[dl][h] = dict(t=h, m=tip(d))
    assert TIPS[dl], dl
assert "Clear spacing (mm)" not in TIPS["v12zlongd"] and "Turns" not in TIPS["v12zspirald"] and "Cover" in TIPS["v12prefd"]
# v24: each strip names the Excel column as RebarXTables.cs heads it (#508 -7765387371, items 4 and 5)
ZTYPE = ("Type", "Typed. A mark from Pile types. With No. it keys the row.")
EXCEL = {
    "v12typed": [("Type", "Mark", ""), ("Diameter", "Diameter (mm)", " In mm."), ("Cover", "Cover (mm)", " In mm."),
                 ("Cage length", "Cage (m)", " In mm."), ("Pile count", "Piles", "")],
    "v12zlongd": [ZTYPE, ("No.", "No.", ""), ("Length", "Length (mm)", ""), ("Count", "Bars", ""), ("Bar", "Ø (mm)", " In mm.")],
    "v12zspirald": [ZTYPE, ("No.", "No.", ""), ("Length", "Length (mm)", ""), ("Bar", "Ø (mm)", " In mm."), ("Pitch", "Pitch (mm)", "")],
    "v12zringsd": [ZTYPE, ("No.", "No.", ""), ("Length", "Length (mm)", ""), ("Bar", "Ø (mm)", " In mm."), ("Spacing", "Spacing (mm)", "")],
}
for dl, cols in EXCEL.items():
    new = {}
    for c in cols:
        h = c[0]
        assert h in named.values() or h in ("No.", "Length"), (dl, h)  # No. and Length are RebarXTables.cs's Zone and Length, asserted above
        m = c[1] if c is ZTYPE else TIPS[dl][c[1]]["m"] + c[2]
        new[h] = dict(t=h, m=tip(m))
    TIPS[dl] = new
for core in ("Count", "Bar", "Pitch", "Spacing", "Type", "Length"):
    assert core in TABLES_CS, core
assert re.search(r"ZoneColumns\(Number\(PileTables\.Count\), Number\(PileTables\.Bar\)\)", TABLES_CS)
assert re.search(r"ZoneColumns\(Number\(PileTables\.Bar\), Number\(PileTables\.Pitch\)\)", TABLES_CS)
assert re.search(r"ZoneColumns\(Number\(PileTables\.Bar\), Number\(PileTables\.Spacing\)\)", TABLES_CS)
assert '"RebarX " + Words(name)' in TABLES_CS and '"RebarX_" + name' in TABLES_CS
words24 = lambda n: re.sub(r"(?<!^)([A-Z])", lambda m: " " + m.group(1).lower(), n)  # noqa: E731
INPUTS_NAMES = dict(re.findall(r'public const string (\w+) = "(\w+)";', INPUTS_CS))
SHEETS24 = {dl: dict(sheet="RebarX " + words24(INPUTS_NAMES[k]), table="RebarX_" + INPUTS_NAMES[k]) for dl, k in
            (("v12prefd", "Settings"), ("v12typed", "Types"), ("v12zlongd", "Longitudinal"), ("v12zspirald", "Spiral"),
             ("v12zringsd", "Rings"), ("v11desc", "Piles"))}
assert SHEETS24["v12typed"] == dict(sheet="RebarX Pile types", table="RebarX_PileTypes"), SHEETS24
assert SHEETS24["v12zlongd"]["sheet"] == "RebarX Longitudinal zones" and SHEETS24["v12prefd"]["table"] == "RebarX_Settings"
assert js.count("/*TIPS*/null") == 1
js = js.replace("/*TIPS*/null", json.dumps(TIPS, ensure_ascii=False))
# v16: the rule catalogue, read from Issues.cs (id, severity, what it checks, its source)
ISSUES_CS = read(REPO, "modules/rebarx/mbi.rebarx.core/Issues.cs")
RULES = {}
for m in re.finditer(r"<summary>(?:\s*///)?\s*([A-Z]-\d\d), (Error|Warning|Info): (.*?)</summary>", ISSUES_CS, re.S):
    text = re.sub(r"\s*///\s*", " ", m.group(3)).strip()
    refs = re.findall(r"#\d+(?: issuecomment-\d+|,? issuecomment-\d+)?|ACI 318-19.*?\)(?: and [^)]*\))?", text)
    RULES[m.group(1)] = dict(sev=m.group(2), text=re.sub(r"\s*\((?:data|#)[^)]*\)", "", text), src=" · ".join(refs) or "Issues.cs")
assert RULES["Z-01"]["sev"] == "Error" and RULES["S-01"]["sev"] == "Warning" and "ACI 318-19" in RULES["K-03"]["src"], RULES
assert len(RULES) >= 15, len(RULES)
BBS_CS = read(REPO, "modules/rebarx/mbi.rebarx.ui/Results/BbsSchedule.cs")
MASS_CS = read(REPO, "modules/rebarx/mbi.rebarx.ui/Results/BbsMasses.cs")
SUM_CS = read(REPO, "modules/rebarx/mbi.rebarx.ui/Results/BbsSummary.cs")
SHEET_CS = read(REPO, "modules/rebarx/mbi.rebarx.ui/Results/RebarXBbs.cs")  # the sheet's order and words (#591)
sheet = lambda k: re.search(r'public const string %s = "([^"]+)";' % k, SHEET_CS).group(1)  # noqa: E731
cols = lambda s: [(h, k, f or "") for h, k, f in re.findall(r'new ResultColumn\("([^"]+)", ResultColumnKind\.(\w+)(?:, "([^"]+)")?\)', s)]  # noqa: E731
BBS24 = dict(bbs=cols(BBS_CS), bySize=cols(MASS_CS)[:2], byType=cols(MASS_CS)[2:],
             table=re.search(r'TableName = "(\w+)"', BBS_CS).group(1),
             bySizeName=re.search(r'BySizeName = "(\w+)"', MASS_CS).group(1), byTypeName=re.search(r'ByTypeName = "(\w+)"', MASS_CS).group(1),
             title=sheet("Title"), note=sheet("Note"), summaryTitle=sheet("SummaryTitle"),
             scheduleTitle=sheet("ScheduleTitle"), units=sheet("Units"),
             complete=re.search(r'Complete = "([^"]+)"', SUM_CS).group(1), rings=re.search(r'RingsPending = "([^"]+)"', SUM_CS).group(1))
assert [h for h, _, _ in BBS24["bbs"]] == ["Member", "Bar mark", "Type and size", "No. of members", "No. in each", "Total no.", "Length",
                                          "Shape code", "A", "B", "C", "Mass"], BBS24["bbs"]
assert [h for h, _, _ in BBS24["byType"]] == ["Member", "No. of members", "Mass per pile", "Mass", "Not calculated"], BBS24
assert BBS24["table"] == "RebarX_BBS" and '"Total written" : "Total"' in MASS_CS and "Errors {0} · Warnings {1} · Info {2}" in SUM_CS
assert 'public static string Size(double bar) => "T" + bar' in BBS_CS
assert sheet("SheetName") == "RebarX BBS" and "the stamp, then the summary, the bar bending" in SHEET_CS
assert "V-05" in RULES and "P-05" in RULES and "P-06" in RULES and "P-07" in RULES, sorted(RULES)
assert RULES["P-07"]["sev"] == "Warning" and "#592" in RULES["P-07"]["src"], RULES["P-07"]
# v26: P-07's summary nests the owner's quoted labels in its brackets, which the reading above cuts short; it is read again
# here, each bracket of the owner's words taken out whole
_p07 = re.search(r"<summary>(?:\s*///)?\s*P-07, Warning: (.*?)</summary>", ISSUES_CS, re.S).group(1)
_p07 = re.sub(r"\s*///\s*", " ", _p07).strip()
_p07 = re.sub(r"\s*\(#592; the owner's answer «.*?», #592 issuecomment-\d+\)", "", _p07)
_p07 = re.sub(r"\s*\(the owner's «.*?», #592 issuecomment-\d+\)", "", _p07)
assert "are one, each the shortest of its kind" in _p07, _p07
_p07 = re.sub(r"\s*\((?:data|#)[^)]*\)", "", _p07)
assert "«" not in _p07 and "issuecomment" not in _p07 and _p07.startswith("a pile type's piles are not all one length"), _p07
RULES["P-07"]["text"] = _p07
RULES24 = {k: RULES[k] for k in ("P-05", "P-06")}
assert RULES24["P-05"]["sev"] == RULES24["P-06"]["sev"] == "Warning"
assert js.count("/*RULES*/null") == 1
js = js.replace("/*RULES*/null", json.dumps(RULES, ensure_ascii=False))
for k, v in (("BBS24", BBS24), ("SHEETS24", SHEETS24), ("RULES24", RULES24)):
    assert js.count("/*%s*/null" % k) == 1, k
    js = js.replace("/*%s*/null" % k, json.dumps(v, ensure_ascii=False))
# v15: the Sheet tab carries v1's Drawing page text unchanged
for frag in ("PILE-CONC · PILE-BAR-LONG · PILE-BAR-SPIRAL · PILE-BAR-RING · PILE-DIM · PILE-TEXT", "A1 landscape",
             "English; Arabic waits, as for StationX", "Bar shapes<br>00, 77, ring", "DXF, AutoCAD 2013 format"):
    assert frag in V1H and frag in js, frag

assert ["A-03", "P2", "512 347.400", "2 731 118.450", "-2.50", "-14.50", "-1.40"] in TABLES["piles"]["rows"]

v26 = copies["v1.html"].decode("utf-8")
for old, new in [
    ("<title>Piles module concept</title>", "<title>Piles module concept v26, 2026-12-16</title>"),
    ('content="A concept of a pile cage', 'content="Version 26, the split warning compares pile lengths (P-07), and the Drawing page draws the elevation and the sections as settled on #610; version 25, a review pin opens the tab its item names; version 24, the page follows the code after R3, and the Drawing page waits for phase 2; version 23, the table RebarX_Settings; version 22, Settings last in the list, in three parts; version 21, the window only tag fixed; version 20, the Drawing page under Output and the side pane fixed; version 19, every length in mm as the code; version 18, each head and toe value where it varies; version 17, Move to from the tab row as the owner\'s screenshot of Claude (#306); version 16, the owner\'s seven notes: every column drawn on the right, one way to remove rows, checks with their rule and source, Calculate in the status bar: a concept of a pile cage'),
    ('<button class="it" data-pg="types"><i class="ph"></i><span>Piles</span></button>',
     '<button class="it" data-pg="types"><i class="ph"></i><span>RebarX</span></button>'),
    ("$('#crumb').textContent='Xadd-in / Modules / Piles'", "$('#crumb').textContent='Xadd-in / Modules / RebarX'"),
    ("</style>", css + "</style>"),
    ("<span>· inside mbi-window as drawn on 2026-12-07 · example data, not a project · governs nothing</span>",
     "<span>· v26: P-07 by length; the sheet as #610 · v25: each pin opens its tab · v24: as the code after R3; Drawing in phase 2 · v23: the table RebarX_Settings · v22: Settings last, in three parts · v19: every length in mm, as the code (#553) · example data, not a project · governs nothing</span>"),
    ("</main>\n</div>", "</main>\n" + html + "</div>"),
    ("sync();render();layout();say('Ready · '+P[cur].mark+' calculated');\n}",
     "sync();render();layout();say('Ready · '+P[cur].mark+' calculated');\n" + js + "}"),
]:
    assert v26.count(old) == 1, old
    v26 = v26.replace(old, new)
with open(os.path.join(OUT, "v26.html"), "w", encoding="utf-8", newline="\n") as f:
    f.write(v26)
shutil.copyfile(os.path.join(HERE, "shell.html"), os.path.join(OUT, "index.html"))
print("v1 to v25 (unchanged), v26.html, index.html written to", OUT)
