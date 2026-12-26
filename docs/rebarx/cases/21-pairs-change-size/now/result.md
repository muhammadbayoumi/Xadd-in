# 21-pairs-change-size: printed by RebarX at `5905c431 + changes`

**Against expected.json: 24 differences**

- findings: expected ['K-04', 'K-06', 'S-01', 'Z-03'], got ['K-04', 'K-11', 'K-14', 'K-15', 'S-01', 'S-01', 'Z-03']
- TP1-01 No. in each: expected 39, got 52
- TP1-01 Total no.: expected 156, got 208
- TP1-02 No. in each: expected 13, got 26
- TP1-02 Total no.: expected 52, got 104
- TP1-03 Type and size: expected H32, got H25
- TP1-03 No. in each: expected 13, got 26
- TP1-03 Total no.: expected 52, got 104
- TP1-03 Length: expected 10175, got 4000
- TP1-04 Type and size: expected H32, got H16
- TP1-04 No. in each: expected 13, got 15
- TP1-04 Total no.: expected 52, got 60
- TP1-04 Length: expected 4625, got 12000
- TP1-04 Shape code: expected 00, got 77
- TP1-05 Type and size: expected H25, got H16
- TP1-05 No. in each: expected 26, got 1
- TP1-05 Total no.: expected 104, got 4
- TP1-05 Length: expected 4000, got 4725
- TP1-05 Shape code: expected 00, got 77
- TP1-06 No. in each: expected 30, got 15
- TP1-06 Total no.: expected 120, got 60
- TP1-06 Mass: expected 2272.8, got 1136.4
- TP1-07 Length: expected 11100, got 7200
- TP1-07 Mass: expected 70.1, got 45.5

## Sheets

- TP1 - Sheet 2: [PDF](<TP1 - Sheet 2.pdf>), [PNG](<TP1 - Sheet 2.png>)
- TP1 - Sheet 3: [PDF](<TP1 - Sheet 3.pdf>), [PNG](<TP1 - Sheet 3.png>)

## RebarX's findings

- Warning Z-03: TP1's main bars change size at 20,900 mm, where they are in bundles. RebarX kept both sizes and lapped the bars at the change. The laps can crowd the bundles. Check Bar size and Bars per bundle in Longitudinal zones.
- Warning S-01: TP1's main bars are 49.7 mm apart at the lap from 8,900 to 10,300 mm, under the least, 80 mm. Two cages meet there, so both bars of each bundle lap at one place, which its own warning explains. The bars are made as typed, but concrete may not flow between them. Correct Bars per bundle, Count or Bar in Longitudinal zones, or Minimum clear spacing in Settings.
- Warning S-01: TP1's main bars are 49.7 mm apart at the lap from 19,500 to 22,300 mm, under the least, 80 mm. Two cages meet there, so both bars of each bundle lap at one place, which its own warning explains. The bars are made as typed, but concrete may not flow between them. Correct Bars per bundle, Count or Bar in Longitudinal zones, or Minimum clear spacing in Settings.
- Warning K-14: TP1's bundle lap starts are 0 mm apart. The selected stagger requires at least 1,820 mm. Check TP1-03 and TP1-03 at 20,900 and 20,900 mm from cut-off. Review the cuts or stock length. This warning alone does not prevent scheduling or drawing.
- Info K-04: Bar TP1-02 adds only 1,400 mm: 1,400 of its 2,800 mm is lap. The H32 bars run 24,000 mm with 12,000 mm stock bars. To cut them as two bars, raise their lap with the H25 bars by 1,400 mm, so that it runs from 19,500 to 20,900 mm (−319.2 kg a pile). With this change the cages are 12,000, 12,000 and 5,400 mm long.
- Info K-11: TP1 is made in 3 cages, 12,000, 12,000 and 5,400 mm long. With no usable Maximum lifted cage length in Settings, a cage is taken as no longer than a stock bar, 12,000 mm, and each has its own spiral. If the crane lifts a longer or a shorter one, type its length there.
- Warning K-15: TP1's bundled bars lap at one place where two cages meet, from 8,900 to 10,300 and 19,500 to 20,900 mm. Each cage is made alone, so both bars of a bundle end level at its joint. The codes ask that laps in a bundle do not overlap (ACI 318-25 25.6.1.7), or stand 1.3 laps apart (EN 1992-1-1 8.9.3(3)). Correct Bars per bundle in Longitudinal zones, or for fewer joints Maximum lifted cage length in Settings.

## Bar bending schedule

Lengths in mm, masses in kg.

| Member | Bar mark | Type and size | No. of members | No. in each | Total no. | Length | Shape code | A | B | C | Mass |
|---|---|---|---|---|---|---|---|---|---|---|---|
| TP1 | TP1-01 | H32 | 4 | 52 | 208 | 12000 | 00 | 12000 |  |  | 15758.1 |
| TP1 | TP1-02 | H32 | 4 | 26 | 104 | 2800 | 00 | 2800 |  |  | 1838.4 |
| TP1 | TP1-03 | H25 | 4 | 26 | 104 | 4000 | 00 | 4000 |  |  | 1603 |
| TP1 | TP1-04 | H16 | 4 | 15 | 60 | 12000 | 77 | 800 | 150 | 4.863079988 | 1136.4 |
| TP1 | TP1-05 | H16 | 4 | 1 | 4 | 4725 | 77 | 800 | 150 | 1.914837745 | 29.8 |
| TP1 | TP1-06 | H16 | 4 | 15 | 60 | 12000 | 77 | 800 | 150 | 4.863079988 | 1136.4 |
| TP1 | TP1-07 | H16 | 4 | 1 | 4 | 7200 | 77 | 800 | 150 | 2.917847993 | 45.5 |
| TP1 | TP1-08 | H12 | 4 | 6 | 24 | 12000 | 77 | 795 | 150 | 4.869267824 | 255.7 |
| TP1 | TP1-09 | H12 | 4 | 1 | 4 | 1025 | 77 | 795 | 150 | 0.4159166266 | 3.6 |
| TP1 | TP1-10 | H20 | 4 | 12 | 48 | 3125 | 75 | 700 | 960 |  | 369.9 |
| TP1 | TP1-11 | H20 | 4 | 2 | 8 | 3175 | 75 | 715 | 960 |  | 62.6 |

## Clauses

26 met, 2 failed, 1 not modelled.

| Type | Check | Source | Kind | Limit | Value | Verdict |
|---|---|---|---|---|---|---|
| TP1 | least longitudinal steel, unless the design says otherwise | EN 1536:2010+A1:2015, 7.5.2.2, Table 3 | RQ | 2500 mm2 (Ac 0.5 to 1.0 m2) | 12763 mm2 (1.62 %) | meets |
| TP1 | longitudinal steel at least 0.0025 Ag (SDC A/B; strength exception) | ACI 318M-25, 13.4.4.1.1(b) | RQ | 0.25 % | 1.62 % | meets |
| TP1 | a practical lower bound of 0.5 % of the gross area, full depth | FHWA GEC 10 (FHWA-NHI-18-024), 6.3 | RC | 0.5 % | 1.62 % | meets |
| TP1 | at least four bars of 12 mm | EN 1536:2010+A1:2015, 7.5.2.3 | RQ | 4 bars, 12 mm | 26 bars, 25 mm | meets |
| TP1 | at least six bars enclosed by a spiral | ACI 318M-25, 13.4.4.1.1(a), 10.7.3.1(c) | RQ | 6 bars | 26 bars | meets |
| TP1 | bar spacing at most 400 mm (0-20.9 m) | EN 1536:2010+A1:2015, 7.5.2.5 | RC | 400 mm c/c | 89 mm c/c | meets |
| TP1 | clear distance between bars at least 100 mm (0-20.9 m) | EN 1536:2010+A1:2015, 7.5.2.6 | RQ | 100 mm | 113 mm | meets |
| TP1 | clear distance at least the larger of 5 x aggregate and 127 mm (0-20.9 m) | AASHTO LRFD 10th ed. (2024), 5.12.9.5.2 (cited by GEC 10 6.3) | RQ | 127 mm | 113 mm | fails |
| TP1 | bar spacing at most 400 mm (20.9-24.9 m) | EN 1536:2010+A1:2015, 7.5.2.5 | RC | 400 mm c/c | 90 mm c/c | meets |
| TP1 | clear distance between bars at least 100 mm (20.9-24.9 m) | EN 1536:2010+A1:2015, 7.5.2.6 | RQ | 100 mm | 128 mm | meets |
| TP1 | clear distance at least the larger of 5 x aggregate and 127 mm (20.9-24.9 m) | AASHTO LRFD 10th ed. (2024), 5.12.9.5.2 (cited by GEC 10 6.3) | RQ | 127 mm | 128 mm | meets |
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
