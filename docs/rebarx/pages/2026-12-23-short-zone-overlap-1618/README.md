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

## Later versions, 2026-12-23

- **Version 2** (`rev-2.html`) was drawn after #1511's answer, that added bars start at their zone's top. With it, running on takes 57.8 kg more than leaving the gap, so version 1's reason of least steel no longer holds.
- **Version 3** (`index.html`) adds the joint between two cages, after the owner's «كل الوصلات واماكنها لازم تحترم القفص» (#1222). Running on is 1,464.3 kg and 40 pieces; stopping and returning is 1,445.0 kg and 50. The model has no cage joint yet, so the builder cuts the returning bar at the running bars' lap itself.
- The owner did not change the answer. The build follows «A يكمّل».
- `build.py`, `page.html` and `index.html` are version 3's. Version 1's builder is in this file's history (PR #1807).
