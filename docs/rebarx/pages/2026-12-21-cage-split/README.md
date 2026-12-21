# RebarX: how the cage split sits with FullSegment and the stock length (#1222, 2026-12-21)

The owner chose two things on #1222: how a cage is split is a Settings choice (a longest segment length set by the lifting equipment, or one segment per longitudinal zone; -7891110755 point 1), and FullSegment is Top by default with Bottom a choice (-7891156898 point 4). How the two sit with the 12 m stock length is open. This page draws three ways on the coordinator's worked example: a 24 m cage, 20T32 to 9 m then 20T25, lap 60Ø, stock 12 m, longest segment 15 m. It adds an 8 m crane and a count-change cage (20T32, then 14T32 from 9 m).

Artifact: https://claude.ai/artifact/KrGbxVjq2cUAWzs39tQQ2U (slug `98a58e5d-b9cc-4d00-ba3b-9ada2b08dfd9`).

- A (recommended): the segments first, the bars cut inside them.
- B: by length, the stock cut first and the segments gather whole pieces; by zone as A.
- C: the stock cut first in both ways; a zone boundary is a joint only where the bar size changes.

`build.py` is the mbi-ask skeleton with its QUESTION part rewritten. The bar lines, the stock cut, the 25 mm rounding and the weights come from `tools/rebarx/pile_model.py`. No option is held by the model yet, so each option's segment rule is laid over it in memory. The model's file is not changed. Every number on the page is asserted against those values, and the page's layout check reported "clean, nothing overlaps in 16 drawings", read from a headless render.

Rebuild from the repository root:

    python -I docs/rebarx/pages/2026-12-21-cage-split/build.py --model tools/rebarx/pile_model.py --out docs/rebarx/pages/2026-12-21-cage-split/index.html
