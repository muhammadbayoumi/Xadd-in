# RebarX concept page, v9 (2026-12-15)

The owner's concept page for RebarX is the artifact "Piles module concept"
(https://claude.ai/artifact/9mKjkWyxTwosBxpHWAMGBL, slug `46f961dd-e409-4de5-80fc-ca4c72741fc3`, version
`1797363777-7b61`). Its plan is #310.

v9 draws the owner's answers of 2026-12-15 on where each input is written, so that the user types as little as
possible (#310 issuecomment-7747486697). A value sits on the highest of four levels it fits:
1. the project;
2. the pile type;
3. the zones along the cage;
4. each pile.

A lower level writes only what differs. In the window, inherited values are grey with an arrow and derived ones are
italic.

What v9 shows:
- **Cover** is a project value in Settings, and a type overrides it on its Cage page. In the example every type is 75 mm,
  which `build.py` asserts.
- **Head and toe defaults** come from Settings: embedment, clear space below the cap top, toe setback, and the critical
  section. A type writes its cap depth and Ld, and P = Ld is derived.
- **Pile count** is counted from `RebarX_Piles` when the type has rows there. The example rows are partial, so the
  typed count that differs shows as a badge.
- **Different levels within a type** raise a warning on Checks, and the user splits the type by hand or accepts the
  proposed split. The example's B-01 toe is −15.50 to show it.
- **Still proposals, not decisions:** «From–To» derived from the zone lengths, as v1 already drew, and
  «Copy zones from…».

v1 to v8 are copied unchanged, with their hashes pinned.

## Rebuild

    python -I docs/rebarx/pages/2026-12-15-piles-module-concept-v9/build.py . docs/rebarx/pages/2026-12-15-piles-module-concept-v9

## Adding a version

Never edit a published version file. A later version goes in a new dated folder with its own builder. That builder
copies every earlier version file unchanged and adds a row at the top of `VERSIONS` in the switcher.
