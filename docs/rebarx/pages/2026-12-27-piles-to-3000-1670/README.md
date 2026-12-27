# Piles up to Ø3000 on sheets 2 and 3 (#1670)

The owner's choices for the piles RebarX refuses today, and for the piles it prints without their spiral and ring details.

- `index.html` is the page, in the owner's Arabic. `build.py` makes it from the printed PDFs and the sweeps' tables, and stops if a number or a claim on the page does not hold.
- `trial.patch` is the trial that printed them, on `main` at f81ad77f, by the environment variable `R1670`: `A` (1:25, the details in one column beside the sections), `B` (1:20, three sections go to sheet 3 and the details stand in columns of their own), `AD` (A, and the one column also for a pile that prints without its details today). Never merge it.
- `probe/` is the measuring program. Its project must be named `mbi.gallery` to see the drawing code's internals. `sizes <csv> <step> <from>` sweeps; `print <folder> D,cuts,kind,sizes,cap,cage ...` writes PDFs.

## Measured on `main` at f81ad77f

| Cuts | Refused by | From | Over by |
|---|---|---|---|
| 1 or 2 | nothing | drawn to Ø3000 | |
| 3 | sheet 2: the middle column's height, 574 mm | Ø2500 | 12 mm, 87 mm at Ø3000 |
| 4 to 6 | sheet 3: the room's width, 671 mm | Ø2700 | 6 mm, 66 mm at Ø3000 |

The cap, the cage's length (6, 18, 30 m) and one or two bar sizes change none of it. The table of 23 December said Ø2400 and Ø2600 as the last drawn: still so.

Seven cuts or more were tried apart from the sweep, bars only, with a 28 m cage. Refused today: Ø2200 with 8 cuts, Ø2400 with 7 and with 8. With `A`: 7 cuts drawn to Ø2600 and refused at Ø2800, 8 cuts refused at Ø2400. With `B`: 7 cuts drawn at Ø2400 and refused at Ø2600, 8 cuts refused at Ø2400. Neither choice draws them all.

The 24 cases' 26 sheets, compared as SVG with `R1670` unset, `A` and `B`: none differs. That run was made before `A`'s names got 38 mm of room, which is set at 1:25 only.
