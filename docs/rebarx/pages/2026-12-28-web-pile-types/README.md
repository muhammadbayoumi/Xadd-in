# Pile types beside v26 and the approved frame (#2497)

On page build 18 (`c9e6e313d`), **P1 takes 16 actions and P2 takes 4**. The first ties the [entry walk](../2026-12-23-entry-walk/report.md). The second saves 12 actions because Add copies the dimensions. The five elevations checked against Sheet 2 agree on the shared labels. The small window can scroll the selected type out of sight.

## The pictures

From left to right, Tower A.xlsx in the gallery, [concept v26](../2026-12-16-piles-module-concept-v26/v26.html), then the [approved frame](../../../platform/pages/2026-12-26-web-window-frame/README.md) for the shell. Click through for full size. Drawing is open. v26 stops shrinking at 600 high. The gallery calls Mint `supabase`. The concept uses local fallback fonts where its web fonts are unavailable offline.

| Look | 1100 × 640 | 600 × 400 |
|---|---|---|
| clay light | [![clay-light 1100](sheets/clay-light-1100.png)](sheets/clay-light-1100.png) | [![clay-light 600](sheets/clay-light-600.png)](sheets/clay-light-600.png) |
| clay dark | [![clay-dark 1100](sheets/clay-dark-1100.png)](sheets/clay-dark-1100.png) | [![clay-dark 600](sheets/clay-dark-600.png)](sheets/clay-dark-600.png) |
| mint light | [![mint-light 1100](sheets/mint-light-1100.png)](sheets/mint-light-1100.png) | [![mint-light 600](sheets/mint-light-600.png)](sheets/mint-light-600.png) |
| mint dark | [![mint-dark 1100](sheets/mint-dark-1100.png)](sheets/mint-dark-1100.png) | [![mint-dark 600](sheets/mint-dark-600.png)](sheets/mint-dark-600.png) |

[Refused Diameter](sheets/refused.png) · [Add before typing](sheets/new-row.png) · [P4 and the copy banner](sheets/banner.png) · [Right end](sheets/end.png) · [Checks](sheets/checks.png) · [Pitch](sheets/pitch.png) · [One type](sheets/last.png) · [After removal](sheets/empty.png)

The state pairs use Clay light at 1100 × 640. Where v26 has no equivalent, its ordinary table or nearest step stands alongside. Its pitch is unchanged. The gallery uses #2340's three types, zones and five piles on a disposable copy. The typed counts are blank there. Only `--web-projects` uses the real project and saving (PR #2821). The test compares the file bytes again after close.

## Keys and time

The old harness could not start here. Its no-restore build gave NETSDK1004 for the missing assets file. The limit below is the report's count, **not a fresh measurement**. The gallery starts with the new Tower A copy cleared of every input row. Each burst goes to the real browser without waiting between keys. The test reads both rows back, including the three fields left blank.

| Row | Actions in order | Characters | Other | Total |
|---|---|---:|---:|---:|
| P1, case 01 | Open Pile types, Add, P1, Tab, 1200, Tab, Tab past Cover, 9000, Enter | 10 | 6 | 16 |
| P2 | Add, P2, Enter | 2 | 2 | 4 |

With **60 types**, the slowest keys took **9.9, 16.6 and 18.6 ms** in three rounds. The machine was loaded and these times may be high. Each of the 27 samples must be below **50 ms**. As in #2340, time runs from keydown to the message posted from the next animation frame. Drawing is closed. Each round replaces P1's Diameter and checks the stored value.

| ms | Ctrl+Home | Right | 1 | 2 | 0 | 1 / 2 / 3 | Tab | Tab | Enter |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 | 2.3 | 3.7 | 9.9 | 5.1 | 4.6 | 4.0 | 9.5 | 9.4 | 4.8 |
| 2 | 16.6 | 3.8 | 10.5 | 4.4 | 4.2 | 6.2 | 13.9 | 6.9 | 5.9 |
| 3 | 12.0 | 7.7 | 11.7 | 10.3 | 5.9 | 4.5 | 12.8 | 11.1 | 18.6 |

## Gate 2, check 3

The test reads SVG text separately from the pane on Pile types and the Drawing page's print layout. It checks the chosen mark and takes section letters from the elevation, excluding the sheet border. Case 11 has a separate sections sheet. The cut letters occur twice each on Sheet 2. All five pairs say CAP TOP −0.575 and SOFFIT −2.075. The pane gives depths in metres from cut-off. Sheet 2 gives individual zone lengths in mm. All have H20 rings every 2.00 m over 9000 mm. Absolute cut-off and toe levels printed only on the sheet have no matching pane label to check.

| Case and type | Pane depths (m) | Longitudinal bars and lengths (mm) | Spiral and lengths (mm) | Cuts |
|---|---|---|---|---|
| 01 P1 | 0, 9 | 12 H25 × 9000 | H12@150 × 9000 | A |
| 11 P1 | 0, 3, 4.5, 6, 9 | 12 then 6 H25 × 4500 each | H12@100, @150, @100 × 3000 each | A–D |
| 12 P1 | 0, 9 | 12 H25 × 9000 | H12@150 × 9000 | A |
| 12 P2 | 0, 9 | 8 H25 × 9000 | H12@150 × 9000 | A |
| 12 P3 | 0, 9 | 16 H25 × 9000 | H12@150 × 9000 | A |

**#2470.** Change the first P1 spiral pitch from 100 to 148. [Checks](sheets/checks.png) goes from 3 to 4 warnings. [Cage](sheets/pitch.png) keeps 148 and signs the cell. Z-07 says the spiral uses 145 mm over the first 3000 mm. The test checks the severity, count, sign and tooltip.

## Differences and dispositions

**Filed** (PT-X1, PT-X26). Open Tower A at 1100 × 640, go from Piles to Pile types, open Drawing on P1 and shrink to 600 × 400 without touching the table. [The table starts at P2](sheets/clay-light-600.png) with the new line at the bottom while P1 remains selected in Drawing. Scroll up to see P1. This recurred in Clay light and varied between runs in Mint. Keep the current row visible on resize. The word checks allow scrolled content, so they pass here. **Filed** as [#2824](https://github.com/muhammadbayoumi/Xadd-in/issues/2824). No product fix in this comparison.

**Filed** (PT-15, in part). At 1100 × 640 with Drawing open, Pile count reads `…` on every row. v26 and the frame show it whole. The sign in Cage length and the bin's column take the room. It is the same loss as on Piles, so it stands on [#2543](https://github.com/muhammadbayoumi/Xadd-in/issues/2543).

**Filed** (in no list). Removing a type that piles still use says nothing on the page. v26's status line says `P2 removed · its 2 piles in Piles now name no type (V-04)`. [#2826](https://github.com/muhammadbayoumi/Xadd-in/issues/2826).

**Filed** (in no list). At 600 × 400 the Drawing pane shows only [the top of the pile](sheets/clay-light-600.png), about 7 of P1's 18 metres. v26 and the frame fit the whole pile. [#2827](https://github.com/muhammadbayoumi/Xadd-in/issues/2827).

**Coming** covers work outside this page. Details, Help and Issues (#2661, PR #2809), the route from a new type to Cage (PR #2730), guide sketches (#2814, #2815) and Settings (#1948) are accounted for below. The four **to the owner** rows give recommendations. Shared table choices stay with [#2340](../2026-12-27-web-piles-page/README.md).

### Every row of the three lists

[Elements](https://github.com/muhammadbayoumi/Xadd-in/issues/1644#issuecomment-7973456546) · [Colours, borders, type and alignment](https://github.com/muhammadbayoumi/Xadd-in/issues/1644#issuecomment-7973458096) · [Spacing and states](https://github.com/muhammadbayoumi/Xadd-in/issues/1644#issuecomment-7973459433). Ranges are inclusive. The 39 elements and 145 look and state IDs include 25 shell-only IDs. Split rows cover the content part. Measurements use CSS px unless specified.

| Disposition | Rows | v26 and the built page |
|---|---|---|
| settled | PT-01, PT-38 | [Title](sheets/clay-light-1100.png). The frame uses Tower A / Pile types and drops Tower A at 600. No page actions in that row. Recognize again has no More menu on this copy (#2340 rows 22–23). |
| coming | PT-02, PT-10, PT-33–37, PT-C26, PT-B8, PT-X12, PT-X13, PT-X27 | Drawing opens beside Plan and Issues. No count, header help cursor, chosen underline, column cards, Excel strip or interactive tooltips from Help. Details, Help and Issues work belongs to #2661 and PR #2809. The guide sketches belong to #2814 and #2815. |
| settled | PT-03, PT-A3, PT-A25, PT-A26, PT-S1, PT-S17 | [Order](sheets/clay-light-1100.png). The copy banner, Add and card occupy the width. The button ends on the card edge. The frame puts 9 px below it instead of 14 (−5), with 8 px after the banner. Removing the introductory blocks changes all following tops (#2340 row 9). |
| settled | PT-04, PT-07, PT-C27–30, PT-B16, PT-T8–10, PT-A20, PT-A23, PT-S2, PT-S4, PT-S6 | No INPUT, writes, code name, PILES pill or count explanation. No associated ink, insets or gaps. Carry forward #2340 question 2 as directed by #2497. The owner’s answer is not assumed. |
| to the owner | PT-06, PT-C33, PT-T12, PT-A22, PT-S5 | [Legend](sheets/clay-light-1100.png). Both the frame and v26 explain typed, inherited and derived. Build 18 omits all three. I recommend the frame’s compact key alongside Add where it fits, using the table’s italic inherited value with ↓ and italic result. It explains the arrow without another paragraph. |
| settled | PT-05, PT-19–23, PT-C20, PT-C31, PT-C32, PT-B6, PT-B17, PT-T4, PT-T11, PT-A16, PT-A21, PT-X20, PT-X31 | #1132 and #344 defer Ld, Critical a, Projection P, Embedment, Clear below top and Toe setback. No Later paragraph, tag, dashed edges, italic headings or cage-only blanks to reproduce. See [right end](sheets/end.png). Settings is coming in #1948. |
| settled | PT-08, PT-A4, PT-B13 | Plus before the words, right above the card. The wording Add pile type follows the frame. [Add](sheets/new-row.png) starts a row with a blank mark. The name is entered by the user. |
| settled | PT-09, PT-B4, PT-B5, PT-S10, PT-X25, PT-X26 | The card scrolls internally. The frame adds a labelled * New pile type line and a rule above it. Type and the bin stay put with dividers over scrolled cells (#2127 and #2533). At 1100 Pile count is cut, at 600 Cage length is cut. A partial number becomes … . At the [right end](sheets/end.png) Mass per pile loses the start of its heading behind Type. Words may clip under frozen cells (#2340 rows 42, 47–48). Widths follow the new headings, signs and available room. |
| settled | PT-11, PT-A9 | Type replaces Mark, as in the frame and workbook. Still first, left aligned. No row header. |
| matched | PT-12, PT-X14 | Diameter (mm), 1200, 900, 600. Whole right-aligned digits with no separator. [A letter is refused](sheets/refused.png) with the reason below the card (#2340 question 1b). |
| settled | PT-13, PT-C9, PT-C10, PT-T6, PT-X15, PT-X30 | Cover is 75 ↓ in every row. Inherited cells use italic digits and the pack’s tertiary foreground (#73726C in Clay light) instead of upright #6B6A64. Row warning and selection can override the colour. The frame shows this style. No Later override tooltip to compare. |
| settled | PT-14, PT-A12 | Cage length (mm) and 18000, 14000, 10000 follow the frame. Grouping, including v26’s 18,000, belongs with #1395 at Gate 2. |
| settled, but for the room above | PT-15, PT-C11, PT-C14, PT-A13, PT-X16, PT-X17 | [Pile count](sheets/checks.png) follows the frame. Blank counts derive 2, 2, 1 in italics. v26 puts typed 24, 16, 30 in amber-dot badges. A typed value here stays visible and P-06 warns on disagreement (#1377 Q1). The Tower copy has no such disagreement. |
| settled | PT-16, PT-A14 | #1607 puts the results after Pile count. [Mass per pile (kg)](sheets/end.png) is italic, one decimal, 1724.7, 638.0, 184.7 against 1,700.0, 623.9, 175.1. The gallery calculates from the project. The concept’s example weights are not a reference calculation. |
| to the owner | PT-17 | [Totals](sheets/checks.png). Mass (kg) uses one decimal and the effective count. The ordinary [P1 row](sheets/end.png) gives 3449.4 kg for two piles. v26 gives 40.80 t for 24 despite showing 2. Keep the effective count under #1377. I recommend keeping kg in both mass columns, so the two can be compared at a glance. Each is rounded by itself: P2 shows 638.0 for one and 1275.9 for two. The choice of display unit remains the owner’s. |
| to the owner | PT-18, PT-C12, PT-C13, PT-C15, PT-C16, PT-B14, PT-B15, PT-T7, PT-A15, PT-A19, PT-S7, PT-S15, PT-X18, PT-X19 | [Checks](sheets/checks.png). v26 has dotted OK and 1 error pills. The ordinary [three rows](sheets/end.png) show 3 warnings, 4 warnings, 1 warning in italic text. No pill fill, dot, internal spacing or success tone here. I recommend keeping explicit counts, including warnings, without adding a green role. This sample has no clean or error result to measure. The refused edit is a separate state. |
| settled | PT-24 | Bottom cover (mm) follows Checks, with 75 ↓. It is an existing input. The matching example number alone cannot establish that it is v26’s deferred Toe setback. |
| settled | PT-25, PT-A17, PT-S11, PT-S12, PT-X2, PT-X9 | [Delete](sheets/last.png). A centred bin on the current or hovered row occupies a fixed 34 px column with zero cell padding. v26 always shows × in about 45 px. The bin is outside Tab order. A click removes the row immediately. Carry forward #2340 question 4. |
| to the owner | PT-X11, PT-X21, PT-X29 | [One type left](sheets/last.png) and [after the click](sheets/empty.png). v26 disables ×. The bin removes even P3 and shows No pile types yet. I recommend allowing an empty table so a mistaken first type can be discarded. Keep the neutral empty text. |
| settled | PT-26, PT-B7, PT-C18, PT-X1, PT-X3, PT-X4 | [Selection](sheets/clay-light-1100.png). Click selects a cell. Typing and Enter edit or advance in the grid. The pointer and keyboard do not open Cage as v26 does. A 2 px warning edge replaces the usual 3 px current bar on P1 (#1698 and #2340 row 32). The cell focus ring belongs to the shell. |
| coming | PT-27, PT-C36, PT-T14, PT-A24 | No hint below the card about opening Cage. The route from a new type to Cage is coming in PR #2730. Do not promise row navigation or repeat the concept’s example-data disclaimer. |
| settled | PT-28 | [Drawing](sheets/clay-light-1100.png) identifies P1 with a type picker and elevation caption instead of P1 · Pile type. Selection follows the type (#2149 and the frame). |
| coming | PT-29, PT-30, PT-39 | The pane gives a scaled cage elevation with bar sizes, depths and section letters. v26’s labelled head, toe, dimension ticks and small source legend have no equivalent guide here (#2814, #2815). The pane and print comparison above checks what the product draws today. |
| settled | PT-31, PT-32 | No separate head checks, limits, rule sources or before → after schedule rows for the deferred head detail (#344). The Checks column reports actual findings. |
| settled | PT-X7 | [Before naming](sheets/new-row.png) the row has P3’s 600 and 10000. [After entering P4](sheets/banner.png) the banner names P3 as the source of bars and zones (#2496, #2724). Enter advances to the next line. New, not saved yet is #2340 question 3. Until the new row has a name the pane keeps the type it showed before, P2 in that picture, where v26 draws P4 at once. |
| settled | PT-C4, PT-C5, PT-C6, PT-T3 | Header fill, type and rule use pack roles. Clay light gives approximately #F4F4F3, #3D3D3A and #DEDDDD against #F3F1EA, #5E5D59 and #D3D2CB. Semibold 600 replaces CSS 500 (#1698 and #2340 row 39). |
| settled | PT-C8, PT-C19 | Current words stay dark. P2’s warning words use #5A4815 except in Mint light, where they stay dark for contrast (#2340 question 1c). P3’s ordinary ink uses #141413. |
| matched | PT-C2, PT-C3, PT-C7, PT-C17, PT-C37, PT-B1–3, PT-B18, PT-S8, PT-S9, PT-S16 | Clay light has a white card, thin edge, 12 px radius, header and rows 34 px high, light rules, a neutral grey selection (#EDEDED, as v26) and no row header. Mint takes the frame’s 8 px corners. |
| matched | PT-T1, PT-T2, PT-T5, PT-A6–8, PT-A10, PT-A11, PT-A18, PT-S3 | Segoe UI, tabular 13 px values and 12 px headings. Text starts left, numbers end right, with headers on the same side and vertically centred lines. The count is italic. Normal inset 8 px, reduced to 6 in tight mode. A warning sign reserves 20 more px before a number. |
| settled | PT-X22, PT-X23, PT-X28 | This copy has no Excel wait. Pending and deleting styles belong to the grid (#1644 ruling 7). No static chips, badges or note remain for hover checks. |
| settled | PT-C1, PT-C21–25, PT-C34, PT-C35, PT-B9–12, PT-T13, PT-T15, PT-A1, PT-A2, PT-A5, PT-S13, PT-S14, PT-S18, PT-X5, PT-X6, PT-X8, PT-X10, PT-X24 | Shell only (#306). Page ground and insets, shared buttons, focus, skeleton and empty-state styling follow the approved frame lane. The right panel of each rest sheet is the reference. No v26 verdict on these styles. |

### What was measured

The hidden WebView captured 1375 × 800 and 750 × 500 at 125%. The test checks the actual client size, two identical consecutive captures, sidebar/page/pane widths of 320/448/332 and 0/320/280, the #2340 text bounds, coverage and 4.5:1 contrast check, and an empty window log. It reuses the Release-only check by reflection because the shared test files are outside this task. The overlap check specific to Plan does not check intersections between elevation labels.

In the original Clay light image at x = 508, the top edge at y = 200 and header rule at 243 are #DEDDDD. The header alternates #F3F3F3 and #F4F4F4. The selected fill alternates #EDEDED and #EEEEEE. Rules at 285, 327 and 370 sample #CFCECE, #DEDDDD and #DEDDDD, with white between unselected rows. Heights of 42–43 device px agree with 34 × 1.25. The sizes and roles above also use [table.css](../../../../platform/mbi.window.web/app/src/body/table/table.css). A 34 px row projects to 51 px at 150%. No Windows setting was changed. The checklist’s 150% ink widths and ±1 device px tolerances were not measured at that scale.

## Draw again

Run from the repository root with restored packages, Node and Edge. Use an empty temporary capture folder. Both processes run on the hidden desktop, one after the other. The first command builds Gallery.Tests only and the filter runs this class only.

```powershell
dotnet build tests/Gallery.Tests -c Release --no-restore -m:1
$env:MBI_WRITE_PICTURES = Join-Path $env:TEMP ([guid]::NewGuid().ToString())
$run = 'docs/platform/pages/2026-12-18-window-audit/hidden-run.ps1'
powershell -NoProfile -ExecutionPolicy Bypass -File $run -Exe (Get-Command dotnet).Source -TimeoutSec 900 -Arguments 'test tests/Gallery.Tests -c Release --no-build --no-restore -m:1 --filter FullyQualifiedName~PileTypesPageTests'
$shot = 'docs/rebarx/pages/2026-12-27-web-piles-page/shot.mjs'
powershell -NoProfile -ExecutionPolicy Bypass -File $run -Exe (Get-Command node).Source -TimeoutSec 900 -Arguments "$shot `"${env:MBI_WRITE_PICTURES}`" pile-types"
```

The script blocks HTTP and HTTPS for this page. It keeps the original captures in the temporary folder, writes the comparison sheets here and leaves the Piles pictures alone. Omitting the page argument retains #2340’s Piles mode.
