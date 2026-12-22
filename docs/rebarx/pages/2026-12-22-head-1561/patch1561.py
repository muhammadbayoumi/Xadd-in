"""#1561's option, made on an exported copy of main (36195a5f) that already carries patch2020.py, never on the
repository: every spiral and ring zone that starts at the pile head (From = 0) starts 75 mm below it instead, as a user
who typed 75 would have it (ACI MNL-66(20), FND-150 item 9: the first transverse bar not less than 75 mm below the top).
Only the case harness's inputs change; RebarX's code is main's.

    python patch1561.py <copy>
"""
import pathlib
import re
import sys

root = pathlib.Path(sys.argv[1])
path = root / "docs/rebarx/pages/2026-12-22-pile-case-studies/harness/Program.cs"
text = path.read_text(encoding="utf-8-sig")
rows = re.compile(r'(new (?:SpiralZoneRow|RingZoneRow)\(\d+, "[^"]+", )0,')
found = len(rows.findall(text))
if found == 0:
    sys.exit("no zone starts at the pile head")
path.write_text(rows.sub(r"\g<1>75,", text), encoding="utf-8")
print(f"{found} zones now start 75 mm below the head")
