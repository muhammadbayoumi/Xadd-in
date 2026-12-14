"""Builds the input tables' page from the RebarX model and the core's names.

    python -I build.py <repo> template.html index.html

The example pile P1 comes from tools/rebarx/pile_model.py (its case example-p1), and the Settings row's starting values
from the model's settings(). The table and column names, each option's choices with their numbers, and the two
defaults the core holds come from modules/rebarx/mbi.rebarx.core/Inputs.cs. The asserts stop the build if the core or
the model ever gives other names or numbers than the page shows.
"""
import json
import os
import re
import sys

REPO, TEMPLATE, OUT = sys.argv[1], sys.argv[2], sys.argv[3]
sys.path.insert(0, os.path.join(REPO, "tools", "rebarx"))
import pile_model as m  # noqa: E402

INPUTS = open(os.path.join(REPO, "modules", "rebarx", "mbi.rebarx.core", "Inputs.cs"), encoding="utf-8").read()
NAMES = dict(re.findall(r'public const string (\w+) = "([^"]*)";', INPUTS))
ENUMS = {name: [(k, int(v)) for k, v in re.findall(r"(\w+) = (\d+),?", body)]
         for name, body in re.findall(r"public enum (\w+)\s*\{(.*?)\n    \}", INPUTS, re.S)}
DEFAULTS = {k: float(v) for k, v in re.findall(r"public const double (Default\w+) = ([\d.]+);", INPUTS)}


def words(name):
    """A core name as words: UpperBarsRunDown -> Upper bars run down."""
    return re.sub(r"(?<!^)(?=[A-Z])", " ", name).capitalize()


OPTIONS = ["SizeChangeLapBar", "SizeChangeLapPosition", "AddedBarsStart", "LapClearSpacing", "RingDistribution",
           "SpiralEndTurns"]
LAPS = ["LapLongitudinal", "LapSpiral", "LapRing"]
# Each column: the words a header would carry, and its unit as the core's own documentation gives it (Inputs.cs). The
# words are this drawing's; the design study before publishing settles them.
COLUMNS = {
    "StockLength": ("Stock length", "mm"), "LapLongitudinal": ("Longitudinal lap", "Ø"), "LapSpiral": ("Spiral lap", "Ø"),
    "LapRing": ("Ring lap", "Ø"), "MinClearSpacing": ("Minimum clear spacing", "mm"),
    "Type": ("Type", None), "Diameter": ("Diameter", "mm"), "Cover": ("Cover", "mm"), "CageLength": ("Cage length", "mm"),
    "PileCount": ("Pile count", None), "From": ("From", "mm"), "To": ("To", "mm"), "Count": ("Count", None),
    "Bar": ("Bar", "mm"), "Pitch": ("Pitch", "mm"), "Spacing": ("Spacing", "mm"), "Pile": ("Pile", None),
    "X": ("Easting", "m"), "Y": ("Northing", "m"), "CutOff": ("Cut-off", "m"), "Toe": ("Toe", "m"),
}
COLUMNS.update({o: (words(o), None) for o in OPTIONS})
NEW = {"X", "Y"}        # the core has no column name for these yet: R1 adds them with the six table definitions (#310)

# Each table: its id, the PileTables member that names it, its key headers, its columns in the core's row order, the
# model's input list that fills it, the letter of its zone ids in the drawn alternative key, and its description line.
TABLES = [
    ("settings", "Settings", [], ["StockLength", "LapLongitudinal", "LapSpiral", "LapRing", "MinClearSpacing"] + OPTIONS,
     None, None, "The project's numbers: one row."),
    ("types", "Types", ["Type"], ["Type", "Diameter", "Cover", "CageLength", "PileCount"], "types", None,
     "One row for each pile type. Its Type starts every bar mark, such as P1-04."),
    ("longitudinal", "Longitudinal", ["Type", "From"], ["Type", "From", "To", "Count", "Bar"], "longitudinal", "L",
     "Each zone of a type's longitudinal bars, from From to To, measured down from the top of the cage."),
    ("spiral", "Spiral", ["Type", "From"], ["Type", "From", "To", "Bar", "Pitch"], "spiral", "S",
     "Each zone of a type's spiral, from From to To, measured down from the top of the cage."),
    ("rings", "Rings", ["Type", "From"], ["Type", "From", "To", "Bar", "Spacing"], "ring", "R",
     "Each zone of a type's rings, from From to To, measured down from the top of the cage."),
    ("piles", "Piles", ["Pile"], ["Pile", "Type", "X", "Y", "CutOff", "Toe"], "piles", None,
     "One row for each pile, for the shop drawing. The schedule counts each type's Pile count."),
]
FIELD = {"Type": "type", "Diameter": "diameter", "Cover": "cover", "CageLength": "cageLength", "PileCount": "piles",
         "From": "from", "To": "to", "Count": "count", "Bar": "bar", "Pitch": "pitch", "Spacing": "spacing",
         "Pile": "mark", "X": "x", "Y": "y", "CutOff": "cutOff", "Toe": "toe"}
SETTING = {"StockLength": "stockLength", "LapLongitudinal": "lapLongitudinal", "LapSpiral": "lapSpiral",
           "LapRing": "lapRing", "MinClearSpacing": "minClearSpacing"}
SETTING.update({o: o[0].lower() + o[1:] for o in OPTIONS})

example = next(c for c in m.cases() if c["id"] == "example-p1")["input"]
start = m.settings()
assert start["stockLength"] == DEFAULTS["DefaultStockLength"] == 12000
assert start["minClearSpacing"] == DEFAULTS["DefaultMinClearSpacing"] == 100
assert start["lapLongitudinal"] == start["lapSpiral"] == start["lapRing"] == 60     # the model's laps, the page's 60 Ø
assert example["settings"] == start, "the example's settings are the starting values"


def sheet_name(core):
    """The product's name, then the table's in words, as StationX's sheets ("StationX Project", design 4.2.2)."""
    name = "RebarX " + words(core)
    # Excel's rules and the design's own limit of 26 characters (STATIONX-DESIGN.md 4.2.4).
    assert len(name) <= 26 and not re.search(r"[:\\/?*\[\]]", name) and name.lower() != "history", name
    return name


tables = []
for tid, member, keys, cols, source, letter, lead in TABLES:
    for c in cols:
        assert c in NEW or NAMES.get(c) == c, "no core column " + c
    core = NAMES[member]
    t = dict(id=tid, core=core, excel="RebarX_" + core, sheet=sheet_name(core), keys=keys, lead=lead,
             columns=[dict(core=c, words=COLUMNS[c][0], unit=COLUMNS[c][1],
                           choices=[[words(k), v] for k, v in ENUMS[c]] if c in OPTIONS else None) for c in cols])
    if tid == "settings":
        for o in OPTIONS:
            zero = next(k for k, v in ENUMS[o] if v == 0)
            assert start[SETTING[o]] == zero, o + ": the starting value is the choice numbered 0"
        t["start"] = [start[SETTING[c]] for c in cols]
        t["nolaps"] = [None if c in LAPS else start[SETTING[c]] for c in cols]
    else:
        # A type's own row carries its mark under Type; every other table names the type it belongs to.
        t["example"] = [[r["mark"] if (tid, c) == ("types", "Type") else r.get(FIELD[c]) for c in cols]
                        for r in example[source]]
        if letter:
            t["zoneIds"] = ["%s-%s%d" % (r["type"], letter, i + 1) for i, r in enumerate(example[source])]
    tables.append(t)

assert [t["excel"] for t in tables] == ["RebarX_Settings", "RebarX_PileTypes", "RebarX_LongitudinalZones",
                                        "RebarX_SpiralZones", "RebarX_RingZones", "RebarX_Piles"]
assert max(len(t["sheet"]) for t in tables) == len("RebarX Longitudinal zones") == 25
assert sum(len(c["choices"]) for c in tables[0]["columns"] if c["choices"]) == 13, "the page says thirteen meanings"
assert len(tables[5]["example"]) == 24 and tables[1]["example"] == [["P1", 1200.0, 75.0, 18000.0, 24]]
assert tables[2]["example"] == [["P1", 0.0, 10000.0, 20, 25.0], ["P1", 10000.0, 18000.0, 10, 25.0]]
assert sum(len(t.get("example", [])) for t in tables[1:5]) == 6, "the page says six rows for P1 without its piles"

page = open(TEMPLATE, encoding="utf-8").read()
data = json.dumps(dict(tables=tables), ensure_ascii=False, separators=(",", ":"))
assert page.count("{{DATA}}") == 1
open(OUT, "w", encoding="utf-8", newline="\n").write(page.replace("{{DATA}}", data.replace("</", "<\\/")))
print("wrote", OUT, len(tables), "tables")
