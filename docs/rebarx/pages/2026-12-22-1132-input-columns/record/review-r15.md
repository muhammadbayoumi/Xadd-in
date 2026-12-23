## #1132 step 3, stage 5 round 15: independent review of round 14's change

Scope: round 14's change only. That is the builder that `$S/page-1132/patch_build_r14.py` makes from round 13's, with the renderer's new line form; the page `$S/dry1132r15`; round 14's answers -7978361277 and sheet -7978386464; #1631's title and body; the #1132 record -7970847792; and #1631 at `f5297fc4`. The code is read at the mock's `b7248398`, which holds main `2cbdb4b7`. GitHub was read live at 04:17 UTC, and again at 05:01 UTC. I wrote nothing in the worktree, posted nothing, and ran no gallery, build or test there. The builder ran on a copy outside the repository. Every fetch, diff and `git merge-tree` ran in my own clone of the worktree. A copy of the page folder was served on 127.0.0.1 and read in the app's browser pane.

`build.py` is round 14's builder, `$S/page-1132-r14/build.py`. It is the same file as #1631's `docs/rebarx/pages/2026-12-22-1132-input-columns/build.py`.

**Grading.** The coordinator asked this round to grade by the owner's interim gate (#328 -7979226307, posted at 04:23 UTC, after the brief). Must fix and should fix are kept for a fault the reader meets on the page, where the page shows the owner what users would meet: a wrong number or picture, a wrong claim about the window that would change his choice, a page part not like v26 or better, or a page that fails to build or render. Every internal finding is optional and starts no new round. Each finding says which side of that line it falls on, and why.

### Findings

#### Should fix

- **R15-1. The page draws Pile types and Piles as main drew them before #1665, which merged after the sheet.**
  - **Where.**
    - The 14 pictures of Pile types and Piles (`$S/page-1132-r14/shots/shots.json`):
      - pile-types, pile-types-problems, piles, old-pile-types and old-piles, in both themes;
      - marked-pile-types, marked-piles, v26-pile-types and v26-piles, in Clay light.
    - `build.py:742`, The grids' look: "main shows the sheet's own headers".
    - `build.py:743`: "#1377's task 3 is #1665, a draft".
    - `build.py:745`, Pile types' two inputs: "#1665's units in the headers would push them further out". The caption is at `build.py:49`.
  - **What fails.**
    - #1665 left draft at 03:58:50Z and merged 4 seconds later, as `88b5c4cb`. That was 10 minutes after the sheet (03:48:30Z) and 6 minutes after the record's last edit (03:52:24Z), so round 14 could not have drawn it. Main has since merged #1691, #1667 and #1693, which change docs only, up to `b9111c66`.
    - The mock merges with `e0f7a3d4` and with `b9111c66` with no conflict. The code below is read in the merge with `e0f7a3d4` (`git merge-tree`, tree `6f90ae85`). In that merge, a grid header is its words, then its unit:
    - `column.HeaderText = string.IsNullOrWhiteSpace(unit) ? column.Name : column.Name + " (" + unit + ")";` (`platform/mbi.platform/Window/Table/TableEditor.cs:1152` in the merged tree)
    - So the new Platform column reads "Platform (m)", and its neighbours "Cut-off (m)" and "Toe (m)". Pile types' Diameter reads "Diameter (mm)" (`modules/rebarx/mbi.rebarx.ui/RebarXTables.cs:117`, `:131-132` and `:169` in the merged tree).
    - The number headers stand on the right. The columns that are not frozen share the grid's width in proportion to their least widths, and never go below them. Where those widths leave room, the columns spread to the grid's edge (`FitColumn`, `TableEditor.cs:1346-1363` in the merged tree).
    - The pictures show none of this. They are true captures of `b7248398`, but not of the screen #1132's columns will be built on. This is R10-1's case again: there, #1626 merged 96 seconds before the page was built.
    - The v26 line still lists units in the headers as a difference from main, and #1665 as a draft. On main, that difference is gone.
    - What 600 × 400 cuts in Pile types is not measured on main. The least widths now take the units in, so "further out" is a guess the redraw can measure.
    - The 73 Settings pictures stand. `TableRecord` draws Settings (`platform/mbi.platform/Window/TableView.cs:462`), and none of main's merges since the mock touch it (`git diff b7248398...e0f7a3d4` lists 7 code files, none of them `platform/mbi.platform/Window/Table/TableRecord.cs`). So Q1's measured widths stand.
  - **Fix.**
    - Merge today's main into the mock. Capture, measure and compose the 14 pictures again, and rebuild. Read #1694 (R15-2) first, since it sets a column's side.
    - Say what 600 × 400 cuts in Pile types on main, at `build.py:745` and in the caption at `build.py:49`.
    - Reword The grids' look (`build.py:742-743`): main shows units in the headers since #1665 (`88b5c4cb`), and say which of v26's grid differences remain.
    - Then fix R15-2's texts.
  - **Grade: should fix.** Axes 5 and 10. It sends the page back to stage 4.
  - **Side of the line: blocking.** The reader meets 14 pictures, the new Platform column among them, with headers and widths the window will not draw, and a v26 line that calls a settled difference open.

#### Optional

- **R15-2. The sheet and #1631's body still describe main as it was before #1665.**
  - **Where.**
    - `stage4-r14.md:5`: "Main has since merged #1673 … and #1674 …, up to `1d965897`, which touch none of the mock's files."
    - `stage4-r14.md:196`: "#1665 (a draft at `a6f94c79` …)".
    - `stage4-r14.md:195`: #1651 is "At `b37ac19e`, which holds main `1d965897`". `:193` puts #1599 at `c25d2949`.
    - #1631's body, line 23: "This branch holds today's main, `1d965897`."
  - **What fails.**
    - Main merged #1665 (`88b5c4cb`), which changes three of the mock's files (`RebarXDerived.cs`, `RebarXTables.cs`, `TableEditor.Input.cs`). It then merged #1691, #1667 and #1693, all docs, up to `b9111c66`.
    - #1694 is a new draft, opened at 04:26 UTC: "#1377's alignment piece: a table definition can set a column's side". At `7484c765`, which holds `88b5c4cb`, it shares `ColumnSpec.cs` and `TableEditor.Input.cs` with the mock, and `git merge-tree` finds a conflict in `ColumnSpec.cs`. The sheet does not name it, and the maker would stop on it.
    - #1651 is now at `256a3729` and holds `88b5c4cb`. Its own new commit, `a35309a7`, is "Cage draws no row with no type to choose, and says why in a Warning where Pile types was not read".
    - What the sheet says of #1651 still holds there:
      - it shares `RebarXDerived.cs` and `RebarXScenarios.cs`, and conflicts in `RebarXDerived.cs` alone;
      - it changes lines inside `TypeFallbacks`: hunks at 58, 69, 78 and 82, and the method spans `RebarXDerived.cs:56-89` at `88b5c4cb`;
      - it gives 25 rows in 8 files.
    - #1599 is now at `d16105bb`. It still holds `1d965897`, and still shares and conflicts in `RebarXScenarios.cs` alone.
    - #1595 is now at `398493c1` and holds `e0f7a3d4`. It still shares `PileScheduleBuilder.cs`, but now has no conflict with the mock, where the sheet gives the three it had with main.
    - #1631 and #207 share no file with the mock. Main at `e0f7a3d4` gives 23 rows in 7 files.
    - `make_stage4_r14.py` stops on today's main, as it was built to. #1665 is not in `KNOWN` (`:94-98`), and main's merges now touch the mock's files (`:99-101`).
  - **Fix.** The next sheet's maker names main's new merges, reads the new heads, and names #1694. It adds #1651's Warning to #1651's line, and says #1595 no longer conflicts. #1631's body names the main its branch holds.
  - **Grade: optional.**
  - **Side of the line: internal.** These are a record's words and a PR body's, and R15-1's redraw rewrites them anyway.

- **R15-3. Q3's zone counts hold where a zone table is read. When Excel is busy, none is read.**
  - **Where.** Q3's zone paragraph, `build.py:616-627`:
    - "only while Pile types is not in the workbook or could not be read";
    - "Where no type is chosen, From–to after the inputs would take all %d";
    - "As drawn, the zone tables take %d of these %d pastes and refuse %d, whether a type is chosen or not".
    - The #1132 record -7970847792, line 113, says the same: "There, From–to after the inputs takes all 6 pastes."
  - **What fails.**
    - Where only Pile types could not be read, the zone tables are read and the counts hold. A header row switched off is Failed (`mbiXaddin/PlatformBridge/TableReadMap.cs:18-31`). The zone tables then show with Type and No. open, as #1658 reads them.
    - Where Excel was busy, for example while a cell is being edited, every table is refused (0x800A03EC, VBA_E_IGNORE, CallRejected or RetryLater; `platform/mbi.platform/Editing/ExcelRefusals.cs:30-43`). The open and Recognize read all ten tables in one pass (`Reload`, `platform/mbi.platform/Editing/EditService.cs:84-92`), so the zone tables are normally busy too.
    - An unread table shows "could not be read (Busy)" under its headers (`Unread`, `modules/rebarx/mbi.rebarx.ui/RebarXContent.cs:611-614`; `:676`) and takes no data (`takesData`, `:668`). So it takes none of the six pastes, not 3 or 6.
  - **Fix.** Write "Where no type is chosen and a zone table is read, …", or add one sentence on the busy case.
  - **Grade: optional.**
  - **Side of the line: internal.** It is about a state where no option takes any paste, so no option's numbers change.

- **R15-4. The renderer's new line form takes, as text, lines that used to stop the build.**
  - **Where.** `build.py:122-125`.
  - **What fails.** A line under an item, indented at least as deep as the item's words, joins that item as `<br>` text. My probes on round 14's `render()` found:
    - **Taken as text, wrongly:**
      - table rows, a code fence, ordered items, a `>` quote, a `*` item or a `##` heading under an item;
      - before round 14, each of these stopped the build with "a list line the renderer does not know".
    - **Refused, rightly:** a line under a nested item at the outer depth, a paragraph after a list with no blank line, and a line indented 1.
    - **Taken, rightly:** a line under a nested item at its own depth, and round 14's one use, R14-2's code line in `stage5.md`.
    - No record on the page uses the forms taken wrongly, so the page renders as it did.
  - **Fix.** Take a continuation line only if it does not start with `|`, a fence, `1.`, `>`, `*`, `+` or `#`, so those stop the build again.
  - **Grade: optional.**
  - **Side of the line: internal.** It is the builder's code, and no line on today's page renders differently.

- **R15-5. The renderer flattens an indented block after a blank line inside an item. Four such blocks are in round 14's review.**
  - **Where.** `review-r14.md:56`, `:151`, `:179` and `:202`, as the page's review section renders them.
  - **What fails.**
    - Each such block renders as one paragraph. Its list lines run on with " - ", and its table rows with "|".
    - The four in round 14's review:
      - in What holds, `:56`: the list after "The `TypeFallbacks` test is the exception (R14-2)", from "`git merge-tree`, run by hand, agrees" on;
      - in R14-2, `:151`: the "Four texts claim more" list;
      - in R14-3, `:179`: "And `stage5.md` is made …", which runs on into the next items (the owner's `Waits on` forms and the README's list);
      - in R14-4, `:202`: the table, which shows raw pipes: "| Label | Added (UTC) | At UTC+3 | |---|---|---| …".
    - The page had 13 such places before round 14 (rounds 2, 3, 4, 7 and 13) and has 17 now. Every word is there, but its form is lost.
  - **Fix.** Render an indented block after a blank line as a paragraph of its item, with its list lines and table rows as a nested list and table. The records are posted comments, so the renderer must carry their forms; their authors cannot change them.
  - **Grade: optional.**
  - **Side of the line: internal.** The reader meets it only in the review record, which shows nothing users would meet, and no word is lost.

- **R15-6. Three record texts are wrong in a detail.**
  - **The #1132 record -7970847792.**
    - **Where.** Line 1.
    - **What fails.** Its title keeps local time, "(2026-12-23, ~02:10)", while its updates have been in UTC since R14-4. The first update is "2026-12-22, 23:22 UTC" (line 51), so it reads as a day older than the record. The comment was made at 22:54:02Z.
    - **Fix.** Make the title "(2026-12-22, 22:54 UTC)".
  - **#1631's body.**
    - **Where.** Line 19: "`make_stage5.py` puts the reviews and their dispositions together in it, each word for word".
    - **What fails.** Round 1's review is named, not copied: `stage5.md:3` says "the review itself is on #1132", and `make_stage5.py:1` says "round 1 named".
    - **Fix.** Write "each later round word for word; round 1's review is named".
  - **The answers -7978361277, R14-1.**
    - **Where.** `dispositions-r14.md:16-19`: "The same words are now in: … the README's round 13 line".
    - **What fails.** The README's round 13 line (#1631's `docs/rebarx/pages/2026-12-22-1132-input-columns/README.md:29`) no longer states the state: "Q3 now says when a zone table shows with no type chosen". The words are in its round 14 line (`:30`).
    - **Fix.** Add a dated note under R14-1, and add it to the README's list of dated corrections.
  - **Grade: optional.**
  - **Side of the line: internal.** These are the words of the record, the PR body and the answers.

### What holds

- **R14-1 is done, and it is true at `b7248398`.**
  - Q3's words are the window's own: "is not in this workbook" and "could not be read" (`Unread`, `modules/rebarx/mbi.rebarx.ui/RebarXContent.cs:611-614`).
  - Pile types going missing while Cage is open:
    - `ReadAgain` drops the table, which is a change (`platform/mbi.platform/Editing/EditService.cs:1011-1017`);
    - `KeepCageType` then gives no type (`RebarXContent.cs:951-958`), and `RebarXContent.cs:740` calls `RefillCageSoon`;
    - the new zone views have no fill (`ZoneFillOf`, `RebarXContent.cs:981-987`), so a whole row is refused at From–to.
  - A busy or failed read while Cage is open keeps the last snapshot, with no change, so only a missing Pile types takes the chosen type away (`EditService.cs:84-87`, `:1018-1021`).
  - "While Pile types is read and holds no type, Cage shows the Pile types table and no zone table" holds (`BodyTables`, `RebarXContent.cs:480-481`; `CageShowsTypes`, `RebarXContent.cs:484`).
  - "whenever Pile types is read and holds a type" also holds: `KeepCageType` takes the table's first type.
  - The builder's comment, the sheet's round 13 line and the record's R12-4 line carry the new words. The README's round 13 line is covered in R15-6.
- **R14-2 is done.**
  - The maker checks `TypeFallbacks`' own hunks, and reads every open PR's files through git.
  - Round 14's doc-line mutant `219f1279` stops it.
  - I made five more mutants on `1d965897`. Each is placed rightly:
    - a body line changed is inside the method;
    - a line added before its closing brace is inside;
    - its closing brace deleted is inside;
    - a line added after its closing brace is outside;
    - a doc line added above it is outside.
  - #1651's hunks fall inside at `b37ac19e`, `418f5909` and `256a3729`.
  - `gh` lists 100 of #1651's 180 files (181 at `418f5909`), so the reason for reading the files through git is true.
- **R14-3 is done, except R15-6's sentence.**
  - Each record `.md` file equals its comment: 36 comments on #1132, plus #1643 -7970715628 for `probe-1643.md`.
  - The README's id for each file matches.
  - `stage5.md` is the one `.md` file that is not a comment, and `make_stage5.py` remakes it byte for byte.
  - The three `Waits on` lines take the owner's form, `Waits on <repo>#N: <what>`, each with the repository's full name.
- **R14-4 is done, except R15-6's title.**
  - The comment's edit history holds 8 versions. Each UTC heading matches the edit that added it: 23:22:10, 00:32:07, 01:15:23, 01:43:41, 02:17:17 and 03:00:11. The 03:52:24 edit added "03:52 UTC".
  - The R12-4 line is true. #1658 -7974463452, unchanged since 01:09:09Z, reads four outcomes and names no state, and nothing in the record credits it with one.
- **The builder and the page.**
  - Round 14's patch on `build-r13.py` gives `build.py` byte for byte.
  - A copy built with the brief's command printed "652 KB, 87 pictures, 13 quotes, checks clean". Its `index.html` and `question.json` equal `$S/dry1132r15`'s.
  - A copy of `$S/docs-1132`, built with the README's command, equals `$S/dry1132r15`. Its models equal `$S/cap10`'s, and its shots and `measure.json` equal round 14's.
- **Round 14 changed only what it says.**
  - From `$S/dry1132r14` to `$S/dry1132r15`, the page changed in these places only:
    - Q3's zone paragraph;
    - the sheet's label and record;
    - the new round 14 review and its answers;
    - the footer's list.
  - The v26, Q1 and Q2 sections are unchanged, and so is `question.json`. Every earlier record renders as before.
  - The new line form is used once, and renders under its item as `<br><code>…</code>`.
- **The posts.**
  - -7978301588, -7978361277 and -7978386464 equal their record files, and none was edited after it was posted.
  - The sheet's opening paragraph names 45 ids, none twice:
    - the 14 reviews;
    - the 14 sets of answers;
    - the 13 earlier drawings;
    - stages 1 to 3, #1644 -7973478070, -7974516739 and #1658 -7974463452.
- **#1631 at `f5297fc4`.**
  - Its folder holds the same 154 files as `$S/docs-1132`: 143 equal byte for byte, and 11 differ only in line endings.
  - Its three checks pass, and its title says round 14.

### Weighed and not filed

- **`method_lines` counts braces.**
  - That is safe at every commit it reads, which is the main #1651 holds. `TypeFallbacks` has no brace in a string or a comment, and a block body: `:55-88` at `1d965897`, and `:56-89` at `88b5c4cb`.
  - It would misread an expression body or a brace in a string. Its docstring names the block-body assumption, and the next round's maker replaces it.
- **`--limit 200`.** Six PRs are open. Past 200, `gh` would cut the list without a word. Not filed.
- **The #1132 record's 04:25 UTC edit** adds the interim gate and changes the next steps. It changes none of the lines this review cites (1, 51 and 113).

### The eleven axes, on round 14's change

| Axis | What I found |
|---|---|
| 1 References | #1658 -7974463452 holds as cited. The grids' v26 line cites #1665 as a draft (R15-1). |
| 2 Values | Q3's counts hold where the zone tables are read. #1665's change to `TableEditor.Input.cs` is alignment and widening, so the paste rule and Q3's counts hold on main. The busy case is R15-3. |
| 3 Accessibility | Round 14 changed words only. The new line joins its item, so a screen reader reads it as part of that item. |
| 4 States | R14-1's states hold as traced. The busy case is R15-3. |
| 5 Honesty of the data | R15-1 and R15-2. The records equal their comments. |
| 6 Project rules | Stage 4 draws the screen that will be built: R15-1. The `Waits on` forms are right. #1631 is a docs-only draft. |
| 7 Words | The changed sentences use the window's own words and read plainly against the writing guide (`copywriting.mdx@86c813ec`). |
| 8 Smallest size and every script | Clean at 1024, 720 and 375 in my run once the pictures had loaded (see Not checked). R14-2's code line wraps inside its column at 375 (56 to 355 px). The page is English only. |
| 9 Cost | No count changed in round 14. |
| 10 Collisions | #1665 merged: R15-1 and R15-2. #1694 is new and conflicts in `ColumnSpec.cs`. #1651, #1599 and #1595 are as R15-2 says. The mock merges clean with `b9111c66`. |
| 11 The profile's axes | Native-first: no change. Excel's thread: the busy reads (R15-3). The review controls: unchanged, real-harness captures. |

The `mbi-ask` rules hold where round 14 touched them. The options, their order, their numbers and the session's weighing are unchanged, `question.json` included. The builder checks every number and all 13 quotes.

### Not checked

- **The layout in a visible browser.**
  - The app's browser pane was hidden, and no lazy picture loads in a hidden pane. So the page's own check, run there at load, reported all 87 pictures as not loaded.
  - Once the pictures were made to load, it was clean at 1024 (at once and after 1.5 s), at 720 and at 375. Nothing was wider than the window. The 88th image is the zoom dialog's, which has no source.
  - All 87 pictures load lazily (`build.py:170`), and the check runs once, at load (`overlap.js:40-41`). I did not check whether a fresh open in a visible browser shows the check's line for pictures not yet near the screen.
  - Headless Edge returned an empty page, so I left it there.
- **Pastes in the window.** No probe ran on the zone tables, as the page says. The busy case is read from the code.
- **#1665's pictures.** I did not draw or measure them. That Settings' pictures stand is read from the diff, not from a capture.
- **The writing guide** beyond the changed sentences.
- **The sheet** beyond its round 14 lines and its collisions lines.
- **#1651's Warning** against v26.

### Counts

No must fix, one should fix (R15-1) and five optional (R15-2 to R15-6). By the interim gate, R15-1 is the one blocking finding. The five optional findings start no round.
