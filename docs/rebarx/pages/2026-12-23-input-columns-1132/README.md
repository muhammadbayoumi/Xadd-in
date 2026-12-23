# #1132's 18 inputs in Settings, Pile types and Piles

- `grades-before-after.png`: main at `2b7816ce` on the left, #1908 as a release on the right. A new project's
  laps, and the two grades at the end of Design and code.
- `developer-build.png`: #1908 as a Developer build, which also shows the 16 inputs no output reads yet. Pile types' two new
  columns, CSL tube count and Test pile, are to the right of the picture's edge.

Both are cut from the gallery's states `clay-light-settings-new-project`, `-settings-grades`, `-settings-end`,
`-pile-types` and `-piles` (`tools/gallery/RebarXScenarios.cs`), captured on a hidden desktop at 150 %. `compose.py` makes
them: `python compose.py <main's captures> <the release's> <the Developer build's>`. The first two states are new in #1908;
for main's side its scenarios were put on main, with Stagger of the laps in a bundle as the row scrolled to.
