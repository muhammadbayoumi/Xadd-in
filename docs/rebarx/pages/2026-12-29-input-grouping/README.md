# The pile's inputs in two pages (29 December 2026)

The owner asked for the pile's inputs in two pages: Geometry (Pile types, Piles, Pile caps) and Reinforcement (Cage).
Later that day they made it clearer: one table at a time, with arrows `<` `>` in the middle page that move to the other
tables. `index.html` is the page they chose from, in Arabic. It asked two things:

1. Beside the arrows: every table's name (recommended), or the open table's name alone.
2. The cage's three tables: together as today (recommended), or one at a time.

The first draft of this page, tables under each other, was never shown to the owner. It is kept as a comparison.

The pictures are the committed page of the web window (`platform/mbi.window.web/page`, built in 87a7b2fe8) in headless
Edge, fed with a made-up project of 3 pile types, 12 pile caps and 500 piles. What the page does not have yet is added by
the script from copies of its own parts: the arrows, the counts beside the names, the mark in the sidebar, and the four side
tabs of #1681. Left out: Pile types' "Open cage" button and its banner. The elevation is the one in
`../2026-12-29-drawing-colours`.

There is no `.claude/mbi-ask-profile.md`, so the page follows the `mbi-ask` skill's own text.

## The answers

The owner answered both the same day:

1. «A: أسماء الجداول كلها (الموصى به)»: the arrows, then every table's name.
2. «A: تحت بعض (الموصى به)»: the cage's three tables stay under each other.

The owner's words, what the page promised, and how it is built are on #3013. The tasks, in order: #3015, #3016, #3017, #3018, #3019, #3021.

## Rebuild

From the root of the repository, with Node 22 or later and Edge. The first measures, the next two take the pictures, the
last writes the page:

    node docs/rebarx/pages/2026-12-29-input-grouping/builder/measure.mjs 500 "1100 open" a b today
    node docs/rebarx/pages/2026-12-29-input-grouping/builder/shots.mjs clay.light
    node docs/rebarx/pages/2026-12-29-input-grouping/builder/shots.mjs clay.dark
    python -X utf8 docs/rebarx/pages/2026-12-29-input-grouping/builder/build.py

`build.py` reads `measured/500-1100-open.json`; `measure.mjs` adds the arrangements' letters to the name it writes.
A wheel turn is 120 px, with the pointer resting over the page's middle.
