# #1698: the input tables' look, and four choices for the owner

The owner put this first on 2026-12-23: «شكل جداول الادخال فى اللوحة سئ جدا اريد تقديمه كاولوية». The target is concept
v26, measured in light and dark on #1698 -7980521223. What v26 draws needs no question. This page asks only the rest.

- **The artifact:** https://claude.ai/artifact/QNuJM2N4mmp2EAVsV6vv2G
- **`index.html`** is rev 1. It draws each choice with v26's way first, which is also the recommended one:
  1. the column at the table's left: none (Piles keeps 34 px), or today's 40 px (#1377 Q3 B, -7954919905);
  2. the new row: «* New pile» in grey, or a blank row with «*» (#1377 Q4 B, -7954919905);
  3. the ×: at the row's end, or fixed after the key (#147 -7768873517, answer 2);
  4. the header band's tone: v26's own, which no token holds, or the nearest token, `muted` over `card`.

The answers are recorded on #1698.

## Rebuild
- `python -X utf8 measure.py <repository root> <out folder> light` (then `dark`) renders v26 in Edge through Playwright and
  writes `measured-light.json` and `measured-dark.json`, with pictures beside them.
- `python -X utf8 build.py <folder with the two files> index.html` builds the page from `template.html`. It takes v26's
  colours from the measurements and stops if a size on the page differs from v26's.

The numbers inside the tables are examples. The «دلوقتي» drawing is approximate; the window's own pictures are in
`docs/rebarx/pages/2026-12-22-grid-look/task3/`.
