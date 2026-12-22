**Stage 3 of the study: the core's own numbers, and the questions corrected.** At main c46d264a, 2026-12-22.

**How the numbers were made.** RebarX's core was run on the gallery's sample data, as the window runs it: `RebarXCalculate.SnapshotOf`, then `PileInput.Read`, then `PileSchedule.Build`.
- **No input was changed.**
- **The three values the core keeps local** (the spiral's turns and length, and the clear spacing) were read through a probe at `PileScheduleBuilder.cs:873` and `:1156-1157`. The probe was added on a local branch that never merges; it is kept as `probe.patch` with the page.
- **Checks:**
  - The page's builder asserts 174 numbers against what the core returned.
  - Planted errors stop it: a wrong value, a typed number, a dropped finding, an altered quote and an altered name.
  - The page's layout check finds nothing overlapping.
- **Stage 2's hand-worked numbers match the core exactly:**
  - P1's spiral turns are 31.5 and 101.5. Concept v26 shows 30.0 and 100.0, because it leaves out the end turns.
  - The clear spacing in P1's second longitudinal zone is 284 mm. Concept v26 shows 289, because it measures along the arc.

**P1's results, from the core:**
- **Clear spacing:** 132 and 284 mm.
- **Spiral turns:** 31.5 and 101.5.
- **Spiral length:** 102,769 and 331,339 mm.
- **Spiral bars:** 10 (the last 1,250 mm) and 30 (the last 4,225 mm).
- **Rings:** 10, cut to 4,225 mm.

**The masses, as the BBS sheet prints them:**

| Type | Mass per pile | Mass |
|---|---|---|
| P1 | 1,845.5 kg | 3,691.0 kg |
| P2 | 649.0 kg | 1,298.0 kg |
| P3 | 177.1 kg | 177.0 kg |

P3 has one pile, yet its two masses differ. The sheet adds its bars' printed masses for Mass (`BbsMasses.cs:107`) and rounds Mass per pile once (`BbsMasses.cs:111`, `BbsSchedule.cs:159`). Every option shows these two numbers.

**The core's findings on the samples:** P2 has three Warnings:
- two P-05: piles A-03 and B-01 are shorter than the 14,000 mm cage;
- one P-07: P2's piles have two lengths.

P1 and P3 have none.

**Corrections to stage 2's questions.** The numbers contradicted four of stage 2's option texts. Part 4 below replaces stage 2's part 4.
- **Q1 B said "Turns stay on the sheet as column C".** Column C gives each spiral bar's own turns, laps included. In P1's first zone that is 9 bars of 3.68 turns and 1 of 0.38, about 33.5 in all, where the zone has 31.5. The sheet does not show a zone's turns.
- **Q1 B and C said "clear spacing stays in S-01's finding".** S-01 names a clear spacing only when it is under the minimum, 100 mm, and no sample zone is under it (the smallest is P3's, 123 mm). So under B or C, no clear spacing appears anywhere.
- **Q3 B, v26's badge,** has one word, "error", for every finding (`v26.html:327`). P2's three Warnings would read "3 error".
- **Q3 C said "as in the sheet's Not calculated column".** That column lists only the Errors that stop a type, and it is empty for all three sample types. C's ids (P2: P-05, P-07) would appear nowhere else.

**4 · For the owner** (recommended option first; drawn on one page and sent through the coordinator)
1. **Which results should the zone tables show?**
   - **A (recommended):** all six that v26 shows, each the core's own number: clear spacing; turns, spiral length and bars; rings and cut length. The core would give clear spacing, turns and spiral length through the per-zone record (2 core files, ~50-80 lines). *Reason:* gap 6 names exactly these (`docs/rebarx/pages/2026-12-21-concept-gap/index.html:39`), the owner's complaint was about the display (#1289), and the core stays the only place that decides the numbers (#147 -7748984215).
   - **B:** only the three the core gives today (bars, rings, cut length), with no core change. A zone's turns and clear spacing then appear nowhere. The sheet's column C gives each spiral bar's own turns, laps included (`BbsSchedule.cs:90`), not the zone's. S-01 names a clear spacing only when it is under the minimum (`PileScheduleBuilder.cs:874-879`).
   - **C:** none on Cage. The BBS sheet keeps each bar mark's count and cut length. A zone's turns and clear spacing appear nowhere, as in B. v26's own review page recorded these results as "not in the plan" (`v26.html:919`).
2. **Which words and units?**
   - **A (recommended):** where the sheet already prints the number, the sheet's words: “Mass per pile” and “Mass”, in kg (`BbsMasses.cs:49-59`). For the zone results, v26's words: “Clear spacing”, “Turns”, “Spiral length”, “Bars”, “Rings”, “Cut length”, with lengths in mm as on the sheet (`RebarXBbs.cs:45`). *Reason:* each number keeps one name and one unit, in the window and on the sheet a checker compares it with; Supabase asks for precise terms (`copywriting.mdx@86c813ec:14`).
   - **B:** v26's words: “Steel per pile (kg)”, “Total (t)”, and “Length (m)” for the spiral (`v26.html:315, 327`). These use tonnes and metres, which the sheet never uses.
   - **C:** v26's noun with the sheet's unit: “Steel per pile” and “Steel”, in kg.
3. **What does a type's Checks cell say?**
   - **A (recommended):** plain words counting the type's findings by severity, e.g. “1 error”, “2 warnings”; empty when the core found none. The findings themselves are listed in #870's Issues tab. *Reason:* plain text keeps the grid native (profile §3); the severity words are Supabase's (`Linter.constants.ts@86c813ec:28-50`); and the core records only failures, so no cell can claim a check passed (`Issues.cs:122-126`).
   - **B:** v26's badge: “OK”, or the count of findings with the one word “error” (`v26.html:327`), so P2's three Warnings would read “3 error”. It needs an owner-drawn exception and a per-cell style hook the grid lacks (`TableEditor.cs:421-449`), and “OK” would claim checks the core may never have run.
   - **C:** the rule ids of the type's findings, e.g. P2's “P-05, P-07”. Exact, but with no severity, and no words until #296. The sheet's “Not calculated” column lists only the Errors that stop a type (`BbsSchedule.cs:127, 161-168`), so these ids would appear nowhere else.

**Already settled by the sources, so not asked:**
- the look and the unit (#1377);
- thousands separators (#1395);
- sentence-case headers (row 16);
- the dash for a missing value (row 15);
- a stopped type shows no mass (#310 -7651189388 answer 1);
- masses count the type's rows in Piles (#310 -7747486697 answer 3);
- the numbers follow every change (#1285 rule 10).

Stage 3 waits on the three answers above, and on #1377's Q1 and Q2.
