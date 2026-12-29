"""The piles this study draws, through RebarX itself: scenes.py builds Colours.exe, gives it each pile's tables and keeps what it writes.

usage: python -X utf8 scenes.py <work folder>
"""
import importlib.util
import json
import os
import re
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", "..", "..", "..", ".."))
CASES = os.path.join(REPO, "docs", "rebarx", "cases")
BOOKS = {"dense": "11-four-sections", "bundled": "16-bundled-bars", "two-sizes": "21-pairs-change-size"}
WIDTH, WINDOW = 332, 640      # The side pane and the window of the comparison pictures (2026-12-28-web-cage), at 1100 x 640.


def read(path):
    with open(os.path.join(REPO, path), encoding="utf-8-sig") as fh:
        return fh.read()


def number(text, name):
    return int(re.search(name + r"\s*=\s*(\d+)", text).group(1))


def room():
    """The height PaneView leaves the elevation at WINDOW: WindowTalk.RowsOverTheDrawing, then the choice row's 44."""
    talk, sizes, pane = read("platform/mbi.window.web/WindowTalk.cs"), read("platform/mbi.window.core/WindowSizes.cs"), read("platform/mbi.window.web/PaneView.cs")
    over = int(re.search(r"RowsOverTheDrawing = WindowSizes\.TopRowHeight \+ (\d+) \+ DrawingTools", talk).group(1))
    choice = int(re.search(r"body\.Choice == null \? 0 : (\d+)", pane).group(1))
    return WINDOW - number(sizes, "TopRowHeight") - over - number(talk, "DrawingTools") - choice


def tables(name):
    spec = importlib.util.spec_from_file_location("run", os.path.join(CASES, "run.py"))
    run = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(run)
    return run.tables_of(os.path.join(CASES, name, name + ".xlsx"))


def fill(base, name, rows):
    headers = base[name]["headers"]
    base[name]["rows"] = [r + [None] * (len(headers) - len(r)) for r in rows]


def laps(base, value):
    s = base["RebarX_Settings"]
    for h in ("Longitudinal lap", "Spiral lap", "Ring lap"):
        s["rows"][0][s["headers"].index(h)] = value


def tower():
    """Tower A's P1, its numbers read out of the gallery's sample."""
    base = tables("01-simple-pile")
    code = read("tests/Gallery.Tests/PilesPage.cs")
    assert "laps.Contains(c.Header) ? N(60)" in read("tools/gallery/TableEditorSamples.cs")
    laps(base, 60)
    d, cage = map(int, re.search(r'Type\("P1", (\d+), (\d+)\)', code).groups())
    fill(base, "RebarX_PileTypes", [["P1", d, None, cage]])
    for table, field in (("RebarX_LongitudinalZones", "LongitudinalZones"), ("RebarX_SpiralZones", "SpiralZones"), ("RebarX_RingZones", "RingZones")):
        block = code[code.index("Fill(RebarXTables." + field):]
        zones = re.findall(r'Zone\("P1", (\d+), (\d+), (\d+), (\d+)\)', block[:block.index("});")])
        assert zones
        fill(base, table, [["P1"] + [int(v) for v in z] for z in zones])
    return base


def four_sizes():
    """Made for this study: no case has four sizes. Case 11 with a zone of each of four bars."""
    base = tables("11-four-sections")
    fill(base, "RebarX_LongitudinalZones", [["P1", 1, 2250, 12, 32], ["P1", 2, 2250, 12, 25], ["P1", 3, 2250, 12, 20], ["P1", 4, 2250, 12, 16]])
    return base


def main(work):
    out, binary = os.path.join(work, "scenes"), os.path.join(work, "bin")
    subprocess.run(["dotnet", "build", os.path.join(HERE, "Colours.csproj"), "-c", "Release", "-m:2", "-p:REPO=" + REPO, "-o", binary,
                    "-v", "q", "-nologo", "-clp:ErrorsOnly"], check=True)
    given = {"small": tower(), **{k: tables(v) for k, v in BOOKS.items()}, "four-sizes": four_sizes()}
    os.makedirs(out, exist_ok=True)
    with open(os.path.join(out, "cases.json"), "w", encoding="utf-8") as fh:
        json.dump(given, fh)
    subprocess.run([os.path.join(binary, "Colours.exe"), os.path.join(out, "cases.json"), out, str(WIDTH), str(room())], check=True)


if __name__ == "__main__":
    main(sys.argv[1])
