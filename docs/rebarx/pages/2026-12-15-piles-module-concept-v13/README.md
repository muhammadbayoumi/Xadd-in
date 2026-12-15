# RebarX concept page, v13 (2026-12-15)

The owner's concept page for RebarX is the artifact "Piles module concept"
(https://claude.ai/artifact/9mKjkWyxTwosBxpHWAMGBL, slug `46f961dd-e409-4de5-80fc-ca4c72741fc3`, version
`1797366597-3e76`). Its plan is #310.

v13 is v12 with the owner's three answers on #508 (2026-12-15):

1. **Derived values.** «In the window only (Recommended)»: every derived column is marked "window only", and each typed
   column is marked "Excel".
2. **Excel tooltips.** «In the window, with a tooltip in Excel (Recommended)»: each description list has an "In Excel"
   strip under it, with the typed columns and the input message Excel shows on each. The tooltips are made from the same
   descriptions, and the builder checks them against Excel's limits for an input message (a 32-character title, a
   255-character message).
3. **The actions.** «Create, Recognize, Calculate (Recommended)»: Calculate is every page's main action, with Recognize
   beside it. Create is choosing Pile in «Choose element». Write schedule is gone.

v1 to v12 are copied unchanged, with their hashes pinned.

## Rebuild

    python -I docs/rebarx/pages/2026-12-15-piles-module-concept-v13/build.py . docs/rebarx/pages/2026-12-15-piles-module-concept-v13

## Adding a version

Never edit a published version file. A later version goes in a new dated folder with its own builder. That builder
copies every earlier version file unchanged and adds a row at the top of `VERSIONS` in the switcher.
