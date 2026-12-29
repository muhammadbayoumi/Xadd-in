# Pier reinforcement: the study

The owner asked for it on 2026-12-29: «ابدأ الخطة». No product code is written here, and nothing is built until the coordinator says so. The pile cap's plan is muhammadbayoumi/Xadd-in#2977; the element names are muhammadbayoumi/Xadd-in#3048.

The page that drew the choices: `index.html`, also at https://claude.ai/artifact/NtHpuWfY4XVjkKw2JC8hjj.

## Settled before this study

- RebarX details the designer's steel and designs nothing. Findings warn and still draw, except bars that run into each other.
- Steel is typed once for each type, and each type has one sheet: the owner's answers for the pile cap. Piers of one type may differ in height.
- A pile cap takes its starters from the pier standing on it, «أ، من الـ Pier». With no pier linked they are typed in Cap starters.

## The owner's answers

All on 2026-12-29, word for word. The plan built on them: muhammadbayoumi/Xadd-in#3086.

| Question | Answer | What it means |
|---|---|---|
| Element names: singular or plural? The owner had asked «شوف التسميات تكون مفرد ولا جمع؟» | «ب · مفرد» | Singular, as agreed in muhammadbayoumi/Xadd-in#3048. Plural was recommended |
| Which pier shapes come first? | «أ · دائري ومستطيل (موصى به)» | Circular and rectangular together |
| Where do the pier's bars lap the starters? | «أ · تحت أو منسوب تكتبه (موصى به)» | At the foot when blank, or from a typed height |
| Two pier types on one cap type | «ب · لازم نوعين قاعدة» | The user makes two cap types, and RebarX warns until they do. One type was recommended |

**Names, the sources.** Revit's category list is plural, apart from mass nouns such as Structural Framing: Piers, Abutments, Bridge Decks, Columns, Walls, Floors ([Autodesk](https://help.autodesk.com/cloudhelp/2027/ENU/Inventor-Help/files/REVIT-CATEGORIES-IN-INVENTOR.htm)). Microsoft gives each table both a singular and a plural name and sets no rule for a menu ([Power Apps](https://learn.microsoft.com/en-us/power-apps/maker/data-platform/create-edit-entities-portal)). SAP's and KDE's guides were reported by a search to prefer the plural for lists; their pages did not open, so they are not relied on.

## The rules, and where each comes from

Clauses are paraphrased. RebarX's detailing reference today is ACI 318-25 only.

| Rule | ACI 318-25 (SI) | AASHTO LRFD, 9th ed. (2020) |
|---|---|---|
| Longitudinal steel | 0.01 to 0.08 of the area, 10.6.1.1 | at most 0.08, and at least 0.135 f'c / fy, 5.6.4.2; 0.01 to 0.04 in Seismic Zones 3 and 4, 5.11.4.1.1 |
| Fewest bars | 4 in ties, 6 in spirals, 10.7.3.1 | 6 in a circle, 4 in a rectangle, 5.6.4.2 |
| Spacing of ties | the least of 16 bar diameters, 48 tie diameters and the least dimension, 25.7.2.1 | the lesser of the least dimension and 12 in. (305 mm), 5.10.4.3 |
| Bars held by a tie's corner | corners and alternate bars, and none over 150 mm clear from a held bar, 25.7.2.3 | held bars at most 24 in. (610 mm) apart along the tie, 5.10.4.3 |
| First tie above the footing | within half a spacing, 10.7.6.2.1 | not read |
| Lap in a seismic column | the centre half of the height only, 18.7.4.4 | none: mechanical or welded splices, 5.11.4.1.6 |
| Closer ties at both ends, seismic | 18.7.5.1 and 18.7.5.3 | over the greatest of the column's size, a sixth of its height and 18 in., at a quarter of the least dimension or 4 in., 5.11.4.1.5 |

The two codes give different numbers for the same rule. Which of them warns belongs to muhammadbayoumi/Xadd-in#1522's "Detailing code" question, not to this study.

## This session's proposals

1. A pier's bottom level is its cap's top unless typed. Its height is worked out from the two levels.
2. Hoops are typed in three zones, Bottom, Middle and Top; the middle takes the rest of each pier's height.
3. A round pier's hoops may be separate or a spiral, as in a pile.
4. The bars rise above the pier by a typed projection, with an optional bent leg.
5. A blank lap is RebarX's own rule for the grades.
6. The sheet: an elevation, the sections, a table of the piers with their heights, and the bar schedule.
7. Mechanical splices, and obround, hollow and wall piers, come later.

## What the example gives

A Ø1500 pier with 24 H32 bars, 1.09 % of its area, on a cap 1,500 thick; 420 steel and f'c 30.

| | Pier 8,000 high | Pier 9,500 high |
|---|---|---|
| Lap at the foot: starters / bars | 3,600 / 9,000 | 3,600 / 10,500 |
| Lap in the middle: starters / bars | 6,625 / 5,975 | 7,375 / 6,725 |
| Vertical steel, either way | 1,909 kg | 2,136 kg |
| One bar with no lap | 10,675 | 12,175: longer than the 12,000 stock |
| H16 hoops | 67, 542 kg | 77, 623 kg |

- **The window pictures of the bridge (muhammadbayoumi/Xadd-in#3051) show a 1,750 lap for H32.** It was an example. RebarX's own blank lap for these grades is 1,920.
- The bar going 1,000 mm into the pier cap is an example too.

## Not verified

- AASHTO's 10th edition (2024): the copy on this computer is a scan. The 9th was read instead.
- The bends' formula is the pile cap study's, still to be checked in BS 8666 by its task 1.

## Files

- `python -X utf8 build.py` rebuilds `index.html` and checks every number on it. It uses the checker, the look and the overlap script of `../2026-12-29-pile-cap-reinforcement`.
- `pier_model.py` holds the numbers.
