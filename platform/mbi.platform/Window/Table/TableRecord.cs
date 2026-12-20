using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.editing;
using mbi.platform.hosting;

namespace mbi.platform.window
{
    /// <summary>
    /// A one-row table shown as its record (<see cref="TableView.ShowAsRecord"/>; R4 step 1b, #1022): one column of sections,
    /// each a heading, a short line under it, and a read-only grid of rows Column · Value · Unit · Source (concept v26's
    /// Settings, with the owner's header words). The values are the table's own grid's, formatted by it
    /// (<see cref="TableEditor.FormatCell"/>), so a number, a choice or an italic fallback reads as it does in the table; the
    /// grid stays hidden behind it, bound to the same read. What the read found wrong is never silent: a problem on a
    /// column colours its value and says why on its tooltip, and every problem is listed above the sections. While the
    /// table loads, the values show the window's skeleton. UI thread only.
    /// </summary>
    internal sealed class TableRecord : Panel
    {
        internal const string ColumnName = "Column";
        internal const string ValueName = "Value";
        internal const string UnitName = "Unit";
        internal const string SourceName = "Source";

        // The section's grid's header words: v26's "Column" for the row's label (review-v26.html:604), then the owner's
        // «Value, Unit, Source» (#1022 -7883720469).
        internal const string ColumnHeader = "Column";
        internal const string ValueHeader = "Value";
        internal const string UnitHeader = "Unit";
        internal const string SourceHeader = "Source";

        // Logical px, the window's own rule (class T): above a section's heading and under it, Claude's Settings sheet, its
        // h3's margin 22px 0 2px (Oxygen drafts/mbi-window/mock-up/index.html:144, measured from Claude's app); between the
        // heading's line and the grid, the table's own caption gap (TableView.LookCaption, 8). Supabase's PageSection spaces
        // its parts gap-1, gap-6 and pt-12 (PageSection/index.tsx@86c813ec:9, 68, 77): not taken, the window's rule holds.
        // The page's body gives the gutter, as for a table.
        private const int SectionGap = 22;
        private const int LineGap = 2;
        private const int GridGap = 8;
        // The skeleton's block, as the table's (W-S5, #181; TableEditor.PaintSkeleton): 8 in, 16 high, rounded-md 6.
        private const int SkeletonInset = 8;
        private const int SkeletonBar = 16;
        private const int SkeletonRadius = 6;
        // Between the choices the Unit cell lists.
        internal const string ChoiceSeparator = " · ";

        private readonly TableEditor _editor;
        private readonly IControlThemeApi _themeApi;
        private readonly List<Part> _parts = new List<Part>();
        private readonly Label _problems;
        private WindowTheme _theme;
        private TableEditorColours _colours;
        private int _dpi = DpiScale.Default;
        private Font _headingFont;
        // The grid's font, the record's own copy: the table's grid disposes its own as the DPI changes.
        private Font _font;
        private bool _loading;

        internal TableRecord(TableEditor editor, IReadOnlyList<RecordSection> sections, WindowTheme theme, int dpi, IControlThemeApi themeApi)
        {
            _editor = editor;
            _themeApi = themeApi;
            _theme = theme;
            AutoScroll = true;
            _problems = new Label { AutoSize = false, UseMnemonic = false, Visible = false, Name = "problems" };
            Controls.Add(_problems);
            foreach (RecordSection section in sections)
            {
                var part = new Part
                {
                    Section = section,
                    // WinForms has no heading role; the heading's name is its title, and the grid says the line under it.
                    Heading = new Label { AutoSize = false, UseMnemonic = false, Text = section.Title, Name = "heading:" + section.Title, AccessibleName = section.Title },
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
        internal IReadOnlyList<DataGridView> Grids => _parts.Select(p => (DataGridView)p.Grid).ToList();

        /// <summary>Each section's heading, in order, for tests and the gallery.</summary>
        internal IReadOnlyList<Label> Headings => _parts.Select(p => p.Heading).ToList();

        /// <summary>Each section's line under its heading, or null, in order, for tests.</summary>
        internal IReadOnlyList<Label> Lines => _parts.Select(p => p.Line).ToList();

        /// <summary>The problems above the sections, for tests and the gallery; hidden while there is none.</summary>
        internal Label ProblemsLabel => _problems;

        /// <summary>Whether the read found problems, which the label above the sections lists.</summary>
        internal bool ShowsProblems => _problems?.Tag != null;

        /// <summary>Whether the values show the skeleton, as the table does while it loads.</summary>
        internal bool ShowsSkeleton => _loading;

        /// <summary>The height that shows every section whole.</summary>
        internal int ContentHeight
        {
            get
            {
                int y = ProblemsHeight(Math.Max(1, ClientSize.Width));
                foreach (Part part in _parts) y += PartHeight(part, first: y == 0);
                return y;
            }
        }

        /// <summary>
        /// Fills the values from the table's grid: its first row, or blanks while it holds none; the skeleton while it loads.
        /// <paramref name="problems"/> are the read's, or null for none.
        /// </summary>
        internal void Fill(IReadOnlyList<TableProblem> problems)
        {
            _loading = _editor.IsLoading;
            int row = !_loading && _editor.Rows.Count > 0 ? 0 : -1;
            List<TableProblem> found = _loading || problems == null ? new List<TableProblem>() : problems.ToList();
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
                    List<TableProblem> own = found.Where(p => p.Header != null && TableHeaders.Comparer.Equals(p.Header, spec.Header)).ToList();
                    value.Style = new DataGridViewCellStyle();
                    if (row < 0)
                    {
                        value.Value = string.Empty;
                        value.ToolTipText = Tip(own, null);
                        unit.Value = _loading ? string.Empty : UnitOf(spec, null);
                    }
                    else
                    {
                        int column = _editor.Columns[spec.Header].Index;
                        object raw = _editor.Rows[row].Cells[column].Value;
                        DataGridViewCellFormattingEventArgs shown = _editor.FormatCell(column, row, raw, new DataGridViewCellStyle(_editor.DefaultCellStyle));
                        value.Value = shown.Value as string ?? string.Empty;
                        value.Style.Alignment = shown.CellStyle.Alignment;
                        if (shown.CellStyle.Font != null && shown.CellStyle.Font.Italic) value.Style.Font = shown.CellStyle.Font;
                        value.ToolTipText = Tip(own, _editor.ToolTipOf(column, row));
                        unit.Value = UnitOf(spec, value.Value as string);
                    }
                    // The cell's own problem in its role's colour (ColourProblems), not the row's: the grid colours a whole
                    // row (#147's «(B)»), which on a record of one row would colour every value for one cell's problem.
                    line.Tag = own.Count > 0 ? own : null;
                }
                Unselect(part.Grid);
                part.Grid.Invalidate();
            }
            ShowProblems(found);
            // The values' widths are known only now: a column fitted before them cuts a choice (#1022's pictures).
            FitColumns();
            PerformLayout();
        }

        /// <summary>
        /// What the Unit cell says: a number's unit; for a choice column, the choices other than the one shown, so the row
        /// says what else it could be; otherwise nothing.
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
            _colours = TableEditorColours.For(theme);
            BackColor = theme.Background;
            _problems.BackColor = theme.Background;
            foreach (Part part in _parts)
            {
                part.Heading.ForeColor = theme.Foreground;
                part.Heading.BackColor = theme.Background;
                if (part.Line != null)
                {
                    part.Line.ForeColor = theme.MutedForeground;
                    part.Line.BackColor = theme.Background;
                }
                _colours.ApplyTo(part.Grid);
            }
            ColourProblems();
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
            Font oldHeading = _headingFont, oldFont = _font;
            _font = new Font(_editor.Font, _editor.Font.Style);
            // The heading is the table's caption's look, bold at the page's size (TableView.LookCaption), under the window's
            // rule; Supabase's section title is text-xl at normal weight (typography.css@86c813ec:6-8), not taken. The line
            // under it is in the grid's font, the size of the values, as Supabase's description is text-sm, its table's size.
            Font page = PageArea.NewFont(_dpi);
            _headingFont = new Font(page, FontStyle.Bold);
            page.Dispose();
            int rowHeight = _editor.RowTemplate.Height;
            SuspendLayout();
            _problems.Font = _font;
            foreach (Part part in _parts)
            {
                part.Heading.Font = _headingFont;
                if (part.Line != null) part.Line.Font = _font;
                part.Grid.Font = _font;
                part.Grid.RowTemplate.Height = rowHeight;
                foreach (DataGridViewRow row in part.Grid.Rows) row.Height = rowHeight;
                if (part.Grid.IsHandleCreated) part.Grid.ColumnHeadersHeight = rowHeight;
            }
            ResumeLayout(false);
            FitColumns();
            oldHeading?.Dispose();
            oldFont?.Dispose();
            PerformLayout();
        }

        /// <inheritdoc />
        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            // AutoScroll lays the panel out as it is set, before its parts are made.
            if (_problems == null) return;
            int width = Math.Max(0, ClientSize.Width);
            int y = AutoScrollPosition.Y;
            int problems = ProblemsHeight(width);
            _problems.Bounds = new Rectangle(0, y, width, problems);
            y += problems;
            bool first = problems == 0;
            foreach (Part part in _parts)
            {
                y += first ? 0 : Scaled(SectionGap);
                part.Heading.Bounds = new Rectangle(0, y, width, part.Heading.Font.Height);
                y += part.Heading.Height + Scaled(LineGap);
                if (part.Line != null)
                {
                    part.Line.Bounds = new Rectangle(0, y, width, part.Line.Font.Height);
                    y += part.Line.Height;
                }
                y += Scaled(GridGap);
                part.Grid.Bounds = new Rectangle(0, y, width, GridHeight(part.Grid));
                y += part.Grid.Height;
                first = false;
            }
            AutoScrollMinSize = new Size(0, y - AutoScrollPosition.Y);
        }

        /// <summary>
        /// Keeps the page where it is when a section's grid takes focus: Windows would scroll the grid's top into view, a jump
        /// away from the cell the keyboard is on; the current cell scrolls itself into view (<see cref="ShowCell"/>).
        /// </summary>
        protected override Point ScrollToControl(Control activeControl) => DisplayRectangle.Location;

        /// <summary>Scrolls the page by a wheel's turn, as a grid over it passes the wheel on (<see cref="RecordGrid"/>).</summary>
        internal void Wheel(int delta) => ScrollTo(WheelTarget(delta));

        /// <summary>Where a wheel's turn scrolls the page to: Windows' lines a notch, each a row high, or a page.</summary>
        internal int WheelTarget(int delta)
        {
            int lines = SystemInformation.MouseWheelScrollLines;
            int step = lines <= 0 ? ClientSize.Height : lines * _editor.RowTemplate.Height;
            return Clamped(-AutoScrollPosition.Y - delta * step / 120);
        }

        /// <summary>Scrolls the page so the grid's current cell is in view, as the keyboard moves it.</summary>
        internal void ShowCell(DataGridView grid)
        {
            int? target = CellTarget(grid);
            if (target.HasValue) ScrollTo(target.Value);
        }

        /// <summary>Where the page scrolls to so the grid's current cell is in view, or null when it is in view already.</summary>
        internal int? CellTarget(DataGridView grid)
        {
            DataGridViewCell cell = grid.CurrentCell;
            if (cell == null) return null;
            // The cell's place in the grid by its rows' heights: Windows gives no display rectangle for a grid not on screen.
            int y = grid.ColumnHeadersVisible ? grid.ColumnHeadersHeight : 0;
            for (int i = 0; i < cell.RowIndex; i++) y += grid.Rows[i].Height;
            int top = grid.Top + y, bottom = top + grid.Rows[cell.RowIndex].Height;
            // The section's first row brings its heading with it.
            if (cell.RowIndex == 0)
            {
                Part part = _parts.First(p => p.Grid == grid);
                top = part.Heading.Top;
            }
            int now = -AutoScrollPosition.Y;
            if (top < 0) return Clamped(now + top);
            if (bottom > ClientSize.Height) return Clamped(now + bottom - ClientSize.Height);
            return null;
        }

        /// <inheritdoc />
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _headingFont?.Dispose();
                _font?.Dispose();
            }
            base.Dispose(disposing);
        }

        private void ScrollTo(int y) => AutoScrollPosition = new Point(0, y);

        private int Clamped(int y) => Math.Max(0, Math.Min(Math.Max(0, AutoScrollMinSize.Height - ClientSize.Height), y));

        // Every problem of the read, each on a line, prefixed as the grid's glyph says it (TableEditorWords): a problem on
        // a column also colours its value, and a problem on no column (a second row, a missing column) is seen only here.
        private void ShowProblems(IReadOnlyList<TableProblem> problems)
        {
            _problems.Text = string.Join(Environment.NewLine, problems.Select(Said));
            _problems.Tag = problems.Count == 0 ? null : (object)problems;
            _problems.Visible = problems.Count > 0;
            ColourProblems();
        }

        private void ColourProblems()
        {
            var problems = _problems.Tag as IReadOnlyList<TableProblem>;
            Color? role = problems == null ? null : RoleOf(problems);
            _problems.ForeColor = role ?? _theme.Foreground;
            foreach (Part part in _parts)
            {
                foreach (DataGridViewRow line in part.Grid.Rows)
                {
                    var own = line.Tag as List<TableProblem>;
                    Color? colour = own == null ? null : RoleOf(own);
                    DataGridViewCell value = line.Cells[ValueName];
                    if (colour.HasValue) value.Style.ForeColor = value.Style.SelectionForeColor = colour.Value;
                }
            }
        }

        private int ProblemsHeight(int width)
        {
            if (_problems == null || !ShowsProblems) return 0;
            Size text = TextRenderer.MeasureText(_problems.Text, _problems.Font, new Size(width, int.MaxValue), TextFormatFlags.WordBreak);
            return text.Height + Scaled(GridGap);
        }

        private static bool IsWarning(TableProblem problem) => problem.Kind == TableProblemKind.MissingOptionalHeader;

        // The grid's roles (TableEditor.RoleOf): an error's colour if any is an error, else a warning's; none under a
        // contrast theme, which keeps Windows' colours.
        private Color? RoleOf(IReadOnlyCollection<TableProblem> problems)
        {
            if (problems.Count == 0) return null;
            return problems.Any(p => !IsWarning(p)) ? _colours.Error : _colours.Warning;
        }

        private string Said(TableProblem problem) =>
            (IsWarning(problem) ? _editor.Words.WarningPrefix : _editor.Words.ErrorPrefix) + " " + problem.Message;

        private string Tip(IEnumerable<TableProblem> problems, string own)
        {
            IEnumerable<string> lines = problems.Select(Said);
            if (!string.IsNullOrEmpty(own)) lines = lines.Concat(new[] { own });
            return string.Join(Environment.NewLine, lines);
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

        private RecordGrid NewGrid(RecordSection section)
        {
            var grid = new RecordGrid(this)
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
                AccessibleDescription = section.Description,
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
            // Focus lands on the first value, the cell worth reading, not its label.
            grid.GotFocus += (s, e) => { if (grid.CurrentCell == null && grid.RowCount > 0) grid.CurrentCell = grid.Rows[0].Cells[ValueName]; };
            grid.LostFocus += (s, e) => Unselect(grid);
            grid.CurrentCellChanged += (s, e) => { if (grid.Focused) ShowCell(grid); };
            grid.CellPainting += (s, e) => PaintCell(grid, e);
            return grid;
        }

        private void PaintCell(DataGridView grid, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0)
            {
                _colours.PaintHeaderEdge(e);
                return;
            }
            if (!_loading || e.ColumnIndex < 0) return;
            string name = grid.Columns[e.ColumnIndex].Name;
            var record = _parts.First(p => p.Grid == grid).Section.Rows[e.RowIndex];
            if (record.IsFixed || (name != ValueName && name != UnitName)) return;
            e.Paint(e.ClipBounds, DataGridViewPaintParts.Background | DataGridViewPaintParts.Border);
            int inset = Scaled(SkeletonInset), bar = Scaled(SkeletonBar);
            Rectangle cell = e.CellBounds;
            if (cell.Width > inset * 2)
            {
                var block = new Rectangle(cell.X + inset, cell.Y + (cell.Height - bar) / 2, Math.Max(bar, (cell.Width - inset * 2) * 3 / 4), bar);
                SmoothingMode before = e.Graphics.SmoothingMode;
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var fill = new SolidBrush(_colours.Skeleton))
                using (GraphicsPath path = Rounded(block, Scaled(SkeletonRadius))) e.Graphics.FillPath(fill, path);
                e.Graphics.SmoothingMode = before;
            }
            e.Handled = true;
        }

        private static GraphicsPath Rounded(Rectangle r, int radius)
        {
            var path = new GraphicsPath();
            int d = Math.Max(1, Math.Min(radius * 2, Math.Min(r.Width, r.Height)));
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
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
                // A skeleton needs room for its block where the values are blank.
                if (_loading && name != ColumnName) width = Math.Max(width, Scaled(SkeletonInset * 2 + SkeletonBar * 4));
                foreach (Part part in _parts) part.Grid.Columns[name].Width = width;
            }
        }

        /// <summary>
        /// A section's grid: it scrolls nothing itself, so the wheel over it scrolls the page (a grid marks the wheel handled
        /// even when it cannot scroll, which would stop the page under the pointer).
        /// </summary>
        internal sealed class RecordGrid : DataGridView
        {
            private readonly TableRecord _record;

            internal RecordGrid(TableRecord record)
            {
                _record = record;
            }

            /// <summary>Turns the wheel over the grid, for tests: true when the grid left the turn to no one else.</summary>
            internal bool Turn(int delta)
            {
                var e = new HandledMouseEventArgs(MouseButtons.None, 0, 0, 0, delta);
                OnMouseWheel(e);
                return e.Handled;
            }

            /// <inheritdoc />
            protected override void OnMouseWheel(MouseEventArgs e)
            {
                _record.Wheel(e.Delta);
                if (e is HandledMouseEventArgs handled) handled.Handled = true;
            }
        }

        private sealed class Part
        {
            public RecordSection Section;
            public Label Heading;
            public Label Line;
            public RecordGrid Grid;
        }
    }
}
