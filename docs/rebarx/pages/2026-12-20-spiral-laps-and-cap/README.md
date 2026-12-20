# RebarX: spiral laps where zones meet, and the spiral into the cap (2026-12-20)

The page put three questions to the owner during the RebarX walkthrough (step 2):
- the lap where two spiral zones of the same bar meet;
- the lap where two zones of different bars meet;
- a Settings toggle for the spiral to run on into the pile cap.

The records are #1214 and #1215. Artifact: https://claude.ai/artifact/CCq8xo9zs77UCKRYzTo4wq

- `index.html`: the page as the owner saw it.
- `build.py`: its builder. Every number comes from `tools/rebarx/pile_model.py`. Today's runs are checked against the model's `spiral_bars`, piece by piece.
- `page.html`, `overlap.js`: the template and the layout check the page runs on load.

Rebuild from the repository root:

    python -I docs/rebarx/pages/2026-12-20-spiral-laps-and-cap/build.py --model tools/rebarx/pile_model.py --out docs/rebarx/pages/2026-12-20-spiral-laps-and-cap/index.html
