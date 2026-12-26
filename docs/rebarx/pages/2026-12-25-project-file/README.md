# RebarX's project file: start, save, open, and the way to Excel and back

A design, 2026-12-25, approved by the owner on 2026-12-26 (section 9). Nothing here is built. The build waits for the web-window test of PR #1955 and the owner's choice of window.

- **The drawn page for the owner:** [index.html](index.html), in Arabic, with pictures of RebarX's shipped window.
- **The mock-up:** branch [`mock/project-file`](https://github.com/muhammadbayoumi/Xadd-in/tree/mock/project-file), which never merges.
- **The measurements and the trial reader and writer:** [study/](study). They are a study's harness, not product code.

## 1. The owner's decisions this stands on

| Decision, 2026-12-25 | Recorded |
|---|---|
| The project file is `.xlsx`. RebarX reads and writes it itself, with no Excel. | [#1955 -8066818049](https://github.com/muhammadbayoumi/Xadd-in/pull/1955#issuecomment-8066818049) |
| Entry starts with no tables. A Save button. Open a file, the open workbook, or all of them. RebarX keeps only what its own tables hold. | [-8066988426](https://github.com/muhammadbayoumi/Xadd-in/pull/1955#issuecomment-8066988426) |
| One window lists every project. This replaces option A of #1189. | [-8067072874](https://github.com/muhammadbayoumi/Xadd-in/pull/1955#issuecomment-8067072874) |
| The window shows only the products that run in that program. | [-8067216863](https://github.com/muhammadbayoumi/Xadd-in/pull/1955#issuecomment-8067216863) |
| One program in front at a time. The window is a product of its own. | [-8067749715](https://github.com/muhammadbayoumi/Xadd-in/pull/1955#issuecomment-8067749715) |
| Data moves when the user switches, not live, and the same way in every host. | [-8067807415](https://github.com/muhammadbayoumi/Xadd-in/pull/1955#issuecomment-8067807415) |

Words used below: a **host** is the program the window runs in (Excel, Civil 3D, Revit). A **product** is what runs in the window (RebarX). A **project** is one piece of work, saved as one `.xlsx` file.

## 2. The design in short

1. While a project is open, the window holds it in memory. The file is read whole when it opens and written whole when it is saved. Nothing is written to a file or a workbook at each edit.
2. Data moves at three moments only: **Open in Excel**, the window coming back in front, and **Save**.
3. Every host has the same route: write the `.xlsx`, open it in Excel, read it back after a save. The Excel add-in adds one thing: it reads and writes a workbook that is open in the same Excel, without waiting for a save.
4. One reader and one writer of our own, with no added library.
5. One independent window, with its own taskbar button, lists the projects. Excel's window is minimized, never hidden. Work that is not saved comes back the next time the window opens.
6. A product receives its project when it is opened. No service takes "the active workbook".
7. Each product has its own workbook. A new project always makes a new one, even when the open workbook is empty (4.10).

## 3. What main does today (d2809925)

- RebarX's tables in the open workbook are the only home of a project. A press with no workbook open is refused (`AnchorRefusal.NoWorkbook`, `AnchorRules.cs`).
- The window is owned by the workbook's Excel window and has no taskbar button (`ShellHost.cs`, `ShellWindow.cs`).
- Edits go through `ITableStore`, to `ExcelTableStore`. `InMemoryTableStore` already keeps the same promises, and the gallery and the tests use it.
- `platform/mbi.platform/Editing/` (30 files, 7,048 lines) holds the schemas, snapshots, edits, table diff and creation plan. It uses only the base class library and `IContentHasher`, but it sits in a net48-only assembly.
- Only five RebarX files use a workbook: `RebarXModule`, `RebarXContent`, `RebarXCreate`, `RebarXCalculate`, and `RebarXDrawingTab` for the PDF's name (line 1112). `RebarXContent`'s constructor already takes its reader, store, result sheets and hasher as separate arguments.

## 4. What this settles

### 4.1 One route for every host

| Moment | Every host | What the Excel add-in adds |
|---|---|---|
| **Open in Excel** | Save if something changed, open the file in Excel, minimize the window. A project with no file asks for its name and place first, once: that is its first save, and the file holds its rows. | **For a project that has a file, it does not save first.** The file is opened in this Excel if it is not open yet, its cells are read and joined, and only the window's changes are written to them. The file is not rewritten, so its other sheets stay, and the project stays unsaved. |
| **Back to the window** | Read the file again if it changed since. | Read the open workbook's cells, saved or not. |
| **Save** | Write the file (4.3). | If the workbook is open in this Excel, write the changes and the result sheets to it, then `Workbook.Save`. No lock, and every other sheet stays. A workbook that never had a file gets the name the user gives, through Excel, so it stays one project. |
| **Open** | A chosen file. | Also a workbook open in this Excel, or all of them. |

**The window minimizes to its own taskbar button; it does not disappear.** The owner asked for the window to be hidden and to come back from the RebarX button. Minimizing gives both. In Civil 3D or Revit the user is then in Excel, which has no RebarX button there, so the taskbar button is the way back. The data is read whenever the window comes back in front, whichever way it came.

**What is being typed is finished first.** Save, Open in Excel and closing the window or a project all start by asking the page to finish the open cell and the "New pile type" row, as Calculate and Export do today (`EndTypedRow`). A row that cannot be finished stops the action and says why. Excel's own closing cannot be stopped, so there such a row is not kept, and the banner that brings the work back says so (4.4).

**Two versions are remembered, not one:** what the file held when it was last read or written, and what the open workbook held when the window last read it or wrote to it. A file is compared with the first only, a workbook with the second only. So a workbook closed in Excel without saving takes nothing from the window: the project keeps what it holds and stays unsaved. **When Excel saves that workbook** (`WorkbookAfterSave`), the file now descends from what the workbook held, so the first version becomes the second. A row deleted in Excel and saved there therefore stays deleted.

This happens only when the save succeeded (the event's `Success`) and the workbook is still at the project's own path. **Save As in Excel makes another file.** The project keeps its own file and what it holds, and the open workbook stops being its workbook, as if it had been closed. Pressing RebarX in the new file opens it as a project of its own. A project with no file yet takes the first path its workbook gets. [Microsoft's page](https://learn.microsoft.com/en-us/office/vba/api/excel.application.workbookaftersave) does not say how the event behaves for a failed save or a Save As, so task 14 starts by measuring both.

The second version moves forward with every read and every write, table by table, so a value read from Excel and then changed back in the window is the window's change. It is dropped when the workbook closes: a workbook opened again is compared with the file's version, like any newly opened file.

When Excel refuses a table, the rest wait, `Workbook.Save` is not called, and the banner says which.

`Workbook.Save` also saves whatever else the user changed in that workbook. The window says so: "Excel saved Tower A.xlsx with everything changed in it."

**The join** compares the remembered version, the window's and Excel's. `TableDiff` gives every case it needs:

| What `TableDiff` finds | On one side only | On both sides |
|---|---|---|
| A changed cell | It is taken | Excel's value is used. The banner names the cell and both values, with a button that puts the typed one back. From four cells on, it names three and counts the rest, with one button for all. |
| An added row | It is added | The same new key on both: joined cell by cell, by the line above |
| A deleted row | It is deleted | Deleted here, changed there: the changed row stays, and the banner says so |
| A renamed key (`Rekeyed`) | It is taken, and the other side's changes to that row follow it | Two different names: Excel's, named in the banner |
| A blank or repeated key | The table is taken from the side that changed | Excel's table, with the window's changed rows added after it and named |

**Zone tables are joined by type, not by row.** A zone's key is its type and its number, and a zone inserted at the top renumbers the rest. So when one side changed which zones a type has, or their order, that type's zones are taken from it whole. If the other side had changed anything in that type, the banner names the type and what was dropped. When both changed which zones there are, Excel's are used, with the same banner.

No value changes silently: the owner's rule (#1839). Both sides can change only if the user goes around the button, for example from the taskbar, so a conflict is rare. Two programs with the same project open, such as Excel and Civil 3D, meet the same rule at their next save.

What a hand-over brings in is treated as `EditService` treats a change made by hand in Excel today: Undo in the window still undoes the window's own steps, and it refuses a step whose cells changed since.

*Sources:* the owner's -8067749715 and -8067807415. `Workbook.Save`: [Microsoft](https://learn.microsoft.com/en-us/office/vba/api/excel.workbook.save).

### 4.2 What the file holds

- **The ten input tables**, one sheet each, laid out as `TableSheetLayout` lays them out today: title in A1, description in A2, headers in row 4. Tables are found by their table name, ignoring case, as `ExcelTableStore.Find` does now. So the files of today, and the 21 case workbooks, open as they are.
- **The result sheets** (`RebarX_BBS` and its two mass tables) with their stamp, written as output and never read as input. **Save calculates first**, so a saved file never holds an old bar schedule. If the project cannot be calculated, the sheet is written with the reason in place of the rows, and the inputs are saved all the same. In an open workbook the sheets go through today's result-sheet writer, with its refusals for a sheet the user has changed: the inputs are then saved, and a banner says that the bar schedule was not, and why. A save made in Excel itself does not calculate, so the sheet's stamp shows the earlier time until the window saves again. Opening a file calculates in memory, and writes nothing.
- **The format version**, in the custom document property `RebarX.FileFormat` = 1. Excel keeps it through its own save (measured).

| The file | What happens |
|---|---|
| No mark | One of today's files. It is read as version 1. |
| The same version | It opens. |
| A newer version | It opens read-only, and a banner says why. It is never saved over. |
| An older version | From version 2 on, the reader turns it into the current one in memory, and the next save writes the current one. The owner is the only user until launch, so there is nothing to convert now. |
| A table is missing | It starts empty, or in its starting row for Settings, and a banner names it. |
| A column is missing or a value cannot be read | It is reported as main reports it today, and the drawing goes on (#1839). |
| No table of a product in this host | It is not opened. The Projects page says so. |
| RebarX's tables beside another product's, from before 4.10 | It opens as RebarX's project. The other tables are not looked for. They stay when Excel saves the file, and are lost when the window writes it, as the notice below says. Once StationX makes its own workbook ([#1961](https://github.com/muhammadbayoumi/Xadd-in/issues/1961)), new files cannot reach this state. |
| A column of RebarX's own tables that this build does not know | It is kept as it is and written back. Release builds leave 16 input columns out (`RebarXTables.IsLeftOut`), so a file from a Developer build must not lose them. |

**The reader takes files that Excel or other programs wrote.** It reads shared and inline text, Strict and Transitional names, both date systems and a table with only its blank first row. A formula inside a RebarX table is read by its last value, and the next save from the window writes that value. A formula with no saved value is reported, never read as blank. The reader refuses DTDs and limits each part's size, since a file can come from outside. The writer writes text that starts with `=` as text.

**The version goes up whenever a table or a column is added or changes its meaning.**

**What RebarX does not keep.** Other sheets, charts, formulas inside its tables, and formats are lost when the window writes the file itself. They stay when Excel saves it. **The owner's choice, 2026-12-26:** the save asks nothing, and no code looks for what the user added, since the file exists to hold RebarX's data ([#1956 -8084830878](https://github.com/muhammadbayoumi/Xadd-in/issues/1956#issuecomment-8084830878)). A fixed notice says it instead, in two places:

- the start page: "Each project is saved as one .xlsx file. Anything else you add to that file is not kept."
- the file, at the end of the first sheet's description line (A2), after the words and units it holds today: "RebarX keeps only its own tables in this file."

### 4.3 Saving, and a file Excel holds

Measured with Excel 16.0 (build 20625), a file it has open:

| Action from outside Excel | Result |
|---|---|
| Read, sharing read and write | Works. It gives the last saved content. |
| Read, sharing read only | Refused |
| Write, `File.Replace` or `File.Move` onto it | Refused |
| `File.Replace` when refused | The original and the new copy are both intact |
| `File.Replace` after Excel closes the file | Works, and the old file stays under the backup name |

So **Save** writes a temporary file in the same folder, then puts it in place with `File.Replace`, **always with a backup name**. Without one, Windows can fail half-way and leave no original ([error 1176](https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-replacefilew)). After a failure:

1. The window checks that the original is there and whole. If it is missing, the backup is put back.
2. Only then is the temporary file deleted. If neither the original nor the backup is there, the temporary file stays, and the banner names it.
3. The project stays unsaved, and a banner says why, with **Save again** and **Save as…**. A locked file, a read-only folder, a lost network drive and a full disk each have their own sentence.

After a success the backup is deleted. A new file, Save as… to a new name, and a file that was moved or deleted have nothing to replace, so they use `File.Move`.

If the file changed on disk since it was opened, Save first reads it and joins it by the rule in 4.1.

All three files must be on one volume (the same page), which is why they share the folder. A workbook on OneDrive or SharePoint that is open in Excel has a web address, not a path, so it is read and saved through Excel.

### 4.4 Unsaved work

- **Closing the window or a project** asks **Save**, **Don't save** or **Cancel**. With several unsaved projects it asks once and names them. A project with no file asks for its name next, and cancelling that keeps the window open with that project still unsaved. Cancel is the first focus and the default, as in every card (Q6 6A, #778).
- **A recovery copy** of each unsaved project is written to the add-in's own local folder, 2 seconds after the last change. The 2 seconds is this study's own number; writing a case took 3 to 6 ms. With it are kept the path of its file, both remembered versions (4.1), the time, and the owning process with its start time, since Windows uses a process number again. A copy whose process is still running is left alone. It is deleted after a save, and after Don't save.
- **Excel closing asks nothing.** The owner's choice, 2026-12-26 ([#1956 -8084860121](https://github.com/muhammadbayoumi/Xadd-in/issues/1956#issuecomment-8084860121)). The add-in's window ends with Excel, so the copy is written at once and the projects come back, still unsaved, the next time the window opens. A file sent to someone before that lacks the last changes, which the question told the owner. Excel still asks its own question about a workbook with cells that are not saved. A question of RebarX's there cannot be trusted: Excel tells an add-in that a workbook is closing before it asks its own save question ([Microsoft](https://learn.microsoft.com/en-us/office/vba/api/excel.workbook.beforeclose)), so the user can still cancel and stay, and closing the last workbook does not always close Excel. A crash and a shutdown of Windows take the same path.
- **What comes back** is shown with its changes, and a banner: "Tower A has unsaved changes from 10:42.", with **Save** and **Discard…**. If a row being typed could not be finished when Excel closed, it adds: "The row being typed was not kept." Discard asks once, then shows the file as it was saved; a project with no file closes. If the file changed meanwhile, it is joined by 4.1.
- **The same file opened twice** goes to the project that is already open.

### 4.5 Minimizing Excel

Only the Excel window that the press came from is minimized. Since Excel 2013 each workbook has its own window ([Microsoft](https://learn.microsoft.com/en-us/office/vba/excel/concepts/programming-for-the-single-document-interface-in-excel)). Measured: `Window.WindowState = xlMinimized` minimizes that workbook only, and a second one stays as it was. Another workbook may hold the coordinates the user is copying from.

The window puts back only what it minimized, in the state it was in: at **Open in Excel**, and when the window closes. Excel is never made invisible, so a crash cannot leave an Excel that nobody can see. 

**Which project a press shows:**

| The workbook the press came from | What shows |
|---|---|
| Holds RebarX tables | Its project. It is opened if it is not in the list yet. |
| Holds none, or no workbook is open | The project that was last in front, or the start page |

### 4.6 The window stands alone

- **No owner.** Windows hides an owned window when its owner is minimized, and destroys it with its owner ([Microsoft](https://learn.microsoft.com/en-us/windows/win32/winmsg/window-features)).
- **Its own taskbar button.** `ShowInTaskbar` with `WS_EX_APPWINDOW`, and an application id of the window's own, or Windows groups it under Excel's button ([Microsoft](https://learn.microsoft.com/en-us/windows/win32/shell/appids)). Pinning is prevented, because a pinned button would start Excel and not RebarX. That property is set before the id, and all of them are cleared before the window closes.
- **One window in each running host.** A second press brings it to the front.
- **Names.** Two files with one name show their folder too: "Tower A (Zone 2)". A long name is cut at its end, with the whole in the tooltip, as a page title is today. Excel cannot open two workbooks with one name, so Open in Excel then says: "Excel can't open two files named Tower A.xlsx. Close the other one first."

**Keys.** Ctrl+S saves, Ctrl+N makes a project, Ctrl+O opens one. On the Projects page Enter opens the row and Delete closes it, with its question. Tab goes through the top row in the order it is drawn: Open in Excel, Save, the page's action. Excel takes every key on its thread for itself, and the shipped `NativeKeyRoute` already gives the window its own keys while it is in front, so Excel's Ctrl+S does not change. None of the three is used in the window today.

### 4.7 Every action stays with its project

There is no "current project" in any service. A product gets its project object when the project opens and keeps it. Its tables, calculation, results, export and messages all come from that object. A guard test fails the build when RebarX's assemblies name `WorkbookRef` or a workbook contract.

The window shows whose it is: **Tower A / Pile types** in the top row and the project's name in the tree. At the smallest size, where the top row has no room for a title, the status line names it.

### 4.8 The library: our own small reader and writer

`System.IO.Compression` and `System.Xml` are part of both .NET Framework 4.8 and .NET 8. A trial of 205 lines read and wrote all 21 case workbooks on both, with every value the same. An independent reader (openpyxl) found 0 differences, and Excel opened all 42 written files with no repair.

| Library | Licence | Why not |
|---|---|---|
| ClosedXML 0.105.1 | MIT | 8 direct packages on .NET Framework, one under a split licence (SixLabors.Fonts) |
| EPPlus 8.7.4 | Polyform Noncommercial | Not free for commercial use |
| NPOI 2.8.2 | Apache-2.0 source; its binaries carry a maintenance-fee agreement | 13 packages, and the fee |
| MiniExcel 2.0.1 | Apache-2.0 | Its repository was archived on 2026-12-14 |
| DocumentFormat.OpenXml 3.5.1 | MIT | It gives the file's parts, not tables. **It is the fallback**, and it may check our files in tests. |

The add-in already took this path for PDF (its own writer, #1106). Excel's own test stays: every written case opens in Excel with no repair.

### 4.9 Where the code goes

```
mbi.window.core     net48 + net8.0   layout as data: pages, groups, banners. Exists. Knows no product and no file.
mbi.project.core    net48 + net8.0   new. Editing/ and Validation/ moved unchanged, the project, the list of projects,
                                     the join, the .xlsx reader and writer, saving, recovery. No UI.
mbi.drawing.core    net48 + net8.0   new. The drawings' geometry, moved from mbi.platform/Drawing. No UI.
mbi.platform        net48            the window in WinForms, and what paints a drawing or writes its PDF.
mbiXaddin           net48            Excel's side: the hand-over, the open workbooks, minimizing, which products this host has.
modules/rebarx      core             the calculations. Unchanged.
                    project          new, net48 + net8.0. RebarX's half with no UI: its tables, results, checks and pages as data.
                    ui               what draws them.
```

**If the window becomes a web page**, `mbi.platform`'s window is replaced, and so are the parts of `mbi.rebarx.ui` that make its controls (`RebarXContent`, `RebarXDrawingTab` and `RebarXIssuesTab`, 3,526 lines, hold most of them today; 40 of that assembly's 50 files build with no UI, section 8). `mbi.project.core`, `mbi.rebarx.project`, the calculations and the file stay. That is why nothing that draws is built before the test.

The assembly's name is an engineering name and can change.

### 4.10 Each product has its own workbook

The owner's rule, 2026-12-26 ([-8085020872](https://github.com/muhammadbayoumi/Xadd-in/issues/1956#issuecomment-8085020872), simplified in [-8085045215](https://github.com/muhammadbayoumi/Xadd-in/issues/1956#issuecomment-8085045215)). RebarX and StationX never share a file.

| Moment | What RebarX does |
|---|---|
| **New** | The project starts in the window. Its first save makes a new workbook, under the name and place the user gives. |
| **Open in Excel**, for a project with no file | It asks for the name and place first, then makes that new workbook with RebarX's tables and opens it. |
| The open workbook is empty, or holds no RebarX tables | Nothing is written to it. No step adds RebarX's tables to a workbook that is not a RebarX project. |
| **Open**, or the workbooks open in Excel | An existing file is used only when it holds RebarX's tables and the user opens it, from the menu or by pressing RebarX in it (4.5). |
| **Save** | It goes to the project's own file. |
| A first save or **Save as…** onto a file that exists | Windows asks before replacing it, and RebarX looks at nothing in it. The one exception is the file of another project open in the window: replacing it would make that project's next save join two different projects. It is refused by its path: "Ramp.xlsx is open here as another project. Save under another name, or close that project first." |

**No code looks for another product's tables, and there is no message about them.** So a file from before this rule that holds both gets no protection. That follows from the rule, and the coordinator recorded it with the owner's words.

On main today, Choose element › Pile (`RebarXCreate`) still creates the tables in the open workbook. It leaves with task 12. Changing it before then would be work that task 12 throws away, so this study leaves it. StationX's half is [#1961](https://github.com/muhammadbayoumi/Xadd-in/issues/1961).

A project belongs to one product. When a second product takes this window, New has to ask which one; that is drawn at that product's turn.

## 5. The contract between the window and a product

It has two halves. The first has no UI, so it holds for either window.

```csharp
// mbi.project.core. RebarX's half of it is mbi.rebarx.project.
public interface IProduct
{
    string Id { get; }                 // "rebarx"
    string Name { get; }
    string Glyph { get; }
    ProjectFormat Format { get; }      // the tables, their starting rows, the version; null where it keeps no file
    IProductProject Open(IProject project, IModuleLog log, IUiDispatcher dispatcher);
}

public interface IProject
{
    string Key { get; }                                             // stable while it is open, never a workbook
    string Name { get; }                                            // also the PDF's name
    ITableStore Tables { get; }                                     // in memory, the same interface as today
    IDisposable WatchChanges(IReadOnlyList<TableSchema> tables, Action<string> changed);   // after a hand-over or a join
    IContentHasher Hasher { get; }
    ReadResult ReadResults(TableSchema schema);                     // the bar schedule, for its page
    ResultSheetsWrite WriteResults(ResultSheetSet set, string inputFingerprint);
    string ReadOnlyReason { get; }                                  // null while it can change
}

public interface IProductProject : IDisposable
{
    WindowContent Content { get; }                                  // pages, actions, banners and status items, as data
    event Action ContentChanged;                                    // the window draws it again
    Task<FindingSet> ValidateAsync(WorkbookSnapshot snapshot, CancellationToken cancellation);
    string Calculate();                                             // before every save; null, or why there is no result
}
```

The second half draws. This is its WinForms form, and a web window has its own:

```csharp
// mbi.platform
public interface IWindowProduct                                     // what a host lists: a product, and who draws it
{
    IProduct Product { get; }
    IProductView CreateView(IProductProject project, IShellContext context);
}

public interface IProductView : IDisposable
{
    Control CreatePageBody(string pageId);
    Control CreateTabBody(string tabId);
    string FinishTyping();                                          // null, or why the typed row cannot be finished
}
```

What a host supplies. The first three may be null:

```csharp
public interface IProjectHost
{
    ISpreadsheetHandover Spreadsheet { get; }  // null: no Open in Excel button
    IOpenWorkbooks OpenWorkbooks { get; }      // null outside Excel: Open… goes straight to the file dialog
    IHostWindow Window { get; }                // null: nothing to minimize
    IReadOnlyList<IWindowProduct> Products { get; }
}

public interface ISpreadsheetHandover
{
    // The book is a file's path, or an open workbook's own key: a workbook never saved has no path.
    HandoverResult Open(BookRef book, IReadOnlyList<TableChange> changes);  // changes: written to the open cells; empty: only open
    HandoverResult Read(BookRef book);                                      // the tables, and where from: open cells, or the file
    HandoverResult Save(BookRef book, IReadOnlyList<TableChange> changes, ResultSheetSet results, string newPath);
                                                                            // NotOpenHere: the window writes the file itself
    event Action<BookRef> Saved;                                            // Excel saved it: the file's version moves forward (4.1)
}

public interface IOpenWorkbooks { IReadOnlyList<OpenWorkbook> WithTablesOf(IReadOnlyList<IWindowProduct> products); }   // key, name, path or null
public interface IHostWindow    { void Minimize(); void Restore(); }
```

**Checked against `RebarXContent`'s constructor and `RebarXCalculate`, line by line:**

| RebarX uses today | From the project |
|---|---|
| `ITableReader`, `IWorkbookTableStore.StoreFor(workbook)` | `Tables` |
| `WatchChanges(workbook, tables, TablesChanged)` | `WatchChanges`. It fires after a hand-over and a join, so `EditService`, the pages and the checks read again. |
| `IContentHasher` | `Hasher` |
| `IResultSheets.Write(workbook, set, fingerprint, agreements)` | `WriteResults`, into the project. `ISpreadsheetHandover.Save` takes them to an open workbook, with today's agreements and refusals. |
| `ReadBbs` through the reader | `ReadResults` |
| `WorkbookRef.DisplayName` in Calculate and the PDF's name | `Name` |
| `IWorkbookTableCreation`, `RebarXCreate`, "Recognize this workbook", the undo notice for a workbook | Not needed. New makes the tables, and Open reads them. |
| `IShellContext`: dialogs, redraw, tabs, pages, tables, canvases, scheduler | `CreateView`'s context, as today. RebarX no longer reads its `Workbook`, which stays for StationX. |

**The proof on paper.** DuctX is made up: duct sizes in Revit, on a computer with no Excel.

| Step | RebarX in Excel | DuctX in Revit | Window code that differs |
|---|---|---|---|
| Start | New: ten tables in their starting rows | New: its own two tables | None |
| Pages | Pile types, Cage, Piles, Pile caps, Bar schedule, Settings | Ducts, Duct sizes, Pressure loss | None. The product gives them as `WindowContent`. |
| Its own action | Export PDF, Calculate | Read from the model | None. The product gives a page action. Reading the model is DuctX's own code. |
| Save | The ten tables and `RebarX.FileFormat` | The two tables and `DuctX.FileFormat`, through the same writer | None |
| Open in Excel | Writes the open workbook or the file | `Spreadsheet` is null, so there is no button | None |
| Open menu | A file, or the workbooks open in Excel | A file | None. `OpenWorkbooks` is null. |
| Close with changes | The same question | The same question | None |
| Unknown to the window | Piles, cages, bars | Ducts, flow, Revit | |

A product with no file (`Format` null) gets no New, Save or Open. It shows its pages only. This is checked by a test product in the gallery, not only on paper.

**RebarX in a CAD add-in** needs, beside its button:

- an `IProjectHost` whose `Spreadsheet` opens the file with Windows' own program for `.xlsx`, and RebarX in its list of products;
- what `IHostServices` gives the window today: log, hasher, settings, dialogs, account;
- a key route for that program's message loop, as `NativeKeyRoute` is Excel's.

Civil 3D and Revit up to 2024 run on .NET Framework 4.8. From 2025 they run on .NET 8 ([Autodesk's notes for Revit 2025](https://rvtdocs.com/2025/2db849bc-e193-4919-a96c-cc324cf06f66)), so there `mbi.platform`, `mbi.cad` and `mbi.rebarx.ui` must also build for `net8.0-windows`. No RebarX rule changes, but that build has not been tried.

## 6. What changes in #1189

| Task | Change |
|---|---|
| **T1** ([#1193](https://github.com/muhammadbayoumi/Xadd-in/issues/1193), not built) | Changed. Two projects of one product hold the same page ids, so the join adds the project's key to each id and routes it back. The refusal of a duplicate id stays inside one project. |
| **T2** window-wide `window.json` | Stays as written. |
| **T3** one window per workbook | Replaced. One window; a session is a project, not a workbook; no owner. |
| **T4** tabs and status items of the open page's module | Now of the open page's **project**. |
| **T5** the `rebarx.` prefix | Dropped. The join adds the project's key. |
| **Doc** D-S1 and 3.2.1 in `STATIONX-DESIGN.md` | "One window in each host lists the open projects." |

#595 (the window keeps the old name after Save As) is solved by the project's own name. StationX keeps today's window, owned by its workbook, until its own turn. So `ShellHost`, `WorkbookRef` and `IWorkbookTableCreation` stay for it, and the new window is a second one beside it.

## 7. The screens

Every picture is RebarX's shipped window from the gallery, in Clay light and dark, at 1100 × 640 and at the smallest size, 600 × 400. Classes are the design skill's: **S** Supabase at `86c813ec`, **T** the platform's own, **M** a decision already on record, **D** a departure or a new place, for the owner to see.

| Element | Reference | Class |
|---|---|---|
| **New** and **Projects** in the sidebar | The window's button list, rows B1a.1 and B1a.3 (#267), drawn inactive until their use is decided. The buttons are Claude's; these uses are new. | D |
| The project's name before the page's title | Supabase shows this path as links (`breadcrumb.mdx:3`). Here it is part of the title and not pressed, since the project is one press away in the tree. | D |
| **Open in Excel** and **Save** in the top row | Two new places before A2.2. A2.2 stays the page's own action. | D |
| "Unsaved changes" in the status line, which saves when pressed | The pattern of "Calculate · inputs changed" in the same line (E2.2) | D, on a shipped pattern |
| The Projects page | The shipped `TableView`. The page is new. | D |
| **Open ▾** in the top row of the Projects page | The shipped `PageChoice` look. A page action cannot hold a menu today, so this is a small new part. | D |
| **Save as…** and **Close project** in ⋯ More | A2.5 (#526) | M |
| The start page: active words, one main button | `empty-states.mdx:21-27`; the shipped `EmptyState` | S |
| The ellipsis on commands that ask for more | [Microsoft](https://learn.microsoft.com/en-us/windows/win32/uxguide/ctrl-command-buttons) | T |
| Banners | The shipped `PageBanner` (#903) | M |
| Save, Don't save, Cancel | The shipped `AlertCard` with a second answer (#995). Supabase's own dialog has two answers, because a form there has no file to save (`modality.mdx:78-99`). The two extra words are Windows' ([Microsoft](https://learn.microsoft.com/en-us/windows/win32/uxguide/mess-confirm)); their order is `AlertCard`'s. | M |

The owner approved the **D** rows with the screens (section 9).

| State | Picture |
|---|---|
| No project; the Open menu; the same page in a CAD program | 01, 02, 03 |
| A new project; changes; saved | 04, 05, 06 |
| ⋯ More | 07 |
| The file is open in Excel, so it cannot be saved | 08 |
| Back from Excel; one value changed on both sides; several; the file is still open there | 09, 10, 21, 11 |
| Three projects; the Projects page; a file with no RebarX tables | 12, 18, 19 |
| Two files with one name, and a long name | 22 |
| Closing with one unsaved project, and with two | 13, 14 |
| Unsaved work that came back; a file from a newer version | 16, 17 |
| Another product in another host | 20 |

**The Open menu** lists "Project file…", then each open workbook that holds tables of a product here, then all of them when there are two or more ("Both workbooks open in Excel", "All 3 workbooks open in Excel"). With workbooks open and none that holds such tables, one inactive line says so. Outside Excel there is no menu: **Open…** goes to the file dialog.

**What came from Excel** is said by table: "Read from Excel: 2 rows added and 1 deleted in Piles, 5 values changed in Pile types." When nothing changed, nothing is said.

States without a picture, and what happens in each:

- **A cell is being edited in Excel when the window comes back.** Excel refuses the read. The window shows its last data and the shipped "Excel is busy" banner with Read again. Nothing is lost.
- **The workbook was closed in Excel meanwhile.** The file is read, and compared with what the file last held (4.1). If it was closed without saving, the window keeps what it has.
- **A newer version's file, and Open in Excel.** It opens as it is. Nothing is saved over it.
- **Protected View.** Such a workbook is not in the Open menu. Its file can be opened from the disk.
- **Read-only file.** Save says so, and offers Save as….
- **Saving onto the file of another open project.** The banner of 08, with 4.10's sentence and **Save as…**.
- **The file was moved or deleted.** Save writes it again in its place, or says that the folder is gone.
- **No program opens `.xlsx`.** There is no Open in Excel button.
- **RebarX switched off remotely while its window is open.** As today, plus the recovery copies.
- **RebarX is closed.** Excel's window is put back.

**Found while drawing, for others to weigh:**

- At 600 px wide, the top row has no room for the page's title once Export PDF shows, and "Projects" is cut to "Pr…" because the row keeps room to drag the window by. Both are the row's rule on main.
- Search, Artifacts and Plugins take four rows of the sidebar with nothing behind them, so at 640 px high a project's last pages need scrolling.

## 8. Measurements

Run on 2026-12-25 with the files in [study/](study).

| Check | Result |
|---|---|
| The trial builds on net48 and net8.0 | 0 warnings, 0 errors |
| 21 case workbooks read, written and read again, on both | Every value the same |
| openpyxl on the originals and both sets of copies | 0 differences |
| Excel opens the 42 copies | 42 opened, 10 tables each, no repair |
| Time for one case | Read 3 to 4 ms on net8.0 and 15 to 120 ms on net48; write 3 to 6 ms |
| Size | 20 KB becomes 16 to 17 KB |
| Excel's save keeps `RebarX.FileFormat` | Yes |
| What of the drawings and of RebarX builds on net8.0 with no UI (`noui.py`, 2026-12-26) | 42 of the 51 files in `Drawing/`, and 40 of the 50 in `mbi.rebarx.ui`: 0 errors |
| Locks, and minimizing with two workbooks open | In 4.3 and 4.5 |

**Not measured:** a file on OneDrive or a network drive (task 5 starts with it), the window's own taskbar button inside Excel (task 9), Excel's event for a failed save and a Save As (task 14), and a project of several hundred piles (task 13).

## 9. The owner's answers, 2026-12-26

Asked one at a time, 1 to 4 with the drawn page and 5 by the coordinator. The words are on #1956.

| Question | Answer |
|---|---|
| 1. A save into a file that holds other sheets | At once, with no search for additions. A fixed notice is enough (4.2). |
| 2. Closing Excel while a project is unsaved | No question. The work comes back the next time (4.4). |
| 3. The screens, with the new uses and places marked **D** in section 7 | Approved ([-8084922794](https://github.com/muhammadbayoumi/Xadd-in/issues/1956#issuecomment-8084922794)). |
| 4. When the build starts | After the web-window test's result and the owner's choice of window ([-8084942630](https://github.com/muhammadbayoumi/Xadd-in/issues/1956#issuecomment-8084942630)). |
| 5. Two of our products in one file | Never. Each has its own workbook, a new project always makes a new one, and nothing looks for the other's tables (4.10). |

## 10. The build, in order

Each task is one PR, except 11, which is two. Nothing starts before the web-window test has its result and the owner has picked the window (section 9), and #328 gives the place in the order. Every part that is not finished merges hidden.

**Part A: the project and its file.** No screen, so it holds whichever window is chosen. Nothing the user sees changes.

1. **Move `Editing/` and `Validation/`** to `mbi.project.core` (net48 and net8.0), with the six files they need: `IContentHasher`, `IModuleLog`, `IUiDispatcher`, `ResultSheetsWrite`, `EntityRef` and `TableEntities`. `Validator` takes `IUiDispatcher` in place of `IShellDispatcher`, which already extends it. Nothing else changes. These files were compiled alone for this study, on both frameworks, with no error. Check: every test passes on both.
2. **The store in memory**: `InMemoryTableStore` becomes the project's, with its change signal and the unknown columns it keeps. The test double that plays the user and a refusing Excel stays in the tests.
3. **The reader**, with the files in 4.2. Check: the 21 cases, and one small file for each odd form.
4. **The writer**, with the format version, the result sheets and the notice in A2. Check: read, write, read on the 21 cases on both frameworks, and Excel opens them.
5. **Saving**: 4.3, with each failure and its reason and the file changed meanwhile. It starts by measuring a network drive and OneDrive.
6. **The project and the list of projects**: names, states, the same file twice, one product to a project. #1193's join with the project's key goes here.
7. **The join**: 4.1's table, as a pure function. Check: one test for each cell of that table, three for the zones, a workbook closed unsaved, a row deleted and a value put back in Excel, saved and closed there, and a value read from Excel, then changed back in the window.
8. **The recovery copy**: 4.4, with no question and no screen.

**Part B: RebarX without Excel.** It draws the window the owner picks. At its end the user starts, types, calculates, prints, saves and opens a project in the window.

9. **The independent window**: no owner, its taskbar button, one per host, T2's `window.json`, its keys. It opens only from the gallery and a Developer button, with a made-up test product in it. It starts by measuring the button inside Excel. `ShellHost` is not touched.
10. **The host's places**: the start page with its notice, New, Projects, Save, Open…, Save as…, the project's name, the status item, the closing question, and the work that comes back.
11. **The half with no UI moves, in two PRs.** Both only move files. Check for each: every test passes, and it builds on net8.0.
    - **The drawings' geometry** to `mbi.drawing.core`: 42 of the 51 files in `Drawing/`, and the two in `Window/` that RebarX's half reads, `RecordSection.cs` and `TableEditorParts.cs`. RebarX's results need it: its findings and bar schedule ask `PileScenes` which types are drawn.
    - **RebarX's half** to `mbi.rebarx.project`: 40 of the 50 files in `mbi.rebarx.ui`. Four names move out of window files with them: `RebarXContent.SectionOf`, `RebarXModule.Version`, and two number formats of `TableEditor`.
12. **RebarX takes a project, and its button opens the new window.** What draws stays in `ui`. RebarX's old path goes in the same change (`RebarXCreate`, which writes tables into the open workbook, the recognize page, its workbook services), with the guard test. Check: a press with an empty workbook open writes nothing to it. The user's line goes in `RELEASE_NOTES.md`. There is one switch and no bridge between the two windows. This is the largest task.

Until task 14, a workbook open in Excel is opened by its last save, and has to be closed there before the window can save it. The owner is the only user until launch, so nobody else meets this.

**Part C: to Excel and back.** At its end the owner's whole flow works.

13. **Open in Excel, and minimizing**: the hand-over through the open workbook, and through the file for the hosts to come. It starts by measuring a project of several hundred piles.
14. **Reading back**: the banners of the join, saving into the open workbook, the open workbooks in the Open menu, and which project a press shows. With it, D-S1 and 3.2.1 in `STATIONX-DESIGN.md`, and its own line in `RELEASE_NOTES.md`.

Part A does not depend on the test, and this study recommended starting it at once. The owner chose to wait, so that all 14 tasks run in order after the choice of window. A CAD host is not built until the owner asks for it.

## 11. The independent review

A reviewer who had only the pictures, this sheet, the skill and the profile read the first version on 2026-12-25: 10 must-fix and 10 should-fix findings, all checked and accepted. The ones that changed a rule:

- Closing the workbook unsaved would have undone the window's work. Two versions are now remembered (4.1).
- A failed `File.Replace` with no backup name can lose the file (4.3).
- A question when Excel closes cannot be trusted. It is gone, and the work comes back instead (4.4).
- Saving could keep an old bar schedule, or drop columns a release build does not know (4.2).
- A row still being typed would have been lost (4.1).
- The contract had no change signal, hasher or result type, and drew with WinForms inside the part said to hold for a web page (5).
- Two build tasks could not merge alone (10).

The second pass closed 15 of the 20 and found five new points, all accepted: the version a file is compared with after Excel saves it, the zones' silent case, the result sheets in an open workbook, who creates the view, and the temporary bridge, which is gone. Closing Excel without a question became the owner's choice. A closing check by another reviewer found four more, also fixed: what the second version follows, the files of task 1, Open in Excel not saving first, and task 11 in two.

A third reviewer read everything written after that check, on 2026-12-26: 4 must-fix, 8 should-fix and 5 optional findings, all accepted. Fixed here: task 11 could not build, because the drawings' geometry it needs had no task; a save onto the file of another open project; Save As inside Excel; and the words of the notice in the file. **Still open:** the rename in the join (4.1), and the window's types in the half with no UI (5). Their wording is being settled on [PR #1955](https://github.com/muhammadbayoumi/Xadd-in/pull/1955#issuecomment-8085082668).

## 12. The files here

- `index.html`: the page for the owner, and `build.py`, which makes it from the pictures and its words.
- `shots/`: the pictures, `<light or dark>-<number>-<state>[-small].png`.
- `study/capture.ps1` and `study/compose.py`: how the pictures are made. A hidden desktop draws the dim behind a card as opaque black, so `compose.py` puts the 40 % dim back over the picture of the same window.
- `study/XlsxRead.cs`, `XlsxWrite.cs`, `Program.cs`, `proto.csproj.txt`: the trial reader and writer. `check.py` compares with openpyxl. `noui.py` compiles what can move to net8.0 with no UI. `lock.ps1`, `lock2.ps1` and `replace.ps1` measure Excel's lock and `File.Replace`, with and without a backup name.
