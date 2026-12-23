# #1839: a gap or an overlap in the longitudinal zones (2026-12-23)

Today Z-01 stops the main bars where two zones leave a gap or overlap. The owner's rule is that a finding warns and does not stop the drawing, so the page asks what is drawn there. One question covers both, since one rule can settle both.

The pile: Ø1200, a 9,000 cage, 12 H25 above and 12 H20 below, laps of 1,500. The metre between 4,000 and 5,000 is left out of the table, or is in both zones.

| Main bars, one pile | Gap | Overlap |
|---|---|---|
| **A (recommended):** the zone with more steel takes the metre | 465.2 kg, a full lap | the same |
| B: as the table says | 349.6 kg, 1,000 with no main bar | 425.4 kg, bars side by side for 1,000 where the lap is 1,500 |

Both give the Warning. A's bars are the model's own; B's are the typed lengths.

- **The artifact:** https://claude.ai/artifact/RaQPqKKzJtHDnturcgT9TQ
- **The record:** #1839.

## The owner's answer

2026-12-23, word for word:

> «B · يترسم زي الجدول بالظبط
> علشان المستخدم يشوف المشكلة ويصلحها
> مهم جدا اى تحذير او تعديل او شى يحصل لازم المستحد يعرف يشوف السبب»

**B:** the bars are drawn exactly as the table says, so that the user sees the problem and corrects it. And a rule for all of RebarX: for every warning, change or anything else that happens, the user must be able to see the reason.

## Rebuild

```
python -X utf8 build.py --model <checkout>/tools/rebarx/pile_model.py --out index.html
```
