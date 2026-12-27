# Two products in one web window (#2334)

[Full-size comparison](products.png) · [Drawn frame](../2026-12-26-web-window-frame/README.md)

Each row starts with the drawn frame, then shows Ducts, Fittings and Pumps at 1100 × 640, followed by Pumps at 600 × 400. The rows cover Clay and Mint in light and dark, then Windows contrast. The reference uses forced colours over Clay dark for contrast.

![Drawn frame beside the three pages and narrow Pumps](products.png)

## Differences from the drawn frame

The wide views share the reference’s 320-pixel sidebar, 448-pixel page and 332-pixel pane.

| Area | What changes in the built views |
| --- | --- |
| Navigation | Two Level 3 ducts projects flank West station. Layers and gauge marks replace the reference marks. The sample has no New, Projects, account or Input and Output headings. The first project stays unfolded when West station opens. |
| Top row | The heading follows the project and page. Back becomes available after navigation. Ducts has Calculate and a menu. Fittings and Pumps have no page actions. The sample omits Open in Excel, Save, Export PDF, Activity and the three window controls. |
| Page | The pile table, legend, add button and horizontal scrollbar give way to two captioned tables on Ducts, a duct choice and summary above two fittings, or three pumps with a cell error. Ducts and Fittings have new-row lines. Pumps has none. |
| Pane | Two duct outlines and Plan or Sheet replace the labelled pile and its three choices. Pumps has Layout and Faults, three rings and no view choice. Fit is dimmed at the initial scale. |
| Status | DuctX keeps the calculation reminder. The unsaved warning and check indicator are absent. PumpX supplies no status item. |
| Narrow Pumps | The sidebar disappears, the table has 320 pixels, the pane has 280 and West station moves from the heading to the bottom. |
| Contrast | The built views highlight the current navigation row and pane button, outline the selected tab and choice, and show grid lines between cells. The reference outlines all tab and choice buttons and retains its shaded pile drawing. |

## What the walk proves

`TwoProductsTests` puts DuctX, PumpX and a second DuctX in one `WindowTalk`. Both products use the table id `sizes`. Typing 20 l/s in P-1 changes its flow from 12.5 and leaves size A at 600 × 300 mm. The list keeps P-1 and P-3. The check puts “Error: Pump P-2 has no flow.” on the second row’s Flow cell.

The two runtimes compare all seven steps with [the same messages](../../../../tests/Web.Tests/js/products.data.js). The browser replays those messages. The following regressions must fail.

| Change | Test |
| --- | --- |
| Show drawings only for a tab named `drawing` | Each product shows its own |
| Reuse a table across pages solely by id, retaining its old selection callback | A press names its own project |
| Add `if (page === 'ducts')` to a page source | The_source_keeps_the_rules |

The bodies of Pressure loss, Settings, Issues and Faults come in phase 3. The product marks arrive as shapes from C#. Buttons use the built-in icon family. An unknown icon name leaves an empty space.

## Reproduce the picture

Run `dotnet test tests/Web.Tests --no-restore` and use its newly built folder under `tests/Web.Tests/bin/Debug/net8.0/pages`. From this directory run `node shot.mjs <built-folder> products.png` with Node 22 or later and Edge. The script reads the drawn frame’s packs and replays the fixture in headless Edge. At 600 pixels it applies the widths from `WindowRegionsTests` with the sidebar hidden and the pane at 280 pixels.
