# Sheet 2's cut mark: three options from today's mark (#1412)

Drawn on 2026-12-23, after the owner turned the first three down and preferred today's mark. Every picture is a crop of a sheet 2
that RebarX's own code printed, today's mark included. `close-*` is at 200 dpi, `whole-*` is the whole elevation. Pile 01 has its
sections on sheet 2, pile 11 on sheet 3.

The owner wants every form as a choice in Settings, after the basics: #1890. Until then the sheets keep today's mark.

| | Form | Source |
|---|---|---|
| 1 | a line clear of the concrete, an arrow for the direction of view, the letter at the line's outer end | ISO 128-40:2001, clause 4, figure 1 and annex A |
| 2 | today's mark with a larger letter | the letter's height: ISO 128-40:2001, A.1 |
| 3 | a line to a bubble; split, letter over sheet number, where the sections are on sheet 3 | ACI 315R-18 §4.7, as recorded on #1521 |

The lines print at 0.5 and 0.25 mm, the sheets' two weights (#1106). In 1 and 2 the letter is 5 mm, √2 times the sheets' 3.5 mm
text, and the sheet number 3.5 mm. In 3 both are 3.5 mm. Callouts stand 9.5, 8 and 9 mm or more from a cut.

`options.patch` is the drawing code, against 788f1878: apply it in a throwaway worktree and set `CUTOPT` to `A`, `B` or `C` for
1, 2 or 3, or leave it out for today's mark. `print.py` prints the piles and `compose.py` crops them; both ran from a scratch
folder, whose paths they expect. The patch is for the pictures only, not for the product.
