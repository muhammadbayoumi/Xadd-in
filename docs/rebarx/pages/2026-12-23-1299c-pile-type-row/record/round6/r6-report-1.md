**Round 6, reviewer 1 (axes 1, 2, 5, 6, 7, 10): page and mock at `b8ca0f4c`, docs folder at `53106b05`. Two should-fix findings, no must-fix or optional.** I changed, wrote and posted nothing.

**(1) Round 5's points on my axes**
- **Should fix 1 (the line's looks against #1377 Q1 A): closed, except the typed colour (N1).**
  - Each part takes its look from `TableEditorColours.LookOf` (`ChoiceRow.cs:687-697`).
  - A blank Cover is inherited (`RebarXContent.cs:1106`).
  - A blank Pile count is derived, and a typed one upright (`:1111`).
  - The mass is derived and the dash upright (`:1130-1137`).
  - Tests: `ChoiceRowLookTests` in 5 themes, and the 8 Cage-line tests.
  - Breaks K1–K6, L1–L5 and M1–M4 each turned red with the counts the page gives (`1299c-break7.txt`, `1299c-break8.txt`).
- **Optional 1:** closed. Page §4 and `RebarXContent.cs:1122,1140` say "for the tables as they stand".
- **Optional 2:** closed. §4 names (a) #1598, fixed by #1607's read, and (b) the Drawing tab whose drawing throws. §8 lists both.
- **Optional 3:** closed. The dash has no kind (`:1137`). `QueryPerformanceGrid.tsx@86c813ec:255` is `<p className="text-muted">&ndash;</p>` at the pin.
- **Optional 4, slips i–iv:** closed.

**Also checked, all as the page says:**
- The P-06 state quotes Q1 A word for word.
- All 14 Supabase references point to existing lines at the pin.
- Every cost number traces to `cost10`, `cost8` or `cost8-ab`, all 24 alternating medians included. At 100 types, 20.4 ms is above all six of round 5's runs (10.9–17.7 ms).
- The row's tests passed 56 of 56 in each of the 18 runs; RebarX's passed 637 of 637.
- Main is still `ee298ae9`. Merging it conflicts only at `RebarXDrawingTab.cs` `Refill` (checked with legacy `git merge-tree`, which writes no objects). It changes no platform file, no `RebarXContent.cs` and no core.
- Since the 22:21Z measure, #1607 (now `86b5a718`) and #1597 (now `231b00f3`) took commits away from this branch's hunks; re-measure for stage 6.
- #1607's new `TableView.RecomputeDerived` calls `LegendChanged()`, which works with the row as a legend part. The new #1595 and #1631 touch none of this branch's files.
- Docs folder: no Windows user, local path, e-mail address, picture, client name or lab name.

**(2) New findings**

**N1, should fix (axes 5, 6): two pieces of code decide a typed value's colour on Cage, and since `b8ca0f4c` they show different colours.**
- **Where.** `LookOf` gives a typed value no colour of its own. `ChoiceRow.cs:692` fills that in with the line's colour (`_colours.Words`, muted-foreground). `TableView.cs:198` fills it in with `Foreground` for the legend's «Typed». The row is now a legend part (`RebarXContent.cs:360`), and the legend sits directly under the line.
- **Against what.**
  - The owner's Q1 A (task 2) says "typed: upright, in `foreground` (17.50:1 on Clay light)" and "One place decides a value's look".
  - #1519's doc says a typed value "keeps the grid's" (`TableEditorColours.cs:196-197`, `:311`).
  - Drawing the line's typed values muted was the session's own decision (`record/round5-record.md:16`, "in the line's colour"). It was never put to the owner.
  - Page §4 presents it as settled and says "so the line decides none of its own" (as does `ChoiceRowLookTests.cs:18`). `ChoiceRow.cs:692` contradicts that.
- **What the user sees.**
  - Clay light: the legend «Typed · Derived» draws «Typed» in #141413.
  - Just above it, the line draws its typed «Ø1200 mm» and «cage length 18000 mm» in #3D3D3A, and the P-06 state's typed «4 piles» too.
  - #3D3D3A is also the colour of the legend's «Derived» and of the line's «2 piles» and mass. Only the slant tells them apart.
  - Supabase light is the same: #030303 in the legend against #464646 on the line.
  - So the key describes the tables' typed values, not the line's. The owner, checking the build against Q1 A, finds typed values that are not in `foreground`.
- **Fix: one of two.**
  - Draw typed values in `foreground` and keep the words and separators in the line's colour. `ChoiceRow.cs:793,795` place those as `ValueKind.Typed`, so they need a "none" kind of their own; the page's table already names them that way.
  - Or put the line's typed colour to the owner at stage 6, drawn side by side with the legend under it.

  Either way, the page's sentence "decides none of its own" goes.

**N2, should fix (axis 6): following the README does not rebuild the page.**
- **What breaks.**
  - `README.md:65` says to set S, N and W, "then run it from `builder/`". But `builder/build-r6.sh:11` runs `cd "$S/page" || exit 2` and then runs `build-r6.py` there, with `page.html` and `check.js` expected beside it.
  - `build-r6.sh:37` reads `$S/stage23-comment.md`, while the README says S holds `record/stage23-comment.md`.
  - The script reads `review.md` (passed in `README.md:33`) from `$S/page`, and the README never says it is round 6's record.
- **Failure.** A session that follows the README stops at `exit 2` before any page is built. The owner's rule (#299) keeps the builder in this folder so that the page can be made again.
- **Fix.** One README paragraph saying what `$S/page` holds, where `stage23-comment.md` goes and that `review.md` is round 6's record; or make the script `cd` to its own folder.

Result: 0 must fix, 2 should fix, 0 optional.
