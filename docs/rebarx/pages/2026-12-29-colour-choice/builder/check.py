"""The colours of option A against the six looks: every number in README.md. usage: python -X utf8 check.py"""
import pathlib, sys
sys.path.insert(0, str(pathlib.Path(__file__).resolve().parents[2] / "2026-12-29-drawing-colours" / "builder"))
from colour import BLIND, contrast, difference, over

# look: paper, selection, then the main bars', rings' and spiral's grey. From OxygenTokens.g.cs, DrawingPalettes.cs and #2932's MbiPacks.cs (c33f57fd).
LOOKS = {False: {"Clay": ("#FAF9F5", "#AE5630", "#3D3D3A", "#73726C", "#76756F"), "Mint": ("#FDFDFD", "#0A844E", "#464646", "#696969", "#767676"),
                 "mbi": ("#FFFFFF", "#155BB5", "#636363", "#707070", "#76756F")},
         True: {"Clay": ("#262624", "#D97757", "#C2C0B6", "#9C9A92", "#737169"), "Mint": ("#131413", "#00C573", "#BCBDBC", "#989A99", "#696B6A"),
                "mbi": ("#191919", "#75B2FF", "#AEAEAE", "#A1A1A1", "#737169")}}
OURS = {False: {"Ochre": "#80600A", "Teal": "#0B6E78", "Magenta": "#B0207F"}, True: {"Ochre": "#E0B040", "Teal": "#4CC3CF", "Magenta": "#F07AC8"}}
OTHERS = {False: {"red": "#CC0000", "orange": "#BD5700", "green": "#008000", "blue": "#1772CD", "purple": "#6F3FB5"},
          True: {"red": "#FF6B6B", "orange": "#F0883E", "green": "#3FB950", "blue": "#58A6FF", "purple": "#B48CF0"}}
LAP = {False: "#1F5FBF", True: "#256EDC"}
least = lambda pairs: min(pairs, key=lambda p: p[0])
for dark in (False, True):
    ours, area, paper_, concrete_, lap_, greys_, picks, blind, laps = OURS[dark], "#000000" if dark else "#938E81", [], [], [], [], [], [], []
    for look, (paper, pick, *greys) in LOOKS[dark].items():
        concrete = over(area, paper, .35)
        band = over(pick, over(area if dark else paper, concrete, .65 if dark else .85), .15)
        lap = over(LAP[dark], concrete, .35)
        for name, c in ours.items():
            at = look + " " + name
            assert contrast(c, band) >= 3.1
            paper_.append((contrast(c, paper), at)); concrete_.append((contrast(c, concrete), at)); lap_.append((contrast(c, lap), at))
            picks.append((difference(c, pick), at)); blind += [(difference(c, pick, k), at + " " + k) for k in BLIND]
        greys_ += [(contrast(g, lap), look) for g in greys]
        laps.append((difference(lap, pick), look))
    names = list(ours)
    each = [(difference(ours[a], ours[b]), a + "-" + b) for a in names for b in names if a < b]
    each_blind = [(difference(ours[a], ours[b], k), a + "-" + b + " " + k) for a in names for b in names if a < b for k in BLIND]
    print("DARK" if dark else "LIGHT")
    for what, pairs in (("contrast on the paper", paper_), ("contrast on the concrete", concrete_), ("contrast on a lap", lap_), ("today's greys on a lap", greys_), ("from a selection", picks),
                        ("the lap as drawn, from a selection", laps), ("from each other", each), ("from a selection, colour-blind", blind), ("from each other, colour-blind", each_blind)):
        print("  %-36s %.2f  %s" % (what, *least(pairs)))
    assert least(paper_)[0] >= 3.1 and least(concrete_)[0] >= (3.6 if dark else 3.1) and least(picks)[0] >= 20 and least(each)[0] >= 35 and least(lap_)[0] > least(greys_)[0]
    for name, c in OTHERS[dark].items():
        print("  not taken: %-7s %.1f %s" % (name, *least([(difference(c, v[1]), "from %s's selection" % l) for l, v in LOOKS[dark].items()] + [(difference(c, o), "from " + n) for n, o in ours.items()])))
