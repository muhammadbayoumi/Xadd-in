# 16: bundled main bars

Main bars in touching pairs, with the laps inside a pair staggered (#1501). The pile is #1494's proof pile, so the main bars come from the owner's decision there and not from RebarX.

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

- **Lap and stagger:** 43.75 × 32 = 1,400, and 1.3 laps = 1,820.
- **The 13 bars that go to the bottom:** 1,700 + 24,900 = 26,600. That is 12,000 + 12,000 + 5,400, less two laps.
- **The 13 that stop at 20.9 m:** 1,700 + 20,900 = 22,600. The first is shorter, so that its lap stands a stagger above its partner's: 12,000 − 1,820 = 10,180, down to **10,175**. Then 12,000, and 22,600 + 2 × 1,400 − 10,175 − 12,000 = **3,225**.
- **H32 in all:** **39 of 12,000, 13 of 10,175, 13 of 5,400 and 13 of 3,225.** The 39 are one bar, so they take one mark (the owner's answer on #1459).
- **Spiral H16:** A = 1000 − 200 = 800. The first turn is 75 mm below the pile head (#1561): 20,825 / 150 + 1.5 = 140.3 turns, 346,282 in all. It runs on one lap, 800, past the change of zone (#1214): 347,082. With laps of 800: **30 of 12,000 and one of 11,100**.
- **Spiral H12:** it goes round the same main bars: 800 − 32 + 24 = 792, up to **795**. 28.2 turns, 69,415 in all. With laps of 600: **6 of 12,000 and one of 1,025**.
- **Rings:** 800 − 32 − 64 = 704, down to 700. π × 680 + 960 + 25 = 3,121, up to **3,125**. They stand at 0.075 to 24.075 m at 2 m, and at 24.9: **14**.
- **Mass:** **21,024.3 kg** for the four piles.

## What the print shows

[before/](before/) was made on 2026-12-23 at main `75a321f3`. [now/](now/) was made the same day with the first ring and turn 75 mm below the pile head (#1561): the last H16 spiral bar went from 11,525 to 10,300, and the total from 21,027.0 to 21,019.2 kg. With the lap where the spiral changes (#1214) they are 11,100 and 21,024.3 kg.

**The case fails, on one thing:** RebarX gives the 12,000 mm H32 bar two marks, TP1-01 (26) and TP1-04 (13). The later marks move by one, which is why result.md lists many differences. Every length, count and the total mass agree.

Section A shows 13 touching pairs and says 13×2H32; section B shows 13 bars and says 13H32. The four laps stand at the right levels: −9.075, −10.900, −19.675 and −21.500.

| On the sheet | Issue |
|---|---|
| One bar has two marks, 01 and 04 | #1459 |
| The elevation draws a pair's two bars far apart, and does not say they are bundled. **New, found by this case** | #1808 |
| No note says the laps in a bundle are staggered, or by how much. **New, found by this case** | #1809 |
| The words of bar 05 lie on bar 04 | #1741 |
| The ring's lap dimension crosses the ring's label | #1745 |

Case 01's open problems are here too.

## Clauses that fail

- **Clear distance of at least 127 mm (AASHTO 5.12.9.5.2):** 112 mm between the pairs. The input's own choice.

At a lap, three bars stand side by side and the clear distance falls to 80.1 mm. The review does not measure that one; RebarX checks it against the 80 typed here.
