**#1438, stage 4 again: the round 9 sheet** (data entry 8, 2026-12-23). It answers round 8's review (-7978322365), the UI lane's two round 8 replies (#1599 -7978295356, -7978296094) and its shell read at round 9. Rows not named here stand as on sheet 8 (-7977268511).

- **Build:** `claude/1438-issues-tab` at 6d74d71f (PR #1599, draft). It holds main 1d965897; main has moved to e89a43c7, and is merged in at stage 7.
- **Mock-up:** `mock/1438-issues` at 7f5fdbf8. It never merges.
- **Captures:** 380 shots, 136 in Clay light and 244 in the other packs, all settled. Most were taken before the build's last two fixes. The never-read state, which those fixes change, was taken again after them, with two new states (d8-none, warnings). thousand-edit is the settled shot from a rerun, as the main run's didn't settle on a loaded machine.

## The two faults the shell read found at round 9

| Fault | Now | Test, red first |
|---|---|---|
| While the tables were never read, the note's × left the tab blank. | The same words stand in the window's shared empty state, with nothing to close, until the tables are read. | `While_the_tables_were_never_read_*` |
| After a set, the focused row's ring could end below the screen. | A ring the reader saw stays on screen; the view moves just far enough. This also holds when rows above it grow as they are measured. An unfocused list, or a row already scrolled away, moves nothing. | `A_set_that_adds_rows_above_the_focused_row_keeps_its_ring_on_screen` (20 and 12 rows), `Rows_that_grow_above_the_focused_row_*` |

## Round 8's review

- **In the build (d16105bb):**
  - A hovered row's second lines keep a second level: the muted colour, 9.39:1, where v26's --fg3 would be 4.16:1.
  - The chevron takes WindowText in a contrast theme.
  - When the first row shown or the focused row goes, the row that followed it takes its place, not its old index.
  - The loading look is the pages' own skeleton, the banners take the page's font and stand 8 apart, and the list's words are RebarX's.
  - Opening a page from a row closes the sidebar over it.
- **In the mock-up:**
  - D8's two pictures are named by what they show, and the page's builder now refuses a picture under the wrong option.
  - D8 A is v26's phrase alone, with no output code names. An Error that stops nothing says "Stops no output" (d8-none).
  - D9 A is drawn (d9-source), and Q1 C's Source column is filled.
  - Q1 C is drawn as v26's table: no wrapping, a header band, semibold headers, no line under the last row. It is 2,399 device px wide, in a list of 479 in the pane and 1,169 widened.
  - The concept pictures show this build, with v26 beside it when nothing is found.
- **In the record:**
  - D3 states the Warnings-only case (warnings; IS-35). IS-17 is recorded as a miss in Q1, and IS-05's pin is in Q3.
  - v26's green is one question, D11. #1683 waits on it.
  - Withdrawn: that W-S5 settled the tab's count (#181 -7741202976 names B1b, not a pane tab), and that oxygen#5 or tab-view.md excludes a count.

## Rows that change

| # | Element | Class |
|---|---|---|
| 5b | A hovered row's Detail and place fall to the muted colour, not the title's. | v26 at rest; own on hover |
| 12, 28 | The checks running: the pages' own skeleton, six bars. Q6 asks whether it stays. | Q6 |
| 29 | The tables never read: the words centred in the shared empty state, with no bars, note or ×. | own words; the window's part |

## Measured

68 timed runs at 150 %, on a machine loaded by other sessions, so the figures run higher than round 8's.

- **The open at 1,007 rows:** its fill takes 11.4 to 34.0 ms and its measuring 29 to 53 ticks, the longest 51.0 ms. A process's first open: fill 22.9 to 32.0 ms, longest tick 34.1 to 46.8 ms.
- **The list's longest tasks:** a tick of 89.2 ms and a fill of 93.4 ms, both on a DPI change at 1,007 rows. Both pass the 50 ms long-task line.
- **Q5 B:** its fill holds the thread for 1,230.6 to 4,556.2 ms.
- **The tables' own work** is longer than any of it: up to 1,718.3 ms for the validator's posted run (#1575).
- **Fixes broken on purpose in d16105bb:** 17 of 18 breaks fail a test. The survivor is a second ask to repaint the last rows, which the grid already repaints. 6d74d71f was not run through the mutant script; its tests were red first.
- **Tests at 6d74d71f:** FindingsList 46 of 46, IssuesWindow 4 of 4, RebarX.UI Issues 13 of 13.

## What the pictures cannot claim

As on sheet 8, and: the option looks (q1c, q2a, q2c, q2d, q6c, d8, d9, d11) are the mock's, not the build's. No picture shows the ring staying on screen after a set; the tests do.

**Not done yet:** CI on 6d74d71f, the UI lane's recheck of the two fixes, the round's two reviewers, the owner's page and answers, stage 7 (the answers, main merged in, the keyboard tests), the merge.

Waits on muhammadbayoumi/Xadd-in#1289: the UI lane's recheck.

🤖 Generated with [Claude Code](https://claude.com/claude-code)
