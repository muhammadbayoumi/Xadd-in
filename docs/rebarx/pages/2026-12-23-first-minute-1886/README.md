# The first pile, with no red (#1886)

- `first-pile.png`: the three steps from an empty project to the first zone. P1 has no zones yet: Checks says "Cage not entered yet", nothing is marked, and the status bar says "No errors or warnings". Export PDF is off: its reason, "P1 has no Sheet 2: its cage isn't entered yet. Type its zones in Cage first.", is its tooltip, which the pictures do not show.
- `first-pile-smallest.png`: the same steps in the smallest window. Checks is past the right edge there.
- `dark.png`: step 2 in Clay dark.

The pictures before this change are `../2026-12-23-cage-own-page-1885/first-pile.png`.

The pictures are the gallery's `RebarX-<pack>-first-pile-cage`, `-type` and `-zones` scenes, captured hidden with `mbi.gallery --capture`. The capture's numbered markers were turned off by a local change that is not committed. `compose.py` sets the pictures side by side.
