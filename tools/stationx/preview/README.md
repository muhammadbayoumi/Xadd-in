# StationX developer preview

Run the StationX project and Alignment pages in the shared WebView2 window without starting Excel or installing an add-in. This Windows host uses .NET Framework 4.8 and the WebView2 Runtime. For the packaged preview, extract the entire zip and drop the example workbook onto `StationX.Preview.exe`.

## Project window

The packaged preview uses the project host from [#2774](https://github.com/muhammadbayoumi/Xadd-in/pull/2774) at `b45464d5e` in an isolated build. That revision includes the pending editor, project list and file dialog work. Use **New** or **Projects** to open or switch between workbooks. Ctrl+N, Ctrl+O and Ctrl+S work through the shared frame. Save as and Close project are in the menu beside the title.

## Build from source

In a disposable checkout of the project host revision above, overlay this branch's `modules/stationx` and `tools/stationx` folders. Build the web assets there before compiling the preview with the .NET SDK. Keep the generated files in that checkout only. The packaged preview already includes them. The preview project selects the shared host when both WindowProjects and WindowFiles are present. Against the earlier window it still builds in single-project mode, where Save as creates a new workbook and recovery is unavailable.

```powershell
Push-Location platform/mbi.window.web/app
npm ci --ignore-scripts
npm run build
Pop-Location
dotnet build tools/stationx/preview/StationX.Preview.csproj -c Release
$preview = '.\tools\stationx\preview\bin\Release\net48\StationX.Preview.exe'
& $preview
```

With no argument the project window shows Projects or recovered work. To open a specific StationX workbook, pass its path as the only argument.

```powershell
& $preview 'C:\Projects\StationX.xlsx'
```

## Try the plan

The bundled `StationX-Curve.xlsx` example has four elements. The alignment runs from 1+000.000 to 1+360.000. Select row 3 to highlight the right-hand arc, then select **Results** to see both ends, or **Curves** for its centre and signed deflection. **Inputs** returns to the editable table. All views keep the source rows in file order. StationX computes the alignment in ascending No. order.

## Explore the side pane

- Select the arc in row 3 and open **Details** for the station range, centre, radii, coordinates and directions. Select a start setting for an overview.
- Open **Help** and move between Length, Start radius and Turn. The first card explains the selected field. Try the same in **Results** and **Curves**.
- Enter 0 for a length and leave the row. Choose **Issues** or the count at the bottom. Selecting an issue takes you to the input when the row can be identified. A separate button can apply an available single-cell correction. Use Undo to restore the previous value. StationX skips ambiguous destinations and leaves renumbering to you.

Choose **Add numbered row** for a new row numbered above the largest existing No. Use **Add element** or paste for a specific number, including one between existing numbers. A straight takes only a length. An arc needs a start radius and turn. An optional end radius must match. For a clothoid, leave the radius blank at a tangent. Deflections are positive clockwise. The grid and station intervals follow the extent of the alignment. The scale bar zooms with the drawing.

To see a change, set the first length to 90 m and finish the edit. The end station moves to 1+370.000. Undo restores the four original elements. **Report** shows the current summary, coordinates, curve details and checks. Incomplete geometry leaves a diagnostic report until the inputs are corrected.

## Start from an empty project

Set the start station to 1000, E to 500000, N to 2500000 and azimuth to 0. In Alignment, enter these elements in metres. Leave empty radius cells blank.

| No. | Type | Length | Start radius | End radius | Turn |
| --- | --- | --- | --- | --- | --- |
| 1 | Straight | 100 | | | |
| 2 | Arc | 50 | 300 | 300 | Right |
| 3 | Clothoid | 60 | 300 | | Right |

The final station is 1210.000 at E 500018.024, N 2500208.117. Select an element to highlight it in the Plan side pane, or pick its line to return to the row.

## Save a project

Use a dedicated StationX workbook. **Save** rebuilds the current file from the project tables and a fresh **StationX Report**. Extra sheets and formatting will be lost. **Save as…** changes the active project to the copy. A new project asks for a file name on its first save. Each project has independent changes, history, file version and save state. The shared window asks the editor to finish a pending cell before saving or closing. The preview has no live Excel connection.

The preview refuses workbooks with missing StationX tables, unreadable cells or formulas in the project tables. An unsupported table layout blocks saving. Window settings last for the session. Logs, WebView2 data and recovery copies are kept in `%LOCALAPPDATA%\StationX.Preview\ProjectWindow`. Use Save to keep your work. Recovery can bring back unsaved edits already received by the project after an interrupted session.

## Export a drawing

In **Output → Drawing**, use **Export PDF** or its menu **Export CAD (DWG + DXF)**. All three formats use the exact A3 sheet in the preview. CAD units are paper millimetres and the sheet is marked NTS. For survey coordinates in metres use Results or the workbook report. The printed sequence shows the first six elements on long alignments. The report lists them all.

The host stages every member of the export together, asks before replacing existing targets and includes a separate warnings PDF when there are domain warnings. The export status expires after four seconds. Export leaves the workbook's saved state unchanged.
