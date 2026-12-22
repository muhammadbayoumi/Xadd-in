"""J (round 3), M1's closure: the caption rule of RebarXDrawingTab.MockO1A.cs@72fee667:409-428 (CaptionOf), ported
line for line, run on the project's own bar model as adversary 4 ran it (review/round2/ADV4/cut_d_counts.py and its
model copies), for five-cuts' P1 under each Settings option of main's #1534. Each held line's bars at cut.At are the
scene's (SectionScene.cs@72fee667:80-81, 115-118: from <= at <= to).
Usage: python cut via:  python caption_port.py <ADV4 folder>
"""
import importlib.util, os, sys
ADV4 = sys.argv[1]
def load(name):
    spec = importlib.util.spec_from_file_location(name, os.path.join(ADV4, "model", name + ".py"))
    mod = importlib.util.module_from_spec(spec); spec.loader.exec_module(mod); return mod
CAGE = 18000.0
LONG = [dict(type="P1", **{"from": 0.0, "to": 10000.0}, count=20, bar=25.0),
        dict(type="P1", **{"from": 10000.0, "to": 18000.0}, count=10, bar=25.0)]
LEVELS = [0.0, 3000.0, 7000.0, 10000.0, 11000.0]
def settings(**more):
    s = dict(lapLongitudinal=60.0, projection=40.0, stockLength=12000.0, addedBarsStart="OneLapAbove",
             sizeChangeLapBar="Larger", sizeChangeLapPosition="UpperBarsRunDown"); s.update(more); return s
N = lambda v: "%g" % v
def caption_72fee667(held, steel="H"):
    # held: list of lines, each a list of bar sizes held at the cut (only lines with one or more)
    if not held: return ""
    bars = sum(len(h) for h in held)
    sizes = {}
    for h in held:
        for d in h: sizes[d] = sizes.get(d, 0) + 1
    by = sorted(sizes.items(), key=lambda kv: -kv[0])
    text = " + ".join(N(c) + steel + N(d) for d, c in by)
    if bars == len(held): return text
    if len(by) == 1: return N(len(held)) + steel + N(by[0][0]) + ", lapped: " + N(bars) + " bars"
    return text + ", lapped: " + N(bars) + " bars"
def report(model, label, s):
    groups, chains = model.runs(LONG, CAGE, s)
    out = []
    for i in range(len(LEVELS)):
        start = LEVELS[i]; end = LEVELS[i + 1] if i + 1 < len(LEVELS) else CAGE; at = (start + end) / 2.0
        held = []
        for chain in chains:
            here = []
            for a, b, d in chain:
                for p in model.stock_pieces(a, b, s["stockLength"], s["lapLongitudinal"] * d):
                    if p[0] <= at <= p[1]: here.append(d)
            if here: held.append(here)
        out.append("%s «%s»" % ("ABCDE"[i], caption_72fee667(held)))
    print("%-34s %s" % (label, " | ".join(out)))
new = load("pile_model_main")
report(new, "main, None (the default)", settings(barsPastZoneChange="None"))
report(new, "main, OneLap", settings(barsPastZoneChange="OneLap"))
for typed in (400.0, 800.0, 1200.0, 3000.0, 5000.0):
    report(new, "main, TypedLength %g mm" % typed, settings(barsPastZoneChange="TypedLength", barsPastZoneChangeLength=typed))
