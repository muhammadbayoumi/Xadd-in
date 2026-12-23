# 16-bundled-bars: printed by RebarX at `b2808bb7 + changes`

**Against expected.json: 36 differences**

- bar marks: expected ['TP1-01', 'TP1-02', 'TP1-03', 'TP1-04', 'TP1-05', 'TP1-06', 'TP1-07', 'TP1-08', 'TP1-09'], got ['TP1-01', 'TP1-02', 'TP1-03', 'TP1-04', 'TP1-05', 'TP1-06', 'TP1-07', 'TP1-08', 'TP1-09', 'TP1-10']
- TP1-01 No. in each: expected 39, got 26
- TP1-01 Total no.: expected 156, got 104
- TP1-01 Mass: expected 11818.6, got 7879.1
- TP1-04 Length: expected 3225, got 12000
- TP1-04 Mass: expected 1058.7, got 3939.5
- TP1-05 Type and size: expected H16, got H32
- TP1-05 No. in each: expected 30, got 13
- TP1-05 Total no.: expected 120, got 52
- TP1-05 Length: expected 12000, got 3225
- TP1-05 Shape code: expected 77, got 00
- TP1-05 A: expected 800, got 3225
- TP1-05 B: expected 150, got None
- TP1-05 Mass: expected 2272.8, got 1058.7
- TP1-06 No. in each: expected 1, got 30
- TP1-06 Total no.: expected 4, got 120
- TP1-06 Length: expected 11100, got 12000
- TP1-06 Mass: expected 70.1, got 2272.8
- TP1-07 Type and size: expected H12, got H16
- TP1-07 No. in each: expected 6, got 1
- TP1-07 Total no.: expected 24, got 4
- TP1-07 Length: expected 12000, got 11100
- TP1-07 A: expected 795, got 800
- TP1-07 Mass: expected 255.7, got 70.1
- TP1-08 No. in each: expected 1, got 6
- TP1-08 Total no.: expected 4, got 24
- TP1-08 Length: expected 1025, got 12000
- TP1-08 Mass: expected 3.6, got 255.7
- TP1-09 Type and size: expected H20, got H12
- TP1-09 No. in each: expected 14, got 1
- TP1-09 Total no.: expected 56, got 4
- TP1-09 Length: expected 3125, got 1025
- TP1-09 Shape code: expected 75, got 77
- TP1-09 A: expected 700, got 795
- TP1-09 B: expected 960, got 150
- TP1-09 Mass: expected 431.6, got 3.6

## Sheets

- TP1 - Sheet 2: [PDF](<TP1 - Sheet 2.pdf>), [PNG](<TP1 - Sheet 2.png>)

## RebarX's findings

- Info K-06: Bars TP1-01 lap each other from 8,900 to 10,300 mm, and bars TP1-01 and TP1-02 from 19,500 to 20,900 mm.. The H32 bars run 26,600 mm with 12,000 mm stock bars.
- Info K-06: Bars TP1-03 and TP1-04 lap from 7,075 to 8,475 mm, and bars TP1-04 and TP1-05 from 17,675 to 19,075 mm.. The H32 bars run 22,600 mm with 12,000 mm stock bars.

## Bar bending schedule

Lengths in mm, masses in kg.

| Member | Bar mark | Type and size | No. of members | No. in each | Total no. | Length | Shape code | A | B | C | Mass |
|---|---|---|---|---|---|---|---|---|---|---|---|
| TP1 | TP1-01 | H32 | 4 | 26 | 104 | 12000 | 00 | 12000 |  |  | 7879.1 |
| TP1 | TP1-02 | H32 | 4 | 13 | 52 | 5400 | 00 | 5400 |  |  | 1772.8 |
| TP1 | TP1-03 | H32 | 4 | 13 | 52 | 10175 | 00 | 10175 |  |  | 3340.4 |
| TP1 | TP1-04 | H32 | 4 | 13 | 52 | 12000 | 00 | 12000 |  |  | 3939.5 |
| TP1 | TP1-05 | H32 | 4 | 13 | 52 | 3225 | 00 | 3225 |  |  | 1058.7 |
| TP1 | TP1-06 | H16 | 4 | 30 | 120 | 12000 | 77 | 800 | 150 | 4.863079988 | 2272.8 |
| TP1 | TP1-07 | H16 | 4 | 1 | 4 | 11100 | 77 | 800 | 150 | 4.498348989 | 70.1 |
| TP1 | TP1-08 | H12 | 4 | 6 | 24 | 12000 | 77 | 795 | 150 | 4.869267824 | 255.7 |
| TP1 | TP1-09 | H12 | 4 | 1 | 4 | 1025 | 77 | 795 | 150 | 0.4159166266 | 3.6 |
| TP1 | TP1-10 | H20 | 4 | 14 | 56 | 3125 | 75 | 700 | 960 |  | 431.6 |

## Clauses

27 met, 1 failed, 1 not modelled.

| Type | Check | Source | Kind | Limit | Value | Verdict |
|---|---|---|---|---|---|---|
| TP1 | least longitudinal steel, unless the design says otherwise | EN 1536:2010+A1:2015, 7.5.2.2, Table 3 | RQ | 2500 mm2 (Ac 0.5 to 1.0 m2) | 10455 mm2 (1.33 %) | meets |
| TP1 | longitudinal steel at least 0.0025 Ag (SDC A/B; strength exception) | ACI 318M-25, 13.4.4.1.1(b) | RQ | 0.25 % | 1.33 % | meets |
| TP1 | a practical lower bound of 0.5 % of the gross area, full depth | FHWA GEC 10 (FHWA-NHI-18-024), 6.3 | RC | 0.5 % | 1.33 % | meets |
| TP1 | at least four bars of 12 mm | EN 1536:2010+A1:2015, 7.5.2.3 | RQ | 4 bars, 12 mm | 13 bars, 32 mm | meets |
| TP1 | at least six bars enclosed by a spiral | ACI 318M-25, 13.4.4.1.1(a), 10.7.3.1(c) | RQ | 6 bars | 13 bars | meets |
| TP1 | bar spacing at most 400 mm (0-20.9 m) | EN 1536:2010+A1:2015, 7.5.2.5 | RC | 400 mm c/c | 89 mm c/c | meets |
| TP1 | clear distance between bars at least 100 mm (0-20.9 m) | EN 1536:2010+A1:2015, 7.5.2.6 | RQ | 100 mm | 112 mm | meets |
| TP1 | clear distance at least the larger of 5 x aggregate and 127 mm (0-20.9 m) | AASHTO LRFD 10th ed. (2024), 5.12.9.5.2 (cited by GEC 10 6.3) | RQ | 127 mm | 112 mm | fails |
| TP1 | bar spacing at most 400 mm (20.9-24.9 m) | EN 1536:2010+A1:2015, 7.5.2.5 | RC | 400 mm c/c | 178 mm c/c | meets |
| TP1 | clear distance between bars at least 100 mm (20.9-24.9 m) | EN 1536:2010+A1:2015, 7.5.2.6 | RQ | 100 mm | 144 mm | meets |
| TP1 | clear distance at least the larger of 5 x aggregate and 127 mm (20.9-24.9 m) | AASHTO LRFD 10th ed. (2024), 5.12.9.5.2 (cited by GEC 10 6.3) | RQ | 127 mm | 144 mm | meets |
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
| TP1 | at most half of the splices at one level | FHWA GEC 10 (FHWA-NHI-18-024), 6.5 | RC | 50 % | 50 % | meets |
