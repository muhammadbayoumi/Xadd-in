# #1839: how a warning shows on the sheet and the CAD file (2026-12-23)

The owner's rule: a finding warns and does not stop the drawing. Today no sheet or CAD file says anything about a finding. The page draws three ways to show one, on case 16's real sheet 2 (`sheet.png`, rendered from `docs/rebarx/cases/16-bundled-bars/now`).

- **A (recommended):** a WARNINGS block in the side column above NOTES, one numbered line for each; the same number in a triangle where it applies on the drawing; the count beside the title.
- **B:** a large block in the drawing area. It cannot be missed, but takes the drawing's space.
- **C:** one line beside the title with the count. The details stay in Excel.

The two warnings shown are examples from this pile, by the owner's answer on #1222 that both bars of a pair lap at the same place: 48.1 mm clear at the lap against 100, and the pair's laps at one level where the code asks for 1,825 mm between them. The sheet behind them is today's print, so it still draws the pair's laps apart.

- **The artifact:** https://claude.ai/artifact/BykMFhXCQyaj95f8V9vit7
- **The record:** #1839.

## The owner's answer

2026-12-23, word for word:

> «التحذير صفحة منفصل خارج اللوحة تماما»

None of the three drawn: the warnings go on a separate page, wholly outside the sheet. Nothing is added to the sheet or to the CAD drawing.

## Rebuild

```
python -X utf8 build.py --model <checkout>/tools/rebarx/pile_model.py --out index.html
```
