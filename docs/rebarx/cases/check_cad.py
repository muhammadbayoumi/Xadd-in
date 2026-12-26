"""Compare the printed text in PDF, DWG and DXF for the workbooks and the #1928 diameter sweep."""
import argparse
from collections import Counter
import json
from pathlib import Path
import subprocess
import tempfile

from run import HERE, REPO, tables_of


# These inputs already have no sheet to compare (#1456, #1608 and two errors in the units).
# An export failure or a new refusal must never turn a failing comparison into a pass.
KNOWN_REFUSALS = {
    "09-diameter-700": 'The box "details-A"',
    "13-wrong-input": "The cage, 9 mm",
    "18-all-in-metres": "The cage, 9 mm",
    "diameter-600": "The sweep is not 0",
    "diameter-650": 'The box "details-A"',
    "diameter-700": 'The box "details-A"',
}


def inputs():
    cases = sorted(p for p in Path(HERE).glob("[0-9][0-9]-*") if p.is_dir())
    for case in cases:
        yield case.name, tables_of(case / (case.name + ".xlsx"))

    sample = tables_of(Path(HERE) / "01-simple-pile" / "01-simple-pile.xlsx")
    types = sample["RebarX_PileTypes"]
    for diameter in range(600, 2501, 50):
        types["rows"][0][types["headers"].index("Diameter")] = diameter
        yield f"diameter-{diameter}", sample
    # Keep the three originals above and also exercise printable details at the same diameters.
    rings = sample["RebarX_RingZones"]
    rings["rows"][0][rings["headers"].index("Bar")] = 12
    for diameter in (600, 650, 700):
        types["rows"][0][types["headers"].index("Diameter")] = diameter
        yield f"diameter-{diameter}-H12", sample


def check(exe, root):
    sheets = refused = differences = 0
    for name, tables in inputs():
        folder = root / name
        folder.mkdir()
        data = folder / "data.json"
        data.write_text(json.dumps(tables), encoding="utf-8")
        subprocess.run([exe, "check-cad", data, folder], check=True)
        facts = json.loads((folder / "facts.json").read_text(encoding="utf-8"))
        drawings = [s for t in facts["types"] for s in t["sheets"]]
        if not drawings:
            raise ValueError(f"{name} has no sheets")
        for sheet in drawings:
            title = sheet["name"]
            if sheet["refused"]:
                if (name not in KNOWN_REFUSALS or KNOWN_REFUSALS[name] not in sheet["refused"]
                        or title != "P1 - Sheet 2" or (folder / (title + ".pdf")).exists()):
                    raise ValueError(f"{name} {title} failed to export: {sheet['refused']}")
                print(name, title, sheet["refused"], flush=True)
                refused += 1
                continue
            texts = json.loads((folder / (title + ".text.json")).read_text(encoding="utf-8"))
            pdf = Counter(texts["pdf"])
            if not pdf:
                raise ValueError(f"{name} {title} has no PDF text")
            sheets += 1
            for fmt in ("dwg", "dxf"):
                cad = Counter(texts[fmt])
                if cad != pdf:
                    print(name, title, fmt, "missing", pdf - cad, "extra", cad - pdf, flush=True)
                    differences += 1
    print(f"{sheets} sheets compared, {refused} refused, {differences} CAD files with differences")
    return int(not sheets or differences > 0)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--out", type=Path, help="Keep exports under a new directory")
    args = parser.parse_args()
    with tempfile.TemporaryDirectory() as tmp:
        build = Path(tmp) / "build"
        subprocess.run(["dotnet", "build", Path(HERE) / "harness" / "Cases.csproj", "-p:REPO=" + REPO,
                        "--artifacts-path", build, "--disable-build-servers", "-m:1", "-v:q", "-nologo"], check=True)
        root = args.out or Path(tmp) / "exports"
        root.mkdir(parents=True)
        raise SystemExit(check(build / "bin/Cases/debug/Cases.exe", root))
