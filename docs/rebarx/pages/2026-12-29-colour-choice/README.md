# The user's own colours for the drawing (#2920)

The owner, 2026-12-29 (#2899): «عاوز نضيف فى SETTINGS تحديد الوان بحيث يمكن للمستخدم اختيار الالوان». In English: add a choice of colours to Settings, so that the user can choose the colours. This study draws the ways to do it. Nothing is built.

| Picture | What it shows |
|---|---|
| [options](sheets/options.png) | The three ways, on the real Settings page and on a pile with laps |
| [looks](sheets/looks.png) | The recommended one in Clay, Mint and mbi, light and dark |
| [cards](sheets/cards.png) | Its Settings page in the same six |
| [mbi-laps](sheets/mbi-laps.png) | mbi's blue laps beside its blue selection, and ochre laps |

## Question 1: how does the user pick a colour?

- **A. Each part from a short list (recommended).** Four new rows under Appearance: main bars, spiral, rings and laps. Each offers Standard, Ochre, Teal and Magenta, with a patch of the colour beside its name.
- **B. One ready set.** One new row, Grey or Coloured. All the parts change together, so the user picks a set and not a colour.
- **C. Any colour.** Four new rows with a colour picker. Nothing stops a yellow spiral that fades on the paper, or laps in the colour of what is selected.

A does what the owner asked, the user picks the colours, and no pick can spoil the drawing.

## Question 2: does it reach the PDF and CAD?

- **The screen alone (recommended).** The PDF and the CAD file stay as they are, so two users send out the same sheet.
- **The PDF and CAD too.** The printed sheet then depends on the settings of the one who exported it.

## What the study settles

- **Light and dark:** one choice serves both. Each name has a value for light and one for dark.
- **Why these three colours:** what is selected is orange in Clay, green in Mint and blue in mbi. Red, orange, green, blue and purple each come near one of the three, or near the blue laps. Ochre, teal and magenta stand at least 21 from every selection and 24 from the blue lap (CIEDE2000), and at least 37 from each other.
- **Contrast:** at least 5.5:1 on the paper and 3.9:1 on the concrete, over the owner's 3.10:1 (#623 Q2), and 3.60:1 on dark concrete (#149 stage 6).
- **Colour blindness:** some pairs come close, 5 at the least. What is selected is also drawn thicker with a halo, so colour is not its only sign.
- **mbi's laps:** today's lap blue stands 2 from mbi's selection in light. Standard laps in mbi are ochre.
- **What stays:** what is selected is in the theme's colour. A Windows contrast theme keeps Windows' colours, and Appearance already says so. Reset returns every part to Standard.
- **The white sheet of the page Drawing** takes the light values in every look, as it does since #2945.

## Known, and not part of this choice

Lines over a lap are weaker than on concrete: today's grey spiral is 1.97:1 there in light, and the new colours 2.3:1 at the least. The lap's fill is the cause (#1552). That is best mended with this build.

## Build it again

`check.py` prints every number above. The pictures come from `mock.patch`, over `main` joined with #2932 at c33f57fd: put your paths in place of `<repo>` and `<shots>`, build the page and `tests/Gallery.Tests`, and run `Mock2920` on a hidden desktop with `MOCK2920` set to A, B and C. Then `compose.py <shots>` lays them out.

The mock writes the names of the look and the theme, and adds the colour patches, from the test. In the real page they are part of the list.
