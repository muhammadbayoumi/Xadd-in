"""Make #1513's case harness build its sheets to BS 8666:2020, the default the owner chose for a new project (#1555).

The harness (docs/rebarx/pages/2026-12-22-pile-case-studies/harness/Program.cs) was written before #1602 and passes
BS 8666:2005 to every case. This changes that one argument in an exported copy of main, given as the only argument:

    python -P patch2020.py <exported main>
"""
import pathlib
import sys

root = pathlib.Path(sys.argv[1])
path = root / "docs/rebarx/pages/2026-12-22-pile-case-studies/harness/Program.cs"
old = "BarShapeReference.Bs8666Of2005, keyPlan"
new = "BarShapeReference.Bs8666Of2020, keyPlan"
text = path.read_text(encoding="utf-8-sig")
if text.count(old) != 1:
    sys.exit(f"{path.name}: the text to change is found {text.count(old)} times, not once")
path.write_text(text.replace(old, new), encoding="utf-8")
print("patched", path.name)
