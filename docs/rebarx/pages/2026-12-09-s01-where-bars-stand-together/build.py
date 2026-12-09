"""Builds the S-01 question page from the RebarX model.

    python -I build.py <repo>/tools/rebarx template.html index.html

Every number on the page comes from pile_model.py, today's rule and option 1's; the asserts stop the build if the model
ever gives other numbers than the page says.
"""
import math
import os
import sys
import types

MODEL, TEMPLATE, OUT = sys.argv[1], sys.argv[2], sys.argv[3]
sys.path.insert(0, MODEL)
import pile_model as m  # noqa: E402

# Option 1's rule, applied to the model in memory: a bar line keeps its runs across every stretch of zones it is present
# in, so a bar added where one stopped stands on that bar's line, beside it, and S-01 sees the two lapped where they
# overlap.
src = open(os.path.join(MODEL, "pile_model.py"), encoding="utf-8").read()
for old, new in [("    for i in range(max(counts)):\n        j = 0\n",
                  "    for i in range(max(counts)):\n        j = 0\n        line = []\n"),
                 ("            chains.append(chain)\n            j = m\n",
                  "            line += chain\n            j = m\n        chains.append(line)\n")]:
    assert src.count(old) == 1, old
    src = src.replace(old, new)
option1 = types.ModuleType("pile_model_option1")
exec(compile(src, "pile_model_option1", "exec"), option1.__dict__)


def case(longi, cage, mode):
    return dict(settings=m.settings(40.0, 60.0, 40.0, lap_spacing=mode),
                types=[dict(mark="P1", diameter=1000.0, cover=75.0, cageLength=cage, piles=1)],
                longitudinal=[dict(type="P1", **zone) for zone in longi],
                spiral=[{"type": "P1", "from": 0.0, "to": cage, "bar": 10.0, "pitch": 150.0}],
                ring=[{"type": "P1", "from": 0.0, "to": cage, "bar": 16.0, "spacing": 2500.0}], piles=[])


def z(a, b, n, d):
    return {"from": float(a), "to": float(b), "count": n, "bar": float(d)}


PLACES = {"p1": ([z(0, 6000, 20, 25), z(6000, 12000, 20, 20)], 12000.0),
          "p2": ([z(0, 18000, 20, 25)], 18000.0),
          "p3": ([z(0, 6000, 20, 25), z(6000, 7500, 12, 25), z(7500, 12000, 20, 25)], 12000.0)}


def s01(model, key, mode):
    longi, cage = PLACES[key]
    out = model.schedule(case(longi, cage, mode))
    assert all(i["rule"] == "S-01" for i in out["issues"]), out["issues"]
    return [i["data"] for i in out["issues"]], out["types"][0]


def one(found, fr, to, count, clear):
    assert len(found) == 1, found
    f = found[0]
    assert (f["from"], f["to"], f["count"], round(f["clear"], 2)) == (fr, to, count, clear), f
    return f


R = {}
for key in PLACES:
    for mode in ("PairAsOneBar", "EachBarAlone"):
        today, t_type = s01(m, key, mode)
        after, a_type = s01(option1, key, mode)
        assert t_type == a_type, key        # option 1 changes S-01 only, never the schedule
        R[key, mode] = today, after, t_type
for key, fr, to, pairs, alone in [("p1", 6000, 7000, (20, 80.93), (40, 38.16)),
                                  ("p2", 11000, 12000, (20, 75.93), (40, 38.16))]:
    for mode, (n, c) in (("PairAsOneBar", pairs), ("EachBarAlone", alone)):
        one(R[key, mode][0], fr, to, n, c)
        one(R[key, mode][1], fr, to, n, c)
for mode, (n, c) in (("PairAsOneBar", (20, 75.93)), ("EachBarAlone", (28, 65.13))):
    assert R["p3", mode][0] == [], R["p3", mode][0]
    one(R["p3", mode][1], 6500, 7000, n, c)

Di = R["p1", "PairAsOneBar"][2]["spiralInsideDiameter"]
assert Di == 830.0
zone25 = (Di - 25) * math.sin(math.pi / 20) - 25                  # 20T25 in its own zone
pair_single = (Di - 25) * math.sin(math.pi / 20) - (50 + 25) / 2  # place 3: a pair beside a single bar, evenly spread
assert round(zone25, 2) == 100.93 and round(pair_single, 2) == 88.43


def longitudinal(key):
    return [b for b in R[key, "PairAsOneBar"][2]["bars"] if b["role"] == "longitudinal"]


B = {key: longitudinal(key) for key in PLACES}
assert [(b["mark"], b["bar"], b["length"], b["perPile"]) for b in B["p1"]] == [("P1-01", 25.0, 7000, 20), ("P1-02", 20.0, 6000, 20)]
assert [(b["mark"], b["bar"], b["length"], b["perPile"]) for b in B["p2"]] == [("P1-01", 25.0, 12000, 20), ("P1-02", 25.0, 7000, 20)]
assert [(b["mark"], b["bar"], b["length"], b["perPile"], b["from"], b["to"]) for b in B["p3"]] == [
    ("P1-01", 25.0, 12000, 12, 0.0, 12000.0), ("P1-02", 25.0, 7000, 8, 0.0, 7000.0), ("P1-03", 25.0, 5500, 8, 6500.0, 12000.0)]

# ---- elevation: the cage drawn 330 px tall, whatever its length
TOP, H = 30, 330.0


def elev(uid, label, cage, runs, lap, cut, levels, tags):
    k = H / cage

    def y(mm):
        return TOP + mm * k
    s = [f'<svg viewBox="0 0 320 {TOP + H + 22:.0f}" role="img" aria-label="{label}">',
         f'<defs><pattern id="h{uid}" width="6" height="6" patternUnits="userSpaceOnUse" patternTransform="rotate(45)">'
         f'<line x1="0" y1="0" x2="0" y2="6" class="hat"/></pattern></defs>',
         f'<rect x="105" y="{TOP}" width="90" height="{H + 12:.1f}" class="conc"/>',
         f'<line x1="92" y1="{TOP}" x2="208" y2="{TOP}" class="cut"/>',
         f'<rect x="106" y="{y(lap[0]):.1f}" width="88" height="{(lap[1] - lap[0]) * k:.1f}" fill="url(#h{uid})"/>']
    for x, f, t, cls, w in runs:
        for xx in (x, 300 - x):
            s.append(f'<line x1="{xx}" y1="{y(f):.1f}" x2="{xx}" y2="{y(t):.1f}" class="{cls}" stroke-width="{w}"/>')
    lv, name = cut
    s.append(f'<line x1="98" y1="{y(lv):.1f}" x2="202" y2="{y(lv):.1f}" class="sec"/>'
             f'<text x="89" y="{y(lv) + 4:.1f}" class="lb" text-anchor="middle">{name}</text>')
    for mm, side in levels:
        if side == "l":
            s.append(f'<line x1="72" y1="{y(mm):.1f}" x2="104" y2="{y(mm):.1f}" class="tick"/>'
                     f'<text x="68" y="{y(mm) + 4:.1f}" class="lb" text-anchor="end">{mm / 1000:.2f}</text>')
        else:
            s.append(f'<line x1="196" y1="{y(mm):.1f}" x2="226" y2="{y(mm):.1f}" class="tick"/>'
                     f'<text x="230" y="{y(mm) + 4:.1f}" class="lb">{mm / 1000:.2f}</text>')
    for text, mm, cls in tags:
        s.append(f'<text x="202" y="{y(mm) + 4:.1f}" class="lb {cls}">{text}</text>')
    s.append(f'<text x="150" y="18" class="lb" text-anchor="middle">{label}</text></svg>')
    return "".join(s)


# ---- section: the 1000 mm pile drawn 200 px across
CX, CY, S = 130, 140, 0.2


def sect(title, bars, value, gap=None, note=""):
    s = [f'<svg viewBox="0 0 260 262" role="img" aria-label="{title}: {value}">',
         f'<circle cx="{CX}" cy="{CY}" r="100" class="conc"/>',
         f'<circle cx="{CX}" cy="{CY}" r="{420 * S}" class="sp" stroke-width="2" fill="none"/>']
    pos = []
    for ang, rmm, d, cls in bars:
        a = math.radians(ang)
        cx, cy = CX + rmm / 2 * S * math.cos(a), CY + rmm / 2 * S * math.sin(a)
        pos.append((cx, cy, d * S / 2))
        s.append(f'<circle cx="{cx:.2f}" cy="{cy:.2f}" r="{d * S / 2:.2f}" class="{cls}f"/>')
    if gap:
        (x1, y1, r1), (x2, y2, r2) = pos[gap[0]], pos[gap[1]]
        L = math.hypot(x2 - x1, y2 - y1)
        ux, uy = (x2 - x1) / L, (y2 - y1) / L
        p1, p2 = (x1 + ux * r1, y1 + uy * r1), (x2 - ux * r2, y2 - uy * r2)
        mx, my = (p1[0] + p2[0]) / 2, (p1[1] + p2[1]) / 2
        s.append(f'<line x1="{p1[0]:.2f}" y1="{p1[1]:.2f}" x2="{p2[0]:.2f}" y2="{p2[1]:.2f}" class="dim"/>'
                 f'<line x1="{mx:.2f}" y1="{my - 3:.2f}" x2="{mx:.2f}" y2="30" class="lead"/>'
                 f'<text x="{mx:.2f}" y="24" class="lb val" text-anchor="middle">{value}</text>')
    else:
        s.append(f'<text x="{CX}" y="24" class="lb val" text-anchor="middle">{value}</text>')
    if note:
        s.append(f'<text x="{CX}" y="{CY + 4}" class="lb mut" text-anchor="middle">{note}</text>')
    s.append(f'<text x="{CX}" y="256" class="lb" text-anchor="middle">{title}</text></svg>')
    return "".join(s)


def paired(second_bar, second_r, second_cls, at=range(20)):
    """Bars at 20 places 18 degrees apart; at the places named, a T25 with a second bar touching it."""
    delta = math.degrees(((25 + second_bar) / 2) / ((805 + second_r) / 4))
    out = []
    for k in range(20):
        if k in at:
            f0 = -99 - delta / 2 + k * 18
            out += [(f0, 805, 25, "t25"), (f0 + delta, second_r, second_bar, second_cls)]
        else:
            out.append((-99 + k * 18, 805, 25, "t25"))
    return out


def fmt(x):
    return f"{x:.2f}"


v = {key: {mode: R[key, mode][1][0] for mode in ("PairAsOneBar", "EachBarAlone")} for key in PLACES}
P, A = "PairAsOneBar", "EachBarAlone"
T25, T20, AD = ("t25", 3), ("t20", 2.4), ("ad", 3)


def run(x, f, t, kind):
    return (x, f, t, kind[0], kind[1])


e1 = elev("1", "P1 · 12 m · size change", 12000,
          [run(117, 0, 7000, T25), run(123, 6000, 12000, T20)], (6000, 7000), (6500, "B"),
          [(0, "l"), (6000, "l"), (7000, "l"), (12000, "l")], [("20T25", 3000, "t25t"), ("20T20", 9500, "t20t")])
s1 = sect("B-B @ 6.50 · 20 pairs", paired(20, 810, "t20"), fmt(v["p1"][P]["clear"]), (1, 2))
e2 = elev("2", "P2 · 18 m · stock laps", 18000,
          [run(117, 0, 12000, T25), run(123, 11000, 18000, AD)], (11000, 12000), (11500, "D"),
          [(0, "l"), (11000, "l"), (12000, "r"), (18000, "l")],
          [("P1-01 L=12000", 5000, "t25t"), ("P1-02 L=7000", 15500, "adt")])
s2 = sect("D-D @ 11.50 · 20 pairs", paired(25, 805, "ad"), fmt(v["p2"][P]["clear"]), (1, 2))
spread = {0, 3, 5, 8, 10, 13, 15, 18}
e3 = elev("3", "P3 · 12 m · stop and add", 12000,
          [run(111, 0, 12000, T25), run(119, 0, 7000, T25), run(125, 6500, 12000, AD)], (6500, 7000), (6750, "E"),
          [(0, "l"), (6000, "l"), (6500, "r"), (7000, "l"), (7500, "r"), (12000, "l")],
          [("12T25", 2500, "t25t"), ("8T25 to 7.00", 4200, "t25t"), ("8T25 from 6.50", 10000, "adt")])
s3 = sect("E-E @ 6.75 · 8 pairs + 12", paired(25, 805, "ad", spread), fmt(v["p3"][P]["clear"]))


def bars_line(key):
    return "يجدول RebarX: " + " · ".join(
        f'<bdi>{b["mark"]} T{b["bar"]:.0f} L={b["length"]} ×{b["perPile"]}</bdi>' for b in B[key])


def table(rows):
    head = "<tr><th></th><th>أزواج (اختيارك الافتراضي)</th><th>كل سيخ وحده</th></tr>"
    body = "".join(f"<tr><td>{a}</td>{b}{c}</tr>" for a, b, c in rows)
    return f'<div class="scroll"><table><thead>{head}</thead><tbody>{body}</tbody></table></div>'


def n(x):
    return f'<td class="n">{x}</td>'


YES, NO = '<td class="y">يحذّر</td>', '<td class="no">لا يحذّر</td>'


def place(i, title, desc, e, s, rows, status, cls, key):
    return (f'<article class="place"><h3>المكان {i}: {title}</h3><p>{desc}</p>'
            f'<div class="pics"><figure class="pic">{e}</figure><figure class="pic">{s}</figure></div>'
            f'<p class="bars">{bars_line(key)}</p>{table(rows)}<p class="status {cls}">{status}</p></article>')


places = "".join([
    place(1, "التراكب حيث يتغير القطر",
          "قفص 12 م: <bdi>20T25</bdi> حتى 6.00 م، ثم <bdi>20T20</bdi>. ينزل كل <bdi>T25</bdi> تراكباً واحداً (1.00 م) في منطقة "
          "<bdi>T20</bdi>، فمن 6.00 إلى 7.00 م يقف كل <bdi>T25</bdi> بجانب <bdi>T20</bdi>.",
          e1, s1,
          [("ما يُعدّ في المقطع", n(f'{v["p1"][P]["count"]} زوجاً'), n(f'{v["p1"][A]["count"]} سيخاً')),
           ("المسافة الصافية، مم", n(fmt(v["p1"][P]["clear"])), n(fmt(v["p1"][A]["clear"]))),
           ("RebarX اليوم", YES, YES)],
          "أجبت عنه في الصفحة السابقة: يُفحص هنا.", "done", "p1"),
    place(2, "تراكب السيخ التجاري",
          "قفص 18 م من <bdi>20T25</bdi>، أطول من السيخ التجاري (12 م). فيُوصل كل سيخ بسيخ ثانٍ بتراكب 1.00 م، من 11.00 إلى "
          "12.00 م، ولو لم يتغير القطر.",
          e2, s2,
          [("ما يُعدّ في المقطع", n(f'{v["p2"][P]["count"]} زوجاً'), n(f'{v["p2"][A]["count"]} سيخاً')),
           ("المسافة الصافية، مم", n(fmt(v["p2"][P]["clear"])), n(fmt(v["p2"][A]["clear"]))),
           ("RebarX اليوم", YES, YES)],
          "بُني في #282 فيحذّر اليوم، لكن الصفحة السابقة لم ترسم هذه الحالة. وجده مراجع المتطلبات.", "built", "p2"),
    place(3, "أسياخ تتوقف وأسياخ تُضاف",
          "<bdi>20T25</bdi> حتى 6.00 م، ثم <bdi>12T25</bdi> حتى 7.50 م، ثم <bdi>20T25</bdi> إلى القاع. الأسياخ الثمانية التي "
          "تتوقف تمتد تراكباً بعد منطقتها حتى 7.00 م، والثمانية المضافة تبدأ تراكباً قبل منطقتها من 6.50 م. والمضاف يقف مكان "
          "المتوقف، فمن 6.50 إلى 7.00 م يقف كل منهما بجانب الآخر.",
          e3, s3,
          [("ما يُعدّ في المقطع", n(f'{v["p3"][P]["count"]} مكاناً، 8 منها أزواج'), n(f'{v["p3"][A]["count"]} سيخاً')),
           ("المسافة الصافية، مم", n(fmt(v["p3"][P]["clear"])), n(fmt(v["p3"][A]["clear"]))),
           ("RebarX اليوم", NO, NO), ("مع الخيار 1", YES, YES)],
          "لا يحذّر اليوم، لأن RebarX لا يرى السيخين متجاورين. وجده مراجع جودة الكود.", "miss", "p3"),
])

safe = (f"في المكان 3 لا تقف الأسياخ كلها أزواجاً: في ثمانية أماكن زوج، وفي اثني عشر سيخ مفرد. يحسب RebarX المسافة كأن كل "
        f"مكان بعرض أعرض مكان فيه (زوج، 50 مم)، احتياطاً، فيقول <bdi>{fmt(v['p3'][P]['clear'])}</bdi> مم. وإن وُزّعت الأسياخ "
        f"المتوقفة بالتساوي كما في المقطع <bdi>E-E</bdi>، فالمسافة بين زوج وسيخ مفرد <bdi>{fmt(pair_single)}</bdi> مم. "
        f"كلاهما تحت 100. وهذه قاعدة التراكب نفسها التي يحسب بها المكانان 1 و2.")

CHECK = {1: (YES, YES, YES), 2: (YES, NO, NO), 3: (YES, YES, NO)}
names = {1: "1. في الأماكن الثلاثة (موصى به)", 2: "2. حيث يتغير القطر فقط", 3: "3. عند كل تراكب، كما بُني الآن"}
matrix = ('<div class="scroll"><table><thead><tr><th>الخيار</th><th>المكان 1: تغيّر القطر</th>'
          '<th>المكان 2: السيخ التجاري</th><th>المكان 3: توقف وإضافة</th></tr></thead><tbody>'
          + "".join(f"<tr><td>{names[k]}</td>{''.join(CHECK[k])}</tr>" for k in (1, 2, 3)) + "</tbody></table></div>")


def road(title, pros, cons, rec=False):
    badge = '<span class="badge">موصى به</span>' if rec else ""
    li = lambda xs: "".join(f"<li>{x}</li>" for x in xs)  # noqa: E731
    return (f'<div class="road{" rec" if rec else ""}">{badge}<h3>{title}</h3>'
            f'<div class="pros"><b>المزايا</b><ul>{li(pros)}</ul></div>'
            f'<div class="cons"><b>العيوب</b><ul>{li(cons)}</ul></div></div>')


p2p, p2a = fmt(v["p2"][P]["clear"]), fmt(v["p2"][A]["clear"])
p3p, p3a = fmt(v["p3"][P]["clear"]), fmt(v["p3"][A]["clear"])
options = "".join([
    road("الخيار 1: في الأماكن الثلاثة",
         ["قاعدة واحدة: حيث تتجاور الأسياخ يضيق ممر الخرسانة، أياً كان سبب التجاور.",
          "لا يمر مكان ضيق بلا تحذير."],
         [f"تحذيرات أكثر: كل قفص أطول من 12 م بأسياخ متقاربة يحذّر عند كل تراكب تجاري، ولو كان بقطر واحد. "
          f"<bdi>20T25</bdi> هنا يمر في منطقته (<bdi>{fmt(zone25)}</bdi> مم) ويحذّر عند تراكبه (<bdi>{p2p}</bdi> مم).",
          "تغيير في RebarX والنموذج، ومراجعة جديدة لما تغير قبل دمج #282."], True),
    road("الخيار 2: حيث يتغير القطر فقط",
         ["كما رسمت الصفحة السابقة تماماً.", "أقل التحذيرات."],
         [f"تراكب السيخ التجاري يمر بلا تحذير: <bdi>{p2p}</bdi> مم أزواجاً، و<bdi>{p2a}</bdi> مم كل سيخ وحده، والحد 100.",
          "المكان 3 يمر بلا تحذير أيضاً.",
          "تغيير في RebarX والنموذج والاختبارات."]),
    road("الخيار 3: عند كل تراكب، كما بُني الآن",
         ["لا يتغير الحساب، فيقترب #282 من الدمج."],
         [f"المكان 3 يمر بلا تحذير: <bdi>{v['p3'][A]['count']}</bdi> سيخاً في المقطع، <bdi>{p3a}</bdi> مم كل سيخ وحده، "
          f"و<bdi>{p3p}</bdi> مم أزواجاً.",
          "قاعدتان لموقفين متشابهين: السيخان المتجاوران في التراكب يُفحصان، والمتجاوران عند التوقف والإضافة لا يُفحصان."]),
])

page = open(TEMPLATE, encoding="utf-8").read()
for key, val in dict(PLACES=places, SAFE=safe, MATRIX=matrix, OPTIONS=options).items():
    assert page.count("{{" + key + "}}") == 1, key
    page = page.replace("{{" + key + "}}", val)
assert "{{" not in page
open(OUT, "w", encoding="utf-8", newline="\n").write(page)
print("written", len(page), "chars;", {key: (fmt(v[key][P]["clear"]), fmt(v[key][A]["clear"])) for key in PLACES},
      "zone", fmt(zone25), "pair-single", fmt(pair_single))
