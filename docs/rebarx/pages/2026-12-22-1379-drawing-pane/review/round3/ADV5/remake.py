"""ADV5 (round 3): how many canvases a read makes, from the gallery's own log.

Usage: python -I remake.py <tmp-final5/mbix-1379-o1a.jsonl>

A follow to another type of the same read keeps the elevation and makes the sections again only where their count
differs (RebarXDrawingTab.MockO1A.cs@72fee667:253-264, 371-388). So the canvases the follows of a state make can be
counted from its trace and each type's number of sections. Whatever the log counts beyond that was made by something
else: in o1a-hidden-rebind, the read after B-02's Easting is changed in Piles (RebarXScenarios.Mock1379.cs@72fee667:90-94).
"""
import json
import sys

rows = [json.loads(line) for line in open(sys.argv[1], encoding="utf-8")]


def line(state, width):
    return next(r for r in rows if r["state"] == state and r["formClient"][0] == width)


for width in (1650, 900):
    # Each type's number of sections, from states that show it.
    count = {
        "P1": len(line("clay-light-o1a-types-p1", width)["sections"]),
        "P2": len(line("clay-light-o1a-types-p2", width)["sections"]),
        "P3": len(line("clay-light-o1a-piles-b02", width)["sections"]),
    }
    print("width", width, "sections per type", count)
    for state in ("clay-light-o1a-page-return", "clay-light-o1a-hidden-rebind"):
        r = line(state, width)
        pane = r["pane"]
        trace = pane[pane.index("trace=") + len("trace="):].split(",")
        # The open shows P1; the first entry is the open's own follow, the second the gallery's step 0 re-send.
        shown, made = "P1", 0
        for mark in trace[1:]:
            if mark in count and mark != shown:
                if count[mark] != count[shown]:
                    made += count[mark]
                shown = mark
        measured = r["canvasesMadeAfterOpen"]
        print("  %-32s trace=%-24s follows make %2d, log counts %2d, made by other than a follow: %d"
              % (state, ",".join(trace), made, measured, measured - made))
