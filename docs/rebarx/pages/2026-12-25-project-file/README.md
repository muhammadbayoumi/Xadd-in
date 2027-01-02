# RebarX's project file: start, save, open, and the way to Excel and back

A design, 2026-12-25, approved by the owner on 2026-12-26 (section 9). Nothing here is built. The owner chose a web window, in two steps, the same day ([decision](https://github.com/muhammadbayoumi/Xadd-in/pull/1955#issuecomment-8085921982)). So tasks 1 to 8 and 11 can start, and the others wait for the window's first step (section 10).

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

**A formula in the open workbook is never written over.** Its value is Excel's to work out, so another value of it is no change of the user's: a pile that was deleted here stays deleted when a formula beside it gives something else. Where the window holds another value once everything is written, the formula stands, and the banner says so: "P1, Diameter: a formula in Excel gives 640 and not 700. It was left as it is, and stands here too." What Excel fills by itself in a new row stays too. Where a formula gives a pile its mark, the pile is still one pile, and has the mark that Excel gives it.

**The order of the rows is the open workbook's.** A row that both sides have never goes out and comes back only to stand elsewhere, since it would lose its format, its comments and its formulas. The window has no way to move a row, so its order is another one only after an Undo, or where a sorted workbook was closed unsaved. It then takes the workbook's order, and a new row stays under the one it was typed under. So there another order of a type's zones alone is no change of that type either.

`Workbook.Save` also saves whatever else the user changed in that workbook. The window says so: "Excel saved Tower A.xlsx with everything changed in it."

**The join** compares the remembered version, the window's and Excel's. It follows rows, not names: a row here is tied to the row it was by the window's own renames, a row in Excel by its key alone, and a name in a link's column means the row its side meant by it. What each row is called is settled last. **A cell is changed where somebody typed in it.** A pile whose type was renamed, added or deleted is not changed by that, so it raises no banner and comes back from no deletion. `TableDiff` is not used, since it pairs what is left by sheet row, and that can pair two unrelated rows: with N1 added above P2 and P2 renamed P9, it says that P2 became N1.

| What changed | On one side only | On both sides |
|---|---|---|
| A changed cell | It is taken | Excel's value is used. The banner names the cell and both values, with a button that puts the typed one back. From four cells on, it names three and counts the rest, with one button for all. |
| An added row | It is added | The same new key on both: joined cell by cell, by the line above |
| A row that is gone | It is deleted | Gone on one side, changed on the other: the changed row stays, and the banner says so |
| One row changed in different cells (a type counts with every row that names it) | It is taken | Both changes are taken, and the banner names the row: "P1 was changed in both places: Diameter in Excel, Pitch here. Check it." Excel may have given P1's name to another row. One side must have changed the type itself or its zones: two people who change piles of one type change no type. |
| A key renamed in the window | It is taken | Excel's changes to that row follow it, by the rule below |
| A key renamed in Excel | Excel cannot tell it from one row deleted and another added, so it is read as those two | The rule below |
| A blank or repeated key | The rows of that name are taken from the side that changed them. Every other row of the table is joined as always | Excel's rows of that name. A row of the window's that is still among them has the window's change in it, the others that the window changed stand beside them, and the banner names it. Another order alone is no change |

**A rename is never guessed.** Two different histories can end in the same workbook, cell for cell: P1 renamed P9, or P1 deleted and a new P9 typed with the same values ([tested on case 01](https://github.com/muhammadbayoumi/Xadd-in/pull/1955#issuecomment-8085391152)). So no code compares values to look for a rename. An edit moves to another name in two cases only: the window recorded the rename, or the user says so with the banner's button.

**A rename made in the window** is recorded from the window's own write of the key. `EditService` raises a `KeyChange` for that write, and also for renames it guesses by sheet row when it reads (`EditService.cs`, line 1015). The project records the first kind only. It keeps them since each remembered version.

- **The join reads Excel and the remembered version with the window's new names**, unless the next point takes those names back: with P1 renamed P9 here, every row there that names P1 names P9. So Excel's changes follow, and so does a pile that Excel added to P1 meanwhile.
- **When Excel changed the names as well, the window's renames in that table are taken back before the join**, all of them together. That is so when a new name is a row that Excel added since the remembered version, or one that rows there began to use though no row has it; when an old name is gone from Excel; or when two rows would end with one name. Every row in the window that names a new name then names the old one. The banner says "The names in Excel changed too, so P9 is P1 again here." The join then goes on with the old names, and a rename taken back counts as a change to its row, so the row is not lost. Two unrelated rows are never merged. If this gives two rows one name, the line for a repeated key applies.

**When P1 is gone from Excel**, what happens depends on the window:

| In the window | In Excel | What stays | What is said |
|---|---|---|---|
| Nothing that names P1 changed | | What Excel has | "What came from Excel" counts it: rows added and deleted |
| A row that names P1 changed, in any table | No new row in P1's table | P1, with the window's row and its zones, whole | "P1 is gone from Excel. You changed it here, so it was kept. It can still count in the bar schedule." with **Keep P1** |
| The same | One new row, P9 | P1 as above, and P9 as Excel has it | "Excel has no P1 any more, and P9 is new there. You changed P1 here, so both are kept. Both can count in the bar schedule." with **Keep both** and **P9 is P1 renamed** |
| The same | Several new rows | The same | The same words with their names, then "If one of them replaces P1, delete P1." with **Keep all** |

A pile keeps the type it names after the join, so renaming a type never counts a row of Piles twice. A typed Pile count can be counted twice, and so can a renamed pile: K1 and K1a are two rows of Piles until the user answers, and the banner says so in the same words.

- **P9 is P1 renamed** joins the two rows under P9, keeping the changes made to P1's cells in the window. A zone counts with or without a number. In each table where P9 has no zones, P1's zones go to P9. The banner asks you to check those zones only if P9 already has zones in another table. Where P9 has zones, P1's replace them if only the window changed them, with a warning if P1 has none left there. Otherwise P9 keeps its zones, with a warning if any of P1's zones have no match by number. Where Excel had changed the same cell or the zones as well, the table above decides, with its banner. What still names P1 names P9, and P1 goes. It is one step for Undo.
- **Keep P1**, **Keep both** and **Keep all** end the question and change no value. Each is a step for Undo all the same, which asks again.
- **The question belongs to P1 and is kept until it is answered.** It ends only with an answer or when P1 is deleted, and Undo of the step that ended it brings it back. Each join brings its names up to date by what Excel has: a new row that Excel renames again or deletes leaves it, also where it was changed here, and the rows that are new there enter in its place. One deleted in the window leaves it, and nothing enters for it. With no new row left, it shows the words of the second line. A name changed in the window changes in the question too.
- **It holds** the names; P1's cells as they were in the version the window began with, and for the zones a hash of what they were; and a hash of P1's row and zones as the window last left them. What P1 holds now that differs from those cells was changed here, later edits included. If P1 goes from Excel once more while the question is open, those cells stay as long as P9 is there; if every name in the question is new, they are P1's of the last version. Where two rows share P1's name or P9's, the question waits without the rename button, also after one of the two is deleted: nobody can say which row is left.
- **The rename button is there only while P1 is as the window left it.** If P1 changes in Excel or another program, it may be another type by now, or hold work the button would drop. A change made in another of RebarX's windows is no such change: that window followed the row too, and its work goes over with the rest. From then on the question keeps its names only, for good, so no later save brings the button back. The banner then has **Keep both** and the words of the last line, "If one of them replaces P1, delete P1."
- **The questions are data of the project, like its rows.** They are joined by P1's name with those in the file or the open workbook. Every write there writes them, and removes the ones that ended. A question asked or answered is an unsaved change, so an answer reaches the file, and closing asks as for any change. The recovery copy holds them too.
- The banner's × answers nothing: it hides the banner until the next hand-over or save. Several questions are asked one at a time.

**Saving with the question open** asks nothing. It writes both types as they stand, with no value changed or invented, and the question beside them. The totals can be wrong until it is answered: with a pile count of 4 typed for both types, case 01 counts 5,557 kg where 2,800 is right ([measured](https://github.com/muhammadbayoumi/Xadd-in/pull/1955#issuecomment-8085464147)). So the banner comes back each time the file is opened, the owner's decision (section 9, answer 7). It never stops a save and never changes a quantity.

Which columns name a row of another table is the product's list, never a guess from a column's name. RebarX's is short: Type in the three zone tables and in Piles names a pile type, and Cap in Piles names a pile cap. Type in References is a document's type, so no rename touches it. The same rule holds for every table with a key.

**Zone tables are joined by type, not by row.** A zone's key is its type and its number, and a zone inserted at the top renumbers the rest. So when one side changed which zones a type has, or their order, that type's zones are taken from it whole, except a type that is kept although the other side no longer has it: its zones come from the side that kept it. If the other side had changed anything in that type, the banner names the type and what was dropped. When both changed which zones there are, Excel's are used, with the same banner. The window knows which zone is which by its own record, not by the numbers: a zone put in at the top and the last one deleted leave the numbers as they were, and Excel's change to zone 2 is not for the zone that has that number now.

**A name that ends up on two rows,** though neither side gave it to two, is always named in the banner.

**A table that is gone from Excel** stays as the window has it, and the banner says so. **Excel's columns stand.** A value typed in the window under a column that is gone from Excel is named, and counts as a change of its row.

A save knows only that the file is another one than it was, and not which program saved it. So there the banners say "the file" where these words say "Excel". A save that replaced a typed value stops a closing once, so that its banner is seen; a question does not, since the file keeps it.

No value changes silently: the owner's rule (#1839). Both sides can change only if the user goes around the button, for example from the taskbar, so a conflict is rare. Two programs with the same project open, such as Excel and Civil 3D, meet the same rule at their next save.

What a hand-over brings in is treated as `EditService` treats a change made by hand in Excel today: Undo in the window still undoes the window's own steps, and it refuses a step whose cells changed since.

*Sources:* the owner's -8067749715 and -8067807415. `Workbook.Save`: [Microsoft](https://learn.microsoft.com/en-us/office/vba/api/excel.workbook.save).

### 4.2 What the file holds

- **The ten input tables**, one sheet each, laid out as `TableSheetLayout` lays them out today: title in A1, description in A2, headers in row 4. Tables are found by their table name, ignoring case, as `ExcelTableStore.Find` does now. So the files of today, and the 21 case workbooks, open as they are.
- **The result sheets** (`RebarX_BBS` and its two mass tables) with their stamp, written as output and never read as input. **Save calculates first**, so a saved file never holds an old bar schedule. If the project cannot be calculated, the sheet is written with the reason in place of the rows, and the inputs are saved all the same. In an open workbook the sheets go through today's result-sheet writer, with its refusals for a sheet the user has changed: the inputs are then saved, and a banner says that the bar schedule was not, and why. A save made in Excel itself does not calculate, so the sheet's stamp shows the earlier time until the window saves again. Opening a file calculates in memory, and writes nothing.
- **The format version**, in the custom document property `RebarX.FileFormat` = 1. Excel keeps it through its own save (measured).
- **The questions still open** about a renamed type (4.1), in the property `RebarX.OpenQuestions`: what 4.1 says a question holds. Reading a file never takes a value from it. A name in it that the file no longer has leaves the question. With no question open, the property is removed, also from an open workbook. Our trial writer and Excel's own save both keep a text of 8,200 characters whole (measured). New rows that several questions name are written once. Beyond 8,000, the last questions are written with their names only, so their rename button is gone when the file is opened again.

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

**The reader takes files that Excel or other programs wrote.** It reads shared and inline text, Strict and Transitional names, both date systems and a table with only its blank first row. A formula inside a RebarX table is read by its last value, and the next save from the window writes that value. A formula with no saved value, or a value that is none, is reported and never read as blank: the table holds `#N/A` there, so the checks find it, and the read names the cell and why. Blank rows after the last filled one are no data. The reader refuses DTDs and limits each part's size, since a file can come from outside. The writer writes text that starts with `=` as text. Excel does not open a file with a text over 32,767 characters or a header over 255 (measured 2026-12-26), so the writer refuses such content and names the cell.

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

The same answers hold on a local disk, on a network path and in a OneDrive folder (`save-check.cs`, 2026-12-26: this PC's own share, on .NET Framework and .NET 8; OneDrive on .NET Framework, with the owner's leave). In every failure the original is intact and the new copy still stands beside it:

| When the new file takes the old one's place | Result |
|---|---|
| Nobody holds the file, or whoever does shares deleting too | Works. The file keeps its creation time, and the old one is under the backup name. |
| Another program holds it and shares reading, or reading and writing, or nothing | Refused, `0x80070020`. A virus scanner or a preview does this for a moment, so a save tries again for a short while before it says so. |
| The file is read-only | Refused, `0x80070005` |
| The file is gone, or its folder is | `0x80070002`, `0x80070003` |
| The path is over 260 letters | On .NET Framework `0x80070003`, as if the folder were gone, so the save asks the path's length first. On .NET 8 it works. |
| 40 saves, one after another | None failed. Half took up to 0.11 s on the disk and 0.35 s on the network path (0.2 s on .NET 8), the longest 1 s. |
| 20 saves in OneDrive, 1.5 s apart, while it syncs | None failed. Half took up to 0.07 s, the longest 0.35 s. |

**Not measured:** a file that OneDrive keeps online only (it did not let go of the local copy within 40 s), a share on another computer, and a drive that goes away during a save.

So **Save** writes a temporary file in the same folder, then puts it in place with `File.Replace`, **always with a backup name**. Without one, Windows can fail half-way and leave no original ([error 1176](https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-replacefilew)). After a failure:

1. The window checks that the original is there and whole. If it is missing, the backup is put back.
2. Only then is the temporary file deleted. If neither the original nor the backup is there, the temporary file stays, and the banner names it.
3. The project stays unsaved, and a banner says why, with **Save again** and **Save as…**. A locked file, a read-only folder, a lost network drive and a full disk each have their own sentence.

After a success the backup is deleted. A new file, Save as… to a new name, and a file that was moved or deleted have nothing to replace, so they use `File.Move`.

If the file changed on disk since it was opened, Save first reads it and joins it by the rule in 4.1. The bar schedule it writes is that of the joined project. If the other program saves again meanwhile, it is joined again, up to three times in one save.

- **The window takes in what came on its own thread, after the save.** Typing goes on while a save runs, so what came is joined once more with what was typed since. That goes by the same steps the save took, never from what it wrote: a name typed here may have been taken back there, and be another row’s by now. Which row became which is what the join itself says, zones by the window’s own record, and the next join begins with that. Until then the project counts as saved, since it holds nothing that its file lacks. The next save takes it in first by itself.
- **A save that was pressed while another one joins was taken without what that one brought.** It is joined with it before it is written, under a new name too, or it would leave it out of the file again.
- **A question that waits goes on waiting through a join.** An Undo after it still brings back a question that was answered before it, and a Redo still answers it.
- **What is not joined:** a file that cannot be read, one with a formula that has no saved value (the save would write an error over the formula), and one whose dates now count from another year. The save stops there, both sides stay as they are, and the banner offers **Save as…**

All three files must be on one volume (the same page), which is why they share the folder. A workbook on OneDrive or SharePoint that is open in Excel has a web address, not a path, so it is read and saved through Excel.

### 4.4 Unsaved work

- **Closing the window or a project** asks **Save**, **Don't save** or **Cancel**. With several unsaved projects it asks once and names them. A project with no file asks for its name next, and cancelling that keeps the window open with that project still unsaved. Cancel is the first focus and the default, as in every card (Q6 6A, #778).
- **A recovery copy** of each unsaved project is written to the add-in's own local folder, 2 seconds after the first change since the copy before it. So no more than that is lost, also while the user types on. The 2 seconds is this study's own number. Writing a copy took 7 ms for 500 piles and 0.3 s for 50,000 (half of 12 and 4 tries, 2026-12-27). It is deleted after a save, and after Don't save. One that could not be written or deleted is tried again every two seconds, though nothing else changes: the user may have made room on the disk and typed no more. The two seconds are counted on a clock of their own and not by a timer of the window: that one stands still while Excel hangs, which is when a copy is needed most.
  - **What it holds:** every table as it is, the questions still open (4.1), the path of its file, what the file was when the project last read or wrote it, the names given since, and the time. So the project's next save joins a file that changed meanwhile as if nothing had happened. The second remembered version, that of a workbook open in Excel, comes with tasks 13 and 14.
  - **Its form is its own, no `.xlsx`.** That form refuses a text over 32,767 characters, so there would be no copy just when one is needed, and it gives blank and repeated headers other names. The copy keeps every cell as it is, and a hash that tells a whole one.
  - **No moment is without a whole one.** A new copy is written whole under a name of its own, and only then the one before it goes. The newest whole one counts.
  - **A save says that it is saved only once the copy cannot come back.** Else a program that ended right after would bring back the work from before the save. Where a virus scanner holds the copy just then, a newer file beside it says that it is gone. The same for Don't save.
  - **As the program ends** it writes the copies at once, waits until those that were let go are gone, and gives the saves on their way a few seconds. A Save as gives the project another file, so its copy is written once more after it. A save that takes longer than that still takes its copy away when it ends, as long as the program lives. So the host closes the list, and leaves the folder of the copies to Windows.
  - **What comes back is the newest, or it waits.** Where a virus scanner holds the newest copy after a start, no older one stands in for it. And the older ones go before the newest is taken over, so that none comes back by itself another time. The copy of a newer version of the add-in is left alone. A product that has got another table since gives it as it starts, as in a file that lacks it. Each project comes back by itself: one whose file is being opened from a network place that does not answer does not keep the others away.
  - **Whose it is:** each running program has a folder of its own there, and holds one file in it open. Windows lets that file go however the program ends, so whoever can open it knows that the copies are nobody's any more. A process number would not tell as much, since Windows uses it again. Tried with a program that was killed: its copies were left alone while it ran, and taken over after.
  - **Two moments it does not cover.** What a join had to tell, and the window had not shown yet, goes with the program: the values stand as the join decided. And a program that ends in the few milliseconds between a save putting the new file in place and hearing so, with a row renamed in that save, comes back with both names, and says so at the next save. Where the user took a change back in those milliseconds, the file has the change, and the project comes back without it as if it were saved. And where they typed in the same cell again after it came back, their next save takes the value of the lost save for another program's: it stands, and they are told.
- **Excel closing asks nothing.** The owner's choice, 2026-12-26 ([#1956 -8084860121](https://github.com/muhammadbayoumi/Xadd-in/issues/1956#issuecomment-8084860121)). The add-in's window ends with Excel, so the copy is written at once and the projects come back, still unsaved, the next time the window opens. A file sent to someone before that lacks the last changes, which the question told the owner. Excel still asks its own question about a workbook with cells that are not saved. A question of RebarX's there cannot be trusted: Excel tells an add-in that a workbook is closing before it asks its own save question ([Microsoft](https://learn.microsoft.com/en-us/office/vba/api/excel.workbook.beforeclose)), so the user can still cancel and stay, and closing the last workbook does not always close Excel. A crash and a shutdown of Windows take the same path.
- **What comes back** is shown with its changes, and a banner: "Tower A has unsaved changes from 10:42.", with **Save** and **Discard…**. If a row being typed could not be finished when Excel closed, it adds: "The row being typed was not kept." Discard asks once, then shows the file as it was saved; a project with no file closes. If the file changed meanwhile, it is joined by 4.1.
- **The same file opened twice** goes to the project that is already open. One file reached by two paths, such as a mapped drive and its network path, is two projects, since the core compares paths and asks no disk. The second of the two to save meets a changed file, so nothing is lost.

### 4.5 Minimizing Excel

Only the Excel window that the press came from is minimized. Since Excel 2013 each workbook has its own window ([Microsoft](https://learn.microsoft.com/en-us/office/vba/excel/concepts/programming-for-the-single-document-interface-in-excel)). Measured: `Window.WindowState = xlMinimized` minimizes that workbook only, and a second one stays as it was. Another workbook may hold the coordinates the user is copying from.

The web-window test minimized every window of that Excel instead. This design keeps to one, for the reason above.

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
- **Names.** Two files with one name show their folder too: "Tower A (Zone 2)". Two in one folder show their endings: "Tower A.xlsm". A long name is cut at its end, with the whole in the tooltip, as a page title is today. Excel cannot open two workbooks with one name, so Open in Excel then says: "Excel can't open two files named Tower A.xlsx. Close the other one first."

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
mbi.project.core    net48 + net8.0   new. Editing/ and Validation/ moved, the project, the list of projects, the join and its
                                     questions. No UI, no window type, no dispatcher, no file.
mbi.project.file    net48 + net8.0   new. The .xlsx reader and writer, saving, the format version, the recovery copy. References
                                     mbi.project.core only. No UI, and no Excel.
mbi.window.pages    net48 + net8.0   new. Projects turned into pages as data: the products' pages joined in one window, the Projects
                                     page, New, Save, the banners and questions of section 4. Knows no product and draws nothing.
mbi.drawing.core    net48 + net8.0   new. The drawings' geometry, moved from mbi.platform/Drawing. No UI.
mbi.platform        net48            the window in WinForms, and what paints a drawing or writes its PDF.
mbiXaddin           net48            Excel's side: the hand-over, the open workbooks, minimizing, which products this host has.
modules/rebarx      core             the calculations. Unchanged.
                    project          new, net48 + net8.0. RebarX's tables, results and checks. No window type.
                    pages            new, net48 + net8.0. RebarX's pages, actions, banners and status items, as data.
                    ui               what draws them.
```

This is the owner's separation rule for every product ([CLAUDE.md](https://github.com/muhammadbayoumi/Xadd-in/blob/main/CLAUDE.md), #1964): the core, the project file, the host adapter and the interface are apart, and a core never holds a file. Each new assembly gets its row in `DependencyRuleTests.cs`, and each core its `CoreRuleGuardTests`, in the PR that adds it.

**With the web window**, only what draws is replaced: `mbi.platform`'s window and `mbi.rebarx.ui`. The project, the pages, the calculations and the file stay. `RebarXContent`, `RebarXDrawingTab` and `RebarXIssuesTab` (3,535 lines) mix pages and controls today, so task 11 takes the pages out of them. A guard test fails the build when a project assembly names `mbi.window.core` or a dispatcher.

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

It has three layers, settled in the discussion on [PR #1955](https://github.com/muhammadbayoumi/Xadd-in/pull/1955#issuecomment-8085566271). The first two hold for a native and for a web window.

| Layer | Holds | May name |
|---|---|---|
| **Project** | Tables, edits, checks, the join and calculation, with the file in an assembly of its own | No window type and no dispatcher |
| **Pages** | What the window shows, as data | The project, and `mbi.window.core` |
| **View** | The controls, the thread they need, and their own tests against Oxygen's behaviour | Everything |

```csharp
// mbi.project.core. RebarX's half of it is mbi.rebarx.project.
public interface IProduct
{
    string Id { get; }                 // "rebarx"
    string Name { get; }
    string Glyph { get; }
    string ResultsName { get; }        // "the bar schedule", for the sentences of 4.1; null where it makes nothing
    ProjectFormat Format { get; }      // the tables, their starting rows, the version; null where it keeps no file
    IReadOnlyList<KeyLink> Links { get; }                           // the columns that name a row of another table (4.1)
    string SectionOf(string tableId);                               // the page a table's own findings count in
    IProductProject Open(IProject project, IModuleLog log);
}

public interface IProject
{
    string Key { get; }                                             // stable while it is open, never a workbook
    string Name { get; }                                            // also the PDF's name
    EditService Edits { get; }                                      // the tables in memory: reading, editing, Undo, and a signal after every change
    IContentHasher Hasher { get; }
    ReadResult ReadResults(TableSchema schema);                     // the bar schedule, for its page
    ResultSheetsWrite WriteResults(ResultSheetSet set, string inputFingerprint);
    IFindingsView Findings { get; }                                 // the latest checks. An older run's result never replaces it.
    void Check();                                                   // runs them now: as the typed row changes, and for Check again
    string ReadOnlyReason { get; }                                  // null while it can change
}

public interface IProjectFiles                                      // what keeps the files, so that the core holds none: mbi.project.file
{
    string WholePath(string path);
    Task<ProjectFileOpened> OpenAsync(ProjectFormat format, string path);
    Task<ProjectFileSaved> SaveAsync(ProjectFormat format, string path, ProjectFileContent content, FileVersion version, bool over);
}

public interface IProductProject : IDisposable
{
    Task<FindingSet> ValidateAsync(WorkbookSnapshot snapshot, CancellationToken cancellation);
    string Calculate();                                             // before every save; null, or why there is no result
}
```

`Projects` is the window's list of them: it makes a new one ("Project 1"), opens a file once, saves, closes, and gives each its name in the list. A save writes what the project held as it was pressed, on a background thread. What is typed meanwhile stays unsaved.

Every signal of the project is raised on the thread that caused it, so also on a background thread when a check or a save ends. The project holds no lock while it raises one. A view posts it to its own thread and does not wait.

```csharp
// mbi.window.pages. RebarX's half of it is mbi.rebarx.pages.
public interface IPagedProduct                                      // what a host lists
{
    IProduct Product { get; }
    IProductPages CreatePages(IProject project, IProductProject open);
}

public interface IProductPages : IDisposable
{
    WindowContent Content { get; }                                  // pages, actions, banners and status items, as data
    event Action ContentChanged;                                    // the window draws its frame and navigation again
    event Action StatusChanged;                                     // what the same content says: a count, a state, a banner, the status line
    PageData Body(string pageOrTabId);                              // what a page or a side tab holds, as data
    event Action<string> BodyChanged;                               // that page or tab alone. A typed cell raises this and StatusChanged, and ContentChanged only where a page comes or goes
    event Action<PagePlace> Going;                                  // a button of the product's sends the user to a page, a tab, a row, a new row or a finding
    void Typing(TypedRow row);                                      // the row being typed, whose blanks are not faults yet; null once left
}
```

A `PageData` is one of six kinds, and no other: tables, one record, a drawing, results, findings, or a start with its notice. Every window draws the six once, for every product. Two changes come with the web window (#1969): results become the blocks of the result sheet, with their lines and totals, so that the page and the file cannot differ (#2647); and a seventh kind holds names with their values or words, to read and not to type in, such as Details and Help (#2656). A part of a page of tables carries all that the product adds to a table: its captions and words, its worked-out columns, what a blank cell shows, its lists, which rows show, which columns the page fills itself, and what a new row or a delete fills in. A row of choices may stand over the tables or a drawing, such as the pile type whose zones Cage shows. The product hears every choice, a drawing's view included, so an edit keeps it and an export goes by it. The rows are not in it: a window reads them from the project, and every edit goes there. What the user selects goes to the product through the page's own channel (`WindowPage.Selection`), which the window core has had since #900. A drawing says what is marked, and keeps its scene when only the marks change, so the window keeps its zoom. A press on a shape or on a finding gets back a place, a page and a row, and the window goes there. `tests/Window.Pages.Tests/DuctX.cs` is a made-up product with one body of each kind, for a window to draw before RebarX's pages come.

The view is the only part made for one kind of window. This is its WinForms form, for the pages of today. The web window's form is written with task 9, after the first step (section 9, answer 8):

```csharp
// mbi.platform. The window is given the host and one of these for each product.
public interface IWindowProduct
{
    IPagedProduct Pages { get; }
    IProductView CreateView(IProductPages pages, IShellContext context);
}

public interface IProductView : IDisposable
{
    Control CreatePageBody(string pageId);
    Control CreateTabBody(string tabId);
    string FinishTyping();                                          // null, or why the typed row cannot be finished
}
```

What a host supplies. The spreadsheet program may be null: then there is no Open in Excel button. It is in `mbi.project.core`, since the project itself reads and writes the open workbook (task 13); what the window does with it is in `mbi.window.pages` (`ProjectActions`, `ProjectPlaces`):

```csharp
public interface ISpreadsheet                                               // the program that the host runs in
{
    string Name { get; }                                                    // "Excel", for the sentences
    string Glyph { get; }                                                   // its icon in the window, or null for its name
    IOpenBook Find(string path);                                            // the open workbook of a file, or null
    BookOpening Open(string path);                                          // opens it if it is not open yet; or why not, in words
    event Action<IOpenBook> Saved;                                          // whoever asked for it: the file's version moves forward (4.1)
    event Action<IOpenBook> Closed;
}

public interface IOpenBook
{
    string Path { get; }                                                    // null while it was never saved
    ITableStore Cells { get; }                                              // each write is held to what was read
    WriteResult ReadQuestions(out string questions);                        // a refusal is not "none"
    WriteResult WriteQuestions(string questions);
    string WriteResults(ProjectFileResults results);                        // null, or why they are not in it
    WriteResult Save();
    void Show();
}
```

- **One write path:** the workbook's cells are an `ITableStore`, as today's window has them, so a cell, a row and a key are proved against what was read before anything is written.
- **Its signals are kept in their order.** Two saves and a closing can come while the first save's file is still being read. Each has its turn, by what it said as it came.
- **The window minimizes itself** (`IProjectWindow.Minimize`). Excel's own windows are the host's to minimize and to put back (4.5).
- **The open workbooks of the Open menu** come with task 14.
- **A host outside the spreadsheet program**, such as a CAD add-in, saves the file and has Windows open it. That is written with the first such host.

**Checked against `RebarXContent`'s constructor and `RebarXCalculate`, line by line:**

| RebarX uses today | From the project |
|---|---|
| `ITableReader`, `IWorkbookTableStore.StoreFor(workbook)`, and the `EditService` that `RebarXContent` makes from them | `Edits`, made by the project |
| `WatchChanges(workbook, tables, TablesChanged)` | `Edits.ModelChanged`, which the project raises after a hand-over and a join too |
| `IContentHasher` | `Hasher` |
| `IResultSheets.Write(workbook, set, fingerprint, agreements)` | `WriteResults`, into the project. `IOpenBook.WriteResults` takes them to an open workbook. |
| `ReadBbs` through the reader | `ReadResults` |
| `WorkbookRef.DisplayName` in Calculate and the PDF's name | `Name` |
| `IWorkbookTableCreation`, `RebarXCreate`, "Recognize this workbook", the undo notice for a workbook | Not needed. New makes the tables, and Open reads them. |
| `IShellContext`: dialogs, redraw, tabs, pages, tables, canvases, scheduler | `CreateView`'s context, as today. RebarX no longer reads its `Workbook`, which stays for StationX. |

**The proof on paper.** DuctX is made up: duct sizes in Revit, on a computer with no Excel.

| Step | RebarX in Excel | DuctX in Revit | Window code that differs |
|---|---|---|---|
| Start | New: ten tables in their starting rows | New: its own two tables | None |
| Pages | Pile types, Cage, Piles, Pile caps, Bar schedule, Settings | Ducts, Duct sizes, Pressure loss | None. The product gives them as data (`IProductPages`). |
| Its own action | Export PDF, Calculate | Read from the model | None. The product gives a page action. Reading the model is DuctX's own code. |
| Save | The ten tables and `RebarX.FileFormat` | The two tables and `DuctX.FileFormat`, through the same writer | None |
| Open in Excel | Writes the open workbook or the file | `Spreadsheet` is null, so there is no button | None |
| Open menu | A file, or the workbooks open in Excel | A file | None. There is no spreadsheet program. |
| Close with changes | The same question | The same question | None |
| Unknown to the window | Piles, cages, bars | Ducts, flow, Revit | |

A product with no file (`Format` null) gets no New, Save or Open. It shows its pages only. This is checked by a test product in the gallery, not only on paper.

**RebarX in a CAD add-in** needs, beside its button:

- RebarX in its list of products, and the file opened with Windows' own program for `.xlsx`;
- what `IHostServices` gives the window today: log, hasher, settings, dialogs, account;
- a key route for that program's message loop, as `NativeKeyRoute` is Excel's.

Civil 3D and Revit up to 2024 run on .NET Framework 4.8. From 2025 they run on .NET 8 ([Autodesk's notes for Revit 2025](https://rvtdocs.com/2025/2db849bc-e193-4919-a96c-cc324cf06f66)), so there `mbi.platform`, `mbi.cad` and `mbi.rebarx.ui` must also build for `net8.0-windows`. No RebarX rule changes, but that build has not been tried.

## 6. What changes in #1189

| Task | Change |
|---|---|
| **T1** ([#1193](https://github.com/muhammadbayoumi/Xadd-in/issues/1193), not built) | Changed. Two projects of one product hold the same page ids, so `mbi.window.pages` adds the project's key to each id when it joins them, and routes it back. The refusal of a duplicate id stays inside one project. |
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
| **Keep both** and **P9 is P1 renamed** in a banner | The shipped banner and its buttons. Approved by the owner on its own, without **Keep P1** and **Keep all**, which stand in the same place in the rarer cases of 4.1 and were not shown ([-8085993698](https://github.com/muhammadbayoumi/Xadd-in/issues/1956#issuecomment-8085993698)). | D, on a shipped part |
| Save, Don't save, Cancel | The shipped `AlertCard` with a second answer (#995). Supabase's own dialog has two answers, because a form there has no file to save (`modality.mdx:78-99`). The two extra words are Windows' ([Microsoft](https://learn.microsoft.com/en-us/windows/win32/uxguide/mess-confirm)); their order is `AlertCard`'s. | M |

The owner approved the **D** rows with the screens (section 9), and the banner of picture 23 on its own, since it was drawn after them.

| State | Picture |
|---|---|
| No project; the Open menu; the same page in a CAD program | 01, 02, 03 |
| A new project; changes; saved | 04, 05, 06 |
| ⋯ More | 07 |
| The file is open in Excel, so it cannot be saved | 08 |
| Back from Excel; one value changed on both sides; several; the file is still open there | 09, 10, 21, 11 |
| A type gone from Excel that was changed here, and a new one there | 23 |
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
- **A file that takes long to open,** from a network place that does not answer. After two seconds the Projects page says "'Tower A.xlsx' takes long to open. You can go on meanwhile.", and another file can be opened.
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
| An open question kept in `RebarX.OpenQuestions` (`property.py`, 2026-12-26): case 01 written by the trial writer, saved by Excel, read by the trial reader, on both frameworks | 8,200 characters whole, with Arabic, symbols and line breaks |
| The layers of section 5, compiled apart from today's files on net8.0 with no UI (`noui.py`, 2026-12-26) | 0 errors. Project: 42 platform files and 38 of RebarX's 50. Drawings: 42 of 51. Pages: 2 of RebarX's and 2 of the window's; the mixed files are task 11's. |
| The order of the checks with no dispatcher (`order.cs`, run by `noui.py`, 2026-12-26) | B that ends before A stays, a change drops the result before it, and a listener that waits for another thread does not block. The first two fail without the latest-run rule, and the third fails when `Changed` is raised inside the lock. |
| Locks, and minimizing with two workbooks open | In 4.3 and 4.5 |
| The built writer (task 4, `excel-check.cs`, 2026-12-26): the 21 cases with their bar schedules, and 22 files of hard content, opened by Excel 16 | All open with no repair, every cell the same, and today's stamp check agrees with each schedule. A mark such as `1-01` typed on a new row under a table stays as typed, which needs the column's format in the table's own part (`dataDxfId`). A number in a formula keeps 15 digits, cut and not rounded, so a total is written with 15. Saved by Excel and read again, only `#GETTING_DATA` changes, to `#N/A`. A file broken on purpose does not open |

**Not measured:** a file on OneDrive or a network drive (task 5 starts with it), the window's own taskbar button inside Excel (task 9), Excel's event for a failed save and a Save As (task 14), and a project of several hundred piles (task 13).

## 9. The owner's answers, 2026-12-26

Asked one at a time: 1 to 4 with the drawn page, 5 by the coordinator, 6 with its own picture, and 7 and 8 by the coordinator, from the discussion and the test on #1955. The words are on #1956.

| Question | Answer |
|---|---|
| 1. A save into a file that holds other sheets | At once, with no search for additions. A fixed notice is enough (4.2). |
| 2. Closing Excel while a project is unsaved | No question. The work comes back the next time (4.4). |
| 3. The screens, with the new uses and places marked **D** in section 7 | Approved ([-8084922794](https://github.com/muhammadbayoumi/Xadd-in/issues/1956#issuecomment-8084922794)). |
| 4. When the build starts | After the web-window test's result and the owner's choice of window ([-8084942630](https://github.com/muhammadbayoumi/Xadd-in/issues/1956#issuecomment-8084942630)). Both are in: see 8. |
| 5. Two of our products in one file | Never. Each has its own workbook, a new project always makes a new one, and nothing looks for the other's tables (4.10). |
| 6. A type renamed in Excel that was changed in the window (picture 23) | Both stay, and the window asks with two buttons ([-8085993698](https://github.com/muhammadbayoumi/Xadd-in/issues/1956#issuecomment-8085993698)). |
| 7. A question about a renamed type that is still open, when the file is opened again | It comes back each time, until the user chooses ([-8085921982](https://github.com/muhammadbayoumi/Xadd-in/pull/1955#issuecomment-8085921982)). |
| 8. The window | A web window, in two steps ([-8085921982](https://github.com/muhammadbayoumi/Xadd-in/pull/1955#issuecomment-8085921982), with three conditions in [-8086075851](https://github.com/muhammadbayoumi/Xadd-in/pull/1955#issuecomment-8086075851)). First, two monitors of different scaling, and one whole real page: the Piles table with its drawing, compared with v26. Only if that passes, the pages move one at a time, and the native window stays in use until then. StationX does not move now. If the first step fails with no sound fix, it comes back to the owner. |

## 10. The build, in order

Each task is one PR, except 11, which is three, and 12, which is one for each page and one for the switch. The owner chose a web window in two steps (section 9, answer 8), so the tasks can start, and #328 gives the place in the order. Tasks 1 to 8 and 11 do not depend on the window. Tasks 9, 10 and 12 to 14 draw it, so they wait for the first step to pass. That step, two monitors and the Piles page with its drawing, is not one of these tasks. Every part that is not finished merges hidden.

**Part A: the project and its file.** No screen, so it holds whichever window is chosen. Nothing the user sees changes.

1. **Move `Editing/` and `Validation/`** to `mbi.project.core` (net48 and net8.0), with the five files they need: `IContentHasher`, `IModuleLog`, `ResultSheetsWrite`, `EntityRef` and `TableEntities`. **One thing changes: `Validator` takes no dispatcher.** Today it is safe because every result comes back on the window's thread. Without a view the project keeps the order itself: one lock covers every use of its state (a change, a start, a cancel and a result), a result is taken only from the latest run, and `Changed` is raised on the thread that finished, after the lock is released. A view posts it to its own thread, never waits for that thread, and reads the findings that hold when it gets there. **And one comparer of keys, our own:** on .NET 8 today's comparer also ignores case outside the first 65,536 characters, and the findings' keys do not. Tried on 2026-12-26 with the shipped tests: 848 of 848 pass on net48, and that one of 848 fails on net8.0. These files compile alone with that change, with no error (`noui.py`). Check: every test passes on both, and with no view: a check B that ends before an older check A keeps B's findings when A arrives, a change that arrives before a result is taken drops that result, and a listener that waits for another thread's change does not block. `noui.py` runs these three already, on the changed file.
2. **The store in memory**: `InMemoryTableStore` becomes the project's, with its change signal and the unknown columns it keeps. The test double that plays the user and a refusing Excel stays in the tests.
3. **The reader**, with the files in 4.2. It creates `mbi.project.file`, which tasks 4, 5 and 8 fill. Check: the 21 cases, and one small file for each odd form.
4. **The writer**, with the format version, the open questions, the result sheets and the notice in A2. Check: read, write, read on the 21 cases on both frameworks, and Excel opens them.
5. **Saving**: 4.3, with each failure and its reason. A file changed meanwhile is found here and stops the save until task 7 joins it. It starts by measuring a network drive and OneDrive.
6. **The project and the list of projects**: names, states, the same file twice, one product to a project. It owns the `EditService` and records the window's renames from its own writes only. The guard test of `mbi.project.core`, which task 1 brings, holds it off windows, dispatchers and files.
7. **The join**: 4.1's table, as a pure function, in three PRs: the rows and cells; the questions about a type that is gone; and the save onto a file changed meanwhile, which uses both. Check: random histories, in which every row and every value has a number of its own, lose nothing silently and put nothing on another row. And: one test for each cell of its tables; three for the zones; the five histories of a rename in Excel on [#1955](https://github.com/muhammadbayoumi/Xadd-in/pull/1955#issuecomment-8085082668) and the two that end in one workbook; a guess of `EditService` by sheet row, which is not recorded; a rename in the window with Excel's changes, with Excel's own P9, with P1 renamed in Excel too, and a swap and a chain of two names; P1 deleted in Excel and P2 renamed P1; a pile renamed; a question answered after a save, after the file is closed and opened again, and after P1 was changed or its name given to another type in Excel meanwhile; and the same after a further save here; an answer undone, and the deletion of P1 undone; a question that another window on the same file asked; and after Excel renamed the new row again or deleted it; a pile that Excel adds to P1 while the window renamed P1 and added a new P1; a pile moved to P1 here while Excel gave P1's name to another type. In all of them no edit lands on another name unless the window recorded the rename or the user said so. Then a save onto a file changed meanwhile (4.3), a workbook closed unsaved, a row deleted and a value put back in Excel, saved and closed there, and a value read from Excel, then changed back in the window.
8. **The recovery copy**: 4.4, with the renames and the open questions, and with no screen. Check: an open question comes back and can be answered. And: random histories of saves, joins and another program, in which the program dies at any moment, lose nothing that is older than the last copy.

**Part B: RebarX without Excel.** It draws the web window the owner chose. At its end the user starts, types, calculates, prints, saves and opens a project in the window.

9. **The independent window**: no owner, its taskbar button, one per host, T2's `window.json`, its keys. It opens only from the gallery and a Developer button, with a made-up test product in it. It starts by measuring the button inside Excel. It takes over the six points that [the test](https://github.com/muhammadbayoumi/Xadd-in/pull/1955#issuecomment-8085859536) says a real build must carry over. `ShellHost` is not touched.
10. **The host's places**, as data in `mbi.window.pages` and drawn by the window: #1193's join with the project's key, the start page with its notice, New, Projects, Save, Open…, Save as…, the project's name, the status item, the closing question, the work that comes back, and the banners of the join with their buttons (4.1, pictures 10, 21 and 23), since a save can join from task 12 on.
11. **RebarX in three layers, in three PRs.** The first PR can start after task 1, and the other two after task 6. None waits for tasks 9 and 10, so this task creates `mbi.window.pages`, which task 10 then fills. Today's window keeps working after each. Check for each: every test passes, and what moved builds on net8.0.
    - **The drawings' geometry** to `mbi.drawing.core`: 42 of the 51 files in `Drawing/`. RebarX's results need it: its findings and bar schedule ask `PileScenes` which types are drawn.
    - **RebarX's project half** to `mbi.rebarx.project`: 49 of the 64 files in `mbi.rebarx.ui` (38 of 50 when this was written), under the same namespaces. RebarX's id, name and version move to its product. Two files are split: what `RebarXCalculate` works out moves and its writing to a workbook stays until task 12, and `RebarXRead` leaves `RebarXResults`, with the one read that the columns, the drawings and an open project share. `ProjectWarnings` moves too, since a read counts its findings by it, and `Counts`, the words of a count, goes from the window's pages to the project core. It opens no file: the sheets' font, Windows' own, is read by the host and given as it makes RebarX ([#2486](https://github.com/muhammadbayoumi/Xadd-in/issues/2486)). Check: **the 21 cases on both frameworks: open the `.xlsx`, edit one cell, validate, calculate, save, reopen and compare, with no workbook, window or dispatcher.**
    - **RebarX's pages** to `mbi.rebarx.pages`, a move only: `Pages/*`, `RebarXDerived`, `RebarXSettings`, `RebarXResults`, `RebarXWords`, and `RebarXPages` and `RebarXColumnWords`, which leave the project half. Which table is in which section stays there (`RebarXSections`), since a finding counts by it. What `RebarXContent`, `RebarXDrawingTab` and `RebarXIssuesTab` still decide themselves is taken out page by page with the web window's own tasks ([#1969](https://github.com/muhammadbayoumi/Xadd-in/issues/1969), phase 3), each serving today's window in the same PR (agreed 2026-12-27).
12. **RebarX takes a project, and its button opens the new window.** Its pages are drawn for the web window first, one PR for each page, and that window stays hidden meanwhile. The owner's word is that the native window stays in use until the first page passes. This design keeps it until the last one, so that no project is ever in two windows. Then the button switches once. RebarX's old path goes in the same change (`RebarXCreate`, which writes tables into the open workbook, the recognize page, its workbook services), with the guard test. Check: a press with an empty workbook open writes nothing to it. The user's line goes in `RELEASE_NOTES.md`. There is no bridge between the two windows. This is the largest task.

Until task 14, a workbook open in Excel is opened by its last save, and has to be closed there before the window can save it. The owner is the only user until launch, so nobody else meets this.

**Part C: to Excel and back.** At its end the owner's whole flow works.

13. **Open in Excel, and minimizing**: the hand-over through the open workbook, and through the file for the hosts to come. It starts by measuring a project of several hundred piles.
14. **Reading back**: the join with a workbook open in Excel, saving into it, the open workbooks in the Open menu, and which project a press shows. With it, D-S1 and 3.2.1 in `STATIONX-DESIGN.md`, and its own line in `RELEASE_NOTES.md`.

The owner first chose to wait for the test's result, and it is in. A CAD host is not built until the owner asks for it.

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

A third reviewer read everything written after that check, on 2026-12-26: 4 must-fix, 8 should-fix and 5 optional findings, all accepted. Fixed here: task 11 could not build, because the drawings' geometry it needs had no task; a save onto the file of another open project; Save As inside Excel; and the words of the notice in the file. Two more faults were found in the discussion on [PR #1955](https://github.com/muhammadbayoumi/Xadd-in/pull/1955#issuecomment-8085566271) and are corrected here: a rename that `TableDiff` guessed by sheet row, which could move an edit to another pile type (4.1), and window types inside the half with no UI (5).

A fourth review, by a new reviewer, read those two corrections on 2026-12-26: 4 must-fix and 7 should-fix findings, all accepted. The ones that changed a rule:

- A rename in Excel together with an edit there was kept twice without saying so. No code compares values any more: every new row beside a missing one is named (4.1).
- `EditService` reports its guesses by sheet row as renames, so they would have been recorded. Only the window's own writes are (4.1).
- A new name that Excel already uses is never merged with the window's (4.1).
- The question is kept until it is answered, also after a save and a recovery (4.1, 4.4).
- The pages had been compiled together with the project's files. The four parts now compile as four assemblies (8).

The same reviewer checked the fixes and found 3 must-fix and 6 should-fix points left, all accepted: the window's renames in a table are taken back together, the question belongs to the type that is gone and cannot end unanswered (4.1), and the join's banners come before a save can join (task 10). Its last check confirmed those and found three histories still open, each closed by a simpler rule: Excel is read with the window's new names before the join, a type counts with every row that names it, and a question ends only with an answer or when its type is deleted (4.1). Those three, and what the owner's last two answers changed (4.1, 4.2, 9 and 10), went to a fifth reader, who found 2 must-fix and 6 should-fix points, all accepted: the rename button could move another type that had taken P1's name since, and the question was lost on some ways of saving. The questions are now data of the project like its rows, and the button is there only while P1 is as the window left it. The same reader checked those and found three more, fixed as proposed and not read again: the button never comes back once it has gone, Undo brings back a question it ended, and task 11's order.

## 12. The files here

- `index.html`: the page for the owner, and `build.py`, which makes it from the pictures and its words.
- `shots/`: the pictures, `<light or dark>-<number>-<state>[-small].png`.
- `study/capture.ps1` and `study/compose.py`: how the pictures are made. A hidden desktop draws the dim behind a card as opaque black, so `compose.py` puts the 40 % dim back over the picture of the same window.
- `study/XlsxRead.cs`, `XlsxWrite.cs`, `Program.cs`, `proto.csproj.txt`: the trial reader and writer. `check.py` compares with openpyxl. `noui.py` compiles the layers of section 5 apart on net8.0, and runs `order.cs`, the check of task 1's order with no dispatcher. `property.py` builds and runs `property.cs`, which checks that an open question lives through our writer and Excel's save. `lock.ps1`, `lock2.ps1` and `replace.ps1` measure Excel's lock and `File.Replace`, with and without a backup name.
- `study/save-check.cs`: how Windows answers when a file takes another's place (task 5). It removes nothing it makes.
- `study/excel-check.cs`, `excel-check.csproj.txt`: what Excel makes of the files the built writer writes (task 4). CI has no Excel, so it is run by hand.
