# The web window's table (#2127)

`table.png` shows the page's table beside concept v26's Piles page, in Clay and Mint, light and dark, and in Windows 11's contrast theme Night sky, at 1100 × 640 and 600 × 400. The piles are made up. At 600 it is scrolled sideways. Row 3 has a value on its way to the project, row 5 a refused text, row 7 a warning, and row 9 a value that comes from another table.

**Draw it again:** `node shot.mjs [msedge.exe]`, about 20 seconds in a hidden Edge. It builds the page from its sources into a temp folder and also prints how long a big table takes.

**Different from v26, on purpose**
- The first column, and the narrow one before it, stay while the others scroll. v26 lets them go. The first column takes 30 % of the width at most, and a longer name is cut in its middle.
- There is no arrow at the current row: #1887 took it away. The row's own look comes with #2128, and the × with 2.20.
- A fault has a sign in its cell, an edge at its row and the row's words in its colour. v26 draws none.
- Units stand in the titles, and numbers have no space between thousands: both are how the window writes them.
