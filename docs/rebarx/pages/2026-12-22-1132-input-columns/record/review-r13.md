## #1132 step 3, stage 5 round 13: independent review of round 12's change

Scope: round 12's change only. That covers:
- the builder's patch (`$S/page-1132/patch_build_r12.py`, which gives `$S/page-1132-r12/build.py`);
- the page `$S/dry1132r13` and its `question.json`;
- the record: round 12's review and answers (-7976069629, -7976075921), round 12's sheet (-7976084706, `record/stage4-r12.md`, and its maker `make_stage4_r12.py`), the dated notes on #1289 (-7974525279) and #1644 (-7974525784), and #1631's head.

I did only reads in the worktree, at `b7248398`. Every build and replay ran on copies in `$S/rev13`. Main and the PR heads were read at 02:36:55Z.

### What holds

- **The posts.** Nine posts each equal their file in the record: -7976069629, -7976075921, -7976084706, -7974525279, -7974525784, -7974516739, -7975283389, -7975258874 and -7975160843.
  - The review was posted at 02:13:50Z, the answers at 02:14:05Z and the sheet at 02:14:25Z.
  - The two notes were edited at 02:13:51Z and 02:13:52Z.
- **The builder.** Round 11's `build.py` with `patch_build_r12.py` (given 7976084706 and 7976075921) gives `$S/page-1132-r12/build.py` byte for byte. `$S/docs-1132/build.py` is the same file.
- **The page.**
  - A copy of `$S/page-1132-r12`, run with the brief's command and `--out` in my own folder, prints "574 KB, 87 pictures, 13 quotes, checks clean" and exits 0. Its `index.html` and `question.json` are byte-equal to `$S/dry1132r13`.
  - A copy of `$S/docs-1132`, built with its README's command and its `models/`, gives the same two files.
  - `shots` and `measure.json` equal round 11's, so no picture changed.
- **#1631 at `92aa5cb2`** (a draft). Its page folder holds 146 files:
  - 135 are byte-equal to `$S/docs-1132`, and 11 differ only in CRLF, under the repository's `* text=auto`.
  - Its README keeps both sheet makers and their inputs.
  - Its three checks pass.
- **The sheet and the review section.** `make_stage4_r12.py`, replayed on a copy, gives `stage4-r12.md` byte for byte. `make_stage5.py` with the 22 round files and their ids gives `stage5.md` byte for byte.
  - The sheet's opening paragraph names each review, answer and earlier drawing once, against #1132's comment list: 12 reviews, 12 answers and 11 earlier drawings.
  - Its new lines say what round 12 did (but see R13-3 and R13-4).
  - Round 11's cites still stand at `b7248398`. I checked `RebarXDerived.cs:42`, `RebarXTables.cs:494` and `:111-122`, `TableEditor.Input.cs:344` and `RebarXContent.cs:981`.
- **R12-1, done.** Long values now names its sources and says the weighing is the session's own. To confirm's «A long text wraps» points at it ("with its sources and the session's own weighing").
  - Supabase's `table.mdx@86c813ec:59` allows both wrapping and truncated text in a cell. `:57` and `:61` are about column widths and a sideways scroll on small screens.
  - Windows' typography ("Typography in Windows", updated 2026-07-14) says how to cut text that runs out of room. Its "Clipping and ellipses" section wraps text where multiple lines are enabled, which is the Do line the sheet's row 24 quotes.
  - Neither source weighs allowing more lines against keeping one. So "let a cell's text wrap" and "no source weighs a taller row …" are both true.
- **R12-2, done.** The page says the four gaps were ones "this page had said #1377 holds" (`build.py:755-756`). #1644's pointer carries the dated note.
- **R12-3, done.**
  - The question numbers hold:
    - Settings (-7973465530): 1 is the row height, 2 the cell fill (G4), 3 the headers (G21/G23) and 7 the table font (G20).
    - Pile types (-7973459433): 1 is the font (G20) and 13 the row height (G29).
  - None of these is marked settled by a ruling.
  - No open question on any of the five checklist comments asks about the cell inset (G30):
    - -7973465530 and -7973459433, as above. Pile types' 12 is the page body's padding and card (G13/G26).
    - -7973456546 and -7973464321 have none.
    - -7973458096 has no question section.
  - The page (`build.py:729-730`, cite `:736`), #1289's note, #1644's pointer and the answers say the same, and match the checklist.
- **R12-4: the numbers.** I worked the six zone pastes by hand from `PasteText`. It leaves out the ×, refuses the whole block at the first target column that takes no input (`TableEditor.Input.cs:169-176`, with `IsTyped` at `:645`), then refuses one that runs past the last column (`:177-181`). The columns are Excel's (`RebarXTables.cs:494`), with From–to after Length (`RebarXDerived.cs:42`):

  | Paste | As drawn, a type chosen | As drawn, Pile types not read | From–to moved, a type chosen | From–to moved, not read |
  |---|---|---|---|---|
  | A whole zone row, Type to Bar | refused at Type | refused at From–to | refused at Type | taken |
  | Whole rows of a type's three zones | refused at Type | refused at From–to | refused at Type | taken |
  | A zone's sizes, Length to Bar | refused at From–to | refused at From–to | taken | taken |
  | The zone's two inputs | taken | taken | taken | taken |
  | One value, Length | taken | taken | taken | taken |
  | One column of three zones | taken | taken | taken | taken |
  | **Taken** | **3** | **3** | **4** | **6** |

  - #1658's four outcomes are the "not read" column. A's "3 of their 6", B's "only 1 more of their 6" (where a type is chosen) and the paragraph's "all 6" hold.
  - The builder's new checks fit the code. I ran four mutants of the change on copies, and each stops the build with its own message:
    - From–to drawn after the inputs;
    - the no-type state given filled Type and No.;
    - From–to "moved" before Length;
    - the moved no-type state given filled columns.
- **R12-4: the words.**
  - B is now scoped ("There, … only 1 more"), and Excel's missing From–to is no longer its reason.
  - A gives a zone two copies and two pastes.
  - The docstring (`build.py:1-2`) and the search line (`:799-803`) name both places.
  - `question.json`'s Q3 carries A and B as the page does.
- **Main** is still `1d965897`. Since `2cbdb4b7` it has changed only two progress-page docs and `tests/RebarX.Core.Tests/CodeRoundingTests.cs`, none of them a mock file.
- **The open PRs.**
  - #1599 (`81cbc734`) and #1595 (`e72cda38`) are where the sheet says.
  - #1651 is now at `0980c1f6` and #1665 at `cd3985e8`. Both still have merge base `2cbdb4b7` with the mock, and they share the same mock files as before.
    - #1651's two shared files did not change between its heads.
    - #1665's `RebarXTables.cs` and `RebarXDerived.cs` did not change. Its `TableEditor.Input.cs` changed outside `PasteText`, and a three-way `git merge-file` of it on scratch copies (base `2cbdb4b7`, mock, `cd3985e8`) is clean.
  - So the sheet's conflict claims still hold (but see R13-4).

### Weighed and not filed

- **Windows' preference for an ellipsis.** Its best-practices table prefers an ellipsis to a plain clip, and its default cuts text that runs out of room. That is about how a cut looks, and when wrapping applies. It does not say whether a cell should get more lines, so it does not weigh against the page's sentence (see R12-1 above).
- **"#1644's checklist asks you".** The checklists name no one as the person who answers. Part 1 says the owner judges "better" side by side, and no ruling settles the six questions cited (ruling 6 settled Settings' 11). So "asks you" holds.
- **"whose … zone columns are the mock's"** (`build.py:534`). `SpanHeader` is "From–to" at `b7248398`, `7f3c4f0e` and `cd3985e8` (`RebarXDerived.cs:22`), and the column sits in the same place. #1658 says #1665 adds the unit to the header, which is display only. For the paste, the claim holds.
- **The checklist's 01:57Z edits** (rulings 7 to 9), made after the check's 01:11Z post.
  - Of the rows the check cites (85 distinct rows), only PS-X16 changed. Its new text moves the added and deleted roles to PS-X28/X29, and the check's verdict on it, error = `destructive600` #7F2C28, still matches.
  - PT-T1 on -7973458096, and PS-X28/X29 and PT-X7/X22/X23, are not cited.
  - No cited question number or gap row changed.

### Findings

**R13-1, should fix: the page says #1658's state comes "as when Pile types holds no type or is not read". Where Pile types is read and holds no type, Cage shows no zone table at all.**
- **Where.** There are three places:
  - `build.py:609-611`, the zone paragraph: "that is where no type is chosen, as when Pile types holds no type or is not read, and there From–to after the inputs would take all 6".
  - `dispositions-r12.md`'s R12-4 (posted -7976075921) says the same.
  - Round 10's review said "A paste reaches From–to first only when Pile types holds no type, or when it starts at Length" (`review-r10.md:121`).

  The last two are quoted word for word in `stage5.md`, and so on the page.
- **What the code does at `b7248398`.**
  - **Pile types read and empty.**
    - `CageShowsTypes()` is `_reads[RebarXTables.PileTypes].Found && CageTypes().Count == 0` (`modules/rebarx/mbi.rebarx.ui/RebarXContent.cs:484`).
    - `BodyTables` then gives Cage the Pile types table alone (`:480-481`; the class doc at `:33`: "While Pile types holds no type, Cage's body is the Pile types table itself").
    - Tests: `Cage_NoTypes_ShowsPileTypesEmpty` (`tests/RebarX.UI.Tests/RebarXEditingTests.Cage.cs:196-216`) and `Cage_LastTypeGoes_CageShowsPileTypes` (`:291-311`). A blank mark counts as none (`CageTypes`, `:906`; `Cage_BlankType_IsLeftOut`).
    - No zone table is shown, so no zone paste happens there.
  - **Pile types not read.**
    - `Found` is `Snapshot != null` (`platform/mbi.platform/Editing/TableStore.cs:131`), so it is false when the read is busy, missing or failed (`:127`).
    - `CageTypes()` then returns none (`RebarXContent.cs:900`), `CageShowsTypes()` is false, and `KeepCageType` leaves no type chosen (`:951-958`).
    - Every zone row shows (`ZonesOf`, `:969-973`), and Type and No. stay the user's to type (`ZoneFillOf`, `:983`).
    - Tests: `Cage_PileTypesNotRead_ShowsTheZoneTablesAsToday` (`:313-329`) and `Cage_PileTypesGoesFromTheWorkbook_ShowsTheZoneTablesAsToday` (`:368-392`). Both assert that Type and No. are not read-only.
  - So the state #1658's outcomes belong to exists only while Pile types is not read.
  - Round 12's review proposed the right words: "when Pile types is not read" (`review-r12.md:106`). The answer widened them.
  - #1651 at `0980c1f6` keeps the same rules (`RebarXContent.cs:496`, `:919`, `:1015`), so this holds whichever PR lands first.
- **What it costs.** No number changes, because the table above holds in the not-read state. But the page tells you a state exists that the window never shows. The two quoted records repeat it.
- **Fix.**
  - Replace the clause with: "That is where no type is chosen, which happens only while Pile types is not read (gone from the workbook, or its read busy or failed): Cage then shows every zone row, with Type and No. yours to type, and there From–to after the inputs would take all 6. While Pile types is read and holds no type, Cage shows the Pile types table and no zone table."
  - In round 13's answers, add a dated correction of R12-4's sentence and of round 10's R10-2 sentence. The quoted records stay word for word.
- Axes 4 and 5.

**R13-2, optional: the paragraph gives two counts for the same move, and names the state of only one.**
- **Where.** `build.py:610-614`. The paragraph says "there From–to after the inputs would take all 6", then a new paragraph says "As drawn, the zone tables take 3 of these 6 pastes and refuse 3; with From–to after the inputs, they would take 4."
- **What fails.**
  - The 4 is the type-chosen state's count: `z_taken_moved` uses the filled Type and No., `:579`.
  - Both of the table's outcome columns are in that state too (`:601-602`; the first row reads "Refused at Type, which the page fills").
  - Only the sentence before, "Where a type is chosen, the last column moves From–to …", names the state, and it names it for the last column only. So "all 6" and "4" for the same move sit two sentences apart, and only the first is qualified.
- **Fix.**
  - Reword it as: "Where a type is chosen, as the table shows, the zone tables take 3 of these 6 pastes as drawn and refuse 3; with From–to after the inputs, they would take 4."
  - Or put the state in the table's two headers.
  - A's "while the page fills Type and No. itself" needs no change once R13-1 is fixed: whenever Pile types is read, Cage is in that state.
- Axes 5 and 7.

**R13-3, optional: the builder still credits #1658 with the state.**
- **Where.**
  - The comment at `build.py:571-573`: "#1658 -7974463452 read four of these where no type is chosen: …".
  - The stop message at `:583`: "Q3: %r does not do what #1658 -7974463452 read, where no type is chosen".
- **What fails.**
  - #1658 -7974463452 reads the four outcomes from #1665's code and names no state. It never mentions a chosen type, a filled Type and No., or Pile types' read.
  - Mapping its outcomes to the no-type state is the session's reading of `ZoneFillOf` (`RebarXContent.cs:981-987`). That is the kind of reading R12-4 asked the builder to name as the session's own.
  - So two claims are half true: the answer's "name #1658's reading … apart from the session's own", and the sheet's "the builder names the session's own reading" (`stage4-r12.md:21`).
- **Fix.**
  - `:571`: "#1658 -7974463452 read four of these, naming no state: … They are the outcomes where no type is chosen (the session's reading of ZoneFillOf)".
  - `:583`: "Q3: with no type chosen, %r no longer does what #1658 -7974463452 read".
- Axes 1 and 5.

**R13-4, optional: the sheet names two PR heads that had moved.**
- **Where.** `stage4-r12.md:184-185`: #1651 "At `92f554c6`" and #1665 "a draft at `7f3c4f0e`".
- **What fails.**
  - #1651 had moved to `0980c1f6` at about 02:00Z, before the sheet was posted at 02:14:25Z.
  - #1665 moved to `cd3985e8` at about 02:25Z.
  - The claims still hold at the new heads (What holds), but the sheet does not know that.
  - `make_stage4_r12.py` checks only the worktree's head (its docstring). Round 11's maker checked hard-coded heads (`make_stage4_r11.py:71`).
- **Fix.** Have the next maker read each open PR's head when it runs (`gh pr view --json headRefOid`) and stop on one the sheet does not name. Or say in the sheet when its heads were read.
- Axis 10.

**R13-5, optional: #1631's title and body still describe round 6.**
- **Where.** #1631's title ends "(draft, round 5)". Its body was last edited 2026-12-22T22:09:49Z. It says:
  - the folder holds "round 6's draft";
  - the mock is "at `e5b61b50`" holding main "`0e05b212`";
  - "Waits on … stage 5's sixth review round of the mock-up, which is running";
  - "Not done yet: Round 6's review".
- **What fails.**
  - Its head `92aa5cb2` holds round 12's page, the mock is `b7248398` holding `2cbdb4b7`, and round 13 is running.
  - The owner's rule (#328 -7965361801) asks for `Waits on` lines and a "Not done yet" list on the draft PR before every wait. The lines are there, but seven rounds old, so anyone who reads #1631 for the state gets the wrong one.
- **Fix.** Bring the title and the body's state lines up to date at each round. Or word them without a round number ("stage 5's review rounds; the latest is on #1132").
- Axis 6.

### The eleven axes, on round 12's change

| Axis | Result |
|---|---|
| 1. References | Supabase `table.mdx@86c813ec:57-61` and Windows' typography say what Long values says (What holds). #1644's question numbers hold. R13-3: the builder credits #1658 with the state. |
| 2. Values | The six pastes, worked by hand, give 3, 3, 4 and 6 taken across the two states; each is tied to `paste_numbers`. The new checks fit the code, and four mutants each stop the build. The page rebuilds byte for byte from both folders. |
| 3. Accessibility | The page only changes text. No product surface changed. |
| 4. States | R13-1: one of the two named no-type states shows no zone table. R13-2: the type-chosen count is not named as such. |
| 5. Honesty of the data | R13-1, R13-2 and R13-3. |
| 6. Project rules | The mock never merges and takes no version. #1631 is a docs-only draft, and its three checks pass. The record files are word for word. R13-5: #1631's waiting lines are stale. |
| 7. Words | R13-2. The new sentences read right at 1 and at many ("1 more of their 6", "all 6", "3 of their 6"). |
| 8. Smallest size | Not run (Not checked). Nothing new is drawn. |
| 9. Cost | None: the change is to a page and the record. |
| 10. Collisions | Main is still `1d965897`. #1599 and #1595 have not moved. #1651 and #1665 moved, with the same conflicts. R13-4. |
| 11. The profile's own axes | No control is drawn, and nothing on Excel's thread changes. Native-first and the keyboard walk are untouched. |

### Not checked

- **The layout check.** Headless Edge returned at once with nothing: on a copy of the page (`--headless=new --dump-dom`, 1024 wide), and on a one-line `data:` page (0.04 s). I left it there, as the brief says. So the session's "clean at 1024, 720 and 375" is its own.
- **The pastes in the window.** I ran no probe, gallery, build or test. The zone pastes are read from the code only: at `b7248398`, and at `0980c1f6` for R13-1's rules.
- **The rest of the check.** I did not measure its rows again. I read PS-X16's edit and the rows R12-3 rests on.
- **The conflicts.** I checked them with three-way merges of the shared files on scratch copies, not with `git merge-tree`. That covers only the files both sides change.
- **#1631 beyond its page folder.**
- **The pictures.** Round 12 changed none, so I did not look at them again.
- **The writing guide.** I read only the sentences round 12 changed against it.

### Counts

- Must fix: 0
- Should fix: 1 (R13-1)
- Optional: 4 (R13-2, R13-3, R13-4, R13-5)
