# 20-zones-too-long: printed by RebarX at `149f0fa3`

**Against expected.json: 58 differences**

- refused sheets: expected [], got ['P1 - Sheet 2']
- bar marks: expected ['P1-01', 'P1-02', 'P1-03', 'P1-04', 'P1-05', 'P1-06'], got []
- P1-01 Bar mark: expected P1-01, got None
- P1-01 Type and size: expected H25, got None
- P1-01 No. of members: expected 4, got None
- P1-01 No. in each: expected 12, got None
- P1-01 Total no.: expected 48, got None
- P1-01 Length: expected 7500, got None
- P1-01 Shape code: expected 00, got None
- P1-01 Mass: expected 1387.2, got None
- P1-02 Bar mark: expected P1-02, got None
- P1-02 Type and size: expected H20, got None
- P1-02 No. of members: expected 4, got None
- P1-02 No. in each: expected 12, got None
- P1-02 Total no.: expected 48, got None
- P1-02 Length: expected 5000, got None
- P1-02 Shape code: expected 00, got None
- P1-02 Mass: expected 591.9, got None
- P1-03 Bar mark: expected P1-03, got None
- P1-03 Type and size: expected H12, got None
- P1-03 No. of members: expected 4, got None
- P1-03 No. in each: expected 16, got None
- P1-03 Total no.: expected 64, got None
- P1-03 Length: expected 12000, got None
- P1-03 Shape code: expected 77, got None
- P1-03 A: expected 1000, got None
- P1-03 B: expected 150, got None
- P1-03 Mass: expected 681.8, got None
- P1-04 Bar mark: expected P1-04, got None
- P1-04 Type and size: expected H12, got None
- P1-04 No. of members: expected 4, got None
- P1-04 No. in each: expected 1, got None
- P1-04 Total no.: expected 4, got None
- P1-04 Length: expected 11450, got None
- P1-04 Shape code: expected 77, got None
- P1-04 A: expected 1000, got None
- P1-04 B: expected 150, got None
- P1-04 Mass: expected 40.7, got None
- P1-05 Bar mark: expected P1-05, got None
- P1-05 Type and size: expected H20, got None
- P1-05 No. of members: expected 4, got None
- P1-05 No. in each: expected 4, got None
- P1-05 Total no.: expected 16, got None
- P1-05 Length: expected 3850, got None
- P1-05 Shape code: expected 75, got None
- P1-05 A: expected 925, got None
- P1-05 B: expected 960, got None
- P1-05 Mass: expected 151.9, got None
- P1-06 Bar mark: expected P1-06, got None
- P1-06 Type and size: expected H20, got None
- P1-06 No. of members: expected 4, got None
- P1-06 No. in each: expected 2, got None
- P1-06 Total no.: expected 8, got None
- P1-06 Length: expected 3875, got None
- P1-06 Shape code: expected 75, got None
- P1-06 A: expected 935, got None
- P1-06 B: expected 960, got None
- P1-06 Mass: expected 76.5, got None

## Sheets

- P1 - Sheet 2: refused, ArgumentException: The pile type has no notes: an Error stopped a bar type of it.
Parameter name: type

## RebarX's findings

- Error Z-01: Longitudinal zones cover 10 m of the 9 m cage.. 

## Bar bending schedule

Lengths in mm, masses in kg.

| Member | Bar mark | Type and size | No. of members | No. in each | Total no. | Length | Shape code | A | B | C | Mass |
|---|---|---|---|---|---|---|---|---|---|---|---|

## Clauses

23 met, 1 failed, 0 not modelled.

| Type | Check | Source | Kind | Limit | Value | Verdict |
|---|---|---|---|---|---|---|
| P1 | least longitudinal steel, unless the design says otherwise | EN 1536:2010+A1:2015, 7.5.2.2, Table 3 | RQ | 0.25 % of Ac (Ac over 1.0 m2) | 3770 mm2 (0.33 %) | meets |
| P1 | longitudinal steel at least 0.0025 Ag (SDC A/B; strength exception) | ACI 318M-25, 13.4.4.1.1(b) | RQ | 0.25 % | 0.33 % | meets |
| P1 | a practical lower bound of 0.5 % of the gross area, full depth | FHWA GEC 10 (FHWA-NHI-18-024), 6.3 | RC | 0.5 % | 0.33 % | fails |
| P1 | at least four bars of 12 mm | EN 1536:2010+A1:2015, 7.5.2.3 | RQ | 4 bars, 12 mm | 12 bars, 20 mm | meets |
| P1 | at least six bars enclosed by a spiral | ACI 318M-25, 13.4.4.1.1(a), 10.7.3.1(c) | RQ | 6 bars | 12 bars | meets |
| P1 | bar spacing at most 400 mm (0-5 m) | EN 1536:2010+A1:2015, 7.5.2.5 | RC | 400 mm c/c | 249 mm c/c | meets |
| P1 | clear distance between bars at least 100 mm (0-5 m) | EN 1536:2010+A1:2015, 7.5.2.6 | RQ | 100 mm | 224 mm | meets |
| P1 | clear distance at least the larger of 5 x aggregate and 127 mm (0-5 m) | AASHTO LRFD 10th ed. (2024), 5.12.9.5.2 (cited by GEC 10 6.3) | RQ | 127 mm | 224 mm | meets |
| P1 | bar spacing at most 400 mm (5-10 m) | EN 1536:2010+A1:2015, 7.5.2.5 | RC | 400 mm c/c | 250 mm c/c | meets |
| P1 | clear distance between bars at least 100 mm (5-10 m) | EN 1536:2010+A1:2015, 7.5.2.6 | RQ | 100 mm | 230 mm | meets |
| P1 | clear distance at least the larger of 5 x aggregate and 127 mm (5-10 m) | AASHTO LRFD 10th ed. (2024), 5.12.9.5.2 (cited by GEC 10 6.3) | RQ | 127 mm | 230 mm | meets |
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
