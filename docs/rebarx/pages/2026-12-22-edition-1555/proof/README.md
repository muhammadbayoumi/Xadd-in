# #1555's build, checked through #1513's case harness

The owner chose BS 8666:2020 for a new project from runs of #1513's case harness on a patched copy of main
(`../patch2020.py`, `../runs/`). The build that makes it real must give the same result through the same harness,
and must leave a project on BS 8666:2005 as it was. These are the runs that check both. They were made on the PR's
head e9e02b90, which holds main 2bf0a904; the commits after it change only this folder.

## The four copies

Each is an exported copy, built and run as `../README.md` says under *Rebuild*:

| Copy | Tree | Harness preferences |
|---|---|---|
| main | main 2bf0a904 | as they are: they name BS 8666:2005 |
| main, patched | main 2bf0a904 with `../patch2020.py` | as they are |
| branch | the PR's head e9e02b90 | as they are |
| branch on 2020 | the PR's head e9e02b90 | `BarShapeReference.Bs8666Of2020` in place of `Bs8666Of2005` in `Prefs`, on the copy only |

`compare_facts.py <base facts.json> <other facts.json> <label>` prints every leaf that differs, then, case by case, the
bars that changed, the weight, and the notes.

## What they give

1. **branch against main: nothing differs.** `facts.json` has 0 leaves that differ. The 14 PDFs are byte for byte
   the same. The 14 DXFs differ only in the 4 header values that hold the time they were written; the DWGs hold
   the same times.
2. **branch on 2020 against main, patched: nothing differs**, in the same three ways.
3. **branch on 2020 against main:** of 122 bars, 21 change, and all 21 are rings, each 25 mm longer. The cases'
   weights rise 0.017% to 0.158%. The 14 sheets the harness exports differ in three ways only, counting each
   sheet's texts as a set: note 2 names BS 8666:2020, the H note takes a second line for the grades above 12 mm,
   and each ring detail gives its new length. Every other text is the same.
4. **Against the runs the owner was shown** (`../runs/`, made on main 36195a5f): the same 21 rings, with the same
   sizes and lengths, add the same kilograms to each case, to the last digit. Main has since taken #1500, whose
   bars that stop end at their zone. That gives 122 bars where there were 124, numbers two rings one lower (CS-02's
   P1-09 is now P1-08, CS-13's L2-09 is L2-08), and moves the weights of CS-02, 09, 13, 14 and 15, so those
   cases' percentages differ from the page's in the third decimal place.
