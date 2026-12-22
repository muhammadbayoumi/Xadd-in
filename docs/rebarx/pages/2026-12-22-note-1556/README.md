# #1556 part 2: what sheet note 2 says when lengths are not rounded to 25 mm

This is the question page put to the owner on 2026-12-22. It is problem 2 of the verification track's series, one problem at a time (#1513). It was created as the artifact https://claude.ai/artifact/63uvxLK5gTHv7kRVNzsKPa.

## The owner's answers, 2026-12-22, word for word

1. **On the page's options:** «محتاج اعرف الاول متى يحدث التقريب ومتى لا يحدث». He wanted to know when the rounding happens. The answer from the code is on #1556, comment 7964121791. In short, RebarX rounds only a bar's cut length, always up, to the step. The dimensions are not rounded.
2. **His design:** «اذا هنضيف فى settings بجانب الكود check box يعمل round طبقا للكود الى تم اختياره او لا فى حالة لا round لاقرب 1 مم» (#1556 comment 7964274316).
3. **On note 2 with the box unticked:** «A · لا تدّعي المطابقة (مُوصى به)». **On the box in a new project:** «مُعلَّمة (مُوصى به)» (#1556 comment 7964322326).

The settled build is on #1556, comment 7964322326. A check box beside the code, ticked in a new project, takes the place of #670's rounding setting.
- **Box ticked:**
  - lengths go up to 25 mm, and the dimensions go to 5 mm (a ring's A goes down);
  - note 2 reads "THIS SCHEDULE COMPLIES WITH BS 8666:<edition>."
- **Box unticked:**
  - lengths go up to the whole mm, and the dimensions are not rounded;
  - note 2 reads "SHAPE CODES AND STEEL NOTATION TO BS 8666:<edition>."

## What is here

| File | What it is |
|---|---|
| `index.html` | The page, as created. |
| `question.json` | The question's options, as the builder printed them for the question tool. |
| `build.py` | The builder, with the same machinery as #1555's page. Each of the 25 numbers the page shows is checked against the runs, and every run must give the same bars. |
| `model.py` | Reads the runs back. It computes no length, weight or note. |
| `patch1556.py` | Option A's or B's note 2, made on an exported copy that already carries #1555's `patch2020.py`. It is never applied to the repository. |
| `page.html`, `overlap.js` | The template and its layout check. |
| `runs/out-y2020/` | Main 36195a5f on BS 8666:2020, the owner's default: today's note, option C. |
| `runs/out-yA/`, `runs/out-yB/` | The same, with option A's or B's note 2. |

Each run folder holds what #1513's case harness wrote for all 16 cases (`facts.json`), and CS-02's sheet.

## Rebuild

Make each run from an exported copy of main. The commands are those of `docs/rebarx/pages/2026-12-22-edition-1555/README.md`. On each copy, run `../2026-12-22-edition-1555/patch2020.py <copy>`. Then, for options A and B, run `patch1556.py <copy> A` or `B`. Then, in this folder:

```
python -P build.py --model model.py --work runs --out index.html > question.json
```

The build writes its crops to `runs/img/`. From the runs saved here, it gives `index.html` and `question.json` byte for byte.

## What the runs show

- The 16 cases give 14 sheets. Two of them are cut to the 1 mm step: CS-02 P1 and CS-06 R1. They hold 6 lengths that are not multiples of 25.
- Options A and B change note 2 on those 2 sheets only. No run changes a bar.

## Sources

The standards are the owner's copies. They are not in the repository, and their clauses are paraphrased.

- **BS 8666:2020:** 5.1 (the schedule states that it conforms), 7.2 (dimensions to 5 mm, lengths up to 25 mm), and Figure 1.
- **BS 8666:2005:** 7.1 and Figure 1.
