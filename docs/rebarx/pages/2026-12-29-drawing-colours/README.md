# The colours of RebarX's drawing in the window (#2899)

Open [index.html](index.html). It shows three options beside today, in the four looks, with the checks, every colour's place today and the decisions each option reopens. The question to the owner is in [question.md](question.md). Nothing is built.

**Recommended: A.** Black main bars (white in a dark look), a grey spiral, rings in a deeper teal, laps as today.

## The owner's answer, 2026-12-29

None of the three: bars grey now, what is selected in the theme's colour, and a choice of colours in Settings (word for word on #2899). [grey.py](builder/grey.py) draws it: [Clay light](sheets/grey-clay-light.png), [Clay dark](sheets/grey-clay-dark.png), [Mint light](sheets/grey-mint-light.png), [Mint dark](sheets/grey-mint-dark.png). Each shows two ways to show the selected zone. Asked which is the default, the owner chose the first, against the light band they had chosen on #2898 while the bars were coloured: «الأسياخ تتلوّن», the zone's bars take the theme's colour. The band stays a choice in Settings.

| Picture | What it shows |
|---|---|
| [look-clay-light](sheets/look-clay-light.png), [look-clay-dark](sheets/look-clay-dark.png), [look-mint-light](sheets/look-mint-light.png), [look-mint-dark](sheets/look-mint-dark.png) | Four sections, spiral at 100 and 150 mm, as the pane fits it |
| [close-up](sheets/close-up.png) | Its first three metres, enlarged |
| [tower-a](sheets/tower-a.png) | Tower A's P1 |
| [sizes](sheets/sizes.png), [sizes-dark](sheets/sizes-dark.png) | Bundled bars, two sizes and four sizes |
| [page-drawing](sheets/page-drawing.png) | Sheet 2 on the page Drawing, and printed |

## Where it comes from

- **The drawings** are RebarX's own. [Program.cs](builder/Program.cs) takes each pile through RebarX's reading and calculation and writes the SVG the side pane gets, 332 px wide at 1100 × 640. The page fits it with the window's own `fixed.ts`. Only CSS variables and B's spiral width differ.
- **The piles** are Tower A's P1, read from `tests/Gallery.Tests/PilesPage.cs`, and cases 11, 16 and 21. The pile of four sizes is case 11 with four bar zones, made for this study.
- **Today's colours** are `PackVariables.Of` for each pack. **The options'** are in [options.py](builder/options.py), each an Oxygen token or a named gap with its rule.
- **The band** stands in for #2898, which is still being built: `brand-default` at 18 %, over the spiral and under the bars.
- **The checks** are in [colour.py](builder/colour.py), with the source of each formula.

The project has no `mbi-ask` profile.

## Build it again

It needs the .NET SDK, Node 24, Edge, and Python with openpyxl, PyMuPDF and Playwright. From the repository's root, with a work folder outside it:

```
python -X utf8 docs/rebarx/pages/2026-12-29-drawing-colours/builder/scenes.py <work>
python -X utf8 docs/rebarx/pages/2026-12-29-drawing-colours/builder/print_check.py <work>
python -X utf8 docs/rebarx/pages/2026-12-29-drawing-colours/builder/build.py <work>
```

`grey.py` needs only the built `index.html`. `print_check.py` changes `DrawingPalettes.cs` while it runs and puts it back. `build.py` stops when the code no longer says what the page says, and when a label is cut or lies over another.
