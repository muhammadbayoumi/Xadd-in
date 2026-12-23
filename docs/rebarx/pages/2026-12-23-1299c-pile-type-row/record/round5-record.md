**1299c, stage 5, round 5 at `b39db2b0`: two independent reviewers, with 0 must fix, 2 should fix and 6 optional. The proposal goes back to stage 4.**

Each finding below was checked against the code before it was recorded.

### Reviewer 1 (axes 1, 2, 5, 6, 7, 10)

All of round 4's points on these axes are closed: the one ring rule (filed as #1542), the twin values, #887, the round count, and #1534 (merged in at `ee9330e9`).

**Should fix 1: the line's looks clash with #1377 Q1 A (-7954919905).**
- **Confirmed at the code.** `ChoiceRowRun` has one bool, `Derived`, and the line uses it for the cover, the count and the mass (`RebarXContent.cs@b39db2b0:1088, 1093, 1115`).
- **What #1519 does (open, `029f7f27`).** It gives each kind its look in one place, `TableEditorColours.LookOf(ValueKind)`:
  - typed: upright;
  - derived: italic, `muted-foreground`;
  - inherited: italic, `tertiary-foreground`, with «↓» after the value.
- **Decision: back to stage 4.** Each part of the line takes Q1 A's kind, and its look from `LookOf`:
  - a typed value: upright, in the line's colour;
  - a type's blank Cover, which shows Settings' cover: inherited;
  - its blank Pile count, counted on Piles: derived;
  - its mass per pile, a result: derived;
  - the dash (see optional 3): upright.
- **How the kind gets there.** mbi.rebarx.ui cannot see mbi.platform's internals, so `ChoiceRowRun` says each value's kind with #1519's public `FallbackKind`.
- **#1519 in the mock and the build.** The mock merges #1519 so that the owner sees the real looks, and the build waits for #1519.
- **The legend.** #1519's legend is made only from the kinds the page's grids show. On Cage it would read «Typed · Derived» above a line that shows «↓». Filed as #1596.

**Optional 1, "what the sheet prints".**
- The line follows each change, while the sheet changes only when Calculate runs.
- The page and the code comments will say instead: "what Calculate prints for the tables as they stand".

**Optional 2: a dash where Calculate prints a mass.**
- **(a) A refused block table (RebarX_Parties, _Revisions or _References). Confirmed.**
  - Calculate runs on the seven pile tables alone: `CanRun` is `Usable(BbsReads(reads))`, at `RebarXCalculate.cs:82-83`.
  - The Drawing tab's `ReadOf` needs all ten tables, and so does the mock's `ScheduleOf`.
  - So does #1378 part 2's `RebarXRead.Of` (`5cadbb96`), which the build will read.
  - Raised with #1378 part 2's session, since its Pile types column Mass per pile has the same case. The page lists the case.
- **(b) The Drawing tab is open and `Draw` throws.** The build reads #1378 part 2's read, which builds the schedule without drawing, so this case is gone at the build. The page lists it until then.

**Optional 3: the dash's italics.**
- The dash will be drawn upright, as Supabase's is (`QueryPerformanceGrid.tsx@86c813ec:255`). Q1 A gives "none" no kind.

**Optional 4: slips.**
- (i) §4's column will say "what stage 5's rounds corrected or added".
- (ii) #1515 merged as `09ad5958`, and comes in with main `2bf0a904`.
- (iii) The comment at `RebarXContent.cs:1107` will say "the Issues tab", not "Pile types' Checks".
- (iv) The doc at `BbsSchedule.cs:101` will say that Cage's line uses `Of(PileSchedule)` too.

**#1378's row 15 point:** the reviewer agrees that every dash shows its reason on the line.

### Reviewer 2 (axes 3, 4, 8, 9, 11)

All of round 4's points on these axes are closed: #1543, the contrast of the bare ring, and the twins.

**Should fix 1 (axis 4): the P-06 state.** A typed Pile count sits beside a mass divided by the counted piles.
- **Confirmed at the code.**
  - The core counts the type's rows in Piles. The typed number feeds only P-06 (`PileScheduleBuilder.cs:242-262`, `Issues.cs:259-264`).
  - `KgPerPile` is the type's mass over its counted piles (`BbsMasses.cs:148-155`). That is the mass of one pile, whatever the typed count says.
- **Answered by the owner's #1377 Q1 A (-7954919905), word for word:**

  > "Pile count's blank shows the number of piles that name the type, in the derived look, because the core uses that count. A typed count feeds only check P-06, and the cell shows it upright, as today. If it differs from the counted one, the row keeps it while its masses use the counted one, and only P-06's warning on the cell says so."

- **So the count does not change.** The line follows the table (study row 17), so it keeps the typed count, upright.
- **Stage 4 draws the state:** P2 with 4 typed and 2 rows in Piles. A test pins it.

**Optional 1:** the page will give the numbers for the wrap at 600×400:
- the row grows from 98 to 126 px (65.3 to 84.0 DIP);
- with forty types, from 146 to 174 px.

**Optional 2:** section 8's Narrator check will add the dash and the «↓». The spoken text carries no «↓», and no accessible text is added, since Supabase's dash has none.

### Next step

1. Merge main `2bf0a904` and #1519 `029f7f27` into the mock.
2. Write the tests first:
   - the row draws each kind in `LookOf`'s look, with italics, its colour, and «↓» after the value but not in the spoken text;
   - Cage's line: a blank Cover is inherited, a blank count is derived, the mass is derived, and the dash is upright;
   - the P-06 state.
3. Make the change, then break it and watch the tests fail.
4. Add the P-06 state to the gallery, then capture again.
5. Update the page: a kinds table, #1596, the two dash cases, and the wording.
6. Review round 6.

The build still waits on #1519. The legend goes under the row when #1562 lands.
