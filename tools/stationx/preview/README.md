# StationX developer preview

Run the StationX project and Alignment pages in the shared WebView2 window without starting Excel or installing an add-in. This Windows host uses .NET Framework 4.8 and the WebView2 Runtime. Build from the repository root with the .NET SDK.

```powershell
dotnet build tools/stationx/preview/StationX.Preview.csproj -c Release
$preview = '.\tools\stationx\preview\bin\Release\net48\StationX.Preview.exe'
& $preview
```

With no argument the preview creates an in-memory project. To open an existing StationX workbook, pass its path as the only argument.

```powershell
& $preview 'C:\Projects\StationX.xlsx'
```

## Try the plan

Set the start station to 1000, E to 500000, N to 2500000 and azimuth to 0. In Alignment, enter these elements in metres. Leave empty radius cells blank.

| No. | Type | Length | Start radius | End radius | Turn |
| --- | --- | --- | --- | --- | --- |
| 1 | Straight | 100 | | | |
| 2 | Arc | 50 | 300 | 300 | Right |
| 3 | Clothoid | 60 | 300 | | Right |

The final station is 1210.000 at E 500018.024, N 2500208.117. Select an element to highlight it in the Plan side pane, or pick its line to return to the row.

## Save a copy

Press Enter and move off the row to finish editing, then choose **Save as…** and give the project a new `.xlsx` name. Existing files are never replaced. Each save writes the StationX project tables to a fresh workbook. Unrelated sheets and formatting in a source workbook stay with the original file. Closing always asks for confirmation because unfinished cell edits may still be present. There is no automatic recovery.

The preview refuses workbooks with missing StationX tables, unreadable cells or formulas in the project tables. Saving is disabled for an invalid or unsupported table layout. Window settings last for the session. Logs and WebView2 data are kept in `%LOCALAPPDATA%\StationX.Preview`.
