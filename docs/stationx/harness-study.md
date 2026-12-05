# Harness study: rendering Xadd-in's WinForms surfaces from the shipped parts

Status: complete (created 2026-12-01, interrupted after section 1; resumed and completed 2026-12-03). The
recommendation is in section 10, the first PR in section 11, the profile wording in section 12, the spike in
section 13.

Scope: how mock-ups of Xadd-in's WinForms surfaces (first the mbi.platform window shell and StationX's sections)
are rendered from the shipped parts, at every size, theme and state the design skill requires, and tested through
the same harness. The owner chose "a gallery app for the shell" over "a development build inside Excel only", and
said they do not yet know the best practical and sustainable way; this study decides it with evidence.

Conventions:

- Code is cited as `path:line` relative to `C:/Users/Muham/Desktop/mbi/Xadd-in` at commit `b3a4b11`
  (`b3a4b11c83c82b5b8cb0dbdd03989548c0c28143`). Every repository read was `git show b3a4b11:<path>` or
  `git grep ... b3a4b11`, so the working tree's uncommitted `mbiXaddin.csproj` change plays no part. Nothing was
  written inside any repository.
- The skill is cited as `design-the-experience/SKILL.md:line` (the shared copy at
  `C:/Users/Muham/.claude/skills/design-the-experience/SKILL.md`, read 2026-12-01).
- Web sources are cited by URL and section, read on 2026-12-01 (first run) or 2026-12-03 (this run; the sections
  added by it say so).
- "(unverified)" marks anything not confirmed from a source or a test. Every effort figure is an estimate in
  working days (d) for one developer who knows the code.

## Resume notes

- Sections planned: 0 requirements; 1 what Xadd-in has today; 2 display scale; 3 DrawToBitmap and PrintWindow;
  4 themes; 5 CI; 6 existing tests and where a snapshot test fits; 7 keeping states in step, and maintenance;
  8 licences; 9 options table; 10 recommendation; 11 the smallest first PR; 12 profile section 3 wording;
  13 spike questions; 14 sources.
- Sections done: 0, 1 (first run, 2026-12-01; re-checked 2026-12-03 against `SKILL.md`, the citations hold).
- Resumed run, 2026-12-03: a capture test was compiled and run on this machine; its source, logs and images are in
  `C:/Users/Muham/Desktop/mbi/out/stationx-design/harness-capture-test/` (cited as "capture test"). Sections 2-4
  were added from it and from the web sources; sections 5-14 follow.
- Sections done after the resumed run's first save: 0-4; after the second save: 0-8; final save: 0-14 (all).

## Contents

0. What the harness must do (the skill's requirements)
1. What Xadd-in has today
2. Rendering at 100 %, 150 % and 200 % on one machine
3. DrawToBitmap, PrintWindow and screen capture
4. Themes: Office's, Windows' app mode, and the contrast themes
5. CI: can a GitHub-hosted Windows runner render WinForms reliably
6. The existing tests, and where a snapshot test fits
7. Keeping the states in step with the code, and the cost over years
8. Licences
9. The options
10. Recommendation
11. The smallest first PR
12. The wording for the profile's section 3
13. What a one-day spike must settle
14. Sources

## 0. What the harness must do

The skill's stage 4 and stage 7, reduced to what a harness for a WinForms surface has to provide:

| # | Requirement | Skill text |
|---|---|---|
| H1 | Built from the real parts: the frame, fonts, tokens and theme are the shipped ones | "Built in the real harness, from the real parts. A mock-up that approximates approves a screen that will not exist." (`SKILL.md:131-132`); "so the frame, fonts, tokens and theme are the shipped ones" (`:136-137`) |
| H2 | The profile names the harness per surface; with none named, the harness comes first as its own approved change | `SKILL.md:137-141` |
| H3 | A development build in the host counts only "when the profile says how each state is reached in it" | `SKILL.md:140-141` |
| H4 | Every size the profile names, and every theme | `SKILL.md:143` |
| H5 | Real data: the project's own records, in every script and direction, and the product's own strings | `SKILL.md:144-146` |
| H6 | Every state: the normal list, filtered and filtered to nothing, a menu open, a dialog, loading, refresh, a failed read and a press that fails or gets no answer, empty, the backend down, the longest real text, each transitional status, the limit case, a live tick that keeps selection and focus, the shortest height, every optional block absent at once, late answers, and the profile's platform states | `SKILL.md:147-172` |
| H7 | Numbered markers on the elements, one reference sheet, and each image shows every size side by side | `SKILL.md:173-175` |
| H8 | The mock-up's code lives on a branch that never merges; it may change shared components and tokens, but never types a value into the mock's own styles | `SKILL.md:132-134` |
| H9 | Comparisons for the owner are drawn the way the mock-up is: the whole surface, its frame included, at every size, one image per option | `SKILL.md:55-59` |
| H10 | Stage 7: tests through the same harness at every size; the contrast of every state colour; each control's route or command; an in-flight state held by the test with the pointer off the control | `SKILL.md:236-242` |
| H11 | Stage 7: break the fix on purpose and watch the tests fail | `SKILL.md:243-244` |

Two consequences shape every option below:

- **H1 and H9 include the frame.** The shell is a top-level window, so its title bar, borders and rounded corners
  are drawn by the Desktop Window Manager, not by WinForms. Whatever captures the image must capture what DWM draws
  (section 3).
- **H4 includes display scale.** For a desktop surface the profile template sets the smallest size as "its narrowest
  width at the largest display and text scale it supports" (`profile-template.md`, section 4). So 100 %, 150 % and
  200 % are sizes in the skill's sense, and the move between them is a state ("the DPI change", in the task).

## 1. What Xadd-in has today

| Fact | Evidence |
|---|---|
| No design profile is committed: the commit has no `.claude/` directory, so no harness is named for any surface | `git ls-tree -r b3a4b11 -- .claude` returns nothing |
| The solution holds the add-in and ten test projects | `mbiXaddin.slnx:1-13` |
| The add-in is a legacy (non-SDK) VSTO project, `AnyCPU`, .NET Framework 4.8 | `mbiXaddin/mbiXaddin.csproj:23`, `:25`, `:29-30` |
| The dotnet CLI cannot build the add-in (MSB4019 on the Office targets); it needs Office installed and the signing certificate, so hosted CI never builds it | `.github/workflows/ci.yml:5-14`; `mbiXaddin/mbiXaddin.csproj:529-539` |
| Releases build on a self-hosted runner (the owner's machine, with VS, Excel and the certificate) | `.github/workflows/release.yml:6-11`, `:63` |
| CI runs every `tests/**/*.csproj` with `dotnet test` on a pinned `windows-2022` hosted runner | `.github/workflows/ci.yml:35`, `:56-77` |
| `UI.Tests` is net8.0 with xunit 2.9.2 and file-links only presentation sources that have no VSTO or WinForms dependency | `tests/UI.Tests/UI.Tests.csproj:4`, `:12-16`, `:19-23` |
| A net48 test project already runs in that CI: `SyncDb.Tests` (net48, x64, xunit 2.9.2) | `tests/SyncDb.Tests/SyncDb.Tests.csproj:4`, `:9`, `:14-17`; `ci.yml:54-55` |
| The testing rules: a test is watched failing first; the decision is extracted into a pure class and tested | `tests/TESTING.md:9-11`, `:37-56` |
| Dialog DPI is one factor read once per process from the screen DC (`Graphics.FromHwnd(IntPtr.Zero).DpiX`), so it is the system DPI, not the window's monitor | `mbiXaddin/Infrastructure/UI/DialogTheme.cs:33-43` |
| The task-pane host uses `AutoScaleMode.Font` at 6x13 | `mbiXaddin/UI/TaskPane/HostControl.Designer.cs:14-15` |
| Nothing reads `DeviceDpi`, handles `DpiChanged` or sets a DPI awareness context | `git grep -i -E 'DpiAwareness\|SetThreadDpiAwarenessContext\|DpiChanged\|DeviceDpi\|PerMonitor' b3a4b11 -- mbiXaddin` (no hit) |
| Custom surfaces paint a fixed light palette ("light theme — matches Office 365 / Win 11") | `DialogTheme.cs:45-64` |
| A manual dialog showcase exists, `DialogHelper.RunVisualTest()`, with an Arabic right-to-left case and a long message, but nothing calls it | `mbiXaddin/Infrastructure/UI/DialogHelper.cs:202-271`; `git grep RunVisualTest b3a4b11` (only the definition) |
| Nothing captures a control to an image today (no `DrawToBitmap`, `PrintWindow` or `CopyFromScreen`) | `git grep -E 'DrawToBitmap\|PrintWindow\|CopyFromScreen' b3a4b11` (no hit) |
| `tools/use-addin.ps1 -Dev` points Excel at the Visual Studio build, the existing route to "a development build inside Excel" | `tools/use-addin.ps1:1-7` |

Decisions already on record that the harness must serve:

- **Theme: follow Office.** The owner decided D7 on 2026-11-30: the light family (Colorful, White) maps to light, the
  dark family (Dark Gray, Black) to dark, "use system setting" to Windows' app mode; a Windows contrast theme goes to
  D8, whose recommendation is one SystemColors palette
  (`out/design-reference-drafts/XADDIN-DESIGN-REFERENCE.md:2146-2174`).
- **Native-first:** native controls are customised to look like the system, never rebuilt (memory note "Design system
  means native-first", 2026-11-28).
- **StationX's two bridges are test data only**, typed in as two sample projects (`docs/stationx/STATIONX-DECISIONS.md`,
  ruling 7). They are the "real data" a StationX mock-up draws with.
- **The earlier harness survey** (`out/design-reference-drafts/MBI-SKILLS-LINKAGE.md:476-496`) listed Excel itself
  and "a new net48 WinForms harness" as options and left the choice to the owner; it did not study DPI, capture,
  themes or CI, which this study does.

## 2. Rendering at 100 %, 150 % and 200 % on one machine

### 2.1 What Windows does at each scale

From "High DPI Desktop Application Development on Windows"
(https://learn.microsoft.com/en-us/windows/win32/hidpi/high-dpi-desktop-application-development-on-windows, read
2026-12-03):

- A system-aware application gets "the DPI of the primary connected monitor as of the time of user sign-in"; when it
  is moved to another scale "or if the display scale factor otherwise changes, Windows will bitmap scale the
  application's windows, making them appear blurry" ("System DPI Awareness"). The mode table: System sees "the DPI of
  the primary display at the time the current user session was started" and behaves by "Bitmap-stretching (blurry)".
- Per Monitor v2: "Top-level and child HWNDs are notified of DPI change", with "Automatic DPI scaling of: Non-client
  area; Theme-drawn bitmaps in common controls (comctl32 V6); Dialogs" (mode table). Everything else is the
  application's: "It is then the complete responsibility of the application to handle resizing itself for the new
  DPI" ("Per-Monitor and Per-Monitor (V2) DPI Awareness").
- Framework table: Windows Forms "Limited automatic per-monitor DPI scaling for some controls"; GDI and GDI+ "None",
  handled by the "Application".
- Mixed mode: "call SetThreadDpiAwarenessContext before and after any window creation calls. The window that is created
  will be associated with the DPI awareness that you set"; it works per top-level window only ("Mixed-Mode DPI
  Scaling").
- The page's own test list asks for "Changing the scale factor for your monitor while the application is running" and
  for moving windows "between displays of different DPI values" ("Testing Your Changes"): Microsoft's own route to a
  DPI picture is a display at that DPI.
- `DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2` adds child notifications, non-client scaling, menu and dialog scaling,
  "Improved scaling of comctl32 controls", and "UxTheme handles opened in the context of a Per Monitor v2 window will
  operate in terms of the DPI associated with that window"
  (https://learn.microsoft.com/en-us/windows/win32/hidpi/dpi-awareness-context, "Constants").

What Office adds is already in the facts file: its main thread is Per Monitor (v1), it calls add-ins in System-aware
context, an add-in's top-level window may use any mode, and "Office does not support Per Monitor v2" for child windows
(`facts-ui-build.md`, 3.3).

### 2.2 What WinForms on .NET Framework 4.8 offers

| Means | What it does | Source |
|---|---|---|
| `DpiAwareness = PerMonitorV2` in the configuration file | Opt-in WinForms high-DPI support (Windows 10 1703+): needs the Windows 10 `supportedOS` in the manifest, the key, and `EnableVisualStyles()`; adds `DpiChanged`, `DpiChangedBeforeParent/AfterParent`, `DeviceDpi`, `LogicalToDeviceUnits` | `facts-ui-build.md`, 3.3, citing https://learn.microsoft.com/en-us/dotnet/desktop/winforms/high-dpi-support-in-windows-forms?view=netframeworkdesktop-4.8 |
| `AutoScaleMode` (`Font` or `Dpi`) with `AutoScaleDimensions` | Scales a container from the dimensions it was designed at to the current ones; Xadd-in uses it only on the task-pane host | `facts-ui-build.md`, 3.2 (`HostControl.Designer.cs:14-15`) |
| `Control.Scale(SizeF)` | "Scales the control and all child controls by the specified scaling factor ... Internally, this method calls ScaleControl" | https://learn.microsoft.com/en-us/dotnet/api/system.windows.forms.control.scale?view=netframework-4.8, "Scale(SizeF)", Remarks |

`Control.Scale` is the only way to "scale a form by a factor" without a display at that DPI. Its documentation names
bounds only. The frame, the theme-drawn parts, the system metrics (scroll-bar width, check-box glyph) and the font
rasterisation stay at the window's real DPI, which section 2.1 shows Windows scales by itself under Per Monitor v2
(inference from the two pages). A scaled form is therefore a different picture from the one Excel shows at 150 %: it
"approximates", which stage 4 rules out (`SKILL.md:131-132`).

The harness must also run on .NET Framework 4.8, not on a .NET 8 test host: .NET Core 3.0 changed the default control
font from Microsoft Sans Serif 8.25 pt to Segoe UI 9 pt, so that "Forms and controls are sized about 27% larger"
(https://learn.microsoft.com/en-us/dotnet/core/compatibility/winforms, "Default control font changed to Segoe UI 9
pt"; read through a search summary of that page, 2026-12-03). A net8 render of a net48 control is not the shipped
part.

### 2.3 Tested on this machine (capture test, 2026-12-03)

A small .NET Framework 4.8 WinForms program (`harness-capture-test/cap.cs`, compiled with the framework's `csc.exe`)
opened one form with a tab control, label, text box, drop-down combo box, button, check box, `DataGridView`,
owner-drawn panel, status strip and context menu, and logged the DPI facts. Variants: no manifest; a manifest like
`EXCEL.EXE`'s (`dpiAware true` plus the Windows 10 `supportedOS`, `harness-capture-test/excel-like.manifest`); the same
plus the WinForms `PerMonitorV2` key; the same with the form created inside a `PER_MONITOR_AWARE_V2` context block;
x86 and x64.

| Observation | Log |
|---|---|
| This machine has two 1920 x 1080 monitors, both at 100 % (`GetDpiForSystem` 96 in a DPI-aware process) | `log-excel.txt` |
| An Excel-like manifest gives a System-aware thread (awareness 1); a form created inside a PMv2 context block is a PMv2 window (awareness 2) in that System-aware process | `log-excel.txt`, `log-excel_pmv2block.txt` |
| The WinForms `DpiAwareness = PerMonitorV2` key did not change the thread or window awareness of a process whose manifest already declares System awareness (both stayed 1) | `log-excel_cfg.txt` |
| At 96 DPI, System, PMv2 and unaware windows rendered pixel-identical, and so did x86 and x64 (0 differing pixels in every capture method); a second run matched the first exactly | `cap.exe compare` runs, 2026-12-03 |

So a gallery process can reproduce Excel's mixed mode exactly: declare Excel's manifest and let the shell's own opening
code set the context block, as it will inside Excel. Any DPI other than 96 was not testable here: no monitor on this
machine runs at another scale.

### 2.4 The ways to get 150 % and 200 % on one machine

| Route | Real pixels? | Automatable | Limits |
|---|---|---|---|
| Change a monitor's scale in Settings, with a PMv2 window open | yes: Windows sends `WM_DPICHANGED` and scales the frame and theme parts | no documented API sets a monitor's scale; third-party tools use an undocumented display-configuration call (unverified) | on a 1920 x 1080 monitor, 150 % leaves 1280 x 720 logical pixels and 200 % leaves 960 x 540 (arithmetic): a shell at its normal size does not fit at 200 % on this machine's monitors. A System-aware window stays blurry until the user signs out (2.1) |
| A second display at another scale, real or virtual | yes, the same as above; the window is moved to that display | yes, once the display exists: the gallery moves the window there and captures it | a virtual display needs a driver. The Virtual Display Driver (IddCx, "Released under the MIT License", signed, "built for Windows 10 and 11", installation "requires administrator permission", https://github.com/VirtualDrivers/Virtual-Display-Driver, read 2026-12-03) can add displays at custom resolutions, for example 3840 x 2160 set to 200 % and 2560 x 1440 set to 150 % (the scale step is (unverified)). Capturing a virtual display from the screen DC is (unverified). Installing it is a machine change only the owner makes |
| Another machine with a high-DPI screen | yes | by hand | one more machine to keep in step |
| `Control.Scale`, larger fonts, or a synthetic `WM_DPICHANGED` | no (2.2) | yes | approximates; fails H1 |
| GitHub-hosted runner | 100 % only | yes | section 5 |

### 2.5 How far the gallery's pictures equal what Excel shows

Equal, provided the gallery runs the same code path:

- the same WinForms (.NET Framework 4.8's `System.Windows.Forms`), GDI, GDI+, UxTheme and DWM, because it is the same
  machine; the same fonts; the same `EnableVisualStyles()` (`ThisAddIn.Designer.cs:46`, facts 2.5);
- the same window awareness, if the gallery's manifest matches Excel's and the shell's own opening code sets the
  context block (2.3); then the same layout code meets the same DPI;
- the same 32- and 64-bit behaviour (identical at 96 DPI, 2.3).

Not equal, and so not proven by the gallery:

- the owner window: a workbook window (Per Monitor v1, in Excel) versus a stand-in; ownership across DPI modes is spike
  question 8 of `facts-ui-build.md`;
- keyboard handling: the gallery runs WinForms' own message loop, Excel runs Office's, and Xadd-in's message filter may
  hide Office's component manager (`facts-ui-build.md`, 2.3, spike question 2). A keyboard test that passes in the
  gallery proves nothing about Excel;
- "Optimize for compatibility", which forces Office into System DPI awareness (`facts-ui-build.md`, 3.3): the gallery
  can emulate it by opening the shell without the context block, as a named setting;
- anything the shell does not create inside its own context block (in Excel, a dialog opened straight from a ribbon
  callback is System aware, facts 3.3).

## 3. DrawToBitmap, PrintWindow and screen capture

### 3.1 What the documentation says

- `Control.DrawToBitmap`: "not supported for ActiveX controls"; limits: "An ArgumentException might be thrown for large
  bitmaps. The maximum allowable size varies by machine"; it "does not draw a child TextBox if the Visible property of
  the TextBox is set to false"; "Controls inside containers are rendered in reverse order"; it "is not fully functional
  for the RichTextBox; only the border of a bitmap is drawn"
  (https://learn.microsoft.com/en-us/dotnet/api/system.windows.forms.control.drawtobitmap?view=netframework-4.8,
  Remarks).
- `PrintWindow`: the owning application "receives a WM_PRINT message or, if the PW_PRINTCLIENT flag is specified, a
  WM_PRINTCLIENT message"; the only documented flag is `PW_CLIENTONLY`
  (https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-printwindow, Parameters and Remarks). The flag
  `PW_RENDERFULLCONTENT` (2) is widely used (Chromium, Eclipse SWT, per search results of 2026-12-03) but is not on the
  reference page; its header definition was not read (unverified).
- `BitBlt` with `CAPTUREBLT` "Includes any windows that are layered on top of your window in the resulting image"
  (https://learn.microsoft.com/en-us/windows/win32/api/wingdi/nf-wingdi-bitblt, `rop` table).
- Windows.Graphics.Capture can target one window programmatically through `IGraphicsCaptureItemInterop::CreateForWindow`,
  from Windows 10 1903 (https://learn.microsoft.com/en-us/windows/win32/api/windows.graphics.capture.interop/nf-windows-graphics-capture-interop-igraphicscaptureiteminterop-createforwindow,
  as summarised by a search, 2026-12-03). It needs WinRT interop from .NET Framework and is not needed by the
  recommendation below.
- Verify.WinForms renders with `control.DrawToBitmap(...)` into a 32-bit ARGB bitmap, shows forms at
  `(-20000, -20000)` without activating them, renders a drop-down as its own image, and makes no DPI calls
  (https://github.com/VerifyTests/Verify.WinForms/blob/main/src/Verify.WinForms/VerifyWinForms.cs, read 2026-12-03). Its
  README warns "The rendering of Form elements can very slightly between different OS versions"
  (https://github.com/VerifyTests/Verify.WinForms, "OS specific rendering").

### 3.2 Tested on this machine (capture test, 2026-12-03)

The form of 2.3 was captured four ways in three states: plain, context menu open, combo box list open. Images:
`harness-capture-test/images/`.

| Method | Frame | Popups (menu, combo list) | Run-to-run |
|---|---|---|---|
| `Control.DrawToBitmap` | an old "basic" caption, drawn inactive (grey title, old buttons), square corners, no shadow: not the Windows 11 frame | absent (the combo shows focused but closed) | identical (0 px) |
| `PrintWindow(hwnd, hdc, 0)` | the same old basic frame, drawn active | absent | identical |
| `PrintWindow(hwnd, hdc, 2)` (`PW_RENDERFULLCONTENT`) | the Windows 11 frame, but square corners and no shadow | absent | identical |
| `BitBlt` from the screen DC with `SRCCOPY \| CAPTUREBLT`, over a neutral backdrop window | exactly as composed: Windows 11 frame, rounded corners, shadow | present | identical (0 px) |

Two practical findings:

- `Graphics.CopyFromScreen` on .NET Framework 4.8 rejects `CopyPixelOperation.SourceCopy | CaptureBlt` with an
  `InvalidEnumArgumentException` (first run), so a capture tool calls `BitBlt` directly.
- A screen copy takes whatever is on the screen. The first run, without a backdrop, captured the owner's other windows
  around the form (those images were deleted). A capture tool must place a neutral backdrop window behind the surface
  and crop to it: that makes the picture private and repeatable (the second run matched to the pixel).

The client areas were then compared with the screen copy (`harness-capture-test/best.cs`, `diffmap.cs`, diff maps in
`images/diff-plain-*.png`), plain state, 560 x 360 = 201,600 pixels:

- `PrintWindow(2)`: 36 pixels differ, at the window's rounded bottom corners by eye. Its client area is what the
  screen shows.
- `DrawToBitmap`: 2,876 pixels differ. The text of the tab headers, of the grid cells and of the owner-drawn label is
  rasterised differently, and the focused text box is drawn without its focus border (the window is drawn as
  inactive). So even its client area is not the screen's picture.
- With a menu or the combo list open, 12,289 to 14,834 pixels differ, because the popup covers part of the client area
  in the screen copy only.

(The whole-window images of `DrawToBitmap` and `PrintWindow` differ by about 31,000 of 229,824 pixels, mostly the
frame.)

### 3.3 What this means for screenshots of every state

| Need (section 0) | Capture that serves it |
|---|---|
| The whole surface with its frame (H1, H9) | screen copy over a backdrop; `PrintWindow(2)` if corners and shadow do not matter. `DrawToBitmap` draws a frame Windows 11 never shows |
| A menu open, a combo list, a tooltip, a dialog (H6) | screen copy of the region that holds both windows. Each popup is its own top-level window, so no per-window method includes it; Verify.WinForms renders a drop-down as a separate image |
| Hover, the pointer off the control (H10) | a real pointer on a real desktop (the test moves the cursor); not reachable by `WM_PRINT` |
| Loading, refresh, a held request (H6, H10) | the scenario holds the state (the stage 7 rule); any capture method then works |
| Every size and DPI (H4) | the window must really be at that DPI (section 2). No capture method scales; a capture records the pixels the window has |
| Longest text, both scripts, right-to-left (H5) | any method (the Arabic title drew in all four); `DrawToBitmap`'s reverse order matters only where controls overlap |
| Component-level regression checks in CI | `PrintWindow(2)` of the client area matches the screen to 36 pixels; `DrawToBitmap` needs no shown window (Verify.WinForms renders off screen) but rasterises some text differently and draws focus as inactive (3.2). Either is deterministic on one image; whether `PrintWindow(2)` works for a window placed off screen is (unverified) |

So the owner's pictures need a real window on a real, unlocked desktop, captured from the screen over a backdrop.
Headless rendering (`DrawToBitmap`) is good for structural checks (it rendered, it is not blank, nothing is cut) and
cannot produce the approval pictures, nor a pixel baseline that stands for the screen.

## 4. Themes: Office's, Windows' app mode, and the contrast themes

### 4.1 Office's theme

- No documented way for a VSTO add-in to read the Office UI theme was found (`facts-ui-build.md`, 2.6; re-searched
  2026-12-03). The documented theme API, `Office.context.officeTheme`, belongs to Office web add-ins (Office.js), not to
  VSTO (https://learn.microsoft.com/en-us/javascript/api/office/office.officetheme, from search results).
- The registry value `HKCU\Software\Microsoft\Office\16.0\Common\UI Theme` is undocumented. A community answer on
  Microsoft Q&A gives "3 is Dark Grey, 4 is Black, 5 is White, and I believe any other value will default to Colorful",
  and says running Office apps must be restarted (https://learn.microsoft.com/en-us/answers/a/10428609, 2017, not
  Microsoft staff). The value for "Use system setting" was not found in any source (unverified). On this machine it
  reads 5 (capture test log, 2026-12-03).
- Microsoft 365 introduced a new default Office theme in 2023 (Beta Channel, version 2307), renaming the old one
  "Office Theme 2013 - 2022" (https://techcommunity.microsoft.com/blog/microsoft365insiderblog/office-has-a-new-default-theme/4221212).
  That is the document theme, not the UI theme; it shows that Office's theme names move between versions, the risk D7
  already records.

### 4.2 Following or forcing each theme from a process outside Excel

- Following: the gallery can read the same registry value through the same resolver the add-in will use. It sees what
  Office would show only as far as that undocumented value is right.
- Forcing: the gallery gives the resolver its input (Colorful, Dark Gray, Black, White, or "system" with Windows' app
  mode light or dark) and the shell paints the token set D7 maps it to. Nothing on the machine changes.
- The dark title bar is per window: `DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, TRUE)` asks Windows to
  draw the dark frame (https://learn.microsoft.com/en-us/windows/apps/desktop/modernize/ui/apply-windows-themes,
  "Enable a Dark mode title bar for Win32 applications"). The shell sets it itself, so a forced dark theme shows the
  true dark frame in the gallery and in Excel alike.
- Windows' app mode: the documented reading is `UISettings.GetColorValue(UIColorType::Foreground)` with a light
  foreground meaning dark mode, and `ColorValuesChanged` for changes (same page, "Know when Dark mode is enabled"). The
  registry value `AppsUseLightTheme` is not mentioned there (undocumented); it reads 1 on this machine.
- Native controls painted by Windows (scroll bars, the combo list, tab headers) follow Windows, not the token set,
  in the gallery exactly as in Excel; so the gallery shows the mismatch D7's risk column expects instead of hiding it.

### 4.3 The Windows contrast themes

- A contrast theme is the high-contrast setting, read and set with `SystemParametersInfo` `SPI_GETHIGHCONTRAST` /
  `SPI_SETHIGHCONTRAST` and the `HIGHCONTRAST` structure (`HCF_HIGHCONTRASTON`, `lpszDefaultScheme`)
  (https://learn.microsoft.com/en-us/windows/win32/api/winuser/ns-winuser-highcontrastw, Members and Remarks). Users
  turn it on in Settings > Accessibility > Contrast themes, or with left Alt + left Shift + Print Screen
  (https://support.microsoft.com/en-us/windows/change-color-contrast-in-windows-fedc744c-90ac-69df-aed5-c8a90125e696).
  This Windows ships four contrast themes (`hc1`, `hc2`, `hcblack`, `hcwhite` in
  `C:\Windows\Resources\Ease of Access Themes`; their Windows 11 names Aquatic, Desert, Dusk and Night sky are
  (unverified) here).
- The setting belongs to the user's session, not to a process (inference: the structure has no process scope, and
  `SystemColors` change for every window). So a gallery cannot force a contrast theme for itself alone: the picture
  needs the session switched to that theme (by hand on the owner's machine, by script on a throwaway CI runner).
- Under D8's recommendation (one `SystemColors` palette), owner-drawn and native parts both paint from `SystemColors`,
  so a render in a session that really is in a contrast theme is the real picture; a faked `SystemColors` palette would
  not repaint the native controls and would approximate.

Summary for the harness: light and dark (all five Office choices) are forced in-process, with the true frame; the
contrast themes need the session's own setting, once per theme.

## 5. CI: can a GitHub-hosted Windows runner render WinForms reliably

What is known:

- Xadd-in's CI runs on the pinned `windows-2022` image and runs `dotnet test` on every `tests/**/*.csproj`, so a new
  test project under `tests/` runs with no workflow change; a `net48` project already does (`ci.yml:35`, `:56-77`;
  `facts-ui-build.md`, 6.3).
- Display: hosted Windows runners start at 1024 x 768. A maintainer's `Set-DisplayResolution -Width 1920 -Height 1080
  -Force` worked; "not all the combinations are possible", and "it seems that the max possible resolution is 1080p"
  (https://github.com/actions/runner-images/issues/2935, March and May 2021, closed). So a shell at its normal size
  fits only after that step, and nothing larger than 1920 x 1080 is available.
- Scale: no source shows a way to change the display scale on a hosted runner. The system DPI is fixed at sign-in (2.1)
  and the job runs inside the signed-in session, so CI renders at 100 % only (inference).
- Session: whether the hosted runner's desktop is interactive and unlocked, which a screen copy needs (3.2), is not
  documented; reports that UI tests run there are anecdotal (unverified). `DrawToBitmap` needs no visible desktop
  (Verify.WinForms renders off screen, 3.1), so headless renders are the safe CI route.
- Image drift: `windows-latest` moved to Windows Server 2025 in September 2025
  (https://github.blog/changelog/2025-07-31-github-actions-new-apis-and-windows-latest-migration-notice/); no retirement
  date for `windows-2022` was found (unverified). The runner is Windows Server, not Windows 11: its frame and control
  visuals differ from the owner's machine, which Verify.WinForms' README warns of in general ("OS specific rendering").

How pixel comparisons are kept stable, in order of strength:

1. **Compare on one machine and one image only.** On this machine a capture repeated exactly (0 differing pixels,
   2.3). Baselines made on the owner's Windows 11 machine must never be compared on the runner, and the reverse.
2. **Fix every input the scenario controls**: window size and position, DPI mode, theme, data, culture, caret and
   animation (the scenario waits for `FluentDialog`'s fade-in, for example), the pointer parked off the surface, focus
   cues set explicitly, and the backdrop.
3. **Tolerance where the platform moves**: Verify's built-in PNG comparer can use the structural similarity index,
   opt-in with `VerifierSettings.UseSsimForPng()`, default threshold 0.98
   (https://github.com/VerifyTests/Verify/blob/main/docs/comparer.md, read 2026-12-03; the Verify version that added it
   is (unverified)).
4. **Do not compare pixels in CI at all**: assert what does not depend on the machine's rasteriser (section 6.3), and
   publish the pictures as review material instead.

Conclusion: CI can run the scenarios headless at 100 % and check them structurally; it cannot produce the owner's
pictures (no frame, no popups without a desktop, no 150 % or 200 %). Pixel baselines in CI would break on every image
update and would never match the owner's machine.

## 6. The existing tests, and where a snapshot test fits

### 6.1 What exists (from `facts-ui-build.md`, section 6)

- Ten SDK-style xUnit projects, xunit 2.9.2 with `xunit.runner.visualstudio` 2.8.2 and `Microsoft.NET.Test.Sdk`
  17.12.0; nine `net8.0`, one `net48` (`SyncDb.Tests`, x64); 1,108 test attributes; every project links production
  files because the VSTO project cannot be referenced (`tests/UI.Tests/UI.Tests.csproj:4`, `:12-16`, `:19-23`).
- `UI.Tests` tests view models only; no test creates a control; there is no STA runner, no UI automation and no
  screenshot test (`facts-ui-build.md`, 6.2).
- `tests/TESTING.md`: watch a test fail first and keep the output (`:9-33`); extract the decision into a pure class and
  test that (`:37-56`); source-scanning guards, each with a test that the scanner still recognises its shape
  (`:60-72`); one failure test per external resource (`:76-88`).

### 6.2 Test framework choices for a harness test project (checked 2026-12-03)

| Package | Fact | Consequence |
|---|---|---|
| `Verify.Xunit` (xunit v2) | "has been deprecated as it is legacy and is no longer maintained"; suggests `Verify.XunitV3`; last 31.12.5, 2026-02-11 (https://www.nuget.org/packages/Verify.Xunit) | do not start on it |
| `Verify.XunitV3` | 33.8.0, 2026-11-29, MIT, net48 and net472 compatible, depends on `xunit.v3.extensibility.core` (https://www.nuget.org/packages/Verify.XunitV3) | usable if this one project moves to xunit v3 |
| `Verify` | 33.8.0, 59.2M downloads, net48 compatible (https://www.nuget.org/packages/Verify); MIT (https://github.com/VerifyTests/Verify) | the snapshot engine |
| `Verify.WinForms` | 6.1.1, 2026-11-21, MIT, net48 compatible, 26.1K downloads (https://www.nuget.org/packages/Verify.WinForms); renders with `DrawToBitmap` (3.1) | not needed: the frame is wrong and it has no DPI or theme handling; the harness renders itself and hands Verify the bytes |
| `Xunit.StaFact` | 4.0.24, MS-PL, v4 needs xunit v3 (https://www.nuget.org/packages/Xunit.StaFact) | not needed: a ten-line helper runs a render on its own STA thread and returns the bytes |
| xunit | Apache-2.0 (https://github.com/xunit/xunit/blob/main/LICENSE) | already in use |

### 6.3 How a harness test fits the rules

A new `net48` project under `tests/` (x64, like `SyncDb.Tests`) references the gallery's scenario catalogue and,
later, `mbi.platform` by `ProjectReference` (the first production code a test can reference as a project,
`facts-ui-build.md`, 5.4). Each test opens a scenario on a dedicated STA thread, off screen, at a fixed size, and checks:

| Check | Machine-independent? | Rule it serves |
|---|---|---|
| The scenario opens, settles and closes without an exception, at every size the profile names | yes | H6, H10 |
| The client area renders and is not blank (`DrawToBitmap`, a minimum count of distinct colours) | yes | H10 |
| Layout invariants: no visible control outside its parent's client area at the narrowest size; the last element reachable at the shortest height; the longest real text fits its control (`TextRenderer.MeasureText`) | mostly: text widths depend on the font version (unverified across Windows 11 and Server 2022) | H6 "the shortest height", "the longest real text" |
| Contrast of every state colour pair the scenario declares, computed from the token values (4.5:1 text, 3:1 icons and borders) | yes | H10 |
| A text snapshot of the control tree (name, type, visible, bounds in device-independent units, text, accessible name, tab order), compared with Verify | mostly (bounds of auto-sized controls, as above) | H10, keyboard order |
| Every state the surface declares has a scenario (a guard, with its own test that it still recognises the shape) | yes | section 7, `TESTING.md:60-72` |

The rule "watch it fail first" (`TESTING.md:9-33`) works unchanged: break the scenario or the control and keep the
red output. DPI 150 % and 200 % are outside CI (section 5); the same checks run locally through the gallery's check
command on a machine with displays at those scales.

## 7. Keeping the states in step with the code, and the cost over years

What keeps a gallery honest is that its scenarios are compiled against the real libraries and run in CI:

- **One scenario catalogue, three consumers**: the gallery's picker, the capture command, and the CI tests read the
  same list. A scenario that stops compiling, throws, or renders blank turns CI red; a state cannot silently rot
  between two design reviews.
- **States are reached through the public API the module itself uses** (bind a model, set a status, raise a failure
  through the same path the real call takes), never by setting private fields; an API change breaks the scenario at
  compile time.
- **The state list is declared once per surface**, from `SKILL.md:147-172` plus the profile's platform states, and a
  guard test fails when a declared state has no scenario or an explicit "does not apply, because ..." entry.
- **The data is the project's**: StationX's two sample bridges as fixtures (ruling 7) and the product's own strings
  (the scenarios call the same string sources as the product); a sentence the product does not produce cannot appear.
- **The dialogs already have a list**: `DialogHelper.RunVisualTest()` names eight dialog cases in the product's own
  words (`DialogHelper.cs:202-271`); a guard can hold the gallery's dialog scenarios to that list.

| Option | What drifts | Cost each time the interface changes | Cost over years |
|---|---|---|---|
| (a) Gallery only | scenarios, unless something runs them | edit the scenario when the API changes (compile error points to it) | low, but rot is silent without tests |
| (b) Excel development build with a debug menu | the menu and the written route to each state; nothing checks them | re-walk every state by hand at every size, theme and scale; screenshots by hand | high: manual, and the menu code sits inside the product |
| (c) Snapshot tests only, plus a viewer | the baseline images | re-approve every image the change touches (scenarios x sizes x themes); re-approve all of them after a runner image or Windows update | high: binary baselines churn |
| (d) Gallery scenarios that double as CI tests (structural checks, text snapshots), pictures as review material | scenarios and text snapshots, both checked in CI | edit the scenario; review a text diff | low to medium: text diffs are small and machine-independent |

Volume, to size (c): one surface with 20 states, 3 sizes, 3 scales and 4 themes (light, dark, one light and one dark
contrast theme) is 720 images; one contact sheet per state, theme and scale (sizes side by side, H7) is still 240
(arithmetic). Kept as generated review material they cost nothing to store; kept as git baselines they are
unreviewable.

## 8. Licences

| Component | Licence | Needed? |
|---|---|---|
| Windows APIs used (`BitBlt`, `PrintWindow`, DWM attributes, `SetThreadDpiAwarenessContext`, `SystemParametersInfo`) | part of Windows | yes |
| .NET Framework 4.8 WinForms | part of Windows | yes |
| xunit | Apache-2.0 (https://github.com/xunit/xunit/blob/main/LICENSE) | already used |
| Verify, Verify.XunitV3 | MIT (https://github.com/VerifyTests/Verify; https://www.nuget.org/packages/Verify.XunitV3) | yes, for text snapshots |
| Verify's own dependencies (Argon, DiffEngine, SimpleInfoName, EmptyFiles) | MIT (unverified; same author's projects) | come with Verify |
| Verify.WinForms | MIT (https://www.nuget.org/packages/Verify.WinForms) | no (3.1) |
| Xunit.StaFact | MS-PL (https://www.nuget.org/packages/Xunit.StaFact) | no (6.2) |
| ImageSharp, behind Verify.ImageHash and Verify.ImageSharp.Compare | Six Labors Split License: Apache 2.0 only for open-source use, transitive use, companies under 1M USD revenue or non-profits; "For all other scenarios ... the Six Labors Commercial License" (https://github.com/SixLabors/ImageSharp/blob/main/LICENSE) | no: avoid |
| Virtual Display Driver (optional, owner's machine only) | MIT (https://github.com/VirtualDrivers/Virtual-Display-Driver) | only for 150 %/200 % pictures without a high-DPI screen |

Everything the recommendation needs is MIT, Apache-2.0 or part of Windows.

## 9. The options

Effort is for the harness itself, in working days for one developer who knows the code (estimates). Every option
except (b) then costs about 0.1 to 0.25 d per state scenario, so 2 to 5 d per surface of about 20 states (estimate);
in (b) each state instead needs a written route and a hand-made capture at every size, theme and scale.

| Option | What it is | Effort (estimate) | Risk | Impact (section 0 requirements met) | Maintenance |
|---|---|---|---|---|---|
| (a) Gallery executable | a `net48` WinExe in the solution with Excel's DPI manifest; hosts the shell and module sections with sample data; picker per surface and state; theme and DPI-mode selectors; capture from the screen over a backdrop | 3-4 d | medium: pictures equal Excel's only while the shell's DPI path is the same in both hosts (tested at 96 DPI only, 2.3); nothing runs the scenarios between reviews, so they rot silently | H1, H4 (scales through displays at those scales), H5, H6, H7, H9; not H10 or H11 | low to medium: scenarios compile against the API; rot is silent |
| (b) Development build inside Excel | `tools/use-addin.ps1 -Dev`, states reached by hand or by a debug-only menu in the add-in | 1.5-3 d for the menu, then 0.5-1 d of hand capture per review round | high: every state, size, theme and scale by hand; a hand screenshot holds the desktop; Office's theme and the display scale are changed for the user's whole session; a held request is hard to stage; no CI | H1 and host-only behaviour (keyboard on Office's loop, the owner window, Office's theme) at full fidelity; H3 needs a written route per state; H10 and H11 by hand only | high: debug code inside the product, routes drift unchecked |
| (c) Headless snapshot tests plus a viewer | Verify.WinForms or hand-written `DrawToBitmap`/`PrintWindow` renders compared to PNG baselines; a diff tool or small viewer to look at them | 2-3 d | high as the only harness: the wrong frame (3.2), no popups, no 150 % or 200 % (5), baselines that differ between the owner's machine and the runner | H10 at 100 % for client areas; fails H1/H9 (frame), H6 (menu open), H4 (scales) | medium to high: every visual change re-approves images; every runner image update breaks them |
| **(d1) Gallery scenarios doubling as CI tests** (recommended) | (a), plus a `net48` test project that runs the same scenarios headless at 100 % at every size: open/settle/close, non-blank render, layout invariants, contrast of every state colour, a text snapshot of the control tree, and a guard that every declared state has a scenario. Pictures are review material, not baselines | 5-7 d | low to medium: the DPI caveat of (a) stays until the spike (section 13); CI covers 100 % only, 150 % and 200 % are checked locally | H1-H11, with H10 at 150 % and 200 % run locally rather than in CI | low to medium: one catalogue, compile-checked, run on every push; text diffs are small |
| (d2) Gallery scenarios doubling as pixel snapshot tests | (d1) plus PNG baselines in git compared in CI with the SSIM tolerance, one baseline set per environment | 7-9 d | medium: per-environment baselines, image-update churn, hundreds of images to review (section 7) | as (d1), plus pixel regression at 100 % in CI | high |
| (d3) (d1) with Excel kept for the host checks | (d1), plus a short list of checks that only Excel can show, walked by hand in the development build before a release | (d1) + 0.5 d to write the list | low | adds the host-only behaviour (b) is best at, without making Excel the mock-up harness | low: a short, stable list |

## 10. Recommendation

**Build (d1) and keep Excel for the host checks, that is (d3): the gallery is the harness for every WinForms surface,
its scenarios run as tests in CI on every push, and Excel's development build checks only what Excel alone can
show.** This is the owner's "gallery app for the shell", made sustainable.

Why, from the evidence:

1. **Only a real window on a real desktop gives the pictures the skill asks for.** The frame Windows 11 draws, the
   rounded corners, the shadow, an open menu and an open list appeared only in a screen copy (3.2); `DrawToBitmap`
   draws a frame Windows 11 never shows, and no per-window method includes a popup. So the approval pictures cannot
   come from headless tests, (c).
2. **A gallery process can be made to behave like Excel for the shell's own window.** With Excel's manifest and the
   shell's own context block, the window gets the same awareness as in Excel, and at 96 DPI the pixels did not depend
   on the mode or the bitness (2.3). What it cannot show (keyboard on Office's loop, the owner window, Office's theme,
   compatibility mode) is named, and goes to the Excel host checks (2.5), which is what (b) is good at.
3. **150 % and 200 % need displays at those scales, wherever the harness runs** (2.4). The gallery moves the window to
   such a display, real or virtual; scaling a form in code approximates and is ruled out (2.2). CI renders at 100 %
   only (5), so the DPI pictures and checks run on a machine with those displays.
4. **Themes are forced inside the gallery, with the true frame**, for all five Office choices (4.2); contrast themes
   need the session's own setting (4.3). In Excel each themed picture would need Office's own theme changed for the
   user (and Office restarted, by the community report of 4.1).
5. **What makes it last is that CI runs the same scenarios.** A scenario that breaks turns the build red; a declared
   state without a scenario turns it red; text snapshots show layout changes as reviewable diffs (6.3, 7). Pixel
   baselines, (c) and (d2), would break on every runner image update and never match the owner's machine (5).
6. **Every package it needs is MIT or Apache-2.0** (8); nothing with a revenue-conditioned licence.

What it does not settle alone: whether the gallery's pictures at 150 % and 200 % equal Excel's pixel for pixel. That
is the first spike question (section 13), because it is the claim the whole harness rests on.

## 11. The smallest first PR

The harness comes first, as its own approved change (H2), before any shell code exists. Since `mbi.platform` does not
exist yet, the first PR proves the harness on shipped parts that exist today: the dialog family, whose four source
files have no VSTO dependency (only `System`, `System.Drawing`, `System.Windows.Forms`, `System.Media`,
`System.Diagnostics` and interop `using`s in `DialogTheme.cs`, `FluentDialog.cs`, `FluentButton.cs`, `ModernDialog.cs`,
read at b3a4b11) and whose `ModernDialog` has a public constructor taking message, title, icon, buttons, default
button and direction (`ModernDialog.cs:24`, `:64`). The product already lists its dialog cases, in its own words, in
`DialogHelper.RunVisualTest()` (`DialogHelper.cs:202-271`).

**Contents (one PR, estimate 2.5-3.5 d):**

1. `tools/gallery/mbi.gallery.csproj` (folder and name proposed): SDK-style, `net48`, `WinExe`, `LangVersion 7.3` (the
   add-in's default, so a linked file that uses newer syntax fails here as it would in the add-in, facts 5.1), an
   `app.manifest` declaring what `EXCEL.EXE` declares (`dpiAware true`, the Windows 10 `supportedOS`), x64 by default
   with an x86 build.
   - It links the four dialog files the way the test projects link sources (`<Compile Include="..\..\mbiXaddin\..."
     Link="..."/>`).
   - A scenario contract: surface, state, sizes, open, settle (wait for `FluentDialog`'s fade-in and set its buzz
     off), and the elements that get markers.
   - Eight dialog scenarios, one per `RunVisualTest` case, with the same strings, icons, buttons and the Arabic case
     right-to-left. The right-to-left decision is copied from `DialogHelper` for now (its file needs VSTO); lifting it
     into a pure class is a follow-up under `TESTING.md:37-56`.
   - The picker window (surface, state, DPI mode "as Excel" or "Per Monitor v2 block").
   - `--capture <folder>`: each scenario opened over a neutral backdrop, settled, copied from the screen with `BitBlt`
     `SRCCOPY | CAPTUREBLT`, saved as PNG with numbered markers on its named controls, a marker sheet (marker, element,
     type), and a `capture.json` with the Windows build, each monitor's scale, the window's DPI awareness and the
     bitness.
2. `tests/Gallery.Tests/Gallery.Tests.csproj`: SDK-style, `net48`, x64, the repository's xunit 2.9.2 set, a ten-line
   STA helper, a `ProjectReference` to the gallery. Tests:
   - every scenario opens, settles and closes without an exception (on its own STA thread, off screen);
   - every scenario's client area renders non-blank (`DrawToBitmap`, a minimum count of distinct colours);
   - a guard: the dialog scenarios cover every case of `RunVisualTest`, with its own test that the scanner still
     recognises a case (`TESTING.md:60-72`);
   - the WCAG contrast function the shell's tests will use, against known pairs (21:1 for black on white; 4.54:1 for
     #767676 on white, just above the 4.5:1 line, by the WCAG formula).
   Each is watched failing first and the output kept (`TESTING.md:9-33`): a scenario made to throw, one made to paint
   nothing, a case added to the list without a scenario.
3. `mbiXaddin.slnx`: two `<Project Path="..."/>` lines.

**Not in it:** no change to the add-in, to `ci.yml` (it already runs every `tests/**/*.csproj`) or to the release; no
Verify yet (text snapshots arrive with the shell's first scenarios, where layout matters); no themes (the dialogs are
light-only today); no 150 % or 200 % unless a display at that scale is attached.

**What the owner will see:**

- In the PR: the eight dialogs as the add-in draws them, each with its rounded frame and shadow on a neutral
  background, numbered markers and the marker sheet, at 100 %; the capture log saying how each was made.
- On the owner's machine: `mbi.gallery.exe` opens a picker; choosing "ModernDialog, Arabic" shows the real dialog
  right-to-left; "Capture all" writes the images to a folder.
- In CI: one more test project in the log, green.

**The next PR** (with `mbi.platform`'s first shell code, after its mock-up is approved on a branch that never merges,
H8): shell scenarios with StationX's sample bridges, the theme selector fed to the token resolver (D7), Verify text
snapshots of the control tree, layout invariants and contrast tests, the state guard over the skill's list, and
`--check` for local runs at 150 % and 200 %.

## 12. The wording for the profile's section 3

For the WinForms surfaces' harness, to paste into section 3 of Xadd-in's
`.claude/design-the-experience-profile.md` (the profile template allows no `file:line` and no machine path, so none
is used):

> **WinForms surfaces** (the mbi.platform window and the module sections it hosts, the add-in's dialogs, the Log
> Viewer, and the task-pane views; the task pane's own frame is Excel's).
>
> **Harness: the gallery**, `mbi.gallery.exe`, built from `tools/gallery` in the solution. It opens the shipped parts —
> the libraries the add-in loads, and the add-in's own source files for parts that still live in the add-in project —
> on .NET Framework 4.8, in a process that declares the same DPI awareness as Excel, and the shell opens itself exactly
> as it does inside Excel, so each window has the DPI mode it has there. Every state is a named scenario that builds
> the surface through the module's public API, with the project's sample data and the product's own strings; the
> gallery's picker opens it, and `--capture` renders every scenario at every size, copied from the screen over a
> neutral backdrop, so the window's frame and shadow and any open menu, list, tooltip or dialog are in the picture,
> with numbered markers and a marker sheet.
>
> - **Sizes and scales:** the scenario sets the window's size. 100 % is drawn on any display; 150 % and 200 % by
>   moving the window to a display set to that scale, real or virtual. A form scaled in code or a stretched bitmap is
>   not a mock-up.
> - **Themes:** Colorful, White, Dark Gray, Black, and "Use system setting" with Windows in light and in dark mode, are
>   chosen in the gallery; nothing on the machine changes. Each contrast theme is drawn with the Windows session
>   switched to it.
> - **Tests:** the same scenarios run on every push, at every size, at 100 %: each opens, renders, keeps its layout
>   rules, meets the contrast ratio of every state colour, and matches its text snapshot of the control tree; a state
>   this profile lists without a scenario fails the build. At 150 % and 200 % the same checks run with
>   `mbi.gallery.exe --check` on a machine with displays at those scales, before a PR that changes layout.
> - **What only Excel shows:** keyboard handling on Excel's message loop, the window's owner (minimising, closing and
>   switching workbooks), reading Office's theme, Office's "Optimize for compatibility" mode, and Excel being busy.
>   Excel running the development build is the harness for these, each reached as section 4 lists; a gallery picture
>   never stands in for them.

Until the second PR lands, the line on tests reads "each opens and renders" and the `--check` sentence is "Not on
record — arrives with the shell's first scenarios". The rest of section 3 (who uses each surface, the shared
components and tokens by their authored files, what "the backend" and "a release" are) is outside this study; the
shared components and tokens of `mbi.platform` do not exist yet ("Not on record").

## 13. What a one-day spike must settle

Ordered by what the recommendation rests on; each item says what to measure and what decides it. Times are estimates
and add up to about one day. The spike runs on a branch that never merges, and machine changes are the owner's to make.

1. **Equivalence at 150 % and 200 % (about 2 h; the claim everything rests on).** Get a display at 150 % and one at
   200 % (the Virtual Display Driver at 2560 x 1440 and 3840 x 2160, if the owner installs it; otherwise one monitor
   switched to 150 % with a smaller window). Open the capture test's form inside a PMv2 context block in the
   Excel-like process and, through a spike-only button in the development build, inside Excel; capture both the same
   way. Decides: if the client areas match pixel for pixel (or every difference is explained), the gallery's DPI
   pictures stand for Excel's; if not, the profile must say which DPI pictures come from Excel. Record also whether a
   virtual display can be captured from the screen DC, and x86 at 200 % (memory).
2. **WinForms' own scaling in a context block (about 1 h).** Move the PMv2 window from 100 % to 150 % in both hosts:
   do `DpiChanged` and `DeviceDpi` follow, and do fonts and controls rescale, given that the configuration key did not
   change the process awareness (2.3)? Decides the shell's DPI route (`facts-ui-build.md` spike 6/7) and whether "the
   DPI change" state can be staged in the gallery at all.
3. **The hosted runner's desktop (about 1.5 h).** In a throwaway workflow on `windows-2022`: log the session id,
   `UserInteractive` and the resolution; run `Set-DisplayResolution 1920 1080`; run the capture test and upload its
   images; add a run with the form placed off screen to see whether `PrintWindow(2)` still renders it. Decides:
   whether a screen copy works in CI (not black, popups present) or CI stays headless, which per-window method CI
   uses, and how many pixels differ from the owner's machine and between two runner runs.
4. **The test stack on CI (about 1 h).** A `net48` x64 project with xunit v3 and `Verify.XunitV3`, and one with xunit
   2.9.2 and a small approval helper, both rendering on an STA thread off screen, run by the existing `ci.yml` loop with
   no change. Decides xunit v3 for this one project, or staying on 2.9.2 without Verify.
5. **Text snapshot stability (about 1 h).** Dump the capture form's control tree (bounds in device-independent units,
   texts, tab order) on the owner's machine and on the runner. Decides whether layout snapshots are shared or carry a
   per-environment name, and whether bounds must be rounded.
6. **States without a person (about 1 h).** In the gallery and on the runner: a tooltip shown by code, keyboard focus
   cues shown by code, hover by moving the cursor, `FluentDialog`'s fade-in settled and its buzz off. Decides which
   states the capture can stage and which need a hand.
7. **Contrast themes by script (about 0.5 h, runner only).** Switch the runner's session to each contrast theme with
   `SPI_SETHIGHCONTRAST`, capture, switch back. Decides whether contrast pictures can be made in CI or only by hand.

Decisions for the owner, each to be asked on its own (the global rule):

- **A display at 150 % and 200 % for the harness.** Options: install the Virtual Display Driver on this machine
  (recommended: it adds displays at those scales without new hardware, MIT, signed; a driver install the owner makes);
  use a laptop with a high-DPI screen; or change a monitor's scale by hand for each run (200 % leaves 960 x 540 on these
  monitors, too small for the shell).
- **Where the gallery lives.** Options: `tools/gallery` in Xadd-in (recommended: it renders Xadd-in's parts and runs in
  Xadd-in's CI); a separate repository (only once `mbi.platform` serves more than one product).

## 14. Sources

Read on 2026-12-01 (first run) or 2026-12-03 (this run). Facts taken from `facts-ui-build.md` keep that file's sources.

Microsoft, Windows:
https://learn.microsoft.com/en-us/windows/win32/hidpi/high-dpi-desktop-application-development-on-windows ·
https://learn.microsoft.com/en-us/windows/win32/hidpi/dpi-awareness-context ·
https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-printwindow ·
https://learn.microsoft.com/en-us/windows/win32/api/wingdi/nf-wingdi-bitblt ·
https://learn.microsoft.com/en-us/windows/win32/api/windows.graphics.capture.interop/nf-windows-graphics-capture-interop-igraphicscaptureiteminterop-createforwindow ·
https://learn.microsoft.com/en-us/windows/win32/api/winuser/ns-winuser-highcontrastw ·
https://learn.microsoft.com/en-us/windows/apps/desktop/modernize/ui/apply-windows-themes ·
https://support.microsoft.com/en-us/windows/change-color-contrast-in-windows-fedc744c-90ac-69df-aed5-c8a90125e696

Microsoft, .NET and Office:
https://learn.microsoft.com/en-us/dotnet/api/system.windows.forms.control.drawtobitmap?view=netframework-4.8 ·
https://learn.microsoft.com/en-us/dotnet/api/system.windows.forms.control.scale?view=netframework-4.8 ·
https://learn.microsoft.com/en-us/dotnet/core/compatibility/winforms (through a search summary) ·
https://learn.microsoft.com/en-us/javascript/api/office/office.officetheme (through search results) ·
https://techcommunity.microsoft.com/blog/microsoft365insiderblog/office-has-a-new-default-theme/4221212 ·
https://learn.microsoft.com/en-us/answers/a/10428609 (community answer) ·
https://learn.microsoft.com/en-us/answers/questions/1611498/clarification-on-the-nflags-parameter-default-valu
(community answer)

GitHub and libraries:
https://github.com/actions/runner-images/issues/2935 ·
https://github.blog/changelog/2025-07-31-github-actions-new-apis-and-windows-latest-migration-notice/ ·
https://github.com/VerifyTests/Verify · https://github.com/VerifyTests/Verify/blob/main/docs/comparer.md ·
https://github.com/VerifyTests/Verify.WinForms ·
https://github.com/VerifyTests/Verify.WinForms/blob/main/src/Verify.WinForms/VerifyWinForms.cs ·
https://www.nuget.org/packages/Verify · https://www.nuget.org/packages/Verify.Xunit ·
https://www.nuget.org/packages/Verify.XunitV3 · https://www.nuget.org/packages/Verify.WinForms ·
https://www.nuget.org/packages/Xunit.StaFact · https://github.com/xunit/xunit/blob/main/LICENSE ·
https://github.com/SixLabors/ImageSharp/blob/main/LICENSE ·
https://github.com/VirtualDrivers/Virtual-Display-Driver

Local reads and runs (no writes in any repository): Xadd-in at b3a4b11 (`git show`, `git grep`); the skill and its
`profile-template.md`; `facts-ui-build.md`; `out/design-reference-drafts/MBI-SKILLS-LINKAGE.md` and
`XADDIN-DESIGN-REFERENCE.md`; the capture test in `harness-capture-test/` (source, two comparison helpers, five logs,
twelve captures, two diff maps, `results.txt`), compiled
with `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe` and run on Windows 11 build 26300, .NET Framework 4.8,
two 1920 x 1080 monitors at 100 %.

