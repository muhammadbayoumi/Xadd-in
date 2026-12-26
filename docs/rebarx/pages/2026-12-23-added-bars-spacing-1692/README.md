# #1692: where the number of main bars rises, the spacing RebarX measures (2026-12-23)

Where a zone has more main bars than the zone above, RebarX spreads the lower zone's bars evenly, in its spacing check (S-01) and in the section. The bars from above keep their places, so the real gaps are smaller. The page draws both on #1494's pile diameter, with 10T32 and then 14T32: 83.1 mm really, 131.8 mm as measured today, against a minimum of 100.

- **The artifact:** https://claude.ai/artifact/Fi9jMbf4DWT8XGzRZZHCne
- **The record:** #1692.
- **`index.html`** is the page as the owner saw it.

## The owner's answer

2026-12-23, word for word:

> «بالنسبة الى رسمة المسافات a الموصى به»

A: RebarX measures the real spacing, and the section draws the same arrangement.

## Section through the joint

On 2026-12-24 the owner asked to see the lap in this example as well as the ordinary sections.
This is an [exception to the ordinary cut rule in #1524](../2026-12-23-lap-section-1524/README.md).

For the 18 m example with 10H32 changing to 14H32 at 10 m, a 40d projection and a 12 m cage limit,
the joint runs from 8,800 to 10,720 mm below cut-off. The location of the added bars matters.

| Added bars start | Extra cut below cut-off | Bars in the cut | Least clearance | Each added line |
| --- | ---: | --- | ---: | --- |
| At zone top (default) | 10,360 mm | 10 pairs and 4 singles | 67.3 mm | One 8,000 mm bar |
| At lower cage start | 9,760 mm | 10 pairs and 4 singles | 67.3 mm | One 9,200 mm bar matching the ten lower bars |
| One lap above (explicit) | 9,760 mm | 14 pairs | 51.4 mm | Two pieces at the cage joint, scheduled at 2,650 and 9,200 mm |

At the default the four extra bars start at 10,000 mm. A cut at the middle of the whole joint
would miss all four. The additional section is midway through the tighter stretch, 10,000–10,720 mm.
In both examples the ordinary cuts at 5,000 and 14,000 mm have 195.4 and 83.1 mm clear.
Touch within a lapped pair does not count as the spacing between adjacent positions.

**At lower cage start** is a project setting. In this example the four added lines start at 8,800 mm,
although the design count still changes at 10,000 mm. This adds 4,800 mm of H32 per pile. The bar
marks are assigned after cutting. The setting uses the actual cage and has no dependency on mark numbers.
It only extends bars that reach the foot of a lower cage spanned by one bar of the same size. If there is
no match, or extending would leave less than a lap after a previous stop, the zone top still applies.

## Rebuild

```
python -I -X utf8 build.py --model <checkout>/tools/rebarx/pile_model.py --out index.html
```

The page was built from the model on main at 9872ad4d. The model's file does not change. Every number is checked against the model's value, and `overlap.js` runs the layout check when the page loads.
