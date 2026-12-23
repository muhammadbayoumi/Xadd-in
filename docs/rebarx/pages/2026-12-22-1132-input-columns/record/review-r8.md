## #1132 step 3, stage 5 round 8: independent review of round 8's change at `0e8f6afc`

I did not draw this mock-up. This review covers only what round 8 changed:
- the six commits from `9952c953` to `0e8f6afc`;
- the captures and pictures that changed;
- the page's changed words;
- the record: `stage4-r8.md`, `dispositions-r7.md`, the R6-3 correction and `stage5.md`;
- the row counter.

I read the brief, stage 5 of the `mbi-design` skill and `.claude/mbi-design-profile.md`. I used git and gh as the brief allows, and Python on the captures in the scratchpad to compare pixels and measure columns. I ran no build, no test and no gallery, and posted nothing. Two `git fetch` calls went beyond the brief's list: I used them to see main's and #1665's new heads. They changed no branch and no file, and I deleted the one ref they made.

**Verdict: no must fix, three should fix, nine optional.** The code, the runs and the drawn order hold. The three should-fix findings are about what the page and the sheet say, and about a collision that opened after the sheet was posted.

### What holds

**The code**
- `git diff 413f0f4c 0e8f6afc -- modules platform tools tests` changes one line: the comment at `modules/rebarx/mbi.rebarx.ui/RebarXTables.cs:307`.
- `git diff 24a0fd53 0e8f6afc` is empty, so the two trees are identical.
- `413f0f4c`'s scroll (`tools/gallery/RebarXScenarios.cs:138-141`) is the same call as the one in `pile-types` (`:124-125`), `pile-types-problems` (`:126-131`) and `marked-pile-types` (`:217-218`). The call is `ShowColumn(form, RebarXTables.HeaderOf(PileTables.Types, PileTables.TestPile))`.
  - It scrolls only when Test pile is not wholly in view (`:342`).
  - `old-pile-types` at 1100 × 640 is pixel-equal in `cap8` and `cap8b`.
- `987809a9` is the exact inverse of `8e3f7bae`: its diff equals `git diff 8e3f7bae 11ae363e`.
- #1654 (`23c2a26b`) equals #1607's last head, `1caf0a4a`, on all 13 of #1607's code files. `git diff 9f3293a9 1caf0a4a` is empty on those files.
- `86b5a718` differs from #1654 on five files: `RebarXDrawingTab.cs`, `TableView.cs`, `TableRecordTests.Kinds.cs`, `DrawingTabTests.cs` and `PageBodyTests.cs`.
  - Each difference is main's own: #1605, #1630 and #1602, which reached #1607 through `ee298ae9`.
  - The mock already held all of them.
- `413f0f4c` differs from `4f2c125b` only in the mock's 12 files, so the captures ran on exactly #1654's code.
- #1607's 27 files share none of the mock's 12.

**The ruling, drawn.** I read -7970605970 and looked at all 8 changed pictures.
- At 1100 × 640, every Pile types picture, light and dark, reads: Type, ×, Diameter, Cover, Cage length, Pile count, Mass per pile, Mass, Checks, Bottom cover, CSL tube count, Test pile.
  - The results sit right after Pile count, and both new inputs sit after Checks.
  - #1607's own record of its order, -7969865190, reads the same.
- #1607 adds results to Pile types and to the zone tables only.
  - The mock adds no input to a zone table, and Piles has no results.
  - So no new #1132 input stands before #1607's results anywhere.
- Platform follows Toe (`RebarXTables.cs:308`).
- Tab passes over the three results (`platform/mbi.platform/Window/Table/TableEditor.Input.cs:530-566`). The order therefore adds no key press between Pile count and Bottom cover.

**The pictures and the runs**
- Captures, `cap7b` against `cap8b`, compared on all four channels: 174 compared, 160 equal and 14 different.
  - The 14 are exactly the seven Pile types states, each at both sizes.
  - Alpha differs nowhere.
- `cap8` against `cap8b`: only `old-pile-types` at 600 × 400 differs, light and dark.
- Every run in `cap7b`, `cap8` and `cap8b` is version 1.0.1.90, at 144 DPI and PerMonitorV2, and every scenario was captured and settled: A 118, B 20, C 20, Abefore 16.
  - `cap8b` ran from 22:55:43Z to 22:57:08Z, after `413f0f4c` and before `aaa2d602`.
  - `markers.md` and `model-1132.json` are byte-equal to round 7's in every run, and `models/` equals `cap8b`'s.
- Pictures, `shots-r7` against `shots`: 79 of 87 are equal and 8 differ, as claimed.
  - The eighth is v26's Pile types comparison.
  - Its concept half moved by at most 27 levels, with no pixel over 32: that is re-encoding.
- `measure-r8.json` equals `measure.json`.
- `docs-1132` equals the built page. #1631 at `b5f8f49c` holds the same 125 files; nine text files differ only in line endings.

**The page's words**
- The intro matches how each item settles.
  - Two items are matched in the mock: 3, Platform, and 7, the two inputs.
  - The others are filed on #1289, #1377 or #1395, or settled by an answer (#1291).
- The mapping row names v26's columns as they are drawn in `docs/rebarx/pages/2026-12-16-piles-module-concept-v26/v26.html`.
  - That file's Pile types table has Mark, Diameter, Cover, Cage, Piles, Steel per pile, Total and Checks.
  - #344's later inputs come after Checks.
  - v26 has no Bottom cover.
- The page says nothing reads CSL tube count or Test pile yet. That holds: in `modules`, nothing reads `PileTypeRow.CslTubes` or `.TestPile` beyond V-01 (`PileScheduleBuilder.cs:244-247`).
- The paste rule is where the page says it is, `TableEditor.Input.cs:137-176`. How far it reaches is in R8-4.

**The record**
- Every claim on `stage4-r8.md`'s changed lines holds at `0e8f6afc`, except where a finding below says otherwise. The changed lines are 1, 3, 5, 11-12, 14-25, 32, 50, 51, 57, 134, 174-175, 184 and 186.
- The posted comments equal their files, apart from a trailing newline. They are -7971294513 (edited at 23:20:30Z), -7971276235 and -7969940328.
- `stage5.md` carries round 7's review word for word.

**The counter**
- It reproduces every claimed count:
  - 21 rows in 7 files at `0e8f6afc`;
  - 23 in 7 at `ce826907`, and also at #1597's last head, `c3a4ad61`;
  - 23 in 8 at #1651's `b8fc3086`;
  - 25 in 8 on the merge `bbdb6d02`.
- My own search found no positional Piles row that it misses:
  - **Tests:** `Sheet.Read`, `ReadNamed` and `ReadUnder`, `Store` dictionaries, `object[]` literals and index writes.
  - **The gallery:** `TableEditorSamples.Pile()` fills Platform by name, and `RebarXScenarios.cs:510-511` index Pile types, not Piles.
  - **Production:** `PileInput` reads Piles by name and writes none.
  - **The core's tests:** they read JObjects by name, and `PileRow`'s `platform` is its last optional parameter (`Inputs.cs:1241-1242`).
- The docs pages' measuring programs have 8-value rows, but no project builds them, as round 7 found.

**The other axes, on round 8's changes**
- **Values and contrast:** round 8 types no value and adds no colour. The results' derived look is main's (#1562, #1607).
- **Native-first and Excel's thread:** nothing new is drawn.
- **Cost:** no request is added. The scroll runs in the gallery only.
- **Smallest size:** Type stays frozen at 600 × 400 in every picture, so nothing that identifies a row is cut. R8-1 covers what else that size hides.

### Findings

**R8-1, should fix: the page names one cost of the ruling. At the minimum size there is a second, and no picture shows it any more.**
- The ruling itself is not in question; the page's account of its cost is. Item 7 says "The rule has one cost", meaning the paste.
- **Round 7.** Every Pile types picture at 600 × 400 showed the table as it opens. CSL tube count and Test pile were in view.
  - The rows' lines end at x = 836 in `cap7b`, where the last column ends.
  - The view runs to x = 950: the lines run that far in `cap8`.
- **Round 8, before the scroll.** With the three results in front of them, the inputs open past the edge. The capture is `cap8/A/RebarX-clay-light-1132-old-pile-types-600x400.png` in the scratchpad, taken at `9f3293a9`.
  - Bottom cover ends at x = 872.
  - CSL tube count is 126 px wide and shows 78 px: its header is cut, and its right-aligned values are out of view.
  - Test pile, 74 px wide at x = 998-1072, is wholly out of view.
  - `stage4-r8.md:17` records this, but as the reason for the scroll, not as a cost.
- **Round 8, after the scroll.** In round 7, `ShowColumn` did nothing at 600, because Test pile always fit. It now scrolls all four Pile types states, and `413f0f4c` added the fourth.
  - No picture shows how Pile types opens at the minimum size.
  - In v26's comparison, v26's table appears as it opens, beside the mock's table scrolled: Diameter is out of view and Cover is cut to 14 px (x = 207-221).
- Q3 asks the owner to confirm "the placements … as drawn".
- **Fix:**
  - Name the second cost in item 7. At 600 × 400 the two new inputs open past the edge and need a scroll. Placed before the results, they would end at x = 836, as round 7's captures show: 114 px inside the view.
  - Let one picture show the table as it opens. `cap8`'s capture is already taken.
- Axes 5, 7 and 8.

**R8-2, should fix: #1665 is not on the collisions line. It changes how every grid in the mock is drawn, and it shares three of the mock's files.**
- #1665 is a draft for #1377's task 3.
  - It opened at 23:35:55Z, after the sheet's last edit at 23:20:30Z.
  - Its RebarX part was committed at 23:47:48Z, as `728bcb5b`.
- The three files it shares with the mock:
  - `platform/mbi.platform/Window/Table/TableEditor.Input.cs`: its `Widen`, near `:841-870`, away from the paste rule;
  - `modules/rebarx/mbi.rebarx.ui/RebarXTables.cs`: `Millimetres` becomes internal;
  - `modules/rebarx/mbi.rebarx.ui/RebarXDerived.cs`: From–to's unit.
- `git merge-tree` of `0e8f6afc` with `728bcb5b` is clean.
- What it changes in every picture:
  - a header shows its unit;
  - a number header stands on the right;
  - the columns fill the width.
- In Pile types, six headers before CSL tube count gain a unit:
  - Diameter, Cover, Cage length and Bottom cover take "mm" (`RebarXTables.cs:112-115`);
  - the two masses take "kg" (#1665's `RebarXResults.cs`).
  - The wider headers push the two inputs further past the 600 × 400 view (R8-1).
- Item 6 on the page leaves units in the headers to #1377, and #1665 is that work, in flight.
- **Fix:**
  - Add #1665 to the collisions line: which lands second, and what each then draws again.
  - Link it from item 6.
- Axis 10.

**R8-3, should fix: in `pile-types-problems`, P3's Checks is drawn blank, but the build will count «1 error» there.**
- `stage4-r8.md:51` lists Checks on P1, P2, P4 and P5, and says nothing of P3. P3's Test pile is "Yse", and the cell is marked.
- The mock passes Test pile to the core as Yes or No:
  - `PileInput.cs:203` compares the option with Yes;
  - `Inputs.cs:1045` takes a `bool testPile`.
- So the core never sees "Yse". Checks counts only the core's issues that name the type (`RebarXResults.cs:406-426`).
- Stage 3 settled otherwise (`stage123.md`, Stage 3, point 1): the core takes a `TestPile` option, and V-01 refuses a value outside it.
  - V-01's issue names the type (`PileScheduleBuilder.cs:1971`).
  - So under the core PR, P3 shows «1 error», just as P2 does for its CSL tube count of 20.
- Round 8 is the first round to draw Checks, so it is the first time the mock's stand-in for the core shows in a picture.
- **Fix, either of:**
  - one sentence on line 51: P3's Checks is blank because the mock passes Test pile as Yes or No, and the core PR makes it «1 error»;
  - make the mock pass the option, and capture again.
- Axis 5.

**R8-4, optional: the page states the paste cost more narrowly than the probe found it. It never states it more widely.**
- Item 7 leaves out what the refusal says: «Error: [words pending #296]». So the window does not say why, which is the probe's own point (#1643 -7970715628).
- Item 7 says "a block pasted from Excel". The rule refuses any pasted tab-separated block, wherever it was copied from (`TableEditor.Input.cs:137-176`).
- Item 7 says a block that "spans the results". A block that only reaches into them is refused too. The probe's `30⇥80` at P1's Pile count is refused at Mass per pile.

**R8-5, optional: the dash sentence in `stage4-r8.md:51` blames P4's and P5's diameters, which are not the whole cause.**
- P4 and P5 are made with only a Diameter and a Cage length (`RebarXScenarios.cs:513-519`), as `pile-types`' P4 is (`:294-302`).
- That P4 shows the dash with a valid Ø1500 (`stage4-r8.md:50`).
- Only P1's dash is its diameter's doing.

**R8-6, optional: the record gives the wrong reason for the revert.**
- It is worded three ways:
  - "when its tests failed on main" (`stage4-r8.md:5`);
  - "when main's tests failed" (`:174`);
  - "when main's tests failed on the merge commit" (`dispositions-r7.md:28`).
- `23c2a26b`'s message says main's run "had crashed in Platform.Tests' x86 test host (#1622's flake)". The same tree had passed as the PR's own run.
- "Its tests failed" blames #1607's tests.

**R8-7, optional: the footer names the wrong commit for the captures.**
- It says the pictures are captures of the mock "at 0e8f6afc, which holds today's main".
- They were taken at `413f0f4c`, as `stage4-r8.md:57` says: the same code apart from one comment.
- Main is now `fc858ea8`.

**R8-8, optional: `dispositions-r7.md:28-29` went out of date three minutes after it was posted.**
- Posted at 23:09:31Z, it says two things:
  - #1378 part 2 "comes back as a new PR";
  - the mock "merged today's main (`ff542c42`)".
- #1654 merged at 23:12:38Z.
- The page embeds those lines word for word with no dated note. The R6-3 correction does carry one.

**R8-9, optional: the R6-3 correction says too much.**
- `dispositions-r6.md:18` says "these lines were stale when posted".
- Line 15 was: `e2d2559d` moved #1607's results at 22:17:00Z, before the post at 22:22:11Z.
- Line 17, "Main has no result columns yet", stayed true until #1607 merged at 22:56:51Z.

**R8-10, optional: when a Piles entry has no braces, the counter's dictionary form reads the next entry.**
- `docs/rebarx/pages/2026-12-22-1132-input-columns/count_piles_rows.py:91` (on #1631) takes the first "{" after `[PileTables.Piles] =`, wherever it is.
- At `tests/RebarX.UI.Tests/Fixtures.cs:110`, the entry is `[PileTables.Piles] = PileCells().ToArray(),`, so the brace it takes is Caps' entry, on `:111`.
- No count changes today.

**R8-11, optional: "if they merge first", at `stage4-r8.md:174`, no longer holds for #1597.**
- #1597 merged at 23:39:07Z as `fc858ea8`, whose tree is its head `c3a4ad61`'s.
- Main now holds 23 positional Piles rows in 7 files, and will hold 25 in 8 if #1651 lands before the UI PR.
- Main still shares no file with the mock, and `git merge-tree` of `0e8f6afc` with `fc858ea8` is clean.

**R8-12, optional: row 1's class does not say who decided.**
- `stage4-r8.md:134` keeps the class "N (owner)", but the row now cites two coordinator's rulings: round 7's on Platform, and this round's on Pile types (-7970605970).
- Neither is the owner's answer.
- "N (owner; the coordinator's rulings)" would say who decided.

### Not checked
- How #1665's grids would look on these pages: nothing draws them yet.
- What only a live window shows, such as a tooltip or a scroll made with the keyboard. I read these from the code only.

### Summary
- Must fix: 0.
- Should fix: 3 (R8-1, R8-2, R8-3).
- Optional: 9 (R8-4 to R8-12).
