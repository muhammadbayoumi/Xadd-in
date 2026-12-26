# RebarX cases

One folder for each situation RebarX handles, or still gets wrong. Each holds a real workbook, what the sheet must say, and the print. A problem is printed before its fix and again after it, and the two are set side by side.

| Case | What it shows | State |
|---|---|---|
| [01-simple-pile](01-simple-pile/README.md) | One pile type, one zone of each bar, no lap in the main bars | Schedule right; #1707, #1734 and the first ring and turn at the head (#1561) are fixed; the sheet has open problems (#1412, #1359, #1411) |
| [02-lapped-bars](02-lapped-bars/README.md) | A cage of 18 m: a lap in the main bars | Schedule and sheet right; case 01's open problems only |
| [03-fewer-bars-below](03-fewer-bars-below/README.md) | Two longitudinal zones, fewer bars below | Schedule and sheet right; case 01's open problems only |
| [04-smaller-bars-below](04-smaller-bars-below/README.md) | Two longitudinal zones, smaller bars below | Schedule right; one of the two rings has no detail (#1744); the size-change lap is not named (#1583) |
| [05-two-spiral-pitches](05-two-spiral-pitches/README.md) | Two spiral pitches | Schedule right, the lap of the two spirals included; the sheet does not show that lap (#1214) |
| [06-two-ring-zones](06-two-ring-zones/README.md) | Two ring zones | Schedule right; the second ring mark has no detail (#1744); one ring has two marks (#1459) |
| [07-short-last-bar](07-short-last-bar/README.md) | A run 500 mm over the stock length | Schedule right, and RebarX warns of the short bar (K-04) |
| [08-no-cap](08-no-cap/README.md) | No pile cap | Schedule right; no real level on the sheet (#1412) |
| [09-diameter-700](09-diameter-700/README.md) | A Ø700 pile | **Fails:** the schedule is right, but there is no sheet 2 (#1608), and the window does not say why (#1748) |
| [10-diameter-2000](10-diameter-2000/README.md) | A Ø2000 pile | Schedule and sheet right, with a warning of too little main steel (D-02, #1522); case 01's open problems only |
| [11-four-sections](11-four-sections/README.md) | Four sections, which adds sheet 3 | Schedule right, the laps of the spirals included; the sheets do not show those laps (#1214); sheet 3's sections have no titles (#1412); the same spiral bars have two marks (#1459) |
| [12-three-types](12-three-types/README.md) | Three pile types in one project | Schedule right; on Ø900 the ring's lap dimension crosses its texts (#1745) |
| [13-wrong-input](13-wrong-input/README.md) | A cage length typed in metres | Case 01’s full schedule with V-06 and Z-01. Sheet 2 cannot fit the 9 mm cage (#1839) |
| [14-thin-cap](14-thin-cap/README.md) | A cap thinner than the bars' projection | Schedule right, with the warning that the cap has no room for the bars (C-05, #1747) |
| [15-even-rings](15-even-rings/README.md) | Rings spread evenly | Schedule right; the rings are 1,785 apart and labelled @2000 (#1746) |
| [16-bundled-bars](16-bundled-bars/README.md) | Main bars in pairs, in three cages: a pair laps level at a joint | **Fails:** one bar has three marks (#1459). The rest of the schedule is right; the elevation does not show the pairs (#1808), and no note says how a pair's laps stand (#1809) |
| [17-larger-bars-below](17-larger-bars-below/README.md) | Two longitudinal zones, larger bars below: they run up past the change (#1558) | Schedule right; one of the two rings has no detail (#1744); the size-change lap is not named (#1583) |
| [18-all-in-metres](18-all-in-metres/README.md) | Case 13 with the zones typed in metres too | The bars are made, with a Warning that the cage is shorter than the pile is wide, and one that no spiral or ring is made (#1839) |
| [19-zones-too-short](19-zones-too-short/README.md) | The main bars' zones stop 1,000 short of the cage's end | Main bars end at 8,000 mm. Z-01 reports the 1,000 mm shortfall (#1839) |
| [20-zones-too-long](20-zones-too-long/README.md) | The main bars' zones run 1,000 past the cage's end | Main bars end at 10,000 mm. Z-01 reports the 900 mm extension below the toe (#1839) |
| [21-pairs-change-size](21-pairs-change-size/README.md) | Main bars in pairs, H32 then H25 | Drawn with Z-03 (#1579). The 39 full-length H32 bars still have two marks (#1459) |
| [22-full-bars-from-bottom](22-full-bars-from-bottom/README.md) | Case 02 with the full stock bars from the bottom (#1222) | Schedule and sheet right |
| [23-cage-on-the-toe](23-cage-on-the-toe/README.md) | Case 02 with its cage on the toe and no bottom cover (#1561) | Schedule and sheet right |
| [24-pairs-singles-pairs](24-pairs-singles-pairs/README.md) | Pairs that run on through a short stretch of single bars, beside a cage joint (#2083) | Schedule right. Bars of one length still have two marks (#1459) |

**Every sheet's PDF, by revision, is in [pdf/](pdf/README.md).**

## What a case holds

| Path | What it is |
|---|---|
| `NN-words.xlsx` | The case: RebarX's ten input tables, as Choose element › Pile makes them. Open it in Excel and press Calculate, or print it with `run.py`. |
| `expected.json` | What RebarX must give, worked out by hand and not copied from RebarX: the findings, the sheets it refuses, and the bar schedule. |
| `before/` | The print while the problem is open. It is never written again. |
| `now/` | The latest print: each sheet as PDF and PNG, and `result.md` with the findings, the schedule against `expected.json`, and the clauses of [the case studies' review](../pages/2026-12-22-pile-case-studies/README.md). |
| `README.md` | What to look at, and the issue of each open problem. |

## Print the cases

It needs the .NET SDK, and Python with openpyxl and PyMuPDF.

```
python -X utf8 docs/rebarx/cases/run.py
```

This prints every case with the RebarX in this checkout, into `now/`. Name a case to print it alone. It ends with an error when a case differs from its `expected.json`. That check covers the numbers only, so a drawing is still judged by eye.

`run.py` reads the workbook and takes it through RebarX's own reading, calculation and export. It does not go through Excel or the window.

## Check PDF, DWG and DXF text (#1928)

Run `python -X utf8 docs/rebarx/cases/check_cad.py` with the .NET SDK and openpyxl.
Add `--out <new-folder>` to keep the files. The check leaves each case's `now/` folder alone.

The check reopens the exports from each workbook and from case 01 at diameters 600 to 2,500 mm in 50 mm steps.
It compares every PDF text line with both CAD files, including native dimension text and repeated labels.
It reports known sheet refusals separately and fails on a new refusal or a text difference.
It also runs 600, 650 and 700 mm with H12 rings to cover the diameters where the original example cannot print.
It does not compare fonts or positions.

When a sheet's print changes, `run.py` also adds it to [pdf/](pdf/README.md) as the next revision. Give `--why "what changed (#issue)"` for the log there. A print that has not changed gets no new revision.

## Add a case

1. Copy the nearest case's folder, give it the next number, and change its workbook in Excel.
2. Work out `expected.json` by hand. For a wrong number, write the right one, so the case fails until the fix.
3. Run `run.py NN-words --freeze`. It prints the case and keeps the print as `before/`.
4. File the problem, and name its issue in the case's README and in the table above.
5. When the fix is merged, run `run.py NN-words --why "what changed (#issue)"`, compare `now/` with `before/`, and update the state.

`make.py` writes a workbook from nothing, for when RebarX's tables change.
