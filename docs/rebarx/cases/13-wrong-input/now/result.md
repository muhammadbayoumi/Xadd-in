# 13-wrong-input: printed by RebarX at `404a6195 + changes`

**Against expected.json: matches**

## Sheets

- P1 - Sheet 2: refused, InvalidOperationException: The box "elevation" (52, 10)-(246.68, 584) does not hold its drawing (52, 0.81)-(224.91, 560.27): the pile type does not fit sheet 2.

## RebarX's findings

- Warning V-06: P1's cage is 9 mm long, shorter than the pile is wide, 1,200 mm. Lengths are in mm, and this one may be in metres. Its bars are made for the length typed. Correct Cage length in Pile types.
- Warning Z-01: Longitudinal zones cover 9 m of the 0.009 m cage. What is past the cage is left out, as the bars end where it does. Correct Length in Longitudinal zones, or Cage length in Pile types.
- Warning Z-01: Spiral zones cover 9 m of the 0.009 m cage. What is past the cage is left out, as the bars end where it does. Correct Length in Spiral zones, or Cage length in Pile types.
- Warning Z-01: Ring zones cover 9 m of the 0.009 m cage. What is past the cage is left out, as the bars end where it does. Correct Length in Ring zones, or Cage length in Pile types.
- Warning Z-02: P1 has no spiral: its cage, 9 mm long, ends before the first turn, 75 mm down. The cage is too short to hold one. Correct Cage length in Pile types. P1 has no rings: its cage, 9 mm long, ends before the first ring, 75 mm down. The cage is too short to hold one. Correct Cage length in Pile types.

## Bar bending schedule

Lengths in mm, masses in kg.

| Member | Bar mark | Type and size | No. of members | No. in each | Total no. | Length | Shape code | A | B | C | Mass |
|---|---|---|---|---|---|---|---|---|---|---|---|
| P1 | P1-01 | H25 | 4 | 12 | 48 | 1025 | 00 | 1025 |  |  | 189.6 |

## Clauses

19 met, 2 failed, 0 not modelled.

| Type | Check | Source | Kind | Limit | Value | Verdict |
|---|---|---|---|---|---|---|
| P1 | least longitudinal steel, unless the design says otherwise | EN 1536:2010+A1:2015, 7.5.2.2, Table 3 | RQ | 0.25 % of Ac (Ac over 1.0 m2) | 5890 mm2 (0.52 %) | meets |
| P1 | longitudinal steel at least 0.0025 Ag (SDC A/B; strength exception) | ACI 318M-25, 13.4.4.1.1(b) | RQ | 0.25 % | 0.52 % | meets |
| P1 | a practical lower bound of 0.5 % of the gross area, full depth | FHWA GEC 10 (FHWA-NHI-18-024), 6.3 | RC | 0.5 % | 0.52 % | meets |
| P1 | at least four bars of 12 mm | EN 1536:2010+A1:2015, 7.5.2.3 | RQ | 4 bars, 12 mm | 12 bars, 25 mm | meets |
| P1 | at least six bars enclosed by a spiral | ACI 318M-25, 13.4.4.1.1(a), 10.7.3.1(c) | RQ | 6 bars | 12 bars | meets |
| P1 | bar spacing at most 400 mm (0-0.009 m) | EN 1536:2010+A1:2015, 7.5.2.5 | RC | 400 mm c/c | 249 mm c/c | meets |
| P1 | clear distance between bars at least 100 mm (0-0.009 m) | EN 1536:2010+A1:2015, 7.5.2.6 | RQ | 100 mm | 221 mm | meets |
| P1 | clear distance at least the larger of 5 x aggregate and 127 mm (0-0.009 m) | AASHTO LRFD 10th ed. (2024), 5.12.9.5.2 (cited by GEC 10 6.3) | RQ | 127 mm | 221 mm | meets |
| P1 | spiral at least 6 mm and a quarter of the largest bar (0-0.009 m) | EN 1536:2010+A1:2015, 7.5.3.1, Table 4 | RC | 6.25 mm | 12 mm | meets |
| P1 | spiral bar at least 10 mm (0-0.009 m) | ACI 318M-25, 13.4.4.1.1(e), 25.7.3.2 | RQ | 10 mm | 12 mm | meets |
| P1 | clear gap between spiral turns at least the bars' clear distance of 7.5.2 (0-0.009 m) | EN 1536:2010+A1:2015, 7.5.3.2 | RQ | 100 mm | 138 mm | meets |
| P1 | clear gap between transverse bars at least 127 mm (0-0.009 m) | AASHTO LRFD 10th ed. (2024), 5.12.9.5.2; GEC 10 6.4 | RQ | 127 mm | 138 mm | meets |
| P1 | a spiral is anchored by 1.5 extra turns at each end | ACI 318M-25, 25.7.3.4 | RQ | 1.5 turns | OneAndAHalf | meets |
| P1 | spiral lap at least the larger of 300 mm and 48 db (uncoated deformed bar) | ACI 318M-25, 25.7.3.6, Table 25.7.3.6 | RQ | 48 db | 48 db | meets |
| P1 | execution cover, unless otherwise agreed | EN 1536:2010+A1:2015, 7.7.2 | RQ | 60 mm | 100 mm | meets |
| P1 | cover of a deep foundation cast against the ground | ACI 318M-25, Table 20.5.1.3.4 | RQ | 75 mm | 100 mm | meets |
| P1 | cover by diameter: 3 in. to 3 ft, 4 in. to 5 ft, 6 in. above | FHWA GEC 10 (FHWA-NHI-18-024), 6.9 (citing AASHTO) | RQ | 100 mm | 100 mm | meets |
| P1 | longitudinal bars from the top for at least 3 m or 3 D | ACI 318M-25, 13.4.4.1.1(c) | RQ | 3600 mm | 9 mm | fails |
| P1 | longitudinal steel over the full depth | FHWA GEC 10 (FHWA-NHI-18-024), 6.3 | RC | cage to the toe | 9091 mm of shaft below the cage | fails |
| P1 | at least 3 spacers per level, levels at most 3.0 m apart | EN 1536:2010+A1:2015, 8.3.5.1 | RQ | 3 per level, 3000 mm | 4 per level, 9 mm | meets |
| P1 | internal bracing for a cage of length to diameter 8 or more | FHWA GEC 10 (FHWA-NHI-18-024), 6.10 | RC | L/D < 8, or bracing | L/D 0.0; stiffening rings only | meets |
