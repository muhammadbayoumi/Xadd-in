# #1557: sheet 2's title block against ISO 7200:2004

This is problem 5 of #1513's one-at-a-time series. The owner allowed it as an exception to the new-work freeze on
2026-12-23: «كمل #1557 كاستثناء».

- **The artifact:** https://claude.ai/artifact/1f6ADtCmTSTiiiczqEE2Gv
- **`index.html`** is rev 1. It asks two questions:
  - what the title block adds: A, B or C;
  - who the legal owner is: D, E or F.

## Already settled, so not asked again

- **The four rows.** The owner set them on 2026-12-21 (#1106 -7902135497), drawn in
  `docs/rebarx/pages/2026-12-21-a1-sheet-blocks`. From the top:
  - the title;
  - DRAWN, REVIEWED and APPROVED;
  - SCALE, SHEET SIZE, UNITS and SHEET;
  - DRAWING NO., REV. and DATE.

  REV. stands beside the drawing number, as ISO 7200 5.1.4 asks. Its value is the last revision row (#755
  -7888904651).
- **Not built yet.** main still draws three rows, 40 mm tall (`SheetBlockContent.TitleBlock`).
- **Sheet 2's supplementary title drops "AND BAR SCHEDULE" in every option.** The bar schedule has its own sheet
  (#788 -7835233929, #1650).

## Rebuild

```
python -P build.py --model runs/out-y2020/facts.json --work runs --out index.html > question.json
```

- **The model.** `runs/out-y2020/facts.json` is #1513's harness run on main 36195a5f with BS 8666:2020 (the same run
  as #788's page).
- **The titles.** The builder makes them from CS-02's inputs the way main's `RebarXSheet2.cs` makes them, at lines 377
  and 634. It writes no page unless they come out as long as the ones #1557 read on CS-02's sheet: 35 and 74
  characters.
- **The machinery** is #788's page's. 61 numbers are checked, and the layout check is clean in all 4 drawings.

## The owner's answers: #1557 is settled

2026-12-23, word for word:

> «A · صف جديد للمالك ونوع المستند، والعنوان للعنصر (مُوصى به)»

> «D · طرف تختاره في Settings، والمقاول افتراضيًا (مُوصى به)»

**The agreed title block**, which section A draws, from the top:
1. **A new 10 mm row:** LEGAL OWNER and DOCUMENT TYPE, half each. DOCUMENT TYPE reads `REINFORCEMENT SHOP DRAWING`.
2. **The owner's four rows of 2026-12-21, unchanged.** The block is 60 mm tall.

**The titles:**
- The title names the element only: `PILE TYPE P1`.
- The supplementary title is in full words: `24 PILES · DIAMETER 1,200 · ELEVATION AND SECTIONS`.

**The legal owner** is the party chosen in Settings among the six party blocks. A new project picks the contractor.

The record and what the build touches are on #1557 (the owner's answers and the agreed result). The coordinator decides
how the build splits.
