## #1132 step 3, stage 5 round 2: what is done with each finding

Round 2 (-7961105501) found 1 must fix, 5 should fix and 7 optional. Each must fix and each should fix sends the proposal back to stage 4. The mock-up is drawn again and a new reviewer reads it.

**Must fix**

- **N1. A single choice wraps in Unit, and its row does not grow.** Fixed as the review says:
  - FitColumns sets each Unit cell's wrap from what the cell holds now: it wraps a list (" · ") and leaves a single choice on one line.
  - A single choice is measured on one line, as `Widest` measures a list's choices.
  - A row grows whenever one of its cells wraps.
  - In a list, a choice's own spaces are no-break spaces, so a list breaks only after a " ·".
  - All three wordings are captured again at both sizes.
  - On the page, Q1's option A no longer counts the wrap as a cost. Its typing cost takes the wrap's place: in Excel a choice is typed exactly as written, "<type>" included, so a typed "TEST PILE TYPE P1" is refused, as any value that is none of the choices is.
  - Row 23 is corrected.

**Should fix**

- **N2. Bar sizes' starting list wraps.** Fixed with the review's (a), made exact:
  - Every value counts toward Value's width, up to the cap, except the values of two columns that hold sentences or lines: Pile tests and Project notes. The column spec marks those two as long text.
  - Any text wider than Value wraps, so nothing in Value is cut (S3).
  - A long sentence still never moves the columns (S2).
  - A short text can move Value, but never past the cap.
- **N3. The Drawing sheet's own texts.** A new state, `settings-sheet-filled`, fills in Project, the three names and six notes, at both sizes. Its texts are samples made for the state. A second new state, `settings-notes-editing`, opens the editor on those notes.
- **N4. The wrapping editor.** Decided and fixed:
  - **No value takes a typed line break in the window.** Main's record editor is one line, so this keeps main's behaviour.
    - The record's editor does not accept Return, so Enter and Shift+Enter both keep the value.
    - Notes are still typed in Excel, one per line, as today.
    - A value that already holds line breaks keeps them.
  - EndTyping fits the record again, so the row takes the typed value's height at once.
  - The keyboard walk adds:
    - Shift+Enter;
    - Up and Down, which leave the editor unless the value holds a line break;
    - F2, which opens the editor with the caret at the end.
  - The selected text in `settings-editing` is the picture's device for showing the editor's extent, and its caption says so.
- **N5. Q2's option A.** Its whole cost goes on the page:
  - one switch, set at start from the build, where RebarXTables defines the tables. A release build defines the three tables without the 18 columns, so a new workbook, the window and the warnings all leave them out;
  - tested both ways, and taken out when the first output reads the inputs;
  - your Excel runs the Developer build (`use-addin -Dev`), where A looks exactly like B: the two differ only in a release build;
  - a workbook made by a release build before then lacks the columns, and lists the missing-column warnings once the columns reach a release.
- **N6. Excel's tables.** The page now gives the sheet's reason: only the coordinator loads a build into your Excel. The tables are checked in the coordinator's Excel pass on the UI PR. The page also gives each table's description line length, read from the code.

**Optional**

- **N7. Taken.** A grown row gets the template's spare height, so its label and its value both sit in the middle.
- **N8. Taken.** The loading state is captioned as the platform's state, which the host does not use today.
- **N9.** An old Piles table is drawn (`old-piles`).
  - The warning words and the list's height are on main, so they are filed as a platform finding, not decided here.
  - You are the only user, and you ruled on 2026-12-20 that no old-version compatibility is built. So the page shows the old workbook as a fact, not as a question.
- **N10. Taken.** The mock draws the line the UI PR ships: today's "What every drawing sheet prints in its title block and notes." The later words are on the page as the line it becomes once the sheet prints the three new rows.
- **N11. Taken.** Pile types' description adds that a typed count is 0 (none) to 16.
- **N12. Left.** V-01 refuses the value, so no wrong verticality gets through. The units sentence says "typed as N: 75 for 1:75".
- **N13. Taken.** The sheet names the profile's platform states under Not drawn, as unchanged by #1132.

**From round 1's table:**
- **S11.** Fixed with N1.
- **S13's note.** The page's "To confirm" section lists the rows that follow code already shipped (16 to 19 and 21), so "As drawn" covers them.
