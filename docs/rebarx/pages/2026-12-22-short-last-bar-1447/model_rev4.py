"""Revision 4's numbers: RebarX's reference model, tools/rebarx/pile_model.py, run on #1447's pile with its Settings set by
name, and the owner's ideas of 2026-12-22 put in memory one size change at a time.

Since #1534 (0009a1c4) the model holds #1500's rule: «Bars past a zone change», blank for the zone's end (None), or one
lap (OneLap, the rule before #1494). It is passed by name, as are #231's decisions 1 and 2 (2026-12-08,
issuecomment-7517656844): «Size change lap bar», the larger bar's lap (Larger) or the smaller bar's (Smaller), and «Size
change lap position», the upper bars running one lap down past the change (UpperBarsRunDown) or the lower bars starting
one lap up (LowerBarsRunUp). That position is one for every change in the project. The owner's ideas take it at one
change only, so `with_changes()` compiles `runs()` again, in memory, with its one line about the position reading the
change's level, and fails when that line is not in the model as it was read. A case that names no change runs on the
model as it is. The model's file is never changed. Every schedule comes back in the shape revision 2's `build.py` reads
from `dump.json`, through revision 3's `model_rev3.run`. The standard library only.
"""
from __future__ import annotations

import inspect
import textwrap

import model_rev3 as M

LARGER, SMALLER = "Larger", "Smaller"                       # «Size change lap bar»
DOWN, UP = "UpperBarsRunDown", "LowerBarsRunUp"             # «Size change lap position»
STOPPING = {M.ONE_LAP: "OneLap", M.ZONE_END: "None"}        # «Bars past a zone change», by the page's names for it
load, zones_with, ONE_LAP, ZONE_END, TOL = M.load, M.zones_with, M.ONE_LAP, M.ZONE_END, M.TOL

# The line of runs() that picks, at each size change, whether the upper bars run down or the lower bars up.
POSITION_LINE = 'if s["sizeChangeLapPosition"] == "UpperBarsRunDown":'
POSITION_AT = 'if _position_at(zones[q]["from"], s) == "UpperBarsRunDown":'


def case(model, zones: list[dict], stock: float, past: str, lap_bar: str, lap_position: str) -> dict:
    s = model.preferences(lap_long=M.LAP_MAIN, lap_spiral=M.LAP_SPIRAL, lap_ring=M.LAP_RING, stock=stock,
                          minimum=M.MIN_CLEAR, lap_bar=lap_bar, lap_position=lap_position, projection=M.PROJECTION,
                          embedment=M.EMBEDMENT, bottom_cover=None, stopping=STOPPING[past])
    return dict(preferences=s, types=[dict(mark="p", diameter=M.DIAMETER, cover=None, cageLength=M.CAGE, piles=None)],
                longitudinal=[dict(z, type="p") for z in zones], spiral=[dict(M.SPIRAL, type="p")],
                ring=[dict(M.RING, type="p")], piles=[dict(mark="A1", type="p", cutOff=None, toe=None)], caps=[])


def with_changes(model, at: dict[float, str]):
    """runs() with the other position at the size changes `at` names by their level: the owner's ideas of 2026-12-22,
    one change at a time. A level `at` does not name takes Settings' position. With no level named, runs() as it is."""
    if not at:
        return model.runs
    source = textwrap.dedent(inspect.getsource(model.runs))
    if source.count(POSITION_LINE) != 1:
        raise ValueError(f"runs() no longer reads as this page patches it: {POSITION_LINE!r}")
    space = dict(model.__dict__)
    levels = dict(at)

    def position_at(level: float, s: dict) -> str:
        mine = [p for x, p in levels.items() if abs(x - level) < TOL]
        return mine[0] if mine else s["sizeChangeLapPosition"]

    space["_position_at"] = position_at
    exec(compile(source.replace(POSITION_LINE, POSITION_AT), f"<runs, {sorted(levels)}>", "exec"), space)
    return space["runs"]


def run(model, past: str, zones: list[dict], stock: float = 12000.0, lap_bar: str = LARGER,
        lap_position: str = DOWN, at: dict[float, str] | None = None) -> dict:
    """One schedule in dump.json's shape, as model_rev3.run gives it, with «Bars past a zone change» and the two
    size-change options set by name, and the position changed at the levels `at` names."""
    if past not in STOPPING:
        raise ValueError(f"{past!r} is not a «Bars past a zone change» this page runs")
    original_case, original_past = M.case, M.with_past
    M.case = lambda mdl, zs, st: case(mdl, zs, st, past, lap_bar, lap_position)
    M.with_past = lambda mdl, p: with_changes(mdl, at or {})
    try:
        out = M.run(model, past, zones, stock)
    finally:
        M.case, M.with_past = original_case, original_past
    out["inputs"]["lapPosition"] = lap_position
    out["inputs"]["lapBar"] = lap_bar
    out["inputs"]["at"] = {float(k): v for k, v in (at or {}).items()}
    return out


def same_bars(a: dict, b: dict) -> bool:
    """Two schedules that cut the same bars: marks aside, the same lengths, counts, sizes and places, and the same kg."""
    def key(v):
        return sorted((x["role"], x["bar"], x["length"], x["perPile"], round(x["from"], 3), round(x["to"], 3))
                      for x in v["bars"])
    return key(a) == key(b) and abs(a["kgPerPile"] - b["kgPerPile"]) < TOL
