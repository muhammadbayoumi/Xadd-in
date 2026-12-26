# #1522: how RebarX checks the bored-pile detailing rules, and which code a new project starts on

This is problem 7 of #1513's one-at-a-time series («مشكلة واحدة فى المرة»). In the owner's question queue it comes after
#1624, 1299c's page, #1132 step 3's page (#1658) and #1438's page (#1599). The owner is asked only on the coordinator's go.

- **The artifact:** https://claude.ai/artifact/AivAjFtgDseecx6Pgb2EvJ
- **`index.html`** is rev 1. It asks two questions:
  - how RebarX checks the rules: A, B or C;
  - if A, which code a new project starts on: D, E or F.

## What the page counts

#1513's harness ran on main 5ae288f7 with BS 8666:2020 (`patch2020.py`, the owner's default on #1555). Its 16 cases hold
19 pile types. The study's clause checker read each type against the clauses of four sources:
- EN 1536;
- ACI 318M-25;
- AASHTO LRFD;
- FHWA GEC 10.

The checker is `docs/rebarx/pages/2026-12-22-pile-case-studies/review.py`, unchanged, and its output is
`runs/out-y2020/review.json`.

- **63 checks fail.** RebarX already raises 2 of them, through S-01, so **61 fail with no warning**. This is the table
  "البنود المكسورة اليوم".
- **By code, for options A and D to F:**

  | Code | Warnings | Types |
  |---|---|---|
  | ACI 318 | 5 | 3 |
  | EN 1536 | 11 | 8 |
  | AASHTO + GEC 10 | 45 | 17 |

  Under B, all 61 are raised.
- **The case drawn is CS-02's P1.** Its window Messages list would read:
  - ACI 318: no warning;
  - EN 1536: 1 warning, the spiral gap (88 mm against 100);
  - AASHTO + GEC 10: 4 warnings, which are the steel ratio, the spiral gap against 127 mm, the cover, and the laps at one level.
  - B lists all 5.

  The warnings' wording on the drawings is not decided. They show what each warning says, not its final words.
- **Main moved on.** Main reached b9111c66 before this page was saved, but changed no code after 5ae288f7 (only docs), so
  the counts hold.

## The session's own readings, marked on the page

- **ACI 318M-25 25.7.3.1(b)** caps a spiral's clear spacing at 75 mm. The deep-foundation clause, 13.4.4.1.1(e), names
  only the spiral's size and its anchorage (25.7.3.4). The session reads the cap as not binding a pile, so ACI's set has
  no 75 mm rule. If it did bind a pile, its warnings would contradict EN 1536's (at least 100 mm) and AASHTO's (at least
  127 mm).
- **D's reason.** A blank lap in RebarX takes ACI 318-19's lap (#1368). RebarX's default cover is 75 mm
  (`PilePreferences.DefaultCover`), which is ACI's limit for a pile cast against the ground (Table 20.5.1.3.4). Choosing
  the code itself is the session's recommendation.
- **Out of scope in every option:** S-01 and its Settings minimum stay as they are.

## Rebuild

```
python -P ../2026-12-22-pile-case-studies/review.py runs/out-y2020/facts.json runs/out-y2020/review.json
python -P build.py --model runs/out-y2020/review.json --work runs --out index.html > question.json
```

Both rebuild byte-identically. The builder checks 77 numbers against the model. It also refuses to build if CS-02's
warnings stop matching what options D and E say in words. The layout check was clean in 8 drawings.

To rerun the harness itself, see `docs/rebarx/pages/2026-12-22-pile-case-studies/harness`, then `python -P patch2020.py
<export>` before the build (as in #1560's folder).

## The owner's answers: #1522 is settled

2026-12-23, word for word:

> «A مرجع واحد» (#1522 -7984876684)

> «D ACI 318» (#1522 -7984965608)

Both are the recommended options: one detailing reference, chosen in Settings, and a new project starts with ACI 318.

- **The build's spec** is on #1522, comment -7986668913 (it replaces -7985055403): part a, the core with ACI 318-25's rules only, and part b, the choice in Settings.
  EN 1536, and AASHTO with GEC 10, follow as parts of their own. A reference is not offered before its rules are built.
- **`spec/aci1522.py`** runs the spec's rules on a harness's `facts.json`. On `runs/out-y2020/facts.json` it gives 3 warnings: CS-05's
  D-02, and D-05 on both types of CS-06. The page showed 5, from the rules before the correction below.
- **Against the reading above of 25.7.3.1(b):** 25.7.3.3 exempts deep foundations by name, and 25.7.3.1 does not. This was not on the
  page when the owner answered. The 75 mm cap would warn on all 19 types here, so it is not in the spec. The coordinator has since
  ruled on it: see the correction below.

## Correction, 2026-12-23: a pile's wound bar can be a tie

The reading above of 25.7.3.1(b) was weak, and the page did not say why the cap need not apply. The code does:

- 13.4.4.1.1(e) allows a pile ties or spirals, and names continuously wound ties, with one extra turn at each end.
- R25.7.2.3 calls a circular wound bar that does not meet 25.7.3 a tie. Its spacing is then 25.7.2.1(b)'s, which
  13.4.4.1.1(f) asks for only where the main steel is needed for compression and passes 1 %.

`python -P spec/ties1522.py <facts.json>` counts both readings. As ties, 0 of the study's 19 types and 0 of the printed cases' 16
exceed the spacing. Under the 75 mm cap, all 19 and all 16 warn.

Read as a tie, the spec's D-01, D-04, D-05 and D-06 take other limits, and a spacing rule joins them: the table is on #1522, comment
-7986128139. The page's 5 ACI warnings would then be 3. The page itself is unchanged, and stands as the owner saw it.

**Ruled, 2026-12-23** (the coordinator, #1522 -7986150341): RebarX reads the wound bar as a tie. The full spec is now -7986668913, which
replaces -7985055403. The lap, D-06, waits for the concrete's strength in #1792. `spec/aci1522.py` runs the new rules.
