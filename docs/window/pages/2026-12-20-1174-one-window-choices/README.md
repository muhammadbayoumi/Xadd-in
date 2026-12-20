# One mbi window: two workbooks open (#1174, study #1189)

The owner's choice page for #1174: with two workbooks open, what "one window for the whole tool" gives under options
A (one window per workbook, every module inside it; recommended), B (one window following the active workbook) and
C (one unowned window with a workbook level in the tree). Basis: D-S1 in `docs/stationx/STATIONX-DESIGN.md`.

- Artifact: https://claude.ai/artifact/9v6c7Vkkc9sPyZPAjsHnPU
- Builder: `python -I build.py` writes `index.html`; its asserts check each option's window counts.
