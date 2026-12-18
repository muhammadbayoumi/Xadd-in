# The Diesel button's two shapes (2026-12-18)

Put to the owner on Xadd-in #836 after «اعمل artifact يوضح الفرق بين الاثنين فى الشكل والمحتوى الذى هيظهر بالاضافة لعينة عشوائية من ا لبيانات فى الحالات المختلفة».

- Live page: https://claude.ai/artifact/CjJp7ZnGLKMEcXWswUxrp9
- `build.py` reads four published tables, as read on 2026-12-18:
  - the live diesel table that mbi-lab writes;
  - the add-in's region list;
  - the config's column rules;
  - the config's table definitions.

  It checks the facts the page states, then writes `index.html` from `template.html`.
- The tables are not kept here. The page carries only the five active countries' rows, in the columns the add-in shows.
- Rebuild: put the four tables in one folder as `diesel.tsv`, `countries.tsv`, `rules.tsv` and `defs.tsv`, then run `python -I -X utf8 build.py <that folder>`.
- History rows: mbi-lab kept no diesel history on that date. Every History row older than a country's newest row is a random sample:
  - the page draws them from a seeded generator, and its button draws a new sample;
  - the page marks each sample cell.
- The owner's answer, 2026-12-18: «Split button (Recommended)».
