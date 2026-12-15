# RebarX concept page, in versions (2026-12-15)

The owner's concept page for RebarX: the artifact "Piles module concept"
(https://claude.ai/artifact/9mKjkWyxTwosBxpHWAMGBL, slug `46f961dd-e409-4de5-80fc-ca4c72741fc3`). Its plan is #310.

**The owner's rule for this page: no version is ever deleted.** Every version stays visible, so the owner can look
back at each stage and ask for changes on any of them. The page is a switcher (`index.html`) over one file a version:

| Version | File | What it shows |
|---|---|---|
| v2, 2026-12-15 (opens by default) | `v2.html` | what was agreed since v1: the button in the Module tab, which only opens the window (#310 -7741476173); the empty state with Create the tables and Recognize this sheet (#306 -7741492319); input in the window first, saved in the six `RebarX_` tables, Excel a second way in (#310 -7741759646); Calculate in A2; the drawing by R2's answers (#310 -7690109669, #474); the issues list with each issue's cell and each type not drawn with its reason (#310 -7736065657); the window's look by W-S5 (#181 -7741222062). Open points are marked open, not drawn as decided. |
| v1, 2026-12-07 | `v1.html` | the first concept, unchanged: the same bytes as the artifact's version `1796671027-b97e`, and as `../2026-12-07-piles-module-concept/index.html` with LF line ends. |

## Rebuild

From the repository root:

    python -I docs/rebarx/pages/2026-12-15-piles-module-concept-v2/build.py . docs/rebarx/pages/2026-12-15-piles-module-concept-v2

The builder stops if v1 has changed, and asserts every value v2 takes from the repository: the six tables' names and
headers (`RebarXTables.cs`), the window's sizes (`WindowSizes.cs`; the sidebar's 320 and 48 and the side pane's 320 are
Fluent's, from W-S5), and P1's zones, bar lines, rings, levels and sections (`tools/rebarx/pile_model.py`, case
`example-p1`).

## Adding a version

Never edit `v1.html` or `v2.html` once published. A later version goes in a new dated folder beside this one, with
its own builder: it copies every earlier version file unchanged, adds `v3.html`, and adds a row at the top of
`VERSIONS` in the switcher. Republish all the files to the same artifact.
