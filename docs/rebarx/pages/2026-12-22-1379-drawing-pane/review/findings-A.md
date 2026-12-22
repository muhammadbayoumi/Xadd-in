# Reviewer A: axes 1 (references), 2 (values), 7 (words)

Mock d1e40ee0. Scripts, crops and font renders are in review/A/. Supabase paths are relative to `<home>/.cache/oxygen/upstream/supabase-86c813ec03e3` (pin 86c813ec). A ran one `git fetch` by mistake; it moved only remote-tracking refs.

### MUST-1 (axis 2: type face and size; also 1 and 7): every word the mock adds to the tab body is drawn in WinForms' default font, not Segoe UI

**Claim.** This covers the section captions, «Not drawn …» and «Nothing to draw yet.».

**Code.**
- The labels set no Font: `MockO1A.cs:128, 157-161, 174`.
- `SidePaneParts.cs` only passes on the inherited font: `:221` `tab.Font = Font`, and `:235` derives the bold D2 title from it.
- `PlaceKeepingPanel.cs` and `ShellWindow.cs` set none.
- The window's other parts each set Segoe UI for the DPI:
  - `Sidebar.cs:167-173`;
  - `TableView.cs:473`;
  - `PageArea.cs:293-295`: `NewFont`, Segoe UI 14 DIP, used for C's words and its empty state.

**Measured.** Ink is pixels darker than grey 150. Overlap is shared ink pixels over their union, at the best shift within ±3 px. The candidates were drawn with TextRenderer.
- «Section B-B» in `final/RebarX-clay-light-o1a-types-p1-1100x640.png`, region (1396,966)–(1490,984), has 83 px of ink. Its overlap with each candidate:

  | Font | Overlap | Width |
  |---|---|---|
  | Tahoma 16 px | 0.54 | 79 px |
  | Segoe UI 16 px | 0.39 | 77 px |
  | Microsoft Sans Serif 16.5 px | 0.28 | 89 px |
  | Segoe UI 18 px | 0.24 | 88 px |

  The window's own Segoe UI 21 px (14 DIP) would set the word at about 103 px. See `review/A/font-compare.png`.
- «Nothing to draw yet.» (`types-star-blank-1100x640`, (1392,636)–(1530,651)) is 139 px wide. Tahoma 16 px gives 144 and Segoe UI 21 px gives 188. So one window shows its empty states in two faces.

**The rule.**
- Profile `:175-177`: «Xadd-in sets its font everywhere».
- Profile `:211-218` (D9): Segoe UI on every WinForms surface.
- Profile `:144-149`: fonts come from DialogTheme or Oxygen, never a literal.
- The sheet has no row for the type.

**Fix.**
- A shared part beside P3: `SidePaneParts` sets its Font for the DPI from the window's text font, as TableView takes `PageArea.NewFont`. D1, D2 and every D3 child then inherit Segoe UI.
- No font typed into RebarX.
- Add the sheet row (D9) and recapture.

### MUST-2 (axis 7; also 1): «Not drawn: P3 (Error)» shows a C# enum name as its reason, and the owner's cited answer chose other words and another place

**The words.**
- `MockO1A.cs:159` builds `"Not drawn: " + t.Mark + " (" + t.Reason + ")"`.
- `PileLeftOutReason { Error, Proportion }` (`PileDrawings.cs:11-25`), so a user only ever reads «(Error)» or «(Proportion)».
- `PileDrawings.CageLength` (`:43-47`) exists for naming a Proportion case, but nothing uses it.
- Today's tab has the same text (`RebarXDrawingTab.cs:302`). The mock makes it the pane's only content (`final/...-o1a-left-out-1100x640.png`, (1249,260)–(1389,275)).

**The owner's answer (#310 -7736065657).**
- The chosen option: «تعرضها النافذة (R4) في قائمة الأخطاء بجانب الرسم، مثل: «P3 لم يُرسم: قفص طوله 0.03 مم»». That is the reason in words, with its value, in the issues list beside the drawing.
- The same comment records answer 4 (-7690109669): a type with an Error shows its Error in the issues list.
- Yet `MockO1A.cs:156` calls the text «today's words», and the sheet classes rows :62–:63 O.

**The guide.**
- `copywriting.mdx:66-73`: «State what went wrong, then how to fix it» (its bad example is «An error occurred»).
- `:75-80`: «Be specific about the problem».
- `empty-states.mdx:31, 39` is about the absence of data (its `:3`), not a type left out by an error.

**Fix.**
- Words for each reason: Proportion names the cage length from `CageLength`; Error names the error and where to fix it.
- Show them where answers 4 and R2f2 put them, or put the placement to the owner.
- Reclass the row.

### SHOULD-1 (axis 1): the sections row claims S, but its rule is the study's own

The rule is square cells, three or more to a row, a least of 72 DIP, and the rest wrapping.

**Evidence.**
- `OverviewLearnMore.tsx:121` is `grid grid-cols-1 lg:grid-cols-3 gap-4`: one column below lg, exactly three from lg, never more. Its cards are 620×324 landscape (`:132-133`).
- Microsoft's «Reflow» says nothing of square cells, a count or a least.
- Only `gap-4` is S.

**Fix.** S for the gap alone. Class the cell rule N and close it: a gap source the profile allows (§7, profile:335-344), or a study-backed proposal shown side by side.

### SHOULD-2 (axis 2): the sections' sizing breaks its own stated values

**Evidence.**
- **The least is not kept.** `LeastCellDip = 72` = (280 − 2×16 − 2×16)/3 (`MockO1A.cs:48-49`, from `WindowSizes.SidePaneNarrowest`, `WindowSizes.cs:56`). It leaves no room for the body's vertical scroll bar, which every 600×400 state shows. `Math.Max(3, …)` (`MockO1A.cs:211`) keeps three columns anyway, so the cells are 99 px (66 DIP).
- **Two sizes at one width.** At 600×400 the body is 393 px in every state. Cells are 99 px in types-p1 and five-cuts, but 107 px (71 DIP) in types-p2, star-keep, piles-b02 and cage-look-a: 2×24 + 3×107 + 2×24 = 417 > 393. Those rows were laid out before the scroll bar appeared and lost their right padding. The layout runs on `_body.Resize` (`MockO1A.cs:119`), and a scroll bar changes only the client width, so it raises no Resize.
- **Expand shrinks the cells.** The body is 1169 px but the cells are 119 px (79 DIP), against 127 px (85 DIP) in the normal pane: max(3, ⌊(1121+24)/(108+24)⌋) = 8 columns for three sections.
- **No source for 72.** A bar is a 0.99–1.4 DIP dot at these sizes, so nothing a section must show supports 72.

**Fix.**
- Lay out on the client size, or reserve the gutter as `PageArea.cs:581-582` does (`GetVerticalScrollBarWidthForDpi`).
- columns = min(sections, columns that fit).
- Honour the least or drop it, and give its value a source.

### SHOULD-3 (axis 2): the body's padding and gap (16), the least cell and the caption gap are typed into RebarX's own file

**Evidence.**
- `MockO1A.cs:46-52` (`PadDip = 16`, `GapDip = 16`, `LeastCellDip = 72`, `CaptionGapDip = 4`), used at `:121` and `:208-209`.
- `SKILL.md:162-164`: a mock «never types a value into the mock's own styles».
- Precedent: `PageArea.cs:328-329` holds C's padding (px-6, 24).
- The body is already a shared part, `PlaceKeepingPanel`.
- Left in the module, the values would be built twice (owner, 2026-12-13).

**Fix.** Move p-4 and gap-4, with their citations, and the scroll-bar-aware row layout into `PlaceKeepingPanel` or D3 in `SidePaneParts`.

### SHOULD-4 (axis 1): Supabase's own product answers 4d: «blank» is S and «keep» is the departure

**Evidence.**
- sheet.md:54 says «the rest is the study's own».
- `BucketFilePickerColumn.tsx:372-373`: a folder click runs `setSelectedFilePreview(undefined)`.
- `BucketFilePickerPreviewPane.tsx:121` and `StorageExplorer/PreviewPane.tsx:130`: `if (!file) return null`.

**Fix.** Class blank as S, and show keep as a departure side by side. The owner still chooses.

### SHOULD-5 (axis 1): twelve rows use classes outside S/T/M/R/G/N

**Evidence.**
- The classes used:
  - «as approved»: :50, :52;
  - «O»: :57, :62, :63, :65;
  - «as built»: :58;
  - «study-backed …»: :54–:56, :59;
  - «the session's own»: :60.
- `SKILL.md:113-129, 135-136`: every N is resolved before the mock is shown.
- :65 rests on the coordinator's ruling -7944715267, which itself leaves the placement to the owner at stage 6. Only #1167 -7888806639 is the owner's word.
- `CaptionGapDip = 4` cites `gap-1`, but the card it cites puts its text 16 below the image (`p-4`, `OverviewLearnMore.tsx:137`). `gap-1` sits only between title and description, at `:138`.

**Fix.**
- Give every row one of S/T/M/R/G/N; the owner's answers are M rows.
- Close the 4 with a source or the owner's choice.
- Call the coordinator's ruling what it is.

### SHOULD-6 (axis 7; also 1): the captions name a section in a way found nowhere else, classed R with no rule behind it, and every caption wraps with «·» at a line's end

**Evidence.**
- `MockO1A.cs:194-195` builds «Section A-A», then the bars joined by « · ».
- The accessible name is «Section A, P1» (`RebarXDrawingTab.cs:731`).
- An R needs one of the two rules documents (profile:71-73). Concept pages govern nothing (profile:60-61). The O1 answer chose a place, not words.
- The log has `captionLines: 3` everywhere: «Section A-A» / «20H25 ·» / «H12@100» (`review/A/p1-1100-sections.png`).

**Fix.**
- One name for each section, in both the caption and the accessible name, with its source, or put it to the owner as N.
- The bars one to a line, with no separator (as `ElevationScene.cs:405-411` labels each zone on its own).

### SHOULD-7 (axis 7; also 1): D2's heading and the blank sentence describe what is not on screen, at counts of 0 and 1

**The heading.**
- «Elevation and sections · P3» stands over one section in piles-b02, and over no drawing in every left-out state (heading at (1246,200)–(1460,211)).
- The words are the old view switch's label (`RebarXDrawingTab.cs:49`) turned into a title (`MockO1A.cs:55, 244`).

**The blank.**
- 4d blank shows «Elevation and sections» over «Nothing to draw yet.» while P1–P3 all draw.
- The sentence gives no way on.
- `copywriting.mdx:148-154`: headings describe the page.
- `:156-172`: «Explain what's missing, then how to add it»; «Include the action».
- `empty-states.mdx:31` asks for the initial state «in the same presentation as the list when there is data».

**Fix.**
- A heading that holds at 0, 1 and many: one that does not count drawings, or the type alone, since D1 already says «Drawing».
- No drawing nouns over a left-out type.
- For «*», words saying the row has no type yet and how to give it one.

### OPTIONAL-1 (axis 7): the elevation's title lines repeat the type, mix notations, and use an unexplained «vertical 0.27»

These lines are already built and shared with the A1 sheet (`RebarXSheet2.cs:358`).

**Evidence.**
- `ElevationScene.cs:412-415`; `Title` at `:551-556`.
- «P1 · rings H20 @ 2.00 m» is in metres and spaced; the labels beside it write «H12@100», in millimetres and unspaced.
- «drawn 4× as tall as wide · vertical 0.27».
- The title pair alone sets the floor: 364 with it, 258 without.

**Fix.** One notation, explain or drop the factor, leave the mark to D2, and put it to the owner with the floor it saves.

### OPTIONAL-2 (axis 2): in the dark pack the body's scroll bar keeps Windows' light track

**Evidence.**
- (240,240,240) beside (38,38,36) at x 927–948 in `final/...-clay-dark-o1a-types-p1-600x400.png`.
- It ships already.
- `TableEditor.cs:877` uses `ThemeApi.SetDarkParts`.

**Fix.** `PlaceKeepingPanel` takes the dark look, with a T row.

### OPTIONAL-3 (axis 1): four citations point at the wrong place

- sheet.md:55 cites `RebarXDrawingTab.cs:671`; FirstDrawn is at `:728` (`:678` at 827fd12d).
- `MockO1A.cs:51` cites `OverviewLearnMore.tsx:137` for gap-1; it is at `:138`.
- sheet.md:53 says Cage is «not drawn yet».
- sheet.md:51 takes the «·» from the options page, though the product's own strings use it (`ElevationScene.cs:554`).

### Not an issue: the cited source holds
- D1 «Drawing» (#900 -7868319099, «أعتمد الجزء الرابع»).
- D2's ⌄ (`WindowButtons.cs:183`).
- The pane follows the page (`PreviewPane.tsx:118-122`, Microsoft's sentence verbatim).
- The elevation fitted whole (`PreviewPane.tsx:78` `bg-contain`). The height rule is the study's, since Supabase's box is a fixed `h-56` (`:150`).
- The spiral band (-7948907845).
- Colour T through P3.
- Names T.
- The padding and gap values.
- D2 names the item shown (`sheet.mdx:25` and three Studio sheets).

**Count:** 2 MUST, 7 SHOULD, 3 OPTIONAL.
