# #1618: a main bar that stops and starts again within less than a lap (2026-12-23)

A short zone with fewer main bars makes some bars stop and start again just below. Where the zone is shorter than a lap, the two pieces overlap by less than a lap. The page draws three ways to treat it on the issue's own pile: 20H25 to 6,000, 10H25 to 6,500, then 20H25 to 18,000, with laps of 1,000.

- **The artifact:** https://claude.ai/artifact/H9HjJXRVmpqrT9XvynTa8V
- **The record:** #1618, and #1716 for bundles.
- **`index.html`** is the page as the owner saw it.

## The owner's answer

2026-12-23, word for word:

> «A يكمّل»

A: the bar runs on through the short zone, with a notice.

## Rebuild

```
python -I -X utf8 build.py --model <checkout>/tools/rebarx/pile_model.py --out index.html
```

The page was built from the model on main at 9872ad4d. The model's file does not change. Option A is the model on 20H25 the whole cage, which is what the bars become. Every number is checked against the model's value, and `overlap.js` runs the layout check when the page loads.
