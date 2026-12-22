# #1438's owner page, work in progress (mock branch only, never merges)

Saved here so nothing waits unsaved (owner, 2026-12-22, #328 -7965361801). The page is not built yet.

- `compose.py` composes the gallery's captures of this branch (`mbi.gallery.exe --capture <folder>`, run on a hidden desktop) into one image per state, both sizes side by side.
- `build.py` builds the page from those images and the study's record on #1438 (copied word for word into `record/`); `page.html`, `head.part`, `helpers.part` and `overlap.js` are its template and checks.
- `colours.ps1` measures the contrast pairs from the theme objects; `colours-r3.json` is round 3's result.
- `sheet-r3.md` is round 3's sheet, as posted on #1438 (-7964060466).
- `sheet-r4.md` and `sheet-r5.md` are rounds 4 and 5's sheets, as posted on #1438.
- `capture.ps1` takes round 5's captures (every Issues state, every pack) on a hidden desktop, with the gallery's log beside each folder; `fill.py` reads the measuring and run times from that log into the sheet's cost table and questions; `compose.py` composes the captures.
- `hc-contrast.py` measures Windows' four contrast themes from their `.theme` files; round 5 adds Q5 B's focus fill.
- `full_sheet.py` merges the rounds' sheets (`record/stage4.md`, `sheet-r2.md` to `sheet-r5.md`) into the reference sheet as it stands, for the page and the stage 5 record. `build.py` is ready for six questions and round 5's states; it waits for the stage 5 record.

**Waits on muhammadbayoumi/Xadd-in#1438:** stage 5's review rounds until one is clean (round 5 on sheet-r5.md), then the page goes to the owner.

**Not done yet:** round 5's review and any further rounds; Q6 on the page; the page's STAGE5_ID, REVIEW and RECORD; publishing it; its final copy goes under `docs/rebarx/pages/` through the build's PR.
