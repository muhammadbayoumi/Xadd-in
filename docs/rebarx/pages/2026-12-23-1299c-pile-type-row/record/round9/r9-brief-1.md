You are an independent reviewer of a UI design study: muhammadbayoumi/Xadd-in, issue #1299, part 1299c. The piece is RebarX Cage's pile-type row: «Pile type [P1][P2][P3]» above Cage's three tables, the chosen type's line under it, and the tables showing only that type's zones. This is stage 5, round 9. The page goes to the owner next, who chooses one of three looks (A, B, C) from it.

**What blocks (the owner's rule, #328 -7980477336):** only a fault the user meets:
- a wrong number or drawing;
- a crash;
- lost input;
- a wrong refusal;
- a window page not like concept v26 or better (#1644 -7968946962);
- a page statement that would lead the owner to a wrong choice.

Everything else is optional: wording of records, structure, naming, duplication. List optionals in one line each, five at most.

**What changed since round 8** (its record: <scratchpad>/1299c/round8-record.md; earlier rounds are closed):
1. **No row with no type to choose** (ruling 6, #1644 -7973764542, and the coordinator's rulings of 2026-12-23):
   - Pile types not read (missing or refused): Cage draws no row. Its page shows a Warning in the module's own words for a table it could not read, with the window's × to close it. It stays closed until Pile types is read again. With the undo notice, the two keep the order they were first shown in. Cage's three tables show every type's zones.
   - Pile types read and empty: no row and no banner. Cage's body is the Pile types table, whose empty state says «No pile types yet.» with «Add pile type».
   - The last type deleted while Cage is open: the row hides at once and is never drawn empty.
2. **Main merged in** (88b5c4cb, #1665): the grid's headers carry their units, number headers stand on the right over their values, and columns fill the width.
3. **The page opens in Arabic now, for the owner**: the question, each look close up in light and dark, and what each choice means; `question.json` asks it in the same words. The study under it stays in English, as the evidence. The page also gained the states above, the window at its least with the Drawing pane open, and what the owner asked for first: the input tables' look (#1698), which is built in its own PRs and is not this question.

**Decided already, so not findings:**
- Cage's No. column goes left at the build, through #1694's option (#1289 -7975105301). The pictures show it right.
- The Warning's words are the module's own today; #1591 holds their replacement for the owner.
- The page's 14 px inset is the window lane's (CG-S1) and #1698's.
- The black text in the dark Drawing pane is #1503.
- The group's edge at 3:1, clearer than v26's (darker in light, lighter in dark), goes to the owner as «better».
- Radius and the greys wait on Q12 (G1, G19).

**Where things are:**
- The page: <scratchpad>/1299c/page/out-real/index.html, its question in page/out-real/question.json, its pictures in page/out-real/img/ (ask-*.png are the opening's close-ups, RebarX-<theme>-row-<look>-<state>[-<size>].png at 150 %, row-*.png crops, concept-*.png beside v26).
- The code: the worktree <worktree> (branch claude/vibrant-bardeen-840594, draft PR #1651; its head 16acc133 adds only the page's docs folder). The pictures and runs are at 256a3729.
  - The whole change: `git diff 88b5c4cb 256a3729 -- platform modules tools tests`.
  - Round 9's own: `git show 60a78557` (tests first), `git show a35309a7` (the change), `git show 418f5909` (the gallery).
  - Look at the code in ChoiceRow.cs with one thing in mind: the unchosen looks and the diagnosis commit ecac74f5 (undone by e731c0a3) are dropped at the build.
- The runs: <notes>/:
  - 1299c-red12.txt: round 9's tests on the code before the change; 1299c-green12.txt: after it;
  - 1299c-break12.txt: round 9's change broken ten ways;
  - 1299c-rebarx-r13.txt: every RebarX window test; 1299c-keys.txt: the row's; 1299c-runs-r13.txt: the row's 18 times.

**Rules:** you review, you do not fix. Do not edit, create or delete any file, commit, push, post, or run builds or tests. Read-only commands and small Python checks (`python -I`, Pillow is installed) are fine. Read the page from its files, not in a browser: the app's browser is in use. GitHub is read-only (`gh`).

**Your side: what the user meets.** Look at the window as the engineer who will use it, and at the page as the owner who must choose from it.
1. **The look against v26.** Open the concept-*.png pictures and the row crops. Is look A like concept v26 or better, in light and dark, at 1100 × 640 and 600 × 400? The tables under the row are not in question.
2. **The new states.** Open the pictures of types-not-read, types-refused, types-not-read-and-undo-notice (and -scrolled), no-types, drawing-open and drawing-open-nothing-drawn, light and dark. Does each tell the user what is wrong and what to do? Is anything cut, overlapping, unreadable or misplaced?
3. **The steps.** Choosing a type, adding the first type, reading again after a refused table, closing the Warning: does each take the steps a user would expect? Check in RebarXContent.cs where a picture cannot say.
4. **The words.** Every string the row, its line, the Warning and the empty state show, at 0, 1 and many types.
5. **The page.** First the Arabic opening, which is what the owner reads and answers from: is it plain, is every sentence and number in it true to the study and the pictures under it, and does it leave out anything that would change the choice? Then read sections 1 to 4 and 8. Is the question clear, and is each option's description true to its pictures and numbers? Spot-check five numbers against the pictures or the measured files. Does any sentence contradict what the pictures show?

**Report**, under 600 words. For each blocking finding: the evidence (file:line, picture name or number), and exactly what the user or the owner would meet. Then the optionals, one line each. If nothing blocks, say so plainly and say what you checked. End with one line: «Result: N blocking, N optional.»
