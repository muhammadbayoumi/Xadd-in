"""Builds index.html: python -X utf8 build.py. Every number is put from pier_model.py; the checker, the look and the overlap
script are the pile cap study's own files."""
import math, pathlib, sys
HERE = pathlib.Path(__file__).resolve().parent
CAP = HERE.parent / "2026-12-29-pile-cap-reinforcement"
sys.path[:0] = [str(HERE), str(CAP)]
import pier_model as m
from mbi_ask_builder import Values, check

v = Values()
def n(key, value=None, digits=0, tag="span"):
    if value is not None: v.put(key, value)
    return v.show(key, digits, tag)
def t(key, value=None): return n(key, value, 0, "tspan")
def svg(w, h, name, body, cls=""): return f'<svg class="{cls}" viewBox="0 0 {w:.0f} {h:.0f}" role="img" aria-label="{name}">{"".join(body)}</svg>'
def rect(x, y, w, h, cls): return f'<rect class="{cls}" x="{x:.1f}" y="{y:.1f}" width="{w:.1f}" height="{h:.1f}"/>'
def line(x1, y1, x2, y2, cls): return f'<path class="{cls}" d="M{x1:.1f} {y1:.1f}L{x2:.1f} {y2:.1f}"/>'
def dot(x, y, r, cls): return f'<circle class="{cls}" cx="{x:.1f}" cy="{y:.1f}" r="{r:.1f}"/>'
def text(x, y, s, anchor="middle", cls=""): return f'<text class="{cls}" x="{x:.1f}" y="{y:.1f}" text-anchor="{anchor}">{s}</text>'

low, high = min(m.HEIGHTS), max(m.HEIGHTS)
n("D", m.ROUND); n("count", m.COUNT); n("bar", m.BAR); n("hoop", m.HOOP); n("low", low); n("high", high); n("lap", m.LAP)
n("long", m.LONG); n("short", m.SHORT); n("stock", m.STOCK)

SINGLE = ["Pile", "Pile cap", "Footing", "Strip footing", "Raft", "Grade beam", "Column", "Wall", "Retaining wall", "Beam", "Slab", "Stair",
          "Abutment", "Pier", "Pier cap", "Bridge deck", "Girder", "Box girder", "Approach slab", "Barrier",
          "Tunnel box", "Tunnel lining", "Lining segment", "Portal", "Trough", "Diaphragm wall", "Capping beam", "Box culvert", "Headwall"]
def plural(s): return s + ("es" if s.endswith("box") else "s")
n("names", len(SINGLE))


def side_list(form):
    b, y = [rect(1, 1, 238, 236, "paper"), text(16, 26, "RebarX", "start")], 54
    for name, pages in (("Pile", []), ("Pile cap", []), ("Pier", ["Geometry", "Reinforcement", "Sheet"])):
        b.append(text(28, y, ("▾ " if pages else "▸ ") + form(name), "start")); y += 27
        for p in pages: b.append(text(58, y, p, "start", "quiet")); y += 25
    b.append(text(28, y + 6, "+ Add element", "start", "quiet"))
    return svg(240, 238, "the side list", b)


def round_section():
    k, c, i = 200 / m.LONG, 120, m.ROUND / 2 - m.COVER
    b = [dot(c, c, m.ROUND / 2 * k, "concrete"), dot(c, c, (i - m.HOOP / 2) * k, "steel")]
    r = i - m.HOOP - m.BAR / 2
    b += [dot(c + r * k * math.sin(2 * math.pi * j / m.COUNT), c + r * k * math.cos(2 * math.pi * j / m.COUNT), 3.2, "bar") for j in range(m.COUNT)]
    return svg(240, 240, "a round pier cut across", b)


def rectangle_section():
    q, k = m.rectangle(), 200 / m.LONG
    X, Y = (lambda x: 120 + x * k), (lambda y: 120 + y * k)
    b = [rect(X(-m.LONG / 2), Y(-m.SHORT / 2), m.LONG * k, m.SHORT * k, "concrete"), rect(X(-q["x"] / 2) - 4, Y(-q["y"] / 2) - 4, q["x"] * k + 8, q["y"] * k + 8, "steel")]
    xs, ys = [q["x"] * (j / (m.ON_LONG - 1) - .5) for j in range(m.ON_LONG)], [q["y"] * (j / (m.ON_SHORT - 1) - .5) for j in range(m.ON_SHORT)]
    b += [line(X(x), Y(ys[0]), X(x), Y(ys[-1]), "steel starter") for x in xs[1:-1]] + [line(X(xs[0]), Y(y), X(xs[-1]), Y(y), "steel starter") for y in ys[1:-1]]
    b += [dot(X(x), Y(y), 3.2, "bar") for x in xs for y in ys if x in (xs[0], xs[-1]) or y in (ys[0], ys[-1])]
    n("cross", q["cross"]); n("clear", 150)
    return svg(240, 240, "a rectangular pier cut across", b)


def other_shapes():
    def path(d): return f'<path class="concrete" fill-rule="evenodd" d="{d}"/>'
    b = [path("M50 25H190A25 25 0 0 1 190 75H50A25 25 0 0 1 50 25Z"), path("M45 100H195V165H45ZM60 115V150H180V115Z"), path("M20 192H220V212H20Z"),
         text(120, 55, "Obround"), text(120, 137, "Hollow"), text(120, 232, "Wall")]
    return svg(240, 240, "other pier shapes", b)


def lapped(key, at):                                    # the two heights of one type, side by side
    k, base, b = 0.03, 330, []
    for x, h in ((105, low), (285, high)):
        s = at(h); one = m.lap(h, s); part = f"{key}.{h:.0f}"
        for name in ("starter", "bar"): n(f"{part}.{name}", one[name])
        Y = lambda z: base - z * k
        b += [rect(x - 62, Y(0), 124, 45, "concrete"), rect(x - 22, Y(h), 44, h * k, "concrete"), rect(x - 45, Y(h) - 30, 90, 30, "concrete")]
        for d in (-14, 0, 14):
            b += [line(x + d, Y(s), x + d, Y(h + m.INTO_CAP_BEAM), "steel"), line(x + d + 4, Y(-m.STARTER_FOOT), x + d + 4, Y(s + m.LAP), "steel starter")]
        b += [line(x + 32, Y(s), x + 32, Y(s + m.LAP), "dim"), text(x + 38, Y(s + m.LAP / 2) + 4, t(part + ".lap", m.LAP), "start", "measure"),
              text(x, 394, t(part + ".h", h))]
    return svg(370, 402, "the lap on both heights", b)


def two_types(split):
    b = []
    for j, (x, h, d) in enumerate(((60, low, 1500), (150, low, 1500), (240, high, 1800), (330, high, 1800))):
        w, tall = d * 0.022, h * 0.014
        b += [rect(x - 36, 170, 72, 26, "concrete"), rect(x - w / 2, 170 - tall, w, tall, "concrete")]
        b += [line(x + e * w * .3, 192, x + e * w * .3, 140, "steel starter" if j < 2 else "steel hit") for e in (-1, 1)]
        b += [text(x, 170 - tall - 8, "PR-A" if j < 2 else "PR-B"), text(x, 214, ("PC-A" if j < 2 or not split else "PC-B"))]
    return svg(390, 224, "four caps, two pier types", b)


def options(items):
    out = []
    for i, (title, picture, words) in enumerate(items):
        badge = '<p class="badge">الموصى به</p>' if i == 0 else ""
        out.append(f'<article class="option{" recommended" if i == 0 else ""}">{badge}<h3>{title}</h3>' + (f"<figure>{picture}</figure>" if picture else "") + f"<p>{words}</p></article>")
    return '<div class="options">' + "".join(out) + "</div>"

n("LAYERS", 5); n("kg_low", m.lap(low, 0)["kg"]); n("whole", m.whole(high)["length"])
n("capkinds", 2); n("one_rows", 1 + 5); n("two_rows", 2 * (1 + 5)); n("caps", 4)
foot, mid = lapped("foot", lambda h: 0), lapped("mid", m.middle)
S = lambda key: n(key)
body = f"""
<section id="names"><h2>أسماء العناصر: جمع ولا مفرد؟</h2>
<p>الكلام عن العناوين في القائمة الجانبية. اسم عمود في جدول أو عنوان رسمة بيتكلم عن حاجة واحدة، فيفضل مفرد في الحالتين: عمود <span dir="ltr">Pile cap</span> جوه جدول الـ Piers.</p>
{options([
 ("أ · جمع في القائمة", side_list(plural), 'العنوان تحته كل خوازيق المشروع، مش خازوق واحد. قائمة أنواع العناصر في Revit مكتوبة بالجمع: <span dir="ltr">Piers, Abutments, Columns, Walls, Floors</span>. وRebarX النهارده مكتوب فيه Piles.'),
 ("ب · مفرد في القائمة", side_list(str), "زي ما اتفقنا قبل كده. أقصر شوية، والعنوان يبقى اسم نوع العنصر."),
])}
<details><summary>الـ{n("names")} اسم بالجمع</summary><p dir="ltr">{", ".join(plural(s) for s in SINGLE)}</p></details></section>
<section id="shapes"><h2>أشكال الـ Pier: نبدأ بإيه؟</h2>
<p>الشكلين الأولانيين فيهم نفس الحديد: {n("count")} سيخ H{n("bar")}.</p>
{options([
 ("أ · الدائري والمستطيل مع بعض", rectangle_section(), f'المستطيل {n("long")} × {n("short")} مم محتاج في كل مستوى كانة و{n("cross")} كانات داخلية (الأخضر)، لأن كل سيخ بعيد عن اللي جنبه أكتر من {n("clear")} مم صافي (<code>ACI 318-25, 25.7.2.3</code>). ونفس الحساب يخدم الـ Column بعدين.'),
 ("ب · الدائري الأول، والمستطيل بعده", round_section(), f'قطر {n("D")} مم: كانة واحدة في كل مستوى ومفيش كانات داخلية. أسرع، بس الـ Pier المستطيل يستنى.'),
 ("ج · كل الأشكال من الأول", other_shapes(), "البيضاوي والمفرغ والحائطي كمان. الحائطي له قواعد حديد تانية في AASHTO، والمفرغ له وشين حديد. أطول خطة."),
])}</section>
<section id="lap"><h2>وصلة حديد الـ Pier مع الأشاير: فين؟</h2>
<p>نوع واحد وارتفاعين: {n("low")} و{n("high")} مم. الأخضر أشاير، والأزرق حديد الـ Pier. الوصلة {n("lap")} مم، وده اللي RebarX بيحسبه لـ H{n("bar")} لما تسيبها فاضية. الوزن واحد في الاختيارات التلاتة: {n("kg_low")} كجم للارتفاع {n("low")}.</p>
<p>تنبيه: في مناطق الزلازل العالية، <code>AASHTO LRFD 5.11.4.1.6</code> بيمنع وصلة التراكب في حديد العمود خالص، ويطلب وصلات ميكانيكية أو لحام. دي مش في أول نسخة في أي اختيار.</p>
{options([
 ("أ · تحت، ولو كتبت منسوب تاني يمشي عليه", foot, f'الأشاير طول واحد للارتفاعين: {S("foot.8000.starter")} مم. والأسياخ {S("foot.8000.bar")} و{S("foot.9500.bar")} مم. في المشروع الزلزالي تكتب منسوب بداية الوصلة، فتطلع زي الاختيار ج.'),
 ("ب · تحت دايما", foot.replace("the lap on both heights", "the lap at the foot"), "نفس الرسمة، ومن غير خانة للمنسوب. ما ينفعش للأعمدة الزلزالية الخاصة: <code>ACI 318-25, 18.7.4.4</code> بيسمح بالوصلة في النص الأوسط من الارتفاع بس."),
 ("ج · في النص دايما", mid, f'الأشاير تطلع طولين: {S("mid.8000.starter")} و{S("mid.9500.starter")} مم، وتفضل واقفة عالية فوق القاعدة. والأسياخ {S("mid.8000.bar")} و{S("mid.9500.bar")} مم.'),
])}</section>
<section id="caps"><h2>نوعين Pier فوق نفس نوع الـ Pile cap</h2>
<p>إنت اخترت إن الأشاير تيجي من الـ Pier. هنا {n("caps")} قواعد متساوية في كل حاجة، بس فوقها نوعين Pier، فالأشاير نوعين (الأخضر والأحمر).</p>
{options([
 ("أ · نوع قاعدة واحد، والأشاير بتتفصّل حسب الـ Pier", two_types(False), f'حديد القاعدة يتكتب مرة: {n("one_rows")} صفوف. لوحة واحدة، وفيها جدول صغير: القواعد اللي فوقها PR-A أشايرها كذا، واللي فوقها PR-B أشايرها كذا.'),
 ("ب · لازم نوعين قاعدة", two_types(True), f'نفس الحديد يتكتب مرتين: {n("two_rows")} صف، ولوحتين. RebarX يطلع تحذير لحد ما تفصلهم. اللوحة أبسط، لكن أي تعديل يتعمل مرتين.'),
])}</section>"""

CSS = (CAP / "page.css").read_text(encoding="utf-8") + "svg text.quiet{fill:var(--mute)}svg .steel{fill:none}details p{margin-top:8px}\n"
page = f"""<!DOCTYPE html><html lang="ar" dir="rtl"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>Pier reinforcement choices</title><meta name="claude:search" content="Choices for detailing bridge pier reinforcement in RebarX, in Arabic: element names, pier shapes, where the bars lap the starters, and two pier types on one pile cap type.">
<style>{CSS}</style></head><body><p id="layout-check" role="status" hidden></p>
<header><h1>تسليح الـ Pier: الاختيارات</h1><p class="lead">المثال هو الكوبري بتاع صور النافذة: Pier قطر {n("D")} مم، بـ {n("count")} سيخ H{n("bar")} وكانات H{n("hoop")}. الأرقام دي مثال، مش تصميم.</p></header>
<main>{body}</main><script>{(CAP / "overlap.js").read_text(encoding="utf-8")}</script></body></html>"""
print(check(page, v), "numbers checked")
(HERE / "index.html").write_text(page, encoding="utf-8", newline="\n")
