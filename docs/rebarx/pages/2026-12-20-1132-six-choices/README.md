# RebarX #1132: six choices before the build (2026-12-20)

The page put #1132's six open details to the owner: the CSL tube count, spacers, the platform level, tolerances, the test-pile title and the setting-out piles. The owner's answers are recorded at #1132 issuecomment-7888654155.

- `index.html`: the page as the owner saw it (artifact https://claude.ai/artifact/TPbWK6PBGhd7wcuvDQ9sc4).
- `build.py`: its builder, from the `mbi-ask` skeleton. Every number comes from `tools/rebarx/pile_model.py` (case `example-p1`) or from the option it belongs to, and the builder asserts each one.
- `page.html`, `overlap.js`: the template and the layout check the page runs on load.

Rebuild it from the repository root:

    python -I docs/rebarx/pages/2026-12-20-1132-six-choices/build.py --model tools/rebarx/pile_model.py --out docs/rebarx/pages/2026-12-20-1132-six-choices/index.html
