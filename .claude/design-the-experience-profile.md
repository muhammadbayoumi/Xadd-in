# Design profile — Xadd-in

The project's half of the `design-the-experience` skill. The skill is the same file in
every project and carries the stages, the three reasons for a departure, the states and
the review. This carries what it cannot know, and nothing else.

## 1. The design system and its pin

**Supabase's design system, at commit `86c813ec03e340ffbe4aeb97cd0c5bee7a0ead94`**: the
owner's choice for Xadd-in, and the same pin ScrapeX uses.

- **Oxygen holds the pin** (`muhammadbayoumi/oxygen`). Its `systems/supabase/system.json`
  records the commit, and `systems/supabase/NOTICE.txt` is the licence notice that travels
  with Supabase's values. Xadd-in holds no pin of its own: every product shares every
  value, with no difference between them (Oxygen `decisions/0009`). The basis moves only
  when the owner re-pins it in Oxygen.
- **Which Oxygen.** Xadd-in does not pin an Oxygen release yet; v0.1.0, whose C# output it
  will consume, is not out. Until it pins one, the pin is read from Oxygen's `main`; from
  then on, from the release Xadd-in pins.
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
  `system.json`, not ScrapeX's notice; Supabase is checked out with Oxygen's
  `upstream-checkout`, not ScrapeX's tool; and no Supabase value that fails WCAG ships,
  where the draft lists such values as shipping (`decisions/0008`).
- **The record of departures is Oxygen's, not Xadd-in's**, because a departure holds for
  every product.
  - **Mandate rows** go to Oxygen's mandates file, which arrives with its contract (v0.1,
    step 3). Not on record — until that file exists, no mandate can be recorded, and a
    surface that needs one waits for it.
  - **Gap rows** go to Oxygen's gap register, `sources/gaps.json`, which arrives with the
    registers (v0.1, step 3). The source a gap borrows from also gets its row in
    `sources/register.json`, which records every outside source and its licence. Not on
    record — until `gaps.json` exists, no gap row can be recorded, and a surface that needs
    one waits for it. Gaps studied before Oxygen existed are listed in the draft register,
    `drafts/design-reference/parts/reference-10-register.md` in Oxygen.
  - **A row lands** through an Oxygen pull request that links the Xadd-in pull request
    needing it (Oxygen's `CONTRIBUTING.md`). The owner merges it before that one.
  - **Where an outside source states a rule imprecisely, the exact limit is Oxygen's**,
    never Xadd-in's alone (Oxygen `decisions/0008`), and it holds for every product
    (`decisions/0009`). The study proposes it and puts it to the owner, with pictures where
    it is visual. It is recorded as an Oxygen `decisions/` file, which a session drafts and
    he merges.
  - Every pack meets WCAG 2.2 AA with no departure from it; a value that fails is replaced
    only by a mandate the owner picks from pictures (Oxygen `decisions/0008`).
- **Barred:** the interface of any other product. The module window's layout follows a
  pattern the owner described from another product's desktop application; that product's
  name and look govern nothing. The concept pages drawn in HTML are approximations and
  govern nothing either.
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
| **The Excel ribbon** | Xadd-in's tabs, groups, controls and menus, drawn by Office from the Ribbon Designer and the data-driven menus | Excel running the development build. The states a control can take are in `docs/RibbonButtonStates.md`. Not on record — how each state is reached in the development build; the first ribbon study writes it here. |
| **WinForms surfaces** | the mbi.platform window and the module sections it hosts (StationX first); the dialog family; the Log Viewer; the task-pane views (the task pane's own frame is Excel's) | **The gallery, `mbi.gallery.exe`: the owner's choice (#142).** It lives in this repository, `tools/gallery/mbi.gallery.csproj` (#173), and builds with `dotnet build tools/gallery/mbi.gallery.csproj -c Release`, x64 by default and x86 with `-p:Platform=x86`. It opens the shipped parts on .NET Framework 4.8, in a process whose manifest declares what `EXCEL.EXE` declares. Every state is a named scenario (`tools/gallery/Scenario.cs`: surface, state, sizes, open, settle, markers), built through the surface's public API with the project's sample data and the product's own strings (the dialogs' buzz switch, set by reflection, is the one exception today: #199), and listed once in `tools/gallery/ScenarioCatalog.cs`; a surface's study adds its scenarios before its first picture. With no argument the gallery opens a picker of every scenario. `mbi.gallery.exe --capture <folder>` opens each scenario over a neutral backdrop and copies it from the screen, so the frame, the shadow and any open menu, list, tooltip or dialog are in the picture. It saves a PNG per scenario with numbered markers, the marker sheet `markers.md`, and `capture.json`, which records the Windows build, the DPI awareness, each monitor's scale and each picture's result; it exits 0 only when every picture was taken settled. The same scenarios run as tests in CI (`tests/Gallery.Tests`, at 100 %). Today it holds the dialog family's eight scenarios, one per case of `DialogHelper.RunVisualTest()`, in the light theme. Not built yet, beside SH-6 (#144): the theme selector, text snapshots, layout invariants, contrast tests, the state guard, and `--check` for local runs at 150 % and 200 % (#142). What only Excel shows stays with Excel running the development build: keyboard handling on Excel's message loop, the window's owner (minimising, closing, switching workbooks), Office's theme as Office reports it, Office's "Optimize for compatibility" mode, and Excel busy. Not on record — how each state that only Excel shows is reached in the development build: these, and any of section 4's states the gallery cannot build; the first study that needs one writes it here. |
| **Sheets Xadd-in writes** | result sheets (StationX's Report and Points first) and the tables a module creates in the user's workbook | Excel running the development build. Excel draws a sheet; Xadd-in decides its content, its order, its formats and its page setup. Not on record — how each state is reached in the development build; the first study of a sheet writes it here. |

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
  focus cues of native controls, and the contrast themes. Supabase governs the words
  Xadd-in puts on them, what each icon means, and that an icon is paired with text.
- **Native WinForms controls are the base, customised, never rebuilt** (D16, the owner's
  native-first rule): Windows draws each one's border, states, focus, scrollbar and
  drop-down, and Xadd-in sets its font everywhere and its colours from tokens wherever the
  control exposes them. So tabs are a native `TabControl`, a table is a `DataGridView`, and
  a pane's button stays a `Button` with `FlatStyle.System`. Xadd-in draws only the parts
  the source rule lists as its own, the dialog family and its `FluentButton` among them,
  and D16's one shared field shell; Supabase governs those in full. Any other control
  Xadd-in would draw is an exception the owner approves with its reason, and is then listed
  here.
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
  Xadd-in's groups, at 100 % and 150 %. Not on record — those widths; the first ribbon
  study measures them.
- **Sheets:** the screen at 100 % zoom, and each printed page as its page setup sets it.
- 150 % and 200 % need a display at that scale, real or virtual; a form scaled in code, or
  a stretched bitmap, is not a mock-up. On the owner's machine they come from the Virtual
  Display Driver, an install the owner makes (#172, answered 2026-12-09); until it is
  installed, only a scale the owner's own monitors are set to can be drawn.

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
- offline, inside the licence's grace period and after it.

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
`Study:` is the prefix the record-it profile gives an open problem that needs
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
