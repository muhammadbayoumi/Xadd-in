# RebarX concept page, v16 (2026-12-16)

The owner's concept page for RebarX is the artifact "Piles module concept"
(https://claude.ai/artifact/9mKjkWyxTwosBxpHWAMGBL, slug `46f961dd-e409-4de5-80fc-ca4c72741fc3`, version
`1797367770-68e8`). Its plan is #310.

v16 is v14 with this session's suggestions 4 and 5 for the window's navigation, which the owner approved: «Yes, draw v16».

4. **Drawing and Checks leave the navigation.**
   - Drawing becomes «⤢ Widen» in the right pane's title. It widens the pane to the window and adds a Sheet tab: the
     DXF sheet, its layers, its paper, and Export DXF.
   - Checks becomes the Issues tab in the right pane, with its count. Pressing the count in the status bar opens it
     too, as #506 tests (Issues, Details, Help, Drawing).
   - A warning that one type's piles have different toe levels is worked out from the Piles rows.
5. **One Cage item for every type.**
   - A type picker (P1 / P2 / P3) sits at the top of the Cage page.
   - The three zone tables become tabs. The tab chosen is the zone type lit in the elevation.

v1 to v14 are copied unchanged, with their hashes pinned.

## Rebuild

    python -I docs/rebarx/pages/2026-12-16-piles-module-concept-v16/build.py . docs/rebarx/pages/2026-12-16-piles-module-concept-v16

## Adding a version

Never edit a published version file. A later version goes in a new dated folder with its own builder. That builder
copies every earlier version file unchanged and adds a row at the top of `VERSIONS` in the switcher.
