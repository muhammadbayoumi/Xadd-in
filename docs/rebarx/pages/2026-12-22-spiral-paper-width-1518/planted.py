"""Plants errors in build.py's inputs and confirms that each one stops it: no page is written.

Run from anywhere: python -I -B planted.py. It changes nothing in this folder; every planted copy lives in a
temporary folder that is deleted afterwards.
"""
from __future__ import annotations

import json
import pathlib
import shutil
import subprocess
import sys
import tempfile

HERE = pathlib.Path(__file__).resolve().parent
SPIRAL = "drawing.spiral"


def sheet(data: dict, key: str) -> dict:
    return next(s for s in data["sheets"] if s["key"] == key)


def viewport(data: dict, key: str, vid: str) -> dict:
    return next(v for v in sheet(data, key)["viewports"] if v["id"] == vid)


def thicker_rule(data: dict) -> None:
    """The palette's thick weight is no longer what the writers print."""
    data["thickMm"] = 0.6


def nearest(data: dict, mm: float) -> int:
    """The standard lineweight nearest a width, as SheetCad picks it, so a plant changes one rule at a time."""
    return sorted(data["cadLineWeights"], key=lambda w: (abs(w - mm * 100), w))[0]


def wider_elevation(data: dict) -> None:
    """The elevation draws its helix a tenth wider than the bar at the sheet's scale, front and back alike."""
    for s in viewport(data, "p1", "elevation")["spiral"]:
        s["ownMm"] *= 1.1
        s["ownCad"] = nearest(data, s["ownMm"])


def wider_detail(data: dict) -> None:
    """The spiral detail draws its back half as wide as its front half."""
    for v in sheet(data, "p1")["viewports"]:
        if v["id"].startswith("details-"):
            front = next((s for s in v["spiral"] if s["kind"] == "Solid"), None)
            if front is None:
                continue
            for s in v["spiral"]:
                if s["kind"] == "Dashed":
                    s["ownMm"], s["ownCad"] = front["ownMm"], front["ownCad"]


def thinner_sheet_view(data: dict) -> None:
    """The window's sheet view prints one spiral line at 0.35 mm."""
    line = next(s for s in viewport(data, "p1", "elevation")["sheetView"] if s["role"] == SPIRAL)
    line["widthMm"] = 0.35


def thinner_dwg(data: dict) -> None:
    """The DWG file holds one spiral entity at lineweight 35."""
    viewport(data, "p1", "elevation")["dwg"][0]["weight"] = 35


def thinner_dxf_elsewhere(data: dict) -> None:
    """A sheet the page does not draw, a capped D1500 pile with H8 spirals, holds one spiral entity at 35 in its DXF."""
    viewport(data, "d1500-cap-h8", "elevation")["dxf"][0]["weight"] = 35


DUMP_PLANTS = [thicker_rule, wider_elevation, wider_detail, thinner_sheet_view, thinner_dwg, thinner_dxf_elsewhere]


def run(builder: pathlib.Path, dump: pathlib.Path, out: pathlib.Path) -> tuple[int, str]:
    done = subprocess.run([sys.executable, "-I", "-B", str(builder), "--dump", str(dump), "--out", str(out)],
                          capture_output=True, text=True, encoding="utf-8")
    return done.returncode, done.stderr.strip()


def main() -> int:
    original = json.loads((HERE / "dump.json").read_text(encoding="utf-8"))
    failed = []
    with tempfile.TemporaryDirectory() as folder:
        folder = pathlib.Path(folder)
        out = folder / "page.html"

        code, said = run(HERE / "build.py", HERE / "dump.json", out)
        if code != 0 or not out.exists():
            print(f"the unplanted build fails, so no plant can be judged: {said}")
            return 1
        print(f"unplanted: builds ({said.splitlines()[-1]})")
        out.unlink()

        for plant in DUMP_PLANTS:
            data = json.loads(json.dumps(original))
            plant(data)
            dump = folder / f"{plant.__name__}.json"
            dump.write_text(json.dumps(data), encoding="utf-8")
            code, said = run(HERE / "build.py", dump, out)
            stopped = code != 0 and not out.exists() and "no page written" in said
            print(f"{plant.__name__}: {'stopped' if stopped else 'NOT STOPPED'}: {said.splitlines()[-1] if said else ''}")
            if not stopped:
                failed.append(plant.__name__)
            out.unlink(missing_ok=True)

        # A number typed into the page, tied to nothing the model gave.
        copy = folder / "typed"
        copy.mkdir()
        for name in ("build.py", "overlap.js"):
            shutil.copy(HERE / name, copy / name)
        template = (HERE / "page.html").read_text(encoding="utf-8")
        marker = "{{OPTIONS}}"
        if template.count(marker) != 1:
            print("the template's {{OPTIONS}} is not where planted.py expects it")
            return 1
        (copy / "page.html").write_text(template.replace(marker, "<p>The spiral prints 0.35 mm.</p>" + marker),
                                        encoding="utf-8", newline="\n")
        code, said = run(copy / "build.py", HERE / "dump.json", out)
        stopped = code != 0 and not out.exists() and "nothing tying it to the model" in said
        print(f"typed_number: {'stopped' if stopped else 'NOT STOPPED'}: {said.splitlines()[-1] if said else ''}")
        if not stopped:
            failed.append("typed_number")

    if failed:
        print(f"{len(failed)} planted errors were not stopped: {', '.join(failed)}")
        return 1
    print(f"every planted error stopped the build ({len(DUMP_PLANTS) + 1} plants)")
    return 0


if __name__ == "__main__":
    sys.exit(main())
