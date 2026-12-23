# #1744, #1746 and #1459: how the rings are detailed, spaced and marked

- **The artifact:** https://claude.ai/artifact/6WynEKLZWzGNSN8c86azRc
- **`index.html`** asks three questions, on cases 04, 06 and 15:
  - **#1744, how many ring details:** **A (recommended)** one detail with a line for each mark, as the sheet's spiral detail already
    has, 5 mm more height; B a detail for each mark, about 115 mm more each. Where they do not fit, the sheet drops every detail;
  - **#1746, how the spacing is written:** **C (recommended)** the spacing the rings are drawn at, in whole mm, and the last gap
    where it is short: «@1800», «@1286», «@2000, LAST 1000»; D «EQUALLY SPACED, MAX. 2000»; E «(7 SPACES @1285.7)»;
  - **#1459, identical rings and spirals:** **F (recommended)** one mark, as the owner chose for the main bars; G a mark for each
    zone, as today. The main bars are not asked again.

## Sources

- ACI MNL-66(20), p. 406: a callout is clear when it says whether it counts ties or spaces. «6 H20 @1800» counts rings.
- IStructE's Standard Method, 3rd ed., p. 156: spaces counted along a dimension line, the form E borrows.
- Neither says how a spacing that is not whole, or a last short gap, is written. The recommendations are the session's own.

## For the build

- In A, a line says `A = …` only where the marks' A differ; the ring is then drawn at the larger, and its dimension reads «A».
- In A and B the detail's lines carry no spacing: it belongs to the zone, and the elevation says it.
- A groups the marks by bar size, so rings of two sizes still get a detail each.
- F here is only on the drawing (`RXMERGE`); the build does it in the core, with #1459's main bars.

## Rebuild

`main/` is an export of `edaece56`; `cases/` holds the workbooks of cases 04, 06 and 15, from PRs #1750, #1751 and #1753, and
`15b`, which is case 15 with a ring spacing of 1400.

```
python -P patch.py main
dotnet build main/docs/rebarx/cases/harness/Cases.csproj -p:REPO=<main> -o bin
bash render.sh
python -X utf8 -P measure.py   # model.json and crops/
python -X utf8 -P assemble.py  # build.py, from #1560's page builder and part1744.py
python -X utf8 -P build.py --model model.json --work . --out index.html > question.json
```

## The owner's answers: #1744, #1746 and #1459 are settled

2026-12-23, word for word:

> «A تفصيلة واحدة» (#1744 -7984551436)

> «C المرسومة» (#1746 -7984723235)

> «F علامة واحدة» (#1459 -7984758501)

All three are the recommended options. The build comes in two steps:

- **#1459 first, in the core:** one mark for identical main bars, rings and spirals. The BBS row counts every zone; the elevation's
  callout keeps each zone's own count. Spec: #1459, comment -7984822365.
- **Then #1744 with #1746, on sheet 2, as one PR,** after #1655 too. Spec: #1744, comment -7984823258.
- One mark with two spacings, as case 06 has after #1459, reads «(04) · 7 H20 · L = 3850» on the detail. The spacings are on the
  elevation: «(04) · 4 H20 @1000» and «(04) · 3 H20 @2000».
