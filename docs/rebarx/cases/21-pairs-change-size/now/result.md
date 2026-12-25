# 21-pairs-change-size: printed by RebarX at `5566d11d`

**Against expected.json: 96 differences**

- findings: expected ['K-04', 'K-06', 'S-01', 'Z-03'], got ['Z-03']
- refused sheets: expected [], got ['TP1 - Sheet 2']
- bar marks: expected ['TP1-01', 'TP1-02', 'TP1-03', 'TP1-04', 'TP1-05', 'TP1-06', 'TP1-07', 'TP1-08', 'TP1-09', 'TP1-10', 'TP1-11'], got []
- TP1-01 Bar mark: expected TP1-01, got None
- TP1-01 Type and size: expected H32, got None
- TP1-01 No. of members: expected 4, got None
- TP1-01 No. in each: expected 39, got None
- TP1-01 Total no.: expected 156, got None
- TP1-01 Length: expected 12000, got None
- TP1-01 Shape code: expected 00, got None
- TP1-02 Bar mark: expected TP1-02, got None
- TP1-02 Type and size: expected H32, got None
- TP1-02 No. of members: expected 4, got None
- TP1-02 No. in each: expected 13, got None
- TP1-02 Total no.: expected 52, got None
- TP1-02 Length: expected 2800, got None
- TP1-02 Shape code: expected 00, got None
- TP1-03 Bar mark: expected TP1-03, got None
- TP1-03 Type and size: expected H32, got None
- TP1-03 No. of members: expected 4, got None
- TP1-03 No. in each: expected 13, got None
- TP1-03 Total no.: expected 52, got None
- TP1-03 Length: expected 10175, got None
- TP1-03 Shape code: expected 00, got None
- TP1-04 Bar mark: expected TP1-04, got None
- TP1-04 Type and size: expected H32, got None
- TP1-04 No. of members: expected 4, got None
- TP1-04 No. in each: expected 13, got None
- TP1-04 Total no.: expected 52, got None
- TP1-04 Length: expected 4625, got None
- TP1-04 Shape code: expected 00, got None
- TP1-05 Bar mark: expected TP1-05, got None
- TP1-05 Type and size: expected H25, got None
- TP1-05 No. of members: expected 4, got None
- TP1-05 No. in each: expected 26, got None
- TP1-05 Total no.: expected 104, got None
- TP1-05 Length: expected 4000, got None
- TP1-05 Shape code: expected 00, got None
- TP1-06 Bar mark: expected TP1-06, got None
- TP1-06 Type and size: expected H16, got None
- TP1-06 No. of members: expected 4, got None
- TP1-06 No. in each: expected 30, got None
- TP1-06 Total no.: expected 120, got None
- TP1-06 Length: expected 12000, got None
- TP1-06 Shape code: expected 77, got None
- TP1-06 A: expected 800, got None
- TP1-06 B: expected 150, got None
- TP1-06 Mass: expected 2272.8, got None
- TP1-07 Bar mark: expected TP1-07, got None
- TP1-07 Type and size: expected H16, got None
- TP1-07 No. of members: expected 4, got None
- TP1-07 No. in each: expected 1, got None
- TP1-07 Total no.: expected 4, got None
- TP1-07 Length: expected 11100, got None
- TP1-07 Shape code: expected 77, got None
- TP1-07 A: expected 800, got None
- TP1-07 B: expected 150, got None
- TP1-07 Mass: expected 70.1, got None
- TP1-08 Bar mark: expected TP1-08, got None
- TP1-08 Type and size: expected H12, got None
- TP1-08 No. of members: expected 4, got None
- TP1-08 No. in each: expected 6, got None
- TP1-08 Total no.: expected 24, got None
- TP1-08 Length: expected 12000, got None
- TP1-08 Shape code: expected 77, got None
- TP1-08 A: expected 795, got None
- TP1-08 B: expected 150, got None
- TP1-08 Mass: expected 255.7, got None
- TP1-09 Bar mark: expected TP1-09, got None
- TP1-09 Type and size: expected H12, got None
- TP1-09 No. of members: expected 4, got None
- TP1-09 No. in each: expected 1, got None
- TP1-09 Total no.: expected 4, got None
- TP1-09 Length: expected 1025, got None
- TP1-09 Shape code: expected 77, got None
- TP1-09 A: expected 795, got None
- TP1-09 B: expected 150, got None
- TP1-09 Mass: expected 3.6, got None
- TP1-10 Bar mark: expected TP1-10, got None
- TP1-10 Type and size: expected H20, got None
- TP1-10 No. of members: expected 4, got None
- TP1-10 No. in each: expected 12, got None
- TP1-10 Total no.: expected 48, got None
- TP1-10 Length: expected 3125, got None
- TP1-10 Shape code: expected 75, got None
- TP1-10 A: expected 700, got None
- TP1-10 B: expected 960, got None
- TP1-11 Bar mark: expected TP1-11, got None
- TP1-11 Type and size: expected H20, got None
- TP1-11 No. of members: expected 4, got None
- TP1-11 No. in each: expected 2, got None
- TP1-11 Total no.: expected 8, got None
- TP1-11 Length: expected 3175, got None
- TP1-11 Shape code: expected 75, got None
- TP1-11 A: expected 715, got None
- TP1-11 B: expected 960, got None

## Sheets

- TP1 - Sheet 2: refused, ArgumentException: The pile type has no notes: its drawing stops.
Parameter name: type

## RebarX's findings

- Error Z-03: TP1's main bars change size at 20,900 mm, where they are in bundles. TP1's main bars and rings are left out. Use one Bar size above and below, or single bars in both zones.

## Bar bending schedule

Lengths in mm, masses in kg.

| Member | Bar mark | Type and size | No. of members | No. in each | Total no. | Length | Shape code | A | B | C | Mass |
|---|---|---|---|---|---|---|---|---|---|---|---|

## Clauses

23 met, 4 failed, 1 not modelled.

| Type | Check | Source | Kind | Limit | Value | Verdict |
|---|---|---|---|---|---|---|
| TP1 | least longitudinal steel, unless the design says otherwise | EN 1536:2010+A1:2015, 7.5.2.2, Table 3 | RQ | 2500 mm2 (Ac 0.5 to 1.0 m2) | 12763 mm2 (1.62 %) | meets |
| TP1 | longitudinal steel at least 0.0025 Ag (SDC A/B; strength exception) | ACI 318M-25, 13.4.4.1.1(b) | RQ | 0.25 % | 1.62 % | meets |
| TP1 | a practical lower bound of 0.5 % of the gross area, full depth | FHWA GEC 10 (FHWA-NHI-18-024), 6.3 | RC | 0.5 % | 1.62 % | meets |
| TP1 | at least four bars of 12 mm | EN 1536:2010+A1:2015, 7.5.2.3 | RQ | 4 bars, 12 mm | 26 bars, 25 mm | meets |
| TP1 | at least six bars enclosed by a spiral | ACI 318M-25, 13.4.4.1.1(a), 10.7.3.1(c) | RQ | 6 bars | 26 bars | meets |
| TP1 | bar spacing at most 400 mm (0-20.9 m) | EN 1536:2010+A1:2015, 7.5.2.5 | RC | 400 mm c/c | 89 mm c/c | meets |
| TP1 | clear distance between bars at least 100 mm (0-20.9 m) | EN 1536:2010+A1:2015, 7.5.2.6 | RQ | 100 mm | 57 mm | fails |
| TP1 | clear distance at least the larger of 5 x aggregate and 127 mm (0-20.9 m) | AASHTO LRFD 10th ed. (2024), 5.12.9.5.2 (cited by GEC 10 6.3) | RQ | 127 mm | 57 mm | fails |
| TP1 | bar spacing at most 400 mm (20.9-24.9 m) | EN 1536:2010+A1:2015, 7.5.2.5 | RC | 400 mm c/c | 90 mm c/c | meets |
| TP1 | clear distance between bars at least 100 mm (20.9-24.9 m) | EN 1536:2010+A1:2015, 7.5.2.6 | RQ | 100 mm | 65 mm | fails |
| TP1 | clear distance at least the larger of 5 x aggregate and 127 mm (20.9-24.9 m) | AASHTO LRFD 10th ed. (2024), 5.12.9.5.2 (cited by GEC 10 6.3) | RQ | 127 mm | 65 mm | fails |
| TP1 | spiral at least 6 mm and a quarter of the largest bar (0-20.9 m) | EN 1536:2010+A1:2015, 7.5.3.1, Table 4 | RC | 8 mm | 16 mm | meets |
| TP1 | spiral bar at least 10 mm (0-20.9 m) | ACI 318M-25, 13.4.4.1.1(e), 25.7.3.2 | RQ | 10 mm | 16 mm | meets |
| TP1 | clear gap between spiral turns at least the bars' clear distance of 7.5.2 (0-20.9 m) | EN 1536:2010+A1:2015, 7.5.3.2 | RQ | 100 mm | 134 mm | meets |
| TP1 | clear gap between transverse bars at least 127 mm (0-20.9 m) | AASHTO LRFD 10th ed. (2024), 5.12.9.5.2; GEC 10 6.4 | RQ | 127 mm | 134 mm | meets |
| TP1 | spiral at least 6 mm and a quarter of the largest bar (20.9-24.9 m) | EN 1536:2010+A1:2015, 7.5.3.1, Table 4 | RC | 8 mm | 12 mm | meets |
| TP1 | spiral bar at least 10 mm (20.9-24.9 m) | ACI 318M-25, 13.4.4.1.1(e), 25.7.3.2 | RQ | 10 mm | 12 mm | meets |
| TP1 | clear gap between spiral turns at least the bars' clear distance of 7.5.2 (20.9-24.9 m) | EN 1536:2010+A1:2015, 7.5.3.2 | RQ | 100 mm | 138 mm | meets |
| TP1 | clear gap between transverse bars at least 127 mm (20.9-24.9 m) | AASHTO LRFD 10th ed. (2024), 5.12.9.5.2; GEC 10 6.4 | RQ | 127 mm | 138 mm | meets |
| TP1 | a spiral is anchored by 1.5 extra turns at each end | ACI 318M-25, 25.7.3.4 | RQ | 1.5 turns | OneAndAHalf | meets |
| TP1 | spiral lap at least the larger of 300 mm and 48 db (uncoated deformed bar) | ACI 318M-25, 25.7.3.6, Table 25.7.3.6 | RQ | 48 db | 50 db | meets |
| TP1 | execution cover, unless otherwise agreed | EN 1536:2010+A1:2015, 7.7.2 | RQ | 60 mm | 100 mm | meets |
| TP1 | cover of a deep foundation cast against the ground | ACI 318M-25, Table 20.5.1.3.4 | RQ | 75 mm | 100 mm | meets |
| TP1 | cover by diameter: 3 in. to 3 ft, 4 in. to 5 ft, 6 in. above | FHWA GEC 10 (FHWA-NHI-18-024), 6.9 (citing AASHTO) | RQ | 100 mm | 100 mm | meets |
| TP1 | longitudinal bars from the top for at least 3 m or 3 D | ACI 318M-25, 13.4.4.1.1(c) | RQ | 3000 mm | 24900 mm | meets |
| TP1 | longitudinal steel over the full depth | FHWA GEC 10 (FHWA-NHI-18-024), 6.3 | RC | cage to the toe | 100 mm of shaft below the cage | meets |
| TP1 | at least 3 spacers per level, levels at most 3.0 m apart | EN 1536:2010+A1:2015, 8.3.5.1 | RQ | 3 per level, 3000 mm | 4 per level, 2400 mm | meets |
| TP1 | internal bracing for a cage of length to diameter 8 or more | FHWA GEC 10 (FHWA-NHI-18-024), 6.10 | RC | L/D < 8, or bracing | L/D 24.9; stiffening rings only | not modelled |
