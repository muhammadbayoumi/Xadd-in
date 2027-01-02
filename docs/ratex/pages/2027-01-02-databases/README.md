# RateX's databases: what exists, what is missing, and the order (2027-01-02)

Put to the owner for Xadd-in #679, after «ععاوزين قبل البدء فى الحسابات تحضير قواعد البيانات» and, the same day, «نقدر نكون قواعد بيانات المعدات هنبدا بشركة ثم نزيد عليها لاحقا» with a link to Caterpillar's backhoe loaders.

- Live page: https://claude.ai/artifact/6m7Svsw2bYhgDEb33JuXMy (private to the owner)
- `build.py` reads the published lists the add-in reads, as they stood on 2 January 2027, asserts what the page says about them, and writes `index.html` from `template.html`.
- Rebuild: `python -I -X utf8 build.py <folder>`, with each source saved as `<SOURCE_KEY>.tsv` from the settings' `3.DataSource`. The lists are not kept here.
- Example prices and the example machine are made up.
- The tables are December's approved ones (`../2026-12-18-rate-analysis-model`). `T_EQUIPMENT_MODELS` is the one proposed here.

## Version 2 (the same day)

Adds what mbi-lab already holds, the crew sources, the licences of CSI, RICS and POMI, method statements, and questions 4 to 7. It corrects version 1, which said Egypt had no cement price: mbi-lab holds 108, not published yet. The lab's figures are typed from its session's list of 2 January 2027. `rev-1.html` is version 1.

## Version 3 (the same day)

Caterpillar's terms bar collecting its site's data for a database without written consent, so its figures are out of all three versions, and the page asks which source comes first instead. Questions 1 to 3 carry the owner's answers. `rev-2.html` is version 2. The facts about FEMA's list are from mbi-lab's session.
