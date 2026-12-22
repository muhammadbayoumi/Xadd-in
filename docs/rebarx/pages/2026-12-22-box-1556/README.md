# #1556: the box beside the code, in the gallery

The pictures the owner confirms the box from (mbi-design stage 4): RebarX's Settings page as the host builds it
(`RebarXScenarios.OpenTakingData`), in Clay light and Clay dark, at the window's typical size (1100 × 640) and, for the
focused state, at its narrowest (700 × 480), at 100 %.

| State | Light | Dark |
|---|---|---|
| Ticked, a new project's value | `shots/RebarX-clay-light-data-settings.png` | `shots/RebarX-clay-dark-data-settings.png` |
| Cleared (FALSE) | `shots/RebarX-clay-light-data-settings-box-cleared.png` | `shots/RebarX-clay-dark-data-settings-box-cleared.png` |
| Blank, ticked by its fallback | `shots/RebarX-clay-light-data-settings-box-blank.png` | `shots/RebarX-clay-dark-data-settings-box-blank.png` |
| Neither TRUE nor FALSE ("Yes"): no box, the row says why | `shots/RebarX-clay-light-data-settings-box-wrong.png` | `shots/RebarX-clay-dark-data-settings-box-wrong.png` |
| The box current, both sizes | `shots/RebarX-clay-light-data-settings-box-focused-*.png` | `shots/RebarX-clay-dark-data-settings-box-focused-*.png` |

`shots/capture.json` records the Windows build, the DPI awareness and each picture's result; `shots/markers.md` the
markers.

## How they were made

On `claude/jolly-allen-9fcc70` with the states in `tools/gallery/RebarXScenarios.cs`, the gallery's catalog narrowed for the
run only (never committed) to

```csharp
public static readonly IReadOnlyList<Scenario> All = RebarXScenarios.All().Where(s => s.State.Contains("-data-settings")).ToList();
```

then, from the repository's root:

```powershell
dotnet build tools/gallery/mbi.gallery.csproj -c Release
powershell -File docs\platform\pages\2026-12-18-window-audit\hidden-run.ps1 -Exe "<root>\tools\gallery\bin\Release\net48\mbi.gallery.exe" -Arguments "--capture <root>\docs\rebarx\pages\2026-12-22-box-1556\shots"
```

The capture runs on a hidden desktop, so no window opens on the owner's screen (#1316).

Not pictured: 150 % and 200 % (no display at those scales on this machine) and a contrast theme (the gallery has no
contrast pack); Windows draws the box there, as it draws every check box.
