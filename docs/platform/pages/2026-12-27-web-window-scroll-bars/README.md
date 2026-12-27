# The web window's scroll bars (#2472)

`scroll-bars.png` shows a table with the columns of Piles before and after, at the size the owner's window had, on a screen at 125 %. `looks.png` shows it after, in Clay and Mint, light and dark, and in Windows 11's contrast theme Night sky. The piles are made up.

**Draw it again:** `node shot.mjs <a checkout> <out.png>`, a few seconds in a hidden Edge.

- The columns need 10 px more than the table has. Each cell gives up 2 px at each side, so no bar comes across the bottom.
- Concept v26 has no scroll bar on its Piles page to compare with. The bars are those of the page's menus and lists.
