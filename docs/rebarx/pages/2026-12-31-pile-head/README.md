# Pile head in RebarX Settings

Open **Settings → Pile head**. A single elevation follows the selected row. **Enlarge** keeps the draft and text selection. The distances illustrate the settings. The drawing has no scale and does not evaluate a particular cage.

![Projection measured from cut-off](shots/head.png)

## Projection and embedment

Enter 60 for **Bar projection** and select **mm** beside it. The number stays at 60 when you change the unit. **Clear** followed by **Apply** uses development length (Ld). One **Undo** restores the number and the unit together. A projection of zero ends at cut-off.

| [Select a unit](shots/head-unit.png) | [Measure embedment](shots/head-embed.png) |
| --- | --- |
| ![Diameter or millimetres](shots/head-unit.png) | ![125 mm between cut-off and cap soffit](shots/head-embed.png) |

## Spiral and rings

**First spiral and ring** controls the start below cut-off. **Extend spiral into cap** controls the separate reinforcement above cut-off. The automatic length ends 75 mm below the shortest projecting end. Actual placement also depends on the cage zones.

Enter a height and turn the extension off. The field keeps the number and becomes read-only. Turn the extension on to edit that height again.

| [Set a height](shots/head-height.png) | [Keep the height with the extension off](shots/head-off.png) |
| --- | --- |
| ![450 mm measured from cut-off](shots/head-height.png) | ![The previous height stays visible](shots/head-off.png) |

## Reproduce

On Windows with WebView2, run `dotnet test tests/Gallery.Tests/Gallery.Tests.csproj -c Release --filter FullyQualifiedName~PileHeadSettingsTests`. Set `MBI_WRITE_PICTURES` to an empty directory to capture the walkthrough. The tests use temporary projects.
