"""Build revision 3 of #1447's page: question 2 again, once bars that stop end at the zone's end (#1500).

    python -I build_rev3.py --out index.html

Runs RebarX's reference model, tools/rebarx/pile_model.py as it was at #1492's head (MODEL_AT, read from the
repository's history with git, or from --model), on the owner's pile of #1447 through
model_rev3.py, which puts #1500's Settings option «Bars past a zone change» in memory, and builds the page with
revision 2's build.py: its checks, its standing pile and its options. Every number is put from the model through
Values and checked before anything is written, and so is every mark and rule id, and every notice and warning the
model gave for a pile the page draws. Each suggestion is worked out as #1447's answers give it: the end of the zone
whose bars make the run moves up by the run's excess, and the model runs again for its kg. Under one lap the model
must give revision 2's core numbers, or nothing is written. The standard library only.
"""
from __future__ import annotations

import argparse
import json
import pathlib
import re
import subprocess
import sys
import tempfile

HERE = pathlib.Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import build as b  # noqa: E402  revision 2's builder
import model_rev3 as M  # noqa: E402
from owner_words import ANSWER_1494, OWNER_1494  # noqa: E402

MODEL = "tools/rebarx/pile_model.py"
MODEL_AT = "340b0861"                       # #1492's head: the model the page was built from
DUMP = HERE / "dump.json"                   # revision 2's core numbers
TOL = 1e-6
ARTIFACT_TITLE = "RebarX: why p-02 and p-04, and what RebarX should tell the user"
REVISIONS = ('<nav class="revs" aria-label="Revisions"><cite>Revision 3 · 2026-12-22 · question 2 again, after '
             '#1500</cite><a href="rev-2.html"><cite>Revision 2 · question 2 in detail</cite></a>'
             '<a href="rev-1.html"><cite>Revision 1 · the page as first asked</cite></a></nav>')
ANSWER_1459 = "علامة واحدة (موصى به)"     # #1459 -7956037990, as the coordinating session relayed it


def zone_of(zones: list[dict], notice: dict) -> int:
    """The zone whose bars make a notice's run: the one zone of its bar size."""
    d = float(notice["data"]["bar"])
    mine = [i for i, z in enumerate(zones, 1) if abs(z["bar"] - d) < TOL]
    if len(mine) != 1:
        raise b.BuildError(f"{len(mine)} zones of H{d:g}, and a suggestion needs one")
    return mine[0]


def moved(zones: list[dict], i: int, x: float) -> list[dict]:
    """Zone i's end x higher, the zone under it taking up the length: #1447's answer, «Zone end only»."""
    if i >= len(zones):
        raise b.BuildError("the bottom zone ends at the cage's end, and no suggestion moves it")
    return M.zones_with(zones, i, zones[i - 1]["to"] - x)


def stock_bars(v: dict) -> list[dict[float, int]]:
    """Each kind of bar line: its runs by bar size, and how many stock bars each is cut from."""
    out = []
    for line in v["lines"]:
        runs: dict[float, int] = {}
        for run in b.runs_of(line):
            if run[0]["bar"] in runs:
                raise b.BuildError("a bar line holds two runs of one size")
            runs[run[0]["bar"]] = len(run)
        out.append(runs)
    return out


def gained(before: dict, after: dict) -> list[tuple[int, float]]:
    """The runs a change cuts from more stock bars than before, as (kind of line, bar size)."""
    if [line["count"] for line in before["lines"]] != [line["count"] for line in after["lines"]]:
        raise b.BuildError("a change moves bars from one kind of line to another")
    return [(li, d) for li, (was, now) in enumerate(zip(stock_bars(before), stock_bars(after)))
            for d, n in now.items() if n > was.get(d, 1)]


def notice_on(v: dict, rule: str, **match) -> tuple[int, dict]:
    found = [(i, n) for i, n in enumerate(v["notices"])
             if n["rule"] == rule and all(n["data"].get(k) == want for k, want in match.items())]
    if len(found) != 1:
        raise b.BuildError(f"{len(found)} {rule} notices with {match}, and the page words one")
    return found[0]


def run_of(v: dict, li: int, d: float) -> list[dict]:
    """The run of bar size d on kind of line li."""
    runs = [run for run in b.runs_of(v["lines"][li]) if abs(run[0]["bar"] - d) < TOL]
    if len(runs) != 1:
        raise b.BuildError(f"line {li} holds {len(runs)} runs of H{d:g}")
    return runs[0]


def same_lines(v: dict, core: dict) -> bool:
    return (abs(v["kgPerPile"] - core["kgPerPile"]) < 1e-6
            and [(x["mark"], x["length"], x["perPile"]) for x in v["bars"]]
            == [(x["mark"], x["length"], x["perPile"]) for x in core["bars"]]
            and [(line["count"], [(p["mark"], p["from"], p["to"]) for p in line["bars"]]) for line in v["lines"]]
            == [(line["count"], [(p["mark"], p["from"], p["to"]) for p in line["bars"]]) for line in core["lines"]])


def model_at(folder: pathlib.Path) -> pathlib.Path:
    """The model as it was at MODEL_AT, read from the repository's history into `folder`."""
    shown = subprocess.run(["git", "-C", str(HERE), "show", f"{MODEL_AT}:{MODEL}"], capture_output=True)
    if shown.returncode != 0:
        raise b.BuildError(f"git could not read {MODEL} at {MODEL_AT} "
                           f"({shown.stderr.decode('utf-8', 'replace').strip()}): pass --model")
    path = folder / "pile_model.py"
    path.write_bytes(shown.stdout)
    return path


def build_page(model_file: pathlib.Path) -> tuple:
    dump = json.loads(DUMP.read_text(encoding="utf-8"))
    core = dump["variants"]
    zones = [dict(z) for z in core["base"]["inputs"]["zones"]]
    for z in zones:
        for k in ("from", "to", "bar"):
            z[k] = float(z[k])
    proj = dump["project"]
    for name, mine in (("diameter", M.DIAMETER), ("cage", M.CAGE), ("projection", M.PROJECTION),
                       ("minClear", M.MIN_CLEAR), ("lapLarge", M.LAP_MAIN)):
        if abs(proj[name] - mine) > TOL:
            raise b.BuildError(f"the pile's {name} is {proj[name]} in revision 2 and {mine} here")
    stock = float(core["base"]["inputs"]["stock"])
    model = M.load(model_file)

    def run(past: str, zs: list[dict], st: float = stock) -> dict:
        return M.run(model, past, zs, st)

    # Under one lap, the model gives revision 2's core numbers: the pile and its two zone changes.
    for key, zs in (("base", zones), ("zone1", moved(zones, 1, 500.0)), ("zone2", moved(zones, 2, 1200.0))):
        if [dict(z, **{k: float(z[k]) for k in ("from", "to", "bar")}) for z in core[key]["inputs"]["zones"]] != zs:
            raise b.BuildError(f"revision 2's {key} is not the zones this page runs")
        if not same_lines(run(M.ONE_LAP, zs), core[key]):
            raise b.BuildError(f"under one lap the model does not give revision 2's core numbers for {key}")

    v: dict[str, dict] = {"lap": run(M.ONE_LAP, zones), "end": run(M.ZONE_END, zones)}
    end, lap = v["end"], v["lap"]
    i02, k02 = notice_on(end, "K-04", mark="p-02")
    i04, k04 = notice_on(end, "K-04", mark="p-04")
    if [n["data"].get("mark") for n in end["notices"] if n["rule"] == "K-04"] != ["p-02", "p-04"]:
        raise b.BuildError("under the zone end the K-04 notices are not p-02's and p-04's")
    z02, z04 = zone_of(zones, k02), zone_of(zones, k04)
    v["endA"] = run(M.ZONE_END, moved(zones, z02, float(k02["data"]["excess"])))
    v["endD"] = run(M.ZONE_END, moved(zones, z04, float(k04["data"]["excess"])))
    v["lapA"] = run(M.ONE_LAP, moved(zones, z02, float(k02["data"]["excess"])))
    # Option C: while the moved end cuts another run from one more stock bar, the next end moves up too.
    zc, j, x02 = moved(zones, z02, float(k02["data"]["excess"])), z02, float(k02["data"]["excess"])
    v["endC"] = run(M.ZONE_END, zc)
    while gained(end, v["endC"]):
        j += 1
        zc = moved(zc, j, x02)
        v["endC"] = run(M.ZONE_END, zc)
    v["b"] = run(M.ONE_LAP, zones, 12500.0)     # revision 2's change b: Stock length 12,500

    grown = gained(end, v["endA"])
    if len(grown) != 1 or gained(end, v["endD"]) or gained(lap, v["lapA"]) or j != z02 + 1:
        raise b.BuildError(f"the suggestions do not cut runs as this page words them: {grown}")
    gl, gd = grown[0]
    grun = run_of(v["endA"], gl, gd)
    if len(grun) != 2:
        raise b.BuildError("the run the suggestion grows is cut from more than two stock bars")
    gi, gk = notice_on(v["endA"], "K-04", mark=grun[-1]["mark"])
    zg = zone_of(v["endA"]["inputs"]["zones"], gk)
    if abs(grun[-1]["to"] - v["endA"]["inputs"]["zones"][zg - 1]["to"]) > TOL:
        raise b.BuildError("the run the suggestion grows does not stop at its zone's end")
    nxt = moved(v["endA"]["inputs"]["zones"], zg, float(gk["data"]["excess"]))
    if nxt != v["endC"]["inputs"]["zones"]:
        raise b.BuildError("the grown run's own suggestion is not option C's Lengths")

    V, N = b.Values(), b.Names()
    V.put("in.diameter", M.DIAMETER)
    V.put("in.cage", M.CAGE)
    V.put("in.lap", M.LAP_MAIN)
    base_of = {"lap": "lap", "lapA": "lap", "end": "end", "endA": "end", "endC": "end", "endD": "end"}
    issues: set[str] = set()
    for key, base in base_of.items():
        b.put_variant(V, N, key, v[key], v[base]["kgPerPile"])
    marks = {key: {x["mark"] for x in var["bars"]} for key, var in v.items()}
    for key, var in v.items():
        for i, n in enumerate(var["notices"]):
            N.add(f"rule:{key}", n["rule"])
            for f, value in n["data"].items():
                if f == "type":
                    continue
                if f in ("mark", "first", "last", "lapped", "beside"):
                    if value not in marks[key]:
                        raise b.BuildError(f"{key}: {n['rule']} names {value}, which the schedule does not list")
                    N.add(f"mark:{key}", value)
                else:
                    V.put(f"{key}.n{i}.{f}", float(value))
        for i, issue in enumerate(var["issues"]):
            N.add(f"rule:{key}", issue["rule"])
        if key != "lapA":
            issues |= {f"{key}:{i}" for i in range(len(var["issues"]))}
            issues |= {f"{key}:n{i}" for i in range(len(var["notices"]))}
    if len(v["lapA"]["notices"]) != 1 or v["lapA"]["issues"]:
        raise b.BuildError("under one lap p-02's suggestion gives more than the one K-06 the page words")
    issues.add("lapA:n0")
    for x in v["b"]["bars"]:
        N.add("mark:b", x["mark"])
    rb = v["b"]
    if [n["rule"] for n in rb["notices"]] != ["K-04", "K-05"] or len(rb["issues"]) != 1:
        raise b.BuildError(f"revision 2's change b gives {[n['rule'] for n in rb['notices']]} and "
                           f"{len(rb['issues'])} warnings, not the K-04, K-05 and S-01 #1447 -7955506220 records")
    V.put("b.stock", rb["inputs"]["stock"])
    V.put("b.warnings", len(rb["issues"]))
    V.put("b.infos", len(rb["notices"]))

    def s(key: str, digits: int = 0, sign: bool = False) -> str:
        return V.show(key, digits, sign=sign)

    def mk(key: str, mark: str) -> str:
        return N.show(f"mark:{key}", mark)

    def rule(key: str, rid: str) -> str:
        return N.show(f"rule:{key}", rid)

    def Z(i: int) -> str:
        return f'<code class="id">zone {i}</code>'

    def title_of(key: str, i: int, n: dict) -> str:
        d, k = n["data"], f"{key}.n{i}"
        if n["rule"] == "K-04":
            return (f'Bar {mk(key, d["mark"])} adds only {s(k + ".excess")} mm: {s(k + ".lap")} of its '
                    f'{s(k + ".length")} mm is lap.')
        if n["rule"] == "K-05":
            return (f'Bar {mk(key, d["mark"])} laps {mk(key, d["lapped"])} and {mk(key, d["beside"])} at once, from '
                    f'{s(k + ".from")} to {s(k + ".to")} mm.')
        if n["rule"] == "K-06" and d["laps"] == 1:
            return f'Bars {mk(key, d["first"])} and {mk(key, d["last"])} lap from {s(k + ".from1")} to {s(k + ".to1")} mm.'
        raise b.BuildError(f"{key}: the page has no words for {n}")

    def pile(key: str, label: str) -> str:
        svg = b.standing(V, N, key, v[key], {n["data"]["mark"] for n in v[key]["notices"] if n["rule"] == "K-04"},
                         label)
        svg, count = re.subn(r'(text-anchor="end">)T(<tspan data-key="' + re.escape(key) + r'\.z\d+\.bar")',
                             r"\1H\2", svg)
        if count != len(v[key]["inputs"]["zones"]):
            raise b.BuildError(f"{key}: {count} zone labels read H, of {len(v[key]['inputs']['zones'])}")
        return svg

    def figure(key: str, head: str, against: tuple[str, str] | None = None) -> str:
        var = v[key]
        kg = f'{s(key + ".kg", 1)} kg a pile'
        if against:
            kg += f", {s(against[0], 1, sign=True)} {against[1]}"
        feet = [f'<p class="foot" data-issue="{key}:{i}">{rule(key, "S-01")} Warning: {s(f"{key}.issue{i}.clear", 1)} '
                f'mm clear, from {s(f"{key}.issue{i}.from")} to {s(f"{key}.issue{i}.to")}</p>'
                for i in range(len(var["issues"]))]
        feet += [f'<p class="foot" data-issue="{key}:n{i}">{rule(key, n["rule"])} {title_of(key, i, n)}</p>'
                 for i, n in enumerate(var["notices"])]
        if not feet:
            feet = ['<p class="foot">No notice, no warning</p>']
        return (f"<figure><figcaption>{head}</figcaption>{pile(key, b.plain(head))}"
                f'<p class="foot">{kg}</p>{"".join(feet)}</figure>')

    # The numbers the words read, each from the model.
    V.put("end.less", lap["kgPerPile"] - end["kgPerPile"])
    V.put("end.vslap", end["kgPerPile"] - lap["kgPerPile"])
    stop0 = run_of(end, 0, zones[1]["bar"])
    if len(stop0) != 1 or abs(stop0[0]["to"] - zones[1]["to"]) > TOL:
        raise b.BuildError("under the zone end the lines that stop are not one stock bar ending at zone 2's end")
    V.put("end.stoprun", stop0[0]["to"] - stop0[0]["from"])
    p02 = next(x for x in end["bars"] if x["mark"] == "p-02")
    V.put("end.p02.past", p02["to"] - zones[0]["to"])
    if abs(V.get("end.p02.past") - M.LAP_MAIN * zones[0]["bar"]) > TOL:
        raise b.BuildError("p-02 does not lap one lap past zone 1's end")
    same = b.same_bars(end)
    if same != [["p-03", "p-05"]]:
        raise b.BuildError(f"under the zone end the same bar sits under {same}, not p-03 and p-05")
    V.put("end.same", sum(x["perPile"] for x in end["bars"] if x["mark"] in same[0]))
    V.put("end.samebar", next(x["bar"] for x in end["bars"] if x["mark"] == "p-03"))
    V.put("end.samelength", next(x["length"] for x in end["bars"] if x["mark"] == "p-03"))
    V.put("endA.shift", zones[z02 - 1]["to"] - v["endA"]["inputs"]["zones"][z02 - 1]["to"])
    V.put("endA.h25", run_of(v["endA"], 0, zones[0]["bar"])[0]["to"] - run_of(v["endA"], 0, zones[0]["bar"])[0]["from"])
    ik6, k6 = notice_on(v["endA"], "K-06")
    il6, l6 = notice_on(v["lapA"], "K-06")
    k6last = k6["data"]["last"]
    ic4, c4 = next((i, n) for i, n in enumerate(v["endC"]["notices"]) if n["rule"] == "K-04")
    zcs = v["endC"]["inputs"]["zones"]
    V.put("endC.shift", zones[0]["to"] - zcs[0]["to"])
    if abs((zones[1]["to"] - zcs[1]["to"]) - V.get("endC.shift")) > TOL or abs(zcs[2]["to"] - zones[2]["to"]) > TOL:
        raise b.BuildError("option C does not move both size changes up by the same length")
    V.put("endD.shift", zones[z04 - 1]["to"] - v["endD"]["inputs"]["zones"][z04 - 1]["to"])
    go, stop = run_of(v["endD"], 1, zones[1]["bar"]), run_of(v["endD"], 0, zones[1]["bar"])
    if len(go) != 1 or len(stop) != 1:
        raise b.BuildError("after p-04's suggestion an H20 run is still more than one stock bar")
    V.put("endD.go", go[0]["to"] - go[0]["from"])
    V.put("endD.stop", stop[0]["to"] - stop[0]["from"])

    title = (f'RebarX: what the messages on {mk("end", "p-02")} and {mk("end", "p-04")} suggest once bars stop at '
             "the zone's end")
    lead = (
        f'<p class="lead">This revision re-checks <code class="id">Question 2</code> on the same pile as '
        f'<cite>revision 2</cite>: one pile type, Ø{s("in.diameter")}, cage {s("in.cage")}; zones '
        f'H{s("end.z1.bar")} ×{s("end.z1.count")} to {s("end.z1.to")}, H{s("end.z2.bar")} ×{s("end.z2.count")} to '
        f'{s("end.z2.to")}, H{s("end.z3.bar")} ×{s("end.z3.count")} to {s("end.z3.to")}; stock bars of '
        f'{s("end.stock")}; laps of {s("in.lap")}Ø. All lengths are in mm.</p>'
        '<p class="lead">You answered <code class="id">Question 2</code> «Zone end only» <cite>(#1447 -7953917413)</cite>: a run that a stock '
        "bar nearly holds gets a message that suggests the zone Lengths that cut it as one bar, and the stock length "
        "stays as it is. Since then, you chose that bars that stop where a zone has fewer bars end at that zone's end "
        f'<cite>(#1494)</cite>. This page runs your pile that way. The answer holds: every suggestion is still a zone '
        'Length. One case is new: a suggested end can cut another run from one more stock bar. It is '
        '<a href="#question-3"><code class="id">Question 3</code></a>.</p>'
        "<p class=\"lead\">Every number comes from RebarX's reference model, <code>tools/rebarx/pile_model.py</code> at "
        f"<code>{MODEL_AT}</code> <cite>(#1492)</cite>, with <cite>#1500</cite>'s rule put in memory until it lands. "
        "Under one lap the model gives <cite>revision 2</cite>'s core numbers for your pile and for its two zone changes; the "
        "builder checks that before it writes a word. The record is <cite>#1447</cite>.</p>")

    K04, K05, K06, S01 = (rule("end", "K-04"), rule("end", "K-05"), rule("endA", "K-06"), rule("end", "S-01"))
    legend = (f'<p><span class="swatch" style="background:var(--steel)"></span>a bar '
              f'<span class="swatch" style="background:var(--measure)"></span>a last bar half or more lap, {K04} '
              '<span class="swatch" style="background:var(--steel);opacity:.25"></span>a lap '
              f'<span class="swatch" style="background:var(--measure);opacity:.35"></span>where {S01} warns. '
              "Each pile stands with the cut-off at the top of the first zone, depths in mm. Each column is one kind "
              "of bar line, with how many there are. Under each pile, its kg and every notice the model gives.</p>")
    body = []
    body.append(
        '<section id="settings"><h2>Your pile, with the bars that stop ending at the zone\'s end</h2>'
        f'<p>On <cite>#1494</cite> you answered <q lang="ar" dir="rtl">{ANSWER_1494}</q>. <cite>#1500</cite> builds it as '
        "a Settings option, «Bars past a zone change»: blank for the zone's end, the default; one lap, today's rule; "
        f"or a length. On your pile {Z(2)} has {s('end.z2.count')} bars and {Z(3)} {s('end.z3.count')}, so "
        f"{s('end.line0.count')} of the H{s('end.z2.bar')} lines stop.</p>" + legend
        + '<div class="piles">'
        + figure("lap", "One lap · today's rule")
        + figure("end", "Zone end · #1500's default".replace("#1500", "<cite>#1500</cite>"), ("end.vslap", "against one lap"))
        + "</div><ul>"
        f"<li>Under the zone end, the {s('end.line0.count')} lines that stop end at {s('end.z2.to')}. Their "
        f"H{s('end.z2.bar')} run is {s('end.stoprun')}, one stock bar, {mk('end', 'p-05')}: {s('end.less', 1)} kg "
        "less a pile.</li>"
        f"<li>{mk('end', 'p-02')}'s run does not stop: it changes size, so it still laps {s('end.p02.past')} into "
        f"{Z(2)}. Its {K04} and {K05} stay, and so does {S01}.</li>"
        f"<li>{mk('end', 'p-04')}'s {K04} stays on the {s('end.line1.count')} lines that go on into the "
        f"H{s('end.z3.bar')}. The {s('end.line0.count')} lines that stop no longer carry it.</li>"
        f"<li>{mk('end', 'p-03')} and {mk('end', 'p-05')} are one bar, H{s('end.samebar')} {s('end.samelength')}, "
        f"under two marks. Once <cite>#1459</cite> is built they are one mark, ×{s('end.same')} "
        f'<cite>(#1459 -7956037990: <q lang="ar" dir="rtl">{ANSWER_1459}</q>)</cite>.</li></ul></section>')

    a_marks = {n["data"]["mark"] for n in v["endA"]["notices"] if n["rule"] == "K-04"}
    gmark = gk["data"]["mark"]
    if a_marks != {gmark}:
        raise b.BuildError(f"after p-02's suggestion K-04 falls on {sorted(a_marks)}, not on the grown run alone")
    gkey = f"endA.n{gi}"
    body.append(
        f'<section id="suggestions"><h2>What {K04} suggests under the zone end</h2>'
        "<p>Each message suggests the zone Lengths that cut its run as one bar. Each suggestion is worked out on the "
        "inputs as they stand, the option included, and the model runs again for its kg. Each is drawn on your pile, "
        "yours on the left. Marks are numbered again in each pile, as the schedule numbers them.</p>"
        f'<div class="case" id="case-p02"><h3>{mk("end", "p-02")}: the H{s("end.z1.bar")} run</h3><div class="piles">'
        + figure("end", "Yours")
        + figure("endA", f'After {mk("end", "p-02")}\'s suggestion · {Z(1)} Length {s("endA.z1.len")}, {Z(2)} '
                         f'{s("endA.z2.len")}', ("endA.dkg", "against yours"))
        + figure("endC", f'Both ends moved · Lengths {s("endC.z1.len")}, {s("endC.z2.len")}, {s("endC.z3.len")}',
                 ("endC.dkg", "against yours"))
        + "</div><ul>"
        f"<li>{mk('end', 'p-02')}'s suggestion moves {Z(1)}'s end {s('endA.shift')} higher. The "
        f"H{s('end.z1.bar')} run becomes {s('endA.h25')}, one stock bar: {mk('end', 'p-02')}, its {K05} and {S01} "
        f"go, {s('endA.dkg', 1)} kg a pile.</li>"
        f"<li>But {Z(2)} grows by the same {s('endA.shift')}, so the {s(f'endA.line{gl}.count')} lines that stop at "
        f"its end now run {s(gkey + '.run')}: a stock bar and a last bar, {mk('endA', gmark)}, of "
        f"{s(gkey + '.length')}, {s(gkey + '.lap')} of it lap. That is a new {K04}. The lines that go on run "
        f"{s(f'endA.n{ik6}.run')} where they ran {s(f'end.n{i04}.run')}: their last bar grows to "
        f"{s(f'endA.{k6last}.length')}, past two laps, so {mk('end', 'p-04')}'s {K04} becomes a "
        f"{K06}.</li>"
        f"<li>Under one lap this does not happen. There the lines that stop already run past {Z(2)}'s end, and the "
        f"same suggestion gives {s('lapA.dkg', 1)} kg a pile, with a "
        f'<span data-issue="lapA:n0">{rule("lapA", "K-06")}</span> on H{s(f"lapA.n{il6}.bar")} runs of '
        f"{s(f'lapA.n{il6}.run')}.</li>"
        f"<li>Moving {Z(2)}'s end up with {Z(1)}'s, on the right, keeps the lines that stop one bar: both size "
        f"changes move {s('endC.shift')} higher, {s('endC.dkg', 1)} kg a pile. {mk('endC', c4['data']['mark'])}'s "
        f"{K04} stays on the lines that go on, as {mk('end', 'p-04')}'s did.</li></ul></div>"
        f'<div class="case" id="case-p04"><h3>{mk("end", "p-04")}: the H{s("end.z2.bar")} run on the lines that go on'
        '</h3><div class="piles">'
        + figure("end", "Yours")
        + figure("endD", f'After {mk("end", "p-04")}\'s suggestion · {Z(2)} Length {s("endD.z2.len")}, {Z(3)} '
                         f'{s("endD.z3.len")}', ("endD.dkg", "against yours"))
        + "</div><ul>"
        f"<li>{mk('end', 'p-04')}'s suggestion moves {Z(2)}'s end {s('endD.shift')} higher. Both "
        f"H{s('end.z2.bar')} runs become one stock bar: {s('endD.go')} on the lines that go on, {s('endD.stop')} on "
        f"the lines that stop. {s('endD.dkg', 1)} kg a pile.</li>"
        f"<li>No other run changes: {mk('end', 'p-02')}'s {K04}, its {K05} and {S01} stay.</li></ul></div>"
        "</section>")

    rk4, rk5 = rb["notices"]
    for f in ("length", "excess"):
        V.put(f"b.k04.{f}", float(rk4["data"][f]))
    for f in ("from", "to"):
        V.put(f"b.k05.{f}", float(rk5["data"][f]))
    body.append(
        '<section id="settled"><h2>Settled, not asked</h2><ul>'
        "<li>The Settings option is never suggested. Your answer, «Zone end only», keeps the suggestion to zone "
        "Lengths, and the option is the project's, for every pile type <cite>(#1447 -7953917413, #1500)</cite>.</li>"
        "<li>Each suggestion is worked out on the inputs as they stand, the option included, and its kg come from "
        "the schedule run again with it <cite>(#1447 -7953917413)</cite>. So under one lap the messages stay as you "
        "answered them, and under the zone end they read as the cards below.</li>"
        "<li>Bar sizes read H, not T <cite>(#1386)</cite>.</li>"
        f"<li>One bar, one mark: {mk('end', 'p-03')} and {mk('end', 'p-05')} merge once <cite>#1459</cite> is built. "
        "The marks on this page are the model's today.</li>"
        f"<li>A correction to <cite>revision 2</cite>'s change b, Stock length {s('b.stock')}. <cite>Revision 2</cite> showed one "
        f"Info. The core gives {s('b.warnings')} Warning and {s('b.infos')} Info, and so does the model: "
        f'<span data-issue="b:0">{rule("b", "S-01")}</span>, '
        f'<span data-issue="b:n0">{rule("b", "K-04")}</span> on {mk("b", rk4["data"]["mark"])} '
        f"(a {s('b.k04.length')} mm bar that adds only {s('b.k04.excess')}) and "
        f'<span data-issue="b:n1">{rule("b", "K-05")}</span> on {mk("b", rk5["data"]["mark"])} from '
        f"{s('b.k05.from')} to {s('b.k05.to')}. <cite>Revision 2</cite> read one bar line as a mark and missed the {rule('b', 'K-05')} "
        "<cite>(#1447 -7955506220)</cite>. The stock length is no longer suggested, so nothing else follows.</li>"
        "</ul></section>")

    # Question 3: K-04's two messages under the zone end, as the window's Issues tab would list them.
    def fix(q: str, tag: str, after: list[dict], kgkey: str) -> str:
        changed = [i for i, (z0, z1) in enumerate(zip(zones, after), 1)
                   if abs((z0["to"] - z0["from"]) - (z1["to"] - z1["from"])) > TOL]
        if len(changed) != 2:
            raise b.BuildError(f"{q}: the suggestion changes {len(changed)} Lengths, and the words name two")
        for i in changed:
            V.put(f"{q}.{tag}.z{i}", after[i - 1]["to"] - after[i - 1]["from"])
        V.put(f"{q}.{tag}.kg", V.get(kgkey))
        first, second = changed
        return (f"To cut them as one bar, set longitudinal {Z(first)}'s Length to {s(f'{q}.{tag}.z{first}')} and "
                f"{Z(second)}'s to {s(f'{q}.{tag}.z{second}')} ({s(f'{q}.{tag}.kg', 1)} kg a pile).")

    def message(i: int, n: dict, fix_words: str, cell: int) -> str:
        k = f"end.n{i}"
        return (f'<div class="msg"><p class="row"><span class="sev" role="img" aria-label="Info">i</span>'
                f'<span class="title">{title_of("end", i, n)}</span></p>'
                f'<p class="more">The H{s(k + ".bar")} bars run {s(k + ".run")} mm with {s(k + ".stock")} mm stock '
                f'bars.</p><p class="more">{fix_words}</p><p class="cell">Goes to longitudinal {Z(cell)}, Length</p>'
                "</div>")

    V.put("3A.then.bar", gd)
    V.put("3A.then.count", v["endA"]["lines"][gl]["count"])
    V.put("3A.then.run", float(gk["data"]["run"]))
    then = (f" Then the H{s('3A.then.bar')} bars on the {s('3A.then.count')} lines that stop at {Z(zg)}'s end run "
            f"{s('3A.then.run')} mm, longer than one stock bar.")
    msgs = {q: message(i02, k02, fix(q, "p02", v["endC" if q == "3C" else "endA"]["inputs"]["zones"],
                                    "endC.dkg" if q == "3C" else "endA.dkg"), z02) for q in ("3A", "3B", "3C")}
    msgs["3A"] = msgs["3A"].replace(" kg a pile).</p>", " kg a pile)." + then + "</p>", 1)
    if then not in msgs["3A"]:
        raise b.BuildError("option A's message lost its line about the grown run")
    for q in ("3A", "3B", "3C"):
        msgs[q] += message(i04, k04, fix(q, "p04", v["endD"]["inputs"]["zones"], "endD.dkg"), z04)
    V.put("3B.next.count", v["endA"]["lines"][gl]["count"])
    V.put("3B.next.z2", zcs[1]["to"] - zcs[1]["from"])
    V.put("3B.next.z3", zcs[2]["to"] - zcs[2]["from"])
    V.put("3B.next.kg", V.get("endC.dkg"))
    V.put("3C.shift", V.get("endC.shift"))
    options = [
        b.Option("3", "A", "The end, and what it does to the other runs",
                 msgs["3A"],
                 recommended=True,
                 reason="One end moves, as your answer gave it, and the message says what that move does to the other "
                        "runs, from the same run of the schedule that gives its kg, so the designer sees the whole "
                        f"effect before changing a cell. C also moves the point where the {s('end.z2.count')} bars "
                        f"drop to {s('end.z3.count')} up by {s('endC.shift')}: fewer bars over that length, a change "
                        f"of design the H{s('end.z1.bar')} run does not need. B leaves the new notice to be found "
                        "after the change.",
                 source=f'Your answers on #1447 (2026-12-22, «Zone end only») and on #1494 (2026-12-22): '
                        f'<q lang="ar" dir="rtl">{OWNER_1494}</q>. The added line is the session\'s own.'),
        b.Option("3", "B", "The end only, as answered",
                 msgs["3B"] + f"<p>After the change, the {s('3B.next.count')} lines that stop get "
                              f"{mk('endA', gmark)}'s own {K04}, and its message suggests {Z(2)}'s Length "
                              f"{s('3B.next.z2')} and {Z(3)}'s {s('3B.next.z3')}: C's Lengths, {s('3B.next.kg', 1)} kg "
                              "a pile against yours.</p>"),
        b.Option("3", "C", "Only ends that leave the other runs as many bars as they were",
                 msgs["3C"] + "<p>Where one end would cut another run from one more stock bar, the message moves the "
                              f"next end too. Here both size changes move {s('3C.shift')} higher, and the "
                              f"H{s('end.z1.bar')} run alone needs only the first.</p>"),
    ]
    b.check_options(options)
    qtitle = "When a suggested end cuts another run from one more stock bar, what does the message say?"
    cards = "".join(b.card(o) for o in options)
    body.append(
        f'<section id="question-3"><h2><code class="id">Question 3</code> · {qtitle}</h2>'
        f"<p>Each card holds {K04}'s two messages on your pile under the zone end, word for word. The Issues tab "
        "lists each by its icon, its title and the cell it goes to; the run's line and the suggestion are its "
        "details <cite>(#1438 -7954962310)</cite>. Only the message on "
        f"{mk('end', 'p-02')} differs between the cards.</p>"
        f'<div class="options">{cards}</div></section>')
    asked = b.for_the_question([("3", qtitle)], options)
    return title, lead, "".join(body), asked, V, N, issues


def write(out: pathlib.Path, asked_out: pathlib.Path, model_file: pathlib.Path) -> tuple[int, int]:
    if out.suffix.lower() != ".html":
        raise b.BuildError(f"--out {out} is not an .html page")
    out.unlink(missing_ok=True)
    title, lead, body, asked, V, N, issues = build_page(model_file)
    page = b.TEMPLATE.read_text(encoding="utf-8")
    for name, text in {"LANG": "en", "DIR": "ltr", "PAGE_TITLE": ARTIFACT_TITLE, "TITLE": title, "REVS": REVISIONS,
                       "LEAD": lead, "BODY": body,
                       "LAYOUT_CHECK": b.LAYOUT_CHECK.read_text(encoding="utf-8").strip()}.items():
        if "{{" + name + "}}" not in page:
            raise b.BuildError(f"the template has no {{{{{name}}}}}")
        page = page.replace("{{" + name + "}}", text)
    left = sorted(set(re.findall(r"\{\{\w+\}\}", page)))
    if left:
        raise b.BuildError(f"the template still holds {left}")
    counted = b.check(page, V, N, issues)
    out.write_text(page, encoding="utf-8", newline="\n")
    asked_out.write_text(json.dumps(asked, ensure_ascii=False, indent=1) + "\n", encoding="utf-8", newline="\n")
    return counted


def main(argv: list[str] | None = None) -> int:
    for stream in (sys.stdout, sys.stderr):
        if hasattr(stream, "reconfigure"):
            stream.reconfigure(encoding="utf-8")
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--out", type=pathlib.Path, required=True)
    parser.add_argument("--question", type=pathlib.Path, default=HERE / "question-rev3.json")
    parser.add_argument("--model", type=pathlib.Path,
                        help=f"a copy of {MODEL} as it was at {MODEL_AT}; read from git when left out")
    args = parser.parse_args(argv)
    try:
        with tempfile.TemporaryDirectory() as folder:
            numbers, names = write(args.out, args.question, args.model or model_at(pathlib.Path(folder)))
    except b.BuildError as error:
        print(f"no page written: {error}", file=sys.stderr)
        return 1
    print(f"page written: {numbers} numbers and {names} names checked against the model")
    return 0


if __name__ == "__main__":
    sys.exit(main())
