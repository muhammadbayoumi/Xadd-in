"""Compares two captures picture by picture: which pictures differ, by how many pixels, and how the markers' words differ.
Usage: python -I cap_compare.py <capture A> <capture B>"""
import sys, pathlib, difflib
from PIL import Image, ImageChops
sys.stdout.reconfigure(encoding="utf-8")
a, b = pathlib.Path(sys.argv[1]), pathlib.Path(sys.argv[2])
names_a = sorted(p.name for p in a.glob("*.png"))
names_b = sorted(p.name for p in b.glob("*.png"))
print("pictures: %d and %d; only in A %s; only in B %s" % (len(names_a), len(names_b),
      sorted(set(names_a) - set(names_b))[:5], sorted(set(names_b) - set(names_a))[:5]))
same, differ = 0, []
for n in sorted(set(names_a) & set(names_b)):
    ia, ib = Image.open(a / n).convert("RGB"), Image.open(b / n).convert("RGB")
    if ia.size != ib.size:
        differ.append((n, "size %s vs %s" % (ia.size, ib.size)))
        continue
    box = ImageChops.difference(ia, ib).getbbox()
    if box is None:
        same += 1
    else:
        diff = ImageChops.difference(ia, ib).convert("L")
        count = sum(diff.histogram()[1:])
        differ.append((n, "%d px in %s" % (count, box)))
print("same %d, differ %d" % (same, len(differ)))
for n, why in differ[:40]:
    print("  %s: %s" % (n, why))
for f in ("markers.md", "capture.json"):
    ta = (a / f).read_text(encoding="utf-8").splitlines() if (a / f).exists() else []
    tb = (b / f).read_text(encoding="utf-8").splitlines() if (b / f).exists() else []
    d = [l for l in difflib.unified_diff(ta, tb, lineterm="", n=0) if not l.startswith(("---", "+++", "@@"))]
    print("%s: %d lines differ" % (f, len(d)))
    for l in d[:30]:
        print("  " + l[:220])
