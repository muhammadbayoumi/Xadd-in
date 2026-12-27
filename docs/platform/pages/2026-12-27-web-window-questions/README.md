# The web window's questions, banners, start page and loading (#2213)

`questions.png` has one part for each look: Clay light, Clay dark, Mint light, Mint dark, and a Windows contrast theme, which the drawn frame has not. "drawn" is the frame of 2026-12-26 and "built" is the page, both at 680 × 480 with no sidebar and no side pane, shown at half size. The words are the drawn sample's where it has them.

| Part | What it shows |
|---|---|
| card | a question with a message |
| card with no message | the room under a title that stands alone |
| banners | the three kinds on one page; the drawn frame has one at a time, and no information |
| start page | a start page with a choice |
| loading | the lines, after 300 ms |
| a question that closed by itself | the line that says so. **Its words are new, for the owner:** `“Delete zone” is no longer available, so its question was closed.` |

What differs on purpose:

- The drawn card has a second answer, `Don't save`. A card with three answers comes with its own task (#1956).
- A banner's close is not in the drawing. It is #2140's, and a banner that stops the work has none.
- The buttons of the top row and the items of the status line are left out here: #2212 has its own picture.

`shot.mjs` draws it from a built page with its real policy, and prints the places of the parts of both. A page task does not commit that page, so run `npm run build` in `platform/mbi.window.web/app` first, copy `platform/mbi.window.web/page` out, and put it back after. Then `node shot.mjs <the copy> questions.png`.
