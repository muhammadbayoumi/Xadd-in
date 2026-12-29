# StationX design study: facts about reading and writing Excel from Xadd-in

Status: COMPLETE (2026-12-01; written in two runs, section by section, so an interrupted run could resume).

Scope: the facts StationX's design rests on, for the rulings in
`docs/stationx/STATIONX-DECISIONS.md` rows 1-4 (inputs in StationX tables inside the
user's workbook; the window is the editor; the tables are the single truth; results as values with a stamp and an input
fingerprint). Code is cited as `path:line` at Xadd-in commit `b3a4b11` (repository
`C:/Users/Muham/Desktop/mbi/Xadd-in`; its uncommitted change to `mbiXaddin.csproj` is ignored). Web sources are cited
by URL and section. "(unverified)" marks anything not confirmed in a source. Every effort figure is an estimate.

## Summary: the facts that most constrain the design

1. **Xadd-in has never read a cell or handled an Excel event.** Every `Value2` is a write, and no Application,
   Workbook or Worksheet event is subscribed (1.1, 2.1). StationX's read path and change detection are new code with
   no precedent and no test harness.
2. **Writing through the object model clears Excel's undo stack** (Microsoft, for VBA; reported for Interop). Each
   window edit written at once therefore wipes the user's Ctrl+Z history of manual edits. Whether a *read* clears it
   too is undocumented and is the first thing to test (3.1, spike question 2).
3. **`Change` does not cover everything.** It is documented not to fire for recalculation or for co-authors' edits
   (those have only the parameterless `Workbook.AfterRemoteChange`); no event exists for table resize, table rename or
   sheet rename; sort and filter are unverified. A re-read compared against a stored fingerprint is the only complete
   check, including for edits made where Xadd-in was not running (2.3, 2.4).
4. **The re-entrancy guard Xadd-in already has (`EnableEvents` off and restored) is application-wide** (2.5, 3.2).
5. **Mailed workbooks open in Protected View**, outside the `Workbooks` collection and not editable; read-only files
   and AutoSave change what "written at once" means; legacy shared workbooks cannot contain tables at all (3.3 to 3.5).
6. **Every hidden metadata store has a way to vanish** (Document Inspector, CSV, `.xls`, sheet copies), and the
   255-character limits on document properties and table comments are documented (section 4).
7. **COM**: Excel objects only on Excel's thread (Microsoft; Xadd-in's patterns already do this); busy refusals are
   recognised but never retried; the registered message filter probably does not cover in-process calls; StationX would
   be the first code to hold a `Workbook` reference for events (section 5).
8. **Result sheets**: the renderer's bulk writes, tables and fast-write scope are reusable; there is no stamp and no page
   setup anywhere; delete-and-re-add breaks references into the sheet (section 6).
9. **Fingerprints on .NET Framework 4.8 need G17 with the invariant culture**: the default is G15 and "R" can fail to
   round-trip, notably on 64-bit (2.4).

## Resume notes

- Sections: 1 reading and writing today; 2 events; 3 writes from code; 4 metadata in a workbook; 5 COM rules; 6 result
  sheets; 7 risks and spike questions. All written; section 1 was re-verified against the code on the second run.

## 1. How Xadd-in reads and writes ranges and tables today

### 1.1 The direction of data is one way: Xadd-in only writes to workbooks

- The data path is Google Sheets TSV, then local SQLite, then a worksheet. The ETL guide states it:
  `mbiXaddin/GUIDE/[GUIDE] ETL & Data-Driven System (Dual-Perspective).md:3-6` (the engine "syncs the real data into a
  local SQLite database, and renders it in Excel") and the flow ends at "DATA VISIBLE IN EXCEL" (`:245-248`). Nothing in
  the guide reads a workbook.
- Fourteen files mention `Microsoft.Office.Interop.Excel` or `Globals.ThisAddIn.Application` (searched with
  `git grep` at `b3a4b11`). Eight of them work with the object model: `Bootstrap/AddinServices.cs` (reads `Version` and
  `Build` only, `:60`), `Bootstrap/Bootstrapper.cs` (passes the Application on), `Infrastructure/Engines/DownloadEngine.cs`
  (opens a downloaded file read-only, `:782-800`), `Infrastructure/Engines/ExportEngine.cs`,
  `Infrastructure/Engines/WorksheetRenderer.cs`, `Infrastructure/UI/StatusBarService.cs`, `UI/Commands/UpdateCommand.cs`
  (saves workbooks before a restart, `:311-348`) and `UI/TaskPane/Views/DataExplorerPanel.cs` (developer export).
  `UI/TaskPane/TaskPaneManager.cs` (`:220`, `:293`) and `Infrastructure/UI/DialogHelper.cs` (`:292`) read only
  `ActiveWindow` and `Hwnd` for window handles. The other four only pass the Application on or mention it: `ThisAddIn.cs`,
  the generated `ThisAddIn.Designer.cs` (`:28`, `:44`), `mbiXRibbon.cs:1293` and a comment in
  `Infrastructure/Interop/ComInterop.cs:13`. All paths are under `mbiXaddin/`.
- **No code reads a cell value back.** Every `Value2` in the project is an assignment: `WorksheetRenderer.cs:312`,
  `:327`, `:342` and `ExportEngine.cs:1109`. There is no `UsedRange`, no `(object[,])` cast of a range read, and no
  read of `ListObject.DataBodyRange`. StationX's read path (tables in the user's workbook into the model) therefore has
  no precedent to reuse; it is new code, and its behaviour must be proved by the spike (section 7).

### 1.2 WorksheetRenderer: the one shared writer

`mbiXaddin/Infrastructure/Engines/WorksheetRenderer.cs` is declared "the SINGLE place that performs the raw
Excel-interop mechanics of writing a grid of values onto a worksheet as a styled ListObject" (`:5-9`). It is stateless
(`:34`) and offers:

| Piece | What it does | Lines |
|---|---|---|
| `BeginFastWrite(app)` | Saves `ScreenUpdating`, `EnableEvents`, `DisplayAlerts`, sets all three to false, and on `Dispose` restores the **previous** values ("it never assumes they were true"), each restore guarded on its own | `:58-98` |
| `WithRange` / `WithCell` / `WithColumn` | Acquire a range, run a delegate, release the RCWs in `finally` (the range and its two corner cells) | `:104-148` |
| `PrepareSheet` | Refuses a structure-protected workbook with an actionable message (instead of `0x800A03EC`), sanitizes the name, then either deletes and re-adds a same-named sheet (`replaceExisting: true`) or derives a unique name | `:154-178`, message `:44-52` |
| `AddSheetAtEnd` | Adds after the last sheet; an invalid or duplicate name is swallowed and Excel's automatic name kept | `:180-206` |
| `ClearSheet` | Deletes every ListObject, turns AutoFilter off, tries `Unprotect()` without a password, then `Cells.Clear()` | `:208-235` |
| `UniqueSheetName` | Appends " (n)", truncating the base to 27 characters | `:285-297` |
| `WriteHeaderRow`, `WriteDataBlock`, `WriteColumnValues` | One `Range.Value2 = object[,]` assignment per call | `:299-343` |
| `CreateTable` | `ListObjects.Add(xlSrcRange, range, , xlYes)`, sets the name (an invalid name is swallowed, Excel's automatic name kept), the style, the filter buttons, `ShowTotals = false`; falls back to AutoFilter on failure | `:349-410` |
| `AutoFitColumns(Guarded)` | Skips content-measuring AutoFit above 5,000 rows (`AutoFitRowLimit`) because it is "O(rows) per column of synchronous COM work on the UI thread" | `:38-42`, `:416-457` |
| `FreezeTopRow`, `FreezePanesAt` | Both call `sheet.Activate()`; `FreezePanesAt` also calls `Select()` on the anchor cell, so they move the user's selection | `:459-509` |
| `InsertRowsAtTop` | Inserts whole rows at the top, shifting the table down | `:511-527` |
| Name sanitizers | Delegate to `Core/Utils/ExportNaming.cs` | `:529-537` |

The header comment fixes the scope: the renderer writes a raw grid; formats, validation, protection and footers are
ExportEngine's (`:18-20`).

### 1.3 ExportEngine: the metadata-driven export pipeline

`mbiXaddin/Infrastructure/Engines/ExportEngine.cs` renders one entity in twelve ordered steps (`:15-27`), run by
`RenderInternal` (`:250-332`):

- It saves and restores `ScreenUpdating` and `EnableEvents` itself (`:271-275`, `:321-325`) instead of calling
  `BeginFastWrite`: a second copy of the same rule that does not suppress `DisplayAlerts` and does not release the
  `sheet.Application` RCW it takes at `:271`.
- Rows are written in blocks of 5,000 (`WriteBlockRows`) and capped at 100,000 rows (`MaxExportRows`), because "the
  export path holds the data ~3x at peak" and an unbounded read is "an OOM single-point-of-failure on 32-bit Office
  (~1.2 GB usable)" (`:68-78`, loop `:534-576`).
- Number formats by data type: `#,##0.00`, `0.00%`, `#,##0`, `dd/MM/yyyy`, `dd/MM/yyyy HH:mm`, `@` (`:821-835`);
  default widths (`:805-819`) and alignment (`:837-847`). Formats are applied after the table so they win (`:652-697`).
- `WrapText` is skipped above 1,000 rows; the comment records a measurement of "~24s for 8728 rows" (`:61-66`,
  `:699-746`). AutoFit above 5,000 rows is replaced by fixed widths (`:748-803`).
- Data validation: Min/Max written with `CultureInfo.InvariantCulture` strings (`:885-907`); list dropdowns inline up to
  255 characters, longer lists written to a hidden helper column (`:909-994`).
- Protection when `AllowEdit = false`: `sheet.Protect(..., UserInterfaceOnly: true, AllowSorting: true,
  AllowFiltering: true, ...)` (`:420-450`). Section 3.6 records what Microsoft says about `UserInterfaceOnly` after a
  save and reopen.
- Banners above and below the table are merged rows (`:1025-1156`); every phase is timed and the breakdown logged
  (`:279-319`).
- New sheets go into `Application.ActiveWorkbook` with append semantics (`:1313-1320`).

The developer path `UI/TaskPane/Views/DataExplorerPanel.cs` loads SQLite off the UI thread with `Task.Run`, then
marshals the Excel write back to the UI thread ("COM must run on UI thread", `:419-439`) and uses only
`WorksheetRenderer` (`:457-516`).

### 1.4 Naming and schema conventions in force

- Authoring tables are `SYS_*` in Google Sheets and `_SYS_*` in SQLite (ETL guide `:20-22`); entity keys look like
  `T_MATERIAL_PRICES` (ETL guide `:151`); attribute keys are `snake_case`, and a key with spaces raises the `KEY_SPACES`
  alert (ETL guide `:193`, `:205`).
- An exported table's ListObject name is the sanitized `ENTITY_KEY` (`ExportEngine.cs:603`); the developer export uses
  `"tbl_" + sheet name` (`DataExplorerPanel.cs:502`).
- `ExportNaming.SanitizeSheetName` replaces `\ / * [ ] : ?` with `_`, trims, caps at 31 characters
  (`Core/Utils/ExportNaming.cs:17-34`). `SanitizeTableName` turns spaces and dashes into `_`, strips
  `\ / * [ ] : ? . ! @ #`, prefixes `_` before a leading digit, caps at 255 (`:36-50`). It does **not** reject the
  names Excel refuses for other reasons (a name that looks like a cell reference, the single letters `C`/`R`, or a
  name already used by another table or defined name); Excel's rules are cited in section 4.1.
- Data types are the `ColumnDataType` enum: TEXT, DECIMAL, INT, BOOL, DATE, DATETIME, GUID, JSON, PERCENTAGE, BLOB
  (`Core/Entities/SchemaRuleEntity.cs:179-209`).
- Both silent fallbacks (`WorksheetRenderer.cs:201-203` keeps Excel's sheet name, `:372-376` keeps Excel's table name)
  are acceptable for an export but not for StationX, whose tables are found again by name: a StationX table that
  silently became `Table3` is a lost table.

### 1.5 Performance practice

| Practice | In Xadd-in today | Microsoft guidance |
|---|---|---|
| Screen updating off for bulk writes | Yes (`WorksheetRenderer.cs:82`, `ExportEngine.cs:274`) | "Turn off everything but the essentials while code is running" lists `ScreenUpdating`, `DisplayStatusBar`, `Calculation`, `EnableEvents`, `DisplayPageBreaks`: https://learn.microsoft.com/en-us/office/vba/excel/concepts/excel-performance/excel-tips-for-optimizing-performance-obstructions (section "Turn off everything but the essentials while code is running") |
| Events off for bulk writes | Yes (`WorksheetRenderer.cs:83`, `ExportEngine.cs:275`) | Same section: "If Application.EnableEvents is set to False, Excel does not raise events" |
| Calculation mode | **Never touched**: no `Calculation`, `CalculationState` or `Calculate` call in any `.cs` file | Same section recommends manual calculation during long writes, then restoring it |
| Bulk transfer | One `Value2` assignment per block (`WorksheetRenderer.cs:299-343`; blocks `ExportEngine.cs:534-576`) | Section "Read and write large blocks of data in a single operation" (one 2-D array per range, read and write) |
| Value2 over Value or Text | Writes use `Value2` | Section "Use .Value2 rather than .Value or .Text when reading data from an Excel range": `.Text` "is slow, can return ### ... and can lose precision"; `.Value` returns Currency and Date types; ".Value2 is fast and does not alter the data" |
| Cost guards | AutoFit 5,000 rows, WrapText 1,000 rows, export cap 100,000 rows (above) | none specific |

What the Value2 contract gives a reader: "The only difference between this property and the Value property is that
the Value2 property doesn't use the Currency and Date data types. You can return values formatted with these data types
as floating-point numbers by using the Double data type." (https://learn.microsoft.com/en-us/office/vba/api/excel.range.value2,
Remarks). So numbers, currency and dates arrive as `double` (dates as serial numbers). The rest is standard interop
behaviour that the page does not state, so it is unverified until the spike: text as `string`, booleans as `bool`, an
empty cell as `null`, a multi-cell read as a 1-based `object[,]`, a single-cell read as a scalar, and an error cell as
an `Int32` code. The error numbers themselves are cited in section 3.9.

What this means for StationX: a per-edit write is one cell or one row, so the bulk switches buy little speed there
(inference) and matter mostly for the whole-sheet rewrite of Report and Points; for per-edit writes the question is
re-entrancy (3.2), not speed. Reading a whole StationX table is one `DataBodyRange.Value2` call plus one
`HeaderRowRange.Value2` call, then column lookup by header text, not by position.

Measured on this machine (the owner's developer log, `%LOCALAPPDATA%/MBI/mbiXaddin/Logs/mbiXaddin_20261130.log`,
13:50:54): an export of 159 rows by 4 columns took 241 ms, of which writing the values was 2 ms, creating the table
16 ms and applying the column formats 118 ms (`Phase breakdown: Clear=18ms UxConfig=41ms Headers=17ms Data=2ms
Table=16ms Formats=118ms ... Footer=15ms Header=5ms`). The value transfer is not the cost; formatting is. This is one
sample of a small table, not a benchmark.

## 2. Events: what Xadd-in handles today, and how StationX could see a manual edit

### 2.1 Xadd-in listens to no Excel event today

- No `.cs` file at `b3a4b11` subscribes to an Excel Application, Workbook or Worksheet event. Searched with `git grep`
  for the event names on the Application and Workbook pages cited in 2.2 (`SheetChange`, `WorkbookOpen`,
  `WorkbookBeforeClose`, `WorkbookAfterSave`, `SheetActivate`, `WindowActivate`, `SelectionChange`,
  `ProtectedViewWindow*`, `AfterRemoteChange` and the rest). The subscriptions that exist are VSTO's `Startup` and
  `Shutdown` (`mbiXaddin/ThisAddIn.cs:389-393`), ribbon control events (`mbiXaddin/mbiXRibbon.Designer.cs`, for
  example `:230` for the Repository toggle) and network events (`mbiXaddin/Infrastructure/Network/NetworkMonitor.cs:111-112`).
- `EnableEvents` is only switched off around an export and restored (`WorksheetRenderer.cs:79-83`, `:95`;
  `ExportEngine.cs:273-275`, `:324`). Xadd-in has never had to tell its own writes apart from the user's.
- No test drives Excel. `tests/TESTING.md:39-43` says six files that "touch COM, GDI+, SQLite and HTTP" cannot be
  file-linked into a `net8` test project; nothing under `tests/` uses the Excel interop types (the only hit is a comment
  in `tests/Export.Tests/ExportNamingTests.cs:8`), and the one Excel test,
  `tests/Core.Tests/ExcelBusyRecognitionTests.cs:20-60`, checks the busy-HRESULT predicate only (section 5.3).
- So StationX's change detection is the first Excel event code in Xadd-in: no precedent to reuse, no harness to test it.

### 2.2 The events Excel offers

| Event | Where it is raised | What Microsoft says | Relevance to StationX |
|---|---|---|---|
| `Change`, `SheetChange` | Worksheet; Workbook and Application as `SheetChange(Sh, Target)` | "Occurs when cells on the worksheet are changed by the user or by an external link." Remarks: "This event does not occur when cells change during a recalculation." `Target`: "The changed range. Can be more than one cell." (https://learn.microsoft.com/en-us/office/vba/api/excel.worksheet.change). `SheetChange` "doesn't occur on chart sheets" (https://learn.microsoft.com/en-us/office/vba/api/excel.application.sheetchange, Remarks) | The main signal for a manual edit in an open workbook |
| `Calculate`, `SheetCalculate`, `AfterCalculate` | Worksheet, Workbook, Application | Use Calculate "to trap a sheet recalculation" (Change page, Remarks) | Only if a StationX table cell holds a formula (3.7) |
| `AfterRemoteChange`, `BeforeRemoteChange` | **Workbook only**: they are on the Workbook event list (https://learn.microsoft.com/en-us/office/vba/api/excel.workbook, Events) and absent from the Application list (https://learn.microsoft.com/en-us/office/vba/api/excel.application(object), Events) | "Occurs after a remote user's edits to the workbook are merged." No parameters (https://learn.microsoft.com/en-us/office/vba/api/excel.workbook.afterremotechange) | The only signal for a co-author's edit (2.3); needs one subscription per open StationX workbook |
| `WorkbookOpen`, `WorkbookActivate`, `WorkbookBeforeClose`, `WorkbookBeforeSave`, `WorkbookAfterSave`, `NewWorkbook`, `WindowActivate` | Application | Listed on the Application page, Events | Find StationX workbooks as they open; re-check on activation; let go on close |
| `SheetBeforeDelete`, `WorkbookNewSheet`, `SheetActivate` | Application, Workbook | Listed on both pages; no rename event is listed for sheets | A StationX input or result sheet deleted; a rename is not announced |
| `ProtectedViewWindowOpen`, `...Activate`, `...BeforeEdit`, `...BeforeClose` | Application | "Occurs when a workbook is opened in a Protected View window" (https://learn.microsoft.com/en-us/office/vba/api/excel.application.protectedviewwindowopen) | A mailed StationX workbook opens here first (3.3) |
| `SheetTableUpdate` | Application, Workbook | "Occurs when a table on a worksheet is updated"; `Target` is a `TableObject` (https://learn.microsoft.com/en-us/office/vba/api/excel.application.sheettableupdate), which "Represents a worksheet table built from data returned from a PowerPivot model" (https://learn.microsoft.com/en-us/office/vba/api/excel.tableobject) | Not for StationX's plain tables (whether it ever fires for a ListObject without a data model is unverified) |
| none | ListObject | The ListObject page lists methods and properties and no events (https://learn.microsoft.com/en-us/office/vba/api/excel.listobject) | A table resize, rename or deletion raises no table event; it shows only through cell `Change`, or on the next read |

### 2.3 How each kind of manual change reaches the add-in

"Documented" means a Microsoft page says so (cited). "(unverified)" means expected from ordinary Excel use but not
found in a Microsoft source; each is a row in the spike's test matrix (section 7).

| Manual change to a StationX table | Raises `SheetChange`? | Notes |
|---|---|---|
| Typing a value, then Enter or Tab | Yes, documented ("changed by the user") | Fires once the entry is committed; nothing fires while the user is still typing (unverified) |
| Paste, Paste Special values | Yes (unverified); `Target` is the pasted block | A paste below or beside the table can also grow the ListObject (unverified) |
| Fill handle, Ctrl+D, Ctrl+R, Flash Fill | Yes (unverified) | |
| Delete key, Clear Contents | Yes (unverified) | |
| Excel's Undo and Redo of a manual edit | Yes (unverified) | StationX sees it as one more manual edit, which matches ruling 2 |
| Inserting or deleting table rows or columns | Yes (unverified); `Target` can be whole rows or columns | Rows shift: the re-read must match rows by a key column, not by position |
| Sort (header drop-down, Data > Sort) | Unverified for current Excel. Excel 97 did not raise it, and Microsoft logged that as a defect: "XL97: Worksheet_Change Does Not Run When Worksheet Sorted" (KB 157105, Status: "Microsoft has confirmed that this is a problem"; archived copy https://ftp.zx.net.nz/pub/archive/ftp.microsoft.com/MISC/KB/en-us/157/105.HTM) | If a sort raises nothing, only the fingerprint check (2.4) catches the new order |
| Filter | No value changes, so no `Change` is expected (unverified) | `Value2` of the whole `DataBodyRange` still returns hidden rows (unverified); a totals row with `SUBTOTAL` would recalculate instead, which raises Calculate, not Change (unverified) |
| Dragging the table's resize handle | Unverified | Changes the table's extent without changing values, and no ListObject event exists (2.2) |
| Renaming a column header | Yes (unverified): it is a cell edit | Column lookup by header text (1.5) then fails, and must be reported as a finding, not guessed |
| Renaming the table (Table Design > Table Name) | No event for it appears on any event list cited in 2.2 (inference) | A renamed table is lost unless it can be found by something other than its name (section 4) |
| Deleting or renaming the sheet | Delete: `SheetBeforeDelete` exists (listed). Rename: no event is listed | |
| A formula in a StationX cell recalculating | No, documented ("does not occur when cells change during a recalculation") | Section 3.7 |
| A co-author's edit arriving (OneDrive or SharePoint, AutoSave) | No by default, documented: Microsoft writes of "the default behavior of *not* firing change events" for remote changes and points to `BeforeRemoteChange` and `AfterRemoteChange` (https://learn.microsoft.com/en-us/office/vba/excel/concepts/about-coauthoring-in-excel, "Potential issues with change events") | `AfterRemoteChange` carries no range, so StationX must re-read and compare (2.4) |
| A macro or another add-in writing to the table | Yes, unless that code turned events off. Inference from the Change page's own third example, which wraps its write in `Application.EnableEvents = False` to stop its handler running again | Writes made with events off are invisible until the next fingerprint check |
| Any change made where Xadd-in is not running: another machine, Excel for the web, another program editing the file | No event can exist | Covered only by the fingerprint check on open (2.4) |

### 2.4 Detecting a change made while the window was closed

- Excel has no "changed since" event. A change made while no StationX code was listening (window closed with no
  listener, add-in not loaded, another machine, Excel for the web, a co-author) leaves only the changed cells behind.
- The check on opening the window, after `AfterRemoteChange`, and after anything that may have been missed, is
  therefore a comparison: read every StationX table (one `Value2` read each, 1.5), put the values in a canonical text
  form, hash it, and compare with the fingerprint stored at the last read or write the window accepted.
- Xadd-in has the hash primitive: `HashUtility.Sha256Hex(string)` and `(byte[])` (`mbiXaddin/Core/HashUtility.cs:24-48`),
  returning lowercase hex and an empty string for empty input (`:26`, `:41`), with a standing rule that every SHA-256
  goes through it (`mbiXaddin/GUIDE/mbiXaddin — Conventions & Coding Rules.md:104-142`). The ETL pipeline has the same
  idea for its data: version and hash are stamped "only on a committed write"
  (`mbiXaddin/GUIDE/[GUIDE] ETL & Data-Driven System (Dual-Perspective).md:245`).
- The canonical form has two traps on .NET Framework 4.8, Xadd-in's runtime:
  - The default `Double.ToString()` is G15 on .NET Framework ("in .NET Framework, G15 is the default"), so two
    different doubles can print the same, and it uses the thread's culture (decimal comma or point; section 3.8).
  - "R" is not safe either: "In .NET Framework and in .NET Core versions earlier than 3.0, the "R" format specifier fails
    to successfully round-trip Double values in some cases", notably when built for `x64` or `anycpu` and run on 64-bit
    systems; Microsoft recommends "G17" (https://learn.microsoft.com/en-us/dotnet/standard/base-types/standard-numeric-format-strings,
    "General format specifier (G)" and "Round-trip format specifier (R)"). Xadd-in runs in 32-bit and 64-bit Excel, so
    a fingerprint written with "R" could differ between the two for the same values.
- Where the stored fingerprint lives is a section 4 question. It has to travel inside the workbook, because the
  comparison also runs on the next machine.

### 2.5 Rules for wiring Excel events from .NET

- Handlers run on Excel's main thread: "Code in Office solutions always runs on the main UI thread"
  (https://learn.microsoft.com/en-us/visualstudio/vsto/threading-support-in-office?view=vs-2022, "Basic
  multithreading scenario").
- The object that raises the event must stay referenced. Microsoft's archived Office 2003 article explains that when
  the variable holding the RCW goes out of scope, the RCW only becomes eligible for garbage collection, and the event
  connection is lost later, when the collector runs; the fix is a module- or class-level reference
  (https://learn.microsoft.com/en-us/previous-versions/office/developer/office-2003/aa159887(v=office.11), "My Button
  Stopped Working", "COM and .NET-based Memory Management"). For Application events the root is
  `Globals.ThisAddIn.Application`, which VSTO owns and Xadd-in never releases
  (`mbiXaddin/GUIDE/mbiXaddin — Conventions & Coding Rules.md:308`). For `AfterRemoteChange`, StationX must hold one
  Workbook reference per open StationX workbook until `WorkbookBeforeClose`.
- That held reference meets Xadd-in's "one Release per Get" rule (5.1). The RCW is shared inside the add-in: "if either
  one calls the ReleaseComObject method on the COM component, the other will be broken"
  (https://learn.microsoft.com/en-us/dotnet/api/system.runtime.interopservices.marshal.releasecomobject?view=netframework-4.8,
  Remarks). The balance holds as long as every other `Workbook` obtained elsewhere is released once and never with
  `FinalReleaseComObject` (inference from the same Remarks: the RCW count rises by one each time the pointer enters
  the runtime).
- `EnableEvents` belongs to the whole application (it is a property of `Application`), and "If
  Application.EnableEvents is set to False, Excel does not raise events"
  (https://learn.microsoft.com/en-us/office/vba/excel/concepts/excel-performance/excel-tips-for-optimizing-performance-obstructions,
  "Turn off everything but the essentials while code is running"). Turning it off for a StationX write silences every
  other add-in and macro for that moment too. Whether it also stops events reaching a COM add-in's own handlers, and
  not only VBA, is not stated there (unverified); section 3.2 depends on it.
- `Target` "Can be more than one cell" and can be whole rows after an insert (unverified). Testing it against each
  StationX table is one COM call per table per event (`Application.Intersect`, listed on the Application page); the
  cost per keystroke-sized edit is for the spike to measure.

## 3. Writes from code

### 3.1 Excel's undo stack after a write through the object model

- Microsoft: "In general, if you run certain VBA statements in Excel, the undo stack will be cleared. For example, if
  you change the value of a cell by running `ActiveCell.Value = "myValue"`, the undo stack is cleared."
  (https://learn.microsoft.com/en-us/office/vba/library-reference/concepts/how-autosave-impacts-addins-and-macros,
  "Issue 3: Code in save events clears the undo stack (Excel only)").
- Microsoft support: "running a macro in Excel will clear the undo stack, making the action unavailable", and "Excel
  and all other Office programs have a default undo/redo maximum of 100 actions"
  (https://support.microsoft.com/en-us/office/undo-redo-or-repeat-an-action-84bdb9bc-4e23-4f06-ba78-f7b893eb2d28,
  Windows tab, "Advanced: Modify the undo limit"). Excel's limits page agrees: "Undo levels: 100"
  (https://support.microsoft.com/en-us/office/excel-specifications-and-limits-1672b34d-7043-467e-8e27-269d656771c3).
- `Application.Undo` "undoes only the last action taken by the user before running the macro ... It cannot be used to
  undo Visual Basic commands." (https://learn.microsoft.com/en-us/office/vba/api/excel.application.undo, Remarks).
- `Application.OnUndo(Text, Procedure)` sets the text of the Undo command and "The name of the procedure that's run when
  you choose the Undo command"; "If a procedure doesn't use the OnUndo method, the Undo command is disabled."
  (https://learn.microsoft.com/en-us/office/vba/api/excel.application.onundo, Parameters, Remarks). Its example names a
  VBA procedure (`"Book1.xls!My_Undo_Sub"`). Whether a VSTO add-in can point it at managed code (for example through
  a one-line macro stub) is unverified.
- Microsoft documents the VBA case. For .NET code the same is reported by developers: a 2024 post on the Microsoft 365
  Developer Platform board, by someone using the Excel interop assembly (whether from an add-in is not stated), says
  that applying highlighting "will cause the undo stack to be cleared and all undo records are lost", and that setting a
  cell's value does the same; the one reply calls it "as old as Excel itself"
  (https://techcommunity.microsoft.com/idea/microsoft365developerplatform/excels-undo-stack-cleared-upon-highlighting-a-cell/4085913).
  Expected for Xadd-in, still unverified until the spike.
- Not documented anywhere found: whether a *read* (`Range.Value2` get), a selection, `Application.StatusBar`,
  toggling `ScreenUpdating` or `EnableEvents`, or a write to a defined name, a custom XML part or a document property
  clears the stack (unverified). This matters more than the write case: StationX re-reads its tables whenever one
  changes (ruling 2), and if a read cleared the stack, an open StationX window would take Ctrl+Z away from every manual
  edit.
- Consequence for ruling 2 (a fact, not a design): every window edit "written to its table at once" clears Excel's
  undo history at that moment, including the user's earlier manual edits. Ctrl+Z in the grid then has nothing to undo
  until the next manual edit. The window's own undo restores old values by writing them, which is another object-model
  write and clears the stack again.

### 3.2 Re-entrancy: StationX's own write raising Change

- A write from code raises `Change`. Inference from Microsoft's own example: the third example on the Change page turns
  events off around `Target.Value = UCase(Target.Value)` so the handler does not run again
  (https://learn.microsoft.com/en-us/office/vba/api/excel.worksheet.change, Example). The documented guard is
  `Application.EnableEvents = False` (2.5).
- Xadd-in's guard today: `BeginFastWrite` turns events off and restores the previous value on `Dispose`
  (`WorksheetRenderer.cs:58-98`); `ExportEngine` restores in a `finally` (`:321-325`).
- Limits of that guard for StationX: it is application-wide (2.5); and while a `Dispose` or `finally` survives an
  exception, nothing survives a crash of Excel between "off" and "on". The setting is not saved with a workbook, so a
  restart restores events (unverified).
- The alternative guard is an "own write in progress" flag checked by the handler while events stay on. The handler
  then still runs for StationX's own writes; its cost per write is unverified.

### 3.3 Protected View

- "Workbooks displayed in a Protected View window cannot be edited and are restricted from running active content";
  the unsafe locations include "Files opened from the Internet" and "Attachments opened from Outlook"
  (https://learn.microsoft.com/en-us/office/vba/api/excel.protectedviewwindow, Remarks). That is how a mailed StationX
  workbook (ruling 1) opens first.
- "A workbook displayed in a Protected View window is not a member of the Workbooks collection"; through
  `ProtectedViewWindow.Workbook` "Any operation that is not allowed will return an error"
  (https://learn.microsoft.com/en-us/office/vba/api/excel.protectedviewwindow.workbook, Remarks). Whether reading cell
  values is among the allowed operations (so the window could show a project read-only) is unverified.
- "The document in the active Protected View window cannot be accessed by using this property"
  (https://learn.microsoft.com/en-us/office/vba/api/excel.application.activeworkbook, Note). Xadd-in's exports take
  `ActiveWorkbook` (`ExportEngine.cs:1315`, `DataExplorerPanel.cs:461`). DataExplorer checks it for null
  (`DataExplorerPanel.cs:462-466`); ExportEngine passes it to `PrepareSheet`, which throws `ArgumentNullException` on
  null (`WorksheetRenderer.cs:162`). Whether `ActiveWorkbook` is null or another open workbook while a Protected View
  window is in front is unverified.
- The transition can be followed: `ProtectedViewWindowOpen` and `ProtectedViewWindowBeforeEdit` are on the Application
  event list (2.2).

### 3.4 Read-only files

- `Workbook.ReadOnly`: "Returns True if the object has been opened as read-only"; Microsoft's example answers it with
  `SaveAs` under a new name (https://learn.microsoft.com/en-us/office/vba/api/excel.workbook.readonly). The Workbook
  object also has `ReadOnlyRecommended`, `Final` and `WriteReserved` (Workbook page, Properties).
- Xadd-in already checks the flag in one place: before a restart for an update it saves only workbooks that are
  unsaved, not read-only and have a path (`UI/Commands/UpdateCommand.cs:325`).
- A read-only workbook still takes writes in memory and only the save fails (unverified; inference from the example).
  For ruling 2 that means every edit the window "writes at once" looks saved but is lost on close unless the user saves
  a copy; the window has no way to know except by checking these flags.

### 3.5 Shared (legacy) and co-authored workbooks

- **Legacy shared workbooks cannot hold tables.** Excel's limits page lists "Excel tables in the workbook: 0 (zero)" in
  its shared-workbook section (limits page, above). Microsoft's article lists "Creating or inserting tables", "Adding,
  renaming, or deleting XML maps" among unsupported items and "Inserting or deleting blocks of cells", "Deleting
  worksheets", "Protecting or unprotecting worksheets or the workbook" among unsupported actions, and calls the
  feature "an older feature" that "has been replaced by" co-authoring
  (https://support.microsoft.com/en-gb/excel/about-the-shared-workbook-feature, "Unsupported features"). It is detected
  with `Workbook.MultiUserEditing`: "True if the workbook is open as a shared list"
  (https://learn.microsoft.com/en-us/office/vba/api/excel.workbook.multiuserediting).
- **Co-authoring** (OneDrive, SharePoint): "Excel will automatically synchronize changes that are made to the workbook
  (whether by a user or your code)", but "will *not* automatically synchronize any variables created by your code
  outside of the workbook content". Two kinds of add-in must adapt: those with "an internal, in-memory state outside of
  the workbook content" and those "that leverage events"
  (https://learn.microsoft.com/en-us/office/vba/excel/concepts/about-coauthoring-in-excel, "Principles of
  coauthoring", "Situations where you may need to adapt your solution"). Ruling 2's "no private copy" answers the first;
  the second is StationX's change detection (2.3, `AfterRemoteChange`). Microsoft says desktop co-authoring is for
  Office 365 subscribers (same page, introduction).
- **AutoSave**: save events "fire automatically on a periodic basis"; Microsoft advises against writing to the workbook
  in save events (it clears the undo stack) and suggests persisting add-in data "as they are created or modified by the
  user, rather than waiting for the save event" (https://learn.microsoft.com/en-us/office/vba/library-reference/concepts/how-autosave-impacts-addins-and-macros,
  Issues 1, 3 and 4). With AutoSave on, "the user's edits [are] saved automatically and continuously" (same page,
  Overview), so each StationX write reaches the cloud copy without a Save, and there is no close-without-saving way
  back.
- Whether workbook-level metadata (custom XML parts, document properties, hidden names) is merged between co-authors
  like cell content is unverified.

### 3.6 A sheet protected anyway

- `Worksheet.Protect`: `Contents` protects "the locked cells"; `UserInterfaceOnly` is "True to protect the user
  interface, but not macros" (https://learn.microsoft.com/en-us/office/vba/api/excel.worksheet.protect, Parameters).
- On reopening, the page now reads: "In previous versions, if you apply this method with the UserInterfaceOnly argument
  set to True and then save the workbook, the entire worksheet (not just the interface) will be fully protected when
  you reopen the workbook. To re-enable the user interface protection after the workbook is opened, you must again
  apply this method with UserInterfaceOnly set to True." (same page, Remarks). Whether current Excel still drops it is
  unverified. Xadd-in's protected exports use it (`ExportEngine.cs:429-445`) and nothing re-applies it on open.
- Ruling 2 leaves StationX's sheet unlocked, but a user may protect it anyway. A write to a locked cell of a protected
  sheet then fails with a COM error (unverified HRESULT: probably the generic `0x800A03EC` that
  `WorksheetRenderer.cs:164-165` names for a structure-protected workbook). `ClearSheet` tries `Unprotect()` without a
  password and ignores the failure (`WorksheetRenderer.cs:228-230`). Of the user-facing permissions, `AllowSorting`
  requires that "Every cell in the sort range must be unlocked or unprotected" and `AllowFiltering` lets users "change
  filter criteria but can not enable or disable an auto filter" (Protect page, Parameters).
- Workbook structure protection blocks adding and deleting sheets; Xadd-in already refuses up front with a message
  (`WorksheetRenderer.cs:44-52`, `:164-167`), which the Report and Points rewrite can reuse.

### 3.7 Manual calculation mode

- `Application.Calculation` "Returns or sets an XlCalculation value that represents the calculation mode"
  (https://learn.microsoft.com/en-us/office/vba/api/excel.application.calculation). It is a property of the whole
  application. Which open workbook's saved mode wins is unverified (commonly said: the first workbook opened).
- StationX computes in C# from values, so the mode matters only where a StationX table cell holds a formula (a station
  typed as `=1200+35.5`, a level linked to another sheet). In manual mode that cell's `Value2` is the last calculated
  value, possibly stale (unverified), and the recalculation itself raises no `Change` (documented, 2.3).
- Microsoft's performance page lists switching to manual calculation as an optimization for long macros and says to
  restore the previous state afterwards (performance page, "Turn off everything but the essentials while code is
  running"). Xadd-in never reads or sets `Calculation` (1.5). Whether calling `Calculate` from code clears the undo
  stack is unverified.
- Results written as values (ruling 3) do not depend on the calculation mode.

### 3.8 Regional settings and decimal separators

- `Value2` carries numbers as `double` and dates as serial numbers ("the Value2 property doesn't use the Currency and
  Date data types", https://learn.microsoft.com/en-us/office/vba/api/excel.range.value2, Remarks), so a numeric cell
  reads and writes the same under any regional setting (inference from the type; the spike confirms it on a
  comma-decimal system).
- Text that looks like a number is a different matter: `12,5` typed on a comma-decimal system becomes a number, but the
  same characters pasted from a point-decimal source can stay text (both unverified). `Value2` then returns a `string`,
  which StationX must report as a finding, not parse with the thread's culture.
- Formulas, formats and names have an English form and a local form. `FormulaLocal` uses "A1-style references in the
  language of the user" (its example: `=SUM(A1:A10)` reads back as `=SUMME(A1:A10)` on a German system,
  https://learn.microsoft.com/en-us/office/vba/api/excel.range.formulalocal); `NumberFormatLocal` is "the format code
  for the object as a string in the language of the user"
  (https://learn.microsoft.com/en-us/office/vba/api/excel.range.numberformatlocal); `Names.Add` takes `RefersTo` "in
  English" or `RefersToLocal` "in localized text" (https://learn.microsoft.com/en-us/office/vba/api/excel.names.add,
  Parameters). Xadd-in writes English format codes such as `#,##0.00` and `dd/MM/yyyy` (`ExportEngine.cs:821-835`),
  which Excel shows with the local separators (unverified).
- Excel's own separators can differ from Windows': `DecimalSeparator`, `ThousandsSeparator`, `UseSystemSeparators`,
  `International` are Application properties (Application page, Properties). Xadd-in already formats validation
  bounds with `CultureInfo.InvariantCulture` (`ExportEngine.cs:885-907`).
- The fingerprint's text form must not depend on any of these (2.4).

### 3.9 What a Value2 read returns

- Numbers: "Excel stores numbers using double-precision" and holds them "within 15 digits of precision"
  (https://learn.microsoft.com/en-us/troubleshoot/microsoft-365-apps/excel/floating-point-arithmetic-inaccurate-result,
  "Precision"); the limits page says "Number precision: 15 digits" and "Largest allowed positive number:
  9.99999999999999E+307" (calculation specifications). A projected northing such as 3,000,000.123 m has 10
  significant digits and a station such as 12,345.678901 m has 11, both inside 15 (arithmetic, not a design choice).
- Cell errors: the error numbers are `xlErrDiv0` 2007 (#DIV/0!), `xlErrNA` 2042 (#N/A), `xlErrName` 2029 (#NAME?),
  `xlErrNull` 2000 (#NULL!), `xlErrNum` 2036 (#NUM!), `xlErrRef` 2023 (#REF!), `xlErrValue` 2015 (#VALUE!)
  (https://learn.microsoft.com/en-us/office/vba/excel/concepts/cells-and-ranges/cell-error-values). The page lists
  only these seven; newer errors (#SPILL!, #CALC!) are not on it. How they arrive in .NET (an `Int32` such as
  `0x800A07E7` for #DIV/0!) is unverified.
- Text: up to 32,767 characters per cell (limits page, "Total number of characters that a cell can contain").
- Empty cell as `null`, multi-cell reads as a 1-based `object[,]`, single-cell reads as a scalar, and the
  `DataBodyRange` of a table with no data rows: none of these is stated on the pages cited (the DataBodyRange page only
  says it "Returns a Range object that represents the range of values, excluding the header row",
  https://learn.microsoft.com/en-us/office/vba/api/excel.listobject.databodyrange). All unverified until the spike.

## 4. Where an add-in can keep metadata inside a workbook

What StationX would keep there (from the rulings, not a design): a way to find its tables again that does not depend
on a table name the user can change (2.3); a schema version; the input fingerprint (2.4); the calculation stamp of the
results (section 6). All of it must travel inside the file, because mailing the file mails the project (ruling 1).
Whether writing to any of these stores clears Excel's undo stack is not documented (3.1).

### 4.1 Defined names, and the naming rules that also bind table names

- Syntax rules: "The first character of a name must be a letter, an underscore character (_), or a backslash (\)";
  "Remaining characters in the name can be letters, numbers, periods, and underscore characters"; "Names can't be the
  same as a cell reference, such as Z$100 or R1C1"; "You can't use the uppercase and lowercase characters "C", "c",
  "R", or "r" as a defined name"; "You can't include spaces as part of a name"; "A name can contain up to 255
  characters"; "Excel doesn't distinguish between uppercase and lowercase characters in names"
  (https://support.microsoft.com/en-us/excel/names-in-formulas, "Learn about syntax rules for names").
- Scope: a name is scoped to the workbook or to one worksheet; "A name must always be unique within its scope", and
  "the local worksheet level takes precedence over the global workbook level" (same page, scope section).
- Table names are names of the same kind: "Table name: A name for an Excel table"; "Excel creates a default Excel
  table name of Table1, Table2, and so on" (same page). So a StationX table name competes with every defined name and
  table name in the user's workbook (inference from the uniqueness rule). These are the rules
  `ExportNaming.SanitizeTableName` does not check (1.4; `mbiXaddin/Core/Utils/ExportNaming.cs:36-50`).
- Hidden names: with `Visible` false, "A hidden name does not appear in the Define Name, Paste Name, or Goto dialog
  box" (https://learn.microsoft.com/en-us/office/vba/api/excel.names.add, Parameters), and the Name Manager "doesn't
  display ... hidden names" (names-in-formulas page). The Document Inspector reports "Hidden names that might store
  hidden data in the workbook" but cannot remove them
  (https://support.microsoft.com/en-us/office/remove-hidden-data-and-personal-information-by-inspecting-documents-presentations-or-workbooks-356b7b5d-77af-44fe-a07f-9aa4d085966f,
  "Information the Document Inspector finds but can't remove").
- Capacity: a name holds a formula (`RefersTo`), so it can hold a constant; "Length of formula contents: 8,192
  characters" and "Names in a workbook: Limited by available memory"
  (https://support.microsoft.com/en-us/office/excel-specifications-and-limits-1672b34d-7043-467e-8e27-269d656771c3).
  A text constant inside a formula is commonly limited to 255 characters; no Microsoft page was found for it
  (unverified).
- Copying a sheet: copying sheets into a workbook "that has similar named ranges" raises the Name Conflict dialog;
  "Yes" means "Excel will copy the conflicting name range to the destination workbook", "No" renames it
  (https://support.microsoft.com/excel/why-am-i-seeing-the-name-conflict-dialog-box-in-excel). Which names travel with
  a copied sheet (only sheet-scoped ones, or also workbook names that point at it) is unverified.

### 4.2 Custom XML parts

- `Workbook.CustomXMLParts` "Returns a CustomXMLParts collection that represents the custom XML in the XML data store"
  (https://learn.microsoft.com/en-us/office/vba/api/excel.workbook.customxmlparts).
- They "were introduced in the 2007 Microsoft Office system, along with the Open XML Formats" and are stored as XML
  files in the file's ZIP package; "Any application that can read ZIP archives can examine and modify the contents of
  the documents, even if Microsoft Office is not installed"; a VSTO add-in "can create or modify custom XML parts in
  any document that is open in the application"
  (https://learn.microsoft.com/en-us/visualstudio/vsto/custom-xml-parts-overview?view=vs-2022, "Understand custom XML
  parts", "Modify XML parts while the Office application is running").
- Binary formats: "Excel, Word, and PowerPoint also enable you to use custom XML parts in documents that are saved in
  the binary file formats. However, if a document is saved in a binary format, you cannot add or modify custom XML
  parts without starting the Microsoft Office application." (same page, Note). Whether a Save As to `.xls` from Excel
  keeps them is unverified.
- The Document Inspector removes "Custom XML data that might be stored within a workbook" (Document Inspector page,
  Excel table). A user cleaning a file before mailing it can strip this metadata, and StationX is not told.
- Microsoft's AutoSave article uses this very pattern as its example (an add-in that "serializes any maps that the user
  has created and stores them in the workbook in a CustomXML part") and advises writing it when the data changes, not
  in `BeforeSave` (AutoSave page, "Issue 1").
- Not found: a size limit; whether Excel shows them anywhere in its interface; whether they merge between co-authors.
  They are workbook-level, so a copied sheet leaves them behind (inference).

### 4.3 Very hidden sheets

- `xlSheetVeryHidden` (2) "Hides the object so that the only way for you to make it visible again is by setting this
  property to True (the user cannot make the object visible)"; `xlSheetHidden` (0) "the user can unhide via menu"
  (https://learn.microsoft.com/en-us/office/vba/api/excel.xlsheetvisibility).
- Plain cells, so no 255-character ceiling: up to 32,767 characters per cell (limits page), and a table or a named
  range can live there.
- The Document Inspector removes "Hidden worksheets"; very hidden sheets are not mentioned (Document Inspector page),
  so whether it finds them is unverified.
- Microsoft's co-authoring page uses an add-in that "loads data for the user's charts into a hidden sheet" as its
  example of state that goes stale when a co-author changes it (co-authoring page, "Add-ins that have an internal,
  in-memory state outside of the workbook content").
- Not secret: any program that reads the file reads it (inference). A copied visible sheet leaves it behind
  (inference). Whether structure protection also blocks changing a sheet's visibility is unverified.

### 4.4 Document properties and the smaller stores

- Custom document properties: "You can add a new document property only to the custom DocumentProperties collection";
  types Boolean, Date, Float, Number, String (https://learn.microsoft.com/en-us/office/vba/api/office.documentproperties.add,
  Parameters). "Properties of type msoPropertyTypeString ... are limited in length to 255 characters"
  (https://learn.microsoft.com/en-us/office/vba/api/office.documentproperty, Remarks). The Document Inspector removes
  "Document properties" (Document Inspector page). They are visible to the user in the file's properties (unverified
  menu path).
- `Worksheet.CustomProperties`: "identifier information for a worksheet can represent metadata for XML"
  (https://learn.microsoft.com/en-us/office/vba/api/excel.worksheet.customproperties, Remarks). Whether it is saved in
  the file and copied with the sheet is unverified; if both hold, it is the only store here that follows a copied sheet.
- `ListObject.Comment`: "The comment text cannot exceed 255 characters"
  (https://learn.microsoft.com/en-us/office/vba/api/excel.listobject.comment). It belongs to the table, so it should
  follow the table when the sheet is copied (inference). The Document Inspector removes "Comments for defined names and
  table names" (Document Inspector page).
- `ListObject.AlternativeText` and `Summary` exist (ListObject page, Properties). Saving to Excel 97-2003 is flagged as a
  "significant loss of functionality" when "Alternative text is applied to a table in this workbook"
  (https://support.microsoft.com/en-us/office/excel-table-compatibility-issues-1e9c9c83-bf17-41c7-b243-c48625a7a6ff,
  "Issues that cause a significant loss of functionality"). The same page lists table style and header-row issues as
  minor, and says of one case: "Although the formulas and text remain intact in Excel 97-2003, the range will no longer
  be in table format." Whether every table survives a save to `.xls` as a table is unverified.

### 4.5 Comparison

"D" = documented above; "inf." = inference; "unv." = unverified.

| Store | Capacity | User sees it | Sheet copied to another workbook | Save As `.xlsx`/`.xlsm`/`.xlsb` | Save As `.xls` | Save As CSV | Document Inspector | Readable without Xadd-in |
|---|---|---|---|---|---|---|---|---|
| Visible cells on the StationX sheet | 32,767 chars per cell (D) | Yes | Travel | Kept | Kept (unv. for tables) | Only the active sheet, no formatting (D, https://support.microsoft.com/en-us/office/save-a-workbook-to-text-format-txt-or-csv-3e9a9d6c-70da-4255-aa28-fcacf1f081e6) | Not touched | Yes |
| Hidden defined name | formula 8,192 chars (D); text constant 255 (unv.) | No (D) | Conflict dialog; which names travel unv. | Kept (inf.) | unv. | Lost (inf.) | Reported, not removed (D) | With any file reader (inf.) |
| Custom XML part | none found | No (inf.) | Left behind (inf.) | Kept (inf.) | unv. (binary note, D) | Lost (inf.) | Removed (D) | With any ZIP reader (D) |
| Very hidden sheet | cells (D) | No, cannot be unhidden from the interface (D) | Left behind (inf.) | Kept (inf.) | unv. | Lost (inf.) | Very hidden not mentioned (unv.) | Yes (inf.) |
| Custom document property | 255 chars per string (D) | In file properties (unv.) | Left behind (inf.) | Kept (inf.) | unv. | Lost (inf.) | Removed (D) | Yes (inf.) |
| `Worksheet.CustomProperties` | unv. | unv. | unv. | unv. | unv. | Lost (inf.) | unv. | unv. |
| `ListObject.Comment` | 255 chars (D) | unv. | Travels with the table (inf.) | Kept (inf.) | unv. | Lost (inf.) | Removed (D) | Yes (inf.) |

## 5. COM rules in Xadd-in

### 5.1 Releasing COM objects

- The rule is Rule 5 of `mbiXaddin/GUIDE/mbiXaddin — Conventions & Coding Rules.md` (`:263-326`): release in
  `finally`, check `IsComObject`, "One Release per Get — calling Release twice causes COM corruption", "Don't release
  `Globals.ThisAddIn.Application` — VSTO owns it" (`:305-308`). The reason given: a call such as
  `Application.ActiveWindow` "creates a **new RCW**", and unreleased wrappers can leave Excel hanging "as a ghost
  process" (`:298-301`). The table of what to release is at `:315-326`.
- The helper is `ComInterop.Release(object)` and `Release(params object[])`
  (`mbiXaddin/Infrastructure/Interop/ComInterop.cs:18-47`): it never throws, skips null and non-COM values, and repeats
  "Only pass objects WE obtained locally — NEVER the VSTO-owned roots" (`:12-14`). `ExportEngine.ReleaseCom` is a
  one-line wrapper over it (`ExportEngine.cs:456-463`).
- `WorksheetRenderer` follows the rule throughout: `WithRange` releases the range and both corner cells (`:104-128`);
  sheets and collections are released in `finally` (`:183-199`, `:213-224`, `:237-283`); the sheet `PrepareSheet`
  returns "is handed to the caller, which releases it" (`:16`), and DataExplorer does (`DataExplorerPanel.cs:511-514`).
- Gaps at `b3a4b11`: `RenderInternal` takes `sheet.Application` (`ExportEngine.cs:271`) and never releases it;
  `CreateSheet` takes `ActiveWorkbook` (`:1315`) and DataExplorer takes `_excelApp.ActiveWorkbook`
  (`DataExplorerPanel.cs:461`) without releasing them, although Rule 5's table says a stored `ActiveWorkbook` needs it
  (`Conventions & Coding Rules.md:320`).
- Long-lived references: today only the `Application` root is kept in fields (`StatusBarService.cs:42`,
  `UpdateCommand.cs:33`, `DataExplorerPanel.cs:51`; `WorksheetRenderer.cs:67` for the length of one write). StationX
  would be the first code to keep a `Workbook` across calls (for `AfterRemoteChange`, 2.5), and the rule has no
  category for a reference that is deliberately held.
- Microsoft on `ReleaseComObject`: "use the ReleaseComObject only if it is absolutely required"; once the count
  reaches zero, managed code "will be unable to access the RCW and will raise an InvalidComObjectException"; a shared
  wrapper means "if either one calls the ReleaseComObject method on the COM component, the other will be broken"
  (https://learn.microsoft.com/en-us/dotnet/api/system.runtime.interopservices.marshal.releasecomobject?view=netframework-4.8,
  Remarks).

### 5.2 Threading: Excel objects only on Excel's thread

- Microsoft: "Office runs in the main STA"; "Code in Office solutions always runs on the main UI thread"; a background
  thread's call "is automatically marshaled across the STA boundary" with "no guarantee that the Office application can
  handle the call at the time"; in Visual Studio Office solutions "COM interop converts all rejected calls to a
  COMException ("The message filter indicated that the application is busy")"; and managed modeless forms are
  supported but "should not be used on a background thread"
  (https://learn.microsoft.com/en-us/visualstudio/vsto/threading-support-in-office?view=vs-2022, sections "Knowledge
  required when using multiple threads", "Basic multithreading scenario", "Background threads that call into the Office
  object model", "Modeless forms").
- Xadd-in's mechanisms:
  - `Bootstrapper.CaptureContext` forces the WinForms `SynchronizationContext` into existence with a throw-away
    `Control` and keeps it (`mbiXaddin/Bootstrap/Bootstrapper.cs:873-890`). Start-up work runs in `Task.Run` and its
    finishing step resumes on a scheduler built from that context, with a critical log line if it is missing
    (`:122-150`).
  - `AddinStateService` captures the UI context in its constructor (`mbiXaddin/Core/AddinState.cs:478-480`) and
    `Notify` posts every change to it (`:676-717`); Rule 1 forbids subscribers to post again
    (`Conventions & Coding Rules.md:46-100`).
  - `StatusBarService.MarshalToUI` posts to the UI context when called off it, and drops the update when
    `Application.Ready` is false (`mbiXaddin/Infrastructure/UI/StatusBarService.cs:278-300`, `:286`).
  - Rule 9: `ConfigureAwait(false)` in services, `ConfigureAwait(true)` in UI code
    (`Conventions & Coding Rules.md:468-520`). The export wrappers depend on it to be back on Excel's thread before any
    interop call (`ExportEngine.cs:196-212`).
  - DataExplorer marshals its Excel write with `Control.Invoke` (`DataExplorerPanel.cs:429-439`).
  - Source-scanning tests reject two threading shapes: `async` with no `await`, and a telemetry payload built on the
    UI thread (`tests/TESTING.md:60-69`).
- A StationX window created on Excel's thread, with every read and write on that thread, fits all of these patterns.
  No code found calls Excel from a background thread on purpose (inference from the patterns above; not an exhaustive
  proof).

### 5.3 COM exceptions: busy, edit mode, generic errors

- Busy: `InteropConstants.IsExcelBusy` treats `RPC_E_SERVERCALL_RETRYLATER` (0x8001010A), `RPC_E_CALL_REJECTED`
  (0x80010001) and `VBA_E_IGNORE` (0x800AC472) as transient
  (`mbiXaddin/Infrastructure/Interop/InteropConstants.cs:30`, `:36`, `:42`, `:50-58`). Its comments tie the second to
  "editing a cell, showing a modal dialog, or rebuilding the ribbon" (`:34`) and the third to "a cell drag" (`:21`,
  `:40`). It is tested in `tests/Core.Tests/ExcelBusyRecognitionTests.cs:24-60`.
- Call sites: nine at `b3a4b11`, all "log and skip" (`Infrastructure/Icon/IconService.cs:935`, `:1049`, `:1294`;
  `UI/Notifications/NotificationUi.cs:203`; `mbiXRibbon.cs:651`, `:719`, `:835`, `:911`, `:1032`). For example
  `mbiXRibbon.cs:651-654` logs "State update deferred — Excel busy." and stops. The test's comment says "eleven call
  sites" (`ExcelBusyRecognitionTests.cs:14`) and the constants file says 7 (`InteropConstants.cs:8`); both are stale.
  No call site retries, and the export path catches no busy error: it reaches `ActionRouter`'s catch and shows "Export
  Failed" (`UI/Commands/ActionRouter.cs:409-416`).
- Retry: `MessageFilter` (`mbiXaddin/Infrastructure/UI/IOleMessageFilter.cs:39-139`) retries a call rejected with
  `SERVERCALL_RETRYLATER` for up to 3 s with a growing delay (`:47-51`, `:111-132`). It is registered on Excel's main
  thread at start-up (`ThisAddIn.cs:255`) and revoked at shutdown (`:300`). `Register()` is called with no logger, so
  `_logger` stays null (`IOleMessageFilter.cs:75-81`) and the timeout warning (`:124-127`) is never written.
- Microsoft on message filters: one is registered "for handling concurrency issues on the current thread. Only one
  message filter can be registered for each thread"
  (https://learn.microsoft.com/en-us/windows/win32/api/objbase/nf-objbase-coregistermessagefilter); it handles
  "incoming and outgoing COM messages while waiting for responses from synchronous calls"
  (https://learn.microsoft.com/en-us/windows/win32/api/objidl/nn-objidl-imessagefilter). Inference: Xadd-in's own
  object-model calls are made on Excel's thread, in Excel's apartment, so they are not waiting on a cross-apartment call
  and the filter never sees them; a refusal reaches the code at once as a `COMException` (unverified).
- Edit mode: while the user is typing in a cell, Excel refuses object-model calls (per Xadd-in's own comments above;
  which HRESULT an in-process call receives is unverified). `Application.Ready` "Returns True when the Microsoft Excel
  application is ready; False when the Excel application is not ready"
  (https://learn.microsoft.com/en-us/office/vba/api/excel.application.ready); Microsoft does not say it turns false in
  edit mode (unverified), though `StatusBarService.cs:286` uses it as exactly that gate. A modeless StationX window can
  take focus and clicks while a cell is in edit mode (unverified), so a window edit can be refused at the moment it is
  written.
- `0x800A03EC` is Excel's generic failure; Xadd-in names it only for a structure-protected workbook
  (`WorksheetRenderer.cs:164-165`). The same code is expected for a write to a locked cell (3.6) and for an invalid
  name (unverified).

### 5.4 How long work stays off Excel's thread today

- Start-up: the engine pipeline runs in `Task.Run` (`Bootstrapper.cs:148`) and only its finishing step comes back to
  the UI thread (`:149-150` onward).
- DataExplorer (developer path): the SQLite read runs in `Task.Run` (`DataExplorerPanel.cs:419-420`); the array build
  and the whole Excel write run on Excel's thread (`:430-439`, `:457-516`).
- ExportEngine (the user's export): only the registry priming runs in `Task.Run` (`ExportEngine.cs:225`). The SQLite
  read (`LoadFromSqlite`, `:1262-1297`), the array build and every interop step run on Excel's thread, called straight
  from `RenderToSheet` (`:107-119`) after the `await` resumes there (`:207-211`). Excel is blocked for the whole export;
  the guards cap the worst cases (AutoFit above 5,000 rows, WrapText above 1,000 rows, the 100,000-row cap and
  5,000-row blocks; 1.2 and 1.3).
- Microsoft: "In general, Word, Excel and PowerPoint are not responsive to user interaction while add-in or macro code
  is being run" (AutoSave page, "Issue 1").
- Because Xadd-in never reads cells (1.1), it has no precedent for the pattern StationX's calculation needs: read on
  Excel's thread, compute on another thread, write back on Excel's thread, with the tables free to change between the
  read and the write (the fingerprint of 2.4 is what can detect that).

## 6. Writing result sheets as values with a stamp

### 6.1 What exists and can be reused

| Need (ruling 3) | What exists | Lines |
|---|---|---|
| A sheet to write into, refused clearly when the workbook structure is protected | `PrepareSheet`: delete and re-add when `replaceExisting`, otherwise a unique " (n)" name; the shared message | `WorksheetRenderer.cs:154-178`, `:44-52` |
| Empty an existing sheet | `ClearSheet`: deletes every ListObject, turns AutoFilter off, tries `Unprotect()`, then `Cells.Clear()` | `:208-235` |
| Bulk value writes | `WriteHeaderRow`, `WriteDataBlock` (always from column 1), `WriteColumnValues` | `:299-343` |
| A table over the results | `CreateTable` (a name that fails is swallowed), style, filter buttons | `:349-410` |
| Column widths | AutoFit guarded at 5,000 rows, or fixed widths per data type | `:416-457`; `ExportEngine.cs:748-819` |
| Number formats per data type | `#,##0.00`, `0.00%`, `#,##0`, `dd/MM/yyyy`, applied per column after the table | `ExportEngine.cs:652-697`, `:821-835` |
| Banner rows above and below the table | merged rows with text from metadata | `ExportEngine.cs:1013-1017`, `:1025-1156` |
| Right-to-left sheets | `DisplayRightToLeft` from metadata | `ExportEngine.cs:387-390` |
| Fast-write scope | `BeginFastWrite` | `WorksheetRenderer.cs:58-98` |

### 6.2 What does not exist

- No stamp. The banners print text from metadata (`EXPORT_CONFIG.FooterText`, `ExportEngine.cs:1013-1017`;
  `ApplyFooter`, `:1057-1075`); nothing writes a date, a version or a hash into a sheet. The one stamp-and-hash
  precedent lives in SQLite: `_SYS_SYNC_STATE` gets "version + hash + tier + row count (only on a committed write)"
  (ETL guide `:245`).
- No page setup: no `PageSetup`, `PrintArea`, `PrintTitleRows`, `Orientation`, `FitToPages` or header/footer code in
  any `.cs` file. `PrintArea` appears only as a future idea in comments
  (`mbiXaddin/Core/Entities/TableDefinitionEntity.cs:820`, `:902`). No `PrintCommunication` handling.

### 6.3 Rewriting a result sheet: in place, or delete and re-add

- `replaceExisting: true` deletes the sheet and adds a new one at the end (`WorksheetRenderer.cs:171-175`, `:259-283`),
  relying on `DisplayAlerts` being off (`:261`, `:84`): "When you delete a Worksheet object, this method displays a
  dialog box that prompts the user to confirm the deletion", unless `DisplayAlerts` is false
  (https://learn.microsoft.com/en-us/office/vba/api/excel.worksheet.delete, Remarks).
- A deleted sheet takes with it its place in the tab order (the new sheet goes last, `:180-206`), its tab colour, page
  setup and frozen panes, and every reference into it: formulas elsewhere that pointed at the old Points sheet turn
  into #REF!, the error Microsoft describes for a formula that refers to a cell that is no longer valid, most often
  after referenced cells are deleted (https://support.microsoft.com/en-us/excel/how-to-correct-a-ref-error; the
  whole-sheet case is an inference).
- Clearing in place (`ClearSheet`) keeps the sheet, its tab and its position (and probably its page setup:
  unverified), but `Cells.Clear()` also clears formats, and it deletes *every* ListObject on the sheet, including one a
  user added (`:213-224`).
- Values only: `Value2 = object[,]` of doubles and strings; Excel holds doubles to "15 digits of precision" (3.9). No
  formulas, so the calculation mode does not matter (3.7). Each write clears Excel's undo stack (3.1).
- Activation: `FreezeTopRow`, `FreezePanesAt`, `ApplyTableUxConfig` and `SelectFirstCell` call `sheet.Activate()`, and
  `FreezePanesAt` also `Select()` (`WorksheetRenderer.cs:467`, `:492`, `:498`; `ExportEngine.cs:399`, `:1158-1165`).
  That moves the user to the result sheet; for a rewrite started from the StationX window it pulls the user away from
  the sheet they were on. Microsoft: "Selecting and activating objects is more processing intensive than referencing
  objects directly" (performance page, "Avoid selecting and activating objects").
- Custom number formats are a limited resource: "Number formats in a workbook: Between 200 and 250, depending on the
  language version of Excel that you have installed" (limits page).

### 6.4 Page setup for printing

- `PrintCommunication`: "Set the PrintCommunication property to False to speed up the execution of code that sets
  PageSetup properties", then True "to commit all cached PageSetup commands"
  (https://learn.microsoft.com/en-us/office/vba/api/excel.application.printcommunication, Remarks).
- `PrintArea` and `PrintTitleRows` are strings in "A1-style" notation "in the language of the macro"; `False` or ""
  turns them off; "If you specify only part of a row or rows, Microsoft Excel expands the range to full rows"
  (https://learn.microsoft.com/en-us/office/vba/api/excel.pagesetup.printarea and
  https://learn.microsoft.com/en-us/office/vba/api/excel.pagesetup.printtitlerows, Remarks). Microsoft's examples
  build them from `Range.Address`.
- Scaling: `PageSetup.Zoom` is "a percentage (between 10 and 400 percent)"; "If this property is False, the
  FitToPagesWide and FitToPagesTall properties control how the worksheet is scaled"
  (https://learn.microsoft.com/en-us/office/vba/api/excel.pagesetup.zoom, Remarks).
- Header and footer codes: `&D` "Prints the current date", `&T` "Prints the current time", `&P` page number, `&N`
  "total number of pages", `&F` document name, `&A` sheet tab name, `&Z` file path
  (https://learn.microsoft.com/en-us/office/vba/excel/concepts/workbooks-and-worksheets/formatting-and-vba-codes-for-headers-and-footers).
  `&D` and `&T` give the print time, not the calculation time, so a calculation stamp in a footer has to be literal
  text written at calculation time (inference from "current date"). A length limit for header and footer text was not
  found (unverified).
- Page setup belongs to the sheet, so deleting and re-adding the sheet (6.3) loses it.

### 6.5 The stamp and the fingerprint as written values

- A stamp in cells is visible, prints, travels with the sheet and reads without the tool; on an unlocked sheet
  (ruling 2) the user can also edit it, so on its own it proves nothing (inference).
- The input fingerprint ties the results to the tables they came from; it needs the same canonical text form as 2.4
  (G17, invariant culture) and `HashUtility.Sha256Hex`.
- A time written as text in a fixed format (for example ISO 8601) does not depend on the date number format or the
  regional date order; a date written through `Value2` is a serial number displayed by the cell's format (3.8)
  (inference).

## 7. Risks, and the questions a spike must settle

### 7.1 Risks to the rulings

| # | Risk | Ruling at stake | Evidence |
|---|---|---|---|
| R1 | **Every window edit clears Excel's undo stack.** A user who edits in the grid and then once in the window loses Ctrl+Z for the grid edits. If a plain read also clears it (not known), an open window would take Ctrl+Z away entirely, because the window re-reads on every change. | 2 (undo split; re-read at once) | 3.1: documented for VBA, reported for Interop; reads undocumented |
| R2 | **Some manual changes raise no `Change`**: remote co-author edits (documented), recalculation (documented), table rename, sheet rename, probably filter and the resize handle, possibly sort, anything written with events off, anything done where Xadd-in is not running. An event can only be a trigger; the re-read with a fingerprint is the guarantee. | 2 (manual edits read and checked) | 2.2, 2.3, 2.4 |
| R3 | **The re-entrancy guard is application-wide.** `EnableEvents = false` also silences other add-ins and macros, and a crash between off and on leaves events off for the session. Whether it even stops events reaching a COM add-in's own handler is not documented. | 2 (own writes must not look like manual edits) | 2.5, 3.2 |
| R4 | **A table can be lost by name.** Table names share the workbook's name space, the user can rename them, and Xadd-in's renderer keeps Excel's automatic name silently when naming fails (`WorksheetRenderer.cs:372-376`). | 1, 2 | 1.4, 2.3, 4.1 |
| R5 | **Hidden metadata can disappear without notice**: the Document Inspector removes custom XML parts, document properties and table comments; CSV keeps only the active sheet; `.xls` may turn tables into ranges and drops table alt text. | 1 (mailing the file mails the project) | 4.2 to 4.5 |
| R6 | **"Written at once" meets files that cannot take or keep a write**: Protected View (not editable, outside the Workbooks collection), read-only files (edits lost on close), AutoSave (every write saved, no way back), legacy shared workbooks (no tables at all). | 1, 2 | 3.3 to 3.5 |
| R7 | **A write can be refused while a cell is in edit mode**, and Xadd-in has no retry anywhere; the message filter probably does not cover in-process calls. | 2 (each edit written at once) | 5.3 |
| R8 | **Regional settings**: numbers that arrive as text; a fingerprint that depends on culture or on 32-bit versus 64-bit formatting ("R" can fail to round-trip on .NET Framework; Microsoft recommends G17). | 2 (same checks everywhere), 3 (fingerprint) | 2.4, 3.8 |
| R9 | **Rewriting Report and Points** by delete-and-re-add breaks every reference into them (#REF!) and loses page setup; clearing in place deletes every table on the sheet; the renderer's freeze and select steps pull the user to the result sheet. | 3 | 6.3 |
| R10 | **Held COM references**: an `AfterRemoteChange` subscription needs a `Workbook` reference held for the workbook's life; if it is collected or over-released, events stop with no error. | 2 | 2.5, 5.1 |
| R11 | **No Excel test harness exists.** The Excel layer can only be tested by hand or by a separate automation harness; the repository's own rule is to lift each decision into a pure class and test that (`tests/TESTING.md:36-58`). | all | 2.1 |

### 7.2 Questions for the spike

Each question names its test. All run in both 32-bit and 64-bit Excel unless noted.

1. **Does `SheetChange` fire for every way a table cell can change, and with what `Target`?** Log `Sh.Name`,
   `Target.Address`, `Target.Areas.Count` and call count for each row of 2.3, plus: Ctrl+Enter into a multi-cell
   selection; Delete on a multi-area selection; typing in the row just below the table (auto-expand); paste that
   extends the table; cut and drag of cells; Find and Replace; a data-validation drop-down; insert and delete rows
   from the table's own menu and from the sheet's row headers; sort from the header drop-down and from Data > Sort;
   filter on and off; the resize handle; header rename; table rename; sheet rename and move.
2. **Which operations clear Excel's undo stack?** Make three manual edits, run one operation from a ribbon button and
   once more from a modeless window, then press Ctrl+Z. Operations: `Value2` read of a table; `Value2` write of one cell;
   `ListRows.Add`; `Application.Intersect`; reading `ListObject.Range.Address`; a selection change; setting
   `Application.StatusBar`; toggling `ScreenUpdating` and `EnableEvents`; writing a hidden name, a custom XML part, a
   document property, `Worksheet.CustomProperties`, `ListObject.Comment`; `Range.Calculate`.
3. **Can the window's edits get an entry in Excel's own Undo list** through `Application.OnUndo` from a VSTO add-in
   (for example via a one-line macro stub or an XLL command)? Decides whether the user meets one Undo or two.
4. **Does `EnableEvents = false` stop `SheetChange` reaching Xadd-in's own handler?** And is `SheetChange` raised
   synchronously inside the `Value2` assignment (so an "own write" flag set around the call is enough), or later?
5. **Remote changes**: two signed-in Excel sessions co-authoring one OneDrive file, AutoSave on and off. Does
   `SheetChange` fire for remote edits (Microsoft says not by default)? How soon does `AfterRemoteChange` fire? Are
   custom XML parts, document properties and hidden names merged like cells? (Needs a Microsoft 365 account; once,
   64-bit is enough.)
6. **Protected View**: can table values be read through `ProtectedViewWindow.Workbook`? What does `ActiveWorkbook`
   return while a Protected View window is in front? What is the event sequence when the user clicks Enable Editing?
7. **Edit mode and busy**: with a cell in edit mode, write from the modeless window and from a WinForms timer. Which
   HRESULT, at once or after about 3 s (is `MessageFilter` involved at all)? Is `Application.Ready` false?
8. **`Value2` shapes**: 1-based `object[,]` for several cells, a scalar for one; error cells as `Int32` (which
   values, including #SPILL! and #CALC!); `DataBodyRange` of an empty table (null or one empty row); filtered rows
   included; text with a leading apostrophe; booleans; dates as doubles.
9. **Regional settings**: on a comma-decimal Windows locale, and with Excel's `UseSystemSeparators` off, do doubles
   round-trip exactly through `Value2`? What do pasted `12.5` and `12,5` become?
10. **Fingerprint**: does G17 with `CultureInfo.InvariantCulture` give identical text for the same values in 32-bit
    and 64-bit Excel? What does hashing a realistic project cost (measure, for example 2,000 rows by 10 columns)?
11. **Performance**: the `SheetChange` handler's cost per keystroke-sized edit against N StationX tables (and with no
    StationX table in the workbook, which must cost nearly nothing); a full re-read and re-check after each change;
    the Report and Points rewrite (values, formats, page setup) with and without `BeginFastWrite` and
    `PrintCommunication = false`.
12. **Table identity and copies**: what happens to table names, sheet-scoped names, `Worksheet.CustomProperties` and
    `ListObject.Comment` when a StationX sheet is copied inside the workbook, into another workbook that already has
    StationX tables, and when the workbook is saved as `.xlsx`, `.xlsm`, `.xlsb` and `.xls`? Does a table the user
    renamed keep its comment and custom properties, so it can be found again?
13. **Metadata survival**: fill in every "unv." cell of 4.5 (save and reopen in each format; Document Inspector on a
    very hidden sheet; Name Conflict behaviour).
14. **Result sheets**: does `ClearSheet` keep page setup? Can freeze panes be set without activating the sheet? What
    happens to another sheet's formulas pointing at Points under each rewrite method?
15. **Workbook lifetime**: does `WorkbookBeforeClose` fire before the "save changes?" prompt (commonly reported,
    unverified), and if the user then cancels, do the held `Workbook` reference and its `AfterRemoteChange`
    subscription survive? Does releasing on close leave no Excel process behind? Does the subscription survive hours of
    normal use alongside the exports' release-per-get code?
16. **Manual calculation**: in manual mode, confirm that `Value2` of a formula cell in a StationX table is stale, and
    whether `Range.Calculate` on that table alone clears the undo stack (see question 2). In "Automatic except for data
    tables", confirm that such a cell is recalculated as in automatic mode, so its value is not stale.
17. **`UserInterfaceOnly` after reopening** in current Excel: only if StationX ever protects a result sheet.

Effort, as an estimate (not measured): about 4 to 6 working days for one developer for questions 1 to 4 and 6 to 17
in both bitnesses, plus about 1 day for question 5, which needs a Microsoft 365 account and a second signed-in
session.
