# W-S6 part 4 (#900): where D1, the side pane's tabs, goes when the pane is on the right

**The question.** At the default pane width, 320, on the right, the window's top-right buttons sit over the pane:
- A3, minimise, maximise and close;
- D1.end, the Activity and pane toggles.

They leave D1 about 113 px (logical). That holds the open tab and + only; ⤢ Move does not fit. On the left, D1 holds
all of them.

**How the pictures were made.** Each option was drawn by the real window (mock `claude/ws6-p4-stage4-mock`, the
mock-only switch `MBI_D1_PLACE`), captured at 1100×600, at 150 %, in Clay light and Clay dark. The widths were measured
from those captures.

- `option-*.png`: the top is the pane on the right; the bottom is the pane on the left.
- `full-*.png`: the whole window at 1100×600, at 701×480, and with the pane on the left.

All three tabs (Issues, Details, Help), ⤢ and + are what D1 has to hold.

## 1 (recommended): D1 moves into the pane, above D2, on both sides

`option-1-pane-clay-light.png`, `option-1-pane-clay-dark.png`

- **D1 gets the pane's full 320, right or left.** All three tabs, ⤢ and + show; nothing goes under the chevron.
- **The top row keeps only** A1, A2, D1.end and A3, whatever the pane does.
- **The cost:** D3, the pane's body, loses one row of 44: at 1100×600 it is 427 high instead of 471.
- **Why recommended:** it is the only option that fits everything, and it behaves the same on both sides.
  Fluent's TabView puts its tab strip on top of its own content [TABV]. The choice is the session's own, from the
  measurements here.
- **What it departs from:** stage 4's reading of Claude's screenshot, which put the tabs in the top row over the pane.

## 2: D1.end moves to the pane's left edge when the pane is on the right

`option-2-end-left-clay-light.png`, `option-2-end-left-clay-dark.png`

- **D1 gets about 183.** The open tab, ⤢ and + show; Details and Help go under the chevron.
- **The toggles move when the pane opens on the right.** This departs from the record for D1.5 (oxygen#7, buttons.md):
  it "sits just before A3 and stays there when the pane is closed".
- **D3 keeps its 471.**

## 3: D1 stays over the pane as now, and ⤢ Move goes under the chevron

`option-3-move-overflow-clay-light.png`, `option-3-move-overflow-clay-dark.png`

- **D1 keeps about 113.** The open tab and + show. Details, Help and Move go under the chevron, so Move takes two
  clicks.
- **No layout change, and D3 keeps its 471.**
