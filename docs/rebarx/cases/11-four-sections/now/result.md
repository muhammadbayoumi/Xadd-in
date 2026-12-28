# 11-four-sections: printed by RebarX at `723e5d27`

**Against expected.json: matches**

## Sheets

- P1 - Sheet 2: [PDF](<P1 - Sheet 2.pdf>), [PNG](<P1 - Sheet 2.png>)
- P1 - Sheet 3: [PDF](<P1 - Sheet 3.pdf>), [PNG](<P1 - Sheet 3.png>)
- P1 - Sheet 4: [PDF](<P1 - Sheet 4.pdf>), [PNG](<P1 - Sheet 4.png>)

## RebarX's findings

- Warning Z-09: P1's last two rings are 925 mm apart from 0 to 9,000 mm. You entered 2,000 mm. Settings puts a ring at the bottom of each zone. Choose From top to leave it out.

## Bar bending schedule

Lengths in mm, masses in kg.

| Member | Bar mark | Type and size | No. of members | No. in each | Total no. | Length | Shape code | A | B | C | Mass |
|---|---|---|---|---|---|---|---|---|---|---|---|
| P1 | P1-01 | H25 | 4 | 6 | 24 | 10000 | 00 | 10000 |  |  | 924.8 |
| P1 | P1-02 | H25 | 4 | 6 | 24 | 5500 | 00 | 5500 |  |  | 508.6 |
| P1 | P1-03 | H12 | 4 | 16 | 64 | 12000 | 77 | 1000 | 100 | 3.864107077 | 681.8 |
| P1 | P1-04 | H12 | 4 | 1 | 4 | 4125 | 77 | 1000 | 100 | 1.328286808 | 14.6 |
| P1 | P1-05 | H12 | 4 | 5 | 20 | 12000 | 77 | 1000 | 150 | 3.861605332 | 213.1 |
| P1 | P1-06 | H12 | 4 | 1 | 4 | 5625 | 77 | 1000 | 150 | 1.810127499 | 20 |
| P1 | P1-07 | H12 | 4 | 1 | 4 | 7025 | 77 | 1000 | 100 | 2.262112685 | 24.9 |
| P1 | P1-08 | H20 | 4 | 6 | 24 | 3850 | 75 | 925 | 960 |  | 227.9 |

## Clauses

26 met, 6 failed, 0 not modelled.

| Type | Check | Source | Kind | Limit | Value | Verdict |
|---|---|---|---|---|---|---|
| P1 | least longitudinal steel, unless the design says otherwise | EN 1536:2010+A1:2015, 7.5.2.2, Table 3 | RQ | 0.25 % of Ac (Ac over 1.0 m2) | 2945 mm2 (0.26 %) | meets |
| P1 | longitudinal steel at least 0.0025 Ag (SDC A/B; strength exception) | ACI 318M-25, 13.4.4.1.1(b) | RQ | 0.25 % | 0.26 % | meets |
| P1 | a practical lower bound of 0.5 % of the gross area, full depth | FHWA GEC 10 (FHWA-NHI-18-024), 6.3 | RC | 0.5 % | 0.26 % | fails |
| P1 | at least four bars of 12 mm | EN 1536:2010+A1:2015, 7.5.2.3 | RQ | 4 bars, 12 mm | 6 bars, 25 mm | meets |
| P1 | at least six bars enclosed by a spiral | ACI 318M-25, 13.4.4.1.1(a), 10.7.3.1(c) | RQ | 6 bars | 6 bars | meets |
| P1 | bar spacing at most 400 mm (0-4.5 m) | EN 1536:2010+A1:2015, 7.5.2.5 | RC | 400 mm c/c | 249 mm c/c | meets |
| P1 | clear distance between bars at least 100 mm (0-4.5 m) | EN 1536:2010+A1:2015, 7.5.2.6 | RQ | 100 mm | 221 mm | meets |
| P1 | clear distance at least the larger of 5 x aggregate and 127 mm (0-4.5 m) | AASHTO LRFD 10th ed. (2024), 5.12.9.5.2 (cited by GEC 10 6.3) | RQ | 127 mm | 221 mm | meets |
| P1 | bar spacing at most 400 mm (4.5-9 m) | EN 1536:2010+A1:2015, 7.5.2.5 | RC | 400 mm c/c | 498 mm c/c | fails |
| P1 | clear distance between bars at least 100 mm (4.5-9 m) | EN 1536:2010+A1:2015, 7.5.2.6 | RQ | 100 mm | 450 mm | meets |
| P1 | clear distance at least the larger of 5 x aggregate and 127 mm (4.5-9 m) | AASHTO LRFD 10th ed. (2024), 5.12.9.5.2 (cited by GEC 10 6.3) | RQ | 127 mm | 450 mm | meets |
| P1 | spiral at least 6 mm and a quarter of the largest bar (0-3 m) | EN 1536:2010+A1:2015, 7.5.3.1, Table 4 | RC | 6.25 mm | 12 mm | meets |
| P1 | spiral bar at least 10 mm (0-3 m) | ACI 318M-25, 13.4.4.1.1(e), 25.7.3.2 | RQ | 10 mm | 12 mm | meets |
| P1 | clear gap between spiral turns at least the bars' clear distance of 7.5.2 (0-3 m) | EN 1536:2010+A1:2015, 7.5.3.2 | RQ | 100 mm | 88 mm | fails |
| P1 | clear gap between transverse bars at least 127 mm (0-3 m) | AASHTO LRFD 10th ed. (2024), 5.12.9.5.2; GEC 10 6.4 | RQ | 127 mm | 88 mm | fails |
| P1 | spiral at least 6 mm and a quarter of the largest bar (3-6 m) | EN 1536:2010+A1:2015, 7.5.3.1, Table 4 | RC | 6.25 mm | 12 mm | meets |
| P1 | spiral bar at least 10 mm (3-6 m) | ACI 318M-25, 13.4.4.1.1(e), 25.7.3.2 | RQ | 10 mm | 12 mm | meets |
| P1 | clear gap between spiral turns at least the bars' clear distance of 7.5.2 (3-6 m) | EN 1536:2010+A1:2015, 7.5.3.2 | RQ | 100 mm | 138 mm | meets |
| P1 | clear gap between transverse bars at least 127 mm (3-6 m) | AASHTO LRFD 10th ed. (2024), 5.12.9.5.2; GEC 10 6.4 | RQ | 127 mm | 138 mm | meets |
| P1 | spiral at least 6 mm and a quarter of the largest bar (6-9 m) | EN 1536:2010+A1:2015, 7.5.3.1, Table 4 | RC | 6.25 mm | 12 mm | meets |
| P1 | spiral bar at least 10 mm (6-9 m) | ACI 318M-25, 13.4.4.1.1(e), 25.7.3.2 | RQ | 10 mm | 12 mm | meets |
| P1 | clear gap between spiral turns at least the bars' clear distance of 7.5.2 (6-9 m) | EN 1536:2010+A1:2015, 7.5.3.2 | RQ | 100 mm | 88 mm | fails |
| P1 | clear gap between transverse bars at least 127 mm (6-9 m) | AASHTO LRFD 10th ed. (2024), 5.12.9.5.2; GEC 10 6.4 | RQ | 127 mm | 88 mm | fails |
| P1 | a spiral is anchored by 1.5 extra turns at each end | ACI 318M-25, 25.7.3.4 | RQ | 1.5 turns | OneAndAHalf | meets |
| P1 | spiral lap at least the larger of 300 mm and 48 db (uncoated deformed bar) | ACI 318M-25, 25.7.3.6, Table 25.7.3.6 | RQ | 48 db | 48 db | meets |
| P1 | execution cover, unless otherwise agreed | EN 1536:2010+A1:2015, 7.7.2 | RQ | 60 mm | 100 mm | meets |
| P1 | cover of a deep foundation cast against the ground | ACI 318M-25, Table 20.5.1.3.4 | RQ | 75 mm | 100 mm | meets |
| P1 | cover by diameter: 3 in. to 3 ft, 4 in. to 5 ft, 6 in. above | FHWA GEC 10 (FHWA-NHI-18-024), 6.9 (citing AASHTO) | RQ | 100 mm | 100 mm | meets |
| P1 | longitudinal bars from the top for at least 3 m or 3 D | ACI 318M-25, 13.4.4.1.1(c) | RQ | 3600 mm | 9000 mm | meets |
| P1 | longitudinal steel over the full depth | FHWA GEC 10 (FHWA-NHI-18-024), 6.3 | RC | cage to the toe | 100 mm of shaft below the cage | meets |
| P1 | at least 3 spacers per level, levels at most 3.0 m apart | EN 1536:2010+A1:2015, 8.3.5.1 | RQ | 3 per level, 3000 mm | 4 per level, 2400 mm | meets |
| P1 | internal bracing for a cage of length to diameter 8 or more | FHWA GEC 10 (FHWA-NHI-18-024), 6.10 | RC | L/D < 8, or bracing | L/D 7.5; stiffening rings only | meets |
