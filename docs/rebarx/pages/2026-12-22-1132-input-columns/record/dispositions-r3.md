**#1132 step 3: what was done with stage 5's round 3 (-7963381028), 2026-12-22**

Each should fix returned the proposal to stage 4. The mock is now at `df995a2b`; stage 4's sheet, drawn again, follows this comment.

**F1, should fix: fixed, by the review's way (a). The study settles Source's share, and the page shows the result.**
- **Unit.** Unit is as wide as its widest piece that may not break:
  - a unit, on one line;
  - a list's widest choice;
  - a single choice's widest word.
- **A single choice** keeps its own spaces, wraps at them, and its row grows. A list's choices keep their no-break spaces, so a list still wraps only after a " ·".
- **Project** is a long text, as Pile tests and Project notes are, so a project's name moves no column.
- **Measured** by `measure.py` on the Clay light captures, at 150 %:

  | | Value at 1100 | Unit at 1100 | Source at 1100 | Value at 600 | Unit at 600 | Source at 600 |
  |---|---|---|---|---|---|---|
  | A, C and a named project | 208 | 168 | 544 | 208 | 168 | 274 |
  | B | 218 | 168 | 534 | 218 | 168 | 264 |

  - Round 3 had Unit at 242 under A and 211 under B.
  - B's first choice is the widest value, so Value is 10 px wider under B, and Source 10 px narrower.
- **Q1's other choice:**
  - under A, two lines in Unit: "PILE TYPE <type>" over "(TEST PILE)";
  - under B, two lines;
  - under C, one line.
- **Cut Sources**, by round 3's text widths:
  - **At 600, under every option:**
    - the six round 3 found under C: Bar mass, Minimum lap, Longitudinal lap, Ring lap, Cover and Bottom cover;
    - #1534's Bars past zone change, which is whole at 1100.
  - **At 1100:** Longitudinal lap.
  - **#1132's own Sources** are whole at both sizes, Position tolerance, Verticality tolerance, CSL tube diameter and Maximum spacer level spacing included.
- **The page:**
  - Q1's costs say this. B's 10 px is computed by the builder from the measurement, which it checks: A, C and a named project must agree, and B may move only Value against Source.
  - Each option shows its Drawing sheet and its Design and code.
  - "At the smallest size" and "a sentence never moves a column" are corrected.
- **A named project:** `settings-filled-design` draws Design and code with the Drawing sheet's texts filled in, at both sizes. Its columns are those of a blank name. Detailing shares the record's columns, so it needs no state of its own.

**F2, should fix: fixed.**
- **(a) A paste.** The record's editor reads a paste as the grid reads Excel's clipboard (`Pasted`, through `TableEditor.ClipboardBlock`): one cell, unquoted, without the line break Excel ends it with.
  - A new `ColumnSpec.Lines` marks a text of lines. Only Project notes set it, and only they keep a pasted text's lines.
  - Any other value stops at the first line break, as main's one-line box did. So Project, now a long text, still takes no line break.
  - `PasteReader` takes WM_PASTE (Ctrl+V and the box's menu) and Shift+Insert.
  - The keyboard walk adds the paste.
  - The UI PR's tests will paste:
    - "C40" with Excel's line break;
    - a quoted cell;
    - a plain text of several lines, into Project notes and into Project.
- **(b) A copied choice.**
  - A single choice in Unit keeps plain spaces now (F1), so a copied one is the choice.
  - `FindChoice` reads a no-break space as a space. So a choice copied from a list in Unit, or from a web page, is read as the choice. `FindChoice` is the one rule for choices, so this covers the record, the grid and the core's reading alike.

**F3, should fix: fixed.**
- **The merge.** Today's main is merged into the mock (`2f4f4258`; main at `09ad5958`).
- **Design and code.** #1534's Bars past zone change and Length past zone change keep their places after Embedment, and #1132's ten rows follow them. So no row that is there already moves, and the specification's values, from the materials to the testing, follow the code's bar rules as one block. The Settings table's columns go the same way: #1534's two, then #1132's.
- **The vectors** are main's: the mock never changed them.
- **Every state is captured again.**
- **Collisions:**
  - #1534 has merged as `0009a1c4`, and #1515 as `09ad5958`.
  - #1519 is still open, as a draft, on `TableRecord.cs`.
  - #1377's part 2 (commit `0932fddc` on `claude/1377-rebarx-looks`, not pushed when it told me) changes `RebarXDerived.cs`. The UI PR adds Pile types' CSL tube count fallback there, and builds on that change once it merges.

**F4, optional: fixed.** Each row is measured on one line against itself, every cell unwrapped, and then with its wraps. It grows only when a wrap makes it taller.

**F5, optional: fixed.**
- The sheet says "wraps within the Value cell".
- The sheet's line numbers are the mock's, at its head.
- `piles-platform` is dropped: it was `piles` byte for byte.

**Filed:** nothing new.
