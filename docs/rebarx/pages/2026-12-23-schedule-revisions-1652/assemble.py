"""Makes build.py from #1560's page builder (its machinery and its build and main) and part1652.py, and copies the
template, with a caption style for the drawings, and the layout check beside it."""
import pathlib
import shutil

REPO = pathlib.Path(__file__).resolve().parents[4]
SRC = REPO / "docs/rebarx/pages/2026-12-23-legend-forms-1560"
OUT = pathlib.Path(__file__).resolve().parent

DOC = '''"""#1652's question: how a revised schedule marks its changed lines.

    python -P build.py --model model.json --work . --out index.html > question.json

model.json is measure.py's, from the product's own schedules of one pile in four issues. The machinery is #1560's page's (docs/rebarx/pages/2026-12-23-legend-forms-1560/build.py), and every number
shown is checked.
"""
'''

lines = (SRC / "build.py").read_text(encoding="utf-8").splitlines(keepends=True)
start = next(i for i, s in enumerate(lines) if s.startswith("from __future__ import annotations"))
q = next(i for i, s in enumerate(lines) if s.startswith("# ---- QUESTION"))
b = next(i for i, s in enumerate(lines) if s.startswith("def build("))
machinery = "".join(lines[start:q]).rstrip("\n") + "\n"
assert "def for_the_question" in machinery and "WORDS = {" not in machinery
tail = "\n\n" + "".join(lines[b:])
part = (OUT / "part1652.py").read_text(encoding="utf-8")
(OUT / "build.py").write_text(DOC + "\n" + machinery + part + "\n" + tail, encoding="utf-8", newline="\n")

page = (SRC / "page.html").read_text(encoding="utf-8")
style = ".shots{display:flex;flex-wrap:wrap;gap:14px;align-items:flex-start;margin:10px 0}.shots figure{margin:0;padding:8px;background:#fff;color:#16202a;max-width:100%}.shots img{display:block;max-width:100%;height:auto}.shots figcaption{color:#56626e}table.grid{font-size:13px}table.grid td,table.grid th{padding:3px 6px;border-bottom:1px solid #d9dde3;text-align:start}p.cap{margin:10px 0 0;font-weight:600}"
assert "table.views{" in page and "table.grid{" not in page
import re
page = re.sub(r'(<meta name="claude:search" content=")[^"]*', r"\1A decision page for a bored pile bar schedule: how the lines a revision changed are marked, where the last issue's rows are kept, and when a schedule counts as issued. Two questions, five options, on real schedules of one pile. In Arabic, right to left.", page)
page = page.replace("table.views{", style + "table.views{", 1)
(OUT / "page.html").write_text(page, encoding="utf-8", newline="\n")
shutil.copyfile(SRC / "overlap.js", OUT / "overlap.js")
print("assembled", sum(1 for _ in (OUT / "build.py").open(encoding="utf-8")), "lines")
