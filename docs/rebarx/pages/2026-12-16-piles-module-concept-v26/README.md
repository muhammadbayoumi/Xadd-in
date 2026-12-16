# RebarX concept page, v26 (2026-12-16)

The owner's concept page for RebarX is the artifact "Piles module concept"
(https://claude.ai/artifact/9mKjkWyxTwosBxpHWAMGBL, slug `46f961dd-e409-4de5-80fc-ca4c72741fc3`, version
`1797440914-103d`). Its plan is #310;
the gaps between it and the code are on #508.

v26 is v25 brought to two answers of 2026-12-16:
- **P-07 compares pile lengths** (#592, the owner's «طول الخازوق (مُوصى به)», issuecomment-7769602871). The Issues tab's
  split row now reads P-07 from Issues.cs: a type whose piles are not all one length (cut-off − toe) is reported, each
  length with its piles, shortest first, and the split offers one type per length (P2a · P2b). The old «toe levels
  differ» text is gone. The checks page's split card is built the same way.
- **The Drawing sheet as #610 settled it** (steps 2 and 3, issuecomment-7771150293 and issuecomment-7778750994): the
  elevation NTS with its chain on the left in ticks, call-outs on the right with leaders, CUT-OFF and TOE only, a mark
  per bar; the sections at 1:20, one at each change, each with its own call-outs, the spiral drawn, and D and cover
  dimensioned. The sheet's scale reads «NTS, 1:20».

The builder asserts each of these in the page, and reads P-07's text from Issues.cs.

v25 is v24 with #600 fixed: a review pin opens the side pane's tab its item names (Issues, Help, Details). The pin set
the page and the tab and then rendered, but the layer's render resets the tab to Drawing whenever the page changes
(`if(page!==last){last=page;F={};tab='drawing'}`). It now renders the page first, then sets the tab and renders again,
and the builder asserts it.

v24 is v23 brought to the code on main after R3 (#563, #586), from the review on #508 (issuecomment-7765387371), and the
owner's answer of 2026-12-16 on the Drawing page, «المرحلة 2 (مُوصى به)» (#508 issuecomment-7766973941):
- **The sheet RebarX BBS** follows RebarXBbs.cs (#591): the stamp, the summary, the schedule, the masses.
- **The BBS** has BbsSchedule.cs's columns in their order (Member first, Mass, C to two places), then the two mass tables
  `RebarX_MassBySize` and `RebarX_MassByType`, and the summary lines of BbsSummary.cs. A type an Error stops is left out
  whole, as the code does. The builder reads every name and format from the code.
- **The Issues tab** adds P-05 and P-06 as the code raises them for the page's example, and the rule catalogue now has
  V-05. The toe-level split has no rule in the core yet: #592.
- **The Excel strips** name the code's headers, with Type in the zone tables, and their sheet and table.
- **Units and formats:** the zone help in mm (#553), and coordinates to three decimals (`0.000`).
- **Drawing and Export DXF** are marked Later (phase 2).
- The stale note on #569 is gone (#570 built it), and Z-02's × follows the code: rings may have no zone.


v23 is v22 with the owner's answer of 2026-12-16, «Rename to RebarX_Settings»: the Excel table follows the page's
name. It replaces #310 issuecomment-7747825971. The code still writes `RebarX_Preferences` until #569 is built.

v22 is v21 with the owner's request of 2026-12-16. Preferences is named Settings and is the list's last item, under
neither Input nor Output. Its tables are split in three, as the owner proposed:
- **From the code:** the project's reference, the bar mass, the 300 mm least lap (fixed, K-03), the least clear spacing,
  how the check counts it at a lap, and the spiral's end turns.
- **Bars:** the stock length and the three laps, and how bars are cut and placed.
- **Project specs:** the cover and the head and toe values.
The Excel table stays `RebarX_Preferences`, as the code names it after R1b.

v21 is v20 with the «window only» tag fixed. Its class was `win`, the window's own class, so the tag took the window's
grid and its 600 px height, as the owner's screenshot shows. It is `xtw` now.

v20 is v19 with the owner's answer of 2026-12-16 on the missing Drawing page: «الوضع الحالى يبقى كما هو ويضاف له
الاختيار الموصى A».
- **Drawing under Output:** Expand and its Sheet tab stay, and Drawing comes back under Output as the sheet Export DXF
  writes. Each part is drawn: elevation and sections, bar schedule, bar shapes, notes, title block. The sheet stacks
  into one column when the middle is narrow.
- **The side pane, from the owner's screenshots:** the descriptions list's first column took 1,091 px and left the text
  none. It now has a limit, and the text takes the rest. The sketches no longer grow with the pane's width.
- **Lengths v19 missed, now in mm:** the ring spacing in the zone strip and the drawings, the cage length in the type
  sketch, and the «Cage» heading in the Excel strip.

v19 is v18 with the owner's answer on #553 (2026-12-16), «mm, as the code». Every typed length is shown in millimetres,
as `RebarXTables.cs` gives it: the cage length, the stock bar length, each zone's Length and its depth range, and the
ring spacing. Levels and coordinates stay in metres. v1 already kept lengths in mm and only converted them for display,
so v19 changes what is shown and how a typed value is read, not the model. The builder asserts each unit against the
code.

v18 is v17 with the owner's answer of 2026-12-16 on where the head and toe values live: «حسب ما تعتمد عليه (موصى به)».
Each value is typed once, in the table where it varies:
- **Preferences:** embedment into the cap, clear space below its top, and toe setback. A type may override them, as it
  overrides the cover.
- **Pile types:** Ld, the critical section a, and the projection P. v9 had put a in Preferences and drawn P as = Ld.
- **Piles:** the cap top, for each pile, beside Cut-off and Toe.
- **Derived, in the window only:** the cap soffit (Cut-off − embedment) and the cap depth (cap top − soffit).
The Cage page's head and toe table now says where each value is typed, and the right pane draws them together. This
changes #344's «احفظ تفصيل الرأس والطرف كأعمدة في PileTypes». The builder now checks against main after R1b (#512):
the zone tables' No. and Length, and the new description lines.

v17 is v16 with the owner's answer on #306 (issuecomment-7749688133), given as a screenshot of Claude's own window:
«كما فى الصورة المرفقة screenshoot من claude». The move button that v1 drew disabled in the side pane's tab row, beside
the pane toggle (D1.4), now works and opens «Move to»: four positions (the current one raised), Expand (Ctrl+Shift+\)
and Move to new window (G6.1 to G6.3). Expand behaves as v15's «⤢ Widen» did, which leaves the pane's title. The four
positions and a new window are drawn only; their scope goes to the owner before W-S6 part 4 builds them.

v16 is v15 with the owner's seven notes of 2026-12-16 on v15, and their two answers that day:

1. **New pile type** sits above the Pile types table, as Add pile sits above Piles.
2. **Recognize** leaves the pages: «First open and ⋯ More only (Recommended)». It stays on the first-open screen and
   as «Recognize again» in ⋯ More. **Calculate** moves to the status bar: «In the status bar». It shows
   «inputs changed» until it writes the RebarX BBS sheet.
3. and 5. **The head and toe sketch** leaves the middle. The right pane's Drawing, on Pile types and Cage, draws every
   column of RebarX_PileTypes with its value: the diameter, the cover, the cage length and the seven head and toe columns
   (#344), with the cut-off and toe from Piles and the two derived cap levels.
4. **Removing a row** works the same way in every table: the same × at the end of each row, in Pile types, Piles and the
   zone tables. It is disabled where a rule forbids it, such as a bar type's last zone (Z-02) or the last type.
6. **Each check is a row** with what it checks, the value against the limit, the result, what a failure does and its
   source. The Issues tab names each issue's rule id; the rule texts and sources are read from
   `modules/rebarx/mbi.rebarx.core/Issues.cs` at build time.
7. **Help on Cage** takes the right pane's whole width.

## Rebuild

    python -I docs/rebarx/pages/2026-12-16-piles-module-concept-v26/build.py . docs/rebarx/pages/2026-12-16-piles-module-concept-v26

## Adding a version

Never edit a published version file. A later version goes in a new dated folder with its own builder. That builder
copies every earlier version file unchanged and adds a row at the top of `VERSIONS` in the switcher.
