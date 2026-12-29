"""Builds index.html: python -X utf8 build.py. Every number is put from cap_model.py and checked by mbi_ask_builder.check."""
import html, pathlib, sys
HERE = pathlib.Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import cap_model as m
from mbi_ask_builder import Values, check

v = Values()
def n(key, value=None, digits=0, tag="span"):
    if value is not None: v.put(key, value)
    return v.show(key, digits, tag)
def t(key, value=None, digits=0): return n(key, value, digits, "tspan")

steel, clash = m.steel(), m.clashes()
n("L", m.SIZE); n("h", m.CAP["h"]); n("emb", m.CAP["embed"]); n("dia", m.PILE["dia"]); n("sp", m.PILE["spacing"])
n("bd", m.BOT[0]); n("bs", m.BOT[1]); n("td", m.TOP[0]); n("ts", m.TOP[1]); n("sd", m.SIDE[0]); n("ss", m.SIDE[1])
n("npile", 4); n("pbars", m.PILE["bars"]); n("proj", m.PILE["project"])


def svg(w, h, name, body, cls=""):
    return f'<svg class="{cls}" viewBox="0 0 {w:.0f} {h:.0f}" role="img" aria-label="{name}">{"".join(body)}</svg>'
def poly(pts, cls): return f'<path class="{cls}" d="M{"L".join(f"{x:.1f} {y:.1f}" for x, y in pts)}Z"/>'
def line(x1, y1, x2, y2, cls): return f'<path class="{cls}" d="M{x1:.1f} {y1:.1f}L{x2:.1f} {y2:.1f}"/>'
def dot(x, y, r, cls): return f'<circle class="{cls}" cx="{x:.1f}" cy="{y:.1f}" r="{r:.1f}"/>'
def text(x, y, s, anchor="middle", cls=""): return f'<text class="{cls}" x="{x:.1f}" y="{y:.1f}" text-anchor="{anchor}">{s}</text>'


def shape(name, f, key):
    outline, piles = f()
    lines, lengths = m.mat(outline)
    xs, ys = [p[0] for p in outline], [p[1] for p in outline]
    k = 300 / max(max(xs) - min(xs), max(ys) - min(ys))
    X, Y = (lambda x: 20 + (x - min(xs)) * k), (lambda y: 16 + (max(ys) - y) * k)
    b = [poly([(X(x), Y(y)) for x, y in outline], "concrete")]
    b += [dot(X(x), Y(y), m.PILE["dia"] / 2 * k, "pile") for x, y in piles]
    b += [line(X(a), Y(at), X(z), Y(at), "steel thin") if ax == 0 else line(X(at), Y(a), X(at), Y(z), "steel thin") for ax, at, a, z in lines]
    n(key + ".piles", len(piles)); n(key + ".bars", len(lines)); n(key + ".lengths", len(lengths))
    return svg(340, 16 + (max(ys) - min(ys)) * k + 16, name, b)


def clash_plan():                       # one pile's head, with the mat over it
    k, cx, cy, half = 0.27, -m.PILE["spacing"] / 2, -m.PILE["spacing"] / 2, 640
    P = lambda x, y: (185 + (x - cx) * k, 185 - (y - cy) * k)
    b = [dot(*P(cx, cy), m.PILE["dia"] / 2 * k, "pile")]
    for axis in (0, 1):
        for p in clash["at"]:
            if abs(p - cx) > half: continue
            cls = "steel hit" if p in clash["met_at"][axis] else "steel"
            b.append(line(*P(p, cy - half), *P(p, cy + half), cls) if axis == 0 else line(*P(cx - half, p), *P(cx + half, p), cls))
    for x, y in m.pile_bars(cx, cy):
        b.append(dot(*P(x, y), 6, "bar hit" if any(abs(x - q[0]) < 1 and abs(y - q[1]) < 1 for q in clash["hit_at"]) else "bar"))
    return svg(370, 370, "the mat over one pile head", b)


def section(extra=True, scale=0.125):
    k, x0, top = scale, 60, 175
    S, h = m.SIZE, m.CAP["h"]
    X, Y = (lambda x: x0 + (x + S / 2) * k), (lambda z: top + (h - z) * k)    # z from the soffit
    c, e = m.CAP["cover"], m.CAP["embed"]
    b = [poly([(X(-S/2), Y(0)), (X(S/2), Y(0)), (X(S/2), Y(h)), (X(-S/2), Y(h))], "concrete")]
    r = m.PILE["dia"] / 2
    for p in (-m.PILE["spacing"] / 2, m.PILE["spacing"] / 2):
        b.append(poly([(X(p - r), Y(-600)), (X(p + r), Y(-600)), (X(p + r), Y(e)), (X(p - r), Y(e))], "pile"))
        for a in (-1, -.5, 0, .5, 1):
            q = p + a * m.cage_radius(); b.append(line(X(q), Y(-600), X(q), Y(e + m.PILE["project"]), "steel pilebar"))
    i = S / 2 - c
    zb, zt = e + 12, h - c - 8
    b.append(f'<path class="steel" d="M{X(-i):.1f} {Y(zb + m.BOT[2]):.1f}V{Y(zb):.1f}H{X(i):.1f}V{Y(zb + m.BOT[2]):.1f}"/>')
    b.append(f'<path class="steel" d="M{X(-i):.1f} {Y(zt - m.TOP[2]):.1f}V{Y(zt):.1f}H{X(i):.1f}V{Y(zt - m.TOP[2]):.1f}"/>')
    b += [dot(X(p), Y(zb + 38), 1.8, "bar") for p in m.places(S, m.BOT[0], m.BOT[1], c)]
    b += [dot(X(p), Y(zt - 26), 1.5, "bar") for p in m.places(S, m.TOP[0], m.TOP[1], c)]
    lev = steel["side"]["levels"]
    b += [dot(X(s * (i - 12)), Y(150 + (j + 1) * (1418 - 150) / (lev + 1)), 2.2, "bar side") for j in range(lev) for s in (-1, 1)]
    if extra:
        b.append(poly([(X(-450), Y(h)), (X(450), Y(h)), (X(450), Y(h + 1150)), (X(-450), Y(h + 1150))], "concrete"))
        for s in (-1, 1):
            b.append(f'<path class="steel starter" d="M{X(s*390):.1f} {Y(h + 1000):.1f}V{Y(165):.1f}H{X(s*790):.1f}"/>')
        b += [line(X(s * 130), Y(165), X(s * 130), Y(h + 1000), "steel starter") for s in (-1, 1)]
        for q in (-1000, 1000):
            b.append(f'<path class="steel chair" d="M{X(q-150):.1f} {Y(160):.1f}H{X(q-75):.1f}V{Y(1400):.1f}H{X(q+75):.1f}V{Y(160):.1f}H{X(q+150):.1f}"/>')
        b += [text(X(560), Y(h + 700), "Column starters", "start"), text(X(1100), Y(760), "Chair", "start")]
    b += [text(X(-S/2) + 4, Y(h) - 8, f'Top: H{t("td")} @ {t("ts")}', "start"), text(X(0), Y(-330), f'Bottom: H{t("bd")} @ {t("bs")}'),
          text(X(-S/2) + 4, Y(0) + 18, f'Side: H{t("sd")} @ {t("ss")}', "start"),
          line(X(S/2) + 14, Y(0), X(S/2) + 14, Y(h), "dim"), text(X(S/2) + 20, Y(h/2), t("h"), "start", "measure"),
          line(X(-S/2), Y(-600) + 12, X(S/2), Y(-600) + 12, "dim"), text(X(0), Y(-600) + 28, t("L"), "middle", "measure")]
    return svg(x0 + S * k + 70, Y(-600) + 40, "section through the cap", b, "wide")


def sheet(kind):                        # an A1 sheet at 0.6 px a mm; the side column is RebarX's 150 mm
    k = 0.6; W, H = 841 * k, 594 * k
    b = [f'<rect class="paper" x="1" y="1" width="{W:.0f}" height="{H:.0f}"/>',
         f'<rect class="outline" x="{10*k:.1f}" y="{10*k:.1f}" width="{821*k:.1f}" height="{574*k:.1f}"/>', line(681*k, 10*k, 681*k, 584*k, "outline"),
         text(756*k, 300*k, "Notes, title")]
    def plan(x, y, s, label, split=False):
        w = m.SIZE / s * k; x, y = x * k, y * k
        b.append(f'<rect class="concrete" x="{x:.1f}" y="{y:.1f}" width="{w:.1f}" height="{w:.1f}"/>')
        for px, py in m.piles():
            b.append(dot(x + (px + m.SIZE/2)/s*k, y + (py + m.SIZE/2)/s*k, m.PILE["dia"]/2/s*k, "pile"))
        for f in (.2, .5, .8):
            b.append(line(x + 3, y + w*f, x + w - 3, y + w*f, "steel")); b.append(line(x + w*f, y + 3, x + w*f, y + w - 3, "steel"))
        if split: b.append(line(x + w/2, y - 6, x + w/2, y + w + 6, "dim"))
        b.append(text(x + w/2, y + w + 15, label))
    def sect(x, y, s, label):
        w, h = m.SIZE/s*k, m.CAP["h"]/s*k; x, y = x*k, y*k
        b.append(f'<rect class="concrete" x="{x:.1f}" y="{y + 20:.1f}" width="{w:.1f}" height="{h:.1f}"/>')
        b.append(f'<rect class="concrete" x="{x + w/2 - 450/s*k:.1f}" y="{y:.1f}" width="{900/s*k:.1f}" height="20"/>')
        b.append(line(x + 4, y + 20 + h - 7, x + w - 4, y + 20 + h - 7, "steel")); b.append(line(x + 4, y + 25, x + w - 4, y + 25, "steel"))
        for p in (-1800, 1800): b.append(f'<rect class="pile" x="{x + (p + m.SIZE/2 - 600)/s*k:.1f}" y="{y + 20 + h - 100/s*k:.1f}" width="{1200/s*k:.1f}" height="22"/>')
        b.append(text(x + w/2, y + 20 + h + 36, label))
    def bbs(x, y, w, h, label="Bar schedule"):
        x, y, w, h = x*k, y*k, w*k, h*k
        b.append(f'<rect class="outline" x="{x:.1f}" y="{y:.1f}" width="{w:.1f}" height="{h:.1f}"/>')
        b.extend(line(x, y + h*i/6, x + w, y + h*i/6, "grid") for i in range(1, 6)); b.append(text(x + w/2, y - 6, label))
    if kind == "A":
        s = n("A.scale", 25) and 25
        plan(70, 40, s, "Bottom bars"); plan(370, 40, s, "Top bars")
        sect(70, 290, s, "Section A-A"); sect(370, 290, s, "Section B-B"); bbs(60, 505, 600, 72)
    elif kind == "B":
        s = n("B.scale", 20) and 20
        plan(40, 60, s, "Bottom bars | Top bars", True); sect(355, 60, s, "Section A-A"); sect(355, 230, s, "Section B-B"); bbs(60, 460, 600, 105)
    else:
        s = n("C.scale", 50) and 50
        for i, y in enumerate((40, 320)):
            plan(40, y, s, "Bottom"); plan(200, y, s, "Top"); sect(360, y, s, "Section"); bbs(500, y + 15, 165, 110)
    return svg(W + 2, H + 2, "sheet " + kind, b, "wide")


def options(items):
    out = []
    for i, (title, picture, words) in enumerate(items):
        badge = '<p class="badge">الموصى به</p>' if i == 0 else ""
        out.append(f'<article class="option{" recommended" if i == 0 else ""}">{badge}<h3>{title}</h3>' + (f"<figure>{picture}</figure>" if picture else "") + f"<p>{words}</p></article>")
    return '<div class="options">' + "".join(out) + "</div>"


def table(head, rows):
    return '<table dir="ltr"><tr>' + "".join(f"<th>{h}</th>" for h in head) + "</tr>" + "".join("<tr>" + "".join(f"<td>{c}</td>" for c in r) + "</tr>" for r in rows) + "</table>"

n("caps", 12); n("types", 3); n("layers", 5)
n("bytype", 3 + 3 * 5 + 12); n("bycap", 12 + 12 * 5)
k = steel
for key, part in k.items():
    n(key + ".n", part["n"]); n(key + ".L", part["L"]); n(key + ".kg", part["kg"])
base = k["bottom"]["kg"] + k["top"]["kg"] + k["side"]["kg"]
n("base", base); n("with_starters", base + k["starters"]["kg"]); n("with_all", base + k["starters"]["kg"] + k["chairs"]["kg"])
spmet, sptried = m.clashing_spacings(); n("spmet", spmet); n("sptried", sptried)
n("mat", clash["mat"]); n("met", clash["met"]); n("allbars", clash["bars"]); n("hit", clash["hit"]); n("shift", clash["shift"]); n("tol", m.TOLERANCE)

sq, tri, el = shape("rectangle", m.square, "sq"), shape("three piles", m.triangle, "tri"), shape("an L", m.elbow, "el")
body = f"""
<section id="shapes"><h2>أشكال القواعد: نبدأ بإيه؟</h2>
<p>الرسم للشبكة السفلية H{n("bd")}@{n("bs")} فوق خوازيق قطر {n("dia")} والمسافة بينها {n("sp")} مم.</p>
{options([
 ("أ · المستطيل الأول، والمثلث بعده في نفس الخطة", sq, f'{n("sq.bars")} سيخ، وكلهم بطول واحد. يغطي اتنين وأربعة وخمسة وستة خوازيق وأكتر. الحساب نفسه يتبني لأي شكل من الأول، فمفيش حاجة تتبني مرتين.'),
 ("ب · المستطيل والمثلث مع بعض في أول نسخة", tri, f'{n("tri.piles")} خوازيق: {n("tri.bars")} سيخ بـ {n("tri.lengths")} طول مختلف. محتاج الأول قرار: نجمّع الأطوال، ولا نرص الحديد في تلات اتجاهات فوق الخوازيق؟'),
 ("ج · أي شكل بنقط الأركان من الأول", el, f'مثال حرف L بـ {n("el.piles")} خوازيق: {n("el.bars")} سيخ بطولين. لازم تكتب إحداثيات كل ركن لكل قاعدة، حتى المستطيلة.'),
])}</section>
<section id="types"><h2>الحديد يتكتب مرة لكل نوع، ولا لكل قاعدة؟</h2>
<p>مثال: {n("caps")} قاعدة من {n("types")} أنواع، وكل قاعدة لها {n("layers")} طبقات حديد (سفلي في الاتجاهين، وعلوي في الاتجاهين، وجوانب).</p>
{options([
 ("أ · مرة لكل نوع", table(["Cap", "Type"], [["C-01", "PC1"], ["C-02", "PC1"], ["C-03", "PC2"]]).replace("C-01", "C-a").replace("C-02", "C-b").replace("C-03", "C-c").replace("PC1", "PC-A").replace("PC2", "PC-B"), f'{n("bytype")} صف. لوحة وجدول حديد لكل نوع، ومكتوب عليهم عدد القواعد. زي الخوازيق بالظبط: نوع، وتحته الخوازيق بتاعته.'),
 ("ب · لكل قاعدة لوحدها", table(["Cap", "Layer", "Bar"], [["C-a", "Bottom X", "H…"], ["C-a", "Bottom Y", "H…"], ["C-b", "Bottom X", "H…"]]), f'{n("bycap")} صف. أي تعديل يتكرر في كل القواعد المتشابهة.'),
])}</section>
<section id="clash"><h2>سيخ الشبكة وقع على سيخ طالع من الخازوق: RebarX يعمل إيه؟</h2>
<div class="two"><figure>{clash_plan()}</figure><div>
<p>ده راس خازوق واحد من فوق. الأحمر هو اللي متخبط.</p>
<p>في القاعدة كلها: {n("met")} سيخ من {n("mat")} في الشبكة بيخبط في {n("hit")} سيخ من {n("allbars")} طالعين من الخوازيق. أكبر تداخل {n("shift")} مم بس.</p>
<p>لكن مكان الخازوق نفسه في الموقع مسموح يفرق {n("tol")} مم (القيمة اللي RebarX بيبدأ بها). يعني أي مكان نحسبه بالمللي على اللوحة هيتغير في الموقع.</p></div></div>
{options([
 ("أ · يرسم المسافات زي ما اتكتبت، ويكتب ملاحظة", "", "اللوحة تطلع عادي، وعليها: يتزحزح سيخ الشبكة في الموقع ليمر بجوار سيخ الخازوق. العدد والأطوال والأوزان ما بتتغيرش."),
 ("ب · يزحزح الأسياخ بنفسه على الرسمة", "", f'{n("met")} سيخ يتحركوا من مكانهم، والمسافات تبقى مش متساوية، مع تحذير بالسبب. الرسمة أدق من الموقع نفسه.'),
 ("ج · يوقف الرسم زي تداخل أسياخ الخازوق", "", f'القاعدة دي مش هتطلع لها لوحة. ولو غيرت المسافة، {n("spmet")} من {n("sptried")} مسافات معتادة برضه بتخبط.'),
])}</section>
<section id="parts"><h2>أول نسخة فيها إيه غير الشبكتين والجوانب؟</h2>
<figure>{section()}</figure>
{options([
 ("أ · أشاير العمود والكراسي معاهم", "", f'حوالي {n("with_all")} كجم للقاعدة: الشبكتين والجوانب {n("base")}، والأشاير {n("starters.kg")} ({n("starters.n")} سيخ H{n("bd")}، من غير الكانات)، والكراسي حوالي {n("chairs.kg")} ({n("chairs.n")} كرسي). كل صنف اختياري.'),
 ("ب · أشاير العمود، والكراسي بعدين", "", f'{n("with_starters")} كجم. الكراسي ({n("chairs.kg")} كجم تقريبا) تتحسب برة RebarX.'),
 ("ج · الشبكتين والجوانب بس", "", f'{n("base")} كجم. الأشاير تيجي مع تسليح الأعمدة لو اتعمل.'),
])}</section>
<section id="sheet"><h2>لوحة القاعدة شكلها إيه؟</h2>
<p>الرسم على مقاس <code>A1</code> الحقيقي، وعمود الملاحظات زي لوحة الخازوق.</p>
{options([
 ("أ · لوحة لكل نوع، ومسقطين", sheet("A"), f'مسقط للسفلي ومسقط للعلوي وقطاعين وجدول الحديد، مقياس <span dir="ltr">1:{n("A.scale")}</span>. كل شبكة تتقري لوحدها.'.replace("1:", '<code>1:</code>')),
 ("ب · لوحة لكل نوع، ومسقط واحد نصين", sheet("B"), f'نص المسقط سفلي ونصه علوي، مقياس <span dir="ltr"><code>1:</code>{n("B.scale")}</span>. الرسم أكبر، لكنه ما ينفعش لو الحديد مش متماثل.'),
 ("ج · نوعين في اللوحة", sheet("C"), f'لوحات أقل، لكن المقياس <span dir="ltr"><code>1:</code>{n("C.scale")}</span> والأرقام بتزحم.'),
])}</section>"""

CSS = (HERE / "page.css").read_text(encoding="utf-8")
page = f"""<!DOCTYPE html><html lang="ar" dir="rtl"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>Pile cap reinforcement choices</title><meta name="claude:search" content="Choices for detailing pile cap reinforcement in RebarX, in Arabic: cap shapes, cap types, mat bars that meet pile bars, starters and chairs, and the sheet's layout. Each choice is drawn to scale.">
<style>{CSS}</style></head><body><p id="layout-check" role="status" hidden></p>
<header><h1>تسليح الـ pile cap: الاختيارات</h1><p class="lead">المثال: قاعدة على {n("npile")} خوازيق قطر {n("dia")}، مقاسها {n("L")} × {n("L")} وسمكها {n("h")} مم. الخوازيق والسمك من أول حالة تجربة في RebarX؛ مقاس القاعدة وحديدها مثال.</p></header>
<main>{body}</main><script>{(HERE / "overlap.js").read_text(encoding="utf-8")}</script></body></html>"""
print(check(page, v), "numbers checked")
(HERE / "index.html").write_text(page, encoding="utf-8", newline="\n")
