# The user's own colours for the drawing (#2920)

The owner, 2026-12-29 (#2899): «عاوز نضيف فى SETTINGS تحديد الوان بحيث يمكن للمستخدم اختيار الالوان». In English: add a choice of colours to Settings, so that the user can choose the colours. This study draws the ways to do it. Nothing is built.

| Picture | What it shows |
|---|---|
| [options](sheets/options.png) | The three ways, on the real Settings page and on a pile with laps |
| [looks-light](sheets/looks-light.png), [looks-dark](sheets/looks-dark.png) | Today's grey and the recommended way in Clay, Mint and mbi |
| [cards](sheets/cards.png) | The recommended way's Settings page in the same six |

Each drawing is shown twice: nothing selected, then the main bars selected.

## Question 1: how does the user pick a colour?

- **A. Each part from a short list (recommended).** Three new rows under Appearance: main bars, spiral and rings. Each offers Standard, Ochre, Teal and Magenta, with a patch of the colour beside its name.
- **B. One ready set.** One new row, Grey or Coloured. All the parts change together, so the user picks a set and not a colour.
- **C. Any colour.** Three new rows with a colour picker. Nothing stops a yellow spiral that fades on the paper, or rings in the colour of what is selected.

A does what the owner asked: the user picks the colours, from ones that stay readable in every look.

## Question 2: does it reach the PDF and CAD?

- **The screen alone (recommended).** The PDF and the CAD file stay as they are, so two users send out the same sheet. They already have a palette of their own (`PrintPalette.cs`).
- **The PDF and CAD too.** The printed sheet then depends on the settings of the one who exported it.

## What the study settles

- **Light and dark:** one choice serves both. Each name has a value for light and one for dark.
- **The rule for a colour:** at least 20 from what is selected in each look and at least 35 from the other colours offered (CIEDE2000; both limits are this study's own), and the owner's contrast: 3.10:1 on paper and concrete (#623 Q2), 3.60:1 on dark concrete (#149 stage 6).
- **The three that pass:** they stand 20.7 or more from every selection and 36.5 or more from each other. Contrast is 5.5:1 or more on the paper and 3.9:1 or more on the concrete.
- **What was not taken:** red and orange stand 8 to 12 from Clay's selection, green 6 to 11 from Mint's and blue 4 to 9 from mbi's. Purple stands 16 from Magenta in dark and 18 from mbi's selection in light. An olive holds against the selections but stands 21 from Ochre. Others may pass; three are enough for three parts.
- **Laps stay blue and are not offered.** A lap is a wash with other bars over it, so another colour there makes those bars weaker (down to 1.65:1). As drawn, the wash stands 30 or more from every selection, mbi's blue included.
- **Bars over a lap:** the three colours keep 2.5:1 or more there, where today's greys fall to 1.96:1. That fault is older than this choice and stays on #1552.
- **What is selected** keeps the theme's colour, whatever the user picked. It is also drawn thicker with a halo, but bars that stand close leave no room for either, and then its colour is the only sign.
- **Colour blindness:** the colours can come within 5 of a selection and 2.4 of each other (Teal and Magenta in dark). The names in the list, the bars' marks and Standard remain for that user.
- **A Windows contrast theme** keeps Windows' colours, and Appearance already says so. The choice is kept for later.
- **Reset** under Window already restores every setting; it returns these to Standard too.
- **Words:** the row Selected zone says "Theme colour" where it said "Coloured bars", now that bars can be coloured another way.

## What the build has to cover

- `PaneView`, `ProductWindow` and `SheetSvg`: a new choice changes the colours of the drawing and of the page Drawing at once.
- The page Drawing is a white sheet in every look, so it takes the light values (`PackVariables.cs`).
- The role `bar` and its four numbered ones all follow Main bars.
- The older window and the guide sketch keep Standard.
- At 640 px high the list fits with little to spare. With the note of a contrast theme it scrolls, and the lowest list has to open in view.

## Build it again

`check.py` prints every number above but two: the olive's and the 1.65:1 come from the review. The pictures come from `mock.patch`, over `main` joined with #2932 at c33f57fd: put your paths in place of `<repo>` and `<shots>`, build the page and `tests/Gallery.Tests`, and run `Mock2920` on a hidden desktop with `MOCK2920` set to A, B and C. Then `compose.py <shots>` lays them out.

The mock writes the names of the look and the theme, and adds the colour patches, from the test. It hides the selection's own marks to show the drawing with nothing selected. The picker of C is not drawn.
