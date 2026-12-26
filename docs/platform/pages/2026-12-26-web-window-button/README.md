# The web window's button beside the drawn frame's (#2058)

`drawn-and-built.png` shows each kind of button twice, in Clay and Mint, light and dark: at the left as the frame of 2026-12-26 draws it, at the right as `controls/button.css` and `looks.css` build it. The three columns are at rest, under the pointer, and off. In the last row the third column has its menu open.

Two differences, both settled in #2058: the quiet button takes `accent` over its plate under the pointer, and a main button that is off is a page's button that is off. The drawn buttons that are off still light up under the pointer, and the built ones do not.

`shot.mjs` makes one picture for each look. It takes a folder that holds `frame.css`, `looks.css` and `button.css`, and the drawn frame's `index.html`.
