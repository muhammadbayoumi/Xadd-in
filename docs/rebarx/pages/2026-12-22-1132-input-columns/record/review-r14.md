## #1132 step 3, stage 5 round 14: independent review of round 13's change

Scope: round 13's change only. That covers:
- the builder's patch (`$S/page-1132/patch_build_r13.py`, which gives `$S/page-1132-r13/build.py`);
- the page `$S/dry1132r14` and its `question.json`;
- the record: round 13's review, answers and sheet (-7977066861, -7977118443, -7977141694), the sheet's maker `make_stage4_r13.py`, and the #1132 record comment as round 13 edited it (-7970847792);
- #1631 at `1444daf1`, with its title and body.

I did only reads in the worktree, at `b7248398`. Every build, mutant and replay ran on copies in `$S/rev14`. The sheet's maker ran against a `--shared` clone there, which fetched from GitHub into itself. Main and the PR heads were last read at 03:32:25Z.

### What holds

- **The posts.** -7977066861, -7977118443 and -7977141694 each equal their record file.
  - The review was posted at 02:54:17Z and the sheet at 02:57:22Z.
  - The answers were posted at 02:56:25Z naming #1651 "at `0980c1f6`". They were edited once, at 02:57:35Z, after the sheet: to `b37ac19e`, with the sentence that says #1651 moved. `dispositions-r13.md` is the edited text.
  - The other record files the builder quotes equal their comments too. `answers.md` and `stage123.md` differ only in line ends and a trailing blank line.
  - `make_stage5.py`, given the 24 round files and their ids, gives `stage5.md` byte for byte.
- **The builder.** `$S/page-1132/build-r12.py` (the same file as `$S/page-1132-r12/build.py`) with `patch_build_r13.py`, given 7977141694 and 7977118443, gives `$S/page-1132-r13/build.py` byte for byte. `$S/docs-1132/build.py` is the same file.
- **The page.**
  - I copied `$S/page-1132-r13` and ran the copy with the brief's command and `--out` in my own folder. It prints "609 KB, 87 pictures, 13 quotes, checks clean" and exits 0. Its `index.html` and `question.json` are byte-equal to `$S/dry1132r14`.
  - A copy of `$S/docs-1132`, built with its README's command and its `models/`, gives the same two files. So do the two files stored there.
  - The inputs did not change. The `cap10` models equal `models/`, and `shots` and `measure.json` equal round 12's.
  - Against `$S/dry1132r13`, the page changes in four places:
    - the zone paragraph;
    - the two headers;
    - the stage-4 label and sheet, whose quotes now carry `data-src="stage4-r13.md"`;
    - the new review round.
- **R13-1, the part that holds.**
  - At `b7248398`, a Pile types table that is read and holds no type makes Cage's body the Pile types table alone (`CageShowsTypes`, `modules/rebarx/mbi.rebarx.ui/RebarXContent.cs:484`; `BodyTables`, `:480-481`). So "A Pile types read with no type shows Pile types itself on Cage, with no zone table" is true.
  - The answers' "`Found` is false then, because the read was busy, missing or failed" is true too (`platform/mbi.platform/Editing/TableStore.cs:127-131`).
  - The dated correction quotes both earlier sentences rightly (`review-r10.md:121`; `dispositions-r12.md:18`). No other record file says "holds no type", apart from round 13's review and answers, which quote those two.
  - The record's in-place note quotes its line's first text rightly: "holds no Type mark or is not read", as edited at 02:17:17Z.
  - But see R14-1 for how the page names the state.
- **R13-2.**
  - I worked the counts again from the builder's six pastes: 3 taken as drawn in both states, 4 moved with a type chosen, and 6 moved with none (`z_taken`, `z_free_drawn`, `z_taken_moved`, `z_free_moved`).
  - Both outcome columns use the filled Type and No. (`build.py:579-580`, `z_filled` at `:546`). So the headers "As drawn, a type chosen" and "Had From–to come after the inputs, a type chosen" are right, and so is "The table gives each paste where a type is chosen".
  - The new check (`:601-602`) stops the build. I ran three mutants on copies:
    - A seventh paste, Type and No. alone: the build stops with the check's message and exits 1.
    - "Whole rows of three zones" worked with From–to moved, in the no-type state only: the build stops and exits 1. The `:583` check pins only the builder's pastes 0, 2, 3 and 4, so in that state this check is the only guard on pastes 1 and 5.
    - The first mutant with the new check taken out: the build passes "checks clean" and exits 0. So the new check is what stops it.
- **R13-3, in the builder.**
  - The comment at `:571-574` says "#1658 -7974463452 read four of these, naming no state", and it marks the placement as the session's own reading.
  - The stop messages at `:584` and `:586` name no state.
  - #1658 still has two comments, -7973126641 and -7974463452, and has not changed since 01:09:09Z.
  - But see R14-4 for the record.
- **R13-4.**
  - I replayed `make_stage4_r13.py` on a copy, against the clone. It exits 0 in about 50 s.
    - It first gave `stage4-r13.md` byte for byte: main `1d965897`, #1595 at `e72cda38`, #1599 at `c25d2949`, #1651 at `b37ac19e` holding `1d965897`, and #1665 at `cd3985e8`.
    - Replayed at 03:23Z, it changes only #1665's head (Weighed and not filed).
  - Most of its tests test what they say:
    - each PR is still an open draft;
    - its conflicts with the mock, and for #1595 that they equal its three with main;
    - the files it shares with the mock;
    - the row counts at the mock (23 in 7) and at #1651's head (25 in 8).

    The `TypeFallbacks` test is the exception (R14-2).
  - `git merge-tree`, run by hand, agrees:
    - #1595's three conflicts are the same with the mock, with `2cbdb4b7` and with `1d965897`. It shares only `PileScheduleBuilder.cs`, which merges clean.
    - #1599 conflicts only in `RebarXScenarios.cs`.
    - #1651 conflicts only in `RebarXDerived.cs`, with its markers at lines 75-140 of the merged file, inside `TypeFallbacks`.
    - #1665 has no conflict.
  - Since `2cbdb4b7`, main holds only #1673 and #1674. They change two progress-page docs and `CodeRoundingTests.cs`, none of them a mock file.
  - The other open PRs, #207 and #1667, share no file with the mock's 12.
- **R13-5.**
  - #1631's title ends "(draft, round 13)".
  - Its body describes round 13:
    - the mock at `b7248398`, holding `2cbdb4b7`;
    - the branch at today's main `1d965897`, which is its merge base;
    - the `Waits on` lines and a "Not done yet" list.
  - The live body equals `$S/pr1631-body.md`.
  - But see R14-3.
- **#1631 at `1444daf1`** (a draft).
  - Its page folder holds 150 files, the same list as `$S/docs-1132`. 139 are byte-equal, and 11 differ only in CRLF.
  - Its three checks pass: the test suite and the two Oxygen checks.
- **The sheet's opening paragraph.** Checked against #1132's comment list, it names 42 ids, none twice:
  - every review (13), every answer (13) and every earlier drawing (12);
  - stages 1 to 3;
  - #1644 -7973478070, the v26 check -7974516739 and #1658 -7974463452.

  The progress note -7955783847 ("stage 4 in progress") is not a drawing, and round 13 left it out too.

### Weighed and not filed

- **Types that come or go while Cage is open.**
  - When the last type goes, `OnModelChanged` shows every zone row in the views it keeps, whose Type and No. are still filled (`RebarXContent.cs:739`, `ShowChosenType` at `:961-964`). It then posts the refill (`:740`, `:1038`).
  - When a type comes back after Pile types was gone, the kept views show that type's rows with Type and No. open.
  - Both last only until the posted refill, which goes through `BeginInvoke` (`platform/mbi.platform/Hosting/ShellWindow.cs:198-205`). Windows hands a thread its posted messages before its keyboard input (the order `PeekMessage` documents), so no paste reaches those views in between. I read this and did not probe it.
- **The first read and a Recognize.** Both read synchronously and choose the type before the body is made (`:237-253`, `:433-445`). So the zone tables are always made after the type is chosen, or found to be none.
- **Pile types read again after a failed read.** A read that is found again is a change (`platform/mbi.platform/Editing/EditService.cs:987-1008`). So `OnModelChanged` chooses the first type and refills Cage (`RebarXContent.cs:737-740`), and the zone tables reach the type-chosen state.
- **#1665 moved after the sheet.**
  - It moved to `a6f94c79`, committed at 03:12:50Z, after the sheet at 02:57:22Z.
  - Its two new commits remove two lines of `TableEditor.cs` (the open editor on a resize) and add a header test. Neither is a mock file, and neither touches the paste rule.
  - It still shares the same three files, still has no conflict, and still has merge base `2cbdb4b7`.
  - The sheet says its heads were read "as this sheet was written", so it is not wrong, and the next sheet writes the new head.
- **"the main it holds"** (`dispositions-r13.md:27`). The maker writes it from the merge base (`make_stage4_r13.py:90-93`) and does not stop on it. So the sheet's sentence is true by construction.
- **Round 12's history lines.** "Q3's zone tables give #1658's reading where no type is chosen" (`stage4-r13.md:27`, `README.md:28`) describes round 12's page, which puts #1658's reading in that state. It does not say #1658 named the state.
- **The page's own placement.** "#1658 reads a whole row as refused at From–to: that is where no type is chosen" cites #1658 for the outcome and puts the state in a clause of its own. The builder's comment marks that reading as the session's own. Rounds 12 and 13 accepted this form.
- **The README's count method.**
  - The README counts on a `git merge-tree` merge of the branch with #1651. The maker counts at #1651's head.
  - The mock changes no test file, and `count_piles_rows.py` reads only `tests/**/*.cs`, so the two give the same rows.
  - I counted 23 in 7 at `b7248398`, `2cbdb4b7` and `1d965897`, and 25 in 8 at `b37ac19e`. The 2 more are in `RebarXEditingTests.CageLine.cs`.

### Findings

**R14-1, should fix: the page says #1658's state lasts "only while Pile types could not be read". The window says "could not be read" only of a busy or failed read. The state's main case is Pile types gone from the workbook, which the window calls "not in this workbook".**
- **Where.** The words are in five places:
  - the zone paragraph, `build.py:615`: "that is where no type is chosen, which is only while Pile types could not be read";
  - the builder's comment at `:573`;
  - the sheet's round 13 block, `stage4-r13.md:18`;
  - the README's state line, `README.md:29`;
  - the #1132 record's R12-4 line (-7970847792).
- **What the code does at `b7248398`.**
  - **The window's own words.** `Unread` says "The table Pile types is not in this workbook." for Missing. For any other outcome it says "The table Pile types could not be read (Busy)" or "(Failed)" (`RebarXContent.cs:611-614`).
  - **What each outcome is.** The host maps each read (`mbiXaddin/PlatformBridge/TableReadMap.cs`):
    - Missing: no table of that name (`:31`), or the workbook closed (`:14`).
    - Failed: the header row is switched off (`:27-29`), or a refusal Excel gives with any code not named below (`platform/mbi.platform/Editing/ExcelRefusals.cs:40-41`).
    - Busy: Excel is in edit mode or refuses the call (`ExcelRefusals.cs:34-39`).
  - **Live, only Missing reaches the state.**
    - A re-read that is busy or failed keeps the last snapshot and raises no change (`EditService.cs:84-87`, `:1018-1021`).
    - A table that is gone leaves `Current` and is a change (`:1011-1017`). `OnModelChanged` reads that as Missing (`RebarXContent.cs:731`).
  - **Busy or Failed reach it only at the open or a Recognize.** There `ReadsOfService` keeps a read that was not found (`:287-301`, at `:294`; Recognize at `:433-439`).
    - A Failed Pile types read then gives the state, with the zone tables read.
    - A busy Excel answers Busy at once (`:274-275`, #963). The ten reads run in one synchronous pass on Excel's thread, so the zone tables are normally busy too. An unread table is not attached and takes no paste (`View`, `:668-677`).
  - **The tests.** Both tests of the state remove Pile types from the workbook, which is Missing:
    - `Cage_PileTypesNotRead_ShowsTheZoneTablesAsToday`, whose comment says "Pile types is gone from the workbook" (`tests/RebarX.UI.Tests/RebarXEditingTests.Cage.cs:316-319`);
    - `Cage_PileTypesGoesFromTheWorkbook_ShowsTheZoneTablesAsToday` (`:369-379`).
  - So the page leaves out the state's main case. In the window's words, "could not be read" covers only its rarer cases.
- **What it costs.**
  - No number changes.
  - The page's one statement of when #1658's reading applies points you to a note the window shows only for a busy or failed read.
  - A workbook without Pile types is named nowhere on the page. Such a workbook shows the zone tables with every row, and Type and No. open.
  - R13-1's fix named that case: "gone from the workbook, or its read busy or failed" (`review-r13.md:109`). So do the answers: "busy, missing or failed" (`dispositions-r13.md:8`). The page, the sheet and the README dropped it, so R13-1 is done only in part.
  - Two smaller points:
    - "A Pile types read with no type shows Pile types itself on Cage" is harder to read than R13-1's "While Pile types is read and holds no type, Cage shows the Pile types table and no zone table". The writing guide asks for precise terms, explained when necessary (Supabase `copywriting.mdx@86c813ec:14`).
    - "as one is once Pile types holds a type" (`build.py:613-614`, and the comment at `:538`) is exact only with "is read and".
- **Fix.**
  - Make `build.py:613-616` read: "Where a type is chosen, as one is whenever Pile types is read and holds a type, the page fills Type and No. and closes them to a paste. #1658 reads a whole row as refused at From–to: that is where no type is chosen, which is only while Pile types is not in the workbook or could not be read. While Pile types is read and holds no type, Cage shows the Pile types table and no zone table."
  - These are the window's own words for the two cases (`RebarXContent.cs:613-614`).
  - Use the same words in:
    - the comment at `:571-574`;
    - the next sheet's round block;
    - the README's state line;
    - the record's R12-4 line.
  - The quoted records stay word for word. The answers' "busy, missing or failed" already holds.
- Axes 4, 5 and 7.

**R14-2, optional: the sheet's maker checks less than the sheet, the README and the answers say it does.**
- **Where.** `make_stage4_r13.py:94-95`:
  `if "TypeFallbacks" not in git("diff", holds["1651"], heads["1651"], "--", "*RebarXDerived.cs"): raise SystemExit("#1651 no longer rewrites TypeFallbacks")`.

  Four texts claim more:
  - its docstring, "checks every claim the sheet makes of them" (`:5-6`);
  - the sheet, "checks what it says of them" (`stage4-r13.md:21`);
  - the README, "checking everything the sheet says of them" (`README.md:37`);
  - the answers, "It stops unless each PR is still an open draft and everything the sheet says of it holds" (`dispositions-r13.md:24-27`).
- **What fails.**
  - The test passes whenever the name appears anywhere in the diff, a context line included. So any change within three lines of the signature passes it.
    - In #1651's real diff, the name appears only on a context line: the hunk `@@ -54,10 +54,7 @@` shows the unchanged signature.
    - I tried a mutant commit in the clone (`219f1279`). It changes one doc line beside the signature and leaves the body untouched. I ran the check's test on it, and it passes.
  - Today's claim is still true. At `b37ac19e`, #1651 adds 50 lines and removes 17 in `RebarXDerived.cs`, all inside `TypeFallbacks` (main's `:55-88`). Only the check is weak.
  - One claim of the sheet is not checked at all: #1665's "Pile types' headers that gain a unit grow …". That is round 8's reading, and it needs a build.
  - The maker reads only the four PRs it names, so a new open PR on the mock's files would not stop it. None exists today.
- **Fix.**
  - Test the method's body. Read `TypeFallbacks` from its signature to its closing brace at the merge base and at the head, and stop unless the two differ. Or stop unless a `+` or `-` line falls inside that range.
  - List the open PRs (`gh pr list --json number,files`), and stop on one that touches a mock file the maker does not name.
  - In the docstring, the README and the next answers, say what is checked: each PR's draft state, conflicts, shared files and row counts, and the `TypeFallbacks` hunk. Say that the header claim is round 8's.
- Axes 5 and 10.

**R14-3, optional: #1631's body overstates what the record holds, and two of its three `Waits on` lines are not in the owner's form.**
- **Where.** #1631's body:
  - "The record files are word-for-word copies of #1132's comments."
  - "Waits on the coordinator: when the page goes to the owner. …"
  - "Waits on Xadd-in#1644: the owner's word on Long values. …"
- **What fails.**
  - Five of the 39 record files are not copies of a #1132 comment:
    - the four makers, `make_stage4_r11.py` to `make_stage4_r13.py` and `make_stage5.py`;
    - `probe-1643.md`, which is #1643 -7970715628.

    And `stage5.md` is made from the round comments by `make_stage5.py`. The README gives each file's source rightly (`README.md:37-43`). So only the body's one-line summary is wrong.
  - The owner's forms are `Waits on <repo>#N: <what>` and `Waits on the owner: <what>` (mbi-skills#142 -7710859317). The coordinator collects the open lines with one search.
    - The first line keeps the first form, with `muhammadbayoumi/Xadd-in#1132`.
    - "the coordinator" is neither an issue nor the owner.
    - "Xadd-in#1644" lacks its owner, so GitHub does not link it.
  - The README's list of dated corrections (`README.md:38`) names round 6's and round 7's. It leaves out the one round 13's answers carry under R13-1.
- **Fix.**
  - Reword the record sentence: "The record files are #1132's comments word for word, except the makers, `stage5.md` (made from the round comments) and `probe-1643.md` (#1643's)."
  - Reword the waiting lines:
    - "Waits on muhammadbayoumi/Xadd-in#328: the coordinator's word on when the page goes to the owner …" (or whichever issue that word will land on), or "Waits on the owner: the answers to Q1, Q2 and Q3, through the coordinator";
    - "Waits on muhammadbayoumi/Xadd-in#1644: …".
  - Add round 13's correction under R13-1 to `README.md:38`.
- Axis 6.

**R14-4, optional: the #1132 record comment, as round 13 left it, still credits #1658 with the state. Its "local" times also run up to three hours ahead.**
- **Where.** -7970847792, last edited at 03:00:11Z:
  - Its R12-4 line says "#1658 read the zone rows where no type is chosen, which is only while Pile types could not be read." Round 13 corrected this line in place for R13-1, but kept "#1658 read … where no type is chosen".
  - Its update headings say "about 02:35 local", "05:15", "06:40", "07:40", "08:30" and "09:10".
  - The answers repeat one of them: "The #1132 record's update of about 08:30" (`dispositions-r13.md:13`).
- **What fails.**
  - #1658 -7974463452 names no state (R13-3). The record's line credits it with one. It also contradicts the record's own next update, which says the builder now gives the state "as the session's own reading, not #1658's".
  - The comment's edit history dates each update:

    | Label | Added (UTC) | At UTC+3 |
    |---|---|---|
    | about 02:35 local | 23:22Z | 02:22 |
    | about 05:15 local | 00:32Z | 03:32 |
    | about 06:40 local | 01:15Z | 04:15 |
    | about 07:40 local | 01:43Z | 04:43 |
    | about 08:30 local | 02:17Z | 05:17 |
    | about 09:10 local | 03:00:11Z | 06:00 |

    The session's commits are at +03:00. #1631's own commits agree with the history: round 12's page `92aa5cb2` at 05:16:57+03:00, and round 13's `1444daf1` at 05:59:15+03:00. The updates that report those two heads are labelled 08:30 and 09:10.
- **Fix.**
  - Reword the R12-4 line: "#1658 read four outcomes and named no state. By the session's reading, they are the outcomes where no type is chosen, which is only while …", ending with R14-1's words.
  - Give the updates' times in UTC, as the posts' own times are, or correct the labels.
  - In the next answers, cite the update by its UTC time.
- Axis 5.

### The eleven axes, on round 13's change

| Axis | Result |
|---|---|
| 1. References | The new cites hold at `b7248398`: `CageShowsTypes` (`:484`), `BodyTables` (`:480-481`) and `TableStore.cs:127-131`. The dated correction quotes `review-r10.md:121` and `dispositions-r12.md:18` rightly. R14-1: "could not be read" is the window's word for a busy or failed read only (`RebarXContent.cs:611-614`). R14-4: the record still credits #1658 with the state. |
| 2. Values | 3, 3, 4 and 6 hold. The new check stops the build on two mutants, and a third mutant shows it is what stops them. The page rebuilds byte for byte from both folders. |
| 3. Accessibility | The page only changes text. No product surface changed. |
| 4. States | R14-1: the page names the state #1658's reading belongs to by its rarer cases only. The one-turn states when types come or go are weighed above. |
| 5. Honesty of the data | R14-1, R14-2 and R14-4. |
| 6. Project rules | The mock never merges and takes no version. #1631 is a docs-only draft at today's main, and its three checks pass. The record files equal their comments. R14-3: #1631's body, and two of its `Waits on` lines. |
| 7. Words | R14-1: "could not be read" against the window's "not in this workbook", and "A Pile types read with no type". The new count sentence and the headers read right. |
| 8. Smallest size | Not run (Not checked). Each header grew by 15 characters. |
| 9. Cost | None: the change is to a page and the record. |
| 10. Collisions | Main is still `1d965897`. #1595, #1599 and #1651 have not moved since the sheet. #1665 moved to `a6f94c79`, and every claim the maker checks holds there. R14-2. |
| 11. The profile's own axes | No control is drawn, and nothing on Excel's thread changes. Native-first and the keyboard walk are untouched. |

### Not checked

- **The layout check.** Headless Edge (`--headless=new --dump-dom`, 1024 wide, on a copy of the page) exited 0 with an empty page. I left it there, as the brief says. So the session's "clean at 1024, 720 and 375" is its own. The two longer headers are what that check would test.
- **The pastes and the read states in the window.** I ran no probe, gallery, build or test. The read states, the posted refill and the order of messages come from reading the code at `b7248398`.
- **The TypeFallbacks mutant.** I ran the check's own test on it, not the whole maker.
- **#1665's header claim**, round 8's reading. It needs a build.
- **The pictures.** Round 13 changed none.
- **The writing guide.** I read only the sentences round 13 changed against it.
- **The sheet beyond its round 13 block, its opening paragraph and its PR lines.** Its row and marker cites are round 11's and unchanged, and round 13's review checked a sample of them at `b7248398`.
- **#1631 beyond its page folder, title, body and checks.**

### Counts

- Must fix: 0
- Should fix: 1 (R14-1)
- Optional: 3 (R14-2, R14-3, R14-4)
