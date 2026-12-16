using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Windows.Forms.VisualStyles;
using mbi.platform.editing;
using mbi.platform.window;
using mbi.rebarx.ui;
using mbi.window.core;

namespace mbi.gallery
{
    /// <summary>
    /// W-S7's states of the editable grid (#147), each in the light and the dark theme, on RebarX's six tables, at the page's
    /// widths <see cref="WidthShare"/> gives the window's sizes (<see cref="PageWidths"/>), 400 high. The window's frame is
    /// not built yet (W-S6 is held), so the grid is drawn alone, in a plain form. The row roles are drawn in (A) only so
    /// that each state has one; the owner chooses between (A), (B) and (C) on the comparison.
    /// </summary>
    public static class TableEditorScenarios
    {
        public const string Surface = "TableEditor";

        private const int PageHeight = 400;

        /// <summary>
        /// The page's shortest height: WindowSizes.MinimumHeight less the top row and the status line, "at it the page keeps
        /// 315" (WindowSizes.cs).
        /// </summary>
        public const int ShortestPageHeight = WindowSizes.MinimumHeight - WindowSizes.TopRowHeight - WindowSizes.StatusLineHeight;

        /// <summary>
        /// The sidebar's and the side pane's widths: Fluent's 320, which the owner took for both on #181 (W-S5,
        /// «بلا قياس: قيم Fluent»); <see cref="WindowSizes"/> holds no default for either yet.
        /// </summary>
        public const int SidebarWidth = 320, SidePaneWidth = 320;

        /// <summary>
        /// The page's width at each window stage 3 names, by <see cref="WidthShare"/>: the window at its minimum, 600, with
        /// the side pane open (the page's floor); the window at 600, 1040 and 1280 with the sidebar on and both panels
        /// closed, as a new window opens.
        /// </summary>
        public static IReadOnlyList<KeyValuePair<string, int>> PageWidths()
        {
            var floor = new WidthShare(WindowSizes.MinimumWidth, SidebarWidth, SidePaneWidth);
            floor.OpenSidePane();
            return new[]
            {
                new KeyValuePair<string, int>("window 600, side pane open", floor.PageWidth),
                new KeyValuePair<string, int>("window 600", new WidthShare(600, SidebarWidth, SidePaneWidth).PageWidth),
                new KeyValuePair<string, int>("window 1040", new WidthShare(1040, SidebarWidth, SidePaneWidth).PageWidth),
                new KeyValuePair<string, int>("window 1280", new WidthShare(1280, SidebarWidth, SidePaneWidth).PageWidth),
            };
        }

        /// <summary>The widths the delete column's place is drawn at for the owner (#147 N7): the page's floor and 600.</summary>
        public static readonly int[] DeletePlaceWidths = { 320, 600 };

        /// <summary>
        /// The page's widths (all of <see cref="PageWidths"/>, or the ones named) and a height in logical pixels, taken at
        /// the display's scale, as the window will be.
        /// </summary>
        public static IReadOnlyList<ScenarioSize> Sizes(int height = PageHeight, IReadOnlyCollection<int> widths = null)
        {
            int dpi = Native.SystemDpi() > 0 ? Native.SystemDpi() : 96;
            Func<int, int> scale = px => (int)Math.Round(px * dpi / 96.0);
            return PageWidths().Select(w => w.Value).Distinct().Where(w => widths == null || widths.Contains(w))
                               .Select(w => new ScenarioSize(w.ToString(), new Size(scale(w), scale(height)))).ToArray();
        }

        /// <summary>The Arabic-marked pile's Easting, 512347.40 (B-03's place on the concept page's grid), in Arabic-Indic digits and the Arabic decimal separator.</summary>
        public const string ArabicEasting = "\u0665\u0661\u0662\u0663\u0664\u0667\u066B\u0664\u0660";

        /// <summary>
        /// The concept page's piles and one more at B-03's place, marked «خ-١» (Arabic letter khah, a hyphen, Arabic-Indic
        /// one): a mark as an Arabic project writes it, made for this state; no record holds an Arabic mark yet.
        /// </summary>
        private static IReadOnlyList<CellValue[]> PilesWithArabicMark()
        {
            List<CellValue[]> rows = RebarXSamples.PilesRows().Select(r => r.ToArray()).ToList();
            CellValue[] row = B03().Values.ToArray();
            row[0] = CellValue.FromText(ArabicMark);
            rows.Add(row);
            return rows;
        }

        /// <summary>«خ-١».</summary>
        public const string ArabicMark = "\u062E-\u0661";

        public static IEnumerable<Scenario> All()
        {
            foreach (EditorTheme theme in EditorTheme.Both)
            {
                yield return Make("Piles, normal list", theme, () => Editor(RebarXTables.Piles, theme), null, null, h => new[]
                {
                    Whole(h),
                    Header(h, "Easting", "Header Easting (words only; tooltip [words pending #577])"),
                    Cell(h, 0, "Pile", "Text cell, left-aligned; Pile frozen"),
                    Cell(h, 0, "Easting", "Number cell, 0.000, right-aligned"),
                    Delete(h, 0, "Delete × (a): Windows' push button, name 'Delete row A-01'"),
                });

                yield return Make("Preferences, one row", theme, () => Editor(RebarXTables.Preferences, theme),
                    // Twelve columns run past every width: the grid is scrolled to its end, where the × is.
                    h => h.Editor.FirstDisplayedScrollingColumnIndex = h.Editor.Columns.Count - 2, null, h => new[]
                {
                    Whole(h),
                    Header(h, "Spiral end turns", "Header Spiral end turns (the last column); no row header"),
                    Cell(h, 0, "Spiral end turns", "Choice cell (drop-down), text, left-aligned"),
                    Delete(h, 0, "Delete × off (tooltip: [words pending #296])"),
                });

                yield return Make("Preferences, choice list open", theme, () => Editor(RebarXTables.Preferences, theme),
                    h =>
                    {
                        h.Editor.FirstDisplayedScrollingColumnIndex = h.Editor.Columns["Ring distribution"].Index;
                        Edit(h, 0, "Ring distribution");
                        var list = h.Editor.EditingControl as ComboBox;
                        if (list != null) list.DroppedDown = true;
                    },
                    h => (h.Editor.EditingControl as ComboBox)?.DroppedDown == true, h => new[]
                {
                    Whole(h),
                    Cell(h, 0, "Ring distribution", "Windows' combo box cell, its list open: the column's three choices"),
                });

                yield return Make("Preferences, a choice cell with a glyph, current", theme, () =>
                {
                    TableEditor editor = Editor(RebarXTables.Preferences, theme);
                    editor.SetFinding(editor.EditorRows[0], "Ring distribution", FindingKind.Error, TableEditorWords.Pending);
                    return editor;
                },
                    h =>
                    {
                        // #147 S7: the current choice cell shows Windows' drop-down arrow at its end; Windows lays out its
                        // text, its glyph and its arrow side by side, so the glyph stands clear of the arrow.
                        h.Editor.Focus();
                        h.Editor.FirstDisplayedScrollingColumnIndex = h.Editor.Columns["Ring distribution"].Index;
                        h.Editor.CurrentCell = h.Editor.Rows[0].Cells["Ring distribution"];
                        h.ShowFocusCues();
                    }, h => h.Editor.ContainsFocus, h => new[]
                {
                    Whole(h),
                    Cell(h, 0, "Ring distribution", "Current choice cell: text, glyph, then Windows' arrow, apart; tooltip over the glyph 'Error: [words pending #296]'"),
                });

                yield return Make("Preferences, a choice cell's glyph cleared, current", theme, () => Editor(RebarXTables.Preferences, theme),
                    h =>
                    {
                        // #147 round 8: a choice column takes no column room, so once the glyph goes the arrow stands at
                        // the cell's end again. Round 9: the finding is set and cleared on the shown grid, the real path,
                        // and the column keeps the width the glyph took, so the next column does not move.
                        h.Editor.SetFinding(h.Editor.EditorRows[0], "Ring distribution", FindingKind.Error, TableEditorWords.Pending);
                        h.Editor.ClearFindings();
                        h.Editor.Focus();
                        h.Editor.FirstDisplayedScrollingColumnIndex = h.Editor.Columns["Ring distribution"].Index;
                        h.Editor.CurrentCell = h.Editor.Rows[0].Cells["Ring distribution"];
                        h.ShowFocusCues();
                    }, h => h.Editor.ContainsFocus, h => new[]
                {
                    Whole(h),
                    Cell(h, 0, "Ring distribution", "Current choice cell after its glyph cleared: Windows' arrow at the cell's end; the column keeps the width the glyph took until the next read"),
                });

                yield return Make("Piles, empty table", theme, () => Editor(RebarXTables.Piles, theme, rows: new CellValue[0][]), null, null, h => new[]
                {
                    Whole(h),
                    Header(h, "Pile", "Headers only: no new-row line (rows come from the page's Add pile)"),
                });

                yield return Make("Piles, loading", theme, () =>
                {
                    TableEditor editor = Editor(RebarXTables.Piles, theme);
                    editor.BeginLoading();
                    return editor;
                }, null, null, h => new[]
                {
                    Whole(h),
                    Header(h, "Pile", "Column headers kept"),
                    Area(h, "Skeleton: bg-muted, 16 px (h-4), rounded-md 6 px, inset 8 (p-2)", e => new Rectangle(0, e.ColumnHeadersHeight, e.ClientSize.Width, e.ClientSize.Height - e.ColumnHeadersHeight)),
                });

                yield return Make("Preferences, longest real text", theme, () => Editor(RebarXTables.Preferences, theme),
                    h => h.Editor.FirstDisplayedScrollingColumnIndex = h.Editor.Columns["Size change lap position"].Index, null, h => new[]
                {
                    Whole(h),
                    Header(h, "Size change lap position", "Longest header"),
                    Cell(h, 0, "Ring distribution", "Longest value: From top with bottom ring"),
                });

                yield return Make("Piles, 200 rows scrolled", theme, () => Editor(RebarXTables.Piles, theme, rows: RebarXSamples.ManyPilesRows()),
                    h =>
                    {
                        h.Editor.FirstDisplayedScrollingRowIndex = 120;
                        h.Editor.FirstDisplayedScrollingColumnIndex = h.Editor.Columns.Count - 1;
                    }, null, h => new[]
                {
                    Whole(h),
                    RowHeaderOf(h, 120, "Row 121 of 200 at the top"),
                    Cell(h, 120, "Pile", "Pile frozen: still in view scrolled to the end"),
                    Delete(h, 120, "Delete × at the trailing edge, in view at the end"),
                });

                yield return Make("Piles, cells selected, focus on a cell", theme, () => Editor(RebarXTables.Piles, theme),
                    h =>
                    {
                        h.Editor.Focus();
                        h.Editor.CurrentCell = h.Editor.Rows[1].Cells["Easting"];
                        h.Editor.Rows[1].Cells["Northing"].Selected = true;
                        h.Editor.Rows[2].Cells["Easting"].Selected = true;
                        h.Editor.Rows[2].Cells["Northing"].Selected = true;
                        h.ShowFocusCues();
                    }, h => h.Editor.ContainsFocus, h => new[]
                {
                    Whole(h),
                    Cell(h, 1, "Easting", "Current cell: Windows' selection and focus rectangle"),
                    Cell(h, 2, "Northing", "Selected cells: Windows' Highlight"),
                });

                yield return Make("Piles, focus on a delete x", theme, () => Editor(RebarXTables.Piles, theme),
                    h =>
                    {
                        h.Editor.Focus();
                        h.Editor.FirstDisplayedScrollingColumnIndex = h.Editor.Columns.Count - 1;
                        h.Editor.CurrentCell = h.Editor.Rows[1].Cells[h.Editor.Columns.Count - 1];
                        h.ShowFocusCues();
                    }, h => h.Editor.ContainsFocus, h => new[]
                {
                    Whole(h),
                    Delete(h, 1, "× of A-02, current: Windows' focus cue on the button (Space deletes)"),
                });

                yield return Make("Piles, row menu open", theme, () => Editor(RebarXTables.Piles, theme),
                    h =>
                    {
                        h.Editor.Focus();
                        h.Editor.ClearSelection();
                        h.Editor.CurrentCell = h.Editor.Rows[3].Cells["Pile"];
                        h.Editor.Rows[3].Selected = true;
                        h.Editor.OpenRowMenu(3);
                    }, h => h.Editor.RowMenu.Visible, h => new[]
                {
                    Whole(h),
                    RowHeaderOf(h, 3, "Row header of B-01, its row selected"),
                    Area(h, "Row menu: Delete row, Show in sheet (Windows' menu in the theme's colours)", e => e.RectangleToClient(e.RowMenu.Bounds)),
                });

                yield return Make("Piles, a cell being edited", theme, () => Editor(RebarXTables.Piles, theme),
                    h => Edit(h, 1, "Easting"), h => h.Editor.IsCurrentCellInEditMode, h => new[]
                {
                    Whole(h),
                    Cell(h, 1, "Easting", "Cell in Windows' editor"),
                });

                yield return Make("Piles, value refused at stage 1", theme, () => Editor(RebarXTables.Piles, theme),
                    h =>
                    {
                        // The concept page's own spelling of an easting, a space between thousands, which Excel keeps as text.
                        Edit(h, 1, "Easting");
                        h.Editor.EditingControl.Text = "512 343.80";
                        h.Editor.NotifyCurrentCellDirty(true);
                        // Leaving the cell, as Enter or Tab does, runs stage 1; the refusal keeps the editor and the cell.
                        try
                        {
                            h.Editor.CurrentCell = h.Editor.Rows[1].Cells["Northing"];
                        }
                        catch (InvalidOperationException)
                        {
                            // WinForms says so when a cell's validation keeps the current cell.
                        }
                    },
                    h => h.Editor.IsCurrentCellInEditMode && h.Editor.CurrentCell.ErrorText.Length > 0, h => new[]
                {
                    Whole(h),
                    Cell(h, 1, "Easting", "Editor kept open; the refusal announced (Error: ...)"),
                    RowHeaderOf(h, 1, "Row glyph: the refusal, as the editor covers the cell's own"),
                });

                yield return Make("Piles, an error row and a warning row", theme, () =>
                {
                    TableEditor editor = Editor(RebarXTables.Piles, theme, rows: PilesWithBlankType());
                    // A-03, P2, cut-off -2.50 and toe -14.50 hold 12 m, and P2's cage is 14000 mm: RebarX's P-05 warns.
                    editor.SetFinding(editor.FindRow("A-03"), null, FindingKind.Warning, TableEditorWords.Pending);
                    return editor;
                }, null, null, h => new[]
                {
                    Whole(h),
                    RowHeaderOf(h, 2, "Warning on A-03's row (P-05): 'Warning: [words pending #296]'; warning tint (A)"),
                    Cell(h, 3, "Type", "Error on B-01's Type: 'Error: 'Type' is empty.'; glyph clear of the text"),
                    RowHeaderOf(h, 3, "B-01's row header mirrors its cell's error; error tint (A)"),
                });

                yield return Make("Piles, a conflict row", theme, () => Editor(RebarXTables.Piles, theme), Conflict, null, h => new[]
                {
                    Whole(h),
                    Cell(h, 1, "Easting", "Excel's 512344.000 shown again, its glyph clear of the last digit; announced"),
                    RowHeaderOf(h, 1, "Row header mirrors the conflict; error tint (A)"),
                });

                yield return Make("Piles, a conflict cleared by the user's edit", theme, () => Editor(RebarXTables.Piles, theme), h =>
                {
                    // #147 round 7: the user types over Excel's value, the conflict's glyph goes, and the column keeps its
                    // room and its width, so every Easting value stays where it was.
                    Conflict(h);
                    Edit(h, 1, "Easting");
                    h.Editor.EditingControl.Text = "512344.5";
                    h.Editor.EndEdit();
                    h.Editor.CurrentCell = h.Editor.Rows[0].Cells["Pile"];
                    h.Editor.ClearSelection();
                }, null, h => new[]
                {
                    Whole(h),
                    Cell(h, 1, "Easting", "The user's 512344.500, no glyph; the column keeps the glyph's room, so its values still end at one x"),
                    Cell(h, 0, "Easting", "A-01's value ends where it ended with the conflict shown"),
                });

                yield return Make("Piles, waiting for Excel", theme, () => Editor(RebarXTables.Piles, theme), Waiting, null, h => new[]
                {
                    Whole(h),
                    Cell(h, 1, "Easting", "Cell waiting: warning-300 at 0.75, warning-600 text; tooltip 'Waiting for Excel'; announced"),
                    Cell(h, 4, "Pile", "B-02 deleted, waiting: struck through; tint (A)"),
                    Delete(h, 4, "B-02's × off: already waiting to be deleted"),
                    Cell(h, 5, "Pile", "B-03 added, waiting: edge (border-info) and tint (A)"),
                });

                yield return Make("Piles, waiting ended", theme, () => Editor(RebarXTables.Piles, theme), h =>
                {
                    Waiting(h);
                    TableEditor editor = h.Editor;
                    TableEditorRow b02 = editor.FindRow("B-02");
                    int b02Row = b02.SheetRow;
                    editor.EndPending(editor.FindRow("A-02"), "Easting");
                    editor.EndRowPending(b02, 0);
                    // B-02's delete moved B-03, inserted at the table's end, up onto B-02's sheet row.
                    editor.EndRowPending(editor.EditorRows.Last(), b02Row);
                    editor.ClearSelection();
                }, null, h => new[]
                {
                    Whole(h),
                    Cell(h, 1, "Easting", "A-02's Easting written: its mark ends"),
                    Cell(h, 4, "Pile", "B-02 gone; B-03 now the table's, on B-02's old sheet row"),
                });

                yield return Make("Piles, a delete refused", theme, () => Editor(RebarXTables.Piles, theme), h =>
                {
                    TableEditor editor = h.Editor;
                    TableEditorRow b02 = editor.FindRow("B-02");
                    editor.SetRowPending(b02, RowPending.Deleted);
                    editor.ShowRefusedDelete(b02, DeleteRefusal(editor, b02));
                    editor.ClearSelection();
                }, null, h => new[]
                {
                    Whole(h),
                    RowHeaderOf(h, 4, "B-02 back, its row header carrying the store's refusal; announced"),
                });

                yield return Make("Piles, partly written", theme, () => Editor(RebarXTables.Piles, theme), h =>
                {
                    // One batch: A-02's Easting and B-02's delete. Excel wrote the Easting, and refused the delete.
                    TableEditor editor = h.Editor;
                    editor.CurrentCell = editor.Rows[1].Cells["Easting"];
                    editor.PasteText("512343.85");
                    TableEditorRow a02 = editor.FindRow("A-02"), b02 = editor.FindRow("B-02");
                    editor.SetPending(a02, "Easting", true);
                    editor.SetRowPending(b02, RowPending.Deleted);
                    editor.EndPending(a02, "Easting");
                    editor.ShowRefusedDelete(b02, DeleteRefusal(editor, b02));
                    editor.ShowPartlyWritten();
                    editor.ClearSelection();
                }, null, h => new[]
                {
                    Whole(h),
                    Cell(h, 1, "Easting", "Written part: 512343.850, no mark"),
                    RowHeaderOf(h, 4, "Refused part: B-02 back with the refusal; 'Error: [words pending #296]' announced"),
                });

                yield return Make("LongitudinalZones, re-keyed rows", theme, () => Editor(RebarXTables.LongitudinalZones, theme), h =>
                {
                    // A zone inserted as P1's No. 2: the zone that was No. 2 becomes No. 3 (#508: the batch carries the renumbering).
                    TableEditor editor = h.Editor;
                    TableEditorRow old = editor.EditorRows[1];
                    TableEditorRow added = editor.InsertRow(new Dictionary<string, CellValue>
                    {
                        ["Type"] = CellValue.FromText("P1"), ["No."] = CellValue.FromNumber(2), ["Length"] = CellValue.FromNumber(4000),
                        ["Count"] = CellValue.FromNumber(20), ["Bar"] = CellValue.FromNumber(25),
                    }, 1);
                    editor.SetRowPending(added, RowPending.Added);
                    editor.Rekey(old, new Dictionary<string, CellValue> { ["No."] = CellValue.FromNumber(3) }, old.SheetRow + 1);
                    editor.ClearSelection();
                }, null, h => new[]
                {
                    Whole(h),
                    Cell(h, 1, "No.", "P1 No. 2 inserted, waiting"),
                    Cell(h, 2, "No.", "Re-keyed: P1 No. 2 is now No. 3; From and To follow"),
                });

                yield return Make("Piles, paste past the last row", theme, () => Editor(RebarXTables.Piles, theme), h =>
                {
                    // Two lines pasted at B-02's Pile: the first is B-02 as it is, the second becomes a row inserted at the end.
                    TableEditor editor = h.Editor;
                    editor.CurrentCell = editor.Rows[4].Cells["Pile"];
                    editor.EditsCommitted += (s, e) => { foreach (TableEditorRow row in e.Inserted) editor.SetRowPending(row, RowPending.Added); };
                    editor.PasteText("B-02\tP3\t512343.80\t2731122.05\t-3.00\t-25.00\r\nB-03\tP2\t512347.40\t2731122.05\t-2.50\t-15.50\r\n");
                    editor.ClearSelection();
                }, null, h => new[]
                {
                    Whole(h),
                    Cell(h, 5, "Pile", "B-03 inserted by the paste, one batch, waiting"),
                });

                yield return Make("Piles, a re-read while typing", theme, () => Editor(RebarXTables.Piles, theme), h =>
                {
                    // The user types in A-02's Easting; meanwhile A-03's toe changed in Excel and the window reads again.
                    Edit(h, 1, "Easting");
                    h.Editor.EditingControl.Text = "512343.9";
                    h.Editor.NotifyCurrentCellDirty(true);
                    List<CellValue[]> rows = RebarXSamples.PilesRows().Select(r => r.ToArray()).ToList();
                    rows[2][5] = CellValue.FromNumber(-15.00);
                    h.Editor.Bind(RebarXSamples.Read(RebarXTables.Piles, rows));
                }, h => h.Editor.IsCurrentCellInEditMode && h.Editor.EditingControl.Text == "512343.9", h => new[]
                {
                    Whole(h),
                    Cell(h, 1, "Easting", "The editor kept open with the typed 512343.9"),
                    Cell(h, 2, "Toe", "A-03's toe as Excel holds it now: -15.00"),
                });

                yield return Make("Piles, a re-read while edits wait", theme, () => Editor(RebarXTables.Piles, theme), h =>
                {
                    // Waiting: A-02's Easting sent as 512343.85, B-02's delete sent, B-03 added and sent. A paste of the
                    // concept page's spelling into A-01's Northing was refused, and its glyph stays (#147 O5). Then Excel
                    // changes A-03's toe by hand and the window reads again before any answer: Excel has written B-03's
                    // insert, not yet the Easting or the delete (#147 N1).
                    Waiting(h);
                    TableEditor editor = h.Editor;
                    editor.CurrentCell = editor.Rows[0].Cells["Northing"];
                    editor.PasteText("2731 118.45");
                    List<CellValue[]> rows = RebarXSamples.PilesRows().Select(r => r.ToArray()).ToList();
                    rows[2][5] = CellValue.FromNumber(-15.00);
                    rows.Add(B03().Values.ToArray());
                    editor.Bind(RebarXSamples.Read(RebarXTables.Piles, rows));
                    editor.ClearSelection();
                }, null, h => new[]
                {
                    Whole(h),
                    Cell(h, 0, "Northing", "A-01's refused paste: its glyph kept across the read (O5)"),
                    Cell(h, 1, "Easting", "A-02's Easting still waiting: the sent 512343.850 kept, not Excel's 512343.800"),
                    Cell(h, 2, "Toe", "A-03's toe as Excel holds it now: -15.00"),
                    Cell(h, 4, "Pile", "B-02 still waiting to be deleted: struck, read-only"),
                    Cell(h, 5, "Pile", "B-03 once: the read holds it, so it is the table's, no longer waiting"),
                });

                yield return Make("Piles, a waiting cell selected", theme, () => Editor(RebarXTables.Piles, theme), h =>
                {
                    Waiting(h);
                    TableEditor editor = h.Editor;
                    editor.Focus();
                    editor.CurrentCell = editor.Rows[1].Cells["Easting"];
                    editor.Rows[1].Cells["Northing"].Selected = true;
                    editor.Rows[0].Cells["Easting"].Selected = true;
                    h.ShowFocusCues();
                }, h => h.Editor.ContainsFocus, h => new[]
                {
                    Whole(h),
                    Cell(h, 1, "Easting", "Current and waiting: its fill and text kept, the selection a 2-px frame (N3)"),
                    Cell(h, 1, "Northing", "Selected: Windows' Highlight (Clay has no selection role: T)"),
                });

                yield return Make("Piles, an Arabic pile mark", theme, () => Editor(RebarXTables.Piles, theme, rows: PilesWithArabicMark()),
                    h =>
                    {
                        // Pile is a free-text key, so a project can mark piles in Arabic (#566: the grid stays left to right,
                        // the text laid out by Unicode bidi). Its Easting typed in Arabic-Indic digits is text to Excel.
                        Edit(h, 5, "Easting");
                        h.Editor.EditingControl.Text = ArabicEasting;
                        h.Editor.NotifyCurrentCellDirty(true);
                        try
                        {
                            h.Editor.CurrentCell = h.Editor.Rows[5].Cells["Northing"];
                        }
                        catch (InvalidOperationException)
                        {
                            // WinForms says so when a cell's validation keeps the current cell.
                        }
                    },
                    h => h.Editor.IsCurrentCellInEditMode && h.Editor.CurrentCell.ErrorText.Length > 0, h => new[]
                {
                    Whole(h),
                    Cell(h, 5, "Pile", "Pile mark in Arabic, frozen with its column"),
                    Cell(h, 5, "Easting", "Refused: 'Error: 'Easting' needs a number, not the text '" + ArabicEasting + "'.'"),
                });

                yield return Make("Piles, delete x after the key (a)", theme, () => Editor(RebarXTables.Piles, theme, deletePlace: DeletePlace.AfterKey),
                    h => h.Editor.FirstDisplayedScrollingColumnIndex = h.Editor.Columns["Toe"].Index, null, h => new[]
                {
                    Whole(h),
                    Cell(h, 0, "Pile", "Pile frozen"),
                    Delete(h, 0, "× frozen after Pile: in view at every width and scroll"),
                    Cell(h, 0, "Toe", "Scrolled to the last column"),
                }, Sizes(widths: DeletePlaceWidths));

                yield return Make("Piles, delete x trailing with the row menu (b)", theme, () => Editor(RebarXTables.Piles, theme),
                    h =>
                    {
                        h.Editor.Focus();
                        h.Editor.ClearSelection();
                        h.Editor.CurrentCell = h.Editor.Rows[1].Cells["Pile"];
                        h.Editor.Rows[1].Selected = true;
                        h.Editor.OpenRowMenu(1);
                    }, h => h.Editor.RowMenu.Visible, h => new[]
                {
                    Whole(h),
                    Area(h, "Row menu (right-click, Apps, Shift+F10): Delete row", e => e.RectangleToClient(e.RowMenu.Bounds)),
                }, Sizes(widths: DeletePlaceWidths));

                if (theme == EditorTheme.Light)
                {
                    yield return Make("Piles, contrast theme (simulated)", theme,
                        () => Editor(RebarXTables.Piles, theme, rows: PilesWithBlankType(), contrastTheme: true), h =>
                        {
                            TableEditor editor = h.Editor;
                            editor.SetFinding(editor.FindRow("A-03"), null, FindingKind.Warning, TableEditorWords.Pending);
                            Waiting(h);
                            editor.Focus();
                            editor.CurrentCell = editor.Rows[0].Cells["Easting"];
                            h.ShowFocusCues();
                        }, h => h.Editor.ContainsFocus, h => new[]
                    {
                        Whole(h),
                        Cell(h, 0, "Easting", "Selected: Windows' Highlight"),
                        Cell(h, 1, "Easting", "Waiting: a 1-px frame in WindowText, no fill"),
                        RowHeaderOf(h, 2, "Warning: the glyph only, no tint"),
                        Cell(h, 4, "Pile", "Deleted, waiting: struck, no tint"),
                        Cell(h, 5, "Pile", "Added, waiting: a 2-px edge in WindowText"),
                    });
                }

                yield return Make("Piles, read-only workbook", theme, () =>
                {
                    TableEditor editor = Editor(RebarXTables.Piles, theme);
                    editor.SetReadOnly(TableEditorWords.Pending);
                    return editor;
                }, null, null, h => new[]
                {
                    Whole(h),
                    Delete(h, 0, "Every × off; tooltip [words pending #296] (D-S4 open)"),
                });

                yield return Make("Piles, a header missing", theme,
                    () => Editor(RebarXTables.Piles, theme, read: RebarXSamples.ReadWithout(RebarXTables.Piles, RebarXSamples.PilesRows(), "Toe")),
                    null, null, h => new[]
                {
                    Whole(h),
                    Header(h, "Toe", "Toe not in the sheet: warning on its header (the read's words)"),
                });

                yield return Make("Piles, theme changed while open", theme, () => Editor(RebarXTables.Piles, theme.Other),
                    h => h.Editor.Colours = theme.Colours, null, h => new[]
                {
                    Whole(h),
                    Cell(h, 0, "Easting", "Opened in " + theme.Other.Name + ", now " + theme.Name + ": cells, headers, scrollbars"),
                });

                yield return Make("Piles, at the page's shortest height", theme, () => Editor(RebarXTables.Piles, theme, rows: RebarXSamples.ManyPilesRows()),
                    null, null, h => new[]
                {
                    Whole(h),
                    RowHeaderOf(h, 0, "315 high: the page's shortest; the grid's own share waits on W-S6 part 3"),
                }, Sizes(ShortestPageHeight));

                // The owner chooses the delete button (round 2): (a) Windows' push button is "Piles, normal list" and
                // "Preferences, one row"; (b) is a flat × drawn in the cell, shown at rest, under the pointer and pressed.
                yield return Make("Piles, delete x flat (b)", theme, () => Editor(RebarXTables.Piles, theme, deleteLook: DeleteLook.Flat,
                    shown: new Dictionary<int, PushButtonState> { [1] = PushButtonState.Hot, [2] = PushButtonState.Pressed }), null, null, h => new[]
                {
                    Whole(h),
                    Delete(h, 0, "Flat ×, at rest: foreground-muted"),
                    Delete(h, 1, "Flat ×, under the pointer: accent, 26 px rounded-md"),
                    Delete(h, 2, "Flat ×, pressed: tertiary"),
                });

                yield return Make("Preferences, one row, delete x flat (b)", theme, () => Editor(RebarXTables.Preferences, theme, deleteLook: DeleteLook.Flat),
                    h => h.Editor.FirstDisplayedScrollingColumnIndex = h.Editor.Columns.Count - 2, null, h => new[]
                {
                    Whole(h),
                    Delete(h, 0, "Flat × off: tertiary-foreground (tooltip: [words pending #296])"),
                });

                yield return Make("LongitudinalZones, paste refused over From", theme, () => Editor(RebarXTables.LongitudinalZones, theme),
                    h =>
                    {
                        // Two values pasted at P1's first Length reach From, which the window derives.
                        h.Editor.CurrentCell = h.Editor.Rows[0].Cells["Length"];
                        h.Editor.PasteText("12000\t0\r\n");
                        h.Editor.ClearSelection();
                    }, null, h => new[]
                {
                    Whole(h),
                    Cell(h, 0, "From", "The first cell that refused the paste: 'Error: [words pending #296]'; announced"),
                });

                foreach (TableSchema zones in new[] { RebarXTables.LongitudinalZones, RebarXTables.SpiralZones, RebarXTables.RingZones })
                {
                    TableSchema kept = zones;
                    yield return Make(zones.TableId + ", From and To derived", theme, () => Editor(kept, theme), null, null, h => new[]
                    {
                        Whole(h),
                        Cell(h, 1, "Length", "Typed Length"),
                        Cell(h, 1, "From", "From, derived: italic, read-only (description [words pending #296])"),
                        Cell(h, 1, "To", "To, derived: italic, read-only"),
                    });
                }

                yield return Make("PileTypes, italic Cover and Pile count", theme, () => Editor(RebarXTables.PileTypes, theme), null, null, h => new[]
                {
                    Whole(h),
                    Cell(h, 0, "Cover", "Blank Cover: Preferences' 75 in italics, editable (description [words pending #296])"),
                    Cell(h, 2, "Cover", "Typed Cover"),
                    Cell(h, 0, "Pile count", "Blank Pile count: rows in Piles, in italics"),
                });

                // The owner chooses how rows are marked (#147 items 5-8): the same four rows in each of three mappings, and
                // the same with three of them selected (#147 N3).
                foreach (RowRoles roles in new[] { RowRoles.A, RowRoles.B, RowRoles.C })
                {
                    RowRoles kept = roles;
                    yield return Make("Piles, row roles (" + roles + "), role rows selected", theme,
                        () => Editor(RebarXTables.Piles, theme, rows: PilesWithBlankType(), colours: theme.ColoursFor(kept)), h =>
                        {
                            RowRolesStep(h);
                            TableEditor editor = h.Editor;
                            editor.Focus();
                            editor.CurrentCell = editor.Rows[5].Cells["Pile"];
                            for (int i = 3; i <= 5; i++) editor.Rows[i].Selected = true;
                            h.ShowFocusCues();
                        }, h => h.Editor.ContainsFocus, h => new[]
                    {
                        Whole(h),
                        RowHeaderOf(h, 2, "A-03: a warning, not selected"),
                        RowHeaderOf(h, 3, "B-01: an error, selected"),
                        RowHeaderOf(h, 4, "B-02: deleted, waiting, selected"),
                        Cell(h, 5, "Pile", "B-03: added, waiting, selected and current: the edge keeps a gutter in the row's colour"),
                    });
                    yield return Make("Piles, row roles (" + roles + ")", theme,
                        () => Editor(RebarXTables.Piles, theme, rows: PilesWithBlankType(), colours: theme.ColoursFor(kept)), RowRolesStep, null, h => new[]
                    {
                        Whole(h),
                        RowHeaderOf(h, 2, "A-03: a warning"),
                        RowHeaderOf(h, 3, "B-01: an error"),
                        RowHeaderOf(h, 4, "B-02: deleted, waiting"),
                        RowHeaderOf(h, 5, "B-03: added, waiting"),
                    });
                }
            }
        }

        private static Scenario Make(string state, EditorTheme theme, Func<TableEditor> open, Action<TableEditorHost> step,
                                     Func<TableEditorHost, bool> done, Func<TableEditorHost, IEnumerable<Marker>> markers,
                                     IReadOnlyList<ScenarioSize> sizes = null)
        {
            return new Scenario(
                Surface,
                state + ", " + theme.Name,
                sizes ?? Sizes(),
                ShowMode.Modeless,
                () => new TableEditorHost(theme, open(), step, done),
                form => ((TableEditorHost)form).Ready,
                form => markers((TableEditorHost)form));
        }

        /// <summary>An editor on one of RebarX's tables, its descriptions and derived values set, bound to a read of its rows.</summary>
        private static TableEditor Editor(TableSchema schema, EditorTheme theme, IReadOnlyList<CellValue[]> rows = null,
                                          DeleteLook deleteLook = DeleteLook.Native, IReadOnlyDictionary<int, PushButtonState> shown = null,
                                          TableSnapshot read = null, TableEditorColours colours = null,
                                          DeletePlace deletePlace = DeletePlace.Trailing, bool contrastTheme = false)
        {
            TableEditorColours used = colours ?? theme.Colours;
            TableEditor editor = contrastTheme ? new ContrastThemeEditor(schema, used)
                               : shown == null ? new TableEditor(schema, used) : new ShownStatesEditor(schema, used, shown);
            editor.NumberFormat = RebarXSamples.ExcelNumbers;
            editor.DeleteLook = deleteLook;
            foreach (KeyValuePair<string, string> tip in RebarXSamples.TipsOf(schema)) editor.SetTip(tip.Key, new ColumnTip(tip.Key, tip.Value));
            if (schema == RebarXTables.LongitudinalZones || schema == RebarXTables.SpiralZones || schema == RebarXTables.RingZones)
                RebarXSamples.AddFromTo(editor);
            if (schema == RebarXTables.PileTypes) RebarXSamples.AddTypeFallbacks(editor, RebarXSamples.PilesRows());

            editor.DeletePlace = deletePlace;
            editor.Bind(read ?? RebarXSamples.Read(schema, rows ?? RebarXSamples.RowsOf(schema)));
            return editor;
        }

        /// <summary>The concept page's piles with B-01's Type left blank: the read itself finds it.</summary>
        private static IReadOnlyList<CellValue[]> PilesWithBlankType()
        {
            List<CellValue[]> rows = RebarXSamples.PilesRows().Select(r => r.ToArray()).ToList();
            rows[3][1] = CellValue.Empty;
            return rows;
        }

        private static void Edit(TableEditorHost host, int row, string header)
        {
            TableEditor editor = host.Editor;
            editor.Focus();
            editor.CurrentCell = editor.Rows[row].Cells[header];
            editor.BeginEdit(true);
        }

        /// <summary>
        /// A-02's Easting: the window saw 512343.80 and sent 512343.85, and meanwhile the user typed 512344.00 in Excel. The
        /// platform's store refuses the write with its own words, and the window shows Excel's value again.
        /// </summary>
        private static void Conflict(TableEditorHost host)
        {
            TableEditor editor = host.Editor;
            TableSchema schema = editor.Schema;
            TableEditorRow row = editor.FindRow("A-02");
            InMemoryTableStore store = RebarXSamples.Store(schema, RebarXSamples.PilesRows());
            store.SetCell(schema.TableId, row.SheetRow, "Easting", CellValue.FromNumber(512344.00));
            WriteResult refused = store.Write(schema, new[]
            {
                new CellWrite(new RowRef(row.Key, row.SheetRow), "Easting", CellValue.FromNumber(512343.80), CellValue.FromNumber(512343.85))
            });
            editor.ShowConflict(row, "Easting", CellValue.FromNumber(512344.00), refused.Detail);
            editor.CurrentCell = editor.Rows[1].Cells["Easting"];
            editor.ClearSelection();
        }

        /// <summary>
        /// The store's own words when B-02's delete reaches Excel after B-02 moved: a user sorted the sheet, so the key is no
        /// longer on the row the window saw.
        /// </summary>
        private static string DeleteRefusal(TableEditor editor, TableEditorRow row)
        {
            InMemoryTableStore store = RebarXSamples.Store(editor.Schema, RebarXSamples.PilesRows());
            store.MoveRow(editor.Schema.TableId, row.SheetRow, row.SheetRow - 1);
            return store.DeleteRows(editor.Schema, new[] { new RowRef(row.Key, row.SheetRow) }).Detail;
        }

        /// <summary>
        /// A-02's Easting typed as 512343.85 and sent; B-02 deleted and B-03 added in the window, both sent. B-03 is the next
        /// place on the concept page's grid, made for this state.
        /// </summary>
        private static void Waiting(TableEditorHost host)
        {
            TableEditor editor = host.Editor;
            editor.CurrentCell = editor.Rows[1].Cells["Easting"];
            editor.PasteText("512343.85");
            editor.SetPending(editor.FindRow("A-02"), "Easting", true);
            editor.SetRowPending(editor.FindRow("B-02"), RowPending.Deleted);
            TableEditorRow added = editor.InsertRow(B03());
            editor.SetRowPending(added, RowPending.Added);
            editor.ClearSelection();
        }

        /// <summary>The four rows of the row-roles comparison: A-03 a warning, B-01 an error (read), B-02 deleted, B-03 added.</summary>
        private static void RowRolesStep(TableEditorHost host)
        {
            TableEditor editor = host.Editor;
            editor.SetFinding(editor.FindRow("A-03"), null, FindingKind.Warning, TableEditorWords.Pending);
            editor.SetRowPending(editor.FindRow("B-02"), RowPending.Deleted);
            TableEditorRow added = editor.InsertRow(B03());
            editor.SetRowPending(added, RowPending.Added);
            editor.ClearSelection();
        }

        private static Dictionary<string, CellValue> B03() => new Dictionary<string, CellValue>
        {
            ["Pile"] = CellValue.FromText("B-03"),
            ["Type"] = CellValue.FromText("P2"),
            ["Easting"] = CellValue.FromNumber(512347.40),
            ["Northing"] = CellValue.FromNumber(2731122.05),
            ["Cut-off"] = CellValue.FromNumber(-2.50),
            ["Toe"] = CellValue.FromNumber(-15.50),
        };

        // ---- markers ----

        private static Marker Whole(TableEditorHost host) => new Marker("TableEditor (DataGridView)", host.Editor);

        private static Marker Area(TableEditorHost host, string element, Func<TableEditor, Rectangle> area) =>
            new Marker(element, host.Editor, () => area(host.Editor));

        private static Marker Header(TableEditorHost host, string header, string element) =>
            Area(host, element, e => e.GetCellDisplayRectangle(e.Columns[header].Index, -1, false));

        private static Marker Cell(TableEditorHost host, int row, string header, string element) =>
            Area(host, element, e => e.GetCellDisplayRectangle(e.Columns[header].Index, row, false));

        private static Marker Delete(TableEditorHost host, int row, string element) =>
            Area(host, element, e => e.GetCellDisplayRectangle(e.Columns.Count - 1, row, false));

        private static Marker RowHeaderOf(TableEditorHost host, int row, string element) =>
            Area(host, element, e => e.GetCellDisplayRectangle(-1, row, false));

        /// <summary>
        /// An editor on its contrast-theme path (#147 N4) without Windows in a contrast theme: the gallery does not change
        /// Windows' settings, so the picture shows the path in this machine's <see cref="SystemColors"/>, which are not a
        /// contrast theme's.
        /// </summary>
        public sealed class ContrastThemeEditor : TableEditor
        {
            public ContrastThemeEditor(TableSchema schema, TableEditorColours colours) : base(schema, colours)
            {
            }

            protected override bool HighContrast => true;
        }

        /// <summary>
        /// An editor that shows the delete button of some rows under the pointer or pressed, for a still picture: a scripted
        /// capture moves no pointer.
        /// </summary>
        private sealed class ShownStatesEditor : TableEditor
        {
            private readonly IReadOnlyDictionary<int, PushButtonState> _shown;

            public ShownStatesEditor(TableSchema schema, TableEditorColours colours, IReadOnlyDictionary<int, PushButtonState> shown)
                : base(schema, colours)
            {
                _shown = shown;
            }

            protected override PushButtonState DeleteState(int rowIndex)
            {
                PushButtonState state;
                return _shown.TryGetValue(rowIndex, out state) ? state : base.DeleteState(rowIndex);
            }
        }
    }
}
