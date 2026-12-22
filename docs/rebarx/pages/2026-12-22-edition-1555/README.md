# #1555: which BS 8666 edition RebarX's sheets follow

This is the question page put to the owner on 2026-12-22. It is problem 1 of the verification track's series, one problem at a time (#1513). It was created as the artifact https://claude.ai/artifact/H8naW7FybU4ngfp3LbZ18b.

## The owner's answers, 2026-12-22, word for word

1. On the page's options A, B and C: «اولا الكودين سيبقى متاحين ضمن الاعدادات ثانيا لماذا طول الحلقة زاد ثالثا اريد التاكيد ان الحلقة تقصد بها ring ام spiral». This is #1555 comment 7963549076, which also answers his two questions.
2. On the default: «2020 هي الافتراضية للمشروع الجديد». This is #1555 comment 7963703376.

So both editions stay in RebarX's settings, and a new project starts on BS 8666:2020. A project may choose 2005, and its sheet then stays as it is today.

His two questions, answered on #1555:
- "The ring" means the ring, shape 75. The spiral is shape 77, and it is the same in both editions.
- **Why the ring is 25 mm longer:** BS 8666:2020 does not say. The likely reason is the session's inference, not the standard's words:
  - both editions allow ±25 mm when a bar is cut;
  - a shape's free dimension takes up that deviation;
  - a lapped ring has no free dimension.

  So without the 25 mm, a bar cut 25 mm short would leave the lap 25 mm short.

## What is here

| File | What it is |
|---|---|
| `index.html` | The page, as created. |
| `question.json` | The question's options, as the builder printed them for the question tool. |
| `build.py` | The builder: the mbi-ask skeleton as #1521's four-points page carries it, with #1555's question. Each of the 122 numbers the page shows is checked against the runs. |
| `model.py` | Reads the two runs back. It computes no length or weight. |
| `patch2020.py` | Three edits that make an exported copy of main print as BS 8666:2020 would have it: shape 75's + 25, the edition's name, and the H note in two lines. They are never applied to the repository. |
| `page.html`, `overlap.js` | The template and its layout check. |
| `runs/out-y2005/`, `runs/out-y2020/` | What #1513's case harness wrote for all 16 cases (`facts.json`), and CS-02's sheet. One run is main 36195a5f as it is; the other is the patched copy. |
| `proof/` | How the build that made the owner's choice real was checked against these runs, and what the check gave. |

## Rebuild

Make each run from an exported copy of main. Run `patch2020.py` on the 2020 copy only:

```
git archive 36195a5f Directory.Build.props platform modules/rebarx docs/rebarx/pages/2026-12-22-pile-case-studies/harness | tar -x -C <copy>
python -P docs/rebarx/pages/2026-12-22-edition-1555/patch2020.py <copy>
dotnet build <copy>/docs/rebarx/pages/2026-12-22-pile-case-studies/harness/Harness.csproj -p:REPO=<copy> -o <bin>
<bin>/Harness.exe <out>
```

Then, in this folder:

```
python -P build.py --model model.py --work runs --out index.html > question.json
```

The build writes its crops to `runs/img/`. From the runs saved here, it gives `index.html` and `question.json` byte for byte.

## What the runs show

- 21 of the 124 bars in the 16 cases change between the runs. All 21 are rings (shape 75), and each is 25 mm longer. Nothing else changes.
- Case weights rise by 0.02% to 0.16%. CS-02 goes from 44,226.8 kg to 44,241.6 kg.
- Note 2 names the edition. Under 2020, note 3 (H) takes two lines.

## Sources

The standards are the owner's copies. They are not in the repository, and their clauses are paraphrased.

- **BS 8666:2020:** a scan, read by OCR and checked against its page images. Read: the Foreword, Table 1, Table 5 (shape 75), clause 9 with Table 7, and 8.1.3.
- **BS 8666:2005:** Table 1, Table 3 (shapes 75 and 77), 7.1, Table 5 (tolerances) and Figure 1.
