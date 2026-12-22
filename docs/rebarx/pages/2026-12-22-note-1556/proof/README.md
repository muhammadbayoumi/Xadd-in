# #1556's proof: #1626 against the owner's page

The brief asked that #1556's build give the owner's page's results, run through #1513's case harness. This folder holds the comparison.

## What was run

#1513's harness (`docs/rebarx/pages/2026-12-22-pile-case-studies/harness`) was run twice, on BS 8666:2020, the edition a new project takes:
- main 46dcc895 (#1555 merged, before #1556);
- #1626 at bc5145a4.

The harness's preferences name BS 8666:2005, so each run used a copy of the harness with `BarShapeReference.Bs8666Of2005, keyPlan` changed to `BarShapeReference.Bs8666Of2020, keyPlan`. The repository's harness is unchanged.

From a copy of each tree:

```
dotnet build <harness copy>/Harness.csproj -p:REPO=<tree> -o <bin>
<bin>/Harness.exe <out>
python -I docs/rebarx/pages/2026-12-22-edition-1555/proof/compare_facts.py <main out>/facts.json <1626 out>/facts.json "main 46dcc895 vs #1626, both 2020"
```

`compare-main-1626.txt` is that comparison's output.

## What it shows

**The notes are the owner's page's.** On all 14 sheets, #1626's notes equal those of the owner's page (`../runs/out-yA/facts.json`, option A).
- The two sheets cut to the mm, CS-02 P1 and CS-06 R1, read "SHAPE CODES AND STEEL NOTATION TO BS 8666:2020.".
- The other 12 read "THIS SCHEDULE COMPLIES WITH BS 8666:2020.".

**The bars differ from main only by the 5 mm dimensions.** These are the box's dimensions, ticked in a new project (2020 7.2):
- 17 rings change A or B: a ring's A goes down, its lap up.
- 4 spirals change A and C: the outside diameter goes up.
- Three cut lengths change:
  - CS-03 L1-08: 10,075 → 11,500.
  - CS-16 L3-06: 11,025 → 11,925.
  - CS-04 C1-05: 3,025 → 3,000.
- Three weights change: +0.017 %, +0.013 % and −0.017 %.
- The other leaves that differ follow from these:
  - the rings' drawn diameters;
  - the sheet's viewport boxes;
  - the lap labels;
  - the preference's name in the facts (`rounding`: `TwentyFiveMm` became `AsCode`).

**The ring detail's lap label.** With B rounded up from 768, it read "LAP 770 mm (48.125Ø)". The owner chose «LAP 770 mm (48Ø)» on 2026-12-23 (#1556): B, then the lap Settings asks for, which B meets. `DetailsSceneTests` holds H12 (580 mm, 48Ø) and H16 (770 mm, 48Ø).

## The vectors against main

`vectors-diff-main.txt` compares the model's vectors with main's at 0e05b212, after #1582, case by case (`vectors_diff.py`, run from the repository's root: `python -I <this folder>/vectors_diff.py 0e05b212 0e05b212 <out>`). Main's `CutLengthRounding` is read as the box: `TwentyFiveMm` ticked, `OneMm` not.
- **Added:** #1556's own two cases, `round-as-code` and `round-as-code-not-ticked`.
- **Gone:** none. **Inputs changed** beyond the rounding key: none.
- **Unchanged:** 37 cases, every case not ticked among them.
- **Changed:** 16 cases, every one ticked. Each change is a dimension to 5 mm (2020 7.2), with the turns, lengths and weights that follow from it:
  - a ring's A, 976 → 975: `example-p1`, `example-p1-projection`, `example-p1-one-lap`, `caps-example-p1`, `bottom-cover` (its four types), `bottom-cover-refused`, `model-fields`, `model-fields-low`, `model-fields-high`, `model-fields-refused`;
  - rings' A, 962 → 960 and 976 → 975: `projection-reaches-the-cut-off`, `size-change`;
  - a ring's A, 1266 → 1265: `long-cage`;
  - `spiral-sizes-and-ring-zones`: spirals' A 842 → 845, their turns and one length (10,675 → 11,225); rings' A 778 → 775 and 648 → 645, and one ring's length (2,375 → 2,350);
  - #1582's two 25 mm cases, `bundle-count-drop-25-mm` and `bundle-first-bar-whole-25-mm`: the spirals' A 792 → 795, their turns and closing piece (750 → 1,025; 4,350 → 4,625). Their bundle bars, what the cases test, are unchanged.
