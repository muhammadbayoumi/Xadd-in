# W-S6 part 1, stage 4: the mock-up and its reference sheet (2026-12-16)

The mbi window's root that shares the width, A (the top row), E (the status line) and the drawn frame, drawn
through the gallery from the permanent code in `platform/mbi.platform/Window/`. Branch
`claude/ws6-p1-stage4-mock` never merges. The study record is #306. This page holds stage 5 rounds 1 and 2's fixes,
the owner's answers to questions 8, 13 and 15 (#306 -7796198447), all three the recommended option, and question 16
settled by the owner's source rule (#306 -7800605080, -7800817477), round 3's fixes (the ninth owner), and round 4's
two fixes and its check's fix (the eleventh owner). Captured on the fix commit (capture 9, 2026-12-17).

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
| 01 | normal | every part, with markers 1-15 (below). The table numbers the 1040 picture: at 700 or less B starts closed, so at 600 marker 13 is C1 and 14 the window |
| 02 | more open | ⋯ More's menu, listing `PageOpener.MorePlaces`: «Recognize again» |
| 03 | waiting for Excel | E1 «Waiting for Excel» with E1.1 Retry |
| 04 | BBS written | E2's Calculate item after its action ran: «RebarX BBS written» (the owner, question 8) |
| 05 | a main action | A2.2 «Write schedule», Supabase's primary Button from the pack: brand-400 (light) or brand-500 (dark), its words in brand-fill-foreground (the owner, question 15); ⋯ More holds Check the inputs and Export the schedule (6e3's shape; its menu is drawn open only in sheet 02, RebarX's shape). 6e3's shape has no E2 Calculate, so sheets 05 and 22-26 draw none |
| 06 | close under the pointer | A3's Close on its destructive backplate |
| 07 | inactive | another window active: only the title and A3's glyphs change, to tertiary-foreground (Windows' own title bar) |
| 08 | keyboard focus | A1.2 with the focus ring, 2 DIP in `ring`, inset at offset 0 (#149 -7800403240) |
| 09 | no further actions | the Inputs page: no ⋯ More. Back is active: the window came to Inputs from the Bar schedule |
| 10 | activity panel open | A2.4 on; D5 (part 4's) as an empty column, 320 wide. At 600 the toggle shows on but D5 stays hidden: D5 shows only from 1040 (`WindowSizes.ActivityPanelShownFrom`), so C keeps its width |
| 11 | sidebar collapsed | 1040 only: A1.2 pressed, B hides, A1 narrows to its buttons, C takes the width. At 600 B starts closed (sheet 01), and A1.2 opens it over the page (sheet 20) |
| 12 | maximised | the client starts under the frame Windows pushes off the monitor; A3 shows Restore (E923) |
| 13 | loading | E1 «Loading» |
| 14 | running | E1 «Running»: a run another place started (the line's own state), not Calculate's. Calculate stays active, and a press asks the product, whose CanRun decides (for RebarX #684). Sheet 27 is Calculate's own run |
| 15 | more item not available | ⋯ More open, «Recognize again» disabled, in `tertiary-foreground` (round 3 must 3, #691; UI Automation still reports it disabled); its reason falls back to «Not available yet» |
| 16 | more closed by Escape | the menu closed from the keyboard: focus back on ⋯ More, with its ring |
| 17 | no issues | E2 «No issues», in no tone: it warns of nothing (Supabase `apps/studio/components/interfaces/ProjectHome/AdvisorSection.tsx@86c813ec:59-61`; settles #647) |
| 18 | 1 issue | E2 «1 issue», the singular, from the same source (`AdvisorSection.tsx@86c813ec:59-61`) |
| 19 | theme changed while open | opened in the other pack, then switched: every part redrawn in the new one |
| 20 | sidebar over the page | 600 wide: B opens over the page, not beside it (WidthShare, at 700 or less). It closes by A1.2 again, or when the window widens past 700 and B moves beside the page (`WidthShare.cs:65-66`). **How it closes is settled by source, not asked:** below its breakpoint Supabase's sidebar is a Sheet (`packages/ui/src/components/shadcn/ui/sidebar.tsx@86c813ec:187-203`, a Radix dialog), which closes on Escape and on a press outside, keeps focus inside, and draws an overlay `bg-alternative/90 backdrop-blur-xs` (`sheet.tsx@86c813ec:51-53`) with B in `bg-sidebar`. Stage 7 builds B over the page as that Sheet; this sheet shows only where B sits (B's content is part 2's), not the overlay. B covers E1's start; E1 is a polite live region, so «Waiting for Excel» is still announced, and E1.1 Retry is reached once B closes |
| 21 | toggle on, another under the pointer | the Activity toggle on and the sidebar toggle under the pointer, both in `accent` (the owner, question 13); the on one keeps its 1-px edge (both sizes) |
| 22 | main action under the pointer | A2.2's fill at 0.9 over the background, Fluent's AccentButton (question 16, settled by source): light #DC8466, dark #C76F52 |
| 23 | main action pressed | the fill at 0.8 in light (#E09177, Fluent); in dark it stays at 0.9 (#C76F52), the session's own, until stage 6 |
| 24 | pressed, Fluent's 0.8 in dark | dark only, for stage 6: Fluent's own pressed fill, #B5674D, words 4.40:1, under AA, so it cannot ship (Oxygen decision 0008). Fluent's pressed also dims the words (`AccentButtonForegroundPressed` = `TextOnAccentFillColorSecondaryBrush`, `Button_themeresources.xaml@32788e80db68:11`); the mock takes only the fill and keeps `brand-fill-foreground` |
| 25 | main action not available | A2.2 at half opacity, as Supabase's disabled Button (`Button.tsx@86c813ec:108`, `opacity-50`) |
| 26 | main action keyboard focus | A2.2 draws the 2-DIP ring itself (`MainButton`) |
| 27 | calculate while it runs | E1 «Running»; Calculate's place is CannotActNow while its own run lasts (`platform/mbi.window.core/ButtonSlot.cs:366`), so a press does nothing; its words take `tertiary-foreground`, the pack's inactive colour (round 3 must 3, #691). D5 would show the run with Cancel (#262) from 1040; D5 is part 4's and is not drawn, and below 1040 Cancel has no place yet (#692, open) |

## Reference sheet: markers of sheet 01 (1040 × 640)

Classes as #181's map uses them: S Supabase at the pin, T kept native by the profile's rule, M a mandate row, R a
rule, the owner's ruling or Claude's measured structure (the owner's order, oxygen#5 -7483463136), G a gap with a
named source, N none yet. Round 1's class fixes are marked ✱.

| Marker | Element | Reference | Class |
|---|---|---|---|
| 1 | A1.1 Menu (`menu`), inactive: G7 not decided | #181 map row A1 Menu; button table #267 (A1.1 not decided); a button whose use is not decided still shows in its place, inactive (oxygen#5 -7492255666) | R |
| 2 | A1.2 Sidebar toggle (`panel-left`), «Collapse sidebar» / «Expand sidebar» | `SidebarTrigger` `apps/design-system/content/docs/components/sidebar.mdx@86c813ec:1057-1061`; words `apps/studio/components/layouts/Tabs/CollapseButton.tsx@86c813ec:20-51` | S ✱ |
| 3-4 | A1.3 Back, A1.4 Forward (`chevron-left`, `chevron-right`), inactive at the first page (`NavigationButtons`) | Claude's structure, oxygen#5 -7483463136 (#234) | R |
| 5 | A2.1 the page's title «Bar schedule», Segoe UI Semibold 12 px | #181 map A2 title; D9 type; 12 px = `text-xs` (`packages/ui/src/lib/constants.ts@86c813ec:47`) | R |
| — | A2.2 the main action: left out for RebarX (#526); sheet 05 draws it from the pack: `bg-brand-400 dark:bg-brand-500`, `border-brand-500/75 dark:border-brand/30`, its words in `brand-fill-foreground` (not Supabase's `text-foreground`, 2.96:1 on Clay's brand-500). Under the pointer and pressed: Fluent's AccentButton, the fill at 0.9 and 0.8 (sheets 22-24). Inactive at half opacity; its own focus ring. In a contrast theme a native `Button`, FlatStyle.System | rest: `packages/ui/src/components/Button/Button.tsx@86c813ec:30-37` (primary); the owner, question 15 (#306 -7796198447); hover and pressed: Clay takes Claude's value and Claude publishes none, so Fluent's (`microsoft-ui-xaml@32788e80db68` `Button_themeresources.xaml:5-11`, `Common_themeresources_any.xaml:128-130,338-340`; #306 -7800817477). It leaves the profile's native rule D16 for this one control, so it becomes a mandate row in Oxygen's gap and mandate PR (oxygen #115). Its own issue, the native Button staying light in dark, is #646 | M (pending) |
| 6 | A2.5 ⋯ More (`ellipsis`), its menu a native `ToolStripDropDown` in popover | the owner, #526 -7750097586 | R |
| 7 | A2.3 Share (`upload`), inactive: not decided | #181 map A2 (the owner's structure); shown inactive until decided (oxygen#5 -7492255666); a native `ToolStripButton` (profile §3). Supabase's `LayoutHeader` holds no share control, so round 1's citation is withdrawn | R |
| 8 | A2.4 Activity toggle (`list`); on while D5 is open, filled in `accent` with a 1-px `border-control-hover` edge | #181 map A2 (the owner's structure); the on fill is Supabase's toggle, `data-[state=on]:bg-accent` (`packages/ui/src/components/shadcn/ui/toggle.tsx@86c813ec:10`), the owner's answer to question 13. **The edge is our own composition:** toggle.tsx sets only the fill, and accent against the background is 1.10 (light) and 1.18 (dark), so the edge (4.16 and 4.56) is the one 3:1 cue that the toggle is on (WCAG 1.4.11) | R, S; edge: ours |
| 9 | A3: Minimize, Maximize/Restore, Close, 46 wide each; glyphs E921, E922, E923, E8BB at 10 px; full-height backplate under the pointer, Close's in `destructive` | [TB]; 46: Claude's, measured (oxygen#5 -7483940503, Claude 18.35363.2, 150 %, 2026-12-07), and Windows' own caption measured in Settings (Windows 11 26300, 150 %, 2026-12-16: 69 px apart, glyphs 15 px); rule 0028. Close's fill, `destructive` with `destructive-foreground`, is recorded under G-A3, not cited to Supabase: its danger Button is `bg-destructive-300 dark:bg-destructive-400` with `text-foreground` (`Button.tsx@86c813ec:80-86`), a button, not a caption | G (G-A3) |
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
| icons 16, stroke 1.5 | `LucideIcons` | Lucide `^0.436.0`, the range Supabase declares (`packages/ui/package.json@86c813ec:28`), drawn from 0.436.0; stroke 1.5: `CollapseButton.tsx@86c813ec:37-48` | S |
| icon tones: `tertiary-foreground` at rest, `muted-foreground` under the pointer, `foreground` when on, half opacity when inactive | `WindowRenderer` | `CollapseButton.tsx@86c813ec:37-48` (`text-foreground-lighter`, `hover:text-foreground-light`); `compat.css@86c813ec:16-17` (foreground-light = muted, foreground-lighter = tertiary); `toggle.tsx@86c813ec:10`; `Button.tsx@86c813ec:108` (`opacity-50`) | S |
| focus ring 2 DIP in `ring`, inset, offset 0 | `WindowRenderer.DrawFocus`, `MainButton` | one shared ring on keyboard focus only (`apps/design-system/content/docs/accessibility.mdx@86c813ec:28,75-78`); 2 DIP at offset 0 as the canvas settled it (#149 -7800403240) | S |

The earlier typed values 2 (gap), 4 (title), 6 (after the main action), +24 (main action) and 12 (status line ends)
are gone: they had no source. `HTTOP` = 12 is Windows' hit-test code, not a size.

**Colour roles.** `background` fills; `foreground` for words and for an icon that is on; `muted-foreground` for E's words;
`tertiary-foreground` for inactive words (also in ⋯ More's menu and E2, never Windows' GrayText) and for icons at rest; `muted-foreground` for icons under the pointer; `accent` over the background under the pointer (Supabase's text Button,
`Button.tsx@86c813ec:73-77`); pressed and on in `accent` too (Supabase's toggle, the owner's answer to question 13),
so a caption button pressed shows the same fill as under the pointer; A2.2 in the pack's brand roles (question 15), with Fluent's 0.9 and 0.8 fills under the pointer and pressed (question 16); `popover` for the menu; `border` for the lines;
`destructive` for Close under the pointer; `warning` for the warning tone. In a contrast theme, hover, press and on
fill with `Highlight` and both the words and the icons take `HighlightText` (should 18).

**Contrast** (`python -I contrast.py` reads the pinned `OxygenTokens.g.cs`; nothing typed. Words are judged at 4.5,
icons and the focus ring at 3; the rest is labelled unused, inactive or decorative):

| Pair | Light | Dark | Needs |
|---|---|---|---|
| foreground on background | 17.50 | 14.39 | 4.5 |
| foreground on hover, pressed or on (accent) | 15.88 | 12.20 | 4.5 |
| muted-foreground on background (E) | 10.34 | 8.31 | 4.5 |
| warning on background («3 issues») | 8.40 | 6.36 | 4.5 |
| tertiary-foreground on background (inactive words) | 4.58 | 5.38 | 4.5 |
| foreground on popover / its hover | 18.43 / 16.75 | 12.55 / 10.49 | 4.5 |
| destructive-foreground on destructive (Close) | 9.16 | 7.45 | 4.5 |
| brand-fill-foreground on A2.2 at rest (brand-400 / brand-500) | 5.90 | 5.90 | 4.5 |
| brand-fill-foreground on A2.2 under the pointer (0.9, Fluent) | 6.61 | 5.11 | 4.5 |
| brand-fill-foreground on A2.2 pressed (light 0.8; dark 0.9 until stage 6) | 7.45 | 5.11 | 4.5 |
| brand-fill-foreground on Fluent's pressed 0.8 in dark (stage 6 question) | — | **4.40** | 4.5, fails |
| icons at rest, tertiary-foreground on background (token) | 4.58 | 5.38 | 3 |
| icons at rest **as drawn**, each straight stroke's weakest cross-section, 96-192 DPI (`LucideIconsTests`) | ≥ 3, `list` 4.58 at 150 % | ≥ 3, `list` 5.38 at 150 % | 3 |
| the chevrons (diagonal strokes), specified: tertiary-foreground on background | 4.58 | 5.38 | 3, passes: **#695 settled** |
| the chevrons as drawn, 96-144 DPI (`LucideIcons`) and sheet 09's Back at 150 % | 2.36-2.92 (Back 2.92) | 2.97-3.68 (Back 3.68) | not the measure: #695 -7803894212 |
| inactive words, tertiary-foreground on popover (⋯ More's menu) and on background (E2 Calculate while it runs) | 4.82 / 4.58 | 4.69 / 5.38 | inactive (exempt); both pass 4.5 |
| icons under the pointer, muted-foreground on accent | 9.39 | 7.04 | 3 |
| ring over background (focus ring) | 6.75 | 7.81 | 3 |
| border-control-hover against on (a toggle that is on) | 4.16 | 4.56 | 3 |
| icons inactive, tertiary at 0.5 | 1.95 | 2.41 | inactive (1.4.11 exempts) |
| A2.2's fill against the background (its words name it) | 2.96 | 4.86 | no edge needed |
| the lines and the edge against the background | 1.35 | 1.48 | decorative |

**Keyboard and screen readers.** Tab moves A1, then A2, then the page (`TopRow.cs:99-100`); arrows move within a
strip. E1 and E2's items are polite live regions (`StatusLine.cs:52-54,175`): a change is said without moving the
focus. A is a toolbar, A3 a title bar, B, D and D5 panes, C the client.

**A long title.** At 600 with A2.2 the title has about 4 px to spare. The rule the build follows: the title ends in
an ellipsis and keeps its whole words as its accessible name and tooltip (stage 7).

**Sheet 05's markers** follow the order on screen: A2.2 is 6, and More, Share, Activity, A3, «Ready» and «3 issues» move up one, to 7-12. The window has no marker there. Sheets 22-27 carry no markers: each shows one control's state, named in the table.

**Icons as drawn (round 3 must 2, #690).** Lucide's straight strokes sit on whole units, which land on pixel edges, so GDI+ split a 1-px stroke into two half-alpha rows: `list` measured 1.94:1 in light. Round 3 shifted the whole icon by one amount; round 4 found that this splits strokes at 125 % (SHOULD-1): a Lucide coordinate that is an odd multiple of 3 lands on a pixel centre there (3 × 20/24 = 2.5), so panel-left's outline, upload's sides and rotate-cw's corner fell to 1.95:1 in light (2.41 in dark), measured with GDI+. `LucideIcons` now snaps each straight horizontal or vertical segment's own across coordinate, round(c − s) + s, where s is half a pixel when the stroke's nearest whole width is odd and none when even; a curve meeting a moved end moves its control point with it. `tests/Platform.Tests/Window/LucideIconsTests.cs` measures every icon's darkest drawn pixel and, separately, each straight stroke's weakest cross-section along its length, at 96-192 DPI in both packs, with panel-left and upload at 125 % as named cases: every stroke reaches 3:1. The fix round's check found that this first per-segment rule snapped `list`'s dots (`line 3 6 3.01 6`, shorter than a hundredth of a pixel) on both axes, so they became zero-length and GDI+ drew nothing at 96-144 DPI. A dot is now a figure of its own: its centre goes on the grid on both axes and it is drawn as the disc its round caps make (one whole pixel at 1 px, where a circle covers only π/4 of it). A third test draws each element alone and needs 3:1 from it, diagonal-only elements excepted (#695). At 150 %, `list`'s dots read 2.22:1 in round 3 and now 4.58 / 5.38; ⋯'s circles, no longer shifted, read 3.46 / 4.27. Under round 3's rule rotate-cw also fell under 3:1 at 100 % (2.36 / 2.97). Diagonal strokes cannot be snapped, and the chevrons measure 2.36-2.92:1 as drawn in light (sheet 09's Back 2.92 at 150 %). **#695 is settled by source** (#695 -7803894212): WCAG 2.2's Understanding 1.4.11 measures the colour the control is specified in, not anti-aliased pixels, so the chevrons keep CollapseButton's tone and 1.5 stroke at 4.58 / 5.38:1. It is not a stage-6 question; the skipped chevron test names this settlement.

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
- **Calculate during Loading and Waiting:** the product's CanRun decides; RebarX's must be false while Excel is not
  ready (filed for R4).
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
  (question 15); its hover and pressed are Fluent's (question 16, settled by source).
- **The issue count read «1 issues» at 1** (#647). Settled by Supabase's words: «No issues», «1 issue», «N issues».
- **The gallery shows windows on the user's screen** (#648).
- **A's chevrons fall under 3:1 as drawn** (#695), found while fixing #690: settled by source (#695 -7803894212),
  they pass on their specified colour, 4.58 / 5.38:1; the skill's wording conflict is mbi-skills#182.
- **Cancel below 1040** (#692): open; stage 7 settles it by source or brings it to the owner.
- **A2.2 in the profile's §3 list of approved drawn controls** (round 2): goes with A2.2's mandate row in Oxygen's #115.
