# W-S6 part 1, stage 4: the mock-up and its reference sheet (2026-12-16)

The mbi window's root that shares the width, A (the top row), E (the status line) and the drawn frame, drawn
through the gallery from the permanent code in `platform/mbi.platform/Window/`. Branch
`claude/ws6-p1-stage4-mock` never merges. The study record is #306.

- **Harness:** `mbi.gallery.exe --capture`, with the shipped `ShellWindow` and the host's Win32 seams linked in
  (`NativeShellWindowApi`, `NativeDpiApi`, and the new `NativeWindowFrameApi`). The window is made inside a
  Per Monitor v2 block, as `ShellHost` makes it (#545). Windows 11 26300, one display at 150 %
  (`captures/capture.json`).
- **Colours:** Oxygen v0.1.0 as pinned on main (#626, 9dbadaa), the Clay light and dark packs, through
  `WindowTheme.From(Pack)`. No literal colour in the window's code.
- **Data:** RebarX's window content as the record holds it. R4's shape follows the owner's #526 answers: A2.2 is
  left out, «Recognize again» sits in ⋯ More, and Calculate is in E2. The «a main action» state is main's 6e3
  shape (#506), with Write schedule in A2.2.
- **Sizes:** the window's minimum, 600 × 400, and a typical working size, 1040 × 640, each the client area in logical
  pixels, and maximised. Each sheet puts light and dark side by side.

## The sheets (`sheets/`)

| # | State | What it shows |
|---|---|---|
| 01 | normal | every part, with markers 1-15 (below) |
| 02 | more open | ⋯ More's menu, listing `PageOpener.MorePlaces`: «Recognize again» |
| 03 | waiting for Excel | E1 «Waiting for Excel» with E1.1 Retry |
| 04 | BBS written | E2's Calculate item after its action ran: «RebarX BBS written …» (#526) |
| 05 | a main action | A2.2 «Write schedule» (a native `Button`, FlatStyle.System); ⋯ More holds Check the inputs and Export the schedule |
| 06 | close under the pointer | A3's Close on its destructive backplate |
| 07 | inactive | another window active: the title and A3's glyphs in tertiary-foreground |
| 08 | activity panel open | A2.4 pressed; D5 (part 4's) as an empty column, 320 wide |
| 09 | sidebar collapsed | A1.2 pressed: B hides, A1 narrows to its buttons, C takes the width |
| 10 | maximised | the client starts under the frame Windows pushes off the monitor; A3 shows Restore (E923) |

## Reference sheet: markers of sheet 01 (1040 × 640)

Classes as #181's map uses them: S Supabase, T native by the profile's rule, R a rule or the owner's ruling, G a gap
with a named source, N none yet.

| Marker | Element | Reference | Class |
|---|---|---|---|
| 1 | A1.1 Menu (`menu`), inactive: G7 not decided | #181 map row A1 Menu; button table #267 (A1.1 not decided) | R |
| 2 | A1.2 Sidebar toggle (`panel-left`), «Collapse sidebar» / «Expand sidebar» | `SidebarTrigger` `ds/components/sidebar.mdx@86c813ec:1057-1061`; words `studio/components/layouts/Tabs/CollapseButton.tsx@86c813ec:20-51`; `ToolStripButton` | T |
| 3-4 | A1.3 Back, A1.4 Forward (`chevron-left`, `chevron-right`), inactive at the first page (`NavigationButtons`) | #234 (Claude's structure) | R |
| 5 | A2.1 the page's title «Bar schedule», in Segoe UI Semibold, with `chevron-down` (G1, its menu, is part 5: not pressable in part 1) | #181 map A2 title; D9 type | R |
| — | A2.2 the main action: left out for RebarX (#526); sheet 05 draws it as `Button` FlatStyle.System | `ds/components/button.mdx@86c813ec:127-128`; #181 map | S |
| 6 | A2.5 ⋯ More (`ellipsis`), its menu a native `ToolStripDropDown` in popover | the owner, #526 -7750097586; overflow menu `button.mdx@86c813ec:124-128` | R |
| 7 | A2.3 Share (`upload`), inactive: not decided | #181 map A2; `LayoutHeader.tsx@86c813ec:247-257` | T |
| 8 | A2.4 Activity toggle (`list`); pressed fill while D5 is open | #181 map A2 | T |
| 9 | A3: Minimize, Maximize/Restore, Close, 46 wide each; E921, E922, E923, E8BB; full-height backplate under the pointer, Close's in `destructive` | [TBD] titlebar-design; Claude's 46 (#234); rule 0028 | G (G-A3) |
| 10 | E1 «Ready»; «Waiting for Excel» with E1.1 Retry (`rotate-cw`) | parts page E1 (oxygen drafts/mbi-window/parts); #181 map E1 | G ([SB]) |
| 11 | E2 «3 issues», `warning` tone, opens the Issues tab | `Footer.tsx@86c813ec:29-44`; 6e3 (#506) | S |
| 12 | E2 Calculate, an item with an action: «Calculate · inputs changed», then «RebarX BBS written …» | the owner, #526 | R |
| 13 | B, the sidebar's column, 320 wide (owed value 1), empty in part 1 | `WidthShare`, `WindowSizes` (oxygen#5 -7550606294; #281); #181 owed value 1 | R |
| 14 | C1, the page, with E under C only, 40 high | `GridFooter.tsx@86c813ec:4-16`; #181 map E | S |
| 15 | The window: the drawn caption, the side and bottom resize borders kept, `HTCAPTION` over A's empty space, `HTMAXBUTTON` over maximise, a top resize band; the edge `DWMWA_BORDER_COLOR` = `border` over `background` (Clay dark #41413E, light #D9D8D5), Windows 11 only | rule 0028; [TBD]; "Support snap layouts for desktop apps on Windows 11"; the owner, -7769626550 Q3 | G (G-A), R |

**Values.**
- The top row is 45 high and the status line 40 (`WindowSizes`). Buttons are 28 square.
- Icons are 16 logical px: Lucide 0.436.0's SVG, as Supabase pins it (`packages/ui/package.json@86c813ec:28`), drawn
  with GDI+ at the window's DPI by `LucideIcons`.
- Words are Segoe UI 12 px, and the title is Semibold (D9).
- Colour roles: `background` fills; `foreground` for words and icons; `foreground-muted` for E's words;
  `tertiary-foreground` for inactive; `accent` over the background on hover; `tertiary` for pressed and on;
  `popover` for the menu; `border` for the lines; `destructive` for Close under the pointer; `warning` for the
  warning tone.

**Contrast** (computed from the pinned tokens, `contrast.py`):

| Pair | Light | Dark |
|---|---|---|
| foreground on background | 17.50 | 14.39 |
| foreground on hover / pressed | 15.88 / 15.03 | 12.20 / 10.33 |
| foreground-muted on background (E) | 10.34 | 8.31 |
| warning on background («3 issues») | 8.40 | 6.36 |
| tertiary-foreground on background (inactive) | 4.58 | 5.38 |
| foreground on popover / its hover | 18.43 / 16.75 | 12.55 / 10.49 |
| destructive-foreground on destructive (Close) | 9.16 | 7.45 |
| the lines and the edge against the background | 1.35 | 1.48 |

## Not drawn, and why

- **E2.1, the look, theme and direction:** their words are not decided. They are asked with part 6's pickers
  (buttons.md: "Text for now … asked with part 6").
- **A1.5, the mode switch:** per product and not decided. RebarX has none.
- **A contrast theme:** `WindowTheme.Contrast()` takes Windows' `SystemColors`. Drawing one means switching
  Windows to a contrast theme on the owner's machine, which this session does not do. It is reached by hand, as
  the profile's table says.
- **100 % and 200 %:** this machine has one display, at 150 %. The Virtual Display Driver is not installed (#172).
- **The maximise button's hover and press, and `WM_NCACTIVATE`:** these wait on #619. Until then the inactive
  state is read from the Form's `Activated` and `Deactivate` events.
- **Tooltips:** a scripted capture opens none. Each button's words are its `ToolTipText` and accessible name,
  read from the code (`WindowWords`).

## Found while drawing

- **The minimum counts the invisible resize borders.** `ShellWindow`'s `MinimumPixels` is the window rectangle
  (600 × 400 logical). With the drawn frame, the client is that size less the side and bottom borders, about 16
  logical px narrower. The mock-up sizes the client. Stage 7 settles which one the minimum means (the shell lane).
- **Guard G13:** platform code runs no native code, so the frame's Windows calls go through a new seam,
  `IWindowFrameApi`, implemented in `mbiXaddin/PlatformBridge/NativeWindowFrameApi.cs`.
- **The main action's native `Button` stays light in the dark pack** (D16 keeps it native; sheet 05).
