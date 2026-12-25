# 21: paired bars that change size

[Case 16](../16-bundled-bars/README.md) with the lower zone changed: **26 H25 in pairs**, not 13 H32.

## The schedule by hand

By the owner's answer on #1579, the bars are drawn, with a Warning.

- **Lap and stagger:** 43.75 × 32 = 1,400, and 1.3 laps = 1,820.
- **Each H32 line** runs one lap past the change: 1,700 + 20,900 + 1,400 = 24,000. With two laps that takes 26,800 of bar.
  - The first of a pair: 12,000 + 12,000 + **2,800**.
  - The second starts shorter, for the stagger: 12,000 − 1,820 = 10,180, down to **10,175**. Then 12,000 and **4,625**.
- **H32 in all:** 39 of 12,000, 13 of 2,800, 13 of 10,175 and 13 of 4,625. The 39 take one mark (#1459).
- **H25:** **26 of 4,000**.
- **Main bars:** 4,799.8 kg a pile.
- **Spirals:** case 16's.
- **Rings:** the H32 reach 22,300. Twelve rings stand inside them, 3,125 long as in case 16. Two stand inside the H25: 800 − 32 − 50 = 718, down to A = 715; π × 695 + 960 + 25 = 3,168.4, up to **3,175**.
- **Clear spacing:** 62.1 mm where both bars of a pair lap at the change, against the 80 typed.
- **Findings:** Z-03 and S-01 as Warnings; K-04 for the 2,800 bar and K-06 as Infos.

`tools/rebarx/pile_model.py` with Z-03 switched off gives the same main bars and findings.

**#1222 changes this case.** Where a pair laps at a cage joint, both bars lap at one place. Its build works the values out again.

## What the print shows

[before/](before/), at main `45462443`: Z-03 is an Error, and there is no schedule and no sheet. With #1579 the schedule and sheet include both sizes. The quantities match the hand calculation by size, shape and length. The 39 full-length H32 bars still appear under separate marks for 26 and 13 bars (#1459).
