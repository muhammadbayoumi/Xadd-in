# The web window's input box, in every state (#2114)

`index.html` shows the box in Clay and Mint, light and dark, and in two of Windows 11's contrast themes, Night sky and Desert. The boxes on it work. The words round them are in Arabic, for the owner. `pictures.png` is the whole page as one picture.

- **Build:** `node build.mjs [msedge.exe]`, a few seconds in a hidden Edge. The boxes are drawn by `controls/input.css` and `looks/input.css` themselves, with the colours of Oxygen's packs at v0.1.4 as the drawn frame holds them.
- **It checks** the contrast of what is drawn: words, unit, example and message 4.5:1 or more on what is under them, edges and the ring 3:1 or more. It fails under that. It also fails when the page is wider than a phone, and when Edge's accessibility tree has another name or description for a box: the unit is told with the name, and the reason with a box that is wrong or off.
- **Not held to a floor:** a box that is off, the edge of a box to be read, and the quiet kind at rest, which has no edge in Clay, as in Claude's window, and a thin one in Mint.
