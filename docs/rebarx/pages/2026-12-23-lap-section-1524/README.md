# #1524: a section cut that falls in a lap

CS-04's cage has 24 bars. Its section A is cut at 10.00 m, inside the lap from 8.80 to 10.72 m, and draws 48 dots.

- **The artifact:** https://claude.ai/artifact/Wg89NGxV6vdskTTf1XidGm
- **`index.html`** asks where such a section is cut:
  - **A (recommended):** it moves to the nearest place in its zone clear of laps. CS-04's goes to 10.92 m and draws 24 dots.
    A zone that is all lap keeps its middle and is titled AT LAP.
  - **B:** it stays, 48 dots, titled AT LAP.
  - **C:** as today: 48 dots and no word of why.

## What was measured

In #1513's 19 pile types, 3 of 37 cuts fall in a lap: CS-04's A, and CS-03's B and C. CS-03's C stands exactly on a lap's top
edge. 200 mm from the lap's end is this session's own number.

IStructE's Standard Method (3rd ed., 3.18) says a section shows only what is in its plane, so both bars of a lap are rightly
drawn. No rule was found, there or in ACI MNL-66, on where to cut a section relative to a lap. The recommendation is the
session's own. Its cost: the section no longer shows how crowded the lap is.

## Rebuild

`main/` is an export of `89f7eed5` patched by `base1735.py` (#1735's patch: bracketed marks, and the section callouts main does
not draw yet), then by `patch.py`. #1513's harness in it is set to BS 8666:2020 (`patch2020.py`, in the #1522 page's folder, PR
#1695) and its `Program.cs` limited to CS-03 and CS-04. Build `Harness.csproj` with `-p:REPO=<main> -o bin`, then:

```
bash render.sh
PYTHONPATH=. python -X utf8 -P measure.py <facts.json>   # model.json and crops/; the facts are #1522's run, out-y2020
python -X utf8 -P assemble.py                            # build.py, from #1560's page builder and part1524.py
python -X utf8 -P build.py --model model.json --work . --out index.html > question.json
```

Waits on muhammadbayoumi/Xadd-in#1524: the owner's answer, asked by the coordinator (#328).

## Not done yet

- The owner's answer, recorded on #1524, and the build's spec.
