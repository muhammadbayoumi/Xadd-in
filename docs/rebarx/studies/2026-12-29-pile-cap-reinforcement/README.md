# Pile cap reinforcement: the study

The owner's request, 2026-12-29: «اريد جلسة للتخطيط لعمل تتسليح pILE CAP». No product code is written here. The plan and its 17 tasks: muhammadbayoumi/Xadd-in#2977.

The page that drew the choices: `index.html`, also at https://claude.ai/artifact/FRMa3cshXeAoupQwRGzBvM.

## The owner's answers

All on 2026-12-29, word for word. Each was the recommended choice.

| Question | Answer | What it means |
|---|---|---|
| Does RebarX detail the designer's steel, or design it from loads? | «يفرّد حديد المصمم (موصى به)» | RebarX takes the bars the designer gives. It calculates no loads and no strength |
| Which cap shapes come first? | «أ · المستطيل الأول (موصى به)» | The rectangle first. The three-pile triangle comes later in the same plan. The calculation takes any outline from the start |
| Is a cap's steel typed once for each type, or for each cap? | «أ · مرة لكل نوع (موصى به)» | A table of cap types holds the size, the thickness and the steel. Each cap names its type. A type has one sheet and one schedule, with its number of caps. Old projects still open |
| What does RebarX do when a mat bar falls on a bar standing up from a pile? | «أ · يرسم ويكتب ملاحظة (موصى به)» | It draws the spacing as typed. A note on the sheet says that the mat bar moves on site to pass the pile's bar. Count, lengths and mass do not change |
| What does the first version hold beside the mats and the side bars? | «أ · الأشاير والكراسي معاها (موصى به)» | Column starters and chairs too. Every item is optional: a blank one is not drawn |
| How is a cap's sheet laid out? | «أ · لوحة لكل نوع، مسقطين (موصى به)» | A sheet for each type: a plan of the bottom mat, a plan of the top mat, two sections and the schedule, at 1:25 |

The clash answer is an exception, for this one case, to the rule that bars running into each other stop the drawing. A cap's own bars that run into each other still stop it.

## What RebarX knows of a cap today

`RebarX_PileCaps` holds a name and a thickness. Piles name their cap and have X and Y. Settings hold the embedment (100 mm unless typed), the bar projection, the stock length and the pile's position tolerance (75 mm unless typed). Findings C-01 to C-06 check these.

Missing: the cap's plan size and turn, its covers, its bars, its starters and chairs, bent bar shapes, a cap's drawings and sheet, and its lines in the bar schedule.

## The rules, and where each comes from

**Read in the code, ACI 318-25 (SI).** RebarX's detailing reference today is this code only. Clauses are paraphrased.

| Rule | Limit | Clause |
|---|---|---|
| Pile's head inside the cap | 75 mm or more | 13.4.6.3 |
| Cap beyond the pile's edge | 100 mm or more | 13.4.6.3 |
| Effective depth of the bottom steel | 300 mm or more | 13.4.6.2 |
| Shrinkage and temperature steel, each way | 0.0018 of the gross area or more | 24.4.3.2 |
| Spacing of that steel | the lesser of 5h and 450 mm | 24.4.3.3 |
| Straight tail of a standard 90° hook, beyond the bend | 12 bar diameters | 25.3.1 |
| Steel across the joint of column and foundation | 0.005 of the column's area or more | 16.3.4.1 |

SBC 304-CR-18 gives the same depth and joint limits, but the lesser of 4h and 300 mm for the spacing. RebarX has no SBC choice in `DetailingReference`, so this is recorded and not planned.

**Read in the owner's rules.** Findings warn and still draw. No typed value changes silently. A bar's length rounds up to 25 mm where Settings round as the code says. The stock length and laps come from Settings.

**This session's own proposals.** No source settles them. The coordinator or the owner may change any of them before its task starts.

1. Bars along the cap's length are the outer layer of each mat.
2. A blank bottom cover rests the bottom mat on the pile heads: its underside is at the greater of 75 mm and the embedment. A typed cover is drawn as typed, with a warning where the mat would cut the pile's head.
3. A layer's bars are spread evenly, as few as keep the spacing at or under the typed one. Where the spacing made differs, one warning for each type says so, as Z-09 does for rings.
4. A blank leg is the standard hook. The 12 bar diameters are its straight tail beyond the bend, so the leg over its outside is 12d + r + d: about 415 mm for H25. A typed leg is made as typed.
5. Side bars are two U-bars at each level, lapped on the two shorter sides.
6. A cap's centre is the middle of its piles, so no coordinate is typed twice. Its turn is typed, 0 when blank.
7. Bar marks start with the cap type, as a pile's do: PC1-01.
8. Chairs are spaced about 1 m each way unless typed.
9. A cap type has as many caps as rows of Pile caps that name it. No count is typed.

## What the example gives

One cap of 5,100 × 5,100 × 1,500 mm over case 01's four Ø1200 piles.

| Item | Bars | Each, mm | Mass, kg |
|---|---|---|---|
| Bottom mat, H25 at 150, 450 leg | 70 | 5,775 | 1,557.7 |
| Top mat, H16 at 200, 300 leg | 52 | 5,550 | 455.5 |
| Side bars, H16 at 200, 6 levels | 12 | 10,600 | 200.8 |
| Starters, H25 | 16 | 2,700 | 166 |
| Chairs, H16, approximate | about 25 | | about 136 |

- Clash: 12 of the 70 mat bars meet 32 of the 48 pile bars, by 17 mm at most. Five of six usual spacings, 100 to 250 mm, clash in this cap. A pile may stand 75 mm out of place, which is more than the overlap.
- Typing: for 12 caps of 3 types with 5 layers, 30 rows by type against 72 by cap.
- The triangle: the same bottom mat needs 65 bars in 42 different lengths. How to group them is a question for the owner when that task starts.

## Not verified

- **BS 8666's text for shapes 11, 21 and 51 and for chairs, and its Table 2 of radii.** No copy is on this computer. The lengths above use `A + B − 0.5r − d` and `A + B + C − r − 2d`, with r of 2d to 16 mm and 3.5d from 20 mm. Task 1 checks them in the owner's copy, both editions, before any code. The chairs' length is approximate until then.
- **Radius against ACI.** 3d is ACI 318-25's least inside radius for a 16 mm bar (25.3.1, an inside diameter of 6d), and BS 8666's 2d is smaller. Task 1 records which one the schedule uses and why.
- EN 1992-1-1 was not read: the copy is a scan.
- The page was not looked at on a phone or in the light look.

## Files

- `python -X utf8 build.py` rebuilds `index.html` and checks every number on it.
- `cap_model.py` holds the numbers. The piles, their bars and the cap's thickness are case 01's. The cap's plan size and its bars are an example.
