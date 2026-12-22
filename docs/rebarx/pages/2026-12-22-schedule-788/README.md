# #788: where the bar schedule that conforms to BS 8666 lives, and the A1 sheet's two tables

This is problem 4 of the verification track's series, one problem at a time (#1513).
- On 2026-12-22 the owner's freeze on new work paused it (#328, comment 7965587087).
- On 2026-12-23 it resumed under his exception for this session only: «كمل انت فقط كاستثناء» (#788, comment 7968156797).

The page is https://claude.ai/artifact/YNzMg4DFgNGj7WfCbqC4Pu.
- **Rev 1** asked where the conforming schedule lives. It is kept as `rev-1.html`, and the owner answered it (below).
- **Rev 2**, `index.html`, asks what the A1 sheet's two tables carry.

## Rebuild

    python -P build.py --model model.py --work runs --out index.html > question.json

- **`build.py`** makes rev 2. It is #1555's machinery, with #1561's page as its base. Rev 1 was built by this file at 19c3a0db; `rev-1.html` is that page as it was served.
  - It checks every number the page shows against the model: 242 numbers.
  - `checkLayout()` reports clean in all 4 drawings.
  - A rebuild from this folder gives the same bytes.
- **`model.py`** reads the harness's output back:
  - `runs/out-y2020/facts.json`, which holds every case;
  - `runs/out-y2020/cs09/cs09-C.pdf`, CS-09's sheet C (rev 1 only).
- **The run** is #1513's case harness on an exported copy of main 36195a5f, carrying `../2026-12-22-edition-1555/patch2020.py`. That makes BS 8666:2020 the default, as the owner chose on #1555.

## Rev 1: the options

- **A (recommended):** RebarX's Excel BBS takes BS 8666:2020 Figure 1's full form and prints on A4. The form has:
  - all 17 columns, in order;
  - the header, with the Drawing No box at the top right as the schedule's reference (5.3);
  - the foot: the conformity statement, the * and † marks (multiples of 5 mm and of 25 mm), the status legend, and the page total.

  Each type takes one A4 sheet: the largest type has 10 bar marks, and a sheet holds 21 rows. The A1 sheet keeps the owner's BBS with its bar sketches, names the schedule's reference, and claims no conformity itself.
- **B:** the BBS sits on the A1 sheet only and claims conformity, which departs from 5.3 on 14 sheets.
- **C:** the BBS sits on the A1 sheet only and claims nothing. Then no schedule conforms anywhere.

## The owner's answer to rev 1

2026-12-23, word for word (#788, comment 7968574539):

> «الجدول المفصل المطابق للbs 86666 2020 هيكون ورقة A4  بينما الجدول فى اللوحة سبكون اكثر اختصارا مع جدول summary  يبقى كدا الاداة بتنتج ٣ جداول»

RebarX produces three schedules:
1. The detailed BBS, conforming to BS 8666:2020, on A4, in rev 1 option A's form.
2. A shorter schedule on the A1 sheet. It refers to the A4 schedule and claims nothing.
3. A summary table on the A1 sheet.

## Rev 2: what the A1 sheet's two tables carry

**The earlier answers.** On #610 the owner had already chosen the A1 table:
- step 4 (2026-12-17, comment 7799089586): the workbook's 12 columns printed, the mass by bar size under it, masses to 0.1 kg, and totals as the sums of the printed rows;
- step 11 (2026-12-18): a sketch of each bar in its row, after the shape code, marked with its dimension letters.

Now that the workbook's table is the detailed A4 schedule, the A1 table is no longer its copy, so «أكثر اختصارًا» has to be settled.

**Table 1, the A4 schedule, is drawn as agreed**, with two changes that follow the code and the owner's earlier answer:
- the bar mark as `BbsSchedule` writes it (C-01);
- the mass to 0.1 kg, with the page total as the sum of the printed rows: 15,788.2 kg (#610 step 4, Q4).

**The options for tables 2 and 3,** drawn at one scale with 3.5 mm text, for CS-09 type C:
- **A (recommended): a placing table of 9 columns, 161 mm wide.** The columns are bar mark, type and size, no. in each, length, shape code, sketch, A, B and C.
  - Member and no. of members hold one value on a one-type sheet, so the title states them once: "PILE TYPE C · 8 PILES".
  - Total no. and mass serve cutting and delivery, and stay on the A4.
  - The summary is the mass by size (H12, H20, H25), the total (15,788.2 kg for 8 piles), and the mass per pile (1,973.5 kg). The per-pile mass is `BbsMasses`' "Mass per pile".
  - The choice of columns is the session's own. The letters on the sketch, with their values in columns, follow the owner's steps 5 and 11.
- **B: as chosen on #610, 13 columns, 240 mm wide.** These are the 12 columns plus the sketch, with the mass by size only. B holds everything on the A4 except the five columns that are empty for piles.
- **C: the shortest, 5 columns, 125 mm wide.** The values are written on the sketch in place of letters, and the summary is A's. C departs from the owner's letters choice twice (steps 5 and 11).

## Not done yet

1. Record the owner's answer to rev 2 here and on #788, and tell the coordinator whether #788 is then buildable.
2. Merge, once that answer is recorded.

Waits on muhammadbayoumi/Xadd-in#788: the owner's answer on the A1 sheet's two tables (rev 2).
