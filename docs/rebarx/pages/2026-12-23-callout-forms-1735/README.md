# #1735: how the elevation's leaders point at the bars

The owner on case 01's print, 2026-12-23: «المشاورة على الاسياخ فى Elevation مش افضل حاجة».

- **The artifact:** https://claude.ai/artifact/Rhtg61wWHRnwdt9ho8c29p
- **`index.html`** asks one question, with four forms beside today's:
  - **D (recommended, the session's own):** an arrow on a main bar, a dot on the spiral, a ring or a lap.
  - **A:** the dot stays, moved off the rings and the turns.
  - **B:** an arrow, a dot, and a tick on a ring.
  - **C:** main bars and laps named only in the section and the MAIN BARS column.
- Drawn on case 01 (`docs/rebarx/cases`) and CS-09's type C (#1513), at print size and enlarged, with section A of case 01.
  The marks are in brackets, as #1734 will write them.

## What was measured

On main `89f7eed5` the two piles have 11 callouts. Two have their dot on a ring that is not theirs: (01) in case 01 and
(07, 08) in type C. Three main bars' dots in type C touch a turn of the spiral. "On" and "touch" mean nearer than 1 mm of
paper, the session's own limit. In every option the nearest such ring is 4.3 mm away; the nearest turn to a main bar or a
lap is 1.2 mm in D, A and B.

## Why D, and what was left out

- In the lap's dark band B's tick almost disappears. IStructE's Standard Method, 4th ed., p. 64, also uses a short oblique
  for the end of a curtailed bar, so a tick can be misread.
- The same book, p. 62, points at bar layers with arrows and marks a leader's junction with its bar by a large dot. It draws
  them for slabs. Giving them to a pile's bar kinds is the session's judgement; no rule for a pile's elevation was found.
- Its zone lines, with an arrowhead at each end, were drawn too and left out: clear of the cut letters they need 7 mm more
  width, and they repeat the levels on the pile's left.

## Rebuild

`main/` is an export of the repository with `docs/rebarx/cases` (PR #1710) in it. Copy the scripts beside it.

```
bash build.sh <a clone that has 89f7eed5>   # patches the export's drawing code (patch.py) and builds both harnesses
bash render.sh                              # today's form and the four options
python -X utf8 -P measure.py                # model.json and crops/
python -X utf8 -P assemble.py               # build.py, from #1560's page builder and part1735.py
python -X utf8 -P build.py --model model.json --work . --out index.html > question.json
```

Before `build.sh`, #1513's harness was set to BS 8666:2020 (`patch2020.py`, in the #1522 page's folder, PR #1695) and its
`Program.cs` limited to CS-09. `t01.json` is case 01's tables, as `docs/rebarx/cases/run.py` makes them.
The section callouts are this page's: main draws none yet (#1328 b3b).

Waits on muhammadbayoumi/Xadd-in#1735: the owner's answer, asked by the coordinator (#328).

## Not done yet

- The owner's answer, recorded on #1735, and the build's spec.
