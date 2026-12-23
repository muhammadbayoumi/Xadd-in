# #1692: where the number of main bars rises, the spacing RebarX measures (2026-12-23)

Where a zone has more main bars than the zone above, RebarX spreads the lower zone's bars evenly, in its spacing check (S-01) and in the section. The bars from above keep their places, so the real gaps are smaller. The page draws both on #1494's pile diameter, with 10T32 and then 14T32: 83.1 mm really, 131.8 mm as measured today, against a minimum of 100.

- **The artifact:** https://claude.ai/artifact/Fi9jMbf4DWT8XGzRZZHCne
- **The record:** #1692.
- **`index.html`** is the page as the owner saw it.

## The owner's answer

2026-12-23, word for word:

> «بالنسبة الى رسمة المسافات a الموصى به»

A: RebarX measures the real spacing, and the section draws the same arrangement.

## Rebuild

```
python -I -X utf8 build.py --model <checkout>/tools/rebarx/pile_model.py --out index.html
```

The page was built from the model on main at 9872ad4d. The model's file does not change. Every number is checked against the model's value, and `overlap.js` runs the layout check when the page loads.
