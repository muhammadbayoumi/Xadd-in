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

## The owner's answer: #1735 is settled

2026-12-23, word for word (#1735 -7984006606):

> «A نقطة في مكان فاضي»

The dot stays the one mark, and each callout moves to a place clear of the rings and the turns. All callouts stay. The
recommendation was D.

**The build's spec** is on #1735, comment -7984392940. `spec/` holds how its rule was tried on main `576b22c6`, on the cases of
`docs/rebarx/cases` and on harder variants of them (`spec/v`, made from cases 04, 05 and 06). With the rule, no main bar's or
lap's dot is on a ring; today 11 are, in 9 cases.

```
git archive 576b22c6 | tar -x -C main     # in a copy of spec/
python -P clear.py main
dotnet build main/docs/rebarx/cases/harness/Cases.csproj -p:REPO=<main> -o bin
bash run.sh                               # log/<case>.0 today, .1 the rule
python -X utf8 -P tally.py
```

Two things differ from the page's drawing of A: a main bar keeps 4 mm from a ring, not 5, and stays out of a lap's band.

## The owner's second answer, 2026-12-23: the spiral's dot in the middle

His words are on #1735, comment -7985254875. The main bar's dot stays as the spec had it. The spiral's dot moves from the turn's right
end to the turn at the pile's axis. Rule 4 of the spec (#1735 -7984392940) is changed to that.

- **`spec/middle.py`** draws it on the same export, after `spec/clear.py`.
- **`case01-middle.png`** is case 01 today and with the rule.
- **On cases 01 to 15** (13 is refused input) no leader slopes, no main bar's or lap's dot is on a ring, and the nearest main bar is
  11 mm of paper or more from the spiral's dot.
