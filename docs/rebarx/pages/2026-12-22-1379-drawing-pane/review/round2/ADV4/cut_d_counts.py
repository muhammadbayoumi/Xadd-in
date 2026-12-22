"""ADV4, #1379 stage 5 round 2: what Section D of the gallery's five-cuts P1 holds, and what the mock's caption says.

Pure logic, no window. It runs the project's own independent model of the bar schedule (tools/rebarx/pile_model.py,
which the C# core must reproduce through tests/RebarX.Core.Tests/vectors/pile_schedule.json), copied here at two
commits: 6b861bbf (the mock's head; stopped bars run one lap past their zone) and origin/main after #1534 (0009a1c4;
the run-on is Settings' Bars past zone change, None by default).

The input is the gallery's sample P1 (tools/gallery/TableEditorSamples.cs at 6b861bbf: cage 18,000 mm; longitudinal
zones 0-10,000 20H25 and 10,000-18,000 10H25), the gallery's Settings (laps 60 diameters, projection 40 diameters, the
starting row: RebarXTables.StartingSettingsRow; stock 12,000), and FiveCutRows' spiral zones (ends at 3, 7, 11 m).

For each cut it prints:
- the bar lines that hold the cut and the bars on them (SectionScene.Draw at 6b861bbf: a line is drawn where any of its
  bars holds cut.At, from <= at <= to; each bar is one dot);
- the mock's caption line (RebarXDrawingTab.MockO1A.cs@6b861bbf:352-377): the count of the zone row at the cut's mid,
  then «, lapped: N bars» where the dots exceed it;
- a caption counted from the lines the section holds.

Usage: python -I cut_d_counts.py
"""
import importlib.util
import os

HERE = os.path.dirname(os.path.abspath(__file__))


def load(name):
    spec = importlib.util.spec_from_file_location(name, os.path.join(HERE, "model", name + ".py"))
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


CAGE = 18000.0
LONG = [dict(type="P1", **{"from": 0.0, "to": 10000.0}, count=20, bar=25.0),
        dict(type="P1", **{"from": 10000.0, "to": 18000.0}, count=10, bar=25.0)]
# PileSections.Levels: 0, then every zone end short of the cage (longitudinal 10,000; spiral 3,000, 7,000, 11,000).
LEVELS = [0.0, 3000.0, 7000.0, 10000.0, 11000.0]


def settings(**more):
    s = dict(lapLongitudinal=60.0, projection=40.0, stockLength=12000.0, addedBarsStart="OneLapAbove",
             sizeChangeLapBar="Larger", sizeChangeLapPosition="UpperBarsRunDown")
    s.update(more)
    return s


def zone_at(at):
    for z in LONG:
        if z["from"] <= at < z["to"]:
            return z
    return None


def mock_caption(count, bar, dots):
    """MockO1A.cs@6b861bbf:358-373, one bar size."""
    n = lambda v: ("%g" % v)
    if dots <= count:
        return n(count) + "H" + n(bar)
    return n(count) + "H" + n(bar) + ", lapped: " + n(dots) + " bars"


def held_caption(lines, dots, bar):
    n = lambda v: ("%g" % v)
    if dots <= lines:
        return n(lines) + "H" + n(bar)
    return n(lines) + "H" + n(bar) + ", lapped: " + n(dots) + " bars"


def report(model, label, s):
    groups, chains = model.runs(LONG, CAGE, s)
    print("== %s" % label)
    stopped = [c for c in chains if c and c[-1][1] < CAGE - 1e-6]
    if stopped:
        a, b, d = stopped[0][-1]
        pieces = model.stock_pieces(a, b, s["stockLength"], s["lapLongitudinal"] * d)
        print("   a stopped line's run: %g to %g mm, cut as %s" % (a, b, pieces))
    a, b, d = chains[0][-1]
    print("   a continuing line's run: %g to %g mm, cut as %s"
          % (a, b, model.stock_pieces(a, b, s["stockLength"], s["lapLongitudinal"] * d)))
    for i in range(len(LEVELS)):
        start = LEVELS[i]
        end = LEVELS[i + 1] if i + 1 < len(LEVELS) else CAGE
        at = (start + end) / 2.0
        lines, dots = 0, 0
        for chain in chains:
            bars = []
            for a, b, d in chain:
                bars += model.stock_pieces(a, b, s["stockLength"], s["lapLongitudinal"] * d)
            here = [p for p in bars if p[0] <= at <= p[1]]
            if here:
                lines += 1
                dots += len(here)
        z = zone_at(at)
        print("   Section %s at %g mm: zone row %dH%g; lines held %d, dots %d; mock caption «%s»; by lines «%s»"
              % ("ABCDE"[i], at, z["count"], z["bar"], lines, dots, mock_caption(z["count"], z["bar"], dots),
                 held_caption(lines, dots, z["bar"])))


old = load("pile_model_6b861bbf")
new = load("pile_model_main")
report(old, "6b861bbf (stopped bars run one lap past their zone)", settings())
report(new, "main, Bars past zone change None (the default)", settings(barsPastZoneChange="None"))
report(new, "main, OneLap", settings(barsPastZoneChange="OneLap"))
for typed in (400.0, 800.0, 1200.0, 3000.0, 5000.0):
    report(new, "main, TypedLength %g mm" % typed, settings(barsPastZoneChange="TypedLength", barsPastZoneChangeLength=typed))
