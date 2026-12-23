# The grid's surface beside concept v26 (#1698, PR 1)

`shots/` holds one picture a page: v26's tables, then the window's in Clay and in Mint; light on the left, dark on the
right. v26 has no Pile caps page and no record view, so `pile-caps` and `settings` show the window alone. The dashed lines
and the numbered dots are the gallery's markers. The window was drawn at 190ba07b.

To make them again, from the repository's root:

1. Apply `../2026-12-22-grid-look/task3/capture_patch.py .`, and add `("mint-light", PackRegistry.SupabaseLight)` and
   `("mint-dark", PackRegistry.SupabaseDark)` to the packs in `tools/gallery/RebarXScenarios.cs`. Neither is ever committed.
2. Build `tools/gallery` in Release, and run `capture.ps1 -Out <folder>` beside a `states.txt` of one pack, once per pack,
   into `<captures>/clay/out` and `<captures>/mint/out`.
3. Run `capture_v26.py <v26.html> <captures>/v26-light` with `SCHEME=light`, and the same for dark.
4. `python compose.py <captures> shots`.
