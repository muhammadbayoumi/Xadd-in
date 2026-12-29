"""Does the paper change with the screen's palette? Exports every pile's Sheet 2 with DrawingPalettes.cs as it is, twice, and with other values, and compares.

usage: python -X utf8 print_check.py <work folder>          DrawingPalettes.cs is put back at the end.
"""
import glob
import json
import os
import re
import subprocess
import sys

from scenes import HERE, REPO, WIDTH, room

PALETTES = os.path.join(REPO, "platform", "mbi.platform", "Drawing", "DrawingPalettes.cs")


def undated(name, data):
    """A DXF without the four dates it was made and saved at, in its header. Any other file as it is."""
    if not name.endswith(".dxf"):
        return data
    data, found = re.subn(rb"(\$TDU?(?:CREATE|UPDATE)\r?\n *40\r?\n)[^\r\n]*", rb"\1", data)
    assert found == 4
    return data


def export(work, name):
    binary, out = os.path.join(work, "print-bin"), os.path.join(work, "print-" + name)
    subprocess.run(["dotnet", "build", os.path.join(HERE, "Colours.csproj"), "-c", "Release", "-m:2", "-p:REPO=" + REPO, "-o", binary,
                    "-v", "q", "-nologo", "-clp:ErrorsOnly"], check=True, stdout=subprocess.DEVNULL)
    subprocess.run([os.path.join(binary, "Colours.exe"), os.path.join(work, "scenes", "cases.json"), out, str(WIDTH), str(room())], check=True)
    files = {os.path.basename(p): open(p, "rb").read() for ext in ("pdf", "dwg", "dxf") for p in glob.glob(os.path.join(out, "*." + ext))}
    with open(os.path.join(out, "packs.json"), encoding="utf-8") as fh:
        return files, json.load(fh)


def main(work):
    with open(PALETTES, encoding="utf-8-sig", newline="") as fh:
        text = fh.read()
    raw = open(PALETTES, "rb").read()
    one, packs = export(work, "one")
    two, _ = export(work, "two")
    try:
        changed = re.sub(r"= 0x[0-9A-F]{6},", "= 0x123456,", text)
        with open(PALETTES, "w", encoding="utf-8-sig", newline="") as fh:
            fh.write(changed)
        other, moved = export(work, "other")
    finally:
        with open(PALETTES, "wb") as fh:
            fh.write(raw)
    assert packs != moved and moved["clay.light"]["--drawing-spiral"] == "#123456"
    result = {name: {"same twice": undated(name, one[name]) == undated(name, two[name]),
                     "same with other colours": undated(name, one[name]) == undated(name, other[name]),
                     "bytes differing": [sum(a != b for a, b in zip(one[name], x[name])) + abs(len(one[name]) - len(x[name])) for x in (two, other)]}
              for name in sorted(one)}
    with open(os.path.join(work, "print-check.json"), "w", encoding="utf-8") as fh:
        json.dump(result, fh, indent=1)
    for name, r in result.items():
        print(name, r)


if __name__ == "__main__":
    main(sys.argv[1])
