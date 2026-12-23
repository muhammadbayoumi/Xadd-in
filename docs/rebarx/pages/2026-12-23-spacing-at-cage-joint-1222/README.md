# #1222: the clear spacing where two cages join (2026-12-23)

The cage itself is settled: the crane's limit decides its length, and a blank limit is the stock length. So every main bar laps at the cage joint, each place there holds two bars, and the gap between places gets smaller. The owner asked for the lap and spacing questions to be put again together with the cage. This page is the first of them.

The pile: Ø1200, cover 100, H12 spiral, 20 H25, an 18,000 cage, laps of 1,500. Clear spacing away from the lap: 123.8 mm. The main steel is the same in all three, 1,579.9 kg and 40 bars.

| | Clear at the lap | Lower cage | Its top, bare of spiral | S-01 |
|---|---|---|---|---|
| **A (recommended):** all laps at the joint, 80 mm allowed there with aggregate up to 20 mm | 98.8 | 8,500 | 1,500 | passes |
| B: half the bars lap 1.3 laps higher | 111.3 | 10,450 | 3,450 | passes |
| C: all laps at the joint, 100 mm everywhere, as today | 98.8 | 8,500 | 1,500 | Warning |

- **Why A:** it keeps the cage as agreed, and the limits are EN 1536:2010+A1:2015's: 100 mm in 7.5.2.6, and 80 mm along a lap in 7.5.2.7 where the aggregate is 20 mm or less. RebarX has no aggregate size today, so A adds one to Settings. Left blank, the limit stays 100.
- **Why not B:** with three cages or more, a middle cage of 12,000 bars grows to 13,950, over the crane's 12,000. Shorter bars would avoid that, with more laps.
- **The artifact:** https://claude.ai/artifact/X1MGzDKj1XmvPGc2wQt3vL
- **The record:** #1222, and #1522 for the 80 mm.

## The owner's answer

2026-12-23, word for word:

> «A
> مع العلم ان هنا يبان التحذير ولا يوقف الرسم»

Read as: A, and where the spacing is under the limit the Warning shows and does not stop the drawing.

## Rebuild

```
python -X utf8 build.py --model <checkout>/tools/rebarx/pile_model.py --out index.html
```

A's and C's spacing are checked against the model's own S-01. B is not in the model: its 111.3 is worked out in `measure`, between a place with two bars and one with a single bar.
