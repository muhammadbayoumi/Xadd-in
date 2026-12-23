# #1438's owner page, work in progress (mock branch only, never merges)

Saved here so nothing waits unsaved (owner, 2026-12-22, #328 -7965361801). The page is built and waits for the owner: https://claude.ai/artifact/TybCerddEmjxGSKny6nvfe (rev 1, 2026-12-23).

- `compose.py` composes the gallery's captures of this branch (`mbi.gallery.exe --capture <folder>`, run on a hidden desktop) into one image per state, both sizes side by side.
- `build.py` builds the page from those images and the study's record on #1438 (copied word for word into `record/`); `page.html`, `head.part`, `helpers.part` and `overlap.js` are its template and checks.
- `colours.ps1` measures the contrast pairs from the theme objects; `colours-r3.json` is round 3's result.
- `sheet-r3.md` is round 3's sheet, as posted on #1438 (-7964060466).
- `sheet-r4.md`, `sheet-r5.md` and `sheet-r6.md` are rounds 4, 5 and 6's sheets, as posted on #1438.
- `sheet-r7.md` is round 7's sheet. Its posted copy on #1438 names its commit in the place of "in the commit that adds this file".
- `capture.ps1` takes round 6's captures (every Issues state, every pack) on a hidden desktop, with the gallery's log beside each folder; `costs.py` reads every log's timed lines into round 6's cost table (round 5's `fill.py` read one); `compose.py` composes the captures.
- `fill6.py` fills sheet 6's numbers from the capture's manifests and logs, `costs.py`'s values and the crop's measure: nothing in the sheet is typed.
- `fill7.py` fills sheet 7 the same way, and adds the press's parts, the rebinds, the bars' contrast and the rows that stand (through `full_sheet.merged`). It stops on a doubled unit (round 6, A optional 5).
- `fill8.py` fills sheet 8 the same way. It also reads the other packs' presses, counts the posted runs as the opens' or the edits', and adds the lines' contrast (`colours.ps1`, round 8), the fixes broken on purpose (`mutants.py`), CI's counts and three more runs of the 1,007-row states (round 7, review B optional 1 and 2).
- `crop_q5.py` crops Q5's focused row, A's ring and B's dotted rectangle, at the capture's own pixels (`q5-crop.png`), and measures the rectangle.
- `q6_supabase.py` draws Q6's three looks side by side (`q6-supabase.png`): a frame of Supabase's shimmer, from its CSS at the pin in Clay light's tokens, beside A's and B's captures (round 6, A should 3).
- `bars-contrast.py` measures the loading bars at full colour and at the pulse's lightest point, in every pack and contrast theme (round 6, A optional 3).
- `hc-contrast.py` measures Windows' four contrast themes from their `.theme` files; round 5 adds Q5 B's focus fill.
- `full_sheet.py` merges the rounds' sheets (`record/stage4.md`, `sheet-r2.md` to `sheet-r6.md`) into the reference sheet as it stands, for the page and the stage 5 record. `build.py` is ready for six questions and round 5's states; it waits for the stage 5 record, and takes round 6's changes then.

- `record5.py` writes the stage 5 record (`record/stage5.md`, posted as #1438 -7981731815) and `record/sheet-as-it-stands.md`; `rows-r9.md` holds round 9's changed rows.
- `pack.py` makes the published form from `build.py`'s: `pub/`, one page and one file of pictures a theme. `out/` and `pub/` are ignored here; the artifact holds them.

**To publish again:** `compose.py`, `concept-v26/compose.py`, `q6_supabase.py`, `crop_q5.py`, then `build.py` into `out/` and `pack.py out pub`. An older version stays in the artifact as `rev-N.html`.

**Waits on muhammadbayoumi/Xadd-in#1438:** the owner's answers.

**Not done yet:** the answers' build; the page's final copy goes under `docs/rebarx/pages/` through the build's PR.
