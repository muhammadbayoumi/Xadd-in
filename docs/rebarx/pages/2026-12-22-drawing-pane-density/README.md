# RebarX Drawing pane: the spiral at the pane's fit (#1379 stage 3, 2026-12-22)

This is the `mbi-ask` page for stage 3 of #1379, the study of the RebarX Drawing pane's layout. It asks the owner how the pane should draw the spiral when the elevation is at its fit. The elevation draws the true helix, as #1328 decision 1 requires.

The artifact is https://claude.ai/artifact/N2iTE4Lmi2QgF2A8a7cHwa (slug `aa4d3390-e164-4a9a-af7c-aff613312555`).

## The question

The question is "How should the RebarX Drawing pane draw the spiral at its fit?" The options are in `question.json`, recommended first:

- **(c), recommended:** a band for each zone at fit, and the true turns once zoomed in. This is the session's own reading; no source settles it.
- **(a):** every turn, at every zoom.
- **(b):** the front half of each turn only.

Concept v26's schematic is drawn for reference only and is not offered. The owner's rule for real drawings rules it out (#1230 -7905334065).

## How it is made

**Pictures.** The pictures are the gallery's captures of the real window, taken with `mbi.gallery.exe --capture` on a hidden desktop (`docs/platform/pages/2026-12-18-window-audit/hidden-run.ps1`). They come from the mock branch `claude/1379-drawing-pane-mock` at `a709fef3`, which never merges. That branch adds:

- `ElevationScene.MockDensity`;
- five scenarios for each theme: `a`, `b`, `c`, `c-zoom` and `v26`, at 1100×640 and 600×400;
- a log of the canvas's fitted view, written to `%TEMP%\mbix-1379-density.jsonl`.

**Numbers.** `build.py` reads the log, the capture's `capture.json`, and the code:

- the sample rows in `RebarXScenarios.cs`;
- `DrawingCanvas.ZoomStep`;
- `SceneRenderer.Least`;
- `Polygon.FillOpacity`;
- the spiral's colours in `DrawingPalettes.cs`;
- v26's rule for a turn, from `v26.html`.

It checks every number on the page, 125 of them, and writes no page while one differs.

**Layout.** `overlap.js` runs when the page loads. `checkLayout()` reported it clean: nothing overlaps in 5 drawings.

**The builder.** `ask.py`, `overlap.js` and `page.html` are the `mbi-ask` skill's builder skeleton, unchanged. Xadd-in has no `mbi-ask` profile.

## Rebuild

On the mock branch, from the repository root:

    Remove-Item "$env:TEMP\mbix-1379-density.jsonl" -ErrorAction SilentlyContinue
    dotnet build tools/gallery/mbi.gallery.csproj -c Release
    $env:MBIX_ONLY = "density"
    docs/platform/pages/2026-12-18-window-audit/hidden-run.ps1 -Exe tools/gallery/bin/Release/net48/mbi.gallery.exe -Arguments "--capture <capture folder>"
    python <this folder>/build.py --repo . --capture <capture folder> --log "$env:TEMP/mbix-1379-density.jsonl" --out <out folder> --sha a709fef3

The log gets a line for each capture, so the first step clears it. The builder stops when the log and `capture.json` disagree.
