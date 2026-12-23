## #1132 step 3, stage 5 round 11: what was done with each finding

Round 11's review is -7975160843. It found no must fix and no should fix, and seven optional findings. Each is done here. Round 11's sheet draws the result, and stage 5's twelfth round reviews it, with the two page changes made after round 11 began: the check against RebarX UI quality's v26 checklist (#1132 -7974516739) and Q3 for the zone tables (the coordinator, after #1658 -7974463452).

- **R11-1, done.** Round 11's sheet counts what #1626 changed, from the pictures:
  - 51 of the 73 pictures that draw Settings changed, and 22 did not. I checked both counts against round 9's pictures, byte for byte.
  - Of those 51:
    - 13 show #1626's box: the 15 that open Design and code from its top show its row, and two of them are the `loading` pictures, which draw it as the skeleton. These counts are the review's.
    - The other 36 changed where Detailing and fabrication lost its row, or only in the scroll bar.
  - "In the pictures, but not #1132's" now names #1626's box, and the README's line says the same.
- **R11-2, done.**
  - Round 11's sheet reads main's merges since `2cbdb4b7` at main's head when it is made. It names each one, and stops if any touches the mock's files.
  - Today that is #1673, a test of #1626's rounding, merged before round 10's posts; and #1674, a progress page.
  - Round 10's two posts (-7974188828 and -7974170255) stay as written: their conclusion holds, and round 11's sheet corrects the line.
- **R11-3, done.**
  - Round 11's maker finds every line number the sheet cites by its text at `b7248398`, and stops if a text is not found exactly once. That covers the sixteen stale ones and `Capture.cs`'s `WindowDpi`, now `:85`.
  - I checked the review's table against the code at `b7248398`, line by line.
- **R11-4, done.** The v26 item says "as the Pile types comparison below shows". That picture's mock half opens unscrolled at the minimum size.
- **R11-5, done.**
  - Q2 now says that a workbook made before #1626 also lacks Round as the code says, which main already lists, so it shows one warning more.
  - The old workbook drawn is made from today's new one, so it holds #1626's column, as the review says (`tools/gallery/RebarXScenarios.cs`).
- **R11-6, done.** Round 11's maker reads each open PR's conflicts at its head with `git merge-tree`, and stops if they differ from what the sheet says:
  - **#1651**, at `92f554c6`: conflicts with the mock in `RebarXDerived.cs` alone. At `e0dae5d1`, one of its two `RebarXScenarios.cs` conflicts was with main's #1626, not with the mock.
  - **#1599**, at `81cbc734`: conflicts in `tools/gallery/RebarXScenarios.cs`.
  - **#1595**, at `e72cda38`: its three conflicts are the same against main, so none is #1132's.
  - **#1665**, at `7f3c4f0e`: merges clean.
  - The positional Piles rows stand: 23 in 7 files at `b7248398`, and 25 in 8 with #1651 at `92f554c6`.
- **R11-7, done.** The builder takes main's SHA as `--main`, as it takes the mock's as `--mock`, and the README's command gives it.
