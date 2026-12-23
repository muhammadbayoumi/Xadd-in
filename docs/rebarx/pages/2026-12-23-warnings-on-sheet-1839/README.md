# #1839: how a warning shows on the sheet and the CAD file (2026-12-23)

The owner's rule: a finding warns and does not stop the drawing. Today no sheet or CAD file says anything about a finding. The page draws three ways to show one, on case 16's real sheet 2 (`sheet.png`, rendered from `docs/rebarx/cases/16-bundled-bars/now`).

- **A (recommended):** a WARNINGS block in the side column above NOTES, one numbered line for each; the same number in a triangle where it applies on the drawing; the count beside the title.
- **B:** a large block in the drawing area. It cannot be missed, but takes the drawing's space.
- **C:** one line beside the title with the count. The details stay in Excel.

The two warnings shown are examples from this pile: 80.1 mm clear at the laps against 100, and a cage of 13,825 against the 12,000 limit. **The second holds only if the owner keeps whole stock bars on the pairs question** (#1222); if not, the page takes another example before it is asked.

- **The artifact:** https://claude.ai/artifact/BykMFhXCQyaj95f8V9vit7
- **The record:** #1839. Not asked yet: it follows the pairs question.

## Rebuild

```
python -X utf8 build.py --model <checkout>/tools/rebarx/pile_model.py --out index.html
```
