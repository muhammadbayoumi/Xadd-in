# StationX developer preview

Run the StationX project and Alignment pages in the shared WebView2 window without starting Excel or installing an add-in. This Windows host uses .NET Framework 4.8 and the WebView2 Runtime. For the packaged preview, extract the entire zip and drop the example workbook onto `StationX.Preview.exe`.

## Build A5 from source

The shared window batches its generated page files separately. A5 needs the current React sources for the facts and findings panes. In a disposable checkout, build those assets before compiling the preview with the .NET SDK. Keep the generated files in that checkout only. The packaged preview already includes them.

```powershell
Push-Location platform/mbi.window.web/app
npm ci --ignore-scripts
npm run build
Pop-Location
dotnet build tools/stationx/preview/StationX.Preview.csproj -c Release
$preview = '.\tools\stationx\preview\bin\Release\net48\StationX.Preview.exe'
& $preview
```

With no argument the preview creates an in-memory project. To open an existing StationX workbook, pass its path as the only argument.

```powershell
& $preview 'C:\Projects\StationX.xlsx'
```

## Try the plan

The bundled `StationX-Curve-A5.xlsx` example has four elements. The alignment runs from 1+000.000 to 1+360.000. Select row 3 to highlight the right-hand arc, then select **Results** to see both ends, or **Curves** for its centre and signed deflection. **Inputs** returns to the editable table. All views keep the source rows in file order. StationX computes the alignment in ascending No. order.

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

## Save a copy

Press Enter and move off the row to finish editing, then choose **Save as…** and give the project a new `.xlsx` name. Existing files are never replaced. Each save writes the StationX project tables and regenerates **StationX Report** in a fresh workbook. Unrelated sheets and formatting in a source workbook stay with the original file. Closing always asks for confirmation because unfinished cell edits may still be present. There is no automatic recovery.

The preview refuses workbooks with missing StationX tables, unreadable cells or formulas in the project tables. Saving is disabled for an invalid or unsupported table layout. Window settings last for the session. Logs and WebView2 data are kept in `%LOCALAPPDATA%\StationX.Preview`.
