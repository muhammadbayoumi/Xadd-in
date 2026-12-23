# The tables' selection, signs and current-row mark (#1887, part 1)

Close-ups of RebarX's pages in the four themes, main (1d104e08) beside the branch (106ad587). Taken at 125 %.

- `shots/close-piles.png`: one cell selected on Piles, with an error under it and a warning under that.
- `shots/close-pile-types.png`: a range selected on Pile types.
- `shots/close-cage.png`: one cell selected on Cage.

`before-after.sh` takes the pictures in a clone of the repository, never in a worktree in use: it patches the gallery and
one line of `TableEditor.cs`, as the capture desktop gives no window the keyboard's focus, and undoes both. It expects `SD`
to name a folder with the clone in `card-wt` and these files in `s1887`. The error and the warning are put there by the
patch, not found by RebarX.
