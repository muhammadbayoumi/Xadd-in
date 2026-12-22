# RebarX: why the drawing is empty (#1357 fault a, 2026-12-21)

The owner found the Drawing pane empty with no reason given (#1357 fault a). PR #1358 (merged cc5562e0) made the pane list "Not drawn: P1 (Error)" above "Nothing to draw yet." This page put the second half to the owner: how the pane should say *why* a type is not drawn. Artifact: https://claude.ai/artifact/LnP44cDJWBhqnVubZYST5X (slug `a033b1d8-69be-465f-9c97-c7e2959e3206`).

The page is hand-written HTML; it has no builder. Its numbers come from a probe on main: a type with no spiral zone gives P1 = Z-02; empty laps give V-01 three times; both give V-01 and Z-02 (#1357 -7913653995).

## The question and the options

- **A (recommended):** "Not drawn: P1 (Error V-01 on Settings; Z-02 on Cage)", where the page name opens that page. It needs a platform seam so a content can open its own page.
- **B:** wire the findings view (#870) first, so each core Error shows on its cell and in a findings list.
- **C:** A, plus one sentence per Error (this starts the messages plan #296, which the owner keeps paused).

## The answer

The owner, 2026-12-21, through the coordinator: «B: build the findings view first (#870)». Recorded on #1357 -7914193393 and #870 -7914194437. A and C are dropped. Until #870 is wired for RebarX, the pane keeps "Not drawn: P1 (Error)".
