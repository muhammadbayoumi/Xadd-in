# Ten open sheet issues, checked on prints of main `dc6af927` (2026-12-28)

Each pile was printed with RebarX's own export through the cases' harness. The window's elevation was drawn by its own canvas at 96 DPI.

| Issue | Result | Shown by |
|---|---|---|
| #1757 | Done | 240 wide piles, Ø1800 to Ø3700: no text of sheet 2 is cut ([1757.png](1757.png)) |
| #1524 | Done | CS-03: 28 bars in A, B and C ([1524-cs03.png](1524-cs03.png)). CS-04: 24 in B, 48 in A, titled AT LAP ([1524-cs04.png](1524-cs04.png)) |
| #1523 | Done | CS-01 with one toe, two toes and 300 mm below the cage ([1523.png](1523.png)) |
| #1712 | Done | Cases 01 and 27 plotted by DWG TrueView 2027 beside the PDF ([1712.png](1712.png)) |
| #1609 | Done | Sheet 2 is drawn at Ø3300, 3450, 3460, 3500, 3600 and 3650 ([1609.png](1609.png)); those types' sheet 3 is refused |
| #1735 | Still there | A ring's leader runs up to 225 mm down the pile: 27 of 384 piles over 50 mm ([1735-leader.png](1735-leader.png)) |
| #1920 | Still there | The toe detail cuts «BOTTOM 10.720» to «BOTTOM 10.72» ([1920-cut.png](1920-cut.png)); point 3 too ([1920-stopped.png](1920-stopped.png)) |
| #1593 | Still there | A mark of 50 characters is cut at both edges; one of 27 fits now ([1593.png](1593.png)) |
| #1554 | Still there | «A» lies between and over «0.00» and «1.00» ([1554.png](1554.png)) |
| #2483 | Still there | 6 of 6 such piles refused; at Ø3000 sheet 3 as well |

Seen on the way, for #1739: [1739-depths.png](1739-depths.png).

The scripts: `gen.py` makes a pile's tables and prints it, `clip.py` finds a text cut by its view, `slope.py` a sloping leader, `dots.py` counts a
section's bars; `a.py` to `d.py` are the runs. They ran from a scratch folder named by `SCR`, with the harness built in `chk/bin`.
The canvas pictures came from a test that was not kept.

`clip.py` was tried first on case 01's first print, where it finds the cut «MAIN BARS» heading (#1707).
