# RebarX's project file: start, save, open, and the way to Excel and back

A design, 2026-12-25. Nothing here is built. No product code is written before the owner approves it.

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
5. One independent window, with its own taskbar button, lists the projects. Excel's window is minimized, never hidden.
6. A product receives its project when it is opened. No service takes "the active workbook".

## 3. What main does today (d2809925)

- RebarX's tables in the open workbook are the only home of a project. A press with no workbook open is refused (`AnchorRefusal.NoWorkbook`, `AnchorRules.cs`).
- The window is owned by the workbook's Excel window and has no taskbar button (`ShellHost.cs`, `ShellWindow.cs`).
- Edits go through `ITableStore`, to `ExcelTableStore`. `InMemoryTableStore` already keeps the same promises, and the gallery and the tests use it.
- `platform/mbi.platform/Editing/` (30 files, 7,048 lines) holds the schemas, snapshots, edits, table diff and creation plan. It uses only the base class library and `IContentHasher`, but it sits in a net48-only assembly.
- Only four RebarX files use a workbook contract: `RebarXModule`, `RebarXContent`, `RebarXCreate` and `RebarXCalculate`, on 32 lines in all.

## 4. What this settles

### 4.1 One route for every host

| Moment | Every host | What the Excel add-in adds |
|---|---|---|
| **Open in Excel** | Save the file, open it in Excel, minimize the window. A project with no file asks for its name and place first, once. | The workbook is opened in this Excel if it is not open yet, and the window's changes are written to its cells. The file itself is not rewritten, so its other sheets stay. |
| **Back to the window** | Read the file again if it changed since. | Read the open workbook's cells, saved or not. |
| **Save** | Write the file (4.3). | If the workbook is open in this Excel, write the changes to its cells, then `Workbook.Save`. No lock, and every other sheet stays. |
| **Open** | A chosen file. | Also a workbook open in this Excel, or all of them. |

**The window minimizes to its own taskbar button; it does not disappear.** The owner asked for the window to be hidden and to come back from the RebarX button. Minimizing gives both. In Civil 3D or Revit the user is then in Excel, which has no RebarX button there, so the taskbar button is the way back. The data is read whenever the window comes back in front, whichever way it came.

**One rule joins the two sides.** At each hand-over the window remembers what it handed over. On return it compares three versions: what was handed over, the window's and Excel's. `TableDiff` already compares two reads by key.

- Changed on one side only: that value is taken.
- The same cell changed on both sides: Excel's value is used, and a banner names the cell and both values, with a button that puts the typed one back. The owner's rule is that no value changes silently (#1839).
- A row deleted on one side and changed on the other: the changed row stays, and the banner says so.

Both sides can change only if the user goes around the button, for example from the taskbar, so this is rare. Two programs with the same project open, such as Excel and Civil 3D, meet the same rule at their next save (4.3).

What a hand-over brings in is treated as `EditService` treats a change made by hand in Excel today: Undo in the window still undoes the window's own steps, and it refuses a step whose cells changed since.

*Sources:* the owner's -8067749715 and -8067807415. `Workbook.Save`: [Microsoft](https://learn.microsoft.com/en-us/office/vba/api/excel.workbook.save).

### 4.2 What the file holds

- **The ten input tables**, one sheet each, laid out as `TableSheetLayout` lays them out today: title in A1, description in A2, headers in row 4. Tables are found by their table name, ignoring case, as `ExcelTableStore.Find` does now. So the files of today, and the 21 case workbooks, open as they are.
- **The bar schedule** (`RebarX_BBS`) with its stamp, written as output. It is never read as input. The project is calculated again when it opens.
- **The format version**, in the custom document property `RebarX.FileFormat` = 1. Excel keeps it through its own save (measured).

| The file | What happens |
|---|---|
| No mark | One of today's files. It is read as version 1. |
| The same version | It opens. |
| A newer version | It opens read-only, and a banner says why. It is never saved over. |
| An older version | From version 2 on, the reader turns it into the current one in memory, and the next save writes the current one. The owner is the only user until launch, so there is nothing to convert now. |
| A table is missing | It starts empty, or in its starting row for Settings, and a banner names it. |
| A column is missing or a value cannot be read | It is reported as main reports it today, and the drawing goes on (#1839). |
| No table of any product in this host | It is not opened. The Projects page says so. |
| Tables of two products in this host | One project with both products' pages under it, so saving one never drops the other's tables. |

**The reader takes files that Excel or other programs wrote.** It reads shared and inline text, Strict and Transitional names, both date systems and a table with only its blank first row. A formula inside a RebarX table is read by its last value, and the next save from the window writes that value. A formula with no saved value is reported, never read as blank. The reader refuses DTDs and limits each part's size, since a file can come from outside. The writer writes text that starts with `=` as text.

**What RebarX does not keep.** Other sheets, charts, formats and columns the user added are lost when the window writes the file itself. They stay when Excel saves it. Whether the window warns first is the owner's choice (section 9).

### 4.3 Saving, and a file Excel holds

Measured with Excel 16.0 (build 20625), a file it has open:

| Action from outside Excel | Result |
|---|---|
| Read, sharing read and write | Works. It gives the last saved content. |
| Read, sharing read only | Refused |
| Write, `File.Replace` or `File.Move` onto it | Refused |
| `File.Replace` when refused | The original and the new copy are both intact |
| `File.Replace` after Excel closes the file | Works |

So **Save** writes a temporary file in the same folder, then replaces the project's file with `File.Replace`. A crash or a full disk never leaves half a file. When the replace is refused, the project stays unsaved, the temporary file is deleted, and a banner says that the file is open in Excel, with **Save again** and **Save as…**. The same path covers a read-only folder, a lost network drive and a full disk, each with its own reason.

If the file changed on disk since it was opened, Save first reads it and joins it by the rule in 4.1.

`File.Replace` needs both files on one volume ([Microsoft](https://learn.microsoft.com/en-us/dotnet/api/system.io.file.replace)), which is why the temporary file goes in the same folder. A workbook on OneDrive or SharePoint that is open in Excel has a web address, not a path, so it is read and saved through Excel.

### 4.4 Unsaved work

- **Closing the window or a project** asks: **Save**, **Don't save** or **Cancel**. With several unsaved projects, it asks once and names them.
- **A recovery copy** of each unsaved project is written to the add-in's own local folder, 2 seconds after the last change. The 2 seconds is this study's own number; writing a case took 3 to 6 ms. The copy uses the same writer. It is deleted after a save, and after Don't save.
- **Excel closing.** Excel ends when its last workbook window closes, and the add-in's window ends with it. When the last workbook is closing and a project is unsaved, the same question is asked, and Cancel keeps Excel open ([`WorkbookBeforeClose`](https://learn.microsoft.com/en-us/office/vba/api/excel.application.workbookbeforeclose) can be cancelled). Not every end can be stopped: a crash, a shutdown of Windows, or Excel closed with no workbook open. The recovery copy covers those, and the window offers it the next time it opens.
- **A second start from the same file** goes to the project that is already open.

### 4.5 Minimizing Excel

Only the Excel window that the press came from is minimized. Since Excel 2013 each workbook has its own window ([Microsoft](https://learn.microsoft.com/en-us/office/vba/excel/concepts/programming-for-the-single-document-interface-in-excel)). Measured: `Window.WindowState = xlMinimized` minimizes that workbook only, and a second one stays as it was. Another workbook may hold the coordinates the user is copying from.

The window puts back only what it minimized, in the state it was in: at **Open in Excel**, and when the window closes. Excel is never made invisible, so a crash cannot leave an Excel that nobody can see. A press with no workbook open now opens the window, on its Projects page.

### 4.6 The window stands alone

- **No owner.** Windows hides an owned window when its owner is minimized, and destroys it with its owner ([Microsoft](https://learn.microsoft.com/en-us/windows/win32/winmsg/window-features)).
- **Its own taskbar button.** `ShowInTaskbar` with `WS_EX_APPWINDOW`, and an application id of the window's own, or Windows groups it under Excel's button ([Microsoft](https://learn.microsoft.com/en-us/windows/win32/shell/appids)). Pinning is prevented, because a pinned button would start Excel and not RebarX. That property is set before the id, and all of them are cleared before the window closes.
- **One window in each running host.** A second press brings it to the front.

### 4.7 Every action stays with its project

There is no "current project" in any service. A product gets its project object when the project opens and keeps it. Its tables, calculation, results, export and messages all come from that object. A guard test fails the build when a product's assembly names `WorkbookRef` or a workbook contract.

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
mbi.project.core    net48 + net8.0   new. Editing/ moved unchanged, the project, the list of projects,
                                     the join rule, the .xlsx reader and writer, saving, recovery. No UI.
mbi.platform        net48            the window in WinForms. If the window becomes a web page, only this part is replaced.
mbiXaddin           net48            Excel's side: the hand-over, the open workbooks, minimizing, which products this host has.
modules/rebarx      core, ui         RebarX. Uses its IProject and no workbook.
```

The assembly's name is an engineering name and can change.

## 5. The contract between the window and a product

```csharp
public interface IProduct
{
    string Id { get; }                 // "rebarx"
    string Name { get; }
    string Glyph { get; }
    ProjectFormat Format { get; }      // the tables, their starting rows, the version; null where it keeps no file
    IShellContent Open(IProject project, IShellContext context);
}

public interface IProject
{
    string Key { get; }                // stable while it is open, never a workbook
    string Name { get; }
    ITableStore Tables { get; }        // in memory, the same interface as today
    IProjectResults Results { get; }   // the output sheets the next save writes
    string ReadOnlyReason { get; }     // null while it can change
}
```

`Open` gets the project beside today's `IShellContext`, whose dispatcher, dialogs, log, tables and canvases stay as they are. `IShellContext.Workbook` stays only for StationX until its own turn, and RebarX stops reading it. Until then the Excel add-in gives StationX a project over its open workbook, with `Format` null, so it appears in the list under the workbook's name and gets no Save.

What a host supplies, and may leave out:

```csharp
public interface IProjectHost
{
    ISpreadsheetHandover Spreadsheet { get; }  // null: no Open in Excel button
    IOpenWorkbooks OpenWorkbooks { get; }      // null outside Excel: no workbooks in the Open menu
    IHostWindow Window { get; }                // minimize and put back
}
```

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

**RebarX in a CAD add-in** needs: a button, an `IProjectHost` whose `Spreadsheet` opens the file with Windows' own program for `.xlsx`, and RebarX in that host's list of products. No RebarX file changes.

## 6. What changes in #1189

| Task | Change |
|---|---|
| **T1** ([#1193](https://github.com/muhammadbayoumi/Xadd-in/issues/1193), not built) | Changed. Two projects of one product hold the same page ids, so the join adds the project's key to each id and routes it back. The refusal of a duplicate id stays inside one project. |
| **T2** window-wide `window.json` | Stays as written. |
| **T3** one window per workbook | Replaced. One window; a session is a project, not a workbook; no owner; the anchor is used only to minimize and to put back. |
| **T4** tabs and status items of the open page's module | Now of the open page's **project**. |
| **T5** the `rebarx.` prefix | Dropped. The join adds the project's key. |
| **Doc** D-S1 and 3.2.1 in `STATIONX-DESIGN.md` | "One window in each host lists the open projects." |

#595 (the window keeps the old name after Save As) is solved by the project's own name. StationX keeps its workbook contracts until its own turn, so `WorkbookRef` and `IWorkbookTableCreation` stay for it, and RebarX stops using them.

## 7. The screens

Every picture is RebarX's shipped window from the gallery, in Clay light and dark, at 1100 × 640 and at the smallest size, 600 × 400. Classes are the design skill's: **S** Supabase at `86c813ec`, **T** the platform's own, **M** a decision already on record, **D** a departure or a new place, for the owner to see.

| Element | Reference | Class |
|---|---|---|
| **New** and **Projects** in the sidebar | The window's button list, rows B1a.1 and B1a.3 (#267), drawn inactive until now "until their use is decided". This decides it. | M, new use |
| The open project before the page's title | `breadcrumb.mdx:3`, "the path to the current resource" | S |
| **Open in Excel** and **Save** in the top row | Two new places before A2.2. A2.2 stays the page's own action. The button list is the owner's, so this waits for approval. | D |
| "Unsaved changes" in the status line, which saves when pressed | The pattern of "Calculate · inputs changed" in the same line (E2.2) | M |
| **Save as…** and **Close project** in ⋯ More | A2.5 (#526) | M |
| The start page: active words, one main button | `empty-states.mdx:21-27`; the shipped `EmptyState` | S |
| The ellipsis on commands that ask for more | [Microsoft](https://learn.microsoft.com/en-us/windows/win32/uxguide/ctrl-command-buttons) | T |
| Banners | The shipped `PageBanner` (#903) | M |
| Save, Don't save, Cancel | The shipped `AlertCard` with a second answer (#995). Supabase's own dialog has two answers, Keep editing and Discard changes (`modality.mdx:78-99`), because a form there has no file to save. Windows names Save and Don't save ([Microsoft](https://learn.microsoft.com/en-us/windows/win32/uxguide/mess-confirm)). | T |
| The Projects page | The shipped `TableView`; a press on a row opens the project, and its × closes it | M |

| State | Picture |
|---|---|
| No project; the Open menu | 01, 02 |
| A new project; changes; saved | 04, 05, 06 |
| ⋯ More | 07 |
| The file is open in Excel, so it cannot be saved | 08 |
| Back from Excel; the same value changed on both sides; the file is still open there | 09, 10, 11 |
| Three projects; the Projects page; a file with no RebarX tables | 12, 18, 19 |
| Closing with one unsaved project, and with two | 13, 14 |
| The file holds other sheets | 15 |
| Work found after a crash; a file from a newer version | 16, 17 |
| Another product in another host | 20 |

States without a picture, and what happens in each:

- **A cell is being edited in Excel when the window comes back.** Excel refuses the read. The window shows its last data and the shipped "Excel is busy" banner with Read again. Nothing is lost.
- **The workbook was closed in Excel meanwhile.** The file is read instead.
- **Protected View.** Such a workbook is not in the Open menu. Its file can be opened from the disk.
- **Read-only file.** Save says so, and offers Save as….
- **The file was moved or deleted.** Save writes it again in its place, or says that the folder is gone.
- **No program opens `.xlsx`.** There is no Open in Excel button.
- **One way to open** (outside Excel). Open… opens the file dialog directly, with no menu.
- **RebarX switched off remotely while its window is open.** As today, plus the recovery copies.

**Found while drawing, for others to weigh:**

- At 600 px wide, the top row has no room for the page's title once Export PDF shows. This is so on main as well.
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
| Locks, and minimizing with two workbooks open | In 4.3 and 4.5 |

**Not measured:** a file on OneDrive or a network drive, a project of several hundred piles, the window's own taskbar button inside Excel, and `WorkbookBeforeClose` when the last workbook closes. Tasks 5, 8, 11 and 13 below measure them first.

## 9. What is left for the owner

One at a time, on the drawn page:

1. When the window saves a file that holds other sheets: warn first (recommended), or remove them without a word.
2. The approval of the screens, with the two new buttons in the top row.
3. The order of the build.

## 10. The build, in order

Each task is one PR. Nothing starts before the owner approves, and #328 decides when. An unfinished part merges hidden.

**Slice 1: a project without Excel.** At its end the user starts, types, calculates, prints, saves and opens a project in the window.

1. **Move `Editing/`** and `IContentHasher` to `mbi.project.core` (net48 and net8.0), with nothing changed but the project files. Check: every test passes, on both.
2. **Split `InMemoryTableStore`**: the store a project uses, and the test double that plays the user and a refusing Excel.
3. **The reader**, with the files in 4.2. Check: the 21 cases, and one small file for each odd form.
4. **The writer** and the format version. Check: read, write, read on the 21 cases on both frameworks, and Excel opens them.
5. **Saving**: temporary file and replace, each refusal with its reason, the count of other content, the file changed meanwhile. It starts by measuring a network drive and OneDrive.
6. **The project and the list of projects**: names, states, the same file opened twice. #1193's join with the project's key goes here.
7. **RebarX takes its project** in its four files, with the guard test. Today's window goes on working through an `IProject` over the open workbook, so nothing breaks between tasks 7 and 11. The sentences that say "this workbook" (three in `EditService.cs`, one in `InMemoryTableStore.cs`, five in `RebarXContent.cs`) speak of the project instead, and "Recognize this workbook" becomes a choice in the Open menu.
8. **The independent window**: no owner, its taskbar button, one per host, T2's `window.json`. It starts by measuring the button inside Excel.
9. **The host's places**: New, Projects, Save, the project's name and the status item.
10. **The Projects page**, New, Open…, Save as…, and Close with its question.

**Slice 2: to Excel and back.**

11. **Open in Excel, and minimizing.** The hand-over through the file, then through the open workbook. It starts by measuring a project of several hundred piles.
12. **Reading back**: the join rule and its banners, the open workbooks in the Open menu.

**Slice 3: nothing is lost.**

13. **The recovery copy**, and the question when the last workbook closes. It starts by measuring that event.

**Slice 4: the output in the file.**

14. **The bar schedule's sheet** in the saved file.
15. **The record**: D-S1 and 3.2.1 in `STATIONX-DESIGN.md`, and the user's line in `RELEASE_NOTES.md`.

**What waits on what.** Tasks 1 to 7 hold whether the window stays native or becomes a web page. Tasks 8 to 13 draw the window, so they wait for the typing test in [PR #1955](https://github.com/muhammadbayoumi/Xadd-in/pull/1955), or their UI part could be built twice. That test has not started. My recommendation is to run it before or beside tasks 1 to 7. A CAD host is not built until the owner asks for it.

## 11. The files here

- `index.html`: the page for the owner, and `build.py`, which makes it from the pictures and its words.
- `shots/`: the pictures, `<light or dark>-<number>-<state>[-small].png`.
- `study/capture.ps1` and `study/compose.py`: how the pictures are made. A hidden desktop draws the dim behind a card as opaque black, so `compose.py` puts the 40 % dim back over the picture of the same window.
- `study/XlsxRead.cs`, `XlsxWrite.cs`, `Program.cs`, `proto.csproj.txt`: the trial reader and writer. `check.py` compares with openpyxl. `lock.ps1`, `lock2.ps1` and `replace.ps1` measure Excel's lock and `File.Replace`.
