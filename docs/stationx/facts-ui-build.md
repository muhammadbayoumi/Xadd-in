# Facts: Xadd-in interface code, build and tests (for StationX)

Status: complete (2026-12-01). Sections 0-1 were written by an earlier run that was interrupted; sections 2-9 were
added by the resumed run, which re-read the code that sections 0-1 cite and found them accurate.

Scope: the facts a StationX design needs about Xadd-in's interface code, its build and its tests, verified at
Xadd-in commit `b3a4b11` (`b3a4b11c83c82b5b8cb0dbdd03989548c0c28143`, "Delete mbiXaddin/_Archive/IdentityIntelligence
directory"). The working tree's uncommitted change to `mbiXaddin/mbiXaddin.csproj` is a local artefact and is ignored:
every csproj citation is read with `git show b3a4b11:mbiXaddin/mbiXaddin.csproj`. Every other file was read from the
working tree, which `git status --short` shows identical to `b3a4b11` apart from that csproj. Nothing was written inside
any repository; builds and tests were not run (they would write `bin`/`obj` into the repository).

Conventions: code is cited as `path:line` relative to `C:/Users/Muham/Desktop/mbi/Xadd-in` at `b3a4b11`. Web sources
are cited by URL and section. "(unverified)" marks anything not confirmed from a source. Every effort figure is an
estimate.

## 0. Summary for the designer (read this first)

- There is no Excel-owned modeless window in Xadd-in today. The only top-level non-dialog window, the Log Viewer, is
  opened with `form.Show()` and no owner (`mbiXaddin/UI/TaskPane/Views/LogViewerPanel.cs:1603-1619`). Every other
  window is a modal dialog owned by `Application.Hwnd` (`mbiXaddin/Infrastructure/UI/DialogHelper.cs:288-299`), which
  in SDI Excel is the active workbook's window. The StationX shell is therefore the first owned modeless window, and its
  ownership, activation and DPI rules are new code (section 2). The Log Viewer's layout (bars, fixed sidebar, list,
  status bar) is the nearest precedent for the shell (4.1).
- Ownership is per workbook window: Windows destroys an owned window with its owner and hides it when the owner is
  minimised, and Microsoft notes that in Excel 2013+ a modeless form stays on top only of the workbook window that was
  active when it opened. Whether ownership can be moved afterwards is contradicted between two Microsoft pages (2.2).
  The add-in subscribes to no Excel window or workbook event today (2.4).
- Modeless forms must run on Excel's main thread (VSTO guidance), so on Excel's message loop. WinForms keyboard handling
  there relies on Office's component manager, which WinForms finds through the thread's COM message filter; Xadd-in
  replaces that filter first thing at start-up (`mbiXaddin/ThisAddIn.cs:255`). Whether this breaks Tab, Enter/Esc and
  mnemonics in a modeless window is (unverified) and is spike question 2 (2.3).
- The shared dialog chrome (`FluentDialog`) is borderless, owner-drawn, and installs a global low-level mouse hook to
  "buzz" when the user clicks outside it (`mbiXaddin/Infrastructure/UI/FluentDialog.cs:44-57`, `:268-280`, `:314-322`).
  It is built for MODAL dialogs; as the base of a modeless window it would buzz on every click into Excel.
- DPI: no DPI awareness is declared or set anywhere in the add-in. Two classes cache one process-wide factor from the
  desktop DC (`DialogTheme.cs:33-43`, `IconService.cs:141-157`); task-pane views use raw pixel sizes. Microsoft: Office
  runs its calls into add-ins (ribbon clicks included) in System DPI aware context, an add-in's top-level windows may use
  any mode, task panes never get DPI notifications, and GDI+ does no DPI scaling at all. A per-monitor StationX window
  therefore needs a context block at creation and per-window DPI everywhere; whether WinForms' own PMv2 support can be
  switched on inside Excel is (unverified) (section 3).
- Theme: no form follows the Office theme; all custom colours are fixed light-theme values in three separate palettes.
  No documented way for a VSTO window to read the Office UI theme was found (2.6).
- No `AccessibleName`, `AccessibleRole`, `AccessibleDescription` or `TabIndex` is set anywhere in the add-in; the
  editable grid, tree, status strip and drawing canvas StationX needs have no in-house precedent (section 4).
- Build: one legacy (non-SDK) VSTO csproj with every file listed by hand, C# 7.3 by default, no `ProjectReference` yet,
  ClickOnce manifests signed with a pinned certificate, not strong-named. Open question R16 is answered by Microsoft's
  documentation and by the shipped manifests (copy-local references are published with a digest); only the
  `ProjectReference` path itself awaits the first build. The build already ships a generated `mbiXaddin.dll.config`
  (section 5). The 1.0.1.78 package is 6,006,604 bytes.
- Tests: ten SDK-style xUnit projects (nine `net8.0`, one `net48`), 1,108 test attributes, all linking production source
  files; no test instantiates a WinForms control. CI runs only the tests; the add-in is built only by the release
  workflow on a self-hosted runner (section 6).
- The earlier study's GDI+, DPI and memory notes hold, with one correction (`Graphics.DpiX` is not a per-monitor source)
  and two upgrades from unverified to documented (section 7). Sixteen spike questions close the file (section 9).

## 1. Theming

### 1.1 The dialog design system: DialogTheme, FluentButton, FluentDialog, ModernDialog

`DialogTheme` calls itself the "SINGLE SOURCE OF TRUTH for the add-in's dialog design system"
(`mbiXaddin/Infrastructure/UI/DialogTheme.cs:5-9`). What it holds:

| Token group | Values | Where |
|---|---|---|
| DPI factor | `Scale(px)` = `px * DpiX/96`, the factor computed ONCE per process from `Graphics.FromHwnd(IntPtr.Zero)` (the desktop DC, i.e. the system DPI) | `DialogTheme.cs:33-43` |
| Surfaces | Surface `White`; FooterSurface 250,250,250; HairLine 236,236,236; WindowBorder 216,216,216 | `:50-53` |
| Text | Body 50,50,50; Label 90,90,90; TextMuted 120,120,120 | `:56-58` |
| Fields | FieldBorder 207,207,207; FieldFill 247,247,247; SelectionBg 215,236,226 (green tint); RowSeparator 238,238,238 | `:61-64` |
| Type scale | "Segoe UI" / "Segoe UI Semibold": Title 13.5 pt Semibold, Body 9.5, BodyStrong 9.5 Semibold, Label 9, Section 8.25 Bold; each call returns a NEW Font the caller must dispose; point sizes deliberately NOT passed through `Scale()` | `:85-101`, rationale `:69-83` |
| Button metrics | 84 x 28 px, spacing 8 px, all through `Scale()` | `:104-106` |
| Secondary button, close glyph | border 204,204,204; hover 240,240,240; close glyph 130,130,130; close hover 232,60,60 | `:109-114` |
| Accents | AccentPrimary 33,115,70 ("Excel Green", #217346); Warn 240,164,0; Error 218,50,50; Question 0,120,212; `AccentFor(MessageBoxIcon)` maps severity to accent | `:117-133` |
| Geometry | `RoundRect(rect, radius)` path; `Lighten`; `Clamp` | `:140-161` |
| Window chrome | `ApplyRoundedCorners(handle)`: `DwmExtendFrameIntoClientArea` (1 px margins, drop shadow) + `DwmSetWindowAttribute(33 = DWMWA_WINDOW_CORNER_PREFERENCE, 2 = DWMWCP_ROUNDSMALL)`, failures swallowed | `:171-182`, P/Invoke `:188-195` |

The comment at `DialogTheme.cs:46` states the palette is "light theme — matches Office 365 / Win 11". There is no
dark or high-contrast variant.

`FluentButton` (`mbiXaddin/Infrastructure/UI/FluentButton.cs`) is a subclass of the native `Button` (`:22`) with
`FlatStyle.Flat`, border 0 (`:39-40`) and a fully custom `OnPaint` (`:79-121`): primary = accent fill, white text,
dotted white focus ring (`:88-105`); secondary = parent's back colour, grey border that turns accent and 2 px on focus
(`:106-120`). Corner radius 5 px, NOT scaled (`:59`); focus-ring radius 3 px (`:99`). Its font is hard-coded
`new Font("Segoe UI", 9.5f)` (`:41`) instead of `DialogTheme.FontBody()`. Text is drawn with GDI `TextRenderer`
(`:103`, `:118`), secondary text in `Color.Black` (`:118`) rather than `DialogTheme.Body`. Because it stays a native
`Button`, it keeps native focus, `AcceptButton`/`CancelButton` behaviour and the button accessibility role (a
native-first precedent). `mbiXaddin/UI/TaskPane/Views/UpdateRequiredView.cs:187-218` records a failure: inside a task
pane whose containers are `Color.Transparent`, FluentButton's `g.Clear(SurfaceBehind)`, which is the parent's
`BackColor` (`FluentButton.cs:45`, `:84`), left black edges, so that pane uses a native `FlatStyle.System` button
instead.

`FluentDialog` (`mbiXaddin/Infrastructure/UI/FluentDialog.cs`) is the abstract base `Form` of every custom dialog
(`:31`):

- Borderless (`FormBorderStyle.None`), `CenterParent`, `ShowInTaskbar = false`, double-buffered, `KeyPreview`,
  `Opacity = 0` then a 14 ms timer fade-in (`:44-57`, `:102-111`). Escape routes to `OnCloseRequested()` (`:55`, `:68`).
- Owner-drawn: subclasses implement `PaintContent(Graphics)` (`:65`); the base paints the rounded border (radius
  `Scale(6)`, `:182-188`), a product signature bottom-left in `FontLabel` + `TextMuted` (`:154-180`) and a painted close
  "X" (`:190-209`) whose rectangle is RTL-aware (`:92-100`). The close button is mouse-only (`OnMouseDown`, `:326-332`):
  it is not a control, cannot take focus and has no accessible object.
- Drag-to-move by a header band (`DragRegionBottom`, `:62`, `:326-354`). There is no resize border, no system menu, no
  maximise or snap: those come from the native frame, which a borderless form does not have.
- "Buzz" (shake, beep, red border) on any click outside the dialog, through a GLOBAL low-level mouse hook
  `SetWindowsHookEx(WH_MOUSE_LL, ...)` installed on `Shown` (`:256-280`, callback `:294-312`) plus `WM_NCACTIVATE` with
  `wParam == 0` (`:314-322`). `EnableBuzz` can be overridden (`:77`), `SuppressBuzz` set (`:83`).
- `ApplyRoundedCorners` on `OnHandleCreated` (`:358-362`).

Consequence for StationX: FluentDialog's model (modal, borderless, painted chrome, global mouse hook, buzz on
deactivation) is the opposite of a modeless, resizable, long-lived editor window. A shell window built on it would
buzz every time the user clicked into Excel. The tokens (`DialogTheme`) and `FluentButton` are reusable; the base form
is not.

`ModernDialog` (`mbiXaddin/Infrastructure/UI/ModernDialog.cs`) is the MessageBox replacement on FluentDialog (`:24`).
It paints the title and message itself with `TextRenderer` (`:181-199`) instead of using Label controls, so a screen
reader gets no text from its body, and it never sets the form's `Text`, so the window has no accessible name (the
constructor `:64-85` sets only `RightToLeft`). Fonts are hard-coded and drift from the theme: title
`"Segoe UI Semibold", 13f, FontStyle.Bold` and body `"Segoe UI", 9.5f` (`:130-131`) against `FontTitle()` = 13.5 pt
Regular (`DialogTheme.cs:89`). Severity icons are vector-drawn once into a bitmap (`:205-227`, `:296-336`). Buttons
are FluentButtons laid out right-aligned, RTL mirrored (`:233-278`); English captions are hard-coded (`:280-290`).

`DialogHelper` (`mbiXaddin/Infrastructure/UI/DialogHelper.cs`) chooses between `ModernDialog` and the native
`MessageBox` (`DialogMode`, default Modern, `:37-44`, `:69`), falls back to `MessageBox` if the modern path throws
(`:137-149`), and switches to RTL when the text contains Arabic (`\p{IsArabic}`, `:72-73`, `:133`, `:191-193`).

Other surfaces on the same system: `FileListDialog` (`mbiXaddin/Infrastructure/UI/FileListDialog.cs:55`), an
owner-drawn list of one `Panel` per row with text painted by `Graphics.DrawString` (`:195-216`, `:298-335`) and a
clickable header `Panel` that is not focusable (`:105-117`); `LicenseActivationDialog`
(`mbiXaddin/Infrastructure/UI/LicenseActivationDialog.cs:33`), which uses real Label, TextBox and LinkLabel controls
(`:154-163`, `:187-198`, `:260-269`) but a hand-built picker (a `Panel` with a Click handler, `:219-232`, opening a
`ToolStripDropDown` that hosts an owner-drawn `ListBox`, `:309-344`) and a copy icon that is a bare `Control` with
`TabStop = false` (`:642-654`).

### 1.2 Three palettes and many hard-coded fonts

| Palette | Where | Notes |
|---|---|---|
| `DialogTheme` | `mbiXaddin/Infrastructure/UI/DialogTheme.cs:50-120` | dialogs, `SimpleUpdateView` |
| `ViewerTheme` | `mbiXaddin/UI/TaskPane/Views/LogViewerPanel.cs:64-114` | Log Viewer; "Palette intentionally matches ModernDialog.cs" (`:62`) but with its own values (Text 32,32,32 vs Body 50,50,50; Border 225 vs 216); measurements are raw unscaled pixel constants (`:106-113`) |
| `EtlStyles` CSS | `mbiXaddin/UI/TaskPane/EtlStyles.cs:27-30`, `:60-86` | HTML for the IE `WebBrowser`; Fluent blue #0078D4 primary, #107C10 success, #FFB900 warning, #D13438 error; no CSS variables, for "IE compat" (`:24`) |
| `SystemColors` / `SystemFonts` | `DataExplorerPanel.cs` (18 `SystemColors.` and 6 `SystemFonts.` uses), `SchemaGuidePanel.cs` (24 and 9), `UserGuideView.cs` (5 and 2) (`git grep -o` at b3a4b11) | the only surfaces that follow Windows colours, high contrast included |

Hard-coded font constructors in `mbiXaddin/**/*.cs` at b3a4b11: `new Font("Segoe UI"` 16, `"Segoe UI Semibold"` 6,
`"Consolas"` 5 (counted with `git grep`); `SystemFonts`-based fonts in two task-pane views. Corner radii in use: 2, 3,
4, 6 px through `Scale()`, 3 and 5 px unscaled in `FluentButton` (`FluentButton.cs:59`, `:99`), and 3 and 4 px unscaled
in the Log Viewer's own copy of the rounded-rectangle helper (`LogViewerPanel.cs:124-135`, `:155`, `:171`).

### 1.3 Does any form follow the Office theme today?

No. A search of `mbiXaddin/**/*.cs` for Office UI-theme reads (`UI Theme`, `ThemeColor`, `AppsUseLightTheme`,
`UserPreferenceChanged`, `SystemEvents`, `HighContrast`, dark-mode DWM attributes) finds nothing on the interface side.
The only theme-following code is on the WORKSHEET: the export banner uses the workbook theme colour
`XlThemeColor.xlThemeColorAccent1` (`mbiXaddin/Infrastructure/Engines/ExportEngine.cs:1146-1150`). Office's own
Colorful, Dark Gray, Black, White and System themes therefore never reach a Xadd-in form; a dialog stays white on a
black Excel. Native controls on `SystemColors` (the three task-pane views above) follow the WINDOWS colours, not the
Office theme. How a VSTO window could read the Office theme is in section 2.6 and the open questions.

### 1.4 docs/design-system/

Two files, both audits dated 2026-08-09 that describe a repository path on another machine
(`C:/Users/User01/source/repos/mbiXaddin`) and an earlier version (`addinVersion = 1.0.1.76`,
`docs/design-system/MBIXADDIN_UI_AUDIT.md:3`, `:39`); line numbers they cite may have drifted.

- `docs/design-system/MBIXADDIN_GLOBAL_MAPPING.md` classifies each add-in concept (legend `:11-25`). Its charter: "an
  audit mapping only. It does not create tokens" (`:7`). Points that bind StationX: #217346 is the Excel host accent,
  "Not the confirmed global MbiX brand color" (`:55`, `:79`); add-in components "must consume **semantic roles**, not
  palette identifiers" and "Office-native surfaces and `SystemColors` remain authoritative where appropriate"
  (`:45-47`); tabs have "Three inconsistent implementations; needs consolidation" (`:134`); DataGridView, ListView,
  TabControl, SplitContainer, ComboBox, TextBox, CheckBox and the standard Button stay native (`:324-343`);
  accessibility debts: no AccessibleName, mouse-only close, implicit tab order, weak focus, partial high contrast, and
  "Per-monitor DPI | Not implemented" (`:266-276`); the legacy and debt list includes the three palettes and the
  hard-coded fonts (`:347-358`).
- `docs/design-system/MBIXADDIN_UI_AUDIT.md` (1,149 lines) inventories the surfaces (`:85-176`), the dialog family
  (`:178-233`), task panes (`:235-279`), the Log Viewer as the only "true full-window form" (`:281-298`), grids
  (`:301-397`) and accessibility gaps (`:849-871`, including "No per-monitor DPI handling | Medium |
  `DialogTheme.Scale` caches primary-screen DPI once", `:863`). Among its constraints: "WinForms on .NET 4.8 | No
  built-in Fluent styling; custom drawing required for modern look" (`:890`).

Neither file defines a token pipeline; the owner's decision (tokens generated as C# from the Oxygen repository, not
built yet) has no counterpart in the code at b3a4b11.

## 2. Windows

### 2.1 Every window, pane and dialog the add-in shows at b3a4b11

| Surface | Kind | Opened by | Owner | Modal | Notes |
|---|---|---|---|---|---|
| `ModernDialog` | `FluentDialog` subclass (borderless `Form`) | `DialogHelper.ShowModern` (`mbiXaddin/Infrastructure/UI/DialogHelper.cs:158-176`); every `DialogHelper.Show*`/`Say` call (`:79-152`) | `GetExcelOwner()` (`:134`, `:169-172`) | yes (`ShowDialog`) | the add-in's message box |
| native `MessageBox` | Win32 | `DialogHelper.ShowClassic` fallback (`:182-199`); three direct calls inside the Log Viewer (`mbiXaddin/UI/TaskPane/Views/LogViewerPanel.cs:1338`, `:1379`, `:1417`); a DEBUG-only start-up error (`mbiXaddin/ThisAddIn.cs:269-279`) | `GetExcelOwner()` in DialogHelper; none in the Log Viewer calls | yes | |
| `FileListDialog` | `FluentDialog` subclass | `FileListDialog.Show` (`mbiXaddin/Infrastructure/UI/FileListDialog.cs:369-380`), called from `mbiXaddin/UI/Commands/AssetCommand.cs:320` | `GetExcelOwner()` (`FileListDialog.cs:374`) | yes | |
| `LicenseActivationDialog` | `FluentDialog` subclass | `SubscriptionCommand.ShowActivationDialog`, marshalled to the UI thread with `SynchronizationContext.Send` (`mbiXaddin/UI/Commands/SubscriptionCommand.cs:363-385`, `:390-394`) | `GetExcelOwner()`, or none if it is null (`:369-373`) | yes | opens a `ToolStripDropDown` popup (`mbiXaddin/Infrastructure/UI/LicenseActivationDialog.cs:341`) and a `ToolTip` (`:208-209`) |
| Log Viewer | plain `new Form` hosting `LogViewerPanel` | `LogViewerPanel.ShowWindow()` (`LogViewerPanel.cs:1603-1619`) from the ribbon (`mbiXaddin/mbiXRibbon.cs:1316-1319`) | **none** (`form.Show()`, `:1618`) | **no (modeless)** | 1400 x 820 raw pixels, `CenterScreen`, `ShowInTaskbar = true`, min/max boxes, font `Segoe UI 9` (`:1605-1616`); a new window on every click (no single-instance check); its `SaveFileDialog` is owned by the panel (`:1384-1388`) |
| Task pane, one per workbook window | VSTO `CustomTaskPane` hosting `HostControl` | `TaskPaneManager` (`mbiXaddin/UI/TaskPane/TaskPaneManager.cs:95-132`, `:278-317`) | the workbook window passed to `CustomTaskPaneCollection.Add(host, title, activeWindow)` (`:302`) | n/a (docked child window) | width 420 raw pixels (`:53`, `:303`), docked right (`:304`). Views: `guide` = `UserGuideView` with a `SchemaGuidePanel` page (`mbiXRibbon.cs:1235-1243`); `etl` = `EtlInspectorView`, developer builds only (`:1245-1250`); `explorer` = `DataExplorerPanel` (`:1290-1294`); `update_required_view` = `SimpleUpdateView`, width 350 (`mbiXaddin/Infrastructure/Update/UpdateService.cs:660-662`) |
| Excel's status bar | Excel's own | `StatusBarService` writes `Application.StatusBar` (`mbiXaddin/Infrastructure/UI/StatusBarService.cs:23-37`, `:202`) | n/a | n/a | not a window of the add-in; StationX's own status bar is a different thing |
| Ribbon menus | Office | the data-driven ribbon, e.g. the notifications menu (`mbiXaddin/UI/Notifications/NotificationUi.cs:45-60`) | n/a | n/a | Office draws them |

So the add-in has four `Form` classes (abstract `FluentDialog` and three subclasses), one anonymous `Form` (the Log
Viewer), one task-pane host with four views, and no window that is both modeless and owned by Excel.

### 2.2 How windows are owned today, and what the platform says about ownership

- `ExcelWindow : IWin32Window` wraps a handle (`DialogHelper.cs:53-58`); `GetExcelOwner()` builds it from
  `Globals.ThisAddIn.Application.Hwnd` and returns null on any failure (`:283-299`). Its comment says "the active
  Excel window"; Microsoft documents `Application.Hwnd` as "the top-level window handle of the Microsoft Excel window"
  (https://learn.microsoft.com/en-us/office/vba/api/excel.application.hwnd) and, under the single document interface
  (SDI) of Excel 2013 and later, says it "Will return the active window's handle"
  (https://learn.microsoft.com/en-us/office/vba/excel/concepts/programming-for-the-single-document-interface-in-excel,
  "Considerations for VBA code", Table 1). In SDI "each workbook will have its own top level app window" (same page,
  "Comparing Single and Multiple Document Interfaces"). So every dialog shown through `GetExcelOwner()` is owned by the
  workbook window that was active when it opened; the Log Viewer's own message boxes pass no owner.
- `TaskPaneManager` finds the active window's handle through `ActiveWindow.Hwnd` via `dynamic` and releases the RCW
  (`TaskPaneManager.cs:215-229`).
- The handle travels as a 32-bit `int` (`new IntPtr(hwnd)`, `DialogHelper.cs:56`). That is safe in 64-bit Excel:
  "64-bit versions of Windows use 32-bit handles for interoperability ... only the lower 32 bits are significant", and
  this includes `HWND` (https://learn.microsoft.com/en-us/windows/win32/winprog64/interprocess-communication).
- There is no `NativeWindow`, `SetParent`, `SetWindowLong(GWL_HWNDPARENT)`, `Form.Owner` or re-owning code anywhere in
  `mbiXaddin/**/*.cs` at b3a4b11 (searched); owners are only ever passed to `ShowDialog(IWin32Window)` or
  `MessageBox.Show(IWin32Window, ...)`.

Platform rules a modeless StationX window will meet (facts; the choice is the design's):

- Owned windows: "An owned window is always above its owner in the z-order. The system automatically destroys an owned
  window when its owner is destroyed. An owned window is hidden when its owner is minimized." The same section says
  "After creating an owned window, an application cannot transfer ownership of the window to another window"
  (https://learn.microsoft.com/en-us/windows/win32/winmsg/window-features, "Owned Windows"). The `SetWindowLongPtr`
  reference contradicts the last sentence: `GWLP_HWNDPARENT` "Sets a new owner for a top-level window", and "is used to
  change the owner of a top-level window, not the parent of a child window"
  (https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setwindowlongptrw, Parameters table and
  Remarks). Whether re-owning works reliably is for the spike.
- Excel SDI: "In Excel 2013, a modeless user form is only visible on top of the workbook window that was active when
  the user form was displayed" (SDI page above, "Solutions for SDI Issues"; the page points to an MVP article for a
  workaround, which is not a Microsoft source). For StationX this means an owner fixed at open time ties the window
  to one workbook window: closing that workbook destroys the StationX window, minimising it hides it, and other workbook
  windows can cover it. With no owner (the Log Viewer's model) the window gets its own taskbar button and can fall
  behind Excel.
- `Form.Owner` is typed `Form` ("When a form is owned by another form, it is closed or hidden with the owner form ...
  Owned forms are also never displayed behind their owner form",
  https://learn.microsoft.com/en-us/dotnet/api/system.windows.forms.form.owner?view=netframework-4.8, Remarks), so a
  native Excel handle can be the owner only through `Show(IWin32Window)` / `ShowDialog(IWin32Window)` or Win32 calls.
  `Show(IWin32Window)` throws `InvalidOperationException` if the form "is already visible"
  (https://learn.microsoft.com/en-us/dotnet/api/system.windows.forms.form.show?view=netframework-4.8, Exceptions), so
  re-owning a visible window cannot go through WinForms. In the .NET port, `Show(IWin32Window)` sets the native owner
  with `SetWindowLong(GWL_HWNDPARENT)` and falls back to `GetActiveWindow()` when the owner is null (dotnet/winforms
  `src/System.Windows.Forms/System/Windows/Forms/Form.cs:5549-5567`, main branch, fetched 2026-12-01). That .NET
  Framework 4.8 does the same is (unverified): the reference source site now redirects to a GitHub repository that does
  not contain `System.Windows.Forms`.

### 2.3 Focus, activation and the keyboard

- `FluentDialog` treats deactivation as an error: `WM_NCACTIVATE` with `wParam == 0` buzzes (`FluentDialog.cs:314-322`)
  and a global `WH_MOUSE_LL` hook buzzes on any click outside its bounds (`:268-312`). Nothing in the add-in handles
  `Activated`/`Deactivate`, `WM_ACTIVATE` or `WM_ACTIVATEAPP`, or returns focus to Excel when a window closes (searched).
- Windows: "Only one top-level window in the system is active at a time"; when activation moves between top-level
  windows of one application both windows get `WM_ACTIVATE`, and when it moves between applications both get
  `WM_ACTIVATEAPP`
  (https://learn.microsoft.com/en-us/windows/win32/winmsg/window-features, "Active Window"). A StationX window and the
  workbook windows are top-level windows of one process, so moving between them is an in-application activation.
- Threading: "Code in Office solutions always runs on the main UI thread", and "The Office object model supports
  managed modeless forms; however, they should not be used on a background thread"
  (https://learn.microsoft.com/en-us/visualstudio/vsto/threading-support-in-office, "Basic multithreading scenario" and
  "Modeless forms"). The StationX window therefore runs on Excel's thread and Excel's message loop.
- Keyboard on a foreign message loop: the Windows Forms documentation says "To make a form work correctly from a COM
  client application, you must run it on a Windows Forms message loop", either through `ShowDialog` or one thread per
  form (https://learn.microsoft.com/en-us/dotnet/desktop/winforms/advanced/com-interop-by-displaying-a-windows-form-shadow;
  https://learn.microsoft.com/en-us/dotnet/desktop/winforms/advanced/how-to-support-com-interop-by-displaying-each-windows-form-on-its-own-thread).
  The archived walkthrough checks exactly that TAB moves focus and ENTER clicks the button
  (https://learn.microsoft.com/en-us/previous-versions/visualstudio/visual-studio-2010/ms233639(v=vs.100), last steps).
  The second option is closed by the VSTO rule above. What makes keyboard pre-processing work inside Office is the host
  component manager: WinForms looks for Office's `IMsoComponentManager` by reading the thread's current COM message
  filter and asking it, as an `IServiceProvider`, for `SID_SMsoComponentManager`; if none is found "we install our own"
  (dotnet/winforms, `src/System.Windows.Forms/System/Windows/Forms/Application.ComponentThreadContext.cs:42-45`, `:87-123`;
  the switch that keeps this behaviour in .NET is documented at
  `src/System.Windows.Forms.Primitives/src/System/LocalAppContextSwitches/LocalAppContextSwitches.cs:216-229`). That is
  the .NET port; that .NET Framework 4.8 does the same is (unverified).
- Xadd-in replaces the thread's COM message filter as the first act of start-up (`MessageFilter.Register()`,
  `mbiXaddin/ThisAddIn.cs:255`, via `CoRegisterMessageFilter`, `mbiXaddin/Infrastructure/UI/IOleMessageFilter.cs:61-84`),
  and its filter implements only `IOleMessageFilter` (`:39`), not `IServiceProvider`. If WinForms first looks for the
  component manager after that point, it will not find Office's, and modeless keyboard handling (Tab, Enter/Esc as
  Accept/Cancel buttons, mnemonics, arrow keys in grids) may not work (unverified; the spike can test it on the Log
  Viewer, which is already a modeless form on Excel's loop). The same filter also answers every incoming COM call with
  `SERVERCALL_ISHANDLED` (`:105-109`) and is restored only at shutdown (`ThisAddIn.cs:300`).
- Excel refuses object-model calls while it is busy (for example while a cell is being edited). The add-in recognises
  `RPC_E_SERVERCALL_RETRYLATER`, `RPC_E_CALL_REJECTED` and `VBA_E_IGNORE` (`mbiXaddin/Infrastructure/Interop/InteropConstants.cs:19-21`,
  `:28-42`; helper `IsExcelBusy`, `:50`). A modeless window lets the user press a StationX button while a cell is in edit
  mode, so every Excel call from StationX must expect these; Microsoft: "COM interop converts all rejected calls to a
  COMException" (threading page above, "Background threads that call into the Office object model").

### 2.4 Several workbooks and windows

- One task pane per workbook window, keyed by window handle, created lazily on the first `Show` in that window
  (`TaskPaneManager.cs:5-18`, `:60-61`, `:278-317`); dead panes are dropped lazily when touched (`:241-275`, `:323-343`).
  Microsoft: task panes "are now attached to a particular workbook's window in SDI", and the developer must show them
  and keep their state in step per window (SDI page above, "Custom Task Panes").
- The add-in subscribes to no Excel application or workbook event: no `WindowActivate`, `WorkbookActivate`,
  `WorkbookBeforeClose`, `NewWorkbook`, `SheetChange` (searched `mbiXaddin/**/*.cs`). A StationX window that follows
  the active workbook, re-owns itself, or reacts to its workbook closing needs the first such subscription.
- The shared writers reach the window through `Application.ActiveWindow` right after `sheet.Activate()`
  (`mbiXaddin/Infrastructure/Engines/WorksheetRenderer.cs:460-474`, `:482-500`;
  `mbiXaddin/Infrastructure/Engines/ExportEngine.cs:396-417`), so they assume the target sheet's workbook is the active
  window. While the StationX window has focus no workbook window is active in the Win32 sense; what `ActiveWindow`
  returns then (presumably the last active workbook window) is (unverified). See `facts-excel.md` for the writers.

### 2.5 UI thread and context

- `Application.EnableVisualStyles()` is called by the VSTO-generated `ThisAddIn.Initialize`
  (`mbiXaddin/ThisAddIn.Designer.cs:42-51`, call at `:46`), so native controls draw with the Windows visual styles.
- `Bootstrapper.CaptureContext` forces a WinForms `SynchronizationContext` by creating a throw-away `Control` handle
  (`mbiXaddin/Bootstrap/Bootstrapper.cs:877-890`, called at `:95`); background work posts back through it, for example
  the activation dialog (`SubscriptionCommand.cs:390-394`). `HostControl.Navigate` marshals with `InvokeRequired`
  (`mbiXaddin/UI/TaskPane/HostControl.cs:62-63`).
- Consequence for DPI (section 3): the DPI awareness of every window is fixed by the thread's DPI context at the moment
  it is created, and Windows switches the thread to a window's own context while it runs that window's procedure. Office
  runs its calls into the add-in (ribbon clicks, events) in System DPI aware context (section 3.3). The context in which
  each existing window was actually created (ribbon click, a posted continuation, a timer) has not been measured
  (unverified).

### 2.6 Reading the Office theme (platform facts for section 1.3)

- No Microsoft-documented way for a VSTO add-in to read the Office UI theme (Colorful, Dark Gray, Black, White, System)
  was found in this study (unverified absence). The theme the workbook carries (`Workbook.Theme`) is the document theme,
  not the UI theme; the add-in already uses it for a banner colour (`ExportEngine.cs:1146-1150`).
- What is documented and available to WinForms: `SystemColors` and `SystemInformation.HighContrast`
  (https://learn.microsoft.com/en-us/dotnet/api/system.windows.forms.systeminformation.highcontrast). The registry value
  often cited for the Office theme (`HKCU\Software\Microsoft\Office\16.0\Common\UI Theme`) is undocumented
  (unverified). This is a spike question, and a design-system question for the Oxygen tokens.

## 3. DPI

### 3.1 What the add-in declares: nothing

- The repository at b3a4b11 has no `app.config` / `mbiXaddin.dll.config` and no application manifest (`git ls-tree`),
  and the csproj, which lists every file by hand, has no such item (`mbiXaddin/mbiXaddin.csproj:269-522` at b3a4b11).
- No call to `SetProcessDpiAwareness(Context)`, `SetThreadDpiAwarenessContext`, `GetDpiForWindow`, no `DpiChanged`
  handler, no `DeviceDpi` or `LogicalToDeviceUnits` anywhere outside `_Archive` (searched). `AutoScaleMode` is set once,
  on the task-pane host (`mbiXaddin/UI/TaskPane/HostControl.Designer.cs:14-15`, `Font` with 6 x 13 dimensions).
- The add-in is a DLL inside Excel's process, so the process-level declaration is Excel's. On this machine (Excel
  16.0.20625.20142, x64, Microsoft 365 Click-to-Run), the manifest embedded in `EXCEL.EXE` declares
  `<dpiAware>true</dpiAware>` (System DPI aware at process level) and lists the Windows 10/11 `supportedOS` id
  `{8e0f7a12-bfb3-4fe8-b9a5-48fd50a15a9a}` (read from the binary on 2026-12-01; other builds may differ). At start
  Office then calls `SetThreadDpiAwarenessContext` with `DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE` for its main thread
  (Office DPI page, "Top-level window management"), and the same page warns "You can't rely on the Process DPI
  Awareness" (3.3).
- The same manifest also declares Common Controls 6 (`Microsoft.Windows.Common-Controls`, 6.0.1.0, read from the binary
  on 2026-12-18 with `grep -a`, #797), so every window in Excel's process draws with visual styles and comctl32 v6
  exports `TaskDialogIndirect`. A host without that line (a test runner) loads comctl32 5.82, which has no
  TaskDialog: `NativeConfirm` (SX-367) therefore activates a Common Controls 6 context of its own around the call,
  and the gallery's `app.manifest` declares the dependency as Excel does.

### 3.2 How the add-in's windows scale today

| Surface | Mechanism | Where |
|---|---|---|
| Dialog family (`FluentDialog`, `ModernDialog`, `FileListDialog`, `LicenseActivationDialog`) and `SimpleUpdateView` | `DialogTheme.Scale(px)`: one factor per process from the desktop DC, cached on first use | `DialogTheme.cs:33-43`; lines calling `DialogTheme.Scale(`: 7 in `FluentDialog`, 9 in `ModernDialog`, 28 in `FileListDialog`, 49 in `LicenseActivationDialog`, 20 in `UpdateRequiredView` (`git grep -c` at b3a4b11), plus DialogTheme's own button metrics (`:104-106`) |
| Fonts | point sizes, deliberately not scaled: "Windows already resolves [points] against the display DPI" | `DialogTheme.cs:77-78`, `:85-101` |
| Ribbon icons | `IconService` caches its own factor, clamped to 1-4, in a static initializer | `mbiXaddin/Infrastructure/Icon/IconService.cs:137-157` |
| Task-pane views `DataExplorerPanel`, `SchemaGuidePanel`, `UserGuideView`, `EtlInspectorView` | no `Scale()` calls; raw pixel literals (about 20, 17, 6, 12) under a host with `AutoScaleMode.Font` | files under `mbiXaddin/UI/TaskPane/Views/`; host `HostControl.Designer.cs:14-17` |
| Log Viewer | raw 1400 x 820 window, no `AutoScaleMode` set, `ViewerTheme` metrics as raw constants (about 54 raw literals) | `LogViewerPanel.cs:1605-1616`, `:106-113` |
| `FluentButton` | corner radius 5 px and focus radius 3 px, not scaled | `mbiXaddin/Infrastructure/UI/FluentButton.cs:59`, `:99` |

The repository's own audits record the gap: "Per-monitor DPI | Not implemented"
(`docs/design-system/MBIXADDIN_GLOBAL_MAPPING.md:266-276`) and "No per-monitor DPI handling | Medium |
`DialogTheme.Scale` caches primary-screen DPI once" (`docs/design-system/MBIXADDIN_UI_AUDIT.md:863`).

### 3.3 What Microsoft documents for windows an Office add-in creates

From "Handle high DPI and DPI scaling in your Office solution"
(https://learn.microsoft.com/en-us/office/client-developer/ddpi/handle-high-dpi-and-dpi-scaling-in-your-office-solution):

- "When the host Office app starts, its main thread runs in Per Monitor DPI aware context" ("Managing thread DPI
  context"). "When Office calls your solution, it has a context block that forces the thread context to be in System
  DPI Aware context. You must change the thread context to match the DPI awareness of your window" ("Build a context
  block for incoming thread calls"). "Any callbacks from Office for custom ribbon controls will be in a DPI thread
  awareness of System DPI aware" ("Custom ribbon extensibility"). New threads are forced into Per Monitor context
  ("Creating new threads with the correct DPI context").
- "Your Office solution can create top-level windows that are in any DPI awareness mode", and those windows "can also
  respond to DPI changes by listening to Windows messages" ("Top-level window management").
- Child windows parented to Office windows "will not get DPI change notifications. Only Per Monitor v2 mode supports
  sending DPI changes to child windows (Office does not support Per Monitor v2)" ("Child window management"). A custom
  task pane runs "using System DPI awareness mode" on Windows 10 1803 and later and "cannot receive DPI notifications"
  ("Custom task panes").
- "You can't rely on the Process DPI Awareness as it might return PROCESS_SYSTEM_DPI_AWARE even when the application
  main thread DPI awareness context is DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE. Use the GetThreadDpiAwarenessContext
  function" (note under "Office DPI behavior on Windows April 2018 Update (1803)").
- "Optimize for compatibility" "forces Office to run in System DPI aware mode", and "Your Office solution cannot control
  this setting because the user chooses it" ("Configure Office to optimize for compatibility").
- For VSTO: "For any top-level windows your VSTO add-in creates, you can set them to any DPI awareness mode ... You will
  also need to adjust your app.config, as described in the High DPI support in Windows Forms article" ("VSTO add-in").
  The sample shows a form with `new DPIContextBlock(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2)` around `frm.Show()` and
  handles `WM_DPICHANGED` itself, rescaling every child control and font by hand.

From the Windows Forms documentation (https://learn.microsoft.com/en-us/dotnet/desktop/winforms/high-dpi-support-in-windows-forms?view=netframeworkdesktop-4.8):
the .NET Framework 4.7+ high-DPI features are "an opt-in feature", available only on "Windows 10 Creators Update" and
later, and need (1) Windows 10 compatibility declared in the manifest, (2)
`<System.Windows.Forms.ApplicationConfigurationSection><add key="DpiAwareness" value="PerMonitorV2" />` in the
configuration file, (3) `Application.EnableVisualStyles()` ("Configuring your Windows Forms app for high DPI support").
They add `DpiChanged`, `DpiChangedBeforeParent`, `DpiChangedAfterParent`, `LogicalToDeviceUnits`,
`ScaleBitmapLogicalToDevice` and `DeviceDpi` ("New DPI change events", "New helper methods and properties"). A VSTO
add-in's configuration file is named after the assembly, e.g. `ExcelWorkbook1.dll.config`, and "There are no special
considerations for using configuration files with Office projects"
(https://learn.microsoft.com/en-us/visualstudio/vsto/how-to-set-up-configuration-information-for-an-office-solution,
archived VS 2017 page). Excel's manifest meets (1) on this machine (3.1) and VSTO meets (3) (`ThisAddIn.Designer.cs:46`);
whether WinForms honours (2) from `mbiXaddin.dll.config` when the process awareness was already set by Excel's manifest
is (unverified).

From the Win32 documentation:

- "When a window is created, its DPI awareness is defined as the DPI awareness of the calling thread at that time", and
  "When the window procedure for a window is called, the thread is automatically switched to the DPI awareness context
  that was in use when the window was created" (https://learn.microsoft.com/en-us/windows/win32/hidpi/high-dpi-improvements-for-desktop-applications,
  "The DPI Awareness Context"). DPI awareness "can now be set per top-level window. (Child windows must continue to
  match the scaling size of their parent.)" (https://learn.microsoft.com/en-us/windows/win32/hidpi/high-dpi-desktop-application-development-on-windows,
  "Mixed-Mode DPI Scaling").
- `GetDpiForWindow` returns 96 for an unaware window, "The system DPI" for a system-aware window, and the DPI of the
  display the top-level window is mostly on for a per-monitor window; components "should not assume that the system DPI
  is static during the lifecycle of the process ... To avoid the use of a cached (and possibly stale) system-DPI value,
  use GetDpiForSystem" (Mixed-Mode page, "New DPI-related APIs").
- `GetDeviceCaps` `LOGPIXELSX`: "In a system with multiple display monitors, this value is the same for all monitors";
  for the desktop DC it "returns the capabilities of the primary monitor"
  (https://learn.microsoft.com/en-us/windows/win32/api/wingdi/nf-wingdi-getdevicecaps, index table and Remarks).
- Support by framework: Windows Forms "Limited automatic per-monitor DPI scaling for some controls"; GDI+ "None",
  scaling "handled by" the application (High DPI Desktop Application Development page, "Per Monitor DPI Scaling Support
  by UI Framework / Technology"). Per Monitor v1, which is what Office's main thread uses, "is very limited".
- "It is a very common practice to cache font sizes and DPI values at process initialization. When updating an
  application to become per-monitor DPI aware, DPI-sensitive data must be reevaluated whenever a new DPI is
  encountered" (same page, "Updating Existing Applications", step 3).

### 3.4 What this means for a modeless StationX window and a GDI+ canvas (consequences, not decisions)

- The thread context at creation decides the window's mode. Created straight from a ribbon click with no context block,
  the window is System DPI aware: correct at the system DPI, bitmap-stretched (blurry) on a monitor with another scale.
  That matches today's `DialogTheme.Scale`. Created inside a Per Monitor v2 context block, the window is crisp on every
  monitor, but the shell must re-lay out the sidebar, centre, side pane and status bar, re-create fonts and re-render
  the canvas on every DPI change, by hand unless WinForms' own PMv2 support can be switched on inside Excel (unverified).
- A per-monitor shell cannot use the cached factors (`DialogTheme.cs:33-43`, `IconService.cs:141-157`): they hold one
  value read once from the desktop DC, which is the system DPI on every monitor (GetDeviceCaps, above). It needs the
  window's own DPI (`Control.DeviceDpi` when WinForms PMv2 is active, otherwise `GetDpiForWindow`).
- DialogTheme's rule that point-sized fonts need no scaling (`DialogTheme.cs:77-78`) holds only while the window's DPI
  equals the system DPI; in a per-monitor window on a monitor with a different scale it does not hold (unverified for
  GDI+ text; spike).
- The task-pane route is closed for StationX by the owner's decision, and the documentation confirms why it would be
  weak: a task pane is a System-aware child window that never receives DPI notifications.
- GDI+ does no DPI scaling of its own, so the renderer-neutral scene must be drawn through a world-to-device transform
  built from the window's DPI and zoom, with pen widths and text sizes expressed in device-independent units and
  converted per DPI, and re-rendered on `WM_DPICHANGED`. Off-screen buffers grow with the square of the scale (a 2560 x
  1440 canvas region at 32 bits per pixel is 14.7 MB; arithmetic), which matters in 32-bit Excel (section 7).
- Printing and the later DXF output have their own resolution or none; the scene must not carry screen pixels.
- An owned top-level window whose DPI mode differs from its owner's: the forced-reset rules are written for parent and
  child windows, and the Office page allows top-level windows "in any DPI awareness mode"; whether ownership across
  modes behaves (z-order, activation, no forced reset) is (unverified) and belongs in the spike.

## 4. Controls in use, and accessibility

### 4.1 Controls at b3a4b11 (outside `_Archive`)

Counts are `new X` occurrences found with `git grep` at b3a4b11.

| Control | Where | Native or owner-drawn | Notes for StationX |
|---|---|---|---|
| `DataGridView` (2) | `mbiXaddin/UI/TaskPane/Views/DataExplorerPanel.cs:134-175`; `mbiXaddin/UI/TaskPane/Views/SchemaGuidePanel.cs:154-172` | native, styled with `SystemColors`/`SystemFonts`, `EnableHeadersVisualStyles = false` | both read-only; the explorer binds `DataSource` to a result table (`DataExplorerPanel.cs:287-288`) with `AutoSizeColumnsMode.AllCells` (`:146`); the guide adds rows one by one (`SchemaGuidePanel.cs:178-181`) with raw column widths (`:173-176`) and row height 22 (`:172`). No editable grid, no `VirtualMode`, no cell validation anywhere: an editable section table in StationX is new ground |
| `TabControl` (1) | `SchemaGuidePanel.cs:59-69` (four `TabPage`s, `:66-69`) | native | the only native tab control |
| Hand-made tabs | `mbiXaddin/UI/TaskPane/Views/EtlInspectorView.cs:160-192`, `:251-274` | `Label`s with a 2-px underline `Panel` | mouse-only (`Click`, `:169`); `Label`s take no focus; a new `Font` is created on every selection (`:257-258`) |
| Page switcher | `mbiXaddin/UI/TaskPane/Views/UserGuideView.cs:50-58` | native `ComboBox` used as tabs | the third tab pattern; the audit: "Three inconsistent implementations; needs consolidation" (`docs/design-system/MBIXADDIN_GLOBAL_MAPPING.md:134`) |
| `ListView` (1) | Log Viewer list, `LogViewerPanel.cs:908-934` | `OwnerDraw = true`, `DrawColumnHeader`/`DrawSubItem` (`:930-931`) | details view, fixed raw column widths (`:923-928`) |
| `ListBox` (2) | Log Viewer session sidebar (`LogViewerPanel.cs:1490-1499`); plan list in `LicenseActivationDialog` (`mbiXaddin/Infrastructure/UI/LicenseActivationDialog.cs:309-319`) | both `DrawMode.OwnerDrawFixed` | the plan list lives in a `ToolStripDropDown` (`:341`) |
| `SplitContainer` (1) | `SchemaGuidePanel.cs:51-57` | native | horizontal, `SplitterDistance = 300` raw |
| `WebBrowser` (1) | `EtlInspectorView.cs:101-110` | native IE control | developer builds only |
| `TableLayoutPanel` (3), `FlowLayoutPanel` (1) | Log Viewer layout (`LogViewerPanel.cs:585-613`, `:861-872`); `SchemaGuidePanel.cs:119` | native | |
| `ComboBox` (5), `TextBox` (4), `CheckBox` (2), `LinkLabel` (1), `Label` (32), `Panel` (27), `Button` (5), `FluentButton` (4), `ToolTip` (1) | across the dialogs and views | native, except `FluentButton` (owner-drawn native `Button`, section 1.1) | |
| Not used anywhere | `TreeView`, `ToolStrip`, `MenuStrip`, `StatusStrip`, `PropertyGrid`, `NumericUpDown` | | a StationX section tree, status bar or numeric editor has no in-house precedent |

Owner-drawn surfaces besides the controls above: the `FluentDialog` family (`OnPaint`, `FluentDialog.cs:115-127`),
`FluentButton` (`FluentButton.cs:79-121`), `FileListDialog` rows and headers (`Panel.Paint`, `FileListDialog.cs:114`,
`:127`, `:211`), the licence dialog's picker, footer and copy icon (`LicenseActivationDialog.cs:178`, `:230`, `:254`,
`:650-668`), the Log Viewer's bars, pills and borders (`LogViewerPanel.cs:623`, `:684`, `:738`, `:767`, `:1061`,
`:1128`, `:1510`). There is no drawing canvas (no zoomable world-coordinate painting) anywhere: the StationX drawing pane
is the first.

The nearest precedent for the StationX shell is the Log Viewer: a top-level window whose rows are top bar, stats bar,
filters bar, centre row and status bar, with the centre row split into a fixed sidebar and a list-plus-detail area
(`LogViewerPanel.cs:585-613`, `:861-872`, status bar `:1120`). Its sidebar is a fixed 230 raw pixels (`:111`, `:872`)
with no collapse and no splitter, and every metric is a raw constant.

Handle cost: `FileListDialog` creates one `Panel` (one window handle) per row (`FileListDialog.cs:195-216`). Windows
keeps a per-process quota of USER handles (registry `USERProcessHandleQuota`, settable from 200 to 18,000) and of GDI
handles (`GDIProcessHandleQuota`, 256 to 65,536) (https://learn.microsoft.com/en-us/windows/win32/sysinfo/user-objects;
https://learn.microsoft.com/en-us/windows/win32/sysinfo/gdi-objects); the pages do not state the default value (commonly
10,000, unverified). The quota is shared by Excel and every add-in in the process, so a long-lived StationX window should
list sections in one control rather than one child control per item.

### 4.2 Accessibility and keyboard

- Not set anywhere outside `_Archive` (searched): `AccessibleName`, `AccessibleRole`, `AccessibleDescription`, an
  `AccessibleObject` override, `CreateAccessibilityInstance`, `TabIndex`, `UseMnemonic`, `ProcessCmdKey`,
  `ProcessDialogKey`, `IsInputKey`, `PreviewKeyDown`.
- What is set: `AcceptButton` (`FileListDialog.cs:160`, `LicenseActivationDialog.cs:302`, `ModernDialog.cs:256`),
  `CancelButton` (`LicenseActivationDialog.cs:303`), `KeyPreview` with Escape to close (`FluentDialog.cs:50`, `:55`),
  `TabStop = false` on two controls (`LicenseActivationDialog.cs:197`, `:653`).
- Text a screen reader cannot reach: the `ModernDialog` body and title are painted (section 1.1); `FileListDialog` rows
  are painted with `Graphics.DrawString` (`FileListDialog.cs:195-216`, `:298-335`); the `FluentDialog` close button is
  painted and mouse-only (`FluentDialog.cs:190-209`, `:326-332`); the inspector's tabs are unfocusable `Label`s.
- Native controls carry their own MSAA/UI Automation support. Microsoft: "The new accessibility features are enabled by
  default for applications that target .NET Framework 4.7.1 or later", otherwise they are opted into with
  `Switch.UseLegacyAccessibilityFeatures`, `.2` and `.3` set to `false` in `AppContextSwitchOverrides`
  (https://learn.microsoft.com/en-us/dotnet/framework/whats-new/whats-new-in-accessibility, "Accessibility switches",
  "Taking advantage of accessibility enhancements"). For an add-in inside `EXCEL.EXE`, which target framework the
  add-in's application domain reports, and so which defaults apply, is (unverified); the add-in's config file is the
  place where the switches would go (section 5.5 shows that the build already ships a `mbiXaddin.dll.config`).
- Items on that page that matter to StationX: `DataGridView` sorting by keyboard (F3) and a current-column cue (4.7.2,
  "DataGridView improvements"); UI Automation LiveRegions in `Label` and `StatusStrip` and UI Automation notification
  events (4.8, "UIA LiveRegions Support in Labels and StatusStrips", "UIA notification events"), which let a status bar
  announce a change; tooltips on keyboard focus, which need one more switch (4.8, "ToolTips on keyboard access").
- The repository's audit lists the same debts: no AccessibleName, mouse-only close, implicit tab order, weak focus,
  partial high contrast (`docs/design-system/MBIXADDIN_GLOBAL_MAPPING.md:266-276`; `docs/design-system/MBIXADDIN_UI_AUDIT.md:849-871`).

## 5. The build

All `mbiXaddin.csproj` line numbers below are from `git show b3a4b11:mbiXaddin/mbiXaddin.csproj`.

### 5.1 The add-in project

| Fact | Where |
|---|---|
| Legacy (non-SDK) project, `ToolsVersion="18.0"`, VSTO project-type GUIDs | `mbiXaddin/mbiXaddin.csproj:1`, `:21` |
| `Library`, `RootNamespace` and `AssemblyName` both `mbiXaddin`, .NET Framework 4.8 | `:25`, `:27-29` |
| Only the `Debug`/`AnyCPU` and `Release`/`AnyCPU` configurations; one AnyCPU DLL serves 32- and 64-bit Excel | `:23`, `:91`, `:116` |
| No `LangVersion`, so the compiler default applies: C# 7.3 for ".NET Framework", all versions (https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/language-versioning, "Defaults" table). The test projects compile the same linked files with `LangVersion latest` (`tests/*/*.csproj:8`), and CI never compiles the add-in (5.4), so C# 8+ syntax in a linked file passes CI and fails only in an add-in build | csproj has no such element |
| `WarningLevel` 5 (Debug) and 4 (Release); no `TreatWarningsAsErrors`, no `Nullable`, no analyzer packages | `:98`, `:122` |
| ClickOnce properties: `PublishUrl publish\$(addinVersion)\`, `ApplicationVersion $(addinVersion)`, `UpdateEnabled` every 7 days, `LoadBehavior 3`; bootstrapper packages .NET Framework 4.8 and the VSTO 2010 runtime | `:32-49`, `:52-66` |
| Framework references include `Accessibility` (`:128`), `System.Drawing` (`:161`), `System.Windows.Forms` (`:189`) | `:127-195` |
| VSTO runtime assemblies `Private=False` (not shipped); `Microsoft.Office.Tools.Common.v4.0.Utilities` `Private=True` (shipped) | `:196-217` |
| Office and Excel interop through `COMReference` (`tlbimp`, `EmbedInteropTypes`), which reads Excel's type library from the registry, so the build needs Office installed | `:218-253`; comment `.github/workflows/release.yml:7-9` |
| Every source file is listed by hand; no wildcard | `:269-522` |
| Native `SQLite.Interop.dll` for x64 and x86 as `Content` with `PublishState Include` | `:270-279` |
| No `ProjectReference` at all | whole file |
| ClickOnce manifest signing: `SignManifests`, `ManifestKeyFile mbiXaddin_Key.pfx`, `ManifestCertificateThumbprint 28BB...FEA3`; no `SignAssembly` (not strong-named) | `:528-536` |
| Imports `Microsoft.CSharp.targets` and the Office tools targets; the SQLite package targets; a hard error if the restored packages are missing | `:537-539`, `:551-557` |
| `OfficeVersion="15.0"`; debugging starts Office 16 Excel with `/x` | `:544` |

### 5.2 Versioning: `Directory.Build.props` and `version.json`

- One number: `<addinVersion>1.0.1.78</addinVersion>` (`Directory.Build.props:40-42`), with the history of the two
  diverged series and the 1.0.1.70 jump (`:3-38`). `AssemblyInfo.cs` repeats it by hand (`mbiXaddin/Properties/AssemblyInfo.cs:36-37`)
  and `VersionConsistencyTests` fails if they drift (`tests/Core.Tests/VersionConsistencyTests.cs:46-48`, `:66-83`) or
  if the source is below the published mirror (`:100-114`).
- `Directory.Build.props` reaches every project below the repository root: "*Microsoft.Common.props* searches your
  directory structure for the *Directory.Build.props* file", scope "All projects in folder and subfolders"
  (https://learn.microsoft.com/en-us/visualstudio/msbuild/customize-by-directory, "Quick reference" and "Directory.Build.props
  and Directory.Build.targets"). New projects would see `addinVersion` but use it only if their project maps it; the
  release guard checks the FileVersion of `mbiXaddin.dll` only (`.github/workflows/release.yml:189-200`).
- `version.json` at the root is a mirror of what clients poll: `version`, `url`, `notes`, `sha256`, `isRequired`
  (`version.json:1-7`), rewritten in the delivery repository by the release (`release.yml:321-382`) and copied back here
  (`:384-424`). The 1.0.1.78 release asset is `1.0.1.78.zip`, 6,006,604 bytes (GitHub API release metadata, read
  2026-12-01), the baseline for any module size budget.

### 5.3 `packages.config` and its packages

`mbiXaddin/packages.config:3-18`, all `targetFramework="net48"`:

| Package | Version | Line |
|---|---|---|
| BouncyCastle.Cryptography | 2.6.2 | `:3` |
| ExCSS | 4.2.3 | `:4` |
| Microsoft.Bcl.AsyncInterfaces | 10.0.1 | `:5` |
| Microsoft.Extensions.DependencyInjection (+ .Abstractions) | 10.0.1 | `:6-7` |
| Newtonsoft.Json | 13.0.4 | `:8` |
| Stub.System.Data.SQLite.Core.NetFramework, System.Data.SQLite.Core | 1.0.119.0 | `:9`, `:12` |
| Svg | 3.4.7 | `:10` |
| System.Buffers 4.5.1, System.IO.Compression 4.3.0, System.Memory 4.5.5, System.Numerics.Vectors 4.5.0, System.Runtime.CompilerServices.Unsafe 6.1.2, System.Security.Cryptography.ProtectedData 10.0.1, System.Threading.Tasks.Extensions 4.6.3 | as listed | `:11`, `:13-18` |

The `packages` folder is not tracked and is restored by `nuget restore mbiXaddin.slnx` (`release.yml:131-134`). The test
projects pin Newtonsoft.Json 13.0.3, not the add-in's 13.0.4 (`tests/Core.Tests/Core.Tests.csproj:16`,
`tests/Icon.Tests/Icon.Tests.csproj:16`, `tests/UI.Tests/UI.Tests.csproj:16`). A new library that uses any of these
packages must use the same versions, because they all load into one application domain with one binding-redirect file
(5.5).

### 5.4 How new class libraries would join (facts and constraints)

- The solution lists projects by path: the add-in and the ten test projects (`mbiXaddin.slnx:1-13`). A new project is
  one more `<Project Path="..." />` line.
- The add-in would reference them with `ProjectReference`: "`ProjectReference` items are transformed into Reference
  items by the `ResolveProjectReferences` target"; `Private` "matches the **Copy Local** property"; and "In .NET
  Framework projects, project references aren't transitive" (https://learn.microsoft.com/en-us/visualstudio/msbuild/common-msbuild-project-items,
  "ProjectReference"). So `mbiXaddin.csproj` must reference every library whose types it uses (for example both
  `mbi.platform` and `mbi.stationx.ui`), not only the top one.
- Anything loaded into the add-in runs on .NET Framework 4.8: WinForms libraries (`mbi.platform`, `mbi.stationx.ui`)
  must target `net48`; a pure core could target `net48` or `netstandard2.0` (whether a `netstandard2.0` library pulls
  facade assemblies into the VSTO publish is (unverified)). Both default to C# 7.3 (language-versioning page above).
- Tests cannot reference the add-in: "The icon code lives in the net48 VSTO project and cannot be ProjectReference'd"
  (`tests/Icon.Tests/Icon.Tests.csproj:20-22`; also `tests/UI.Tests/UI.Tests.csproj:20-23`,
  `tests/Update.Tests/Update.Tests.csproj:17-20`), so every test project links source files. Separate libraries would be
  the first production code a test project can reference as a project. A `net48` test project already exists and runs
  in CI (`tests/SyncDb.Tests/SyncDb.Tests.csproj:4-10`; `.github/workflows/ci.yml:54-55`); whether a `net8.0` test
  project may reference a `net48` library is (unverified).
- All test projects are SDK-style (`<Project Sdk="Microsoft.NET.Sdk">`, line 1 of each); the add-in is legacy. A legacy
  VSTO project referencing an SDK-style `net48` library under this toolchain (VS 18 MSBuild on the self-hosted runner)
  is (unverified); the first spike build answers it.
- Restore: the release runs `nuget restore mbiXaddin.slnx` and then `MSBuild mbiXaddin\mbiXaddin.csproj /t:Publish
  /p:Configuration=Release` (`release.yml:132-134`, `:178-187`). This has worked: the 1.0.1.78 mirror commit `bfbe488`
  was written by the workflow's own identity (`mbiXaddin release`, as set in `release.yml:411-418`). That the same
  `nuget restore` also restores new SDK-style projects listed in the `.slnx` is (unverified).
- CI never builds the add-in ("It does not build the add-in itself. That needs Office installed ... and the signing
  certificate", `ci.yml:11-14`) and must not be pointed at the solution, because the VSTO project "cannot be built by
  the dotnet CLI at all" (`ci.yml:5-9`). New libraries that build with `dotnet build` could be built and tested in CI;
  the add-in that references them is still built only by the release (or by hand).
- Naming: the existing assembly and root namespace are `mbiXaddin` (`mbiXaddin.csproj:27-28`); the owner's rule makes
  the new ones lowercase (`mbi.platform`, `mbi.stationx.core`, `mbi.stationx.ui`).

### 5.5 Does the ClickOnce publish carry a referenced class library? (open question R16)

- Microsoft: "If **Copy Local** is **True**, the assembly is marked by default as an application assembly (**Include
  (Auto)**) and will be copied into the application folder at installation"; with Copy Local false it becomes
  "**Prerequisite (Auto)**" and "must be present in the GAC"
  (https://learn.microsoft.com/en-us/visualstudio/deployment/how-to-specify-which-files-are-published-by-clickonce, opening
  section).
- Microsoft's own VSTO deployment article adds a class library to an Office project through "Add Reference ...
  **Projects** tab" and then publishes the Office project (https://learn.microsoft.com/en-us/visualstudio/vsto/deploying-an-office-solution-by-using-clickonce,
  "Build and publish the solution").
- Evidence in the repository: the committed old package `mbiXaddin/RateX-addin/RateX-addin/1.0.1.1.zip` contains an
  application manifest that lists 16 `dependencyType="install"` assemblies (every copy-local `HintPath` reference plus
  `mbiXaddin.dll`), 29 prerequisites (framework and VSTO), `file` entries for `mbiXaddin.dll.config` and both
  `SQLite.Interop.dll`, and 19 per-file digests (read from its `mbiXaddin.dll.manifest`, 2026-12-01). The local Debug
  build in `mbiXaddin/bin/Debug/` (dated 2026-11-29; a local artefact, the commit it was built from is not recorded)
  shows the same pattern.
- So, by documentation and by the shipped pattern, a copy-local referenced DLL is carried and listed with its digest.
  What is still (unverified) is only that MSBuild treats a `ProjectReference` output exactly like a `HintPath` reference
  in this legacy VSTO publish; the first spike build settles it by reading
  `bin\Release\app.publish\Application Files\...\mbiXaddin.dll.manifest`. The release packaging copies the whole
  publish folder recursively and drops only `.exe` files (`release.yml:212-237`), so no workflow step would need to
  change for extra DLLs.
- The build already emits a configuration file although the repository has none: `mbiXaddin.dll.config` with one
  binding redirect (`System.Runtime.CompilerServices.Unsafe` to 6.0.3.0), shipped in the 1.0.1.1 package and present in
  the local Debug build. How it is generated was not traced (unverified). It is the file where the WinForms `DpiAwareness`
  key (3.3) and accessibility `AppContextSwitchOverrides` (4.2) would go, and every library shares its redirects.

### 5.6 Signing

- Only the ClickOnce manifests are signed (`mbiXaddin.csproj:528-536`). The `.pfx` is ignored by git (`.gitignore:239`);
  the release imports the certificate from secrets into `Cert:\CurrentUser\My`, refuses a thumbprint that differs from
  the csproj, warns when fewer than 45 days remain, and removes it afterwards (`release.yml:136-176`, `:426-440`). The old
  1.0.1.1 package's manifest names a local machine account (`machine\user`) as publisher; whether today's pinned
  certificate is of the same self-issued kind was not checked (unverified; facts-plugin-loading.md covers the trust
  prompt such a certificate implies).
- The assembly is not strong-named. Microsoft gives, as the first reason to strong-name, "You want to enable your
  assemblies to be referenced by strong-named assemblies"
  (https://learn.microsoft.com/en-us/dotnet/standard/assembly/strong-named, "Why strong-name your assemblies?"); since
  `mbiXaddin.dll` is not strong-named, new libraries referenced by it need no strong name. Their integrity at install
  comes from the per-file digests in the signed application manifest (5.5).

### 5.7 The release workflow in order

Triggered by `workflow_dispatch` (dry run by default) or a `v*` tag (`release.yml:21-29`), one at a time
(`:31-34`), on `[self-hosted, windows]` (`:63`): read `addinVersion` (`:76-90`); tag must equal it (`:94-102`); version
must exceed every published manifest (`:104-128`); `nuget restore` (`:132-134`); import and check the certificate
(`:143-176`); MSBuild `/t:Publish` Release (`:178-187`); built DLL FileVersion must equal `addinVersion` (`:191-200`);
package `bin\Release\app.publish` without executables into `<version>.zip` with SHA-256 (`:202-250`); release notes from
the top section of `RELEASE_NOTES.md` with a mojibake tripwire (`:252-287`); upload the artifact (`:289-294`); stop if dry
run (`:296-300`); create the GitHub release in the delivery repository (`:303-319`); rewrite its `version.json` with
`isRequired` always false (`:323-382`); mirror `version.json` back to `main` with warnings only (`:393-424`); remove the
certificate (`:428-440`); summary (`:442-454`).

## 6. Tests

### 6.1 Projects, framework and runner

Ten SDK-style projects under `tests/`, all in the solution (`mbiXaddin.slnx:3-12`), all with `Microsoft.NET.Test.Sdk`
17.12.0, `xunit` 2.9.2 and `xunit.runner.visualstudio` 2.8.2 (lines 12-14 of each csproj), `ImplicitUsings` and
`Nullable` disabled, `LangVersion latest` (lines 5-8). `[Fact]`/`[Theory]` attributes counted with `grep` at b3a4b11
(attributes, not test cases; a theory runs once per data row):

| Project | Target | Test files | Fact/Theory | Extra packages | What it links |
|---|---|---|---|---|---|
| Core.Tests | net8.0 | 40 | 344 | Newtonsoft.Json 13.0.3, Microsoft.Data.Sqlite 8.0.10 | config, validation, licensing, security context, ingestion helpers, SQL builder, logging, paths (`tests/Core.Tests/Core.Tests.csproj:21-134`) |
| Export.Tests | net8.0 | 3 | 30 | Microsoft.Data.Sqlite 8.0.10 | export naming and SQL (`tests/Export.Tests/Export.Tests.csproj:20-29`) |
| Icon.Tests | net8.0 | 10 | 88 | Newtonsoft.Json 13.0.3 | `IconDomain.cs` only (`tests/Icon.Tests/Icon.Tests.csproj:19-24`) |
| Logging.Tests | net8.0 | 9 (+1 fake) | 32 | none | log domain and sinks (`tests/Logging.Tests/Logging.Tests.csproj:17-34`) |
| Network.Tests | net8.0 | 2 | 23 | none | connectivity ledger, happy-eyeballs handler (`tests/Network.Tests/Network.Tests.csproj:17-24`) |
| PipelineDb.Tests | net8.0 | 3 | 25 | Microsoft.Data.Sqlite 8.0.10 | pipeline SQL (`tests/PipelineDb.Tests/PipelineDb.Tests.csproj:20-27`) |
| Sync.Tests | net8.0 | 26 | 163 | none | sync policies and streaming readers, plus source-text guards (`tests/Sync.Tests/Sync.Tests.csproj:17-47`) |
| SyncDb.Tests | **net48**, `PlatformTarget x64` | 12 | 45 | Stub.System.Data.SQLite.Core.NetFramework 1.0.119.0 (the production provider) | the real `LocalDbManager` write path (`tests/SyncDb.Tests/SyncDb.Tests.csproj:3-51`) |
| UI.Tests | net8.0 | 27 | 343 | Newtonsoft.Json 13.0.3 | pure presentation code (6.2) |
| Update.Tests | net8.0 | 2 | 15 | none | `UpdateDomain.cs` (`tests/Update.Tests/Update.Tests.csproj:17-22`) |

Total: 1,108 attributes. Every project compiles production files by `<Compile Include="..\..\mbiXaddin\..." Link="..."/>`
because the VSTO project cannot be referenced (5.4).

### 6.2 How interface code is tested today

- `UI.Tests` links only presentation logic that has no VSTO or WinForms dependency: `Core/UI/RibbonButtonView.cs`,
  `LibraryMenuTree.cs`, `ExportTreeBuilder.cs`, `ExportFilterSql.cs`, `RequiredUpdateLock.cs`, `UserActionTracker.cs`,
  `CommandDialogCopy.cs`, `ClickThrottle.cs`, `MenuLayout.cs`, `ViewMenuTree.cs`, `BootPresentation.cs`, `MenuFacets.cs`,
  `MenuFacetState.cs`, plus `Core/BootLane.cs`, `Core/ConnectivityStatus.cs`, `Core/Identity.cs`,
  `Core/Utils/DriveUrlResolver.cs`, `IconDomain.cs`, `Assets.cs`, `AssetHistory.cs`, `UpdateDomain.cs`, `LogDomain.cs`,
  `LicenseServerTime.cs`, `SyncStatus.cs` and the HTML builder `EtlStyles.cs` (`tests/UI.Tests/UI.Tests.csproj:19-68`).
  The pattern is "view model in `Core/UI`, tested; control code untested".
- No test creates a `Form`, `UserControl` or any control: the only mention of WinForms under `tests/` is a comment
  saying the command classes "carry WinForms/VSTO and cannot be file-linked into net8"
  (`tests/Sync.Tests/LaneScopedGateGuardTests.cs:16`). There is no UI automation, no screenshot test and no STA test
  runner package.
- Source-text guards stand in where code cannot be compiled into a test: `SourceTextGuard` finds the repository by
  `mbiXaddin.slnx`, strips comments and literals, and asserts shapes in production files
  (`tests/Sync.Tests/SourceTextGuard.cs:9-31`, `:44-48`). They read, for example, `mbiXRibbon.cs`,
  `UI/Commands/*.cs`, `UI/Notifications/NotificationUi.cs`, `Infrastructure/Icon/IconService.cs` and
  `Core/AddinState.cs` (searched `ReadScrubbed(` under `tests/`). `FakeAsyncGuardTests` scans every `*.cs` under the
  `mbiXaddin/` folder except `_Archive`, `bin` and `obj` (`tests/Core.Tests/FakeAsyncGuardTests.cs:136-140`): code placed
  in new projects outside that folder would not be scanned unless the guard is widened.
- `tests/TESTING.md` sets the rules: watch a new test fail first and keep the output (`:9-33`); "Extract the decision,
  then test the decision", because six files (`IconService.cs`, `mbiXRibbon.cs`, `HttpClientService.cs`,
  `Bootstrapper.cs`, `SyncManager.cs`, `LicenseService.cs`) "cannot be unit-tested at all" (`:37-56`); source-scanning
  guards for shapes a compiler cannot see, each with a test that the scanner still recognises its shape (`:60-72`); one
  failure test per external resource (disk, lock, network, Excel/COM) (`:76-88`).
- The sibling `harness-study.md` in this folder covers how WinForms surfaces could be rendered from the shipped parts
  for visual checks; nothing of the kind exists at b3a4b11.

### 6.3 CI

`.github/workflows/ci.yml`: on push and pull request to `main` and by hand (`:16-21`); newer runs cancel older ones
(`:24-26`); read-only permissions (`:28-29`); `windows-2022`, pinned because "one project targets net48" (`:34-35`);
.NET 8 SDK (`:42-45`); NuGet cache keyed on `tests/**/*.csproj` (`:47-52`); discovers every `tests/**/*.csproj` and runs
`dotnet test --configuration Release` on each, continuing past failures and failing the job at the end (`:56-77`). It
does not build the add-in and must not target the solution (`:5-14`). The release workflow does not run the tests.

## 7. Re-verification of the earlier study's notes (GDI+, DPI, 32-bit memory)

Files: `C:/Users/Muham/Desktop/mbi/out/geometry-app-study/facts-drawing-export.md` (FDE),
`facts-plugin-loading.md` (FPL) and, where they repeat them, `GEOMETRY-APP-VISION.md` (VISION). Checked against b3a4b11
and against sources fetched on 2026-12-01.

| Earlier note | Where | Status now | Evidence |
|---|---|---|---|
| .NET Framework 4.8, AnyCPU; System.Drawing and WinForms referenced; 16 packages | FDE:28-30 | confirmed | `mbiXaddin.csproj:23`, `:29`, `:161`, `:189`; `packages.config:3-18` |
| GDI+ painting is a house skill (`FluentButton.cs:79`, `FluentDialog.cs:115`, `LogViewerPanel.cs:122`, `:137`) | FDE:32 | confirmed | `GdiHelpers` at `LogViewerPanel.cs:122`, `EnableHighQualityText` at `:137` |
| Two token sources (`DialogTheme.cs:5` vs `ViewerTheme`) | FDE:33 | confirmed, and there is a third (the `EtlStyles` CSS) | section 1.2 |
| DPI factor process-wide from the desktop DC (`DialogTheme.cs:35-40`) | FDE:34; VISION R12 cites `:33-41` | confirmed (`DialogTheme.cs:33-43`); `IconService` has a second cached factor (`IconService.cs:137-157`) | section 3.2 |
| "a canvas should scale from its own `Graphics.DpiX` / `DeviceDpi` at paint time" | FDE:34 | **corrected**: `Graphics.DpiX` rests on the device context, and `GetDeviceCaps` `LOGPIXELSX` "is the same for all monitors", so it is not a per-monitor source (how GDI+ derives `DpiX` is (unverified), the GDI rule is documented). Use the window's DPI: `GetDpiForWindow`, or `Control.DeviceDpi` if WinForms' PMv2 mode is active (unverified inside Excel) | section 3.3 |
| Task pane host scales by font (`HostControl.Designer.cs:15`) | FDE:35 | confirmed (`:14-15`) | |
| One task pane per window, docked right, 420 px (`TaskPaneManager.cs:53`, `:301-304`) | FDE:36 | confirmed | |
| IE `WebBrowser` hosted (`EtlInspectorView.cs:101`) | FDE:37 | confirmed | |
| Native SQLite DLLs per architecture (`mbiXaddin.csproj:270-276`) | FDE:38 | confirmed; the x86 item runs to `:279` | |
| Tests mostly net8.0, link sources; one net48 project | FDE:39 | confirmed | section 6.1 |
| Grid coordinates lose up to 0.0305 m (X) and 0.124 m (Y) as 32-bit floats | FDE:46-48 | confirmed by arithmetic: at X about 667,000 a float's spacing is 0.0625 m (largest rounding error 0.03125 m), at Y about 2,704,800 it is 0.25 m (largest error 0.125 m); the observed maxima sit under those bounds | `python -I` with `struct` on the four extreme values, 2026-12-01 |
| GDI+ `Matrix` elements are single precision: "unverified (general knowledge)" | FDE:46-47 | **now verified**: `public float[] Elements { get; }`, "Gets an array of floating-point values that represents the elements of this Matrix" | https://learn.microsoft.com/en-us/dotnet/api/system.drawing.drawing2d.matrix.elements?view=netframework-4.8. So the world-to-device transform must be done in double before GDI+, as FDE says; a GDI+ `Graphics.Transform` must never carry grid coordinates |
| Office DPI quotes: task pane "is System DPI aware"; task panes "cannot receive DPI notifications"; top-level windows "can run in any DPI awareness mode"; "When Office calls your solution, it has a context block that forces ... System DPI Aware context" | FDE:228-236 | confirmed word for word | Office DPI page, section 3.3 |
| "GDI+ output stays sharp in a Per-Monitor window (unverified (general knowledge); standard Win32 behaviour)" | FDE:242-243 | **now documented, with a condition**: GDI+ does no DPI scaling ("GDI+ / None / Application") and per-monitor windows are not bitmap-stretched, so output is sharp only if the application converts every size from the window's DPI | High DPI Desktop Application Development page, framework table and mode table (section 3.3) |
| Not in the earlier notes | | **added** | Office's main thread is Per Monitor (v1) and "Office does not support Per Monitor v2" for child windows; ribbon callbacks run System aware; Windows Forms' own per-monitor support is "Limited" and needs a manifest entry plus a config key; on this machine Excel's manifest declares `dpiAware true` and the Windows 10 `supportedOS` (section 3) |
| WinForms PMv2 from the add-in's own config file inside Excel "is unverified" | VISION 4.3 (around line 515) | still (unverified); narrowed: the build already ships `mbiXaddin.dll.config` (5.5) and Excel's manifest meets the Windows 10 requirement here (3.1) | |
| 32-bit Excel on 64-bit Windows gets "the full 4-GB addressable range" (2 GB without Large Address Aware) | VISION 4.3 risks, R12 | confirmed: "the maximum available user memory for a 32-bit process that's running on a 64-bit system is the full 4-GB addressable range", raised "from 2 gigabytes (GB) to 4 GB"; on 32-bit Windows at most 3 GB, and only with `/3GB` | https://learn.microsoft.com/en-us/troubleshoot/microsoft-365-apps/excel/laa-capability-change, "Summary" and "More Information". The same page asks that add-ins be tested under LAA ("FAQ") |
| Keep one window-sized back buffer; export large sheets as vectors | VISION 4.3 risks | consistent with the facts; a 2560 x 1440 32-bit buffer is 14.7 MB (arithmetic), and per-monitor scale raises it with the square of the factor | section 3.4 |
| Host binding redirects live in `mbiXaddin.dll.config` | FPL:246 | confirmed: the build emits it (one redirect) and ships it, though the repository has no `app.config` | section 5.5 |
| Model A: "its own project ... referenced by the add-in and shipped in the same ClickOnce package" | FPL:212 | supported: copy-local references are "Include (Auto)", and the shipped manifest lists every copy-local reference; only the `ProjectReference` path itself is untested (R16) | section 5.5 |
| ClickOnce properties `mbiXaddin.csproj:35-43`, bootstrapper `:52-66` | FPL:31 | confirmed | section 5.1 |

FPL contains no GDI+, DPI or memory-size claims beyond those above.

## 8. Sources fetched on 2026-12-01

Office and Excel: https://learn.microsoft.com/en-us/office/vba/api/excel.application.hwnd ·
https://learn.microsoft.com/en-us/office/vba/excel/concepts/programming-for-the-single-document-interface-in-excel ·
https://learn.microsoft.com/en-us/office/client-developer/ddpi/handle-high-dpi-and-dpi-scaling-in-your-office-solution ·
https://learn.microsoft.com/en-us/troubleshoot/microsoft-365-apps/excel/laa-capability-change

VSTO, ClickOnce, MSBuild: https://learn.microsoft.com/en-us/visualstudio/vsto/threading-support-in-office ·
https://learn.microsoft.com/en-us/visualstudio/vsto/how-to-set-up-configuration-information-for-an-office-solution
(archived VS 2017 page) · https://learn.microsoft.com/en-us/visualstudio/vsto/deploying-an-office-solution-by-using-clickonce ·
https://learn.microsoft.com/en-us/visualstudio/deployment/how-to-specify-which-files-are-published-by-clickonce ·
https://learn.microsoft.com/en-us/visualstudio/msbuild/customize-by-directory ·
https://learn.microsoft.com/en-us/visualstudio/msbuild/common-msbuild-project-items

Windows: https://learn.microsoft.com/en-us/windows/win32/winmsg/window-features ·
https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setwindowlongptrw ·
https://learn.microsoft.com/en-us/windows/win32/winprog64/interprocess-communication ·
https://learn.microsoft.com/en-us/windows/win32/hidpi/high-dpi-improvements-for-desktop-applications ·
https://learn.microsoft.com/en-us/windows/win32/hidpi/high-dpi-desktop-application-development-on-windows ·
https://learn.microsoft.com/en-us/windows/win32/api/wingdi/nf-wingdi-getdevicecaps ·
https://learn.microsoft.com/en-us/windows/win32/sysinfo/gdi-objects · https://learn.microsoft.com/en-us/windows/win32/sysinfo/user-objects

.NET: https://learn.microsoft.com/en-us/dotnet/desktop/winforms/high-dpi-support-in-windows-forms?view=netframeworkdesktop-4.8 ·
https://learn.microsoft.com/en-us/dotnet/desktop/winforms/advanced/com-interop-by-displaying-a-windows-form-shadow ·
https://learn.microsoft.com/en-us/dotnet/desktop/winforms/advanced/how-to-support-com-interop-by-displaying-each-windows-form-on-its-own-thread ·
https://learn.microsoft.com/en-us/previous-versions/visualstudio/visual-studio-2010/ms233639(v=vs.100) ·
https://learn.microsoft.com/en-us/dotnet/api/system.windows.forms.form.owner?view=netframework-4.8 ·
https://learn.microsoft.com/en-us/dotnet/api/system.windows.forms.form.show?view=netframework-4.8 ·
https://learn.microsoft.com/en-us/dotnet/api/system.windows.forms.systeminformation.highcontrast?view=netframework-4.8 ·
https://learn.microsoft.com/en-us/dotnet/api/system.drawing.drawing2d.matrix.elements?view=netframework-4.8 ·
https://learn.microsoft.com/en-us/dotnet/framework/whats-new/whats-new-in-accessibility ·
https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/language-versioning ·
https://learn.microsoft.com/en-us/dotnet/standard/assembly/strong-named

Source code of the .NET port of Windows Forms (MIT; not .NET Framework 4.8), main branch:
https://github.com/dotnet/winforms, files `Application.ComponentThreadContext.cs`, `Form.cs`,
`LocalAppContextSwitches.cs` as cited above.

Local reads (no writes): `EXCEL.EXE` manifest on this machine; the committed package
`mbiXaddin/RateX-addin/RateX-addin/1.0.1.1.zip`; the local build output `mbiXaddin/bin/Debug/`; GitHub API metadata of
the v1.0.1.78 release asset.

## 9. Open technical questions a spike must settle

Each item says what to measure. Effort figures are estimates for one developer on the owner's machine, with 32- and
64-bit Excel and two monitors at different scales available.

A. Window, ownership and focus

1. Owner model. Show a modeless `Form` owned by `Application.Hwnd` and record: does it stay above its workbook window;
   what happens to it, and to unsaved state, when that workbook closes (Win32 destroys owned windows; does WinForms raise
   `FormClosing`?), is minimised, or when the user switches to another workbook; does re-owning with
   `SetWindowLongPtr(GWLP_HWNDPARENT)` on `WindowActivate` work (the two Microsoft pages disagree, 2.2); compare with an
   unowned window with a taskbar button. (about 1 day, estimate)
2. Keyboard on Excel's message loop. In the existing Log Viewer and in a test form: Tab and Shift+Tab, Enter and Esc
   through `AcceptButton`/`CancelButton`, Alt mnemonics, arrow keys and Ctrl+C/V/Z in `TextBox` and `DataGridView`. Then
   repeat with Xadd-in's COM message filter registered later or chained to Office's `IServiceProvider`, to see whether
   the filter at `ThisAddIn.cs:255` hides Office's component manager from WinForms (2.3). (about 1 day, estimate)
3. Focus round trip. After a StationX action writes to a sheet: which window is active, and do the shared writers'
   `sheet.Activate()` plus `Application.ActiveWindow` (`WorksheetRenderer.cs:460-500`) act on the intended workbook
   while the StationX window has focus; what `ActiveWindow` returns then (2.4). (about half a day, estimate)
4. Excel busy. Press StationX actions while a cell is in edit mode and while an Excel modal dialog is open; record the
   HRESULTs (`InteropConstants.cs:19-21`) and decide between disabling actions and retrying (2.3). (a few hours, estimate)

B. DPI and drawing

5. Measure the DPI context of every existing window and of the thread at each entry point (ribbon click, posted
   continuation, timer) with `GetThreadDpiAwarenessContext`/`GetWindowDpiAwarenessContext`, under "Optimize for best
   appearance" and under "Optimize for compatibility" (2.5, 3.3). (about half a day, estimate)
6. Can Windows Forms' own PMv2 support be switched on inside Excel by adding `DpiAwareness=PerMonitorV2` to the shipped
   `mbiXaddin.dll.config`? Do `DeviceDpi`, `DpiChanged` and `DpiChangedAfterParent` fire for a form created inside a
   `PER_MONITOR_AWARE_V2` context block, and what does the key do to today's dialogs and task panes (3.3, 5.5)?
   (about 1 day, estimate)
7. If 6 fails: cost and quality of the manual route (the Office sample's `WM_DPICHANGED` rescale) for a shell with a
   sidebar, a `TabControl` side pane, a `DataGridView` and a status bar; does non-client scaling work for a PMv2 window
   created by a context block (3.4)? (about 1-2 days, estimate)
8. Owned window across DPI modes. A Per Monitor v2 StationX window owned by a Per Monitor (v1) workbook window: z-order,
   activation, and no forced reset of process awareness (3.4). (a few hours, estimate)
9. GDI+ canvas. What `Graphics.DpiX` and point-sized fonts give inside a PMv2 window on the second monitor; redraw time
   for a 188 m bridge scene at 4K; back-buffer memory in 32-bit Excel; GDI and USER handle counts after an hour of pan,
   zoom and window switching (3.4, 4.1, 7). (about 1 day, estimate)

C. Theme and accessibility

10. Office theme. Is there any supported way for a VSTO window to read the Office UI theme and be told when it changes,
    or must the shell follow Windows only (`SystemColors`, `SystemInformation.HighContrast`) (2.6)? (a few hours, estimate)
11. Which accessibility defaults apply in the add-in's application domain: log `AppDomain.CurrentDomain.SetupInformation.TargetFrameworkName`
    and the `Switch.UseLegacyAccessibilityFeatures*` values; then a Narrator and Accessibility Insights pass over a shell
    prototype (names, roles, tab order of sidebar, tabs, status bar with a LiveRegion) (4.2). (about 1 day, estimate)

D. Build and delivery

12. R16 end to end. Add an SDK-style `net48` library with a `ProjectReference` from `mbiXaddin.csproj`; build in Visual
    Studio and with the release's own commands (`nuget restore mbiXaddin.slnx`, MSBuild `/t:Publish`); confirm the DLL
    appears in `app.publish\Application Files\...\mbiXaddin.dll.manifest` as `dependencyType="install"` with a digest,
    and that VSTOInstaller installs, updates and removes it (5.4, 5.5). (about 1 day, estimate)
13. Target and test route for `mbi.stationx.core`: `net48` versus `netstandard2.0` (facades in the publish?); can a
    `net8.0` test project reference it, or does it need a `net48` test project like `SyncDb.Tests`; can CI build the new
    libraries with `dotnet build` on `windows-2022` (5.4, 6.3). (about half a day, estimate)
14. Configuration file. How the build generates `mbiXaddin.dll.config` today, and whether hand-written keys (DPI,
    accessibility switches) survive next to the generated binding redirects (5.5). (a few hours, estimate)
15. Versions of the new assemblies: tie them to `addinVersion` or not, and whether `VersionConsistencyTests` and the
    release FileVersion guard must cover them (5.2). (a few hours, estimate)

E. Tests

16. How the shell's behaviour (window rules, sidebar collapse, DPI rescale, keyboard order) gets tested when no test
    instantiates a control today: an STA test project on `net48`, the rendering harness of `harness-study.md`, or
    extracted pure decisions in the `TESTING.md` style; and whether the source-text guards must be widened beyond the
    `mbiXaddin/` folder for code in new projects (6.2). (about half a day to decide, estimate)
