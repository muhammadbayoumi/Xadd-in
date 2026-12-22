# #1378 part 2: the before and after pictures

These scripts take the PR's pictures of Pile types and Cage. They run in the gallery, the profile's harness for the
window, at the working size (1100 × 640) and at the window's minimum size (600 × 400), in both themes, at the display's
scale.

1. Export the code to picture into a scratch folder, for example `git archive <rev> | tar -x -C <scratch>/src`: main for
   "before", the PR's head for "after".
2. `python patch-gallery.py <scratch>/src` patches **that copy only**, never the repository. Its catalog keeps only
   RebarX's `data-pile-types` and `data-cage` states, and gives the data states both sizes.
3. `pwsh capture.ps1 -Source <scratch>/src -Out <scratch>/pics -Runner <repo>/docs/platform/pages/2026-12-18-window-audit/hidden-run.ps1`
   builds that copy's gallery and captures on a desktop of its own, so nothing shows on the owner's screen. The result
   is eight PNGs and the gallery's `capture.json`.

100 % and 200 % need a display at that scale (#172). A run on one machine draws its own scale only, and
`capture.json` records which.
