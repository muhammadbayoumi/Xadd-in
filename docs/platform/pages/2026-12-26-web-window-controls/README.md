# The web window's controls on one page

`all-controls.png` shows every control built so far, in Clay and Mint, light and dark, and in a Windows contrast theme: the button with its kinds and states (#2058), the menu (#2103) and the tooltip (#2104). It is the picture the owner judges the controls by, so each new control is added here with its task.

`shot.mjs` draws it from the sources, `controls/*.css` and `looks`, so it cannot fall behind them. A new control needs one more part in it, with its states given by attributes. It also measures the tooltips against the drawn frame's, in the four looks. The colours no pack has are typed in it until the window sends them (#2107). The contrast theme is the one Edge draws when it is told that contrast colours are on, not a real Windows theme.
