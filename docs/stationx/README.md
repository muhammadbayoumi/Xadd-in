# StationX: the design and its sources

The detailed design of Xadd-in's module system, its window shell and StationX phase 1, with the evidence it rests on.
These files are references. The work itself is recorded in the milestone "StationX phase 1" and its issues.

## What each file is

| File | Short name | Holds |
|---|---|---|
| `STATIONX-DESIGN.md` | design | The single detailed design (2026-12-03). Start here: its section 0 explains every id it uses. |
| `design-after-26-december.md` | | What the decisions of 25 and 26 December 2026 replaced in the design. Read it with the design; it wins where they disagree. |
| `STATIONX-DECISIONS.md` | R1-R15 | The owner's rulings of 2026-12-01 and answers of 2026-12-03. They bind everything below. |
| `design-module-system.md` | MS | The module contract, packaging, loading, the Module tab, safety, access and exits, in long form. |
| `design-shell.md` | SH | The window shell and its interface intake, in long form. |
| `design-stationx.md` | SX | StationX's tables, data flow, core signatures, checks, result sheets and tests, in long form. |
| `critique.md` | CR | The independent critique of MS, SH and SX, with its kill list. |
| `facts-host.md`, `facts-ui-build.md`, `facts-excel.md`, `facts-geometry.md`, `harness-study.md` | facts | The evidence the designs cite. |

## How code and issues cite them

- "design 4.5" or "§4.4.4" is that section of `STATIONX-DESIGN.md`.
- "MS 4.2", "SH 7.6" and "SX 4.3.8" are sections of the three long-form designs.
- "facts-geometry 1.6" is section 1.6 of `facts-geometry.md`; the other facts files are cited the same way.
- R1 to R15 are the owner's rulings in `STATIONX-DECISIONS.md`; D-M, D-S, D-X and D-P ids are the design's questions
  (its section 6).

## What moved to the record

On 2026-12-05 the plan (the design's section 5), the questions with their answers (section 6) and the risks and spikes
(section 7) moved to the milestone "StationX phase 1": one issue per item, per question and per surface study. Those
three sections are kept as written and are not updated. Where an issue disagrees with them, the issue wins.

## The vector generator

The Python generator that produced `tests/StationX.Core.Tests/vectors/` is in [`tools/stationx/`](../../tools/stationx/),
with the checks of the vectors and its tests; its README says how to regenerate and check them. Where these files
name `out/stationx-design/geometry/` or a script under `geometry/`, it is that folder. The two samples' workbooks stay
outside the repository: the generator reads them from a folder named on its command line.

## What stays outside the repository

Paths under `out/` in these files name study material kept outside the repository:

- `out/stationx-design/spike-jit/` and `spike-jit2/`: the spikes behind the module system's loading rules.
  `out/stationx-design/harness-capture-test/`: the capture test behind the harness study. The files that cite them quote
  their results.
- `out/stationx-concept/`, `out/geometry-app-study/`, `out/oxygen-design/`, `out/design-reference-drafts/` and
  `out/LayoutSidebar/`: earlier studies, cited as sources.

Paths that start with `C:/Users/` name the study's inputs as they were read on the owner's machine, among them the two
bridges' workbooks.
