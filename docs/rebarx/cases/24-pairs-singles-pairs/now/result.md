# 24-pairs-singles-pairs: printed by RebarX at `5dcab0cd`

**Against expected.json: 3 differences**

- P1-02 Mass: expected 1858.8, got 1858.9
- P1-03 Mass: expected 1858.8, got 1858.9
- P1-05 Mass: expected 3458.7, got 3458.8

## Sheets

- P1 - Sheet 2: [PDF](<P1 - Sheet 2.pdf>), [PNG](<P1 - Sheet 2.png>)

## RebarX's findings

- Info Z-04: P1 has 24 main bars from 20,500 to 21,900 mm. You entered 12. The returning bars continue through this zone because their ends would be less than one lap apart. The schedule and drawing use the actual count. Your entries are unchanged.
- Info K-06: Bars P1-01 and P1-02 lap from 9,500 to 11,000 mm. The H25 bars run 20,550 mm with 12,000 mm stock bars. Bars P1-03 and P1-04 lap from 7,550 to 9,050 mm. The H25 bars run 20,550 mm with 12,000 mm stock bars.
- Warning K-15: P1's bundled bars lap at one place where two cages meet, from 18,050 to 19,550 mm. Each cage is made alone, so both bars of a bundle end level at its joint. The codes ask that laps in a bundle do not overlap (ACI 318-25 25.6.1.7), or stand 1.3 laps apart (EN 1992-1-1 8.9.3(3)). Correct Bars per bundle in Longitudinal zones, or for fewer joints Maximum lifted cage length in Settings.
- Warning D-04: P1's spiral is a 12 mm bar, under the smallest, 13 mm. It is made as typed. ACI 318-25, 25.7.2.2 asks for this size round main bars that are large or bundled. The pile's own clause, 13.4.4.1.1(e), asks for 10 mm. Correct Bar in Spiral zones.

## Bar bending schedule

Lengths in mm, masses in kg.

| Member | Bar mark | Type and size | No. of members | No. in each | Total no. | Length | Shape code | A | B | C | Mass |
|---|---|---|---|---|---|---|---|---|---|---|---|
| P1 | P1-01 | H25 | 4 | 12 | 48 | 12000 | 00 | 12000 |  |  | 2219.5 |
| P1 | P1-02 | H25 | 4 | 12 | 48 | 10050 | 00 | 10050 |  |  | 1858.9 |
| P1 | P1-03 | H25 | 4 | 12 | 48 | 10050 | 00 | 10050 |  |  | 1858.9 |
| P1 | P1-04 | H25 | 4 | 12 | 48 | 12000 | 00 | 12000 |  |  | 2219.5 |
| P1 | P1-05 | H25 | 4 | 24 | 96 | 9350 | 00 | 9350 |  |  | 3458.8 |
| P1 | P1-06 | H12 | 4 | 35 | 140 | 12000 | 77 | 1000 | 150 | 3.861605332 | 1491.5 |
| P1 | P1-07 | H12 | 4 | 1 | 4 | 8875 | 77 | 1000 | 150 | 2.855978944 | 31.5 |
| P1 | P1-08 | H12 | 4 | 14 | 56 | 12000 | 77 | 1000 | 150 | 3.861605332 | 596.6 |
| P1 | P1-09 | H12 | 4 | 1 | 4 | 7375 | 77 | 1000 | 150 | 2.373278277 | 26.2 |
| P1 | P1-10 | H20 | 4 | 15 | 60 | 3850 | 75 | 925 | 960 |  | 569.7 |

## Clauses

26 met, 1 failed, 1 not modelled.

| Type | Check | Source | Kind | Limit | Value | Verdict |
|---|---|---|---|---|---|---|
| P1 | least longitudinal steel, unless the design says otherwise | EN 1536:2010+A1:2015, 7.5.2.2, Table 3 | RQ | 0.25 % of Ac (Ac over 1.0 m2) | 11781 mm2 (1.04 %) | meets |
| P1 | longitudinal steel at least 0.0025 Ag (SDC A/B; strength exception) | ACI 318M-25, 13.4.4.1.1(b) | RQ | 0.25 % | 1.04 % | meets |
| P1 | a practical lower bound of 0.5 % of the gross area, full depth | FHWA GEC 10 (FHWA-NHI-18-024), 6.3 | RC | 0.5 % | 1.04 % | meets |
| P1 | at least four bars of 12 mm | EN 1536:2010+A1:2015, 7.5.2.3 | RQ | 4 bars, 12 mm | 24 bars, 25 mm | meets |
| P1 | at least six bars enclosed by a spiral | ACI 318M-25, 13.4.4.1.1(a), 10.7.3.1(c) | RQ | 6 bars | 24 bars | meets |
| P1 | bar spacing at most 400 mm (0-20.5 m) | EN 1536:2010+A1:2015, 7.5.2.5 | RC | 400 mm c/c | 124 mm c/c | meets |
| P1 | clear distance between bars at least 100 mm (0-20.5 m) | EN 1536:2010+A1:2015, 7.5.2.6 | RQ | 100 mm | 197 mm | meets |
| P1 | clear distance at least the larger of 5 x aggregate and 127 mm (0-20.5 m) | AASHTO LRFD 10th ed. (2024), 5.12.9.5.2 (cited by GEC 10 6.3) | RQ | 127 mm | 197 mm | meets |
| P1 | bar spacing at most 400 mm (20.5-21.9 m) | EN 1536:2010+A1:2015, 7.5.2.5 | RC | 400 mm c/c | 124 mm c/c | meets |
| P1 | clear distance between bars at least 100 mm (20.5-21.9 m) | EN 1536:2010+A1:2015, 7.5.2.6 | RQ | 100 mm | 197 mm | meets |
| P1 | clear distance at least the larger of 5 x aggregate and 127 mm (20.5-21.9 m) | AASHTO LRFD 10th ed. (2024), 5.12.9.5.2 (cited by GEC 10 6.3) | RQ | 127 mm | 197 mm | meets |
| P1 | bar spacing at most 400 mm (21.9-27.4 m) | EN 1536:2010+A1:2015, 7.5.2.5 | RC | 400 mm c/c | 124 mm c/c | meets |
| P1 | clear distance between bars at least 100 mm (21.9-27.4 m) | EN 1536:2010+A1:2015, 7.5.2.6 | RQ | 100 mm | 197 mm | meets |
| P1 | clear distance at least the larger of 5 x aggregate and 127 mm (21.9-27.4 m) | AASHTO LRFD 10th ed. (2024), 5.12.9.5.2 (cited by GEC 10 6.3) | RQ | 127 mm | 197 mm | meets |
| P1 | spiral at least 6 mm and a quarter of the largest bar (0-27.4 m) | EN 1536:2010+A1:2015, 7.5.3.1, Table 4 | RC | 6.25 mm | 12 mm | meets |
| P1 | spiral bar at least 10 mm (0-27.4 m) | ACI 318M-25, 13.4.4.1.1(e), 25.7.3.2 | RQ | 10 mm | 12 mm | meets |
| P1 | clear gap between spiral turns at least the bars' clear distance of 7.5.2 (0-27.4 m) | EN 1536:2010+A1:2015, 7.5.3.2 | RQ | 100 mm | 138 mm | meets |
| P1 | clear gap between transverse bars at least 127 mm (0-27.4 m) | AASHTO LRFD 10th ed. (2024), 5.12.9.5.2; GEC 10 6.4 | RQ | 127 mm | 138 mm | meets |
| P1 | a spiral is anchored by 1.5 extra turns at each end | ACI 318M-25, 25.7.3.4 | RQ | 1.5 turns | OneAndAHalf | meets |
| P1 | spiral lap at least the larger of 300 mm and 48 db (uncoated deformed bar) | ACI 318M-25, 25.7.3.6, Table 25.7.3.6 | RQ | 48 db | 48 db | meets |
| P1 | execution cover, unless otherwise agreed | EN 1536:2010+A1:2015, 7.7.2 | RQ | 60 mm | 100 mm | meets |
| P1 | cover of a deep foundation cast against the ground | ACI 318M-25, Table 20.5.1.3.4 | RQ | 75 mm | 100 mm | meets |
| P1 | cover by diameter: 3 in. to 3 ft, 4 in. to 5 ft, 6 in. above | FHWA GEC 10 (FHWA-NHI-18-024), 6.9 (citing AASHTO) | RQ | 100 mm | 100 mm | meets |
| P1 | longitudinal bars from the top for at least 3 m or 3 D | ACI 318M-25, 13.4.4.1.1(c) | RQ | 3600 mm | 27400 mm | meets |
| P1 | longitudinal steel over the full depth | FHWA GEC 10 (FHWA-NHI-18-024), 6.3 | RC | cage to the toe | 100 mm of shaft below the cage | meets |
| P1 | at least 3 spacers per level, levels at most 3.0 m apart | EN 1536:2010+A1:2015, 8.3.5.1 | RQ | 3 per level, 3000 mm | 4 per level, 2400 mm | meets |
| P1 | internal bracing for a cage of length to diameter 8 or more | FHWA GEC 10 (FHWA-NHI-18-024), 6.10 | RC | L/D < 8, or bracing | L/D 22.8; stiffening rings only | not modelled |
| P1 | at most half of the splices at one level | FHWA GEC 10 (FHWA-NHI-18-024), 6.5 | RC | 50 % | 100 % | fails |
