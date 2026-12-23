# #1511: where the main bars added lower down start (2026-12-23)

Where a zone has more main bars than the zone above, do the added bars start at the zone's top, or one lap above it, as a new project does today? The page draws both on a Ø1200 pile of 18,000: 10 H25, then 20 H25 from 7,000.

| Main bars of one pile | A · at the zone's top (recommended) | B · one lap above (today) |
|---|---|---|
| Added bars | 10 of 11,000 | 10 of 12,000 and 10 of 2,000 |
| Bars | 30 | 40 |
| Marks | 3 | 4 |
| Weight | 1,213.8 kg | 1,329.4 kg |

In a second example, 20,000 long with the change at 6,000, the bars and marks are the same in both, and A saves 57.8 kg.

- **The artifact:** https://claude.ai/artifact/TMQR9yKYHTRsFXr8z4keKj
- **The record:** #1511.
- **`index.html`** is the page as the owner saw it, and `question.json` the question's words.

## The owner's answer

2026-12-23, word for word:

> «A من أول الجزء»

A: the added bars start at their zone's top, in a new project and where the cell is blank. «One lap above» stays in Settings.

## Why A was recommended

It is the owner's own reasoning on #1494 (-7954944071) for bars that stop: the zone comes from the design drawing, which already allows for the anchorage. It is the session's own; no code clause was found that settles a shop drawing's zone level. The page says when B is right: where the drawing gives the level at which the steel is first needed, with no anchorage. Both choices stay in Settings.

## Rebuild

```
python -X utf8 build.py --model <checkout>/tools/rebarx/pile_model.py --out index.html
```

Built from the model on main at f48c1e3e; its file does not change. Every number is checked against the model's value, and `overlap.js` runs the layout check when the page loads.
