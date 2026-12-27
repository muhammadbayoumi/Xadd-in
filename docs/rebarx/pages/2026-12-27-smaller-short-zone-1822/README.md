# #1822: a short zone of smaller bars between two zones of larger ones (2026-12-27)

A zone of smaller main bars, shorter than a lap, stands between two zones of larger bars. With «Bar past size change» at Larger, the larger bars run past the zone from both sides, and the smaller bars are short pieces that carry nothing. The page draws three ways to treat it on one pile: 12T25 to 6,000, 12T20 to 6,500, then 12T25 to 18,000, with laps of 1,500 and cages of up to 12 m.

- **The artifact:** https://claude.ai/artifact/C7aM4ofTYh7ahRsghXhhxV
- **The record:** #1822. #1618 is the same question for bars of one size, where the owner chose «A يكمّل».
- **`index.html`** is the page as the owner sees it.

## The options

| | Main bars, kg | Pieces | Cages |
|---|---|---|---|
| **A, recommended:** the T25 run through | 901.7 | 24 | 2 |
| B: as today, with a warning | 1,032.1 | 48 | 3 |
| C: the T20 run on past both changes | 912.8 | 36 | 2 |

## The owner's answer

**A**, 2026-12-27: «أ · الكبير يكمّل (موصى به)».

The larger bars run through the short zone, with a notice that says why. It is recorded on [#1822](https://github.com/muhammadbayoumi/Xadd-in/issues/1822#issuecomment-8119933005), where the task to build it is written.

## Rebuild

```
python -I -X utf8 build.py --model <checkout>/tools/rebarx/pile_model.py --out index.html
```

The page was built from the model on main at 3dcdcccb. The model's file does not change. Option A is the model on T25 the whole cage, which is what the bars become; B and C are the model's two settings on the zones as typed. Every number is checked against its value, and `overlap.js` runs the layout check when the page loads.

## The rule of option A, tried on more piles

`option_a.py` writes a copy of the model with A's rule in it, and `random_piles.py` compares it with today's. From the repository's root:

```
python -X utf8 <this folder>/option_a.py <folder>/pile_model.py
python -X utf8 <this folder>/random_piles.py <folder> 1 3500
python -X utf8 <this folder>/random_piles.py <folder> 2 3500
```

The two runs change 1,461 piles. 70 of them come out heavier. 5 gain an S-01, where the larger bars do not clear at a lap. On four other piles that gained one, typing the larger size in the zone gives the same S-01 and the same weight.

## As built

Sheet 2 of the owner's case, printed by RebarX before and after [the build](https://github.com/muhammadbayoumi/Xadd-in/pull/2469): Ø1200, 12 H25 with 12 H20 from 6,000 to 6,500 mm, laps of 60 bar sizes, 12,000 mm stock.

![Before and after](before-after.png)
