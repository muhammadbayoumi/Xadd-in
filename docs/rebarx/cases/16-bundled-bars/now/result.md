# 16-bundled-bars: printed by RebarX at `90ceffcf + changes`

**Against expected.json: 38 differences**

- bar marks: expected ['TP1-01', 'TP1-02', 'TP1-03', 'TP1-04', 'TP1-05', 'TP1-06', 'TP1-07', 'TP1-08', 'TP1-09'], got ['TP1-01', 'TP1-02', 'TP1-03', 'TP1-04', 'TP1-05', 'TP1-06', 'TP1-07', 'TP1-08', 'TP1-09', 'TP1-10', 'TP1-11']
- TP1-01 No. in each: expected 52, got 26
- TP1-01 Total no.: expected 208, got 104
- TP1-01 Mass: expected 15758.1, got 7879.1
- TP1-03 Type and size: expected H16, got H32
- TP1-03 No. in each: expected 15, got 13
- TP1-03 Total no.: expected 60, got 52
- TP1-03 Shape code: expected 77, got 00
- TP1-03 A: expected 800, got 12000
- TP1-03 B: expected 150, got None
- TP1-03 Mass: expected 1136.4, got 3939.5
- TP1-04 Type and size: expected H16, got H32
- TP1-04 No. in each: expected 1, got 13
- TP1-04 Total no.: expected 4, got 52
- TP1-04 Length: expected 4725, got 12000
- TP1-04 Shape code: expected 77, got 00
- TP1-04 A: expected 800, got 12000
- TP1-04 B: expected 150, got None
- TP1-04 Mass: expected 29.8, got 3939.5
- TP1-06 Length: expected 7200, got 4725
- TP1-06 Mass: expected 45.5, got 29.8
- TP1-07 Type and size: expected H12, got H16
- TP1-07 No. in each: expected 6, got 15
- TP1-07 Total no.: expected 24, got 60
- TP1-07 A: expected 795, got 800
- TP1-07 Mass: expected 255.7, got 1136.4
- TP1-08 Type and size: expected H12, got H16
- TP1-08 Length: expected 1025, got 7200
- TP1-08 A: expected 795, got 800
- TP1-08 Mass: expected 3.6, got 45.5
- TP1-09 Type and size: expected H20, got H12
- TP1-09 No. in each: expected 14, got 6
- TP1-09 Total no.: expected 56, got 24
- TP1-09 Length: expected 3125, got 12000
- TP1-09 Shape code: expected 75, got 77
- TP1-09 A: expected 700, got 795
- TP1-09 B: expected 960, got 150
- TP1-09 Mass: expected 431.6, got 255.7

## Sheets

- TP1 - Sheet 2: [PDF](<TP1 - Sheet 2.pdf>), [PNG](<TP1 - Sheet 2.png>)

## RebarX's findings

- Warning S-01: TP1's main bars are 49.7 mm apart at the lap from 8,900 to 10,300 mm, under the least, 80 mm. Two cages meet there, so both bars of each bundle lap at one place, which its own warning explains. The bars are made as typed, but concrete may not flow between them. Correct Bars per bundle, Count or Bar in Longitudinal zones, or Minimum clear spacing in Settings.
- Info K-06: Bars TP1-01 lap each other from 8,900 to 10,300 mm, and bars TP1-01 and TP1-02 from 19,500 to 20,900 mm. The H32 bars run 26,600 mm with 12,000 mm stock bars.
- Info K-06: Bars TP1-03 and TP1-04 lap from 8,900 to 10,300 mm. The H32 bars run 22,600 mm with 12,000 mm stock bars.
- Info K-11: TP1 is made in 3 cages, 12,000, 12,000 and 5,400 mm long. With no usable Maximum lifted cage length in Settings, a cage is taken as no longer than a stock bar, 12,000 mm, and each has its own spiral. If the crane lifts a longer or a shorter one, type its length there.
- Warning K-15: TP1's bundled bars lap at one place where two cages meet, from 8,900 to 10,300 mm. Each cage is made alone, so both bars of a bundle end level at its joint. The codes ask that laps in a bundle do not overlap (ACI 318-25 25.6.1.7), or stand 1.3 laps apart (EN 1992-1-1 8.9.3(3)). Correct Bars per bundle in Longitudinal zones, or for fewer joints Maximum lifted cage length in Settings.

## Bar bending schedule

Lengths in mm, masses in kg.

| Member | Bar mark | Type and size | No. of members | No. in each | Total no. | Length | Shape code | A | B | C | Mass |
|---|---|---|---|---|---|---|---|---|---|---|---|
| TP1 | TP1-01 | H32 | 4 | 26 | 104 | 12000 | 00 | 12000 |  |  | 7879.1 |
| TP1 | TP1-02 | H32 | 4 | 13 | 52 | 5400 | 00 | 5400 |  |  | 1772.8 |
| TP1 | TP1-03 | H32 | 4 | 13 | 52 | 12000 | 00 | 12000 |  |  | 3939.5 |
| TP1 | TP1-04 | H32 | 4 | 13 | 52 | 12000 | 00 | 12000 |  |  | 3939.5 |
| TP1 | TP1-05 | H16 | 4 | 15 | 60 | 12000 | 77 | 800 | 150 | 4.863079988 | 1136.4 |
| TP1 | TP1-06 | H16 | 4 | 1 | 4 | 4725 | 77 | 800 | 150 | 1.914837745 | 29.8 |
| TP1 | TP1-07 | H16 | 4 | 15 | 60 | 12000 | 77 | 800 | 150 | 4.863079988 | 1136.4 |
| TP1 | TP1-08 | H16 | 4 | 1 | 4 | 7200 | 77 | 800 | 150 | 2.917847993 | 45.5 |
| TP1 | TP1-09 | H12 | 4 | 6 | 24 | 12000 | 77 | 795 | 150 | 4.869267824 | 255.7 |
| TP1 | TP1-10 | H12 | 4 | 1 | 4 | 1025 | 77 | 795 | 150 | 0.4159166266 | 3.6 |
| TP1 | TP1-11 | H20 | 4 | 14 | 56 | 3125 | 75 | 700 | 960 |  | 431.6 |

## Clauses

26 met, 2 failed, 1 not modelled.

| Type | Check | Source | Kind | Limit | Value | Verdict |
|---|---|---|---|---|---|---|
| TP1 | least longitudinal steel, unless the design says otherwise | EN 1536:2010+A1:2015, 7.5.2.2, Table 3 | RQ | 2500 mm2 (Ac 0.5 to 1.0 m2) | 10455 mm2 (1.33 %) | meets |
| TP1 | longitudinal steel at least 0.0025 Ag (SDC A/B; strength exception) | ACI 318M-25, 13.4.4.1.1(b) | RQ | 0.25 % | 1.33 % | meets |
| TP1 | a practical lower bound of 0.5 % of the gross area, full depth | FHWA GEC 10 (FHWA-NHI-18-024), 6.3 | RC | 0.5 % | 1.33 % | meets |
| TP1 | at least four bars of 12 mm | EN 1536:2010+A1:2015, 7.5.2.3 | RQ | 4 bars, 12 mm | 13 bars, 32 mm | meets |
| TP1 | at least six bars enclosed by a spiral | ACI 318M-25, 13.4.4.1.1(a), 10.7.3.1(c) | RQ | 6 bars | 13 bars | meets |
| TP1 | bar spacing at most 400 mm (0-20.9 m) | EN 1536:2010+A1:2015, 7.5.2.5 | RC | 400 mm c/c | 89 mm c/c | meets |
| TP1 | clear distance between bars at least 100 mm (0-20.9 m) | EN 1536:2010+A1:2015, 7.5.2.6 | RQ | 100 mm | 113 mm | meets |
| TP1 | clear distance at least the larger of 5 x aggregate and 127 mm (0-20.9 m) | AASHTO LRFD 10th ed. (2024), 5.12.9.5.2 (cited by GEC 10 6.3) | RQ | 127 mm | 113 mm | fails |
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
| TP1 | at most half of the splices at one level | FHWA GEC 10 (FHWA-NHI-18-024), 6.5 | RC | 50 % | 100 % | fails |
