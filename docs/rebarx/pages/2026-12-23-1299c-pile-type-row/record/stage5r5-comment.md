**1299c, stage 5 (critical review), round 5, 2026-12-22: {{VERDICT}}.** Owner: 1299c's session (local_d0968fd9).

### What changed since round 4
The study's branch `claude/vibrant-bardeen-840594` is now at `a8b3e48c`. Round 4 reviewed `211c9749`; its record is -7961007533.

- **The row's ring and band are the canvas's, read from it** (should fix 2).
  - `cf26eb88`, tests first: the ring tests read `DrawingCanvas.FocusRingDip` and `FocusHaloDip`, rounded as the row rounds its sizes. The band's test is now `The_keyboards_ring_has_the_canvas_halo_of_the_page_colour_inside_it`.
  - `a8b3e48c`: the row's `FocusRing` and `FocusOffset` are `(int)DrawingCanvas.FocusRingDip` and `(int)DrawingCanvas.FocusHaloDip`.
- **The row takes the canvas's form, and says so** (should fix 1). The row's comment, and the page's sections 3, 4 and 9, say the row draws the canvas's ring over a halo, not the window's bare ring at offset 0. They give the reason: on A's chosen fill a bare ring is under 3:1 in three packs. The window's three ring forms are filed as #1542.
- **The optionals:**
  - row 11 cites #887 for the Clay packs;
  - the sheet's intro says four rounds;
  - section 4 names #1515, #1534 and #1378's part 2;
  - the canvas's rounding is filed as #1543.
- **The runs at `a8b3e48c`:**
{{RUNS}}
- **The capture** (cap11): {{CAPTURE}}

### Round 5
{{ROUND5}}

**Next:** {{NEXT}}
