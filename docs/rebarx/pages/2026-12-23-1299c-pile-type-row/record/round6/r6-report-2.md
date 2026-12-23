**Round 6 review, reviewer 2 (axes 3, 4, 8, 9 and 11).** I reviewed the code at b8ca0f4c. The head, 53106b05, changes no code, only the page's docs folder (checked with `git diff`). I edited, ran and posted nothing.

**1. Round 5's points on my axes**

- **Should fix 1 (axis 4, the P-06 state): closed.**
  - `LineOf` keeps a typed count upright (RebarXContent.cs@b8ca0f4c:1108–1111), and the mass per pile comes from the counted piles.
  - `Cage_line_keeps_a_typed_count_Piles_counts_otherwise…` (RebarXEditingTests.CageLine.cs:178–210) checks three things: P-06 is raised, No. of members is 2, and «4 piles» has no kind.
  - The gallery draws the state (RebarXScenarios.cs:156–160; row-clay-light-a-typed-count-differs.png, row-clay-dark-a-typed-count-differs.png, at both sizes).
  - Section 3 quotes Q1 A, and break L5 is red.
- **Optional 1 (wrap heights): closed.** Section 3 gives 94→122 px (62.7→81.3 DIP) and, with forty types, 142→170 px. It also explains round 5's 98→126: that measure included the marker box's 2 px on each side.
- **Optional 2 (Narrator): closed as wording.** Sections 5 and 8 say the «↓» is not read out and the dash has no words of its own. A test pins it (ChoiceRowLookTests.cs:90–102). See should fix 1.

**2. New findings**

**Should fix 1 (axis 3): a screen reader hears none of the line's kinds.**
- Since 1a5d3048 the line tells typed, inherited and derived apart only by italics, colour and «↓».
- Its accessible description is each part's `Words + Value` (ChoiceRow.cs:97 and 570–571). The announcement after a keyboard choice uses the same words (:551–560).
- The window's own rule for these same values is in `DescribeCell` (TableEditor.Access.cs:69–90): a cell says "everything the grid shows of it only by a glyph, a colour or italics … and where an italic value comes from". It takes that from the fallback's description (`ItalicDescription`, TableEditor.cs:913–920), which also serves as the cell's tooltip (:662).
- RebarXDerived.cs:69–74 gives Cover and Pile count those descriptions. Today they are #296's placeholder (TableEditorParts.cs:15).
- So what a screen reader hears of a value's kind is decided in two places:
  - they already disagree: the cell says its fallback's description, the line says nothing;
  - they will drift further when #296 supplies the words;
  - a pointer user also gets no tooltip on the line's values, while an inherited cell has one.
- This fails WCAG 2.2 SC 1.3.1 (Level A).
- **What a user would hit.** P1's Cover is blank. A sighted user sees an italic grey «cover 65 mm ↓», with «Inherited ↓» in the legend. Narrator reads «… · cover 65 mm · … · 24 piles · …», exactly as a typed 65 mm and a typed 24 would read. The test's summary (ChoiceRowLookTests.cs:18–19) says the reader hears a value "as it hears a cell's", which is true only of the value.
- Round 5's optional 2 accepted that the glyph is not read out. It did not weigh the three kinds the line has carried since then.
- **Fix:**
  - each run carries the description its table's cell gives the same value, so there is one source;
  - `Describe` adds it, as `DescribeCell` does;
  - the test is pinned again;
  - section 5 says the kinds are not heard, not only the arrow.

**Optional 1 (axis 9): every new line lays out the whole row again, and the change column leaves the line out.**
- `SetLine` calls `Lay()` (ChoiceRow.cs:562), though only the line changed:
  - it measures every choice again (`FlowAt` :809, run twice once the choices scroll, :743–749);
  - it places every choice;
  - it resets every choice's tooltip (`UpdateTips` :945–957).
- From 1299c-cost10.txt, the same six-part line with the legend unhooked takes 0.3 ms at 3 types and 7.4 ms at 100.
- A choice also rebuilds the legend four times: once for each of the three `ShowOnly` → `Bind` → `LegendChanged` (TableView.cs:502–507 and 482, main's code), and once for the row (ChoiceRow.cs:565). Each is about 1.0 ms at 100 types (8.4 − 7.4).
- The line is laid out at every table change too (`OnModelChanged` → `ShowTypeRow`, RebarXContent.cs:761 → 1060). Section 7's change column times only `LeftOutOf`, and says "the row asks only…". At 100 types a change costs the row about 20.9 + 8.4 + 1.6 ≈ 31 ms, not the 20.9 ms shown.
- It stays under 50 ms at the study's own 100 types: a choice takes 20.4 ms, the slowest run 24.7 ms. So this is optional.
- **At the build:**
  - lay out only the line when the choices have not changed;
  - add the line to section 7's change row.
- Otherwise section 7's account is honest: it cites ChoiceRow.cs:562, and it does not claim to split the rise from 14.9 to 20.4 ms between the changes.

**Checked and sound**
- **The legend follows the line every time it changes.**
  - `MakeBody` makes the row first and passes it to the legend (RebarXContent.cs:354–361).
  - The row's first line is set before `MakeLegend` reads it (`CageRow` :1034; TableView.cs:151–185).
  - A choice (:849), a change of the tables (:761) and a Recognize (a new body) each end in `SetLine` → `KindsChanged` (ChoiceRow.cs:565).
  - Tests: a choice and a Recognize (CageLine.cs:212–239); five lines in turn (ChoiceRowLookTests.cs:124–165); a table change reaches the line (RebarXEditingTests.Cage.cs:346–381). Breaks M1–M4 are each red.
- **Contrast, recomputed:**
  - an inherited value: 4.58, 5.38, 5.40 and 6.52 in Clay light, Clay dark, Mint light and Mint dark (Clay light passes by 0.08);
  - a derived value: 8.31 to 10.34;
  - the contrast theme's GrayText: 5.17;
  - look C draws on the same ground as A and B (1299c-c-contrast-cap17.json).
- **Typed and derived differ by italics, not by colour alone.** That meets WCAG 1.4.1 and Q1 A's task 2, and section 4 says so. Not an issue on my axes.
- **Smallest size.** At the window's least page, 320 × 315 DIP, the row, the legend and Cage's first zone row all show, and the legend's width fits (PageBodyTests). The row makes its italic font again at each DPI change (ChoiceRow.cs:619–634), and no Label keeps it.
- **Runs.** 56 of 56 row tests (1299c-keys.txt); 637 of 637 RebarX tests; 56 of 56 in each of the 18 repeated runs.
- **The profile's checks.** Everything stays on Excel's thread; no new timer, async code or COM call.

Result: 0 must fix, 1 should fix, 1 optional.
