# Pile sections

Choose **Settings → Pile sections → Section profile**. This controls the cross-section annotations on the drawing tab and the printed sections. The development switches apply to the printed details beside each cut. The table values are the same for PDF, DWG and DXF.

| Profile | Cross-section | Spiral and ring beside each cut |
| --- | --- | --- |
| Minimal | Cut, dimensions and steel | Both when present |
| Standard (default) | Minimal plus bar counts, with separate counts for overlapping groups | Both when present |
| Detailed | Standard plus leaders for main bars, spiral and ring | Both when present |
| Custom | The switches selected below the profile | Each detail can be switched independently |

The 16 switches cover the pile diameter, cover, centre counts, three leaders, the spiral detail, its outside diameter, pitch and axial rise, stock length and turns, splice, cuts, closing turns, the ring detail, its dimensions and its quantity and length. Only Custom uses the stored switches. Switching to a preset and back preserves them.

## Existing workbooks

An older workbook without the new headings opens with Standard. To store other profiles, extend the existing `RebarX_Settings` table on the right. Check there is space first. Copy the 17 headings from [the header row](section-profile-headers.tsv) into the new header cells in one row. Leave the data cells blank for defaults. Choose **Recognize again** in Excel, or save and reopen the workbook in file mode. A newly created project includes these columns.

## Reading the print

Each row shows the section, spiral and ring at one scale. A repeated detail keeps its mark. Its presence in several rows does not multiply quantities. For a spiral zone spanning several cages, a single representative cut can list the zone total. Where the zone has several cuts, use the cage at the cut. Closing turns are shown separately.

The three titles line up beneath the drawings, with the scale under each title. The spiral and ring titles show the detail and cage at the cut, such as `SPIRAL · CAGE 01` and `RING · CAGE 01`. The cut lines carry the bar marks. Above the spiral, the turns refer to one bar of the stated length and the diameter is measured along the bar centreline. At the splice, `LAP` gives the length along the bar. The angle and rise immediately below it describe the same overlap in plan and elevation.

The typical spiral is the actual scheduled cut projected from its centreline. For outside diameter D, bar diameter d and pitch p, one turn measures `sqrt((π × (D − d))² + p²)`. Divide the cut length by that length to obtain the turns, including any fractional last turn. A shared arc is measured along each bar. The lighter stroke distinguishes the start of the following bar on a monochrome print.

For TP1 in case 16, the 12,000 mm H16 piece makes 4.8631 turns and rises 729.46 mm. Its 800 mm internal lap spans 116.71° and rises 48.63 mm. The H12 piece makes 4.8693 turns and rises 730.39 mm. Its 600 mm internal lap spans 87.65° and rises 36.52 mm.

The layout tries 1:10, 1:20 and 1:25, then 1:30, 1:40 and 1:50 for full rows. Check the printed scale. A sheet that cannot hold every requested detail reports omissions. A drawing choice never changes the cut list or clears the model's spacing warnings.
