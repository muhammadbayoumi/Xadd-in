# #1222: how a cage splits when no longest length is typed (2026-12-23)

**Withdrawn on 2026-12-23, before it was asked.** The owner said «ما القفص مربوط بحدود الونش» (#1222 -7990294824): the crane's limit decides the split, not the zones. So B and C fell away, and the question became what a blank length means. The page is kept as a record.

## The owner's answer

2026-12-23, on what a blank length means, word for word:

> «A نحسب 12 متر»

A blank limit is the stock length, 12,000 by default, with a notice (#1222 -7990384131). This is not quite the A drawn here, which splits a long cage at every size change. By the rule, whole pieces are gathered up to the limit, and a size change is a joint only where the gathering puts one.

## What the page drew

When «longest cage length» is left blank, where does RebarX put the joints between cages? The page draws three choices on two Ø1200 piles: an 18,000 cage of 12 H25, and a 9,000 cage that changes from H25 to H20 at 5,000 (cases 02 and 04). The bars also project 1,000 into the cap, so the cages are 19,000 and 10,000 long.

| One pile | A · by the stock bar (recommended) | B · both | C · by size change only (21 December) |
|---|---|---|---|
| 18,000 cage | 2 cages: 12,000 and 8,500. 69 pieces, 1,398.2 kg | as A | 1 cage. 68 pieces, 1,397.7 kg |
| 9,000 cage | 1 cage. 47 pieces, 702.9 kg | 2 cages: 7,500 and 4,000. 48 pieces, 703.4 kg | as B |

- **The artifact:** https://claude.ai/artifact/7nHa8GJogwKyn3wdePg79L
- **The record:** #1222. It was not put to the owner.
- **`rev-1.html`** is the page before it was withdrawn, **`index.html`** the page now, and `question.json` the question's words.

## The choices

- **A:** a cage no longer than one stock bar, its projection included, stays whole. A longer one is split at its stock laps, and where the bars change size.
- **B:** split where the bars change size, and also at the stock laps when the cage is longer than one stock bar.
- **C:** split only where the bars change size.

A and B differ only in a cage that fits one stock bar and changes size.

**Why A:** the steel is the same within 0.5 kg, so it does not decide. A follows the owner's first words, that a cage goes in at the main bar's length (#1222, 2026-12-20), and does not split a cage that needs no joint. It takes back part of their answer of 2026-12-21 («ج», #1222 -7906274309) for short cages, and the page says so.

## Rebuild

```
python -X utf8 build.py --model <checkout>/tools/rebarx/pile_model.py --out index.html
```

Built from the model on main at e51cc43b; its file does not change. The model has no cage joints yet, so `measure` cuts the spiral at the joint by the owner's answers on #1222, with the model's own `pieces`. Every number is checked, and `overlap.js` runs the layout check when the page loads.
