# Module button icons (#1183)

The owner's choice page for the Module tab's icons (artifact https://claude.ai/artifact/LRXjaZNiLmDbKvguucg2tt), kept here
with its builder.

- `index.html`: the page as published, built by `python build_page.py index.html`.
- `shapes.py`: the shapes on a 24-unit grid: StationX options A, B and C (all three turned down by the owner,
  «ممش عاجبنى هفككر فى شكل جديد», #1183 -7888862498) and RebarX's approved #1027 mark.
- `raster.py`: renders a shape to a PNG at an exact pixel size.
- `make_ribbon_png.py`: writes `Icons/btnRebarX/rebarx.png` from the window's own copy of the mark (`LucideIcons.cs`, "rebarx"), so the two keep one source.
