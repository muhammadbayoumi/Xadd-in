## #1132 step 3, stage 5 round 10: independent review of round 9's change

What was reviewed:
- the mock-up, from `0e8f6afc` to `614cb499`;
- the captures in `$S/cap9`, against `$S/cap8b`;
- the page that `$S/page-1132-final/build.py` writes to `$S/dry1132r10/`;
- its record, in `$S/page-1132-final/record/`;
- the comments the brief names on #1132 and #1658;
- the counter, `count_piles_rows.py`.

`build.py`, `count_piles_rows.py`, `index.html`, `question.json` and the record files are equal, line for line, to those in #1631's head `094573a5`, under `docs/rebarx/pages/2026-12-22-1132-input-columns/`. So the line numbers below hold in both. Code lines are at `614cb499` unless a commit is named.

### What holds

**The change is what the record says.**
- The mock-up changes one thing of its own. `-1132-pile-types` no longer scrolls to Test pile (`tools/gallery/RebarXScenarios.cs:124-127`). The rest of `0e8f6afc..614cb499` is main's merge, which brings #1597 and #1668.
- **The captures.**
  - Run A: 116 of 118 files equal round 8's. The two that differ are `pile-types-600x400`, light and dark, and only in colour.
  - Runs B, C and Abefore are equal.
  - `markers.md` and `model-1132.json` are byte-equal to round 8's.
  - Run A was taken after `614cb499` was committed.
- **The pictures.**
  - I composed `$S/cap9` again with `compose.py` and `compose_v26.py`. That gives all 87 of the page's pictures, byte for byte.
  - 85 are equal to round 8's, and only the 3 named differ.
- **The builder,** run on a copy, prints "465 KB, 87 pictures, 7 quotes, checks clean". Its `index.html` and `question.json` are byte-equal to `$S/dry1132r10/`.
  - `dispositions-r9.md:58` says 429 KB. Nothing rests on that number.
- **The comments.** These equal their files: -7972543149, -7972702364, -7973125756, -7973127462 and -7972711836, and the edited -7969940328 and -7971276235.

**Q3's facts.**
- **The ten outcomes.** I worked them by hand through `PasteText` (`platform/mbi.platform/Window/Table/TableEditor.Input.cs:148-224`).
  - As drawn, rows 4, 5, 6, 9 and 10 are taken.
  - Rows 1, 2, 3, 7 and 8 are refused. Each is refused at Mass per pile, where Bottom cover's value would land.
  - With the results after the inputs, all ten are taken.
  - The counts on the page and in `question.json` agree. Both come from the same computed values (`build.py:522-526`, `:536-552`, `:719-722`).
- **The refusal.**
  - It reads «Error: [words pending #296]»: `PasteOverDerived` is `Pending` (`TableEditorParts.cs:15`, `:33`).
  - It shows on the closed column's cell, in the paste's first row (`TableEditor.Input.cs:169-176`).
  - It is announced: `RefusePaste` calls `ShowRefusal`, which calls `Announce` (`:746`, `:763`, `:772`).
- **The probe.**
  - Its four cases are the table's rows 2, 7, 8 and 9. They agree with `probe-1643.md`, which equals #1643 -7970715628.
  - It ran at `86b5a718`. That commit has the same `PasteText` and `RebarXResults.cs` as `614cb499`. The one difference is the mock-up's `ReadClipboard` made internal (`TableEditor.Input.cs:338-344`). So the probe holds for the order drawn.
- **#1664** is open. Its done line matches what A's cost says about a copy made in the window.
- **The `pile-types` picture** now opens unscrolled.
  - At 1100 × 640, every column is in view.
  - At 600 × 400, CSL tube count is cut, Test pile is out of view, and a scroll bar shows.
  - So the v26 item's sentence holds.
- **R8-3's sentence** on the sheet holds. The mock-up passes Test pile to the core as Yes or No (`modules/rebarx/mbi.rebarx.ui/PileInput.cs:203`), so P3's Checks is blank.

**mbi-ask on Q3.**
- A comes first and is marked. It gives its reason and three sources, and marks the session's own weighing as such (`build.py:539-542`).
- Each option gives its numbers, on the page and in `question.json`.
- The refusal is quoted, and `page.quote` checks it against `probe-1643.md`.
- **An interface question goes to the owner as a question.** `mbi-ask`'s "What is not put to the owner" would send it to To confirm. The coordinator's ruling (-7971711132) gives the reason it does not go there: two of the owner's decisions conflict, and no source settles which gives way. The page says so.
- **The layout check.** I served a copy of the page locally, opened it in the browser pane, and ran `checkLayout()`.
  - At 1024, 720 and 375 px wide it reports "layout: clean, nothing overlaps in 87 pictures", and the page is never wider than the window.
  - At 375 px, Q3's table scrolls inside its box (371 px in 343).
  - `layout_run.py`'s headless Edge returned empty pages on this machine, so the browser pane stood in for it.

**Against v26.** Both tables are set as they open, at both sizes. At 1100, v26's own Drawing pane cuts v26's table, which is how v26 opens. The comparison is fair.

**Round 8's and round 9's findings.**
- R8-1 to R8-12 and R9-1 to R9-12 are done as their dispositions say, except R8-6 (R10-4).
- Two answers are partial: R9-7's and R9-10's. The points they decline hold:
  - the refusal is announced, as shown above;
  - W-S7's stage-6 page drew the same refusal over From (`docs/platform/pages/2026-12-16-ws7-stage6/SHEET.md:16`).

**The eleven axes,** for round 9's change:

| Axis | Result |
|---|---|
| 1. References | Q3's citations hold (#147 -7761004514 and -7768873517; -7971711132; #1664). The zone tables' precedent is worded loosely (R10-2). |
| 2. Values | Round 9 changes no drawn value. |
| 3. Accessibility | The refusal is announced. Its words are #296's placeholder, as A's cost says. #1610 is filed. |
| 4. States | The unscrolled Pile types state is added. The refusal is not drawn on Pile types; that is declined, with a reason that holds. |
| 5. Honesty of the data | R10-1, R10-2 and R10-3. |
| 6. The project's rules | Nothing is built for B, as the ruling says. |
| 7. Words | R10-2. Q3's counts read right at 1 and at many: "1 value", "3 rows of 1 value", "5 values". |
| 8. The smallest size | Type stays in view in every Pile types picture at 600 × 400. R10-3 covers the captions. |
| 9. Cost | A's and B's costs are stated. B's study sits outside the lanes, as the ruling says. |
| 10. Collisions | R10-1 (#1626). #1665's head `3bdad2d8` already holds #1626, and its own three files merge clean with the mock-up. #1651 conflicts in `RebarXDerived.cs` and #1599 in `RebarXScenarios.cs`; the sheet names both. #1595 merges clean. |
| 11. The profile's own axes | Round 9 touches neither: native first, and Excel's thread. |

On collisions, the counter matches the sheet:
- 23 rows in 7 files at `614cb499`, at `30e64033` and at `3544089e`;
- 25 rows in 8 files at #1651's `e0dae5d1`.

### Findings

**R10-1, should fix: #1626 merged 96 seconds before the page was built. The page still draws main without it, and says it is open.**
- **The timeline.**
  - #1626 merged at 00:16:54Z as main `2cbdb4b7`.
  - `$S/dry1132r10/index.html` was built at 00:18:30Z.
  - #1631's head `094573a5`, at 00:20:28Z, merges `2cbdb4b7` into the page's own branch.
- **What the page says:**
  - the footer: the mock-up "at `614cb499`, which holds today's main" (`build.py:679`);
  - the sheet: "It holds today's main, `30e64033`" (`record/stage4-r9.md:5`);
  - the sheet again: "**#1626** (open, a draft) … **Order:** #1626 merges first …, and the UI PR fits its rows and its FitColumns to #1626's record, then draws Design and code and Detailing again" (`record/stage4-r9.md:167`). That redraw is now due, and the page does not have it.
- **The pictures show a Settings page that main no longer has.**
  - At `614cb499`, Detailing and fabrication has `Row(PileTables.CutLengthRounding)` (`modules/rebarx/mbi.rebarx.ui/RebarXSettings.cs:118`).
  - Main drops that row. It adds `Row(PileTables.RoundAsCode, RoundAsCodeSource)`, a check box headed "Round as the code says", after Bar shape reference (`RebarXSettings.cs:85` at `2cbdb4b7`).
  - "Marked: Detailing and fabrication's new rows" shows Cut length rounding at its top at 1100, with Twenty five mm under Value and One mm under Unit.
  - "Design and code from its top" ends at Cover at 600 × 400. With the new row, it would end one row sooner, at Ring lap, if the box's row is as tall as the others.
- **The owner is asked to confirm these pictures.**
  - To confirm asks for "As drawn": "Build the core PR and the UI PR as the page shows" (`question.json`).
  - Q2 tells the owner that his Excel runs the Developer build. Once that build holds #1626, his Settings page will not match these pictures.
- **Q1's numbers have not been measured with the new row.** These are option B's 28 px and its "three" cut Sources. The new row's header and its long BS 8666 Source may or may not change Column's width.
- **Fix.**
  - Capture again from the mock-up's merge of main.
    - The branch is already at `b7248398` (pushed at 00:21:42Z). It merges `2cbdb4b7` and keeps both sides of `EndTyping` (`platform/mbi.platform/Window/Table/TableRecord.cs:705-716` there). It leaves no `CutLengthRounding` reference in modules, platform, tools or tests. I reviewed it no further than that.
    - Then run `measure.py`, compose again and build again.
  - Correct the footer and the sheet's lines 5 and 167. #1626 merged as `2cbdb4b7`, and the redraw it asked for is done.
  - If the page must go before a new capture, at least correct those words, and name the pictures that still show Cut length rounding.
- This finding returns the page to stage 4. Axes 5 and 10.

**R10-2, optional: Q3 says the zone tables refuse a whole row "at From–to", and it calls #147's study by two names.**
- **What the page says.** `build.py:580` says: "The zone tables already refuse a zone row copied whole, at From–to, which sits after Length."
- **What the code does.**
  - Where a type is chosen, the page fills Type and No. They are read-only and closed to a paste (`modules/rebarx/mbi.rebarx.ui/RebarXContent.cs:978-986`; `platform/mbi.platform/Window/Table/TableEditor.cs:313-327`).
  - A type is chosen whenever Pile types holds one (`KeepCageType`, `RebarXContent.cs:949-958`).
  - A paste is refused at the first closed column it reaches (`TableEditor.Input.cs:169-176`).
  - So a zone row copied whole from Excel, which starts with Type, is refused at Type, with the same words. A paste reaches From–to first only when Pile types holds no type, or when it starts at Length.
- **B already says it right:** "their From–to, and their Type and No. where a type is chosen" (`build.py:551-552`).
- **Two names for one study.** `build.py:578` calls it "the grid's study". A's source, at `build.py:539`, calls it "W-S7's study". The writing guide gives one thing one name.
- **Fix.**
  - Reword the sentence: "The zone tables already refuse a zone row copied whole: at Type, which the page fills where a type is chosen, or else at From–to, after Length."
  - Use one name for the study in both places.
- Axes 1, 5 and 7.

**R10-3, optional: round 9's new 600 × 400 sentence types its size, and the captions do not say which Pile types picture shows the table as it opens.**
- **The size is typed.**
  - `build.py:628` types "at 600 × 400". Other size sentences use `narrow` (`build.py:198`, used at `:431` and `:677`).
  - The number check lets it pass only because 600 and 400 appear somewhere in `shots.json` (`build.py:724-729`).
  - `build.py:273`, from an earlier round, types "600" and "1100" the same way.
- **One caption names columns its picture does not show.**
  - `build.py:49` still captions the picture "Pile types: CSL tube count and Test pile".
  - Since `614cb499`, that picture opens unscrolled. At 600 × 400, it shows CSL tube count cut and Test pile out of view.
- **Three pictures are scrolled, and their captions do not say so.**
  - They are "Pile types with mistakes", "A workbook made before #1132: Pile types" and "Marked: Pile types" (`build.py:50`, `:54`, `:70`). Their scenarios scroll to Test pile (`tools/gallery/RebarXScenarios.cs:132`, `:143`, `:220`).
  - At 600, they show both columns, with Diameter and Cover scrolled out.
  - A reader who meets them first, in Q2 and To confirm, sees the opposite of the v26 item's sentence.
  - That sentence says "as the Pile types picture shows". It points at one of four light Pile types pictures without naming it. The right one is in its own section.
- **Fix.**
  - Use `narrow` at `build.py:628`.
  - Caption the unscrolled picture "Pile types as it opens".
  - Add "scrolled to Test pile" to the other three captions.
  - Have the v26 item say "the picture below".
- Axes 5 and 8.

**R10-4, optional: R8-6 is done in two of the three places it named.**
- R8-6 named three places: `stage4-r8.md:5`, `stage4-r8.md:174` and `dispositions-r7.md:28`.
- Two are done. The sheet now gives the real cause (`stage4-r9.md:5`, `:169`), and the page gives no cause in its own words.
- **The third is not.**
  - `record/dispositions-r7.md:28` still says "reverted as `8e3f7bae` when main's tests failed on the merge commit". That line was posted as -7971276235.
  - That comment was edited this round, at 00:02:21Z, to add R8-8's note.
  - The page quotes it word for word under "The review".
  - Even so, `dispositions-r8.md:23` says "R8-6, done."
- **Fix.** Add a dated correction to -7971276235 and to `dispositions-r7.md`, as was done for R8-8 and R8-9. Or say in the disposition that the posted record stays as written.

### Not checked

- **No live window, and no Excel.** The pictures are the gallery's. Excel's tables have no picture, as the page says.
- **The branch after round 9.** The mock-up's branch has moved to `b7248398`. I looked only at `EndTyping` and searched for `CutLengthRounding` (R10-1). The page under review does not come from it.
- **Q1's widths with #1626's row.** Not measured.
- **The zone tables' refusal at Type.** Read from the code, not run.
- **Contrast.** Round 9 changed only a scroll position, so I did not measure it again.
- **The layout check** ran in the browser pane's own colour scheme only. The geometry it measures does not depend on the scheme.
- **#1441's case.**
- **#1673.** It merged into main at 00:31:09Z, after `3544089e`, and adds one test file under `tests/RebarX.Core.Tests`. I did not run the counter on it.

### Counts

- Must fix: 0
- Should fix: 1 (R10-1)
- Optional: 3 (R10-2, R10-3, R10-4)
