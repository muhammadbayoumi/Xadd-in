# How the mbi window works with Excel, AutoCAD and Civil 3D

**Status: a future plan.** The owner answered on 2026-12-29. Nothing here is built, tried or scheduled until they ask for it. The plan and its tasks: [#3026](https://github.com/muhammadbayoumi/Xadd-in/issues/3026).

Code read on `main` at dfd42046f. [Picture 1](page/q1.png) · [Picture 2](page/q2.png)

## The decision

1. **One window for each running program,** holding only that program's products. No background program, and no `.exe` for the user.
2. **One writer of a project on a computer.** A second program opens it to look at, says which program has it, and offers editing once it is free. Between two computers, the join at the save stays as it is (#1956).
3. **AutoCAD and Civil 3D wait** for the owner's word.

## The three ways

![The three ways in three cases](page/q1.png)

| | One window per program (chosen) | One window and a background program of ours | One window, held by the first program |
|---|---|---|---|
| RebarX in Excel, StationX in Civil 3D | Two windows, no trace of each other | One window with both | One window with both, inside Excel |
| Both in one program | One window with both | The same | The same |
| Excel crashes | Its window goes, its work comes back with it | The window stays, and says Excel is closed | Civil 3D's window goes too |
| Cost | A thin part for each program over shared parts | The same, plus a program to install, sign, update and restart, and a protocol between it and each host | The same, plus the protocol, and moving the window when its host closes |
| Main risk | The window inside Civil 3D is not tried yet | A silent second program, and a version of it that differs from the add-in's | One program's fault takes the other's work off the screen |
| The owner's earlier words | Agrees | Touches both: no `.exe` for the user to download, and no trace of a product that runs elsewhere (#1955) | Touches the second |

"One window" (#1174, #1955) was said of the tool inside one program, against a window for each button or each workbook. The answer above settles that it does not reach across programs.

## Each case

| Case | What happens |
|---|---|
| A request for the drawing or the workbook | It goes to the program the window lives in, by a direct call. No request crosses to another program. |
| Something is needed in the other program | It goes through a file: a DWG or DXF for CAD, the `.xlsx` for Excel. Windows opens it. |
| The program is busy, such as in cell editing or a CAD command | The step waits, and the window says so by the program's name. Today those sentences say Excel. |
| The program closes | The window closes without a question, and unsaved work comes back next time (#1956) |
| It crashes | The same, from the last recovery copy. Other programs' windows are not touched. |
| A program starts while another's window is open | It opens its own window. The first does not change. |
| Two copies of one program | A window for each. Each already keeps its own browser folder and recovery folder. |
| Minimising and two monitors | As decided for Excel: the window is independent, with its own taskbar button. An owned window would always stay above its owner and be hidden with it ([Windows](https://learn.microsoft.com/en-us/windows/win32/winmsg/window-features)). |
| The project tree | Only this program's products, each project under its product's mark |
| Licence, account and settings | One licence, account and look for the computer. Each window keeps its own place. |

### AutoCAD and Civil 3D

Civil 3D is AutoCAD with more: the same program file and the same plug-in system. So one add-in serves both, with one window. What reads alignments, surfaces or other Civil objects needs [Civil's own libraries](https://help.autodesk.com/cloudhelp/2025/ENU/Civil3D-DevGuide/files/GUID-267E68C8-AD2D-4F7F-87DF-831018D56CDB.htm), so it is a separate part that loads only in Civil 3D. A bundle can [name the products and versions](https://help.autodesk.com/cloudhelp/2025/ENU/AutoCAD-Customization/files/GUID-1591CA01-EF87-48CD-952B-772FE26037F1.htm) each part is for.

## What each program runs

| Program | .NET | Bits | WebView2 |
|---|---|---|---|
| Excel, by a VSTO add-in | [.NET Framework only](https://learn.microsoft.com/en-us/visualstudio/vsto/visual-studio-tools-for-office-runtime?view=visualstudio); ours is 4.8 | 32 or 64 | Works today |
| AutoCAD and Civil 3D 2021 to 2024 | [Framework 4.8](https://help.autodesk.com/cloudhelp/2026/ENU/AutoCAD-Customization/files/GUID-D54B0935-1638-4F97-8B37-1EC3635A1E71.htm) | 64 | Not tried |
| 2025 | .NET 8, with [.NET 10 updates announced](https://blog.autodesk.io/autodesk-desktop-products-2025-2026-net-10-updates/) for 2025 and 2026 | 64 | One [forum report](https://forums.autodesk.com/t5/net-forum/using-the-webviewer2-package-version-issues/td-p/12941602) of its loader failing in 2025 |
| 2026 | .NET 8; .NET 10 from Update 1.2 (same Autodesk page) | [64](https://help.autodesk.com/cloudhelp/2026/ENU/AutoCAD-ReleaseNotes/files/installation/INSTALLATION_REQUIREMENTS_AUTOCAD_2026.html) | Not tried. Dynamo in Civil 3D 2026 brings version 1.0.2478.35; ours is 1.0.3537.50. |
| 2027 | .NET 10, and [not binary compatible](https://blog.autodesk.io/autocad-2027-sdk-what-every-plugin-developer-needs-to-know/) with 2026 | 64 | Not tried |

WebView2 itself [supports](https://learn.microsoft.com/en-us/microsoft-edge/webview2/) .NET Framework 4.6.2 and later, and .NET 5 and later.

So the shared parts build for `net48` and `net8.0-windows`, and the thin CAD part is built once for 2025 and 2026 and once for 2027. Versions 2021 to 2024 would add a third build. Which versions come first is part of the CAD add-in's own study.

**The build trial.** `mbi.platform`, `mbi.window.webview` and `mbi.cad` target `net48` only. In a scratch copy only their project files were changed to `net8.0-windows`. All three built with 0 errors, and one repeated warning (MSB3277) about two versions of a framework assembly. They were built, not run.

## Built today, and only planned

| Built | Planned only |
|---|---|
| The web window from Excel, in the Developer build, for one product | One window holding RebarX and StationX in Excel |
| Two products in one frame, proven by `TwoProductsTests` | Any CAD add-in |
| Project core, project file, pages and RebarX core on both runtimes | The window on .NET 8 |
| A browser folder and a recovery folder for each running program | Opening to look at only |
| The join at a save, when another program changed the file | The licence outside the Excel add-in |

StationX has an empty native window and no project file yet.

## What changes in the parts already built

- **`WebWindowRun`** mixes what any program needs with what is Excel's, and is made for the first product pressed.
- **Shared sentences** name Excel or Office.
- **Helpers and the licence** that never call Excel sit in the Excel add-in. The next section says where the helpers go.
- **The taskbar identity** is one fixed name, so windows of two programs would share a button.
- **Recovery** takes over the copies of products that this program does not have. They stay out of sight until it closes. Only a second host can reach this.

None of these stops #1969. Its builders were [told the same day](https://github.com/muhammadbayoumi/Xadd-in/issues/1969#issuecomment-8185036375) which four habits keep the work from being done twice.

## Where the Windows helpers go

`NativeDpiApi`, `NativeShellWindowApi`, `NativeWindowFrameApi`, `NativeControlThemeApi`, `HoldWatch`, `ShellSettingsFile` and `OneDriveFolders` call Windows and never Excel. AutoCAD needs them all. Guard G13 (`tests/Sync.Tests/ModuleCodeRuleGuardTests.cs`) allows no direct Windows call, thread or blocking wait under `platform/`, and by the coordinator's ruling of 2026-12-29 it stays.

| Place | For | Against |
|---|---|---|
| **A small project of its own, `hosts/mbi.host.windows` (proposed)** | One copy for every host. G13 stays whole. The gallery and the tests reference it, where today they link the files one by one. | A new root folder, which each guard must be told about |
| Stay in `mbiXaddin/PlatformBridge`, linked into the CAD add-in | Nothing moves | The CAD add-in would be built from the Excel add-in's folder |
| In `platform/`, with an exception in G13 | No new folder | Loosens the guard for the code it protects |

Its row in `DependencyRuleTests`: the base library, WinForms and drawing, `mbi.platform`, `mbi.window.core`, `mbi.window.webview` and Newtonsoft.Json. Only a host's own code may reference it. `NativeKeyRoute` stays with Excel, since it works around Excel's message loop.

**One trap.** `tests/Shared/ModuleCodeFolders.cs` is one list for three guards. Left out of it, the new project would be in no dependency table and nobody would notice. Added to it as it stands, G13 would fail. The list has to say which guard reads which folder.

Until then the interface goes in `platform/`, and a new helper in `mbiXaddin/PlatformBridge`, in a file of its own that calls nothing of Excel. The task: [#3036](https://github.com/muhammadbayoumi/Xadd-in/issues/3036).

## #2966, side tabs in their own windows

The owner chose all three ways of moving the side pane on 2026-12-29, a tab in a window of its own for a second monitor included.

**Who owns that window, in every host: the main window of the same program.** It runs in the same process and on the same thread, shares the browser, and closes with the main window, which alone holds the projects and the saves. It is still independent on screen, with its own taskbar entry. If the program crashes, both go. A tab is never moved to another program's window.

#2966 does this already, read at 7bf6ad9d3: `ProductWindow.OpenTab` is in the shared part, so AutoCAD needs no second version of it. The only repeat is the taskbar name `mbi.window`, typed in a second place, which task 2 of the plan replaces with a name from the program.

## The second question

![What the second program sees](page/q2.png)

Today nothing marks a project as open. Both programs edit it. At the save the changes are joined, and where both changed one cell, the file's value stands and a button puts the typed one back. The mark that the decision needs is a file held open in the user's local folder. Windows frees it when a program ends or crashes, and `RecoveryFolder` already relies on this.

## Not settled

- Whether the window opens well inside Civil 3D. An earlier trial got no answer from its window, and the cause is not known.
- Which AutoCAD versions come first.
- How the "view only" banner looks, and the window's title and mark with two products. Each is a design study of its own.

## The pictures again

`cd page`, `python -I -X utf8 build.py`, then `sh shot.sh <a scratch folder>` with Edge installed. It opens no window, and `data-layout="clean"` means that no label overlaps or is cut.
