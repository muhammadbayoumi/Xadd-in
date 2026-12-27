"""The page of #1670's choices. Every picture is cut from the PDFs RebarX printed with trial.patch, and every number is read from them or
from the sweeps' tables (probe/Program.cs).
usage: python -X utf8 build.py <folder holding p6T, p6A, p6B, p6D and sizes-main.csv, sizes-A.csv, sizes-B.csv>"""
import csv, os, re, sys
import pymupdf
HERE = os.path.dirname(os.path.abspath(__file__)); SRC = sys.argv[1]; K = 72 / 25.4
def page(d, name, sheet): return pymupdf.open(os.path.join(SRC, "p6" + d, f"{name} s{sheet}.pdf"))[0]
def cut(p, name, box, dpi):                                 # box: mm of paper from the sheet's top left
    p.get_pixmap(dpi=dpi, clip=pymupdf.Rect(*[v * K for v in box])).save(os.path.join(HERE, "img", name))
BIG, FULL, NOW, SMALL = "3000-3-spirals-1-1500-18000", "3000-5-bars-2-1500-18000", "2400-3-spirals-1-1500-18000", "1200-3-spirals-1-1500-18000"
middle, room = (250, 10, 681, 586), (10, 10, 681, 586)
cut(page("T", NOW, 2), "today-2400.png", middle, 62)
cut(page("A", BIG, 2), "a-3000.png", middle, 62)
cut(page("B", BIG, 2), "b-3000-sheet2.png", middle, 62)
cut(page("B", BIG, 3), "b-3000-sheet3.png", room, 52)
cut(page("A", FULL, 3), "a-crowded.png", room, 52)
cut(page("B", FULL, 3), "b-crowded.png", room, 52)
cut(page("T", SMALL, 2), "today-1200.png", middle, 62)
cut(page("D", SMALL, 2), "d-1200.png", middle, 62)
# The same corner of section A at both scales, both cut at the same paper size: 70 by 45 mm from the circle's right edge.
def corner(d, name, sheet, out):
    p = page(d, name, sheet); t = [r for r in p.search_for("(01)") if r.x0 / K > 100]
    s = min(t, key=lambda r: r.y0 + (r.x0 / 100)); cut(p, out, (s.x0 / K - 48, s.y0 / K - 26, s.x0 / K + 30, s.y0 / K + 24), 110)
corner("A", FULL, 3, "a-close.png"); corner("B", FULL, 3, "b-close.png")
def scale(p, title="SECTION A"):                            # the scale printed under a section's title
    w = p.get_text("words"); i = next(k for k, x in enumerate(w) if x[4].startswith("A–A")); near = [x for x in w if re.fullmatch(r"1:\d+", x[4]) and abs(x[0] - w[i][0]) < 25 * K and 0 < x[1] - w[i][1] < 12 * K]
    return near[0][4]
v = dict(now=scale(page("T", NOW, 2)), a=scale(page("A", BIG, 2)), b=scale(page("B", BIG, 3)), small=scale(page("D", SMALL, 2)))
assert v["a"] == scale(page("A", FULL, 3)) == "1:25" and v["b"] == scale(page("B", FULL, 3)) == v["now"] == "1:20"
assert v["small"] == scale(page("T", SMALL, 2)) == "1:10"
sheets = lambda p: re.search(r"\d OF (\d)", p.get_text()).group(1)
v["asheets"], v["bsheets"] = sheets(page("A", BIG, 2)), sheets(page("B", BIG, 2))
v["amm"], v["bmm"] = 3000 // int(v["a"][2:]), 3000 // int(v["b"][2:])
v["abar"], v["bbar"] = f'{25 / int(v["a"][2:]):.2f}', f'{25 / int(v["b"][2:]):.2f}'
titles = lambda p: sorted(re.findall(r"(?:SPIRAL|RING) [\d, –]+\d", p.get_text()))
assert titles(page("A", BIG, 2)) == titles(page("B", BIG, 3)) and titles(page("A", BIG, 2)) and not titles(page("T", NOW, 2)) and not titles(page("T", SMALL, 2))
v["found"] = len(titles(page("D", SMALL, 2)))
# The sweeps.
rows = {k: list(csv.DictReader(open(os.path.join(SRC, f"sizes-{k}.csv"), encoding="utf-8-sig"))) for k in ("main", "A", "B")}
key = lambda r: tuple(r[c] for c in ("kind", "n", "cuts", "sizes", "cap", "cage", "D"))
no = lambda r, s: r[s].startswith("REFUSED"); main = rows["main"]
two, three = [r for r in main if no(r, "two")], [r for r in main if no(r, "three")]
assert {r["cuts"] for r in two} == {"3"} and {r["cuts"] for r in three} == {"4", "5", "6"}
v["two"], v["three"] = min(int(r["D"]) for r in two), min(int(r["D"]) for r in three)
assert all(no(r, "two") == (int(r["D"]) >= v["two"]) for r in main if r["cuts"] == "3")          # whatever the cap, the cage and the bars
assert all(no(r, "three") == (int(r["D"]) >= v["three"]) for r in main if int(r["cuts"]) > 3)
def tall(r): m = re.search(r"need ([\d.]+) mm down.* has ([\d.]+)", r["two"]); return float(m[1]) - float(m[2])
def wide(r): return 2 * (10 - float(re.search(r"\((-?[\d.]+),", r["three"])[1]))
v["tall0"], v["tall1"] = (f'{max(tall(r) for r in two if int(r["D"]) == d):.0f}' for d in (v["two"], 3000))
v["wide0"], v["wide1"] = (f'{max(wide(r) for r in three if int(r["D"]) == d):.0f}' for d in (v["three"], 3000))
v["swept"], v["refused"] = len(main), len(two) + len(three)
old = {key(r): r for r in main}
for k in "AB":
    assert not any(no(r, s) for r in rows[k] for s in ("two", "three")), k                          # nothing refused to 3000
    for r in rows[k]:
        o = old[key(r)]
        if not no(o, "two") and not no(o, "three"): assert (r["two"], r["three"]) == (o["two"], o["three"]), key(r)
    assert not any("NO details" in r["two"] for r in rows[k] if no(old[key(r)], "two") or no(old[key(r)], "three")), k
v["bare"] = sum("NO details" in r["two"] for r in main)
html = open(os.path.join(HERE, "page.html"), encoding="utf-8").read()
for k, x in v.items(): html = html.replace("{{" + k + "}}", str(x))
assert "{{" not in html, re.findall(r"{{\w+}}", html)
open(os.path.join(HERE, "index.html"), "w", encoding="utf-8", newline="\n").write(html); print(v)
