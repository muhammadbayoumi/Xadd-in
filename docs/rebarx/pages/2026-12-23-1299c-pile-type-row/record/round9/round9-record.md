**1299c, stage 5, round 9 at `256a3729` (page at `16acc133`): two independent reviewers found nothing that blocks, and 9 optional points. Stage 5 is closed, and the page goes to the owner for stage 6.**

The gate is the owner's (#328 -7980477336): only a fault the user meets blocks. The briefs and both reports are kept word for word in the page's folder, under `record/round9/`.

### Reviewer 1: what the user meets (0 blocking, 5 optional)
Look A is like concept v26 or better in the pictures compared. In the new states nothing overlaps, and the one part cut at the least window scrolls into view. The ratios recomputed from the pictures' pixels match the page.

| Optional point | Decision |
|---|---|
| The Arabic text for B says its fill is weak, and not that its edge passes | Done: it gives the edge, 4.16:1 or more |
| The Arabic ratio for C does not say what it is measured against | Done: against an unchosen button |
| A is said to take v26's sizes, but its corner is smaller | Done: the text says so, and that the corner is its own question (Q12) |
| After a refused read the first type is chosen, not the user's earlier one | Left for the build to weigh; no input is lost |
| No dark picture beside v26 at 600 × 400 | Taken with the build's v26 check |

### Reviewer 2: the code and its tests (0 blocking, 4 optional)
No crash, wrong number, lost input or wrong state was found. The reviewer relied on standard validation for a cell edit still open when a choice is pressed, and did not prove it. Round 9's tests failed for the right reasons, and no test was removed.

All four points are tests to add at the build:
1. **Pressing a choice changes Cage's tables and line.** Confirmed: every Cage test calls `ChooseCageType` itself, so losing the row's own hook (`RebarXContent.cs:1147`) would pass unseen. This one comes first, with an open cell edit as a second case.
2. The window redraws the row on a theme change and on a DPI change.
3. A Warning closed by its × stays closed when the refused table is then deleted.
4. The Warning's words change in place, from refused to missing.

### Not checked in this round
The running add-in in Excel, the timings, and most of B's, C's and Mint's whole-window pictures.
