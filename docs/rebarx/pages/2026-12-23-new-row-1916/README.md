# A new row is not red while it is typed (#1916, #334)

- `new-row.png`: the first pile type of an empty project, with its Cage length still blank. While the cursor is in the row nothing is marked, the Issues tab says it for information, and the status bar says "No errors or warnings". Once the row is left it is one error: on the cell, on the Issues tab and in the status bar.
- `new-row-smallest.png`: the same two steps in the smallest window.
- `dark.png`: step 2 in Clay dark.

The table repeats a row's fault on the row's first cell, as it did before this change.

The pictures are the gallery's `RebarX-<pack>-first-pile-typing` and `-left` scenes, captured hidden with `mbi.gallery --capture`. The capture's numbered markers were turned off by a local change that is not committed. `compose.py` sets the pictures side by side.
