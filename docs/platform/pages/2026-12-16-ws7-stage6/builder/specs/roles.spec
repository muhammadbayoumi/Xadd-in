Piles-row-roles-A
(A) Tint behind the row, text stays foreground
added: info over bg at 10 %, border-info 2-px edge
deleted: destructive at 15 % + strike-through
error / warning: destructive / warning at 5 %
text  light 15.25 / 13.55 / 16.15 / 16.18 : 1
      dark  12.10 / 11.07 / 13.26 / 13.22 : 1
edge  added 3.21 light, 3.29 dark (only added has one)
tint vs bg 1.08-1.30 : 1 (no rule; cue = edge,
  strike, row-header glyph)
error and warning rows look the same; only the
  tooltip and Narrator tell them apart
Clay gap: no info-200/300/600 and no success role,
  so "added" borrows info; tints are mixed in code
---
Piles-row-roles-B
(B) No tint, the row's text takes the role colour
added: info; deleted: destructive-600 + strike
error: destructive-600; warning: warning-600
text light 5.48 / 8.69 / 8.69 / 8.40 : 1
     dark  6.29 / 6.13 / 6.13 / 6.36 : 1
edge (same colour) = the text ratio, all >= 3
cue besides colour: strike for deleted, the
  row-header glyph for error/warning; added has
  only its colour and edge
error and warning rows differ by hue only
Clay gap: no success role; deleted and error share
  destructive-600 (told apart only by the strike)
---
Piles-row-roles-C
(C) No tint, foreground text, a 2-px leading edge
edges: border-info / border-destructive /
  border-destructive / border-warning
text 17.50 light, 14.39 dark (all four rows)
edge light 3.68 / 5.92 / 5.92 / 5.75 : 1
     dark  3.91 / 3.80 / 3.80 / 3.89 : 1
cue besides colour: strike for deleted, the
  row-header glyph for error/warning
error and warning rows differ by hue only
Clay gap: no success role; deleted and error share
  border-destructive
