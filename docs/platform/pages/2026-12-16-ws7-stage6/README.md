# W-S7 stage 6: the editable grid's pictures and the owner's three choices

The page the owner chose from on 2026-12-16 (record #147, issuecomment-7768873517). It shows `TableEditor`, the window's editable grid, drawn in the Clay pack. The answers were B (row text in its role colour), (a) the × after the key, frozen, and (b) a flat ×.

## Where the pictures come from
- **Code:** branch `claude/ws7-stage4-mock` (never merges) at `b841961`. `TableEditor` is in `platform/mbi.platform/Window/Table/`; the gallery scenarios are in `tools/gallery/TableEditor*.cs`.
- **Capture:** `mbi.gallery.exe --capture`, one raw picture per state, theme and page width (320, 600, 720, 960), at 150 %.
- **Composition:**
  - `builder/compose4.ps1 -In <raw> -Out <dir>` makes one image per state, light above dark.
  - `builder/compareN.ps1 -In <raw> -Out <dir> -Title … -Spec builder/specs/<x>.spec -Name …` makes each comparison.
    - `roles.spec`: compare-row-roles
    - `roles-selected.spec`: compare-row-roles-selected
    - `delplace.spec`: compare-delete-place
    - `delx.spec`: compare-delete-x-Piles
    - `delxp.spec`: compare-delete-x-Preferences
- **Numbers:** every contrast number on the page comes from `tools/gallery/Contrast.cs`, printed by `tests/Gallery.Tests/TableEditorContrastTests.cs`.
- **`SHEET.md`:** the reference sheet (marker, element, reference, class), with what each of the nine rounds changed.
- **Review history:** the stage-5 reviews are on #147.

## Rebuild
Check out `b841961` and build the gallery in Release. Then run the capture, and then the two scripts above, on the raw folder.
