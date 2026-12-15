# RebarX concept page, v14 (2026-12-15)

The owner's concept page for RebarX is the artifact "Piles module concept"
(https://claude.ai/artifact/9mKjkWyxTwosBxpHWAMGBL, slug `46f961dd-e409-4de5-80fc-ca4c72741fc3`, version
`1797367303-11c1`). Its plan is #310.

The window has three parts: navigation, the middle for input and the main information, and the right pane for what is
calculated or drawn, and for details. The owner asked for improvements to them. This session suggested five, and the
owner approved the first three: «Yes, draw v14».

1. **The middle holds the tables only.** The sketches, the column descriptions and the Excel tooltips move to the right
   pane's Help, which follows the column selected. The Cage page goes from 13,443 px to about 2,000 px at 1440 × 900.
2. **The right pane's Drawing follows the page:**
   - Preferences: the laps and cover;
   - Pile types: the type's section;
   - Cage: the elevation;
   - Piles: a site plan of every pile.
3. **The selection runs both ways** between the middle and the right pane: for a zone, between its table and the
   elevation; for a pile, between its table and the site plan.

Suggestions 4 (the Drawing page as the right pane widened) and 5 (one Cage item with a type picker) wait for the owner.

v1 to v13 are copied unchanged, with their hashes pinned.

## Rebuild

    python -I docs/rebarx/pages/2026-12-15-piles-module-concept-v14/build.py . docs/rebarx/pages/2026-12-15-piles-module-concept-v14

## Adding a version

Never edit a published version file. A later version goes in a new dated folder with its own builder. That builder
copies every earlier version file unchanged and adds a row at the top of `VERSIONS` in the switcher.
