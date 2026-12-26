Part of #1980, task S7. **Waits for:** nothing. #1978, which changed the same `SectionUnits.cs`, is merged.

**Goal**
Each section on sheets 2 and 3 names its bars: every main bar mark at the cut, the spiral and the ring, each with a dot on what it names and a level leader to its words (#1328 b3b). Today a section names nothing but a bundle, so its reader has to look for each bar on the elevation.

![Cases 01, 03, 16 and 09, as wanted](https://raw.githubusercontent.com/muhammadbayoumi/Xadd-in/553eb7deb0d806c4b0909589ea26d1dc5217e3a8/docs/rebarx/pages/2026-12-26-sheet-tasks/section-names.png)

**Files**
- `modules/rebarx/mbi.rebarx.ui/Drawing/SectionScene.cs`
- `modules/rebarx/mbi.rebarx.ui/Drawing/SectionUnits.cs`
- `tests/RebarX.UI.Tests/Drawing/SectionNamesTests.cs` (new)
- `tests/RebarX.UI.Tests/Drawing/SectionsSheetTests.cs`
- `RELEASE_NOTES.md`

**Do not touch**
`BarLabels.cs`, `DetailParts.cs`, `ElevationScene.cs`, `RebarXSheet2.cs` and `RebarXSheet3.cs`: call them only. Nothing under `docs/rebarx/cases`.

**What to build**
All of it in `SectionScene.OnSheet`, so the window's section (`Draw`) does not change. A new layer `callouts`, role `PileRoles.Annotation`, priority 3, after `dimensions` and before `title`. Lengths are mm of paper from the pile's axis, x to the right and y up; `R` is the pile's radius at the scale.

1. **What is named,** in this order, through `BarLabels.Of`:

   | What | Words | Its dot may stand |
   |---|---|---|
   | each main bar mark at the cut | the mark, the count of bar lines that hold it at the cut, the bar: «(01) · 12 H25» | on any of its bars at the cut. On the bar's centre; where bars touch there (a lap, a bundle), on the bar's outer edge, away from the axis |
   | the spiral bar drawn at the cut | its mark, no count, the bar, its pitch: «(02) · H12 @150» | on the spiral's own circle, in the middle of a gap between two neighbouring bars |
   | the ring drawn at the cut (`InnermostRing`) | its mark and the bar: «(04) · H20» | on the ring's own circle, in the middle of such a gap |

   Only the one spiral mark drawn is named, not both of its zone. The ring's count and spacing stand on the elevation.
   **A gap** is between two dots next to each other round the pile, by their drawn angles, whose arc is at least the two radii and 1 mm of paper. When there is none, every space between neighbours counts.
2. **Where the words stand.** They start at `right - DetailParts.Width(words)`, `MiddleLeft`, level with the dot, 3.5 mm, with a halo: the diameter's line passes there and must not strike them. `right` is the unit's right edge less `Edge`, from the axis. The leader runs level from the dot to 0.8 mm before the words, 0.25 mm wide, solid. The dot is a `MarkerKind.Dot` of 1.2 mm. The three name the bar's mark as their entity.
3. **Which places are allowed.** Only dots with x of 0 or more, or all when there is none.
   - **It fits:** the words do not lie on the pile. With `near = max(0, |y| - 3.5)`: `near >= R`, or `sqrt(R² - near²) + 1 <= start - 0.8`.
   - **It is clear:** the leader passes no other bar: every bar right of the dot is at least its radius and 0.6 mm above or below it.
   - **It is apart:** two leaders are at least `1.45 × 3.5` mm from each other.
4. **All places of one section are chosen together,** by a search and not one after another. Each callout tries its places from the right to the left, and of two at one x the upper first; the callout with the fewest places is placed first. The first set that keeps all three rules is taken.
   When no set does, try again without "clear"; then without "fits" too; then with half the distance of "apart"; then with none. A callout is never left out. Each try stops after 20,000 steps and goes to the next, so a crowded section does not hold the export.
5. **Room at the right, at 1:10 only.** `SectionUnits.Width` keeps 26.04 mm for the words. At `RebarXSheet2.SectionRatio` it becomes the larger of 26.04 and the smaller of these two: 41.25 (the width of «(02) · H12 @150»), and what brings the unit to 167.04, a 1,200 mm pile's at 1:10. So no unit grows past that one. At 1:20 it stays as it is: with more room there, sheet 3 refused a 1,500 mm pile of ten zones that prints today (`Sheet3_WithManyCuts_HasRoomForTheRingsLines`).
6. Update the comments that say a section draws no call-out yet, in both files.
7. Under `## Unreleased` in `RELEASE_NOTES.md`, as the last line of that section: "- On RebarX's sheets, each section now names its bars: every main bar mark, the spiral and the ring."

**Cases**
Each was printed in a trial, with every rule kept. The angles are those of the dots, counter-clockwise from the right.

| Case (`docs/rebarx/cases`) | Section | Words and angles |
|---|---|---|
| 01 | A | «(02) · H12 @150» 75° · «(01) · 12 H25» 60° · «(04) · H20» 15° |
| 03 | A | «(03) · H12 @150» 75° · «(02) · 6 H25» 60° · «(01) · 6 H25» 30° · «(05) · H20» 15° |
| 16 | A, a lap of bundles | five callouts: (01), (03) and (04), 13 H32 each, (05) and (11) |

On 240 random piles of 300 to 2,700 mm, with 1 to 3 bars in a bundle, no pile was newly refused and none lost its details. 221 kept every rule. In the other 19, most of them under 500 mm or full of bundles, a leader crosses a bar or the words come closer. Two of the 19 are 1,350 and 1,500 mm piles at 1:20, where the spiral's words lie partly on the pile, over their halo.

**Tests**
Write each one first, see it fail, then build.
- **Cases 01 and 03** by their numbers: the words and the angles above, to 0.1°.
- **A lap of bundles** (26 H32 in pairs, cut at a lap): each mark is named once, and each dot is on the outer edge of a bar of its own mark.
- **The three rules,** for piles of 600, 700, 900, 1,200 and 2,000 mm with 12 bars, on every section: fits, clear and apart.
- **A crowded one:** 300 mm, 8 bars, a cut with four callouts: all four are there.
- **A pile with no gap** between its bars, as 48 H32 in threes at 1,200 mm: the spiral and the ring are named all the same.
- **No ring at the cut:** no ring callout.
- **`SectionUnits.Width`:** 167.04 at 1,200 mm and 1:10, and the same as today at every diameter at 1:20.
- **The window's section** of one cut is the same as before, primitive for primitive.
CHANGED

**Done when**
- The test command of #1980 passes: every test of `tests/RebarX.UI.Tests`.
- Only the files under **Files** changed.
- The pull request shows the sections of cases 01, 09 and 16, printed from its head.

**Out of scope**
- A table of bars beside the section, and dimensions other than today's.
- Words narrower than `DetailParts.Width` gives.
- Where the calculations put the bars.

**Size**
About 130 lines of code and 150 of tests.

