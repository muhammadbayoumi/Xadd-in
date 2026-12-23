**Nothing blocks.** I read the code and the recorded runs. I ran no build or test and did not judge the pictures.

**Slip against the brief:** my first command wrote a scratch copy, `rc.tmp`, in `review9/` (not `scratch-2/`), then deleted it at once. Nothing else there or in the worktree changed.

**Code, followed to the call sites**
- **Pile types missing, back, or emptied while Cage is open:** `OnModelChanged` hides the row, sets the Warning and posts the refill. Missing to empty and empty to missing both refill (`CageShowsTypes() != showedTypes`).
- **Refused during live follow:** `EditService.ReadAgain` keeps the last table and raises no change, so Cage keeps its row and shows no false Warning. The `Missing` fallback in `OnModelChanged` is reached only for a table really gone.
- **Refused at the open or at Recognize again:** the page gets the Warning with «(Busy)».
- **× on the Warning:**
  - Recognize again and `WarnOfTypes` both count it as closed. It is forgotten once Pile types reads.
  - A × overtaken by remade pages closes nothing (`PageArea.CloseBanner` checks the page), so the Warning stays and can be pressed again.
  - The Drawing tab's callback needs a sheet to export, so it cannot run while the Warning shows.
- **Banner order:** `PlaceOn` reads the old page, as `Content` is replaced only after `Tree()` returns.
- **Cage not the open page:** its kept body is refilled in place.
- **Rename:** `KeepCageType` keeps the table's spelling. A mark changed only in case or spaces stays chosen; one renamed outright falls to the first type.
- **Row control:** focus moves to the chosen choice before one is disposed. Setting the same choices again does nothing, so arrow keys do not re-enter. Past two lines the choices scroll. `SetChoices` is never called with none.
- **Dispose:** the posted refill checks `_disposed`.
- **Line numbers:**
  - Cover and Pile count use the same functions as Pile types' italics.
  - The mass uses the sheet's `KgPerPile`, its format and its left-out rule, as the Pile types column does. It is still in kg after #1665.
- **Uncommitted cell edit when a choice is clicked:** I relied on standard WinForms validation here and did not prove it.

**Tests**
- **Red run:** all 9 failures are at the intended assertions: a row still drawn, no Warning, the row still visible, a missing banner. None is a compile or set-up error.
- **Breaks:** all ten turn tests red, and each is something a user would see or read. W10 changes wording only, in a state where the host gives no hasher.
- **Green runs:** 41 of 41 Cage tests, 754 of 754 RebarX, and 71 of 71 row tests; the row's runs 11 to 18, which I read, all pass.
- **Since round 8 (`0980c1f6`):** no test method was removed. The one row assertion replaced (legend test, "row with an empty line" to "no row") follows ruling 6 and is not weaker. I did not review the grid tests that came with #1665 for strength.

**Optional**
1. **No test pins that pressing a choice changes Cage's tables.** RebarX tests call `ChooseCageType` directly, and the platform tests check `Chose` on a bare row. Removing `row.Chose += …` (`RebarXContent.cs:1147`) would pass unseen, and the row would do nothing for the user. This is the main behaviour, so I would add the test at the build: check `row.Buttons[1]` and assert the zones and the line.
2. **No test pins that the window redraws the row on a theme or DPI change.** Removing either `_choiceRows` loop in `WindowView.cs` would pass. The user would see a light row in a dark window, or a row at the old size.
3. **`ForgetClosedWarning()` inside `WarnOfTypes` is not pinned.** The × test runs Recognize again first, which already records the ×. The unseen break: Pile types is refused at Recognize, the user presses ×, the table is then deleted, and the Warning returns.
4. **The Warning's words changing in place are not pinned** («could not be read (Busy)» to «is not in this workbook»). The code does it through `WindowPage.Show`.

Result: 0 blocking, 4 optional.
