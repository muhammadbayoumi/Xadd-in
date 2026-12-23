# #1624: a bundle bar added below the top, cut plainly or on its rank's grid? (2026-12-23)

Where a zone adds a bundle's second bar below the pile's top (13T32 to x, then 13×2T32), #1582 puts that bar's laps on its rank's grid, as if it ran from the top. The page asks whether to cut it plainly from its start instead. On #1494's pile it draws the added bar cut both ways beside the bundle's first bar, and sweeps x along the pile.

- **The artifact:** https://claude.ai/artifact/GMH6iF9pJGsN6eMhdMbsnM
- **The record:** #1624 holds the answer (issuecomment-7979083541). The page is part of #1501.

## Revisions

Every revision stays beside the page, as the owner's rule of 2026-12-21 asks, and a strip at the top of each page links them. Both files are the artifact's, byte for byte.

- **Revision 2 (2026-12-23), `index.html`.** The owner answered revision 1 with «محتاج توضيح بامثلة». This revision adds three worked examples, at x = 6,000, 8,479 and 9,000. Each is drawn to scale, with each lap's distance from the first bar's nearest lap and a table of both cuts.
- **Revision 1 (2026-12-23), `rev-1.html`.** The question, the stubs at four positions, and the sweep. The same builder made it, before the examples were added.

## The owner's answer

2026-12-23, word for word:

> «A · نقطّعه عادي (موصى به)»

An added bundle bar is cut plainly from its start, a whole stock bar first. It goes on its rank's grid only where a plain cut would start one of its laps less than a stagger (1.3 × lap, start to start) from a lap of the bars already laid at its place.

## Rebuild

```
python -I -X utf8 build.py --model <checkout>/tools/rebarx/pile_model.py --out index.html > question.json
python -I -X utf8 revs.py --out . index.html "بالأمثلة" rev-1.html "أول نسخة"
```

- **The model.** Both revisions were built from `tools/rebarx/pile_model.py` at ee298ae9. Revision 2 also rebuilds byte for byte on main at e0f7a3d4, after #1556 renamed the model's rounding preference: the builder's `cut_step` reads either name.
- **Options A and B** are the model patched in memory by the builder (`A_EDITS`, `B_EDITS`). The model's file does not change.
- **`revs.py`** puts the strip of revisions at the top of each page. It replaces a strip that is already there, so running it again changes nothing.
- **The machinery** is the `mbi-ask` builder. Every number on the page is checked against the value the model returned, and `overlap.js` runs the layout check when the page loads. `page.html` is the page's template.

The page patches the model in memory, so take the model from main at e0f7a3d4: #1624's build changed how it cuts a bundle.
