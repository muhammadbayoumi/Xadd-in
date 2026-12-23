# #1222: paired bars where two cages join (2026-12-23)

The laps of a pair may not overlap (ACI 318-25, 25.6.1.7), so one bar laps 1.3 laps away from the other (#1501, EN 1992-1-1 8.9.3(3)). At a cage joint that makes the middle cage longer than a stock bar. The page asks which gives way, the cage's length or the bar's.

The pile is case 16's: Ø1000, 13 pairs of H32, a 24,900 cage, laps of 1,400, a stagger of 1,825. The deep pile is the same pairs down to 40,000.

| | Cages | Main steel | Deep pile |
|---|---|---|---|
| **A (recommended):** whole stock bars, with a Warning | 12,000, 13,825, 7,225 | 4,497.6 kg | 4 cages, 7,534 kg |
| B: one bar of each pair cut shorter | 12,000, 12,000, 9,050 | 4,497.6 kg | 5 cages, 7,764 kg |

- **Why A:** it follows the owner's words of 2026-12-21 (#1222 -7906274309), that a bar is not cut short to suit a cage, and takes less steel in a deep pile. It is also the coordinator's provisional ruling (-7990419927).
- **B's strength:** no cage passes the crane's limit. In case 16 it costs no steel.
- **The artifact:** https://claude.ai/artifact/Xr8JGBpnbX5taDwbmYjAtJ
- **The record:** #1222.

## The owner's answer

2026-12-23, word for word:

> «الوصلات هتبقى فى نفس مكان مع تحذير»

Neither A nor B as drawn: **both bars of a pair lap at the same place, at the cage joint, with a Warning.** On this pile the cages are then 12,000, 12,000 and 5,400, and the main steel is 4,382.7 kg, against 4,497.6. The clear spacing at the first joint is 48.1 mm, with four bars at each place, so S-01 warns as well.

## Rebuild

```
python -X utf8 build.py --model <checkout>/tools/rebarx/pile_model.py --out index.html
```

A's bars are checked against the model's schedule. B and the deep pile are not in the model: `cut` works them out with the same laps and stagger.
