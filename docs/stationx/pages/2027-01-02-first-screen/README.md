# StationX's first screen: three options

What the user sees the moment they press StationX. 2 January 2027, for the owner's choice. **Nothing of it is built.**

The pictures are the window's own built page (`platform/mbi.window.web/page` at `0ad7fc583`) in the Clay look, 1280 × 720 at 150 %, sent StationX's words and values. So the buttons, tables and colours are the real ones. All values are invented. StationX's mark is a placeholder: it has none in the window's icon list yet. The wording is a draft.

## A. Straight to work (recommended)

A new, unsaved project opens on the Road axis page with the cursor in the first cell. The road is drawn as it is typed. A press while a StationX project is open returns to that project. An earlier project opens from Projects.

| | Light | Dark |
|---|---|---|
| At the press | ![A, empty, light](shots/a1-straight-to-work-light.png) | ![A, empty, dark](shots/a1-straight-to-work-dark.png) |
| After five rows | ![A, filled, light](shots/a2-after-typing-light.png) | ![A, filled, dark](shots/a2-after-typing-dark.png) |

**Why it is recommended:** no click stands before the work, and Claude's window, which ours follows, also asks nothing first.

**What must work behind it:** StationX's project half with its first two tables (the road's start and its elements), the Road axis page, the drawing of the plan, the faults of that page, and saving and opening the file. The calculation of the axis is built and tested. Nothing is written to disk until the user saves, and an untouched project closes without a question.

## B. The start page

The window's present start page, the same as RebarX's: Open… and New project. New project then leads to A's page.

| Light | Dark |
|---|---|
| ![B, light](shots/b-start-page-light.png) | ![B, dark](shots/b-start-page-dark.png) |

**What must work behind it:** all of A, since both buttons lead there. The page itself is already built. It costs one click at each start, and looks the same for every product.

## C. The recent projects

A list of the last projects, one press to go back to any of them. With none yet, it shows B.

| Light | Dark |
|---|---|
| ![C, light](shots/c-recent-projects-light.png) | ![C, dark](shots/c-recent-projects-dark.png) |

**What must work behind it:** all of A, and a remembered list of recent files, which no part of the window has today. That list also needs an answer for a file that was moved or deleted.

## What this shares with RateX

Two points belong to a shared part that names no product, and are not started here:

1. The button that was pressed says which product a new project belongs to. Today `ProjectPlaces` takes the first product that has a file format.
2. A press with another product's project open still reaches the pressed product. Today the start page is shown only while no project is open.

C's list of recent files would be a third.

## Made by

`node docs/stationx/pages/2027-01-02-first-screen/shot.mjs` from the repository's root. `states.mjs` holds the messages, and calculates the road so the table and the drawing agree. `packs.json` holds the looks' colours as `PackVariables.Of` gives them.
