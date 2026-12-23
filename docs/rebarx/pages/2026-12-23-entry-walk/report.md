# Entering one whole pile in the RebarX window: what it costs, and what slows it

**Measured on** origin/main `c8050c960b0be588921049374569a2cf0e8df2c4` (2026-12-23). Data: case 01 from PR #1710 at `9409659c`. Nothing was fixed, and nothing was written on GitHub.

**Result.** The case can be entered by keyboard in the window as far as its bar schedule. The totals match the case: 4 marks, 2,807.6 kg. It took 188 value characters and 70 other keys and clicks. Typing starts an edit at once everywhere, Tab goes to the next input cell, and no first letter was lost. The cost lies in repeating values, in lists that take a wrong value silently, in a second pile type, and in finding what is missing.

## 1. How the host differs from the add-in

The host (`harness/`) opens the shipped `ShellWindow`, `WindowView` and `RebarXContent` on a hidden desktop, with a 90 s kill on each run. Keys and clicks are posted Windows messages, pumped as Excel's loop does it, after `NativeKeyRouteTests`.

- The tables are in memory, not in Excel. A write is reported back after 150 ms.
- The Calculate sheet writer is a stand-in that prints the rows. Its own reply made the window say "RebarX couldn't write the results"; that dialog is the harness's, not a fault.
- **Paste:** the runs call `TableEditor.PasteText`, the method behind Ctrl+V. The real clipboard and the Ctrl+V key were not used, so the owner's clipboard was never touched.
- **Page change:** a real click on the tree, then arrow keys and Enter, because Windows reads the real pointer for a tree click. It is counted as one click.
- **Drawing tab:** opened by code. Scrolling to a cell off screen is done by code, and logged.
- #1640 (focus) did not show here: the window held the focus within its thread. This says nothing about focus inside Excel.
- Lengths of pause in the list test come from one run, two values per pause.

## 2. Counts

"Other" is every Tab, Enter and click. "Least" is my own floor: one key to leave each value, plus the clicks to open the page and add the first row.

| Page or row | Values | Value characters | Other, today | Least |
|---|---|---|---|---|
| Create the tables (first open) | 0 | 0 | 3 | 2 |
| Settings, 6 values | 6 | 40 | 9 (using Enter) | 9 |
| Pile types, 1 row | 3 | 10 | 6 | 5 |
| Longitudinal, 1 zone | 3 | 8 | 5 | 5 |
| Spiral, 1 zone | 3 | 9 | 4 | 4 |
| Rings, 1 zone | 3 | 10 | 4 | 4 |
| Pile caps, 1 row | 2 | 7 | 4 | 4 |
| Piles, row 1 | 7 | 24 | 10 | 9 |
| Piles, rows 2 to 4, each | 7 | 26, 26, 28 | 8 | 7 |
| Calculate | 0 | 0 | 1 | 1 |
| **Total** | **48** | **188** | **70** | **64** |

**By paste, once the working block is known**

| Table | Whole row from Excel | What works | Other |
|---|---|---|---|
| Pile types | refused | the first four columns | 3 (page, Add, paste) |
| Each zone table | refused | Length, then Tab, then the two inputs | 4, plus the page click once |
| Pile caps | taken | whole row | 3 |
| Piles, 4 rows | taken | whole block; `*` line kept | 3 |

## 3. Behaviour, as run

- **Tab** passes read-only cells and stops on optional ones (Cover, Pile count, Bottom cover, On key plan). After the last input it goes to the first cell of the next row, and the `*` line is ready. In Settings it leaves the section (fault 8).
- **Enter** goes down in the same column. After a finished type row the cursor stands on the new row's Cage length, not on Type.
- **After Add** the cursor is in the new row's first input. An open value is saved first. **After a page change** the focus stays in the page tree; three Tabs reach the table on Pile types.
- **Two presses on Add** leave two blank rows on screen and store nothing.
- **Lists:** F4 or Alt+Down opens them. Letters pick an item, with the list closed. Enter on an open list only closes it; a second key leaves the cell.
- **Escape** restored the old value in text cells, lists and Settings.
- **Inherited values:** Cover and Bottom cover show Settings' value in Pile types and need no typing.
- **A wrong number** keeps the cell open with "'Diameter' needs a number, not the text '12x'." That says what to do. "1,200" is taken as 1200.
- **Leaving the page with a value open** saves it (Settings and Pile types).

## 4. Faults, by cost on 5 types and 40 piles

Project figures are the measured cost per row, multiplied. They assume one zone of each kind per type.

### 1. Only the first pile type's cage can be entered (known: #1299, draft PR #1651)
Run: with P1 and P2 in the table, and P2 clicked, Cage still showed P1. The page has no control to change it. A click on Type takes no typing, and a pasted P2 zone is refused.
**Cost:** 12 of 15 zone rows, 36 of 45 zone values, cannot be entered in the window. They need Excel's sheets, where Type and No. are typed too (from code).
**Where:** `modules/rebarx/mbi.rebarx.ui/RebarXContent.cs:885` (`ChooseCageType` has no caller).
**Smallest fix:** the type row that #1651 draws, calling it.
**v26 and mock A:** v26 opens one type's Cage from its row; mock A has P1, P2, P3 above the tables.

### 2. A list takes a wrong value and says nothing (new)
Run, all with no mark or message:
- Bar typed 14 stored **10**; typed 28 stored **20**. Neither is in the project's list.
- With a pause of 1.0 s or more between the two digits, 25 stored **20** and 12 stored **20**. At 0.8 s or less both were right.
- Pile type P2 typed with a 1.5 s pause stored **P1**.

**Cost:** 15 Bar values and 80 Type and Cap values are exposed. One slip gives a wrong bar or pile on the drawing.
**Where:** `platform/mbi.platform/Window/Table/TableEditor.cs:1170` (`ChoiceColumn`, Windows' fixed list). The warning for a value outside the list never fires, since the box cannot hold one; a paste does get it.
**Smallest fix:** let the box take text, and check the finished text against the list.
**v26 and mock A:** v26 types the bar in a plain box; mock A draws a list and does not show typing.

### 3. Nothing copies the row above or fills down (new)
Run: Ctrl+D did nothing. One value pasted over four selected Toe cells changed only the current one.
**Cost:** in case 01, Type, Cut-off, Toe and Cap repeat on every pile: 12 characters and 4 Tabs a row, about **620 keystrokes** over the other 39 piles, of about 1,360. Changing one level on 40 piles is 40 edits. The same bars are typed again for every type. A 40-row paste avoids it, if the list is already in Excel.
**Where:** `platform/mbi.platform/Window/TableView.cs:529` (`AddRow` starts blank); `TableEditor.Input.cs:160-240` (paste starts at the current cell only).
**Smallest fix:** Ctrl+D, and one value pasted into every selected cell.
**v26 and mock A:** in v26 a new pile type copies the last one with its zones, Add zone copies the last zone, and Add pile copies the last pile's values. Mock A does not cover it.

### 4. In page order, a pile's Cap is lost as it is typed (new)
Piles comes before Pile caps in the tree. Run: with no caps yet, "PC1" in Cap left the cell blank, with no mark or message.
**Cost:** up to 120 characters lost, then about 160 keys to type them again. Pile caps first, or a paste, avoids it.
**Where:** `RebarXContent.cs:1040-1054` (page order) and the list of fault 2.
**Smallest fix:** keep the typed text with the existing warning "PC1 is not a pile cap in Pile caps."; fault 2's fix does this.

### 5. A whole row copied from Excel is refused on Pile types and Cage (known: #1658)
Run: refused at Mass per pile, and at From–to on all three zone tables. The message is **"[words pending #296]"**.
**Cost:** 20 rows. Each zone table needs two pastes and a Tab instead of one paste: about 30 more actions, plus copying each part apart in Excel.
**Also:** a block copied with its header row is refused on both tables tried, Pile types and Piles ("'Easting' needs a number, not the text 'Easting'."; new, small). A row copied in the window is refused when pasted back (#1664).
**Where:** `TableEditor.Input.cs:172-185`; the words at `TableEditorParts.cs:15`.
**Smallest fix:** match the pasted columns to the input columns, passing over results.

### 6. The window does not say what is still missing (known: #1464, #1591, #1439; Issues tab #1438, draft PR #1599)
Run: the pane says "Nothing to draw yet." and "Not drawn: P1 (Error)", the same words with one value entered or with only the spiral missing. The status line says "Calculate · inputs changed" throughout. The marks' words are raw: "Z-02 Error (type P1, role longitudinal)", "V-01 Error (type P1, field PileCount, value empty, ...)". The second marks an optional cell until its piles are entered. The mark sits on Pile types; Cage, where the zone is missing, shows none.
**Cost:** not measurable in keys. The user must hover over marks, for each of 5 types.
**Where:** `RebarXDrawingTab.cs:352`; `Results/IssueWords.cs:18` words only three rules; `Results/BbsSummary.cs:90`.
**Smallest fix:** words for Z-02 and V-01 that name the page: "P1 has no longitudinal zone. Add one in Cage."
**v26:** a Checks column per type and an Issues tab with a count.

### 7. The window promises Ctrl+Z, and Ctrl+Z does nothing (undo known: #147 row 29; the false notice is new)
Run in Pile types and Settings: the value stayed. The notice says "Changes made here are undone with Ctrl+Z in this window; Excel's own undo list is cleared." (words from code; its "Got it" button was seen).
**Cost:** each mistake is typed again, and a deleted row or a bad paste cannot be taken back.
**Where:** `RebarXWords.cs:54`; `platform/mbi.platform/Editing/EditService.cs:196` (`Undo` has no caller).
**Smallest fix:** connect Ctrl+Z to it. Until then, remove the promise.

### 8. In Settings, Tab leaves the section, and choices are typed in full (new)
Run: Tab after Cover went to the next section's first name cell, "Stock length", not to Bottom cover. Bar shape reference opened no list on F4 or Alt+Down; "BS 8666:2005" had to be typed.
**Cost:** once a project: about one more click for each value left by Tab, and up to 12 characters a choice.
**Where:** `platform/mbi.platform/Window/Table/TableRecord.cs:480` (`StandardTab = true`) and `:841` (text cells).
**Smallest fix:** Tab to the next value; a list for a choice.
**Mock A:** its table proposes a list for every choice in Settings.

### 9. Parties, revisions and references have no page (from code, not run; new as an entry fault)
**Cost:** case 01's 4 rows, needed for sheet 2's title block, go into Excel.
**Where:** `RebarXContent.cs:117` (`PageTables`). Printing them is #1360.
**Smallest fix:** one page with the three tables. I saw no such page in v26's page list.

### 10. The first type entered from Cage throws the cursor out (new)
Run: on an empty project Cage offers "Add pile type". After "P1" and Tab the page changes to the zone tables, the focus lands on nothing, and the next "1200" is lost. The type keeps only its name.
**Cost:** once a project: 4 lost characters and 2 clicks.
**Where:** `RebarXContent.cs:740` and `:1038` (`RefillCageSoon`).
**Smallest fix:** change the body when the row is finished, or go to Pile types.

### Smaller
- "The key 'P1' is also on row 5." counts Excel's rows; in the window it was row 1 (`TableReading.cs:350`). New.
- Both bad and good rows of one paste stay unsaved when one key repeats: P-05 was held back by a repeated P-01.

## 5. Not checked

- Anything inside Excel: focus (#1640), the real Ctrl+V and clipboard, writes to sheets, speed.
- Ctrl+V in Settings; Ctrl+Y; copy with Ctrl+C.
- A real click on the page tree and on the Drawing tab, and use by a person. Key counts are not times.
- More than one zone per kind, and 40 real rows: project costs are multiplied, not run.
- Whether a fault marked "new" sits in an issue under other words. I searched by keyword, and read the comments of the main issues only.
