# 05: two spiral pitches

[Case 01](../01-simple-pile/README.md) with one thing changed.

| Input | Case 01 | Here |
|---|---|---|
| Spiral | H12 at 150 for 9 m | **H12 at 100 for 3 m, then at 150 for 6 m** |

## The schedule by hand

- **Main bars and rings:** case 01's.
- **Spiral at 100:** one turn is √((π × 988)² + 100²) = 3,105.5. From 75 below the head, 2,925 / 100 + 1.5 end turns = 30.75 turns, 95,494 in all: **8 of 12,000 and one of 4,125**.
- **Spiral at 150:** 6,000 / 150 + 1.5 = 41.5 turns of 3,107.5, 128,962, and its lap with the spiral above, 48 × 12 = 576 (#1214): 129,538 in all, **11 of 12,000 and one of 3,875**.
- **Mass:** 2,915.6 kg for the four piles.

`tools/rebarx/pile_model.py`, the independent model, gives the same bars.

## What the print shows

[now/](now/) was printed on 2026-12-23, after #1561's first piece and the lap of the two spirals (#1214).

RebarX gives this schedule exactly, with one Warning: the last two rings are 925 apart, not 2,000 (Z-09, #2532). The sheet agrees with it: a section, a detail and a callout for each pitch.

| On the sheet | Issue |
|---|---|
| The schedule holds the lap of the two spirals at 3 m, but the sheet does not show it | #1214 |

The problem that case 01's sheet has is here too: #1560.

## Clauses that fail

Both are the input's own choice of a 100 mm pitch, which leaves 88 mm clear between turns in the top 3 m. RebarX raises nothing (#1522).
- **Gap between turns at least 100 mm (EN 1536 7.5.3.2, a requirement).**
- **Gap between transverse bars at least 127 mm (AASHTO 5.12.9.5.2, a requirement).**
