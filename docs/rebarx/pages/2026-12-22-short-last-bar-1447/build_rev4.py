"""Build revision 4 of #1447's page: the case the owner rejected on revision 3, at the size change at 22,000, and the
owner's two ideas for it, each worked out and checked against ACI 318-19.

    python -I build_rev4.py --out index.html

Runs RebarX's reference model, tools/rebarx/pile_model.py as it was at MODEL_AT, on the owner's pile of #1447, through
model_rev4.py: #1500's «Bars past a zone change» at its default, the zone's end, which the model holds since #1534, and
the Settings option «Size change lap position» set by name, at every size change or at one. The model and the core's
lap constants (Inputs.cs) are read from the repository's history with git, or from --model and --inputs. The page is
built with revision 2's build.py: its checks, its standing pile and its options. Every number is put from the model,
from those constants, or from ACI 318-19's formulas on #1368's basis, and checked before anything is written. Under one
lap the model must cut revision 2's core bars, and every lap the page shows must be the lap #1368 gives the core, or
nothing is written. The standard library only.
"""
from __future__ import annotations

import argparse
import json
import math
import pathlib
import re
import subprocess
import sys
import tempfile

HERE = pathlib.Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import build as b  # noqa: E402  revision 2's builder
import build_rev3 as B3  # noqa: E402  revision 3's helpers
import model_rev3 as M  # noqa: E402
import model_rev4 as R  # noqa: E402
from owner_words import OWNER_1447_REV3, OWNER_231_2  # noqa: E402

MODEL = "tools/rebarx/pile_model.py"
INPUTS = "modules/rebarx/mbi.rebarx.core/Inputs.cs"
MODEL_AT = "0009a1c4"                       # #1534's merge, #1500's zone end: the model and constants the page reads
DUMP = HERE / "dump.json"                   # revision 2's core numbers
TEMPLATE = HERE / "page-rev4.html"          # revision 3's template, with styles for tables and the Arabic summary
TOL = 1e-6
FC, FY = 30.0, 420.0                        # MPa: #1368's basis, as Inputs.cs states it beside the lap defaults
OLD_KG = 162.0                              # revision 3's kg a metre, d²/162, before #1497
LAP_CONSTANTS = ("MinimumLap", "DefaultLapLongitudinalSmall", "DefaultLapLongitudinalLarge", "LargeBarFrom")
ARTIFACT_TITLE = B3.ARTIFACT_TITLE
REVISIONS = ('<nav class="revs" aria-label="Revisions"><cite>Revision 4 · 2026-12-22 · the case at 22,000, and your '
             'two ideas</cite><a href="rev-3.html"><cite>Revision 3 · 2026-12-22 · question 2 again, after #1500</cite></a>'
             '<a href="rev-2.html"><cite>Revision 2 · question 2 in detail</cite></a>'
             '<a href="rev-1.html"><cite>Revision 1 · the page as first asked</cite></a></nav>')
SHOWN = ("T", "I", "II", "U", "D", "E", "Q3", "Z3H")     # every schedule the page shows, notices and warnings included


def from_git(path: str, folder: pathlib.Path) -> pathlib.Path:
    """A file as it was at MODEL_AT, read from the repository's history into `folder`."""
    shown = subprocess.run(["git", "-C", str(HERE), "show", f"{MODEL_AT}:{path}"], capture_output=True)
    if shown.returncode != 0:
        raise b.BuildError(f"git could not read {path} at {MODEL_AT} "
                           f"({shown.stderr.decode('utf-8', 'replace').strip()}): pass --model and --inputs")
    out = folder / pathlib.PurePosixPath(path).name
    out.write_bytes(shown.stdout)
    return out


def lap_constants(inputs: pathlib.Path) -> dict[str, float]:
    """#1368's lap constants, as the core declares them."""
    text = inputs.read_text(encoding="utf-8-sig")
    out = {}
    for name in LAP_CONSTANTS:
        found = re.findall(rf"public const double {name} = (\d+(?:\.\d+)?);", text)
        if len(found) != 1:
            raise b.BuildError(f"Inputs.cs declares {name} {len(found)} times, and the page reads it once")
        out[name] = float(found[0])
    return out


class Code:
    """ACI 318-19 on #1368's basis: f'c and fy as Inputs.cs states them, uncoated bars in normal-weight concrete, every
    factor 1.0. ℓd by §25.4.2.3; the laps #1368 gives a blank lap, as Inputs.cs declares them; ℓdc by §25.4.9.2 and
    §25.4.9.1; ℓsc by §25.5.5.1, fy up to 420 MPa."""

    def __init__(self, k: dict[str, float]) -> None:
        self.k = k
        root = math.sqrt(FC)
        self.large, self.small = FY / (1.7 * root), FY / (2.1 * root)    # ℓd in bar diameters
        self.dc, self.sc = max(0.24 * FY / root, 0.043 * FY), 0.071 * FY
        for d in (k["LargeBarFrom"] - 2, k["LargeBarFrom"]):
            if self.lap(d) < 1.3 * self.ld(d) - TOL:
                raise b.BuildError(f"#1368's lap of H{d:g} is shorter than a Class B splice, 1.3 ℓd")

    def is_large(self, d: float) -> bool:
        return d >= self.k["LargeBarFrom"] - TOL

    def ld(self, d: float) -> float:
        return (self.large if self.is_large(d) else self.small) * d

    def lap(self, d: float) -> float:
        per = self.k["DefaultLapLongitudinalLarge" if self.is_large(d) else "DefaultLapLongitudinalSmall"]
        return max(self.k["MinimumLap"], per * d)

    def ldc(self, d: float) -> float:
        return max(200.0, self.dc * d)

    def lsc(self, d: float) -> float:
        return max(300.0, self.sc * d)


def changes(v: dict) -> list[tuple[float, float, float]]:
    """Each size change of a schedule's zones, top down: its level, the bar above it and the bar below it."""
    zs = v["inputs"]["zones"]
    return [(zs[i - 1]["to"], zs[i - 1]["bar"], zs[i]["bar"]) for i in range(1, len(zs))
            if abs(zs[i - 1]["bar"] - zs[i]["bar"]) > TOL]


def laps(v: dict) -> list[dict]:
    """Every lap of a schedule: two bars next to each other on a line, top down, and how far they overlap."""
    out = []
    for li, line in enumerate(v["lines"]):
        bars = sorted(line["bars"], key=lambda x: (x["from"], x["to"]))
        for up, low in zip(bars, bars[1:]):
            if up["to"] - low["from"] <= TOL:
                raise b.BuildError(f"{up['mark']} and {low['mark']} stand next to each other on a line and do not lap")
            out.append(dict(line=li, upper=up, lower=low, start=low["from"], end=up["to"], length=up["to"] - low["from"]))
    return out


def change_lap(v: dict, level: float, above: float, below: float) -> tuple[float, float, str]:
    """The one lap at a size change, the same on every line that crosses it, and which bars cross the change."""
    found = {(round(x["start"], 6), round(x["end"], 6)) for x in laps(v)
             if abs(x["upper"]["bar"] - above) < TOL and abs(x["lower"]["bar"] - below) < TOL}
    if len(found) != 1:
        raise b.BuildError(f"the size change at {level:g} has {len(found)} laps, and the page draws one")
    (start, end), = found
    if abs(start - level) < TOL:
        return start, end, R.DOWN
    if abs(end - level) < TOL:
        return start, end, R.UP
    raise b.BuildError(f"the lap at the size change at {level:g} does not start or end there")


def going_on(v: dict) -> tuple[int, int]:
    """The kind of line that runs to the cage's end, and the kind that stops at the count drop."""
    go = [li for li, line in enumerate(v["lines"]) if max(x["to"] for x in line["bars"]) > M.CAGE - TOL]
    if len(go) != 1 or len(v["lines"]) != 2:
        raise b.BuildError("the page words two kinds of bar line, one running to the cage's end")
    return go[0], 1 - go[0]


def placed(line: dict) -> list[tuple]:
    """A line's bars, marks aside."""
    return sorted((x["bar"], round(x["from"], 6), round(x["to"], 6)) for x in line["bars"])


def notice_rules(v: dict) -> list[str]:
    return sorted([n["rule"] for n in v["notices"]] + [i["rule"] for i in v["issues"]])


def build_page(model_file: pathlib.Path, inputs_file: pathlib.Path) -> tuple:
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
    if len(zones) != 3 or not zones[0]["bar"] > zones[1]["bar"] > zones[2]["bar"]:
        raise b.BuildError("the page words three zones whose bars get smaller going down")
    if zones[0]["count"] != zones[1]["count"] or zones[2]["count"] >= zones[1]["count"]:
        raise b.BuildError("the page words one count drop, at the second size change")
    stock = float(core["base"]["inputs"]["stock"])
    model = M.load(model_file)
    code = Code(lap_constants(inputs_file))
    for name, theirs in (("lapSmall", "DefaultLapLongitudinalSmall"), ("lapLarge", "DefaultLapLongitudinalLarge"),
                         ("largeBarFrom", "LargeBarFrom")):
        if abs(proj[name] - code.k[theirs]) > TOL:
            raise b.BuildError(f"revision 2's {name} is {proj[name]}, and the core declares {theirs} {code.k[theirs]}")
    c1, c2 = zones[0]["to"], zones[1]["to"]

    # Under one lap, the model cuts revision 2's core bars: the pile and its two zone changes. The kg differ: #1497
    # moved the model to the owner's density after revision 2, so only the cut is compared.
    for key, zs in (("base", zones), ("zone1", B3.moved(zones, 1, 500.0)), ("zone2", B3.moved(zones, 2, 1200.0))):
        if [dict(z, **{k: float(z[k]) for k in ("from", "to", "bar")}) for z in core[key]["inputs"]["zones"]] != zs:
            raise b.BuildError(f"revision 2's {key} is not the zones this page runs")
        mine, theirs = R.run(model, M.ONE_LAP, zs, stock), core[key]
        if ([(x["mark"], x["length"], x["perPile"]) for x in mine["bars"]]
                != [(x["mark"], x["length"], x["perPile"]) for x in theirs["bars"]]
                or [(ln["count"], [(p["mark"], p["from"], p["to"]) for p in ln["bars"]]) for ln in mine["lines"]]
                != [(ln["count"], [(p["mark"], p["from"], p["to"]) for p in ln["bars"]]) for ln in theirs["lines"]]):
            raise b.BuildError(f"under one lap the model does not cut revision 2's core bars for {key}")

    def run(zs: list[dict], **options) -> dict:
        return R.run(model, M.ZONE_END, zs, stock, **options)

    v: dict[str, dict] = {"T": run(zones)}
    T = v["T"]
    lap1 = change_lap(T, c1, zones[0]["bar"], zones[1]["bar"])
    lap2 = change_lap(T, c2, zones[1]["bar"], zones[2]["bar"])
    i02, k02 = B3.notice_on(T, "K-04", mark="p-02")
    i04, k04 = B3.notice_on(T, "K-04", mark="p-04")
    if [n["data"]["mark"] for n in T["notices"] if n["rule"] == "K-04"] != ["p-02", "p-04"]:
        raise b.BuildError("today the K-04 notices are not p-02's and p-04's")
    v["I"] = run(zones, at={c2: R.UP})                  # the owner's idea (i): the smaller bar runs up at 22,000
    v["II"] = run(zones, at={c1: R.UP})                 # the owner's idea (ii): zone 2's bars run up into zone 1
    v["U"] = run(zones, lap_position=R.UP)              # both, for the whole project: the Settings option
    v["D"] = run(B3.moved(zones, B3.zone_of(zones, k04), float(k04["data"]["excess"])))   # p-04's suggestion today
    v["E"] = run(M.zones_with(zones, 1, c1 - (lap1[1] - lap1[0])))                         # idea (ii) as a Length
    v["Q3"] = run(B3.moved(zones, B3.zone_of(zones, k02), float(k02["data"]["excess"])))  # p-02's suggestion today
    v["Z3H"] = run([zones[0], zones[1], dict(zones[2], bar=zones[1]["bar"])])            # also checked

    # Every lap on the page is the lap #1368 gives the core: the model types 60Ø for every bar, and #1368 gives 60Ø
    # from LargeBarFrom, so every lap must have a bar at least that large on one side. And no zone's run of the
    # smaller bars is cut from more than one stock bar, so no lap of two small bars is left out of the check.
    for key, var in v.items():
        if var["blocked"]:
            raise b.BuildError(f"{key}: the model blocked {var['blocked']}")
        for x in laps(var):
            d = max(x["upper"]["bar"], x["lower"]["bar"])
            if not code.is_large(d) or abs(x["length"] - code.lap(d)) > TOL or abs(x["length"] - M.LAP_MAIN * d) > TOL:
                raise b.BuildError(f"{key}: a lap of {x['length']:g} between H{x['upper']['bar']:g} and "
                                   f"H{x['lower']['bar']:g} is not the lap #1368 gives the core")
            if x["length"] < code.k["MinimumLap"] - TOL:
                raise b.BuildError(f"{key}: a lap under #1368's minimum")

    # Which bars cross each change, in each schedule: the rule is today's everywhere but where the page sets it.
    crossing = {"T": (R.DOWN, R.DOWN), "I": (R.DOWN, R.UP), "II": (R.UP, R.DOWN), "U": (R.UP, R.UP),
                "D": (R.DOWN, R.DOWN), "E": (R.DOWN, R.DOWN), "Q3": (R.DOWN, R.DOWN), "Z3H": (R.DOWN,)}
    V, N = b.Values(), b.Names()
    issues: set[str] = set()
    for key in SHOWN:
        var = v[key]
        b.put_variant(V, N, key, var, T["kgPerPile"])
        seen = changes(var)
        if len(seen) != len(crossing[key]):
            raise b.BuildError(f"{key} has {len(seen)} size changes, and the page words {len(crossing[key])}")
        for j, ((level, above, below), want) in enumerate(zip(seen, crossing[key]), 1):
            start, end, got = change_lap(var, level, above, below)
            if got != want:
                raise b.BuildError(f"{key}: at {level:g} the {got} bars cross, and the page says {want}")
            for f, value in (("at", level), ("up", above), ("low", below), ("from", start), ("to", end),
                             ("len", end - start)):
                V.put(f"{key}.c{j}.{f}", value)
        marks = {x["mark"] for x in var["bars"]}
        for i, n in enumerate(var["notices"]):
            N.add(f"rule:{key}", n["rule"])
            for f, value in n["data"].items():
                if f == "type":
                    continue
                if f in ("mark", "first", "last", "lapped", "beside"):
                    if value not in marks:
                        raise b.BuildError(f"{key}: {n['rule']} names {value}, which the schedule does not list")
                    N.add(f"mark:{key}", value)
                else:
                    V.put(f"{key}.n{i}.{f}", float(value))
        issues |= {f"{key}:{i}" for i in range(len(var["issues"]))}
        issues |= {f"{key}:n{i}" for i in range(len(var["notices"]))}
        for li, runs in enumerate(B3.stock_bars(var)):
            for j, (d, n) in enumerate(sorted(runs.items(), reverse=True)):
                V.put(f"{key}.line{li}.s{j}", d)
                V.put(f"{key}.line{li}.n{j}", n)

    # The case in the owner's picture: at 22,000, on the lines that go on, the H20 run is one lap over a stock bar, so
    # its last bar, p-04, is two laps long, all of it lap.
    go, stop = going_on(T)
    lap2len = lap2[1] - lap2[0]
    p04 = b.last_bars(T)["p-04"]
    if (p04["line"] is not T["lines"][go] or abs(float(k04["data"]["excess"]) - lap2len) > TOL
            or abs(p04["bar"]["to"] - p04["bar"]["from"] - 2 * lap2len) > TOL
            or abs(p04["prev"]["to"] - c2) > TOL or abs(p04["bar"]["to"] - lap2[1]) > TOL):
        raise b.BuildError("p-04 is not a last bar of two laps, one each side of 22,000, on the lines that go on")
    V.put("T.p04.half", lap2len)

    # Idea (i): the H20 end at 22,000 on every line, one stock bar; only p-02's notices and S-01 are left.
    I = v["I"]
    for li in range(2):
        r20 = B3.run_of(I, li, zones[1]["bar"])
        if len(r20) != 1 or abs(r20[0]["to"] - c2) > TOL:
            raise b.BuildError("under idea (i) an H20 run is not one stock bar ending at 22,000")
    if (notice_rules(I) != ["K-04", "K-05", "S-01"] or B3.notice_on(I, "K-04", mark="p-02")[1]["data"] != k02["data"]
            or I["issues"] != T["issues"]):
        raise b.BuildError("under idea (i) the notices are not p-02's two and S-01, as today")

    # Idea (ii): the H25 end at 10,000 as one stock bar; it cuts the bars of zone 1 Length 8,500 under today's rule.
    II, E = v["II"], v["E"]
    if not R.same_bars(II, E):
        raise b.BuildError("idea (ii) does not cut the bars of zone 1 ending one lap above 10,000")
    for li in range(2):
        r25 = B3.run_of(II, li, zones[0]["bar"])
        if len(r25) != 1 or abs(r25[0]["to"] - c1) > TOL:
            raise b.BuildError("under idea (ii) an H25 run is not one stock bar ending at 10,000")
    if notice_rules(II) != ["K-06", "K-06"] or notice_rules(E) != ["K-06", "K-06"]:
        raise b.BuildError("idea (ii) gives other notices than two K-06")
    ii_go, ii_stop = going_on(II)
    k6 = {n["data"]["first"]: (i, n) for i, n in enumerate(II["notices"])}
    k6go = [(i, n) for i, n in k6.values() if n["data"]["first"] in {x["mark"] for x in II["lines"][ii_go]["bars"]}]
    k6stop = [(i, n) for i, n in k6.values() if n["data"]["first"] in {x["mark"] for x in II["lines"][ii_stop]["bars"]}]
    if len(k6go) != 1 or len(k6stop) != 1:
        raise b.BuildError("idea (ii)'s two K-06 are not one on each kind of line")
    (ig, ng), (is_, ns) = k6go[0], k6stop[0]

    # p-04's suggestion today is idea (i) on the lines that go on; the lines that stop end one lap higher too.
    D = v["D"]
    d_go, d_stop = going_on(D)
    i_go, _ = going_on(I)
    d2 = D["inputs"]["zones"][1]["to"]
    if placed(D["lines"][d_go]) != placed(I["lines"][i_go]):
        raise b.BuildError("p-04's suggestion does not cut the bars of idea (i) on the lines that go on")
    if abs(max(x["to"] for x in D["lines"][d_stop]["bars"]) - d2) > TOL or abs(c2 - d2 - lap2len) > TOL:
        raise b.BuildError("under p-04's suggestion the lines that stop do not end one lap above 22,000")
    if notice_rules(D) != ["K-04", "K-05", "S-01"]:
        raise b.BuildError("p-04's suggestion leaves other notices than p-02's two and S-01")

    U, Q3, Z3H = v["U"], v["Q3"], v["Z3H"]
    if notice_rules(U) != ["K-06"]:
        raise b.BuildError("both ideas at once give other notices than one K-06")
    iu, ku = B3.notice_on(U, "K-06")
    if abs(Q3["inputs"]["zones"][0]["to"] - (c1 - float(k02["data"]["excess"]))) > TOL:
        raise b.BuildError("Question 3's p-02 suggestion is not zone 1 ending the excess higher")
    iq4, kq4 = next((i, n) for i, n in enumerate(Q3["notices"]) if n["rule"] == "K-04")
    zq = B3.zone_of(Q3["inputs"]["zones"], kq4)
    if zq != 2 or abs(b.last_bars(Q3)[kq4["data"]["mark"]]["bar"]["to"] - c2) > TOL:
        raise b.BuildError("Question 3's p-02 suggestion does not grow the run of the lines that stop at 22,000")
    if notice_rules(Z3H) != ["K-04", "K-05", "K-06", "S-01"]:
        raise b.BuildError("zone 3 in H20 gives other notices than p-02's two, S-01 and one K-06")
    iz6, kz6 = B3.notice_on(Z3H, "K-06")
    z3_marks = {n["data"]["mark"] for n in Z3H["notices"] if n["rule"] != "K-06"}
    if len(z3_marks) != 1:
        raise b.BuildError(f"zone 3 in H20 leaves K-04 and K-05 on {sorted(z3_marks)}, and the page words one bar")
    z3_mark, = z3_marks
    if len(Z3H["issues"]) != 1:
        raise b.BuildError("zone 3 in H20 gives other warnings than one S-01")

    # The code's numbers at each change: ACI 318-19 on #1368's basis, and what the model laps.
    V.put("aci.fc", FC)
    V.put("aci.fy", FY)
    V.put("aci.classB", 1.3)
    for name, value in code.k.items():
        V.put(f"aci.k.{name}", value)
    for j, ((level, big, small), lap) in enumerate(zip(changes(T), (lap1, lap2)), 1):
        a = f"aci.c{j}"
        V.put(a + ".ldBig", code.ld(big))
        V.put(a + ".ldSmall", code.ld(small))
        V.put(a + ".lapBig", code.lap(big))
        V.put(a + ".lapSmall", code.lap(small))
        V.put(a + ".min", max(code.ld(big), code.lap(small)))                  # §25.5.2.2
        V.put(a + ".ldc", code.ldc(big))
        V.put(a + ".lsc", code.lsc(small))
        V.put(a + ".cmin", max(code.ldc(big), code.lsc(small)))                # §25.5.5
        V.put(a + ".pct", 100 * (small / big) ** 2)
        if abs((lap[1] - lap[0]) - code.lap(big)) > TOL:
            raise b.BuildError(f"at {level:g} the model laps {lap[1] - lap[0]:g}, not the larger bar's lap")
        if (lap[1] - lap[0]) < V.get(a + ".min") - TOL or (lap[1] - lap[0]) < V.get(a + ".cmin") - TOL:
            raise b.BuildError(f"at {level:g} today's lap is under ACI 318-19's minimum")
    short = V.get("aci.c2.min") - V.get("aci.c2.lapSmall")
    if short <= 0 or V.get("aci.c1.lapSmall") < V.get("aci.c1.min") - TOL:
        raise b.BuildError("«Smaller» is not short at 22,000 alone, as #1558 records")
    V.put("aci.c2.short", short)
    rho = float(model.RHO)
    V.put("kg.rho", rho)
    V.put("kg.old", 100 * ((1 / OLD_KG) / (rho * math.pi / 4 * 1e-6) - 1))

    def s(key: str, digits: int = 0, sign: bool = False) -> str:
        return V.show(key, digits, sign=sign)

    def mk(key: str, mark: str) -> str:
        return N.show(f"mark:{key}", mark)

    def rule(key: str, rid: str) -> str:
        return N.show(f"rule:{key}", rid)

    def Z(i: int) -> str:
        return f'<code class="id">zone {i}</code>'

    def less(key: str, value: float) -> str:
        """A saving as a positive number, for the sentences that say «less»."""
        if value <= 0:
            raise b.BuildError(f"{key} is not a saving")
        V.put(key, value)
        return s(key, 1)

    title_of = lambda key, i, n: B3_title(s, mk, key, i, n)  # noqa: E731

    def pile(key: str, label: str) -> str:
        svg = b.standing(V, N, key, v[key], {n["data"]["mark"] for n in v[key]["notices"] if n["rule"] == "K-04"},
                         label)
        svg, count = re.subn(r'(text-anchor="end">)T(<tspan data-key="' + re.escape(key) + r'\.z\d+\.bar")',
                             r"\1H\2", svg)
        if count != len(v[key]["inputs"]["zones"]):
            raise b.BuildError(f"{key}: {count} zone labels read H, of {len(v[key]['inputs']['zones'])}")
        return svg

    def figure(key: str, head: str) -> str:
        var = v[key]
        kg = f'{s(key + ".kg", 1)} kg a pile'
        if key != "T":
            kg += f', {s(key + ".dkg", 1, sign=True)} against today'
        feet = [f'<p class="foot" data-issue="{key}:{i}">{rule(key, "S-01")} Warning: {s(f"{key}.issue{i}.clear", 1)} '
                f'mm clear, from {s(f"{key}.issue{i}.from")} to {s(f"{key}.issue{i}.to")}</p>'
                for i in range(len(var["issues"]))]
        feet += [f'<p class="foot" data-issue="{key}:n{i}">{rule(key, n["rule"])} {title_of(key, i, n)}</p>'
                 for i, n in enumerate(var["notices"])]
        if not feet:
            feet = ['<p class="foot">No notice, no warning</p>']
        return (f"<figure><figcaption>{head}</figcaption>{pile(key, b.plain(head))}"
                f'<p class="foot">{kg}</p>{"".join(feet)}</figure>')

    def H(key: str) -> str:
        return f"H{s(key)}"

    # ---- the words -------------------------------------------------------------------------------------------------
    n04, n02 = f"T.n{i04}", f"T.n{i02}"
    title = (f"RebarX: {mk('T', 'p-04')} at the size change at {s('T.c2.at')}, and your two ideas for it")
    q1, q2, q3 = OWNER_1447_REV3
    lead = (
        '<p class="lead">Your three lines on <cite>revision 3</cite>, in order <cite>(#1447 -7961263318)</cite>:</p>'
        f'<ol class="said" lang="ar" dir="rtl"><li><q>{q1}</q></li><li><q>{q2}</q></li><li><q>{q3}</q></li></ol>'
        f'<p class="lead">The drawing in your picture is <cite>revision 3</cite>\'s pile under the zone end, at the size '
        f'change at {s("T.c2.at")}, on the {s(f"T.line{go}.count")} lines that go on into the {H("T.z3.bar")}. There '
        f'the {H("T.z2.bar")} bars run one lap, {s("T.c2.len")}, past the change, to {s("T.c2.to")}. Their run is '
        f'{s(n04 + ".run")}: one stock bar of {s("T.stock")} and {mk("T", "p-04")}, {s("T.p-04.length")} long, all '
        f'of it lap: {s("T.p04.half")} lapping {mk("T", "p-03")} and {s("T.c2.len")} lapping the {H("T.z3.bar")}.</p>'
        '<p class="lead">You disagree with the case, not with the drawing. So the drawings stay as they were, and this '
        "revision works out the case: today's rule and your two ideas, each with its kg, bars, stock bars, laps and "
        "notices, and the <cite>ACI 318-19</cite> check. One new question, "
        '<a href="#question-4"><code class="id">Question 4</code></a>, asks how the message offers your ideas. '
        '<code class="id">Question 3</code> stays open as it was asked.</p>'
        "<p class=\"lead\">Every number comes from RebarX's reference model, <code>tools/rebarx/pile_model.py</code> at "
        f"<code>{MODEL_AT}</code> <cite>(#1534)</cite>, which holds <cite>#1500</cite>'s zone end, with which bars "
        "cross each size change set by name. Under one lap it cuts "
        "<cite>revision 2</cite>'s core bars for your pile and for its two zone changes, and every lap it gives is the "
        "lap <cite>#1368</cite> gives the core; the builder checks both before it writes a word. The code's figures come "
        "from <cite>ACI 318-19</cite>'s formulas on <cite>#1368</cite>'s basis, f′c "
        f"{s('aci.fc')} MPa and fy {s('aci.fy')} MPa. All lengths are in mm.</p>")

    K04, K05, S01 = rule("T", "K-04"), rule("T", "K-05"), rule("T", "S-01")
    body = []
    body.append(
        '<section class="ar" lang="ar" dir="rtl" id="arabic"><h2>بالعربي باختصار</h2>'
        f'<p>الحالة اللي في الصورة: عند منسوب {s("T.c2.at")} القطر بيتغير من {H("T.z2.bar")} لـ {H("T.z3.bar")}. '
        f'القاعدة النهارده إن السيخ اللي فوق (وهو هنا القطر الكبير) بينزل طول وصلة، {s("T.c2.len")}، تحت التغيير '
        f'لحد {s("T.c2.to")}. فعلى الـ {s(f"T.line{go}.count")} خطوط اللي بتكمل بقى طول الـ {H("T.z2.bar")} '
        f'{s(n04 + ".run")}، أطول من السيخ ({s("T.stock")}) بـ {s(n04 + ".excess")}، فطلع سيخ أخير '
        f'{mk("T", "p-04")} طوله {s("T.p-04.length")} كله وصلات.</p>'
        f'<p>فكرتك الأولى، الصغير يكمّل: الـ {H("T.z3.bar")} يطلع طول وصلة فوق التغيير (يبدأ من {s("I.c2.from")}) '
        f'والـ {H("T.z2.bar")} يقف عند {s("T.c2.at")}: سيخ واحد، يختفي {mk("T", "p-04")}، والوزن يقل '
        f'{less("ar.I", -V.get("I.dkg"))} كجم للخازوق.</p>'
        f'<p>فكرتك التانية، {Z(2)} تربط مع {Z(1)}: الـ {H("T.z2.bar")} يطلع {s("II.c1.len")} فوق {s("T.c1.at")} '
        f'(يبدأ من {s("II.c1.from")}) والـ {H("T.z1.bar")} يقف عند {s("T.c1.at")}: سيخ واحد طوله '
        f'{s("II.p-01.length")}، يختفي {mk("T", "p-02")} ومعاه {K04} و{K05} و{S01}، والوزن يقل '
        f'{less("ar.II", -V.get("II.dkg"))} كجم. بس أسياخ الـ {H("T.z2.bar")} تطول لـ {s(f"II.n{ig}.run")} و'
        f'{s(f"II.n{is_}.run")}، سيخين في كل خط.</p>'
        "<p>هندسياً الفكرتين مقبولين بشرط واحد: المصمم يؤكد إن القطر الصغير كفاية على طول الوصلة فوق التغيير. "
        "الكود (<cite>ACI 318-19 §25.4.1.1</cite>) بيطلب إن قوة السيخ تتطور على الناحيتين عند كل قطاع، والقطر الكبير "
        f"لما يقف عند التغيير ما بيتطورش في آخر {s('aci.c2.ldBig')} مم فوق {s('T.c2.at')} و{s('aci.c1.ldBig')} مم "
        f"فوق {s('T.c1.at')}، وعند خط التغيير بيعدّي القطر الصغير بس: {s('aci.c2.pct')}% من مساحة الـ "
        f"{H('T.z2.bar')} و{s('aci.c1.pct')}% من مساحة الـ {H('T.z1.bar')}. علشان كده RebarX ما يعملهاش لوحده "
        "قاعدة.</p>"
        f'<p>التوصية (<code class="id">Question 4</code>، A): الرسالة تعرض فكرتك اقتراحاً بأطوال الـ zones، من غير '
        f'خانة جديدة. لـ {mk("T", "p-02")}: «لو {H("T.z2.bar")} ×{s("T.z2.count")} كفاية من {s("E.z1.to")}، خلّي '
        f'طول {Z(1)} = {s("E.z1.len")}»، ودي نفس أسياخ فكرتك التانية بالظبط. ولـ {mk("T", "p-04")}: اقتراحها '
        f'النهارده، طول {Z(2)} = {s("D.z2.len")}، هو فكرتك الأولى على الخطوط اللي بتكمل، والخطوط اللي بتقف بتقف '
        f'عند {s("D.z2.to")} كمان.</p>'
        f'<p>القاعدة نفسها اتقررت في <cite>#231</cite> يوم <time datetime="2026-12-08">2026-12-08</time> وتفضل زي ما هي، والاختيار التاني '
        'موجود في Settings لو حد عايزه على المشروع كله. ولو القطر الكبير تحت، القاعدة النهارده بتنزّل الصغير جوه '
        'منطقة الكبير: دي اتسجلت لوحدها في <cite>#1559</cite> علشان تقرر فيها.</p></section>')

    legend = (f'<p><span class="swatch" style="background:var(--steel)"></span>a bar '
              f'<span class="swatch" style="background:var(--measure)"></span>a last bar half or more lap, {K04} '
              '<span class="swatch" style="background:var(--steel);opacity:.25"></span>a lap '
              f'<span class="swatch" style="background:var(--measure);opacity:.35"></span>where {S01} warns. '
              "Each pile stands with the cut-off at the top of the first zone, depths in mm. Each column is one kind "
              "of bar line, with how many there are. Under each pile, its kg and every notice the model gives. Marks "
              "are numbered again in each pile, as the schedule numbers them.</p>")
    body.append(
        '<section id="case"><h2>The case, and your two ideas</h2>' + legend + '<div class="piles">'
        + figure("T", f"Today: the case in your picture, {mk('T', 'p-04')} at {s('T.c2.at')}")
        + figure("I", f"Your idea (i): the {H('T.z3.bar')} start a lap up at {s('T.c2.at')}")
        + figure("II", f"Your idea (ii): the {H('T.z2.bar')} start a lap up at {s('T.c1.at')}")
        + "</div><ul>"
        f"<li>Today, left: the {H('T.z2.bar')} bars run one lap past {s('T.c2.at')}. On the "
        f"{s(f'T.line{go}.count')} lines that go on, the run is {s(n04 + '.run')}, so {mk('T', 'p-04')} is "
        f"{s('T.p-04.length')}, all lap: the {K04} in your picture. On the {s(f'T.line{stop}.count')} lines that stop, "
        f"the {H('T.z2.bar')} end at {s('T.c2.at')}, one stock bar <cite>(#1494)</cite>.</li>"
        f"<li>Your idea (i), centre: the {H('T.z3.bar')} bars start one lap up, at {s('I.c2.from')}, and every "
        f"{H('T.z2.bar')} bar ends at {s('T.c2.at')}: one stock bar. {mk('T', 'p-04')} goes, with its {K04}: "
        f"{s('I.dkg', 1)} kg a pile. {mk('T', 'p-02')}'s {K04}, its {K05} and {S01} stay.</li>"
        f"<li>Your idea (ii), right: the {H('T.z2.bar')} bars start one lap up, at {s('II.c1.from')}, and the "
        f"{H('T.z1.bar')} bars end at {s('T.c1.at')}, one stock bar {s('II.p-01.length')} long. {mk('T', 'p-02')} goes, "
        f"with its {K04}, its {K05} and {S01}: {s('II.dkg', 1)} kg a pile. The {H('T.z2.bar')} runs grow to "
        f"{s(f'II.n{ig}.run')} and {s(f'II.n{is_}.run')}, two stock bars each, and each gets a "
        f"{rule('II', 'K-06')}. These are exactly the bars of {Z(1)} Length {s('E.z1.len')} under today's rule.</li>"
        "</ul></section>")

    body.append(
        '<section id="lengths"><h2>The same ideas, through the zone Lengths</h2>'
        "<p>Your ideas move the lap to the other side of a change. The zone table can do that today: move the "
        "change up by one lap, and today's rule puts the lap where your idea puts it. Left, "
        f"{mk('T', 'p-04')}'s message as <cite>revision 3</cite> words it; right, your two ideas at once, for a whole "
        "project, through Settings.</p><div class=\"piles\">"
        + figure("D", f"{mk('T', 'p-04')}'s message: {Z(2)} Length {s('D.z2.len')}")
        + figure("U", "Both ideas, every change: «Lower bars run up»")
        + "</div><ul>"
        f"<li>Left, {Z(2)} Length {s('D.z2.len')}: on the {s(f'D.line{d_go}.count')} lines that go on, these are "
        f"the bars of your idea (i), the {H('T.z3.bar')} from {s('D.c2.at')}. The {s(f'D.line{d_stop}.count')} lines that stop "
        f"end there too, {s('T.c2.len')} higher than today: {s('D.dkg', 1)} kg a pile. By typing that Length the "
        f"designer says {H('T.z3.bar')} ×{s('T.z3.count')} suffices from {s('D.c2.at')}.</li>"
        f"<li>Right, Settings «Size change lap position: Lower bars run up»: both ideas at both changes, for every "
        f"pile type in the project: {s('U.dkg', 1)} kg a pile, one {rule('U', 'K-06')} left.</li></ul></section>")

    # The table: every schedule side by side.
    def bars_cell(key: str) -> str:
        out = []
        for x in b.longitudinal(v[key]):
            m = x["mark"]
            out.append(f'<span class="nw">{mk(key, m)} {H(f"{key}.{m}.bar")} {s(f"{key}.{m}.length")} '
                       f'×{s(f"{key}.{m}.perPile")}</span>')
        return "<br>".join(out)

    def stock_cell(key: str) -> str:
        out = []
        for li, runs in enumerate(B3.stock_bars(v[key])):
            parts = [f'{H(f"{key}.line{li}.s{j}")} {s(f"{key}.line{li}.n{j}")}' for j in range(len(runs))]
            out.append(f'<span class="nw">×{s(f"{key}.line{li}.count")}: ' + " · ".join(parts) + "</span>")
        return "<br>".join(out)

    def laps_cell(key: str) -> str:
        return "<br>".join(f'<span class="nw">{H(f"{key}.c{j}.up")}/{H(f"{key}.c{j}.low")} at '
                           f'{s(f"{key}.c{j}.at")}: {s(f"{key}.c{j}.len")}</span><br><span class="nw">from '
                           f'{s(f"{key}.c{j}.from")} to {s(f"{key}.c{j}.to")}</span>'
                           for j in range(1, len(changes(v[key])) + 1))

    def notes_cell(key: str) -> str:
        var = v[key]
        out = [f'<span data-issue="{key}:{i}">{rule(key, "S-01")} {s(f"{key}.issue{i}.clear", 1)} mm clear</span>'
               for i in range(len(var["issues"]))]
        for i, n in enumerate(var["notices"]):
            d, k = n["data"], f"{key}.n{i}"
            if n["rule"] == "K-04":
                words = f'{mk(key, d["mark"])} {s(k + ".length")}, {s(k + ".lap")} of it lap'
            elif n["rule"] == "K-05":
                words = f'{mk(key, d["mark"])} laps {mk(key, d["lapped"])} and {mk(key, d["beside"])}'
            elif n["rule"] == "K-06":
                words = f'{mk(key, d["first"])} and {mk(key, d["last"])}, run {s(k + ".run")}'
            else:
                raise b.BuildError(f"{key}: the table has no words for {n['rule']}")
            out.append(f'<span data-issue="{key}:n{i}">{rule(key, n["rule"])} {words}</span>')
        return "<br>".join(out)

    def face_cell(key: str) -> str:
        ups = [j for j, want in enumerate(crossing[key], 1) if want == R.UP]
        if not ups:
            return "Holds: the larger bars run one lap past each change"
        return "The designer's word at " + " and ".join(s(f"{key}.c{j}.at") for j in ups)

    rows = [("T", f"Today: the case in your picture"),
            ("I", f"Your idea (i): the {H('T.z3.bar')} start a lap up at {s('T.c2.at')}"),
            ("II", f"Your idea (ii): the {H('T.z2.bar')} start a lap up at {s('T.c1.at')}"),
            ("E", f"{Z(1)} Length {s('E.z1.len')}, today's rule: the bars of idea (ii)"),
            ("D", f"{Z(2)} Length {s('D.z2.len')}, today's rule: {mk('T', 'p-04')}'s message"),
            ("Q3", f"{Z(1)} Length {s('Q3.z1.len')}, today's rule: {mk('T', 'p-02')}'s message "
                   f"(<code class=\"id\">Question 3</code>)"),
            ("U", "Settings «Lower bars run up»: both ideas at both changes")]
    head = ("<tr><th>Case</th><th>kg a pile</th><th>Bars</th><th>Stock bars a run, each kind of line</th>"
            "<th>Laps at the size changes <cite>(#1368)</cite></th><th>Notices</th>"
            "<th>The zone table at face value <cite>(ACI 318-19 §25.4.1.1)</cite></th></tr>")
    trs = []
    for key, label in rows:
        kg = s(f"{key}.kg", 1) + ("" if key == "T" else f"<br>{s(f'{key}.dkg', 1, sign=True)}")
        trs.append(f"<tr><td>{label}</td><td>{kg}</td><td>{bars_cell(key)}</td><td>{stock_cell(key)}</td>"
                   f"<td>{laps_cell(key)}</td><td>{notes_cell(key)}</td><td>{face_cell(key)}</td></tr>")
    body.append('<section id="side-by-side"><h2>Each case, side by side</h2>'
                "<p>Every row is one run of the model on your pile under the zone end. The last column reads the "
                "zone table each row uses: the rows that move a Length are checked against their own Lengths.</p>"
                f'<div class="wide"><table class="cases"><thead>{head}</thead><tbody>{"".join(trs)}</tbody></table>'
                "</div></section>")

    # The code, at each change.
    def tick(ok: bool) -> str:
        return "✓" if ok else "✗"

    a1, a2 = "aci.c1", "aci.c2"
    sm1 = V.get(a1 + ".lapSmall") >= V.get(a1 + ".min") - TOL
    body.append(
        '<section id="code"><h2>The code, at each size change</h2>'
        '<div class="wide"><table class="cases"><thead><tr><th>Check</th>'
        f'<th>At {s("T.c1.at")}: {H("T.z1.bar")} over {H("T.z2.bar")}</th>'
        f'<th>At {s("T.c2.at")}: {H("T.z2.bar")} over {H("T.z3.bar")}</th></tr></thead><tbody>'
        f'<tr><td>ℓd, the larger bar <cite>(§25.4.2.3)</cite></td><td>{s(a1 + ".ldBig")}</td><td>{s(a2 + ".ldBig")}</td></tr>'
        f'<tr><td>ℓd, the smaller bar</td><td>{s(a1 + ".ldSmall")}</td><td>{s(a2 + ".ldSmall")}</td></tr>'
        f'<tr><td>The lap <cite>#1368</cite> gives the larger bar</td><td>{s(a1 + ".lapBig")}</td>'
        f'<td>{s(a2 + ".lapBig")}</td></tr>'
        f'<tr><td>The lap <cite>#1368</cite> gives the smaller bar</td><td>{s(a1 + ".lapSmall")}</td>'
        f'<td>{s(a2 + ".lapSmall")}</td></tr>'
        "<tr><td>Bars of two sizes in tension <cite>(§25.5.2.2)</cite>: at least the larger bar's ℓd and the smaller "
        f"bar's lap</td><td>{s(a1 + '.min')}</td><td>{s(a2 + '.min')}</td></tr>"
        f"<tr><td>«Size change lap bar: Larger», blank: every case on this page</td><td>{s('T.c1.len')} "
        f"{tick(True)}</td><td>{s('T.c2.len')} {tick(True)}</td></tr>"
        f"<tr><td>«Size change lap bar: Smaller»</td><td>{s(a1 + '.lapSmall')} {tick(sm1)}</td>"
        f'<td class="no">{s(a2 + ".lapSmall")} {tick(False)}, {s(a2 + ".short", 1)} short '
        "<cite>(#1558)</cite></td></tr>"
        "<tr><td>Bars of two sizes in compression <cite>(§25.5.5)</cite>: at least the larger bar's ℓdc and the "
        f"smaller bar's ℓsc</td><td>{s(a1 + '.cmin')}</td><td>{s(a2 + '.cmin')}</td></tr>"
        "<tr><td>Development at each section <cite>(§25.4.1.1)</cite>, today: the larger bars run one lap down</td>"
        f"<td>{H('T.z1.bar')} {s('T.c1.len')} past the change, over its ℓd {tick(True)}</td>"
        f"<td>{H('T.z2.bar')} {s('T.c2.len')} past the change, over its ℓd {tick(True)}</td></tr>"
        "<tr><td>Development at each section <cite>(§25.4.1.1)</cite>, your ideas: the smaller bars run one lap up"
        f"</td><td>The {H('T.z1.bar')} end at the change: not developed over their last {s(a1 + '.ldBig')} above "
        f"it; at the change only the {H('T.z2.bar')} cross, {s(a1 + '.pct')} % of the area</td>"
        f"<td>The {H('T.z2.bar')} end at the change: not developed over their last {s(a2 + '.ldBig')} above it; at "
        f"the change only the {H('T.z3.bar')} cross, {s(a2 + '.pct')} % of the area</td></tr>"
        "</tbody></table></div>"
        "<ul>"
        f"<li>Today's case holds the code at both changes. {mk('T', 'p-04')} is awkward, all lap, but the code takes "
        "it.</li>"
        "<li>Your two ideas hold the lap clauses: the lap is still the larger bar's. They do not hold the zone table "
        "at face value: it asks the larger bar down to the change, and there it is not developed. So each is "
        "acceptable only on the designer's word that less steel is needed over that length. It cannot be RebarX's "
        "own rule.</li>"
        "<li>A changed zone Length holds the code at face value of its own table: the designer's word is the Length "
        "they type.</li>"
        f"<li>«Size change lap bar: Smaller» falls {s(a2 + '.short', 1)} short of <cite>§25.5.2.2</cite> at "
        f"{s('T.c2.at')}. It is shown here as rejected, never as a suggestion, and filed as <cite>#1558</cite>.</li>"
        "</ul></section>")

    body.append(
        '<section id="rule"><h2>The rule itself: where it was decided, and why it stays</h2><ul>'
        "<li>Which bars cross a size change was decided on <cite>#231, decision 2</cite>, «Where that lap sits», "
        f'on <time datetime="2026-12-08">2026-12-08</time>: <q lang="ar" dir="rtl">{OWNER_231_2}</q> <cite>(issuecomment-7517656844)</cite>. '
        "The recommended choice, the upper bars running one lap down, is the default. The other choice, the lower "
        "bars starting one lap up, is the Settings option «Size change lap position: Lower bars run up». The lap is "
        "the larger bar's, <cite>decision 1</cite>.</li>"
        "<li>It should not be this page's question. It holds the code under any reading of the zone table, and it "
        "leaves each requirement where the designer typed it. Your ideas are each the designer's call for a pile, "
        "which a zone Length says. For a whole project, Settings already has the other choice.</li>"
        "<li>It does not touch <cite>#1500</cite>'s build, merged as <cite>#1534</cite>. <cite>#1494</cite> kept "
        "<cite>#231's decisions 1 and 2</cite> for a size change, and <cite>#1534</cite> changed only where the bars end "
        "at a count drop. Nothing on this page changes what it built.</li>"
        "<li>One part of the rule is a question, though not on your pile. It goes by place, not by size. Your words "
        '<q lang="ar" dir="rtl">القطر الكبير بيكمل</q> read it by size; the core reads "the bars above run down". On '
        "your pile the bars get smaller going down, so the two agree. Where they get larger going down, the default "
        "runs the smaller bars into the larger bars' zone. That is filed as <cite>#1559</cite>, for its own answer."
        "</li></ul></section>")

    # Question 4: how K-04's message offers the owner's ideas at a size change.
    zq_go = going_on(Q3)
    V.put("4A.p02.z1", E["inputs"]["zones"][0]["to"] - E["inputs"]["zones"][0]["from"])
    V.put("4A.p02.z2", E["inputs"]["zones"][1]["to"] - E["inputs"]["zones"][1]["from"])
    V.put("4A.p02.kg", V.get("E.dkg"))
    V.put("4A.p02.go", V.get(f"II.n{ig}.run"))
    V.put("4A.p02.stop", V.get(f"II.n{is_}.run"))
    V.put("4A.p04.from", d2)
    V.put("4B.I", V.get("I.dkg"))
    V.put("4B.II", V.get("II.dkg"))
    V.put("4C.p02", V.get("Q3.z1.len"))
    V.put("4C.p02kg", V.get("Q3.dkg"))
    V.put("4C.p04", V.get("D.z2.len"))
    V.put("4C.p04kg", V.get("D.dkg"))

    def message(i: int, n: dict, lines: list[str], cell: int) -> str:
        k = f"T.n{i}"
        return (f'<div class="msg"><p class="row"><span class="sev" role="img" aria-label="Info">i</span>'
                f'<span class="title">{title_of("T", i, n)}</span></p>'
                f'<p class="more">The H{s(k + ".bar")} bars run {s(k + ".run")} mm with {s(k + ".stock")} mm stock '
                f'bars.</p>{"".join(lines)}<p class="cell">Goes to longitudinal {Z(cell)}, Length</p></div>')

    q3_02 = (f'<p class="more">To cut them as one bar, set longitudinal {Z(1)}\'s Length to {s("Q3.z1.len")} and '
             f'{Z(2)}\'s to {s("Q3.z2.len")} ({s("Q3.dkg", 1)} kg a pile). Then the {H("T.z2.bar")} bars on the '
             f'{s(f"Q3.line{zq_go[1]}.count")} lines that stop at {Z(2)}\'s end run {s(f"Q3.n{iq4}.run")} mm, longer '
             "than one stock bar.</p>")
    q3_04 = (f'<p class="more">To cut them as one bar, set longitudinal {Z(2)}\'s Length to {s("D.z2.len")} and '
             f'{Z(3)}\'s to {s("D.z3.len")} ({s("D.dkg", 1)} kg a pile).</p>')
    add_02 = (f'<p class="more added">Or, if {H("T.z2.bar")} ×{s("T.z2.count")} suffices from {s("4A.p02.z1")}, set '
              f'{Z(1)}\'s Length to {s("4A.p02.z1")} and {Z(2)}\'s to {s("4A.p02.z2")} ({s("4A.p02.kg", 1)} kg a '
              f'pile): the {H("T.z1.bar")} bars end at {s("T.c1.at")} as one stock bar, and the {H("T.z2.bar")} bars '
              f'lap up into {Z(1)}. Then the {H("T.z2.bar")} bars run {s("4A.p02.go")} mm on the lines that go on '
              f'and {s("4A.p02.stop")} mm on the lines that stop, two stock bars each.</p>')
    add_04 = (f'<p class="more added">The {H("T.z3.bar")} bars then start at {s("4A.p04.from")}, one lap above '
              f'{s("T.c2.at")}, and the {s(f"D.line{d_stop}.count")} lines that stop end there too: use it if {H("T.z3.bar")} ×{s("T.z3.count")} suffices '
              f'from {s("4A.p04.from")}.</p>')
    z02, z04 = B3.zone_of(zones, k02), B3.zone_of(zones, k04)
    options = [
        b.Option("4", "A", "Your ideas, as zone Lengths the message offers",
                 "<p>Each message gains one line, marked. The line before it is <code class=\"id\">Question 3</code>'s "
                 "recommended one, as it stands until you answer it.</p>"
                 + message(i02, k02, [q3_02, add_02], z02) + message(i04, k04, [q3_04, add_04], z04),
                 recommended=True,
                 reason="Each idea reaches the designer as zone Lengths. The zone table stays the one place a "
                        "requirement is typed, RebarX checks it at face value like any other, no input is added, and "
                        f"<cite>#231</cite>'s rule stays. Your idea (ii) is exactly {Z(1)} Length {s('E.z1.len')}, so its line says "
                        f"it in full. Your idea (i) is {mk('T', 'p-04')}'s suggestion today on the lines that go on, "
                        f"so its line says what that does to the {H('T.z3.bar')} bars, and that the lines that stop "
                        f"end at {s('D.z2.to')} too. B gives idea "
                        "(i) exactly, but asks for a new column, its study, and a cell RebarX cannot check. C leaves "
                        "your ideas unsaid where the designer reads the notice.",
                 source="Your lines on #1447 (2026-12-22, -7961263318); «Zone end only» (#1447 -7953917413); #231 "
                        "decision 2 (issuecomment-7517656844); ACI 318-19 §25.4.1.1. The added lines are the "
                        "session's own."),
        b.Option("4", "B", "A new input at each size change: which bars cross it",
                 "<p>The zone table gets a new column, read at each size change: blank keeps today's rule, the larger "
                 f"bars running one lap down, and the other choice runs the smaller bars one lap up. Your idea (i) is then one cell at {s('T.c2.at')}: "
                 f"{s('4B.I', 1)} kg a pile, the lines that stop keeping {s('T.c2.at')}. Your idea (ii) is one cell at "
                 f"{s('T.c1.at')}: {s('4B.II', 1)} kg. The messages offer that cell. The table still asks the larger "
                 "bar down to the change, so the cell is the designer's word, and RebarX cannot check it. It is a new "
                 "column: its own design study and build, after <cite>#1459</cite>.</p>"),
        b.Option("4", "C", 'Nothing more: the messages as <code class="id">Question 3</code> answers them',
                 f"<p>{mk('T', 'p-02')}'s message suggests {Z(1)} Length {s('4C.p02')} ({s('4C.p02kg', 1)} kg a "
                 f"pile), {mk('T', 'p-04')}'s {Z(2)} Length {s('4C.p04')} ({s('4C.p04kg', 1)} kg). Your ideas stay "
                 "open by hand, as zone Lengths, and for a whole project in Settings.</p>"),
    ]
    b.check_options(options)
    qtitle = f"Does {K04}'s message offer your two ideas, and how?"
    cards = "".join(b.card(o) for o in options)
    rejected = (
        '<div class="rejected"><h3>Shown, and rejected</h3><ul>'
        "<li>RebarX making «Lower bars run up» its own rule, or its default: the larger bars would end at each "
        f"change, not developed over their last {s(a1 + '.ldBig')} at {s('T.c1.at')} and {s(a2 + '.ldBig')} at "
        f"{s('T.c2.at')}, with only {s(a1 + '.pct')} % and {s(a2 + '.pct')} % of their area crossing "
        "<cite>(ACI 318-19 §25.4.1.1)</cite>. The zone table asks the larger bar down to the change; RebarX cannot "
        "take less on its own.</li>"
        "<li>A message that suggests Settings' «Size change lap position»: your answer «Zone end only» keeps a "
        "message's suggestion to zone Lengths, and Settings is the project's, for every pile type "
        "<cite>(#1447 -7953917413)</cite>.</li>"
        "<li>Reading \"the smaller bar continues\" as «Size change lap bar: Smaller»: at "
        f"{s('T.c2.at')} it laps {s(a2 + '.lapSmall')}, under the {s(a2 + '.min')} <cite>§25.5.2.2</cite> asks for "
        f"an {H('T.z2.bar')} over an {H('T.z3.bar')} <cite>(#1558)</cite>.</li></ul></div>")
    body.append(
        f'<section id="question-4"><h2><code class="id">Question 4</code> · {qtitle}</h2>'
        f"<p>Each card holds {K04}'s two messages on your pile under the zone end, as the Issues tab would list "
        "them <cite>(#1438 -7954962310)</cite>.</p>"
        f'<div class="options">{cards}</div>{rejected}</section>')

    body.append(
        '<section id="also"><h2>Also checked</h2>'
        f"<p>Setting {Z(3)}'s bar to {H('T.z2.bar')} instead of {H('T.z3.bar')} changes a bar size: the designer's "
        f"call, never a message's. With no size change at {s('T.c2.at')}, the {H('T.z2.bar')} run on the lines that "
        f"go on is {s(f'Z3H.n{iz6}.run')}, two stock bars, and gets a "
        f'<span data-issue="Z3H:n{iz6}">{rule("Z3H", "K-06")}</span>. {mk("Z3H", z3_mark)}\'s '
        + " and ".join(f'<span data-issue="Z3H:n{i}">{rule("Z3H", n["rule"])}</span>'
                       for i, n in enumerate(Z3H["notices"]) if n["rule"] != "K-06")
        + f', and <span data-issue="Z3H:0">{rule("Z3H", "S-01")}</span>, stay. '
        f"{s('Z3H.kg', 1)} kg a pile, {s('Z3H.dkg', 1, sign=True)} against today. It holds the code.</p></section>")

    body.append(
        '<section id="settled"><h2>Settled, not asked</h2><ul>'
        "<li>The drawings are <cite>revision 3</cite>'s: you said the drawing is not the problem.</li>"
        '<li><code class="id">Question 3</code> stays open as it was asked. Its line shows in '
        '<code class="id">Question 4</code>\'s cards only to place the added line.</li>'
        f"<li>The kg come from the model at ρ = {s('kg.rho')} kg/m³ <cite>(#1497)</cite>. <cite>Revision 3</cite>'s "
        f"came at <code>d²/162</code> kg a metre, about {s('kg.old', 2)} % higher.</li>"
        "<li>Bar sizes read H, not T <cite>(#1386)</cite>.</li>"
        "<li>Found while working this revision, and filed: <cite>#1558</cite>, «Size change lap bar: Smaller» short "
        "of <cite>§25.5.2.2</cite>, and <cite>#1559</cite>, the default going by place, not size.</li>"
        "</ul></section>")
    asked = b.for_the_question([("4", qtitle)], options)
    return title, lead, "".join(body), asked, V, N, issues


def B3_title(s, mk, key: str, i: int, n: dict) -> str:
    """A notice's title, as revision 3 words K-04, K-05 and K-06."""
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


def write(out: pathlib.Path, asked_out: pathlib.Path, model_file: pathlib.Path, inputs_file: pathlib.Path) -> tuple:
    if out.suffix.lower() != ".html":
        raise b.BuildError(f"--out {out} is not an .html page")
    out.unlink(missing_ok=True)
    title, lead, body, asked, V, N, issues = build_page(model_file, inputs_file)
    page = TEMPLATE.read_text(encoding="utf-8")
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
    parser.add_argument("--question", type=pathlib.Path, default=HERE / "question-rev4.json")
    parser.add_argument("--model", type=pathlib.Path,
                        help=f"a copy of {MODEL} as it was at {MODEL_AT}; read from git when left out")
    parser.add_argument("--inputs", type=pathlib.Path,
                        help=f"a copy of {INPUTS} as it was at {MODEL_AT}; read from git when left out")
    args = parser.parse_args(argv)
    try:
        with tempfile.TemporaryDirectory() as folder:
            model = args.model or from_git(MODEL, pathlib.Path(folder))
            inputs = args.inputs or from_git(INPUTS, pathlib.Path(folder))
            numbers, names = write(args.out, args.question, model, inputs)
    except b.BuildError as error:
        print(f"no page written: {error}", file=sys.stderr)
        return 1
    print(f"page written: {numbers} numbers and {names} names checked against the model")
    return 0


if __name__ == "__main__":
    sys.exit(main())
