# #1377 task 2: the pictures before and after

These are the pictures #1519 and #1562 carry. They show task 2's rows of the reference sheet, as stage 5 left it (`../record/stage5.md`, rows 1–7 and 10), as the gallery draws them before and after.

Each image is one state in one theme. Its three rows are three builds of the gallery:

- **Before:** main at 94a59b69.
- **Part 1:** main merged with #1519 at 029f7f27.
- **Part 2:** main merged with #1562 at 258a5605, which holds #1519.

Each row draws the state at two sizes:

- RebarX's pages at 1100 × 640, the window's working size, and at 600 × 400, its least size (`WindowSizes.MinimumWidth` and `MinimumHeight`).
- The TableEditor scenarios at the gallery's two page widths, 720 × 315 and 320 × 315.

Everything was drawn at 150 %, the display's own scale. The design profile's 100 % and 200 % (§4) were not drawn: the gallery draws at the display's scale, and that scale is a system setting.

| Image | State | What changes | Rows |
|---|---|---|---|
| `cage` | RebarX, Cage | Before, each table's current cell is drawn in Windows' highlight while the grid does not have the focus; from part 1 it is not drawn. From and To take the derived look in part 1. Part 2 adds the legend «Typed · Derived» and makes From and To one «From–to» column, set on the right. At 600 × 400 the legend's line pushes Rings' row below the visible area; the page scrolls to it, as it already scrolled before. | 2, 4, 5, 10 |
| `pile-types` | RebarX, Pile types | The current cell, as on Cage. Part 1 draws the blank Cover and Bottom cover as inherited, with « ↓». It does the same to the counted Pile count, which is why #1519 merges only together with #1562. Part 2 draws Pile count in the derived look, without « ↓», and adds the legend «Typed · Inherited ↓ · Derived». | 2, 3, 4, 10 |
| `piles` | RebarX, Piles | The current cell, as on Cage. Every value on Piles is typed, so the page has no legend. | 1, 4, 10 |
| `schedule` | RebarX, Bar schedule | The current cell, as on Cage. No legend. | 4, 10 |
| `settings-blank-options` | RebarX, Settings with its options blank | Part 1 draws the blank options in the record view as inherited, with « ↓». Part 2 adds the legend «Typed · Inherited ↓». | 3, 4 |
| `editor-zones` | TableEditor, «Longitudinal zones, From and To derived» | From and To become one «From–to» column in part 2. | 2, 5 |
| `editor-pile-types` | TableEditor, «Pile types, italic Cover and Pile count» | The same changes as on RebarX's Pile types, but with no legend: a TableEditor on its own has none. | 2, 3 |
| `editor-row-menu` | TableEditor, «Piles, row menu open» | Nothing: the selection is drawn while the row menu is open, before and after. | 10 |

Rows 6 and 7 are not looks of their own, so no picture shows them. #1519's tests hold them (`TableEditorValueLooksTests`).

## How they were made

1. For each build, a checkout of its tree with `capture_patch.py` applied. The patch makes the gallery take only the states in `states.txt` (`MBI_GALLERY_ONLY`), and draw RebarX's pages at 600 × 400 too. It is never committed.
2. In that checkout, `dotnet build tools/gallery/mbi.gallery.csproj -c Release`. Then this folder's `capture.ps1 -Out <folder>`, run from the checkout's root, makes one capture on a desktop of its own (`hidden-run.ps1`).
3. `python -I compose.py --capture <before> --capture <part 1> --capture <part 2> --builds builds.json --states states.txt --out shots`.

`compose.py` stops on any picture that is not captured and settled, and on captures taken at more than one scale. Clay light keeps three quarters of a capture's pixels and Clay dark half, as on stage 4's page. `shots/shots.json` names, for each image, the capture files it was made from. The captures themselves are not kept.
