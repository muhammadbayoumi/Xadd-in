# Laps & bundles in RebarX Settings

Open **Settings → Laps & bundles**. The three lap lengths start blank. The automatic values follow the project grades, and the diagram shows which diameters each value applies to. The drawing is illustrative and marked **Not to scale**.

![Automatic lap lengths on a new project](shots/laps.png)

## Try an override

Enter 72 for **Longitudinal lap**. Detail M follows the draft in diameters. **Enlarge** keeps the selection and draft intact. **Apply** saves the override to the project, and **Clear** followed by **Apply** restores the automatic values. Changing grades leaves an explicit override in place.

| [Edit a lap](shots/laps-edit.png) | [Change the grades with an override](shots/laps-override.png) |
| --- | --- |
| ![Preview 72d before applying](shots/laps-edit.png) | ![The typed override remains while automatic values change](shots/laps-override.png) |

## Compare the stagger options

The dimension runs between the starts of the two lap regions. Choose **One lap** or **1.3 laps** and compare it with the highlighted overlap. The locked **Minimum lap** applies to longitudinal and spiral laps.

![Stagger selection](shots/laps-dropdown.png)

## Reproduce

On Windows with WebView2, run `dotnet test tests/Gallery.Tests/Gallery.Tests.csproj -c Release --filter FullyQualifiedName~LapsSettingsTests`. Set `MBI_WRITE_PICTURES` to an empty directory to save the walkthrough. The tests create temporary projects.
