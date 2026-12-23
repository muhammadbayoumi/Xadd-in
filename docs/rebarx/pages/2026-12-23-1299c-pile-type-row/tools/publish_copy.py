"""The page as it is published: the same page, its pictures under short names, so the publish calls stay small.

Usage: python -I -X utf8 publish_copy.py <built page folder> <publish folder>
Writes <publish folder>/index.html, i/NNN.png and names.csv (short name, the name in the repo's page). Fails if a picture
the page shows is missing, if a picture is left over, or if anything but the pictures' names differs.
"""
import csv
import pathlib
import re
import shutil
import sys

src, dst = (pathlib.Path(p) for p in sys.argv[1:3])
page = (src / "index.html").read_text(encoding="utf-8")
names = list(dict.fromkeys(re.findall(r'(?:src|href)="img/([^"]+)"', page)))
on_disk = {p.name for p in (src / "img").iterdir()}
if set(names) != on_disk:
    sys.exit("pictures: missing %s, left over %s" % (sorted(set(names) - on_disk)[:5], sorted(on_disk - set(names))[:5]))
short = {n: "%03d%s" % (i, pathlib.Path(n).suffix) for i, n in enumerate(names, 1)}
out = re.sub(r'((?:src|href)=")img/([^"]+)"', lambda m: '%si/%s"' % (m.group(1), short[m.group(2)]), page)
back = re.sub(r'((?:src|href)=")i/([^"]+)"', lambda m: '%simg/%s"' % (m.group(1), names[int(m.group(2)[:3]) - 1]), out)
if back != page or 'img/' in re.sub(r"<style>.*?</style>", "", out, flags=re.S).split("<script>")[0].replace("i/", ""):
    if back != page:
        sys.exit("the published page differs from the built one in more than its pictures' names")
if dst.exists():
    shutil.rmtree(dst)
(dst / "i").mkdir(parents=True)
for n in names:
    shutil.copyfile(src / "img" / n, dst / "i" / short[n])
(dst / "index.html").write_text(out, encoding="utf-8", newline="\n")
with (dst / "names.csv").open("w", encoding="utf-8", newline="") as f:
    w = csv.writer(f)
    w.writerow(["published", "name"])
    w.writerows((short[n], n) for n in names)
total = sum(p.stat().st_size for p in dst.rglob("*") if p.is_file())
print("%d pictures, %.1f MB in all, the largest %.0f KB" % (len(names), total / 1e6, max((dst / "i" / s).stat().st_size for s in short.values()) / 1e3))
