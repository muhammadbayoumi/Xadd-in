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
  carried into Oxygen on the owner's ruling (Oxygen `decisions/0016`), and it stands until
  Oxygen's contract replaces it. Where it names ScrapeX's notice as the home of the pin,
  Oxygen's `system.json` is that home now.
- **The record of departures is Oxygen's, not Xadd-in's**, because a departure holds for
  every product.
  - **Mandate rows** go to Oxygen's mandates file, which arrives with its contract (v0.1,
    step 3). Not on record — until that file exists, no mandate can be recorded, and a
    surface that needs one waits for it.
  - **Gap rows** go to Oxygen's `sources/register.json`, which records every outside
    source, its licence as read, where it was read and what it governs. Gaps studied
    before Oxygen existed are listed in the draft register,
    `drafts/design-reference/parts/reference-10-register.md` in Oxygen.
  - Where an outside source's rule is vague, Xadd-in sets an exact limit of its own and
    records it beside the gap row (the owner's rule).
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
| **WinForms surfaces** | the mbi.platform window and the module sections it hosts (StationX first); the dialog family; the Log Viewer; the task-pane views (the task pane's own frame is Excel's) | **The gallery: the owner's choice, not built yet.** It comes first, as its own change the owner approves; until it lands no WinForms mock-up is drawn, and this row then names it in full. As studied, it is `mbi.gallery.exe`, built in the solution. It opens the shipped parts on .NET Framework 4.8, in a process that declares Excel's DPI awareness. Every state is a named scenario, built through the module's public API with the project's sample data and the product's own strings. A capture mode copies each scenario from the screen over a neutral backdrop, so the frame, the shadow and any open menu, list, tooltip or dialog are in the picture, with numbered markers and a marker sheet. The same scenarios run as tests in CI. What only Excel shows stays with Excel running the development build: keyboard handling on Excel's message loop, the window's owner (minimising, closing, switching workbooks), Office's theme as Office reports it, Office's "Optimize for compatibility" mode, and Excel busy. Not on record — where the gallery lives: in this repository, or in its own once mbi.platform serves more than one product. |
| **Sheets Xadd-in writes** | result sheets (StationX's Report and Points first) and the tables a module creates in the user's workbook | Excel running the development build. Excel draws a sheet; Xadd-in decides its content, its order, its formats and its page setup. |

**Shared components and tokens.** Today the dialog family's authored files are the shared
WinForms parts: `mbiXaddin/Infrastructure/UI/DialogTheme.cs` (its colours and fonts), and
`FluentButton.cs`, `FluentDialog.cs` and `ModernDialog.cs` beside it. The shell's
components join them when mbi.platform lands. Tokens come from Oxygen's generated C#, at
the release Xadd-in pins; until then, `DialogTheme.cs` is the only place a WinForms surface
takes a colour or a font from.

**The native boundary** is drawn in Xadd-in's source rule (section 2), which governs. In
short:

- **Native, and kept native:** the ribbon's rendering, layout, sizing, KeyTips and
  ScreenTips, and its images (16 and 32 px, from `imageMso` or embedded resources); Excel's
  own dialogs, sheets and task-pane frame; Windows' window frame, the focus cues of native
  controls, and the contrast themes. Supabase governs the words Xadd-in puts on them.
- **WinForms controls are the base, customised to Supabase's values, never redrawn as
  Supabase's components** (the owner's native-first rule): a button is `FluentButton`,
  tabs are a themed `TabControl`, a table is a themed `DataGridView`, a dialog is the
  `ModernDialog` family.
- **What the platform imposes, and is therefore a translation rather than a departure:**
  Supabase's OKLCH colours become sRGB, the only colour space GDI+ draws in; the system
  font, Segoe UI, replaces Supabase's web fonts, because native controls take it (the owner
  confirmed it); motion is only what a WinForms timer can draw; corners are rounded only
  where a control is owner-drawn. Any other change, such as an accent, a typeface, or an
  overlay or toast left out, is a departure.

## 4. Sizes, themes, data, states and checks

**Sizes.**

- **The mbi.platform window:** its minimum size and a typical working size, each at 100 %,
  150 % and 200 % display scale. The floor is the minimum size at 200 %. Not on record —
  the minimum size, and which Windows text-size settings the window follows; the shell's
  design proposes them, and the owner confirms them with its mock-up.
- **Dialogs:** the size their content takes, at the same three scales.
- **The ribbon:** Excel's window at its usual size and at the widths where Office collapses
  Xadd-in's groups, at 100 % and 150 %. Not on record — those widths; the first ribbon
  study measures them.
- **Sheets:** the screen at 100 % zoom, and each printed page as its page setup sets it.
- 150 % and 200 % need a display at that scale, real or virtual; a form scaled in code, or
  a stretched bitmap, is not a mock-up. Not on record — which display gives those scales on
  the owner's machine: a virtual display driver, a high-DPI laptop, or a monitor's scale
  changed by hand.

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

- **Native-first:** a native control redrawn to look like a Supabase component is a must
  fix, unless a gap row records why.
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

In this repository's issues. A plan is a milestone, for example "StationX phase 1". A
surface's study is one issue in that plan's milestone, titled `Study: <surface>`. The
reference sheet, the images, the review's result and the owner's answer are posted on it
as they come. A session finds a surface's study by searching issue titles for `Study:` and
the surface's name, in every state. A closed study stays closed: a later change to the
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
`sources/register.json`.
