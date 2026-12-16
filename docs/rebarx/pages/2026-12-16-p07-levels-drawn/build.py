"""P-07 «levels differ within a type»: three readings drawn for the owner (RebarX, issue #592).

    python -I build.py [<repo> [index.html]]

The inputs are typed once (PILES, TYPE below). Every other number is computed here, kept in mbi-ask's `Values`
(builder/build.py, copied beside this file as mbi_ask_builder.py) through `S`, and written in an element that names its
key; `check` reads the finished page back and stops the build when a number on the page differs from its value or stands
with nothing tying it to a value. Names that hold digits (A-03, P2, P2a, P-05) are written through `N`.

The model is tools/rebarx/pile_model.py, imported as
docs/rebarx/pages/2026-12-16-drawing-sheet-elevation-drawn/build.py imports it. The cited source lines are read and
asserted, so a citation that drifts stops the build.
"""
import html
import importlib.util
import os
import sys
from html.parser import HTMLParser

HERE = os.path.dirname(os.path.abspath(__file__))
ARGS = [a for a in sys.argv[1:] if not a.startswith("--")]
REPO = ARGS[0] if ARGS else os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "..", ".."))
OUT = ARGS[1] if len(ARGS) > 1 else os.path.join(HERE, "index.html")

sys.path.insert(0, os.path.join(REPO, "tools", "rebarx"))
import pile_model as m  # noqa: E402

_spec = importlib.util.spec_from_file_location("mbi_ask_builder", os.path.join(HERE, "mbi_ask_builder.py"))
sk = importlib.util.module_from_spec(_spec)
sys.modules["mbi_ask_builder"] = sk          # its dataclasses look their module up there
_spec.loader.exec_module(sk)

DOT, MINUS, EM_DASH, LE = chr(0x00B7), chr(0x2212), chr(0x2014), chr(0x2264)


def esc(text):
    return html.escape(str(text), quote=True)


# ---- every number through a value (as the drawing-sheet page's S, N, Numbers, check) -------------------------------

V = sk.Values()


def S(key, value, digits=0, tag="span"):
    """The value, kept under `key`, written to `digits` places in an element that names the key."""
    V.put(key, value)
    x = V.get(key)
    text = f"{abs(x):.{digits}f}"
    if x < 0 and float(text) != 0:
        text = MINUS + text
    return f'<{tag} data-key="{key}">{text}</{tag}>'


def N(text, tag="span"):
    """A name that holds digits: a pile mark, a type, a rule id."""
    return f'<{tag} data-name="">{esc(text)}</{tag}>'


class Numbers(HTMLParser):
    """mbi-ask's reader (builder/build.py:198-227), with an element marked data-name read as a name."""

    def __init__(self):
        super().__init__(convert_charrefs=True)
        self.open, self.found = [], []

    def handle_starttag(self, tag, attrs):
        attrs = dict(attrs)
        self.open.append((tag, attrs.get("data-key"), "data-name" in attrs))

    def handle_endtag(self, tag):
        for i in range(len(self.open) - 1, -1, -1):
            if self.open[i][0] == tag:
                del self.open[i:]
                return

    def handle_data(self, data):
        if any(tag in sk.NOT_READ or name for tag, _, name in self.open):
            return
        key = next((key for _, key, _ in reversed(self.open) if key), None)
        self.found += [(key, x.group()) for x in sk.NUMBER.finditer(data)]


def check(page):
    """mbi-ask's check (builder/build.py:230-262), with names read as names."""
    reader = Numbers()
    reader.feed(page)
    reader.close()
    wrong = []
    for key, text in reader.found:
        if key is None:
            wrong.append(f"{text!r} stands on the page with nothing tying it to a value")
        elif key not in V:
            wrong.append(f"{text!r} names {key}, which was never given")
        else:
            shown = float(text.replace(",", "").replace(MINUS, "-"))
            value = V.get(key)
            if abs(shown - value) > 0.5 * 10 ** -len(text.partition(".")[2]) + 1e-9 * max(1, abs(value)):
                wrong.append(f"{text!r} stands for {key}, and the value is {value!r}")
    if not reader.found:
        wrong.append("the page shows no number")
    if wrong:
        raise sk.BuildError("the page does not match its values:\n  " + "\n  ".join(wrong))
    return reader.found


# ---- the cited sources, read and asserted ---------------------------------------------------------------------------

def line(path, n):
    with open(os.path.join(REPO, path), encoding="utf-8") as fh:
        return fh.read().splitlines()[n - 1]


CS = "modules/rebarx/mbi.rebarx.core/PileScheduleBuilder.cs"
PY = "tools/rebarx/pile_model.py"
V25 = "docs/rebarx/pages/2026-12-16-piles-module-concept-v25/v25.html"
SHEET = "docs/rebarx/pages/2026-12-16-drawing-sheet-elevation-drawn/build.py"
assert "private void Levels(" in line(CS, 373)
assert "double length = (cutOff - toe) * 1000;" in line(CS, 393)
assert "if (type.Row.CageLength <= length + Tol) return;" in line(CS, 394)
assert "PileRules.LevelsDoNotHoldCage" in line(CS, 395)
assert 't["cageLength"] > (cut_off - toe) * 1000' in line(PY, 352)
assert "r[5]" in line(V25, 631) and "so their cut lengths differ" in line(V25, 631)
assert "Cut-off" in line(SHEET, 633) and "Toe" in line(SHEET, 633)
for path in (CS, PY):
    with open(os.path.join(REPO, path), encoding="utf-8") as fh:
        assert "P-07" not in fh.read(), path          # P-07 is not in the core or the model yet

# ---- the inputs, typed once -----------------------------------------------------------------------------------------

TYPE = dict(mark="P2", diameter=900.0, cover=75.0, cageLength=12000.0)
PILES = [("A-03", -2.00, -14.50), ("B-01", -2.00, -15.50), ("C-01", -3.00, -15.50)]   # mark, cut-off (m), toe (m)
CAGE = TYPE["cageLength"]

# ---- computed -------------------------------------------------------------------------------------------------------

LENGTH = {mk: round((co - toe) * 1000, 6) for mk, co, toe in PILES}     # PileScheduleBuilder.cs:393
LEFT = {mk: LENGTH[mk] - CAGE for mk in LENGTH}                         # below the cage, hung from the cut-off
assert [LENGTH[mk] for mk, _, _ in PILES] == [12500.0, 13500.0, 12500.0], LENGTH


def split(key):
    """The proposed split: piles grouped by `key`, groups named P2a, P2b, ... in order of their first pile."""
    groups = {}
    for p in PILES:
        groups.setdefault(key(p), []).append(p[0])
    return [(TYPE["mark"] + chr(ord("a") + i), k, marks) for i, (k, marks) in enumerate(groups.items())]


OPTIONS = {
    1: split(lambda p: LENGTH[p[0]]),
    2: split(lambda p: p[2]),
    3: split(lambda p: (p[1], p[2])),
}
assert [g[2] for g in OPTIONS[1]] == [["A-03", "C-01"], ["B-01"]], OPTIONS[1]
assert [g[2] for g in OPTIONS[2]] == [["A-03"], ["B-01", "C-01"]], OPTIONS[2]
assert [g[2] for g in OPTIONS[3]] == [["A-03"], ["B-01"], ["C-01"]], OPTIONS[3]
GROUP_OF = {o: {mk: i for i, (_, _, marks) in enumerate(gs) for mk in marks} for o, gs in OPTIONS.items()}
N_LENGTHS = len(set(LENGTH.values()))
assert N_LENGTHS == 2
# Option 2's second group holds two lengths; option 1 and 3 hold one each.
SPREAD2 = {name: max(LENGTH[mk] for mk in marks) - min(LENGTH[mk] for mk in marks) for name, _, marks in OPTIONS[2]}
assert SPREAD2 == {"P2a": 0.0, "P2b": 1000.0}, SPREAD2
for o in (1, 3):
    assert all(len({LENGTH[mk] for mk in marks}) == 1 for _, _, marks in OPTIONS[o])
# Option 1's first group holds two level pairs.
assert len({(co, toe) for mk, co, toe in PILES if mk in OPTIONS[1][0][2]}) == 2

# The model: P2 of the drawing-sheet page's project() (its build.py:123-127), with these three piles, run in memory.
CASE = dict(
    preferences=m.preferences(),
    types=[dict(TYPE, piles=len(PILES))],
    longitudinal=[{"type": "P2", "from": 0.0, "to": 12000.0, "count": 12, "bar": 20.0}],
    spiral=[{"type": "P2", "from": 0.0, "to": 12000.0, "bar": 10.0, "pitch": 150.0}],
    ring=[{"type": "P2", "from": 0.0, "to": 12000.0, "bar": 16.0, "spacing": 2000.0}],
    piles=[dict(g, mark=mk, cutOff=co, toe=toe)
           for g, (mk, co, toe) in zip(m.grid("Q", "P2", len(PILES), x0=1100.0, y0=2100.0), PILES)],
)
RESULT = m.schedule(CASE)
ISSUES = RESULT["issues"]
assert not [i for i in ISSUES if i["severity"] == "Error"], ISSUES
assert not [i for i in ISSUES if i["rule"] == "P-05"], ISSUES
assert all(CAGE <= LENGTH[mk] for mk in LENGTH)
OTHER_ISSUES = sorted({i["rule"] for i in ISSUES})
assert OTHER_ISSUES == [], ISSUES

# ---- the drawing ----------------------------------------------------------------------------------------------------

def f(x):
    return f"{x:.1f}".rstrip("0").rstrip(".")


W, H = 670, 486
Y0, K = 52.0, 26.0                       # px of level 0, px per metre
CX = [170.0, 350.0, 530.0]               # the three shafts
SW, CW = 30.0, 20.0                      # shaft and cage width, drawn (not to scale across)
DEEPEST = min(toe for _, _, toe in PILES)
TICKS = list(range(0, int(DEEPEST) - 2, -1))            # 0 .. -16
assert TICKS[-1] == -16


def Y(level):
    return Y0 - level * K


def main_svg():
    o = [f'<svg viewBox="0 0 {W} {H}" role="img" aria-label="The three piles of P2 to one level scale">']
    ax = 58.0
    o.append(f'<path d="M{f(ax)} {f(Y(0))}V{f(Y(TICKS[-1]))}" class="tick" stroke-width="1"/>')
    o.append(f'<text x="{f(ax)}" y="{f(Y0 - 22)}" text-anchor="middle" class="mut">level (m)</text>')
    for t in TICKS:
        major = t % 2 == 0
        o.append(f'<path d="M{f(ax - (7 if major else 4))} {f(Y(t))}h{7 if major else 4}" class="tick" stroke-width="1"/>')
        if major:
            o.append(f'<text x="{f(ax - 10)}" y="{f(Y(t) + 4)}" text-anchor="end" class="mut">{S(f"tick.{t}", t, tag="tspan")}</text>')
    o.append(f'<path d="M{f(ax)} {f(Y(0))}H{W - 12}" class="faint" stroke-dasharray="4 4" stroke-width="1"/>')
    for cx, (mk, co, toe) in zip(CX, PILES):
        top, bot = Y(co), Y(toe)
        cage_bot = Y(co - CAGE / 1000)
        o.append(f'<text x="{f(cx)}" y="{f(Y0 - 22)}" text-anchor="middle" font-weight="700">{N(mk, "tspan")}</text>')
        o.append(f'<rect x="{f(cx - SW / 2)}" y="{f(top)}" width="{f(SW)}" height="{f(bot - top)}" class="conc"/>')
        o.append(f'<rect x="{f(cx - SW / 2)}" y="{f(cage_bot)}" width="{f(SW)}" height="{f(bot - cage_bot)}" class="left"/>')
        o.append(f'<rect x="{f(cx - CW / 2)}" y="{f(top)}" width="{f(CW)}" height="{f(cage_bot - top)}" class="cage"/>')
        # the length, a dimension on the left
        dx = cx - SW / 2 - 12
        o.append(f'<path d="M{f(dx)} {f(top)}V{f(bot)}M{f(dx - 4)} {f(top)}h8M{f(dx - 4)} {f(bot)}h8" class="dim" stroke-width="1"/>')
        o.append(f'<text x="{f(dx - 5)}" y="{f((top + bot) / 2 + 4)}" text-anchor="end" class="dimt">{S(f"len.{mk}", LENGTH[mk], tag="tspan")}</text>')
        # the levels and the cage, on the right
        rx = cx + SW / 2 + 6
        o.append(f'<text x="{f(rx)}" y="{f(top + 4)}">CO {S(f"co.{mk}", co, 2, tag="tspan")}</text>')
        o.append(f'<text x="{f(rx)}" y="{f((top + cage_bot) / 2 + 4)}" class="acct">cage {S("cage", CAGE, tag="tspan")}</text>')
        o.append(f'<text x="{f(rx)}" y="{f((cage_bot + bot) / 2 + 4)}" class="warnt">+{S(f"left.{mk}", LEFT[mk], tag="tspan")} below cage</text>')
        o.append(f'<text x="{f(cx)}" y="{f(bot + 16)}" text-anchor="middle">Toe {S(f"toe.{mk}", toe, 2, tag="tspan")}</text>')
    o.append("</svg>")
    return "".join(o)


def small_svg(o_n):
    """A small copy of the three piles to the same kind of scale, each shaft coloured by its group in option o_n."""
    sw, k, y0 = 300, 11.0, 30.0
    xs = [60.0, 150.0, 240.0]

    def y(level):
        return y0 - level * k

    out = [f'<svg viewBox="0 0 {sw} {f(y(DEEPEST) + 26)}" role="img" aria-label="Option {o_n}: the proposed split">']
    for x, (mk, co, toe) in zip(xs, PILES):
        g = GROUP_OF[o_n][mk]
        name = OPTIONS[o_n][g][0]
        out.append(f'<text x="{f(x)}" y="{f(y0 - 12)}" text-anchor="middle">{N(mk, "tspan")}</text>')
        out.append(f'<rect x="{f(x - 12)}" y="{f(y(co))}" width="24" height="{f(y(toe) - y(co))}" class="g{g + 1}"/>')
        out.append(f'<text x="{f(x)}" y="{f(y(toe) + 16)}" text-anchor="middle" font-weight="700" class="g{g + 1}t">{N(name, "tspan")}</text>')
    out.append("</svg>")
    return "".join(out)


# ---- the words ------------------------------------------------------------------------------------------------------

def marks(ms):
    return ", ".join(N(mk) for mk in ms)


def accept(o_n):
    return f' Split the type, or accept {f" {DOT} ".join(N(n) for n, _, _ in OPTIONS[o_n])}.'


def warning(o_n):
    gs = OPTIONS[o_n]
    head = f'Warning {N("P-07")} {DOT} {N("P2")}: '
    if o_n == 1:
        body = (f'{S("o1.groups", len(gs))} lengths {EM_DASH} '
                + "; ".join(f'{S(f"o1.{n}.len", k)} mm: {marks(ms)}' for n, k, ms in gs))
    elif o_n == 2:
        body = (f'{S("o2.groups", len(gs))} toe levels {EM_DASH} '
                + "; ".join(f'{S(f"o2.{n}.toe", k, 2)}: {marks(ms)}' for n, k, ms in gs))
    else:
        body = (f'{S("o3.groups", len(gs))} level pairs (cut-off / toe) {EM_DASH} '
                + "; ".join(f'{S(f"o3.{n}.co", k[0], 2)} / {S(f"o3.{n}.toe", k[1], 2)}: {marks(ms)}' for n, k, ms in gs))
    return f'<p class="warnbox" dir="ltr">{head}{body}.{accept(o_n)}</p>'


def split_line(o_n):
    return " " + f" {DOT} ".join(
        f'<b class="g{i + 1}t">{N(n)}</b>: {marks(ms)}' for i, (n, _, ms) in enumerate(OPTIONS[o_n]))


A03, B01, C01 = (N(x) for x in ("A-03", "B-01", "C-01"))
CARDS = [
    (1, "طول كل خازوق (Cut-off − Toe)", True,
     f'يصح: يجمع {A03} و{C01} لأن طولهما واحد ({S("len.A-03", LENGTH["A-03"])} مم) وإن اختلف منسوباهما، ويفصل {B01} '
     f'({S("len.B-01", LENGTH["B-01"])} مم)؛ فكل نوع فرعي طوله واحد، والقفص الواحد للنوع يُقاس على هذا الطول. وهي الكمية نفسها '
     f'التي يقارنها {N("P-05")} بقفص النوع. يبقى: {N("P2a")} فيه زوجا مناسيب مختلفان، فعلامتا المنسوب في الواجهة '
     f'(التفصيل {S("detail.levels", 2)} في دراسة اللوحة) لا تصدقان على خوازيقه كلها.',
     f'{CS}:393-394 (الطول = (cutOff − toe)·1000 ثم المقارنة بالقفص)؛ {PY}:352؛ نص concept v25: «so their cut lengths differ» ({V25}:631)؛ '
     f'قراءة جلسة كود RebarX؛ كلمات المالك «اختلاف المناسيب داخل النوع» (#310 issuecomment-7747486697، الجواب 4)؛ التفصيل: {SHEET}:633'),
    (2, "منسوب الطرف (Toe) وحده", False,
     f'يخطئ: يفصل {A03} عن {C01} وطولهما واحد ({S("len.A-03", LENGTH["A-03"])} مم)، ويجمع {B01} و{C01} في '
     f'{N("P2b")} وفرق طوليهما {S("o2.P2b.spread", SPREAD2["P2b"])} مم؛ فالسبب الذي يكتبه التحذير نفسه، اختلاف أطوال القطع، '
     f'يبقى داخل النوع الفرعي. يصح: يطابق ما يعرضه concept {N("v25")} الآن.',
     f'{V25}:631 (يجمع الخوازيق بالعمود r[5]، أي Toe، ويكتب «so their cut lengths differ»)'),
    (3, "أيّ المنسوبين اختلف (Cut-off أو Toe)", False,
     f'يصح: لكل نوع فرعي زوج مناسيب واحد، فعلامتا المنسوب في الواجهة تصدقان على كل خوازيقه. يخطئ: يُنشئ '
     f'{S("o3.groups", len(OPTIONS[3]))} أنواع فرعية والأطوال المختلفة {S("n.lengths", N_LENGTHS)} فقط، فيفصل {A03} عن {C01} '
     f'وقفصاهما يُقاسان على الطول نفسه.',
     f'قراءة ثالثة اقترحتها هذه الصفحة، ليست في الكود ولا في concept v25؛ التفصيل: {SHEET}:633'),
]


def cards():
    out = []
    for o_n, title, rec, words, source in CARDS:
        tag = '<span class="tag go">موصى به</span>' if rec else ""
        out.append(
            f'<div class="{"recd" if rec else ""}"><h4><span class="n">{S(f"opt.{o_n}", o_n)}</span>{esc(title)} {tag}</h4>'
            f'<div class="fig small">{small_svg(o_n)}</div>'
            f'<p class="mut"><b>التحذير كما يكتبه الكود:</b></p>{warning(o_n)}'
            f'<p><b>التقسيم المقترح:</b>{split_line(o_n)}</p>'
            f'<p>{words}</p><p class="src"><cite>المصدر: {esc(source)}</cite></p></div>')
    return "".join(out)


def table():
    rows = "".join(
        f'<tr><td>{N(mk)}</td><td>{S(f"co.{mk}", co, 2)}</td><td>{S(f"toe.{mk}", toe, 2)}</td>'
        f'<td>{S(f"len.{mk}", LENGTH[mk])}</td><td>{S(f"left.{mk}", LEFT[mk])}</td></tr>' for mk, co, toe in PILES)
    return ('<table class="t"><thead><tr><th>الخازوق</th><th>Cut-off (م)</th><th>Toe (م)</th>'
            '<th>الطول = Cut-off − Toe (مم)</th><th>تحت القفص (مم)</th></tr></thead><tbody>' + rows + "</tbody></table>")


INTRO = (f'كلمات المالك: «اختلاف المناسيب داخل النوع: تنبيه، والمستخدم يقسّم أو يقبل تقسيمًا مقترحًا» '
         f'<cite>(#310 issuecomment-7747486697، الجواب 4)</cite>. سيضيف الكود تحذير {N("P-07")} الذي يقترح تقسيم النوع '
         f'({N("P2a")} {DOT} {N("P2b")})؛ والسؤال: أيّ كمية يقارن؟')
EXAMPLE = (f'المثال: نوع واحد {N("P2")}، D {S("D", TYPE["diameter"])} مم، وقفص واحد {S("cage", CAGE)} مم، و{S("n.piles", len(PILES))} خوازيق. '
           f'كل قفص معلّق من منسوب القطع (Cut-off) إلى أسفل، فيظهر ما يبقى تحته حتى الطرف (Toe). الرسم بمقياس رأسي واحد بالمتر، '
           f'والعرض غير مقيس.')
MODEL = (f'النموذج (<code>{PY}</code>، <code>schedule()</code>) على هذه الحالة في الذاكرة، بتسليح {N("P2")} من صفحة لوحة الرسم: '
         f'لا خطأ (Error) ولا {N("P-05")}، لأن القفص {S("cage", CAGE)} {LE} {S("len.A-03", LENGTH["A-03"])} و{S("len.B-01", LENGTH["B-01"])} مم.')
BBS = (f'وماذا يغيّر التقسيم في جدول الأسياخ؟ التقسيم يُنشئ أنواعًا فرعية؛ كل منها يبقى بقفص النوع ({S("cage", CAGE)} مم) حتى يغيّره المستخدم. '
       f'<cite>لا قاعدة في الكود بعد: {N("P-07")} غير موجود في PileScheduleBuilder.cs ولا pile_model.py.</cite>')

page = open(os.path.join(HERE, "template.html"), encoding="utf-8").read()
FILL = {
    "intro": INTRO,
    "example": EXAMPLE,
    "main_svg": main_svg(),
    "table": table(),
    "model": MODEL,
    "cards": cards(),
    "bbs": BBS,
    "LAYOUT_CHECK": open(os.path.join(HERE, "overlap.js"), encoding="utf-8").read(),
}
for k, v in FILL.items():
    page = page.replace("{{" + k + "}}", v)
assert "{{" not in page, page[page.index("{{"):page.index("{{") + 40]
found = check(page)
open(OUT, "w", encoding="utf-8", newline="\n").write(page)
print("written", OUT, len(page), "bytes;", len(found), "numbers checked against", len(V._values), "values")
if "--table" in sys.argv:
    for key in sorted(V._values):
        print(f"{key}\t{V._values[key]!r}")
