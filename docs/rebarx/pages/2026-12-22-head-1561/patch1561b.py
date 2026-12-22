"""#1561's option B, made on the copy that carries patch2020.py and patch1561.py, never on the repository: Z-01 lets the
spiral's and the rings' zones begin 75 mm below the pile head (ACI MNL-66(20), FND-150 item 9), so the run shows where
the first turn and the first ring land when RebarX keeps them 75 mm below the head. The longitudinal bars still cover
from the head.

    python patch1561b.py <copy>
"""
import pathlib
import sys

path = pathlib.Path(sys.argv[1]) / "modules/rebarx/mbi.rebarx.core/PileScheduleBuilder.cs"
text = path.read_text(encoding="utf-8-sig")
old = "double cage = type.Row.CageLength;\n            double cursor = 0;"
new = "double cage = type.Row.CageLength;\n            double cursor = role == BarRole.Longitudinal ? 0 : 75;"
text = text.replace("\r\n", "\n")
if text.count(old) != 1:
    sys.exit(f"Z-01's cursor is found {text.count(old)} times, not once")
path.write_text(text.replace(old, new), encoding="utf-8")
print("Z-01 lets spiral and ring zones begin 75 mm below the head")
