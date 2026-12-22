"""Revision 3's numbers: RebarX's reference model, tools/rebarx/pile_model.py, run on #1447's pile, with #1500's rule put
in memory where the model does not hold it yet.

#1500 (the owner's choice on #1494, -7954944071): where a zone has fewer bars than the zone above, the bars that stop end
at the zone's end, and the Settings option «Bars past a zone change» runs them one lap past it instead (today's rule) or
a length. The model's file is never changed: `with_past()` compiles `runs()` again, in memory, with its one line about a
stopping line's end taking the option, and fails when that line is not in the model as it was read (#1500 merged).

Every variant comes back in the shape revision 2's `build.py` reads from `dump.json` (inputs, bars, lines, issues), so its
drawing and its checks serve revision 3 unchanged. S-01 stays in `issues`, which the drawings read; K-04 to K-06 go in
`notices`. The standard library only.
"""
from __future__ import annotations

import copy
import importlib.util
import inspect
import pathlib
import textwrap

TOL = 1e-6
ONE_LAP = "one lap"          # «Bars past a zone change»: today's rule
ZONE_END = "zone end"        # «Bars past a zone change» blank: #1500's default

# The line of runs() that ends a bar line where it stops: one lap of its own bar past its zone (#231 decision 2).
STOP_LINE = 'end = last["to"] if m == len(zones) else min(cage, last["to"] + k * last["bar"])'
STOP_PAST = 'end = last["to"] if m == len(zones) else min(cage, last["to"] + _past_zone_change(k, last["bar"]))'

# The owner's pile of #1447 (2026-12-22): sizes, lengths, counts and settings only, as revision 2's dump.json holds them.
CAGE, DIAMETER, COVER, PROJECTION, EMBEDMENT, MIN_CLEAR = 30000.0, 1200.0, 75.0, 40.0, 75.0, 100.0
LAP_MAIN, LAP_SPIRAL, LAP_RING = 60.0, 48.0, 48.0      # bar diameters, as the core took a blank lap for revision 2
SPIRAL = {"from": 0.0, "to": CAGE, "bar": 16.0, "pitch": 125.0}
RING = {"from": 0.0, "to": CAGE, "bar": 25.0, "spacing": 1600.0}


def load(path: pathlib.Path):
    spec = importlib.util.spec_from_file_location("pile_model_rev3", path)
    model = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(model)
    return model


def with_past(model, past: str):
    """The model's runs() with «Bars past a zone change» set to `past`, compiled in memory."""
    source = textwrap.dedent(inspect.getsource(model.runs))
    if source.count(STOP_LINE) != 1:
        raise ValueError("runs() no longer ends a stopping line one lap past its zone: #1500 is in the model, so read "
                         "its option instead of this patch")
    patched = source.replace(STOP_LINE, STOP_PAST)
    space = dict(model.__dict__)
    space["_past_zone_change"] = (lambda k, d: k * d) if past == ONE_LAP else (lambda k, d: 0.0)
    exec(compile(patched, f"<runs, {past}>", "exec"), space)
    return space["runs"]


def case(model, zones: list[dict], stock: float) -> dict:
    s = model.preferences(lap_long=LAP_MAIN, lap_spiral=LAP_SPIRAL, lap_ring=LAP_RING, stock=stock, minimum=MIN_CLEAR,
                          lap_position="UpperBarsRunDown", projection=PROJECTION, embedment=EMBEDMENT, bottom_cover=None)
    return dict(preferences=s, types=[dict(mark="p", diameter=DIAMETER, cover=None, cageLength=CAGE, piles=None)],
                longitudinal=[dict(z, type="p") for z in zones], spiral=[dict(SPIRAL, type="p")],
                ring=[dict(RING, type="p")], piles=[dict(mark="A1", type="p", cutOff=None, toe=None)], caps=[])


def run(model, past: str, zones: list[dict], stock: float = 12000.0) -> dict:
    """One schedule, in dump.json's shape, with the K notices apart."""
    original = model.runs
    model.runs = with_past(model, past)
    try:
        c = case(model, zones, stock)
        out = model.schedule(c)
        groups, chains = model.runs(sorted(c["longitudinal"], key=lambda z: (z["from"], z["to"])), CAGE, c["preferences"])
    finally:
        model.runs = original
    t, = out["types"]
    bars = [dict(mark=b["mark"], role=b["role"].capitalize(), bar=b["bar"], length=b["length"], perPile=b["perPile"],
                 **{"from": b["from"], "to": b["to"]}) for b in t["bars"]]
    main = [b for b in bars if b["role"] == "Longitudinal"]
    lines = []
    for chain in chains:
        pieces = []
        for a, b_, d in chain:
            mine = [b for b in main if abs(b["from"] - a) < TOL and abs(b["to"] - b_) < TOL and b["bar"] == d]
            cut = model.stock_pieces(a, b_, stock, LAP_MAIN * d)    # the cut the model's notices read
            for j, (top, bottom) in enumerate(cut):
                mark = mine[-1]["mark"] if j == len(cut) - 1 else mine[0]["mark"]
                pieces.append(dict(mark=mark, bar=d, **{"from": top, "to": bottom}))
        for line in lines:
            if line["bars"] == pieces:
                line["count"] += 1
                break
        else:
            lines.append(dict(count=1, bars=pieces))
    # The lines that stop first, as the core lists them (LongitudinalRuns: the stopped lines, then the rest).
    lines.sort(key=lambda line: line["bars"][-1]["to"] >= CAGE - TOL)
    issues = [dict(rule=i["rule"], severity=i["severity"], data=i["data"]) for i in out["issues"] if i["rule"] == "S-01"]
    notices = [dict(rule=i["rule"], severity=i["severity"], data=i["data"]) for i in out["issues"]
               if i["rule"] in ("K-04", "K-05", "K-06")]
    others = [i["rule"] for i in out["issues"] if i["rule"] not in ("S-01", "K-04", "K-05", "K-06")]
    if others:
        raise ValueError(f"the model gave {others}, which this page has no words for")
    return dict(inputs=dict(stock=stock, lapPosition="UpperBarsRunDown", coupler=False, zones=copy.deepcopy(zones)),
                blocked=[], kgPerPile=t["kgPerPile"], bars=bars, lines=lines, issues=issues, notices=notices,
                past=past)


def zones_with(zones: list[dict], i: int, to: float) -> list[dict]:
    """The zones with zone i (from 1) ending at `to`, and the zone under it starting there."""
    out = copy.deepcopy(zones)
    out[i - 1]["to"] = to
    if i < len(out):
        out[i]["from"] = to
    return out
