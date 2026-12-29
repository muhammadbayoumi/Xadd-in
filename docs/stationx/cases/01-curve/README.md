# StationX case 01 · A02 North Ramp

Open [StationX-Curve.xlsx](StationX-Curve.xlsx) with the [Windows preview](../../../../tools/stationx/preview/README.md). The data is synthetic. Use **Save as…** for a working copy. The workbook holds StationX inputs and a regenerated report. Saving replaces other sheets and formatting.

| No. | Element | Length (m) | End station |
| --- | --- | ---: | ---: |
| 1 | Straight | 80 | 1+080.000 |
| 2 | Clothoid | 80 | 1+160.000 |
| 3 | Right arc, radius 120 m | 120 | 1+280.000 |
| 4 | Clothoid | 80 | 1+360.000 |

Start at station 1+000.000, E 500000 m, N 2500000 m, azimuth 0°. The end point rounds to E 500173.581 m and N 2500237.690 m. Change the first length to 90 m and save. Reopening the working copy should show 1+370.000. The original should still end at 1+360.000.

## Reference drawings

The [PDF](StationX-Plan.pdf), [DWG](StationX-Plan.dwg) and [DXF](StationX-Plan.dxf) show the same A3 sheet in paper millimetres. The drawing is marked NTS. Use the workbook report for survey coordinates in metres. The original CAD read-back returned 222 entities in each file.

[Design history and screenshots](../../pages/2026-12-28-alignment/README.md)
