"""Package a clean Release build of the Windows preview with its verification case."""
import json
from pathlib import Path
from zipfile import ZipFile, ZIP_DEFLATED


def main():
    here = Path(__file__).resolve().parent
    root = here.parents[2]
    build = here / "bin/Release/net48"
    case = root / "docs/stationx/cases/01-curve"
    assets = json.loads((here / "obj/project.assets.json").read_text(encoding="utf-8-sig"))
    package = next(item["path"] for name, item in assets["libraries"].items()
                   if name.lower().startswith("microsoft.web.webview2/"))
    web = next(Path(folder) / package for folder in assets["packageFolders"]
               if (Path(folder) / package).is_dir())

    files = {p.relative_to(build).as_posix(): p for p in build.rglob("*")
             if p.is_file() and p.suffix.lower() in {".exe", ".config", ".dll"}}
    required = {"StationX.Preview.exe", "StationX.Preview.exe.config", "mbi.stationx.core.dll",
                "mbi.stationx.ui.dll", "mbi.window.web.dll", "mbi.cad.dll", "ACadSharp.dll",
                "WebView2Loader.dll", "runtimes/win-x64/native/WebView2Loader.dll"}
    if required.difference(files):
        raise SystemExit("Build the Release preview first. Missing " + ", ".join(sorted(required.difference(files))))
    files["StationX-Curve.xlsx"] = case / "StationX-Curve.xlsx"
    for ext in ("dwg", "dxf", "pdf"):
        files["Examples/StationX-Plan." + ext] = case / ("StationX-Plan." + ext)
    files["README.md"] = here / "README.md"
    files["START-AR.txt"] = here / "START-AR.txt"
    files["Licenses/ACadSharp-LICENSE.txt"] = root / "platform/mbi.cad/ACadSharp-LICENSE.txt"
    for name in ("LICENSE.txt", "NOTICE.txt"):
        files["WebView2/" + name] = web / name
    destination = build.parent / "StationX-Web-Preview.zip"
    temporary = destination.with_suffix(".zip.tmp")
    with ZipFile(temporary, "w", compression=ZIP_DEFLATED) as archive:
        for name, path in sorted(files.items()):
            archive.write(path, name)
    with ZipFile(temporary) as archive:
        if archive.testzip() or set(archive.namelist()) != set(files):
            raise SystemExit("The preview archive failed verification.")
    temporary.replace(destination)
    print(destination)


if __name__ == "__main__":
    main()
