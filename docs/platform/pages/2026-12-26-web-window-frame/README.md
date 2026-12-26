# The web window's frame, drawn (F0 of #1969)

`index.html` is the frame as a working page: buttons, menus, dialogs, dragged widths, 1100 × 640, 900 × 640 and 600 × 400, in Clay and Mint, light and dark. The words around it are in Arabic, for the owner. `frame.css` is meant to become the web window's own CSS.

**Answered by the owner on 2026-12-26, the recommended choice each time** (#1969): places with no use yet are left out until they have one, headings are Segoe UI in Clay too, a drawing's labels keep their size while zooming, and the sidebar is a shade darker than the page. The page still draws both sides of each choice.

- **Build:** `python -X utf8 build.py <an oxygen checkout at v0.1.4> <this repository>`. Colours come from Oxygen's packs, icons from `LucideIcons.cs`, numbers and drawings from [case 12](../../../rebarx/cases/12-three-types/README.md). `data/` holds that case's three sheets, written by `SheetSvg` (#1998's trial), and its `facts.json`.
- **Check:** `node check.mjs <a folder for pictures>`, 10 seconds in a hidden Edge. It looks for cut words, words outside the window, overlapping labels, text under 4.5:1 and script errors, presses and drags the live window, and saves a picture of each state.

## Widths

| | Value | From |
|---|---|---|
| Sidebar | opens at 320; dragged from 216 to 420 | 320: #181. The two limits: the owner's pictures of Claude's window, 2026-12-26 |
| Side pane | opens at 332, its smallest when dragged | The same pictures |
| Page | never under 320 | oxygen#5, comment 7550606294. The second picture shows the same number |
| When the window narrows | the sidebar narrows to 216, then hides (always at 700 and under), then the pane narrows to 280 | The same comment; the narrowing to 216 is new |

The study of the native window left the limits of dragging open (oxygen#5, comments 7483940503 and 7550606294), and on 2026-12-15 they became "no drag" because nothing was measured. The pictures measure them.

## Measured in Claude's window, 2026-12-26 (125 %, light)

Selected row 32 high on a 34 pitch, 8 in, corner 8, #E1E1E1. Sidebar #FAFAFA beside a white page. An open panel's button 28 × 28, corner 8, #E5E5E5. First icon 19 in, words 43 in, a child's words 64 in. No picture of it is kept here, because it shows an account.

## The review

Three independent reads (a user, the values against the record, accessibility) and a check of each finding, 2026-12-26. All but two of the accepted corrections are in the drawing. Left to the build, on the frame's own tasks:
- **Text size.** With Windows' text at 200 % the smallest window leaves too little page. The host raises the smallest window with the text size as well as the scale, and under 600 CSS px the side pane opens over the page.
- **Redrawing.** This page draws the whole frame again at each press and puts focus and scrolling back. The real window changes only the part that changed.

Not drawn: a Windows contrast theme, and the title bar's own behaviour (dragging, Snap, Alt+Space).
