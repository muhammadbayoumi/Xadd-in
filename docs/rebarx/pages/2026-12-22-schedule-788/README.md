# #788: where the bar schedule that conforms to BS 8666 lives

This is problem 4 of the verification track's series, one problem at a time (#1513).
- On 2026-12-22 the owner's freeze on new work paused it (#328, comment 7965587087).
- On 2026-12-23 it resumed under his exception for this session only: «كمل انت فقط كاستثناء» (#788, comment 7968156797).

The page is https://claude.ai/artifact/YNzMg4DFgNGj7WfCbqC4Pu (rev 1). It has been put to the owner, and his answer goes below, word for word.

## Rebuild

    python -P build.py --model model.py --work runs --out index.html > question.json

- **`build.py`** is #1555's machinery, with #1561's page as its base and #788's question.
  - It checks every number the page shows against the model: 80 numbers.
  - `checkLayout()` reports clean in both drawings.
  - A rebuild from this folder gives the same bytes.
- **`model.py`** reads the harness's output back:
  - `runs/out-y2020/facts.json`, which holds every case;
  - `runs/out-y2020/cs09/cs09-C.pdf`, CS-09's sheet C.
- **The run** is #1513's case harness on an exported copy of main 36195a5f, carrying `../2026-12-22-edition-1555/patch2020.py`. That makes BS 8666:2020 the default, as the owner chose on #1555.

## The options, as the page puts them

- **A (recommended):** RebarX's Excel BBS takes BS 8666:2020 Figure 1's full form and prints on A4. The form has:
  - all 17 columns, in order;
  - the header, with the Drawing No box at the top right as the schedule's reference (5.3);
  - the foot: the conformity statement, the * and † marks (multiples of 5 mm and of 25 mm), the status legend, and the page total.

  Each type takes one A4 sheet: the largest type has 10 bar marks, and a sheet holds 21 rows. The A1 sheet keeps the owner's BBS with its bar sketches, for reading on site. It names the schedule's reference and claims no conformity itself. The drawing shows CS-09 type C: 9 bar marks, with a page total of 15,789 kg.
- **B:** the BBS sits on the A1 sheet only, as #788's plan has it, and claims conformity. That gives 14 sheets that depart from 5.3.
- **C:** the BBS sits on the A1 sheet only and claims nothing, which is #1556's wording when its box is unticked. Then no schedule conforms anywhere.

## Facts (main 36195a5f, BS 8666:2020)

- **Figure 1**, read from the page image of the owner's copy:
  - 17 columns: Member 25 mm; five columns of 9; Length and Shape code 13 each; A to R 12 each; Weight 13; Rev 6. With margins of 5 and 6 mm they make 210 mm.
  - Heights: a 35 mm header, a 15 mm heading row, 21 rows of 10 mm, and a 27 mm foot.
  - The headings mark A to R with * and Length with †.
- **The Excel BBS** (`BbsSchedule.cs`) has 12 of the 17 columns, in order. It lacks D, E, F, R and Rev, calls Weight "Mass", and has no header, foot or schedule reference.
- **The A1 sheets** (14 in the cases) carry no BBS yet, but note 2 says the schedule complies.
- **The steel letter:** RebarX prints H under 2020 too (CS-09 C's notes).

## The owner's answer

2026-12-23, word for word (#788, comment 7968574539):

> «الجدول المفصل المطابق للbs 86666 2020 هيكون ورقة A4  بينما الجدول فى اللوحة سبكون اكثر اختصارا مع جدول summary  يبقى كدا الاداة بتنتج ٣ جداول»

RebarX produces three schedules:
1. The detailed BBS, conforming to BS 8666:2020, on A4, in option A's form.
2. A shorter schedule on the A1 sheet, beside the bar sketches. It refers to the A4 schedule and claims nothing.
3. A summary table on the A1 sheet.

## Not done yet

1. Settle the A1 sheet's two tables with the owner: which columns the shorter schedule keeps, and what the summary sums. They are drawn as rev 2 of the page.
2. Merge, once those answers are recorded.

Waits on muhammadbayoumi/Xadd-in#788: the owner's answer on the A1 sheet's two tables.
