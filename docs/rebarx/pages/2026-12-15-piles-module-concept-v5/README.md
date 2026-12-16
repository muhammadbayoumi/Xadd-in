# RebarX concept page, v5 (2026-12-15)

The owner's concept page for RebarX is the artifact "Piles module concept"
(https://claude.ai/artifact/9mKjkWyxTwosBxpHWAMGBL, slug `46f961dd-e409-4de5-80fc-ca4c72741fc3`, version
`1797361582-319f`). Its plan is #310.

v5 draws the owner's comments on v4, written on the artifact on 2026-12-15:

- **RebarX is one row in the sidebar.** Its pages stay hidden until an element is chosen or a workbook is recognized:
  «كنت اقصد انهمم لن يظهروا طالما لم يتم اختيار العنصر».
- **The first page offers two actions.**
  - «Create the tables» becomes **Choose element**, a drop-down list. Pile is its first item, and later plans add
    others: «Create the tables ودا هيتغير ويبق choose Element (drop list)».
  - **Recognize this workbook** reads the whole workbook, and finds its element from its tables:
    «مش هيتعرف على sheet هيتعرف على woorkbook كاملا بحيث يفهم اذا كان workbook دا خاص ب Pile ام خاص pilcap».
- **The zone strip joins the plan**, in R4: «اريد اضافة الجزء 11 ضمن الخطة» (#310 issuecomment-7746445570).

Like v4, v5 is v1's page with a review layer (`review-v5.html`).

- v1's sidebar name and breadcrumb become RebarX.
- The first-open state is added, and «ابدأ من أول فتح» returns to it.
- The review marks 29 parts.
- Two points are left open, not drawn as decided:
  - two actions in the empty state, where the window's part 6c2 gives it one;
  - table names once a second element comes.

| Version | File |
|---|---|
| v5, 2026-12-15 (opens by default) | `v5.html` |
| v4, v3, v2 (2026-12-15) and v1 (2026-12-07) | unchanged, hashes pinned in `build.py` |

## Rebuild

From the repository root:

    python -I docs/rebarx/pages/2026-12-15-piles-module-concept-v5/build.py . docs/rebarx/pages/2026-12-15-piles-module-concept-v5

## Adding a version

Never edit a published version file. A later version goes in a new dated folder with its own builder. That builder
copies every earlier version file unchanged and adds a row at the top of `VERSIONS` in the switcher.
