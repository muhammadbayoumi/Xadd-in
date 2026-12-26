# The web window's drop-down list, in every state (#2115)

`index.html` shows the button in its three kinds, the box of a table's cell, and the open list, in Clay and Mint, light and dark, and in two of Windows 11's contrast themes, Night sky and Desert. The lists on it work, by the pointer and by the keys. The words round them are in Arabic, for the owner. `pictures.png` is the whole page as one picture.

- **Build:** `node build.mjs [msedge.exe]`, a few seconds in a hidden Edge. The page runs the controls' own scripts and styles. Only one list can be open at a time, so each open one is opened for real, what it drew is copied under its button, and it is closed.
- **It checks** the contrast of what is drawn: words 4.5:1 or more, and edges, rings, chevrons and the check 3:1 or more. It reads Edge's accessibility tree for the names, the value, the reason of a list that is off, what is open and what is chosen. It fails when one of them is not so, or when the page is wider than a phone.
- **Not held to a floor:** a list that is off, the edge of one to be read, and the two kinds with no edge, as in Claude's window.
- **Edge does not tell a screen reader that a button is only to be read,** though `aria-readonly` is on it. A user hears the value, and that nothing opens.
