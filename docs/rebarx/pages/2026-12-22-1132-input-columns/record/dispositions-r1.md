**#1132 step 3, stage 5 round 1: what the session does with each finding (2026-12-22).**

The review is -7958190804. Each must fix and should fix goes back to the stage it came from; a second independent review follows. Owner of step 3: session local_c18fc26b (worktree hungry-kalam-719081, mock branch `mock/1132-step3-columns`, which never merges).

**Must fix**
- **M1, accepted.** The profile's rule (`.claude/mbi-design-profile.md:87`, #1375) is checked: a state for the owner builds `RebarXContent` as the host does. Every #1132 state is now built on the host path (`Open1132`, as `RebarXScenarios.OpenTakingData`), with the study's rows in an `InMemoryTableStore`. Every picture is captured again.
- **M2, accepted as a question for the owner.** The repository has no way to hide one table column: a search of `modules/rebarx/mbi.rebarx.ui`, `platform/mbi.platform/Editing` and `platform/mbi.platform/Window/Table` finds none. A Developer build is `LogMode.Current == RuntimeMode.Developer` (`mbiXaddin/Infrastructure/Logging/LogSinks.cs:57`), as the ribbon's Developer-only buttons use it. The page asks Q2, "When do the 18 inputs show?":
  - A (recommended; CLAUDE.md, "an unfinished feature merges hidden (Developer-only or unwired)"): they show in a Developer build only, and reach a release when the first output that reads them lands.
  - B: they show to everyone now, as an exception to that rule. An engineer can type values that change nothing on a sheet yet.
  - C: the UI PR waits until the first output lands. The core PR still merges.

  The Drawing sheet line keeps today's words until its three new rows are printed.

**Should fix**
- **S1 to S3, #1504's design changes.** Value's width comes from the values of a bounded length (numbers, choices, fixed rows), capped at half of what Column and Unit leave. A text value wraps within that width, and its row grows. Unit's width comes from the units and the widest single choice; an option's other choices wrap between them.
  - Sources: Supabase `table.mdx@86c813ec:57-61`, class S, which allows wrapping. Windows typography (learn.microsoft.com, "Clipping and ellipses"): "Clip text, and wrap if multiple lines are enabled". Fluent 2's table page could not be read (it returned a 404 page).
  - With nothing cut, a keyboard user reads every value. Source's cut is on main today: filed as #1528, not fixed here.
  - The page draws the cut, today's fit (`MBIX_1504=before`), against the wrap.
- **S4.** 100 % and 200 % go under "Not drawn". The hidden desktop takes the monitor's 150 %, and the gallery has no switch to set its DPI. Arabic stays out by the owner's deferral of 2026-12-21 (#1265, #1325).
- **S5, the missing states:**
  - (a) A workbook made before #1132, drawn: `old-top`, `old-design`, `old-pile-types`. Each missing column gives the warning "The table has no column '…', so its cells are read as empty." (`TableReading.cs:99-100`). The owner's rule of 2026-12-20 (the only user; no old-version compatibility) means nothing adds the columns. The page shows the count.
  - (b) The editor open on Pile tests, drawn: `settings-editing`.
  - (c) A type with a blank Diameter (P4) and one over V-01's 10000 mm (P5), drawn in `pile-types-problems`. The CSL tube count shows nothing for either.
  - (d) Excel goes under "Not drawn": only the coordinator loads a build into the owner's Excel.
  - (e) The keyboard walk is written in the stage-4 record.
- **S6.** Filed as #1527, with the numbers and the review's three options. Both values are on main already, so it is outside step 3 (the coordinator's rule 3, #328 -7955856100). The page names it.
- **S7.** Verticality tolerance's Source becomes "The engineer; blank = 75, for 1:75". The units sentence reads "1:N for the verticality tolerance, typed as N: 75 for 1:75".
- **S8.** "The engineer" leaves the Sources of Piling method, Over-casting and CSL tube projection. Over-casting and CSL tube projection keep "Blank = … mm"; Piling method has no Source. The page asks who decides them.
- **S9.** Coordinate grid's Source is blank, as Key plan piles' is, and the EPSG code leaves the window.
- **S10.** "Maximum spacer level spacing" and "Setting-out piles".
- **S11.** Q1's A becomes "TEST PILE TYPE <type>" and "PILE TYPE <type> (TEST PILE)", #755's notation. Each option gets its reason, its source and its cost (glyph, typing, length, wording).
- **S12.** #755 (open), #1270 (open) and #1323 (closed) join the collisions. The mock now holds main e0b1119a.
- **S13.** The rows are classed again: a session's proposal is N with its gap source, a code precedent is named as one, and row 24 becomes S.

**Optional:** O1's first three wordings are taken: "Yes marks a type whose piles are test piles.", "CSL tube count". O2 is taken: the mock's own sample has no P-05 (#1509 stays open for the gallery). O6 is taken: the loading state is drawn on the host path (`settings-loading`). O3 is left: a badge sits on its element's top-left corner, as every gallery capture draws it (`tools/gallery/Capture.cs:190`), and the dashed outline shows the element. O4, O5 and O7 to O9 are left as they are.

**Next:** recapture is running. Then compose the pictures and look at each composed image once. Then the stage-4 record, round 2's review, and the page.
