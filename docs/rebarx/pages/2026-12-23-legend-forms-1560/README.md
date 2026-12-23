# #1560: sheet 2's legend, and the two things it writes two ways

This is problem 6 of #1513's one-at-a-time series («مشكلة واحدة فى المرة»). The freeze lifted lane by lane on
2026-12-23 (#328 -7970533460), and the coordinator placed this series after the path questions.

- **The artifact:** https://claude.ai/artifact/8PTrvXv6E1e57qeRHhHGBB
- **`index.html`** is rev 1. It asks three questions:
  - where the legend of symbols and abbreviations goes: A, B or C;
  - which sign the lap's multiple of the bar size takes: D or E;
  - whether thousands take a comma on the sheets: F, G or H.

## Already settled, so not asked again

- **Bar groups and spacings** are written one way on today's main, in the chain form the owner chose (#1412
  -7947847857): `03 · 10 H25`, `04, 05 · H12 @100`.
- **SEE DETAIL 1** goes when #1359 is built. It becomes a dashed box round the pile head named `DETAIL: PILE HEAD`, as
  the owner's notes 4 and 5 ask (#1230 -7903746937). The detail is on sheet 2 itself (#1597), so it needs no sheet
  number.
- **DIA.** becomes DIAMETER (#1557, option A, -7971087046).
- **How a lap is written** is the owner's:
  - «أ: بالأقطار وبالمليمتر (مُوصى به)» on #610 -7802761087, so the notes write `60d = 1500 (H25)`;
  - the raised-lap form `48d, MIN. 300 mm (H6)` (#1481 -7952951132);
  - only the lap carries mm (#1230 -7904392836).

## Rebuild

```
python -P build.py --model runs/out-y2020/facts.json --work runs --out index.html > question.json
```

### The model

`runs/out-y2020/facts.json` is #1513's harness (`docs/rebarx/pages/2026-12-22-pile-case-studies/harness`) run on
main 4f2c125b (`runs/MAIN`). `patch2020.py` is applied to an exported copy of main first, so that every sheet is built
to BS 8666:2020, the owner's default (#1555):

```
git archive 4f2c125b | tar -x -C <main>
python -P patch2020.py <main>
dotnet build <main>/docs/rebarx/pages/2026-12-22-pile-case-studies/harness/Harness.csproj -p:REPO=<main> -o <bin>
<bin>/Harness.exe <out>
```

**Rechecked on main fc858ea8**, after #1597 merged and changed `RebarXSheet2.cs`:
- CS-02's and CS-09's sheet 2 print the same 206 and 224 texts, and the same notes.
- The blocks column's code is unchanged: `BlocksColumn`, the stack, `SheetBlockContent` and `SheetBlocks`.

So every number on the page holds.

### What the builder makes from the run

- **The legend's entries.** They come from the symbols and abbreviations CS-02's sheet prints, with #1557's titles and
  #1359's detail name in place: 12 entries, in 6 rows of 2.
- **The counts each option changes,** by regex over the sheet's texts:
  - 3 lap labels write Ø;
  - 2 note lines write d;
  - 14 texts write a thousands comma, and 5 write a number of four digits or more without one.
- **The key plan's height,** from main's block heights:

  | Case | With #1557's 60 mm title block | With option A's 33.4 mm legend | With option B's 4 lines |
  |---|---|---|---|
  | CS-02 | 196.3 mm | 160.9 mm | 178.7 mm |
  | CS-09, the smallest | 143.5 mm | 108.1 mm | |

- **Every sheet text it quotes is checked against the run.** The builder stops if the sheet no longer prints it.

### The machinery and the sources

- **The machinery** is #1557's page's. 95 numbers are checked, and the layout check is clean in all 8 drawings.
- **The sources** are the owner's copies. They are cited here, not kept:
  - ACI 315R-18 §4.11 and Table 4.3, in ACI MNL-66(20);
  - the IStructE/Concrete Society Standard Method of Detailing Structural Concrete, 3rd edition (2006), §3.4 and
    §3.13. The 4th edition in the library is a scan without text;
  - BS 8666:2020.

## The owner's answers: #1560 is settled

2026-12-23, word for word:

> «A · مفتاح في كتلة خاصة فوق الملاحظات (مُوصى به)»

> «D · d في كل مكان (مُوصى به)»

> «F · بلا فاصل في اللوحات (مُوصى به)»

**The legend (A).** A LEGEND block stands above NOTES in the blocks column.
- It lists the symbols and abbreviations printed on its own sheet. Each one is drawn as the sheet draws it, beside its
  meaning. On CS-02 that is 12 entries in 6 rows of 2, and the block is 33.4 mm tall.
- The key plan takes what is left: 160.9 mm on CS-02 with #1557's 60 mm title block, and 108.1 mm on CS-09.
- Sheet 3 (#1597) draws the same column through `RebarXSheet2.Paper`, so it carries a legend too, with its own
  entries.

**The lap's multiple (D).** It is `d` everywhere.
- The 3 lap labels on CS-02's drawings change from `LAP 1500 mm (60Ø)` to `LAP 1500 mm (60d)`. They come from
  `BarLabels.Lap`, which draws in both the window and the sheets.
- The notes already write `60d`.

**Thousands (F).** The sheets write no separator.
- «في اللوحات» is plural, so this covers every sheet the tool exports.
- The 14 texts on CS-02 that write a comma today change. For example:
  - `L = 12000`;
  - `A = 1050`;
  - `BARS ARE CUT FROM 12000 mm STOCK LENGTHS`;
  - the notes' laps, `60d = 1500 mm (H25)`;
  - #1557's subtitle, `24 PILES · DIAMETER 1200 · ELEVATION AND SECTIONS`.
- The window's tables and fields keep Excel's commas (v26). Its Drawing tab shows the sheets' own scenes, so it shows
  them as the sheets print them.

The record, with what the build touches, is on #1560.
