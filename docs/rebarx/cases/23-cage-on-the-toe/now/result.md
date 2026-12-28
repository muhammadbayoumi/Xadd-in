# 23-cage-on-the-toe: printed by RebarX at `01db725c`

**Against expected.json: matches**

## Sheets

- P1 - Sheet 2: [PDF](<P1 - Sheet 2.pdf>), [PNG](<P1 - Sheet 2.png>)
- P1 - Sheet 3: [PDF](<P1 - Sheet 3.pdf>), [PNG](<P1 - Sheet 3.png>)

## RebarX's findings

- Warning Z-09: P1's last two rings are 1,850 mm apart from 0 to 18,000 mm. You entered 2,000 mm. Settings puts a ring at the bottom of each zone. Choose From top to leave it out.
- Warning Z-06: P1's last ring and spiral turn stand no lower than 17,925 mm, 75 mm above the pile's toe. The cage ends 0 mm above the toe, and its main bars go on to its end, at 18,000 mm. To take the spiral and the rings to it, leave 75 mm or more below the cage: correct Toe in Piles, or Cage length in Pile types.
- Info K-06: Bars P1-01 and P1-02 lap from 9,500 to 11,000 mm. The H25 bars run 19,000 mm with 12,000 mm stock bars.
- Info K-11: P1 is made in 2 cages, 12,000 and 8,500 mm long. With no usable Maximum lifted cage length in Settings, a cage is taken as no longer than a stock bar, 12,000 mm, and each has its own spiral. If the crane lifts a longer or a shorter one, type its length there.

## Bar bending schedule

Lengths in mm, masses in kg.

| Member | Bar mark | Type and size | No. of members | No. in each | Total no. | Length | Shape code | A | B | C | Mass |
|---|---|---|---|---|---|---|---|---|---|---|---|
| P1 | P1-01 | H25 | 4 | 12 | 48 | 12000 | 00 | 12000 |  |  | 2219.5 |
| P1 | P1-02 | H25 | 4 | 12 | 48 | 8500 | 00 | 8500 |  |  | 1572.2 |
| P1 | P1-03 | H12 | 4 | 32 | 128 | 12000 | 77 | 1000 | 150 | 3.861605332 | 1363.7 |
| P1 | P1-04 | H12 | 4 | 1 | 4 | 3100 | 77 | 1000 | 150 | 0.9975813775 | 11 |
| P1 | P1-05 | H12 | 4 | 1 | 4 | 11050 | 77 | 1000 | 150 | 3.55589491 | 39.2 |
| P1 | P1-06 | H20 | 4 | 10 | 40 | 3850 | 75 | 925 | 960 |  | 379.8 |

## Clauses

20 met, 1 failed, 1 not modelled.

| Type | Check | Source | Kind | Limit | Value | Verdict |
|---|---|---|---|---|---|---|
| P1 | least longitudinal steel, unless the design says otherwise | EN 1536:2010+A1:2015, 7.5.2.2, Table 3 | RQ | 0.25 % of Ac (Ac over 1.0 m2) | 5890 mm2 (0.52 %) | meets |
| P1 | longitudinal steel at least 0.0025 Ag (SDC A/B; strength exception) | ACI 318M-25, 13.4.4.1.1(b) | RQ | 0.25 % | 0.52 % | meets |
| P1 | a practical lower bound of 0.5 % of the gross area, full depth | FHWA GEC 10 (FHWA-NHI-18-024), 6.3 | RC | 0.5 % | 0.52 % | meets |
| P1 | at least four bars of 12 mm | EN 1536:2010+A1:2015, 7.5.2.3 | RQ | 4 bars, 12 mm | 12 bars, 25 mm | meets |
| P1 | at least six bars enclosed by a spiral | ACI 318M-25, 13.4.4.1.1(a), 10.7.3.1(c) | RQ | 6 bars | 12 bars | meets |
| P1 | bar spacing at most 400 mm (0-18 m) | EN 1536:2010+A1:2015, 7.5.2.5 | RC | 400 mm c/c | 249 mm c/c | meets |
| P1 | clear distance between bars at least 100 mm (0-18 m) | EN 1536:2010+A1:2015, 7.5.2.6 | RQ | 100 mm | 221 mm | meets |
| P1 | clear distance at least the larger of 5 x aggregate and 127 mm (0-18 m) | AASHTO LRFD 10th ed. (2024), 5.12.9.5.2 (cited by GEC 10 6.3) | RQ | 127 mm | 221 mm | meets |
| P1 | spiral at least 6 mm and a quarter of the largest bar (0-18 m) | EN 1536:2010+A1:2015, 7.5.3.1, Table 4 | RC | 6.25 mm | 12 mm | meets |
| P1 | spiral bar at least 10 mm (0-18 m) | ACI 318M-25, 13.4.4.1.1(e), 25.7.3.2 | RQ | 10 mm | 12 mm | meets |
| P1 | clear gap between spiral turns at least the bars' clear distance of 7.5.2 (0-18 m) | EN 1536:2010+A1:2015, 7.5.3.2 | RQ | 100 mm | 138 mm | meets |
| P1 | clear gap between transverse bars at least 127 mm (0-18 m) | AASHTO LRFD 10th ed. (2024), 5.12.9.5.2; GEC 10 6.4 | RQ | 127 mm | 138 mm | meets |
| P1 | a spiral is anchored by 1.5 extra turns at each end | ACI 318M-25, 25.7.3.4 | RQ | 1.5 turns | OneAndAHalf | meets |
| P1 | spiral lap at least the larger of 300 mm and 48 db (uncoated deformed bar) | ACI 318M-25, 25.7.3.6, Table 25.7.3.6 | RQ | 48 db | 48 db | meets |
| P1 | execution cover, unless otherwise agreed | EN 1536:2010+A1:2015, 7.7.2 | RQ | 60 mm | 100 mm | meets |
| P1 | cover of a deep foundation cast against the ground | ACI 318M-25, Table 20.5.1.3.4 | RQ | 75 mm | 100 mm | meets |
| P1 | cover by diameter: 3 in. to 3 ft, 4 in. to 5 ft, 6 in. above | FHWA GEC 10 (FHWA-NHI-18-024), 6.9 (citing AASHTO) | RQ | 100 mm | 100 mm | meets |
| P1 | longitudinal bars from the top for at least 3 m or 3 D | ACI 318M-25, 13.4.4.1.1(c) | RQ | 3600 mm | 18000 mm | meets |
| P1 | longitudinal steel over the full depth | FHWA GEC 10 (FHWA-NHI-18-024), 6.3 | RC | cage to the toe | 0 mm of shaft below the cage | meets |
| P1 | at least 3 spacers per level, levels at most 3.0 m apart | EN 1536:2010+A1:2015, 8.3.5.1 | RQ | 3 per level, 3000 mm | 4 per level, 2400 mm | meets |
| P1 | internal bracing for a cage of length to diameter 8 or more | FHWA GEC 10 (FHWA-NHI-18-024), 6.10 | RC | L/D < 8, or bracing | L/D 15.0; stiffening rings only | not modelled |
| P1 | at most half of the splices at one level | FHWA GEC 10 (FHWA-NHI-18-024), 6.5 | RC | 50 % | 100 % | fails |
