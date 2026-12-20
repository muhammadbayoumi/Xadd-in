# RebarX T6, O1: where the A1 sheet and its Export live in the mbi window (2026-12-20)

This page puts O1 of study #1167 (plan #1106, T6) to the owner. The question is where RebarX's A1 sheet goes, and where the «Export PDF ▾ Export CAD (DWG + DXF)» split button goes, in the mbi window. The page draws three options. Each is drawn twice as the whole window, to scale, in both Clay light and Mint light, with a numbered marker on every Export:
- **A (recommended).** The side pane's Drawing tab shows the working elevation and section beside the input pages, and the selection crosses both ways (#310 -7881637742, step 3). Output › Drawing is the A1 sheet, with the Export split in A2.2. v20's ⤢ Move to › Expand › Sheet tab is retired. This gives one Export. Its reasons: one sheet has one place; the canvas' designed home is a pane tab (`platform/mbi.platform/Drawing/DrawingCanvas.cs:15`); and the deliverable sits under Output.
- **B.** v20 is kept exactly. The sheet is on Output › Drawing and also on the side pane's Expand › Sheet tab, and each has its own Export. This gives two Exports.
- **C.** The Drawing page has its own tabs, Scenes | Sheet, with Export on the Sheet tab. The side pane has no Drawing tab. This gives one Export.

Artifact: https://claude.ai/artifact/H7UKg6HzjxdhtpJVoqjy1f (slug 827984d9-3301-4514-917c-1f1c1be28ed6), created 2026-12-20. The owner's answer goes here and on #1167.

## Rebuild

    python -I docs/rebarx/pages/2026-12-20-t6-sheet-placement/build.py

The builder reads every value it draws from the repository:
- the window's sizes: `WindowSizes.cs`, `PageTree.cs`, `TopRow.cs`, `SidePaneParts.cs`, `CaptionButtons.cs`, `PageArea.cs`, `Sidebar.cs`;
- the colours: Oxygen v0.1.0's packs in `OxygenTokens.g.cs`, laid over the background as `WindowTheme.From` does;
- RebarX's page titles: `RebarXContent.cs` with `RebarXTables.Words`;
- the window's words: `WindowWords.cs`;
- the side pane tab names: the v26 README;
- the Export words: `docs/rebarx/phase2-approval-sheet.md`;
- the A1 sheet's paper and columns: the study, and step 1's builder through `2026-12-18-drawing-sheet-block-sizes/build.py`.

The page's "Where each value comes from" list names each source. The builder lays the window out by `WidthShare`'s rule, and then checks the page. It writes nothing, and exits 1, when any of these fails:
- every number in the page's text must be tied to a value it put;
- every part and text must lie inside its window's frame;
- every text must fit its box, measured with Segoe UI from `C:/Windows/Fonts`;
- no two texts may overlap, and no marker may overlap a text;
- the A2.1 title must fit its room;
- the parts' widths must add up to the window's;
- there must be no external request.

`overlap.js` is the `mbi-ask` skill's layout check. It is inlined into the page and runs again when the page loads.

## Values not in the repository

- **Window size.** The window first opens at 0.75 of the monitor's work area (`PlacementRules.FirstOpenShare`), so it has no fixed shipped size. The page uses the RebarX gallery scenario's 1100 × 640 (`tools/gallery/RebarXScenarios.cs:27`).
- **The split button's ▾ part.** The repository has no split button yet. The page uses WinForms' `DropDownButtonWidth` default of 11, plus 4 on each side.
- **Session's own.** The side pane's tab font size (taken as 14, the window's text) and the inner tabs' and picker's heights (32 and 28) are the session's own choices.
- **Not drawn.** The icons are drawn as plain squares. The tree's count signs and the account name are left out. Rows below the tree's foot (the line and Settings) scroll, and are not drawn.
