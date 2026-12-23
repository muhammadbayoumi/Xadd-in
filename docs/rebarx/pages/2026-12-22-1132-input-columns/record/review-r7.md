## #1132 step 3, stage 5 round 7: independent review of round 7's change at `9952c953`

Code paths are relative to the worktree at `9952c953`. The record, the page's builder, the dry page and the captures are in the session's scratchpad.

I did not draw this mock-up. I reviewed only what round 7 changed: its own commit `57ed668a`, and `9952c953`, which merges main `ee298ae9`. The worktree moved on to `9f3293a9` and `413f0f4c` while I worked. As the coordinator asked, that merge of #1607's head, and the Pile types redraw it brings, are round 8's. I read every file at `9952c953` with `git show`. The coordinator also asked me to review the page as rebuilt at 22:36Z, once the rule for Pile types was settled (section 2).

What I read:
- the brief, the skill `mbi-design` (stage 5, the eleven axes) and the profile `.claude/mbi-design-profile.md`;
- in `page-1132/record/`: stage4-r7.md against stage4-r6.md, dispositions-r6.md and review-r6.md. The copies posted on #1132 (-7969992619, -7969940328) equal the files;
- the code:
  - round 7's diff (`git diff e5b61b50 57ed668a`: 5 files, +17 −14);
  - the merge (`git diff 57ed668a 9952c953`: 23 files);
  - the mock's 12 files (`git diff --name-only 0e05b212 57ed668a`);
  - the files these name;
- `build.py` against `build-r7-before-rule.py` and `build-r6.py`;
- the dry page `dry1132r7/`: `index.html` as text, and `question.json`, which I compared with `dry1132r6/`;
- concept v26 as text (`docs/rebarx/pages/2026-12-16-piles-module-concept-v26/v26.html`);
- on GitHub:
  - #1132 -7969869990, -7969736447, -7970605970 and -7970847792;
  - #1607: -7969865190, its body, its commits, and `RebarXResults.cs` at its head and on main;
  - #1289 -7903853962, -7969596623, -7969846887, -7970079392 and -7970104138;
  - #1644 -7970010243, #1643 -7970715628 and #1291 -7904100550;
  - #1395 and #1377;
  - `gh pr list`, then `gh pr view` and `gh pr diff` for every open PR on the mock's files or Pile types.

I looked at the pictures named below. I compared every capture and every composed picture with a script of my own, which compares all four channels of each pixel.

Git and GitHub were only read: `log`, `show`, `diff`, `ls-remote`, `gh pr list`, `gh pr view`, `gh pr diff` and `gh api` GETs. I ran the session's `count_piles_rows.py`, which only reads git. I ran no build, no test and no gallery, and posted nothing. My copies and scripts went to a scratch folder of my own, deleted once this report was written. This report is the only file I leave.

`git ls-remote` gave these heads:
- 22:35Z: main at `ee298ae9`, the mock at `9952c953`;
- 22:59Z: main at `11ae363e` (#1607 merged at 22:56:51Z), the mock at `413f0f4c`.

**In short**

- **Round 7's change is right where it touches the mock:**
  - Platform follows Toe (`RebarXTables.cs:305-308`).
  - Its sentence sits in its column's place (`:294-295`).
  - The gallery fills it by name (`TableEditorSamples.cs:153-154`).
  - Nothing else assumes Platform last.
  - The code reads Piles by name. "21 rows in 7 UI test files" is right at `9952c953`, and already was at `57ed668a`.
  - The merge of main shares no file with the mock. Every capture at `9952c953` equals its twin at `57ed668a`, pixel for pixel (174 of 174).
  - Against round 6, only the five Piles pictures and v26's Piles picture changed. The measurements are the same bytes.
  - The code's words for R6-1 and R6-5 are done, and true.
  - The concept section's seven items and its mapping hold against v26 and UI quality's read, but for R7-3's small words.
- **Round 6's five optional points are all answered.** R6-3's answer was stale by the time it was posted (R7-1).
- **New:** no must fix, 1 should fix, 5 optional.
  - **R7-1 (should fix).** The collisions line and R6-3's disposition still put #1607's results after Pile types' last column, and call their place open. Since `e2d2559d`, #1607 has put them after Pile count, and it has now merged. The rebuilt page shows both texts, and item 7 on the same page says the opposite.
  - **R7-2.** Item 7 and the mapping row cite #1607's use of rule A. The ruling itself is now on the record (#1132 -7970605970).
  - **R7-3.** Small words:
    - the section's "three ways";
    - "the results per pile";
    - a code comment that puts the Platform ruling on #1644.
  - **R7-4.** #1651 shares `RebarXDerived.cs` with the mock. It rewrites `TypeFallbacks`, the method the mock adds the CSL count to. It is not on the collisions line.
  - **R7-5.** Two open PRs, #1597 and #1651, add four more Piles rows written by position past Toe.
  - **R7-6.** The page does not name rule A's paste cost. #1643 records it and names #1631. It was filed after the rebuild.
- **R7-1 sends the sheet and the page's words back to stage 4.** The mock's code and pictures need no change.

### 1. Round 6, finding by finding

| Finding | Verdict | Evidence |
|---|---|---|
| R6-1 (optional) | Done. | Marker 2 now reads "the rule's count for Ø1200, derived (row 18)" (`tools/gallery/RebarXScenarios.cs:218`). `RebarXDerived.cs:12-13` names CSL tube count among the values worked out. The third question reads "the derived CSL count" (`dry1132r7/question.json`). `cap7b/A/markers.md` differs from `cap6/A/markers.md` only in round 7's marker words. |
| R6-2 (optional) | Done. | Q1 B's cost reads "Of the Sources these pictures draw, that cuts three…". Besides it, `question.json` changes only in the third question. |
| R6-3 (optional) | Done as asked, but stale by the time it was posted (R7-1). | `stage4-r7.md:170` names #1607. |
| R6-4 (optional) | Done. | Row 5 cites `Inputs.cs:934-979` (`stage4-r7.md:134`). At `9952c953`, `modules/rebarx/mbi.rebarx.core/Inputs.cs` holds the `…OrDefault` block there, from its comment (`:934`) to `VerticalityToleranceOrDefault` (`:979`). The merge does not touch the file. |
| R6-5 (optional) | Done, and true. | Marker 1 names both headers (`RebarXScenarios.cs:217`). The blank option's marker names its «↓» (`:198`). `TableRecord.cs:667-669` says the grid's paste clears a refusal only when the clipboard holds text. The code bears it out: `TableEditor.Input.cs:336` calls `PasteText` only when the text is not null, and `PasteText` calls `ClearRefusal()` at `:152`. |

### 2. The rebuilt page: rule A, against #1607 -7969865190 and #1289 -7969846887

Against `build-r7-before-rule.py`, the page rebuilt at 22:36Z changes three things in "Against concept v26":
- the mapping's Pile types row;
- item 7, "Pile types' two inputs";
- the section's intro.

I read them against the two comments, against #1607's code, and against the ruling as recorded after the rebuild.

**What holds:**
- "#1607 now draws Mass per pile, Mass and Checks right after Pile count, ahead of Bottom cover".
  - #1607 -7969865190 gives the same order at `54985aa4`.
  - On main (`11ae363e`), `RebarXResults.cs:169-171` anchors Pile types' results after Pile count. Zone tables keep theirs after their last column.
- "two of its tests pin that order": true, and -7969865190 names two. At #1607's merged head a third test pins it too: `86b5a718` moved `PageBodyTests`' anchor to Pile count. "Two of" understates, but it is not false.
- "results after Pile count and later inputs after Checks":
  - #1289 -7969846887 says a typed column added at the table's end "comes after the results, as v26 draws them".
  - The ruling, as later recorded (#1132 -7970605970), says "CSL tube count, Test pile, and any other new input with no place in v26 go after Checks, not before the results".
- "The two inputs follow Bottom cover, so they sit after Checks once #1607 lands" and "Main has no results yet, so the mock draws them after Bottom cover alone": both true at `9952c953`.
  - In `shots-r7/clay-light-v26-pile-types.webp`, the mock ends with Pile count, Bottom cover, CSL tube count and Test pile, and draws no results.
- The mapping row's "Last, after Bottom cover, so after Checks once #1607's results land … (the last item below)": item 7 is the last item.
- The intro no longer says that an item waits on the rule.

**What does not hold:**
- The same page still gives the old account of #1607, twice (R7-1).
- Item 7 cites the rule's application, not the ruling (R7-2).
- The intro still lists "three ways" (R7-3).
- The page does not name #1643's cost (R7-6).

### 3. New findings

#### Should fix

**R7-1. The collisions line and R6-3's disposition still put #1607's results after Pile types' last column, and call their place open. The rebuilt page shows both texts, and item 7 on the same page says the opposite.** Axes 5, 7 and 10.

- **Where:**
  - `page-1132/record/stage4-r7.md:170`, the collisions. It says:
    - "#1607 (open, waits on #1644)";
    - its results are "added after the table's last column (`RebarXResults.cs` at its head)";
    - "its results follow Test pile once the UI PR lands, or Bottom cover before it";
    - "Where they sit beside CSL tube count and Test pile follows the coordinator's one rule for results and later inputs".
  - `page-1132/record/dispositions-r6.md:15-16`, under R6-3: "#1607 adds result columns after Pile types' last column", and their place "follows the coordinator's single rule for results and later inputs". Line 17 is still true.
  - The page repeats both word for word: the first in "The mock-up and its reference sheet", the second in the stage-5 record it shows.
- **What is wrong:**
  - #1607 put Pile types' results after Pile count in `e2d2559d`, at 22:17Z. #1289 -7969846887 (22:18:56Z) and #1607 -7969865190 (22:19:35Z) said so. That was before both record texts:
    - the dispositions were posted at 22:22:11Z and edited at 22:33:30Z;
    - the sheet was posted at 22:24:01Z and edited at 22:33:57Z.
  - "Waits on #1644" was stale too: -7969865190 ends "The merge waits only on green CI". #1607 merged at 22:56:51Z as `11ae363e`.
  - The rule is no longer open. The page's own item 7 says "Settled", and the ruling is recorded (#1132 -7970605970).
  - So the owner's page gives two places for the results:
    - in the sheet, after the last column: Test pile, or Bottom cover in a build without the 18 columns;
    - in item 7, after Pile count.

    Q3 asks him to confirm "the placements".
  - Since 22:56Z, item 7's "once #1607 lands" and "Main has no results yet" are out of date too. Round 8's redraw is where they change.
- **Evidence:**
  - `RebarXResults.cs:169-171` on main (`11ae363e`), as at #1607's head `86b5a718`.
  - The page's text.
  - The times of the two comments.
- **Fix:**
  - Rewrite the collision line for main as it now stands:
    - #1607 merged as `11ae363e`;
    - on Pile types, its results sit right after Pile count, ahead of Bottom cover;
    - CSL tube count and Test pile follow Bottom cover, so they sit after Checks, by the coordinator's ruling (#1132 -7970605970);
    - it shares no file with the mock.
  - Under R6-3, add a dated correction, or put one in round 7's dispositions, so the page does not show the old place as current.
  - -7970847792's plan (Next, step 3) rewrites the collision line. It does not name R6-3's disposition, which the page also shows.

#### Optional

**R7-2. Item 7 and the mapping row cite #1607's use of rule A. The ruling is now on the record, word for word.** Axis 1.

- **Where:** the page, "Against concept v26":
  - item 7's "Source: #1607 -7969865190, the rule as #1607 applies it";
  - the mapping row's "the coordinator's rule A".
- **What is wrong:**
  - At the rebuild (22:36Z), the ruling was on no issue. Only #1607's body said "the coordinator ruled the same (A)". It was recorded at 22:45:30Z, on #1132 -7970605970.
  - Item 3 cites its ruling word for word (-7969869990). Item 7 should too.
  - The ruling does not say "A": that is the label in UI quality's read (-7969736447). The page explains A where it uses it, so the label itself is fine.
- **Fix:** cite -7970605970 in item 7 and in the mapping row. -7970847792's plan (Next, step 4) does.

**R7-3. Small words.** Axes 1 and 7.

- **The section's intro.** It reads "each settled one of three ways: matched, held for you to judge, or filed on #1289".
  - No item is held for the owner.
  - Two items are settled a way the list leaves out: The sections by his answer (#1291 -7904100550), and Pile types' two inputs by the coordinator's ruling.
  - The next sentence has it right: "main's own, bigger than step 3, or settled already".
  - Fix: "each settled one of three ways: matched, settled by an answer or a ruling, or filed on #1289".
- **The mapping row's v26 column.** It reads "Mark, Diameter, Cover, Cage, Piles, then the results per pile and Checks".
  - v26's results are "Steel per pile (kg)" and "Total (t)" (v26's Pile types table, and `shots-r7/clay-light-v26-pile-types.webp` at 600).
  - Total is the type's, not a pile's: P1's 24 piles make 40.80 t (#1289 -7969463785).
  - Fix: "then Steel per pile, Total and Checks".
- **`modules/rebarx/mbi.rebarx.ui/RebarXTables.cs:307`.** The comment says "(the coordinator's ruling on #1644)".
  - The ruling is on #1132 (-7969869990), under the owner's rule on #1644. The sheet's row 1 says so (`stage4-r7.md:130`).
  - #1644's comments since 21:00Z hold no ruling on Platform.
  - Fix: "(the coordinator's ruling, #1132 -7969869990, under #1644's rule)".

**R7-4. #1651 shares `RebarXDerived.cs` with the mock and rewrites `TypeFallbacks`. It is not on the collisions line.** Axis 10.

- **What it is:** #1651, "RebarX: Cage's pile-type row, the stage-6 mock (#1299 part c)". It is open and a draft ("Draft: do not merge"), with head `b8fc3086` at 23:00Z. Its build is still to come, as its checklist's "Stage 7, the build".
- **What it changes:**
  - It moves `TypeFallbacks`' Settings Cover and Pile count into two helpers, `SettingsCover` and `TypeCount`, for Cage's type line.
  - It rewrites the Pile count entry of the array the method returns.
- **Where it meets the mock:** the mock adds `diameterColumn` and a fourth `BlankFallback`, the CSL count, in the same lines (`RebarXDerived.cs:76`, `:89-98`). Whichever lands second fits the method again.
- **When:** #1651 opened at 22:25:20Z, after the sheet was first posted and before it was edited.
- **Why optional:** round 6 rated #1607's absence from the line optional (R6-3). #1651 sits closer than #1607 did, since it shares a file.
- **Fix:** add #1651 to the collisions line, with the order the two land in.

**R7-5. Two open PRs add four Piles rows written by position past Toe, so the count of 21 would grow.** Axis 9.

- **The count at `9952c953`** (as at `57ed668a`) is right, 21 rows:

  | File | Rows |
  |---|---|
  | CalculateTests | 1 |
  | DrawingTabTests | 2 |
  | ExportTests | 6 |
  | Fixtures | 1 |
  | InputReadingTests | 7 |
  | PageBodyTests | 1 |
  | RebarXFindingsTests | 3 |

  - My own scan of every `.cs` file finds the same 21 in the tests.
  - It finds two more outside the tests, in review builders that no project builds: `docs/rebarx/pages/2026-12-22-1379-drawing-pane/review/ADV2/measure/Program.cs:316` and `…/review/D/measure/Program.cs:316`.
  - No production code writes Piles by position.
- **#1597** (open, ready, head `231b00f3`) adds two rows to `tests/RebarX.UI.Tests/ExportTests.cs`: `Sheet.Row("T1", "P5", 1400, 2400, -2.5, -20.5, null, null)` and T2.
- **#1651** adds two rows to `tests/RebarX.UI.Tests/RebarXEditingTests.CageLine.cs`: `Sheet.Row("K1", "P2", 1000, 2000, -2.5, -20.5, null, "PC1")` and K2.
  - In a build that shows the 18 columns, Platform follows Toe, so their "PC1" lands in On key plan.
  - On key plan refuses it, as it refuses "maybe" (`InputReadingTests.cs:183`), and the piles lose their cap.
- **If both PRs land first,** the UI PR changes 25 rows in 8 files.
- **Fix:** name the two PRs in the cost line, and count again on the main the UI PR is built from.

**R7-6. The page does not name rule A's paste cost, though #1643 names #1631.** Axes 5 and 9.

- **Where it comes from:** #1607's round-3 requirements review, copied to #1643 (-7970715628) at 22:49:18Z, after the rebuild.
- **What it found:** with the results between Pile count and Bottom cover, a pasted block that spans them is refused whole. That includes "a whole row of Excel's Pile types table, Type to Bottom cover". The review says "#1631 will add two more inputs after Checks, which widens the case". It leaves "whether the owner should hear it before #1631's page goes to him" to the coordinator.
- **What the page says:** item 7 says "Settled" and names no cost. With the mock's two inputs, the part of a row that comes after the results is three columns, not one.
- **Fix:** the coordinator's call, as #1643 says. If the owner should hear it, add one line under item 7: a pasted block cannot span Pile count and Bottom cover, so Bottom cover, CSL tube count and Test pile are pasted on their own.

### 4. Checked and found fine

- **Round 7's diff is the brief's list** (5 files, +17 −14):
  - **`RebarXTables.cs`:**
    - Platform is at `:308`, after Toe (`:306`), with the Level format and its MOCK comment at `:307`.
    - Platform's sentence in the Piles line is at `:295`, before On key plan's and Cap's, so the line follows the columns.
    - The headers are at `:126-127` (Cut-off, Toe) and `:162` (Platform).
  - **`TableEditorSamples.cs:148-156`:** `Pile(...)` writes six cells and pads the row to the table's width. It finds Platform's place by looking up `PileTables.Platform` in `CoreColumns(PileTables.Piles)`, never by a fixed number.
  - **`RebarXScenarios.cs`:** the markers' new words, at `:198`, `:217`, `:218` and `:227`.
  - **The other two files:** `TableRecord.cs:667-669` and `RebarXDerived.cs:12-13`.
- **Nothing else assumes Platform last** at `9952c953`.
  - `git grep PileTables.Platform` finds only:
    - the table: `:162`, `:295`, `:308`;
    - the sample: `TableEditorSamples.cs:154`;
    - the markers;
    - the tests' list of what is not read yet: `TableDefinitionTests.cs:245-252`.
  - `PileInput.cs:210-213` reads Piles through `Cell` (`:451`), by header.
  - Two tests pin Piles' column list and its line (`TableDefinitionTests.cs:113-118`, `:188-193`). They change for the new column wherever it goes.
- **The merge `9952c953`:**
  - Its 23 files equal main's own change, `0e05b212..ee298ae9`. None of them is one of the mock's 12.
  - Its three PRs are the ones the sheet names: #1606 `1ef0d147`, #1620 `6602d233` and #1605 `ee298ae9`.
- **The pictures,** compared on all four channels of every pixel:
  - **`cap7` against `cap7b`** (`57ed668a` against `9952c953`): all 174 captures are equal. So the merge changed no captured page, the Drawing tab's change included. -7970847792 reports that the session's own comparison first looked at alpha only. Mine compares every channel, and agrees.
  - **`cap6` against `cap7b`:** 164 are equal. The 10 that differ are `piles` (light, dark), `old-piles` (light, dark) and `marked-piles` (light), each at both sizes.
  - **`shots-r6` against `shots-r7`:** 81 of 87 are equal. The 6 that differ are the five Piles pictures and `clay-light-v26-piles`.
  - **What did not change:** `shots.json`, and `measure-r7.json`, which equals `measure-r6.json` byte for byte.
  - **Every run** is version 1.0.1.90 at 150 % (144 DPI), with every scenario settled: A 118, B 20, C 20 and Abefore 16. The models in `page-1132/models` equal `cap7b`'s.
  - **The pictures I looked at,** round 7's, in `shots-r7`: `clay-light-piles`, `clay-dark-piles`, `clay-light-marked-piles`, `clay-light-old-piles`, `clay-dark-old-piles`, `clay-light-v26-piles` and `clay-light-v26-pile-types`. In them:
    - Platform follows Toe, with 0.50 on A-01 to A-03 and blank on B-01 and B-02.
    - Markers 1 to 3 sit on its header, on A-01 and on B-01.
    - The old workbook shows it after Toe, empty and unmarked.
    - v26's Piles, drawn above the mock, keeps Cut-off, Toe and Cap top together.
- **The sheet's changed lines hold at `9952c953`.** They are lines 5, 11, 15-16, 20, 28, 48, 53, 83, 116, 122, 130, 134, 138 and 140 of `stage4-r7.md`; line 170 is R7-1. They cite:
  - `RebarXTables.cs:126-127`, `:295`, `:305-306`, `:308` and `:309`, and row 1's precedent `:230`, `:233` and `:238`, each "Appended last";
  - `TableEditorSamples.cs:154` and `PileInput.cs:211-213`;
  - `Fixtures.cs:167` and `RebarXScenarios.cs:198`, `:217` and `:218`;
  - `RebarXDerived.cs:12-13`, and `TableRecord.cs:667-669` and `:982`;
  - the 174 captures and the 87 composed files.
- **The concept section, against v26 and UI quality's read** (#1132 -7969736447):
  - **The mapping:**
    - v26 groups Settings as From the code, Bars ("stock, laps, and how the bars are cut and placed") and Project specs ("the project's own values; a pile type may override them") (`v26.html:842`).
    - Project specs holds Cover (`:836`).
    - The drawing's notes say "Steel grade: from the project, not set here" (`:816`).
    - The title block is on the Drawing page (`:330`, `:634`).
    - Piles' headers are Pile, Type, Easting, Northing, Cut-off, Toe and Cap top (`:419`).
    - The rows count 10 + 2 + 3 + 2 + 1 = 18 inputs.
  - **Item 1:**
    - v26 draws «Later · #344» (`:440`), «decided» (`:487`) and «fixed» (`:843`).
    - Main draws no badge: `git grep -i badge` finds none in `platform/mbi.platform/Window/Table` or `modules/rebarx/mbi.rebarx.ui`.
    - It is filed as #1289 -7969596623, item 1.
  - **Item 2:** #1291 -7904100550 (2026-12-21) is the owner's «By who decides (Recommended)».
  - **Item 3:** matched. #1132 -7969869990 holds the ruling.
  - **Item 4:** v26's third header is "Unit or other choices" (`:840`) and main's is "Unit" (`TableRecord.cs:37`). It is filed as -7969596623, item 2.
  - **Item 5:**
    - v26's chip on Settings reads SETTINGS: the chip's `<b>Settings</b>` (`:848`), set in capitals by its style (`:160`).
    - The reference card says "Each option below then shows its source in grey" (`:445`).
    - The chip, the card and the sketch are gap 12 of #1289 -7903853962.
    - The type, the line and the grey Source are item 3 of -7969596623.
  - **Item 6:**
    - v26 writes thousands separators (`toLocaleString('en-US')`, `:272`, `:440`), a true minus (`:512`) and grouped coordinates, "512 340.200" (`:419`).
    - #1395 (open) holds the separators, and #1377 (open) the grid's look and units. -7969596623's item 4 holds the minus and the grouping.
  - **"its two corrections are the last two items":** the read's verdict is "two differences to settle and one fix to the record".
    - Its fix to the record is item 6.
    - The difference it calls "settled the wrong way" is item 7.
    - The other difference, Platform, it called "rightly held for the owner", and the coordinator ruled on it.
  - **The owner's split:** under #1644 -7970010243 and the coordinator's four rulings (#1289 -7970104138), all seven items are content, measured against v26. None of them is shell.
- **`question.json`:** Q1 B's words and the third question's are its only changes from round 6.
- **The project's rules:** the mock never merges, takes no version and adds no release note.
- **The profile's own axes:**
  - No control is drawn by hand this round.
  - Nothing new runs on Excel's thread.
  - Every RebarX state is still built through `Open1132`.

### 5. Not checked

- **Round 8:**
  - the merge of #1607's head (`9f3293a9`);
  - the scroll (`413f0f4c`);
  - `cap8` and `cap8b`;
  - the pictures now in `page-1132/shots`. Eight of them, all Pile types, now differ from `shots-r7`. I reviewed round 7's pictures from `shots-r7` and the captures.
- **Earlier rounds' "pixel for pixel" claims.** -7970847792 reports a comparison that looked at alpha only. Any claim made with it was never tested for colour. I checked round 7's claims only.
- **The build and the tests:** not run, as the brief says. I read the 21 rows and #1651's rows as text, and ran none of them against the new column order.
- **A build without the 18 columns** (Q2's A): from the sheet only.
- **The dry page in a browser:** I read it as text and through `build.py` only.
- **Tooltips, a screen reader, 100 % and 200 %:** not checked, as in round 6.

**Summary:** must fix 0, should fix 1 (R7-1), optional 5 (R7-2 to R7-6).
