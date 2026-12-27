# The web window's top row and status line beside the drawn frame's (#2212)

`top-row.png` has one part for each look: Clay light, Clay dark, Mint light, Mint dark, and a Windows contrast theme, which the drawn frame has not. Each strip is the top row and the status line, with the few pixels beside them. "drawn" is the frame of 2026-12-26 and "built" is the page, at 1100, 1000, 900, 760 and 600 wide. The project's buttons are made up. Under 1000 "Open in Excel" leaves the row, and "760, menu" shows it in the page's menu. "main" is the built row with a main action, which the drawn sample has not.

The drawn frame is shown with the names of the DuctX sample, and without Activity and the window's own three buttons, which come later. So a part that is the same stands at the same place in both, and the script prints the places.

What differs on purpose:

- The project's name in the status line at 600 is words of its own, until "Unsaved changes" is a button that names the project.
- "Unsaved changes" is words here and a button in the drawing. So its sides stay 8 where the line is narrow.
- The line narrows at 519 and 419 of its own width, as #2212 says. The drawing's rule asks the width without the 16 at its sides, so at 760 with the pane the drawing has narrowed already and the page has not.
- The second half of the export is named `Export options` and not `Other exports`.
- The sidebar is empty here: #2210 has its own picture.
- The ring on the menu's first row is there because a script opened the menu.

`shot.mjs` draws it from a built page with its real policy. A page task does not commit that page, so run `npm run build` in `platform/mbi.window.web/app` first, copy `platform/mbi.window.web/page` out, and put it back after. Then `node shot.mjs <the copy> top-row.png`.
