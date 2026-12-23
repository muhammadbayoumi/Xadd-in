Reviewer 2, stage 5 round 7 (#1299 part c). I only read: nothing edited, run, committed or posted. Code paths are under <worktree>. The page text is <scratchpad>/1299c\page\r7-text.txt. The measured files are in <notes>\.

**1. Round-6 points on my axes**

- **Should fix: the screen reader heard no value's source. Closed.**
  - ChoiceRowRun carries a Description and refuses one without a value (ChoiceRow.cs:87-115). The row says the description after the value and a comma (ChoiceRow.cs:588-589).
  - A blank Cover and a counted Pile count take the same constants their fallbacks use: RebarXDerived.CoverDescription and PileCountDescription, one place each.
  - Mass per pile takes the description of Pile types' own column (RebarXContent.cs:1215-1216, via RebarXResults.TypeColumns).
  - The test checks against the cells themselves at run time, not against copies. RebarXEditingTests.CageLine.cs:275-317 reads the ToolTipText of the Pile types cells and asserts the line's cover, count and mass descriptions equal it. It also asserts that AccessibleDescription holds each one and that P2's typed values say nothing.
  - ChoiceRowLookTests pins the spoken string without «↓», and breaks T4–T9 go red.
- **Optional: the relayout cost, and section 7 leaving out the row's update. Closed.**
  - 1299c-cost12.txt times the row's share of a change: 0.8, 1.5, 2.1 and 6.1 ms at 3, 12, 40 and 100 types (5.6–18.6 ms at 100). It also times the row's own share: 0.7, 1.1, 1.5 and 4.8 ms.
  - Every figure I compared matches the page (r7-text.txt:541 and section 7). Laying out only the line is left to the build, and the page says so.
- **The question left for me, "the line's values take no tooltip": acceptable.**
  - The values are painted pieces that cannot take focus, so a tooltip would serve the pointer only.
  - A new hover tooltip would add to #1517's two 1.4.13 shortfalls (r7-text.txt:353).
  - The look and the legend carry the kind, and UIA carries the source.
  - Today the source words are #296's placeholder anyway. The page's stated reason is only half right (see O1).

**2. New findings**

**S1, should fix (axes 3 and 8): at the page floor the line's «Not drawn: …» reason is cut, and nothing shows it whole.**
- WindowSizes.PageFloor is 320 DIP, "WCAG 2.2's reflow width (1.4.10, Level AA)" (platform/mbi.window.core/WindowSizes.cs:50-53). The page reaches it at the 600-wide minimum window with the side pane open (WindowSizes.cs:15-17). The profile's floor is that size at 200 %, and all sizes scale through Px, so the DIP figures below hold there.
- The line starts at 4 + 52 («Pile type») + 10 = 66 DIP (ChoiceRow.cs:756-757), which leaves 254 DIP of room.
- A line breaks only between parts (ChoiceRow.cs:806). A single part wider than the room is clipped to it (:816) and drawn on one line with an ellipsis (:699-700).
- Measured in Segoe UI 14 px with Pillow:
  - «Not drawn: the table RebarX_PileCaps could not be read (Busy)»: 383 DIP. With Parties it is 373, with Settings 381, with References 397.
  - «Not drawn: RebarX could not read which pile types it draws»: 361 DIP.
- At 320 DIP these show as «Not drawn: the table RebarX_PileCaps c…», «Not drawn: the table RebarX_References…» and «Not drawn: RebarX could not read whic…». The part lost, "could not be read (Busy)", is the part that tells the user to finish the cell's edit.
- The line has no tooltip: UpdateTips serves only the choices (ChoiceRow.cs:966-980).
- Nothing on the page or in the tests catches this:
  - The page says "nothing is cut" (r7-text.txt:359).
  - Its pictures are at 1100×640 and 600×400 only (r7-text.txt:54, 70).
  - The least-page test lays out only P1's normal line (PageBodyTests.cs:294-322).
- The words were already there at b8ca0f4c, so round 6 missed this; #1654 did not bring it.
- Not a must fix: the state is transient (Busy), a screen reader hears the whole words, and the refused table's own page says them.
- Fix: let a words part that is wider than the room on its own wrap. SetNote already measures and draws its note with Wrap (ChoiceRow.cs:783, :697). Add a least-page test on the Parties-refused state asserting that each placed piece is as wide as its words.

**O1, optional (the tooltip question): the page's reason is half right.**
- The page says "the legend names each look, and the cells, where the values are typed, keep theirs".
- The legend names the kind, not the source a screen reader hears.
- Mass per pile is typed nowhere: its cell is a derived column.
- So a sighted pointer user on Cage cannot read a value's source without opening Pile types.
- Say that on the page, and record on #296 that the choice is judged again once its words replace the placeholder.

**O2, optional (axis 4): section 8's list of unshown states is stale.**
- It still lists "the two cases where this mock shows the dash while Calculate prints a mass (section 4)" (r7-text.txt:562). Section 4 says "both went with the merge of main's #1654" (r7-text.txt:360).
- The state that replaced case (a) has no picture, only a test (CageLine.cs:130-153). In that state a block table is refused, the line shows the mass, the row marks no type and the line says why.
- List that state instead. The count "Six states" changes with it.

**Checked and sound:**
- **One decider for left-out types.** The row and Draw both use PileDrawings.LeftOutOf on the content's one read (RebarXResults.ReadOf). Breaks R1–R3 each go red on 1 of 32 (1299c-break10.txt).
- **#1626's rounding.** It reaches the line and the column through the same read's schedule (PilePreferences.RoundAsCode), so there is no second decider.
- **The pictures/tests split is sound.** The 647069a1 merge touches none of the row's files; it brings only main's TableEditor KindAt refactor and TableRecord. Pictures, contrast JSON and edges JSON are identical between cap19 and cap20, and 744 of 744 tests pass at 647069a1. So the e0dae5d1 tests, breaks and cost stand.
- **Excel's thread.** The round's diff of ChoiceRow.cs, RebarXContent.cs and RebarXDerived.cs (b8ca0f4c..647069a1) adds no thread, timer, async or Invoke.
- **Cost.**
  - At 100 types a change costs the shared read (21.6 ms) plus the row's share (6.1 ms).
  - The row no longer draws: LeftOutOf takes 0.0 ms, against 133.9 ms for Draw.
  - No backend change and no release are needed.
  - The page says the largest real list is not on record.

Result: 0 must fix, 1 should fix, 2 optional.
