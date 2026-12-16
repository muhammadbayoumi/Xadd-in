## SP-E2 record: answers, hidden part (2026-12-16)

**Short answers.** `SheetChange` is raised **synchronously inside** a `Value2` write, on Excel's main thread, with the writer's own frame on the stack; `EnableEvents = False` silences it completely and nothing is replayed later. But several manual changes raise **no** SheetChange at all (sort, filter, `ListRows.Add` at the end, renames, sheet move, undo of a sort or of an added row), and the ribbon's own commands raise it **after** the call returns. A busy Excel refuses a call with **0x800AC472 returned as the call's result**: no `RPC_E_CALL_REJECTED`, and `IMessageFilter.RetryRejectedCall` never sees it. `Application.OnUndo` from the add-in **does** work, with an Excel 4 macro as the procedure and no VBA trust.

Evidence: code and raw results on the never-merging branch [`claude/stationx-excel-spike-2`](https://github.com/muhammadbayoumi/Xadd-in/tree/claude/stationx-excel-spike-2/spike/sp-e2) (folder `spike/sp-e2`, SP-E1's harness under new names). Raw file per question in [`results/`](https://github.com/muhammadbayoumi/Xadd-in/tree/claude/stationx-excel-spike-2/spike/sp-e2/results).

**Excel measured:** Excel 16.0 build 20527, **64-bit**, culture en-US, decimal ".", hidden instance started by the spike (never the owner's), `AutomationSecurity` Low (as for every automation-started Excel). Xadd-in's own build and a development-tools adaptor load in every new instance as before. **32-bit: not measured** (only 64-bit Excel is installed). **The sections above used no keyboard, mouse or visible window**; the UI-driven halves are in "Visible run (2026-12-16)" below.

**How:** a plain COM add-in in-process on Excel's main thread. Every Application event is logged with its thread, whether it was raised **inside** the driver's step call or **after** the call returned (300 ms with Excel's message loop free), and whether the spike's own write (`Probe.Run`, which sets a flag around the assignment) was on the managed stack.

---

### Question 4: `EnableEvents` and when `SheetChange` arrives — [q4.md](https://github.com/muhammadbayoumi/Xadd-in/blob/claude/stationx-excel-spike-2/spike/sp-e2/results/q4.md)

- **Synchronous.** Every write (one cell, the same value again, a 3x2 block, the whole body, a formula, `ClearContents`) raised SheetChange **during** the assignment, on the main thread, flag set, the writing frame on the stack (stack depth 26 inside the handler vs 15 at the write). The own-write guard that consumes the event inside the write holds.
- **A block write is one event**, Target = the whole block (`B2:C4`, 6 cells; `A2:D6`, 20 cells). A write to a two-area range `B2,B4` is one event with `Areas.Count` 2.
- **Rewriting the same value still raises SheetChange.**
- **`EnableEvents = False` stops it completely**, for a cell and a block. Nothing is raised when events are turned on again, in the same call or the next one: the change is lost to the handler.
- A write from a background STA thread in Excel's process (through a COM proxy) raises SheetChange on the main thread **after** the caller's call is served, not inside the background call.

### Question 1, the COM half — [q1.md](https://github.com/muhammadbayoumi/Xadd-in/blob/claude/stationx-excel-spike-2/spike/sp-e2/results/q1.md)

Table tblA (10 rows) on S1. One line per change: events (Target, Areas, cells). **The UI-driven versions are the visible run's.**

| Change | SheetChange |
|---|---|
| `ListRows.Add()` at the end | **none** |
| `ListRows.Add(3)` inside | 1, the new row `A4:D4` |
| `ListRows(2).Delete` | 1, `A3:D3` (the row's old address) |
| `ListObject.Sort` + Apply | **none** |
| `Range.Sort` on the body | 1, Target **`B1`** (the header cell of the key column, not the sorted cells) |
| AutoFilter on, `ShowAllData`, `ShowAutoFilter` off/on | **none** |
| `ListObject.Resize` larger / smaller | 1, the whole new table range (`A1:D13`, 52 cells) |
| header rename by `Value2` | 1, `D1` |
| `ListObject.Name` change | **none** |
| `Worksheet.Name` change, sheet `Move` | **none** |
| `Range.Replace` | **one event per replaced cell** (7 events, one cell each) |
| `FillDown`, `ClearContents` | 1, the range |
| `Cut Destination` | 2: the source, then the destination |
| `Copy Destination`, `PasteSpecial` values | 1, the destination |
| sheet row `Insert` / `Delete` through the table | 1, the whole row `5:5` (16,384 cells) |
| `Range(A3:D3).Delete` shift up | 1, `A3:D3` |
| `ListColumns.Add` | 2: `E1:E11`, then `E1` (the header written) |
| `ListColumns(5).Delete` | 1, `E1:E11` |
| `Value2` write in the row just below the table | 1 per cell, **and the table grows by that row** |
| `ExecuteMso` SortAscending / SortDescending, `Filter` on/off | **none** |
| `ExecuteMso Undo` of a sort, of a `ListRows.Add` | **none** |
| `ExecuteMso` ClearContents, FillDown, ClearContents on `C2,C4` | 1, raised **after** the call returned (Areas 2 for the two-area one) |
| `ExecuteMso Undo` of a ClearContents | 1, inside |
| `ExecuteMso` TableRowsInsertAbove / TableRowsDelete | 1, the table row `A4:D4` |
| `ExecuteMso` SheetRowsInsert / SheetRowsDelete | 1, the whole row `4:4` |

### Question 3: `Application.OnUndo` from the add-in — [q3.md](https://github.com/muhammadbayoumi/Xadd-in/blob/claude/stationx-excel-spike-2/spike/sp-e2/results/q3.md)

- **VBA is not trusted here:** `wb.VBProject` gave 0x800A03EC "Programmatic access to Visual Basic Project is not trusted"; `AccessVBOM` is absent. Trust Center was not changed, so the VBA stub path was **not run**.
- **No VBA, a macro name that does not exist:** `OnUndo` returns with no error. After an add-in `Value2` write (Undo disabled), `OnUndo` **enables Undo with one entry**; undoing it does nothing visible and raises no error.
- **An Excel 4 macro sheet** (made through the object model, no VBProject access needed; a command name `SpE2UndoXlm` = `=FORMULA("undone",Q3!$H$1)`): `Application.Run` runs it. Then a ribbon edit, an add-in `Value2` write, `OnUndo("SP-E2 edit","SpE2UndoXlm")`: **Undo is enabled, and Undo runs the macro** (H1 becomes "undone", SheetChange raised inside the Undo).
- **`OnUndo` replaces the whole list with its one entry:** after a ribbon edit with no write between, `OnUndo` left 1 undo (the macro), not 2; the edit's own entry was gone.
- So the user can meet one Undo for a window edit, with an XLM command macro as the undo procedure, no Trust Center change. Not measured: whether XLM macros are blocked under other Trust Center settings ("Excel 4.0 macros" off), and what the macro sheet means for a saved file (an .xlsx cannot hold it; a hidden macro sheet in the user's workbook is a design question).

### Question 6: Protected View — [q6.md](https://github.com/muhammadbayoumi/Xadd-in/blob/claude/stationx-excel-spike-2/spike/sp-e2/results/q6.md)

- A copy marked ZoneId=3 opened with `ProtectedViewWindows.Open` (raises ProtectedViewWindowOpen, then ProtectedViewWindowActivate).
- **Table values can be read** through `ProtectedViewWindow.Workbook`: ListObjects, `Comment`, `DataBodyRange.Value2`, `Worksheet.CustomProperties`. `ReadOnly` is True; a `Value2` write fails with 0x800A03EC "Permissions to this workbook are restricted".
- **While it is the only window: `ActiveWorkbook` is null**, `ActiveWindow` null, `ActiveSheet` null, `Workbooks.Count` 0; `ActiveProtectedViewWindow` is the window. Same after `Activate()`.
- **`Edit()` (Enable Editing's path):** ProtectedViewWindowBeforeEdit, WorkbookOpen, ProtectedViewWindowBeforeClose (reason `xlProtectedViewCloseEdit`), WorkbookActivate, WindowActivate; it returns the Workbook, which is now `ActiveWorkbook`.
- `Workbooks.Open` of the same marked file from code opens it normally (not in Protected View). `ProtectedViewWindow.Close()` raises BeforeClose (reason Normal), then Deactivate.

### Question 7 + SP-S9, hidden part — [q7.md](https://github.com/muhammadbayoumi/Xadd-in/blob/claude/stationx-excel-spike-2/spike/sp-e2/results/q7.md)

"Busy" = Excel's main thread in `CalculateFull` (5,700 volatile formulas, about 2.5 s), or asleep in an add-in call. Writes from a background STA thread in Excel's process through a real proxy (own logging message filter), and from the driver outside the process (own logging filter); each with retry and with no retry.

- **The refusal is 0x800AC472, returned as the call's result.** `RetryRejectedCall` was **never** called in any trial (28 in this run), in process or out, retry or not. So a retrying `IMessageFilter` does not help; the retry has to be the caller's own code. No `RPC_E_CALL_REJECTED` was seen.
- **When it happens:** during a calculation started from Excel's message loop (a timer tick, as a user's recalculation is), Excel serves incoming calls while it calculates. A `Value2` write then fails at once (0x800AC472, about 0.5 s after the call) in 5 of 6 driver trials and in 3 of 6 background trials; the others waited and were accepted after the calculation. A read of `Application.Ready` during the calculation is **accepted and returns False**.
- When the calculation runs **inside** an add-in call, or the main thread sleeps, calls are not served: they wait (up to the whole busy time) and are then accepted. Never refused.
- **The main thread is not safe either:** the add-in's own main-thread write, run while a timer-started calculation was still going (re-entered through Excel's message pumping), failed with 0x800AC472.
- `Application.Ready` is readable: True when idle and inside a SheetChange handler, False during a calculation.
- Edit mode (F2) needs a visible window: **the visible run's**.

### Question 9: separators — [q9.md](https://github.com/muhammadbayoumi/Xadd-in/blob/claude/stationx-excel-spike-2/spike/sp-e2/results/q9.md)

Excel's own separators set to decimal "," and thousands "." (`UseSystemSeparators` False), restored after; a comma-decimal Windows locale was not set (a system setting).

- **Doubles round-trip bit for bit with either setting** (0.1, 12.5, 1e-9, 123456789.123456, `Double.MaxValue`, 1/3, 3000000.123456789), cell by cell and as a block. **-0.0 comes back as +0**, as in SP-E1. `.Text` follows the separators (`0,100000`).
- **A `Value2` string is parsed with en-US rules whatever Excel's separators are:** "12.5" becomes 12.5, "12,5" stays text, "1,234.5" becomes 1234.5, "1.234,5" stays text, "1,234" becomes 1234, "0,1" stays text. (What a user's paste of "12,5" becomes is the visible run's.)

### Question 10: the hashing cost — [q10.md](https://github.com/muhammadbayoumi/Xadd-in/blob/claude/stationx-excel-spike-2/spike/sp-e2/results/q10.md)

2,000 x 10 table, median of 20: `Value2` read (header + body) **5.5 ms**, canonical serialization 2.6 ms (190 KB), **SHA-256 0.16 ms**, FNV-1a 64 0.6 ms; all together **13.7 ms** (range 5.7-36.9). SHA-256 costs nothing next to the read; a cheaper hash buys nothing.

### Question 11: the handler's cost — [q11.md](https://github.com/muhammadbayoumi/Xadd-in/blob/claude/stationx-excel-spike-2/spike/sp-e2/results/q11.md)

Medians of 100 single-cell writes, µs inside the handler. With no keyed table the handler costs about 1 µs.

| Keyed tables | intersect-all (SP-E1's way) | same-sheet lookup, then Intersect | locate by name each event |
|---|---|---|---|
| 1 | 478 | 519 | 709 |
| 8 | **4,340** | 472 | 1,660 |
| 20 | **12,029** | 569 | 3,519 |

**`Application.Intersect` with a range on another sheet throws** (7 exceptions per event with 8 tables, 19 with 20), which is most of that cost. Look the sheet up first (`Sh` name to its tables); then the handler costs about 0.5 ms whatever the table count. A full re-read of 8 tables x 200 rows x 10 columns: **6.3 ms** with cached ListObjects, 8.8 ms locating them by name. (Write times include Xadd-in's own handlers, which load in this instance; they vary 0.5-4 ms and are noise here.)

### Question 12 + SP-X1: copies and file formats — [q12.md](https://github.com/muhammadbayoumi/Xadd-in/blob/claude/stationx-excel-spike-2/spike/sp-e2/results/q12.md)

| Case | Table names | `ListObject.Comment` | `Worksheet.CustomProperties` | Names |
|---|---|---|---|---|
| sheet copied inside the workbook | copy gets `tblA4` | **copied** | **lost on the copy** | sheet-scoped name copied with the sheet; the workbook name `spe2Keys` appears again **sheet-scoped on the copy**, pointing at `tblA4` |
| copied into a workbook that already has tblA, tblB | `tblA4` | copied | lost | `spe2Keys` arrives as a workbook name pointing at `tblA4` |
| both keyed sheets copied together into a new workbook | **names kept** (`tblA`, `tblB`) | copied | **lost** | all kept |
| both copied together into the workbook with tblA, tblB | `tblA5`, `tblB6` | copied | lost | sheet-scoped names copied |
| table renamed (`tblA` to `tblRenamed`) | | **kept** | kept (on the sheet) | `spe2Keys` follows to `tblRenamed[Key]` |
| SaveAs .xlsx, .xlsm, .xlsb, then reopened | kept | kept | **kept** | kept |
| SaveAs .xls, then reopened | kept | kept | kept | structured references become A1 (`=S_A!$A$2:$A$4`) |

So a table cannot be found by its name after a copy into a workbook that already has it, and custom properties never travel with a copied sheet; the comment does.

### Question 15, hidden part — [q15.md](https://github.com/muhammadbayoumi/Xadd-in/blob/claude/stationx-excel-spike-2/spike/sp-e2/results/q15.md)

- `WorkbookBeforeClose` fires on `Close()` with DisplayAlerts False and True; with `Cancel = True` the workbook stays open, `Close()` returns with no error, and **the held `Workbook` reference stays valid and its workbook-level events keep coming** (twice in a row). No prompt appeared in the hidden instance (none can be seen there).
- After a real close the held reference gives **0x800401A8** on use; unsubscribing from its events still works.
- A clean workbook closed with DisplayAlerts True: BeforeClose, then closed, no prompt.
- **After `Quit` with every reference released, Excel's process ended every time** (5 runs, 2.5-3.5 s).
- The save prompt and the user's Cancel there, and hours of use: the visible run's / not run.

### Question 16: manual calculation — [q16.md](https://github.com/muhammadbayoumi/Xadd-in/blob/claude/stationx-excel-spike-2/spike/sp-e2/results/q16.md)

- In manual mode, `Value2` of a calculated column cell **is stale** after its precedent changes (Total 60 with Qty 1000). `ListObject.Range.Calculate` **refreshes the table** (2000) but **not** a formula outside it that reads the table (`=SUM(tblA[Total])` stays old).
- **No Calculate clears the undo list:** `ListObject.Range.Calculate`, `DataBodyRange.Calculate`, `Worksheet.Calculate` and `Application.Calculate` each left all three ribbon edits undoable (FillDown, Bold, Italic), same as the control.

### SP-X3: list validation on new rows — [x3.md](https://github.com/muhammadbayoumi/Xadd-in/blob/claude/stationx-excel-spike-2/spike/sp-e2/results/x3.md)

The Kind column's list validation is present on the new row every way: `ListRows.Add()` at the end and at the top, a `Value2` write of a whole row or **of one cell** just below the table (the table **auto-expands**; `AutoExpandListRange` is True), `PasteSpecial` values, `Copy Destination`, `ExecuteMso Paste` below the table, and `Resize`. Cells below the table never hold it. Typing below: the visible run's.

### SP-X6: creating eight tables — [x6.md](https://github.com/muhammadbayoumi/Xadd-in/blob/claude/stationx-excel-spike-2/spike/sp-e2/results/x6.md)

Eight sheets, each a 10-column table, number formats, one list validation, widths, frozen panes, `ScreenUpdating` off: **median 364 ms** (336-404). Widths 110, formats 89, freeze 75, sheets 50, tables 22, validation 7.

### Question 5: not run

Needs a Microsoft 365 account and a second signed-in session.

---

### What changes the design's assumptions

1. **Many manual changes raise no SheetChange** (sorts by every path, filters, `ListRows.Add` at the end, table and sheet renames, sheet move, undo of a sort or added row), and `Range.Sort` names the header cell. RK8's "certain" stands; the activation fingerprint check is needed, not optional.
2. **The ribbon's commands raise SheetChange after the call**, not inside it; a guard that only consumes events inside our own write stays correct for our writes, but must not assume every change arrives synchronously.
3. **Busy = 0x800AC472 as a result, never through the message filter** (SP-S9: "no"). Design §3.6.4's resubmission must catch 0x800AC472 itself; the filter's 3 s retry never happens. It can also hit main-thread code re-entered during a calculation.
4. **`Value2` below a table auto-expands it**: a write into the row under a table is a table edit.
5. **`OnUndo` works without VBA trust** through an XLM command macro, and replaces Excel's list with one entry: #170's option is feasible, with that macro sheet as the price.
6. **Custom properties do not travel with a copied sheet**, and table names change on a copy into a workbook that has them: identity must rest on the comment (or headers), not the name or a sheet property.
7. **`Application.Intersect` across sheets throws**; the handler must filter by sheet first.

### The visible run (prepared; run 2026-12-16, see the next section)

In `spike/sp-e2/README.md`: Q1 and SP-X3 with real typing, Ctrl+Enter, Delete on a multi-area selection, typing and pasting below the table, cut/paste and drag, Find and Replace, the validation drop-down, table and row-header insert/delete, header sort, Data > Sort, filter, the resize handle; Q7 with B3 in edit mode (timer tick, modeless window button, background thread, outside the process); Q15's Cancel at the save prompt. Input goes only to the spike's own Excel windows and stops if the focus leaves them.

### Visible run (2026-12-16)

Run after the owner's go-ahead, in the spike's own visible Excel (build 20527, 64-bit), with real keyboard and mouse input through `SendInput`. Input went only to windows of the spike's Excel process, every click point was checked first, and the run would stop if focus left. Raw files: [visible-all.md](https://github.com/muhammadbayoumi/Xadd-in/blob/claude/stationx-excel-spike-2/spike/sp-e2/results/visible-all.md) (Q1, Q7, SP-X3, Q15) and [visible-q1b.md](https://github.com/muhammadbayoumi/Xadd-in/blob/claude/stationx-excel-spike-2/spike/sp-e2/results/visible-q1b.md) (a second pass for the Q1 items the first pass spoiled), plus the three `driver-visible-*.log`.

**Q1 by hand.** Every SheetChange from real input arrived on Excel's main thread, after the keystroke, in Excel's own message loop.

| Action | SheetChange |
|---|---|
| typing + Enter | 1, the cell |
| Ctrl+Enter into B3:B5 | **1**, Target `B3:B5` (3 cells) |
| Delete on the multi-area selection C2,C4,D6 | **1**, Target `C2,C4,D6`, `Areas.Count` 3 |
| Ctrl+X, then Ctrl+V | 2: the source, then the destination |
| mouse drag of a cell by its border | 2: the source, then the destination |
| Find and Replace, Replace All | **one per replaced cell** (9 events, one cell each) |
| validation drop-down choice | 1, the cell |
| table row insert / delete (Shift+Space, Ctrl+Shift+= / Ctrl+-) | 1, the table row `A4:D4` |
| row-header right-click, Delete / Insert | 1, the whole row `6:6` (16,384 cells) |
| header sort through the filter menu (Alt+Down, S) | **none** (the rows were sorted) |
| filter off / on (Ctrl+Shift+L) | **none** |
| header rename by typing; Ctrl+Z of it | 1 each, `D1` |
| resize-handle drag; Data > Sort | **not measured**: the drag did not resize the table (the corner point missed the handle), and Data > Sort's dialog stayed open without sorting after OK (Enter, then OK pressed through UI Automation). In the first pass the open Sort dialog also took the filter keystrokes; those rows are void, and the second pass replaces them. |

**SP-X3, typing below the table.** Typing `K77`, Tab, `77`, Enter in the row just below the table auto-expanded it by that row, and the new row's Kind cell had the list validation. A Ctrl+V paste into the row below did the same, raising one SheetChange for the four pasted cells. The cell below the new last row never had the validation.

**Q7 and SP-S9, edit mode.** B3 was put in edit mode (F2, then typing "9"), then B2 was written:
- **Every write failed at once with 0x800A03EC, not 0x800AC472.** That held from a WinForms timer tick, from a click on the spike's modeless window, from a background STA thread in Excel's process (with retry and without) and from outside the process (with retry and without). The calls returned after 0 to 73 ms; none waited about 3 s.
- **`RetryRejectedCall` never saw it**, in process or out. The refusal comes back as the call's result.
- `Application.Ready` read in the timer and window handlers returned **True** while the cell was in edit mode, so `Ready` is no sign of edit mode here.
- Escape left edit mode without committing; B2 kept its old value.
- So the refusal code is 0x800A03EC in edit mode and 0x800AC472 while Excel calculates (hidden part). §3.6.4's resubmission has to catch both, in our own code.
- One more case from this run: while a modal dialog of Excel is open (the Sort dialog), the add-in's own main-thread calls are refused with **0x800AC472**. That refusal stopped the first visible pass.

**Q15, cancelling at the save prompt.** Ctrl+W on a dirty workbook:
- `WorkbookBeforeClose` fired **before** the prompt (saved=False).
- The prompt (an `NUIDialog`) came to the front 162 ms after the keystroke.
- Escape (Cancel) kept the workbook open. **The held `Workbook` reference stayed valid**, a write through it worked, and its workbook-level SheetChange subscription still raised events (1 to 2).
- Hours of normal use: not run.

**On the way.** The first visible pass stopped itself at the Sort dialog (above). The spike's own Excel (pid 31588, holding only its unsaved test workbook) was ended with `Stop-Process`, and it left no recovery file. The driver now presses Escape on any dialog of Excel's process left in front after an action and logs it, and it retries harness calls refused with 0x800AC472. After the runs, `unregister.ps1` removed the add-in's keys and the two values Excel wrote (the ribbon validation cache and the add-in data key) and found no trace left. No "recent" shortcuts were made. `out` and `bin`/`obj` are deleted, and no Excel process is running.

### The machine left as found

The add-in was registered per user with `LoadBehavior` 0 only while the spike ran; `unregister.ps1` removed its 3 keys and the `AddinsData` key Excel wrote, and finds no trace left. Excel's separators and calculation mode were restored in `finally` (Excel-wide settings). Trust Center untouched. The test workbooks were deleted, and so were the 11 "recent" shortcuts to them. No Excel process is running.
