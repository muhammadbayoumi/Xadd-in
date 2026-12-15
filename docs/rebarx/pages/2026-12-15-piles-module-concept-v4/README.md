# RebarX concept page, v4 (2026-12-15)

The owner's concept page for RebarX: the artifact "Piles module concept"
(https://claude.ai/artifact/9mKjkWyxTwosBxpHWAMGBL, slug `46f961dd-e409-4de5-80fc-ca4c72741fc3`). Its plan is #310.

The owner asked for v4 on 2026-12-15, in these words:

> «طريقة الادخال فى الCONCEPT الاول ممتازة راجع الفرق. الجزء الموجود فى الصورة المرفقة تم حذفه على الرغم من انه ممتاز.
> اريد اخذ اول كونسبت ومراجعته وانتاج V4 من محدد فيه اى الى غير موجود بالخطة واى ما تم تطويره»

The image showed v1's zone strip, the depth bars for Longitudinal, Spiral and Rings. v2 and v3 had dropped it without
any decision.

**v4 is v1's page, unchanged in what it draws, with a review layer added.** Each of v1's parts carries a numbered pin.
Under the window, each part's state today is shown with its source, in one of four states:

- in the plan as drawn;
- developed since v1;
- not in the plan;
- still open.

A last list names what is new since v1 and has no place in v1's drawing.

The review's items and sources are in `build.py`, in `REVIEW`. The layer's CSS, HTML and script are in `review-v4.html`.
The builder inserts them into a copy of v1.

| Version | File |
|---|---|
| v4, 2026-12-15 (opens by default) | `v4.html` |
| v3, 2026-12-15 | `v3.html`, unchanged |
| v2, 2026-12-15 | `v2.html`, unchanged |
| v1, 2026-12-07 | `v1.html`, unchanged |

## Rebuild

From the repository root:

    python -I docs/rebarx/pages/2026-12-15-piles-module-concept-v4/build.py . docs/rebarx/pages/2026-12-15-piles-module-concept-v4

The builder stops in any of these cases:

- v1, v2 or v3 has changed (their hashes are pinned);
- a number the review states no longer matches the repository. It checks:
  - the window's sizes in `WindowSizes.cs`;
  - the Settings and PileTypes columns in `RebarXTables.cs`;
  - the exact helix and the ring's open shape code in `pile_model.py`;
  - TableEditor's insert and delete rows in `design-shell.md`;
- an insertion point in v1 is not found exactly once.

## Adding a version

Never edit a published version file. A later version goes in a new dated folder with its own builder. That builder
copies every earlier version file unchanged and adds a row at the top of `VERSIONS` in the switcher.
