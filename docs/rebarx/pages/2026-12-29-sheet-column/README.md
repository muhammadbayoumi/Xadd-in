# The sheet's column: the owner's requirements

The pictures shown to the owner on 2026-12-29 while the right-hand column of RebarX's sheets was discussed. The requirements, each answer word for word and the builders' tasks are in [#2912](https://github.com/muhammadbayoumi/Xadd-in/issues/2912). All project data here is made up.

[The whole agreed column on A1](17-agreed-column.png), drawn to scale.

| Picture | Question | The owner's answer |
|---|---|---|
| [1](1-today-numbered.png) | Today's column, its boxes numbered | |
| [2](2-one-rectangle-A-B.png) | Boxes joined or separate | A, joined. B is a choice in Settings |
| [3](3-hidden-box-A-B.png) | A hidden box's space | A, left free at the top. B is a choice in Settings |
| [4](4-auto-values-A-B.png) | Values that RebarX works out | A, shown in grey and typed over |
| [5](5-empty-boxes-A-B.png) | A box with nothing in it | A, not printed |
| [6](6-settings-page-A-B.png) | Column width and revision rows | A, both can be changed |
| [7](7-sheet-count.png) | Sheets counted from 1 or from 2 | A, from 1 |
| [8](8-number-per-sheet-A-B.png) | A typed number for each sheet or for the type | Neither: a fixed part, the sheet's number, the revision |
| [9](9-drawing-number-A-B.png) | The number with several pile types | B, it continues through the project |
| [10](10-sheet-box-A-B.png) | What SHEET counts | A, the whole project |
| [11](11-location-map-A-B.png) | A box for the location map | A, added |
| [12](12-pictures-A-B.png) | How logos and the map are given | A, on the Input page, kept in the project file |
| [13](13-bold-A-B.png) | Bold titles | A, bold |
| [14](14-north-arrow-A-B.png) | The north arrow | B, N above the tip |
| [15](15-a3-column-A-B.png) | Boxes that do not fit on A3 | Neither: all of them stay in the column |
| [16](16-a3-all-boxes-A-B.png) | How they fit on A3 | Neither: standard heights hold, and the user chooses the boxes |
| [18](18-input-page-words.png) | The words of the Input page's three tables | «أيوة، زي ما هو» |

## Build

Each `draw*.py` draws its pictures into the folder it is given. Run it from the repository's root; it needs PyMuPDF, Pillow and Segoe UI:

```
python -X utf8 docs/rebarx/pages/2026-12-29-sheet-column/draw17.py docs/rebarx/pages/2026-12-29-sheet-column
```

Pictures 1, 2, 3, 5 and 11 take the column from case 01's printed sheet 2. The saved pictures were then reduced to 48 colours. Picture 7 has no builder here: the session that holds RebarX's drawings made it.
