# SP-S window spike: record

Approved by the owner 2026-12-16 («تجربة قصيرة أولًا», #303 -7751214607, #131). Its results decide how `ShellWindow`
(H1 of #303; `docs/stationx/STATIONX-DESIGN.md` 3.2.1-3.2.6, 3.3) is built. Branch `claude/sp-s-window-spike`,
**never merges**. Questions from `docs/stationx/facts-ui-build.md` §9 items 1, 5, 8 and SP-S2/SP-S3
(`STATIONX-DESIGN.md` :2661-2669).

## Set-up (measured 2026-12-16)

- Excel 16.0.20527 (Click-to-Run, **64-bit**), Windows 10.0.26300, .NET 4.8 (CLR 4.0.30319.42000).
- **One monitor**: `\\.\DISPLAY1` 1920x1080, effective DPI 144 (150 %); system DPI 144. Office's DPI mode was
  left as it is (not changed: it is the owner's setting).
- `Spike.cs`: a plain COM add-in (`IDTExtensibility2`, ProgID `SpSWindowSpike.Connect`, no VSTO). It runs every
  measurement **on Excel's main thread** and logs each event with a sequence number, the native thread id, and the
  thread's DPI context named with `AreDpiAwarenessContextsEqual`.
- `run-spike.ps1`: registers the add-in per user with `LoadBehavior 0`, then for **each scenario starts a fresh
  `Excel.Application`** (its own EXCEL.EXE; the PIDs running before are recorded and never touched), connects the
  add-in through `COMAddIns.Item(progId).Connect`, calls `Run(scenario)`, waits for `scenario-done`, quits that
  instance, and at the end removes the registration and every trace Office wrote (`traces.ps1`).
- The real Xadd-in (`mbiXaddin`, LoadBehavior 3) loaded in every spike instance too, as in real use. Its registration
  was only read.
- Raw logs: `out/spike.log` (in-process), `out/driver.log`, `out/reg.log`.

### Plumbing facts (worth keeping)

1. **The Claude app's shells see a virtualised HKCU**, with or without the tool sandbox: keys written there are
   invisible to an Excel started through COM (DISP_E_BADINDEX from `COMAddIns.Item`). A process created through WMI
   (`Win32_Process.Create`) writes the real HKCU; `reg-spike.ps1` and `traces.ps1` run that way.
2. Declaring `IDTExtensibility2` with a bare `ref Array custom` **crashes Excel in clr.dll** (0xc0000005, exit
   80131506) on `Connect`: the default marshalling of `System.Array` is the `_Array` interface. It must be
   `[MarshalAs(UnmanagedType.SafeArray, SafeArraySubType = VarEnum.VT_VARIANT)]` (as SP-E2 has it). After the crash
   Office's resiliency wrote `Resiliency\DisabledItems` and the next `Connect` failed with E_ABORT; `traces.ps1`
   removes those values.
3. A call from outside the process into the add-in's automation object arrives on an **MTA RPC thread** of Excel, not
   the main thread (the .NET object is agile). `Run` therefore only posts to the main thread.
4. **Posting `WM_CLOSE` to a workbook's `XLMAIN` quits all of Excel** (every workbook gets `WorkbookBeforeClose`, then
   `OnBeginShutdown`, `OnDisconnection`). The close box (`WM_SYSCOMMAND SC_CLOSE`) closes only that workbook.

## Q1. Owner model

How: `Form.Show(IWin32Window)` with owner = `Application.ActiveWindow.Hwnd` (scenario `q1-active`) and
`Application.Hwnd` (`q1-apphwnd`); a keeper workbook stays open. Z-order by walking `GetWindow(GW_HWNDPREV)` from the
owner, visibility by `IsWindowVisible`.

| Measured | Raw result |
|---|---|
| Which window is the owner | `Application.Hwnd` == `ActiveWindow.Hwnd` == `wb.Windows(1).Hwnd` at the press, class `XLMAIN` (Excel is SDI: one top-level `XLMAIN` per workbook window). `Application.Hwnd` **follows activation** (changed to the other workbook's `XLMAIN` after `wb2.Activate`). `q1-apphwnd` therefore behaves exactly as `q1-active` when taken at the press. |
| Above its workbook window | yes in every snapshot, including after the owner was re-activated (`formAboveowner=True`) |
| Owner minimised | form hidden (`WM_SHOWWINDOW 0, SW_PARENTCLOSING`, `IsWindowVisible` false); restored with the owner (`SW_PARENTOPENING`) |
| User switches to another workbook | form stays visible, above its own workbook but **below the other workbook's window** (`formAbovewb2=False`); back on top when its workbook is re-activated |
| Its workbook closes (`wb.Close`, and the close box) | `WorkbookBeforeClose` first (form alive and visible), then `WM_DESTROY` → `OnHandleDestroyed` → `WM_NCDESTROY`. **No `FormClosing`, no `FormClosed`.** `IsDisposed` stays false: the Form object is never disposed; if nothing disposes it, the finaliser later calls `Dispose(false)` **on an MTA thread** (seen in `s3-userclose`, `s3-cancel`, `quit`). |
| View > New Window, first window closed | form owned by window 1 is destroyed with it (same sequence, no `FormClosing`); the workbook stays open with window 2. Confirms the recorded limitation in 3.2.1. |

Conclusion: own by the `XLMAIN` of `ActiveWindow` at the press (it *is* `Application.Hwnd` then, but only then);
**cleanup must run in `OnHandleDestroyed`, and must also `Dispose` the form there (posted), because `FormClosing`
does not fire and WinForms never disposes it when the owner destroys it.**

## SP-S3. Lifecycle

| Measured | Raw result |
|---|---|
| Order on workbook close | `WorkbookBeforeClose` → (Excel closes) → form `WM_DESTROY`/`OnHandleDestroyed`. The form is alive and visible throughout the handler. |
| Write inside `WorkbookBeforeClose` | accepted: `Range.Value2` written and read back, `Saved` turned **False** (so Excel's own save prompt would follow; the prompt itself was not shown: the spike set `Saved = True` to run unattended). |
| `Cancel = true` | workbook stays open and **the form stays alive and visible** — for the close box and for `wb.Close(false)` from code (`Close` returns normally). |
| Excel quits (`Application.Quit`, and `WM_CLOSE` to `XLMAIN`) | `WorkbookBeforeClose` for each workbook → `OnBeginShutdown` → `OnDisconnection` (where VSTO runs `ThisAddIn_Shutdown`) → **only then** the form's `WM_DESTROY`. The form was still alive 1.5 s after `OnDisconnection`. |
| Focus after closing the form | **Without** an explicit activation, Excel's thread activated the **other workbook** (`WindowActivate Book1`, the keeper), not the owner. **With** `SetForegroundWindow(owner)` in `OnFormClosed`, the owner was the active window. Caveat: the owner was using another app, so Excel was never the foreground app (`SetForegroundWindow` returned false; foreground lock); these are thread-level activations. |
| Show | `Form.Show(owner)` activates the form (Excel's active window becomes the form). |

Conclusions:
- `IShellHost.Shutdown()` from `ThisAddIn_Shutdown` must close and dispose the windows itself: at quit no
  `HandleDestroyed` arrives before shutdown.
- The `WorkbookBeforeClose` route of 3.2.4 works as written (write accepted, `Cancel` keeps window and workbook).
- **Keep the explicit owner activation on close** (3.2.3): without it Excel activated a different workbook.

## SP-S2. DPI contexts

| Where | Thread context |
|---|---|
| `OnConnection` (connected after start-up), `WorkbookBeforeClose`/`WindowActivate`/… handlers, `OnBeginShutdown`, `OnDisconnection` | `SYSTEM_AWARE` |
| `Control.BeginInvoke` callback, WinForms `Timer` tick, `await` continuation (WindowsFormsSynchronizationContext, main thread) | `SYSTEM_AWARE` |
| A `BeginInvoke` onto the PMv2 form, and its `WndProc` | `PER_MONITOR_AWARE_V2` |
| Incoming out-of-process COM call (RPC thread) | `PER_MONITOR_AWARE` (v1) — the process default |
| Excel's windows `XLMAIN`, `XLDESK`, `EXCEL7` (`GetWindowDpiAwarenessContext`) | `PER_MONITOR_AWARE` (v1), DPI 144 |

A form created in a `SetThreadDpiAwarenessContext(PER_MONITOR_AWARE_V2)` block (returned `SYSTEM_AWARE`, restored
to `SYSTEM_AWARE`): window context `PER_MONITOR_AWARE_V2`, `GetDpiForWindow` 144, **WinForms `DeviceDpi` 96** (also
96 for a System aware form). A form created without the block: `SYSTEM_AWARE`. `WM_DPICHANGED`: **not measured,
one monitor only** (a programmatic move had no other monitor to go to).
`GetDpiAwarenessContextForProcess`/`GetProcessDpiAwareness` on Excel's own process report the **calling thread's**
context (1 on the main thread, 2 on the RPC thread, PMv2 inside the block), so they cannot show "the process
awareness"; the RPC thread and Excel's windows say the process default is Per Monitor v1.

Conclusion: route C (context block) works in Excel; every entry the shell gets from Excel or from its own
timers/awaits is System aware, so rule 2 (all control updates through `IShellDispatcher.Post` on the shell form) is
**required**, not optional; take DPI from `GetDpiForWindow`, never `DeviceDpi`/`Graphics.DpiX`.

## Q8. PMv2 window owned by Excel's Per Monitor v1 window

z-order: above its owner in every snapshot, also after `SetForegroundWindow(owner)`; activation: `Activate()` gives
the PMv2 form `Activated` and makes it the active window; the owner stays `PER_MONITOR_AWARE` and the main thread is
back to `SYSTEM_AWARE` after the block and after closing (no forced reset seen).
Conclusion: the mixed-mode ownership of 3.3 rule 9 behaves like same-mode ownership on one monitor.

## Not measured, and why

- `WM_DPICHANGED` and cross-monitor behaviour (Q8 on a second monitor, SP-S2 move): this machine has one monitor.
  **Needs the owner's machine with two monitors at different scales.**
- Foreground focus after close: Excel was never the foreground app (the owner was working in another app), so
  `GetForegroundWindow` stayed on that app; only thread activation was measured. **Needs the owner's eye** (or a
  rerun while Excel is in front).
- Office "Optimize for compatibility": changing it is the owner's setting; not touched.
- Excel's save prompt after the write in `WorkbookBeforeClose`: inferred from `Saved = False`, not displayed.
- 32-bit Excel: not installed.

## Changes to the ShellWindow design lines (STATIONX-DESIGN.md)

1. 3.2.1/3.2.2: owner = `ActiveWindow.Hwnd` at the press (the `XLMAIN` of that workbook window) — confirmed.
   `Application.Hwnd` is not a stable anchor (it follows activation).
2. 3.2.4: "whether WinForms raises `FormClosing` when a native owner destroys the window is unverified" → **verified:
   it does not.** Cleanup in `OnHandleDestroyed` stays, and must add: dispose the form (posted, on the UI thread),
   else it is finalised on an MTA thread.
3. 3.2.6: `IShellHost.Shutdown()` must close and dispose remaining windows itself; they are destroyed only after
   `OnDisconnection`.
4. 3.2.3: "On close the shell activates its owner window explicitly" → **keep, now evidenced**: without it Excel
   activated another workbook. Note `Show(owner)` activates the window; use `ShowWithoutActivation` for any open
   that must not take focus.
5. 3.3: the block gives a PMv2 window in Excel 64-bit; entries are System aware, Excel's windows Per Monitor v1;
   `DeviceDpi` is wrong (96) inside the block, so rules 3, 4 and 8 (`GetDpiForWindow`, no `DeviceDpi`) are required.
