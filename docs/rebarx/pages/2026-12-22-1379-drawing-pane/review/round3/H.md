# #1379 stage 5, round 3 — reviewer H

Axes 1 (references), 2 (values), 3 (accessibility, measured), 8 (smallest size and every script), 9 (cost), 11 (the profile's own checks).

**Reviewed.** The mock `claude/1379-mock-s5` at `72fee667`, on main `6c42ab85`, which never merges. I read the diff `6c42ab85..72fee667` whole, leaving out 1299c's ChoiceRow, which is another study's (`H/no-choicerow.diff`, 3,256 lines). I also read the sheet `review/sheet-v3.md`, the 94 pictures in `final5/` with `markers.md` and `capture.json` (150 %, 144 DPI), the log `tmp-final5/mbix-1379-o1a.jsonl` (94 lines, 47 states × 2 sizes) and `tmp-try21`. Supabase is checked out at `86c813ec`, the profile's pin. I took no new captures and changed nothing in the worktree. My scripts and crops are in `review/round3/H/`.

**Counts.**
- **As I found them, before reading the earlier rounds:** must fix 0 · should fix 4 · optional 5.
- **After the record (see «Repeats» at the end):** must fix 0 · should fix 2 (H-S3, H-S4) · optional 7.
  - H-S1 repeats round 2's E-M3 and H-S2 repeats its E-S8. Adversary 3 ruled on both, and I accept the rulings.
  - Each keeps only its new part, as an optional.

---

## Should fix

### H-S1 — Tabbing to a section never shows its caption, at either size. At the floor, a section and its caption never fit in view together
**Axes 3 and 8.**

**Claim.**
- When a section's canvas takes the keyboard focus, the body scrolls only far enough to show the canvas. The caption, «Section A / 20H25 / H12@100 / Ring H20@2000», stays below the view.
- The section's drawing names nothing: no letter and no bars as text. So a sighted keyboard user sees an unnamed disc. Only Page Down brings the words.
- At 600 × 400 the two cannot be seen together, because the cell (345 px), the gap (24 px) and the caption (about 120 px) make 489 px, and the view is 400 px.

**Evidence.**
- **The log.** Each line gives the scroll position as `[scrollY, content, view]`. A cell starts at 24 + 606 + 24 = 654 px, and its caption starts 24 px under the cell.
  - Line 9, `keyboard`, 1100×640: scroll `[254, 2166, 760]`, Section A focused, cell 405×360. The view shows 254–1014. The canvas runs 654–1014 and ends exactly at the view's bottom. The caption starts at 1038, out of view.
  - Line 10, `keyboard`, 600×400: scroll `[599, 2121, 400]`, cell 345×345. The view shows 599–999, the canvas runs 654–999, and the caption starts at 1023, out of view.
  - Lines 63 and 64, `keyboard-last` (Section C): the same, at scroll 1310 and 1625.
- **The pictures.**
  - `final5/RebarX-clay-light-o1a-keyboard-600x400.png` (1002×691): the focus ring is at x 556–558 (the scan at y 450, 3 px of #595856). Marker 6, the caption, sits at y ≈ 663, under the window's bottom edge at y ≈ 640. Crop: `H/kb-600.png`.
  - `final5/RebarX-clay-light-o1a-keyboard-pagedown-600x400.png`: after Page Down, the caption's four lines show at y 528–641, 30 px apart, but the cell's upper half has gone above the body. Crop: `H/kb-pagedown-600.png`.
  - `final5/RebarX-clay-light-o1a-keyboard-1100x640.png`: the same at the typical size. Crop: `H/kb-pane.png`, origin (1086, 262). The ring's bottom is at y ≈ 999, and marker 6 is at y ≈ 1025, under the window.
- **The code.** The caption is a separate `Label` under the canvas (`RebarXDrawingTab.MockO1A.cs@72fee667:382-384`). Neither is in a container that the focus would scroll into view.

**Fix I'd accept.**
1. At sizes where the cell and its caption fit in the body, a section that takes the focus brings its caption into view with it. For example, scroll to the canvas's bounds joined with the caption's.
2. At the floor, one of these:
   - cap the cell's height so that the cell, the gap and the caption fit in the body's client height (here about 400 − 48 − 24 − 120 ≈ 208 px);
   - or let the canvas name itself, with its cut letter drawn as the elevation draws «A».
3. A gallery assertion: after Tab to each section, the caption's bottom is at or above the view's bottom.

### H-S2 — D2 cuts a long mark at both sizes, and only a pointer gets the whole mark back
**Axes 8 and 3.**

**Claim.** The profile asks that nothing that identifies a row be cut at the smallest size. D2 is the pane's one visible name for the type it shows, and it cuts the mark at both sizes:
- at 600 × 400 it keeps 16 of the mark's 27 characters;
- at 1100 × 640 it keeps 21.

Two marks that share their first 16 characters read the same at the floor. For example, «P4-NORTH-ABUTMENT-TEMPORARY» and «P4-NORTH-ABUTMENT-PERMANENT» both show as «Pile type P4-NORTH-ABUTMEN…».

The whole mark is in two places only:
- the tooltip of a `ToolStripLabel`, which never takes the focus, so the keyboard never opens it, and which times out (#1517's comment);
- the accessible name.

The rest of the pane does not show it either. The elevation's own title cuts the mark at both edges (#1593), and the captions do not carry it.

**Evidence.**
- **The log.**
  - Line 19: `"heading":"Pile type P4-NORTH-ABUTMENT-TEM…"` at 1650×960 px (1100×640).
  - Line 20: `"heading":"Pile type P4-NORTH-ABUTMEN…"` at 900×600 px (600×400).
- **The pictures.** `final5/RebarX-clay-light-o1a-long-mark-{1100x640,600x400}.png`.
- **The code.**
  - `SidePaneParts.cs@72fee667:285-311`: `FitTitle` cuts at the end; the tooltip is set at `:309` and the accessible name at `:310`.
  - `:70`: the title is a `ToolStripLabel`.
  - «Pile type », the constant prefix, takes 10 of the 26 characters shown at the floor.
- **Mitigation, stated fairly.**
  - The page in front shows the row's mark whole at both sizes (the long-mark pictures' grid).
  - The sheet's S for the cut holds, because Supabase's sheet title truncates: `CreateHookSheet.tsx@86c813ec:308`.
  - Supabase's own preview pane, row 3's source, wraps the selected name instead: `PreviewPane.tsx@86c813ec:158`, `wrap-break-word`.

**Fix I'd accept.**
- Either:
  - cut the middle and keep the mark's end, where marks differ (for example «Pile type P4-NORTH…TEMPORARY»), with the existing binary search on the middle or the end-preserving ellipsis;
  - or drop «Pile type » before cutting the mark.
- Give the keyboard a way to the whole title, as #1528 asks for the record's Source. For example, D2's ⌄ carries it in its description and tooltip when the title is cut.
- A gallery assertion at 600 × 400 that D2 keeps the mark's last characters.

### H-S3 — D2's title is drawn in Segoe UI Bold 14 px, where D9 gives headings Semibold. The sheet states neither the face nor the size
**Axes 2 and 11.**

**Claim.**
- The mock gives the pane Segoe UI 14 Regular (P1's font). D2 then makes a `FontStyle.Bold` copy of it, which is Segoe UI Bold, weight 700.
- The profile's D9, the owner's approved departure, draws Supabase's headings in Segoe UI Semibold, and its weights 450 and 500 as 400 and 600. A heading at 700 is not D9's.
- Row 78's S source, SheetTitle, is `text-lg` (18 px).
- Row 91 claims M (D9) for "the pane's text", but no row states the title's face or size.
- The platform now decides a heading's face in two ways that disagree:
  - `BoldFont.Swap`, which gives Bold: D2, D5's heading, and TableRecord's heading;
  - D9's Semibold: SettingsSheet and AlertCard.

**Evidence.**
- **The code.**
  - `SidePaneParts.cs@72fee667:261` (`_bold = BoldFont.Swap(_bold, Font, f => _title.Font = f)`) and `:411` (`var bold = new Font(from, FontStyle.Bold);`).
  - `Font` comes from `PutFont` (`:205-215`), which calls `PageArea.NewFont` (`PageArea.cs@72fee667:294-295`, Segoe UI, 14 px, Regular).
- **The profile.** `.claude/mbi-design-profile.md:211-214`.
- **Supabase.** `packages/ui/src/components/shadcn/ui/sheet.tsx@86c813ec:226` (`'text-lg text-foreground'`).
- **The twins.**
  - Semibold: `SettingsSheet.cs@72fee667:79-80` («the profile's Semibold face (D9)») and `AlertCard.cs@72fee667:112-113`.
  - Bold: `SidePaneParts.cs@72fee667:501` (D5) and `Table/TableRecord.cs@72fee667:241`.
- **The picture.** `final5/RebarX-clay-light-o1a-types-p1-1100x640.png`: D2 «Pile type P1» is drawn bold at x ≈ 1246–1360, y ≈ 197–220. Crop: `H/p1-pane-top.png`, origin (963, 0).

**Fix I'd accept.**
- D2's title in Segoe UI Semibold (D9), at a size the sheet states: text-lg's 18 px, or 14 with its reason.
- This goes into P1 (#1431), which builds the pane's font, and the sheet gains the row.
- If W-S6's record holds the owner's approval of a bold D2, the sheet cites it instead.
- The other `BoldFont` users: «outside: file it».

### H-S4 — Two rows claim S for behaviour the Supabase source does not have. One of them hides a departure from it
**Axis 1.**

**Claim.**
- **(a) Row 3, «The page's current row».** It cites `PreviewPane.tsx@86c813ec:117-125`, which reads one explorer's one selection (`selectedFilePreview`). Supabase's pane has no page in front, no second page and no Excel. These parts of the row are the study's own:
  - only the page in front drives it;
  - the page put in front sends its row again;
  - the first open follows the page in front;
  - an Excel selection that maps to no row sends nothing.

  They are round 2's fixes (M-E1, C-M4, D-S2). «Excel's selection drives it» belongs to the platform's channel: «A page's one selection, shared by the page, the side pane and Excel» (W-S6 part 4, #900). Under S, none of these reaches the owner's side-by-side.
- **(b) Row 83, 4e.** «The first drawn type only for an empty table» is classed S, citing Xadd-in's own `TabRead.FirstDrawn` (`RebarXDrawingTab.cs@e87a8009:678`). The mock draws it (`chosen = chosen ?? drawings.Types[0];`). With nothing selected, the S source does the opposite: `if (!file) return null`. That is the same departure row 4d classes N.
  - No picture holds the state: none of the 47 states has an empty table.

**Evidence.**
- **The sheet.** Row 80 (row 3) and row 83 (4e), each with its class.
- **Supabase.** `PreviewPane.tsx@86c813ec:117-125` and `:130`.
- **The mock.**
  - `RebarXContent.cs@72fee667:353-356` (C-M4, D-S2), `:400-401` (M-E1) and `:1198-1199` (Pane ignored; the page not in front ignored; Excel's null ignored).
  - `RebarXDrawingTab.MockO1A.cs@72fee667:333`.
- **The platform.** `PageSelection.cs@72fee667:6`, `:96-104` and `:126`.

**Fix I'd accept.**
- Row 3:
  - S for «the pane shows the page's current row»;
  - R (W-S6 part 4, #900; #306 -7749705805) for the shared channel, Excel included;
  - N, closed on the stage-6 page, for the front-page rules.
- Row 4e: N, or "today's, kept", with PreviewPane:130 named as the departure. The empty-table state gets drawn (see question 1).

---

## Optional

### H-O1 — A tab body made again never lays itself out again
**Axes 8 and 9.**

**What happens.** `_bodyHooked` lives on the tab and is set once (`RebarXDrawingTab.MockO1A.cs@72fee667:278-284`). `CreateBody`, however, makes a new `_body` at each call (`RebarXDrawingTab.cs@72fee667:152-153`). The window calls it again in this sequence:
1. All ten tables are Missing, so the content holds no tabs (`RebarXContent.cs@72fee667:328`, `:1283-1294`), and the window disposes the body (`WindowView.cs@72fee667:407-411`).
2. The tables come back, for example through Choose element › Pile.
3. The window makes the body again (`:259-262`).

The second body gets no `Resize` or `ClientSizeChanged` hook. It is laid out once, in `ShowO1A`, while it is still unparented (a Panel's default 200×100), and again only when another type is shown.

**Why optional.** The path is rare, and the mock never merges; this is for the build.

**Fix.** Hook in `CreateBody`, once for each body, or reset the flag when `_body` changes. A test: drop the tab, open it again, resize, and check the cells.

### H-O2 — The caption's class and its source's styles
**Axis 1.**
- Row 89 classes the caption's notation S, citing Xadd-in's `ElevationScene.cs@e87a8009:397-398` «read against copywriting.mdx». That guide has no rule on bar notation. The notation is the drawing's own, so its class is "unchanged (the drawing's, #310)".
- The card the row cites for the caption's place (`OverviewLearnMore.tsx@86c813ec:139-140`) sets its title as `h4` and its description as `text-sm text-foreground-lighter`. The mock draws every line in Foreground at one size.
  - That may be right, because the bar lines are data.
  - The row should say it takes the card's place only.
  - If the lighter tone were taken, it would pass on every pack: the tertiary tone measures 4.58 (Clay light), 5.38 (Clay dark), 5.40 (Mint light) and 6.52 (Mint dark) to 1.

### H-O3 — The sheet does not list 100 % and 200 % as not drawn
**Axis 8.** The profile names the floor as «the minimum size at 200 %» (`.claude/mbi-design-profile.md:224-225`). Until the Virtual Display Driver is installed, only the monitor's scale can be drawn (`:236-239`). Every picture is at 150 %, as the sheet says on its line 4, but its «Not drawn» list (lines 26–29) leaves out 100 % and 200 %. The 192-DPI label sweep (line 34) is the only 200 % measure.

**Fix.** Say so on the stage-6 page.

### H-O4 — The log counts canvases but times nothing
**Axis 9.**
- A follow and a read remake run on Excel's thread, while the user watches.
- The log gives `canvasesMadeAfterOpen`, which I checked: 2, 8, 11, 6, 4, 3, 2, all explained by the follows and the remakes. It gives no time.

**Fix.** Add the `Stopwatch` milliseconds for each follow and each remake to the line, and compare them with the review profile's click budget (`.claude/mbi-review-profile.md:108-110`).

### H-O5 — An addition to #1592's F-O3 and E-S4: what "not checked inside Excel" depends on
**Axis 3.**
- `Say` drops the result of `RaiseAutomationNotification` (`RebarXDrawingTab.MockO1A.cs@72fee667:235-236`). Main records it as `LastAnnouncementRaised` (`TableEditor.Access.cs@72fee667:102`, `ChoiceRow.cs@72fee667:497`).
- The add-in's `mbiXaddin/app.config` sets no `AppContextSwitchOverrides`. Which accessibility defaults apply inside `EXCEL.EXE` is the open Q11 (`docs/stationx/facts-ui-build.md@72fee667:499-503`, `:839-841`; #1528 says the same).
- As I read .NET Framework 4.8, the notification is raised only under `AccessibilityImprovements.Level3`, and returns false otherwise. This is to confirm.

**Fix.** The build records the bool as main does, and the Excel check reads it or listens with Narrator.

---

## Checked and found sound (not issues)

**Contrast, from the drawn pixels** (`H/contrast.py`; the region's mode is the background, and the ink is the pixel farthest in luminance).

| What | Clay light | Clay dark | Mint light | Mint dark | Contrast pack |
|---|---|---|---|---|---|
| D2 title and words | 17.50 | 14.39 | 20.28 | 15.99 | 21.00 |

The «Not drawn» words use each pack's foreground. In the dark packs, the white pixels are the marker badge's digit, not the words' ink.

**The elevation band, scanned across the cage at y 470 of `types-p1` 1100×640.**
- Clay light:
  - outline #C2185B (2 px), then 3 px of concrete, then the bar #B4441B (2 px), so the 3-px gap holds;
  - outline 3.96 and bar 3.74 on the concrete;
  - face on the concrete 2.20, and on the paper 3.10.
- Mint light: outline 4.08, bar 3.85.
- Clay dark: 1.60 and 1.61. Mint dark: 1.94. Both come from the concrete wash, #1273's cause. Fixing the role fixes the mock's outline too. The sheet's numbers agree.
- The outline is drawn in the palette role `PileRoles.Spiral` (`ElevationScene.cs@72fee667:359-360`), not typed.

**The focus ring.** #595856 on #FAF9F5 is 6.75 to 1 (Clay light; no keyboard picture exists in the other packs). It is 3 px at 150 %.

**The keyboard route.**
- F6 reaches D's body, whose first tab stop is the elevation. Tab then follows the add order, which is the visual order.
- `NativeKeyRoute` brings keys to `PlaceKeepingPanel.ProcessCmdKey` inside Excel.
- Ctrl+Home now scrolls the body rather than fitting a focused canvas. Home stays the canvas's, and the comment says so on purpose.
- The full walk is #1592's E-S5.

**Overlays and touch.** The study adds no overlay. Tooltip timing is #1517's comment. It adds no small target either: D2's items are main's 28×28.

**Native-first and Excel's thread (the profile's §4 checks).**
- Every new part is native: `ToolStripLabel`, `Label` and `Panel`. The canvases are the approved `DrawingCanvas`.
- Follows are posted with `_body.BeginInvoke` on the UI thread. Selection events come from the grid and from SH-4 on Excel's STA thread.
- Nothing locks or blocks.

**Values.**
- 16/16 DIP: Oxygen generates no spacing tokens (`OxygenTokens.g.cs` holds colours only). A cited constant is the platform's practice, as with `PageArea.Gap` = 24, «px-6».
- D2's text (header padding 12, plus the label's own) and the body's 16 DIP edge line up within 2 px (`H/p1-pane-top.png`: about 283 against about 282).
- 72 DIP and «Pile type » are #1592's E-O3.

**Cost.**
- The heading change refits D2 alone (`HeadingChanged`, then `FitTitle`, at about log2(n) measurements).
- Follows coalesce through one posted call.
- Sections are made again only when their count changes.
- No backend change. P1, P2 and P3 merge without a release, as `CLAUDE.md` says.

**Citations I opened at the pin, which hold.**
- `sheet.mdx:15-27`;
- `ProviderForm.tsx:217`, `EdgeFunctionTesterSheet.tsx:338`, `QueueSettings.tsx:251`;
- `CreateHookSheet.tsx:308`;
- `PreviewPane.tsx:78`, `:130`, `:140`;
- `OverviewLearnMore.tsx:121`, `:137`;
- `copywriting.mdx:156-172`;
- `empty-states.mdx:3`, `:6`, `:31`, `:39`;
- `RebarXTables.cs@e87a8009:208` (Pile types);
- `RebarXDrawingTab.cs@e87a8009:678`.

**Every script: not raised.** The owner deferred Arabic and right-to-left work on 2026-12-21 (#1265, #1325), and no state draws a right-to-left mark. Two notes for when it is asked for:
- `FitTitle` cuts by UTF-16 index, so it can split a surrogate pair, and it puts «…» at the logical end.
- The sentences join the mark in without bidi isolation.

**Words wrap at the floor.** The centred words wrap (`refused` 600×400: «…could not be read (Busy)» on three lines). The left-out list is a docked `AutoSize` `Label`, which wraps to the dock's width.

---

## Questions for the session that ordered the review (no picture or log line answers them)
1. **The empty-table state (4e).** Which page in front can have no current row, the «*» row aside? Can the gallery draw it with Pile types drawn?
2. **D2's bold title.** Did W-S6's stage 6 approve a bold D2 title? If so, H-S3 becomes a citation.
3. **Inside Excel.** Does `RaiseAutomationNotification` return true (H-O5)? This is for the owner's Excel check, or Narrator.
4. **200 %.** It cannot be drawn on this machine until the Virtual Display Driver is installed (profile §4). Is the 192-DPI sweep accepted as the stand-in?

---

## Repeats
I read the earlier rounds after writing the findings above: `findings-A` to `-D`, `fix-plan*`, `closure-list`, and `round2/{E,F,G,ADV3,ADV4}.md`. This section only marks a finding as a repeat; the findings above stand as written.

- **H-S1 repeats round 2's E-M3** (`round2/E.md:113-130`).
  - Adversary 3 ruled «The fix is body scrolling by keyboard, not E's "cell and caption together"», because the two cannot fit at 600 × 400 (`round2/ADV3.md:118-133`, `:379`).
  - Page Up, Page Down, Ctrl+Home and Ctrl+End are now in place, and the captions can be reached.
  - **Rank after the record: optional.** What is new is two small points:
    - at 1100 × 640 the cell and its caption fit (504 against 760 px), so scrolling them in together still works there;
    - a cut letter drawn in the section would name a focused cell at any size.
- **H-S2 repeats round 2's E-S8** (`round2/E.md:257-275`), which already said «At 600 × 400 two marks that differ only at the end read the same in D2».
  - Adversary 3 re-ranked it to optional and killed «the keyboard never opens it» as a defect: the grid and the accessible name hold the whole mark (`round2/ADV3.md:257-275`, `:397`).
  - The tooltip's delay went to #1517's comment.
  - **Rank after the record: optional.** What is new is the fix: cut the middle and keep the mark's end, or drop «Pile type » first.
- **H-O2's second part** (the card's two text levels) repeats round 2's E-S2 with A-SHOULD-1 (`round2/ADV3.md:184`, `:384`).
  - v3 now cites the card's `:137` for the place alone, which answers it.
  - The first part, the notation classed S on Xadd-in's own code, is new. E-O2 covered the citation's range, not the class.
- **H-O3.** Round 1's C noted that 100 % and 200 % were declared pending #172 (`findings-C.md:111`; `sheet.md:4`).
  - v3's line 4 dropped that sentence, so the finding stands as «declared once, no longer».
- **H-O5 repeats round 2's E-S4, its Excel part** (`round2/E.md:209-214`): the bool, the switch and Q11.
  - #1592's line «Nothing has been checked inside Excel» leaves out E's two fixes:
    - keep the bool for a test;
    - make Q11's answer the condition of the assistive-technology row's T.
  - That makes #1592 incomplete. Add both to it.
- **New, with no earlier ruling found:**
  - H-S3: the D2 title drawn Bold against D9. A's MUST-1 covered the family only.
  - H-S4: the classes of row 3's additions and of 4e's fallback. E-S1 and E-S2 applied the same test to 4d and to the sections, not to these rows.
  - H-O1: `_bodyHooked`.
  - H-O4: the timing.
