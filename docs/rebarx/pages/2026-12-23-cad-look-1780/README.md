# The CAD look: #1780, #1781, #1796

One pile, B2: 1,200 mm, 26H32 in twos, 18,000 mm. Each picture shows, from the left: RebarX's PDF, the DWG before this
change, the DWG after it, and the DXF after it, the last three plotted by DWG TrueView 2027 on 2026-12-23.

- `dimensions.png`: the ticks, the text along its line, and the even dashes of the spiral's far side.
- `arc.png`: the lap's arc dimension, whose own text used to hide part of its line.
- `captions.png`: the blocks' gray captions.

The CAD text is larger than the PDF's in all of them. That is #1261, the next change.

`look.py <picture> <x0,y0,x1,y1 in mm> <zoom>` makes one, in a folder with `pdf.pdf`, `old-plot.pdf`, `new-plot.pdf` and
`newx-plot.pdf`. The plots come from `plot.sh` of #1712's page (PR #1717).
