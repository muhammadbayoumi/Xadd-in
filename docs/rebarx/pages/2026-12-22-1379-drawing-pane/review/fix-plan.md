# #1379 stage 5, round 1: the fix plan

This plan is provisional until the two adversaries report. It covers the findings in `findings-{A,B,C,D}.md`. Every must fix and should fix sends the mock back to stage 4. A departure that the owner must choose is drawn side by side and goes on the stage-6 page; it is not decided here.

**Filed so far:** #1526, the gallery bug (the mbi window comes out 30 DIP taller than asked). The coordinator, 1299c and #1377 have been told.

## Fixes made in the mock (claude/1379-mock-s5)

### F1. Harness size (B-M1, #1526)
- **Change:** `ScenarioHost` corrects the window's bounds after `NCCALCSIZE`, so the client equals the scenario's size.
- **Then:** retake every picture, and re-measure:
  - the share of the cage shown at a true 600 × 400;
  - whether the first row of sections shows at a true 1100 × 640;
  - a 600 × 400 picture scrolled to the sections.

### F2. Export (C-M1, C-M2, D-M1)
- **O1 A's target pictures:** no Export and no view switch on the input pages. Correct `MockO1A.cs:22`.
- **`ChosenMark()`** returns `_shownMark` when there is no picker.
- **An interim state, drawn and labelled:** after #1379's build and before #1415, with the switch and Export, and Export writing the type that is shown.

### F3. Following the page (C-M4, D-S2)
- **On page switch:** a page that comes to the front sends its Current again. In the mock this is a platform hook; it goes into #1432's spec.
- **Cage:** its choice is published after `BuildContent`.
- **Draw:** Pile types P2 → Piles B-02 → back to Pile types, where the pane shows P2.

### F4. Refused read (C-M3)
- **Words:** the pane says the shared sentence from `NothingDrawn` (the table … could not be read (Busy)).
- **Draw it** at both sizes, light and dark. To make the read refuse, use 1299c's gallery hook.

### F5. The band's look (B-M2)
Bars and rings must reach 3:1 or more on the band and on the lap, in all four packs. The contrast pack draws no fill.
- **Options to compute:**
  - α ≤ 0.07;
  - no fill, with the edges marked;
  - a paper casing under the bars.
- **Next:** the study picks one and draws the others side by side, as a departure.

### F6. Section cells and dots (B-M3, A-S1, A-S2)
- **Cells:** at least as wide as today's full-width section (that is the reference: 4.33 DIP dots). So there is one column at the narrow pane, and more only when the pane is wider.
- **Columns:** min(sections, columns that fit).
- **Layout:** computed on the client width, keeping the scroll bar's gutter.
- **The alternative,** drawn side by side: three to a row with a least dot of about 3 DIP at fit (level of detail, a renderer feature like #1454).

### F7. Font (A-M1)
- **Change:** the side pane's body takes Segoe UI at the window's text size, from the window's font (`SidePaneParts`). It lands in P1's PR, with P3.

### F8. Words (A-M2, A-S6, A-S7, C-S4, C-O1..O4)
- **D2:**
  - a heading that holds at 0, 1 and many;
  - the type, and on Piles the pile;
  - no drawing nouns over a left-out type.
- **«*» blank:** what is missing, then how to add it.
- **Left out:** words for each reason; Proportion uses `CageLength`. Mark them as #1464's placeholder.
- **Captions:**
  - one name, also in the accessible name;
  - the bars one to a line;
  - a lap said;
  - the ring named where it differs.

### F9. 4d (A-S4, C-S2, D-S2)
- **The choice:** «blank» is S (Supabase's Studio clears the preview); «keep» is the departure. Recommend «blank».
- **#1432:** with «blank», its rule 3 («*» sends nothing) changes. #1432 is held until 4d is answered.
- **Draw:** a Piles row with no type, under each option.

### F10. A rename in place (C-S3)
- **Change:** the refill reads the current row's new mark and follows it by 4d's rule; never fall back to `Types[0]`.
- **Draw:** P2 renamed P4, and a mark cleared.

### F11. A drawing that fails (C-S1)
- **Change:** a small cell shows a short word; the full sentence goes in the list; the Log Viewer link only once #1169 wires it.
- **Draw it** at 600 × 400.
- **Open question:** `DrawingCanvas.Say` is the drawing lane's code; check whose it is.

### F12. Cost (D-S1); goes into the build spec
- Reuse the canvases.
- Coalesce `Follow` through the dispatcher, keeping the last mark.
- D2 repaints narrowly (#1431's spec).
- Excel's selection is dispatched or filtered.

### F13. Live region (B-S1)
- One polite UIA notification for each followed change, the last one only.
- The elevation's accessible name holds the mark.

### F14. D2 long mark (B-S2; #1431's spec)
- An ellipsis, a tooltip and the accessible name; ⌄ set to Overflow Never.
- **Draw:** a long mark at 600 × 400.

### F15. #1507 and #1454 (D-S3)
The sheet records:
- what the pane draws between #1507 and #1454;
- that the build drops a709fef3's scene hooks.

### F16. Floor (D-S4, B-O1)
- **The floor:** per drawing, from the scene's labels with their halos, at layout. Or the worst case of a set of shapes at 96, 144 and 192 DPI.
- **Restate the share of the cage shown.**
- **File:** the short-zone «A» collision, for #1328's label work.

### F17. Values (A-S3)
- **Move:** pad, gap and the row layout go to a shared part (`PlaceKeepingPanel`).

### F18. Classes (A-S5, A-S1, A-O3)
- **Class every row** S, T, M, R, G or N, and close every N.
- **The 4 DIP caption gap:** needs a source, or the owner's choice.
- **Fix the citations.**

### F19. States (C-O5, D-O1)
- **Draw:** mint dark, and the keyboard walk (focus on a section).
- **List as not drawn:** a dark contrast theme, which needs a system high-contrast setting.

### F20. Already on main
- **B-S3:** the lap fill, plus the contrast pack's fills. A new issue.
- **B-O2:** the grid's current cell at 4.4989:1. A comment on #1377 item 3.
- **A-O2:** the dark scroll bar. Is it #1483? A comment there.

## Optionals
- One issue lists them, or each goes to the issue that owns it:
  - D-O2 → #1439 and #1464;
  - C-O3 → marked on the stage-6 page.
