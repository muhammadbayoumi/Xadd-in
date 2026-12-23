# #1523: a cage shorter than its pile

Sheet 2 draws CS-01's 12 m pile as if it ended with its 8 m cage.

- **The artifact:** https://claude.ai/artifact/H1bN6dq5eYjqYqBjfRjLLq
- **`index.html`** asks two questions:
  - how the shaft below the cage is drawn: **A (recommended)** a broken shaft with CAGE BOTTOM, TOE and «UNREINFORCED 4000»;
    B the whole shaft at the elevation's own scale; C words only;
  - what is written where piles of one type have different toes: **D (recommended)** the range; E the deepest; F a line for
    each toe with its piles. The example is assumed: six of CS-01's twelve piles made 1.5 m deeper.

## What was measured

The cage's height on paper, main `57431699`: 475 mm today and in C, 435 mm in A whatever the shaft's length, 327 mm in B, and
136 mm in B if the same cage stood in a 30 m pile. A's 44 mm band for the broken shaft is the session's own number.

No source read says how a drawing shows a partial cage (ACI 318M-25, EN 1536, GEC 10), so both recommendations are the
session's own. The core already gives the gap (`PileLevels.GapBelowCage`); nothing in the UI reads it.

## For the build

- Only a cage with 500 mm or more below it is drawn so (the spec's rule 1); a full-length cage keeps today's drawing.
- The drawings here pass the toes in by hand (`RXTOES` in render.sh). The build needs each type's toes in its schedule.
- The toe's detail is #1411, and the levels in general #1412.

## Rebuild

`main/` is an export of the repository, with #1513's harness set to BS 8666:2020 (`patch2020.py`, in the #1522 page's folder,
PR #1695) and its `Program.cs` limited to CS-01. Copy the scripts beside it.

```
bash build.sh <a clone that has 57431699>   # patches the export (patch.py) and builds the harness
bash render.sh
PYTHONPATH=. python -X utf8 -P measure.py   # model.json and crops/
python -X utf8 -P assemble.py               # build.py, from #1560's page builder and part1523.py
python -X utf8 -P build.py --model model.json --work . --out index.html > question.json
```

## The owner's answers: #1523 is settled

2026-12-23, word for word:

> «A خط كسر» (#1523 -7984120847)

> «D المدى» (#1523 -7984287074)

The shaft below the cage is drawn shortened by a break line, with CAGE BOTTOM, TOE and the unreinforced length. Where piles of
one type have different toes, one line gives the range, from the highest to the deepest.

**The build's spec** is on #1523, comment -7984394201, in two parts: the core's toes, then sheet 2.

The coordinator ruled what is written for what is left below the cage (2026-12-23). None of it was on the page:

- the type's bottom cover or less: nothing;
- more than that, under 500 mm: today's drawing, and one line of words with the toe and the unreinforced length;
- 500 mm or more: the shaft with its break line.
