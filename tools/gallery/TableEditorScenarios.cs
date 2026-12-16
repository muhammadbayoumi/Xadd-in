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

namespace mbi.gallery
{
    /// <summary>
    /// W-S7's states of the editable grid (#147), each in the light and the dark theme, at the page's floor
    /// (<see cref="WindowSizes.PageFloor"/>, 320), 600 and 960 wide and 400 high, on RebarX's six tables. The window's frame
    /// is not built yet (W-S6 is held), so the grid is drawn alone, in a plain form.
    /// </summary>
    public static class TableEditorScenarios
    {
        public const string Surface = "TableEditor";

        private const int PageHeight = 400;

        /// <summary>The page's widths and height in logical pixels, taken at the display's scale, as the window will be.</summary>
        public static IReadOnlyList<ScenarioSize> Sizes()
        {
            int dpi = Native.SystemDpi() > 0 ? Native.SystemDpi() : 96;
            Func<int, int> scale = px => (int)Math.Round(px * dpi / 96.0);
            return new[] { WindowSizes.PageFloor, 600, 960 }
                .Select(w => new ScenarioSize(w.ToString(), new Size(scale(w), scale(PageHeight)))).ToArray();
        }

        public static IEnumerable<Scenario> All()
        {
            foreach (EditorTheme theme in EditorTheme.Both)
            {
                yield return Make("Piles, normal list", theme, () => Editor(RebarXTables.Piles, theme), null, null, h => new[]
                {
                    Whole(h),
                    Header(h, "Easting", "Header Easting (words only; tooltip = description)"),
                    Cell(h, 0, "Pile", "Text cell, left-aligned"),
                    Cell(h, 0, "Easting", "Number cell, 0.000, right-aligned"),
                    Delete(h, 0, "Delete button ×"),
                });

                yield return Make("Preferences, one row", theme, () => Editor(RebarXTables.Preferences, theme),
                    // Twelve columns run past every width: the grid is scrolled to its end, where the × is.
                    h => h.Editor.FirstDisplayedScrollingColumnIndex = h.Editor.Columns.Count - 2, null, h => new[]
                {
                    Whole(h),
                    Header(h, "Spiral end turns", "Header Spiral end turns (the last column)"),
                    Cell(h, 0, "Spiral end turns", "Choice cell, text, left-aligned"),
                    Delete(h, 0, "Delete button × off (tooltip: the one-row rule)"),
                });

                yield return Make("Piles, empty table", theme, () => Editor(RebarXTables.Piles, theme, rows: new CellValue[0][]), null, null, h => new[]
                {
                    Whole(h),
                    RowHeaderOf(h, 0, "New-row line (Windows' own)"),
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
                    Area(h, "Skeleton (W-S5 exception)", e => new Rectangle(0, e.ColumnHeadersHeight, e.ClientSize.Width, e.ClientSize.Height - e.ColumnHeadersHeight)),
                });

                yield return Make("Preferences, longest real text", theme, () => Editor(RebarXTables.Preferences, theme),
                    h => h.Editor.FirstDisplayedScrollingColumnIndex = h.Editor.Columns["Size change lap position"].Index, null, h => new[]
                {
                    Whole(h),
                    Header(h, "Size change lap position", "Longest header"),
                    Cell(h, 0, "Ring distribution", "Longest value: From top with bottom ring"),
                });

                yield return Make("Piles, 200 rows scrolled", theme, () => Editor(RebarXTables.Piles, theme, rows: RebarXSamples.ManyPilesRows()),
                    h => h.Editor.FirstDisplayedScrollingRowIndex = 120, null, h => new[]
                {
                    Whole(h),
                    RowHeaderOf(h, 120, "Row 121 of 200 at the top"),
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
                    Cell(h, 1, "Easting", "Editor kept open; error glyph, its text the stage-1 message"),
                });

                yield return Make("Piles, an error row and a warning row", theme, () =>
                {
                    // B-01 with its Type left blank: the read itself finds it.
                    List<CellValue[]> rows = RebarXSamples.PilesRows().Select(r => r.ToArray()).ToList();
                    rows[3][1] = CellValue.Empty;
                    TableEditor editor = Editor(RebarXTables.Piles, theme, rows: rows);
                    // A-03, P2, cut-off -2.50 and toe -14.50 hold 12 m, and P2's cage is 14000 mm: RebarX's P-05 warns.
                    editor.SetFinding(editor.FindRow("A-03"), null, P05);
                    return editor;
                }, null, null, h => new[]
                {
                    Whole(h),
                    RowHeaderOf(h, 2, "Warning on the row (A-03, P-05)"),
                    Cell(h, 3, "Type", "Error on the cell (B-01, Type empty)"),
                });

                yield return Make("Piles, a conflict row", theme, () => Editor(RebarXTables.Piles, theme), Conflict, null, h => new[]
                {
                    Whole(h),
                    Cell(h, 1, "Easting", "Excel's value shown again; error glyph with the conflict"),
                });

                // The owner chooses how a waiting row is marked (round 2): the #147 tints alone, or with Supabase's text marks.
                foreach (RowMark mark in new[] { RowMark.Tint, RowMark.TintAndText })
                {
                    RowMark kept = mark;
                    string name = mark == RowMark.Tint ? "tints only" : "tints and text";
                    yield return Make("Piles, waiting for Excel (" + name + ")", theme, () => Editor(RebarXTables.Piles, theme, rowMark: kept), Waiting, null, h => new[]
                    {
                        Whole(h),
                        Cell(h, 1, "Easting", "Cell waiting: warning-300 at 0.75, warning-600 text"),
                        RowHeaderOf(h, 4, kept == RowMark.Tint ? "Row deleted, waiting: destructive-300 at 0.3"
                                                               : "Row deleted, waiting: destructive-300 at 0.3, destructive-default text struck through, 2-px edge"),
                        RowHeaderOf(h, 5, kept == RowMark.Tint ? "Row added, waiting: brand-200 at 0.3"
                                                               : "Row added, waiting: brand-200 at 0.3, brand-link text, 2-px brand-default edge"),
                    });
                }

                // The owner chooses the delete button (round 2): (a) Windows' button cell is "Piles, normal list" and
                // "Preferences, one row"; (b) is a flat × drawn in the cell, shown at rest, under the pointer and pressed.
                yield return Make("Piles, delete x flat (b)", theme, () => Editor(RebarXTables.Piles, theme, deleteLook: DeleteLook.Flat,
                    shown: new Dictionary<int, PushButtonState> { [1] = PushButtonState.Hot, [2] = PushButtonState.Pressed }), null, null, h => new[]
                {
                    Whole(h),
                    Delete(h, 0, "Flat ×, at rest: foreground-muted"),
                    Delete(h, 1, "Flat ×, under the pointer: accent"),
                    Delete(h, 2, "Flat ×, pressed: tertiary"),
                });

                yield return Make("Preferences, one row, delete x flat (b)", theme, () => Editor(RebarXTables.Preferences, theme, deleteLook: DeleteLook.Flat),
                    h => h.Editor.FirstDisplayedScrollingColumnIndex = h.Editor.Columns.Count - 2, null, h => new[]
                {
                    Whole(h),
                    Delete(h, 0, "Flat × off: tertiary-foreground (tooltip: the one-row rule)"),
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
                    Cell(h, 0, "From", "Derived cell the paste reached: error glyph"),
                });

                foreach (TableSchema zones in new[] { RebarXTables.LongitudinalZones, RebarXTables.SpiralZones, RebarXTables.RingZones })
                {
                    TableSchema kept = zones;
                    yield return Make(zones.TableId + ", From and To derived", theme, () => Editor(kept, theme), null, null, h => new[]
                    {
                        Whole(h),
                        Cell(h, 1, "Length", "Typed Length"),
                        Cell(h, 1, "From", "From, derived: italic, read-only"),
                        Cell(h, 1, "To", "To, derived: italic, read-only"),
                    });
                }

                yield return Make("PileTypes, italic Cover and Pile count", theme, () => Editor(RebarXTables.PileTypes, theme), null, null, h => new[]
                {
                    Whole(h),
                    Cell(h, 0, "Cover", "Blank Cover: Preferences' 75 in italics, editable"),
                    Cell(h, 2, "Cover", "Typed Cover"),
                    Cell(h, 0, "Pile count", "Blank Pile count: rows in Piles, in italics"),
                });
            }
        }

        /// <summary>The words of Issues.cs for RebarX's rule P-05; the window's own words for it are #296's, paused.</summary>
        private const string P05 = "P-05, Warning: a pile's levels do not hold its type's cage";

        private static Scenario Make(string state, EditorTheme theme, Func<TableEditor> open, Action<TableEditorHost> step,
                                     Func<TableEditorHost, bool> done, Func<TableEditorHost, IEnumerable<Marker>> markers)
        {
            return new Scenario(
                Surface,
                state + ", " + theme.Name,
                Sizes(),
                ShowMode.Modeless,
                () => new TableEditorHost(theme, open(), step, done),
                form => ((TableEditorHost)form).Ready,
                form => markers((TableEditorHost)form));
        }

        /// <summary>An editor on one of RebarX's tables, its descriptions and derived values set, bound to a read of its rows.</summary>
        private static TableEditor Editor(TableSchema schema, EditorTheme theme, IReadOnlyList<CellValue[]> rows = null,
                                          RowMark rowMark = RowMark.Tint, DeleteLook deleteLook = DeleteLook.Native,
                                          IReadOnlyDictionary<int, PushButtonState> shown = null)
        {
            TableEditor editor = shown == null ? new TableEditor(schema, theme.Colours) : new ShownStatesEditor(schema, theme.Colours, shown);
            editor.NumberFormat = RebarXSamples.ExcelNumbers;
            editor.RowMark = rowMark;
            editor.DeleteLook = deleteLook;
            // A table of one row: its own description's first sentence names the rule.
            editor.OneRowRule = schema.KeyHeaders.Count == 0 ? FirstSentence(schema.Layout.Description) : null;
            foreach (KeyValuePair<string, string> tip in RebarXSamples.TipsOf(schema)) editor.SetTip(tip.Key, new ColumnTip(tip.Key, tip.Value));
            if (schema == RebarXTables.LongitudinalZones || schema == RebarXTables.SpiralZones || schema == RebarXTables.RingZones)
                RebarXSamples.AddFromTo(editor);
            if (schema == RebarXTables.PileTypes) RebarXSamples.AddTypeFallbacks(editor, RebarXSamples.PilesRows());

            editor.Bind(RebarXSamples.Read(schema, rows ?? RebarXSamples.RowsOf(schema)));
            return editor;
        }

        private static string FirstSentence(string text)
        {
            int end = text.IndexOf(". ", StringComparison.Ordinal);
            return end < 0 ? text : text.Substring(0, end + 1);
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
            TableEditorRow added = editor.AddNewRow(new Dictionary<string, CellValue>
            {
                ["Pile"] = CellValue.FromText("B-03"),
                ["Type"] = CellValue.FromText("P2"),
                ["Easting"] = CellValue.FromNumber(512347.40),
                ["Northing"] = CellValue.FromNumber(2731122.05),
                ["Cut-off"] = CellValue.FromNumber(-2.50),
                ["Toe"] = CellValue.FromNumber(-15.50),
            });
            editor.SetRowPending(added, RowPending.Added);
            editor.ClearSelection();
        }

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
