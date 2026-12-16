# RebarX concept page, v3 (2026-12-15)

The owner's concept page for RebarX is the artifact "Piles module concept"
(https://claude.ai/artifact/9mKjkWyxTwosBxpHWAMGBL, slug `46f961dd-e409-4de5-80fc-ca4c72741fc3`, version
`1797359327-679f`). Its plan is #310.

**The owner's rule for this page: no version is ever deleted.** The page is a switcher (`index.html`) with one file
for each version:

| Version | File | What it shows |
|---|---|---|
| v3, 2026-12-15 (opens by default) | `v3.html` | v2 after the owner's review of the input page and the design system (findings #310 -7745305494). The zone tables are the shell's TableEditor on a native `DataGridView`, and the fields are its Field in D16's one field shell (`docs/stationx/design-shell.md`). An issue is shown on its cell. The issue rows are corrected to rows 5 and 4: v2 wrote rows 4 and 3, but sheet rows count from 1 with the header on row 1. The window is drawn in Oxygen's two looks, Clay and Mint, light and dark, side by side, with a switch that redraws every section. The type is Segoe UI (D9). W-S5's sizes are labelled as Fluent's sizes, not its colours. |
| v2, 2026-12-15 | `v2.html` | Unchanged from `../2026-12-15-piles-module-concept-v2/v2.html`. |
| v1, 2026-12-07 | `v1.html` | Unchanged; the same bytes as the artifact's version `1796671027-b97e`. |

## Rebuild

The builder needs an Oxygen checkout at its pin, `15f501f371e389c3b7e992dd75186c57eac42cf1`:

    git clone https://github.com/muhammadbayoumi/oxygen <oxygen> && git -C <oxygen> checkout 15f501f371e389c3b7e992dd75186c57eac42cf1
    python -I docs/rebarx/pages/2026-12-15-piles-module-concept-v3/build.py . <oxygen> docs/rebarx/pages/2026-12-15-piles-module-concept-v3

It stops in any of these cases:

- v1 or v2 has changed (their hashes are pinned);
- Oxygen is not at the pin;
- a value the page shows no longer matches its source. The checked values are:
  - the two looks' colours (`dist/packs/{clay,supabase}.{light,dark}.tokens.json`);
  - the parts of TableEditor and Field (`design-shell.md`);
  - the six tables and their headers (`RebarXTables.cs`);
  - the window's sizes (`WindowSizes.cs`);
  - P1 from `tools/rebarx/pile_model.py`;
  - the issue rows (`PileInput.cs`, `SheetRow`).

## Adding a version

Never edit a published version file. A later version goes in a new dated folder beside this one, with its own builder.
That builder copies every earlier version file unchanged, adds the new file, and adds a row at the top of `VERSIONS`
in the switcher. Then the switcher and the new file are published to the same artifact.
