# Pile elevation

In **Settings → Pile elevation**, choose the annotation profile and **Ring labels** independently. The choices control the printed elevation in PDF, DWG and DXF. The compact on-screen drawing has its own layout. See [Pile sections](section-profiles.md) for the separate cross-section settings.

## Ring labels

| Choice | Printed result |
| --- | --- |
| A - One label per zone | Show each ring run separately. A change of mark or cage may require several leaders in one zone. |
| **B - Group matching zones** (default) | Give adjacent matching zones a shared leader. State the zone range, quantity and spacing per zone, the last gap if different and the combined count. |
| C - Ring table | Draw one leader and table for each mark. Each row identifies a zone, a range of matching zones or a separate run within a zone. |

For B and C, grouping requires consecutive zones with matching mark, size, length, quantity, spacing, final gap and actual ring offsets. A cage joint, an empty zone or a different run breaks the group. A boundary ring is counted once. The cap detail owns its loose rings. Short runs can keep their individual dimension lines when the multiplication would not fit.

In the 45-zone P1 example, the first three ring centres lie 75, 149 and 200 mm below cut-off. The next three lie at 274, 348 and 400 mm. The first zone ends with a 51 mm gap. Each of the following 44 ends with a 52 mm gap. Choice B shows two leaders, with 3 rings in the first group and 132 in the second. All three choices retain the same 135 rings.

## Elevation profile

| Profile | Right-hand callouts |
| --- | --- |
| **Standard** (default) | Spiral and ring information. The longitudinal bars are detailed on the left. |
| Minimal | Hide bar callouts. |
| Detailed | Include longitudinal bar marks and bundle counts. |
| Custom | Set the main bar, bundle, spiral and ring callouts individually. |

Levels, dimensions, laps and covers remain independent of these switches. A distinct bottom level of the main bars is retained even when their marks are hidden. The ring label choice is saved when the active profile hides ring callouts.

## Existing workbooks

An older workbook opens with Standard and B. To change these settings, check there is room to the right of `RebarX_Settings`, extend that table and append any missing headings from the [six-column header row](elevation-headers.tsv). Leave the values blank for the defaults. Choose **Recognize again** in Excel or save and reopen the file. New projects already include the columns.
