"""The page of #1215's last question. The picture and every number are read from what RebarX printed with trial.patch for case 01.
usage: python -X utf8 build.py <folder of off/blank/lap .pdf and .md>"""
import os, sys
import pymupdf
HERE = os.path.dirname(os.path.abspath(__file__)); SRC = sys.argv[1]
def bars(name):
    rows = [[c.strip() for c in l.strip().strip("|").split("|")] for l in open(os.path.join(SRC, name + ".md"), encoding="utf-8") if l.startswith("| P1 | P1-")]
    return [dict(mark=r[1], size=r[2], piles=int(r[3]), each=int(r[4]), length=int(r[6]), shape=r[7], a=r[8], kg=float(r[11])) for r in rows]
off, on, lap = bars("off"), bars("blank"), bars("lap")
def cap(rows):                                              # what the option adds: the pile's own bars stay, last in their kind
    own = [(b["size"], b["length"], b["each"]) for b in off]
    added = list(rows)
    for k in own:
        added.remove([b for b in added if (b["size"], b["length"], b["each"]) == k][-1])
    return added
a, b = cap(on), cap(lap)
page = pymupdf.open(os.path.join(SRC, "blank.pdf"))[0]; r = page.rect; text = page.get_text().split()
page.get_pixmap(dpi=170, clip=pymupdf.Rect(.328 * r.width, .185 * r.height, .505 * r.width, .398 * r.height)).save(os.path.join(HERE, "img", "head.png"))
def of(rows):
    spiral = [x for x in rows if x["shape"] == "77"]; rings = [x for x in rows if x["shape"] == "75"]
    assert len(spiral) == 2 and len(rings) == 1 and len(rows) == 3
    return sum(x["each"] for x in spiral), f'{spiral[-1]["length"]:,}', sum(x["each"] for x in rings), round(sum(x["kg"] for x in rows) / 4, 1)
(na, la, ring, ka), (nb, lb, ring_b, kb) = of(a), of(b)
assert ring == ring_b == 1 and "1000" in text and "576" in text and "75" in pymupdf.open(os.path.join(SRC, "off.pdf"))[0].get_text().split()
v = dict(first=75, rise="1,000", lap=576, na=na, la=la, nb=nb, lb=lb, ring="واحدة", ka=ka, kb=kb)
html = open(os.path.join(HERE, "page.html"), encoding="utf-8").read()
for k, x in v.items(): html = html.replace("{{" + k + "}}", str(x))
assert "{{" not in html
open(os.path.join(HERE, "index.html"), "w", encoding="utf-8", newline="\n").write(html); print(v)
