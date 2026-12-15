# RebarX concept page, v17 (2026-12-16)

The owner's concept page for RebarX is the artifact "Piles module concept"
(https://claude.ai/artifact/9mKjkWyxTwosBxpHWAMGBL, slug `46f961dd-e409-4de5-80fc-ca4c72741fc3`, version
`1797367770-68e8`). Its plan is #310.

v17 is v16 with the owner's answer on #306 (issuecomment-7749688133), given as a screenshot of Claude's own window:
«كما فى الصورة المرفقة screenshoot من claude». The move button that v1 drew disabled in the side pane's tab row, beside
the pane toggle (D1.4), now works and opens «Move to»: four positions (the current one raised), Expand (Ctrl+Shift+\)
and Move to new window (G6.1 to G6.3). Expand behaves as v15's «⤢ Widen» did, which leaves the pane's title. The four
positions and a new window are drawn only; their scope goes to the owner before W-S6 part 4 builds them.

v16 is v15 with the owner's seven notes of 2026-12-16 on v15, and their two answers that day:

1. **New pile type** sits above the Pile types table, as Add pile sits above Piles.
2. **Recognize** leaves the pages: «First open and ⋯ More only (Recommended)». It stays on the first-open screen and
   as «Recognize again» in ⋯ More. **Calculate** moves to the status bar: «In the status bar». It shows
   «inputs changed» until it writes the RebarX BBS sheet.
3. and 5. **The head and toe sketch** leaves the middle. The right pane's Drawing, on Pile types and Cage, draws every
   column of RebarX_PileTypes with its value: the diameter, the cover, the cage length and the seven head and toe columns
   (#344), with the cut-off and toe from Piles and the two derived cap levels.
4. **Removing a row** works the same way in every table: the same × at the end of each row, in Pile types, Piles and the
   zone tables. It is disabled where a rule forbids it, such as a bar type's last zone (Z-02) or the last type.
6. **Each check is a row** with what it checks, the value against the limit, the result, what a failure does and its
   source. The Issues tab names each issue's rule id; the rule texts and sources are read from
   `modules/rebarx/mbi.rebarx.core/Issues.cs` at build time.
7. **Help on Cage** takes the right pane's whole width.

## Rebuild

    python -I docs/rebarx/pages/2026-12-16-piles-module-concept-v16/build.py . docs/rebarx/pages/2026-12-16-piles-module-concept-v16

## Adding a version

Never edit a published version file. A later version goes in a new dated folder with its own builder. That builder
copies every earlier version file unchanged and adds a row at the top of `VERSIONS` in the switcher.
