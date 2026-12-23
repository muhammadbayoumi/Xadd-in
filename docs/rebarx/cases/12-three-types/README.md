# 12: three pile types in one project

[Case 01](../01-simple-pile/README.md) with one thing changed.

| Input | Case 01 | Here |
|---|---|---|
| Pile types | P1 | **P1; P2: Ø900, 8 H25, 4 piles; P3: Ø1500, 16 H25, 2 piles** |

## The schedule by hand

- **P1:** case 01's, 2,800.0 kg.
- **P2:** main bars 10,000. Spiral A = 700, 62.5 turns of 2,166.6 = 135,413: **11 of 12,000 and one of 9,750**. Rings A = 625, 2,885.7 up to **2,900**. 1,908.1 kg for four piles.
- **P3:** main bars 10,000. Spiral A = 1,300, 62.5 turns of 4,049.2 = 253,072: **22 of 12,000 and one of 1,750**. Rings A = 1,225, 4,770.6 up to **4,775**. 1,846.3 kg for two piles.

`tools/rebarx/pile_model.py`, the independent model, gives the same bars.

## What the print shows

[before/](before/) was printed on 2026-12-23 with the product code of main `57431699`, and [now/](now/) after #1561's first piece, which moved the first ring and the first turn to 75 mm below the head.

RebarX gives this schedule exactly, with no finding. Marks start again at 01 in each type, each sheet has its own number, and each key plan shows its own piles: P-01 to P-04, P-05 to P-08, and P-09 and P-10.

**P2's ring detail is spoiled:** the lap's dimension runs through the title and through the label.

| On the sheet | Issue |
|---|---|
| On P2, Ø900, the ring's lap dimension crosses «RING 04 1:10» and «L = 2,900». **New, found by this case** | #1745 |

The problems that case 01's sheet has are here too: #1412 · #1359 · #1411 · #1557 · #1560 · #1734 · #1735.

## Clauses that fail

- **P3, practical least steel of 0.5 % (GEC 10 6.3, a recommendation):** 0.44 %. The input's own choice.
- **P2, internal bracing at a length of 8 diameters or more:** not modelled, RebarX has no bracing bars.
