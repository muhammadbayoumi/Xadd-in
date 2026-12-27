"""The page of #2176's options. Every picture and every number is read from the four PDFs that RebarX printed with trial.patch.
usage: python -X utf8 build.py <folder of A.pdf B.pdf C.pdf L.pdf>"""
import os, re, sys
import pymupdf
HERE = os.path.dirname(os.path.abspath(__file__)); SRC = sys.argv[1]
page = {f: pymupdf.open(os.path.join(SRC, f + ".pdf"))[0] for f in "ABCL"}
def cut(f, name, box, dpi):
    r = page[f].rect
    page[f].get_pixmap(dpi=dpi, clip=pymupdf.Rect(box[0]*r.width, box[1]*r.height, box[2]*r.width, box[3]*r.height)).save(os.path.join(HERE, "img", name))
lists = (.806, .08, .991, .52)
for f, n in (("B", "extra-column.png"), ("A", "left-out-column.png"), ("C", "small-column.png")): cut(f, n, lists, 105)
cut("L", "extra-sheet.png", (0, 0, 1, 1), 46)
text = {f: p.get_text() for f, p in page.items()}
shown = {f: text[f].count("PRJ-") for f in "ABC"}
total = shown["C"] + 1                                      # and the one drawing with no PRJ number
rest = {f: int(re.search(r"AND (\d+) MORE DOCUMENTS", text[f]).group(1)) for f in "AB"}
def caps(f):
    s = [x["size"] for b in page[f].get_text("dict")["blocks"] if b["type"] == 0 for l in b["lines"] for x in l["spans"] if x["text"].startswith("CUT LENGTHS")]
    return round(s[0] * 25.4 / 72 * .7, 2)
assert shown["A"] == shown["B"] and all(shown[f] + rest[f] == total for f in "AB") and "SEE SHEET 5" in text["B"] and "5 OF 5" in text["L"]
assert text["L"].count("PRJ-") == shown["B"] + shown["C"]   # the extra sheet holds the whole list
v = dict(total=total, shown=shown["A"], rest=rest["A"], cap=caps("B"), small=caps("C"))
html = open(os.path.join(HERE, "page.html"), encoding="utf-8").read()
for k, x in v.items(): html = html.replace("{{" + k + "}}", str(x))
assert "{{" not in html
open(os.path.join(HERE, "index.html"), "w", encoding="utf-8", newline="\n").write(html); print(v)
