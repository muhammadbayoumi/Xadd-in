# Whether an open question kept in a file property lives through our own writer and Excel's own save, on net48 and net8.0.
# Run: python -X utf8 property.py <an empty folder> <the repository>. It starts an Excel of its own, and ends that one only.
import glob, os, shutil, subprocess, sys

W, R = os.path.abspath(sys.argv[1]), sys.argv[2]
here = os.path.dirname(os.path.abspath(__file__))
for name in ("XlsxRead.cs", "XlsxWrite.cs", "property.cs"): shutil.copy(os.path.join(here, name), W)
shutil.copy(os.path.join(here, "proto.csproj.txt"), os.path.join(W, "property.csproj"))
built = subprocess.run(["dotnet", "build", os.path.join(W, "property.csproj"), "-v", "q", "-nologo"], capture_output=True, text=True, encoding="utf-8", errors="replace")
if built.returncode: sys.exit(built.stdout[-1500:])
case = glob.glob(R + "/docs/rebarx/cases/01-*/*.xlsx")[0]
runs = {"net48": [W + "/bin/Debug/net48/property.exe"], "net8.0": ["dotnet", W + "/bin/Debug/net8.0/property.dll"]}
bad = 0


def run(framework, *args):
    global bad
    r = subprocess.run(runs[framework] + list(args), capture_output=True, text=True, encoding="utf-8", errors="replace")
    bad += r.returncode != 0
    print(framework, r.stdout.strip(), r.stderr.strip()[:300])


files = {f: os.path.join(W, f"question-{f}.xlsx") for f in runs}
for f, path in files.items(): run(f, "write", case, path)
steps = "; ".join(f"$b = $x.Workbooks.Open('{p}'); $b.Worksheets.Item(1).Range('Z90').Value2 = 5; $b.Save(); $b.Close($false)" for p in files.values())
script = f"$x = New-Object -ComObject Excel.Application; try {{ $x.DisplayAlerts = $false; {steps} }} finally {{ $x.Quit(); [void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($x) }}"
r = subprocess.run(["powershell", "-NoProfile", "-Command", script], capture_output=True, text=True, timeout=100)
if r.stderr.strip(): sys.exit(r.stderr[:600])
print("saved by Excel")
for f, path in files.items():
    for reader in runs: run(reader, "read", case, path)
print("ALL WHOLE" if not bad else f"{bad} FAILED")
