# RebarX concept page, v10 (2026-12-15)

The owner's concept page for RebarX is the artifact "Piles module concept"
(https://claude.ai/artifact/9mKjkWyxTwosBxpHWAMGBL, slug `46f961dd-e409-4de5-80fc-ca4c72741fc3`, version
`1797364528-1fff`). Its plan is #310.

v10 is v9 with the owner's name for the project page, chosen on 2026-12-15 after comparing what well-known programs use
(#310):

| Program | Name |
|---|---|
| Revit | Reinforcement Settings, and Rebar Cover Settings |
| Tekla | Reinforcement settings |
| SDS2 | Job Settings |
| RebarCAD | Configuration Centre |
| ETABS and SAP2000 (CSI) | Preferences for global defaults, and Overwrites for each member |

The owner chose **Preferences**.
- The page and its table follow it: `RebarX_Preferences`.
- The code keeps `RebarX_Settings` until R1's rename is built, together with the cover and pile-count changes.

v1 to v9 are copied unchanged, with their hashes pinned.

## Rebuild

    python -I docs/rebarx/pages/2026-12-15-piles-module-concept-v10/build.py . docs/rebarx/pages/2026-12-15-piles-module-concept-v10

## Adding a version

Never edit a published version file. A later version goes in a new dated folder with its own builder. That builder
copies every earlier version file unchanged and adds a row at the top of `VERSIONS` in the switcher.
