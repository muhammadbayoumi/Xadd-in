using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Windows.Forms.VisualStyles;
using mbi.platform.editing;
using mbi.platform.window;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.window.core;
using mbiXaddin.PlatformBridge;
using Oxygen.Tokens;

namespace mbi.gallery
{
    /// <summary>
    /// The read view of the window's table editor (W-S7 part 1, #147), on RebarX's tables, in Clay light and Clay dark, and
    /// once in Windows' own colours for a contrast theme. The window gives a page body no theme or DPI yet (R4 adds the
    /// path), so the editor is drawn alone, filling a plain window as wide as the page, and the scenario passes it the
    /// window's colours and DPI as the window will. Only the owner's choices are drawn: the flat × after the key, frozen
    /// (#147 -7768873517). Typing, the refusal, the row menu, focus, selection and paste are part 2's states; waits, findings and Excel's refusals part 3's.
    /// </summary>
    public static class TableEditorScenarios
    {
        public const string Surface = "TableEditor";

        /// <summary>
        /// The page's height in the pictures: the shortest the window gives it, its minimum height less the top row and the
        /// status line, 400 - 45 - 40 = 315 DIP (WindowSizes.cs: "at it the page keeps 315").
        /// </summary>
        private const int PageHeight = WindowSizes.MinimumHeight - WindowSizes.TopRowHeight - WindowSizes.StatusLineHeight;

        /// <summary>
        /// The page's width at the window's minimum, 600 DIP, with the side pane open (the page's floor, 320 DIP), and at 1,040 DIP
        /// with the sidebar on and both panels closed, as a new window opens (<see cref="WidthShare"/>).
        /// </summary>
        public static IReadOnlyList<ScenarioSize> Sizes()
        {
            var floor = new WidthShare(WindowSizes.MinimumWidth, WindowSizes.SidebarWidth, WindowSizes.SidePaneWidth);
            floor.OpenSidePane();
            int wide = new WidthShare(1040, WindowSizes.SidebarWidth, WindowSizes.SidePaneWidth).PageWidth;
            return new[] { ScenarioSize.Logical(floor.PageWidth, PageHeight), ScenarioSize.Logical(wide, PageHeight) };
        }

        /// <summary>The window's themes the states are drawn in: its name in the scenario, and the theme.</summary>
        public static IReadOnlyList<KeyValuePair<string, WindowTheme>> Themes() => new[]
        {
            new KeyValuePair<string, WindowTheme>("clay-light", WindowTheme.From(PackRegistry.ClayLight)),
            new KeyValuePair<string, WindowTheme>("clay-dark", WindowTheme.From(PackRegistry.ClayDark)),
        };

        public static IEnumerable<Scenario> All()
        {
            foreach (KeyValuePair<string, WindowTheme> theme in Themes())
            {
                foreach (Scenario scenario in States(theme.Key, theme.Value)) yield return scenario;
                foreach (Scenario scenario in Answers(theme.Key, theme.Value)) yield return scenario;
            }

            // A contrast theme, simulated: the gallery does not change Windows' settings, so the picture shows the editor's
            // contrast path in this machine's SystemColors (TableEditorColours.Contrast), which are not a contrast theme's.
            WindowTheme contrast = WindowTheme.Contrast();
            yield return Make("Piles, × at rest, under the pointer and pressed", "contrast", contrast,
                () => Editor(RebarXTables.Piles, contrast, shown: Shown), null, null, h => new[]
            {
                Whole(h),
                Delete(h, 0, "× at rest: Windows' push button"),
                Delete(h, 1, "× under the pointer: Windows' hot push button"),
                Delete(h, 2, "× pressed: Windows' pressed push button"),
                Header(h, "Easting", "Header in Windows' Control colours, flat"),
            });
            yield return Make("Settings, one row", "contrast", contrast, () => Editor(RebarXTables.Settings, contrast), ScrollToEnd, null, h => new[]
            {
                Whole(h),
                Delete(h, 0, "× off: Windows' disabled push button"),
            });
        }

        private static IEnumerable<Scenario> States(string name, WindowTheme theme)
        {
            yield return Make("Piles, normal list", name, theme, () => Editor(RebarXTables.Piles, theme), null, null, h => new[]
            {
                Whole(h),
                Header(h, "Easting", "Header Easting: words only; tooltip [words pending #577]"),
                Cell(h, 0, "Pile", "Text cell, left-aligned; Pile frozen"),
                Cell(h, 0, "Easting", "Number cell, 0.000, right-aligned"),
                Delete(h, 0, "Flat × after the key, frozen: foreground-muted; tooltip 'Delete row A-01'"),
            });

            yield return Make("Piles, × at rest, under the pointer and pressed", name, theme,
                () => Editor(RebarXTables.Piles, theme, shown: Shown), null, null, h => new[]
            {
                Whole(h),
                Delete(h, 0, "Flat ×, at rest: foreground-muted"),
                Delete(h, 1, "Flat ×, under the pointer: accent block, 26 px, rounded-md"),
                Delete(h, 2, "Flat ×, pressed: tertiary block"),
            });

            yield return Make("Piles, 200 rows scrolled", name, theme, () => Editor(RebarXTables.Piles, theme, rows: TableEditorSamples.ManyPilesRows()),
                h =>
                {
                    h.Editor.FirstDisplayedScrollingRowIndex = 120;
                    ScrollToEnd(h);
                }, null, h => new[]
            {
                Whole(h),
                RowHeaderOf(h, 120, "Row 121 of 200 at the top"),
                Cell(h, 120, "Pile", "Pile frozen: in view scrolled to the end"),
                Delete(h, 120, "× frozen after Pile: in view scrolled to the end"),
            });

            yield return Make("Piles, empty table", name, theme, () => Editor(RebarXTables.Piles, theme, rows: new CellValue[0][]), null, null, h => new[]
            {
                Whole(h),
                Header(h, "Pile", "Headers only, as wide as their words: no new-row line (#147 item 9)"),
            });

            yield return Make("Piles, loading", name, theme, () =>
            {
                TableEditor editor = Editor(RebarXTables.Piles, theme);
                editor.BeginLoading();
                return editor;
            }, null, null, h => new[]
            {
                Whole(h),
                Header(h, "Pile", "Column headers kept"),
                Area(h, "Skeleton: muted, 16 px (h-4), rounded-md 6 px, 8 px in (p-2)",
                     e => new Rectangle(0, e.ColumnHeadersHeight, e.ClientSize.Width, e.ClientSize.Height - e.ColumnHeadersHeight)),
            });

            yield return Make("Longitudinal zones, From and To derived", name, theme, () => Editor(RebarXTables.LongitudinalZones, theme), null, null, h => new[]
            {
                Whole(h),
                Cell(h, 1, "Length", "Typed Length"),
                Cell(h, 1, PileTables.From, "From, derived: italic, read-only; tooltip [words pending #296]"),
                Cell(h, 1, PileTables.To, "To, derived: italic, read-only"),
                Delete(h, 0, "× after the keys Type and No."),
            });

            yield return Make("Pile types, italic Cover and Pile count", name, theme, () => Editor(RebarXTables.PileTypes, theme), null, null, h => new[]
            {
                Whole(h),
                Cell(h, 0, "Cover", "Blank Cover: Settings' cover in italics; tooltip [words pending #296]"),
                Cell(h, 2, "Cover", "Typed Cover, upright"),
                Cell(h, 0, "Pile count", "Blank Pile count: P1's piles in Piles, in italics"),
            });

            yield return Make("Settings, one row", name, theme, () => Editor(RebarXTables.Settings, theme), ScrollToEnd, null, h => new[]
            {
                Whole(h),
                Header(h, "Bar projection", "The last column; no row header (#147 item 17)"),
                Cell(h, 0, "Key plan piles", "Choice cell, not current: its text only"),
                Delete(h, 0, "Flat × off, last: tertiary-foreground; tooltip [words pending #296]"),
            });

            yield return Make("Settings, a choice cell current", name, theme, () => Editor(RebarXTables.Settings, theme),
                h =>
                {
                    h.Editor.Focus();
                    h.Editor.FirstDisplayedScrollingColumnIndex = h.Editor.Columns["Ring distribution"].Index;
                    h.Editor.CurrentCell = h.Editor.Rows[0].Cells["Ring distribution"];
                    h.RevealFocusCues();
                }, h => h.Editor.ContainsFocus, h => new[]
            {
                Whole(h),
                Cell(h, 0, "Ring distribution", "Current choice cell: Windows' combo box cell, its arrow on the current cell only"),
                Cell(h, 0, "Spiral end turns", "Choice cell, not current: its text only"),
            });

            // ---- the input part (W-S7 part 2): Windows' editor, the refusal, the row menu, focus, selection, paste ----

            yield return Make("Piles, a cell being edited", name, theme, () => Editor(RebarXTables.Piles, theme),
                h => Edit(h, 1, "Easting"), h => h.Editor.IsCurrentCellInEditMode, h => new[]
            {
                Whole(h),
                Cell(h, 1, "Easting", "Cell in Windows' editor, its text to the right as the number shows"),
            });

            yield return Make("Piles, value refused at stage 1", name, theme, () => Editor(RebarXTables.Piles, theme),
                h => TypeAndLeave(h, 1, "Easting", ConceptEasting, "Northing"),
                h => h.Editor.IsCurrentCellInEditMode && h.Editor.CurrentCell.ErrorText.Length > 0, h => new[]
            {
                Whole(h),
                Cell(h, 1, "Easting", "Editor kept open on the refused text"),
                RowHeaderOf(h, 1, "Row glyph: Windows' error glyph, tooltip 'Error: 'Easting' needs a number, not the text '512 343.80'.'"),
            });

            yield return Make("Piles, row menu open", name, theme, () => Editor(RebarXTables.Piles, theme),
                h =>
                {
                    h.Editor.Focus();
                    h.Editor.CurrentCell = h.Editor.Rows[3].Cells["Pile"];
                    h.Editor.Rows[3].Selected = true;
                    h.Editor.OpenRowMenu(3);
                }, h => h.Editor.RowMenu.Visible, h => new[]
            {
                Whole(h),
                RowHeaderOf(h, 3, "Row header of B-01, its row selected"),
                Area(h, "Row menu: Delete row, Show in sheet (Windows' menu in the popover colours)", e => e.RectangleToClient(e.RowMenu.Bounds)),
            });

            yield return Make("Piles, focus on a delete x", name, theme, () => Editor(RebarXTables.Piles, theme),
                h =>
                {
                    h.Editor.Focus();
                    h.Editor.CurrentCell = h.Editor.Rows[1].Cells[h.Editor.DeleteColumn.Index];
                    h.RevealFocusCues();
                }, h => h.Editor.ContainsFocus, h => new[]
            {
                Whole(h),
                Delete(h, 1, "× of A-02, current: the focus cue on the flat × (Space deletes)"),
            });

            yield return Make("Piles, cells selected, focus on a cell", name, theme, () => Editor(RebarXTables.Piles, theme),
                h =>
                {
                    h.Editor.Focus();
                    h.Editor.CurrentCell = h.Editor.Rows[1].Cells["Easting"];
                    h.Editor.Rows[1].Cells["Northing"].Selected = true;
                    h.Editor.Rows[2].Cells["Easting"].Selected = true;
                    h.Editor.Rows[2].Cells["Northing"].Selected = true;
                    h.RevealFocusCues();
                }, h => h.Editor.ContainsFocus, h => new[]
            {
                Whole(h),
                Cell(h, 1, "Easting", "Current cell: Windows' selection and focus rectangle"),
                Cell(h, 2, "Northing", "Selected cells: Windows' Highlight"),
            });

            yield return Make("Settings, choice list open", name, theme, () => Editor(RebarXTables.Settings, theme),
                h =>
                {
                    h.Editor.FirstDisplayedScrollingColumnIndex = h.Editor.Columns["Ring distribution"].Index;
                    Edit(h, 0, "Ring distribution");
                    var list = h.Editor.EditingControl as ComboBox;
                    if (list != null) list.DroppedDown = true;
                }, h => (h.Editor.EditingControl as ComboBox)?.DroppedDown == true, h => new[]
            {
                Whole(h),
                Cell(h, 0, "Ring distribution", "Windows' combo box cell, its list open: the column's choices"),
            });

            yield return Make("Piles, paste past the last row", name, theme, () => Editor(RebarXTables.Piles, theme),
                h =>
                {
                    // Two lines pasted at B-02's Pile: the first is B-02 as it is, the second a row inserted at the end.
                    h.Editor.CurrentCell = h.Editor.Rows[4].Cells["Pile"];
                    h.Editor.PasteText("B-02" + Tab + "P3" + Tab + "512343.80" + Tab + "2731122.05" + Tab + "-3.00" + Tab + "-25.00" + Line
                                       + "B-03" + Tab + "P2" + Tab + "512347.40" + Tab + "2731122.05" + Tab + "-2.50" + Tab + "-15.50" + Line);
                    h.Editor.ClearSelection();
                }, h => h.Editor.EditorRows.Count == 6, h => new[]
            {
                Whole(h),
                Cell(h, 5, "Pile", "B-03 inserted by the paste, one batch, at the end"),
            });

            yield return Make("Piles, an Arabic pile mark", name, theme,
                () => Editor(RebarXTables.Piles, theme, rows: TableEditorSamples.PilesWithArabicMark()),
                h => TypeAndLeave(h, 5, "Easting", TableEditorSamples.ArabicEasting, "Northing"),
                h => h.Editor.IsCurrentCellInEditMode && h.Editor.CurrentCell.ErrorText.Length > 0, h => new[]
            {
                Whole(h),
                Cell(h, 5, "Pile", "Pile mark in Arabic, laid out by bidi in a left-to-right grid (#566), frozen with its column"),
                Cell(h, 5, "Easting", "Arabic-Indic digits are text to Excel: refused, the editor kept open"),
            });
        }

        // ---- the answers part (W-S7 part 3): waits, findings and Excel's refusals ----

        private static IEnumerable<Scenario> Answers(string name, WindowTheme theme)
        {
            yield return Make("Piles, edits waiting for Excel", name, theme, () => Editor(RebarXTables.Piles, theme),
                h =>
                {
                    TableEditor e = h.Editor;
                    e.SetPending(e.EditorRows[1], "Easting", true);
                    e.SetRowPending(e.EditorRows[2], RowPending.Deleted);
                    TableEditorRow added = e.InsertRow(new Dictionary<string, CellValue> { { "Pile", CellValue.FromText("B-03") }, { "Type", CellValue.FromText("P2") } });
                    e.SetRowPending(added, RowPending.Added);
                    e.ClearSelection();
                }, h => h.Editor.EditorRows.Count == 6, h => new[]
            {
                Whole(h),
                Cell(h, 1, "Easting", "Waiting cell: warning-300 at 0.75, warning-600 text; tooltip 'Waiting for Excel'"),
                Cell(h, 2, "Pile", "Row waiting to be deleted: destructive-600, struck, 2-px edge; × off"),
                Cell(h, 5, "Pile", "Row added, waiting: info text and 2-px edge, at the end"),
            });

            yield return Make("Piles, a waiting cell and an added row selected", name, theme, () => Editor(RebarXTables.Piles, theme),
                h =>
                {
                    TableEditor e = h.Editor;
                    e.SetPending(e.EditorRows[1], "Easting", true);
                    TableEditorRow added = e.InsertRow(new Dictionary<string, CellValue> { { "Pile", CellValue.FromText("B-03") } });
                    e.SetRowPending(added, RowPending.Added);
                    e.Focus();
                    e.CurrentCell = e.Rows[1].Cells["Easting"];
                    e.Rows[5].Cells["Pile"].Selected = true;
                    h.RevealFocusCues();
                }, h => h.Editor.ContainsFocus, h => new[]
            {
                Whole(h),
                Cell(h, 1, "Easting", "Selected waiting cell: its fill kept, a 2-px frame in Highlight (#147 N3)"),
                Cell(h, 5, "Pile", "Selected added row's cell: the edge on a 2-px gutter in the row's background"),
            });

            yield return Make("Piles, findings and Excel's refusals", name, theme, () => Editor(RebarXTables.Piles, theme),
                h =>
                {
                    TableEditor e = h.Editor;
                    e.SetFinding(e.EditorRows[0], "Toe", mbi.platform.validation.Severity.Warning, "The toe is above the cut-off of the next pile.");
                    e.ShowConflict(e.EditorRows[1], "Easting", CellValue.FromNumber(512344.1), "Excel holds another value: it was changed by hand.");
                    e.ShowRefusedDelete(e.EditorRows[3], "Excel refused the delete: the sheet is protected.");
                }, null, h => new[]
            {
                Whole(h),
                Cell(h, 0, "Toe", "Warning on its glyph, 'Warning:' first; the row in warning-600"),
                Cell(h, 1, "Easting", "Conflict: Excel's value shown again, its words on the glyph; the row in destructive-600"),
                RowHeaderOf(h, 3, "Refused delete: the row header's glyph, 'Error:' first"),
            });
        }

        /// <summary>The × of A-02 under the pointer and of A-03 pressed, for a still picture: a scripted capture moves no pointer.</summary>
        private static readonly IReadOnlyDictionary<int, PushButtonState> Shown =
            new Dictionary<int, PushButtonState> { [1] = PushButtonState.Hot, [2] = PushButtonState.Pressed };

        private static Scenario Make(string state, string themeName, WindowTheme theme, Func<TableEditor> open, Action<TableEditorHost> step,
                                     Func<TableEditorHost, bool> done, Func<TableEditorHost, IEnumerable<Marker>> markers)
        {
            return new Scenario(
                Surface,
                state + ", " + themeName,
                Sizes(),
                ShowMode.Modeless,
                () => new TableEditorHost(theme, open(), step, done),
                form => ((TableEditorHost)form).Ready,
                form => markers((TableEditorHost)form));
        }

        /// <summary>
        /// An editor on one of RebarX's tables in the window's colours, its descriptions and its derived and italic values
        /// set, bound to a read of its rows.
        /// </summary>
        private static TableEditor Editor(TableSchema schema, WindowTheme theme, IReadOnlyList<CellValue[]> rows = null,
                                          IReadOnlyDictionary<int, PushButtonState> shown = null)
        {
            TableEditorColours colours = TableEditorColours.For(theme);
            TableEditor editor = shown == null ? new TableEditor(schema, colours) : new ShownStatesEditor(schema, colours, shown);
            try
            {
                editor.ThemeApi = NativeControlThemeApi.Instance;
                editor.NumberFormat = TableEditorSamples.ExcelNumbers;
                foreach (ColumnSpec column in schema.Columns) editor.SetTip(column.Header, new ColumnTip(column.Header, TableEditorSamples.TipPending));
                if (schema == RebarXTables.LongitudinalZones || schema == RebarXTables.SpiralZones || schema == RebarXTables.RingZones) TableEditorSamples.AddFromTo(editor);
                if (schema == RebarXTables.PileTypes) TableEditorSamples.AddTypeFallbacks(editor);
                editor.Bind(TableEditorSamples.Read(schema, rows ?? TableEditorSamples.RowsOf(schema)));
                return editor;
            }
            catch
            {
                editor.Dispose();
                throw;
            }
        }

        private const string Tab = "\t";
        private const string Line = "\r\n";

        /// <summary>The concept page's own spelling of an easting, a space between thousands, which Excel keeps as text.</summary>
        private const string ConceptEasting = "512 343.80";

        /// <summary>Opens Windows' editor on a cell, as a keystroke or F2 does.</summary>
        private static void Edit(TableEditorHost host, int row, string header)
        {
            host.Editor.Focus();
            host.Editor.CurrentCell = host.Editor.Rows[row].Cells[header];
            host.Editor.BeginEdit(true);
        }

        /// <summary>
        /// Types a text into a cell and tries to leave it for another, as Enter or Tab does: stage 1 runs, and a refusal keeps
        /// the editor and the cell.
        /// </summary>
        private static void TypeAndLeave(TableEditorHost host, int row, string header, string text, string next)
        {
            Edit(host, row, header);
            host.Editor.EditingControl.Text = text;
            host.Editor.NotifyCurrentCellDirty(true);
            try
            {
                host.Editor.CurrentCell = host.Editor.Rows[row].Cells[next];
            }
            catch (InvalidOperationException)
            {
                // WinForms says so when a cell's validation keeps the current cell.
            }
        }

        private static void ScrollToEnd(TableEditorHost host) =>
            host.Editor.FirstDisplayedScrollingColumnIndex = host.Editor.Columns.Cast<DataGridViewColumn>().OrderBy(c => c.DisplayIndex).Last().Index;

        // ---- markers ----

        private static Marker Whole(TableEditorHost host) => new Marker("TableEditor (DataGridView)", host.Editor);

        private static Marker Area(TableEditorHost host, string element, Func<TableEditor, Rectangle> area) =>
            new Marker(element, host.Editor, () => area(host.Editor));

        private static Marker Header(TableEditorHost host, string header, string element) =>
            Area(host, element, e => e.GetCellDisplayRectangle(e.Columns[header].Index, -1, false));

        private static Marker Cell(TableEditorHost host, int row, string header, string element) =>
            Area(host, element, e => e.GetCellDisplayRectangle(e.Columns[header].Index, row, false));

        private static Marker Delete(TableEditorHost host, int row, string element) =>
            Area(host, element, e => e.GetCellDisplayRectangle(e.DeleteColumn.Index, row, false));

        private static Marker RowHeaderOf(TableEditorHost host, int row, string element) =>
            Area(host, element, e => e.GetCellDisplayRectangle(-1, row, false));

        /// <summary>An editor that shows the × of some rows under the pointer or pressed, for a still picture.</summary>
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
