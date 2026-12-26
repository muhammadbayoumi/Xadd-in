# How long a text a custom document property keeps through Excel's own save. Run: python -X utf8 property.py <an empty folder>
# It starts an Excel of its own, and ends that one only.
import subprocess, sys, os
from openpyxl import Workbook, load_workbook
from openpyxl.packaging.custom import StringProperty

f = os.path.abspath(os.path.join(sys.argv[1], "property.xlsx"))
texts = {f"T{n}": ("P1>P9: Diameter, Pitch; " * (n // 24 + 1))[:n] for n in (200, 255, 256, 1000, 8000)}
texts["Arabic"] = "خازوق"
book = Workbook()
for name, text in texts.items(): book.custom_doc_props.append(StringProperty(name=name, value=text))
book.save(f)
script = f"""$x = New-Object -ComObject Excel.Application
try {{ $x.DisplayAlerts = $false; $b = $x.Workbooks.Open('{f}'); $b.Worksheets.Item(1).Range('B2').Value2 = 5; $b.Save(); $b.Close($false) }}
finally {{ $x.Quit(); [void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($x) }}"""
r = subprocess.run(["powershell", "-NoProfile", "-Command", script], capture_output=True, text=True, timeout=90)
print(r.stderr.strip()[:300])
book = load_workbook(f)
print("B2:", book.active["B2"].value)
kept = {p.name: p.value for p in book.custom_doc_props.props}
for name, text in texts.items(): print(name, "kept whole" if kept.get(name) == text else f"changed: {len(kept.get(name) or '')} characters")
