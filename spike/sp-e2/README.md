# SP-E2: Excel spike, part 2 (#130)

Spike code and raw results for issue #130. This branch never merges. The answers are recorded on #130
(`results/RECORD.md` is that comment); this folder holds what produced them. It reuses SP-E1's harness (#128,
branch `claude/stationx-excel-spike-1`, `spike/sp-e1`) under new names (`mbiSpikeE2.Connect`, its own CLSID), so the
two never collide.

## What is here

| Path | What it is |
|---|---|
| `src/SpE2Addin` | A plain COM add-in (no VSTO runtime), in-process on Excel's main thread like Xadd-in. `Harness.cs`: the automation object, the event log (Application events, each tagged with its thread, whether it was raised **inside** the driver's step call or **after** it returned, and whether the spike's own write `Probe.Run` was on the managed stack), and the step protocol. `Suites.cs`, `Suites2.cs`: the questions. `Bg.cs`: a call from a background STA thread in Excel's process through a real COM proxy, with its own logging `IOleMessageFilter`. `Visible.cs`: the visible run's helpers. |
| `src/SpE2Driver` | The driver. It starts its **own** Excel instance (never attaches to a running one), connects the add-in there through `COMAddIns`, runs each suite step by step (`Begin`, then `Step(i)`, 300 ms with Excel's message loop free, `After()`, then `Finish`), closes only the workbooks the spike made and quits that instance. Its own logging message filter measures question 7 from outside the process. |
| `register.ps1`, `unregister.ps1`, `traces.ps1`, `remove-recent.ps1` | As in SP-E1: per-user registration with `LoadBehavior` 0, removal with every trace Excel leaves, and removal of "recent" shortcuts into `out`. |
| `results/` | The raw records of the hidden run (`q1.md` ... `x6.md`), the driver logs, the Excel facts, and `RECORD.md`. |

## How it was run (hidden)

1. `dotnet build -c Release` in `src/SpE2Addin` and `src/SpE2Driver`.
2. In a real terminal (a sandboxed shell's registry writes do not reach Windows): `register.ps1`.
3. `SpE2Driver.exe hidden <out> all` (questions 4, 1, 3, 6, 7, 9, 10, 11, 12, 15, 16, SP-X3, SP-X6). The instance is
   never made visible; nothing is typed or clicked.
4. `unregister.ps1`, `remove-recent.ps1`, and `out` deleted.

## The visible run (run 2026-12-16 with the owner's go-ahead; `q1b` is a second pass for Find and Replace, filter, resize handle and Data > Sort)

    register.ps1
    src\SpE2Driver\bin\Release\SpE2Driver.exe visible <out> all      (or q1 / q7 / q15)
    unregister.ps1 ; remove-recent.ps1

It makes the spike's own Excel visible (placed inside the work area, not maximized) and sends real keyboard and
mouse input with `SendInput`. Input is sent only while a window of the spike's own Excel process is in front (its
main window or one of its own dialogs); every click and drag point is checked to lie on that process's window
first; the run stops at once (AbortException) when the focus leaves Excel. Do not touch the keyboard or mouse while
it runs (about 3 minutes). It writes `visible.md` (one row per action: events, table state after).

- **Q1 / SP-X3, real UI** (table tblA, 10 rows, list validation on Kind): typing + Enter; Ctrl+Enter into B3:B5;
  Delete on C2,C4,D6; typing in the row just below the table (auto-expand, validation on the new row); Ctrl+C / Ctrl+V
  into the row below (paste that extends); Ctrl+X / Ctrl+V; a mouse drag of B4 by its border; Find and Replace
  (Ctrl+H, Alt+A, Enter, Escape); the validation drop-down (Alt+Down); table row insert and delete (Shift+Space,
  Ctrl+Shift+= / Ctrl+-); row-header right-click, Delete and Insert; header sort (Alt+Down, S); Data > Sort (key
  tips Alt A S S, Enter); filter off and on (Ctrl+Shift+L); a mouse drag of the resize handle; header rename by
  typing; Ctrl+Z.
- **Q7 / SP-S9, edit mode**: B3 put in edit mode (F2, then "9"), then a write to B2 from a WinForms timer tick, from a
  click on the spike's modeless window's button, from a background STA thread in Excel's process (with and without
  retry in its message filter), and from the driver outside the process (with and without retry). Each records the
  HRESULT, how long the call took, `Application.Ready`, and every `RetryRejectedCall` the filters saw. Escape leaves
  edit mode without committing.
- **Q15, the save prompt**: a dirty workbook with a held reference and a workbook-level subscription; Ctrl+W; the
  driver waits for the prompt window of Excel's process, records the events raised before it, presses Escape
  (Cancel) and checks the held reference and its events.

## Not run

- Question 5 (co-authoring): needs a Microsoft 365 account and a second signed-in session.
- 32-bit Excel: only a 64-bit Excel is installed on this machine.
