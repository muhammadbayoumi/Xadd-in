# The pile's inputs in two pages (29 December 2026)

The owner asked whether the inputs of a pile can be gathered into Geometry (Pile types, Piles, Pile caps) and
Reinforcement (Cage). `index.html` is the page they chose from, in Arabic.

- **A, recommended:** two pages; Geometry holds Pile types, Pile caps, Piles.
- **B, the owner's words exactly:** two pages; Geometry holds Pile types, Piles, Pile caps.
- **C:** today's pages under two sidebar headings, Geometry and Reinforcement.

The pictures are the committed page of the web window (`platform/mbi.window.web/page`, built in 87a7b2fe8) in headless
Edge, fed with a made-up project of 3 pile types, 12 pile caps and 500 piles. Two things are added: the count beside a
table's name, and the four side tabs of #1681. The elevation is the one in `../2026-12-29-drawing-colours`.

There is no `.claude/mbi-ask-profile.md`, so the page follows the `mbi-ask` skill's own text.

## Rebuild

From the root of the repository, with Node 22 or later and Edge. The first three measure, the next two take the pictures,
the last writes the page:

    node docs/rebarx/pages/2026-12-29-input-grouping/builder/measure.mjs 500 "1100 open" a b today
    node docs/rebarx/pages/2026-12-29-input-grouping/builder/measure.mjs 500 "600 closed" a b today
    node docs/rebarx/pages/2026-12-29-input-grouping/builder/measure.mjs 5 "1100 open" a b today
    node docs/rebarx/pages/2026-12-29-input-grouping/builder/shots.mjs clay.light
    node docs/rebarx/pages/2026-12-29-input-grouping/builder/shots.mjs clay.dark
    python -X utf8 docs/rebarx/pages/2026-12-29-input-grouping/builder/build.py

A wheel turn is 120 px, with the pointer resting over the page's middle. The counts were the same in two runs.
