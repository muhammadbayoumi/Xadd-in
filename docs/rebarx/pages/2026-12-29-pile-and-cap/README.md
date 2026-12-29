# Pile and Cap as two elements in the RebarX window

Pictures for the owner, 2026-12-29, for the plan in muhammadbayoumi/Xadd-in#2977 (window: #2995). A proposal: nothing of it is built or approved.

- `index.html`: the page, in Arabic. `sheets/`: its pictures, Clay light and dark.
- `builder/shots.mjs`: takes the pictures from the committed page of the web window in headless Edge. `node shots.mjs [clay.light|clay.dark]`
- `builder/window.mjs`: the harness, copied from the input grouping page (#2980).
- `builder/cap.mjs`: the example cap, with the numbers of `docs/rebarx/studies/2026-12-29-pile-cap-reinforcement/cap_model.py`.
- `builder/build.py`: puts the pictures and their words into the page.

What the window does not do yet, and the pictures add: the arrows with the tables' names (decided in #3013), the element's name in the top row, a second element, and Settings in a place of its own. The cap's drawing is an illustration, without its chairs.
