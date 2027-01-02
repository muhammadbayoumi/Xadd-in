# Release notes

The release workflow reads the **topmost `##` section** of this file and copies it, verbatim, into the
`notes` field of `version.json`. That text is shown to end users in the update prompt — so write it for
them, not for developers. No commit hashes, no file paths, no internal names.

Keep the newest release at the top. If the top section is empty, the workflow keeps whatever notes were
previously published rather than shipping a blank prompt.

**Every PR that changes what users see adds its line under `## Unreleased`** (rule R3, #358), and adds
that heading at the top if it is not there. The release session renames it to the version when the owner
asks for a release. A release fails when its top heading is not its version. The steps are in
`docs/RELEASE-AUTOMATION.md`, "Cut a release".

---

## Unreleased

- In RebarX, export one pile type or all pile types from Drawing. The folder includes an A1 drawing PDF, an A4 bar schedule PDF, an Excel workbook of bar schedules, and DWG and DXF files. To save separate PDFs, open **Settings** and set **PDF files** to **One file for each sheet**.
- RebarX CAD drawings now hold the reinforcement at true size, with a layout for each sheet and viewports at its scales. Each pile type gets its own drawing, and the drawings share one frame file as an xref, so keep that file beside them. In **Settings** under **Exported files**, you can choose one drawing for the project, or the frame inside each drawing. DXF files always hold their frame.
- RebarX has a Title block page for the parties, revisions and references that the sheets print.
- You can paste a block copied from Excel with its heading row. The headings are left out.

## 1.0.1.91

- After this upgrade, eligible optional updates can install quietly while you work. Once Update Ready appears, save your work and reopen Excel when convenient. A change of publisher still needs your approval.
- You can retry an interrupted required update from the same pane. Updates leave your open workbooks and other Excel sessions alone.
- RebarX and StationX now ask you to show hidden rows before pasting or filling across them. If you edited a filtered table in an earlier version, check that the values reached the intended rows.
- RebarX gives you more control over cage and lap sections, reinforcement colours and drawing details. New A4 bar schedules fit their columns together on the printed page.
- New project sheets start with column A on the left. The add-in window remembers its size, and messages open over the window you are using.

## Detailed changes for 1.0.1.91

- If an update is withdrawn, you can still install a replacement even if you skipped a version. The add-in protects updates already loaded in another Excel session and retries cleanup when busy files become available.
- After a failed check, you can review a different update before installing it. If an update becomes optional, you can use the ribbon again.
- Updates now leave your workbooks and other Excel sessions open. Save your work and reopen Excel when you are ready. If a required update is interrupted, you can retry it from the same pane.
- If a background update uses a new signing certificate or the add-in cannot verify the current installation, you can review the certificate and update manually.
- Some optional updates now download while you work and take effect the next time you open Excel. You can keep working without closing your workbooks.
- RebarX draws a section in every cage by default. Choose **Same steel once** in **Cage sections** to draw one section for all the cages with the same steel. **Lap sections** are off by default. Choose **Where needed** for short spacing or a changed bar count, or **Every lap** for every cage joint. Spacing warnings stay on.
- RebarX sheets now draw each cage's spiral and ring as they are bent: the real turns, pitch and lap, with the centreline diameter, the rise and the turns in one stock bar beside them. Sections name the main bars, the spiral and the ring in words, at the bars' real thickness.
- The update is about 30% smaller to download. The license works as before.
- Numbers of 1,000 and more now have a separator between the thousands, 10,000 in place of 10000, in the add-in window's tables, results and side pane, and in the Excel sheets of new tables and results. A copy still gives plain numbers. Coordinates, levels, marks and printed sheets stay as they were.
- When rows of a RebarX or StationX table are hidden in Excel, by a filter or by hand, a paste, a fill or another change over them in the add-in's window is now refused, and tells you to clear the filter or show the rows. The same goes for deleting rows, or adding one above the end, under a filter. Before, values could go into other rows without a word: check the rows that you changed that way under a filter.
- RebarX and StationX no longer put pasted or filled values into the wrong rows while a filter is on in Excel. The change is refused, and a message says which sheet's filters to clear. If you pasted or filled several rows under a filter before, check those rows.
- RebarX now prints new A4 bar schedules in Excel at 90%, to keep all their columns together. Before, the last two, weight and revision, could come out on a page of their own. A schedule that is already in a workbook and set to 100% is changed to 90% the next time you calculate, where Excel permits. Any other print size of yours stays.
- In a workbook made by an earlier version, a value or a unit that came with a later version can now be typed: its column is added as the table's last one, the first time you use it. Before, the edit was refused, or you had to add the column in Excel yourself.
- New project sheets start with column A on the left, including input tables, results and print sheets.
- In RebarX, an empty Piles table now says that you may leave it empty: the schedule then uses the count typed for each pile type.
- RebarX: the new Legal owner column of the Settings table chooses which party the title block names as the drawing's legal owner. Left blank, it is the contractor.
- Settings, under Appearance, now lets you choose the colour of the main bars, the spiral and the rings in the drawing: Standard, Ochre, Teal or Magenta. It is for the screen alone: PDF and CAD files keep theirs.
- On the screen, RebarX now draws the bars in grey. Printed and exported drawings do not change.
- On the screen, a lap is now grey in every look, so the bars and the spiral over it stand out. Printed and exported drawings do not change.
- Settings, under Appearance, has a third look: mbi, from white to black. Clay stays the default, and the look you chose stays.
- In RebarX, the pile head detail now shows the lap above the cut-off when the projection exceeds one stock bar and gives the full projection even when only part fits.
- On RebarX's sheets, a note now says how the laps of bundled main bars stand: where they are level, and how far apart they are elsewhere.
- In RebarX tables, a paste now warns you when Excel offers the full numbers but only the displayed values can be read. If the copied text cannot be read, you are asked to try again.
- On RebarX sheets, where some main bars stop higher than others, the elevation now draws each bar where the sections show it. At a cage joint the sections keep the bars of each cage side by side.
- RebarX now numbers sheets from 1 through the whole project, across all pile types.
- In RebarX, Checks on Pile types updates faster after an edit when many piles share names.
- RebarX export warnings now tell you which pile types have no spiral and ring details on sheet 2, why they do not fit and where to find the bar dimensions.
- On RebarX sheet 2, a section letter now stands clear of the line under the pile cap. Before, the line could run through the letter.
- In RebarX's tables, a paste from Excel keeps every decimal, and one copied value fills all the cells you selected. Ctrl+D copies the first row's values down. A paste that is refused now says why and what to do.
- On RebarX's sheet 2, a ring callout now gives the spacing the rings are drawn at, and the last gap where it is shorter, such as @2000, LAST 925.
- With a short Maximum lifted cage length, a lower cage's main bars could reach above the top of the cage before it. RebarX now joins the two cages, with no spiral lap between them. Where full bars start from the bottom, the top cage's length now also counts bars that project higher than the first ones.
- RebarX names the cage on each spiral and ring detail and prints the scale with every section and detail title. Ring counts show each cage’s share of the pile total. Spirals keep their scheduled diameter, pitch and turns, with a small gap at the lap. Every turn is drawn at the section scale. Matching cages can share a drawing with separate counts when space is tight.
- RebarX: the sheets have a new title block, with the fields of ISO 7200. It adds the legal owner (the contractor in Parties), the document type, the sheet size, the units, and the revision beside the drawing number.
- RebarX now checks each pile's cage against ACI 318-25: the number of main bars, their steel and how far down they go, the spiral's size, pitch, lap and end turns, and the cover. Each is a warning that names the clause, says why, and which cell to correct. No bar or drawing changes. Settings names the code, Detailing reference; ACI 318-25 is the one RebarX has so far.
- On RebarX's sheets, where the piles of a type have different cut-offs, each level is now given from the highest pile to the lowest. Before, only depths were given. A new Settings choice, Levels where cut-offs differ, offers two other ways.
- On RebarX's sheets, the elevation now writes each reinforcement zone's steel and length together, in one line beside the dimension line. A new Settings choice, Zone lengths, can put them in a break of the line instead.
- In RebarX Settings, the bottom scroll bar now appears only when the columns need more room, even after you narrow or restore the window.
- In RebarX, a warning about bars that are too close at a lap in the pile cap now says how far above the cut-off the lap is, instead of a level below zero. A warning about a lap that is too long now names the bar size, and a sheet without main bars or a spiral no longer has a note about their cover.
- Messages now open over the add-in window you are using. Before, they were always centred on Excel, also when Excel was minimized or on another monitor.
- In RebarX, text or an Excel error in a Settings cell that needs a number, such as a lap or the embedment, now says what RebarX used in its place and why. Before, it said only that the cell was wrong.
- The window no longer opens maximized after you closed it at its normal size. This happened when you had maximized it, minimized it, brought it back and then restored it down.
- In RebarX, a long pile whose number of main bars changes many times now gets its sheet 2. Before, the sheet was refused because the pile toe detail had no room beside the pile head detail; it now stands under it, at the same scale.
- In RebarX, renaming a pile type on Pile types also renames it in its zones and piles. Ctrl+Z takes the whole change back.
- On RebarX's sheets, where the bar names beside a section covered the bars they point to, they now stand further out as far as the sheet has room. The section keeps its scale.
- In RebarX, more wide piles with many sections now get their sections sheet. Before, the sheet was refused as too wide, or printed without a spiral or ring detail, because it kept room for details beside sections that have none.
- In RebarX, a wide pile with many sections can now have its sections drawn at 1:30 or 1:40. Before, the sheet was refused where they did not fit at 1:25. Where a section has many bar names close together, their lines now bend so that no name covers another.
- In RebarX, an Arabic note with ≥ or ≤ now prints the sign facing the right way on the sheet. Before, an Arabic note that asked for a cover of at least 75 mm printed as if it said at most 75 mm.
- In RebarX, Export PDF also saves the bar schedule of the pile type on A4, in the form of BS 8666, beside its sheets.
- In RebarX, where a cage is slightly longer than a whole number of ring spacings, the extra ring close to the last one is gone. The rings keep the spacing you entered, and the little that is left is shared by the two ends of the cage. With two or more ring zones it stays at the bottom. A warning gives the room that is left and the cells to correct. The elevation now gives the level of the first ring where it is not level with the first turn of the spiral.
- RebarX now warns whenever a spiral's pitch is rounded, a short spiral zone is left out, or the last ring and turn stop above the pile's toe.
- RebarX's drawings write the same spiral pitch everywhere: the one that is made.
- The window now opens at the size you left it on a second screen that uses another scaling. Before, it could open there at the wrong size, and change again each time you closed and opened it.
- RebarX: each sheet has a legend above its notes, which explains the symbols and abbreviations on that sheet. The line under its title says DIAMETER in full.
- RebarX now keeps bundled main bars inside the cage in the elevation on sheet 2, the Drawing page and the side pane, even where several bundles meet.
- In RebarX, a cell no longer keeps saying "Waiting for Excel" when you typed over a paste that was still waiting.
- RebarX now fits crowded callouts on sheet 2, makes more room for the pile head and toe details and warns you if the main bars leave too little room for them.
- In a Windows contrast theme, Delete in the window's menus can now be read while the pointer is on it.
- In RebarX, when fewer main bars continue down a pile, the sections spread the continuing bars around the cage and keep them in their original positions. The spacing check uses the same positions, including at laps.
- In RebarX, the new Raise lap by column of Longitudinal zones raises the lap where the bar size changes, so the bars above can be cut as whole stock bars. The warning about a short last bar gives the number to enter.
- On RebarX sheets, a section's spiral and ring details now stand beside it on one line, where the sheet has the width.
- In RebarX's tables, a number with a comma in the wrong place is now refused. Before, 512343,80 was stored as 51234380 without a warning when Windows' decimal sign is a point.
- In RebarX's lists, such as a bar's size, you can open and close the list while typing and go on: 1, then 2, is 12 again, not 2. After the arrow keys, Enter takes the item the list shows.
- In RebarX, K-02 now warns of a ring longer than the stock bar only for zones with rings in the schedule.
- RebarX staggers the laps of bundled bars only where they need it, so some long cages take less steel.
- In RebarX, a cutting notice for a bar that ends where two cages meet now points to the zone of that joint. Before, it could point to a zone further down.
- In RebarX, renaming the pile type you are on no longer moves Cage to another type, where the next zone you added would have gone.
- In RebarX's tables, an edit or a delete that waits while Excel is busy now stays with its own row when you insert, delete or sort rows in the sheet. Before, on a row with no name, or with a name used twice, it could go to another row.
- In RebarX's tables, a cell you edit now opens with its whole number, such as 512340.12345 where the table shows 512340.123. Before, changing one digit cut the number to the decimals shown, without a warning.
- In RebarX, Add pile now starts with the last pile's values. Type its name and change what differs.
- In RebarX, the Bar projection warning now shows the text you entered, such as 40d, and explains why it gives 0 mm. Only an empty cell uses the development length.
- In RebarX's tables, the cursor stays in its place when the row it is on is cleared, renamed or deleted in Excel. Before, it jumped to the top of the table.
- RebarX Settings has a new option, Spiral into the pile cap: the spiral and the rings go on round the bars in the cap, as bars of their own in the schedule and on the sheets. You can give their height, or leave it blank to stop 75 mm below the bars' ends.
- In RebarX's tables, whole rows you copy now paste into the right columns in Excel, with full numbers. Before, they started with an empty cell and held an ×.

- In RebarX, undoing a deleted row now brings its values back as they were. Before, text such as 1-01 could come back as a date and an error such as #N/A as a long negative number. A cell could also come back empty in a table where two column names differ only by spaces or capital letters.
- RebarX tables now use Excel's decimal and thousands separators when you type or paste numbers, even when you turn off “Use system separators”.
- In RebarX, when Piles holds piles but none of a pile type, the Issues tab now says the type is counted from its typed Pile count, and gives the number. The counts, the masses and the drawings stay the same.
- Add pile type now copies the last type's zones as well.
- In RebarX's Drawing tab, the elevation's name and its note now stand above the drawing. A long pile name wraps onto more lines, and section letters and levels that are close together move clear of each other and of the bar labels.
- On RebarX's sheets, the frame's centring marks no longer run through the words of a detail or a section.
- RebarX Settings now lets you choose how the spirals meet at a cage joint. Choose a lap, closing turns, or both. Existing projects keep the lap by default. The pile's end turns remain a separate choice.
- RebarX sheet 2 shows closing turns on both spirals at a cage joint when the schedule calls for them. The drawing spreads the turns for clarity and keeps their location at the joint even with a lap.
- RebarX now draws piles up to 3000 mm in diameter with up to six sections: where the sections do not fit at 1:20, they and their details are drawn at 1:25. A long pile whose number of main bars changes five times can still have no sheet 2. Where a detail does not fit, the sheet is still drawn and the warnings page names what is left out and why. Some piles whose sheet 2 had no spiral and ring details now have them, in one column beside the sections.
- RebarX draws the pile head and toe at the same scale on sheet 2, so you can compare their dimensions directly.
- RebarX runs the larger main bars through a zone of smaller bars that is shorter than a lap, and warns you. Main bars that run on through a short zone of fewer bars are now a warning too, so both are counted and go with the exported drawings.
- RebarX DWG and DXF exports keep the spiral and ring titles, bar lengths and dimensions that could disappear at a detail's edge.
- CAD exports now set text spacing and the default table style so AutoCAD can open the drawings without repairing these settings.
- In the RebarX Settings sheet, you can now type the fixed part of the drawing number, document type, drawing title and scale. RebarX adds the pile type's mark to the title.
- In RebarX, the elevation and the head and toe details on sheet 2 now draw the spiral's 1.5 extra turns at the top and the bottom of the cage, lying flat, and name them. A new note says that these turns touch each other and are drawn apart for clarity. Each spiral's own detail now says them too, and shows one splice with the length of its lap. With no extra turns in Settings, none are drawn.
- RebarX uses the free space on sheet 2 to enlarge the pile head detail and draws a break in a deep cap where needed. If a head or toe detail still needs a smaller scale than the elevation, the sheet prints and the warnings page gives both scales.
- RebarX's Settings now have a Maximum lifted cage length: the longest cage the crane lifts. Leave it blank and RebarX takes the stock length.
- RebarX no longer uses a lap that leaves less than 300 mm of a stock bar: it takes the lap of a blank cell and says so.
- RebarX shows zone spans and the Cage pile type with Excel's decimal sign and keeps copied numbers correct when you change separators.
- In RebarX, a pile longer than one stock bar is now made in cages. Each cage has its own spiral, the upper one lapping the lower at the joint, so a long pile's schedule has separate spiral bars for each cage and a little more spiral steel. RebarX splits the pile at laps that are already there and says so in the Issues tab, with each cage's length. Bars added part way down no longer cross a joint between two cages. In a pile with bars in pairs or threes, the bars of a bundle lap level where two cages meet, so that each cage can be made alone, and stay staggered inside a cage. RebarX warns where that happens, and where a change of spiral size stands so close to a joint that its lap would pass it.
- In RebarX, main bars that project further than their pile cap has room for now get a warning. It gives the room, the most that fits if the designer confirms the anchorage, and the thickness the cap would need. The bars are still listed and drawn as you typed them. A blank Bar projection keeps its own line.
- In RebarX, a ring zone that ends up with no ring of its own now gets a warning that says why: the zone above has the ring at its top and the next one is past its end, or it ends before the first ring's level. The rings themselves do not change.
- In RebarX, Settings has a new choice, Full stock bars: From top or From bottom. It says at which end of the pile the full stock bars start; the other end takes the shorter bar. The cages' joints, the laps and each cage's spiral move with it. From top is the default, so nothing changes until you choose. In a workbook you already have, RebarX warns that the column is missing and uses From top.
- In RebarX, the last ring and the last spiral turn now stand at least 75 mm above the pile's toe, as the first stand 75 mm below its head. Only a cage that ends closer than that to the toe changes: its spiral is a little shorter and its last ring a little higher, the main bars still go to its end, and the Issues tab says so. With a Bottom cover of 75 mm or more, nothing changes.
- In RebarX, where bundled main bars run on through a short stretch of single bars, a cage joint near it now stands where the bundles need it. Before, it could leave an extra short bar that was nearly all lap. The bars were safe, and few piles change.
- In RebarX, Z-02 now tells you when the clearance above the toe leaves no room for a spiral or a ring, even with the first level at the head.
- RebarX no longer runs without end on some piles with very short stock bars, bundles of three and blank laps. It says that the lap is too long for the stock bar, and leaves the main bars out.
- RebarX adjusts bundled bar cuts when the number of bars changes. If the final lap starts are still too close, a warning shows the measured and required spacing. The bars remain in the schedule and drawing.
- In RebarX, when Excel is busy, Undo and Redo of several deleted rows now leave the table as it was. Before, the other rows kept their new numbers, and nothing could be undone or redone any more.

- RebarX can resize BBS tables during Calculate even when a row change cuts through an array formula. It clears the whole blocking formula on the BBS sheet.
- RebarX can calculate again after Excel expands the empty mass by pile type table when you type just below it.
- RebarX now keeps a typed main bar lap that fits the stock bar, even beside bundles of three where another bar size needs a replacement lap.
- Add zone starts with the last zone's values.
- RebarX measures clear spacing between the facing bars of evenly spaced bundles and lap groups. Warnings show extra decimal places when rounding would hide a shortfall.
- On RebarX sheet 2, where two cages' spirals use the same bar, each cage now gives the number of its own, such as (04) · 35 H12 @150.
- In RebarX Settings, choose **At lower cage start** under **Added bars start** to extend added bars to match a lower cage bar of the same size. Where there is no matching cage, the bars start at the zone top. The default remains **At zone top**.
- When a pile gains single bars, RebarX keeps the existing bars in place and fits new ones into the gaps. Sections and spacing warnings use the same positions. With **Minimum clear spacing** at 100 mm, entering **Maximum aggregate size** up to 20 mm allows 80 mm along laps. Leave it blank to keep 100 mm throughout.
- RebarX keeps ordinary cross-sections clear of laps where possible. Enabling **Show lap sections** in Settings adds a section marked **AT LAP** at the tightest gap if the lap fails the spacing check or the number of bar positions changes within it. Turning it off leaves quantities and spacing warnings unchanged.
- RebarX sheet 2 now gives each zone's length beside the pile, one chain for the spiral, one for the main bars and one for the rings, and puts the levels in one column.
- In RebarX, long pile names now take up to 30% of the table. Select a row to see the full name below it. Right-click a column header or row to unpin or pin the name. Refreshing a narrow table keeps the other columns accessible.
- RebarX now calculates the tension development length of straight bars above pile cut-off when **Bar projection** is blank, including in existing workbooks. Check the material grades in the notice and verify the cover and bar spacing in the cap. Enter 0 for no projection. Existing lengths in d or mm still take precedence.
- When the notes and the reference documents are too long for the space beside a pile's drawings, RebarX now draws the sheets anyway and puts the whole lists on one more sheet. Before, that pile type had no sheets.
- RebarX starts added main bars at the zone top in new projects and blank settings. Existing “One lap above” selections are kept. When same-size bars would stop and return less than one lap apart, they continue through the zone. A notice shows the entered and actual counts.
- In RebarX, returning to Cage after adding the first pile type now shows the three zone tables and their Add zone buttons.
- In the RebarX window, the buttons on the pages now follow the theme you chose, and change under the pointer, when pressed and when you reach them with the keyboard. A table with no rows shows its * row at once, so you can type the first one straight away, and it has one Add button instead of two. A wrong value now shows one warning sign, on its own cell, not a second one at the start of the row.
- In RebarX tables, scrolling over a closed list now scrolls the table and keeps the cell's value, even after you close the list with Escape.
- In RebarX Settings, enter a number for **Bar projection** and choose **d** (bar diameters) or **mm** (fixed length) beside it. The projection starts at the pile cut-off and excludes the pile embedment. A warning explains when text in the worksheet gives zero projection. Earlier workbooks keep **d**. Add the **Bar projection unit** column to the **RebarX_Settings** table to enable the choice.
- In RebarX, when a main bar lap is too long for the stock bar, the warning now gives the laps used for every affected bar size, beside bundles of three and away from them.
- In RebarX Settings, Tab and Shift+Tab move between editable values and units. Open a list such as Bar shape reference with F4, Alt+Down or its arrow.
- In RebarX, when a typed lap is too long for the stock bar, the lap used in its place is now 20 % longer beside bundles of three even when the bundles keep their typed lap. The warning gives both lengths.
- RebarX keeps the main bar, spiral and ring lengths you enter when they differ from the cage length. A warning shows the difference and flags steel past the pile toe. Changes in bundle size or layout also give a warning and keep the bars in the schedule and drawing.

- RebarX's Settings now have a Steel grade and a Concrete grade. A lap you leave blank follows both, and the Source beside it says which lap that is. A new project starts with B500B, so its blank laps are longer than before: an H25 laps 2,025 mm, not 1,500.
- In RebarX, sheet 2 now draws the pile's toe as a detail beside the pile's head: the last part of the cage with its bars, the cover at the bottom and at the side, the spiral's pitch, and the levels of the cage's bottom and the toe. A dashed box on the elevation shows where it is.
- In RebarX, the elevation on sheet 2 now shows the concrete under the cage, so no bar lies on the pile's toe. It gives the toe's level and the bottom cover, and a pile that goes 500 mm or more below its cage is drawn with a break line, its levels and the length without steel.
- In RebarX, the elevation on sheet 2 now shows the pile's diameter over its top (or under its foot, where a line would cross it), and the cover to the spiral near its foot.
- If a row moves while Excel is busy, typing a new value in the same cell now saves the latest value instead of keeping the earlier one and refusing the new one.
- On RebarX sheets, the text of the side column (notes, revisions, references, parties, key plan) is larger and easier to read in print, and a long description or name shrinks to stay in its place.
- On RebarX sheet 2, the name of a ring now points to a ring near it. Before, its line could run far down the main bars and look like one of them.
- In RebarX, a warning no longer stops a pile type. The drawings and the bar schedule are made with what can be used, and the Issues tab says which value was replaced or which bars were left out, why, and which cell to correct. Drawings stop where bars run into each other, or where the pile's Diameter, Cover or Cage length can't be used or drawn. A cage shorter than its pile is wide now gets a warning, as its length was likely typed in metres. A pile type with no zones yet is no longer an error.
- In RebarX's Settings, a long project title or long notes now wrap on more lines. Before, one long text pushed the numbers of every section out of view. You can also paste notes from Excel or a letter into Project notes, and each line stays on its own line.
- In RebarX, each section on sheets 2 and 3 now shows the pile's diameter over it and the cover to the spiral on its left.
- In RebarX, the centring mark at the foot of sheet 3 no longer stands in the words under a ring, where it could be read as a 1.
- In RebarX, each section on sheets 2 and 3 now has its title and scale under it, such as SECTION A–A and 1:10, so you can tell which cut in the elevation it shows. The PDF, DWG and DXF all have them.
- In RebarX, Calculate now works again and again in the same workbook. Before, the first Calculate damaged the last table of the RebarX BBS sheet, Mass by pile type, and every later one ended in "RebarX couldn't write the results". In a workbook where that already happened, delete the RebarX BBS sheet once, then press Calculate; a formula elsewhere that points into the deleted sheet turns to #REF! and has to be linked again. The totals under the two mass tables are now numbers, so a formula in your workbook can use them; before, Excel held them as text and SUM read them as 0. Those formulas, and notes you type right under the tables, stay with them as the tables grow and shrink; a link to a total turns to #REF! only when a Calculate leaves its table with no total. Calculate also clears a filter you set on these tables; before, it could write the wrong rows into a filtered one.
- On RebarX sheet 2, the dashed frame of the pile toe detail no longer runs through the pile's diameter where that stands under the toe.
- RebarX's warning for main bars that stand too close is shorter. It no longer says that the bars are made as you typed them, which was not always so.
- On RebarX's elevations, a section's letter no longer stands away from its mark, or struck through, where sections are close together.
- RebarX's sections now say when the cut is in a lap of bundled bars, and when no main bars reach it.
- In RebarX, when your tables have errors or warnings, Export PDF and Export CAD now also save a warnings page beside the sheets, such as Tower A - Warnings.pdf. It lists them for the whole project by pile type, numbered, in the words of the Issues tab, with a pile type that isn't drawn first. Nothing is marked on the sheets or in the CAD files, so you can send them without it. The line at the foot of the window says how many there are and names the file. With no errors or warnings, no page is saved. When a file can't be replaced because it is open in another program, the message now names it.
- In RebarX's window, a table or the Settings page with a very long text in one cell, some thousands of characters, now opens. Before, it stopped the page from opening (#1731).
- On RebarX's sheets, a lap that ends in half a millimetre is now written the same in the details, the notes and the bar schedule. Before, the details could give 1 mm less.
- RebarX now shows pile embedment on the elevation and head detail. Covers, extra spiral turns and final ring spacing appear in the details when they fit on the sheet.
- On RebarX's drawings, a level's triangle now stands beside the drawing, with the level's name and value after it. In the pile head and toe details the triangle is solid.
- Where a table cannot be read, RebarX now says why and what to do.
- Where the rings of one zone have no room, RebarX's bar schedule now names those rings, and the total on the drawing reads "TOTAL WRITTEN". The summary with the schedule names them too.
- In RebarX, a pile type now gets one warning when some of its piles have no Cut-off or Toe. It names the piles, says what sheet 2 shows instead of the real levels, and which cells to fill in.
- RebarX now warns on the first pasted cell when it can keep only the decimals Excel shows. To keep all decimals, show all the rows and columns you are copying and copy again.
- On RebarX sheet 2, the elevation and head and toe details now show the last part of a spiral up to its scheduled end, even when it ends between half turns at a cage joint or pile end.
- RebarX no longer suggests raising a lap where that would cut a whole stock bar short in another run, on piles where it had to correct a value you entered. On those piles, single bars are no longer staggered as if they were bundled, which could carry a bar across a cage joint.
- On RebarX sheet 2, where a cage stands on the pile toe or near it, the toe detail now gives how far its last ring and the end of its spiral stand above the toe, such as 75.
- On RebarX sheet 2, the ring spacing written beside the pile is that of the rings in the pile, also where a ring stands in the pile cap.
- In RebarX's tables, a value in italics now says where it comes from when you rest the pointer on it. Before, it said "[words pending #296]".
- In RebarX, Add pile cap starts with the last cap's thickness.
- RebarX's window now keeps its size when you bring it back from minimized or maximized. Before, it grew taller each time.
- In RebarX, a main bar lap you leave blank is now 20 % longer where three bars stand in a bundle, as ACI 318-25 asks: 72 bar diameters instead of 60 for bars from 20 mm when Settings gives no grades. Some large bars in threes no longer fit the stock length, and RebarX says so. Pairs and single bars keep their lap, and so does a lap you type. If you type a lap and choose One lap for the stagger, RebarX now warns when it is shorter than ACI asks for a bundle of three, and says what to do. The laps note on sheet 2 gives both laps.
- On RebarX sheet 2, the pile toe detail now shades a lap that falls in it, and gives the level where bars stop above the cage's bottom, such as BOTTOM −13.000.
- On RebarX sheets 2 and 3, where the bars of a bundle have different marks, the bundle's name now says which marks make one, such as 12×2H25 · (01) + (03).
- In RebarX, one setting now says which bar runs on where the bar size changes: Bar past size change, Larger or Smaller. It takes the place of Size change lap bar and Size change lap position. The bar you choose runs one lap past the change, down or up, wherever it stands, and the other stops at the change. The lap is always the larger bar's. With the default, Larger, only piles whose lower bars are the larger change: those bars now run up, where the smaller ones ran down. An older workbook does not have the new column: RebarX warns that it is missing and uses Larger. Add it to choose Smaller.
- RebarX now gives identical bars in a pile one bar mark, with their counts added, so each bar is cut and bundled once.
- In RebarX, where two spiral zones of a pile meet, the schedule now includes the lap between them. Before, the two spirals met with no lap, so a little steel was missing. With the same bar, the lower zone's spiral starts early and runs one spiral lap beside the one above, measured along the bar. Where the bar size changes, the lap follows Settings' Bar past size change, as the main bars do: by default the larger bar runs on. Bar lengths, weights and the Cage page's Turns and Spiral length change for piles with more than one spiral zone. The sheets do not draw this lap yet.
- In RebarX's window, Ctrl+Z takes back your last change and Ctrl+Y brings it back, and the window shows you where it was. If you type over a formula in the window, Ctrl+Z brings back its value, not the formula.
- On RebarX sheets, a long note now goes on to a next line instead of running past the frame.
- A long project name now prints whole on RebarX's sheets, on up to three lines and then smaller. Before, it ran past the sheet's edge and was cut.
- RebarX now warns you in Settings if the project name still prints past its block after fitting it on up to three lines in smaller type. You can still print the sheets.
- RebarX now writes single bars as 13 H32, with a space after the count. Bundles still read 13×2H32.
- If a row's name reappears elsewhere with different details while Excel is busy, the window now explains why it skipped the waiting edit.
- RebarX's sheet notes now say that one spiral laps the other where its pitch or size changes inside a cage, and that the rings in a cage joint belong to the upper cage.
- RebarX's sheet note on laps now gives only the main bar laps that the pile has. Where the bars change size it says that the lap is the larger bar's. Before, it also gave the smaller bar's own lap, which was shorter than the one drawn.
- On RebarX sheet 2, a lap where only some of the bars lap now says how many, such as 13 OF 26 BARS, and each cage names all of its main bars.
- On RebarX sheet 2, where a lap falls in the pile toe detail, the detail now draws the near half of the cage, so that only lapped bars stand side by side.
- RebarX drawing numbers now use the project sheet number and latest revision, such as 01-A, and leave out the pile type.
- RebarX sheet warnings in the log now give the row in Pile types instead of the pile type’s name.
- On RebarX sheet 2, where the main bars run past the cage or stop short of its bottom, the elevation and the pile toe detail now give the level where they end, such as BOTTOM −12.000.
- On RebarX's elevation sheet, the pile head and toe details now print larger than the elevation wherever there is room, both at one scale.
- When a main bar lap is half a stock bar or longer, RebarX now says in the same warning if bundled bars lap at one level because the selected stagger will not fit.
- In RebarX's window, a pile type the Drawing pane can't draw, such as Not drawn: P4 (Error), is now a link: click it, or press Enter on it, to open the Issues tab on the error that stops it. Where no pile type is drawn, Export PDF now says so.
- RebarX now warns when longitudinal bars overlap by less than the specified lap at a change of size. It shows both lengths and points to the zone to check.
- In RebarX PDFs, the white space behind a number is now only as big as the number, so the dimension line beside it prints whole and its ticks stay behind it.
- On RebarX sheet 2, where the rings have more than one size, each callout now names one size on its own rings, such as (05) · 4 H20 @2000 and (06) · 2 H20 @2000.
- On RebarX sheet 2, each spiral that starts lower down the pile, in a lower cage or where the pitch changes, now gives the level it starts at, such as TOP −13.000.
- In RebarX, pasting a number back into its own cell keeps digits beyond the first 15. Settings now refuses a paste that would add another row.
- On RebarX's sheets, each section now names its bars: every main bar mark, the spiral and the ring.
- On RebarX sheet 2, each cage's rings now have their own count and spacing, and the level of the first ring in each lower cage, such as (07) · 4 H20 @2000, TOP −14.075.
- In RebarX, Add pile type starts with the last type's values, but not its name.
- RebarX: the first ring and the first spiral turn now sit 75 mm below the pile head. Before, they sat at the head itself. You still type your zones from 0. The other rings follow at their spacing, and the ring at the bottom stays where it was, unless you set the rings from the top only. The spiral is a little shorter, so its bars and its mass can change slightly (#1561).
- In RebarX spiral details, extra turns now appear beside the marks that need them. For example, marks 03 and 04 can have 1.5 turns at the top and 05 and 06 at the toe. The bar schedule is unchanged.
- RebarX now warns you when a character will print as an empty box on a drawing sheet. Select the warning in Issues to go to the cell and change the character.
- On RebarX sheet 2, a short last bar's label in MAIN BARS stays inside its column when the run ends above the cage foot.
- In RebarX, the concrete in a sheet exported to CAD now plots gray, as in the PDF, and the bars show through it. Before, a DWG or DXF plotted with its own settings filled the pile, the cap and the sections solid black and hid the bars. If you turn off Plot transparency when you plot, the concrete still prints black.
- In RebarX's window, when a pile type has no Sheet 2 or Sheet 3, the Drawing pane now says so and why, such as P1 has no Sheet 2: its drawings don't fit on the sheet. Before, the sheet's view was blank. Export PDF, which is then off, gives the same reason. When the lists beside the drawings are too long for the sheet, it names the one to shorten: the References table, or Project notes in Settings. Long lists no longer leave the sheet's key plan empty.
- RebarX pile head and toe details now show a shorter last ring gap on its own line when both rings are visible. Small rings and spirals draw in full, with narrow spiral dimensions clear of the lines.
- In RebarX's window, the side pane now has an Issues tab beside Drawing. It lists every problem RebarX finds in your tables, errors first, each with where it is. Where RebarX knows what happens if you leave it, the issue says so, such as Stops the outputs it feeds. Click an issue, or press Enter on it, to go to its cell. The line at the window's foot counts the errors and warnings, and opens the tab.
- In RebarX, a name such as 1-01 or 007 now stays as you type it, for a pile, a type, a cap, a revision or a document. Before, Excel could turn it into a date or a number. This holds in RebarX's window for every workbook, and in the sheets for tables RebarX creates from now on. In those columns a formula typed in the sheet stays as text. In a sheet made before, set the column's number format to Text before you type, and type again any name Excel has already changed.
- When RebarX finds nothing wrong, the line at the foot of its window now shows a green check sign before No errors or warnings. When one of its tables is missing or could not be read, the line names it instead, such as Rings not checked. The Issues tab then says so too, and which page says why, in place of No issues.
- In RebarX, sheet 2's main bars no longer have a circled bar mark beside them: the words along each bar already give it. Every bar's words now write the mark in brackets, for example (01) · 12 H25 · L = 10,000, beside the main bars, in the elevation and under the spiral and ring details. The PDF, the DWG and the DXF show the same.
- In RebarX's window, the tables have a new look: the values are in the same font as the rest of the window, the rows are taller, the values stand clear of each other, and light lines part the rows only, no longer the columns. The column names stand on a quiet band above the rows, in smaller, softer words. Each table stands in a card with rounded corners that ends at its last row, clear of the page's sides. The row you are on is shaded, with a coloured bar at its left. In a Windows contrast theme the tables keep Windows' own colours and lines, with no card.
- In RebarX, a new workbook's Embedment, how far each pile's head enters its cap, now starts at 100 mm instead of 75, after the CRSI Design Guide for Pile Caps' 4 in. for concrete piles. Settings shows its source beside it, and the IBC 2018 minimum of 75 mm. A workbook you already have keeps its value.
- In RebarX's window, when you delete a table you type in, such as Piles, or its sheet in Excel, its page now drops the rows and says the table is not in this workbook. Before, the old rows stayed on the page until you pressed Recognize again. If the table comes back, its rows do too. A table you convert to a range is noticed at your next change or when you go to another sheet.
- In RebarX's window, a new row is no longer red while you type it. Its blank cells turn into errors when you leave the row, or press Calculate or Export; a wrong value is marked while you type. A blank or mistyped cell is now one message instead of two, and it says what is wrong, what RebarX does about it and where to correct it, such as Diameter is empty, so P1 isn't drawn. Type it in Pile types. A pile type with no zones yet has one short line in the Issues tab. A blank Pile count is not a warning until Piles has a pile, and an export's warnings page always says when a type has no totals.
- RebarX's sheets now write their numbers without a thousands separator, such as L = 12000.
- In RebarX's window, a table's column names now show their units, such as Length (mm) and Easting (m), and the name of a number column stands on the right, over its numbers. The columns now share the table's whole width, each in proportion to what it holds, and none becomes narrower than its name or its values: in a narrow window the table scrolls. Excel's own column names are unchanged.
- In RebarX, sheet 2 now draws DETAIL: PILE HEAD to scale: the bars going up into the pile cap with their projection, the cap's thickness, the spiral and first ring, and the CAP TOP, CUT-OFF and SOFFIT levels. A dashed box on the elevation shows where it is.
- In RebarX, sheet 2 now draws a pile whose main bars stand far out of a thin pile cap, or far above the cut-off where there is no cap. Before, it was refused because the bars passed the top of the sheet.
- In RebarX, DETAIL: PILE HEAD on sheet 2 now gives the distance from the cut-off down to the first ring and the first spiral turn, 75 mm.
- RebarX: each pile type has a bar schedule on its own A1 sheet, with every bar sketched and its masses, and the mass of each size for one pile and for all. It is in the PDF and the CAD export.
- In RebarX, a pile type with more than three sections now has a sections sheet, its sheet 3: every section with its spiral and ring details beside it, at 1:10, or at 1:20 where 1:10 does not fit. Its sheet 2 keeps the elevation and the main bars and sends you to sheet 3. A type with three sections or fewer stays on sheet 2, which now draws them, with their details, at 1:20 where 1:10 does not fit, so long and wide piles that sheet 2 used to refuse get their drawings. The Drawing tab shows Sheet 3 for such a type, and Export writes it as its own file beside sheet 2.
- In RebarX's window, after you type a new value in a table without pressing Enter, one click on the Drawing pane's view (Elevation and sections, or Sheet 2) now switches the view, and one click on its Pile type list opens the list. Before, that first click only took the value you typed, and it took a second click. A click or a drag on a drawing now works at once too.
- Messages and confirmations from the ribbon now show in the same card style as the mbi window. On these cards Cancel is the default button, so pressing Enter never confirms by accident, and they no longer shake or beep when you click outside them. Yes/No questions now show in Windows' own box until each gets buttons that name its action.
- In RebarX, Settings' Bar shape reference now offers BS 8666:2020 beside BS 8666:2005, and a new workbook starts on BS 8666:2020, as does a blank cell. Under 2020 each ring is cut 25 mm longer, as its shape 75 asks; the sheet's notes name BS 8666:2020, and the H note gives grade B500A, B500B or B500C up to 12 mm and B500B or B500C above it. A workbook that names BS 8666:2005 is scheduled and drawn as before.
- In the window's tables, a value you did not type now shows where it comes from. A value taken from elsewhere, such as a pile type's blank Cover showing Settings' cover, is in a fainter grey with ↓ after it. A value the window works out or fills in itself is in grey. Both stay in italics. Copying a cell leaves the ↓ out. The current cell is highlighted only while the table has the focus or its row menu is open.
- In RebarX's window, a line above a page's first table now names the kinds of value the page shows, each in its own look: Typed, Inherited ↓ and Derived. It is hidden while the page shows only values you typed. In Cage, each zone's From and To are now one From–to column, such as 0–10000.
- In RebarX's window, Pile types and the Cage tables now show RebarX's results beside what you type, and update as you edit: a pile type's Mass per pile and Mass in kg, as the BBS sheet prints them, and its Checks, such as 1 error · 1 warning; a longitudinal zone's Clear spacing; a spiral zone's Turns, Spiral length and Bars, such as 10 (last 1250); and a ring zone's Rings and Cut length. Lengths are in mm. A dash shows where there is no result, such as for a type the BBS sheet leaves out.
- On RebarX's sheet 2, where the spiral and ring details are too tall under one another, the ring's now stands to the right of its spiral's if there is room, instead of all of them being left out.
- RebarX now warns when every ring gap in a zone differs from the spacing you entered or one is wider, bars start above or stop below the depths you entered, or a ring lap rounds up. Each warning says why, and what to change. Where the last gap of a zone is shorter and its other gaps are as you entered, there is no warning: the drawing shows it.
- In RebarX's window, Cage now has a page of its own while the project has no pile type. Before, it showed Pile types' table, so the two pages looked the same. One button, Add pile type, opens Pile types on a new row. Once the type has its Diameter and Cage length, Go to Cage or Ctrl+Enter opens Cage on it, ready for the first zone, and no value you type is lost on the way.
- In RebarX's window, a pile type whose sizes are typed and that has no zones yet is no longer marked as wrong: Checks says "Cage not entered yet". Checks also counts the same errors and warnings as the Issues tab, the status bar and an export's warnings page. Before, Checks could show 2 where the status bar showed 1. An export no longer writes an empty sheet for such a type: its outline is still drawn, its export is off and says why, and another type's export names it on the warnings page.
- RebarX's findings on piles, pile caps and bundles now say in plain words what is wrong, what RebarX does about it, and which cell to correct, such as "Pile A2 is 17,500 mm long, too short for P1's cage: it needs 18,000 mm." Before, they showed a rule's code and its values. You see them in the Issues tab, on the BBS sheet and on the warnings page. A pile, pile cap or pile type whose name is typed twice or left blank is now listed once, with its rows, not twice.
- In RebarX, when parts of a lap have the same tightest clear spacing, the warning now gives the higher bar count.
- In RebarX's window, when you delete a zone in Cage, the zones left are numbered again from 1, in the same order. Before, they kept their old numbers, such as 1 and 3. One undo brings back the zone and the numbers.
- In RebarX's window, Cage now shows the cell you are in when Tab takes you from one table to the next, or when you come back to the window from Excel. Before, the page could stop with that cell out of view.
- In RebarX's window, the tables no longer have an empty column at their left, except Piles, so more of each table fits. The row where you type a new entry now says so in grey, such as "* New zone", and each row's × is at its end. Where a table is wider than the window, scroll sideways to reach the ×, or right-click the row to delete it. A problem with a whole row, such as Excel refusing to delete it, shows in the row's first cell and starts with "Row error:" or "Row warning:".
- In RebarX's window and on its BBS sheet, zones that stop short of the cage or run past it now say so in plain words, such as "Longitudinal zones cover 21.7 m of the 32 m cage", in place of a rule's code and its values.
- RebarX now tells you how each run of main bars is cut from stock bars: where a run longer than a stock bar laps, when the run's last bar is mostly lap and adds little length, and when that bar's lap overlaps another bar's lap. These notes appear on the BBS sheet's summary and in the window's Issues tab. They never stop a calculation.
- In RebarX, a length in a finding now reads as your levels give it, such as 14100, where it could read 14100.000000000002. This covers the findings on a pile's length and its cage. A length that really has decimals keeps them.
- In RebarX, when the last bar of a run of main bars is mostly lap and the run ends where the bar size changes, its note now suggests how far to raise the lap there, and where the lap would then run, so that the run is cut from one stock bar fewer, with the kg a pile this saves or adds, and names each other run of bars that would then need more stock bars. It suggests no lap that would start above the cut-off, or that would leave another run that ends at that lap with fewer whole stock bars. Your zone lengths stay as you typed them, and RebarX keeps the lap where Settings put it.
- In RebarX, the spiral in the elevation is now drawn as it really is, a helix seen from the side, in the window and on sheet 2: each turn's front half solid and its back half dashed. The window draws it at the bar's width. On sheet 2 the elevation is named under the pile, for example ELEVATION P1 · NTS, in place of the two lines that named the type and its rings and gave the drawing's proportion.
- RebarX's Settings has a box for starting the spiral and rings 75 mm below the pile head. It is ticked by default, so existing drawings do not change; clear it to start them at the head.
- In RebarX's tables, a row that can't be changed or deleted now says why. Before, it said "[words pending #296]".
- In RebarX, main bars that stop where a zone has fewer bars now end where that zone starts, at the end of the zone above, where the design drawing ends them. Before, they ran one lap past it. To keep that, choose One lap in Settings' new Bars past zone change. To run them past it by another length, choose Typed length and type the length in Length past zone change, from 0 to 5,000 mm.
- In RebarX, sheet 2's elevation now names its bars as the approved sheet does: each main bar, spiral, ring zone and lap has a callout right of the pile, a dot on what it names and a line out to its words, for example (01) · 10 H25, (05, 06) · H12 @100, (09) · 10 H20 @2000, and LAP 1500 mm (60d) over its top's level, or, on a type whose piles share no cut-off, over its depth below the cut-off. Every ring zone that holds a ring is named, also on a sheet 2 drawn without its spiral and ring details. A lap where a bar line changes size is not named yet. The window keeps its short zone texts.
- In RebarX's window, RebarX's checks now mark the cell, row or column they are about, as Excel's own problems are marked: a pile type with no zones, for one, shows on its row in Pile types. Where two meet on one place, the graver shows and both are listed.
- In RebarX, Settings and Pile types have a Bottom cover: the clear cover from the bottom of the cage to the pile's toe, 75 mm when left blank. A pile whose cage and bottom cover do not fit between its cut-off and toe is warned, and the warning names the Bottom cover cell. A pile type may give its own; a blank one shows Settings' value in italics.
- In RebarX's window, a cell with a list, such as Bar, Type or Cap, now keeps the value you type, at any typing speed. Before, 28 typed in Bar became 20 without a message. A value that is not on the list stays, with a warning; a fixed choice, such as On key plan, says which values it takes. F4 still opens the list. And the red mark on a wrong value now goes when you correct it and press Tab.
- In RebarX's window tables, when Excel takes only part of a paste, only the cells and rows it refused are marked. Before, a cell it had written showed the refusal too, and kept it. A cell you type into again while a paste waits for Excel now keeps "Waiting for Excel" until what you typed is written. Before, it showed the paste's result instead.
- In RebarX, sheet 2 now draws wide piles under a pile cap, which it used to refuse. When a pile drawn at 1:20 would look wider than its cap is thick, the elevation and the main bars beside it are drawn at a smaller scale across, so the pile is drawn no wider than the cap is thick. A cap wider than the elevation's space stops at its edges, between break lines.
- In RebarX's window, a pile's Type and Cap and a zone's Bar now pick from lists: the pile types in Pile types, the pile caps in Pile caps, and the bar sizes in Settings. A value typed in Excel that the list does not hold stays as typed and is marked with a warning.
- Whole rows copied from RebarX now include columns you added in Excel, so values land in the right columns. Pasting in RebarX leaves your added columns alone.
- RebarX uses the ACI 318-25 laps when a lap in Settings is left blank: with no grades given, 48 bar diameters for main bars and spirals up to 19 mm, and 60 from 20 mm; a ring takes 48, which is not from the code. A new workbook now draws on its first Calculate.
- In RebarX's window, the Output heading now has Bar schedule: the bar bending schedule Calculate wrote to the RebarX BBS sheet.
- In RebarX's window tables, Tab now moves only between cells you can type in: it passes over × and the worked-out columns such as From–to.
- RebarX: note 2 on the drawing sheets gives the code of the shape codes and the steel notation. It no longer says that a schedule complies.
- In RebarX, sheet 2 now draws the spiral and ring details beside the sections at 1:10: the spiral as a true helix with its diameter and pitch, the ring with its diameter and its lap, and each bar's label. A sheet with a single section grows that section's row to hold both details.
- In RebarX, sheet 2 now prints the spiral lighter in the elevation and at the bar's own width in the details. In the elevation, which is not drawn to scale, each turn's front and back halves print at 0.35 mm, lighter than the main bars. In the spiral details at 1:10, the spiral prints as wide as the bar is at that scale: an H12 is 1.2 mm in front and 0.84 mm behind. This holds in the PDF and in the window's view of sheet 2; the DWG and DXF files hold the nearest standard lineweights, 1.20 and 0.80 mm. In the PDF, the dashes of a dashed line now end square, so a wide dashed line keeps its gaps.
- In RebarX's window, Settings has a Bar sizes list: the bar sizes the project uses, separated by commas, starting with 8, 10, 12, 16, 20, 25, 32 and 40 mm. An entry that is not a whole number of millimetres from 4 to 60 is marked.
- In RebarX's Drawing pane, when no pile type can be drawn, each type left out is now listed with its reason above "Nothing to draw yet.", as it already was when other types are drawn.
- In RebarX, sheet 2 now draws the main bars beside the elevation: each bar at the elevation's scale with its mark, count, size and length, and each lap with its length.
- In RebarX, sheet 2 now prints the main bars' heading, MAIN BARS, and the note under it in full for a pile type whose main bars are one run. Before, both were cut off after a few letters. Where the bars reach near the top of the sheet, as they do through a thin cap, the heading stands under them. The elevation and the sections stand up to 11 mm further right on such a sheet. Its sections keep their scale up to a 1,800 mm pile; a few sizes just above that are now drawn at 1:20, not 1:10. On a pile of about 3,600 mm, which has no room for it, the heading is left out.
- On RebarX sheet 2, the pile toe detail keeps bar depths, ring spacing and the unreinforced length inside the drawing so the last digits print in full.
- In RebarX's window, the section headings on the Cage page (Longitudinal, Spiral, Rings) now show their names instead of red boxes with an X.
- In RebarX, Calculate also writes each pile type's bar schedule as an A4 sheet in the workbook, ready to print.
- RebarX drawing sheets now join the boxes on the right, skip empty boxes and leave the spare space at the top. A warning names any boxes that do not fit.
- The north arrow on RebarX key plans is thinner, with N above the tip.
- In RebarX's window, after you press Add (Add pile type, Add zone), what you type goes straight into the new row. Before, the first value was lost, and Enter added a second empty row.
- On RebarX sheet 2, crowded ring callouts now leave room for the unreinforced shaft note and keep the bottom cover clear of the elevation name.
- In RebarX's window, the Cage page shows one pile type's zones at a time, and a zone added there takes that type and the next number.
- A menu built from the data, such as Sika Egypt, can show an image on each item and on its "export all" items.
- RebarX's Settings has a box beside the bar shape code, "Round as the code says", ticked in a new project. Ticked, cut lengths go up to 25 mm and shape dimensions to 5 mm, and the schedule says it complies with BS 8666; cleared, cut lengths go up to the whole mm, and the schedule names BS 8666 for its shape codes only. It replaces "Cut length rounding". On sheet 2, a ring's detail writes the lap it is bent with and the lap Settings asks for, as in "LAP 770 mm (48d)".
- RebarX now writes a lap or a projection counted in bar diameters with d in place of Ø, as in LAP 1500 mm (60d): on the sheets, in the window's drawings and in Settings.
- In RebarX's window, Cage now has a Pile type row at the top: press P1, P2 or P3, or move along them with the arrow keys, and the tables show that type's zones only. A line under the row gives the chosen type's diameter, cover, cage length, number of piles and mass per pile. A type that is not drawn has a red mark on its button, and its tooltip says why. The zones' No. column now stands on the left. If Excel is busy with the Pile types table when Cage reads it, Cage says so; press Recognize again, and it returns to the type you were on.
- In RebarX, main bars can now be bundled. Type 2 or 3 in the new Bars per bundle column of the longitudinal zones; Count stays the number of bars, so 26 bars in twos are 13 bundles. The laps of a bundle's bars are kept apart: by 1.3 laps, or by one lap if you choose it in Settings. Each section draws a bundle's bars side by side and names them, such as 13×2H32, and so do the elevation in the window and the BBS sheet's summary, and the main bars beside the pile show each bar of the bundle with its own cuts and laps, in the PDF, the DWG and the DXF alike. An older workbook does not have the new columns: its bars and drawings stay as they are, and RebarX warns that each column is missing. Add them to use bundles.
- In RebarX's DWG and DXF, dimensions now look as they do in the PDF: they have their ticks, the text runs along the line, and no part of the line is hidden. The spiral's dashes are even, and the small captions in the sheet's blocks are gray.
- In RebarX, the first CAD export takes less time after you open Drawing.
- On RebarX's sheets, the text in the drawings is now larger and easy to read: each size is the height of its capital letters, 3.5 mm for the notes on the drawings and 5 mm for their titles, the same in PDF, DWG and DXF. The words in the pile cap no longer run into the bars, and the ring's lap no longer crosses its title.
- In RebarX, Checks on Pile types now says OK for a pile type with no error and no warning. Before, its cell was empty.
- In RebarX's window, the tables now follow the theme when you select. The selected cell has a ring, green in Mint and grey in Clay, in place of Windows' blue, and several cells selected together have one ring round them. An error and a warning each show their own sign, as in the Issues tab. The row you are on has one mark, the coloured bar at its first cell, on Piles too, where an arrow stood beside it. In Settings, a row now grows while you type a long text, so you can see all its lines.
- On RebarX's sheet 2, the main bars beside the elevation now stand close together. Bars that lap each other are drawn side by side, also where the bar size changes, and that lap's length is now written there and on the elevation, for example LAP 1500 mm (60d); on the elevation, a lap where two cages are joined also says CAGE JOINT. A short bar's words are no longer crossed by the bar next to it. Many piles with three to five runs of main bars, which had no sheet 2 before, now have one.
- If you type a value while Excel is busy, a column with formulas, such as a running number, no longer sends it to the wrong row after renumbering. After a sort, the value follows its row, also beside a running number. If the window cannot tell which row you meant, it keeps the value and tells you why.
- In RebarX's window, you can now fill in a new row in any order. Before, typing a row's name after another of its values sent the cursor back to the name, and the next value you typed replaced it.
- On RebarX's sheet 2, the ring detail now names every ring mark of one bar size, each with its own count, A and length.
- On RebarX's sheet 2, the dot of each callout on the elevation now stands clear of the rings, the spiral and the laps, so it points at its own bar only.
- In RebarX, if Excel refuses to put a deleted zone back, the other zones keep their numbers. A late read after Undo keeps your typing in the right pile, leaves removed zones off the page and shows the formula notice alongside the refusal.
- In RebarX, the bar schedule's sheet names the A4 schedule to cut and bend from.
- RebarX now uses the actual overlap where bundled bars change size to stagger their laps. This can clear a K-14 warning and change the number and weight of bars.
- On RebarX's sheet 2, where two laps of the main bars are close together, each length now stands beside its own bracket.
- RebarX now draws sheet 2 for piles where changes in the main bar count left too little room for the pile head. The head and toe details fit one above the other at the same scale.
- RebarX now draws sheet 2 for small piles, 300 to 740 mm across, which it refused where a ring's lap was long for the ring.
- On RebarX's sheet 2, the elevation now draws the bars of a bundle side by side, and names the bundle, such as 13×2H32.

## 1.0.1.90

- In the RebarX window, what you type into a table cell now goes into the cell. Before, the keys went to the Excel cell behind the window.
- In RebarX's window, the Settings page now takes typing: click a value, type, and press Enter, and the value is written to the Settings sheet. A value the sheet would refuse stays in the window with the reason on its tooltip.
- Arabic names now print correctly in exported PDF sheets: their letters are joined and read right to left, with Latin marks and numbers on the same line kept in order.
- In RebarX, Choose element › Pile now also creates three empty tables for the drawing sheet's blocks: Parties, Revisions and References.
- In RebarX, the Pile types, Cage and Piles pages can now export the chosen pile type's sheet 2: Export PDF writes it as a PDF, and Export CAD writes a DWG with a DXF beside it. The Drawing tab can also show the sheet itself.
- In RebarX's Drawing tab, the mouse wheel now scrolls the side pane and Ctrl+wheel zooms a drawing about the pointer. Clicking a drawing no longer makes the pane jump. Zooming out stops when the whole drawing fits.
- The SBC button in Codes & Standards now shows a map of Saudi Arabia in place of the Saudi flag.
- In the Module tab, the RebarX button now shows RebarX's icon: reinforcing bars over broken concrete, the same mark as in the RebarX window.
- In RebarX's pile drawings, the cross-section now shows its concrete in the same light wash as the elevation, on screen and on paper, so the bars inside it stay visible.
- In the mbi window, the top row no longer shows an unused Share button. Its place is kept for a page's Export button.

## 1.0.1.89

- Repository › Codes & Standards has three new buttons after SBC: **SHC** (Saudi Highway Code 2024, 25 parts in English), **Saudi Civil Defense** (25 fire-protection regulations and 3 guides, in Arabic) and **RICS** (NRM 1 and NRM 2, 2022, with NRM 2 2021 under Superseded). Each shows its issuer's logo. A fourth button, **Guides & Books**, starts with a guide to asphalt compaction.
- In the mbi window, the list of pages no longer flickers when you open or close a group such as RebarX or This workbook.
- Where the add-in shows a table's type, it now uses one of four names: PRICE_LIST, CONVERSION, DOCUMENT_LIBRARY or REFERENCE.
- In the Codes Library menus, each book now ends with its latest published edition, and says when that edition is not in the library yet. The publisher's name stays at the foot of the menu.
- If the add-in cannot download its menu settings on the first start after an update, the menus now keep what they showed before, instead of staying empty until the next successful download.

## 1.0.1.88

- When a settings row is repeated by mistake, the add-in now uses the first copy every time, whether Excel starts online or offline. An export view repeated this way no longer shows twice in its menu.
- A data source listed twice by mistake under one name is now downloaded once, from its first row, and the add-in uses that same row online and offline. Data the second row downloaded before stays on your device. The mistake is written to the log as an error, so it can be fixed in the settings sheet.
- The Repository tab has a new SBC button after AASHTO, with the Saudi flag. It holds the Saudi Building Code (the 2024 and 2018 editions) and the building requirements and guides of the Ministry of Municipalities and Housing.
- The Eurocode button in the Repository tab is now named "Eurocode", the same as in the settings sheet, so it no longer shows "Eurocodes" for a moment while Excel starts.
- The Repository tab group that holds Eurocode, AASHTO and SBC is now named "Codes & Standards", since it also holds specifications, requirements and guides.
- Diesel's click and History now show only the country chosen in Region on the RateX tab, and Global shows every country. When that country has no row, the sheet says so.

## 1.0.1.87

- Hovering over a document in the Codes menus now shows its tooltip on separate lines: its title, its edition, its status and who issued it, instead of one long line.
- The Region list on the RateX tab can offer every Arab country, in the order set in the add-in's settings, with each country's name, and its Arabic name when you hover over it.
- The Codes menus (Eurocode, AASHTO) can now take their button name from the library's settings, and show where their documents come from and their latest edition under the document count, with a note when that edition is not yet in the library.
- The add-in's message boxes now show their coloured border all the way round, including beside the buttons.
- Hovering over the AASHTO button now shows the full name of the body that issues the code: American Association of State Highway and Transportation Officials.
- The Repository tab has a new AASHTO button beside Eurocodes, with the AASHTO LRFD Bridge Design Specifications: the 2024, 2020 and 2007 editions.
- Every library menu now ends with a line saying how many documents and folders it holds, for example "3 documents in 1 folder". Small menus used to show nothing.
- If a library download brings back a web page instead of the file, the add-in now says so and keeps nothing. A library file saved broken before this release is downloaded again the next time you open it.
- A library file larger than about 100 MB on Google Drive now downloads as the file itself, instead of a Google warning page saved under its name. Library files you opened before download once more the next time you open them.
- Excel no longer records a false start-up error in the add-in's log, and start-up does a little less work.
- A settings row with a serious error is now left out every time, whether Excel starts online or offline. Before, it showed up online and disappeared offline.
- A table whose data has not arrived yet now says so on its sheet, and how to get it, instead of opening empty.
- Diesel on the RateX tab is now a split button: a click opens each country's latest price, and its arrow lists the table's other views, starting with History.

## 1.0.1.86

- Nothing you use changes in this update.

## 1.0.1.85

- More groundwork for the engineering tools coming to the add-in. Nothing you use changes in this update.

## 1.0.1.84

- More groundwork for the engineering tools coming to the add-in. Nothing you use changes in this update.

## 1.0.1.83

- More groundwork for the engineering tools coming to the add-in. Nothing you use changes in this update.

## 1.0.1.82

- More groundwork for the engineering tools coming to the add-in. Nothing you use changes in this update.

## 1.0.1.81

- More groundwork for the engineering tools coming to the add-in. Nothing you use changes in this update.

## 1.0.1.80

- Groundwork for the engineering tools coming to the add-in. Nothing you use changes in this update.

## 1.0.1.79

- A first start that shows what it is doing. After you install, a "Setup" group on the ribbon shows a
  progress bar while the icons and data download, and says how long it waited. If the setup cannot
  finish, it checks the connection again by itself, quietly, and carries on once the connection answers.
- A slow connection no longer fails a download that is still moving. A request is given up only after a
  full minute with nothing received. Cancelling while it connects is now a cancel, not an error that gets
  retried.
- The add-in stops flickering between online and offline. It lets the connection settle before it
  decides, and the first check to answer decides.
- The status bar at the bottom of Excel always ends on the latest message. Earlier messages no longer
  overwrite it.
- Dialogs no longer make a sound as they close.
- A button you clicked while offline no longer tells you to wait before you can click it again.
- The ribbon's dialogs open more reliably.
- If your licence arrives late, for example on a slow connection, the add-in now fetches the current data
  instead of using a remembered copy.

## 1.0.1.78

- Subscribe shows the real plans again. That window had been saying "No plans available" on every
  computer since March. It now asks the server each time it opens, so the plans and prices in front of
  you are the current ones and never a remembered copy — and it opens straight away, filling the list in
  as the answer arrives instead of making you wait for it first.
- Updates no longer leave anything behind. Every update so far kept its download and its unpacked files
  on your computer, tens of megabytes at a time, with nothing ever clearing them up. They are cleaned up
  from now on.
- A server that is busy for a moment no longer becomes an error. It used to be asked three times inside
  the same instant and then given up on, which is what was behind the occasional red "the asset manifest
  is unavailable" box. The add-in now waits a moment and asks again — and waiting no longer makes it
  report itself offline while it does.
- A button no longer refuses to work for hours after the computer's clock moves backwards. An automatic
  time correction or the end of daylight saving was enough to cause it.

## 1.0.1.77

- The very first launch after installing now shows a single button with a progress bar while the icons
  are downloaded, instead of a ribbon full of blank squares. It happens once, and it says so.
- Icons appear far sooner on every launch after that: they are prepared once and kept ready on your
  computer instead of being rebuilt each time Excel opens.
- Fixed a start that could leave the large buttons with no icons at all until Excel was restarted.
- Notifications now has its own place on the ribbon, and the Fuel menu has an icon.
- The unfinished buttons that sat under "Coming soon" have been taken off the ribbon until they do
  something.

## 1.0.1.76

- Nothing changes in day-to-day use. This release adds a way to build category menus directly from your
  data, so a menu can no longer fall behind the table it lists.
- Menus that download documents: an item whose action was never configured is now shown greyed out
  rather than quietly behaving as a download.

## 1.0.1.75

- The Schema Reference guide was showing an old configuration format the add-in no longer reads. Its
  examples now match what actually works.
- The screen shown when an update is mandatory has been rebuilt. It now tells you which version you
  have alongside the one on offer, and installs directly instead of sending you to the ribbon. You
  will not see this screen in normal use.

## 1.0.1.74

- First release built by the automated pipeline. No functional changes.

## 1.0.1.73

- The Egypt and Gulf ribbon tabs are hidden for now.
- Two data-button states that were showing the wrong icon now have their own: "Up to Date" and "Deferred".
- Icon preloading accepts a whole folder, not only single files.

## 1.0.1.72

- Internal change only: the add-in now fetches its updates, icons and plan list from the new mbiX hub.
- No change to how anything works. If you notice icons or the update check behaving differently, please
  report it.

## 1.0.1.71

• Test release — checking that the update reaches a machine that already has the add-in installed.
• Includes this cycle's fixes: data sources whose header sits below a title block, a sync that imports no
  valid rows no longer reported as success, and clearer messages when a server returns a web page.

## 1.0.1.70

• Fixed data sources whose header row sits below a title block — the affected table was importing zero rows.
• A sync that imports no valid rows is now reported as a failure instead of success.
• Clearer message when a data source or the licence server returns a web page instead of data.
