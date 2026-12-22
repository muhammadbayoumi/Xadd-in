# #1561: where the first ring and the first spiral turn sit below the pile head

This is the question page put to the owner on 2026-12-22. It is problem 3 of the verification track's series, one problem at a time (#1513). It was created as the artifact https://claude.ai/artifact/A1sCXuEYkR614HrQcpZgNW.

## The owner's answers, 2026-12-22, word for word

1. **On the page's options.** These were B (recommended), a setting defaulting to 75 mm; A, a warning only; and C, as today. His answer is on #1561, comment 7965129460:
   «متفق عليها ولكن يوجد 3 حالات الاولى ان spiral , ring يمتد مع تداخل الحديد فى pilecap اى spiral مكملة داخل pile cap وهى optioon لو غير متاح يجب اتاحته وفى هذه الحالة اتفق مع الموصى به وكذلك نهاية الخازوق فاتفق  عليها اما الحالة التى اتفق عليها انه فى حالة spiral لأا يمتد يعنى غير مكمل داخل pile cap فلا مشكلة
   ايضا يجب وضع هذه المعلومة كا Note فى settings بحيث يراها المستخدمم ولا حاجة الى تعديل 75 mm»
2. **On where a spiral continued into the cap stops, and where the 75 mm is measured at the bottom** (comment 7965312947):
   - «فسر الادابةة A اكثر لحتى اتاكد انى فهمت»
   - «اكيد spiral مش هتكمل بدون اسياخ رئيسية يعنى الاختيار الموصى به صحيح وولكن هل منطقىى يعنى ينفع نكمل spiral بدون حديد رئيسيى ربما انا لا اعرف»
3. **After the recommended option was explained step by step on CS-02** (comment 7965409129):
   «مضبوط ولكن دخول spiral داخل pilecap خيار غير افتراضى»

**The settled build** is on #1561, comment 7965409129.
- **The rule.** 75 mm is fixed, not a setting, and the settings show it as a note.
- **By default,** the first ring and the first spiral turn sit 75 mm below the pile head.
- **An option, off by default:** the spiral and the rings continue into the pile cap around the projecting longitudinal bars, and stop 75 mm below the bars' ends.
- **At the bottom,** the last ring and the last turn sit no less than 75 mm above the toe.

## What is here

| File | What it is |
|---|---|
| `index.html` | The page, as created. |
| `question.json` | The question's options, as the builder printed them for the question tool. |
| `build.py` | The builder, with the same machinery as #1555's page. It checks each of the 57 numbers the page shows against the runs. It also asserts each claim the page makes (listed below the table). |
| `model.py` | Reads the runs back. It computes no length, weight or level. |
| `patch1561.py` | On an exported copy that already carries #1555's `patch2020.py`: every first spiral zone and ring zone starts at 75 instead of 0. It changes the case harness's inputs only. |
| `patch1561b.py` | Applied on top of `patch1561.py`: Z-01 lets spiral zones and ring zones begin 75 mm below the head. This gives option B's numbers. |
| `page.html`, `overlap.js` | The template and its layout check. |
| `runs/out-y2020/` | Main 36195a5f on BS 8666:2020, as it is: today, option C. |
| `runs/out-yB75/` | The same, with both patches: option B. |
| `runs/out-y75-refused/` | The same, with `patch1561.py` alone: a user who types 75 today. Z-01 refuses it, so the spiral and the rings are dropped and no sheet is drawn. |

The claims `build.py` asserts:
- Today, every type starts at the head.
- Option B moves every first ring and every first turn 75 mm down. It changes no ring count, bottom ring, longitudinal bar or issue.
- Z-01 refuses the typed run as an Error on every type.

Each run folder holds what #1513's case harness wrote for all 16 cases (`facts.json`), and CS-02's sheet where one exists.

## Rebuild

1. Make each run from an exported copy of main, with the commands in `docs/rebarx/pages/2026-12-22-edition-1555/README.md`.
2. On each copy, run `../2026-12-22-edition-1555/patch2020.py <copy>` and then `patch1561.py <copy>`.
3. For option B's copy only, also run `patch1561b.py <copy>`.
4. Build the harness and run it into `runs/out-<run>`.
5. Then, in this folder:

```
python -P build.py --model model.py --work runs --out index.html > question.json
```

The build writes its crops to `runs/img/`. From the runs saved here, it gives `index.html` and `question.json` byte for byte.

## Sources

The manuals are the owner's copies. They are not in the repository, and their text is paraphrased.

- **ACI MNL-66(20),** Figure FND-150 (drilled pier), item 9: the first transverse tie goes at the top of the deep foundation, not less than 3 in. (75 mm) from its top elevation.
- **ACI 336.3R-93:** it says nothing on where the first transverse bar sits. It was searched for ties, spirals and cages.
- **RebarX's code** at main 36195a5f:
  - `PileScheduleBuilder`'s zone checks: V-01 checks each zone's `From` from 0, and Z-01 checks coverage from the head.
  - `RingDistribution.FromTopWithBottomRing`.
