# 25: the spiral and a ring in the pile cap

[Case 01](../01-simple-pile/README.md) with one change:

| Input | Case 01 | Here |
|---|---|---|
| Spiral into the pile cap (Settings) | off | **on**, its height blank |

## The schedule by hand

Everything of case 01 stays as it is: P1-01 to P1-04. In the cap there is more:

- **The height:** the main bars end 40 × 25 = 1,000 over the cut-off. A blank height stops 75 below their ends: **925**.
- **Spiral:** a turn is 3,107.5, as in case 01. 925 / 150 + 3 end turns = 9.17 turns, 28,485, and two laps of 576 make 29,637. That is **2 bars of 12,000 and one of 5,650**.
- **Ring:** **one** of 3,850, the cage's own size, at the top of the spiral.
- **Mass:** 85.2 + 20.1 + 38.0 = 143.3 kg for the four piles, so **2,943.3 kg** in all.

## What the print shows

RebarX gives this schedule exactly, with no finding.

- The bars in the cap have marks of their own, 05 to 07. Two of them are the same bars as 02 and 04. They stay apart, and come last, so that the option renumbers none of the cage's bars (#2358).
- The pile head's detail draws them, gives their height, 925, inside the bars' 1000, and names them: «(05, 06) · H12 @150 +1.5 TURNS» and «(07) · 1 H20».
- The spiral's detail says that both spirals have 1.5 more turns at each end: they do not lap at the cut-off.

**Fixed since the first print:** beside the pile the rings read «@1000», as the ring in the cap was counted (#2858), and the toe detail's dashed frame ran through «Ø1200» (#2859).
