# RateX's and StationX's marks and one-line texts

Four questions for the owner, 2 January 2027, for the shared start page (https://github.com/muhammadbayoumi/Xadd-in/issues/3248). **The owner has answered all four. Nothing of it is built yet.** `index.html` is the page for the owner, in Arabic, also at https://claude.ai/artifact/DJY1o65VtP4iJH7qeqY5fJ (private).

## The answers

| Question | The owner's answer, 2 January 2027 | What is built |
|---|---|---|
| RateX's mark | «الآلة الحاسبة» | The calculator, one form at every size |
| RateX's line | «تحليل وتسعير (موصى به)» | "Rates and prices for bills of quantities" |
| StationX's mark | «محور طريق عليه محطات» | The road's axis with its stations |
| StationX's line | Neither of the two: «هو هيكون للطريق كامل الطريق دا هيكون فيه اجزاء كبارىى اجزاء انافق اجزء بيعدى من تحت culvert لذلك لا يجب ربطه ب bridges فقط». Asked again with three lines made for that: «الطريق ومنشآته (موصى به)» | "Geometry of roads and their structures" |

The other two lines of the second question were "Road geometry with bridges, tunnels and culverts" and "Road geometry from start to end". The coordinator asked, and passed the answers on.

- **StationX is for the whole road,** with its bridges, tunnels and culverts, and not for bridges alone. The new line takes the place of `ModuleCatalog.cs`'s phrase "for bridge geometry along a road" when StationX's definition is built. The line keeps one source.
- **A simpler form for the small sizes was tried and dropped.** It kept the body, made the display one line, and had four keys in place of ten (`small` in `draw/marks.mjs`). In `small-calculator.png` the full form is on the left and the small one on the right, enlarged twice. The coordinator ruled on 2 January 2027: the full form still reads as a calculator when small, in light and dark, and the simpler one reads as a calendar. The full form is also what the owner chose, and a product's definition needs no second form.

What follows is the study as it was when the owner answered.

## The study

A mark stands in three places: the product's button in Excel, the start page, and small beside a project's name in the sidebar. Each is drawn in light and dark beside RebarX's built mark.

| Question | 1, recommended | 2 | 3 |
|---|---|---|---|
| RateX's mark | Price tag | Bill | Calculator |
| RateX's line | Rates and prices for bills of quantities | Prices for the items of a bill | Pricing, tenders and cost control |
| StationX's mark | Bridge | Road axis with its stations | Route between two points |
| StationX's line | Bridge geometry along a road | Stations, levels and coordinates of bridges | |

**What each recommendation rests on**
- RateX's three marks and the price tag as the first are its own session's study of 2 January.
- RateX's line names what its first version does by #679: the rate of an item, and the bill. The third names cost control, which #679 puts later. The choice of words is this session's own.
- StationX's line is the phrase the program has already, `ModuleCatalog.cs:189`. StationX's session proposed it. That session proposed `route` for the mark; the bridge as the first is this session's own view.

**RebarX is not asked about.** Its mark is built, and its line comes from the phrase in `ModuleCatalog.cs`: "Reinforcement shop drawings of piles".

**Before a mark is built:** tag, bill, calculator and route are drawn after Lucide's `tag`, `receipt-text`, `calculator` and `route`. Check them against Lucide's own files. The bridge and the road axis are drawn here.

**How it is drawn:** the window's pictures are its own page with the mock of `../2027-01-02-start-screen/draw/mock.patch`, 820 × 520 at 150 %, by `draw/shot.mjs` (that folder's README says how; `ONLY` takes a part of the names). The button in Excel is a drawing. `python -X utf8 build.py <folder of the shots>` writes the page. Names of projects are invented.
