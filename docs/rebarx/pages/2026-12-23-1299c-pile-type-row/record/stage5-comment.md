**1299c, stage 5 (critical review), round 1, 2026-12-22.** Owner: 1299c's session (local_52aa559a).

Two independent reviewers had only the owner's page (built from the gallery at `cd5409d0`), its marker sheet, `mbi-design` and the profile. Reviewer 1 took axes 1, 2, 5, 6, 7 and 10; reviewer 2 took axes 3, 4, 8, 9 and 11.

**Result: back to stage 4.** There are 3 must-fix findings and 14 should-fix ones. Nothing has gone to the owner.

### Must fix
1. **Look C was drawn without the platform's dark seam.** `WindowView.CreateChoiceRow` gives the row no `IControlThemeApi`; tables get one (`WindowView.cs:276, 299`). So C's white buttons in the dark packs are not the native base as the window would draw it, and the reason given for the exception rested on that picture.
   - **Fix:** the row takes the seam, and C's buttons ask for Explorer's dark theme in a dark pack. Then C is re-captured, and the reason is restated from the new pixels.
2. **The edges fall under 3:1 at 100 %.** A 1-px pen at a half-pixel position is antialiased across two pixels (`ChoiceRow.cs:697-728`): 1.69–1.83:1 for A's edge and 1.87–2.50:1 for B's chosen edge, computed. They pass at 150 % only because there the middle pixel row keeps the full colour.
   - **Fix:** draw the shapes with `PixelOffsetMode.Half`.
3. **Many types: no picture wraps, and the row's height has no limit.** Twelve types fit on one line even at 600×400. At 100 types the row takes about 8 lines, and at 600×400 the tables keep about 56 DIP.
   - **Fix, the study's answer to point 2 (the session's own bound):** the choices take at most two lines, and more scroll inside the row, with the chosen one kept in view. Draw 40 types at both sizes.

### Should fix, and how each is handled
- **The question says A and B need the owner's exception** to native-first (profile §3), each with its reason.
- **Classes, part by part.** Supabase's own checked states give A's exact pair: `checkbox.tsx@86c813ec:24` is `data-[state=checked]:bg-foreground data-[state=checked]:text-background`, and `radio-group.tsx@86c813ec:85` fills the checked dot with `foreground`. `RadioGroupLargeItem` (`:66`) gives B's edge on B's track. So A is S, and B's edge and track are S. B's dark look is N, since oxygen#5 measured Claude's control only in light. C is T.
- **Map corrections:**
  - row 5's sentence case is `copywriting.mdx@86c813ec:229-232`;
  - rows 11 and 18 cite code and Oxygen 0036, not a rules document, so they are reclassed G.
- **Values the study set itself:** `Inset = 2` (no record measures it) and `LabelGap = 10` (concept v26, which governs nothing).
- **Five statements the pictures contradict:**
  - the row wrapping;
  - «4 DIP between choices» (A and B use 0);
  - «A only» on two states that show a chosen choice;
  - Mint light's C cell (1.29:1, not "the same colour");
  - A's text leaving out its ring-alone ratios.
- **C's focus cue** is Windows' dotted rectangle, not the window's ring: 1.22:1 in Clay dark. It is measured again after the seam and added to section 5.
- **Screen readers:**
  - the note (Pile types not read) becomes the group's description;
  - a choice made by the user announces the new line, as `PageArea.cs:712` announces.
- **States to draw:**
  - a type in error that is not chosen;
  - hover and pressed in A and B;
  - filtered to nothing, where the empty tables name the chosen type;
  - nothing can be drawn;
  - one type, and kept after Recognize again, in every look.
  - The keyboard walk is run by a test, and its result goes on the page.
- **A silent failure:** when the drawings cannot be made at all (a refused table, an exception), the left-out list is empty and no type is marked. The row will mark every type «Not drawn» then.
- **Cost:** the row asks the drawings' whole path, every type's elevation and sections included (`RebarXDrawingTab.cs:186-194`). It will ask only the list, through one `PileDrawings.LeftOutOf(schedule)` that `Draw` uses too, with the bound named at the call. One choice at 100 types is to be timed in a Release build.
- **The words of a left-out reason** («Not drawn (Error)») are an enum name. Filed as **#1464** for the Drawing tab and the row together, so the two never differ.
- **Numbers:** the line follows the tables' own format, «18000 mm», not «18,000 mm». The two sat on one screen.
- **The Drawing tab keeps its own type picker:** stated on the page, with **#1379**.
- **Collision: PR #1448** (open, `claude/1301c-window-lists`) edits `OnModelChanged` and adds code after `CageTypes()` in `RebarXContent.cs`, where 1299c also edits. Whichever merges second rebases onto the other, under the no-overlap rule.

### Optional
These are fixed, or left with the stage 7 notes:
- «cage» becomes «cage length», the table's header;
- the gallery opens the tooltip at the choice's foot, which the page will say;
- "every colour is the pack's own" leaves out the error glyph, WinForms' own bitmap;
- C's ellipsis cuts by UTF-16 unit, and becomes text elements;
- `SetNote` disposes a focused choice, and will move focus first;
- B's contrast table pairs its ring with the raised choice, which the ring does not touch: it becomes the ring against the track, with the tooltip's pair added;
- **stage 7:** in a contrast theme a choice shows no change under the pointer. This waits on the owner's look, since in C Windows draws it.

**Next:** the fixes, a fresh capture, the page again, then a second review round.

🤖 Generated with [Claude Code](https://claude.com/claude-code)
