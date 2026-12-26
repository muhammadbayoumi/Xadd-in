# The web window's sidebar beside the drawn frame's (#2210)

`sidebar.png` has one row for each look: Clay light, Clay dark, Mint light and Mint dark. In each row: the drawn frame of 2026-12-26 and the built sidebar, the same two with the account's menu open, the built one with a project's menu open, and the built one over the page of a window of 600 × 400.

The built sidebar starts 44 higher: the top row, which stands there in the drawn frame, comes with #2212. The keys at the end of a menu's row (`Ctrl+,`) come with the page's menu. The ring on a menu's first row is there because a script opened the menu.

`shot.mjs` draws it from a built page with its real policy. A page task does not commit that page, so run `npm run build` in `platform/mbi.window.web/app` first, copy `platform/mbi.window.web/page` out, and put it back after. Then `node shot.mjs <the copy> sidebar.png`.
