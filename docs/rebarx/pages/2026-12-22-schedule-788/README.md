# #788: where the bar schedule that conforms to BS 8666 lives, and the A1 sheet's two tables

This is problem 4 of the verification track's series, one problem at a time (#1513).
- On 2026-12-22 the owner's freeze on new work paused it (#328, comment 7965587087).
- On 2026-12-23 it resumed under his exception for this session only: «كمل انت فقط كاستثناء» (#788, comment 7968156797).

The page is https://claude.ai/artifact/YNzMg4DFgNGj7WfCbqC4Pu.
- **Rev 1** asked where the conforming schedule lives. It is kept as `rev-1.html`, and the owner answered it (below).
- **Rev 2** asked what the A1 sheet's two tables carry. It is kept as `rev-2.html`, and the owner answered it (below).
- **Rev 3** drew the A1 table with the owner's four changes as the session read them. It is kept as `rev-3.html`, and the owner corrected one reading (below).
- **Rev 4**, `index.html`, has three changes:
  - A, B and C's values are written in the symbol column;
  - the summary's first column is the widest;
  - it asks the open point again.

## Rebuild

    python -P build.py --model model.py --work runs --out index.html > question.json

- **`build.py`** makes rev 4. It is #1555's machinery, with #1561's page as its base. This file built rev 1 at 19c3a0db, rev 2 at 4b965795 and rev 3 at 52b4c983; `rev-1.html` to `rev-3.html` are those pages as they were served.
  - It checks every number the page shows against the model: 158 numbers.
  - `checkLayout()` reports clean in both drawings.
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

## The owner's answer to rev 2

2026-12-23, word for word (#788, comment 7969246750):

> «الاختيار A مع بعض التعديلات  A,B,C تبقى مع Symbol اضافة عمود Remark كصف اخير ، اضافة وزن السيخ ووزن الاسياخ  انا الجدول المجمع يجب عرض يساوى عرض الجدول التفصيلى»

## Rev 3: option A with the owner's four changes

The session's reading of the four changes, drawn on the page and stated there for the owner to correct:
1. «A,B,C تبقى مع Symbol»: the A, B and C columns stay, beside the bar's sketch (the "symbol") and its letters, as in option A.
2. «عمود Remark»: a Remark column, last, empty until the code or the engineer writes in it.
3. «وزن السيخ ووزن الاسياخ»: two columns before the Remark.
   - **One bar's mass, to 0.01 kg**, because the count multiplies it. At 0.1 kg, the product would be up to 1.4 kg from the printed bars' mass in this type.
   - **The bars' mass, to 0.1 kg** (#610 step 4, Q4).
4. «الجدول المجمع عرضه يساوى عرض التفصيلى»: the summary is exactly as wide as the table. The sizes run across it, in two rows, per pile and for the 8 piles. Every figure in it is the sum of the printed rows.

**The open point is whether the bars' mass is for one pile or for all the piles:**
- **A (recommended): one pile.** The bars' mass is one bar's mass × no. in each, so each row reads on its own: 12 columns, 232 mm wide.
  - The column adds up to the mass of one pile, 1,973.5 kg, which is one cage.
  - A reader's product is at most 0.1 kg from the printed figure.
  - The weight for all the piles stays on the A4 and in the summary's second row.
  - That the weight is the cage's is the session's own reasoning.
- **B: all the piles.** The column equals the A4's Weight, so Total no. returns: 13 columns, 247 mm wide. The column adds up to 15,788.2 kg, and a reader's product can be up to 0.9 kg from the printed figure.

## The owner's answer to rev 3, and his message after it

2026-12-23, word for word (#788, comments 7969398334 and 7969474926):

> «A B,C  تبقى قيم فى عمود symbol ليست اعمدة منفصلة»

> «ايضا عرض الجدول المختصر لا تكون الاعمدة بالتساوى بل عمود الاول من الشمال هو الاعرض وباقى الاعمدة بالتساوى»

**What they settle:**
- **The symbol column.** A, B and C are values written in it, on the bar's sketch, not separate columns. The session's reading of rev 2's answer was wrong. The forms are rev 2 option C's:
  - Ø for the outside diameter;
  - @ for shape 77's pitch;
  - T for its turns;
  - LAP for shape 75's B, which `pile_model.py` makes the lap.
- **The summary.** Its first column from the left, the row labels, is the widest, and the others are equal. That it is twice each of the others is the session's own choice.

**Still open:** the answer chose neither per pile nor all piles. Its leading «A» is read as the letter A, not as the option.

## Rev 4

Rev 4 draws both corrections for CS-09 C and asks the open point again:
- **A (recommended): the bars' mass for one pile.** The table has 9 columns and is 211 mm wide: bar mark, type and size, no. in each, length, shape code, shape and its dimensions, mass of one bar, bars' mass in each, and remark.
- **B: the bars' mass for all the piles.** Total no. returns, giving 10 columns 226 mm wide.

The numbers for each option are as in rev 3: per pile 1,973.5 kg and a product gap of at most 0.1 kg; all piles 15,788.2 kg and up to 0.9 kg.

## The owner's answer to rev 4: #788 is settled

2026-12-23, word for word (#788, comment 7969601119, which also sets out the agreed result):

> «A · للخازوق الواحد، 9 أعمدة (مُوصى به)»

RebarX produces three schedules:
1. **The detailed BBS on A4, conforming to BS 8666:2020**, in Figure 1's full form: rev 1's option A, with masses to 0.1 kg and bar marks as the code writes them.
2. **The A1 sheet's bar schedule**, rev 4's option A, in 9 columns:
   - bar mark, type and size, no. in each, length and shape code;
   - the shape with its dimensions' values on the sketch;
   - the mass of one bar, to 0.01 kg;
   - the bars' mass in each pile, to 0.1 kg;
   - the remark, last.

   The member and the number of piles go in its title. It refers to the A4 schedule and claims no conformity.
3. **The A1 sheet's summary**, as wide as the schedule. It has two rows, per pile and for all the piles. Its first column is the widest, and the others are equal.

The record is #788. The coordinator decides how the build splits between the tracks.
