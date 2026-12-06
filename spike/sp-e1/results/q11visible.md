
## Question 11, the rewrite's cost: Report and Points rewritten in place (values, formats, page setup)

Each run rewrites both result sheets the way design 4.6 rule 3 says: the sheets and tables are kept, each table is resized if needed and its body overwritten in blocks of 5,000 rows, formats are applied per column, then page setup on both sheets (landscape, one page wide, print title row, header, footer with a literal stamp, and a manual page break before each Report block). Variants: with or without the renderer's fast-write scope (ScreenUpdating, EnableEvents, DisplayAlerts off), and with or without `PrintCommunication = False` around the page setup. 3 runs per variant, interleaved; median, then min-max, in ms.
Report blocks (rows x columns): 12x4, 40x10, 40x9, 40x10, 25x12, 20x8, 60x5; Points: 16 columns.
Default printer: a virtual PDF printer (no physical printer is installed)

### 2,000 Points rows, sheet in front: UserSheet, Excel visible

| Variant | Values | Formats | Page setup | Total |
|---|---|---|---|---|
| plain | 27 (26-28) | 166 (30-169) | 894 (833-1010) | 1031 (951-1203) |
| fast-write | 25 (21-43) | 140 (137-147) | 716 (715-783) | 951 (922-1033) |
| print-communication off | 29 (24-29) | 157 (153-164) | 223 (209-250) | 409 (386-443) |
| both | 23 (22-28) | 150 (137-159) | 214 (203-220) | 444 (444-446) |

### 2,000 Points rows, sheet in front: StationX Points, Excel visible

| Variant | Values | Formats | Page setup | Total |
|---|---|---|---|---|
| plain | 39 (34-40) | 254 (161-301) | 893 (865-923) | 1211 (1064-1234) |
| fast-write | 23 (22-26) | 124 (121-140) | 647 (617-711) | 850 (816-937) |
| print-communication off | 37 (33-39) | 267 (242-318) | 217 (210-259) | 510 (496-617) |
| both | 28 (24-84) | 140 (139-166) | 212 (199-232) | 472 (417-505) |

_Suite q11visible ran in 18817 ms, in-process on Excel's main thread, Excel 16.0 build 20625, 64-bit, Excel visible._
