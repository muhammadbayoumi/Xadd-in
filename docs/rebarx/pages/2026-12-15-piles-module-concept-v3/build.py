"""Builds the RebarX concept page's four files from the repository and Oxygen.

    python -I build.py <repo> <oxygen checkout at OXYGEN_PIN> <this folder>

- v1.html: the page of 2026-12-07, copied unchanged from docs/rebarx/pages/2026-12-07-piles-module-concept/index.html.
  Its hash is pinned below: the owner's rule keeps every version as it was, so the build stops if v1 ever changes.
- v2.html: the page of 2026-12-15 (v2), copied unchanged from docs/rebarx/pages/2026-12-15-piles-module-concept-v2/v2.html,
  its hash pinned the same way.
- v3.html: template-v3.html with its data, all of it read from the repository and Oxygen and asserted:
  - the two looks, Clay and Mint, light and dark, from Oxygen's packs dist/packs/{clay,supabase}.{light,dark}.tokens.json
    at OXYGEN_PIN (decisions 0025, 0026 and 0029 there);
  - the shell's TableEditor and Field, from docs/stationx/design-shell.md;
  - the six tables' names, in creation order, and their column headers, from modules/rebarx/mbi.rebarx.ui/RebarXTables.cs;
  - the window's sizes from platform/mbi.window.core/WindowSizes.cs; the sidebar's 320 and 48 and the side pane's 320
    are Fluent's values, approved in W-S5 (#181 issuecomment-7741222062), not in that file yet;
  - P1 from tools/rebarx/pile_model.py's case example-p1: its zones, bar lines, rings, levels and sections.
- index.html: shell.html, the version switcher. Each later version adds a file and a row in its VERSIONS list.
"""
import hashlib
import json
import os
import re
import shutil
import sys

REPO, OXY, OUT = sys.argv[1], sys.argv[2], sys.argv[3]
OXYGEN_PIN = "15f501f371e389c3b7e992dd75186c57eac42cf1"  # Oxygen's main on 2026-12-15, after PR 3c (oxygen#30)
HERE = os.path.dirname(os.path.abspath(__file__))
V1 = os.path.join(REPO, "docs", "rebarx", "pages", "2026-12-07-piles-module-concept", "index.html")
# The live artifact's index.html of 2026-12-07 (version 1796671027-b97e), with LF line ends as it was published;
# a Windows checkout may hold it with CRLF, so the line ends are made LF before the hash.
V1_SHA256 = "0eac853b5ef1dfcfdf412fac96976197c1d74f3601b0d1d7a2cb33960186f86c"


def read(*parts):
    with open(os.path.join(REPO, *parts), encoding="utf-8") as f:
        return f.read()


# v1, unchanged
with open(V1, "rb") as f:
    v1 = f.read().replace(b"\r\n", b"\n")
assert hashlib.sha256(v1).hexdigest() == V1_SHA256, "v1 changed: the owner's rule keeps every version as it was"
with open(os.path.join(OUT, "v1.html"), "wb") as f:
    f.write(v1)

# v2, unchanged
V2 = os.path.join(REPO, "docs", "rebarx", "pages", "2026-12-15-piles-module-concept-v2", "v2.html")
V2_SHA256 = "3a7ca1747d70caa117666b1ede08f22cdc446a4e0ccaf83aff8ef0e1939485b3"
with open(V2, "rb") as f:
    v2 = f.read().replace(b"\r\n", b"\n")
assert hashlib.sha256(v2).hexdigest() == V2_SHA256, "v2 changed: the owner's rule keeps every version as it was"
with open(os.path.join(OUT, "v2.html"), "wb") as f:
    f.write(v2)

# the two looks, from Oxygen at its pin
head = open(os.path.join(OXY, ".git", "HEAD"), encoding="utf-8").read().strip()
if head.startswith("ref: "):
    head = open(os.path.join(OXY, ".git", *head[5:].split("/")), encoding="utf-8").read().strip()
assert head == OXYGEN_PIN, ("Oxygen is not at the pin", head)


def css(v):
    a = v.get("alpha", 1)
    if a == 1:
        return v["hex"]
    r, g, b = (round(c * 255) for c in v["components"])
    return "rgba(%d,%d,%d,%.3f)" % (r, g, b, a)


ROLES = ["background", "foreground", "muted", "muted-foreground", "tertiary", "tertiary-foreground", "primary",
         "primary-foreground", "field", "border", "input", "ring", "brand-link", "destructive",
         "destructive-foreground", "destructive-200", "warning"]
looks = {}
for look, system in (("clay", "clay"), ("mint", "supabase")):
    looks[look] = {}
    for theme in ("light", "dark"):
        with open(os.path.join(OXY, "dist", "packs", "%s.%s.tokens.json" % (system, theme)), encoding="utf-8") as f:
            pack = json.load(f)["color"]
        for role in ROLES:
            looks[look].setdefault(role, {})[theme] = css(pack[role]["$value"])
assert looks["clay"]["primary"] == {"light": "#d97757", "dark": "#d97757"}, looks["clay"]["primary"]
assert looks["mint"]["primary"] == {"light": "#45cd8e", "dark": "#45cd8e"}, looks["mint"]["primary"]
assert looks["clay"]["background"] == {"light": "#faf9f5", "dark": "#262624"}

# the shell's editor parts, as design-shell.md names them
shell_md = read("docs", "stationx", "design-shell.md")
editor = re.search(r"^\| `TableEditor` \| ([^|]+) \| `DataGridView`", shell_md, re.M).group(1)
for part in ("two-line headers (label and generic term)", "units", "row tints from findings", "pending-write markers",
             "insert and delete rows", '"Show in sheet"'):
    assert part in editor, part
field = re.search(r"^\| `Field` \| ([^|]+) \| `TextBox` inside the one field shell", shell_md, re.M).group(1)
for part in ("label", "generic term", "input", "unit", "error line", "pending marker"):
    assert part in field, part
editor_line = shell_md[:shell_md.index("| `TableEditor` |")].count("\n") + 1
field_line = shell_md[:shell_md.index("| `Field` |")].count("\n") + 1

# the six tables and their headers
inputs = read("modules", "rebarx", "mbi.rebarx.core", "Inputs.cs")
tables_cs = read("modules", "rebarx", "mbi.rebarx.ui", "RebarXTables.cs")
const = dict(re.findall(r'public const string (\w+) = "(\w+)";', inputs))
order = re.search(r"All = new ReadOnlyCollection<TableSchema>\(new\[\] \{ ([^}]+) \}\)", tables_cs).group(1)
by_property = {"Settings": "Settings", "PileTypes": "Types", "LongitudinalZones": "Longitudinal",
               "SpiralZones": "Spiral", "RingZones": "Rings", "Piles": "Piles"}
tables = ["RebarX_" + const[by_property[p.strip()]] for p in order.split(",")]
assert tables == ["RebarX_Settings", "RebarX_PileTypes", "RebarX_LongitudinalZones", "RebarX_SpiralZones",
                  "RebarX_RingZones", "RebarX_Piles"], tables
named = dict(re.findall(r'\[PileTables\.(\w+)\] = \("([^"]+)"', tables_cs))
headers = {k: named[k] for k in ("Type", "Diameter", "Cover", "CageLength", "PileCount", "From", "To", "Count", "Bar",
                                 "Pitch", "Spacing")}
assert headers["CageLength"] == "Cage length" and headers["PileCount"] == "Pile count", headers
assert re.search(r"ZoneColumns\(Number\(PileTables\.Bar\), Number\(PileTables\.Pitch\)\)", tables_cs)
assert re.search(r"return new\[\] \{ Mark\(PileTables\.Type\), Number\(PileTables\.From\), Number\(PileTables\.To\), first, second \}", tables_cs)

# the window's sizes
sizes_cs = read("platform", "mbi.window.core", "WindowSizes.cs")
sizes = {k: int(v) for k, v in re.findall(r"public const int (\w+) = (\d+);", sizes_cs)}
sizes = {k: sizes[k] for k in ("TopRowHeight", "StatusLineHeight", "SidebarHiddenUpTo", "PageFloor", "SidePaneNarrowest")}
assert sizes == {"TopRowHeight": 45, "StatusLineHeight": 40, "SidebarHiddenUpTo": 700, "PageFloor": 320,
                 "SidePaneNarrowest": 280}, sizes
sizes.update(Sidebar=320, Compact=48, SidePane=320)  # Fluent's, W-S5 (#181 issuecomment-7741222062)

# P1, from the model
sys.path.insert(0, os.path.join(REPO, "tools", "rebarx"))
import pile_model as m  # noqa: E402

case = next(c for c in m.cases() if c["id"] == "example-p1")["input"]
s = case["settings"]
t = case["types"][0]
mine = lambda rows: [r for r in rows if r["type"] == t["mark"]]  # noqa: E731
lon, spi, rng = mine(case["longitudinal"]), mine(case["spiral"]), mine(case["ring"])
assert (t["mark"], t["diameter"], t["cover"], t["cageLength"], t["piles"]) == ("P1", 1200.0, 75.0, 18000.0, 24), t
assert [(z["from"], z["to"], z["count"], z["bar"]) for z in lon] == [(0, 10000, 20, 25), (10000, 18000, 10, 25)]
assert [(z["from"], z["to"], z["bar"], z["pitch"]) for z in spi] == [(0, 3000, 12, 100), (3000, 18000, 12, 150)]
assert [(z["from"], z["to"], z["bar"], z["spacing"]) for z in rng] == [(0, 18000, 20, 2000)]

found = m.runs(lon, t["cageLength"], s)
runs = found[0] if isinstance(found, tuple) else found
ends = sorted({r[1] for r in runs}, reverse=True)
assert ends == [18000.0, 11500.0], runs  # ten lines stop one lap (60 x 25) below 10.00 m
rings = m.ring_positions(rng[0], s["ringDistribution"])
assert rings == [i * 2000.0 for i in range(10)], rings

ds, dl = max(z["bar"] for z in spi), max(z["bar"] for z in lon)
spiral_inside = t["diameter"] - 2 * t["cover"] - 2 * ds
spiral_centre = spiral_inside + ds                 # the centre line's diameter, (inside + bar), as #422 item 2 decided
bar_circle = t["diameter"] - 2 * t["cover"] - 2 * ds - dl   # the bars' centres, as the concept page has it
assert (spiral_centre, bar_circle) == (1038.0, 1001.0)

# the cuts: a new section wherever what is seen changes (answer 3, #310 issuecomment-7690109669)
bounds = sorted({0.0, *[z["to"] for z in lon + spi + rng]} - {t["cageLength"]})
sections = []
for i, a in enumerate(bounds):
    b = bounds[i + 1] if i + 1 < len(bounds) else t["cageLength"]
    mid = (a + b) / 2
    lz = next(z for z in lon if z["from"] <= mid < z["to"])
    sz = next(z for z in spi if z["from"] <= mid < z["to"])
    key = (lz["count"], lz["bar"], sz["bar"], sz["pitch"])
    if not sections or sections[-1]["key"] != key:
        sections.append(dict(key=key, at=mid, count=lz["count"], bar=lz["bar"], sbar=sz["bar"], pitch=sz["pitch"]))
for i, sec in enumerate(sections):
    sec["letter"] = chr(65 + i)
    del sec["key"]
assert [(x["letter"], x["count"], x["pitch"]) for x in sections] == [("A", 20, 100), ("B", 20, 150), ("C", 10, 150)]

levels = sorted({0.0, t["cageLength"], *[z["to"] for z in lon + spi]})
assert levels == [0.0, 3000.0, 10000.0, 18000.0]

# the Excel thumbnail: P1's two spiral rows from the model, then an example P2. An issue names its sheet row, counted
# from 1 with the header on row 1 (PileInput.cs, SheetRow), so P2's zone that ends at 11,000 sits on row 5, and P3, the
# third type, on row 4 of the types table. v2 wrote rows 4 and 3; v3 corrects them.
xl = [[z["type"], int(z["from"]), int(z["to"]), int(z["bar"]), int(z["pitch"])] for z in spi]
xl += [["P2", 0, 2500, 10, 100], ["P2", 2500, 11000, 10, 150]]
z01_row = 2 + next(i for i, r in enumerate(xl) if r[0] == "P2" and r[2] == 11000)
p3_row = 2 + ["P1", "P2", "P3"].index("P3")
assert (z01_row, p3_row) == (5, 4)
assert re.search(r"The row on the sheet, counted from 1", read("modules", "rebarx", "mbi.rebarx.ui", "PileInput.cs"))

data = dict(tables=tables, headers=headers, sizes=sizes, xlSpiral=xl, looks=looks, oxygen=OXYGEN_PIN[:7],
            z01Row=z01_row, p3Row=p3_row, editorLine=editor_line, fieldLine=field_line,
            p1=dict(type=dict(mark=t["mark"], diameter=t["diameter"], cover=t["cover"], cageLength=t["cageLength"],
                              piles=t["piles"]),
                    longitudinal=lon, spiral=spi, ring=rng, runs=ends, rings=rings, levels=levels,
                    sections=sections, spiralCentre=spiral_centre, barCircle=bar_circle))

with open(os.path.join(HERE, "template-v3.html"), encoding="utf-8") as f:
    template = f.read()
assert template.count("/*DATA*/null") == 1
with open(os.path.join(OUT, "v3.html"), "w", encoding="utf-8", newline="\n") as f:
    f.write(template.replace("/*DATA*/null", json.dumps(data, ensure_ascii=False, separators=(",", ":"))))
shutil.copyfile(os.path.join(HERE, "shell.html"), os.path.join(OUT, "index.html"))
print("v1.html and v2.html (unchanged), v3.html, index.html written to", OUT)
