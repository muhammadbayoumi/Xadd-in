# W-S7 · TableEditor · stage 4 reference sheet (round 9)

Branch `claude/ws7-stage4-mock` at 3d0c878 (never merged, no PR). **Round 9** answers the eighth review on #147 (round 8 at
67e201b): a choice column keeps the width its glyph took when the glyph goes, so the next column does not move; the width comes back only
where the columns are laid out again (the next read); see "What round 9 changed". Against round 8's raw pictures, by pixels: one state
changed by the code, `Preferences-a-choice-cell-s-glyph-cleared-current`, and three by the moment of capture only. Round 8's raw pictures
are kept as `ws7/r9/raw-r8/`, its sheet as `ws7/r9/SHEET-round8.md`. **Round 8** answered the sixth stage-5 review on #147 (round 7 at
473a7e0): a choice column takes no column room, so the current choice cell's arrow and editor come back to the cell's edge when its glyph
goes (round 8 also gave the column its width back at that moment; round 9 undoes that); two new states; see "What round 8 changed". Against round 7's raw pictures, by pixels: two states are new,
seven changed by the moment of capture only (a caret, a scroll thumb, the open list's border), none by the code. Round 7's raw pictures
are kept as `ws7/r8/raw-r7/`, its sheet as `ws7/r8/SHEET-round7.md`. **Round 7** answers the fifth stage-5 review on #147 (round 6 at
4d90f0f): a column keeps its glyph room once given, the contrast frame's trailing width joins the room, and two corrections to this sheet;
see "What round 7 changed". Against round 6's raw pictures one state changed, `Piles-contrast-theme-simulated`. Round 6's raw pictures are
kept as `ws7/r7/raw-r6/`. **Round 6** answers the fourth stage-5 review on #147 (round 5 at
bc3d781): S6-S8 and the three optionals; see "What round 6 changed". Every picture is drawn again. Against round 5's raw pictures, by bytes: every
state with a glyph changed (conflict, re-read while edits wait, value refused, error row, paste refused over From, the three row roles and
their selected forms, the contrast simulation), one state is new, and four more states changed (corrected in round 7): three with
Windows' editor or list open (a cell being edited, a re-read while typing, the choice list open), by the caret or the focus at the moment
of capture, which round 6 did not touch; and `Piles-an-Arabic-pile-mark`, by S8's column room: its Easting typed in Arabic-Indic digits
is refused, so the column keeps the glyph's room and every Easting value ends 20 logical px earlier. The other 28 states are byte for byte the same. Round 5's sheet is kept as `ws7/r6/SHEET-round5.md`.
**Round 5** answered the third stage-5 review on #147 (round 4 at 8085c4c):
S1-S5 and the six optionals (the file split waits for stage 7); see "What round 5 changed". Every picture is drawn again (glyph placement
changed in every state with a glyph, S2). Round 4's sheet is kept as `ws7/r5/SHEET-round4.md`.
Round 4 answered the second stage-5 review on #147 (round 3 at bcfe10c): N1-N4,
N6-N11, N13, O3 and O5; N7 is drawn as a choice for the owner; N5 (the Excel check) and N12 (100 % and 200 %) stay open, below.
Round 3 answered the first review (issuecomment-7762206181), items 1-6 and 9-29; items 5-8 are drawn as options for the owner, not picked. Drawn through the gallery's own capture (`mbi.gallery.exe --capture`), 2026-12-16,
Windows 26300, one monitor at **150 %**, process DPI awareness *System* (Excel's manifest).
**The window frame is not built yet (W-S6 is held):** the grid is drawn alone in a plain WinForms form; its title bar is Windows', not the window's.

- `*.png`: one image per state (47; new in round 8: `Piles-a-conflict-cleared-by-the-user-s-edit` and
  `Preferences-a-choice-cell-s-glyph-cleared-current`; new in round 6: `Preferences-a-choice-cell-with-a-glyph-current`, S7), **light above, dark below; page widths 320, 600, 720, 960 logical px** (see "Widths"). New in round 4:
  `Piles-a-re-read-while-edits-wait` (N1, O5), `Piles-a-waiting-cell-selected` (N3), `Piles-row-roles-{A,B,C}-role-rows-selected` (N3),
  `Piles-contrast-theme-simulated` (N4, light only, see below), `Piles-an-Arabic-pile-mark` (N6), and N7's two places at 320 and 600.
- `compare/`: the owner's choices, captioned with Contrast.cs numbers:
  `compare-row-roles.png` (A / B / C, items 5-8; captions corrected, N2), `compare-row-roles-selected.png` (the same with role rows
  selected, N3), `compare-delete-place.png` (where the × stands at 320 and 600, N7), `compare-delete-x-Piles.png`,
  `compare-delete-x-Preferences.png` ((a) / (b), item 6/21).
- `raw/`: the 364 raw pictures of the grid and the 8 of the dialog family (372, every one settled; round 9), `markers.md` and `capture.json`.

**Pack: Clay** (clay.light / clay.dark), Oxygen `dist/csharp` at d242716c, copied unchanged into `tools/gallery/Oxygen/`; no hex typed.
Data: RebarX concept page v19 through `InMemoryTableStore` → `TableReading.Read`.

## Classes

S = Supabase at 86c813ec · T = native / translated (profile §3, D16) · R = rules document (owner #147's answers) · M = mandate ·
N = no source recorded (needs the owner) · **departure** = drawn as an option against S. **[words pending #296]** = the window's words are
#296's (paused); **[words pending #577]** = a column's description has no home in ColumnSpec yet.

| Element | Class (item 16) |
|---|---|
| Row height 28 logical px | R (owner #147) |
| Number format per column ("0.000", "0.00"), right-aligned | R |
| Italic for an inherited or derived value | R |
| Row roles, option A (tint behind the row) | departure from S (Supabase tints rows, but at its own roles; Clay lacks them, see below) |
| Row roles, options B and C | N (the session's own mapping into Clay) |
| `SetWindowTheme("DarkMode_Explorer")` on the grid and its scrollbars | N (undocumented class name, used by Explorer) |
| Delete × (a) Windows' button cell | T |
| Delete × (b) flat, 26 px, rounded-md | departure (sizes from S, below) |
| Row menu "Delete row", "Show in sheet" (Windows' ContextMenuStrip in the pack's popover colours) | T; "Delete row" = S `RowContextMenu.tsx@86c813ec:124-126` |
| Choice column = Windows' `DataGridViewComboBoxColumn` | T |
| Selection: Windows' Highlight / HighlightText, set explicitly (N3) | T: Clay has no selection role (no token for one in Oxygen's copies at d242716c); D16 keeps selection native |
| A selected row's edge on a 2-px gutter in its row's colour; a selected waiting cell keeps its fill, framed 2 px in Highlight (HighlightText where Highlight is under 3:1 on the fill: dark) | N (the session's own composition, so every cue keeps its measured contrast under selection) |
| Contrast theme: `SystemColors` only, no tint, role colour, waiting fill, flat × or dark native parts; added row = 2-px WindowText edge, waiting cell = **2-px WindowText frame set 2 px in from the grid lines** (round 5, S4; round 4: a 1-px frame on the cell's edge, which merged with the 1-px WindowText grid) | T for the colours (D16 keeps the contrast themes native); N for the two shapes |
| Delete × place: (a) frozen after the key / (b) trailing, the row menu as fallback (N7) | for the owner: `compare-delete-place.png` |
| Key column frozen (Pile; Type on PileTypes) | T |

## Sources (item 22)

- **Skeleton:** shadcn `Skeleton` = `animate-pulse rounded-md bg-muted` (`packages/ui/src/components/shadcn/ui/skeleton.tsx@86c813ec:4`);
  bar height 16 px = `h-4` in `skeleton-demo.tsx:8`; inset 8 px = the grid loader's `p-2` (`GenericSkeletonLoader className="w-full top-9 absolute p-2"`,
  `Grid.tsx:288`). Drawn static: the pulse is not drawn.
- **`rounded-md` at the pin:** Tailwind ^4.2.4, no radius override found in the pin's theme → `rounded-md` = 6 px, `rounded-sm` = 4 px.
  Round 2 drew 4 px; round 3 draws 6 px.
- **Flat ×:** Button size `tiny` = `h-[26px]` (`packages/ui/src/lib/constants.ts:61`), Button base `rounded-md`.

## Widths (item 23)

Computed by `WidthShare(width, sidebar 320, side pane 320)` and `WindowSizes` (MinimumWidth 600, SidebarHiddenUpTo 700, PageFloor 320);
the sidebar and side pane are Fluent's 320 approved on #181 (W-S5) — no constant holds them in code yet.

| Window (stage 3) | Both panels open | One panel open | Drawn |
|---|---|---|---|
| 600 | 320 (sidebar hidden at ≤ 700, side pane 280 → floor) / 600 with the side pane closed | 600 | 320, 600 |
| 1040 | **720** | 400 | 720 |
| 1280 | **960** | 640 | 960 |

The computed widths differ from round 2's 320/600/960 at 1040 (720), so 720 is drawn as well. The page's shortest height is
400 − 45 (top row) − 40 (status line) = **315**, drawn as "Piles, at the page's shortest height". **100 % and 200 % keep the stage open:**
this machine has one display at 150 %; drawing them needs a display at those scales.

## Not drawn (item 15), with the reason

| State | Why |
|---|---|
| The workbook closed; a failed read's banner | The page's and the window's (frame W-S6 held); the grid has no such state of its own |
| 100 % and 200 % (N12, open) | Need a display at those scales (see Widths). `Waits on #172: a display at 100 % and 200 %` |
| A real Windows contrast theme | The gallery changes no Windows setting. `Piles-contrast-theme-simulated` runs the editor's contrast-theme path by a flag (`ContrastThemeEditor` overrides `HighContrast`), so it is drawn in **this machine's `SystemColors`, which are not a contrast theme's**; a real one (Aquatic, Desert, Dusk, Night sky) needs Windows Settings > Accessibility > Contrast themes (profile row 117) |
| Tooltips | A scripted capture opens no hover; their words are in the UIA read below |
| The native ×'s hover and pressed | Windows tracks them from the real pointer |
| The skeleton's pulse | Static capture |

Drawn in round 4: **Arabic text** (N6). Pile is a free-text key, so a project can mark piles in Arabic; round 3's reason ("no column holds
text") was wrong. `Piles-an-Arabic-pile-mark` adds a sixth pile at B-03's place marked «خ-١» (Arabic khah, a hyphen, Arabic-Indic one;
made for the state, no record holds an Arabic mark yet), its Easting typed as ٥١٢٣٤٧٫٤٠ (512347.40 in Arabic-Indic digits), which Excel
keeps as text: refused, `Error: 'Easting' needs a number, not the text '٥١٢٣٤٧٫٤٠'.` (the row header and the cell carry it; UIA read
below). At 320 Pile stays in view (frozen). The grid stays left to right and the text is laid out by Unicode bidi (#566): in a
left-to-right cell the mark shows **«١-خ»** read left to right, its logical order kept; the editor shows the Arabic digits right-aligned (O3).

Drawn for item 15: selection and focus (cells selected, focus on a delete ×), the row menu open, a header missing (Toe), a refused delete,
partly written, re-keyed rows, waiting ended, read-only workbook, theme changed while open (opened in the other theme and switched: the light
row is "opened dark, now light", the dark row "opened light, now dark"), the page's shortest height.

## PR #555 mapping (item 25, corrected for N9) — the editor's API against #555's model, without referencing its types

Read from `gh pr view 555` / `gh pr diff 555` (SH-2 t4, OPEN, head 9a8de28): `EditService.Submit(EditBatch) → EditTicket`
{`Status` Written / Waiting / Refused, `Refusal`, `WaitingFor` Busy / Locked / Queued, `Problems`, `Detail`, `PartlyWritten` (bool)};
events `ModelChanged(ModelChange {Origin, Tables, Rekeyed: KeyChange})` and `PendingEnded(EditTicket)`; `KeyChange {TableId, OldKey,
NewKey, SheetRow}`, both keys **strings**. #555 is not changed here.

| #555 | TableEditor (signatures as the code has them) |
|---|---|
| `EditBatch.Set(tableId, RowRef, header, value)` | `CellEdited(CellEditedEventArgs {Row, Header, Before, After})` for one cell; `EditsCommitted(EditsCommittedEventArgs {Edits, Inserted})` for a paste or a Delete over cells: one batch |
| `EditBatch.InsertRow(tableId, position, values)` | `TableEditorRow InsertRow(IReadOnlyDictionary<string, CellValue> values, int position = -1)` for the page's "Add pile"; rows a paste adds past the end come as `EditsCommitted.Inserted` |
| `EditBatch.DeleteRow(tableId, RowRef)` | `DeleteRequested(RowDeleteEventArgs {Rows})` (×, row menu, Delete on selected row headers; several rows in one event) |
| `EditTicket.Status == Waiting` (`WaitingFor` Busy / Locked / Queued) | `bool SetPending(row, header, bool pending)` / `bool SetRowPending(row, RowPending)` ("Waiting for Excel", announced once) |
| `PendingEnded(EditTicket)` | `bool EndPending(row, header)` / `bool EndRowPending(row, int sheetRow)` |
| `EditTicket.Status == Refused` with `Refusal == Conflict` | `bool ShowConflict(row, header, CellValue excelValue, string message)`; a refused delete `bool ShowRefusedDelete(row, string message)` |
| `EditTicket.PartlyWritten == true` (a flag on a refused ticket, not an event) | `void ShowPartlyWritten()` — no arguments: the written parts are ended and the refused part shown by the calls above first; this only says so once |
| `ModelChanged` with `Rekeyed` (`KeyChange`) | `bool Rekey(TableEditorRow row, IReadOnlyDictionary<string, CellValue> values, int sheetRow)` |
| "an inserted row checks only its non-blank values" | `PasteText` checks only the pasted values of an inserted row |
| An answer for a row a re-read no longer holds | returns `false`, no exception (item 2b); for a row the read found again it lands (N1) |

**Open question (N9), to settle with SH-2:** #555's `KeyChange` carries the new key as a **string** (`NewKey`), while `Rekey` needs the key
cells' **values**: a two-column key such as LongitudinalZones' (Type, No.) is one display string ("P1 / 3") but two cells, one of them a
number. Either #555's `KeyChange` carries the key's values (or the row, from `EditService.Current`), or the window reads the row's values
from `Current` by `SheetRow` before it calls `Rekey`. Which side turns a key into values is not decided.

## Placeholders (item 18) — transcription

Every borrowed sentence is gone. The editor's own words (`TableEditorWords`) are `[words pending #296]` except "Error:", "Warning:",
"Delete row", "Show in sheet" and "Waiting for Excel" (the last from STATIONX-DESIGN.md l.1404, "waiting for Excel"). The column
descriptions (round 2: concept v19 PDESC) are `[words pending #577]`. The A-03 warning (round 2: the Issues.cs:210 doc comment, never a
product string) is `[words pending #296]`. Product words kept: `TableReading.CheckCell` ("'Easting' needs a number, not the text …"),
`InMemoryTableStore` ("… no longer holds the value the window saw.", "The key 'B-02' is no longer on row 9.") and the read's
"The table has no column 'Toe', so its cells are read as empty."

## Contrast (Contrast.cs, printed by `TableEditorContrastTests`; text rule 4.5, edge/glyph rule 3)

| What | Clay light | Clay dark |
|---|---|---|
| (A) added text / edge (border-info) | 15.25 / 3.21 | 12.10 / 3.29 |
| (A) deleted text (struck) | 13.55 | 11.07 |
| (A) error / warning text | 16.15 / 16.18 | 13.26 / 13.22 |
| (A) tint against bg (no rule) | 1.08-1.29 | 1.09-1.30 |
| (B) added: info text = edge | 5.48 | 6.29 |
| (B) deleted / error: destructive-600 | 8.69 | 6.13 |
| (B) warning: warning-600 | 8.40 | 6.36 |
| (C) text (foreground) | 17.50 | 14.39 |
| (C) edges added / deleted / error / warning | 3.68 / 5.92 / 5.92 / 5.75 | 3.91 / 3.80 / 3.80 / 3.89 |
| Waiting cell, warning-600 on warning-300 @ 0.75 | 7.86 | 5.07 |
| Flat × rest / hover / pressed | 10.34 / 9.39 / 8.89 | 8.31 / 7.04 / 5.97 |
| Flat × off (exempt) | 4.58 | 5.38 |
| Dark header text, foreground on secondary | — | 12.55 |
| Dark header edge (input on secondary) vs rows / vs header (item 29) | — | **3.28** / **2.86** |
| Row menu text / on hover | 18.43 / 16.75 | 12.55 / 10.49 |
| Row menu item off (exempt) | 4.82 | 4.69 |
| Row menu edge (border on popover, no rule met) | 1.29 | 1.70 |
| Skeleton, muted on bg (no rule) | 1.10 | 1.18 |
| **Round 4, under selection (N3)** | | |
| Selected text, HighlightText on Highlight (Windows' own pair, T) | **4.499** (prints 4.50; just under 4.5) | 4.499 |
| (A) added edge on its gutter / on Highlight without one (round 3) | 3.21 / 1.16 | 3.29 / 1.16 |
| (B) edges on their gutter: added / deleted / error / warning | 5.48 / 8.69 / 8.69 / 8.40 | 6.29 / 6.13 / 6.13 / 6.36 |
| (B) the same edges on Highlight without a gutter (round 3) | 1.28 / 2.04 / 2.04 / 1.97 | 1.87 / 1.82 / 1.82 / 1.89 |
| (C) edges on their gutter: added / deleted / error / warning | 3.68 / 5.92 / 5.92 / 5.75 | 3.91 / 3.80 / 3.80 / 3.89 |
| (C) the same edges on Highlight without a gutter (round 3) | 1.16 / 1.39 / 1.39 / 1.35 | 1.16 / 1.13 / 1.13 / 1.15 |
| Gutter (the row's colour) against Highlight (no rule) | 4.27 (B, C), 3.72 (A added) | 3.37 (B, C), 2.83 (A added) |
| Selected waiting cell: text kept on its fill / frame on its fill | 7.86 / **4.00** (Highlight) | 5.07 / **12.09** (HighlightText; Highlight would be 2.69) |
| Error glyph #FF0000 on a selected row's header | **2.80** (Windows' visual-style header, #BCDCF4 sampled from the raw PNG) — see findings | 3.31 (the pack's header keeps its colour) |
| **Round 5, the error glyph (S3)** | | |
| Glyph on a **selected cell**: the red disc on Highlight / its white "!" on the disc | **1.13** (1.125: the review's 1.12; Contrast.cs prints 1.13) / **4.00** | the same: Highlight in both |
| Glyph on a selected row's **header**: the disc on the header / its "!" on the disc | 2.80 / **4.00** | 3.31 / **4.00** |

**The measure used (S3), answered from the source for the owner to review:** the glyph is measured by its inner mark, the white "!"
on the red disc. WCAG 2.2 Understanding SC 1.4.11 measures a graphical object by the parts needed to understand it; the "!" is
that part, and it is 4.00:1 against the disc it sits on (≥ 3) wherever the glyph is drawn. The disc against what is under it (1.13 on
a selected cell, 2.80 on a light selected header) is reported, not ruled. So no flat light header is needed for the glyph.
Printed by `TableEditorContrastTests.The_error_glyph_is_read_by_its_mark` (Windows' red by name, Windows' Highlight from `SystemColors`).

**Error glyph on the row header (item 20), sampled from the raw PNGs** (`raw/…an-error-row-and-a-warning-row-{light,dark}-600.png`,
the glyph's 11-px red disc at x 83): Windows' glyph is pure #FF0000 — **dark: on #30302E = 3.31:1** (passes 3); light: on #FFFFFF = 4.00:1.

**Where Clay lacks a role (items 5-8):** no success role and no info-200/300/600 (only info, info-foreground, border-info), so "added" borrows
info in all three options; brand-200…500 are the orange itself (round 2's orange added row is dropped). Destructive has one role for both
"pending delete" and "error", so in B and C they are told apart only by the strike-through and the row-header glyph.

## UI Automation read (items 3, 4, 24; round 4: N10, N11, N13) — **gallery only** (N5)

**Gallery only:** this read and the announcements are proven in the gallery's own process, not in Excel. They are checked in Excel's
development build before stage 7 (N5, waits on H1 task 8). Full read: `ws7/uia/uia-out.md` (round 3's kept as `ws7/r4/uia-out-round3.md`).

Read with `System.Windows.Automation` from a worker thread while the form pumps (as a screen reader in another process would), with a
scratchpad console referencing the gallery; notifications through `AccessibleObject.RaiseAutomationNotification` (present in the 4.8 GAC
System.Windows.Forms, checked by reflection).

| Element | Name (round 4) | Value | HelpText | Notes |
|---|---|---|---|---|
| A row | "A-02" (round 3: "Row 1") | | | N11: `TableGridRow`; a table without keys keeps Windows' "Row 0" (Preferences, row header hidden) |
| A row header | "A-02" (round 3: "Row 1") | | its glyph's words | N11 |
| Normal cell | "Easting, A-01" (round 3: "Easting Row 0") | "512340.200" | "" | Edit; Invoke, Value, GridItem, TableItem |
| Two-column key (LongitudinalZones) | "From, P1 / 1" | "0" | "[words pending #296]" | the key as `TableReading.DisplayKey` shows it |
| Arabic key | row "خ-١"; "Easting, خ-١" | "512347.400" | "Error: 'Easting' needs a number, not the text '٥١٢٣٤٧٫٤٠'." | N6 |
| A table without keys (Preferences) | "Cover" (header only) | "75" | "" | |
| The × column's header | **"Delete"** (round 3: "") | | | N13 |
| × on | "Delete row A-01" (LongitudinalZones: "Delete row P1 / 1") | "×" | "" | Button, Enabled |
| × off (Preferences) | "Delete row" (no key) | "×" | "[words pending #296]" | State Unavailable; DefaultAction ""; DoDefaultAction raised **0** deletes |
| Cell with ErrorText (B-01 Type) | "Type, B-01" | "" | "Error: 'Type' is empty." | Row header "B-01" carries the same HelpText |
| Row warning (A-03) | row header "A-03" | | "Warning: [words pending #296]" | |
| Missing header (Toe) | "Toe" | | "Warning: The table has no column 'Toe', so its cells are read as empty." | |
| Inherited italic (P1 Cover) | "Cover, P1" | "75" | "[words pending #296]" | |
| Waiting cell | "Easting, A-02" | "512343.850" | "Waiting for Excel" | |
| After a re-read while edits wait (N1, O5) | "Easting, A-02" / "Northing, A-01" | "512343.850" / "2731118.450" | "Waiting for Excel" / "Error: 'Northing' needs a number, not the text '2731 118.45'." | kept across `Bind` |
| Added row cells (B-03) | "Pile, B-03" | | "[words pending #296]" | |
| Deleted row cells (B-02, waiting) | | | "[words pending #296] [words pending #296]" | the deleted row's words, then why it is read-only (N10) |

Announcements (UIA notification, kind Other, ImportantMostRecent), all raised:
refusal "Error: 'Easting' needs a number, not the text '512 343.80'."; conflict "Error: 'Easting' on row 6 no longer holds the value the
window saw."; waiting "Waiting for Excel"; refused delete "Error: The key 'B-02' is no longer on row 9."; partly written and paste refused
"Error: [words pending #296]"; round 4: a paste or a clear over a row waiting to be deleted "[words pending #296]" (N10).

Behaviours exercised: Escape after a refusal clears the cell's and the row's glyph and restores 512343.800 (item 1); a paste of two lines
from B-02 gives one `EditsCommitted` with 2 edits and 1 inserted row (Pile=B-03, Type=P2); a bad second line raises one `PasteRefused`
naming Easting on A-02, line 2; a bad line in a row it would add names "(inserted)"; **round 4, N1:** after a read without A-01, an answer
for A-02 (found again) lands (`SetPending` True) and one for A-01 (gone) returns False with no exception; **N10:** B-02 waiting to be
deleted is `ReadOnly`, `BeginEdit` False, a paste over it refused ("PasteRefused: header Easting, row B-02, line 1: [words pending #296]"),
Delete over its Toe announced "[words pending #296]" and Toe still -25; Delete on A-03's selected row header raises `DeleteRequested: A-03`;
Delete over two cells is one batch; Ctrl+0 clears a cell, and on the required key Pile shows "Error: 'Pile' is empty, so the row has no
key."; `InsertRow` moves the current cell to the new row's Pile; `Typed("12")` stays Text in Pile and is a Number in Easting (item 28);
frozen = Pile; Preferences has no row header (item 17).

**N7, measured by the same console at this display (logical px):** row header 32, Pile 35, × 32. (a) after the key: frozen 67 (Pile, ×);
at 320 the scrolling part is **221** of the 283 the other columns need; the × in view at every scroll. (b) trailing: frozen 35 (Pile); at
320 the scrolling part is **253** of 315; the × is **out of view** at scroll start. At 600 both fit without scrolling (501 / 533 of 283 / 315).

## What round 4 changed in the code (mbi.platform, the gallery, Gallery.Tests)

- **N1, O5:** `Bind` pairs each read row with the row the grid showed (`MatchRead`: by key; then an added row under the key it was added
  with; then by sheet row, **round 5: only where both keys are blank**, S1) and keeps the same `TableEditorRow`, so its waiting cells (with the values the window sent), its wait to be
  deleted and a refusal's glyph stay, and a late answer still lands. An added row the read now holds is shown once, as the table's.
  Round 4 did not carry a conflict's glyph (`ShowConflict`) or a refused delete's (`ShowRefusedDelete`); round 5 does (S5, below).
- **N8:** `Restore` finds the row it kept, else its key, else, for a blank key, its sheet row.
- **N10:** a row waiting to be deleted is `ReadOnly`; a paste over it is refused whole (`PasteRefused`, announced) and a clear is refused and
  announced, both with `TableEditorWords.DeletingRowLocked` = "[words pending #296]"; its cells' tooltip says the same.
- **N11, N13:** `TableGridRow` (the row), `TableRowHeaderCell`, `TableTextCell`, `TableChoiceCell` and `TableColumnHeaderCell` override `Name`.
- **O3:** a number cell's editor is right-aligned (`TextBox.TextAlign`), a text cell's left-aligned.
- **N3:** selection colours set explicitly to Windows' (T); a selected row edge keeps a 2-px gutter in its row's colour; a selected waiting
  cell keeps its fill with a 2-px frame (`SelectionFrame()`); a selected row's header keeps its colours where the pack draws headers.
- **N4:** `protected virtual bool HighContrast => SystemInformation.HighContrast`; `SystemEvents.UserPreferenceChanged` re-applies the colours
  while open.
- **N7:** `DeletePlace { Trailing, AfterKey }`; a paste never counts the × column, wherever it stands.

## What round 5 changed (the third review's S1-S5 and optionals; mbi.platform, Gallery.Tests)

- **S1:** `MatchRead` pairs a read row with the old row on its sheet row only when both keys are blank. A read row under another key is a
  new row: A-01 waiting, then the read holds Z-09 at A-01's sheet row → Z-09 is a new row with Excel's values, A-01's waiting cells are
  dropped, and a late answer for A-01 (`EndPending`, `ShowConflict`) returns false. Test: `A_read_row_under_another_key_on_a_waiting_rows_sheet_row_is_a_new_row`
  (with the blank-to-blank case still paired).
- **S2:** the cause was not only the order. Windows draws a cell's error glyph at the trailing end of the *padded* content, so the glyph's
  padding moved the glyph onto the last digit in every state with a cell glyph (a conflict, a refusal, a read's finding), not only after a
  re-read. The editor now paints such a cell in two passes (`PaintParts`): the text inside the padding, then the glyph without the trailing
  padding, in the room the padding keeps. `FitColumns` gives every glyphed cell its room again after Windows' own sizing.
  Test: `After_a_reread_a_glyphed_cells_column_is_at_least_its_preferred_size`. Redrawn: every state (`Piles-a-re-read-while-edits-wait` among them).
- **S3:** the glyph's numbers and the measure, in the contrast table above; `compare-row-roles-selected.png`'s captions carry the
  selected-cell number.
- **S4:** under a contrast theme the waiting cell's frame is 2 px wide, 2 px in from the grid lines; the cell keeps room for it each side
  (padding, its column widened). Test: `Under_a_contrast_theme_a_waiting_cells_column_keeps_room_for_its_inset_frame`. Redrawn:
  `Piles-contrast-theme-simulated` (A-02's Easting).
- **S5:** Excel's refusing answers (`ShowConflict`, `ShowRefusedDelete`) are kept in their own store, by `TableEditorRow` and header,
  apart from a read's findings; `RestoreWaits` shows them again on rows the read found again (a row it did not find loses them). They go
  on the user's next edit of that cell (typing, paste, clear), or of any cell of the row for the row's own answer, or the user's next
  delete of the row; `ClearFindings` clears them. Test: `Excels_refusing_answers_stay_across_a_reread_until_the_users_next_edit`.
- **Optionals:** a clear over a row waiting to be deleted is refused as a paste is ("Error:" first, on the cell's glyph, announced);
  `SystemInformation.HighContrast` is read once and read again on `UserPreferenceChanged`; `DeletePlace.AfterKey` with LongitudinalZones'
  From/To **broke** when the × was placed before the derived columns were added (From and To stood between the × and Length); the
  columns are now laid out on screen in full each time (`PlaceDelete`), tested in both orders
  (`The_delete_column_after_the_key_stands_before_derived_columns_in_either_order`); an edit open on a row the window marks deleted is
  cancelled, not sent (it already was: round 4's `EndEditing` cancels; now pinned by `An_edit_open_on_a_row_the_window_deletes_is_cancelled_not_sent`).

## What round 6 changed (the fourth review's S6-S8 and optionals; mbi.platform, the gallery, Gallery.Tests)

Code at 4d90f0f; test logs `ws7/r6/test-<project>-4d90f0f.log`, capture log `ws7/r6/capture-4d90f0f.log`, all run on that commit.

- **S6:** `TableTextCell` and `TableChoiceCell` override `GetErrorIconBounds` with `TableEditor.GlyphStyle`, the style `PaintParts`
  draws the glyph with (its trailing padding only the contrast theme's frame). `ErrorIconBounds` is now where the glyph is drawn, so
  Windows shows the message over the glyph and nothing of it over the digits. Test: `A_glyphs_tooltip_shows_over_the_drawn_glyph_and_not_over_the_value`
  (the bounds lie in the column's glyph room, the red disc of a render lies inside them, and the reviewer's probe2, leave, enter and move
  through `OnCellMouseMove`, gives the message at the glyph's centre and not 10 px left of the room). Red on bc3d781: bounds X=48 in a room
  from X=64.
- **S7:** the current choice cell, which shows Windows' drop-down arrow (`DisplayStyleForCurrentCellOnly`), is drawn in one pass with the
  glyph's padding: Windows lays its text, its glyph and its arrow side by side, the arrow at the cell's end, the glyph left of it. Other
  cells keep the two passes. New state `Preferences-a-choice-cell-with-a-glyph-current` (Ring distribution, current, an error). Test:
  `A_current_choice_cells_glyph_stands_clear_of_its_drop_down_arrow` (the glyph's bounds and Windows' arrow area,
  HorizontalScrollBarThumbWidth at the content's end, do not intersect; the render has its red only inside the bounds, none in the arrow
  area, and the arrow's grey chevron there; the tooltip shows over the glyph). Red on bc3d781: the red was drawn at X=136, its bounds at X=116.
- **S8:** the glyph's room is the column's: while any cell of a column shows a glyph, the column's `DefaultCellStyle.Padding` keeps 20
  logical px at the trailing side, so every value ends at one x; the column widens to its widest cell with the room. The room is kept once
  given (corrected in round 7; round 6 took it back when the column had no glyph left, which moved every value 20 px; see "What round 7
  changed"); only the column's next layout, `FitColumns` (a re-read, a DPI or font change), or the rows cleared take it back. A cell's own padding is now only the contrast theme's frame,
  with the column's room added. Test: `A_glyphed_columns_right_aligned_values_share_one_right_edge` (every Easting cell inherits the same
  padding, a render's text ends at one x on all five rows; in round 7: after `ClearFindings` the padding stays, after the next `Bind` it is 0). Red on bc3d781 (padding 20 against 0).
  Raw pixels of `Piles-a-conflict-row`, 600, Easting: the text ends at x=308 on all five rows in light and x=307 in dark (round 5: A-02's
  glyphed 512344.000 ended at 308, the other rows at 326 or further, the end of the sampled span). Redrawn: the conflict, re-read, value-refused and error-row states, and every
  state with a glyph; `compare-row-roles.png` and `compare-row-roles-selected.png` rebuilt (their pictures changed; the delete-x and
  delete-place comparisons did not).
- **Optionals:** `ws7/r5/zoom-conflict.png` deleted; the logs carry the commit in their names (above); a caller's note below.
- **A caller's duty:** `EndPending`, `EndRowPending` and `ShowConflict` return false when the row is no longer in the table (a read under
  another key took its sheet row, S1, or it was deleted). The answer then has nowhere to show, so the caller must tell the user itself,
  for example in the page's message area: which row the late answer was for, and what Excel said.

## What round 7 changed (the fifth review's should fix and two optionals; mbi.platform, Gallery.Tests)

Code at 473a7e0; test logs `ws7/r7/test-<project>-473a7e0.log`, the new tests red on 4d90f0f in `ws7/r7/red-on-4d90f0f.log`. (Corrected
in round 8: `ws7/r7/capture-473a7e0.log`, cited here before, is empty, as is round 6's `ws7/r6/capture-4d90f0f.log`: the gallery writes
nothing to its console on a good run, and those runs kept neither the exit code nor a summary. Round 7's own record of its run is
`ws7/r8/raw-r7/capture.json`, 356 scenarios, every one captured, at 2026-12-16T10:08:39Z. Round 8's log is a real one, below.)

- **Should fix, the room is kept:** in round 6, when a column's last glyph went (the user's edit clearing a conflict, a good paste
  replacing a refusal, a row with a glyph removed), `RoomForColumn` set the column's trailing padding back to 0 but kept the widened width:
  every value of the column moved 20 px right, and the next read narrowed the column, so the columns to its right shifted. Now
  `RoomForColumn(column, takeBack)` only grows the room while glyphs come and go; `FitColumns` (a re-read, a DPI or font change) and
  `ClearRows` call it with `takeBack: true` and lay the room out again. Test:
  `A_column_keeps_its_room_and_width_when_the_users_edit_clears_its_last_glyph` (a conflict on A-02's Easting, then the user types over it
  in the cell's editor: the other rows' values end at the same x in a render, Easting's width and Northing's left edge do not change, the
  padding stays; the next `Bind` takes the room back and the column narrows). Red on 4d90f0f: "Row 0's Easting ended at 59 and now at 79",
  the reviewer's probe numbers. The S8 test now expects the room kept after `ClearFindings` and gone after the next `Bind`.
- **Optional, the frame's room:** under a contrast theme, while a column holds a framed waiting cell, the column's room is the glyph's (if
  any) plus the frame's trailing width, and the framed cell's trailing padding is the column's room, so its value ends with the rest
  (round 6: the framed A-02 ended 5 px before the others, 64 against 69 in the probe). Test:
  `Under_a_contrast_theme_a_framed_cells_value_ends_with_the_rest_of_its_column` (framed alone, then with a conflict on A-01: every cell
  inherits one padding and a render's values end at one x). Red on 4d90f0f: "Easting keeps no room for the frame".
- **Optional, this sheet:** the round-6 lines above are corrected: S8's room is kept, not taken back; and the explanation of round 6's
  changed pictures (three by caret or focus, the Arabic mark by S8's room on its refused Easting).
- **Pictures:** every state captured again over `raw/`; by pixels against round 6 only `Piles-contrast-theme-simulated` changed (light,
  all four widths, 4,510 px each): Easting's values now end with the framed A-02's, the column's width unchanged. Its image is recomposed
  with `compose4.ps1`; no `compare/` image uses it, so none is rebuilt. The dialog family is unchanged.
- **Tests at 473a7e0:** Gallery.Tests 395, Modules.Tests 234, Platform.Tests 978, RebarX.UI.Tests 129, all passed (Release).

## What round 8 changed (the sixth review's should fix and two optionals; mbi.platform, the gallery, Gallery.Tests)

Code at 67e201b; test logs `ws7/r8/test-<project>-67e201b.log`; capture log `ws7/r8/capture-67e201b.log` (the command, start and end,
exit code 0, empty stdout and stderr, and capture.json's summary: 372 scenarios, 372 captured, 150 %, DPI awareness System); the new test
red on 473a7e0 in `ws7/r8/red-on-473a7e0.log`.

- **Should fix, a choice column takes no column room:** round 7 kept a column's glyph room after its last glyph went. On the current
  choice cell Windows lays its editing control, and in classic drawing its drop-down arrow, out inside the cell's padding, so after
  `ClearFindings` the arrow stood 20 px in from the edge with an empty strip after it (the reviewer's probe, `ws7/r7rev/out/choice-*.png`:
  ink at 148 of 170) and the open editor was 149 px wide in a 170-px cell. S8's column room exists only to line up right-aligned values;
  a choice is left-aligned. So `RoomForColumn` gives a choice column no room (`IsChoice`: its cell template is `TableChoiceCell`); a choice
  cell keeps its glyph's room in its own padding, as before S8 (`PadCell`); and once none of the column's cells has a glyph or a contrast
  frame, the column went back to the width it had before the first one widened it (`ChoiceWidthBack`; **removed in round 9**: it moved
  the next column, against round 7's ruling; the column now keeps its width until the next read). The current choice cell keeps round 6's single
  pass (S7, `PaintParts`), and the tooltip bounds (S6, `GlyphStyle`) are unchanged; number columns keep S8 and round 7's room.
  Test: `A_choice_cells_arrow_editor_and_width_come_back_when_its_glyph_clears` (renamed and changed in round 9, see there), drawn
  with visual styles (the gallery, Excel) and without (the reviewer's probe), light and contrast theme: after a glyph is set and cleared
  on the current Ring distribution cell, the last ink is as far from the cell's end as before the glyph, the column was as wide as before
  (round 9: as wide as with the glyph), the cell has no trailing padding, and the open editor's panel spans the cell. Red on 473a7e0, all four drawings, for example "Classic, light: the arrow's ink ends at 148 of 170,
  22 px from the edge, before the glyph 2; the column is 170 px, before the glyph 150; the cell keeps 20 px of trailing padding; the editor
  stands in {X=699,Y=19,Width=149,Height=27}, the cell is {X=699,Y=19,Width=170,Height=28}". With visual styles Windows draws the arrow at
  the cell's end whatever the padding, so there only the width, the padding and the editor were wrong. Still green: S6's tooltip test,
  S7's glyph-against-arrow test, S8's and round 7's number-column tests.
- **Optional, the capture log:** round 7's cited log is empty (corrected above); this round's is filled from the run itself.
- **Optional, two new states:** `Piles-a-conflict-cleared-by-the-user-s-edit` (the conflict on A-02's Easting, then the user types
  512344.5 in the cell's editor: no glyph, the column keeps its room and its width, every Easting value still ends at one x) and
  `Preferences-a-choice-cell-s-glyph-cleared-current` (Ring distribution given an error and cleared, then current: Windows' arrow at the
  cell's end; round 8 drew the column at its width before the glyph, and set the finding before the grid's handle existed, so the
  picture did not show the real path; round 9 draws it again).
- **Pictures:** every state captured again over `raw/` (round 7's kept as `ws7/r8/raw-r7/`), diffed by pixels (`ws7/r8/diff-r7-r8.txt`):
  the two new states; and seven states that changed by the moment of capture only, none holding a glyph in a choice column:
  `Piles-a-cell-being-edited` (23 px, a 2-px column: the caret), `Piles-an-Arabic-pile-mark`, `Piles-a-re-read-while-typing`,
  `Piles-value-refused-at-stage-1` (4 px each: the caret), `Piles-200-rows-scrolled` and `Piles-at-the-page-s-shortest-height` (320
  only, 262 to 294 px in the scroll bar's thumb column), `Preferences-choice-list-open` (683 px: the open list's border, blue against
  grey, as Windows draws it focused or not). `Preferences-a-choice-cell-with-a-glyph-current` is byte for byte the same (S7 unchanged).
  The nine images are recomposed with `compose4.ps1`; no `compare/` raw picture changed, so none is rebuilt. The dialog family is unchanged.
- **Tests at 67e201b:** Gallery.Tests 408, Modules.Tests 234, Platform.Tests 978, RebarX.UI.Tests 129, all passed (Release). Gallery.Tests
  grows by 13: the new test, and `ScenarioTests`' three checks (renders, settles at every size, markers) on the two new states
  in two themes each (12).

## What round 9 changed (the eighth review's should fix and one optional; mbi.platform, the gallery, Gallery.Tests)

Code at 3d0c878; test logs `ws7/r9/test-<project>-3d0c878.log`; capture log `ws7/r9/capture-3d0c878.log` (the command, start and end,
exit code 0, empty stdout and stderr, and capture.json's summary: 372 scenarios, 372 captured, 150 %, DPI awareness System); the changed
test red on 67e201b in `ws7/r9/red-on-67e201b.log`; the pixel diff in `ws7/r9/diff-r8-r9.txt` (`ws7/r9/pxdiff.ps1`).

- **Should fix, the choice column keeps its width:** round 8 gave a choice column back the width its glyph took the moment the last
  glyph or frame went (the user's pick clearing a conflict, `ClearFindings`): Ring distribution went from 170 to 150 and the next column,
  Spiral end turns, moved 20 px (the reviewer's probe, `ws7/r8rev/Probe9.cs`). Round 7 had ruled that nothing moves when the last glyph
  goes. Now the column keeps its width; the cell clears only its own padding (`PadCell`, unchanged); the width comes back only where
  `FitColumns` and `ClearRows` lay the columns out again, as for number columns. `ChoiceWidthBack` and `_choiceWidths` are removed;
  round 8's `IsChoice` stays (a choice column takes no column room), so the arrow still stands at the cell's end and the open editor
  still fills the cell. Test, renamed:
  `A_choice_cells_arrow_and_editor_come_back_and_its_width_stays_until_the_next_read_when_its_glyph_clears`, in the same four drawings:
  after the clear the column is as wide as with the glyph, the next column's x does not move, the arrow's ink is as far from the cell's
  end as before the glyph, the cell has no trailing padding, the open editor's panel spans the cell; and after the next `Bind` the column
  is as wide as before the glyph. Red on 67e201b in all four drawings, for example "Classic, light: the column is 150 px after the clear,
  with the glyph 170; the next column, Spiral end turns, moved from x 869 to 849".
- **Optional, the gallery state shows the real path:** `Preferences-a-choice-cell-s-glyph-cleared-current` set and cleared its finding
  before the grid's handle existed, so no column widened. Its interaction step now sets and clears the finding on the shown grid, as
  `Piles-a-conflict-cleared-by-the-user-s-edit` does; its marker reads "the column keeps the width the glyph took until the next read".
- **Pictures:** every state captured again over `raw/` (round 8's kept as `ws7/r9/raw-r8/`), diffed by pixels: one state changed by the
  code, `Preferences-a-choice-cell-s-glyph-cleared-current` (all eight pictures, 5,897 to 19,104 px: Ring distribution 30 px wider at
  150 %, its 20 logical px glyph room kept as width, the arrow at the cell's end, the columns before it shifted with the scroll); and three
  by the moment of capture only, as in round 8: `Piles-200-rows-scrolled` and `Piles-at-the-page-s-shortest-height` (320 only, 262 to
  294 px in the scroll bar's thumb column, x 512-522), `Preferences-choice-list-open` (683 px: the open list's border). The four images are
  recomposed with `compose4.ps1`; no `compare/` raw picture changed, so none is rebuilt. The dialog family is unchanged.
- **Tests at 3d0c878:** Gallery.Tests 408, Modules.Tests 234, Platform.Tests 978, RebarX.UI.Tests 129, all passed (Release).

## Findings left for the owner or a later stage

- **N3, answered in round 5 (S3):** in light, Windows draws the row headers (visual styles) and paints a selected row's header its own
  light blue (#BCDCF4, sampled); the glyph's disc on it is 2.80:1, and on a selected cell 1.13:1. The glyph is measured by its "!" mark
  (4.00:1, WCAG 2.2 Understanding SC 1.4.11), so the headers stay native (D16); for the owner to review at stage 6.
- **New (N3):** Windows' own selection pair, HighlightText on Highlight, is 4.499:1, just under 4.5. It is Windows', kept native (T).
- **N6:** in the left-to-right grid an Arabic mark shows «١-خ» read left to right. That is the correct Unicode bidi result for the logical
  «خ-١» in a left-to-right cell (Unicode UAX #9: the Arabic-Indic digit counts as right-to-left for the hyphen between it and the letter,
  rule N1, so the whole mark is one right-to-left run, shown reversed inside the left-to-right cell), not a fault. #566 only decides whether to offer a right-to-left grid.
- **New (N4):** the contrast-theme picture is a simulation (see "Not drawn"); its two shapes (added edge, waiting frame) are the session's own (N).
- At 320 with (b), the × column is out of view once the grid is wider than the page: `DataGridView` freezes leading columns only. The key
  stays in view (frozen); the row menu (right-click, Apps, Shift+F10) and Delete on a selected row header reach delete from anywhere.
  (a) is drawn beside it for the owner (N7, `compare-delete-place.png`).
- The warning row's glyph is Windows' red error glyph (one glyph for both); only the words ("Warning:") and the row role tell them apart. In
  (A) the error and warning rows look the same; only the tooltip and Narrator tell them apart. In (B) and (C) they differ by hue only (N2).
- Selection is Windows' highlight blue in both packs (Clay has no selection role, T); the choice list's drop-down in dark is Windows' list.
- Option (a)'s × stays white in dark, also in the read-only (off) state.
- The row menu's edge does not reach 3:1 in either pack (1.29 / 1.70); the menu's shadow carries its edge.
- **New (round 6, S7):** on the current choice cell Windows draws its focus rectangle around the text and the glyph, so the glyph's right
  edge touches the dotted line (`Preferences-a-choice-cell-with-a-glyph-current`, raw light 600); Windows' own layout, kept (T).
- **Open:** N5 (the Excel check of the UIA read and the announcements, before stage 7; waits on H1 task 8); N12 (100 % and 200 %;
  `Waits on #172`).
