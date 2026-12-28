# RebarX Settings · Layout A

An offline, working design for [#1948](https://github.com/muhammadbayoumi/Xadd-in/issues/1948). Open [index.html](index.html) in Edge or Chrome from a local checkout. The page and pictures are for the owner's review. No workbook, add-in or web service is involved. Reloading discards the edits.

## Try it

1. Choose **Cover** and **Bottom cover** in turn. Edit a value. The selected dimension changes in the sketch. Follow the pile types link in Reference to see P3's own value.
2. Type `lap` in **Find a setting**. Select a row, or press Enter to go to the topic. Escape clears the search. **Changed** narrows the list to project overrides. **Clear** leaves the input empty. The arrows at the top undo and redo changes, as do Ctrl+Z and Ctrl+Y.
3. In **Title block**, choose **Legal owner** just after **Project**. A blank selection shows Contractor under **If blank**. All six roles are available. Try Arabic in Project.
4. Choose **Needs review** in the example selector at the bottom. Open **Issues** and select an item to return to its input. In **Cage joints**, see the two groups of details in Reference. Only the three workbook choices are offered. Clearing a selection without a detail to refer to shows **Review required**.
5. Switch between Release and Debug and the four looks at the top. At 600 × 400 the topic list is above the editor. The book opens Reference. Switch to **Read-only** or **Read failed** to inspect those states. Changing the example starts a fresh preview.

6. Open **Warnings**. Select a group or search for a rule such as `Z-09`. Choose **Warnings off** in the footer to inspect two suppressed example warnings. Re-enable **Tight bar spacing** and follow the remaining count in Issues. Turning off an information message changes the number of choices off on this page and leaves the warning count unchanged.

## Pictures

| Appearance | Wide · 1100 × 640 | Narrow · 600 × 400 |
| --- | --- | --- |
| Clay light | [![Clay light at 1100 px](shots/clay-light-1100.png)](shots/clay-light-1100.png) | [![Clay light at 600 px](shots/clay-light-600.png)](shots/clay-light-600.png) |
| Clay dark | [![Clay dark at 1100 px](shots/clay-dark-1100.png)](shots/clay-dark-1100.png) | [![Clay dark at 600 px](shots/clay-dark-600.png)](shots/clay-dark-600.png) |
| Mint light | [![Mint light at 1100 px](shots/mint-light-1100.png)](shots/mint-light-1100.png) | [![Mint light at 600 px](shots/mint-light-600.png)](shots/mint-light-600.png) |
| Mint dark | [![Mint dark at 1100 px](shots/mint-dark-1100.png)](shots/mint-dark-1100.png) | [![Mint dark at 600 px](shots/mint-dark-600.png)](shots/mint-dark-600.png) |

[Cover and spacing at full width](shots/cover.png) · [Legal owner](shots/legal-owner.png) · [Legal owner at 600 px](shots/legal-narrow.png) · [Cage joints](shots/joints.png) · [Issues and a missing detail](shots/issues.png) · [Debug and the project grades](shots/grades.png)

[Warnings at full width](shots/warnings.png) · [Warnings at 600 px](shots/warnings-narrow.png) · [Warnings off in Issues](shots/warnings-issues.png)

## Checks

Run these in this directory. Only the optional browser check needs Playwright and Microsoft Edge.

- `python -B -X utf8 check_settings.py` compares the page with the table, its tests, the party roles, D1.7, the warning rules and the pinned colour packs, as they were at the baseline `723e5d27`. It needs a clone that holds that commit. CI does not run it: the code goes on, and this page stays what was approved.
- `python -B -X utf8 check_preview.py` uses an offline browser, tests interactions and recreates the pictures in `shots/`. It visits 42 Release rows and 55 Debug rows plus 60 warning rows in each build for each of the eight views above. It checks that the selected row and its drawing or warning controls exist and that the layout fits horizontally.

## Reference map

The owner picked the 24 December design for this page in [the design review](https://github.com/muhammadbayoumi/Xadd-in/issues/1948#issuecomment-8126208902). The content floor for RebarX remains the [v26 study](../2026-12-16-piles-module-concept-v26/v26.html) under Oxygen decision 0037. Layout A groups one record into topics. The approved frame follows decision 0029. The icon paths, sketch annotations, colour blends, pane widths and sample picker here are study treatments for review. The images show the browser prototype.

| Element | Source | Treatment |
| --- | --- | --- |
| 1 · Frame, topic row, icon spacing, keyboard focus | [Approved frame](../../../platform/pages/2026-12-26-web-window-frame/README.md), [window styles](../../../../platform/mbi.window.web/app/src/frame/frame.css) | M · Owner mandate for the desktop window. The study toolbar exposes preview choices only. |
| 2 · Colour roles, light and dark | [Oxygen v0.1.5](../../../../oxygen.json), [generated packs](../../../../platform/mbi.platform/DesignSystem/Generated/OxygenTokens.g.cs) | M · Clay and Mint (Supabase). Segoe UI follows the shell. |
| 3 · Side index, centre sketch, three columns, Reference | [24 December study](https://github.com/muhammadbayoumi/Xadd-in/tree/5faff527d97848156bfee5b10c23e261cd9c3c00/docs/rebarx/pages/2026-12-24-settings-standards) and [layout A](https://github.com/muhammadbayoumi/Xadd-in/issues/1948) | M · Owner preference for Settings. The drawing follows focus. Drawing has no competing tab here. |
| 4 · Editable values, choices, units, blanks, fixed values | [RebarXTables](../../../../modules/rebarx/mbi.rebarx.project/RebarXTables.cs), [RebarXSettings](../../../../modules/rebarx/mbi.rebarx.pages/RebarXSettings.cs), [RebarXDerived](../../../../modules/rebarx/mbi.rebarx.pages/RebarXDerived.cs) | T · Native HTML fields. Single supported codes and fixed rows are plain text. Empty inputs do not contain a default. |
| 5 · Legal owner and the D1.7 details | [Owner decision](https://github.com/muhammadbayoumi/Xadd-in/issues/1557#issuecomment-7971087046), [catalog](../../../../modules/rebarx/mbi.rebarx.project/Settings/Approved.xml) | M · Product definitions. The preview includes Legal owner ahead of #2592. Detail support and a saved project choice have separate meanings. |
| 6 · Search, changes, issues, links and narrow navigation | [Claude's review](https://github.com/muhammadbayoumi/Xadd-in/issues/1948#issuecomment-8126208902) | Proposal · Proposed interactions for review. The short list above the table takes the place of the index in small windows. |
| 7 · Warnings | [Owner brief](https://github.com/muhammadbayoumi/Xadd-in/issues/1948#issuecomment-8143177360), [the seven groups](https://github.com/muhammadbayoumi/Xadd-in/issues/2633), [protected rules](https://github.com/muhammadbayoumi/Xadd-in/issues/2644), [PileRules](../../../../modules/rebarx/mbi.rebarx.core/Issues.cs) | M · All 60 rules. Proposed wording, group picker, recommended column and example counts for review. |

## What the data represents

The baseline is `723e5d27`. The 38 Release columns and 13 Debug additions are placed once each. Legal owner is an extra preview field. Steel density, bar mass and minimum lap are three fixed reference rows. The projection and unit keep their respective headers. The design groups do not change column order in the workbook.

`data.js` captures the table definitions, the starting row, blank choices, section sources and the results of `RebarXSettings.LapSource` on .NET 8. The sample grade pairs cover blank steel, B500B and 420 with blank concrete, C30/37, C35/45 and C40/50. An unfamiliar pair has no captured answer. No design calculation runs in JavaScript.

Tower A is an illustrative record. CJ-01 is its example reference for the combined spiral detail. The preview leaves a new joint selection empty. The underlying starting row currently writes Lap. The study keeps that legacy behavior separate from the choice of connection when no detail has been supplied. It uses the [gallery](../../../../tools/gallery/TableEditorSamples.cs) lap and P3 cover examples with sample edits to show overrides. Stock length uses [the product's empty-cell message](../../../../tests/RebarX.UI.Tests/CellFaultsTests.cs). The row states, issues and affected types are examples for the design. The future host must provide actual override flags, validation, grade results and affected pile types. The Pile types link opens the example subset inside this preview.

**Warnings** previews the future Warning choices column. All 17 protected rules remain visible and 43 choices are editable. Z-09 shows the three planned choices, including the proposed extra detail for small differences. The five information rules do not add to the warning count. Warning rows show the message and when it appears in place of a dimension sketch. The Warnings off example supplies P-06 on two types and S-01 on one. The footer and Issues count each suppressed warning rule in those sample findings once. The group header counts all choices switched off. Real filtering and storage belong to #2644 and the later window integration. This page changes neither the project nor any result.

No product build, integration, release or engineering decision is part of this page.
