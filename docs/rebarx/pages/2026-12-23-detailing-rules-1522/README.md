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

## Waits on

- Waits on #1522: the owner's answers to the two questions, asked only on the coordinator's go.

## Not done yet

- Ask the owner (AskUserQuestion, from `question.json`), and record the answers word for word on #1522.
- Then write the build spec on #1522 for the session the coordinator names, and tell the coordinator.
