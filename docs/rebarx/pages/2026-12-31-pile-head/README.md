# Pile head in RebarX Settings

Open **Settings → Pile head**. A single elevation follows the selected row. **Enlarge** keeps the draft and text selection. The distances illustrate the settings. The drawing has no scale and does not evaluate a particular cage.

![Projection measured from cut-off](shots/head.png)

## Projection and embedment

[مراجعة البروز بالعربية وصور مناسبة للموبايل](Bar-projection.ar.md)

The seven visible positions show a circular arrangement of twelve bars in elevation. The dimension runs from pile cut-off to the bar ends. The Ø25 example illustrates the meaning of **d** without setting a project diameter.

Enter 60 for **Bar projection** and apply it. The menu previews **60d** and **60 mm**. Choosing **mm** keeps the number 60 and changes the unit immediately. The number and unit are separate edits. **Esc** closes the menu and leaves the unit unchanged.

**Clear** followed by **Apply** uses development length (Ld). One **Undo** restores the cleared number and unit together. Entering zero ends the bars at cut-off and replaces the dimension with a callout.

[Edit a value](projection/head-edit-projection.png) · [Change the unit](projection/head-mm-projection.png) · [Use development length](projection/head-auto-projection.png) · [Set zero](projection/head-zero-projection.png) · [Set 1000 mm](projection/head-1000-projection.png)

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
