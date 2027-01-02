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

## The owner's answer: #1524 is settled

2026-12-23, word for word:

> «A يتنقل بره الوصلة» (#1524 -7984789917)

It is the recommended option: the section is cut at the nearest place in its zone clear of laps, and the elevation's cut mark moves
with it.

- **A zone with no clear place** (a short zone inside a lap, or staggered laps that leave no gap) keeps the section at its middle,
  titled «AT LAP», option B's words. This is the coordinator's ruling, and option A on the page said the same.
- **The build's spec** is on #1524, comment -7984925453. Its rule is in `spec/rule1524.py`, which runs on the cases' `facts.json`.
- **Order:** the Drawings lane, with #1523 part b, after #1374.

## Optional lap details and the added-bar example in #1692

On 2026-12-24 the owner asked for a section through the lap in this example.
Keep the ordinary sections clear of the lap so they still show the cage above and below.
The owner also asked for a switch in Settings, on by default. The drawing follows these rules.

1. An ordinary cut in a lap moves to the nearest clear position in the same zone using the rule above.
   A clear length of at least 400 mm leaves 200 mm at either end. A shorter one uses its midpoint.
   When equally near, use the upper one. If the whole zone is lapped, keep its cut and label it **AT LAP**.
2. **Show lap sections** is off by default, including for a missing or blank value. With Yes, add a detail when
   S-01 flags the lap or the number of occupied bar positions changes within the lap.
3. Use the midpoint of the stretch with the tightest gap. Label the section **AT LAP** and use the
   same depth and letter on the elevation, in the window and on the sheet. A forced section
   replaces this detail only if it crosses that tightest stretch. When letters would overlap,
   move the letters with short leaders and keep the marks at their true depths.
4. Turning the option off hides additional details. The ordinary cuts, spacing checks, bar lengths
   and quantities follow the same rules in either setting.

See [the example and measurements](../2026-12-23-added-bars-spacing-1692/README.md).
