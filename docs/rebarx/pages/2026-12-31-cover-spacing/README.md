# Cover & spacing in the RebarX project window

First review round, 31 December 2026. Open **Settings → Cover & spacing** in a new RebarX project. Select a field to see its diagram. **Enlarge** keeps the draft and the selection in the field. **Enter** applies the value and **Esc** cancels the edit.

![Side cover in the project window](shots/window.png)

## Reading the example

The section and detail M use the reinforcement from case 16. The example is illustrative and marked **Not to scale**. Editing a field updates the dimension. The project keeps the original workbook column names.

| Field | What to check |
| --- | --- |
| Side cover | The dimension runs from the pile face to the outside of the spiral. Clearing the value leaves it to each pile type. |
| Bottom cover | The dimension runs from the cage end to the pile toe. Clearing the field shows the 75 mm default while keeping the field blank. |
| Minimum clear spacing | Both sketches show the gap between the nearest edges. A rejected blank offers to restore the last accepted value. |
| Lap clear spacing | The shared settings dropdown changes the highlighted grouping. Use default returns to the project's default rule. |

| [Light theme](shots/light.png) | [Bottom cover draft in a narrow window](shots/bottom-detail.png) | [Lap clear spacing](shots/dropdown.png) |
| --- | --- | --- |
| ![Side cover in light mode](shots/light.png) | ![Enlarged toe detail with 85 mm typed](shots/bottom-detail.png) | ![Open lap spacing dropdown](shots/dropdown.png) |

## Reproduce

On Windows with WebView2, run `dotnet test tests/Gallery.Tests/Gallery.Tests.csproj -c Release --filter FullyQualifiedName~CoverSettingsTests`. Set `MBI_WRITE_PICTURES` to an empty output directory to capture the walkthrough. The tests use temporary projects.
