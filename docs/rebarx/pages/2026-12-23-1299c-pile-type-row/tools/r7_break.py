"""Breaks the row's part in the page's legend line one way, for a break run (1299c, round 7: #1630's contract, #1596).

Usage: python -I r7_break.py <file> <M1..M4>
M1 to M3 change platform/mbi.platform/Window/ChoiceRow.cs, M4 modules/rebarx/mbi.rebarx.ui/RebarXContent.cs.
Each break replaces one text that occurs exactly once, and prints what it did; it fails if the text is not there once.
"""
import sys

BREAKS = {
    "M1": ("the legend never told of a new line",
           "KindsChanged?.Invoke(this, EventArgs.Empty);",
           "if (_line.Count < 0) KindsChanged?.Invoke(this, EventArgs.Empty);"),
    "M2": ("an inherited part with no value named in the legend",
           "inherited = _line.Any(r => r.Value.Length > 0 && KindOf(r.Kind) == ValueKind.Inherited);",
           "inherited = _line.Any(r => KindOf(r.Kind) == ValueKind.Inherited);"),
    "M3": ("a typed value named as derived",
           "derived = _line.Any(r => r.Value.Length > 0 && KindOf(r.Kind) == ValueKind.Derived);",
           "derived = _line.Any(r => r.Value.Length > 0 && KindOf(r.Kind) != ValueKind.Inherited);"),
    "M4": ("Cage's legend made without the row",
           "return new Control[] { made, views[0].MakeLegend(views, row), row };",
           "return new Control[] { made, views[0].MakeLegend(views), row };"),
}

path, name = sys.argv[1], sys.argv[2]
what, old, new = BREAKS[name]
text = open(path, "rb").read().decode("utf-8")
n = text.count(old)
if n != 1:
    sys.exit("%s: the text to break occurs %d times, not once" % (name, n))
open(path, "wb").write(text.replace(old, new).encode("utf-8"))
print("%s made: %s" % (name, what))
