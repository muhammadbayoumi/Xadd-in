using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.editing;
using mbi.platform.hosting;

namespace mbi.platform.window
{
    /// <summary>
    /// A one-row table shown as its record (<see cref="TableView.ShowAsRecord"/>; R4 step 1b, #1022): one column of sections,
    /// each a heading, a short line under it, and a read-only grid of rows Column · Value · Unit or other choices · Source
    /// (concept v26's Settings). The values are the table's own grid's, formatted by it (<see cref="TableEditor.FormatCell"/>),
    /// so a number, a choice or an italic fallback reads as it does in the table; the grid stays hidden behind it, bound to
    /// the same read. UI thread only.
    /// </summary>
    internal sealed class TableRecord : Panel
    {
        internal const string ColumnName = "Column";
        internal const string ValueName = "Value";
        internal const string UnitName = "Unit";
        internal const string SourceName = "Source";

        // The section's grid's header words (v26: review-v26.html:604).
        internal const string ColumnHeader = "Column";
        internal const string ValueHeader = "Value";
        internal const string UnitHeader = "Unit or other choices";
        internal const string SourceHeader = "Source";

        // Logical px. Above a section's heading and under it: Claude's Settings sheet, its h3's margin 22px 0 2px (Oxygen
        // drafts/mbi-window/mock-up/index.html:144, measured from Claude's app). Between the heading's line and the grid:
        // the table's own caption gap (TableView.LookCaption, 8). The page's body gives the gutter, as for a table.
        private const int Gutter = 0;
        private const int SectionGap = 22;
        private const int LineGap = 2;
        private const int GridGap = 8;
        // Between the choices the Unit cell lists.
        internal const string ChoiceSeparator = " · ";

        private readonly TableEditor _editor;
        private readonly IControlThemeApi _themeApi;
        private readonly List<Part> _parts = new List<Part>();
        private WindowTheme _theme;
        private int _dpi = DpiScale.Default;
        private Font _font;
        private Font _headingFont;

        internal TableRecord(TableEditor editor, IReadOnlyList<RecordSection> sections, WindowTheme theme, int dpi, IControlThemeApi themeApi)
        {
            _editor = editor;
            _themeApi = themeApi;
            _theme = theme;
            AutoScroll = true;
            foreach (RecordSection section in sections)
            {
                var part = new Part
                {
                    Section = section,
                    Heading = new Label { AutoSize = false, UseMnemonic = false, Text = section.Title, Name = "heading:" + section.Title },
                    Line = section.Description == null ? null : new Label { AutoSize = false, UseMnemonic = false, Text = section.Description },
                    Grid = NewGrid(section),
                };
                Controls.Add(part.Heading);
                if (part.Line != null) Controls.Add(part.Line);
                Controls.Add(part.Grid);
                _parts.Add(part);
            }
            ApplyTheme(theme);
            ApplyDpi(dpi);
        }

        /// <summary>Each section's grid, in order, for tests and the gallery.</summary>
        internal IReadOnlyList<DataGridView> Grids => _parts.Select(p => p.Grid).ToList();

        /// <summary>Each section's heading, in order, for tests and the gallery.</summary>
        internal IReadOnlyList<Label> Headings => _parts.Select(p => p.Heading).ToList();

        /// <summary>The height that shows every section whole.</summary>
        internal int ContentHeight
        {
            get
            {
                int y = 0;
                foreach (Part part in _parts) y += PartHeight(part, first: y == 0);
                return y;
            }
        }

        /// <summary>Fills the values from the table's grid: its first row, or blanks while it holds none.</summary>
        internal void Fill()
        {
            int row = _editor.Rows.Count > 0 ? 0 : -1;
            foreach (Part part in _parts)
            {
                for (int i = 0; i < part.Section.Rows.Count; i++)
                {
                    RecordRow record = part.Section.Rows[i];
                    DataGridViewRow line = part.Grid.Rows[i];
                    if (record.IsFixed) continue;
                    DataGridViewCell value = line.Cells[ValueName];
                    DataGridViewCell unit = line.Cells[UnitName];
                    ColumnSpec spec = _editor.Schema.FindColumn(record.Header);
                    if (row < 0)
                    {
                        value.Value = string.Empty;
                        value.ToolTipText = string.Empty;
                        value.Style = new DataGridViewCellStyle();
                        unit.Value = UnitOf(spec, null);
                        continue;
                    }
                    int column = _editor.Columns[spec.Header].Index;
                    object raw = _editor.Rows[row].Cells[column].Value;
                    DataGridViewCellFormattingEventArgs shown = _editor.FormatCell(column, row, raw, new DataGridViewCellStyle(_editor.DefaultCellStyle));
                    value.Value = shown.Value as string ?? string.Empty;
                    value.Style = new DataGridViewCellStyle
                    {
                        Alignment = shown.CellStyle.Alignment,
                        Font = shown.CellStyle.Font != null && shown.CellStyle.Font.Italic ? shown.CellStyle.Font : null,
                    };
                    value.ToolTipText = _editor.ToolTipOf(column, row) ?? string.Empty;
                    unit.Value = UnitOf(spec, value.Value as string);
                }
                Unselect(part.Grid);
            }
            // The values' widths are known only now: a column fitted before them cuts a choice (#1022's pictures).
            FitColumns();
        }

        /// <summary>
        /// What the Unit cell says: a number's unit; for a choice column, the choices other than the one shown, so the row
        /// says what else it could be (v26's "Unit or other choices"); otherwise nothing.
        /// </summary>
        internal static string UnitOf(ColumnSpec spec, string shown)
        {
            if (spec.Type == ColumnType.Choice)
            {
                IEnumerable<string> others = spec.Choices.Where(c => !string.Equals(c, shown, StringComparison.OrdinalIgnoreCase));
                return string.Join(ChoiceSeparator, others);
            }
            return spec.Unit ?? string.Empty;
        }

        internal void ApplyTheme(WindowTheme theme)
        {
            _theme = theme;
            BackColor = theme.Background;
            TableEditorColours colours = TableEditorColours.For(theme);
            foreach (Part part in _parts)
            {
                part.Heading.ForeColor = theme.Foreground;
                part.Heading.BackColor = theme.Background;
                if (part.Line != null)
                {
                    part.Line.ForeColor = theme.MutedForeground;
                    part.Line.BackColor = theme.Background;
                }
                Colour(part.Grid, colours);
            }
            AskForNativeParts();
        }

        /// <inheritdoc />
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            AskForNativeParts();
        }

        // The page's scroll bar in the pack's look, as the table's grid asks for its own (TableEditor.AskForNativeParts):
        // a dark pack's scroll bar is otherwise Windows' light one (#1022's pictures).
        private void AskForNativeParts()
        {
            if (_themeApi == null || !IsHandleCreated) return;
            _themeApi.SetDarkParts(Handle, _editor.DarkNativeLook);
        }

        // A read-only record shows no selection until the user moves into a section: Windows selects a grid's first cell
        // when it is made, which reads as a choice the user made (#1022's pictures).
        private static void Unselect(DataGridView grid)
        {
            if (grid.IsHandleCreated) grid.CurrentCell = null;
            grid.ClearSelection();
        }

        internal void ApplyDpi(int dpi)
        {
            _dpi = dpi <= 0 ? DpiScale.Default : dpi;
            Font oldFont = _font, oldHeading = _headingFont;
            _font = PageArea.NewFont(_dpi);
            _headingFont = new Font(_font, FontStyle.Bold);
            int rowHeight = _editor.RowTemplate.Height;
            foreach (Part part in _parts)
            {
                part.Heading.Font = _headingFont;
                if (part.Line != null) part.Line.Font = _font;
                part.Grid.Font = _editor.Font;
                part.Grid.RowTemplate.Height = rowHeight;
                foreach (DataGridViewRow row in part.Grid.Rows) row.Height = rowHeight;
                if (part.Grid.IsHandleCreated) part.Grid.ColumnHeadersHeight = rowHeight;
            }
            FitColumns();
            oldFont?.Dispose();
            oldHeading?.Dispose();
            PerformLayout();
        }

        /// <inheritdoc />
        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            int width = Math.Max(0, ClientSize.Width - 2 * Scaled(Gutter));
            int x = Scaled(Gutter);
            int y = AutoScrollPosition.Y;
            bool first = true;
            foreach (Part part in _parts)
            {
                y += first ? 0 : Scaled(SectionGap);
                part.Heading.Bounds = new Rectangle(x, y, width, part.Heading.Font.Height);
                y += part.Heading.Height + Scaled(LineGap);
                if (part.Line != null)
                {
                    part.Line.Bounds = new Rectangle(x, y, width, part.Line.Font.Height);
                    y += part.Line.Height;
                }
                y += Scaled(GridGap);
                part.Grid.Bounds = new Rectangle(x, y, width, GridHeight(part.Grid));
                y += part.Grid.Height;
                first = false;
            }
            AutoScrollMinSize = new Size(0, y - AutoScrollPosition.Y);
        }

        /// <inheritdoc />
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _font?.Dispose();
                _headingFont?.Dispose();
            }
            base.Dispose(disposing);
        }

        private int PartHeight(Part part, bool first)
        {
            int h = first ? 0 : Scaled(SectionGap);
            h += (part.Heading.Font?.Height ?? 0) + Scaled(LineGap);
            if (part.Line != null) h += part.Line.Font?.Height ?? 0;
            return h + Scaled(GridGap) + GridHeight(part.Grid);
        }

        private static int GridHeight(DataGridView grid) =>
            (grid.ColumnHeadersVisible ? Math.Max(grid.ColumnHeadersHeight, grid.RowTemplate.Height) : 0)
            + grid.Rows.GetRowsHeight(DataGridViewElementStates.Visible);

        private int Scaled(int logical) => DpiScale.ToPixels(logical, _dpi);

        private DataGridView NewGrid(RecordSection section)
        {
            var grid = new DataGridView
            {
                AutoGenerateColumns = false,
                BorderStyle = BorderStyle.None,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToOrderColumns = false,
                AllowUserToResizeRows = false,
                AllowUserToResizeColumns = false,
                ReadOnly = true,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.CellSelect,
                MultiSelect = false,
                ScrollBars = ScrollBars.None,
                ShowCellToolTips = true,
                StandardTab = true,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
                AccessibleName = section.Title,
                Name = "grid:" + section.Title,
            };
            grid.Columns.Add(TextColumn(ColumnName, ColumnHeader, DataGridViewAutoSizeColumnMode.None));
            grid.Columns.Add(TextColumn(ValueName, ValueHeader, DataGridViewAutoSizeColumnMode.None));
            grid.Columns.Add(TextColumn(UnitName, UnitHeader, DataGridViewAutoSizeColumnMode.None));
            grid.Columns.Add(TextColumn(SourceName, SourceHeader, DataGridViewAutoSizeColumnMode.Fill));
            grid.Columns[ValueName].HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight;
            foreach (RecordRow record in section.Rows)
            {
                int i = grid.Rows.Add();
                DataGridViewRow line = grid.Rows[i];
                line.Tag = record;
                line.Cells[ColumnName].Value = record.IsFixed ? record.Label : _editor.Schema.FindColumn(record.Header).Header;
                line.Cells[SourceName].Value = record.Source ?? string.Empty;
                if (record.IsFixed)
                {
                    line.Cells[ValueName].Value = record.FixedValue;
                    line.Cells[ValueName].Style.Alignment = DataGridViewContentAlignment.MiddleRight;
                    line.Cells[UnitName].Value = record.FixedUnit ?? string.Empty;
                }
            }
            grid.HandleCreated += (s, e) =>
            {
                grid.ColumnHeadersHeight = grid.RowTemplate.Height;
                FitColumns();
                // Windows sets the first cell current as the handle is made, after this event: cleared once it has.
                grid.BeginInvoke((MethodInvoker)(() => { if (!grid.IsDisposed && !grid.Focused) Unselect(grid); }));
            };
            grid.GotFocus += (s, e) => { if (grid.CurrentCell == null && grid.RowCount > 0) grid.CurrentCell = grid.Rows[0].Cells[0]; };
            grid.LostFocus += (s, e) => Unselect(grid);
            return grid;
        }

        private static DataGridViewTextBoxColumn TextColumn(string name, string header, DataGridViewAutoSizeColumnMode mode) =>
            new DataGridViewTextBoxColumn
            {
                Name = name,
                HeaderText = header,
                SortMode = DataGridViewColumnSortMode.NotSortable,
                AutoSizeMode = mode,
                ReadOnly = true,
            };

        // Column, Value and Unit take their longest text across every section, so the sections' columns line up (#1022's
        // pictures); Source fills what is left. Each grid's text is measured with its handle, so a grid without one waits.
        private void FitColumns()
        {
            if (_parts.Any(p => !p.Grid.IsHandleCreated)) return;
            foreach (string name in new[] { ColumnName, ValueName, UnitName })
            {
                int width = _parts.Max(p => p.Grid.Columns[name].GetPreferredWidth(DataGridViewAutoSizeColumnMode.AllCells, true));
                foreach (Part part in _parts) part.Grid.Columns[name].Width = width;
            }
        }

        // The table's grid's colours (TableEditor.ApplyColours), so a record reads as the table it shows.
        private static void Colour(DataGridView grid, TableEditorColours colours)
        {
            Color back = colours.Background;
            grid.BackgroundColor = back;
            grid.GridColor = colours.GridLine;
            grid.DefaultCellStyle.BackColor = back;
            grid.DefaultCellStyle.ForeColor = colours.Foreground;
            grid.DefaultCellStyle.SelectionBackColor = SystemColors.Highlight;
            grid.DefaultCellStyle.SelectionForeColor = SystemColors.HighlightText;
            grid.DefaultCellStyle.WrapMode = DataGridViewTriState.False;
            grid.RowsDefaultCellStyle.BackColor = back;
            Color? headerBack = colours.HeaderBack;
            Color? headerFore = colours.HeaderFore;
            grid.EnableHeadersVisualStyles = !headerBack.HasValue;
            DataGridViewCellStyle style = grid.ColumnHeadersDefaultCellStyle;
            style.BackColor = headerBack ?? SystemColors.Control;
            style.ForeColor = headerFore ?? SystemColors.WindowText;
            style.SelectionBackColor = headerBack ?? SystemColors.Control;
            style.SelectionForeColor = headerFore ?? SystemColors.WindowText;
            style.WrapMode = DataGridViewTriState.False;
            grid.ColumnHeadersBorderStyle = headerBack.HasValue ? DataGridViewHeaderBorderStyle.Single : DataGridViewHeaderBorderStyle.Raised;
        }

        private sealed class Part
        {
            public RecordSection Section;
            public Label Heading;
            public Label Line;
            public DataGridView Grid;
        }
    }
}
