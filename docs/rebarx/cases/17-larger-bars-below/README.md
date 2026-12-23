# 17: larger main bars lower down

[Case 04](../04-smaller-bars-below/README.md) with its two sizes the other way round. It is the case of #1558: Settings' «Bar past size change» goes by the bar's size, not by its place.

| Input | Case 04 | Here |
|---|---|---|
| Main bars | 12 H25 for 5 m, then 12 H20 for 4 m | **12 H20 for 5 m, then 12 H25 for 4 m** |
| Bar past size change | Larger | Larger |

## The schedule by hand

- **Main bars:** the H20 stop at the change: 800 into the cap + 5,000 = **5,800**. The H25, the larger, run up past the change by their own lap: 60 × 25 + 4,000 = **5,500**, from 3.5 m to 9 m.
- **Spiral:** case 01's.
- **Rings:** they stand where case 01's do, inside the largest bar there. The H25 start at 3.5 m.
  - Two stand inside the H20: A = 976 − 40 = 936, down to 935, and **3,875** long.
  - Four stand inside the H25: A = 976 − 50 = 926, down to 925, and **3,850** long.
- **Mass:** 2,654.8 kg for the four piles.

`tools/rebarx/pile_model.py`, the independent model, gives the same rule.

## What the print shows

[now/](now/) is the first print, with #1558 built. There is no `before/`. Before #1558 the H20 ran down to 6.5 m and the H25 started at 5 m.

RebarX gives this schedule exactly, with no finding, and the elevation draws the lap from 3.5 m to 5 m. As in case 04, one ring has no detail (here 05, #1744), and the lap at the size change is not named (#1583).

## Clauses that fail

Case 04's two: all the splices at one level (#1522), and 0.33 % of steel, here in the H20 zone at the top.
