# #1624's follow-up: the third bar of a bundle, when its lap comes too near the second's

The page asks how the third bar of a bundle is cut where #1624's A leaves its lap less than 1.3 laps (EN 1992-1-1 §8.9.3(3)) from the second bar's.

- **Page:** https://claude.ai/artifact/7ZfWS5gMgKSxsWt44cEiZr
- **Record:** [#1624](https://github.com/muhammadbayoumi/Xadd-in/issues/1624)
- **The owner's answer, 2026-12-23:** «A · نقصّر أول قطعة في التالت (موصى به)»

## Rebuild

From this folder, on a model that holds #1501 part a and not yet #1624's build:

```
python -I -X utf8 build.py --model ../../../../tools/rebarx/pile_model.py --out index.html > question.json
```

The options are made in the model's memory, by patching its lines. Once #1624's build changes those lines, take the model from main at e0f7a3d4.
