# RebarX: data entry study (#1291, 2026-12-21)

The owner asked for three things in RebarX's data entry: the zone, spiral and ring tables on one page, fewer inputs through lists and data validation, and a professional split of Settings with a reference. Artifact: https://claude.ai/artifact/KpVeCPojymhPQcFHfJeSx9

The page puts four questions, recommended option first:

- Q1, the one page: A (recommended) Cage for one pile type at a time, its three zone tables one under the other, Type and No. filled by the page (concept v26; #1289 gap 2); B today's all-types page; C A plus one Excel sheet holding the three tables side by side.
- Q2, Excel's list style: Stop (recommended, the owner's «يضطر الاختيار») or Warning (design 4.2.3). The core's checks stay the guard either way, because Excel skips validation on copy and fill.
- Q3, the Bar column: a project list of bar sizes in Settings, starting at BS 4449's preferred sizes (recommended), or today's number range.
- Q4, Settings: A (recommended) by who decides (design and code, the engineer's; detailing and fabrication, the detailer's; drawing sheet), after ACI 315R-18's Part A and Part B; B the owner's three words; C today's four sections.

The validation table covers every column of the seven tables (52), with its list source or range, today's and the proposed Excel rule, the window's, and the core's check.

Rebuild from this folder: `python -I build.py <repo> index.html`. `build.py` reads every table, column, header, unit, option, range, rule id and severity from the code (RebarXTables.cs, RebarXSettings.cs, Inputs.cs, PileScheduleBuilder.cs, Issues.cs) and the example type P1 from concept v26. It stops if the proposal names a column the code does not hold or leaves one out. The page checks on load that no cell in its mock-ups is cut (`checkLayout()`).
