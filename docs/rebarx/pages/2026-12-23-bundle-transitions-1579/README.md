# #1579: bundles where a zone changes, keep refusing them or build them? (2026-12-23)

RebarX refuses bundles with Z-03 in two cases: where a bundled zone meets a zone of another bar size (13×2T32 to 13×2T25), and where it meets a zone with another number of places (13×2T32 to 20T32). The page asks whether RebarX keeps refusing both cases until a real pile needs one, or builds them now.

The owner had answered the question as first written with «تقصد اى بالحزم / مش فاهم ولا سؤال». So the page first explains what a bundle is and what its staggered laps are, on #1494's pile. Then it draws both cases as the model lays them with Z-03 switched off, beside what option B would build.

- **The artifact:** https://claude.ai/artifact/FwmcZrV3axR8rXuRZMu8tb
- **The record:** #1579 holds the answer (issuecomment-7970405259). The page is part of #1501.
- **`index.html`** is the page as the owner saw it, byte for byte (sha256 `5cecbd5f…`).

## The owner's answer

2026-12-23, word for word:

> «A · نفضل نرفض (موصى به)»

Z-03 stays as #1582 built it. Each case is built when a real pile needs it, from that pile's numbers. #1579 is closed as not planned.

## Rebuild

```
python -I -X utf8 build.py --model <checkout>/tools/rebarx/pile_model.py --out index.html > question.json
```

- **The model.** The page was built from `tools/rebarx/pile_model.py` at ee298ae9. It also rebuilds byte for byte on main at e0f7a3d4, after #1556 renamed the model's rounding preference: the builder's `cut_step` reads either name.
- **Option B** is the model patched in memory by the builder. The model's file does not change.
- **The machinery** is the `mbi-ask` builder. Every number on the page is checked against the value the model returned, and `overlap.js` runs the layout check when the page loads. `page.html` is the page's template.

The page patches the model in memory, so take the model from main at e0f7a3d4: #1624's build changed how it cuts a bundle.
