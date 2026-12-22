"""Plants errors in the builders' inputs and confirms that each one stops them: no page is written.

build.py builds revision 1 (rev-1.html), and build_rev2.py revision 2 (index.html). Both get the dump's plants and a
number typed into their template; build_rev2.py also gets plants in aci.json, the widths measure_aci.py measured from
ACI's drawings.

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

# Each builder, the template it reads beside it, and whether it reads aci.json.
BUILDERS = [("build.py", "page.html", False), ("build_rev2.py", "page_rev2.html", True)]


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


def aci_scan(data: dict, key: str) -> list:
    return next(scan for scan in data["scans"] if scan["key"] == key)["widthsPt"]


def ties_heavier(data: dict) -> None:
    """ACI's drilled pier read with its ties twice as wide: heavier than its bars."""
    ties = aci_scan(data, "fnd150.ties")
    ties[:] = [width * 2 for width in ties]


def drawings_disagree(data: dict) -> None:
    """ACI's column read with its spiral at 0.6 of its width, so that its ratio points to another ISO 128-20 width
    than the drilled pier's."""
    spiral = aci_scan(data, "col201.spiral")
    spiral[:] = [width * 0.6 for width in spiral]


def detail_missing(data: dict) -> None:
    """ACI's circular tie detail read with one heavy crossing, not two."""
    circular = aci_scan(data, "fnd150.circular")
    circular[:] = [width for width in circular if width <= 1] + [max(circular)]


ACI_PLANTS = [ties_heavier, drawings_disagree, detail_missing]


def run(builder: pathlib.Path, dump: pathlib.Path, out: pathlib.Path, aci: pathlib.Path | None) -> tuple[int, str]:
    extra = ["--aci", str(aci)] if aci else []
    done = subprocess.run([sys.executable, "-I", "-B", str(builder), "--dump", str(dump), "--out", str(out), *extra],
                          capture_output=True, text=True, encoding="utf-8")
    return done.returncode, done.stderr.strip()


def main() -> int:
    original = json.loads((HERE / "dump.json").read_text(encoding="utf-8"))
    measured = json.loads((HERE / "aci.json").read_text(encoding="utf-8"))
    failed, planted = [], 0
    with tempfile.TemporaryDirectory() as folder:
        folder = pathlib.Path(folder)
        out = folder / "page.html"

        def judge(label: str, builder: pathlib.Path, dump: pathlib.Path, aci: pathlib.Path | None,
                  needs: str = "no page written") -> None:
            nonlocal planted
            planted += 1
            code, said = run(builder, dump, out, aci)
            stopped = code != 0 and not out.exists() and needs in said
            print(f"{label}: {'stopped' if stopped else 'NOT STOPPED'}: {said.splitlines()[-1] if said else ''}")
            if not stopped:
                failed.append(label)
            out.unlink(missing_ok=True)

        for name, template_name, reads_aci in BUILDERS:
            builder = HERE / name
            aci = HERE / "aci.json" if reads_aci else None
            code, said = run(builder, HERE / "dump.json", out, aci)
            if code != 0 or not out.exists():
                print(f"{name}: the unplanted build fails, so no plant can be judged: {said}")
                return 1
            print(f"{name}, unplanted: builds ({said.splitlines()[-1]})")
            out.unlink()

            for plant in DUMP_PLANTS:
                data = json.loads(json.dumps(original))
                plant(data)
                dump = folder / f"{plant.__name__}.json"
                dump.write_text(json.dumps(data), encoding="utf-8")
                judge(f"{name}, {plant.__name__}", builder, dump, aci)
            if reads_aci:
                for plant in ACI_PLANTS:
                    data = json.loads(json.dumps(measured))
                    plant(data)
                    planted_aci = folder / f"{plant.__name__}.json"
                    planted_aci.write_text(json.dumps(data), encoding="utf-8")
                    judge(f"{name}, {plant.__name__}", builder, HERE / "dump.json", planted_aci)

            # A number typed into the template, tied to nothing the model gave.
            copy = folder / f"typed-{builder.stem}"
            copy.mkdir()
            for each in (name, "overlap.js"):
                shutil.copy(HERE / each, copy / each)
            template = (HERE / template_name).read_text(encoding="utf-8")
            marker = "{{OPTIONS}}"
            if template.count(marker) != 1:
                print(f"{template_name}'s {marker} is not where planted.py expects it")
                return 1
            (copy / template_name).write_text(template.replace(marker, "<p>The spiral prints 0.35 mm.</p>" + marker),
                                              encoding="utf-8", newline="\n")
            judge(f"{name}, typed_number", copy / name, HERE / "dump.json", aci, "nothing tying it to the model")

    if failed:
        print(f"{len(failed)} planted errors were not stopped: {', '.join(failed)}")
        return 1
    print(f"every planted error stopped the build ({planted} plants)")
    return 0


if __name__ == "__main__":
    sys.exit(main())
