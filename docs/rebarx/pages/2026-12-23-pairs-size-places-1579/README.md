# #1579: paired bars whose size, or number of places, changes (2026-12-23)

The owner answered #1579 in the morning with «A · نفضل نرفض»: Z-03 refuses the main bars. Later the same day they ruled that a finding never stops the drawing, except where bars run into each other (#1839). The two disagree, so the page asks which one holds.

The pile is #1494's: 13 pairs of H32 above 20,900. Below it are 13 pairs of H25, or 20 single H32.

| | Size changes | Places change |
|---|---|---|
| **A (recommended):** draw, with a Warning | both bars of a pair lap at 20,900 to 22,300: four at a place, 62.1 mm clear; 4,799.9 kg | the 20 bars stay on the 13 places, 7 with two bars and 6 with one; 4,674.4 kg |
| B: keep refusing | no main bars | no main bars |

A is what the model gives with Z-03 switched off in memory.

- **The artifact:** https://claude.ai/artifact/2dEpxfpVKMbBFKBcpSXWyT
- **The record:** #1579 and #1839.

## The owner's answer

2026-12-23, word for word: «A»

Both cases are drawn, with a Warning that gives the reason. It replaces the morning's «A · نفضل نرفض».

## Rebuild

```
python -X utf8 build.py --model <checkout>/tools/rebarx/pile_model.py --out index.html
```
