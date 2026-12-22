# #1438's owner page, work in progress (mock branch only, never merges)

Saved here so nothing waits unsaved (owner, 2026-12-22, #328 -7965361801). The page is not built yet.

- `compose.py` composes the gallery's captures of this branch (`mbi.gallery.exe --capture <folder>`, run on a hidden desktop) into one image per state, both sizes side by side.
- `build.py` builds the page from those images and the study's record on #1438 (copied word for word into `record/`); `page.html`, `head.part`, `helpers.part` and `overlap.js` are its template and checks.
- `colours.ps1` measures the contrast pairs from the theme objects; `colours-r3.json` is round 3's result.
- `sheet-r3.md` is round 3's sheet, as posted on #1438 (-7964060466).

**Waits on muhammadbayoumi/Xadd-in#1438:** stage 5's review rounds until one is clean (round 3: reviewer B 1 must fix, 10 should fixes; reviewer A pending), then the page goes to the owner.

**Not done yet:** round 3's fixes and round 4; the page's STAGE5_ID, REVIEW and RECORD; publishing it; its final copy goes under `docs/rebarx/pages/` through the build's PR.
