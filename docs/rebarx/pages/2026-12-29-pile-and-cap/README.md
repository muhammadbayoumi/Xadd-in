# Pile, Pile cap and Pier as elements in the RebarX window

Pictures for the owner, 2026-12-29, for the plan in muhammadbayoumi/Xadd-in#2977 (window: #2995). A proposal: nothing of it is built.

- `index.html`: the page, in Arabic: a made-up bridge with three elements, after the owner's words of that day: «دلووقتى هعتبر نفسى شغال فى كوبرى Pile Pile Cap Pier». The names are the agreed ones (#3048). `sheets/bridge-*` and `sheets/pile-cap-alone-*` are its pictures, Clay light and dark.
- `rev-2.html`: the page before the bridge, with three shapes of the side list. **The owner chose a**: «أ · المفتوح واحد بس (الموصى به)» (#3041), after «شكل القائمة دى  مش عاجبنى» and «وبعدين لو فى مشروع هيشتغل بدون cap هتبقى القائمة طويلة اوو العكس  ولسه هضيف عمود و Elments اخرى».
- `rev-1.html`: the page before those shapes. Both revisions keep the pictures they were shown with, which say "Cap".
- **A pile cap takes its starters from the pier standing on it,** the owner's choice of two, «أ، من الـ Pier»: count, bar and lap are typed once, in the pier. With no pier linked they are typed in Cap starters.
- Pile caps stands in the pile cap's Geometry: the owner's answer, «أيوه، ينقل».

Builders, in `builder/`:

- `bridge.mjs`: the pictures of `index.html`, from the committed page of the web window in headless Edge. `node bridge.mjs [clay.light|clay.dark] [picture ...]`
- `shots.mjs`: the pictures of the two revisions, the same way.
- `window.mjs`: the harness, copied from the input grouping page (#2980).
- `cap.mjs`: the example cap, with the numbers of `docs/rebarx/studies/2026-12-29-pile-cap-reinforcement/cap_model.py`.
- `build.py`: puts the pictures and their words into `index.html`.

What the window does not do yet, and the pictures add: the arrows with the tables' names (decided in #3013), the element's name in the top row, more than one element, and Settings in a place of its own. The drawings are illustrations: no chairs, and the pier's 24 H32, its hoops and its 1,750 mm lap are examples, not results of a rule.
