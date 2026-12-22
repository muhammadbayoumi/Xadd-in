# #788: where the bar schedule that conforms to BS 8666 lives (draft, paused)

This was to be problem 4 of the verification track's series, one problem at a time (#1513). **It is paused.** On 2026-12-22 the owner stopped all new work until every running session has finished its work, its review and its merge (#328, comment 7965587087, relayed by the coordinator). Nothing here has been put to the owner.

## What is here

`q788.py` is the question part of a page builder, written and not yet run. It covers:
- the question;
- three options;
- an A4 drawing of BS 8666:2020 Figure 1's form, filled from CS-09 type C's bars;
- an A1 and A4 size comparison.

The draft options:
- **A (recommended):** RebarX's Excel BBS takes Figure 1's full form and prints on A4. That means all 17 columns in order, the header, the schedule reference at the top right, and the foot with the conformity statement and the weight total. It is then both the electronic schedule (5.4) and the paper one (5.3). The A1 sheet keeps the owner's BBS with its bar sketches for reading on site, names the schedule's reference, and does not claim conformity itself.
- **B:** the BBS sits on the A1 sheet only, as #788's plan has it, and claims conformity. That departs from 5.3, where a sheet is not significantly larger than A4.
- **C:** the BBS sits on the A1 sheet only, with no claim, as in #1556's note A. Nothing then conforms.

## Facts gathered (main 36195a5f, BS 8666:2020)

- **Figure 1** (checked on the page image of the owner's copy) has 17 columns at fixed widths: Member 25 mm, then five columns of 9, two of 13, seven of 12 (A to R), Weight 13 and Rev 6. With the margins of 5 and 6 mm they make A4's 210 mm.
- **The Excel BBS** (`BbsSchedule.cs`) has 12 of those 17 columns, in the figure's order. It lacks D, E, F, R and Rev, and calls Weight "Mass". It has no header, foot or schedule reference.
- **The A1 sheets** (14 in the cases) carry no BBS yet. Note 2 on them still says the schedule complies.
- **The fit:** the largest type has 10 bar marks, and one A4 sheet in Figure 1's grid holds 21 rows, so each type's schedule fits one A4 sheet.

## Not done yet

1. Assemble the builder: `2026-12-22-head-1561/build.py` with `q788.py` in place of its question part, plus a `page.html` with the styles `grid`, `head`, `cell`, `big`, `measure-box`, `svg.a4` and `svg.sizes`.
2. Run it on `out-y2020` (facts and CS-09 C's sheet).
3. Check the layout and look at the page.
4. Create the artifact, then ask the owner.

The draft's figure is to be checked against the foot of Figure 1, which is the lower half of the page image and has not been read yet.

Waits on muhammadbayoumi/Xadd-in#328: the owner's word lifting the freeze on new work (comment 7965587087).
