## #1132 step 3, stage 5 round 6: independent review of the mock-up at `e5b61b50`

Code paths are relative to the worktree at `e5b61b50`. The record, the page's builder and the captures are in the session's scratchpad.

I did not draw this mock-up. What I read:
- the brief, the skill `mbi-design` (stage 5, the eleven axes) and the profile `.claude/mbi-design-profile.md`;
- in `page-1132/record/`: stage4-r6.md, dispositions-r5.md and review-r5.md, and the earlier reviews where I followed a finding back;
- the mock's diff against the main it holds (`git diff 0e05b212...e5b61b50`: 12 files), round 6's two commits (`0bbb656d`, `9cfe4a68`), its two merges (`da3735ef`, `e5b61b50`, read with `git show --cc`), and the files they change;
- `build.py`, `measure.py`, `measure.json`, `contrast.py`, `shots.json`, each capture folder's `capture.json`, the gallery's `cap6/A/markers.md`, and the dry page `dry1132r6/`: `index.html` as text, and `question.json`, which I compared with `dry1132r5/question.json`;
- the open PRs: `gh pr list`, `gh pr view`, `gh pr diff`, and #1607's `RebarXResults.cs` at its head (`9b36067b`) through a `gh api` read.

I looked at the pictures named below. I measured the raw captures in `cap6/A`, `cap6/B` and `cap6/C` with my own scripts: gridlines, ink extents and colours.

Git and GitHub were only read: `log`, `show`, `diff`, `ls-remote`, `gh pr list`, `gh pr view`, `gh pr diff` and a `gh api` GET. I ran no build, no test and no gallery, and posted nothing. My crops and scripts went to a scratch folder of my own. I have deleted it, and this report is the only file left.

Pixel numbers are raw capture pixels at 150 %. At 1100 the four columns run from x 530 to 1674; at 600, from 51 to 924. At 2026-12-22 22:01Z, `git ls-remote` gave main at `0e05b212`, the main the mock holds, and the mock's branch at `e5b61b50`.

**In short**

- **Round 5:** R5-1 to R5-7 are fixed in the code and the pictures, as dispositions-r5.md says. Three of its sentences say more than was done:
  - marker 2 "now reads derived", and the third question "no longer says the italic CSL count" (R6-1);
  - R5-4's "as the grid's does" (R6-5).

  The earlier rounds still hold.
- **Round 6's own changes are right:**
  - the CSL count's derived look, measured from the pixels in both themes, and the legend line;
  - the three ways a refused paste now clears;
  - «↓» held to its value by a no-break space;
  - the two merges of main;
  - `settings-new-top` under A, B and C;
  - Q1's line counts and B's cut Sources, now asserted.
- **New:** no must fix, no should fix, 5 optional.
  - **R6-1.** Marker 2's words in the code, the third question and two lines of the disposition still describe round 5.
  - **R6-2.** B's "three" cut Sources is true, but its check sees only the rows in view. One row out of view stays whole under B at 600 by a pixel or two.
  - **R6-3.** #1607 puts three result columns after Pile types' last column, which is the mock's Test pile. It is not on the collisions line.
  - **R6-4.** Row 5 cites `Inputs.cs:885-930`, round 5's line range. The merges moved those lines to `:934-979`.
  - **R6-5.** Small words: marker 1 names two headers and boxes one; one marker leaves out «↓»; the record's paste clears where the grid's does not.
- Nothing sends the proposal back to stage 4.

### 1. Round 5, finding by finding

| Finding | Verdict | Evidence |
|---|---|---|
| R5-1 (should fix) | Fixed in the code and the pictures. Some of its words are not changed (R6-1). | `RebarXDerived.cs:89-98`: the CSL fallback takes `FallbackKind.Derived`, as Pile count does at `:83-88` (#1562). The method's summary says why (`:50-52`). `pile-types`, `marked-pile-types` and `pile-types-problems` draw P1's 4 and P4's 5 in italics with no «↓», in the Pile counts' ink. My own reading of P1's row at 1100: derived (61, 61, 58) on (250, 249, 245), **10.34:1**, in Clay light; (194, 192, 182) on (38, 38, 36), **8.31:1**, in Clay dark. These are Clay's mutedForeground tokens, 3D3D3A and C2C0B6. Inherited (Cover's 75 «↓») is 4.58:1 and 5.38:1, and typed is 17.50:1 and 14.39:1. All agree with `contrast.py`. The page's words (`build.py:397-404`) and its marker table say "derived". |
| R5-2 (should fix) | Fixed. | The mock holds today's main, `0e05b212`, still main at 22:01Z. `da3735ef` merged `85eb62cd`. Its one conflict, in `RebarXDerived.cs`, keeps `Derived` on both counts. `e5b61b50` merged #1630 and #1582 with no conflict. Every capture is from version 1.0.1.90 at 150 % (144 DPI), settled, taken 21:35:54Z to 21:36:49Z, after `e5b61b50` (21:33:14Z): A 118, B 20, C 20, Abefore 16. Bar shape reference shows BS 8666:2020 in Value and BS 8666:2005 in Unit. Widths are unchanged: under A and C, 209, 168 and 543 px at 1100, and 209, 168 and 273 at 600; under B, 237, 168 and 515, and 237, 168 and 245. `build.py:231-238` asserts the title row's lines, and `build.py` asserts B's cuts (R6-2 says what that covers). #1626, #1595 and #1599 are still open drafts on the files the sheet names: #1626 on 7 of the mock's 12, #1599 on `RebarXScenarios.cs`, #1595 on `PileScheduleBuilder.cs`. `TableDefinitionTests.cs:243-252` lists #1132's unread columns and #1582's. One open PR is missing (R6-3). |
| R5-3 (optional) | Fixed. | The comment at `TableRecord.cs:831-836` says what `:849` does: only a list of three or more choices has its other choices counted whole. The page (`build.py:414-417`) and the sheet's row 24 say the same. In `settings-picked-detailing`, Ring distribution's Unit reads "Even with both ends ·" over "From top": no line starts with "·". |
| R5-4 (optional) | Fixed. Its words claim more than the code does (R6-5). | The paste reader reports each read: refused at `:1035`, worked at `:1039`. The record's callback (`:615`) calls `RefusePaste` or `ClearPasteRefusal`. `RefusePaste` (`:651-665`) saves the row's two tooltips the first time it refuses that row. `ClearPasteRefusal` (`:669-678`) gives them back and colours the rows again. A typed refusal clears it first (`:635`), and so does the editor closing (`:682`). No path leaves a refusal behind, since the editor cannot reach another row or grid without closing. This cannot be drawn. |
| R5-5 (optional) | Fixed. | `RebarXScenarios.cs:171` opens a new project's row (`NewProjectRow()`, `9cfe4a68`), drawn under A, B and C at both sizes. My scan of the Source ink: Spiral lap's at 600 is 244 px, whole under A and cut under B, its "…" ending at x 917. Ring lap's at 1100 is 511 px, whole under A and cut under B (502 px, ending at x 1666). Verticality tolerance's at 600 (in `settings-new-design`) is 236 px, whole under A and cut under B. The page names the right pictures: B's third, then B's second. |
| R5-6 (optional) | Fixed. | `HeldMark` (`:57`) is U+00A0 followed by "↓". `RecordValueCell.GetFormattedValue` (`:1058-1074`) puts it in place of a trailing " ↓". `TableCellWords.Shown` (`TableEditorCells.cs:78`) adds the mark only to what is drawn and what is measured (Display and PreferredSize). So a copy, the formatting and the screen reader get no mark, and the swap never reaches them. `FirstChoice` measures the first choice with `HeldMark` (`:969`). A no-break space is as wide as a space, so no width moved. |
| R5-7 (optional) | Fixed. | `stage4-r6.md:66` cites `TableRecord.cs:492`, which is `ShowCellToolTips`. The page's "Found and filed" list holds #1610 (`build.py:448-456`). `stage4-r6.md:53` names the four runs and says what round 5's three check folders were for. |

**The earlier rounds still hold:**
- **S7:** Verticality tolerance's Source reads "The engineer; blank = 75, for 1:75" (`RebarXSettings.cs:108-109`).
- **S8:** Piling method has no Source (`:105`). Over-casting's and CSL tube projection's say only what a blank takes (`:106`, `:112`).
- **S9:** Coordinate grid has no Source (`:135`).
- **S10:** the headers "Maximum spacer level spacing" (`RebarXTables.cs:152`) and "Setting-out piles" (`:256`).
- **N4:** the editor's CRLF goes back to LF, and the row takes its height at once (`TableRecord.cs:686-687`, `:700-701`).
- **N10:** Drawing sheet's line is main's (`RebarXSettings.cs:36`).
- **N11:** "a typed count is 0 (none) to 16" (`RebarXTables.cs:270`) matches V-01's limit (`PileScheduleBuilder.cs:37`, `:245-247`).
- **R4-1, R4-3 and R4-4:** Unit's rule; one guarded read of the clipboard; a paste that goes in through `TextBox.Paste` (`:1040`), so Ctrl+Z takes it back.
- **The CSL fallback's limits:** nothing for a Diameter that is blank, text, 0 or less, or above 10000 mm (`RebarXDerived.cs:95`), as V-01 checks it (`PileScheduleBuilder.cs:210-211`).

### 2. New findings

#### Optional

**R6-1. Marker 2's words in the code, the third question and two lines of the disposition still describe round 5.** Axes 5 and 7.

- **Where:**
  - `tools/gallery/RebarXScenarios.cs:218`, marker 2 of `marked-pile-types`, and the run's marker list, `cap6/A/markers.md:300` and `:311`;
  - `build.py:520`, the third question, and `dry1132r6/question.json`;
  - dispositions-r5.md:7 and `:12`, and its R5-2 line "Captured again", which the page shows;
  - `RebarXDerived.cs:12-13`, the class summary.
- **What is wrong:**
  - dispositions-r5.md:7 says "Marker 2 now reads 'derived'". The code still reads "A blank CSL tube count: the rule's count for Ø1200, inherited (row 18)", and the gallery's list for this run repeats it. The page's marker table comes from the sheet (`stage4-r6.md:117`) and says "derived", so the owner reads the right word.
  - dispositions-r5.md:12 says "The third question no longer says 'the italic CSL count' alone." Round 6's third question is round 5's, word for word. "Italic" is true of the derived look too, so the question is not wrong; the disposition is.
  - The disposition says the pictures show «Typed · Inherited ↓ · Derived» above Settings and Pile types. Settings shows «Typed · Inherited ↓» (`settings-blank-design`, `settings-blank-sheet`, 1100), as it should, since no Settings value is derived.
  - The class summary lists "a pile type's blank Cover, Bottom cover and Pile count". It leaves out the CSL count, which the method's summary (`:50-52`) adds.
- **Evidence:** the lines above. The two `question.json` files' third questions compare equal, options included.
- **Fix:**
  - Marker 2 says "derived".
  - The third question says "the CSL count worked out", or the disposition says the question is unchanged.
  - The legend line reads «Typed · Inherited ↓» above Settings.
  - The class summary adds the CSL count.

**R6-2. B's "three" cut Sources is true, but its check sees only the rows in view. One row out of view stays whole under B at 600 by a pixel or two.** Axes 5 and 9.

- **Where:** Q1 B's cost (`build.py`'s Q1, `question.json`); `build.py`'s check that B cuts exactly three more; `measure.py`'s `cuts`, made from `settings-new-top` and `settings-new-design` only.
- **What is wrong:** at 600, eight rows of Design and code lie between the two views: new-top ends at Cover, and new-design starts at Concrete grade. Three of the eight have a Source:
  - Bottom cover's (400 px of ink) and Bars past zone change's (272 px) are cut under every option.
  - Minimum clear spacing's, "Default: MNL-66 drilled pier detail", is 231 px of ink. It is drawn whole at 1100 under A and B.
  - Under B at 600 a Source's ink starts at x 684 or 685, and the cut Sources' "…" end at x 917 at most. That leaves room for about 235 px with the side bearings, and the whole text needs about 233.

  So it stays whole, but by only a pixel or two, which is within what pixels can tell. Nothing draws it or asserts it. If it is cut, B cuts four Sources, not three. Round 5 called "three" exact for all of Settings, but it weighed Detailing and fabrication's rows, not this one.
- **Evidence:** my scan of `cap6/A` and `cap6/B`, `settings-new-top`. At 600 under B, the "…" of Bar mass's Source ends at x 914, Minimum lap's at 914, Spiral lap's at 917 and Cover's at 915. Verticality tolerance's 236 px are cut under B (`settings-new-design`).
- **Fix:** do one of these:
  - draw Design and code at 600 from Bottom cover, under B at least, and let `measure.py` search it, so the count covers every row;
  - have the gallery write each Source's measured width beside its cell's, for every option;
  - say "three of the Sources drawn".

**R6-3. #1607 puts three result columns after Pile types' last column, which is the mock's Test pile. It is not on the collisions line.** Axis 10.

- **Where:** `stage4-r6.md:163-169`, the collisions.
- **What is wrong:**
  - #1607 is open and mergeable. It is not a draft, and it waits on #1644. It adds Mass per pile, Mass and Checks to Pile types after the table's last column: `RebarXResults.cs` at its head takes `schema.Columns[schema.Columns.Count - 1].Header`.
  - Its description says the results come after Bottom cover. The mock appends CSL tube count and Test pile last (`RebarXTables.cs:238`). So once both land, the results follow Test pile wherever the 18 columns show. In a build that leaves them out (Q2's recommended option), they follow Bottom cover.
  - It shares no file with the mock, but it changes the page the mock draws: `pile-types`, `marked-pile-types` and `pile-types-problems`. Its three derived columns sit beside the CSL count, and its Checks will count V-01's errors on CSL tube count.
- **Evidence:** `gh pr view 1607` lists 22 files, none of them the mock's. `RebarXResults.cs` at `9b36067b`, `Column`.
- **Fix:** add #1607 to the collisions line. It shares no file. Its results follow the last column, which is Test pile once the UI PR lands. Whichever lands second draws Pile types again.

**R6-4. Row 5 cites `Inputs.cs:885-930`, round 5's line range.** Axis 1.

- **Where:** `stage4-r6.md:134`.
- **What is wrong:** those were the lines at `0a81c0a5`, and #1602 and #1582 moved them. At `e5b61b50`, #1132's `…OrDefault` block is `:934-979`: its comment at `:934`, `CslTubeDiameterOrDefault` at `:943`, `VerticalityToleranceOrDefault` at `:979`. Lines 885 to 930 now hold `LapLength` to `BottomCover`. `stage4-r6.md:12` says the line numbers are the mock's at `e5b61b50`.
- **Evidence:** `Inputs.cs` at `0a81c0a5` against the file at `e5b61b50`. Every other line the sheet cites holds what it says (§3).
- **Fix:** `Inputs.cs:934-979`.

**R6-5. Small words.** Axes 5 and 7.

- **Marker 1** of `marked-pile-types` (`RebarXScenarios.cs:217`, and `stage4-r6.md:116`) reads "The two new columns' headers", but its box holds only CSL tube count's header. Test pile's header, beside it, has no box (`clay-light-marked-pile-types`, 1100). **Fix:** box both, or say "CSL tube count's header; Test pile's beside it".
- **`RebarXScenarios.cs:198`** reads "A blank option: its first choice, in italics (rows 8, 17)". The sheet (`stage4-r6.md:109`) adds "with its «↓»", and the picture shows the mark. **Fix:** add "with its «↓»" to the code's words.
- **The record's paste clears where the grid's does not.** `TableRecord.cs:667-668` and dispositions-r5.md say a read after a refusal clears it "as the grid's does".
  - The grid clears only when the clipboard holds text: `PasteFromClipboard` returns at `TableEditor.Input.cs:336` before `PasteText` reaches `ClearRefusal` (`:152`).
  - The record clears on every read that works, empty or not (`TableRecord.cs:1039`).

  The record's way is the better one, since the busy words are no longer true. Only the words claim the two are the same. **Fix:** say "on any read that works; the grid's waits for text".

### 3. Checked and found fine

- **The legend line,** from the pixels of `pile-types` at 1100:
  - "Typed" is 17.50:1 and 14.39:1, "Inherited ↓" 4.58:1 and 5.38:1, and "Derived" 10.34:1 and 8.31:1, the same inks as the cells. The dots between them are 9.89:1 and 8.20:1.
  - It names all three kinds above Pile types and «Typed · Inherited ↓» above Settings' blank states.
  - It is absent above a new project's states, which show only typed values: `TableView` shows it only where an inherited or derived value shows.
- **The derived count beside Pile count** (`marked-pile-types`, 1100): P1's 4 and P4's 5 share the ink and italics of the Pile counts 2, 2 and 1. The typed 0 (P2) and 6 (P3) stand upright, and the inherited covers are lighter, with «↓».
- **The merges, as text:** `da3735ef` resolved `RebarXDerived.cs` with `Derived` on both counts, and kept #1555's and #1602's words in `Inputs.cs`. `e5b61b50` has no conflict hunk.
- **#1602 against the fit:** Bar shape reference's list has two choices, and "BS 8666:2005" fits Unit's 168 px on one line. No width moved.
- **`settings-new-top`:** a new project's row, captured after `9cfe4a68`. It has no problem lines above the table, and no legend, since nothing shows inherited or derived.
- **Q1's costs,** against the pictures and `measure.json`:
  - Lines in Value and Unit, for blank, picked and refused: A 1 and 2, 2 and 2, 1 and 3; B 1 and 2, 1 and 2, 1 and 3; C 1 and 1, 1 and 1, 1 and 2. `build.py:231-238` asserts them.
  - Under B, Value is 28 px wider and Source 28 px narrower at both sizes.
  - The cut Sources, by row top. A and C cut Longitudinal lap's at 1100 (421). At 600 they cut Bar mass's, Minimum lap's, Longitudinal lap's, Ring lap's and Cover's (253, 295, 421, 505, 547).
  - B adds Ring lap's at 1100 (505), Spiral lap's at 600 (463), and Verticality tolerance's in new-design at 600 (371). Nothing else is cut in new-design. My own scan agrees.
- **`measure.py`'s rules:**
  - The cut rule (the last 9 px of ink no taller than 4 px) fits every Source drawn: none ends in a low character.
  - The title-row rule rests on no other Drawing sheet row being taller than one line. In the nine sheet states at 1100, every other row there is 42 px, and the title's is 42, 61 or 81.
- **The sheet's other citations,** at `e5b61b50`:
  - `TableRecord.cs:57`, `:456`, `:492`, `:493`, `:495`, `:532`, `:561`, `:669`, `:831`, `:849` and `:981`; `TableEditor.Input.cs:344`; `RebarXScenarios.cs:171`;
  - `RebarXTables.cs:126-127`, `:230`, `:233`, `:238`, `:304-305` and `:306`; `RebarXSettings.cs:90`; `RebarXDerived.cs:48-98`, `:52`, `:98` and `:103-106`;
  - Supabase at `86c813ec`: `copywriting.mdx:40-47`, `:49-55`, `:49-62`, `:140-145` and `:231`; `page-section.mdx:16-31`; `table.mdx:57-61`.
- **Classes:** row 18's words now say "derived, as #1562 gives Pile count (#1377 Q1 A)", which is what the code does. No other class changed, and none needed to.
- **Project rules:** the mock never merges, takes no version and adds no release note.
- **The profile's own axes:**
  - No control is drawn by hand this round (D16).
  - The paste reader stays on Excel's thread and catches Windows' refusal there (Rule 6).
  - Every RebarX state is built through `Open1132` with the host (#1375).

### 4. Not checked

- **Tooltips:** a script cannot open them. I read from the code only the tooltips a cleared refusal gives back.
- **The clipboard:** a busy clipboard, then a free one, then an empty one, from the code only. No capture can hold the clipboard, so the UI PR's tests are where this shows.
- **A wrap at the mark:** no drawn row puts «↓» where a line breaks. The mark is held by construction, since U+00A0 does not break, not as seen.
- **100 % and 200 %:** the profile cannot draw them. R6-2's margin is the one place a scale could change a count.
- **The build and the tests:** not run, as the brief says. I checked the merges as text.
- **A screen reader (#1610) and a high-contrast theme:** from the code only.
- **Excel's tables:** the coordinator's pass, as the page says.
- **The dry page `dry1132r6/index.html`:** read as text (To confirm, the marker table, and the review record it shows) and through `build.py`. I did not open it in a browser.
