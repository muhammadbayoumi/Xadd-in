# The web window's Piles page beside concept v26 and the approved frame (#2340)

The whole page as the real window draws it, in Clay and Mint, light and dark, at 1100 × 640 and 600 × 400. Beside it stand [concept v26](../2026-12-16-piles-module-concept-v26/v26.html)'s Piles page and [the approved frame](../../../platform/pages/2026-12-26-web-window-frame/README.md). Every row of the three v26 lists has a word here: it matches, or it is settled, to the owner, or filed.

**What the page shows.** `Tower A.xlsx`, which the test makes from v26's own project: the piles A-01 to A-03, B-01 and B-02, with v26's types and zones. So both pictures hold the same numbers. Four of the five piles are too short for their cages, and that warning is right. One picture has `Five hundred.xlsx`, 500 made-up piles. Both files are made in `tests/Gallery.Tests/PilesPage.cs`. No Excel is open.

| | 1100 × 640 | 600 × 400 |
|---|---|---|
| Clay, light | [![Clay, light, 1100](sheets/clay-light-1100.png)](sheets/clay-light-1100.png) | [![Clay, light, 600](sheets/clay-light-600.png)](sheets/clay-light-600.png) |
| Clay, dark | [![Clay, dark, 1100](sheets/clay-dark-1100.png)](sheets/clay-dark-1100.png) | [![Clay, dark, 600](sheets/clay-dark-600.png)](sheets/clay-dark-600.png) |
| Mint, light | [![Mint, light, 1100](sheets/mint-light-1100.png)](sheets/mint-light-1100.png) | [![Mint, light, 600](sheets/mint-light-600.png)](sheets/mint-light-600.png) |
| Mint, dark | [![Mint, dark, 1100](sheets/mint-dark-1100.png)](sheets/mint-dark-1100.png) | [![Mint, dark, 600](sheets/mint-dark-600.png)](sheets/mint-dark-600.png) |

Each sheet has the built page at the left, v26 in the middle and the frame at the right, at two thirds of their size. v26 is never lower than 600. The frame draws the page Pile types, so only what stands round the page is compared with it.

## In short

| | Rows of the lists |
|---|---|
| Match | 39 |
| Settled | 46 |
| To the owner | 40 |
| Filed | 11 |
| Nothing to compare on this page | 15 |
| Of the page Settings alone | 64 |

These 215 rows come down to the 43 differences below. Some differences stand in no list: v26 has nothing there, or the pictures found them.

**What has to be mended first,** by the table in #2340 (2.39, the window opened from Excel, is in already by [#2439](https://github.com/muhammadbayoumi/Xadd-in/pull/2439), so this counts for Gate 2):
- **[#2533](https://github.com/muhammadbayoumi/Xadd-in/issues/2533), point 1.** A number is cut, and it reads as another one.

**[#1554](https://github.com/muhammadbayoumi/Xadd-in/issues/1554#issuecomment-8130718886)** is the drawing's own (`ElevationScene.cs`), not the page's: a section's letter lies on a level's number in the elevation. `The_page_stands_whole` holds labels apart in the plan alone, as #2340's rule 4 says.

**What does not hold it up:** the questions to the owner, points 2 and 3 of [#2533](https://github.com/muhammadbayoumi/Xadd-in/issues/2533), [#2538](https://github.com/muhammadbayoumi/Xadd-in/issues/2538), [#2539](https://github.com/muhammadbayoumi/Xadd-in/issues/2539), what phase 3 brings, and the two questions on numbers that Gate 2 asks with [#1395](https://github.com/muhammadbayoumi/Xadd-in/issues/1395).

**To be drawn again after [#2393](https://github.com/muhammadbayoumi/Xadd-in/issues/2393):** the top row. The page draws the window's three buttons from then on. It changes the eight sheets, and the close-ups `title`, `typeface`, `top-row` and `window-buttons`.

## The differences

Sizes are CSS px. Colours are Clay's, light, unless the row says more. Press a close-up to see it at its real size.

### Filed

| | Rows | v26 | Here | Close-up | Why |
|---|---|---|---|---|---|
| 1 | PS-19, PS-X14 | `No piles yet. Add one, or leave the table empty: the schedule then uses each type's typed count.` | `No piles yet.` | [![5-empty-table](faults/5-empty-table.png)](faults/5-empty-table.png) | [#2539](https://github.com/muhammadbayoumi/Xadd-in/issues/2539). [Ruling 6](https://github.com/muhammadbayoumi/Xadd-in/issues/1644#issuecomment-7973764542) keeps v26's words for an empty list |
| 2 | LK-17 | v26 has the words semibold and no plus, as ours. The frame has them regular, with a plus | Semibold (600), no plus | [![add-pile-words](crops/add-pile-words.png)](crops/add-pile-words.png) | [#2538](https://github.com/muhammadbayoumi/Xadd-in/issues/2538), point 1: as the approved frame, the newer of the two |
| 3 | PS-A19, PS-S9, PS-S15, LK-12 | 20 px between the heading and the table, 14 between blocks. The frame has 9 between the button and the table | 0 between the button and the table, 8 between the banner and the button | [![add-pile-gap](crops/add-pile-gap.png)](crops/add-pile-gap.png) | [#2538](https://github.com/muhammadbayoumi/Xadd-in/issues/2538), point 1 |
| 4 | in no list | −2.50 whole | −2.5 at rest: the column of the bin covers the end of the number, and nothing shows it. With 500 piles only the minus is left | [![number-cut](crops/number-cut.png)](crops/number-cut.png) | [#2533](https://github.com/muhammadbayoumi/Xadd-in/issues/2533), point 1 |
| 5 | in no list | No letter on a level | The letter C of a section lies on the level 10.00 | [![letter-on-level](crops/letter-on-level.png)](crops/letter-on-level.png) | [#1554](https://github.com/muhammadbayoumi/Xadd-in/issues/1554#issuecomment-8130718886) |
| 6 | in no list | Cut-off and Toe whole beside the plan, in a card of about 414 px | With the plan open at 1100 neither can be read, in a card of 418 px. The page opens with the pane closed, and all eight columns show then | [![units](crops/units.png)](crops/units.png) | [#2543](https://github.com/muhammadbayoumi/Xadd-in/issues/2543) |
| 7 | in no list | No edge for a fault | A fault's edge of 2 px stands at the edge of the table, and the bar of the current row at the first cell, 34 px from it. They are meant to stand in one place | [![current-row](crops/current-row.png)](crops/current-row.png) | [#2542](https://github.com/muhammadbayoumi/Xadd-in/issues/2542) |
| 8 | PS-B4 | No line between columns | A line after the first column while the table is scrolled sideways. It runs through the words "New pile" | [![new-pile-line](crops/new-pile-line.png)](crops/new-pile-line.png) | [#2533](https://github.com/muhammadbayoumi/Xadd-in/issues/2533), point 2 |
| 9 | PS-B5 | One line under the header | Darker over the column of the bin: 181, 179, 179 there and 207, 206, 206 beside it | [![header-line](crops/header-line.png)](crops/header-line.png) | [#2533](https://github.com/muhammadbayoumi/Xadd-in/issues/2533), point 3 |
| 10 | LK-01, LK-05 | Minimize, maximize and close in the top row, as in the frame | Not there: the window still has Windows' own title bar | [![window-buttons](crops/window-buttons.png)](crops/window-buttons.png) | [#2393](https://github.com/muhammadbayoumi/Xadd-in/issues/2393). **To be drawn again after #2393** |

### To the owner

| | Rows | v26 | Here | Close-up | Why |
|---|---|---|---|---|---|
| 11 | in no list | No choice of several cells | One rectangle: filled, with one ring round it | [![selection](crops/selection.png)](crops/selection.png) | Group 1 in [#2340](https://github.com/muhammadbayoumi/Xadd-in/issues/2340) |
| 12 | in no list | Nothing | The reason of the current cell, in words, 8 px under the table | [![fault-in-words](crops/fault-in-words.png)](crops/fault-in-words.png) | Group 1 in [#2340](https://github.com/muhammadbayoumi/Xadd-in/issues/2340) |
| 13 | PS-14, PS-C5, PS-X16, LK-40 | Every value in `#141413` | The words of a row with a warning in `#5A4815`, but on the current row, where they are `#141413` to be read on its shade ([#2128](https://github.com/muhammadbayoumi/Xadd-in/issues/2128)), and an edge of 2 px at its left. In Mint light the words stay black, since that colour is 3.1:1 there | [![fault-colour](crops/fault-colour.png)](crops/fault-colour.png) | Group 1 in [#2340](https://github.com/muhammadbayoumi/Xadd-in/issues/2340) |
| 14 | PS-21 | An empty ring | A dot of 3 px in the middle of each ring | [![plan-dot](crops/plan-dot.png)](crops/plan-dot.png) | Group 1 in [#2340](https://github.com/muhammadbayoumi/Xadd-in/issues/2340) |
| 15 | PS-04, PS-05, PS-51, PS-C13, PS-C14, PS-C15, PS-C16, PS-C17, PS-C18, PS-B8, PS-T4, PS-T7, PS-T9, PS-T10, PS-T11, PS-A11, PS-A15, PS-S2, PS-S5, PS-S7, PS-S14, LK-13, LK-14, LK-16 | `INPUT writes RebarX_Piles`, the heading `Piles`, and a paragraph with Add pile beside it. They take the 150 px over the table | The banner that nothing is saved, and Add pile. The heading stands in the top row alone | [![over-the-table](crops/over-the-table.png)](crops/over-the-table.png) | Group 2 in [#2340](https://github.com/muhammadbayoumi/Xadd-in/issues/2340) |
| 16 | PS-22, PS-C30, PS-T20, PS-X25, LK-30 | Two lines of words under the plan | None | [![plan-note](crops/plan-note.png)](crops/plan-note.png) | Group 2 in [#2340](https://github.com/muhammadbayoumi/Xadd-in/issues/2340) |
| 17 | in no list | Nothing | `New, not saved yet` under the table, while the cursor is on a pile that Add pile has just made | [![added-pile](crops/added-pile.png)](crops/added-pile.png) | Group 3 in [#2340](https://github.com/muhammadbayoumi/Xadd-in/issues/2340#issuecomment-8131401521): the word "saved" under a banner that says nothing is saved |
| 18 | PS-16, PS-S20, PS-X1, LK-27, LK-44, LK-45 | A × on every row, always, in `#5E5D59`, reached by Tab | A bin, on the current row and on the row under the pointer only, in `#141413`. Tab does not stop at it | [![row-button](crops/row-button.png)](crops/row-button.png) | Group 4, found here: the owner chose the place, [at the end of the row as in v26](https://github.com/muhammadbayoumi/Xadd-in/issues/1698#issuecomment-7980693728), and the page has that. A bin in place of the ×, and that it hides, stand only in [#2323](https://github.com/muhammadbayoumi/Xadd-in/issues/2323), rule 5, as a departure. Its colour is filed: [#2538](https://github.com/muhammadbayoumi/Xadd-in/issues/2538), point 2 |

The other three sentences of group 3 are in no picture: nothing in these states brings them up.

### Settled

| | Rows | v26 | Here | Close-up | Why |
|---|---|---|---|---|---|
| 19 | PS-01, LK-03 | `Xadd-in / Modules / RebarX` over `Piles` | `Tower A / Piles` | [![title](crops/title.png)](crops/title.png) | [The approved frame](https://github.com/muhammadbayoumi/Xadd-in/issues/1969#issuecomment-8095263006). **To be drawn again after #2393** |
| 20 | LK-04 | ⋯ and Activity. The frame has Open in Excel, Save and Export PDF too | Empty | [![top-row](crops/top-row.png)](crops/top-row.png) | Each comes with its use ([the approved frame](https://github.com/muhammadbayoumi/Xadd-in/issues/1969#issuecomment-8095263006); [#1969](https://github.com/muhammadbayoumi/Xadd-in/issues/1969), phase 3). **To be drawn again after #2393** |
| 21 | PS-03, LK-06, LK-07, LK-08 | Modules, RebarX and its six pages, under Input and Output | The project Tower A, Piles, Input, and one page. New and Projects, which the frame has over the projects, are not there yet | [![sidebar-pages](crops/sidebar-pages.png)](crops/sidebar-pages.png) | The projects: [the approved frame](https://github.com/muhammadbayoumi/Xadd-in/issues/1969#issuecomment-8095263006). The other pages, New and Projects come with their use: [#1969](https://github.com/muhammadbayoumi/Xadd-in/issues/1969), phase 3 |
| 22 | LK-10 | No number beside Piles | 5, the number of piles | [![sidebar-count](crops/sidebar-count.png)](crops/sidebar-count.png) | [The approved frame](https://github.com/muhammadbayoumi/Xadd-in/issues/1969#issuecomment-8095263006) has the number there |
| 23 | PS-02, PS-23, PS-24, PS-B12, PS-X4, PS-X5, LK-33 | Plan, Details, Help, and Issues with 7. A press on a header opens Help and marks the column | Drawing and Plan. Plan is the second here and the first in v26, and it is still the one that opens on Piles. No Help yet | [![tabs](crops/tabs.png)](crops/tabs.png) | [#1969](https://github.com/muhammadbayoumi/Xadd-in/issues/1969), phase 3; Details and Help are [#1681](https://github.com/muhammadbayoumi/Xadd-in/issues/1681). Issues gets no number: [the owner](https://github.com/muhammadbayoumi/Xadd-in/issues/1438#issuecomment-7982205608) |
| 24 | PS-20, LK-32 | `Site plan` over the plan, and the pane open at first | No name. The pane is closed until it is opened | [![pane-name](crops/pane-name.png)](crops/pane-name.png) | [The approved frame](https://github.com/muhammadbayoumi/Xadd-in/issues/1969#issuecomment-8095263006): no name is said twice over a tab with one button. [Closed at first](https://github.com/muhammadbayoumi/Xadd-in/issues/1969#issuecomment-8087482762) |
| 25 | PS-26, LK-34, LK-35 | The last action, Calculate, and `1 error` | Empty | [![status-line](crops/status-line.png)](crops/status-line.png) | Calculate comes with the bar schedule, in phase 3 ([#2338](https://github.com/muhammadbayoumi/Xadd-in/issues/2338)). The frame has no line for the last action |
| 26 | PS-06, LK-24 | Only in the paragraph | In the headers | [![units](crops/units.png)](crops/units.png) | The list calls it better than v26 (PS-06) |
| 27 | PS-09 | After Toe: Cap top | After Toe: On key plan, and Cap | [![columns](crops/columns.png)](crops/columns.png) | The owner: [the caps have a table of their own](https://github.com/muhammadbayoumi/Xadd-in/issues/788#issuecomment-7836615841), and [a column for the key plan](https://github.com/muhammadbayoumi/Xadd-in/issues/736#issuecomment-7834837007) |
| 28 | PS-12, PS-13 | `512 347.400`, `−2.50` | `512347.400`, `-2.50` | [![numbers](crops/numbers.png)](crops/numbers.png) | Asked once, at Gate 2, with [#1395](https://github.com/muhammadbayoumi/Xadd-in/issues/1395) |
| 29 | PS-10, PS-B11, PS-X2 | ▶, a shade over the whole row, and a bar of 3 px at the left edge of the table | No arrow. The shade and the bar of 3 px start at the first cell, 34 px in from the edge of the table | [![current-row](crops/current-row.png)](crops/current-row.png) | [#1887](https://github.com/muhammadbayoumi/Xadd-in/issues/1887#issuecomment-7997082923), and [the edge of a fault wins over the bar](https://github.com/muhammadbayoumi/Xadd-in/issues/1698#issuecomment-7980521223) |
| 30 | PS-A2 | No sign on a pile. The numbers end 8 px from the end of their column | A sign on Cut-off and on Toe where the pile is too short for its cage (P-05). The numbers of these two columns end 28 px from the end, for the sign | [![fault-sign](crops/fault-sign.png)](crops/fault-sign.png) | The core's rule, in today's window too. The sign: [#1887](https://github.com/muhammadbayoumi/Xadd-in/issues/1887). In v26, A-03 and B-01 stand under Issues |
| 31 | PS-18 | Add pile copies the last pile and names it N-06. A press on the last line does the same | Add pile copies the last pile and leaves its name blank: a row on a yellow ground, not on the plan and not counted beside Piles until it has a name. The last line starts empty | [![added-pile](crops/added-pile.png)](crops/added-pile.png) | [The ruling on #1719](https://github.com/muhammadbayoumi/Xadd-in/issues/1719#issuecomment-7982008235) |
| 32 | PS-C29, PS-X24 | The ring is filled, with a black line of 3 px. The other lines and names are `#141413` | The ring and the name in the colour of the pack, `#AE5630`, not filled. The others are `#2B2B2B` | [![chosen-pile](crops/chosen-pile.png)](crops/chosen-pile.png) | The owner, [the chosen shape](https://github.com/muhammadbayoumi/Xadd-in/issues/623#issuecomment-7799821637) and [the colours of a drawing](https://github.com/muhammadbayoumi/Xadd-in/issues/149#issuecomment-7769594435) |
| 33 | PS-A18, PS-S8 | At the top of the pane, 12 px from its sides | In the middle of the pane, which it fills | [![plan-place](crops/plan-place.png)](crops/plan-place.png) | [The approved frame](https://github.com/muhammadbayoumi/Xadd-in/issues/1969#issuecomment-8095263006) gives the drawing the whole pane |
| 34 | in no list | The names lie over each other | Hidden until there is room, and counted | [![crowded-names](crops/crowded-names.png)](crops/crowded-names.png) | [#2144](https://github.com/muhammadbayoumi/Xadd-in/issues/2144) |
| 35 | PS-T1, LK-42 | Poppins for headings | Segoe UI | [![typeface](crops/typeface.png)](crops/typeface.png) | [#1644](https://github.com/muhammadbayoumi/Xadd-in/issues/1644#issuecomment-7982497083). **To be drawn again after #2393** |
| 36 | PS-C3, PS-C4, PS-C11, LK-39, LK-41 | Header `#F3F1EA`, its words `#5E5D59`; in dark `#1F1E1D` | Header `#F4F4F3`, its words `#3D3D3A`; in dark `#262624` | [![table-colours](crops/table-colours.png)](crops/table-colours.png) | [The packs' roles, after the owner's answer](https://github.com/muhammadbayoumi/Xadd-in/issues/1698#issuecomment-7980782972) |
| 37 | LK-21 | Long bars black, spiral orange, rings blue | Long bars brown-red, spiral magenta, rings teal | [![drawing-colours](crops/drawing-colours.png)](crops/drawing-colours.png) | The owner, [#149](https://github.com/muhammadbayoumi/Xadd-in/issues/149#issuecomment-7769594435) |
| 38 | LK-18 | The chosen type is black with light words | The chosen type is a raised white button | [![type-choice](crops/type-choice.png)](crops/type-choice.png) | [The approved frame](https://github.com/muhammadbayoumi/Xadd-in/issues/1969#issuecomment-8095263006) |
| 39 | LK-46 | Scrolls away with the others | Stays, with a line after it | [![first-column](crops/first-column.png)](crops/first-column.png) | [#2127](https://github.com/muhammadbayoumi/Xadd-in/issues/2127), rule 7, as today's window does ([#1850](https://github.com/muhammadbayoumi/Xadd-in/issues/1850)) |
| 40 | in no list | No button | Fit, over the plan and over a drawing | [![pane-name](crops/pane-name.png)](crops/pane-name.png) | The owner, [#149](https://github.com/muhammadbayoumi/Xadd-in/issues/149#issuecomment-7769594435), question 3 |
| 41 | in no list | Nothing | `Not on the plan: C-01 (no Easting or Northing)` over the plan, while a new pile has no place yet |  | [#2150](https://github.com/muhammadbayoumi/Xadd-in/issues/2150), rule 2. It says what the plan leaves out, and v26 leaves it out without a word |
| 42 | PS-A10 | The star starts 9 px from the edge of the table | 15 px: it stands in the middle of its column | [![star](crops/star.png)](crops/star.png) | Small: [the coordinator](https://github.com/muhammadbayoumi/Xadd-in/issues/2340#issuecomment-8131459077) leaves it as built |
| 43 | PS-B15 | Lines of 1.25 px, dashes of 3 and 3 | Lines of 0.94 px, dashes of 6 and 4 | [![plan-lines](crops/plan-lines.png)](crops/plan-lines.png) | Small: [the coordinator](https://github.com/muhammadbayoumi/Xadd-in/issues/2340#issuecomment-8131459077) leaves it as built |

**Matched** (a difference of this list, mended by a pull request): none yet.

## Every row of the three lists

The lists are older than this page and were written of today's window. 18 of the rows that match were marked there as a gap (PS-C2, C6, C7, B1, B2, B3, T2, T3, T14, T19, A3, S3, S6, S13, S19, X3, X13, X27). The web window's table, cursor and plan closed them ([#2265](https://github.com/muhammadbayoumi/Xadd-in/issues/2265), [#2304](https://github.com/muhammadbayoumi/Xadd-in/issues/2304), [#2131](https://github.com/muhammadbayoumi/Xadd-in/issues/2131)). A row with more than one difference stands at the one that is least settled.

**[Piles, elements](https://github.com/muhammadbayoumi/Xadd-in/issues/1644#issuecomment-7973464321)**, 52 rows

| | How many | Rows |
|---|---|---|
| Match v26, or the frame where the list asks for it | 5 | PS-07, PS-08, PS-11, PS-17, PS-52 |
| settled | 13 | PS-01, PS-02, PS-03, PS-06, PS-09, PS-10, PS-12, PS-13, PS-18, PS-20, PS-23, PS-24, PS-26 |
| to the owner | 7 | PS-04, PS-05, PS-14, PS-16, PS-21, PS-22, PS-51 |
| filed | 1 | PS-19 |
| Nothing to compare on this page | 2 | PS-15, PS-25 |
| Rows of Settings alone | 24 | PS-27, PS-28, PS-29, PS-30, PS-31, PS-32, PS-33, PS-34, PS-35, PS-37, PS-38, PS-39, PS-40, PS-42, PS-43, PS-44, PS-47, PS-48, PS-49, PS-50, PS-36, PS-41, PS-45, PS-46 |

**[Piles, look](https://github.com/muhammadbayoumi/Xadd-in/issues/1644#issuecomment-7973465530)**, 117 rows

| | How many | Rows |
|---|---|---|
| Match v26, or the frame where the list asks for it | 27 | PS-C2, PS-C6, PS-C7, PS-B1, PS-B2, PS-B3, PS-T2, PS-T3, PS-T14, PS-T19, PS-T22, PS-A1, PS-A3, PS-A4, PS-A5, PS-A6, PS-A9, PS-A17, PS-S1, PS-S3, PS-S6, PS-S13, PS-S19, PS-X3, PS-X13, PS-X27, PS-X30 |
| settled | 16 | PS-B15, PS-A10, PS-C3, PS-C4, PS-C11, PS-C29, PS-B11, PS-B12, PS-T1, PS-A2, PS-A18, PS-S8, PS-X2, PS-X4, PS-X5, PS-X24 |
| to the owner | 25 | PS-S20, PS-X1, PS-C5, PS-C13, PS-C14, PS-C15, PS-C16, PS-C17, PS-C18, PS-C30, PS-B8, PS-T4, PS-T7, PS-T9, PS-T10, PS-T11, PS-T20, PS-A11, PS-A15, PS-S2, PS-S5, PS-S7, PS-S14, PS-X16, PS-X25 |
| filed | 6 | PS-B4, PS-B5, PS-A19, PS-S9, PS-S15, PS-X14 |
| Nothing to compare on this page | 3 | PS-X17, PS-X28, PS-X29 |
| Rows of Settings alone | 40 | PS-C19, PS-C20, PS-C21, PS-C22, PS-C23, PS-C24, PS-C25, PS-C26, PS-C27, PS-C28, PS-C31, PS-C32, PS-B9, PS-B10, PS-B14, PS-T5, PS-T6, PS-T8, PS-T12, PS-T16, PS-T17, PS-T18, PS-T21, PS-A7, PS-A12, PS-A13, PS-A14, PS-A16, PS-S4, PS-S10, PS-S16, PS-S17, PS-S18, PS-S21, PS-X18, PS-X19, PS-X20, PS-X21, PS-X22, PS-X23 |

**[The frame and the pane](https://github.com/muhammadbayoumi/Xadd-in/issues/1644#issuecomment-7973467581)**, 46 rows

| | How many | Rows |
|---|---|---|
| Match v26, or the frame where the list asks for it | 7 | LK-02, LK-09, LK-11, LK-22, LK-25, LK-43, LK-47 |
| settled | 17 | LK-03, LK-04, LK-06, LK-07, LK-08, LK-10, LK-18, LK-21, LK-24, LK-32, LK-33, LK-34, LK-35, LK-39, LK-41, LK-42, LK-46 |
| to the owner | 8 | LK-13, LK-14, LK-16, LK-27, LK-30, LK-40, LK-44, LK-45 |
| filed | 4 | LK-01, LK-05, LK-12, LK-17 |
| Nothing to compare on this page | 10 | LK-15, LK-19, LK-20, LK-23, LK-26, LK-28, LK-29, LK-36, LK-37, LK-38 |

## Draw everything again

In PowerShell, from the root of the repository. `<folder>` is a new folder outside it.

```
dotnet build tests/Gallery.Tests -c Release -m:2
$env:MBI_WRITE_PICTURES = '<folder>'
powershell -NoProfile -ExecutionPolicy Bypass -File docs/platform/pages/2026-12-18-window-audit/hidden-run.ps1 -Exe (Get-Command dotnet).Source -TimeoutSec 900 -Arguments "test tests/Gallery.Tests -c Release --no-build --nologo --filter FullyQualifiedName~The_page_stands_whole"
node docs/rebarx/pages/2026-12-27-web-piles-page/shot.mjs <folder>
```

- The test takes 2 to 4 minutes and opens its windows on a desktop of their own, so nothing shows on the screen. It writes 54 pictures. These were taken on a screen at 125 %.
- The script takes about 2 minutes. It needs Node, Edge, and the network for v26's typefaces. It empties `sheets/` and `crops/` first.
- `crops.json` has one line for each close-up. A box is x, y, width and height in the window's own pixels.
- `faults/` is not drawn by the script. It holds the pictures of the issues, and the table with no pile.
