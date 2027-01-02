# Cage and lap sections · PR 3138, round g

Case 16 now shows A–A at −6.450, B–B at −16.900 and C–C at −24.900. The two H16 cages have separate details. All three cuts are outside the joints. Lap sections start off even if spacing fails. The schedule still checks spacing.

## Case 16 drawings

| Settings | Cuts | Drawings |
| --- | ---: | --- |
| Every cage, None | 3 | [Elevation and sections](case16-default-1.svg) |
| Same steel once, None | 2 | [Elevation and sections](case16-same-steel-once-1.svg) |
| Every cage, Where needed | 4 | [Elevation](case16-where-needed-1.svg) · [Sections](case16-where-needed-2.svg) |
| Every cage, Every lap | 5 | [Elevation](case16-every-lap-1.svg) · [Sections](case16-every-lap-2.svg) |

## Results for the 27 workbooks

Measured from e62c58f3e and the revised planner. Sheets count from the elevation through the schedule per type, with the section pages in between. Depths are millimetres below cut-off. Case 12 has three types. Cases 13 and 18 still have a preview cut and still refuse a printable sheet. Cases 10 and 12-P3 stay on one sheet: their spiral stands over their ring, so those two titles are at heights of their own.

| Case and type | Sections before → after | Sheets before → after | New depths (mm) |
| --- | --- | --- | --- |
| 01-P1 | 1 → 1 | 2 → 2 | 4500 |
| 02-P1 | 1 → 2 | 2 → 2 | 4750, 14500 |
| 03-P1 | 2 → 2 | 2 → 2 | 2500, 7000 |
| 04-P1 | 2 → 2 | 2 → 2 | 2500, 7750 |
| 05-P1 | 2 → 2 | 2 → 2 | 1500, 6000 |
| 06-P1 | 1 → 1 | 2 → 2 | 1500 |
| 07-P1 | 1 → 2 | 2 → 2 | 4750, 11250 |
| 08-P1 | 1 → 1 | 2 → 2 | 4500 |
| 09-P1 | 1 → 1 | 2 → 2 | 4500 |
| 10-P1 | 1 → 1 | 2 → 2 | 4500 |
| 11-P1 | 4 → 4 | 3 → 3 | 1500, 3750, 5250, 7500 |
| 12-P1 | 1 → 1 | 2 → 2 | 4500 |
| 12-P2 | 1 → 1 | 2 → 2 | 4500 |
| 12-P3 | 1 → 1 | 2 → 2 | 4500 |
| 13-P1 | 1 → 1 | refused → refused | 4.5 |
| 14-P1 | 1 → 1 | 2 → 2 | 4500 |
| 15-P1 | 1 → 1 | 2 → 2 | 4500 |
| 16-TP1 | 2 → 3 | 2 → 2 | 4450, 14900, 22900 |
| 17-P1 | 2 → 2 | 2 → 2 | 1750, 7000 |
| 18-P1 | 1 → 1 | refused → refused | 4.5 |
| 19-P1 | 3 → 3 | 2 → 2 | 2500, 7250, 8500 |
| 20-P1 | 2 → 2 | 2 → 2 | 2500, 7750 |
| 21-TP1 | 2 → 3 | 2 → 2 | 4450, 14900, 23600 |
| 22-P1 | 1 → 2 | 2 → 2 | 3000, 12750 |
| 23-P1 | 1 → 2 | 2 → 2 | 4750, 14462.5 |
| 24-P1 | 1 → 2 | 2 → 2 | 3775, 20025 |
| 25-P1 | 1 → 1 | 2 → 2 | 4500 |
| 26-P1 | 1 → 1 | 2 → 2 | 4500 |
| 27-P1 | 3 → 3 | 2 → 2 | 1500, 3750, 6750 |

## Checks before the fixes

- CageSectionsTests.EveryCageHasItsSectionAndDistinctDetails reported “16-TP1 missing cage 1”, “03-P1 repeated 6 H25”, “03-P1 duplicate 1 Spiral 12 150”, “27-P1 repeated 20 H32” and “27-P1 duplicate 1 Ring 20”. Case 16’s first spiral and ring titles were at 288.67559 and 300.10347 mm. The corresponding scale labels were also split. The first layout pass still gave “10-P1 baselines” and “12-P3 baselines”.
- Case16Levels gave “Expected: 4450” and “Actual: 10450”. ShortFirstStretch gave “Expected: 4875” and “Actual: 125”.
- SettingsOfferBothSectionChoices reported “Not found: "CageSections"”. With the choice reader present and the old cut planner, SectionChoices gave “Expected: 2” and “Actual: 1” for blank and unknown settings, and “Expected: 3” and “Actual: 2” for Every cage with Every lap.
- A separate red run was not recorded for every individual wording, export or edge-case assertion. Those share the settings, scene or layout paths tested above.

## Boundary cases

- Case 01 has one cage and one cut. Case 07 keeps the 500 mm clear tail of its short second cage. ShortFirstStretch skips the 250 mm upper stretch. The longest clear stretch wins if all are shorter than 400 mm, with the upper one winning ties.
- WholeLapAndShortClearStretches supplies a fully lapped 900 mm first cage directly to the cut selector. Its compulsory cut is at 450 mm with the lap flag. The short-span test keeps the upper of two equal 300 mm stretches and accepts exactly 400 mm ahead of a longer stretch.
- The letter checks include 16 spiral zones on 6 m and 20 m piles, with a single run and with three runs. They measure the letters against their own cuts, the cage foot and the neighbouring zone text.
- Case 16 exercises two equal cages followed by a change. Grouping keeps the first and third cage cuts and their details. Cage 02 has no separate detail row in that mode. Where needed adds one joint and Every lap adds both. Case 24 has internal splices as well as a cage joint.
- Both blank and unknown choices give every cage and no extra lap cuts. Unknown choices use the project's choice warnings. The existing table reader matches trimmed headers without regard to case and has no column rename facility. With the old Show lap sections header, Yes, No and blank all leave the new choice unset. To restore an old Yes choose Where needed. No migration was added.

## Verification

All desktop invocations used the window audit’s `hidden-test.ps1` with a 565-second cutoff. Several broad runs hit that cutoff and were split for retesting.

- Desktop results are from split runs and focused retests of failures, with no known outstanding test failures. The entire suite was not rerun from scratch after the last expectation changes. The detail and scale group passed all 49 tests. Of the other 167 section tests, 160 passed initially and all seven remaining cases passed together after updating expectations for shared baselines, note height, page selection and reserved slots. The temporary timing diagnostics were removed. The word and line collision check is unchanged.
- Core passed 3,364 tests on each of .NET Framework 4.8 and .NET 8.
- Pages initially failed the section stroke and missing-column warning expectations. The affected classes and settings tests passed on rerun, 16 on .NET Framework and 15 on .NET 8.
- The 86-test follow-up passed. This included text fit, column definitions, the long-pile sheet total, and two clear-spacing warnings with each lap section choice. The 55 m bundled pile used 1:10 on continuation pages. The 44 m narrow elevation retained both the 2,000 mm nominal spacing and the 1,925 mm final gap.
- All 108 export tests passed, including PDF and CAD. The four-pitch export sample forces a separate sections page after removal of duplicate details. The navigation example explicitly uses Same steel once to keep its three sections.
- The 57-test drawing and settings run passed, including `SheetWordsTests.CompareCases`, the 27-workbook checks, both 16-zone cases, the four case 16 variants, the old-header tests and the elevation pictures. The six SVG files matched a fresh render byte for byte.
- `On_paper_a_ring_is_named_near_its_words` failed with “The ring's leader crosses another's.” The bottom-cover dot now stays after the last ring in the column order. Both diameters passed. The dense ring tests first reported “does not hold its drawing” for the head or toe. The end drawings now have to fit before a previously separate section group moves onto the elevation. Both failures cleared.

## Changed in Claude's read

- Same steel once draws each steel once in the whole pile, also where it comes back after another. Before, it came again.
- Bars that become bundles with the same count and size are another steel, with their own section.
- The rule that moved a section to the next sheet only to level its titles is gone (cases 10 and 12-P3).
- With a section in every cage, a wide pile of many zones takes more sheets in place of a refusal. With Same steel once, or one cage, all the sections still go on one sheet, and are refused where they do not fit.
- Broken one at a time, each red: a cut in every cage, the 400 mm rule, the bundles, and each detail once.

## Sheet2Words.txt

Each entry below identifies one changed viewport by its case, type and ID. Elevation additions keep the original rows and use the existing plus-row convention.

| Row | Reason |
| --- | --- |
| 02-P1 elevation | Add the new cut letter on both faces. |
| 02-P1 details-A | Keep only the first cage here. The next cage moves to B. |
| 03-P1 section-A | Sum the identical main bar callouts. |
| 03-P1 details-B | The first section of this cage already details this steel. |
| 04-P1 details-B | The first section of this cage already details this steel. |
| 05-P1 details-B | Keep the new pitch and omit the ring already drawn at A. |
| 07-P1 elevation | Add the new cut letter on both faces. |
| 07-P1 details-A | Keep only the first cage here. The next cage moves to B. |
| 16-TP1 elevation | Add the new cut letter on both faces. |
| 16-TP1 detail-pile-head | The third row reduces the head depth. The first ring stays on the elevation and cage detail. |
| 16-TP1 details-A | Keep only the first cage here. The next cage moves to B. |
| 16-TP1 section-B | B now shows the middle cage. The former B is C. |
| 16-TP1 details-B | Show the middle cage here and move the bottom cage to C. |
| 17-P1 details-B | The first section of this cage already details this steel. |
| 19-P1 details-B | The first section of this cage already details this steel. |
| 19-P1 details-C | The first section of this cage already details this steel. |
| 20-P1 details-B | The first section of this cage already details this steel. |
| 21-TP1 elevation | Add the new cut letter on both faces. |
| 21-TP1 detail-pile-head | The third row reduces the head depth. The first ring stays on the elevation and cage detail. |
| 21-TP1 details-A | Keep only the first cage here. The next cage moves to B. |
| 21-TP1 section-B | B now shows the middle cage. The former B is C. |
| 21-TP1 details-B | Show the middle cage here and move the bottom cage to C. |
| 22-P1 elevation | Add the new cut letter on both faces. |
| 22-P1 details-A | Keep only the first cage here. The next cage moves to B. |
| 23-P1 elevation | Add the new cut letter on both faces. |
| 23-P1 details-A | Keep only the first cage here. The next cage moves to B. |
| 24-P1 elevation | Add the new cut letter on both faces. |
| 24-P1 details-A | Keep only the first cage here. The next cage moves to B. |
| 27-P1 section-A | Sum the identical main bar callouts. |
| 27-P1 section-B | Sum the identical main bar callouts. |
| 27-P1 details-B | Keep the new pitch and omit the ring already drawn at A. |
| 27-P1 details-C | The first section of this cage already details this steel. |
| 02-P1 section-B | Print the lower cage in its own row. |
| 02-P1 details-B | Print the lower cage in its own row. |
| 07-P1 section-B | Print the lower cage in its own row. |
| 07-P1 details-B | Print the lower cage in its own row. |
| 16-TP1 section-C | Print the lower cage in its own row. |
| 16-TP1 details-C | Print the lower cage in its own row. |
| 21-TP1 section-C | Print the lower cage in its own row. |
| 21-TP1 details-C | Print the lower cage in its own row. |
| 22-P1 section-B | Print the lower cage in its own row. |
| 22-P1 details-B | Print the lower cage in its own row. |
| 23-P1 section-B | Print the lower cage in its own row. |
| 23-P1 details-B | Print the lower cage in its own row. |
| 24-P1 section-B | Print the lower cage in its own row. |
| 24-P1 details-B | Print the lower cage in its own row. |
