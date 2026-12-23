## #1132 step 3, stage 5 round 12: independent review of round 11's change

Scope: round 11's change only. That is the builder's three patches (`$S/page-1132/patch_build_r11v.py`, `patch_build_r11z.py` and `patch_build_r11.py`, giving `$S/page-1132-r11/build.py`), the page `$S/dry1132r12` with its `question.json`, and the record: the check against v26 (-7974516739, `record/v26-check-1132.md`), the gaps filed on #1289 (-7974525279) with the pointer on #1644 (-7974525784), round 11's review and answers (-7975160843, -7975258874) and round 11's sheet (-7975283389, `record/stage4-r11.md`), and #1631 at `22c19c97`. I read the code at `b7248398`, the checklist's comments on #1644, #1377's sheet, #1658 -7974463452 and the owner's #147 answer; measured the captures in `$S/cap10/A`; replayed the patches and ran the builder on copies outside the repository; and merged the open PRs' shared files three-way on scratch copies. I did not write this page.

### What holds

- **The posts.** -7974516739, -7974525279, -7974525784, -7975160843, -7975258874 and -7975283389 each equal their file in the record. The check was posted at 01:11:12Z, after the last edit of the checklist comments it measured (01:08:47Z to 01:09:14Z); the sheet, at 01:41:48Z, is the last post.
- **The builder.** Round 10's `build.py` with the three patches, in order (the last given 7975283389 and 7975258874), gives `build-r11v.py`, `build-r11z.py` and `$S/page-1132-r11/build.py`, each byte for byte. `$S/docs-1132/build.py` is the same file.
- **The page.** A copy of `$S/page-1132-r11`, run with the brief's command and `--out` in my own folder, prints "542 KB, 87 pictures, 13 quotes, checks clean". Its `index.html` and `question.json` are byte-equal to `$S/dry1132r12`. Round 11's `shots` and `measure.json` equal round 10's, so no picture changed.
- **#1631 at `22c19c97`** (a draft; `a4d2133d`, `0a3b5fa4` and `22c19c97` are round 11's). Its page folder holds the same 142 files as `$S/docs-1132`: 131 are byte-equal and 11 differ only in CRLF, under the repository's `* text=auto`. `$S/docs-1132`'s builder, `page.html`, `overlap.js`, `measure.json`, `shots`, models and shared record files equal round 11's folder and `cap10`'s models, and its `index.html` and `question.json` equal `$S/dry1132r12`. So #1631 rebuilds to the page reviewed here. Its README names round 11's record files with their comment ids and gives `--main 2cbdb4b7`.
- **Main.** GitHub's main is still `1d965897` (#1673), after `3544089e` (#1674), as the sheet says.
- **The open PRs**, at the heads the sheet names (#1651 `92f554c6`, #1599 `81cbc734`, #1595 `e72cda38`, #1665 `7f3c4f0e`). I merged three-way the files each shares with the mock's change over `2cbdb4b7`. #1651 conflicts in `RebarXDerived.cs` and merges `RebarXScenarios.cs` clean. #1599 conflicts in `RebarXScenarios.cs`. #1595's one shared file, `PileScheduleBuilder.cs`, merges clean. #1665's three shared files merge clean. All as R11-6's answer says.
- **The zone tables, where a type is chosen.**
  - `PasteText` leaves out the × (`TableEditor.Input.cs:164`). It refuses the whole block at the first target column that takes no input (`:169`, with `IsTyped` = not `ReadOnly`, `:645`), before it looks at any row, so the «*» row too.
  - `SetFilled` makes the whole column read-only (`TableEditor.cs:321-327`; `TableView.cs:280`). `ZoneFillOf` does it for Type and No. whenever a type is chosen (`RebarXContent.cs:981`).
  - `KeepCageType` (`:951`, called at `:252`, `:444` and `:739`) chooses Pile types' first mark whenever Pile types is read and holds one.
  - From–to is derived and sits right after Length (`RebarXDerived.cs:42`). The results follow the last column (`RebarXResults.ZoneColumns`).
  - Excel's columns are Type, No., Length and the two inputs (`RebarXTables.cs:494`, with the tables at `:287-294`). Their header words (`:111-122`) are the ones the builder types.
  - No other zone column takes no input. So the six outcomes as drawn and with From–to moved hold, and so do A's "3 of their 6" and B's "only 1 more of their 6" (but see R12-4 for where no type is chosen).
- **Long values' numbers**, on `$S/cap10/A` with `rows.py`'s rule, read at x 1500 and 1600 where no marker crosses:
  - Ring distribution is 260 → 321 = 61 and the Test pile title 584 → 645 = 61 (the two `settings-new` 1100 captures). Pile tests is 413 → 534 = 121, on five lines, and every one-line row is 42.
  - The Pile tests line is 122 characters (`model-1132.json`'s `longTests`).
  - Unit's ink: "Even with both ends ·" 969–1117 and "From top" 969–1031. The Test pile title's choice runs 969–1098 and 969–1055. Unit's inner width is 964–1130, 167 (`measure.json`: 963 → 1131). 236 to 241 is the two lines' ink with a space, plus Unit's insets.
  - At 600 × 400, `measure.json` gives Source 651 → 924, 273. "The engineer; blank = 75, for 1:75" has ink 656–890, 235.
  - v26's 34 is `th,td{height:34px;…;white-space:nowrap}` (`docs/rebarx/pages/2026-12-16-piles-module-concept-v26/v26.html:73`), 51 at 150 %.
  - One nuance, not a finding: Value's half cap (`TableRecord.cs:968`) would take about 3 px back from a Unit 70 px wider at 600 × 400, so Source would keep about 206, not 203. "About" covers it, and 235 is still cut.
- **The check's counts.** Its table has 100 lines: 25 match, 69 covered, 4 not applicable and 2 missed, as the sheet says. Its dated correction says what changed from the agent's draft: 60 → 61, and 162 → 121 rule to rule.
- **The grid gaps.**
  - #1377's sheet (-7952938895) and tasks (-7955937015) have no row for G4, G20, G21/G23 or G30. Row 15, "The header, as today", keeps Windows' header and names no type.
  - G29's 42 is the owner's #147 answer (-7748702806): «28 بكسل (D19 وSupabase)», over the recommended 34; 28 at 150 % is 42.
  - See R12-3 for what the checklist adds.
- **Round 11's answers.**
  - R11-1: `stage4-r11.md:14` gives 51 of 73, 15, 13, the two `loading` pictures, 36 and 22.
  - R11-2: main's two merges are named, read at main's head.
  - R11-3: every line `stage4-r11.md` cites points at what it names at `b7248398`. That covers `RebarXTables.cs:494`, `:126-127`, `:234`, `:237`, `:242`, `:309-310`, `:312` and `:313`; `RebarXDerived.cs:42`, `:48-98`, `:56` and `:103-106`; `RebarXContent.cs:981`; `RebarXScenarios.cs:143`; `PileInput.cs:205`; `RebarXSettings.cs:97`; `Capture.cs:85`; `TableEditor.Input.cs:344`; and `TableRecord.cs:463`, `:499`, `:500`, `:502`, `:544`, `:584`, `:710-715` and `:1095`.
  - R11-4: the v26 item now says "as the Pile types comparison below shows".
  - R11-5: Q2's new sentence holds. Round as the code says is an optional `Flag` (`RebarXTables.cs:581-582`). An optional column's absence is a warning (`TableReading.cs:99-100`; `TableProblem.cs:127`), and nothing adds the column to an old workbook.
  - R11-6: as the open PRs above.
  - R11-7: `--main` feeds the footer and the allowed numbers, and the README's command gives it.

### Findings

**R12-1, should fix: Long values puts the wrap to the owner as better, but cites only the measurement. It names no source for "better", and does not mark the weighing as the session's own.**
- **Where.**
  - `$S/page-1132-r11/build.py:709-713`, the item's second half: "For you to judge as better, as To confirm's «A long text wraps» asks: wrapping cuts nothing in Value or Unit, and no pick moves a column."
  - `:719`, its one cite: "#1132 -7974516739, miss 1 of the check".
  - To confirm's «A long text wraps» (`:412-428`), which the item points to, names no source either.
  - The sources sit on the page only inside the sheet's quoted row 24 (`record/stage4-r11.md:161`): Supabase `table.mdx@86c813ec:57-61` and Windows typography. That row also says "The half cap, the long-text mark, the first choice as Value's measure and Unit's rule are the session's own".
- **What fails.**
  - `mbi-ask`: "The source of each recommendation is cited … A recommendation that no source settles is marked as the session's own."
  - The item recommends: Against concept v26 "puts this to you as better", and The rest's recommended "As drawn" includes the wrap. It gives the page's reasons and the cost of one line, but cites only the check, a measurement.
  - The check itself says the reason "is the page's own, its row 24 (S; N, a proposal)" (`record/v26-check-1132.md`, miss 1).
  - Row 24's sources allow a cell to wrap. None of them weighs a taller row against v26's one line and a cut Source at 600 × 400. That weighing is the session's own. The same page marks such a weighing for Q3's A (`build.py:619`: "No source weighs a second paste against a study: that weighing is the session's own"), but not here.
  - Under the owner's rule (#1644), "better" is his to judge, so the page has to show him what "better" rests on.
- **Fix.**
  - After "no pick moves a column", add: "Supabase's table (`table.mdx@86c813ec:57-61`) and Windows typography let a cell wrap (the sheet's row 24). No source weighs a taller row against v26's one line and a cut Source at 600 × 400: that weighing is the session's own."
  - Point To confirm's wrap item at the same sentence, or at row 24.

**R12-2, optional: the new sentence on the checklist blames #1644's checklist for the page's own earlier claim.**
- **Where.** `build.py:737-740`: "Its checklist (#1644 -7973478070) was then measured … and four gaps of the grids' look that it counted as held by #1377 were held by no record".
- **What fails.**
  - "It" is the checklist. The checklist's comments (-7973456546, -7973458096, -7973459433, -7973464321, -7973465530) never name #1377, and have no "covered" column.
  - "covered: #1377" is the check's own mark (for example PT-C2, PT-T3, PS-C2 and PS-T3 in `record/v26-check-1132.md`). Its note 1 says those lines "rest only on the page's claim".
  - The #1289 post says it rightly: "#1132's page had said that #1377 holds the grids' look". The page tells the owner the opposite of the record it cites, about another lane's work.
- **Fix.** "…and four gaps of the grids' look that this page had said #1377 holds were held by no record".

**R12-3, optional: "The grids' look" says the four gaps "were held by no record", and gives the row height as settled "as the checklist says". The checklist asks the owner about three of the four, and about the row height again.**
- **Where.**
  - `build.py:715`: "The white ground, the type sizes and the cell inset were held by no record: they are filed on #1289 now. The row height is your answer on #147, as the checklist says."
  - `:720`, its cite.
  - The #1289 post says the same (`$S/page-1132/record/c1289-grid-gaps.md`): "four differences … that no record holds", and "G29, the row height, is already held".
- **What fails.**
  - #1644's Settings checklist (-7973465530, "Open questions (16)") asks:
    - 1, "Row height: v26's 34 (51 px), or the owner's #147 choice of 28 (42 px)?";
    - 2, the cell fill (G4);
    - 3, the headers' fill and type (G21, G23);
    - 7, the table's font (G20).
  - The Pile types checklist (-7973459433) asks 1 (G20) and 13, "Row height: v26's 34 or the window's 28? (G29)".
  - Only G30, the cell inset, has no question.
  - So three of the four gaps were held, as open questions to the owner, though by no issue that builds them. The row height is the owner's #147 answer, made against concept v12 before his rule of 2026-12-23, and the checklist puts it to him again.
  - Classing it as "settled by your answer" hides that question. #1289 now holds G4, G20 and G21/G23 a second time, beside #1644's questions.
- **Fix.**
  - "No issue held them: #1644's checklist asks you about the ground, the header's type and the table's font (its open questions 2, 3 and 7), and about no cell inset. All four are filed on #1289 now. The row height is your answer on #147, 28 (42 px here); the checklist asks you again whether v26's 34 should replace it (its open question 1)."
  - Add a line to #1289 -7974525279 that points at #1644's questions, so that the two records do not drift apart.

**R12-4, optional: Q3's zone tables cite #1658 for outcomes #1658 reads differently, and give one state only. B's reason does not explain its number.**
- **Where.**
  - `build.py:597-605`, the paragraph.
  - `:611-614`, A, and `:628-632`, B. Both also appear in `question.json`'s Q3.
  - The comments at `:534` and `:570-571`, and the message at `:581`.
  - `:2` and `:784`, the docstring and the page's search line.
- **What fails.**
  - **#1658 reads the whole row differently.** #1658 -7974463452's table reads a whole zone row as "Refused at From–to, nothing written". The page cites #1658 "read from the code" and says "Refused at Type, which the page fills".
    - The page is right where a type is chosen.
    - #1658's reading is what happens where none is: Pile types not read (`RebarXContent.cs:900`). There every zone shows, and Type and No. "stay the user's to type" (`:980`).
    - The page names neither the difference nor that state. Round 10's text named both: "or, with no type to choose, at From–to".
  - **Where no type is chosen,** A's "3 of their 6" still holds, but From–to after the inputs takes all six: 3 more, not "only 1 more", and a whole row is not "still refused, at Type".
  - **The builder credits #1658 with the session's reading.**
    - The comment at `:570-571` says #1658 read that "a whole row is refused wherever From–to sits, as the page fills Type", and `:581` stops the build "against #1658".
    - #1658 says neither. Its "whatever order the results take" is about the results, and it never mentions Type being filled. That reading is the session's own, R10-2's.
    - `:534` says #1658 read "the code at the mock's head", but #1658 names #1665's `7f3c4f0e`. The rule is the same at `b7248398`.
  - **B's reason.** B gives "Excel's zone table has no From–to" as a reason that the move gains only one paste. With From–to after the inputs, Excel's five columns line up with the window's (the × is left out). Only the filled Type and No. refuse the whole row.
  - **A's pastes.** A says a zone "goes in as two pastes". Excel's Length, Count and Bar sit side by side, so a zone also takes two copies, as A says of Pile types.
  - **The search line.** The docstring and the page's search line still name only Pile types' results.
- **Fix.**
  - After "closes them to a paste", add: "#1658 reads a whole row as refused at From–to. That is where no type is chosen, when Pile types is not read, and there From–to after the inputs would take all six."
  - B: "…would take only 1 more of their 6 where a type is chosen: the page fills Type and No., so a whole zone row is taken only if the paste skips the columns the page fills…". Drop "Excel's zone table has no From–to" from the reason.
  - A: "two copies and two pastes".
  - Make the comments and `:581`'s message name the session's reading.
  - Bring `:2` and `:784` up to both places.

### The eleven axes, on round 11's change

| Axis | Result |
|---|---|
| 1. References | R12-1: Long values cites only a measurement. R12-4: the zone outcomes cite #1658, which reads them differently. The other new cites hold: #1132 -7974516739 note 1, #1289 -7974525279, #1665 and #1377's task 3, #1395, and #1289's item 4. |
| 2. Values | Nothing new is drawn. Every number Long values quotes holds on the captures (What holds). The zone counts come from the builder's own pass over the columns, and each is tied to `paste_numbers`. |
| 3. Accessibility | The page only gains text, and a zone table built like Pile types' (`<th>` headers in `.scroll`). No product surface changed. |
| 4. States | R12-4: where no type is chosen, the zone tables are left out. |
| 5. Honesty of the data | R12-2 and R12-3: the page says what the checklist did or holds, and the checklist does not say it. R12-4: #1658 is credited with a reading that is not its own. |
| 6. Project rules | The mock never merges and takes no version. #1631 is a docs draft. R12-3: G4, G20 and G21/G23 now sit both on #1644 and on #1289. |
| 7. Words | R12-4: B's reason, and A's "two pastes". The counts read right at 1 and at many ("1 more", "3 of their 6", "1 value", "3 rows of 1 value"). |
| 8. Smallest size | Not re-run (Not checked). Nothing new is drawn at 600 × 400. |
| 9. Cost | None: the change is to a page and the record. |
| 10. Collisions | As the sheet says (What holds). #1631 is the page reviewed. |
| 11. The profile's own axes | No control is drawn, and nothing on Excel's thread changes. Native-first and the keyboard walk are untouched. |

### Not checked

- **The layout check.** Headless Edge (`--headless=new --dump-dom`, 1024 and 720 wide, on a copy of the page in my folder) wrote empty pages and exited 0. I left it there, as the brief says. I did not try 375 or the Browser pane, so the session's "clean at 1024, 720 and 375" is its own.
- **The pastes in the window.** I ran no gallery, build or test, and no probe. The zone pastes, in both states, are read from the code at `b7248398` only, as the page's are.
- **The rest of the check.** I did not measure its other 98 lines again. I measured Long values' rows and every number the page quotes, and read the checklist rows the four gaps rest on.
- **The conflicts.** I checked them with three-way merges of the shared files (`git merge-file` on scratch copies), not with `git merge-tree`. That covers only the files both sides change.
- **#1631 beyond its page folder,** and its CI.
- **The pictures.** Round 11 changed none (`shots` and `measure.json` equal round 10's), so I did not look at them again. I looked only at the three crops Long values rests on.
- **The writing guide.** I read only the sentences round 11 changed against it.

### Counts

- Must fix: 0
- Should fix: 1 (R12-1)
- Optional: 3 (R12-2, R12-3, R12-4)
