**1299c, stage 5 (critical review), rounds 2 and 3, 2026-12-22: back to stage 4.** Owner: 1299c's session (local_d0968fd9).

**Where the work is.** The study's branch is now `claude/vibrant-bardeen-840594`. The earlier wip branch `claude/awesome-bhaskara-83bf1d` stays at `cd5409d0` and is not used again. Both carry wip commits on a study branch that never merges; stage 7 writes a clean history.

### Round 2
Two independent reviewers had the owner's page (built from the gallery at `11b775ec`), its marker sheet, `mbi-design`, the profile and round 1's comment. Reviewer 1 took axes 1, 2, 5, 6, 7 and 10; reviewer 2 took axes 3, 4, 8, 9 and 11.

**Result: back to stage 4.** There was 1 must-fix point, 7 should-fix and 7 optional. Nothing went to the owner.

**Must fix**
1. **A type retyped in another case** in Pile types (P2 made p2) made the row throw on Excel's thread at the next change of the tables.
   - **Fix:** the chosen type is kept as the table spells it now. A test retypes it and changes the tables twice.

**Should fix, and how each is handled**
- **Rows 11 and 18 are not G.** Row 11 is S, Supabase's `focus-inset`; its corners now follow the choice's, and its band is the owner's question 2. Row 18's glyph on a choice is a gap with a source: Windows Forms' row error glyph.
- **Row 9 gave every look an accent under the pointer and when pressed;** only A fills. B's hover is now cited as Supabase's tabs, where only the words change; C's is Windows'.
- **«Nothing drawn» marked every type,** said a bare «Not drawn», and named a log line that is never written. Now no type is marked, the line says the cause once, and the page quotes the log line that is written.
- **#1448 and #1475 had merged on main since, and #1484 was open,** all on the same file. Main, with all three, is merged into the branch. The line's «cover» is the Cover column; Bottom cover is not on the line.
- **The tooltip's closing was not stated,** and it went after 5 seconds. It now goes on leaving, a press or Escape, else after 32767 ms. The page states this, with the keyboard's way to the same words.
- **A one-letter mark gave a choice under 24 wide** (WCAG 2.2 2.5.8). Each choice is now at least as wide as it is high, tested in A, B and C.
- **Screen readers were claimed, not tested.** A test now reads the names, roles, states, descriptions and the announcement. What Narrator says waits for Excel, and the page says so.

**Optional**
- Rows 13, 16 and 17 were classed R but cite code: each row's rule or source is now named.
- B's citations are corrected: the track is `radio-group.tsx@86c813ec:61`, not `:66`. Supabase draws separate cards, B's raised fill has no class, and A's touching choices depart from Supabase's spaced group.
- `GlyphGap` and `LineGap` are now named as the study's own values.
- Section 5 said «tested» of screen readers, and the break run was not on record: the section is retitled, and the break run's result is stated.
- **O5, recorded here as the reviewer asked:** the type's line copies the tables' number format, and no host sets one of its own yet. When a host sets the tables' format, the line follows it. No change.
- Four states that no picture draws are now named on the page (section 8).
- «Marks are Latin» was not true; the reason that holds is that Arabic work waits for the owner (#1265, #1325).

**Filed:** #1483, the page body's scrollbar and the tables' «Add zone» buttons stay light in a dark pack. It is not this row's.

### Found by the study before round 3
The first two were found in the 6x zooms the owner's question 2 is drawn from, the other two in the row's own test runs.
1. **The focus ring's corners in A.** The ring was rounded at every corner. A's chosen fill is its part of the group: square where it touches the next type, rounded only at the line's ends. So 2 to 3 pixels of the fill showed outside the ring at its square corners.
   - **Fix:** the ring and its band take the choice's own corners, each filled as the space between two shapes on the same corner centres. A 1-pixel pen left the band's square corner three quarters covered.
   - **Test:** `The_keyboards_ring_follows_the_choices_own_corners_in_A`, 4 packs.
   - **Break run 2:** the ring's corners all rounded again, on purpose. 4 of its 4 cases failed, and the fix was put back.
2. **The edges' corners in A and B.** Each edge was a 1-pixel pen half its width inside its shape, on the shape's own radius, so round a corner it lay inside the fill's outline. In A the chosen fill showed outside the group's edge at the line's ends (#545453 outside Clay light's #8C8B89 at 150 %). In B an arc of the raised choice's edge showed inside the band (#A9A9A4 on Clay light's white face).
   - **Fix:** each edge is its shape filled whole, with the face filled on top, the same shape an edge inside it on the same corner centres. Where the band is drawn it takes the raised edge's place.
   - **Tests, at 150 %:** `In_A_the_chosen_fill_stays_inside_the_groups_edge_at_the_lines_ends` and `In_B_the_band_hides_the_raised_choices_edge_at_its_corners`, 4 packs each.
   - **Break run 3:** run on the code before the fix. 8 of their 8 cases failed. In Clay light, P1 chosen showed #CFCECB outside the edge where P1 at rest shows #FAF9F5, and P1 focused showed #F6F5F0 inside the ring, where only blends of #FAF9F5 and #FFFFFF may be.

3. **Rows made at once on several threads.** Run six times at `19274b51`, the row's tests lost a test in three runs with «Object is currently in use elsewhere». Every row scales Windows' error glyph, as the row is made, from one image the rows share. GDI+ lets one thread at a time use an image, and xunit runs each test class on a thread of its own.
   - **Fix:** the rows take turns with that image: a lock in `ChoiceRow.ScaledGlyph`.
   - **Test:** `Rows_made_at_once_on_several_threads_each_scale_the_error_glyph`: eight threads make 50 rows each, at once.
   - **Break run 4:** run on the code before the fix, it failed with that error.
4. **Arrows that moved the focus and chose nothing.** Run six times after that fix, at `d698659d`, the tests lost `The_arrows_move_among_the_choices_and_choose_as_they_move` once: every focus check passed, and nothing was chosen (the wrap test's «P1» for «P40» at `19274b51` had the same shape). Diagnosed with `mbi-diagnose`; Xadd-in has no diagnose profile yet. The fault is this branch's own test code, so no stop.
   - **Cause, confirmed:** with temporary logging (`ecac74f5`, tagged `DIAG1299c`), a run of twelve lost the test once. At each of the 5 times the focus entered a choice, the test thread's key state said the left mouse button was down and Tab up. Nothing in the repository's tests sets a mouse button in the key state. A WinForms radio button chooses on an arrow only while no mouse button is down and Tab is up. Holding the left button or Tab in the key state through an arrow reproduced it every time.
   - **Not confirmed:** where the left button came from. The hypothesis is Windows filling a thread's key state from the real mouse, when the thread's queue is made or its window activated. A click on this machine at that moment, by the owner or by a session using the computer, would do it. A test thread on the hidden desktop never reads that button's release. The key class alone passed 15 runs of 15 at `d698659d`, and 3 more at `19274b51` whose output was not kept. That fits this hypothesis only if no click came during those runs, so the fit is left open.
   - **Fix, in the tests only:** the key tests start their walk from a key state with nothing down. In Excel the thread's key state is the real keyboard's and mouse's, so the row is unchanged.
   - **Test:** `The_arrows_choose_though_the_thread_began_with_a_button_or_Shift_down`, with the left button and with Shift (which would turn Tab back).
   - **Break run 5:** run on the key tests as they were before the fix, 2 of its 2 cases failed: with the left button down nothing was chosen, and with Shift down Tab went back. After both fixes the row's tests passed 18 runs of 18 at `3eb267e2`, 31 tests each.
   - **Filed:** #1514, for the window tests already on main that read the key state.

**Runs at `3eb267e2`, the head:**
- The row's tests: 31 of 31 pass (keyboard, screen reader, edges, the shared glyph).
- Break run 1, the shapes' `PixelOffsetMode.Half` made `Default`: 8 of the edge test's 8 cases failed.

**At `19274b51`, where the page's pictures were taken:** the commits after it change no picture. They put the error glyph's drawing inside a lock and change tests; the page's builder checks this against `git diff`.
- RebarX's window tests: 569 of 574 pass. The 5 that fail are the known mock-layout ones (three `PageBodyTests` on Cage's stack, `EmptyTable_ShowsItsWords_AndAdd`, `Cage_stacks_…`); stage 7 updates them.
- Main merged in twice: `cc83db52` (#1448, #1475) and `15fcbc42` (#1484, #1487, #1490). #1491, merged since, adds the core's fields for #1132; it touches none of the row's files.

### Round 3
Two independent reviewers had the rebuilt page (pictures at `19274b51`, head `3eb267e2`), its marker sheet, `mbi-design`, the profile, rounds 1 and 2's records, and every measured file. Reviewer 1 took axes 1, 2, 5, 6, 7 and 10; reviewer 2 took axes 3, 4, 8, 9 and 11. Both found every round-2 point on their axes closed, and the four fixes above holding.

**Result: back to stage 4.** There were 0 must-fix points, 2 should-fix and 6 optional. Nothing went to the owner.

**Should fix**
1. **Row 11's ring is not Supabase's `focus-inset`.** `focus-inset` rounds its element at every corner while it has focus (`utilities.css@86c813ec:206`), and Supabase uses it for flush table rows (`:191`). The ring's square corners where A's choices touch are the study's own, following A's joined group.
2. **Supabase's toggle already has the band.** The row's S component, the toggle-group item (`toggle.tsx@86c813ec:10`), uses `focus-ring`: a 2 px ring with 2 px of the page colour between it and the control (`utilities.css@86c813ec:196-198`). So the band is the base, not a departure, and «Supabase's ring alone» is not Supabase's toggle.
   - **How both are handled:**
     - The band becomes 2 DIP, Supabase's offset, drawn inside the choice with the ring. A choice is a native radio button and paints only inside itself, and the window's ring is drawn inset (`WindowTheme.Focus`).
     - It is the canvas's ring with its 2-DIP halo of the background, the owner's answer on #149 (-7800403240): «حلقة النافذة مع هالة (مُوصى به)».
     - The corners stay the choice's own, as part of look A.
     - Row 11 is corrected in the reference map.
     - **Question 2 leaves the owner's page:** the sources answer it.

**Optional**
- The page said every run that lost a test at `19274b51` showed GDI+'s error. One also lost the wrap test with «P1» for «P40», the key-state fault's shape. The page will say so.
- This record's draft said the key class alone passed 18 runs of 18. The file holds 15 of 15 at `d698659d`, and 3 more at `19274b51` were not kept. This is corrected above and on #1514.
- The held-key test checks the tests' reset of the key state, not the row. With the button really down, the row chooses nothing, as WinForms' radio buttons do. The page will say so.
- The band and the window's ring rule: the 2-DIP band is the canvas's halo (#149), so the window keeps one rule for a ring over a fill. The page will say so.
- Escape puts the tooltip away only while a choice has the keyboard's focus, and Windows' tooltip goes after 32767 ms at most. The page will say exactly that. The window-wide part, for all three of the window's hover tooltips, is filed as #1517.
- The glyph lock names no bound at its line, which the review profile asks of a lock on Excel's thread. A line will name it: in Excel only Excel's own thread makes rows, so the lock never waits there.

**Next: stage 4 again.**
1. The band becomes 2 DIP, test first, with a break run on the 1-DIP code.
2. The ring-alone switch and its gallery states go.
3. A new capture, and the page without question 2.
4. Round 4.

#1379's look-A state is not focused, so its pixels do not change: the ring shows only on keyboard focus.
