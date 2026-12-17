# W-S6 part 1, stage 4: the mock-up and its reference sheet (2026-12-16)

The mbi window's root that shares the width, A (the top row), E (the status line) and the drawn frame, drawn
through the gallery from the permanent code in `platform/mbi.platform/Window/`. Branch
`claude/ws6-p1-stage4-mock` never merges. The study record is #306. This page holds stage 5 round 1's fixes and the
owner's answers to questions 8, 13 and 15 (#306 -7796198447), all three the recommended option.

- **Harness:** `mbi.gallery.exe --capture`, with the shipped `ShellWindow` and the host's Win32 seams linked in
  (`NativeShellWindowApi`, `NativeDpiApi`, and the new `NativeWindowFrameApi`). The window is made inside a
  Per Monitor v2 block, as `ShellHost` makes it (#545). Windows 11 26300, one display at 150 %
  (`captures/capture.json`).
- **No window on the owner's screen.** From round 1's fixes on, the capture runs on a Windows desktop of its own
  (`CreateDesktop`, then the gallery started there). That desktop cannot be read with BitBlt, so on this branch
  `Capture` composes the process's own windows with `PrintWindow(PW_RENDERFULLCONTENT)`, each cut to the frame it
  draws. The pictures therefore have **no window shadow**. Making this a supported gallery mode is #648.
- **Colours:** Oxygen v0.1.0 as pinned on main (#626, 9dbadaa), the Clay light and dark packs, through
  `WindowTheme.From(Pack)`. No literal colour in the window's code.
- **Data:** RebarX's window content as the record holds it. R4's shape follows the owner's #526 answers: A2.2 is
  left out, «Recognize again» sits in ⋯ More, and Calculate is in E2. The «a main action» state is main's 6e3
  shape (#506), with Write schedule in A2.2. **RebarX does not run in the window yet (R4)**, so no E2 sentence is
  product output: «3 issues» is 6e3's test's words (`RebarXFirstVersionTests.cs:68-71`), «Calculate · inputs
  changed» is the owner's #526 answer as recorded, and «RebarX BBS written» is the owner's answer to question 8
  (#306 -7796198447), which replaces #526's «RebarX BBS written …».
- **Sizes:** the window's minimum, 600 × 400, and a typical working size, 1040 × 640, each the client area in logical
  pixels, and maximised. Each sheet puts light and dark side by side.

## The sheets (`sheets/`)

| # | State | What it shows |
|---|---|---|
| 01 | normal | every part, with markers 1-15 (below) |
| 02 | more open | ⋯ More's menu, listing `PageOpener.MorePlaces`: «Recognize again» |
| 03 | waiting for Excel | E1 «Waiting for Excel» with E1.1 Retry |
| 04 | BBS written | E2's Calculate item after its action ran: «RebarX BBS written» (the owner, question 8) |
| 05 | a main action | A2.2 «Write schedule», Supabase's primary Button from the pack: brand-400 (light) or brand-500 (dark), its words in brand-fill-foreground (the owner, question 15); ⋯ More holds Check the inputs and Export the schedule |
| 06 | close under the pointer | A3's Close on its destructive backplate |
| 07 | inactive | another window active: the title and A3's glyphs in tertiary-foreground |
| 08 | keyboard focus | A1.2 with the 2-px focus ring |
| 09 | no further actions | the Inputs page: no ⋯ More |
| 10 | activity panel open | A2.4 on; D5 (part 4's) as an empty column, 320 wide |
| 11 | sidebar collapsed | A1.2 pressed: B hides, A1 narrows to its buttons, C takes the width |
| 12 | maximised | the client starts under the frame Windows pushes off the monitor; A3 shows Restore (E923) |
| 13 | loading | E1 «Loading» |
| 14 | running | E1 «Running» |
| 15 | more item not available | ⋯ More open, «Recognize again» disabled; its reason falls back to «Not available yet» |
| 16 | more closed by Escape | the menu closed from the keyboard: focus back on ⋯ More, with its ring |
| 17 | 0 issues | E2 «0 issues», the record's words (#647) |
| 18 | 1 issue | E2 «1 issues», the record's words (#647) |
| 19 | theme changed while open | opened in the other pack, then switched: every part redrawn in the new one |
| 20 | sidebar over the page | 600 wide: B opens over the page, not beside it (WidthShare, at 700 or less) |
| 21 | toggle on, another under the pointer | the Activity toggle on and the sidebar toggle under the pointer, both in `accent` (the owner, question 13); the on one keeps its 1-px edge |
| 22 | main action under the pointer | A2.2's hover fill: brand/80 (light), brand/85 (dark; question 16) |
| 23 | question 16, option 2 | dark only: Supabase's own hover, brand/50, with the words turned to `foreground` |

## Reference sheet: markers of sheet 01 (1040 × 640)

Classes as #181's map uses them: S Supabase at the pin, T kept native by the profile's rule, M a mandate row, R a
rule, the owner's ruling or Claude's measured structure (the owner's order, oxygen#5 -7483463136), G a gap with a
named source, N none yet. Round 1's class fixes are marked ✱.

| Marker | Element | Reference | Class |
|---|---|---|---|
| 1 | A1.1 Menu (`menu`), inactive: G7 not decided | #181 map row A1 Menu; button table #267 (A1.1 not decided) | R |
| 2 | A1.2 Sidebar toggle (`panel-left`), «Collapse sidebar» / «Expand sidebar» | `SidebarTrigger` `apps/design-system/content/docs/components/sidebar.mdx@86c813ec:1057-1061`; words `apps/studio/components/layouts/Tabs/CollapseButton.tsx@86c813ec:20-51` | S ✱ |
| 3-4 | A1.3 Back, A1.4 Forward (`chevron-left`, `chevron-right`), inactive at the first page (`NavigationButtons`) | Claude's structure, oxygen#5 -7483463136 (#234) | R |
| 5 | A2.1 the page's title «Bar schedule», Segoe UI Semibold 12 px | #181 map A2 title; D9 type; 12 px = `text-xs` (`packages/ui/src/lib/constants.ts@86c813ec:47`) | R |
| — | A2.2 the main action: left out for RebarX (#526); sheet 05 draws it from the pack: `bg-brand-400 dark:bg-brand-500`, `border-brand-500/75 dark:border-brand/30`, its words in `brand-fill-foreground` (not Supabase's `text-foreground`, 2.96:1 on Clay's brand-500); under the pointer brand/80, and brand/85 in dark (question 16); in a contrast theme a native `Button`, FlatStyle.System | `packages/ui/src/components/Button/Button.tsx@86c813ec:30-37` (primary); the owner, question 15 (#306 -7796198447); it leaves the profile's native rule D16 for this one control, so it is a mandate row in Oxygen's gap and mandate PR (#646) | M |
| 6 | A2.5 ⋯ More (`ellipsis`), its menu a native `ToolStripDropDown` in popover | the owner, #526 -7750097586 | R |
| 7 | A2.3 Share (`upload`), inactive: not decided | native `ToolStripButton` (profile §3); `apps/studio/components/layouts/Navigation/LayoutHeader/LayoutHeader.tsx@86c813ec:247-257` | T ✱ |
| 8 | A2.4 Activity toggle (`list`); on while D5 is open, filled in `accent` with a 1-px `border-control-hover` edge | #181 map A2 (the owner's structure); the on fill is Supabase's toggle, `data-[state=on]:bg-accent` (`packages/ui/src/components/shadcn/ui/toggle.tsx@86c813ec:10`), the owner's answer to question 13 | R, S |
| 9 | A3: Minimize, Maximize/Restore, Close, 46 wide each; glyphs E921, E922, E923, E8BB at 10 px; full-height backplate under the pointer, Close's in `destructive` | [TB]; 46: Claude's, measured (oxygen#5 -7483940503, Claude 18.35363.2, 150 %, 2026-12-07), and Windows' own caption measured in Settings (Windows 11 26300, 150 %, 2026-12-16: 69 px apart, glyphs 15 px); rule 0028; `destructive` = Supabase's danger role (`Button.tsx@86c813ec:80-86`) | G (G-A3) |
| 10 | E1 «Ready»; «Waiting for Excel» with E1.1 Retry (`rotate-cw`) | words: the approved parts page E1 (oxygen drafts/mbi-window/parts; `LineMessage.cs:39`); [SB] | R ✱ (words), G (G-E1, Retry) |
| 11 | E2 «3 issues», `warning` tone, opens the Issues tab | 6e3 (#506, `RebarXFirstVersionTests.cs:61-71`); the footer `apps/studio/components/grid/components/footer/Footer.tsx@86c813ec:29-44` | R ✱ |
| 12 | E2 Calculate, an item with an action: «Calculate · inputs changed», then «RebarX BBS written» | the owner, #526 -7750097586; the second words: the owner's answer to question 8 (#306 -7796198447) | R |
| 13 | B, the sidebar's column, 320 wide (owed value 1), empty in part 1 | `WidthShare`, `WindowSizes` (oxygen#5 -7550606294; #281); #181 owed value 1 | R |
| 14 | C1, the page, with E under C only, 40 high | `apps/studio/components/ui/GridFooter.tsx@86c813ec:4-16`; #181 map E | S |
| 15 | The window: the drawn caption, the side and bottom resize borders kept, `HTCAPTION` over A's empty space, `HTMAXBUTTON` over maximise, a top resize band; the edge `DWMWA_BORDER_COLOR` = `border` over `background` (Clay dark #41413E, light #D9D8D5), Windows 11 only | [TB] "Bar" (drag, double-click, system menu); [SNAP]; rule 0028; the owner, #306 -7769626550 Q3 | G (G-A), R |

**Sources named above.**
- **[TB]** Microsoft, "Title bar", https://learn.microsoft.com/en-us/windows/apps/design/basics/titlebar-design
  (updated 2026-07-14): the caption glyphs E921, E922, E923 and E8BB; full-bleed backplates; empty space draggable;
  double-click maximises and restores; right-click shows the system menu. It states no width or glyph size, so those
  are measured.
- **[SB]** Microsoft, "Status Bars" (Windows UX guidelines), https://learn.microsoft.com/en-us/windows/win32/uxguide/ctrl-status-bars
  (updated 2025-06-09; written for Windows 7): status text in sentence fragments without ending punctuation; an
  interactive area gives direct access to related commands; not a secondary toolbar.
- **[SNAP]** Microsoft, "Support snap layouts for desktop apps on Windows 11".

**Values** (should 14 reopened stage 3: each value now has a source; none is left N).

| Value | Where | Source | Class |
|---|---|---|---|
| top row 45 (44 + its line) | `WindowSizes.TopRowHeight` | Claude measured: top bar 44 with a 1 line (oxygen#5 -7483940503) | R |
| icon buttons 28 square, 32 apart (gap 4) | `TopRow.ItemSize`, `ItemGap` | Claude measured: 28 × 28, spaced 32 (oxygen#5 -7483940503) | R |
| A's start 16, end 12, 12 before the title | `TopRow.StartPad`, `EndPad`, `TitleGap` | `pl-4`, `pr-3`, `ml-3`: `LayoutHeader.tsx@86c813ec:118,210` | S |
| main action: 26 high, 10 each side, 8 after it | `TopRow.MainHeight`, `MainPad`, `MainGap` | tiny Button `h-[26px]`, `px-2.5`: `packages/ui/src/lib/constants.ts@86c813ec:54,61`; `gap-x-2`: `LayoutHeader.tsx@86c813ec:227` | S |
| status line 40, 8 each side | `WindowSizes.StatusLineHeight`, `StatusLine.EdgePad` | `h-10 px-2`: `GridFooter.tsx@86c813ec:9` | S |
| status items 26 high, 8 apart | `StatusLine.ItemHeight`, `ItemGap` | tiny Button `h-[26px]`: `constants.ts@86c813ec:61`; `gap-x-2`: `Footer.tsx@86c813ec:33` | S |
| words 12 px | `TopRow`, `StatusLine` | `text-xs`: `constants.ts@86c813ec:47`; Segoe UI is the profile's face (D9) | S, T |
| caption buttons 46, glyphs 10 | `CaptionButtons` | measured, Claude and Windows' own (marker 9) | G (G-A3) |
| icons 16 | `LucideIcons` | Lucide 0.436.0 as Supabase pins it (`packages/ui/package.json@86c813ec:28`) | S |
| focus ring 2 px in `ring` | `WindowRenderer.DrawFocus` | one shared ring on keyboard focus only (`apps/design-system/content/docs/accessibility.mdx@86c813ec:28,75-78`) | S |

The earlier typed values 2 (gap), 4 (title), 6 (after the main action), +24 (main action) and 12 (status line ends)
are gone: they had no source. `HTTOP` = 12 is Windows' hit-test code, not a size.

**Colour roles.** `background` fills; `foreground` for words and icons; `muted-foreground` for E's words;
`tertiary-foreground` for inactive; `accent` over the background under the pointer (Supabase's text Button,
`Button.tsx@86c813ec:73-77`); pressed and on in `accent` too (Supabase's toggle, the owner's answer to question 13),
so a caption button pressed shows the same fill as under the pointer; A2.2 in the pack's brand roles (question 15); `popover` for the menu; `border` for the lines;
`destructive` for Close under the pointer; `warning` for the warning tone. In a contrast theme, hover, press and on
fill with `Highlight` and both the words and the icons take `HighlightText` (should 18).

**Contrast** (`python -I contrast.py` reads the pinned `OxygenTokens.g.cs`; nothing typed, should 22):

| Pair | Light | Dark |
|---|---|---|
| foreground on background | 17.50 | 14.39 |
| foreground on hover, pressed or on (accent) | 15.88 | 12.20 |
| muted-foreground on background (E) | 10.34 | 8.31 |
| warning on background («3 issues») | 8.40 | 6.36 |
| tertiary-foreground on background (inactive) | 4.58 | 5.38 |
| foreground on popover / its hover | 18.43 / 16.75 | 12.55 / 10.49 |
| destructive-foreground on destructive (Close) | 9.16 | 7.45 |
| ring over background (focus ring) | 6.75 | 7.81 |
| border-control-hover against on (a toggle that is on) | 4.16 | 4.56 |
| brand-fill-foreground on A2.2's fill (brand-400 / brand-500) | 5.90 | 5.90 |
| brand-fill-foreground on A2.2 under the pointer (brand/80 / brand/85) | 7.45 | 4.74 |
| brand-fill-foreground on Supabase's dark hover, brand/50 (not used) | — | 2.73 |
| foreground on brand/50 (question 16, option 2) | — | 6.42 |
| A2.2's fill against the background (its words name it; WCAG 1.4.11 asks no edge) | 2.96 | 4.86 |
| the lines and the edge against the background (decorative) | 1.35 | 1.48 |

## Not drawn, and why

- **E2.1, the look, theme and direction:** their words are not decided. They are asked with part 6's pickers.
- **A1.5, the mode switch:** per product and not decided. RebarX has none.
- **An E2 item in the error tone:** no product or record item has it yet, so drawing one would invent a sentence.
- **The longest title:** the record's longest page title is «Bar schedule», which every sheet draws. No longer
  real title exists yet.
- **A contrast theme:** drawing one means switching Windows on the owner's machine. It is reached by hand, as the
  profile's table says. Its hover colours are fixed in code (should 18).
- **Windows 10:** this machine runs Windows 11 only. On Windows 10 the edge colour is not set, and the glyphs come
  from Segoe MDL2 Assets.
- **100 % and 200 %:** this machine has one display, at 150 %. The Virtual Display Driver is not installed (#172).
- **The maximise button's hover and press, and `WM_NCACTIVATE`:** these wait on #619.
- **Tooltips:** a scripted capture opens none. Each button's words are its `ToolTipText` and accessible name,
  read from the code (`WindowWords`).

## Merge order (must 11)

Part 1's PR merges **only after #619**. Until #619 lets the frame see the non-client mouse messages, the hit test
answers `HTMAXBUTTON` over maximise and nothing handles the press there: maximise would not work. Stage 7 also waits
on Oxygen's gap and mandate PR.

## Found while drawing

- **The minimum counts the invisible resize borders** (#645). The mock-up sizes the client. Stage 7 settles it.
- **Guard G13:** the frame's Windows calls go through a new seam, `IWindowFrameApi`, implemented in
  `mbiXaddin/PlatformBridge/NativeWindowFrameApi.cs`.
- **The main action's native `Button` stays light in the dark pack** (#646). The owner chose to draw it from the pack
  (question 15); its dark hover is question 16.
- **The issue count reads «1 issues» at 1** (#647).
- **The gallery shows windows on the user's screen** (#648).
