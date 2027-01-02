"""Write the trial's files for sample cases: python -X utf8 run.py <Trial.exe> <out folder> [case ...]"""
import json
from pathlib import Path
import subprocess
import sys

CASES = Path(__file__).resolve().parents[4] / "rebarx" / "cases"
sys.path.insert(0, str(CASES))
from run import tables_of  # noqa: E402

exe, out = sys.argv[1], Path(sys.argv[2]).resolve()
names = sys.argv[3:] or [p.name for p in sorted(CASES.glob("[0-9][0-9]-*"))]
jobs = []
for name in names:
    (out / name).mkdir(parents=True, exist_ok=True)
    tables = out / name / "tables.json"
    tables.write_text(json.dumps(tables_of(CASES / name / (name + ".xlsx"))), encoding="utf-8")
    jobs.append((name, tables))
while jobs:
    batch, jobs = jobs[:4], jobs[4:]
    running = [(n, subprocess.Popen([exe, "write", str(t), str(out / n)], stdout=subprocess.PIPE, stderr=subprocess.STDOUT)) for n, t in batch]
    for name, run in running:
        text = run.communicate(timeout=300)[0].decode("utf-8", "replace").strip()
        print(name, "ok" if run.returncode == 0 else "FAILED", text.splitlines()[0:4] if run.returncode else "")
