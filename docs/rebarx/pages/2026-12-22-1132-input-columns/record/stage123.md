**#1132 step 3, mbi-design stages 1 to 3: the input columns for #1132's inputs, and their Settings rows (2026-12-22, main 827fd12d).**

Owner of #1132 step 3: session local_41e0477f (started by the coordinator, local_f9232469). Nothing has been asked of the owner yet, and nothing has been built. The questions go to the owner through the coordinator, as one page, after stage 5.

## Stage 1 · Intake

**What the study covers.** #1491 put #1132's inputs in the core, and nothing reads them yet (`TableDefinitionTests.cs:236`, `:243`). This study designs where the user types them:
- **Settings** gets 15 values: the CSL tubes' diameter and their run above the cut-off, the spacers' fewest per level and their level spacing, the over-casting, two tolerances, the concrete grade, the slump, the piling method, the pile tests, the steel grade, and three options (the test-pile title, the setting-out piles, the coordinate grid).
- **Pile types** gets the CSL tube count and the test-pile flag.
- **Piles** gets the platform level.

Each appears twice: as a column of an Excel table RebarX creates, and as a row or column in RebarX's window.

**Records read.** #1132 (the six candidates and the owner's answers -7888654155, the title «Keep the two (Rec.)» -7953441146), #1488 and #1491's gate (its code-quality SHOULD-1, the source of "keep each V-01 result"), #1493, #1291 (Settings by who decides, -7904100550), #310's input-table answers (-7584260191), #1304 part b (PR #1475, the latest column added the same way), and #1377's stage 1 and 2 (-7939565963, the window's value looks).

**Today, in the code.**
- The tables and their columns: `RebarXTables.cs:102-147` (headers and units), `:161-206` (Settings; a new column is "appended last, so every column before it keeps its place", `:200-205`), `:208-218` (Pile types), `:229-243` (Piles). An option is a list of the core's names in words (`:509-518`), or of names people already write (`BarShapes.Name`, #669).
- The reading: `PileInput.cs:153-225`. It builds `PilePreferences`, `PileTypeRow` and `PileRow` without #1132's arguments.
- The Settings page: `RebarXSettings.cs:55-98`, three sections by who decides, each row Column · Value · Unit · Source (`RecordSection.cs`).
- The italic values: `RebarXDerived.cs:49-82` (a type's blank Cover, Bottom cover and Pile count), `:88-91` (Settings' blank options).
- The core: `Inputs.cs:129-183` (the 18 names), `:830-899` (each number held as typed, NaN when blank, with an `...OrDefault`); `PileScheduleBuilder.cs:478-497` (V-01 on each, blocking nothing, its result thrown away); `PileTypeRow.TestPile` is a `bool` (`Inputs.cs:926`, `:968`).

**Collisions (open work on the same files).**
- **#1111** (Sheet data 5, local_6d6fcb34): `RebarXSettings.cs` (two fixed rows at the top of Design and code), `PageBodyTests.cs`, `Fixtures.cs`, `pile_model.py`, the vectors, `PileVectorTheories.cs`, `Results.cs`.
- **PR #1492** (#1447, local_c62982b0): `PileScheduleBuilder.cs`, `Issues.cs`, `ContractTests.cs`, `PileVectorTheories.cs`, `InputReadingTests.cs`, `Fixtures.cs`, the vectors.
- **#1377** (local_d96868d0): the grid's look (`TableEditor*.cs`, `TableView.cs`). The new columns take its look; no file of it changes here.
- So the study runs now, and the build starts after #1492 and #1111 merge.

## Stage 2 · The reference map

Supabase at `86c813ec`, from Oxygen's `upstream-checkout`, read on 2026-12-22. **Classes** as #1377 used them: S = Supabase; T = native, per profile §3; R = an owner ruling or a project rule; owner = a change to an approved design, which goes to the owner with pictures.

**The Excel tables** (profile §3, "Sheets Xadd-in writes": Excel draws the sheet; RebarX decides its words, order, formats and first row).

| # | Element | Reference | Class |
|---|---|---|---|
| 1 | Settings' 15 columns appended after Bottom cover, in the core's order (`Inputs.cs:129-183`); Pile types' two after its Bottom cover; Piles' Platform after Cap | `RebarXTables.cs:200-205`, `:217` (appended last); #310 answer 4 | R |
| 2 | Headers in words, no unit, the unit in the description's units sentence | #310 answer 2 (-7584260191) | R |
| 3 | The header words (table A below): nouns that name the field, in sentence case | `apps/design-system/content/docs/copywriting.mdx@86c813ec:40-47`, `:140-145`, `:231` | S |
| 4 | A new unit, "1:N", for the verticality: the cell holds N, as the core does | the owner's «±75 mm, 1:75» (#1132 -7888654155); `Inputs.cs` ("the N of 1:N") | R |
| 5 | Every new column is optional. A blank number takes its default, a blank text prints nothing, a blank option takes its choice numbered 0 | the core's `...OrDefault` (`Inputs.cs:830-899`); #278 item 11 | R |
| 6 | A new project's Settings row starts with each default written in: 50, 1000, 4, 2400, 1000, 75 and 75, the steel grade B500B, each option at choice 0; the concrete grade, slump, method and tests start blank | the owner's answers (#1132 -7888654155: "start blank … the steel grade starts as B500B"); the bottom cover's "a new project starts with 75 mm" (`RebarXTables.cs:202-205`) | R |
| 7 | The options' lists: Setting out piles is the core's names in words (Key plan piles, Project, Type), as Key plan piles' list is; Coordinate grid is the grid's name as a drawing states it (`CoordinateGrids.Name`), as Bar shape reference gives "BS 8666:2005" | #310 answer 3; #669 | R |
| 8 | The Test pile title list: the words of the two titles the owner kept | #1132 -7953441146; #669 | owner (Q1) |
| 9 | Pile types' Test pile is a Yes/No list, blank = No, as Piles' On key plan is | the owner's "a Yes/No column in Pile types" (#1132 -7888654155); `RebarXTables.cs:241` | R |
| 10 | Pile types' CSL tubes is a whole number; blank takes the rule, one tube per 300 mm of the Diameter, at least 4 and at most 8; 0 is none | the owner's «A» (#1132 -7888654155); `CslTubes.Count` | R |
| 11 | Piles' Platform is a level, m, shown to two decimals as Cut-off and Toe are | the owner's «Per pile, in Piles (Recommended)»; `RebarXTables.cs:93`, `:239-240` | R |
| 12 | The three description lines gain sentences that say what a value is and what a blank takes, in the present tense, and nothing about an output not built yet | `copywriting.mdx@86c813ec:49-62`; honesty (mbi-design review axis 5) | S |

**The window** (profile §3, WinForms; the RebarX section of the mbi.platform window).

| # | Element | Reference | Class |
|---|---|---|---|
| 13 | Settings: each new column is a row of the record, Column · Value · Unit · Source | #1022 (`RecordSection.cs`; `page-section.mdx@86c813ec:16-31`) | S |
| 14 | Each row goes in the section of who decides it (table B below): ten in Design and code, two in Detailing and fabrication, three in Drawing sheet | the owner's «By who decides (Recommended)» (#1291 -7904100550); ACI 315R-18 Parts A and B as that study cites them | owner (confirm) |
| 15 | Design and code's line names the specification: "What the engineer sets from the code, the specification and the design drawings." Today's line names the code and the design drawings, and the tolerances, tests and over-casting come from the specification | a change to approved copy (#1022 -7883720469) | owner (confirm) |
| 16 | Each new row's Source says who decides and what a blank takes ("The engineer; blank = 75 mm"), as Bottom cover's does; the Drawing sheet's options have none, as Key plan piles has none; Coordinate grid's is its EPSG code | `RebarXSettings.cs:69-71`, `:91`; `copywriting.mdx@86c813ec:49-55` | R |
| 17 | A blank option shows its choice in italics; a blank number or text shows nothing | #1022 (`RebarXDerived.cs:88-91`) | R |
| 18 | Pile types: two new columns. A blank CSL tubes shows the rule's count for the row's Diameter, as an inherited value, the way a blank Pile count shows its count; none when the Diameter is blank, not a number, or outside V-01's range | #986, #1304 (`RebarXDerived.cs:49-82`); the look is #1377's | R |
| 19 | A blank Test pile shows nothing, as a blank On key plan in Piles shows nothing; the record's italic choice is the record's alone | `RebarXDerived.cs:88-91` (Settings only) | R |
| 20 | Piles: one new column, Platform | row 11 | R |
| 21 | A value V-01 refuses is marked on its cell as RebarX's other checks are; a text no list holds also gets the platform's mark | #870 part 4 (PR #1484); #335's one finding per cell | R |

**Table A: the words.**

| Table | Core name | Header | Unit | A new project starts with | Section |
|---|---|---|---|---|---|
| Settings | CslTubeDiameter | CSL tube diameter | mm | 50 | Design and code |
| Settings | CslAboveCutOff | CSL tube projection | mm | 1000 | Design and code |
| Settings | SpacerFewest | Minimum spacers per level | – | 4 | Detailing and fabrication |
| Settings | SpacerSpacing | Maximum spacer spacing | mm | 2400 | Detailing and fabrication |
| Settings | OverCasting | Over-casting | mm | 1000 | Design and code |
| Settings | PositionTolerance | Position tolerance | mm | 75 | Design and code |
| Settings | VerticalityTolerance | Verticality tolerance | 1:N | 75 | Design and code |
| Settings | ConcreteGrade | Concrete grade | – | blank | Design and code |
| Settings | Slump | Slump | – | blank | Design and code |
| Settings | ConcreteMethod | Piling method | – | blank | Design and code |
| Settings | ConcreteTests | Pile tests | – | blank | Design and code |
| Settings | SteelGrade | Steel grade | – | B500B | Design and code |
| Settings | TestPileTitle | Test pile title | – | the first title | Drawing sheet |
| Settings | SettingOutPiles | Setting out piles | – | Key plan piles | Drawing sheet |
| Settings | CoordinateGrid | Coordinate grid | – | WGS 84 / UTM zone 38N | Drawing sheet |
| Pile types | CslTubes | CSL tubes | – | blank | – |
| Pile types | TestPile | Test pile | – | blank | – |
| Piles | Platform | Platform | m | blank | – |

"CSL tube projection" takes the word the table already uses for what runs above the cut-off ("Bar projection"). "Minimum" and "Maximum" follow "Minimum clear spacing".

**Table B: why each Settings row sits where it does.** Design and code is "what the engineer sets"; Detailing and fabrication is "what the detailer and the supplier decide" (#1291).
- Design and code: the concrete grade, slump and steel grade, and the piling method (the materials and the pile as the engineer specifies them); the over-casting and the two tolerances (the specification's figures); the pile tests and the CSL tubes' diameter and projection (the testing the engineer specifies).
- Detailing and fabrication: the two spacer values (the cage's supports, which the detailer shows).
- Drawing sheet: the test-pile title, the setting-out piles and the coordinate grid (what the sheet prints), after Key plan piles, so the plan's and the table's choices stand together.
- The placement of the method, the over-casting and the CSL projection is the session's reading; no source settles who decides them on every project.

## Stage 3 · The gaps

No row is N. Two points the code leaves open are settled by the project's own rules:

1. **A mistyped Test pile.** `PileTypeRow.TestPile` is a `bool`, so the core cannot refuse "Yse": the reading would pass No, and only the platform's own mark would show. The rule the reading follows says "an option that holds none of its choices … V-01 refuses, so a mistyped option never becomes the default" (`PileInput.cs:21-22`). So the core takes a `TestPile` option (No = 0, Yes = 1), as Piles' `OnKeyPlan` is, and V-01 refuses a value outside it, blocking nothing.
2. **Keeping each V-01 result** (#1491's code-quality SHOULD-1, fix b). The schedule keeps, for each of the ten checked Settings values, the value a calculator may take: as typed, or the default when blank, or null when V-01 refused it, as `PileSchedule.KeyPlanPiles` is null when its check fails (`PileSchedule.cs:37`). `...OrDefault` stays as it is; no calculator reads it.

3. **The italic CSL count needs V-01's diameter range** (row 18). It is the builder's private `MaxDiameter` (`PileScheduleBuilder.cs:21`, checked at `:198-199`); it moves to `PileTables`, as `MaxCageLength` did for the zone spans, so the window and the core read one range.

All three are core changes, built as their own PR before the UI's, once #1492 merges.

**Questions drafted for the owner** (recommended first; asked after stage 5, with the pictures):
- **Q1, the Test pile title list.** A: the titles' own words, with "…" for the type: "TEST PILE TYPE …" and "PILE TYPE … (TEST PILE)". B: the six-choices page's names: "“TEST PILE TYPE” in the title" and "“(TEST PILE)” after the title". C: the core's names in words, "Test pile type" and "Pile type test pile".
- **For confirmation, not as questions:** table A's words, table B's placement, rows 6, 15 and 18.

🤖 Generated with [Claude Code](https://claude.com/claude-code)

