**#1132 step 3: what was done with stage 5's round 4 (-7965342838), 2026-12-22**

Each should fix sent the proposal back to stage 4. The mock is now at `0a81c0a5`. Stage 4's sheet, drawn again, follows this comment.

**Main merged again.** While this round was drawn, #1519 merged as `258718ad`.
- The record's values now take their kinds' looks: a blank option shows its first choice in italics with «↓».
- The mock holds it (`8cbba13e`), and Value counts the mark.
- Main also brings #1584 (the core's zone marks) and documentation pages.
- Every state was captured again at `0a81c0a5`.

**R4-1, should fix: fixed, the review's first way. No pick moves a column.**
- **Unit's width** comes from the table's columns, never from the values shown:
  - every unit, on one line;
  - every list's other choices whole, as a new project shows them (the choices after the first);
  - every word of every choice.
- **A choice that does not fit Unit** keeps its spaces and wraps at them, and its row grows. Such a choice is, for example, a list's first, which Unit shows only after a pick or a refused value. A choice that fits stays whole.
- **Value** counts a choice as its first, the value a new project shows: upright as typed, or in italics with its «↓» as a blank shows it since #1519. A pick wider than Value wraps at its spaces, and its row grows.
- **Measured**, by `measure.py` on the Clay light captures:
  - Unit is 168 px under every option.
  - Under A and C, Value is 209 px, and Source is 543 px at 1100 and 273 px at 600.
  - Under B, Value is 237 px and Source 515 and 245 px. B's first title, in italics with its «↓» as a blank shows it, is the widest value. So B now costs 28 px at both sizes, where round 4 measured 10.
  - Those 28 px cut three Sources under B that A and C show whole. At 600 they are Spiral lap's and Verticality tolerance's, which is one of #1132's own. At 1100 it is Ring lap's. B's own captures show each cut beside A's.
  - The column no longer changes between a blank title and a typed one.
- **Drawn** at both sizes, in both themes:
  - `settings-picked-detailing`: Ring distribution on Even with both ends. Unit lists the two other choices on two lines, the first wrapping at its spaces.
  - `settings-picked-sheet`, under each option, with the other title picked:
    - under A it takes two lines in Value, broken inside (TEST PILE);
    - under B and C it fits on one line.
  - `settings-refused-sheet`, under each option, with a title typed as the option lets a user mistype it: under A with P3 in place of <type>, under B with straight quotes, under C as "Test pile". Unit lists both titles: on three lines under A and B, on two under C.
- **Checked:** each of these states has the columns of its option's Design and code at both sizes. `build.py` asserts it and writes no page otherwise.
- **The page:** Q1's costs now say what each option costs when its other title is picked and when a title is refused.
- **The loading state:** its columns are now as wide as once the values are read (209, 168 and 543 px at 1100). Unit counts the table's columns, and here Value's widest value is a choice, which loading counts too. In round 4, Value was 155 px while loading.

**R4-2, should fix: fixed.** A no-break space holds each list's dot to the choice before it (`ListEnd`), so a list breaks only after a dot. In `settings-problems-sheet`, Setting-out piles now reads "Key plan piles ·" on its first line and "Project · Type" on its second, at both sizes.

**R4-3, should fix: fixed.**
- The paste reads the clipboard once, through the grid's own read (`TableEditor.ReadClipboard`, made internal), inside a catch of `ExternalException`.
- When another program holds the clipboard, the box stays as it was. The row shows the grid's words for it in the error's colour (`ClipboardBusy`, pending #296), as CheckTyping shows a refusal, until the editor closes. The keyboard walk says so.
- The UI PR's tests will paste with a busy clipboard.
- The record announces neither a typed refusal nor this one. Main's CheckTyping is included in that, so it is filed as #1610.

**R4-4, optional: fixed.** The paste goes in through `TextBox.Paste`, which keeps the box's undo, so Ctrl+Z takes it back.

**R4-5, optional: fixed, the review's second way.** A one-value paste keeps the block's first row whole, its cells apart by a tab. That is what main's one-line box did with them: a single-line edit keeps the tabs and stops at the first line break. Within that row nothing is dropped unseen: the tabs stay in the value, and the check then says what is wrong with it. Rows after the first are left out, as a one-line box leaves them.

**R4-6, optional: fixed.** `UnitOf` finds the shown choice through `FindChoice`. The commit still writes what was typed, as the grid's does.

**R4-7, optional: fixed in stage 4's sheet:**
- its third line names the rounds this drawing answers;
- the class table's citations are the mock's at its head (rows 1, 5, 9, 11, 16 and 17);
- the runs' head is right;
- the collisions are current: #1519 and #1584 merged, #1562 now on main, #1582, #1595, #1599 and #1601.

**Filed:** #1610.
