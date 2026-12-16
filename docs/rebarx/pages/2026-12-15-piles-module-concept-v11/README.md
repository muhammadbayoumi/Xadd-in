# RebarX concept page, v11 (2026-12-15)

The owner's concept page for RebarX is the artifact "Piles module concept"
(https://claude.ai/artifact/9mKjkWyxTwosBxpHWAMGBL, slug `46f961dd-e409-4de5-80fc-ca4c72741fc3`, version
`1797364962-3024`). Its plan is #310.

v11 is v10 with the owner's comment of 2026-12-15 on the artifact: «اضافة صفوف والغاءها غير متاح بالاضافة الى وضع sketch
توضيحى يبين قيمة كل معلومة موجودة فى الجدول وتحت sketch وصف لكل معلومة».

The Piles page:
- **Adding and deleting rows:** an Add pile button, a «*» new-row line, and × on each row, as the window's TableEditor
  does. Each change updates the count that Pile types reads from Piles.
- **The sketch:** under the table, a plan of the selected pile shows its Easting and Northing, and a section shows its
  Cut-off and Toe on the project datum.
- **The descriptions:** under the sketch, a description of every column. Which columns are optional is asserted
  against `RebarXTables.cs`.

v1 to v10 are copied unchanged, with their hashes pinned.

## Rebuild

    python -I docs/rebarx/pages/2026-12-15-piles-module-concept-v11/build.py . docs/rebarx/pages/2026-12-15-piles-module-concept-v11

## Adding a version

Never edit a published version file. A later version goes in a new dated folder with its own builder. That builder
copies every earlier version file unchanged and adds a row at the top of `VERSIONS` in the switcher.
