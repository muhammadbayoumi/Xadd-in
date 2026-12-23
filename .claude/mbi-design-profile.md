# Design profile — Xadd-in

The project's half of the `mbi-design` skill. The skill is the same file in
every project and carries the stages, the three reasons for a departure, the states and
the review. This carries what it cannot know, and nothing else.

## 1. The design system and its pin

**Supabase's design system, at commit `86c813ec03e340ffbe4aeb97cd0c5bee7a0ead94`**: the
owner's choice for Xadd-in, and the same pin mbi-lab uses.

- **Oxygen holds the pin** (`muhammadbayoumi/oxygen`). Its `systems/supabase/system.json`
  records the commit, and `systems/supabase/NOTICE.txt` is the licence notice that travels
  with Supabase's values. Xadd-in holds no pin of its own: every product shares every
  value, with no difference between them (Oxygen `decisions/0009`). The basis moves only
  when the owner re-pins it in Oxygen.
- **Which Oxygen.** The release `oxygen.json` pins, by tag and commit. Its colours reach the
  window through the files that pin writes (`tools/oxygen/oxygen_pin.py sync`), never by
  hand, and Supabase's pin is read from that release, not from Oxygen's `main`.
- **Checking it out for searching:** in an Oxygen clone,
  `python -I tools/oxygen.py upstream-checkout supabase` checks Supabase out at the pin,
  with the paths a design study searches, into the user's cache. Oxygen's
  `CONTRIBUTING.md` holds the commands for each version.
- **A reference row cites** `path@86c813ec:line` or `path@86c813ec:start-end`, the path
  relative to Supabase's repository root, for example
  `apps/design-system/content/docs/copywriting.mdx@86c813ec:64-87`.

## 2. Its sources, in order, and the record of departures

- **Xadd-in's source rule** ranks Supabase's own sources, draws the Office- and
  Windows-native boundary, states the gap rule and sets the conflict order:
  `drafts/design-reference/XADDIN-DESIGN-SYSTEM-SOURCES.md` in Oxygen. It is a draft,
  carried into Oxygen as it stood (Oxygen `decisions/0016`), and nothing under Oxygen's
  `drafts/` is its reference yet. A study that relies on a part of it verifies that part at
  the pin and moves it to its place in Oxygen, as Oxygen's `drafts/README.md` says. Where
  the draft disagrees with Oxygen's own files or decisions, or with a decision of the
  owner's, those win. Three disagreements are known: the pin's home is Oxygen's
  `system.json`, not mbi-lab's notice; Supabase is checked out with Oxygen's
  `upstream-checkout`, not mbi-lab's tool; and no Supabase value that fails WCAG ships,
  where the draft lists such values as shipping (`decisions/0008`).
- **The record of departures is Oxygen's, not Xadd-in's**, because a departure holds for
  every product. A rule row scoped to one module's content (section 2's concept-page
  exception, below) is kept there too, so a study cites every rule row the same way.
  - **Mandate rows** go to Oxygen's mandates file, `sources/mandates.json` (v0.1, step 3).
    A row under `mandates` changes one of the system's values; a row under `rules` sets
    aside one of its rules for the pattern, or the module's content, its `scope` names.
    Each cites its `decisions/` file.
  - **Gap rows** go to Oxygen's gap register, `sources/gaps.json` (v0.1, step 3). The
    source a gap borrows from also gets its row in `sources/register.json`, which records
    every outside source and its licence. Gaps studied before Oxygen existed are listed in
    the draft register, `drafts/design-reference/parts/reference-10-register.md` in Oxygen.
  - **A row lands** through an Oxygen pull request that links the Xadd-in pull request
    needing it (Oxygen's `CONTRIBUTING.md`). The owner merges it before that one.
  - **Where an outside source states a rule imprecisely, the exact limit is Oxygen's**,
    never Xadd-in's alone (Oxygen `decisions/0008`), and it holds for every product
    (`decisions/0009`). The study proposes it and puts it to the owner, with pictures where
    it is visual. It is recorded as an Oxygen `decisions/` file, which a session drafts and
    he merges.
  - Every pack meets WCAG 2.2 AA with no departure from it; a value that fails is replaced
    only by a mandate the owner picks from pictures (Oxygen `decisions/0008`).
- **Barred:** the interface of any other product, with one exception. The concept pages
  drawn in HTML are approximations and govern nothing either, with one exception: RebarX's
  concept v26, for RebarX's content.
  - **The exception: the mbi.platform window follows Claude's desktop window.** Oxygen's
    rule row `app-window-follows-claude` (scope `app-window`, decision 0029, Oxygen
    15f501f) sets the bar aside for the window: it takes its structure and behaviour from
    Claude's window, the sources tied to Claude and to Supabase first. Where Anthropic
    publishes nothing for a dimension or a behaviour, it is measured from Claude's app and
    recorded as an observation, with the app's version and the date. The owner's words:
    «انا ببنى window مشابها تماما ل claude window لذلك افضل ref يكون شبه claude»
    (oxygen#5 issuecomment-7483463136, 2026-12-07; #234). Its colours still come from
    Oxygen's packs: Clay's from the sources decision 0025 names, Mint's from Supabase.
  - **The concept-page exception: RebarX's content in the window takes concept v26 as its
    floor.** Oxygen's rule row `rebarx-content-follows-concept-v26` (scope `rebarx-content`,
    decision 0037, Oxygen e7b66338) sets the bar aside for one page,
    `docs/rebarx/pages/2026-12-16-piles-module-concept-v26/v26.html` at `565a9aff`, and for
    RebarX's content alone: the module's tables, data entry, drawings and results, and its
    words. Each piece is like v26 or better, and the owner judges "better", side by side. A
    value v26 draws there is not a departure from the base; the checklist on #1644
    (issuecomment-7973478070) is the measure, and the coordinator's rulings it names divide
    a part that is both shell and content, or a state v26 does not draw (no v26 floor,
    ruling 6). For that content the row holds over `app-window-follows-claude` and
    `app-window-source-per-pack`, except for colour, which still follows the packs. A value
    the owner named before this rule for a part holds over v26 where the two differ: Cage's
    data entry (mock A, #1291 Q1 A, issuecomment-7904100550) and #1626's check box, approved
    for now. Colour still comes from the packs' tokens: where a pack holds the role a colour
    of v26's plays (its grey note is the pack's muted), that role's token is used, not v26's
    hex. v26's green is the role `success` (Oxygen decision 0038, from v0.1.4): Claude's in
    Clay, Supabase's in Mint. A tone no pack holds stays the owner's choice, shown side by
    side, and gets an Oxygen gap row if he takes it. The typeface is shell, Segoe UI, not
    v26's (#1644 issuecomment-7982497083); its sizes, weights and hierarchy are floor
    values. WCAG 2.2 AA is not set aside. The shell stays the exception above's; every other
    concept page, another module's content and the ribbon keep the bar.
    The owner's words: «يتراجع على concept اما زيه او افضل منه» (#1644 issuecomment-7968946962) and
    «الى عاوزه من كلود شكل وتقسيمة window والازرار الرئيسية وطريقة التعامل اما محتو النوافذ فهو مختلف ويحتاج للابداع»
    (#1644 issuecomment-7970010243), both 2026-12-23; #1689.
- **The rules documents an R row cites** are the two the review profile names:
  `mbiXaddin/GUIDE/mbiXaddin — Conventions & Coding Rules.md` for the numbered rules, and
  `mbiXaddin/GUIDE/[Guide] Claude.md` for the owner's standing preferences.

## 3. The surfaces and the harness

Everyone who installs Xadd-in uses its surfaces, on every plan (Free, Standard, Premium);
the owner is one of them, not the only one. **"The backend"** is what the add-in reads over
the network: the owner's Google Sheet tables that the sync mirrors into each machine's
SQLite, the Apps Script endpoint behind licensing, and the asset channel. **"A release"**
is a ClickOnce publish made by the release workflow from `version.json`; it reaches every
user.

| Surface | What it holds | Harness |
|---|---|---|
| **The Excel ribbon** | Xadd-in's tabs, groups, controls and menus, drawn by Office from the Ribbon Designer and the data-driven menus | Excel running the development build. The states a control can take are in `docs/RibbonButtonStates.md`; how the states drawn so far were reached follows this table. |
| **WinForms surfaces** | the mbi.platform window and the module sections it hosts (StationX first); the dialog family; the Log Viewer; the task-pane views (the task pane's own frame is Excel's) | **The gallery, `mbi.gallery.exe`: the owner's choice (#142).** It lives in this repository, `tools/gallery/mbi.gallery.csproj` (#173), and builds with `dotnet build tools/gallery/mbi.gallery.csproj -c Release`, x64 by default and x86 with `-p:Platform=x86`. It opens the shipped parts on .NET Framework 4.8, in a process whose manifest declares what `EXCEL.EXE` declares. Every state is a named scenario (`tools/gallery/Scenario.cs`: surface, state, sizes, open, settle, markers), built through the surface's public API with the project's sample data and the product's own strings (the dialogs' buzz switch, set by reflection, is the one exception today: #199), and listed once in `tools/gallery/ScenarioCatalog.cs`; a surface's study adds its scenarios before its first picture. With no argument the gallery opens a picker of every scenario. `mbi.gallery.exe --capture <folder>` opens each scenario over a neutral backdrop and copies it from the screen, so the frame, the shadow and any open menu, list, tooltip or dialog are in the picture. It saves a PNG per scenario with numbered markers, the marker sheet `markers.md`, and `capture.json`, which records the Windows build, the DPI awareness, each monitor's scale and each picture's result; it exits 0 only when every picture was taken settled. The same scenarios run as tests in CI (`tests/Gallery.Tests`, at 100 %). **A RebarX state that stands for what the owner sees builds `RebarXContent` as the host does** (`RebarXScenarios.OpenTakingData`, #1375): the store, the result sheets, the hasher, a workbook, and a context whose tables and canvases are the view's (`WindowView.CreateTable`, `CreateCanvas`). The older states, given a reader alone, show a read-only window with no Add, no «*» row and no ×, Calculate inactive, and drawings on a bare canvas at 96 DPI; they are never used for a comparison or an owner's page (#1375's gate, MUST-1; mbi-skills#218). Keys are tested on a model of Excel's loop, `NativeKeyRouteTests.PumpLikeExcel`, which keeps every key and dispatches the rest; Excel itself stays the last check, as below. Today it holds the dialog family's eight scenarios, one per case of `DialogHelper.RunVisualTest()`, in the light theme. Not built yet, beside SH-6 (#144): the theme selector, text snapshots, layout invariants, contrast tests, the state guard, and `--check` for local runs at 150 % and 200 % (#142). What only Excel shows stays with Excel running the development build: keyboard handling on Excel's message loop, the window's owner (minimising, closing, switching workbooks), Office's theme as Office reports it, Office's "Optimize for compatibility" mode, and Excel busy. Not on record — how each state that only Excel shows is reached in the development build: these, and any of section 4's states the gallery cannot build; the first study that needs one writes it here. |
| **Sheets Xadd-in writes** | result sheets (StationX's Report and Points first) and the tables a module creates in the user's workbook | Excel running the development build. Excel draws a sheet; Xadd-in decides its content, its order, its formats and its page setup. Not on record — how each state is reached in the development build; the first study of a sheet writes it here. |

**How the ribbon's states are reached in the development build.** The first ribbon study
wrote this (#180, 2026-12-10 to 2026-12-13); a later study adds each state it reaches.

**Every picture** hides the Windows user name, which Office shows as the Profile group's
label, and the account's initials in Excel's title bar (#180's stages 3 to 5), and the
subscription button's tip (the rule #180 was given with its task; this line is its first
record). When a session drives Excel by computer use on the owner's machine, a hover opens
a ribbon tip only on the left half of the screen, so a tip for a control on the right is
drawn with Excel's window moved left, partly off the screen (x = -1,250, 1,942 px wide, at
150 %; #237, comment 7541453275, and #225, comment 7562262848). Crop each such picture at
Excel's inner edge, because the desktop shows beside the window (#225, comment 7562262848,
MF1).

**Excel's own states** are reached by hand, two of them with a mock's help (below):

| State | How it is reached |
|---|---|
| Cell-edit mode | F2 in a cell ("Edit" in the status bar) |
| Recalculation | volatile formulas, then Ctrl+Alt+F9 ("Calculating" in the status bar) |
| No workbook | every workbook closed |
| Protected View | a workbook marked as downloaded from the internet |
| A group folded into its popup | the window narrowed past the group's width (section 4) |
| KeyTips; keyboard focus | Alt, then the tab's KeyTip; the arrow keys |
| A tip open across a change | the tip opened by a hover, then the change made; a change to Xadd-in's own state goes through the mock (#180's `row=`) |
| An answer that arrives late | a press made to wait (#180's `opening=<ms>`), then a new workbook (Ctrl+N) or another app brought to the front |
| What assistive technology reads | UI Automation, read natively through `UIAutomationCore.dll`, and MSAA |
| Office's theme | File > Account > Office Theme |
| Windows' light mode, a contrast theme, a display scale | Windows Settings: Personalization > Colors; Accessibility > Contrast themes; System > Display > Scale; with Office on "Use system setting". Each is put back afterwards |

**Xadd-in's own states** are reached through a mock: a branch that never merges reads a
state file in `%TEMP%` and shows the state it names through the product's own views. The
mock's own comment lists its keys.

- #180's, `mock/180-module-tab`, reads `mbix-mock-module.txt` twice a second on Excel's
  thread, so a state changes while Excel runs: the Module toggle's, tab's and button's
  states, each dialog, a press that waits (`opening=<ms>`), a required update (`update=`,
  below), and a public build's layout, with the Console group hidden (`console=0`).
- #225's and #237's, `mock/225-refused-save` and `mock/237-bar-lines`: the first-run
  setup's states. The first reads `mbix-mock-setup-state.txt` once, as the ribbon starts,
  so each state takes an Excel start; the second also switches some states live, from
  `mbix-mock-live.txt`. Their records list the keys.

Of the states in `docs/RibbonButtonStates.md`, two kinds have been drawn: the icon button
while icons download, through #237's mock (#237, comment 7541453275), and the licence and
data buttons locked by a required update, through #180's (sheet 8, 2026-12-13, in #180's
stage 5 record). Its key
`update=required` publishes a required, fake version (9.9.9.9) through the product's own
state, so main's latch and sweep act on it as on a real one; `update=installing` and
`update=uptodate` move it on. Never press the update button while it is set: the press
runs a real check and installs any newer build without asking (`UpdateCommand.cs:163-164`),
and a reconnect's real check replaces the fake state (`Bootstrapper.cs:916`). Not on
record — how the file's other states are reached; and how Office is put in a right-to-left
display language (section 4's states).

**Shared components and tokens.** Today the dialog family's authored files are the shared
WinForms parts: `mbiXaddin/Infrastructure/UI/DialogTheme.cs` (its colours and fonts), and
`FluentButton.cs`, `FluentDialog.cs` and `ModernDialog.cs` beside it. The shell's
components join them when mbi.platform lands. Tokens come from Oxygen's generated C#, at
the release Xadd-in pins. Until then, new WinForms work takes its colours and fonts from
`DialogTheme.cs`, never from a new palette or a literal. The other sources in use today
stay until they move: the Log Viewer's `ViewerTheme` and the ETL Inspector's `EtlStyles`
until they migrate to Oxygen (step 10 of its blueprint), and the `SystemColors` that Data
Explorer, the Schema Guide and the User Guide take, which the owner's decision D16 keeps
in the light theme.

**The native boundary** is drawn in Xadd-in's source rule (section 2) and in the owner's
decision D16 of 2026-11-30, recorded in the draft reference beside it in Oxygen
(`drafts/design-reference/XADDIN-DESIGN-REFERENCE.md`). Where they differ, D16 wins. In
short:

- **Native, and kept native:** the ribbon's rendering, layout, sizing, KeyTips and
  ScreenTips, and its 16 and 32 px images: Office's built-in `imageMso`, or Xadd-in's icon
  set (`Icons/` and `Icons/icons_map.json`, which the asset channel delivers without a
  release); Excel's own dialogs, sheets and task-pane frame; Windows' window frame, the
  focus cues of native controls, and the contrast themes. **One frame is drawn: the
  mbi.platform window's.** Oxygen's rule row `app-window-draws-its-title-bar` (scope
  `app-window`, decision 0028, Oxygen 15f501f) has the window draw its own title bar, the
  frame joined to it, with minimise, maximise or restore, and close at its end in Windows'
  own glyphs. The drawn bar keeps all that Windows' title bar gives: dragging,
  double-click to maximise or restore, Snap layouts when the pointer rests on maximise,
  the system menu (Alt+Space), and resizing at the edges. The owner's words: «موافق على
  الاثنين» (oxygen#5 issuecomment-7491561757, 2026-12-07; #234). The window session builds
  these behaviours with the visible window (W-S6 part 1, #306); the shell's H1 binds the
  result to Excel (#303). Supabase governs the words
  Xadd-in puts on them, what each icon means, and that an icon is paired with text.
- **Native WinForms controls are the base, customised, never rebuilt** (D16, the owner's
  native-first rule): Windows draws each one's border, states, focus, scrollbar and
  drop-down, and Xadd-in sets its font everywhere and its colours from tokens wherever the
  control exposes them. So tabs are a native `TabControl`, a table is a `DataGridView`, and
  a pane's button stays a `Button` with `FlatStyle.System`. Xadd-in draws only the parts
  the source rule lists as its own, the dialog family and its `FluentButton` among them,
  and D16's one shared field shell; Supabase governs those in full. Any other control
  Xadd-in would draw is an exception the owner approves with its reason, and is then listed
  here. **Approved for the mbi.platform window** (W-S5, #181 issuecomment-7741202976,
  2026-12-15):
  - **the loading skeleton** in a page (C), in place of a progress bar: «هيكل رمادي
    (Supabase)», because it is Supabase's base (`ds/components/skeleton.mdx@86c813ec:3`). The
    same skeleton covers the editable grid (W-S7) while its table is read from Excel, with the
    column headers kept: «نعم، نفس الهيكل (مُوصى به)» (#147 issuecomment-7748702806). A list in
    the side pane (D), such as Issues, waits under it too (#1438's Q6 A, issuecomment-7981943020,
    the coordinator's ruling);
  - **the Issues tab's rows** (`FindingsList`, #1438, 2026-12-23): each issue in full, its words
    wrapped, over its place and, where known, what happens if it stands, with its sign at the start and a
    chevron at the end. The whole row is the press. No native list wraps rows of different
    heights beside a sign. A `DataGridView` keeps the selection, scrolling, keyboard and UI
    Automation; only the drawing is the window's. «موافق على الأربعة» (Q1 with Q5 A and D10 A,
    issuecomment-7982205608). The tab itself shows its name alone, with no count (Q2 A);
  - **the switch** in Settings (F3), 36 × 20, Clay's #257DE0 when on: «مفتاح مرسوم أزرق
    (مُوصى به)», because Windows has no native switch. It keeps Space and UI Automation's
    Toggle pattern. In Mint it is Supabase's brand600 #097C4F when on, in both modes, since
    Supabase's own green fails 3:1 on Mint light: «Use the darker green» (D2, #961
    issuecomment-7884984977; the page is `docs/window/pages/2026-12-20-ws6-p5-d2-switch-green/`);
  - **the count sign** at a sidebar row's end (B1b): «علامة في نهاية الصف (مُوصى به)»,
    because Supabase's `SidebarMenuBadge` and Fluent's `InfoBadge` agree;
  - **the open section's pill** in Settings (F2), drawn through `TreeView`'s `OwnerDrawText`:
    Claude's grey pill with the section's name in Semibold, focus as a ring in the theme's
    focus colour, and Highlight and HighlightText on the open row in a contrast theme:
    «الموصى به في السبعة» (#961 issuecomment-7868595598, answer 4), because Clay follows
    Claude and Windows' own selection does not look like it;
  - **B1b's rows, whole** (#1027, 2026-12-20): drawn through `TreeView`'s `OwnerDrawAll`
    as B1a's places are, the fill across the row and the fold chevron at its end,
    because the owner found Windows' highlight on a selected row «سى جدا» and the tree
    unlike the places above it. Selection, focus, folding, the keyboard and UI Automation
    stay the native tree's; only the drawing is the window's.
  - **the grid's surface** (#1698, 2026-12-23): a `DataGridView` still draws it, through its own
    styles and borders. It takes concept v26's look, which the owner asked for («شكل جداول الادخال فى
    اللوحة سئ جدا اريد تقديمه كاولوية»): Segoe UI 13 px, rows of 34 px, lines between rows only, and a
    flat header band in 12 px Semibold. The colours are the pack's Oxygen roles, never v26's hex
    («اللالوان حسب mint ام clay ويتاخدوا من oxygen», #1698 issuecomment-7980693728; the roles are in
    issuecomment-7980782972). Each table stands in a card our code draws round the grid: a 1 px edge, corners
    of 12, ending at its last row, 14 px in from the page's sides (v26.html:53; #1644 -7968946962). A
    contrast theme keeps Windows' own colours and lines, and draws no card.
  - **the grid's selection** (#1887, 2026-12-23), which ends D16's Windows highlight in every theme but a
    contrast one: «الالوان، الازرار لا تتبع theme». The current cell takes a 2 px ring in Oxygen's `ring` and no fill, as
    Supabase rings its grid's cell (`grid.css@86c813ec:42-45`); a range takes one ring round it and a soft fill, as Excel
    draws one. A finding takes its kind's own sign. The current row's one mark is the bar at its first cell.
- **What the platform imposes, and is therefore a translation rather than a departure:**
  Supabase's OKLCH colours become sRGB, the only colour space GDI+ draws in; motion is only
  what a WinForms timer can draw; corners are rounded only where a control is owner-drawn.
  Any other change, such as an accent, a typeface, or an overlay or toast left out, is a
  departure.
- **The type is a departure the owner approved** (D9 of the draft reference, 2026-11-30, a
  study-backed proposal): Segoe UI for Supabase's sans and Segoe UI Semibold for its
  headings, Consolas for its mono, its weights 450 and 500 drawn as 400 and 600, and all
  WinForms text drawn through `TextRenderer`. WinForms does not impose it: its default font
  is Microsoft Sans Serif, and `DialogTheme.cs` chooses Segoe UI in code. It is re-opened
  when the pin moves. Not on record — whether it waits for its row in Oxygen's record of
  departures, as section 2 has a surface wait, or holds on the owner's approval until those
  files land; every WinForms surface uses it.

## 4. Sizes, themes, data, states and checks

**Sizes.**

- **The mbi.platform window:** its minimum size and a typical working size, each at 100 %,
  150 % and 200 % display scale. The floor is the minimum size at 200 %. The minimum size
  is 600 × 400, which the owner approved on 2026-12-09 (muhammadbayoumi/oxygen#5,
  issuecomment-7550606294); `platform/mbi.window.core/WindowSizes.cs` holds it. Not on
  record — which Windows text-size settings the window follows; the shell's design
  proposes them, and the owner confirms them with its mock-up.
- **Dialogs:** the size their content takes, at the same three scales.
- **The ribbon:** Excel's window at its usual size and at the widths where Office collapses
  Xadd-in's groups, at 100 % and 150 %. Those widths depend on what the tab holds, so a
  study that changes a tab measures them again with `tools/ribbon/sweep-fold-widths.ps1`;
  its header says how to run it and what it can't find. RateX's widths follow this list.
- **Sheets:** the screen at 100 % zoom, and each printed page as its page setup sets it.
- 150 % and 200 % need a display at that scale, real or virtual; a form scaled in code, or
  a stretched bitmap, is not a mock-up. On the owner's machine they come from the Virtual
  Display Driver, an install the owner makes (#172, answered 2026-12-09); until it is
  installed, only a scale the owner's own monitors are set to can be drawn.

**RateX's widths**, measured by #180 on 2026-12-12 with that script, in a public build's
layout (the Console group hidden), on main at `1787aba` with #180's mock at `4069a53`, where
the Module toggle has no image yet, on a display 1,920 px wide. Each is the first width, in
physical px, at which the group has folded; at 150 % the logical width follows in brackets.
A width is the script's W: Excel draws 8 px less at 150 % and 2 px less at 100 %, the rest
being the window's edges.

| The group that folds | 150 %, no Module toggle | 150 %, the toggle | 100 %, no toggle | 100 %, the toggle |
|---|---|---|---|---|
| mbiX add-in | 1,800 (1,200) | 1,875 (1,250) | 1,198 | 1,249 |
| Hydrocarbon and Energy Hub | 1,678 (1,119) | 1,755 (1,170) | 1,121 | 1,171 |
| Resources and Procurement | 1,618 (1,079) | 1,695 (1,130) | 1,078 | 1,128 |
| Region | 1,478 (985) | 1,553 (1,035) | 985 | 1,035 |
| Profile; the toggle goes into its popup | 1,320 (880) | 1,397 (931) | 883 | 933 |
| The whole ribbon hides | 435 (290) | 435 (290) | below 400, not reached | below 400, not reached |

At 100 %, in the few px before each of the first two folds (from 1,203 and from 1,125
without the toggle, from 1,253 and from 1,177 with it), Office narrows the spacing and cuts
the label "Hydrocarbon and Energy Hub" to "Hydrocarbon and Energy H…": a cut label, a state
of its own. At 150 % the sweep found none. Excel maximized keeps every group open at both
scales, at 150 % by about 35 logical px with the toggle. In a development build's layout,
with the Console group shown and the toggle on, at
150 % (#180's stage 4, 2026-12-10, main at `bf5ca4c` with the mock at `48ff76d`), "mbiX
add-in" is folded even with Excel maximized; Hydrocarbon and Energy Hub folds at 1,843 px,
Resources and Procurement at 1,783, Region at 1,643 and Profile at 1,485, and at 1,289
Office clips RateX behind a scroll button (found with `-Margin` below 100). Not on record —
the width at which Office clips the public layout (at 150 %, between Profile's fold and
437 px; at 100 %, between Profile's fold and 400 px: the sweep's `-Margin` left the scroll
button out); RateX's widths once the toggle
has its image, which moves its steps (#180); the Module tab's at 100 % (at 150 % its
StationX group never folds, and the whole ribbon hides at 435: #180's stage 4); and the
"mbi" tab's.

**Themes.** Xadd-in follows Office's theme (Oxygen `decisions/0012`). Every Office choice
counts: Colorful, White, Dark Gray, Black, and "Use system setting" with Windows in light
mode and in dark mode. So does each Windows contrast theme. How Supabase's light and dark
map onto Office's choices is Oxygen's to define, in its packs. Not on record — until those
packs land.

**Real data.** StationX: the two sample bridges the owner sent, typed into StationX as
sample projects. They are test examples only, never a layout to copy. Other surfaces:
Xadd-in's own tables as the sync delivers them. Always the product's own strings. The
interface is English, left to right; data and messages can carry Arabic, right to left,
and the dialog family already draws an Arabic case.

**States this platform adds to the skill's list:**

- the window moved to a display at another scale while it is open;
- Excel busy, or in cell-edit mode, refusing a call;
- Protected View, a read-only workbook, and the workbook closed or switched while a window
  is open;
- Office's theme changed while a window is open;
- a module switched off remotely while its window is open;
- the first run, before setup has finished;
- offline, inside the licence's grace period and after it;
- Office in a right-to-left display language, such as Arabic: no study has drawn it yet
  (#180's review 3; #321);
- the keyboard walked through every kind of cell or control a table or form holds (takes input, read-only, derived,
  page-filled, an action such as the ×): what Tab, Shift+Tab, Enter and the arrows do on each, and where a key typed
  next lands. W-S7 chose Tab as "Excel's" without walking it, and Tab stopped on the × and on From and To, losing typed
  values (#1357 fault c; #1377; mbi-skills#217).

**Checks this project adds to the critical review:**

- **Native-first:** a control Xadd-in draws itself where a native one exists is a must
  fix, unless section 3 lists it or the owner has approved it, with its reason, in the
  surface's study. A native control that takes Supabase's font and colours through what it
  exposes is the base, not a finding.
- **Excel's thread:** every control, and every write to Excel, happens on Excel's thread
  (rules 1 and 9 of the conventions file).
- **The controls the review profile lists** apply to every surface's code as well.

## 5. The writing guide

Supabase's copywriting guide at the pin,
`apps/design-system/content/docs/copywriting.mdx@86c813ec`. How Xadd-in applies it is set
out in Xadd-in's source rule and in the draft reference's words part,
`drafts/design-reference/parts/reference-05-patterns-words.md` in Oxygen. They cover the
words on native surfaces, ribbon labels, errors and loading labels, and the cases where
Microsoft's ribbon guidance disagrees.

## 6. Where a study is recorded

In this repository's issues. A surface's study is one issue titled
`Study: design of <surface>`, for example `Study: design of the StationX window`.
`Study:` is the prefix the mbi-record profile gives an open problem that needs
investigating; "design of" marks a surface's study among the others. Where the work
belongs to a plan, the issue is in that plan's milestone ("StationX phase 1" is the
first). The reference sheet, the images, the review's result and the owner's answer are
posted on it as they come. A session finds a surface's study by searching titles for the
phrase `Study: design of` and the surface's name, in every state; a `Study:` issue without
that phrase is not a surface's study. A closed study stays closed: a later change to the
surface opens a new study that links to the old one.

## 7. Gap sources for this platform

**The gap rule is the owner's.** Where Supabase is silent, the part is borrowed from the
best open-source reference for it, and the borrow is recorded with its source, its licence
and the reason it was chosen. A part may be borrowed, not only its vocabulary (Xadd-in's
source rule, its section on gap sources).

**The official guidance this platform adds:** Microsoft's guidance for Windows desktop
applications (high DPI, keyboard, UI Automation and accessibility, Windows Forms); Office's
ribbon and add-in guidance; and WCAG 2.2, whose AA level every Oxygen pack meets.

**The gaps already named**, each with the sources it is studied against, are in the source
rule's gap table and in the draft register in Oxygen. A new gap row goes to Oxygen's
`sources/gaps.json`, as section 2 says.
