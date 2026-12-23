## #1132 step 3, stage 5 round 15: what was done with each finding

Round 15's review is -7980536171: no must fix, one should fix (R15-1, blocking) and five optional. Under the owner's gate of 2026-12-23 (#328 -7980477336), round 15's reviewer alone re-reads R15-1's fix.

**Blocking**
- **R15-1, done.**
  - The mock now holds main `1a54ad34`, at `1868febd`: #1665 (`88b5c4cb`), #1694 (`4f13986f`, a column's side), #1697 (`6d438186`) and #1595 (`90e4eb43`). #1694 gave the one conflict, in `ColumnSpec.cs`: both sets of optional parameters stay.
  - The mock's gallery looked a column up by its drawn header, which now carries the unit, so `marked-piles` failed. It now looks it up by name (`70d1328d`).
  - All 174 captures were taken again, and each settled. 32 of the 87 pictures changed:
    - the 14 of Pile types and Piles;
    - 18 of Settings, where #1697 writes a bar diameter as d and no longer as Ø, or where only the caret differs. The review said the Settings pictures stand; they did, until #1697 merged.
  - `measure.py` gives the same numbers as before, so Q1's widths, line counts and cut Sources stand.
  - **What the sizes cut in Pile types, as it opens:**
    - at 600 × 400, Bottom cover is cut, and CSL tube count and Test pile are both out of view. Before #1665, CSL tube count was cut and only Test pile was out of view;
    - at 1100 × 640, CSL tube count is whole and only Test pile's edge shows. The page had said nothing of 1100.
  - The caption, "The grids' look" and "Pile types' two inputs" now say this. Units in the headers are no longer a difference from v26 in Pile types (corrected for Piles below).

**Optional**
- **R15-2, done.** Round 15's sheet and #1631's body name today's main and the open PRs at their heads. Four PRs that share the mock's files are new since round 14: #1702, #1704, #1705 and #1709. The sheet names each. #1705 gives the input tables concept v26's font, header band and taller rows, so the pictures will differ in look once it merges. It changes no question of the page, so the page says so and is not held for it.
- **R15-3, done.** Q3 says "Where no type is chosen and a zone table is read", and that no table is read while Excel is busy.
- **R15-4, done.** A table row, a fence, an ordered item, a quote, a heading or a `*` or `+` item under a list item stops the build again.
- **R15-5, done.** An indented block after a blank line keeps its form as a list or a table. It stands after its item, not nested in it. The page's text was compared before and after: no word was lost.
- **R15-6, done.** The record's title is in UTC. #1631's body says round 1's review is named, not copied. A correction of round 14's answers: under R14-1, the words are in the README's round 14 line, not its round 13 line.

**The re-read of R15-1's fix, 2026-12-23** (round 15's reviewer, on #1631 at `7d252648`). It found one blocker and four optional points:
- **Blocker, done.** "The grids' look" said that v26 has units in its headers. That is true of its Pile types only. In v26's Piles no header has a unit, and the line above the table names the metres (`v26.html:419`, `:522`). R15-1 itself had asked for the wording. The page now says so, and names what settles main's units: the owner's answer to #1377's Q2 (-7954101384).
- **The caption, done.** At 1100 × 640 it now says that only Test pile's edge shows, as the text does.
- **Main moved.** #1702 merged as `3eed3654`, so Embedment now starts at 100 mm with a Source. The page's opening says that its pictures show the row before that. #1704 merged as `c8050c96`, hidden, so it changes nothing drawn here.
- **No change needed:** Q3's sentence on a busy Excel is true for the state it names, and the renderer lost no word.
- The reviewer composed every picture again from the captures, byte for byte, and measured Q1's widths again with the same result.

🤖 Generated with [Claude Code](https://claude.com/claude-code)
