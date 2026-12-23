# #1556: the box beside the code, in the gallery

These are the pictures the owner confirms the box from (mbi-design stage 6). They were drawn again after the stage 5 review on #1627.

They show RebarX's Settings page as the host builds it (`RebarXScenarios.OpenTakingData`):
- in Clay light and Clay dark;
- at the window's default size, 1100 × 640, and at its smallest, 600 × 400 (`WindowSizes.MinimumWidth` and `MinimumHeight`);
- at 150 %, the capture machine's system DPI of 144 (`shots/capture.json`).

| State | What it shows | Pictures |
|---|---|---|
| Ticked, a new project's value | Windows' check box, ticked | `shots/RebarX-clay-<pack>-data-settings-box-ticked-<size>.png` |
| Cleared (FALSE) | The box, cleared | `…-box-cleared-<size>.png` |
| Blank, ticked by its fallback | The box ticked, as a new project writes it | `…-box-blank-<size>.png` |
| Neither TRUE nor FALSE ("Yes") | Windows' mixed box. The row's label is in the error colour, and the error is listed above the sections. | `…-box-wrong-<size>.png` |
| The workbook read-only | Windows' disabled box: the table takes no press | `…-box-readonly-<size>.png` |
| The box current | The box selected, as a click leaves it | `…-box-focused-<size>.png` |

`<pack>` is `light` or `dark`, and `<size>` is `1100x640` or `600x400`. `shots/capture.json` records the Windows build, the DPI awareness and each picture's result. `shots/markers.md` holds the markers.

## Measured, from the drawn colours

The stage 5 review on #1627 measured these. WCAG 1.4.11 asks 3:1 of the parts that identify a state.

| Where | Measured | Verdict |
|---|---|---|
| Light: ticked box's edge, against the row | 5.99:1 | Passes. |
| Light: cleared box's border, against the row | 5.79:1 | Passes. |
| Dark: ticked box's edge (#005FB8 on #262624) | 2.4:1, under 3:1 | The state still reads: the tick holds 5.21:1 on its fill. |
| Dark: cleared box | — | Windows draws its light square. This is row 11 of #1627, the owner's to see. |
| Current box, on the selection (#0078D7): ticked fill | 1.4:1 | The state still reads: the tick holds 5.21:1 on its fill. |
| Current box, on the selection: cleared border | 1.36:1 | The state still reads: the cleared box's light fill holds 4.05:1. |
| The wrong state's red label | 8.7:1 light, 6.1:1 dark | Passes. |

## How they were made

They were made on `claude/jolly-allen-9fcc70`, with the states in `tools/gallery/RebarXScenarios.cs`. For the run only, the gallery's catalog was narrowed to the box's states (this was never committed):

```csharp
public static readonly IReadOnlyList<Scenario> All = RebarXScenarios.All().Where(s => s.State.Contains("-data-settings-box")).ToList();
```

Then, from the repository's root, in PowerShell 7:

```powershell
dotnet build tools/gallery/mbi.gallery.csproj -c Release
& docs\platform\pages\2026-12-18-window-audit\hidden-run.ps1 -Exe "<root>\tools\gallery\bin\Release\net48\mbi.gallery.exe" -Arguments "--capture <root>\docs\rebarx\pages\2026-12-22-box-1556\shots"
```

The capture runs on a hidden desktop, so no window opens on the owner's screen (#1316). A state the capture does not reach fails the capture and gives no picture:
- the read-only box must take no press;
- the current box must be current and selected.

## Not pictured

- **100 % and 200 %.** The capture machine's display is at 150 %.
- **The keyboard's focus.** The capture desktop never makes the window active, so no control there takes the keyboard's focus (#1640). The current box is pictured as a click leaves it, selected. With the keyboard, Windows also draws its dotted focus rectangle around the cell.
- **A contrast theme.** The gallery has no contrast pack. Windows draws the box there, as it draws every check box.
