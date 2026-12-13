"""Build the offline study with Python 3.10+. No packages, server or remote services needed."""
from pathlib import Path
import sys

root = Path(__file__).resolve().parent
page = (root / "page.template").read_text(encoding="utf-8")
for name in ("model", "section", "app"):
    marker = "/* " + name.upper() + " */"
    assert page.count(marker) == 1
    code = (root / (name + ".js")).read_text(encoding="utf-8")
    assert "</script" not in code.lower()
    page = page.replace(marker, code)
target = root / "index.html"
if "--check" in sys.argv:
    if target.read_text(encoding="utf-8") != page:
        raise SystemExit("Regenerate index.html with python build.py")
else:
    target.write_text(page, encoding="utf-8", newline="\n")
print("Verified" if "--check" in sys.argv else "Built", target.name)
