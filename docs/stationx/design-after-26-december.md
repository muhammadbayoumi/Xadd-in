# What the decisions of 25 and 26 December replaced in StationX's design

Written 2 January 2027, against `main` at `0ad7fc583`. Read it before any section of
[the design](STATIONX-DESIGN.md) about the file, the window or the assemblies. Where the two disagree, this page wins.
The design itself is kept as written.

## The decisions

| Decision | Said for | Where |
|---|---|---|
| A project is an `.xlsx` file that the product reads and writes without Excel. Changes move when the user switches between the window and Excel, not live. | RebarX; StationX since 2 January 2027 | [#1955](https://github.com/muhammadbayoumi/Xadd-in/pull/1955) |
| Products never share a file. A new project always makes a new workbook, even when the open one is empty. | RebarX and StationX | [#1956](https://github.com/muhammadbayoumi/Xadd-in/issues/1956), StationX's half in [#1961](https://github.com/muhammadbayoumi/Xadd-in/issues/1961) |
| The window is a web window, one for every product. | the platform | [#1956](https://github.com/muhammadbayoumi/Xadd-in/issues/1956), [#1969](https://github.com/muhammadbayoumi/Xadd-in/issues/1969) |
| Core, project file, host adapter and interface are separate, and products share no code. | every project | [CLAUDE.md](../../CLAUDE.md) |
| The old window goes now. | the platform | [#3210](https://github.com/muhammadbayoumi/Xadd-in/issues/3210) |

**R2 is replaced for StationX too.** It was the owner's condition that the window writes each edit to its table at once
and keeps no copy. Asked on 2 January 2027 "When should edits in StationX's window reach the Excel tables?", with the
choices "On switching" and "At every edit", they answered "On switching". So the first row above holds for StationX.

## Replaced

| The design | Now |
|---|---|
| R1, D-X1, 4.2.1: the inputs sit in the user's own workbook | Each project has its own `.xlsx`. The tables in it are still the inputs, and mailing the file still mails the project. |
| D-X8, 4.2.7: creating a project in the open workbook | Always a new workbook: `ProjectFormat` and `TableCreationPlan` in `platform/mbi.project.core` |
| R2, 3.6.4, 3.6.6, 4.3, D-S3, D-S4, D-S5: live writes, waiting edits, watching for manual edits | The open project is held in memory. Manual edits are read and joined when the user comes back: `OpenProject`, `ProjectJoin`, `SaveJoin`, `RecoveryCopy`. |
| 2.6.6, 4.2.6, D-M6: the version gate and migrations (task **1b-4**) | The shared file part reads the version and refuses to save over a newer one: `ProjectFileReader`, `ProjectFileStore`. StationX has only version 1. The step that upgrades an older file is built once, in the shared part, when a product first changes its columns. |
| 3.6.9, 4.4.4 `ResultGrids`, and 4.6's stamp and rewriting (task **1c-2**) | `ResultSheet`, `PrintedSheet` and `ResultStamp` in `platform/mbi.project.core` |
| Section 3: the WinForms shell, one window for each workbook (D-S1), its DPI, theming and drawing host | The web window: `platform/mbi.window.core`, `mbi.window.web` and `mbi.window.pages` |
| 4.1: `mbi.stationx.ui` holds the pages and the Excel work | Two assemblies: `mbi.stationx.project` (the tables and `IProduct`) and `mbi.stationx.pages` (pages as data). Each gets its row in `DependencyRuleTests.cs` in the PR that adds it. |
| 4.2.2, 4.2.6: T1 is `StationX_Project`, one row for each setting, with a `Table layout version` row | T1 is `StationX_Settings`, one row with a typed column for each setting, as RebarX's. The file's own mark holds the version. Settled by the sessions on 2 January 2027 ([#1961](https://github.com/muhammadbayoumi/Xadd-in/issues/1961)); no StationX file existed. |
| 4.4.5: every output needs `Calculation` | An Error blocks the output it names, and nothing else. `Calculation` and `Editing` were for the version row; the shared part's read-only state does their work. |

So **1b-4 and 1c-2 are not built.** 1c-1, the calculation itself, needs neither.

## Stays

- R3 to R15. For R3, what the Report and Points sheets contain stays; only the code that writes them is shared.
- 4.1's two frames, the content of the eight tables (4.2.2; T1's shape is above), types and choices (4.2.3), and everything visible (4.2.5).
- The calculation and what an Error blocks (4.4, 4.4.5), the checks and their fixes (4.5), the vectors and golden
  projects (4.8).
- LandXML (4.7): the core reads text that it is given. Opening the file belongs to the host.
- The core references the base library only.

## Built already, and moves later

The core has its own table finder and cell rules (`TableLocator`, `ValueRules`). The shared `TableReading` and
`TableFindings` now do the same work. They are joined when `mbi.stationx.project` is built, not before. Three things
StationX's finder does better move into the shared part then:
- it offers to rename a header that is nearly right;
- it names a copied table;
- it offers the number for a text such as "12,5".

The core's warning that a formula's value may be out of date (C-05) has no match in the shared part. That step moves it
or drops it on purpose.

## The order that follows

1. What an Error blocks ([#3230](https://github.com/muhammadbayoumi/Xadd-in/issues/3230)).
2. `mbi.stationx.project`: its tables ([#3255](https://github.com/muhammadbayoumi/Xadd-in/issues/3255)), then the product ([#3256](https://github.com/muhammadbayoumi/Xadd-in/issues/3256)).
3. The road axis, from typed input ([#3231](https://github.com/muhammadbayoumi/Xadd-in/issues/3231)).
4. The start screen, one for every product ([#3248](https://github.com/muhammadbayoumi/Xadd-in/issues/3248)). The owner chose a start page for StationX on 2 January 2027 (#3228).
5. The alignment's screen. In that step the core's readers and its layout leave the core.
6. The other screens, one finished and merged at a time.
