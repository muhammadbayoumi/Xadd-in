**1299c, stage 5 (critical review), round 4, 2026-12-22: 2 should fix, back to stage 4.** Owner: 1299c's session (local_d0968fd9).

### What changed since round 3
The study's branch `claude/vibrant-bardeen-840594` is now at `211c9749` (round 3 reviewed `3eb267e2`).

- **The keyboard's ring is Supabase's toggle ring.** It follows `focus-ring` (`toggle.tsx@86c813ec:10`; `utilities.css@86c813ec:196-198`: `ring-2`, with `ring-offset-2` in the background colour).
  - It is drawn inside the choice, as the window's ring is: 2 DIP of the ring's colour, then 2 DIP of the page colour, then the choice.
  - The band was 1 DIP. It is now as wide as the canvas's halo (#149 -7800403240). The page also said that this gave the window one rule for a ring over a fill. Round 4 found that false (should fix 1 below).
  - Its corners are the choice's own, as Supabase's ring takes its toggle's.
- **Question 2 is gone from the page.** The row's `FocusBand` switch and the gallery's ring-alone states went with it. The owner's page asks one question: which look.
- **Row 11 is S**, the toggle's `focus-ring`, translated inside the choice (T). The page's note on row 11 says so. The map's row stays as recorded, word for word.
- **Tests first.** `The_keyboards_ring_has_two_DIP_of_the_page_colour_inside_it` has 16 cases.
  - At `44b9e93a`, on the 1-DIP band, it failed 16 of 16.
  - At `211c9749` it passes.
  - With the band put back to 1 DIP on purpose (break run 6), it fails 16 of 16 again.
- **The runs at `211c9749`:**
  - the row's tests pass 47 of 47;
  - break runs 1 to 6 each fail whole (8, 4, 8, 1, 2 and 16 cases);
  - the row's tests run 18 times in a row on a hidden desktop, and all 18 runs are whole, 47 tests each;
  - the RebarX window tests pass 569 of 574. The 5 failures are the same 5 as in every round, which stage 7 updates.
- **The new capture** (167 pictures), against round 3's:
  - the 8 ring-alone pictures are gone;
  - the 8 focused A and B pictures changed only inside the focused choice's box;
  - the other 159 are the same, pixel for pixel;
  - look C's contrast and every edge measure as before.
- **The window's sizes, after #1526.** The gallery draws every window 30 DIP taller than its size (#1526, found by #1379's review). This study's pictures are touched the same way: "600×400" is drawn 600×430, and "1100×640" is drawn 1100×670.
  - The page's captions and headings now give the size drawn. The builder measures it from the capture and checks it against #1526's figures.
  - Every claim the page makes at the least size is about width: twelve types on one line, forty types scrolling. They hold.
  - The row is docked above the part that scrolls, so the 30 DIP show more of the zone tables, not more of the row.
  - The gallery's fix is not made here. The PR's pictures are taken again once it lands.
- **A collision, told both ways.** #1378 part 2 (local_075a9e16) will edit `RebarXContent.cs` in three places: result columns in View(), a posted recompute in OnModelChanged, and a RebarXResults field. It will also make `RebarXDrawingTab.ReadOf` read a shared RebarXRead. This branch changes the same regions, and that session has been told where:
  - `_zoneViews` gains `Add` (RebarXContent.cs:183, :903);
  - View()'s read, words and Add move up (:604-616, :651);
  - OnModelChanged calls `ShowTypeRow()` (:738-740);
  - `LeftOutOf` reads as ReadOf does (RebarXDrawingTab.cs:219-226), so it should read the same shared RebarXRead once that lands.
  - A recompute that rebuilds a zone view must set Cage's filter to the chosen type again.
  Whichever PR lands second merges main in.

  That session confirmed:
  - its recompute reads `_zoneViews` items by name, and does not unpack them;
  - it recomputes only the derived values and rebinds nothing, so Cage's filter stays;
  - ReadOf takes its read from the shared `RebarXResults.Current`.

  At this study's merge, `LeftOutOf` reads that same one.
- **#1449's mass rule** (PR #1535, `f02cb5a5`; the coordinator's word, #1449 -7959424335): the row's line shows the type, Ø, cover, cage length and pile count, and no mass. So nothing changes here. A mass on it later would read `BbsMasses.TypeKg` and `BbsMasses.KgPerPile`, with the dash at 0 piles.
- **Round 3's optionals:**
  - section 5 now says that one run lost at `19274b51` also lost the wrap test;
  - the run count was corrected on this issue and on #1514;
  - the held-key test is said to check the tests' reset of the key state, not the row;
  - the tooltip's Escape and time-out are said as they are, with the window-wide part filed as #1517;
  - the glyph's lock names its bound in the code.

### Round 4
Two reviewers, each given the page, its sheet, the design skill, the profile and every measured file, read `211c9749`.
- Reviewer 1 (axes 1, 2, 5, 6, 7 and 10) found 0 must fix, 2 should fix and 3 optional points.
- Reviewer 2 (axes 3, 4, 8, 9 and 11) found 0 must fix, 0 should fix and 1 optional point. They also found every point of round 3 closed. And they found #1526's handling honest and enough:
  - at 600 wide the row is 97 DIP;
  - at the true 400 high, the zone tables keep about 218 DIP, or about 158 DIP with banners at their cap;
  - so the pictures need not wait for the gallery's fix.

Each finding was checked at the code. Each, and what this study does about it:

| | Finding | What changes |
|---|---|---|
| **Should fix 1** (reviewer 1) | The page says the band "keeps one rule for a ring over a fill" (§4 "Decided", and §9's round 3 table). That is false. On main `b3b3c55f`, the tree, the strips and the close button draw a bare 2 DIP ring at offset 0, with no band (`PageTree.cs:538`, `WindowRenderer.DrawFocus` at :175-190, `PageArea.cs:968`). The canvas's halo is #149's knockout. Open PR #1515 adds a third form: Claude's measured ring, 1 px at offset 2 (`AlertCard`). | The page and the row's comment say that the row takes the canvas's form, a ring over a halo, and not the window's bare ring at offset 0. They say why: on A's chosen fill a bare ring is 2.59:1 in Clay light, 1.84:1 in Clay dark and 1.97:1 in Mint dark (4.34:1 in Mint light). The difference across the window is filed as #1542. |
| **Should fix 2** (reviewer 1) | Twin values. The row typed `FocusRing = 2` and `FocusOffset = 2`, and its test typed 2 and 2. But the comment and the page said these are `DrawingCanvas.FocusRingDip` and `FocusHaloDip` (DrawingCanvas.cs:66, the same assembly). If the canvas changes, the row parts from it without a word. | Tests first. `cf26eb88` makes the row's ring tests read `DrawingCanvas.FocusRingDip` and `FocusHaloDip`, rounded as the row rounds its sizes (`DpiScale.ToPixels`, half away from zero). The band's test is renamed `The_keyboards_ring_has_the_canvas_halo_of_the_page_colour_inside_it`. Then `a8b3e48c` makes the row's two constants `(int)DrawingCanvas.FocusRingDip` and `(int)DrawingCanvas.FocusHaloDip`. Two twin runs show the coupling: the canvas's values are made 3 for the run, then the ring tests run against the row before the fix (its typed 2s; expected to fail) and after it (expected to pass). The window's own repeated ring literal is already #1090's OPTIONAL-1. |
| Optional 1 (reviewer 1) | Clay's band cites Supabase only. Claude's measured ring (#887 -7881855932, "1 px, offset 2") gives the same offset of 2. #149's 2 DIP width, the owner's word, outranks Claude's 1 px. The Clay source belongs on the sheet, under the per-pack rule (#306 -7800605080). | Taken. Row 11's note and the row's comment cite #887 for the offset, and say why the width is #149's. |
| Optional 2 (reviewer 1) | §4's sheet says "stage 5's two rounds corrected". There were three. | Taken. It now says four. |
| Optional 3 (reviewer 1) | Two open PRs touch the study's files. #1515 ("#994: the dialog family's AlertCard and the window's confirm") changes `WindowView.cs` and `tests/RebarX.UI.Tests/PageBodyTests.cs`. This study changes `WindowView.cs` (+24) and `PageBodyTests.cs` (+1, `CreateChoiceRow`). #1534 ("RebarX: main bars that stop end at their zone…") changes `PageBodyTests.cs`. Today they sit in separate hunks. | Taken. The page and this record name both. Stage 7 merges main in and orders against whichever has landed. |
| Optional (reviewer 2) | The canvas rounds half to even (`Math.Round(FocusRingDip * dpi / 96f)`), and the row rounds half away from zero (`DpiScale.ToPixels`). At 125 % the row draws its ring and band 3 + 3 px, where the canvas draws 2 + 2. At 225 %, 5 + 5 against 4 + 4. So the claim should be put in DIP, and the canvas's rounding filed. | Taken. The page and the code give the ring and band in DIP ("2 DIP, the canvas's halo"), never in pixels. The canvas's rounding is filed as #1543, for the drawing lane (#141). |

**Verdict:** two should fix points, so the study goes back to stage 4 (mbi-design: "Every *must fix* and *should fix* returns the proposal to the stage it came from").

**Next:**
1. Run the row's tests again, with break runs 1 to 6 and the two twin runs. Break 6 now puts the canvas's halo line back to 1. Then a new capture (cap11), RebarX's window tests, and 18 runs in a row, all at `a8b3e48c`. These are running now.
2. Change the page for each finding above, rebuild it, and check its layout.
3. Round 5: two fresh reviewers.
4. If round 5 is clean, publish the page and send the owner's one question: which look, A recommended.
