"""The colours of option A against the six looks. usage: python -X utf8 check.py [<builder of 2026-12-29-drawing-colours>]"""
import pathlib, sys
sys.path.insert(0, sys.argv[1] if len(sys.argv) > 1 else str(pathlib.Path(__file__).resolve().parents[2] / "2026-12-29-drawing-colours" / "builder"))
from colour import BLIND, contrast, difference, over

# look: paper, selection, standard lap, standard main bar, ring and spiral. From OxygenTokens.g.cs, DrawingPalettes.cs and #2932's MbiPacks.cs (c33f57fd).
LIGHT = {"Clay": ("#FAF9F5", "#AE5630", "#1F5FBF", "#3D3D3A", "#73726C", "#76756F"), "Mint": ("#FDFDFD", "#0A844E", "#1F5FBF", "#464646", "#696969", "#767676"),
         "mbi": ("#FFFFFF", "#155BB5", "#80600A", "#636363", "#707070", "#76756F")}
DARK = {"Clay": ("#262624", "#D97757", "#256EDC", "#C2C0B6", "#9C9A92", "#737169"), "Mint": ("#131413", "#00C573", "#256EDC", "#BCBDBC", "#989A99", "#696B6A"),
        "mbi": ("#191919", "#75B2FF", "#E0B040", "#AEAEAE", "#A1A1A1", "#737169")}
COLOURS = {False: {"Ochre": "#80600A", "Teal": "#0B6E78", "Magenta": "#B0207F"}, True: {"Ochre": "#E0B040", "Teal": "#4CC3CF", "Magenta": "#F07AC8"}}
for dark, looks in ((False, LIGHT), (True, DARK)):
    own, area = COLOURS[dark], "#000000" if dark else "#938E81"
    print("dark" if dark else "light")
    for look, (paper, pick, lap, *greys) in looks.items():
        concrete = over(area, paper, .35)
        band = over(pick, over(area if dark else paper, concrete, .65 if dark else .85), .15)
        laps = {"Standard": lap, **own}
        for name, c in own.items():
            worst = min((contrast(c, over(l, concrete, .35)), n) for n, l in laps.items())
            print("  %-5s %-8s %s paper %.2f, concrete %.2f, band %.2f, least on a lap %.2f (%s) | from the selection %.0f, colour-blind %.0f" % (
                look, name, c, contrast(c, paper), contrast(c, concrete), contrast(c, band), *worst, difference(c, pick), min(difference(c, pick, k) for k in BLIND)))
            assert contrast(c, paper) >= 3.1 and contrast(c, concrete) >= (3.6 if dark else 3.1) and contrast(c, band) >= 3.1 and difference(c, pick) >= 20
        old = "#256EDC" if dark else "#1F5FBF"
        print("  %-5s blue lap from the selection %.0f; greys on the laps, least %.2f" % (look, difference(old, pick), min(contrast(g, over(l, concrete, .35)) for g in greys for l in laps.values())),
              "| greys on today's lap, least %.2f" % min(contrast(g, over(old, concrete, .35)) for g in greys))
    n = list(own); print("  between the colours, least %.0f; to the blue lap, least %.0f" % (min(difference(own[a], own[b]) for a in n for b in n if a < b), min(difference(c, old) for c in own.values())))
