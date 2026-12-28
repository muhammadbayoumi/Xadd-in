# 12-three-types: printed by RebarX at `01db725c`

**Against expected.json: matches**

## Sheets

- P1 - Sheet 2: [PDF](<P1 - Sheet 2.pdf>), [PNG](<P1 - Sheet 2.png>)
- P1 - Sheet 3: [PDF](<P1 - Sheet 3.pdf>), [PNG](<P1 - Sheet 3.png>)
- P2 - Sheet 2: [PDF](<P2 - Sheet 2.pdf>), [PNG](<P2 - Sheet 2.png>)
- P2 - Sheet 3: [PDF](<P2 - Sheet 3.pdf>), [PNG](<P2 - Sheet 3.png>)
- P3 - Sheet 2: [PDF](<P3 - Sheet 2.pdf>), [PNG](<P3 - Sheet 2.png>)
- P3 - Sheet 3: [PDF](<P3 - Sheet 3.pdf>), [PNG](<P3 - Sheet 3.png>)

## RebarX's findings

- Warning Z-09: P1's last two rings are 925 mm apart from 0 to 9,000 mm. You entered 2,000 mm. Settings puts a ring at the bottom of each zone. Choose From top to leave it out.
- Warning Z-09: P2's last two rings are 925 mm apart from 0 to 9,000 mm. You entered 2,000 mm. Settings puts a ring at the bottom of each zone. Choose From top to leave it out.
- Warning Z-09: P3's last two rings are 925 mm apart from 0 to 9,000 mm. You entered 2,000 mm. Settings puts a ring at the bottom of each zone. Choose From top to leave it out.

## Bar bending schedule

Lengths in mm, masses in kg.

| Member | Bar mark | Type and size | No. of members | No. in each | Total no. | Length | Shape code | A | B | C | Mass |
|---|---|---|---|---|---|---|---|---|---|---|---|
| P1 | P1-01 | H25 | 4 | 12 | 48 | 10000 | 00 | 10000 |  |  | 1849.6 |
| P1 | P1-02 | H12 | 4 | 16 | 64 | 12000 | 77 | 1000 | 150 | 3.861605332 | 681.8 |
| P1 | P1-03 | H12 | 4 | 1 | 4 | 11450 | 77 | 1000 | 150 | 3.684615088 | 40.7 |
| P1 | P1-04 | H20 | 4 | 6 | 24 | 3850 | 75 | 925 | 960 |  | 227.9 |
| P2 | P2-01 | H25 | 4 | 8 | 32 | 10000 | 00 | 10000 |  |  | 1233.1 |
| P2 | P2-02 | H12 | 4 | 11 | 44 | 12000 | 77 | 700 | 150 | 5.538595107 | 468.8 |
| P2 | P2-03 | H12 | 4 | 1 | 4 | 9750 | 77 | 700 | 150 | 4.500108524 | 34.6 |
| P2 | P2-04 | H20 | 4 | 6 | 24 | 2900 | 75 | 625 | 960 |  | 171.6 |
| P3 | P3-01 | H25 | 2 | 16 | 32 | 10000 | 00 | 10000 |  |  | 1233.1 |
| P3 | P3-02 | H12 | 2 | 22 | 44 | 12000 | 77 | 1300 | 150 | 2.963584473 | 468.8 |
| P3 | P3-03 | H12 | 2 | 1 | 2 | 1750 | 77 | 1300 | 150 | 0.4321894023 | 3.1 |
| P3 | P3-04 | H20 | 2 | 6 | 12 | 4775 | 75 | 1225 | 960 |  | 141.3 |

## Clauses

61 met, 1 failed, 1 not modelled.

| Type | Check | Source | Kind | Limit | Value | Verdict |
|---|---|---|---|---|---|---|
| P1 | least longitudinal steel, unless the design says otherwise | EN 1536:2010+A1:2015, 7.5.2.2, Table 3 | RQ | 0.25 % of Ac (Ac over 1.0 m2) | 5890 mm2 (0.52 %) | meets |
| P1 | longitudinal steel at least 0.0025 Ag (SDC A/B; strength exception) | ACI 318M-25, 13.4.4.1.1(b) | RQ | 0.25 % | 0.52 % | meets |
| P1 | a practical lower bound of 0.5 % of the gross area, full depth | FHWA GEC 10 (FHWA-NHI-18-024), 6.3 | RC | 0.5 % | 0.52 % | meets |
| P1 | at least four bars of 12 mm | EN 1536:2010+A1:2015, 7.5.2.3 | RQ | 4 bars, 12 mm | 12 bars, 25 mm | meets |
| P1 | at least six bars enclosed by a spiral | ACI 318M-25, 13.4.4.1.1(a), 10.7.3.1(c) | RQ | 6 bars | 12 bars | meets |
| P1 | bar spacing at most 400 mm (0-9 m) | EN 1536:2010+A1:2015, 7.5.2.5 | RC | 400 mm c/c | 249 mm c/c | meets |
| P1 | clear distance between bars at least 100 mm (0-9 m) | EN 1536:2010+A1:2015, 7.5.2.6 | RQ | 100 mm | 221 mm | meets |
| P1 | clear distance at least the larger of 5 x aggregate and 127 mm (0-9 m) | AASHTO LRFD 10th ed. (2024), 5.12.9.5.2 (cited by GEC 10 6.3) | RQ | 127 mm | 221 mm | meets |
| P1 | spiral at least 6 mm and a quarter of the largest bar (0-9 m) | EN 1536:2010+A1:2015, 7.5.3.1, Table 4 | RC | 6.25 mm | 12 mm | meets |
| P1 | spiral bar at least 10 mm (0-9 m) | ACI 318M-25, 13.4.4.1.1(e), 25.7.3.2 | RQ | 10 mm | 12 mm | meets |
| P1 | clear gap between spiral turns at least the bars' clear distance of 7.5.2 (0-9 m) | EN 1536:2010+A1:2015, 7.5.3.2 | RQ | 100 mm | 138 mm | meets |
| P1 | clear gap between transverse bars at least 127 mm (0-9 m) | AASHTO LRFD 10th ed. (2024), 5.12.9.5.2; GEC 10 6.4 | RQ | 127 mm | 138 mm | meets |
| P1 | a spiral is anchored by 1.5 extra turns at each end | ACI 318M-25, 25.7.3.4 | RQ | 1.5 turns | OneAndAHalf | meets |
| P1 | spiral lap at least the larger of 300 mm and 48 db (uncoated deformed bar) | ACI 318M-25, 25.7.3.6, Table 25.7.3.6 | RQ | 48 db | 48 db | meets |
| P1 | execution cover, unless otherwise agreed | EN 1536:2010+A1:2015, 7.7.2 | RQ | 60 mm | 100 mm | meets |
| P1 | cover of a deep foundation cast against the ground | ACI 318M-25, Table 20.5.1.3.4 | RQ | 75 mm | 100 mm | meets |
| P1 | cover by diameter: 3 in. to 3 ft, 4 in. to 5 ft, 6 in. above | FHWA GEC 10 (FHWA-NHI-18-024), 6.9 (citing AASHTO) | RQ | 100 mm | 100 mm | meets |
| P1 | longitudinal bars from the top for at least 3 m or 3 D | ACI 318M-25, 13.4.4.1.1(c) | RQ | 3600 mm | 9000 mm | meets |
| P1 | longitudinal steel over the full depth | FHWA GEC 10 (FHWA-NHI-18-024), 6.3 | RC | cage to the toe | 100 mm of shaft below the cage | meets |
| P1 | at least 3 spacers per level, levels at most 3.0 m apart | EN 1536:2010+A1:2015, 8.3.5.1 | RQ | 3 per level, 3000 mm | 4 per level, 2400 mm | meets |
| P1 | internal bracing for a cage of length to diameter 8 or more | FHWA GEC 10 (FHWA-NHI-18-024), 6.10 | RC | L/D < 8, or bracing | L/D 7.5; stiffening rings only | meets |
| P2 | least longitudinal steel, unless the design says otherwise | EN 1536:2010+A1:2015, 7.5.2.2, Table 3 | RQ | 2500 mm2 (Ac 0.5 to 1.0 m2) | 3927 mm2 (0.62 %) | meets |
| P2 | longitudinal steel at least 0.0025 Ag (SDC A/B; strength exception) | ACI 318M-25, 13.4.4.1.1(b) | RQ | 0.25 % | 0.62 % | meets |
| P2 | a practical lower bound of 0.5 % of the gross area, full depth | FHWA GEC 10 (FHWA-NHI-18-024), 6.3 | RC | 0.5 % | 0.62 % | meets |
| P2 | at least four bars of 12 mm | EN 1536:2010+A1:2015, 7.5.2.3 | RQ | 4 bars, 12 mm | 8 bars, 25 mm | meets |
| P2 | at least six bars enclosed by a spiral | ACI 318M-25, 13.4.4.1.1(a), 10.7.3.1(c) | RQ | 6 bars | 8 bars | meets |
| P2 | bar spacing at most 400 mm (0-9 m) | EN 1536:2010+A1:2015, 7.5.2.5 | RC | 400 mm c/c | 256 mm c/c | meets |
| P2 | clear distance between bars at least 100 mm (0-9 m) | EN 1536:2010+A1:2015, 7.5.2.6 | RQ | 100 mm | 224 mm | meets |
| P2 | clear distance at least the larger of 5 x aggregate and 127 mm (0-9 m) | AASHTO LRFD 10th ed. (2024), 5.12.9.5.2 (cited by GEC 10 6.3) | RQ | 127 mm | 224 mm | meets |
| P2 | spiral at least 6 mm and a quarter of the largest bar (0-9 m) | EN 1536:2010+A1:2015, 7.5.3.1, Table 4 | RC | 6.25 mm | 12 mm | meets |
| P2 | spiral bar at least 10 mm (0-9 m) | ACI 318M-25, 13.4.4.1.1(e), 25.7.3.2 | RQ | 10 mm | 12 mm | meets |
| P2 | clear gap between spiral turns at least the bars' clear distance of 7.5.2 (0-9 m) | EN 1536:2010+A1:2015, 7.5.3.2 | RQ | 100 mm | 138 mm | meets |
| P2 | clear gap between transverse bars at least 127 mm (0-9 m) | AASHTO LRFD 10th ed. (2024), 5.12.9.5.2; GEC 10 6.4 | RQ | 127 mm | 138 mm | meets |
| P2 | a spiral is anchored by 1.5 extra turns at each end | ACI 318M-25, 25.7.3.4 | RQ | 1.5 turns | OneAndAHalf | meets |
| P2 | spiral lap at least the larger of 300 mm and 48 db (uncoated deformed bar) | ACI 318M-25, 25.7.3.6, Table 25.7.3.6 | RQ | 48 db | 48 db | meets |
| P2 | execution cover, unless otherwise agreed | EN 1536:2010+A1:2015, 7.7.2 | RQ | 60 mm | 100 mm | meets |
| P2 | cover of a deep foundation cast against the ground | ACI 318M-25, Table 20.5.1.3.4 | RQ | 75 mm | 100 mm | meets |
| P2 | cover by diameter: 3 in. to 3 ft, 4 in. to 5 ft, 6 in. above | FHWA GEC 10 (FHWA-NHI-18-024), 6.9 (citing AASHTO) | RQ | 75 mm | 100 mm | meets |
| P2 | longitudinal bars from the top for at least 3 m or 3 D | ACI 318M-25, 13.4.4.1.1(c) | RQ | 3000 mm | 9000 mm | meets |
| P2 | longitudinal steel over the full depth | FHWA GEC 10 (FHWA-NHI-18-024), 6.3 | RC | cage to the toe | 100 mm of shaft below the cage | meets |
| P2 | at least 3 spacers per level, levels at most 3.0 m apart | EN 1536:2010+A1:2015, 8.3.5.1 | RQ | 3 per level, 3000 mm | 4 per level, 2400 mm | meets |
| P2 | internal bracing for a cage of length to diameter 8 or more | FHWA GEC 10 (FHWA-NHI-18-024), 6.10 | RC | L/D < 8, or bracing | L/D 10.0; stiffening rings only | not modelled |
| P3 | least longitudinal steel, unless the design says otherwise | EN 1536:2010+A1:2015, 7.5.2.2, Table 3 | RQ | 0.25 % of Ac (Ac over 1.0 m2) | 7854 mm2 (0.44 %) | meets |
| P3 | longitudinal steel at least 0.0025 Ag (SDC A/B; strength exception) | ACI 318M-25, 13.4.4.1.1(b) | RQ | 0.25 % | 0.44 % | meets |
| P3 | a practical lower bound of 0.5 % of the gross area, full depth | FHWA GEC 10 (FHWA-NHI-18-024), 6.3 | RC | 0.5 % | 0.44 % | fails |
| P3 | at least four bars of 12 mm | EN 1536:2010+A1:2015, 7.5.2.3 | RQ | 4 bars, 12 mm | 16 bars, 25 mm | meets |
| P3 | at least six bars enclosed by a spiral | ACI 318M-25, 13.4.4.1.1(a), 10.7.3.1(c) | RQ | 6 bars | 16 bars | meets |
| P3 | bar spacing at most 400 mm (0-9 m) | EN 1536:2010+A1:2015, 7.5.2.5 | RC | 400 mm c/c | 246 mm c/c | meets |
| P3 | clear distance between bars at least 100 mm (0-9 m) | EN 1536:2010+A1:2015, 7.5.2.6 | RQ | 100 mm | 219 mm | meets |
| P3 | clear distance at least the larger of 5 x aggregate and 127 mm (0-9 m) | AASHTO LRFD 10th ed. (2024), 5.12.9.5.2 (cited by GEC 10 6.3) | RQ | 127 mm | 219 mm | meets |
| P3 | spiral at least 6 mm and a quarter of the largest bar (0-9 m) | EN 1536:2010+A1:2015, 7.5.3.1, Table 4 | RC | 6.25 mm | 12 mm | meets |
| P3 | spiral bar at least 10 mm (0-9 m) | ACI 318M-25, 13.4.4.1.1(e), 25.7.3.2 | RQ | 10 mm | 12 mm | meets |
| P3 | clear gap between spiral turns at least the bars' clear distance of 7.5.2 (0-9 m) | EN 1536:2010+A1:2015, 7.5.3.2 | RQ | 100 mm | 138 mm | meets |
| P3 | clear gap between transverse bars at least 127 mm (0-9 m) | AASHTO LRFD 10th ed. (2024), 5.12.9.5.2; GEC 10 6.4 | RQ | 127 mm | 138 mm | meets |
| P3 | a spiral is anchored by 1.5 extra turns at each end | ACI 318M-25, 25.7.3.4 | RQ | 1.5 turns | OneAndAHalf | meets |
| P3 | spiral lap at least the larger of 300 mm and 48 db (uncoated deformed bar) | ACI 318M-25, 25.7.3.6, Table 25.7.3.6 | RQ | 48 db | 48 db | meets |
| P3 | execution cover, unless otherwise agreed | EN 1536:2010+A1:2015, 7.7.2 | RQ | 60 mm | 100 mm | meets |
| P3 | cover of a deep foundation cast against the ground | ACI 318M-25, Table 20.5.1.3.4 | RQ | 75 mm | 100 mm | meets |
| P3 | cover by diameter: 3 in. to 3 ft, 4 in. to 5 ft, 6 in. above | FHWA GEC 10 (FHWA-NHI-18-024), 6.9 (citing AASHTO) | RQ | 100 mm | 100 mm | meets |
| P3 | longitudinal bars from the top for at least 3 m or 3 D | ACI 318M-25, 13.4.4.1.1(c) | RQ | 4500 mm | 9000 mm | meets |
| P3 | longitudinal steel over the full depth | FHWA GEC 10 (FHWA-NHI-18-024), 6.3 | RC | cage to the toe | 100 mm of shaft below the cage | meets |
| P3 | at least 3 spacers per level, levels at most 3.0 m apart | EN 1536:2010+A1:2015, 8.3.5.1 | RQ | 3 per level, 3000 mm | 5 per level, 2400 mm | meets |
| P3 | internal bracing for a cage of length to diameter 8 or more | FHWA GEC 10 (FHWA-NHI-18-024), 6.10 | RC | L/D < 8, or bracing | L/D 6.0; stiffening rings only | meets |
