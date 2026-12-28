# 27-diameter-2500: printed by RebarX at `01db725c`

**Against expected.json: matches**

## Sheets

- P1 - Sheet 2: [PDF](<P1 - Sheet 2.pdf>), [PNG](<P1 - Sheet 2.png>)
- P1 - Sheet 3: [PDF](<P1 - Sheet 3.pdf>), [PNG](<P1 - Sheet 3.png>)

## RebarX's findings

- Warning Z-09: P1's last two rings are 925 mm apart from 0 to 9,000 mm. You entered 2,000 mm. Settings puts a ring at the bottom of each zone. Choose From top to leave it out.

## Bar bending schedule

Lengths in mm, masses in kg.

| Member | Bar mark | Type and size | No. of members | No. in each | Total no. | Length | Shape code | A | B | C | Mass |
|---|---|---|---|---|---|---|---|---|---|---|---|
| P1 | P1-01 | H32 | 4 | 20 | 80 | 10300 | 00 | 10300 |  |  | 5202.2 |
| P1 | P1-02 | H32 | 4 | 20 | 80 | 5800 | 00 | 5800 |  |  | 2929.4 |
| P1 | P1-03 | H12 | 4 | 19 | 76 | 12000 | 77 | 2300 | 100 | 1.669295909 | 809.7 |
| P1 | P1-04 | H12 | 4 | 1 | 4 | 4000 | 77 | 2300 | 100 | 0.5564319695 | 14.2 |
| P1 | P1-05 | H12 | 4 | 26 | 104 | 12000 | 77 | 2300 | 150 | 1.669094054 | 1108 |
| P1 | P1-06 | H12 | 4 | 1 | 4 | 1925 | 77 | 2300 | 150 | 0.2677505045 | 6.8 |
| P1 | P1-07 | H20 | 4 | 6 | 24 | 7875 | 75 | 2210 | 960 |  | 466.1 |

## Clauses

24 met, 4 failed, 0 not modelled.

| Type | Check | Source | Kind | Limit | Value | Verdict |
|---|---|---|---|---|---|---|
| P1 | least longitudinal steel, unless the design says otherwise | EN 1536:2010+A1:2015, 7.5.2.2, Table 3 | RQ | 0.25 % of Ac (Ac over 1.0 m2) | 16085 mm2 (0.33 %) | meets |
| P1 | longitudinal steel at least 0.0025 Ag (SDC A/B; strength exception) | ACI 318M-25, 13.4.4.1.1(b) | RQ | 0.25 % | 0.33 % | meets |
| P1 | a practical lower bound of 0.5 % of the gross area, full depth | FHWA GEC 10 (FHWA-NHI-18-024), 6.3 | RC | 0.5 % | 0.33 % | fails |
| P1 | at least four bars of 12 mm | EN 1536:2010+A1:2015, 7.5.2.3 | RQ | 4 bars, 12 mm | 20 bars, 32 mm | meets |
| P1 | at least six bars enclosed by a spiral | ACI 318M-25, 13.4.4.1.1(a), 10.7.3.1(c) | RQ | 6 bars | 20 bars | meets |
| P1 | bar spacing at most 400 mm (0-4.5 m) | EN 1536:2010+A1:2015, 7.5.2.5 | RC | 400 mm c/c | 176 mm c/c | meets |
| P1 | clear distance between bars at least 100 mm (0-4.5 m) | EN 1536:2010+A1:2015, 7.5.2.6 | RQ | 100 mm | 144 mm | meets |
| P1 | clear distance at least the larger of 5 x aggregate and 127 mm (0-4.5 m) | AASHTO LRFD 10th ed. (2024), 5.12.9.5.2 (cited by GEC 10 6.3) | RQ | 127 mm | 144 mm | meets |
| P1 | bar spacing at most 400 mm (4.5-9 m) | EN 1536:2010+A1:2015, 7.5.2.5 | RC | 400 mm c/c | 352 mm c/c | meets |
| P1 | clear distance between bars at least 100 mm (4.5-9 m) | EN 1536:2010+A1:2015, 7.5.2.6 | RQ | 100 mm | 319 mm | meets |
| P1 | clear distance at least the larger of 5 x aggregate and 127 mm (4.5-9 m) | AASHTO LRFD 10th ed. (2024), 5.12.9.5.2 (cited by GEC 10 6.3) | RQ | 127 mm | 319 mm | meets |
| P1 | spiral at least 6 mm and a quarter of the largest bar (0-3 m) | EN 1536:2010+A1:2015, 7.5.3.1, Table 4 | RC | 8 mm | 12 mm | meets |
| P1 | spiral bar at least 10 mm (0-3 m) | ACI 318M-25, 13.4.4.1.1(e), 25.7.3.2 | RQ | 10 mm | 12 mm | meets |
| P1 | clear gap between spiral turns at least the bars' clear distance of 7.5.2 (0-3 m) | EN 1536:2010+A1:2015, 7.5.3.2 | RQ | 100 mm | 88 mm | fails |
| P1 | clear gap between transverse bars at least 127 mm (0-3 m) | AASHTO LRFD 10th ed. (2024), 5.12.9.5.2; GEC 10 6.4 | RQ | 127 mm | 88 mm | fails |
| P1 | spiral at least 6 mm and a quarter of the largest bar (3-9 m) | EN 1536:2010+A1:2015, 7.5.3.1, Table 4 | RC | 8 mm | 12 mm | meets |
| P1 | spiral bar at least 10 mm (3-9 m) | ACI 318M-25, 13.4.4.1.1(e), 25.7.3.2 | RQ | 10 mm | 12 mm | meets |
| P1 | clear gap between spiral turns at least the bars' clear distance of 7.5.2 (3-9 m) | EN 1536:2010+A1:2015, 7.5.3.2 | RQ | 100 mm | 138 mm | meets |
| P1 | clear gap between transverse bars at least 127 mm (3-9 m) | AASHTO LRFD 10th ed. (2024), 5.12.9.5.2; GEC 10 6.4 | RQ | 127 mm | 138 mm | meets |
| P1 | a spiral is anchored by 1.5 extra turns at each end | ACI 318M-25, 25.7.3.4 | RQ | 1.5 turns | OneAndAHalf | meets |
| P1 | spiral lap at least the larger of 300 mm and 48 db (uncoated deformed bar) | ACI 318M-25, 25.7.3.6, Table 25.7.3.6 | RQ | 48 db | 48 db | meets |
| P1 | execution cover, unless otherwise agreed | EN 1536:2010+A1:2015, 7.7.2 | RQ | 60 mm | 100 mm | meets |
| P1 | cover of a deep foundation cast against the ground | ACI 318M-25, Table 20.5.1.3.4 | RQ | 75 mm | 100 mm | meets |
| P1 | cover by diameter: 3 in. to 3 ft, 4 in. to 5 ft, 6 in. above | FHWA GEC 10 (FHWA-NHI-18-024), 6.9 (citing AASHTO) | RQ | 150 mm | 100 mm | fails |
| P1 | longitudinal bars from the top for at least 3 m or 3 D | ACI 318M-25, 13.4.4.1.1(c) | RQ | 7500 mm | 9000 mm | meets |
| P1 | longitudinal steel over the full depth | FHWA GEC 10 (FHWA-NHI-18-024), 6.3 | RC | cage to the toe | 100 mm of shaft below the cage | meets |
| P1 | at least 3 spacers per level, levels at most 3.0 m apart | EN 1536:2010+A1:2015, 8.3.5.1 | RQ | 3 per level, 3000 mm | 9 per level, 2400 mm | meets |
| P1 | internal bracing for a cage of length to diameter 8 or more | FHWA GEC 10 (FHWA-NHI-18-024), 6.10 | RC | L/D < 8, or bracing | L/D 3.6; stiffening rings only | meets |
