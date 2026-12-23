# Entering one whole pile in the RebarX window: what slows it

The owner asked for easy entry on 2026-12-23 (#328 -7981282004). `report.md` counts the keys and clicks for case 01's pile
(PR #1710) from an empty project, at main c8050c96, and ranks the faults by cost. `runs/` holds the runs' logs.

| Fault | Issue |
|---|---|
| Cage shows only the first pile type | #1299 |
| A list cell stores a wrong value with no message; a Cap typed before Pile caps is lost | #1718 |
| Nothing repeats the row above | #1719 |
| A whole row pasted from Excel is refused on Pile types and Cage | #1658 |
| The window does not say what is missing | #1591, #1464, #1438 |
| The notice promises Ctrl+Z, which does nothing | #1720 |
| Settings: Tab leaves the section, choices are typed in full | #1721 |
| The first type added from Cage loses the cursor | #1722 |
| Parties, revisions and references have no page | #1723 |

**To run it again:** copy `harness/` to `tools/entrywalk/` (its project paths start there; it is not committed there), build
it, and run it through `docs/platform/pages/2026-12-18-window-audit/hidden-run.ps1`, so no window opens on the user's desktop.
It is a test host, not Excel: section 1 of the report says how the two differ.
