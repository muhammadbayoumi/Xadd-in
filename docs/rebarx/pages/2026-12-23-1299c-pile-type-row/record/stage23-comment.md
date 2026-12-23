**1299c, mbi-design stages 2 (reference map) and 3 (open points), 2026-12-22, main 1d6cf4c3.** Owner: 1299c: Cage's pile-type row (local_d0968fd9).

Supabase is read at the pin (`~/.cache/oxygen/upstream/supabase-86c813ec03e3`). Oxygen is read at `main` (decisions 0008, 0029, 0032, 0034, 0036; rules in `sources/mandates.json`). Contrast is computed from the four packs in `OxygenTokens.g.cs`, each translucent role laid over the background as `PackColours.Over` does.

### What the sources say about this control
- **Supabase's own product has this control.** The Docs language picker is a single-choice Toggle Group (`apps/studio/components/interfaces/Docs/LangSelector.tsx@86c813ec:58-74`):
  - `variant="outline"`;
  - each item `h-7 px-2 text-xs`, so 28 tall with 8 padding and 12 text (`:68`);
  - the choice never goes empty: `if (value) setSelectedLang(value)` (`:62-64`).
- **Supabase's toggle look** (`packages/ui/src/components/shadcn/ui/toggle.tsx@86c813ec:10-22`):
  - `rounded-md`;
  - rest: `text-foreground-light`;
  - on: `bg-accent text-foreground`;
  - outline: `border border-control hover:bg-accent`;
  - sizes from 26 to 44.
  - The group puts `gap-1` between items (`toggle-group.tsx@86c813ec:22`).
- **Claude's own segmented control** was measured on 2026-12-07 (oxygen#5 -7483940503, Claude 18.35363.2): 28 tall, two segments, the active one white on a light track. Nothing else about it is on record, and dark was not measured.
- **The keyboard** follows the APG radio group (`w3c/aria-practices@f14b2490:content/patterns/radio/radio-group-pattern.html:38-120`), the window's reference for Settings' choices (oxygen#5 -7483940503):
  - Tab moves into the group, onto the chosen item, and out of it;
  - the arrow keys move the choice and choose.
  - Windows' own radio buttons already work this way, so the behaviour stays native.
- **The owner's drawings** govern nothing (the profile, section 2), but the owner wants the concept or better (#1357):
  - concept v26 draws «Pile type» and then one bordered group. The chosen type is filled with the text colour and its mark is in the page colour, and the row wraps (`docs/rebarx/pages/2026-12-16-piles-module-concept-v26/review-v26.html:24-25, 405`);
  - mock A draws separate bordered segments, the chosen one filled with the accent (`docs/rebarx/pages/2026-12-21-data-entry/build.py:302-313`, `template.html:34-36`).

### Stage 2: the reference map
| # | Element | Reference | Class |
|---|---|---|---|
| 1 | The control: one choice among the workbook's pile types, as a segmented row | owner «Segmented row (Recommended)» (-7909260654); `LangSelector.tsx@86c813ec:58-74` | S |
| 2 | One type is always chosen while Pile types holds one | `LangSelector.tsx@86c813ec:62-64`; APG radio; #1376 `KeepCageType` | S |
| 3 | Keyboard: Tab enters on the chosen type; Left/Right and Up/Down move the choice and choose it, wrapping at the ends; Tab leaves | APG radio group `:38-120`; native `RadioButton` | T (native) |
| 4 | UI Automation: a group named «Pile type»; each type a radio button named by its mark, with SelectionItem | native `RadioButton` in a group | T |
| 5 | Words: the label «Pile type», in sentence case, muted, before the group | `copywriting.mdx@86c813ec:64-87`; `toggle.tsx@86c813ec:10` (`text-foreground-light` maps to muted-foreground) | S |
| 6 | Height 28; padding 8; text 12 | `LangSelector.tsx@86c813ec:68`; Claude's 28, measured | S |
| 7 | Corner radius 6 | `toggle.tsx@86c813ec:10` (`rounded-md`); Claude's row highlight about 6 (oxygen#5) | S |
| 8 | Edge: the pack's control edge, `input` | `toggle.tsx@86c813ec:16` (`border-control`), raised to 3:1 by Oxygen 0018 and 0023 | S + M |
| 9 | Rest words `muted-foreground`; hover `accent`; pressed `accent` | `toggle.tsx@86c813ec:10, 16`; `WindowTheme.cs:66-69` (question 13) | S |
| 10 | **Chosen type's look** | Supabase gives `bg-accent` (`toggle.tsx@86c813ec:10`). Accent on the background is 1.10, 1.18, 1.09 and 1.12:1 (Clay light, Clay dark, Mint light, Mint dark), so as the only mark of the choice it fails WCAG 1.4.11. Under Oxygen 0008 it cannot ship as is. | **stage 3, point 1** |
| 11 | Focus: a 2-DIP ring, inset, in the pack's `ring` | `WindowTheme.cs:251-255` (#149); `PageTree.cs:538` | R (the window's rule) |
| 12 | Many types at the smallest width: the row wraps onto more lines, in table order | concept v26 `.row15{flex-wrap:wrap}` (governs nothing). Supabase and Fluent's segmented controls have no overflow. | **N, point 2** |
| 13 | A long mark: cut with an ellipsis; the whole mark in its tooltip and in its UIA name | the window's cut (`PageTree.cs:531`, `EndEllipsis`); the tooltip has no source yet | R + **N, point 2** |
| 14 | The row's place: above the three tables, outside the part that scrolls, so the chosen type stays in view while Rings is edited | no source read yet | **N, point 3** |
| 15 | The line under the row: «P1 · Ø1,200 · cover 75 mm · cage 18,000 mm · 24 piles»; muted, 12 | mock A (`build.py:302-313`); the values are the type's row, with units from the headers (`RebarXTables.cs:111-115`) | S for the values; **point 4** for the words |
| 16 | A blank Cover shows Settings' cover in italics; a blank Pile count shows the count from Piles in italics | `RebarXDerived.cs:48-71` (`TypeFallbacks`), the tables' italics (#986): one feature, one place | R |
| 17 | Counts: «1 pile», «24 piles». No count and none in Piles: that part is left out, since the table shows nothing there (`RebarXDerived.cs:65-70`) | the tables' rule | R |
| 18 | A type with an error: its segment shows the platform's error glyph, as a marked table row does (Oxygen 0036). Its line adds the Drawing tab's words «Not drawn (Error)» (`RebarXDrawingTab.cs:256`, `PileDrawings.LeftOut`) | Oxygen 0036; the Drawing tab's data | R; **point 5** (cost) |
| 19 | No type yet: no row. Cage's body is Pile types itself, «No pile types yet.» and «Add pile type» (`RebarXWords.cs:33`) | #1376; -7909307927 | S (settled) |
| 20 | Pile types not read: the row says why, in `RebarXContent.Unread`'s words (`RebarXContent.cs:494-497`), and the tables show every type (#1376) | one feature, one place | R |
| 21 | After a re-read and after Recognize again, the chosen type stays while Pile types holds it, else the first one is chosen (#1376 `KeepCageType`). Focus stays on the chosen segment | #1376 | R |
| 22 | Windows contrast themes: Windows' own colours | `WindowTheme.Contrast`; profile §3 | T |
| 23 | Mint: Supabase's value for every role above | rule `app-window-source-per-pack` | S |
| — | The Drawing tab's own type list follows the row | **out of scope:** #1379 | — |
| — | The zone strip (#1289 gap 10) | **out of scope:** its own pass after 1299c (-7916798055) | — |

Count: 23 elements. Class S: 10 (S + M counted as S). T: 3. R: 7. N and open: 3, plus the chosen type's look (row 10). None is classed S or T on the session's own idea.

### Stage 3: open points
1. **The chosen type's look.** This is a departure for the owner to choose, from a drawn page. Every option is drawn over native radio buttons, so the keyboard, focus and UI Automation stay native.
   - **A (recommended): concept v26's group.**
     - One edge in `input` (3.23, 3.01, 3.88 and 3.50:1 on the background).
     - The chosen type is filled with `foreground` and its mark is in `background` (17.50, 14.39, 20.28 and 15.99:1).
     - The other marks are in `muted-foreground` (10.34, 8.31, 9.28 and 9.80:1).
     - Every value is the pack's own, and the mark of the choice clears 3:1 many times over. This choice decides which rows the three tables show, so it must not be missed.
   - **B: Claude's segmented control.** A track with the chosen segment raised, measured 28 tall. With `muted` as the track and `card` as the raised segment, the choice shows at 1.16, 1.03, 1.08 and 1.01:1 against the track. An edge is added so it passes: `border-control-hover`, at 4.16, 4.56, 5.08 and 6.10:1 on the track.
   - **C: Windows' own push-like radio buttons** (`FlatStyle.System`). They need no exception, and they stay light in a dark window, as Oxygen 0033 records.
   - A and B are drawn by the window, which is an exception to native-first that the owner approves with its reason, as for B1b's rows (#1027). C is native.
2. **Many types, and a long mark** (the study answers, the owner reviews): the row wraps, in table order, and every type stays in view. A mark wider than a cap is cut with an ellipsis, with the whole mark in its tooltip. The cap and the tooltip's source are to be fixed with the mock.
3. **The row's place** (the study answers): above the scrolling tables, so it stays in view.
4. **Words of the line:** «Ø1,200» as mock A writes it, or «Ø1,200 mm» like the other lengths. The copywriting guide is to be read for units.
5. **The error glyph's data:** the row reads the Drawing tab's `PileDrawings.LeftOut`. This builds the schedule while Cage is open even when the tab is closed, and the cost is to be measured at the largest sample.

**Next:** stage 4. The mock is built in the gallery on a branch that never merges, based on #1376's head `4e221f66`: the control with looks A, B and C, and every state in the brief. Then stage 5's independent review, then one ask to the owner through the coordinator (point 1, with the states). This session's context is past the 300k line (mbi-record), so stages 4 to 8 go to a fresh session; the hand-over note is in the shared notes folder of local_736f931f, `1299c-handover.md`.
Waits on muhammadbayoumi/Xadd-in#1376: `CageType` and `ChooseCageType(string)` on main, for the wiring only.

🤖 Generated with [Claude Code](https://claude.com/claude-code)

