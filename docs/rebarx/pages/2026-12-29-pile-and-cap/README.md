# Pile and Cap as two elements in the RebarX window

Pictures for the owner, 2026-12-29, for the plan in muhammadbayoumi/Xadd-in#2977 (window: #2995). A proposal: nothing of it is built or approved.

- `index.html`: the page, in Arabic. `sheets/`: its pictures, Clay light and dark.
- `rev-1.html`: the page before the owner said of the side list, 2026-12-29: «شكل القائمة دى  مش عاجبنى». `sheets/list-a-*`, `-b-*` and `-c-*` are three other shapes of it, each with one element, two and six, for the owner's next words: «وبعدين لو فى مشروع هيشتغل بدون cap هتبقى القائمة طويلة اوو العكس  ولسه هضيف عمود و Elments اخرى». The list so holds only the elements that the project has; Beam, Slab and Wall are examples. **The owner chose a**: «أ · المفتوح واحد بس (الموصى به)» (muhammadbayoumi/Xadd-in#3041). All three leave out the headings Input and Output, which came from concept v26 with one element (#1096).
- `builder/shots.mjs`: takes the pictures from the committed page of the web window in headless Edge. `node shots.mjs [clay.light|clay.dark] [picture ...]`
- Pile caps stands in the cap's Geometry: the owner's answer, «أيوه، ينقل».
- `builder/window.mjs`: the harness, copied from the input grouping page (#2980).
- `builder/cap.mjs`: the example cap, with the numbers of `docs/rebarx/studies/2026-12-29-pile-cap-reinforcement/cap_model.py`.
- `builder/build.py`: puts the pictures and their words into the page.

What the window does not do yet, and the pictures add: the arrows with the tables' names (decided in #3013), the element's name in the top row, a second element, and Settings in a place of its own. The cap's drawing is an illustration, without its chairs.
