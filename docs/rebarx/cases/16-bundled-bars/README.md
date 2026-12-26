# 16: bundled main bars

Main bars in touching pairs, in three cages: the two bars of a pair lap level at a joint between cages (the owner, #1222). Inside a cage their laps are staggered (#1501); here no lap is inside one. The pile is #1494's proof pile, so the main bars come from the owner's decision there and not from RebarX.

| Input | Value |
|---|---|
| Pile | Ø1000, 4 piles under a 2500 mm cap, cut-off −2.00, toe −27.00 |
| Cage | 24,900 mm; cover 100 mm at the side and the bottom |
| Main bars | **26 H32 in pairs for 20.9 m**, then 13 H32 for 4 m |
| Spiral | H16 at 150 for 20.9 m, then H12 at 150 for 4 m |
| Rings | H20 at 2,000 |
| Settings | Longitudinal lap 43.75, spiral lap 50, bar projection 53.125, minimum clear spacing 80, embedment 75. The rest is a new project's |

The cap's thickness, the rings and the clear spacing of 80 are this case's own. The bars run 1,700 into the cap, so it has to be thicker than that.

## The schedule by hand

- **Lap:** 43.75 × 32 = 1,400. The longest cage the crane lifts is blank, so it is a stock bar, 12,000, and each cage is one bar long.
- **The 13 bars that go to the bottom:** 1,700 + 24,900 = 26,600. That is 12,000 + 12,000 + 5,400, less two laps.
- **The 13 that stop at 20.9 m:** 1,700 + 20,900 = 22,600. That is 12,000 + 12,000, less one lap.
- **Laps:** from 8,900 to 10,300 with both bars of every pair, and from 19,500 to 20,900 with the first bars alone, for the second ones end there. **Cages:** 12,000, 12,000 and 5,400.
- **H32 in all:** **52 of 12,000 and 13 of 5,400**, 4,382.7 kg a pile. The 52 are one bar, so they take one mark (the owner's answer on #1459).
- **Spiral H16:** A = 1000 − 200 = 800. Each cage has its own. The upper one starts 75 mm below the pile head (#1561), ends at 10,300 and runs on one lap, 800: **15 of 12,000 and one of 4,725**. The middle one goes from there to the change of zone at 20,900, and runs on 800 there too (#1214): **15 of 12,000 and one of 7,200**. The joint of the lower two cages is at that change, so the H12 is the third cage's.
- **Spiral H12:** it goes round the same main bars: 800 − 32 + 24 = 792, up to **795**. 28.2 turns, 69,415 in all. With laps of 600: **6 of 12,000 and one of 1,025**.
- **Rings:** 800 − 32 − 64 = 704, down to 700. π × 680 + 960 + 25 = 3,121, up to **3,125**. They stand at 0.075 to 24.075 m at 2 m, and at 24.9: **14**.
- **Mass:** **20,569.9 kg** for the four piles.

## What the print shows

[before/](before/) was made on 2026-12-23 at main `75a321f3`. [now/](now/) was made the same day with the first ring and turn 75 mm below the pile head (#1561): the last H16 spiral bar went from 11,525 to 10,300, and the total from 21,027.0 to 21,019.2 kg. With the lap where the spiral changes (#1214) they are 11,100 and 21,024.3 kg.

Since each pile is made in cages (#1222), the laps of a pair are level at the joints and the total is 20,569.9 kg.

**The case fails, on one thing:** RebarX gives the 12,000 mm H32 bar three marks, TP1-01 (26), TP1-03 (13) and TP1-04 (13). The later marks move by two, which is why result.md lists many differences. Every length, count and the total mass agree.

Section A shows 13 touching pairs and says 13×2H32; section B shows 13 bars and says 13H32. The laps stand at two levels only, −10.900 and −21.500.

RebarX warns of the first joint twice: K-15, both bars of a pair lap at one place there, and S-01, the bars are 49.7 mm apart along that lap, under the 80 typed. Neither is raised at the second joint, where one bar of each pair ends.

| On the sheet | Issue |
|---|---|
| One bar has three marks, 01, 03 and 04 | #1459 |
| The elevation draws a pair's two bars far apart, and does not say they are bundled. **New, found by this case** | #1808 |
| No note says how the laps in a bundle stand: level at a joint between cages, staggered inside one. **New, found by this case** | #1809 |
| The words of bar 05 lie on bar 04 | #1741 |
| The ring's lap dimension crosses the ring's label | #1745 |

Case 01's open problems are here too.

## Clauses that fail

- **Clear distance of at least 127 mm (AASHTO 5.12.9.5.2):** 112 mm between the pairs. The input's own choice.

At the first joint four bars stand side by side in each group. The clear distance is 49.7 mm. At the second joint there are three bars per group and 81.4 mm clear. Measure between the faces of the two nearest bars on the 736 mm pitch circle (#1946). The owner confirmed this measurement for both joints on 25 December 2026. Only the first falls below the 80 mm minimum entered here.
