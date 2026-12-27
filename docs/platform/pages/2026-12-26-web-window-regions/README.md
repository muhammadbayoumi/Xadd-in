# The web window's regions beside the drawn frame's (#2124)

`regions.png` shows the sidebar, the page and the side pane as the built page draws them, still empty. In each row: the pane open, on the left, expanded, and the sidebar over the page of a small window. The first and the fifth row are the drawn frame of 2026-12-26 in the same states; the others are built, in Clay light, Clay dark, Mint light and Mint dark.

`shot.mjs` draws them from the built page with its real policy. A page task does not commit that page, so run `npm run build` in `platform/mbi.window.web/app` first and put `platform/mbi.window.web/page` back after. It draws them at 1100, 900 and 600 wide. On 2026-12-26 every line between two regions stood on the drawn one's pixel in Clay light and Mint dark, and the sidebar beside the page had the same colour. Over the page the ground is a gradient that Edge dithers by one step, so there only the picture was looked at.
