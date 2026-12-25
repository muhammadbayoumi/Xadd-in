# MBI Window settings · Appearance

[Open the local study](index.html#code) in a browser after checking out this folder. It has no package install, service or account connection. All choices reset when the page reloads. The two window backgrounds are native gallery captures using fixture data.

[Open list](theme-picker.png) · [Independent light and dark previews](code-mixed.png)

## What to try

1. Open Appearance, scroll to Code and open the selector above the light sample. Search for **mbi-mint** or **mbi-clay**. Use the arrows and Enter to apply the selection, or Escape to leave it alone.
2. Choose a different theme above the dark sample. The choices affect their own code samples. The section list stays fixed and General → Theme still controls the surrounding sheet. The samples use illustrative palettes.
3. Change the code font and size. Both examples follow those choices. Search the settings for a palette name to find the Code row.
4. Drag the divider and try the small layout. The sheet starts with a 220 logical pixel index. The example switches for conversation features are for layout review only.

## Project boundary

This is the shared MBI Window sheet in [the platform work](https://github.com/muhammadbayoumi/Xadd-in/issues/961). RebarX project settings and workbook data stay separate.

| Area | Integration path |
| --- | --- |
| Hosting | The existing [SettingsSheet](../../../../platform/mbi.platform/Window/SettingsSheet.cs) supplies its header, Sections and Body. The native dim and focus return are tracked in [#1044](https://github.com/muhammadbayoumi/Xadd-in/issues/1044). The account menu and keyboard entry follow in [#1045](https://github.com/muhammadbayoumi/Xadd-in/issues/1045). |
| Appearance | Keep system, light and dark on the host theme path. The browser follows its system preference, whereas the native host follows Office and Windows. [#1067](https://github.com/muhammadbayoumi/Xadd-in/issues/1067) covers the window colours. |
| Code palettes | Keep a separate light selection and dark selection in the editor. The palettes live inside these two lists. Do not write either to WindowSettings.Look, WindowSettings.Theme or a workbook. Decide what consumes the choices before adding storage. |
| Other sections | The reference includes placeholder services and sample conversation rows. They provide spacing and navigation examples. Only sections with a defined host action belong in the shipped UI. |

A browser-hosted sheet would need an explicit runtime and deployment decision, keyboard and focus tests inside Excel, and a constrained local host interface. This study adds no browser dependency to the add-in.

## Local check

With Python, Playwright and a Chromium browser installed, run `python check.py` here. Set `CHROMIUM_PATH` to use an installed Chrome or Edge executable. The check blocks HTTP and HTTPS, runs headless and writes no screenshots unless `CAPTURE_DIR` names an existing output directory.