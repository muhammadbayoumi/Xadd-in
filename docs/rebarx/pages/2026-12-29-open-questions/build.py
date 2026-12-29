# Builds the page of the owner's open questions of 2026-12-29.
# python -X utf8 build.py [folder of pictures]   -> index.html beside this file
# Numbers: the rings follow the rule the calculations session reported from the core (#328, comment 8174551133):
# from 75 mm below the top, every 2,000, and one ring at the cage's end. The depth strip is type P2 of the gallery's sample.
import base64, html, os, sys
import pymupdf

here = os.path.dirname(os.path.abspath(__file__))
pics = sys.argv[1] if len(sys.argv) > 1 else os.path.join(here, "pictures")


def uri(name, clip=None):
    p = pymupdf.Pixmap(os.path.join(pics, name))
    if clip:
        x0, y0, x1, y1 = clip
        q = pymupdf.Pixmap(p.colorspace, pymupdf.IRect(0, 0, x1 - x0, y1 - y0), p.alpha)
        p.set_origin(-x0, -y0)
        q.copy(p, q.irect)
        p = q
    return "data:image/png;base64," + base64.b64encode(p.tobytes("png")).decode(), p.width


def img(name, alt, clip=None, wide=False):
    u, w = uri(name, clip)
    s = f'<img src="{u}" alt="{html.escape(alt)}" style="width:{w}px">'
    return f'<div class="scroll wide">{s}</div>' if wide else s


# ---------- 1. the rings
CAGE, STEP, FIRST = 12080, 2000, 75
main = list(range(FIRST, CAGE, STEP))
now = main + [CAGE]
moved = main[:-1] + [(main[-2] + CAGE) / 2, CAGE]
fewer = main[:-1] + [CAGE]
gaps = lambda r: [b - a for a, b in zip(r, r[1:])]
assert main[-1] == 12075 and len(now) == 8 and gaps(now)[-1] == 5
assert len(moved) == 8 and max(gaps(moved)) == 2000 and gaps(moved)[-2:] == [1002.5, 1002.5]
assert len(fewer) == 7 and max(gaps(fewer)) == 2005


def n(v):
    return f"{v:,.1f}".rstrip("0").rstrip(".")


def rings(r, bad=False):
    top, y = 7700, lambda d: 24 + (d - 7700) * 0.052
    o = [f'<svg viewBox="0 0 300 300" role="img" aria-label="Lower end of the cage, rings at {", ".join(n(v) for v in r[-4:])}">']
    o.append(f'<rect class="con" x="96" y="8" width="96" height="{y(12080)-8+18}"/>')
    for x in (106, 130, 158, 182):
        o.append(f'<line class="bar" x1="{x}" x2="{x}" y1="8" y2="{y(12080)}"/>')
    low = [v for v in r if v > top]
    for i, v in enumerate(low):
        hot = bad and i >= len(low) - 2
        o.append(f'<line class="ring{" hot" if hot else ""}" x1="104" x2="184" y1="{y(v)}" y2="{y(v)}"/>')
    lab = low[:-2] + ([low[-1]] if bad else low[-2:])
    for v in lab:
        t = f"{n(low[-2])} / {n(low[-1])}" if bad and v == low[-1] else n(v)
        o.append(f'<text x="88" y="{y(v)+4}" text-anchor="end">{t}</text>')
    for a, b in zip(low, low[1:]):
        if b - a < 50:
            o.append(f'<text class="hot" x="216" y="{y(b)+4}">{n(b-a)} mm</text>')
        else:
            o.append(f'<path class="dim" d="M200 {y(a)}h8M200 {y(b)}h8M204 {y(a)}V{y(b)}"/><text x="214" y="{(y(a)+y(b))/2+4}">{n(b-a)}</text>')
    return "".join(o) + "</svg>"


# ---------- 8. the depth strip (P2: 14,000 mm)
LEN = 14000
strip = [("Longitudinal", [(8000, "14 H20"), (6000, "8 H20")]),
         ("Spiral", [(2500, "@100"), (3500, "H10@150"), (7500, "H10@150")]),
         ("Rings", [(14000, "H16@2000")])]
rows = []
for name, zones in strip:
    done = sum(z for z, _ in zones)
    cells = "".join(f'<i style="width:{z/LEN*100:.3f}%"><b>{t}</b></i>' for z, t in zones)
    if done < LEN:
        assert LEN - done == 500
        cells += f'<i class="gap" style="width:{(LEN-done)/LEN*100:.3f}%"></i>'
    rows.append(f'<div class="srow"><span>{name}</span><div>{cells}</div></div>')
STRIP = ('<div class="strip" dir="ltr"><div class="srow top"><span>Depth (m)</span><div class="ax">'
         '<u style="left:0">0</u><u style="left:57.14%">8.0</u><u style="left:100%">14.0</u></div></div>' + "".join(rows) + "</div>")


def table(head, body):
    return ('<table class="grid" dir="ltr"><thead><tr>' + "".join(f"<th>{h}</th>" for h in head) + "</tr></thead><tbody>"
            + "".join("<tr>" + "".join(f"<td>{c}</td>" for c in r) + "</tr>" for r in body) + "</tbody></table>")


ox = "control-states.png"
X = (101, 948)


def look(y0, y1, alt):
    return img(ox, alt, (X[0], y0, X[1], y1), wide=True)


LOOKS = '<p class="cap">من الشمال لليمين: Mint غامق، Mint فاتح، Clay غامق، Clay فاتح</p>'


def steel(sel, lap, bg, rest, cap):
    return (f'<figure><svg viewBox="0 0 220 110" role="img" aria-label="{cap}"><rect width="220" height="110" fill="{bg}"/>'
            + "".join(f'<line x1="{x}" x2="{x}" y1="0" y2="110" stroke="{rest}" stroke-width="5"/>' for x in (40, 180))
            + f'<line x1="88" x2="88" y1="0" y2="110" stroke="{sel}" stroke-width="5"/>'
            + f'<line x1="132" x2="132" y1="0" y2="110" stroke="{rest}" stroke-width="5"/>'
            + f'<line x1="139" x2="139" y1="30" y2="80" stroke="{lap}" stroke-width="5"/></svg><figcaption>{cap}</figcaption></figure>')


def two(light, dark):
    return ('<div class="two">' + steel(light, "#1F5FBF", "#D7D7D7", "#6E6E6E", "فاتح")
            + steel(dark, "#256EDC", "#101010", "#8E8E8E", "غامق") + "</div>")


def win(lines):
    c = "win" + (" lines" if lines else "")
    return (f'<div class="{c}" dir="ltr"><div class="side"><b>Tower A</b><span>Pile types</span><span class="on">Cage</span><span>Piles</span>'
            '<em>Sample user</em></div><div class="mid"><strong>Tower A / Cage</strong><p>Longitudinal</p><em>Bar schedule calculated</em></div></div>')


def mark(c):
    return f'<div class="acc" dir="ltr"><span style="background:{c}">S</span>Sample user</div>'


def en(*s):
    return "".join(f'<p class="en" dir="ltr">{html.escape(x)}</p>' for x in s)


R = " <mark>موصى به</mark>"
Q = [
 ("الحساب والحديد", [
  ("rings", "حلقتين في آخر القفص فوق بعض", "#298",
   "قفص طوله 12,080 مم وحلقاته كل 2,000 مم. آخر حلقة بتيجي عند 12,075 وحلقة القاع عند 12,080. بينهم 5 مم بس والسيخ نفسه 16 مم، يعني داخلين في بعض، والبرنامج ساكت.",
   [("أ · ننقل الحلقة لنص المسافة" + R, "نفس الـ 8 حلقات. أكبر مسافة 2,000 زي المكتوب. يطلع تحذير يقول اتنقلت ليه.", rings(moved)),
    ("ب · تفضل مكانها مع تحذير", "8 حلقات، واتنين منهم داخلين في بعض.", rings(now, True)),
    ("ج · نشيلها", "7 حلقات. مسافة واحدة 2,005، أكبر من المكتوب بـ 5 مم. يطلع تحذير.", rings(fewer))]),
  ("lap", "خانة لرفع الوصلة", "#1628",
   "البرنامج بيقولك «ارفع الوصلة كذا علشان توفّر سيخ قصير»، لكن مفيش خانة تكتب فيها الرفع. في خازوق المثال ده بيوفّر 99.8 كجم لكل خازوق.",
   [("أ · نضيف خانة في جدول الأسياخ الرئيسية" + R, "الخانة الفاضية معناها زي الإعدادات، فمفيش حاجة تتغير لو سبتها.", table(["Length (mm)", "Count", "Bar (mm)", "Raise lap (mm)"], [["10,000", 20, 25, "600"], ["8,000", 10, 25, "<s>as Settings</s>"]])),
    ("ب · الرسالة كفاية", "الجدول يفضل زي ما هو، والتوفير مش هتقدر تعمله من البرنامج.", table(["Length (mm)", "Count", "Bar (mm)"], [["10,000", 20, 25], ["8,000", 10, 25]]))]),
  ("spacing", "جملة التحذير لما الأسياخ تبقى ضيقة", "#2918",
   "التحذير بيقول إن الأسياخ «اتعملت زي ما كتبتها». ساعات ده مش صحيح، لأن تحذير تاني جنبه بيقول إن البرنامج غيّر رقم فيها.",
   [("أ · نشيل الجزء ده" + R, "أقصر، وصحيحة دايمًا.", en("Concrete may not flow between them. Correct Count or Bar in Longitudinal zones, or Minimum clear spacing in Settings.")),
    ("ب · تفضل زي ما هي", "ممكن تتناقض مع التحذير اللي جنبها.", en("They are made as typed, but concrete may not flow between them."))]),
  ("comma", "فاصلة الآلاف في الجداول", "#1395",
   "التحذيرات بتكتب 3,000 والجداول بتكتب 3000. نوحّدهم في النافذة وفي شيت Excel.",
   [("أ · بالفاصلة في كل مكان" + R, "زي صفحة الإدخال اللي وافقت عليها قبل كده. الكتابة نفسها بفاصلة أو من غيرها.", table(["Type", "Length (mm)", "Bar (mm)"], [["P1", "10,000", 25], ["P1", "8,000", 25]])),
    ("ب · من غير فاصلة في الجداول", "زي النهارده، والتحذيرات تفضل بالفاصلة.", table(["Type", "Length (mm)", "Bar (mm)"], [["P1", "10000", 25], ["P1", "8000", 25]]))]),
 ]),
 ("شكل النافذة، في كل الأشكال", [
  ("row", "الصف المفتوح في القائمة الجانبية", "PR #2932", LOOKS,
   [("أ · شريط صغير جنب الصف" + R, "من Fluent. واضح في الأربعة: 4.06 فأكتر، والمطلوب 3.", look(116, 234, "Sidebar row with a small bar")),
    ("ب · لون الخلفية بس", "زي Claude وSupabase، وزي النافذة النهارده. الفرق ضعيف: 1.12 لـ 1.41.", look(246, 364, "Sidebar row with the fill alone"))]),
  ("press", "الزر لحظة الضغط عليه", "PR #2932", LOOKS,
   [("أ · خط رفيع جوه الحافة" + R, "مش موجود في Fluent ولا Supabase، اقتراح مننا. واضح: 4.01 فأكتر.", look(716, 799, "Pressed button with an inner line")),
    ("ب · لون أهدى", "من Fluent. فرق بسيط صعب تلاحظه.", look(811, 894, "Pressed button in a quieter colour")),
    ("ج · من غير تغيير", "زي Supabase وزي النهارده.", look(906, 989, "Pressed button unchanged"))]),
  ("title", "اسم المشروع واسم الصفحة فوق", "PR #2932", LOOKS,
   [("أ · اسم المشروع أهدى" + R, "من Supabase. عينك تروح لاسم الصفحة الأول.", look(1087, 1145, "Project name quieter")),
    ("ب · الاتنين بنفس الوزن", "من Fluent.", look(1157, 1215, "Both names alike"))]),
  ("lines", "الخطوط الفاصلة في النافذة", "PR #2950",
   "الخطوط اللي تحت العنوان، وفوق سطر الحالة، وفوق اسم الحساب. الاختيار ده بيغيّر Clay وMint كمان.",
   [("أ · تفضل" + R, "زي النهارده، وزي الإطار اللي وافقت عليه. اقتراحي أنا.", win(True)),
    ("ب · تتشال", "النافذة أهدى، لكن سطر الحالة بيتلخبط مع آخر الجدول.", win(False))]),
 ]),
 ("شكل mbi الجديد لوحده", [
  ("sel", "لون السيخ اللي مختاره في الرسم", "PR #2932",
   "في شكل mbi المختار أزرق، والوصلة كمان زرقا. الفرق بينهم 1.08 بس في الفاتح. في الصورة: السيخ التاني من الشمال هو المختار، والخط القصير هو الوصلة.",
   [("أ · أخضر" + R, "نفس أخضر Mint. بعيد عن الوصلة وعن أحمر التحذير.", two("#0A844E", "#00C573")),
    ("ب · برتقالي", "نفس لون Clay. واضح، لكنه قريب من أحمر التحذير.", two("#AE5630", "#D97757")),
    ("ج · يفضل أزرق", "مش هتفرّق بين المختار والوصلة في الفاتح.", two("#155BB5", "#75B2FF"))]),
  ("grey", "درجات الرمادي في mbi", "PR #2932",
   "الجلسة اللي عملت الشكل كتبت إنها أخدت الدرجات من نافذة برنامج، ومن غير ما تقول أنهي برنامج. Oxygen لازم يسجّل مصدر لكل لون.",
   [("أ · نسجّلها كألوانك إنت" + R, "الشكل يفضل زي ما شفته، والمصدر المكتوب: اختيارك.", ""),
    ("ب · نستخدم رمادي Fluent", "المصدر معروف، لكن الشكل هيتغير شوية وتشوفه من جديد.", "")]),
  ("mark", "دايرة أول حرف من اسم الحساب", "PR #2950", "",
   [("أ · أزرق mbi" + R, "زي Clay وMint: كل واحد بيستخدم لونه الأساسي.", mark("#155BB5")),
    ("ب · أخضر", "زي ما هو مرسوم في الـ PR. ملوش مصدر، ومفيش حاجة تانية خضرا في الشكل.", mark("#197C67"))]),
 ]),
 ("صفحات النافذة جنب التخيل v26", [
  ("strip", "شريط العمق في صفحة Cage", "#2503",
   "الشريط ده كان في v26 ومش موجود دلوقتي. بيحط الأسياخ والكانة الحلزونية والحلقات على محور واحد. في المثال الكانة ناقصة 0.5 متر من 14، والجزء المخطط بيبيّنها على طول.",
   [("أ · يرجع لما الرسم يكون مقفول" + R, "ويتقفل ويتفتح. لما الرسم مفتوح مش محتاجه، لأن الرسم بيقول نفس الكلام.", STRIP),
    ("ب · يرجع دايمًا", "بياخد من طول الجداول حتى والرسم مفتوح.", ""),
    ("ج · من غيره", "زي النهارده. النقص تعرفه من الرسم أو من صفحة Issues.", "")]),
  ("piles", "صفحة Piles: ست فروق عن v26", "#2340",
   "الصفحة مبنية ومدموجة. أنا موصي نسيب الستة زي ما هم. قولي على أي رقم عاوز تغيّره.",
   [("1 · تحديد مستطيل خلايا", "v26 مفيهوش تحديد أكتر من خلية.", img("p-selection.png", "A rectangle of nine cells")),
    ("2 · سبب التحذير بالكلام تحت الجدول", "مش لازم تقف بالماوس.", img("p-fault-in-words.png", "The reason in words under the table")),
    ("3 · الصف اللي عليه تحذير كلامه بلون التحذير", "v26 بيكتبه أسود.", img("p-fault-colour.png", "Rows in the warning colour")),
    ("4 · نقطة في نص كل خازوق في المسقط", "مكان مركز الخازوق.", img("p-plan-dot.png", "A dot in each pile")),
    ("5 · الكلام الزيادة فوق الجدول اتشال", "v26 كان بيشرح اسم الجدول.", img("p-over-the-table.png", "Words over the table")),
    ("6 · ملاحظة المسقط اتشالت", "", img("p-plan-note.png", "The note on the plan"))]),
 ]),
]

WORDS = [
 ("صفحة الجداول A4 (PR #2716)", ["Calculate deleted P2 bar schedule and any edits on it.",
   "RebarX did not write the A4 bar schedules. Excel could not read Parties and Revisions, which the A4 bar schedules print. Any A4 bar schedule already in this workbook is from an earlier Calculate. Finish editing in Excel, then press Recognize again, and Calculate.",
   "RebarX couldn't finish the A4 bar schedules. The sheet P1 bar schedule could not be added. The reason is in the Log Viewer.",
   "The sheet P1 bar schedule is protected. Unprotect it.", "The workbook's structure is protected, so P1 bar schedule can't be added. Unprotect it."]),
 ("تغيير اسم نوع (PR #2897)", ["There are still zones named P9 in Longitudinal zones, from an earlier type. Type another name.",
   "Piles has a formula in Type on row 12, which cannot take the new name. Type the name there in place of the formula, then rename the type.",
   "Ring zones could not be read, so the new name cannot be written there. Choose Recognize again, then rename the type."]),
 ("شيت عليه فلتر أو صفوف مخفية (PR #2941)", ["The table on the sheet 'RebarX Piles' is filtered in Excel, so this could go into the wrong rows. Clear its filter in Excel, then try again.",
   "Some of these rows are hidden in Excel, on the sheet 'RebarX Piles', so this could go into the wrong rows. Show them in Excel, then try again."]),
 ("القفص ملوش كانة أو حلقات", ["P1 has no spiral: no turn fits above the pile's toe.", "P1 has no rings: none fits above the pile's toe."]),
 ("طول الوصلة", ["Beside bundles of three it is 20 % longer, 2,880 mm.", "H32's lap of 4,800 mm is too long too; 1,920 mm is used."]),
 ("التصدير والرسم", ["P1 has 2 warnings. The export adds a page that lists them.", "P2 has no elevation sheet: RebarX couldn't draw it.", "1 warning is turned off in Settings."]),
 ("فتح النافذة والحفظ", ["This workbook is in Protected View. Open a workbook outside Protected View, then press New window again.",
   "Couldn't start RebarX. Press New window again.", "Tower A was not saved. Tower A.xlsx is read-only, so Excel can't save it. Make the file writable, then close it in Excel and open it again. Or use Save as."]),
 ("تبويب Properties وصفحة Piles", ["Select a pile to see its properties.", "This row has no values yet.", "This row was deleted, so the value was not taken.",
   "This column is worked out, so nothing can be typed in it.", "New, not added yet"]),
]

num, body, nav = 0, [], []
for title, qs in Q:
    body.append(f"<h2>{title}</h2>")
    for key, t, ref, why, opts in qs:
        num += 1
        nav.append(f'<a href="#{key}">{num}. {t}</a>')
        lead = why if why.startswith("<p") else (f"<p>{why}</p>" if why else "")
        cards = "".join(f'<article><h4>{a}</h4>{f"<p>{b}</p>" if b else ""}{c}</article>' for a, b, c in opts)
        kind = " few" if key in ("row", "press", "title") else ""
        body.append(f'<section id="{key}"><h3>{num}. {t} <small>{ref}</small></h3>{lead}<div class="opts{kind}">{cards}</div></section>')
num += 1
nav.append(f'<a href="#words">{num}. كلام الرسائل</a>')
body.append(f'<h2>كلام الرسائل</h2><section id="words"><h3>{num}. الجمل الجديدة</h3><p>كلها مبنية. موصي نسيبها كلها، وقولي على أي جملة عاوز تغيّرها.</p><div class="opts words">'
            + "".join(f"<article><h4>{a}</h4>{en(*b)}</article>" for a, b in WORDS) + "</div></section>")
num += 1
nav.append(f'<a href="#later">{num}. تلات إضافات تتأجل</a>')
body.append(f'''<h2>إضافات ممكن تستنى</h2><section id="later"><h3>{num}. تلات إضافات مش محتاجة رسم</h3><p>موصي نأجل التلاتة، ونعمل أي واحدة لما مشروع يحتاجها.</p><div class="opts">
<article><h4>طول السيخ جوه الهامة <small>#344</small></h4><p>خانة اختيارية للطول المطلوب، وتحذير لو السيخ أقصر.</p></article>
<article><h4>كود تاني لتفاصيل الخوازيق <small>#1522</small></h4><p>EN 1536 أو AASHTO مع GEC 10. دلوقتي البرنامج مش بيراجع عليهم.</p></article>
<article><h4>وصلة الكانة الحلزونية <small>#1227</small></h4><p>وصلة بخطاف أو لحام أو جلبة. دلوقتي الوصلة بالتراكب بس.</p></article></div></section>''')

# ---------- the owner's own rule for the rings (his answer to 1): every spacing as typed, what is left goes to the two ends
def centred(cage, step=STEP):
    k = cage // step
    a = (cage - k * step) / 2
    return [a + i * step for i in range(int(k) + 1)]


def today(cage, step=STEP):
    r = list(range(FIRST, cage, step))
    return r + [cage]


def whole(cage, r, red=()):
    s = 270 / cage
    o = [f'<svg viewBox="0 0 300 310" role="img" aria-label="Cage {cage}, {len(r)} rings"><rect class="con" x="96" y="16" width="70" height="{cage*s}"/>']
    for x in (104, 131, 158):
        o.append(f'<line class="bar" x1="{x}" x2="{x}" y1="16" y2="{16+cage*s}"/>')
    pts = [0] + list(r) + [cage]
    for v in r:
        o.append(f'<line class="ring" x1="102" x2="160" y1="{16+v*s}" y2="{16+v*s}"/>')
    for a, b in zip(pts, pts[1:]):
        if b - a < 60 and (b - a) == 0:
            continue
        end = a == 0 and b == r[0] or a == r[-1] and b == cage
        y = 16 + (a + b) / 2 * s + 4
        if end and (b - a) * s < 12:
            y = 10 if a == 0 else 16 + cage * s + 14
        o.append(f'<text x="176" y="{y}"{" class=hot" if (b-a) in red else ""}>{n(b-a)}{" (end)" if end else ""}</text>')
    return "".join(o) + "</svg>"


a1, b1 = centred(12080), centred(13900)
assert len(a1) == 7 and a1[0] == 40 and a1[-1] == 12040 and set(gaps(a1)) == {2000}
assert len(b1) == 7 and b1[0] == 950 and 13900 - b1[-1] == 950
t1 = today(13900)
assert len(t1) == 8 and gaps(t1)[-1] == 1825


def cage_page(strip):
    tb = table(["Length (mm)", "Count", "Bar (mm)"], [["8,000", 14, 20], ["6,000", 8, 20]])
    return ('<div class="pg" dir="ltr"><strong>Tower A / Cage</strong><span class="ty">Pile type <b>P2</b></span>' + (STRIP if strip else "")
            + "<h5>Longitudinal</h5>" + tb + "<h5>Spiral</h5>" + table(["Length (mm)", "Bar (mm)", "Pitch (mm)"], [["2,500", 10, 100], ["3,500", 10, 150], ["7,500", 10, 150]]) + "</div>")


FOLLOW = f"""<h2>توضيح بعد إجاباتك</h2>
<section id="rings2"><h3>أ. توزيع الحلقات بقاعدتك <small>#298</small></h3><p>قفص 12,080: نشيل حلقة، والباقي كل 2,000 بالظبط، والزيادة تتقسم على الطرفين.</p>
<div class="opts"><article><h4>قفص 12,080 بقاعدتك</h4><p>7 حلقات، و40 مم من كل طرف.</p>{whole(12080, a1)}</article>
<article><h4>قفص 13,900 زي النهارده</h4><p>8 حلقات. آخر مسافة 1,825، وفي حلقة عند القاع بالظبط.</p>{whole(13900, t1)}</article>
<article><h4>قفص 13,900 بقاعدتك</h4><p>7 حلقات كل 2,000، لكن 950 مم من كل طرف من غير حلقة.</p>{whole(13900, b1)}</article></div></section>
<section id="strip2"><h3>ب. شريط العمق في صفحة Cage <small>#2503</small></h3><p>الصفحة فيها جداول أطوال بس. الشريط رسمة صغيرة فوقها بتوريك كل طول واقع فين على عمق الخازوق. في المثال أطوال الكانة مجموعها 13,500 والقفص 14,000، فالشريط يبيّن 500 مم من غير كانة بخطوط حمرا.</p>
<div class="opts"><article><h4>الصفحة بالشريط</h4>{cage_page(True)}</article><article><h4>الصفحة من غيره، زي النهارده</h4>{cage_page(False)}</article></div></section>"""

t = open(os.path.join(here, "page.html"), encoding="utf-8").read()
t = t.replace("{{NAV}}", "".join(nav)).replace("{{BODY}}", FOLLOW + "".join(body)).replace("{{N}}", str(num)).replace("{{HERO}}", rings(moved))
open(os.path.join(here, "index.html"), "w", encoding="utf-8", newline="\n").write(t)
print(num, "questions", os.path.getsize(os.path.join(here, "index.html")) // 1024, "KB")
