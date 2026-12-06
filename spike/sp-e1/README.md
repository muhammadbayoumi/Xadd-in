# SP-E1: Excel spike, part 1 (#128)

Spike code and raw results for issue #128. This branch never merges. The answers are recorded on #128; this
folder holds what produced them.

## What is here

| Path | What it is |
|---|---|
| `src/SpE1Addin` | A plain COM add-in (no VSTO runtime), in-process on Excel's main thread like Xadd-in, early-bound through the same embedded interop types. It holds the question 2 harness (`Harness.cs`: operations `Ops`, a ribbon button, a modeless window, a SheetChange handler with a 150 ms debounce) and the other questions (`Suites.cs`: `q8`, `x5`, `q14`, `x2`, `q11`, `q11quick`, `q11visible`). |
| `src/SpE1Driver` | The driver. It starts its **own** Excel instance (never attaches to a running one), connects the add-in there through `COMAddIns`, runs the questions, closes only the workbooks the spike made and quits that instance only when no workbook is left in it. |
| `register.ps1`, `unregister.ps1`, `traces.ps1` | Registers the add-in for the current user with `LoadBehavior` 0 (Excel never loads it on its own), and removes it again with every key or value Excel wrote under its name. |
| `remove-recent.ps1` | Removes the "recent" shortcuts Windows and Office add when the spike reopens its own test workbooks (only shortcuts pointing into `out`). |
| `inspect-machine.ps1`, `explore-undo.ps1` | Read-only machine inspection, and the first feasibility probe (can a hidden instance make and undo an edit). |
| `results/` | The final runs: `q2-hidden.md`, `q2-visible.md` (with every trial's state after each undo in `q2-trials-*.jsonl`), `q8.md`, `x5.md`, `q14.md`, `x2.md`, `q11.md` (hidden), `q11visible.md`, and the Excel facts of each run. |

## How it was run

1. `dotnet build -c Release` for both projects.
2. In a real terminal (a sandboxed shell's registry writes do not reach Windows): `register.ps1`.
3. `SpE1Driver.exe hidden <out> all` (questions 8, 14, the rewrite cost, SP-X2, SP-X5, and question 2 without
   keyboard), then, only with the owner's go-ahead because it types and clicks in a visible window,
   `SpE1Driver.exe visible <out> all` (question 2 with real typing, a real ribbon click and a real click in the
   modeless window, then the rewrite cost with Excel visible).
4. `unregister.ps1`, `remove-recent.ps1`, and the test workbooks in `out/work` deleted.

The visible run sends input only while Excel's own window is in front, checks the point under the cursor
before each click, and stops the whole run if the focus leaves Excel.

## One thing learned on the way

Calls from another process into an object the add-in exposes (`COMAddIn.Object`) arrive on an RPC thread in
the MTA, not on Excel's main thread. Code run there reaches Excel through cross-apartment calls, and a WinForms
timer or window created there never gets messages. The harness therefore sends every driver call to Excel's
main thread (`Harness.OnMain`); question 2's context `X` measures the RPC-thread path on purpose. A first pass of
the suites that ran on the RPC thread gave the same answers and other timings; it is not kept here.

## The machine

Excel 16.0, build 20625 (file version 16.0.20625.20142), 64-bit, current channel, culture en-GB. Only a 64-bit
Excel is installed and this install type cannot hold 32-bit and 64-bit side by side, so 32-bit is not measured.
Besides the spike's add-in, which the driver connects itself, two add-ins load at start in every new instance:
Xadd-in's own Debug build and a development-tools adaptor; the control trials (no operation) show they leave
Excel's undo list alone. The default printer is a virtual PDF printer.
