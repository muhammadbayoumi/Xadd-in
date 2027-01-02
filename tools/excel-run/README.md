# excel-run: the hidden steps of the one run in Excel

The list is on [#1956](https://github.com/muhammadbayoumi/Xadd-in/issues/1956#issuecomment-8158753702). This tool runs its steps 1 to 7 and 23, those of a hidden Excel. It is no part of the product: nothing of the product or of a release references it. The steps that need a window on the screen (8 to 22) are not here.

## Who may start it
- **Only the coordinating session starts it, and only on the owner's word:** a new one for each run in Excel. That run comes after the refresh, with every Excel closed.
- `prepare` and `check` start no Excel. Another session that needs them, to see whether the tool still fits a build, asks the coordinating session first.
- **CI builds it and tries what needs no Excel** (`tests/ExcelRun.Tests`). It starts neither this program nor an Excel. A pull request that is red there changed something that this tool uses, or how its source is written: see which, and mend the tool or the test in the same pull request.
- **No result file, picture or folder of copies goes into the repository, an issue or a pull request.** They may hold the user's account. Write what was seen in your own words.

## The commands
From the repository's root, with `<build>` the folder of the refreshed `mbiXaddin.dll` (`mbiXaddin\bin\Debug`):

```powershell
dotnet build tools/excel-run -c Release
```
```powershell
tools/excel-run/bin/Release/net48/excel-run.exe prepare . <build>
```
**Again after each refresh:** step 5 prints files that the build itself writes here, so old copies show an old build. It makes the copies A to H and P from `docs/rebarx/cases`, in a new folder with the time in its name under `%USERPROFILE%\xadd-excel-run`, and says where. A folder in OneDrive or on another computer is refused, a link to one too. C is one file: step 3 makes C1 to C9 of it. `made-by-excel-run.txt` holds each copy's hash, and a run refuses a folder without it, or one in which a copy that the step uses is another one by now. The steps on the screen may change theirs.

```powershell
pwsh tools/excel-run/run.ps1 -Step check -Copies <copies> -Build <build>
```
All that can be tried without Excel: the build's libraries and classes, the copies, a save, and the watch on Excel.

```powershell
pwsh tools/excel-run/run.ps1 -Step all -Copies <copies> -Build <build>
```
**`-Step probe` first:** it tries every kind of call into Excel once, on copies of its own, and writes down each answer or error. It goes on after an error, and after a dialog with a new Excel, without the call that brought it, so that one run tells all. It also measures the printed form, as our file has it and as it stands in an open workbook, and tries what would bring all of its columns onto one page.

**`-Step rows`** asks Excel one question for #2956, in five short cases, of which the first is the add-in's own: which call makes a real row of an empty table's blank one. It judges nothing, and is not in `all`. **`-Step hidden`** does the same for #2697: what Excel answers about hidden rows, for each way of hiding them, and where an array over them goes.

The steps 0 to 7 in order. **Better one by one, 4 first,** as `-Step 4`: it is short, and tries the start, the watch and the end of Excel. A step that is stopped then costs that step alone, and one can be run again as often as needed. Step 0 makes in Excel what only Excel can make for the steps on the screen: D's protected structure, E's last column, F's filter.

```powershell
pwsh tools/excel-run/run.ps1 -Step 23 -Copies <copies> -Build <build>
```
**Last of the whole list,** after the steps on the screen: in the first measurement a read-only file ended Excel.

The result is `result-<step>-<time>.md` in the folder of copies: what was expected, what was seen, and pass, FAIL, seen (only to be known) or not tried. It is written line by line, so a run that is stopped leaves what it had. The files that the steps wrote are under `work`, a folder for each run.

## What it does and does not do
- **It runs the build's own code.** No product library stands beside it, and it refuses to start if one does. It makes the add-in's classes for Excel's workbooks as the add-in does, and presses Save and Open in Excel through the same code as the web window. What a printed sheet has to hold is what that code asked its writer for.
- **It starts an Excel of its own,** in safe mode, and stops if an add-in runs in it all the same: if .NET, a loader of add-ins or a registered add-in's library is loaded in the process. Excel itself answers no question about its add-ins in safe mode. It sets no option of the user's. Excel may keep the starter file among its recent files. It runs on a desktop that nobody sees, and refuses the one that the user sees.
- **It ends only that process.** Windows ends it too when this program ends in any other way. If an Excel is open already, it stops and says so. A workbook that came into its Excel from elsewhere is kept as a copy, with what was not saved in it, before it is closed.
- **It stops at once** (the probe goes on with a new Excel) when Excel shows a dialog, whose words and picture it keeps and in which it presses nothing, or a window that is not named here, when a step's time is over, when Excel ends by itself, or when a file changes or comes that the case does not name: that is looked at after every case. Excel's own questions stay on, so that one which the user would get is seen. A dialog that shows how far an export has come goes by itself: a dialog counts from its third second, and one of an export from its 25th.
- **A result holds no name, account or file of the user's from a dialog.** Only the names of buttons and Excel's known sentences are written, from a short list; other texts are counted. The picture of the dialog shows them all, and stays in `work` on this computer: do not post it.
- **It leaves the clipboard alone.** Step 1 writes its block by the call that a paste comes to, and says so.
- **It deletes nothing** but the clones that `prepare` itself makes of a case and saves under another name. Each case has a copy of its own under `work`.

## What it leaves
An Excel that is ended while it holds a workbook keeps a line for it under `Resiliency\DocumentRecovery` in its settings, and the next Excel in safe mode shows a dialog for these lines. So the program looks at them before each start and after each run:
- **A line that names anything outside the folder of copies is the user's own unsaved work.** The program stops, and takes nothing away.
- The lines of its own copies stop it too, unless `run.ps1` has `-ClearTraces`: then those lines go, each kept first in `work\traces-….txt`, and the result says which. Taking them away changes Excel's settings, so it is asked of the owner first.
- What Excel has turned off (`DisabledItems`) and how each add-in is set to load are read before and after. A change is written in the result, and the exit code is 3.
- It never looks for or touches the recovered files themselves, under the user's profile.

Windows gives the programs of a packaged app, as the one that starts these runs, a copy of the user's settings of its own. There the lines are in that copy, and the user's own Excel does not see them (looked at on 2026-12-29).

## What it cannot say
- Step 2's times are from outside Excel, where every call goes between two processes: inside the add-in it is shorter.
- Step 5 compares how many pages Excel's PDF has, and where Excel says that each begins. It does not read the PDF's own words page by page.
- Step 6's press with nothing changed finds the button off, so the writer of results is not asked for the same again. The press after it, with a change that is not of the schedule, asks it.
- Step 6 without a printer is not tried: it would need the user's printers taken away.
- Excel in safe mode is not the user's Excel with its other add-ins.
- A workbook that came into its Excel from elsewhere can be kept only while that Excel answers. One that hangs is ended, with what was not saved in it.
- If it had to end Excel, the next Excel may offer to start in safe mode: the answer is No.
