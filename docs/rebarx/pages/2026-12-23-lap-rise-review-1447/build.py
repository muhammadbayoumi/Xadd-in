"""Build the page that puts the two questions of #1595's review to the owner (#1447), from RebarX's model.

    python -I build.py <worktree> <out folder>

Every number the page shows comes from tools/rebarx/pile_model.py in <worktree>, or is one of the inputs this file
gives it, and passes through `put`. Before the page is written, `check` reads its text back, outside <cite>, <code>,
<time>, <script> and <style>, and stops the build at any number that did not pass through `put`.

The first question's proposed clause needs the stock bars each named run is cut from after the rise. The model does
not give that yet, so lap_rise is patched in memory to add it, and the build stops when a line it patches is not in the
model as read. The model's file is never changed.
"""
import html
import inspect
import json
import math
import pathlib
import re
import sys

sys.dont_write_bytecode = True
sys.stdout.reconfigure(encoding="utf-8")
WT = pathlib.Path(sys.argv[1]).resolve()
OUT = pathlib.Path(sys.argv[2]).resolve()
HERE = pathlib.Path(__file__).resolve().parent
sys.path.insert(0, str(WT / "tools" / "rebarx"))
import pile_model as pm  # noqa: E402

# ---- the proposed clause: each named run's stock bars after the rise, beside those that held it (in memory only) ----
SRC = inspect.getsource(pm.lap_rise)
PATCH = [
    ("if same(g, after) and g[3:6] == [how, zone, held]:", "if same(g, after) and g[3:7] == [how, zone, held, bars]:"),
    ("g[6] += 1", "g[7] += 1"),
    ("longer.append([after[0], after[1], after[2], how, zone, held, 1])",
     "longer.append([after[0], after[1], after[2], how, zone, held, bars, 1])"),
    ("g[4], g[5]))", "g[4], g[5], g[6]))"),
    ("for j, (a, b, bar, how, zone, held, lines) in enumerate(longer, 1):",
     "for j, (a, b, bar, how, zone, held, bars, lines) in enumerate(longer, 1):"),
    ('"longerHeld%d" % j: held})', '"longerHeld%d" % j: held, "longerBars%d" % j: bars})'),
]
for old, new in PATCH:
    if SRC.count(old) != 1:
        sys.exit("the model's lap_rise is not as this page read it: " + old)
    SRC = SRC.replace(old, new)
exec(compile(SRC, "pile_model.lap_rise, patched in memory", "exec"), pm.__dict__)

# ---- numbers: each one the page shows goes through put ----
SHOWN = set()


def put(text):
    SHOWN.add(text)
    return text


def mm(v):
    r = round(float(v), 1)
    return put("{:,.0f}".format(r) if abs(r - round(r)) < 1e-9 else "{:,.1f}".format(r))


def kg(v):
    """Signed, as K-04 writes a change in kg a pile."""
    v = float(v)
    r = math.floor(abs(v) * 10 + 0.5) / 10
    return ("−" if v < 0 else "+") + put("{:,.1f}".format(r))


def kg_plain(v):
    return put("{:,.1f}".format(math.floor(float(v) * 10 + 0.5) / 10))


def count(v):
    return put(str(int(v)))


def bar(v):
    return "H" + count(v)


SPELLED = ["one", "two", "three", "four", "five", "six", "seven", "eight", "nine"]


def spelled(v):
    return SPELLED[int(v) - 1] if 1 <= int(v) <= 9 else count(v)


def k04_words(d, proposed):
    """K-04's title and detail as IssueWords writes them at #1595's head; `proposed` puts the new clause for a run that
    two stock bars or more held."""
    text = "Bar <code>%s</code> adds only %s mm: %s of its %s mm is lap. The %s bars run %s mm with %s mm stock bars." % (
        html.escape(d["mark"]), mm(d["excess"]), mm(d["lap"]), mm(d["length"]), bar(d["bar"]), mm(d["run"]),
        mm(d["stock"]))
    if "rise" not in d:
        return text
    n = int(d["raisedBars"])
    text += (" To cut them as " + ("one bar" if n == 1 else spelled(n) + " bars") + ", raise their lap with the "
             + bar(d["nextBar"]) + " bars by " + mm(d["rise"]) + " mm, so that it runs from " + mm(d["raisedFrom"])
             + " to " + mm(d["raisedTo"]) + " mm (" + kg(d["kg"]) + " kg a pile).")
    for j in range(1, int(d["longer"]) + 1):
        lines, held = int(d["longerLines%d" % j]), int(d["longerHeld%d" % j])
        at = " at zone %s's end" % count(d["longerZone%d" % j])
        one = lines == 1
        how = {"stop": ("stops" if one else "stop") + at, "size": ("changes size" if one else "change size") + at,
               "bottom": "reaches the bottom of the cage" if one else "reach the bottom of the cage"}[d["longerEnd%d" % j]]
        if held == 1:
            clause = "longer than one stock bar"
        elif proposed:
            clause = "<b>cut from %s stock bars instead of %s</b>" % (spelled(d["longerBars%d" % j]), spelled(held))
        else:
            clause = "<b>longer than %s lapped stock bars</b>" % spelled(held)
        text += (" Then the " + bar(d["longerBar%d" % j])
                 + (" bar on the one line that " + how + " runs " if one
                    else " bars on the " + count(lines) + " lines that " + how + " run ")
                 + mm(d["longerRun%d" % j]) + " mm, " + clause + ".")
    return text


def k04s(inp):
    out = pm.schedule(inp)
    return {i["data"]["mark"]: i["data"] for i in out["issues"] if i["rule"] == "K-04"}, out


# ---- question 1: the words, on the three vector cases that carry the round's new forms ----
CASES = {c["id"]: c for c in pm.stopping_cases()}
Q1 = []
for cid, why in (("lap-rise-three-bars", "a run cut from three stock bars, which the rise cuts as two"),
                 ("lap-rise-two-to-three", "the rise cuts a run below from three stock bars where two held it"),
                 ("lap-rise-bundle-stagger", "the same, on bundled bars: the rise moves the staggered first bar")):
    case = CASES[cid]
    found, _ = k04s(case["input"])
    d = [v for v in found.values() if "rise" in v]
    if len(d) != 1:
        sys.exit("%s: expected one K-04 with a suggestion, the model gives %d" % (cid, len(d)))
    d = d[0]
    s = case["input"]["preferences"]
    truth = []
    for j in range(1, int(d["longer"]) + 1):
        held = int(d["longerHeld%d" % j])
        if held < 2:
            continue
        lap = s["lapLongitudinal"] * float(d["longerBar%d" % j])
        cover = held * s["stockLength"] - (held - 1) * lap
        truth.append((held, d["longerRun%d" % j], cover, s["stockLength"], d["longerBar%d" % j],
                      d["longerRun%d" % j] > cover + pm.TOL, d["longerBars%d" % j]))
    Q1.append(dict(id=cid, why=why, d=d, truth=truth))

if [t[5] for q in Q1 for t in q["truth"]] != [True, False]:
    sys.exit("the page says today's clause is true on the second case and false on the third; the model now differs")

# ---- question 2: two runs end at one lap ----
ZONES = ((0.0, 11700.0, 10, 25.0), (11700.0, 21200.0, 20, 25.0), (21200.0, 30000.0, 20, 20.0))
INP = pm.pile_1447(zones=ZONES)
FOUND, OUT2 = k04s(INP)
S = INP["preferences"]
ZS = sorted(INP["longitudinal"], key=lambda z: (z["from"], z["to"]))
STOCK, LAP_PHI = S["stockLength"], S["lapLongitudinal"]
STEP = pm.STEPS[S.get("cutLengthRounding") or "TwentyFiveMm"]
CAGE = INP["types"][0]["cageLength"]
KG_PILE = OUT2["types"][0]["kgPerPile"]


def zone_of(d):
    return next(i for i, z in enumerate(ZS) if abs(z["to"] - d["rise"] - d["raisedFrom"]) < pm.TOL)


def cut(rise=None):
    """Each kind of bar line, top down: (lines, [(bar, pieces, (zone, how))]), and the lap the size change sits at."""
    kw = dict(with_ends=True)
    if rise:
        kw["rise"] = rise
    _, chains, ends = pm.runs(ZS, CAGE, S, STOCK, STEP, **kw)
    kinds = {}
    for chain, line_ends in zip(chains, ends):
        sig = tuple((r[0], r[1], r[2], r[4]) for r in chain)
        if sig not in kinds:
            kinds[sig] = [0, [(r[2], pm.stock_pieces(r[0], r[1], STOCK, LAP_PHI * r[2], r[4]), e)
                              for r, e in zip(chain, line_ends)]]
        kinds[sig][0] += 1
    return sorted(kinds.values(), key=lambda k: k[1][0][1][0][0])


def whole(pieces):
    return sum(1 for a, b in pieces if pm.ceil_mm(b - a, STEP) >= pm.ceil_mm(STOCK, STEP))


TODAY = cut()
SUGGESTED = {}
for mark in ("p-04", "p-02"):
    d = FOUND.get(mark)
    if not d or "rise" not in d:
        sys.exit("%s: the model gives no K-04 suggestion on the two-run pile" % mark)
    k = zone_of(d)
    after = cut((k, d["rise"]))
    shorter = []
    for (lines, was), (_, now) in zip(TODAY, after):
        for (b0, p0, e0), (b1, p1, e1) in zip(was, now):
            own = abs((p0[-1][1] - p0[0][0]) - d["run"]) < pm.TOL and b0 == d["bar"]
            if e0 == (k, "size") and not own and whole(p1) < whole(p0):
                shorter.append((lines, b0, p0, p1))
    SUGGESTED[mark] = dict(d=d, k=k, after=after, shorter=shorter)
if [m for m, v in SUGGESTED.items() if v["shorter"]] != ["p-02"]:
    sys.exit("the page says p-02's rise alone cuts the other run's whole bar shorter; the model now differs")
SHORT_LINES, SHORT_BAR, SHORT_WAS, SHORT_NOW = SUGGESTED["p-02"]["shorter"][0]
if len(SHORT_NOW) != 1:
    sys.exit("the page says the other run is cut as one bar under p-02's rise; the model now differs")
OFFCUT = STOCK - (SHORT_NOW[0][1] - SHORT_NOW[0][0])
OFFCUT_KG = pm.kg_per_m(SHORT_BAR) * OFFCUT / 1000 * SHORT_LINES


# ---- the drawings ----
def panel(label, kinds, lap, short=False):
    w, h, top, bottom = 300, 640, -1500.0, 30600.0
    sy = (h - 80) / (bottom - top)

    def y(v):
        return 52 + (v - top) * sy
    out = ['<svg viewBox="0 0 %d %d" role="img" aria-label="%s">' % (w, h, html.escape(label))]
    out.append('<rect class="cap" x="60" y="%.1f" width="220" height="%.1f"/>' % (y(top), y(0) - y(top)))
    out.append('<rect class="concrete" x="60" y="%.1f" width="220" height="%.1f"/>' % (y(0), y(CAGE) - y(0)))
    out.append('<rect class="lapband" x="60" y="%.1f" width="220" height="%.1f"/>' % (y(lap[0]), y(lap[1]) - y(lap[0])))
    for v in [0.0] + [z["to"] for z in ZS]:
        out.append('<line class="level" x1="60" x2="280" y1="%.1f" y2="%.1f"/>' % (y(v), y(v)))
        out.append('<text x="56" y="%.1f" text-anchor="end" dominant-baseline="middle">%s</text>' % (y(v), mm(v)))
    for ci, (lines, line_runs) in enumerate(kinds):
        x0 = 112 + ci * 92
        out.append('<text x="%d" y="30" text-anchor="start">%s lines</text>' % (x0 - 4, count(lines)))
        alt = 0
        for b, pieces, _ in line_runs:
            for a, z in pieces:
                x = x0 + (alt % 2) * 7
                cls = "bar short" if short and ci == 1 and b == SHORT_BAR and len(pieces) == 1 else "bar"
                cls += " small" if b < 22 else ""
                out.append('<rect class="%s" x="%d" y="%.1f" width="4" height="%.1f"/>' % (cls, x, y(a), y(z) - y(a)))
                tcls = ' class="measure"' if "short" in cls else ""
                out.append('<text%s x="%d" y="%.1f" dominant-baseline="middle">%s</text>' % (
                    tcls, x0 + 16, (y(a) + y(z)) / 2, mm(z - a)))
                alt += 1
    out.append("</svg>")
    return "".join(out)


def lap_of(kinds):
    """The lap at the size change: the upper run's last piece and the lower run's first, on the first kind of line."""
    upper, lower = kinds[0][1][0][1], kinds[0][1][1][1]
    return lower[0][0], upper[-1][1]


def pieces_text(kind, i):
    return " + ".join(mm(b - a) for a, b in kind[1][i][1])


def figure(title, kinds, note, short=False):
    lap = lap_of(kinds)
    return ('<figure class="pilefig"><figcaption><b>%s</b></figcaption>%s<p class="note">Lap with the %s bars from %s '
            'to %s. %s</p></figure>' % (title, panel(re.sub("<[^>]+>", "", title), kinds, lap, short),
                                        bar(ZS[-1]["bar"]), mm(lap[0]), mm(lap[1]), note))


P02, P04 = SUGGESTED["p-02"]["d"], SUGGESTED["p-04"]["d"]
L, R = TODAY[0], TODAY[1]
FIG = "".join([
    figure("Today", TODAY,
           "%s a pile. Left: %s. Right: %s." % (kg_plain(KG_PILE) + " kg", pieces_text(L, 0), pieces_text(R, 0))),
    figure("<code>p-04</code>'s suggestion: rise %s mm" % mm(P04["rise"]), SUGGESTED["p-04"]["after"],
           "%s kg a pile. Left: %s. Right: %s, a whole stock bar." % (
               kg(P04["kg"]), pieces_text(SUGGESTED["p-04"]["after"][0], 0),
               pieces_text(SUGGESTED["p-04"]["after"][1], 0))),
    figure("<code>p-02</code>'s suggestion: rise %s mm" % mm(P02["rise"]), SUGGESTED["p-02"]["after"],
           "%s kg a pile. Left: %s. Right: <span class=\"measure\">%s, a %s mm stock bar cut %s mm short</span>." % (
               kg(P02["kg"]), pieces_text(SUGGESTED["p-02"]["after"][0], 0),
               pieces_text(SUGGESTED["p-02"]["after"][1], 0), mm(STOCK), mm(OFFCUT)), short=True),
])

# ---- the page ----
ROWS = []
for q in Q1:
    notes = []
    for held, run, cover, stock, b, true, bars_after in q["truth"]:
        notes.append("%s lapped %s mm %s stock bars cover %s mm, so a run of %s mm is %s; the run is now cut from %s." % (
            spelled(held).capitalize(), mm(stock), bar(b), mm(cover), mm(run),
            "longer" if true else "<span class=\"measure\">not longer</span>", spelled(bars_after) + " stock bars"))
    ROWS.append("<tr><td><code>%s</code><br><span class=\"mute\">%s</span></td><td>%s</td><td>%s%s</td></tr>" % (
        q["id"], q["why"], k04_words(q["d"], False), k04_words(q["d"], True),
        "".join('<p class="note">%s</p>' % n for n in notes)))

OWNER = "مش عاوز اقلل من السيخ العلوى علشان مهدرش حديد"
BODY = """
<header>
<h1>K-04's lap rise: two questions from the review</h1>
<p class="lead">The review of K-04's lap rise <cite>(#1595, for #1447)</cite> found two things that need your word before
it merges. The first is the words for runs of two stock bars or more, which you have not seen. The second is a rise that
solves one run but cuts another run's whole stock bar shorter. Each question has its recommended option first.</p>
</header>
<main>
<section id="q1">
<h2>First question: the words for runs of two stock bars or more</h2>
<p>You confirmed K-04's sentences for a run that the rise cuts as one bar <cite>(#1447 -7965998991)</cite>. Since then the
rise also works on runs of three stock bars or more, and it can make a run below it take one more stock bar than before.
The round wrote two new forms for that. The second form is not always true. On bundled bars, the rise moves the
staggered first bar, so a run can need one more stock bar without getting any longer.</p>
<table class="words"><thead><tr><th>Case</th><th>Today's words</th><th>Proposed words</th></tr></thead>
<tbody>%s</tbody></table>
<div class="options">
<div class="option recommended" id="q1a"><span class="badge">Recommended</span><h3>A · Build the proposed words</h3>
<p>"To cut them as two bars", and for a run that two stock bars or more held: "cut from three stock bars instead of
two". The sentences for one bar stay as you confirmed them.</p>
<p class="why">It is true on every pile: it gives the stock bars the cutter uses, before and after. The wording is the
session's own <cite>(the code-quality and requirements re-reviews on #1595)</cite>.</p></div>
<div class="option" id="q1b"><h3>B · Keep today's words</h3>
<p>"Longer than two lapped stock bars" stays. On the third case it is false: two lapped stock bars cover more than the
run's length. <cite>(The code-quality re-review counted it false on 257 of 433 named runs over 10,192 bundled piles.)</cite></p></div>
</div>
</section>
<section id="q2">
<h2>Second question: a rise that cuts another run's whole stock bar shorter</h2>
<p>On this pile, two %s runs end at the same lap above the %s bars. The %s lines on the left run from the top, cut as
%s (K-04 on <code>p-02</code>). The %s lines on the right are added in zone 2, cut as %s (K-04 on <code>p-04</code>).
Each K-04 suggests its own rise. One rise moves the lap for both runs.</p>
<p>The pile: %s to %s mm %s %s, %s to %s mm %s %s, %s to %s mm %s %s; %s mm stock bars, laps %s diameters, the upper bars
running down past the size change. The %s bars below each run are drawn too.</p>
<div class="figs">%s</div>
<div class="options">
<div class="option recommended" id="q2a"><span class="badge">Recommended</span>
<h3>A · No suggestion where the rise cuts another run's whole stock bar shorter</h3>
<p>Here <code>p-02</code>'s K-04 stays, with no suggestion. <code>p-04</code>'s still suggests %s mm (%s kg a pile): both
runs keep whole %s mm bars.</p>
<p class="why">Your words: «%s» <cite>(#1447 -7965792946)</cite>. A rise that cuts the other run's %s mm bar to %s mm
leaves %s mm offcuts on %s lines, %s kg a pile bought and not used. <cite>(The requirements re-review found this on 5 of
519 suggestions over 6,000 random piles.)</cite></p></div>
<div class="option" id="q2b"><h3>B · Give it, and add a sentence on the other run</h3>
<p><code>p-02</code> suggests %s mm (%s kg a pile) and adds, in the session's own words, for example: "Then the %s bars on
the other %s lines run %s mm, a %s mm stock bar cut %s mm short." <code>p-04</code> still suggests %s mm.</p></div>
<div class="option" id="q2c"><h3>C · As built today</h3>
<p><code>p-02</code> suggests %s mm (%s kg a pile) and says nothing of the other run. <code>p-04</code> suggests %s mm.</p></div>
</div>
</section>
</main>
""" % ("".join(ROWS),
       bar(SHORT_BAR), bar(ZS[-1]["bar"]), count(L[0]), pieces_text(L, 0), count(R[0]), pieces_text(R, 0),
       mm(ZS[0]["from"]), mm(ZS[0]["to"]), count(ZS[0]["count"]), bar(ZS[0]["bar"]),
       mm(ZS[1]["from"]), mm(ZS[1]["to"]), count(ZS[1]["count"]), bar(ZS[1]["bar"]),
       mm(ZS[2]["from"]), mm(ZS[2]["to"]), count(ZS[2]["count"]), bar(ZS[2]["bar"]),
       mm(STOCK), count(LAP_PHI), bar(ZS[-1]["bar"]),
       FIG,
       mm(P04["rise"]), kg(P04["kg"]), mm(STOCK),
       OWNER, mm(STOCK), mm(SHORT_NOW[0][1] - SHORT_NOW[0][0]), mm(OFFCUT), count(SHORT_LINES), kg_plain(OFFCUT_KG),
       mm(P02["rise"]), kg(P02["kg"]), bar(SHORT_BAR), count(SHORT_LINES), mm(SHORT_NOW[0][1] - SHORT_NOW[0][0]),
       mm(STOCK), mm(OFFCUT), mm(P04["rise"]),
       mm(P02["rise"]), kg(P02["kg"]), mm(P04["rise"]))

CSS = """
:root{color-scheme:light dark;--bg:#ffffff;--ink:#16202a;--mute:#56626e;--line:#c6cfd8;--panel:#f3f6f9;
  --concrete:#e8ecf0;--steel:#1f4fd1;--steel2:#0f7b6c;--measure:#b42318;--accent:#1f4fd1;--lap:rgba(31,79,209,.14)}
@media (prefers-color-scheme:dark){:root{--bg:#0e1621;--ink:#e3eaf2;--mute:#9fb0c2;--line:#2c3f55;--panel:#142233;
  --concrete:#1c2c3e;--steel:#8fb0ff;--steel2:#5fd3bd;--measure:#ff8a80;--accent:#8fb0ff;--lap:rgba(143,176,255,.18)}}
*{box-sizing:border-box}
body{margin:0;background:var(--bg);color:var(--ink);font:16px/1.6 system-ui,"Segoe UI",Tahoma,Arial,sans-serif}
header,main{max-width:1240px;margin-inline:auto;padding:22px max(4vw,16px)}
header{border-bottom:1px solid var(--line)}
h1{font-size:clamp(24px,3.4vw,32px);line-height:1.2;margin:0 0 8px}
h2{font-size:20px;line-height:1.3;margin:28px 0 8px}
h3{font-size:16px;margin:0 0 6px}
p{margin:0 0 10px;max-width:80ch}
.lead,.mute,cite{color:var(--mute)}
cite{font-style:normal}
table.words{border-collapse:collapse;width:100%;margin:0 0 16px;font-size:14px}
table.words th,table.words td{border:1px solid var(--line);padding:8px 10px;vertical-align:top;text-align:start}
table.words th{background:var(--panel)}
.note{font-size:13px;color:var(--mute);margin:6px 0 0}
.measure,svg text.measure{color:var(--measure);fill:var(--measure);font-weight:700}
.options{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(100%,300px),1fr));gap:16px;margin:12px 0}
.option{border:1px solid var(--line);border-radius:8px;padding:14px 16px}
.option.recommended{border:2px solid var(--accent)}
.badge{display:inline-block;margin:0 0 6px;padding:0 10px;border:1.5px solid var(--accent);border-radius:12px;color:var(--accent);font-size:13px;font-weight:700}
.why{border-inline-start:3px solid var(--accent);padding-inline-start:10px}
.figs{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(100%,290px),1fr));gap:14px}
figure{margin:0;border:1px solid var(--line);border-radius:6px;padding:8px;background:var(--panel)}
figcaption{margin:0 0 4px}
svg{display:block;width:100%;max-width:360px;height:auto;margin-inline:auto}
svg text{font:600 12px system-ui,"Segoe UI",Tahoma,Arial,sans-serif;fill:var(--ink);direction:ltr}
.concrete{fill:var(--concrete);stroke:var(--line)}
.cap{fill:none;stroke:var(--line);stroke-dasharray:3 3}
.lapband{fill:var(--lap)}
.level{stroke:var(--line);stroke-dasharray:4 3}
.bar{fill:var(--steel)}
.bar.small{fill:var(--steel2)}
.bar.short{fill:var(--measure)}
svg text.overlap{fill:var(--measure);stroke:var(--measure);stroke-width:.6px}
#layout-check{margin:0;padding:10px max(4vw,16px);background:var(--measure);color:var(--bg);font-weight:700;white-space:pre-line}
"""


def check(page):
    """Stop at a number in the page's text that did not pass through put."""
    text = re.sub(r"<(cite|code|time|script|style)\b[^>]*>.*?</\1>", " ", page, flags=re.S)
    text = html.unescape(re.sub(r"<[^>]+>", " ", text))
    text = re.sub(r"\bK-\d\d\b", " ", text)     # a rule's name, not a number
    allowed = {re.sub(r"[^0-9,.]", "", t) for t in SHOWN}
    loose = sorted({t for t in re.findall(r"\d[\d,]*(?:\.\d+)?", text) if t.rstrip(",.") not in allowed})
    if loose:
        sys.exit("numbers on the page that the model did not give: " + ", ".join(loose))


PAGE = ("<!DOCTYPE html>\n<html lang=\"en\" dir=\"ltr\">\n<head>\n<meta charset=\"utf-8\">\n"
        "<meta name=\"viewport\" content=\"width=device-width,initial-scale=1\">\n"
        "<title>K-04's lap rise: two questions from the review</title>\n<style>" + CSS + "</style>\n</head>\n<body>\n"
        "<p id=\"layout-check\" role=\"status\" hidden></p>\n" + BODY + "\n<script>\n"
        + (HERE / "overlap.js").read_text(encoding="utf-8") + "\n</script>\n</body>\n</html>\n")
check(PAGE)
OUT.mkdir(parents=True, exist_ok=True)
(OUT / "index.html").write_text(PAGE, encoding="utf-8", newline="\n")

# ---- the question lines, from the same numbers ----
QUESTION = dict(
    q1=[dict(option="A", text=k04_words(Q1[1]["d"], True)), dict(option="B", text=k04_words(Q1[1]["d"], False))],
    q2=dict(p02_rise=mm(P02["rise"]), p02_kg=kg(P02["kg"]), p04_rise=mm(P04["rise"]), p04_kg=kg(P04["kg"]),
            other=mm(SHORT_NOW[0][1] - SHORT_NOW[0][0]), offcut=mm(OFFCUT), lines=count(SHORT_LINES),
            offcut_kg=kg_plain(OFFCUT_KG)),
    words=[dict(id=q["id"], today=re.sub("<[^>]+>", "", k04_words(q["d"], False)),
                proposed=re.sub("<[^>]+>", "", k04_words(q["d"], True))) for q in Q1])
(OUT / "question.json").write_text(json.dumps(QUESTION, ensure_ascii=False, indent=1), encoding="utf-8")
print(json.dumps(QUESTION, ensure_ascii=False, indent=1))
