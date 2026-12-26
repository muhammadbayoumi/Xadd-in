# Test: RebarX's flow in a web window opened from Excel

**A throwaway test for [PR #1955](https://github.com/muhammadbayoumi/Xadd-in/pull/1955). Not a first version. It is not merged, not in `mbiXaddin.slnx`, and not in any release.**

**Question:** does the owner's RebarX flow work well with a WebView2 window opened from Excel?

- **Yes:** one web interface can serve the desktop hosts and the web.
- **No:** the desktop stays native, with a web interface beside it later.

A failure in check 1, 2, 3 or 5 with no sound fix means **No**. The other checks are recorded and reported.

## What is built

- One VSTO add-in for Excel, .NET Framework 4.8, with its own name and identity (`MbiWebWindowTest`).
- One top-level window with its own taskbar button and **no owner**. Windows hides an owned window when its owner is minimized ([Microsoft](https://learn.microsoft.com/en-us/windows/win32/winmsg/window-features)).
- A local web page in Oxygen's colours at Xadd-in's pin, v0.1.4 (`oxygen.json`). It loads nothing from the internet.
- The page is an empty shell (title, side list, page area). RebarX's Piles table fills it. A second made-up product fills the same shell with no RebarX in it.
- Data moves only when the user switches between the window and Excel ([owner's decision](https://github.com/muhammadbayoumi/Xadd-in/pull/1955#issuecomment-8067807415)).

## What counts as a pass, decided before running

Written on 2026-12-25, before any code. "Lost" and "wrong" are found by comparing every cell with a known set of values, not by looking.

| # | Check | Pass means |
|---|---|---|
| 1 | Typing in the table with Excel minimized: Tab, Enter, arrows, F2, Esc, Alt keys, Ctrl+Z, Arabic | Each key does in the table what it does in an Excel cell. No key reaches Excel. Each Alt key reaches the page once. Arabic text is stored as typed and shown joined and right to left. Real key presses are used, not scripted page events |
| 2 | Paste 500 rows copied from Excel, and copy back | All 500 rows and all columns match in both directions, decimals, empty cells and Arabic included. One Ctrl+Z removes the whole paste |
| 3 | The whole flow ten times in a row | Ten of ten. Every value matches at every switch. A second open workbook is unchanged, cell by cell. After every switch the front window is the expected one, and the next key typed lands in it without a click |
| 3b | Two projects from two workbooks in the one window | Each switch writes to the workbook its project was started from, whichever workbook is active in Excel, checked cell by cell in both. The window keeps the keyboard when the active workbook changes. When one workbook closes, the other project still works, nothing is written to the wrong workbook, and the window says the closed project has no workbook now. A failure here counts as a failure of check 3 |
| 4 | The user brings Excel back by hand and clicks between the two | **Record only.** After each of ten clicks each way, which program got the next key |
| 5 | Closing the window, closing Excel, and a crash of the page | Excel's window is back on screen after the window closes and after the page crashes. No Excel process is left without a visible or minimized window with a taskbar button. Closing Excel ends its process, and nothing typed is dropped without a question |
| 6 | Other workbooks open at the same time | **Record only.** Which windows minimize and which come back |
| 7 | Two monitors with different scaling, and 32-bit Excel | Not tested unless available. See "The machine" |
| 8 | Office sets browser arguments itself ([#5770](https://github.com/MicrosoftEdge/WebView2Feedback/issues/5770)) | With that same variable set inside the running Excel, before and after the first opening, the window still opens. A second Excel process with a different value also opens it |
| 9 | Time to the first usable table, and memory | **Report only.** The owner accepts a slower and heavier window |
| 10 | Added download size | **Report only.** The WebView2 files and the web pages apart, raw and zipped, against the 1.0.1.89 package (6,447,911 bytes) and the cap in `tools/release-g12.ps1` (7,415,097 bytes). The test's page is smaller than a finished one would be, so its size is a floor, not a forecast |

A failure is tried again only after a change that explains it. The first result stays in the table beside the new one.

## Order

1. Check 1, typing in the table. If it fails with no sound fix, stop and report.
2. Check 4, clicking between Excel and the window. It is recorded early because it is the best-known fault, but it does not decide the answer: the owner's flow switches with a button.
3. Checks 3, 5 and 2, then the rest.

There is **one window for all open projects**, by the [owner's decision of 2026-12-25](https://github.com/muhammadbayoumi/Xadd-in/pull/1955#issuecomment-8067072874). It replaced one window per workbook (#1189).

## Safety

- Blank and sample workbooks only. An Excel that the owner has open is never closed, minimized or restarted.
- Other sessions also start Excel on this PC. The test records the process id of each Excel it starts and touches no other.
- Tell the coordinator session when the test is finished with Excel. It holds back the refresh of the owner's add-in until then.
- Before the test, save the list of Excel add-ins, their load settings and Excel's list of disabled add-ins. Compare them after it. The crash check must not leave the owner's own add-in disabled.
- **Register and check from the user's own terminal.** This session's app may keep a private copy of registry changes, so reading them back here proves nothing.
- At the end, remove the test add-in's registration and its trust entry, and show that both are gone.

## The machine, checked on 2026-12-25

| Item | Found |
|---|---|
| Excel | 64-bit, 16.0.20625.20254. Not running at the time |
| WebView2 Runtime | 159.0.4402.78, already installed |
| Monitors | One. **Two monitors with different scaling cannot be tested here** |
| 32-bit Excel | Not installed. **Cannot be tested here** |
| Build tools | Visual Studio 18 with the Office tools; WebView2 SDK 1.0.3537.50 already on the PC |
| Memory | 31.7 GB |

## State

- [x] Pass criteria written
- [x] Machine checked
- [x] The owner agreed on 2026-12-25 («موافق»): at most 3 hours, starting after the weekly limit renews at 23:00 UTC. About one hour of it types on their PC, unlocked and with nobody using it. The test add-in's registration and trust entry are temporary. If an Excel is open at the start, the typing part waits for their answer
- [x] Test add-in, page and driver written, and the add-in builds. **No check has run yet, and Excel has not been started**
- [x] 2026-12-26, first attempt, started 02:07. The registering build was sent to the owner's terminal at about 02:18 and did not run until 07:43. What held it is not known; it ran when the owner was back, which would fit a prompt waiting for an answer. Meanwhile the PC went to sleep at 03:18, idle, and woke at 07:42. The 3 hours were over and the owner was using the PC, so the test stopped there. The build registered the add-in at 07:43; `unregister.ps1` removed it minutes later, and the add-ins, trust entries, disabled list and certificates were the same as before the build
- [ ] The owner's word on a new time

Next time, run the registering build while the owner is still at the PC, and only then ask for the hour of typing.

To continue: `build.ps1` (registers) and `unregister.ps1` (removes and compares) run in the owner's own terminal, not in this session's shell. Then `driver start`, `driver open`, `driver typing`. The driver's other checks are still to be written.

- [ ] Checks 1 to 10
- [ ] Registration removed and shown to be gone
- [ ] Results on PR #1955, and a short report for the owner in Arabic
