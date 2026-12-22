**W-S5, stage 2: the reference map, 2026-12-15.** Every piece of parts A to G, with Supabase at `86c813ec` beside Fluent/WinUI, the native WinForms control proposed, and its class. Built by a reviewer subagent from the parts data in oxygen drafts (`drafts/mbi-window/parts/`), read-only. 52 rows: S 15, T 24, R 9, G 3, N 1. Stage 3 (the gaps and the departures) follows in the next comment.

<details><summary>The map</summary>

# mbi window, stage 2: the reference map

Read only. Pieces and buttons from Oxygen `drafts/mbi-window/parts/build_parts_page.py`
(PARTS lines 23-55, BUTTONS 58-139, ROLES 143-208) and `buttons.md` beside it (80 buttons).
There is no `buttons-list/list.md`; the list is `parts/buttons.md`. Supabase checked out at
`86c813ec03e340ffbe4aeb97cd0c5bee7a0ead94` with `python -I tools/oxygen.py upstream-checkout supabase`;
files outside the sparse checkout were read with `git show HEAD:<path>`. Microsoft pages fetched
2026-12-15; "updated" is the date each page shows.

**Classes.** S = Supabase covers it and the piece is laid out or composed by Supabase's rule.
T = Supabase or Fluent covers it, but the profile's native rule (§3, D16: native WinForms controls,
customised, never rebuilt) decides the control, so Windows draws it. R = a project rule decides
(#234: the owner's decision to copy Claude desktop's structure; or an Oxygen decision). G = gap with a
named outside source. N = silent and no source yet.
**Agree?** compares Supabase with Fluent/WinUI only; "—" where one of them is silent.

Microsoft keys: [NV] https://learn.microsoft.com/en-us/windows/apps/develop/ui/controls/navigationview (updated 2026-10-02) ·
[SV] https://learn.microsoft.com/en-us/windows/apps/develop/ui/controls/split-view (2026-12-08) ·
[TABV] https://learn.microsoft.com/en-us/windows/apps/develop/ui/controls/tab-view (2026-08-27) ·
[TBD] https://learn.microsoft.com/en-us/windows/apps/design/basics/titlebar-design (2026-07-14) ·
[MENU] https://learn.microsoft.com/en-us/windows/apps/develop/ui/controls/menus-and-context-menus (2026-10-14) ·
[INFOBAR] https://learn.microsoft.com/en-us/windows/apps/develop/ui/controls/infobar (2026-06-25) ·
[PROG] https://learn.microsoft.com/en-us/windows/apps/develop/ui/controls/progress-controls (2026-07-09) ·
[KA] https://learn.microsoft.com/en-us/windows/apps/develop/input/keyboard-accelerators (2026-08-28) ·
[SET] https://learn.microsoft.com/en-us/windows/apps/design/app-settings/guidelines-for-app-settings (2026-06-25) ·
[TOG] https://learn.microsoft.com/en-us/windows/apps/develop/ui/controls/toggles (2026-09-21) ·
[SEL] https://learn.microsoft.com/en-us/windows/apps/develop/ui/controls/selector-bar (2026-06-25) ·
[TXT] https://learn.microsoft.com/en-us/windows/apps/develop/input/text-scaling (2026-06-25) ·
[F-NAV] https://fluent2.microsoft.design/components/web/react/core/nav/usage ·
[F-DRW] https://fluent2.microsoft.design/components/web/react/core/drawer/usage.
Carried from the parts page's COMPARE_SOURCES (not re-fetched today): [CB] command-bar, [IB] info-badge,
[TT] tooltips, [CONF] Windows 7 mess-confirm, [SB] Windows 7 ctrl-status-bars, [PB] Windows 7 progress-bars,
[PW] Windows 7 win-property-win, [F-TAB] Fluent tablist, [F-MENU] Fluent menu, [F-TOAST] Fluent toast;
their URLs are in `build_parts_page.py:295-319`.

Supabase paths are shortened: `ds/` = `apps/design-system/content/docs/`, `studio/` = `apps/studio/`,
`ui/` = `packages/ui/src/components/`. Every citation is `@86c813ec`.

## A. Title bar

| Piece | What it is | Supabase | Fluent / WinUI, with value | WinForms proposed | Class | Agree? |
|---|---|---|---|---|---|---|
| A | The top strip, 44 high, drags the window | Studio's header is 48: `studio/components/layouts/Navigation/LayoutHeader/LayoutHeader.tsx@86c813ec:104` (`h-11 md:h-12`), `studio/styles/globals.css@86c813ec:159` (`--header-height: 3rem`). A web page: no drag | Standard title bar 32; 48 when it holds search or a person picture; empty space drags, double-click maximises, right-click opens the system menu [TBD] | Owner-drawn client area under a borderless or DWM-extended frame (WM_NCHITTEST → HTCAPTION). The profile keeps Windows' frame native (§3), so this is a departure | G ([TBD]); height 44 rests on #234 | yes: both give 48 for a bar holding account/search; both differ from #234's 44 |
| A1 | Sidebar toggle | `SidebarTrigger`: `ds/components/sidebar.mdx@86c813ec:1057-1061`; Studio's tooltip "Collapse/Expand sidebar": `studio/components/layouts/Tabs/CollapseButton.tsx@86c813ec:20-51` | Menu button toggles the pane [NV]; Fluent 2 tooltip "Expand navigation"/"Collapse navigation" [F-NAV] | `ToolStripButton` (image only) on a `ToolStrip` with the system renderer; `Button` FlatStyle.System draws no image | T | yes |
| A1 | Back, Forward | silent (Studio has no history buttons) | Back only: back button left of the title, 16 from the edge [TBD][NV]; forward not described | `ToolStripButton` ×2 | R (#234) | — |
| A1 | Menu (opens G7) | silent: Menubar is a persistent bar, not a button (`ds/components/menubar.mdx@86c813ec:3`) | Title-bar icon opens the system menu [TBD]; MenuBar for File/Edit/View [MENU] | `ToolStripDropDownButton` or `ToolStripButton` showing a `ContextMenuStrip` | R (#234) | — |
| A1 | Mode switch (two choices, one on) | Toggle Group: `ds/components/toggle-group.mdx@86c813ec:3`; Studio's `TwoOptionToggle`: `studio/components/grid/components/footer/Footer.tsx@86c813ec:34-41` | SelectorBar: switch between a few views, one selected, icon and text [SEL] | Two `ToolStripButton`s, `CheckOnClick`, kept exclusive in code | T | yes |
| A2 | Page title whose chevron opens G1 | Only a different meaning: a chevron by a name switches project (`studio/components/layouts/Navigation/NavigationBar/ProjectBranchSelectorTrigger.tsx@86c813ec:54`); a dropdown inside a breadcrumb (`ds/components/breadcrumb.mdx@86c813ec:102-104`) | silent | `ToolStripDropDownButton` (text + arrow) | R (#234) | — |
| A2 | The page's one main action | One primary button; related but distinct actions go to an overflow menu: `ds/components/button.mdx@86c813ec:127-128`; actions where the user looks: `ds/ui-patterns/layout.mdx@86c813ec:37-47` | CommandBar shows as many commands as fit, the rest overflow [CB] | `Button` FlatStyle.System | S | no: one main action against as many as fit |
| A2 | Share, Activity panel toggle (icon buttons) | Header icon buttons: `LayoutHeader.tsx@86c813ec:247-257` (Advisor, Assistant, user) | Icon buttons need tooltips [TT]; AppBarButton [CB] | `ToolStripButton` (image only) | T | yes |
| A3 | Minimize, maximize/restore, close | silent (web) | Glyphs E921, E922, E923, E8BB; full-bleed backplates; rest/hover/pressed/inactive states [TBD]. Claude's 46 wide (#234) | Owner-drawn, because A is drawn (Windows draws them only on a native frame) | G ([TBD]) | — |

## B. Sidebar

| Piece | What it is | Supabase | Fluent / WinUI, with value | WinForms proposed | Class | Agree? |
|---|---|---|---|---|---|---|
| B | The sidebar: expanded, icons only, hidden | `collapsible` = offcanvas, icon, none: `ds/components/sidebar.mdx@86c813ec:501-520`; widths 13rem (208) and icons 3rem (48): `ui/shadcn/ui/sidebar.tsx@86c813ec:20-22` (the docs say 16rem, `sidebar.mdx@86c813ec:367-374`); Studio: Expanded, Collapsed, Expand on hover: `studio/components/interfaces/Sidebar.tsx@86c813ec:61-125`; a sheet under 768: `ui/hooks/use-mobile.tsx@86c813ec:3` | Left 320 / LeftCompact 48 / LeftMinimal, by width ≥1008 / 641-1007 / ≤640 [NV]; Fluent 2 web Nav 260, no icon rail, overlay at 640 [F-NAV] | `Panel` docked left, width set by layout code | S | no: 208 (code) or 256 (docs) against WinUI's 320 and Fluent 2's 260; icon rail in Supabase and WinUI, none in Fluent 2 |
| B1a | Top block (New, Search, Projects, Artifacts, Plugins) and More | `SidebarHeader` sticky top slot: `sidebar.mdx@86c813ec:543-560`; Studio puts Search in its header: `LayoutHeader.tsx@86c813ec:234-236` | Pane holds an AutoSuggestBox for app search [NV]; Fluent Nav has a slot for search or a primary button [F-NAV] | Vertical `ToolStrip` (image + text items); More = its overflow `ToolStripDropDownButton` | S | yes |
| B1b | Groups that fold, items with children | Collapsible `SidebarGroup`: `sidebar.mdx@86c813ec:702-742`; `SidebarMenuSub` 934-966; Studio's groups do not fold (`Sidebar.tsx@86c813ec:297-382`, separators) | `NavigationViewItemHeader` labels groups; nested items, two levels ideal [NV]; Fluent categories fold like accordions [F-NAV] | `TreeView` (native expand glyph, keyboard, focus) | T | yes |
| B1b | End-of-row sign (count, warning, merged mark) | `SidebarMenuBadge`: `sidebar.mdx@86c813ec:999-1021`; Badge used sparingly: `ds/components/badge.mdx@86c813ec:21-25` | InfoBadge for counts; never for critical errors [IB] | `TreeView` `DrawMode = OwnerDrawText` for the sign: an owner-draw exception the owner approves (§3) | S | yes (Fluent adds: no critical errors in a badge) |
| B2 | Account button: avatar, name · plan, chevron | Sidebar footer's example is a user menu: `sidebar.mdx@86c813ec:589-644`; Avatar: `ds/components/avatar.mdx@86c813ec:3`; Studio's is top right: `LayoutHeader.tsx@86c813ec:257` | Account in the pane footer (`PaneFooter`) [NV], or a person picture left of the caption buttons, bar 48 [TBD] | `ToolStripDropDownButton` (image + text + arrow) | T | yes |

## C. Main area

| Piece | What it is | Supabase | Fluent / WinUI, with value | WinForms proposed | Class | Agree? |
|---|---|---|---|---|---|---|
| C | The open section's page | PageContainer, header, sections; width small/default/full by content: `ds/ui-patterns/layout.mdx@86c813ec:6-31` | Content area shows one page at a time [NV] | `Panel` hosting the page's `UserControl` | S | yes |
| C1 | Banners (read-only file, Excel busy) | Admonition: `ds/fragments/admonition.mdx@86c813ec:3`; no toast for a blocking page state: `ds/components/sonner.mdx@86c813ec:61-74` | InfoBar: inline app-wide status, Error/Warning/Success/Default, closable, one action button; takes layout space [INFOBAR] | `Panel` + `Label` + `Button` FlatStyle.System (native parts, Supabase colours) | S | yes |
| C1 | Tables | Data Grid for spreadsheet-like editing: `ds/ui-patterns/tables.mdx@86c813ec:28-32` | silent in the pages read (WinUI ships no DataGrid) | `DataGridView` (named by the profile) | T | — |
| C1 | Empty state | Initial and zero-result states, presentational vs informational: `ds/ui-patterns/empty-states.mdx@86c813ec:6-58` | silent in the pages read | `Panel` + `Label` + `Button` | S | — |
| C1 | Loading state | Skeleton: `ds/components/skeleton.mdx@86c813ec:3`; mind layout shift: `empty-states.mdx@86c813ec:35` | Indeterminate ProgressBar, non-blocking, at the top of a loading collection [PROG] | `ProgressBar` `Style = Marquee` | T | no: Supabase draws a skeleton, Fluent a bar |

## D. Side pane

| Piece | What it is | Supabase | Fluent / WinUI, with value | WinForms proposed | Class | Agree? |
|---|---|---|---|---|---|---|
| D | The side pane, full height, shown or closed | Sheets on the right: `ds/ui-patterns/modality.mdx@86c813ec:62-74`; nonmodal sheet, resize content with a panel: `ds/components/sheet.mdx@86c813ec:97-111`; Studio's right panel default 30 %, min 30, max 50: `studio/components/layouts/ProjectLayout/LayoutSidebar/index.tsx@86c813ec:22-64`; one at a time: `git show studio/state/sidebar-manager-state.tsx@86c813ec:85-107` | SplitView Inline, pane left or right, OpenPaneLength 320 [SV]; Fluent inline drawer for supplemental content [F-DRW] | `SplitContainer` (`FixedPanel = Panel2`) | S | no: Supabase sizes by percent and resizes; WinUI fixes 320 |
| D1 | Tabs (icon + label; open one raised) | Tabs: `ds/components/tabs.mdx@86c813ec:3`; Studio's editor tabs, icon + label + close: `studio/components/layouts/Tabs/SortableTab.tsx@86c813ec:95-135`, `Tabs.tsx@86c813ec:176-304` | TabView: icon + header, TabWidthMode Equal by default, close X by default, Ctrl+Tab, Ctrl+F4 [TABV]; Fluent TabList [F-TAB] | `TabControl` (named by the profile); the pill and the fade are not drawn | T | yes (both show a close X on each tab; D1 has none) |
| D1 | + Open a tab (opens G5) | Studio's + at the strip's end, 40 wide: `Tabs.tsx@86c813ec:284-297` | Add-tab (+) button, `AddTabButtonClick`; Ctrl+T [TABV] | `ToolStripButton` beside the tabs | T | yes |
| D1 | Chevron beside a tab | silent | silent | not proposed: what it opens is unknown | N | — |
| D1 | Move (opens G6) | silent | Tab tear-out to a new window, `CanTearOutTabs` [TABV] | `ToolStripDropDownButton` | R (#234) | — |
| D1 | Side pane toggle | Studio toggles its assistant panel, Mod+I: `git show studio/state/shortcuts/registry.ts@86c813ec:229-234` | One button opens and closes an inline drawer [F-DRW] | `ToolStripButton` (image only) | T | yes |
| D2 | Tab toolbar: tab title (+ chevron → G1), the tab's own 28×28 buttons | SheetHeader/SheetTitle, sections, footer: `sheet.mdx@86c813ec:15-27` | Drawer header: title, optional close, top-level quick actions [F-DRW] | `ToolStrip` (label/dropdown + image buttons) | S (the title's chevron: R, #234) | yes |
| D3 | Pane body | SheetSection: `sheet.mdx@86c813ec:25-27` | Drawer body [F-DRW] | `Panel` hosting the tab's `UserControl` | S | yes |
| D4 | Pane edge, dragged to resize | Resizable with handle: `ds/components/resizable.mdx@86c813ec:3, 92-94`; Studio `ResizableHandle withHandle`: `LayoutSidebar/index.tsx@86c813ec:48-54` | SplitView and NavigationView: fixed OpenPaneLength, no user resize in the pages read [SV][NV]; Fluent drawer page silent [F-DRW] | `SplitContainer`'s splitter (native, keyboard-movable) | T | no: Supabase drags, WinUI does not |
| D5 | Activity panel (running jobs, then what they made) | No such panel. Upload progress in a toast: `sonner.mdx@86c813ec:110-112`; Studio's operation-queue panel holds pending edits, Mod+.: `registry.ts@86c813ec:333-338` | Progress toasts for what the user started [F-TOAST]; notifications on the right [F-DRW] | `Panel` docked right under the top row | R (#234) | yes (both: toasts, not a docked panel) |
| D5 | A job's progress | Progress: `ds/components/progress.mdx@86c813ec:3` | Determinate ProgressBar for known duration, non-blocking; text beside it [PROG] | `ProgressBar` `Style = Continuous` | T | yes |
| D5 | Cancel, Open what it made | Button: `ds/components/button.mdx@86c813ec:10-58` | Stop/Cancel for long work [PB] | `Button` FlatStyle.System | T | yes |

## E. Status line

| Piece | What it is | Supabase | Fluent / WinUI, with value | WinForms proposed | Class | Agree? |
|---|---|---|---|---|---|---|
| E | A 40-high line under the main area only | Table editor footer `min-h-10 h-10 border-t`: `studio/components/ui/GridFooter.tsx@86c813ec:4-16` | WinUI and Fluent 2 have none; Windows 7 guide: at the bottom of a primary window, never a second toolbar [SB] | `StatusStrip` docked at the bottom of the main area's `Panel`, height 40 | S | no: Supabase under one area, Windows 7 across the window |
| E1 | Status message, Retry beside it | silent for a status line: toasts for short feedback, inline for blocking (`sonner.mdx@86c813ec:61-74`) | Status text for background work [SB]; "use text" for low-interest background work [PROG] | `ToolStripStatusLabel` + `ToolStripButton` | G ([SB]) | no: Supabase uses toasts or inline states, Windows a status bar |
| E2 | Data source, counts, a product's own | Footer: pagination at the start, a view toggle at the end: `Footer.tsx@86c813ec:29-44` | Indicators in a status bar [SB] | `ToolStripStatusLabel` (`Spring` between groups) | S | yes |
| E2 | Look, theme, direction | Theme sits in the user menu (`studio/components/interfaces/UserDropdown.tsx@86c813ec:152-180`) and Preferences (`studio/components/interfaces/Account/Preferences/ThemeSettings.tsx@86c813ec:75-97`) | Theme in the settings page [SET] | `ToolStripStatusLabel` (pickers: asked with part 6, #306) | R (#234) | yes (both: settings, not a status line) |

## F. Settings window

| Piece | What it is | Supabase | Fluent / WinUI, with value | WinForms proposed | Class | Agree? |
|---|---|---|---|---|---|---|
| F | Settings as a window over the dimmed window | A page, small width: `layout.mdx@86c813ec:23-27, 58-60`; Studio Preferences is a page | A page that fills the window, max width about 1000-1100, changes apply at once; Settings pinned last in the pane [SET]; only Windows 7 has a modal options window [PW] | `Form` shown with `ShowDialog(owner)` | R (#234) | yes (both: a page) |
| F1 | Header: title, Close | Dialog header: `ds/components/dialog.mdx@86c813ec:3` | Title bar 32 [TBD] | The `Form`'s native caption and close | T | yes |
| F2 | Navigation: Search, sections in groups split by lines, open one a grey pill | InnerSideMenu: `ds/fragments/inner-side-menu.mdx@86c813ec:3`; Studio account menu with headings: `studio/components/layouts/AccountLayout/AccountLayout.utils.ts@86c813ec:14-24` | One scrolling page, sections under BodyStrong headers; About at the bottom [SET]; Windows 7: tabs [PW] | `TreeView` (no lines, full-row select, headings as group nodes) | S | no: Supabase a side menu, WinUI one scrolling page |
| F2 | Search settings | Search input: `ds/components/input.mdx@86c813ec:3`; Studio's "Search...": `LayoutHeader.tsx@86c813ec:234-236` | AutoSuggestBox [NV] | `TextBox` (cue banner) | T | yes |
| F3 | Rows: heading, title + description, control at the end | `FormItemLayout`: `ds/fragments/form-item-layout.mdx@86c813ec:3`; Studio's Appearance section: `ThemeSettings.tsx@86c813ec:75-120` | SettingsCard: header, description, control on the right [SET] | `TableLayoutPanel` of `Label`s and the control | S | yes |
| F3 | Switch (36×20, blue when on) | Switch: `ds/components/switch.mdx@86c813ec:3` | ToggleSwitch for an immediate binary setting; CheckBox when a Submit is needed [TOG][SET] | `CheckBox` (Windows has no native switch); an owner-drawn switch needs the owner's approval (§3) | T | yes |
| F3 | Theme: System, Light, Dark | Radio cards: `ThemeSettings.tsx@86c813ec:88-97`; `ds/components/radio-group.mdx@86c813ec:3` | ComboBox reading Light, Dark, Use system setting [SET] | `RadioButton` ×3 | T | no: Supabase radio cards, WinUI a combo box |
| F3 | Lists (Look, Language, Banners) | Select: `ds/components/select.mdx@86c813ec:3`; Studio's Sidebar behaviour select: `ThemeSettings.tsx@86c813ec:102-114` | ComboBox for a compact choice [SET] | `ComboBox` DropDownList | T | yes |
| F3 | Buttons (Reset) and text boxes | `button.mdx@86c813ec:10-58`, `input.mdx@86c813ec:3` | Buttons, text boxes [SET] | `Button` FlatStyle.System, `TextBox` | T | yes |
| F3 | Fonts, Density, Motion, Contrast (inactive) | silent on these choices | silent | disabled rows | R (Oxygen #9 decides the values) | — |

## G. Menus and dialogs

| Piece | What it is | Supabase | Fluent / WinUI, with value | WinForms proposed | Class | Agree? |
|---|---|---|---|---|---|---|
| G1 | Title menu: muted line, groups split by lines, submenus, Delete last in red | Dropdown Menu with separators: `ds/components/dropdown-menu.mdx@86c813ec:3, 62-72`; overflow menu: `button.mdx@86c813ec:128` | MenuFlyout from a command button, submenus [MENU]; dangerous items last [F-MENU] | `ContextMenuStrip`: disabled `ToolStripLabel`, `ToolStripSeparator`, `DropDownItems`, Delete with red `ForeColor` | T | yes |
| G2 | Confirm dialog | Alert Dialog for irreversible actions, no outside-click dismiss: `ds/components/alert-dialog.mdx@86c813ec:13-15, 96-116`; `modality.mdx@86c813ec:33-46` | Confirm only what cannot be undone, else Undo [CONF] | The dialog family (`FluentDialog`/`ModernDialog`), which §3 lets Xadd-in draw | S | yes (Fluent adds Undo, Supabase typed confirmation) |
| G3 | Tooltip with the shortcut in grey | Tooltip: `ds/components/tooltip.mdx@86c813ec:3`; KeyboardShortcut in tooltips: `ds/components/keyboard-shortcut.mdx@86c813ec:11, 48`; `studio/components/ui/ShortcutTooltip.tsx@86c813ec:31-33` | Accelerator appended to a button's tooltip [KA]; icon buttons need tooltips [TT] | `ToolTip` / `ToolStripItem.ToolTipText` (Windows draws it) | T | yes |
| G4 | Account menu | User menu: name/email, Account, Theme, Log out: `UserDropdown.tsx@86c813ec:85-204` | Settings is a pane item pinned last, not in the account menu [SET][NV] | `ContextMenuStrip` | T | no: Supabase's menu holds account settings; WinUI pins Settings in the pane |
| G5 | Tab menu: kinds of tab with shortcuts | Shortcuts in menus: `keyboard-shortcut.mdx@86c813ec:48`; Studio's + opens a new-tab page: `studio/components/layouts/Tabs/NewTab.tsx@86c813ec:18-85` | + adds a tab directly; Ctrl+T new tab [TABV]; accelerator text shown in menu items [KA] | `ContextMenuStrip` with `ShortcutKeyDisplayString` | T | yes (neither opens a menu from +) |
| G6 | Move menu: left, right, top, bottom; Expand; Open in new window | Only Studio's maximise state: `sidebar-manager-state.tsx@86c813ec:20` | Tear a tab out to a new window [TABV] | `ContextMenuStrip` | R (#234) | — |
| G7 | App menu: File, Edit, View, Go, Help | Menubar, "common in desktop applications": `ds/components/menubar.mdx@86c813ec:3` | MenuBar for several top-level menus [MENU] | `ContextMenuStrip` from A1's Menu, with `DropDownItems` (or a `MenuStrip`) | T | yes (both a persistent bar; #234 puts it behind a button) |

## Counts

52 rows. S 15 · T 24 · R 9 · G 3 · N 1. Each row counts once, under its main class (D2's title
chevron is R inside an S row).

Disagreements between Supabase and Fluent (agree = no): A2 main action; B widths and icon rail; C1
loading; D width and sizing; D4 drag; E placement; E1 status message; F2 settings navigation; F3 theme
control; G4 Settings in the account menu.

N: D1's chevron beside a tab.

## Six owed values (owner chose Fluent's values, not measured)

1. **Sidebar open width and dragging.** NavigationView `OpenPaneLength` default **320 DIP**
   (https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.controls.navigationview.openpanelength,
   updated 2026-07-28). No resize: NavigationView exposes no user-resize property and its guide
   describes none [NV]. Note: Fluent 2's web Nav is **260** and has no icon rail [F-NAV]; Supabase's
   code says 208 (`sidebar.tsx@86c813ec:20`).
2. **Compact width.** NavigationView `CompactPaneLength` default **48 DIP**
   (https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.controls.navigationview.compactpanelength).
   Supabase agrees: `SIDEBAR_WIDTH_ICON = '3rem'` (`sidebar.tsx@86c813ec:22`).
3. **The toggle below 700.** In `Auto`: expanded at **1008 and wider**, icons only (`LeftCompact`) at
   **641 to 1007**, menu button only (`LeftMinimal`) at **640 and narrower** [NV]. In LeftMinimal "only
   the menu button is shown until the pane is opened. When opened, the pane overlays the left side of the
   content"; LeftCompact's open pane also overlays [NV]. Defaults: `CompactModeThresholdWidth` **641**
   (https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.controls.navigationview.compactmodethresholdwidth),
   `ExpandedModeThresholdWidth` **1008**
   (https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.controls.navigationview.expandedmodethresholdwidth).
   The guide's own text calls the compact default "640" while the API says 641. Light dismiss is not
   stated on the pages read. Under the owner's 700, the toggle would open the sidebar over the page.
4. **Keyboard shortcut for the sidebar.** **None defined.** NavigationView's keyboard table covers only
   arrows, Space/Enter and Esc inside the pane [NV]; the common accelerators table has no pane toggle, and
   gives **F6 / Shift+F6** for "Go to the next/previous UI pane" and **Ctrl+B for Bold** [KA]; Fluent 2's
   Nav documents none [F-NAV]. Supabase documents Ctrl+B (`sidebar.mdx@86c813ec:393-403`) while its
   code has it commented out (`sidebar.tsx@86c813ec:92-103`); Studio binds Mod+B to a table's filter
   sidebar instead (`registry.ts@86c813ec:297-302`).
5. **Side pane default width.** SplitView `OpenPaneLength` default **320 DIP**
   (https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.controls.splitview.openpanelength);
   closed compact width 48 [SV]. The SplitView guide's example uses 296. Supabase's Studio: 30 % of the
   width, min 30 %, max 50 % (`LayoutSidebar/index.tsx@86c813ec:22-26`).
6. **Which text-size setting.** Windows' **text size** setting ("Make text bigger", **100 % to 225 %**),
   read through `UISettings.TextScaleFactor` and `TextScaleFactorChanged`; it is separate from display
   scale (DPI) [TXT]. WinUI follows it by default; "Win32 support is limited to menus, icons, and
   toolbars", so WinForms text does not follow it unless the app reads the factor itself [TXT]. The page
   still names the old path, Settings > Ease of Access > Vision/Display; Windows 11 calls it Accessibility
   > Text size. The title bar's text should follow it too, and may grow [TBD].

</details>

🤖 Generated with [Claude Code](https://claude.com/claude-code)

