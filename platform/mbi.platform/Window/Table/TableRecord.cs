using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Windows.Forms.VisualStyles;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.validation;

namespace mbi.platform.window
{
    /// <summary>
    /// A one-row table shown as its record (<see cref="TableView.ShowAsRecord"/>; R4 step 1b, #1022): one column of sections,
    /// each a heading, a short line under it, and a grid of rows Column · Value · Unit · Source (concept v26's Settings,
    /// with the owner's header words). A value takes typing where the table's own cell would (#1319, the owner's «Settings
    /// editable», #1277 -7902987302): the value goes through the grid's commit (<see cref="TableEditor.CommitTyped"/>), so
    /// it leaves as a typed cell does. A selectable unit writes its own choice column. Other units, labels, sources and fixed rows stay read-only.
    /// The values are the table's own grid's, formatted by it
    /// (<see cref="TableEditor.FormatCell"/>), so a number, a choice or an italic fallback reads as it does in the table; the
    /// grid stays hidden behind it, bound to the same read. What the read found wrong is never silent: a problem on a
    /// column colours its row's label and value and says why on their tooltips, and every problem is listed above the
    /// sections. While the table loads, the values show the window's skeleton. UI thread only.
    /// </summary>
    internal sealed partial class TableRecord : Panel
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
        // A list's choice does not break inside.
        private const char NoBreakSpace = (char)0xA0;
        // What ends each choice of a list but the last, held to it by a no-break space,
        // so a list breaks only after a dot and no line starts with one.
        private static readonly string ListEnd = NoBreakSpace + "·";
        // Between the choices the Unit cell lists.
        internal static readonly string ChoiceSeparator = ListEnd + " ";

        // An inherited value's mark as the record shows it, held to its value.
        private static readonly string HeldMark = NoBreakSpace + TableEditor.InheritedMark.TrimStart();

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
        // A fallback's italic, made from _font: the table's grid's own italic is disposed as the DPI changes (#1054's gate).
        private Font _italic;
        private Font _headerFont;
        private bool _loading;
        // Each line's own problems as the read gave them, so a refusal shown while typing goes back to them.
        private readonly Dictionary<DataGridViewRow, List<TableProblem>> _readOwn = new Dictionary<DataGridViewRow, List<TableProblem>>();
        // Each line's module mark (TableEditor.TryModuleMark), which colours it beside its read's problems (#870 part 4).
        private readonly Dictionary<DataGridViewRow, Severity> _moduleOwn = new Dictionary<DataGridViewRow, Severity>();
        // The value being typed into stood for a blank cell: its editor opens empty, as the table's does.
        private bool _editBlank;
        // What the value being typed into showed as its editor opened: the same text as it closes is no edit.
        private string _editShown;

        // The number being edited as its box opens with it, with no separator between the thousands (#1395); null for any other value.
        private string _editOpens;

        // ShowValue is setting a value: the grid's CellValueChanged is then the record's own, not a box the user ticked.
        private bool _showing;

        internal TableRecord(TableEditor editor, IReadOnlyList<RecordSection> sections, WindowTheme theme, int dpi, IControlThemeApi themeApi)
        {
            _editor = editor;
            _themeApi = themeApi;
            _theme = theme;
            AutoScroll = true;
            ScrollTo = y => AutoScrollPosition = new Point(0, y);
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
        /// <paramref name="problems"/> are the read's, or null for none; <paramref name="sheetRow"/> is the sheet row of the
        /// row shown, or 0 for none. A problem of another row is listed above the sections and never colours a value.
        /// </summary>
        internal void Fill(IReadOnlyList<TableProblem> problems, int sheetRow)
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
                    ColumnSpec spec = _editor.Schema.FindColumn(record.Header);
                    // The cell's own: a problem of its column, on the row shown or on no row (a missing column); a second
                    // row's problem is that row's, as the grid places it (TableEditor.ShowProblems), and only listed here.
                    List<TableProblem> own = found.Where(p => p.Header != null && (TableHeaders.Comparer.Equals(p.Header, spec.Header)
                                                              || TableHeaders.Comparer.Equals(p.Header, record.UnitHeader))
                                                              && (p.SheetRow <= 0 || p.SheetRow == sheetRow)).ToList();
                    // The value being typed into keeps what the user typed; the read shows once the editor closes.
                    _readOwn[line] = own;
                    // A box holds nothing typed (#1556): the grid keeps it in its edit while it is current, and the read shows
                    // in it at once (ShowBox).
                    bool editing = part.Grid.IsCurrentCellInEditMode && part.Grid.CurrentCell == value && !(value is RecordBoxCell);
                    if (editing && row >= 0 && _editor.TakesTyping(row, spec.Header)) continue;
                    // A read that leaves nothing to type into (no row, a load, a read-only table) drops the edit: nothing
                    // leaves it (EndTyping), and the line shows the read.
                    if (editing) DropEdit(part.Grid);
                    ShowValue(line, spec, own, row);
                    if (value is RecordBoxCell) ShowBox(part.Grid, value);
                    // The cell's own problem in its role's colour (ColourProblems), not the row's: the grid colours a whole
                    // row (#147's «(B)»), which on a record of one row would colour every value for one cell's problem.
                    line.Tag = own.Count > 0 ? own : null;
                }
                // The section the user is in keeps its current cell: a read after each typed value would lose their place.
                // A value being typed into keeps its editor, whose focus Windows may not have given yet.
                if (!part.Grid.ContainsFocus && !part.Grid.IsCurrentCellInEditMode) Unselect(part.Grid);
                part.Grid.Invalidate();
            }
            ShowProblems(found);
            // The values' widths are known only now: a column fitted before them cuts a choice (#1022's pictures).
            FitColumns();
            PerformLayout();
        }

        /// <summary>Whether a value or a unit is open. A box stays in its edit while it is current, and holds no text.</summary>
        internal bool Typing => _parts.Any(p => p.Grid.IsCurrentCellInEditMode && !(p.Grid.CurrentCell is RecordBoxCell));

        /// <summary>Raised when a value or a unit has closed, after the table took it.</summary>
        internal event EventHandler TypingEnded;

        /// <summary>
        /// Writes every value again with the table's new separators, as its editor opens with the text shown. Each keeps what is
        /// said of it, a refusal too, which <see cref="Fill"/> would take away.
        /// </summary>
        internal void ShowNumbers()
        {
            int row = RowShown();
            foreach (Part part in _parts)
            {
                for (int i = 0; i < part.Section.Rows.Count; i++)
                {
                    RecordRow record = part.Section.Rows[i];
                    DataGridViewRow line = part.Grid.Rows[i];
                    if (record.IsFixed || line.Cells[ValueName] is RecordBoxCell) continue;
                    ShowValue(line, _editor.Schema.FindColumn(record.Header), line.Tag as List<TableProblem> ?? new List<TableProblem>(), row);
                }
            }
            ColourProblems();
            FitColumns();
        }

        /// <summary>
        /// What the Unit cell says: a number's unit; for a choice column, the choices other than the one shown, so the row
        /// says what else it could be; otherwise nothing.
        /// </summary>
        internal static string UnitOf(ColumnSpec spec, string shown, Func<string, bool> holds = null)
        {
            if (spec.Type == ColumnType.Choice)
            {
                // The shown choice is found as the core finds it (ColumnSpec.FindChoice),
                // so one written with a no-break space, or in other capitals, is not listed as another.
                string found = string.IsNullOrEmpty(shown) ? shown : spec.FindChoice(CellValue.FromText(shown)) ?? shown;
                List<string> others = spec.Choices.Where(c => !string.Equals(c, found, StringComparison.OrdinalIgnoreCase)).ToList();
                // A list's choice that Unit holds whole does not
                // break inside, so the list wraps only after a dot; a wider one keeps its spaces and wraps at them
                // (FitColumns says which). A single choice keeps its spaces, wraps at them and grows its row.
                if (others.Count > 1)
                    return string.Join(ChoiceSeparator, others.Select(c => holds == null || holds(c) ? c.Replace(' ', NoBreakSpace) : c));
                return others.Count == 1 ? others[0] : string.Empty;
            }
            return spec.Unit ?? string.Empty;
        }

        internal void ApplyTheme(WindowTheme theme) => KeepOpenList(() => SetTheme(theme));

        private void SetTheme(WindowTheme theme)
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
                // One cell is selected at a time, and its ring shows it, as in the tables (#1887).
                if (!_colours.IsContrast) part.Grid.DefaultCellStyle.SelectionBackColor = _colours.Background;
            }
            ColourProblems();
            AskForNativeParts();
            ColourChoices();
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

        internal void ApplyDpi(int dpi) => KeepOpenList(() => SetDpi(dpi));

        private void SetDpi(int dpi)
        {
            _dpi = dpi <= 0 ? DpiScale.Default : dpi;
            Font oldHeading = _headingFont, oldFont = _font, oldItalic = _italic, oldHeader = _headerFont;
            _font = Kept(oldFont, new Font(_editor.Font, _editor.Font.Style));
            _italic = Kept(oldItalic, new Font(_font, FontStyle.Italic));
            Font header = _editor.ColumnHeadersDefaultCellStyle.Font;
            _headerFont = Kept(oldHeader, new Font(header, header.Style));
            // The heading is the table's caption's look, bold at the page's size (TableView.LookCaption), under the window's
            // rule; Supabase's section title is text-xl at normal weight (typography.css@86c813ec:6-8), not taken. The line
            // under it is in the grid's font, the size of the values, as Supabase's description is text-sm, its table's size.
            Font page = PageArea.NewFont(_dpi);
            _headingFont = Kept(oldHeading, new Font(page, FontStyle.Bold));
            page.Dispose();
            int rowHeight = _editor.RowTemplate.Height;
            SuspendLayout();
            _problems.Font = _font;
            foreach (Part part in _parts)
            {
                part.Heading.Font = _headingFont;
                if (part.Line != null) part.Line.Font = _font;
                part.Grid.Font = _font;
                part.Grid.ColumnHeadersDefaultCellStyle.Font = _headerFont;
                part.Grid.RowTemplate.Height = rowHeight;
                foreach (DataGridViewRow row in part.Grid.Rows)
                {
                    row.Height = rowHeight;
                    // A fallback's value moves to the new italic before the old one is disposed.
                    DataGridViewCell value = row.Cells[ValueName];
                    if (oldItalic != null && oldItalic != _italic && value.HasStyle && ReferenceEquals(value.Style.Font, oldItalic)) value.Style.Font = _italic;
                    KeepArrowRoom(value);
                }
                if (part.Grid.IsHandleCreated) part.Grid.ColumnHeadersHeight = rowHeight;
            }
            ResumeLayout(false);
            FitColumns();
            ColourChoices();
            if (oldHeading != _headingFont) oldHeading?.Dispose();
            if (oldFont != _font) oldFont?.Dispose();
            if (oldItalic != _italic) oldItalic?.Dispose();
            if (oldHeader != _headerFont) oldHeader?.Dispose();
            PerformLayout();
        }

        // The old font when the new one equals it, the new one disposed: a control given a font equal to its own keeps its
        // own (Control.Font), so disposing the old one would leave it holding a disposed font (a DPI applied again at the
        // same DPI, #1054's gate).
        private static Font Kept(Font old, Font made)
        {
            if (old == null || !old.Equals(made)) return made;
            made.Dispose();
            return old;
        }

        /// <summary>The room kept at the right of the sections and under the last one, in pixels, where the record reaches its page's edges.</summary>
        internal int EdgeRoom
        {
            get => _edgeRoom;
            set
            {
                if (_edgeRoom == value) return;
                _edgeRoom = value;
                PerformLayout();
                FitColumns();
            }
        }

        private int _edgeRoom;

        /// <inheritdoc />
        protected override void OnLayout(LayoutEventArgs levent)
        {
            if (_problems == null)
            {
                base.OnLayout(levent);
                return;
            }
            // AutoScroll measures the children's bounds in base.OnLayout.
            int width = ClientSize.Width, least = LeastWidth();
            LayoutSections();
            base.OnLayout(levent);
            // A vertical bar that comes or goes changes the space the grids can use, and the columns take it at once (FitColumns), while
            // Windows starts no layout inside another. It settles: a narrower page never makes the columns need more room. Three times
            // is more than it was ever seen to take.
            for (int again = 0; again < 3 && (ClientSize.Width != width || LeastWidth() != least); again++)
            {
                width = ClientSize.Width;
                least = LeastWidth();
                LayoutSections();
                AdjustFormScrollbars(AutoScroll);
            }
        }

        // What the columns need. Source fills spare space, so only its minimum counts towards genuine overflow.
        private int LeastWidth() => _parts.Count == 0 ? 0 : _parts.Max(part =>
            part.Grid.Columns[ColumnName].Width + part.Grid.Columns[ValueName].Width + part.Grid.Columns[UnitName].Width + part.Grid.Columns[SourceName].MinimumWidth);

        private void LayoutSections()
        {
            int width = Math.Max(0, ClientSize.Width - _edgeRoom);
            // All of them where the page is scrolled to: one left at 0 would reach past the page by as much, and keep the bar.
            int x = AutoScrollPosition.X, y = AutoScrollPosition.Y, least = LeastWidth();
            int problems = ProblemsHeight(width);
            _problems.Bounds = new Rectangle(x, y, width, problems);
            y += problems;
            bool first = problems == 0;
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
                part.Grid.Bounds = new Rectangle(x, y, Math.Max(width, least), GridHeight(part.Grid));
                y += part.Grid.Height;
                first = false;
            }
            AutoScrollMinSize = new Size(0, y - AutoScrollPosition.Y + _edgeRoom);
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
        internal int? CellTarget(DataGridView grid) => CellTarget(grid, -AutoScrollPosition.Y);

        /// <summary>
        /// Where the page scrolls to so the grid's current cell is in view, were the page scrolled to <paramref name="now"/>;
        /// null when it would be in view already. Tests ask it of a page never shown, which does not scroll.
        /// </summary>
        internal int? CellTarget(DataGridView grid, int now)
        {
            DataGridViewCell cell = grid.CurrentCell;
            if (cell == null) return null;
            // The cell's place on the page, by its grid's place as the page is scrolled now and its rows' heights: Windows
            // gives no display rectangle for a grid not on screen.
            int scrolled = -AutoScrollPosition.Y;
            int y = grid.ColumnHeadersVisible ? grid.ColumnHeadersHeight : 0;
            for (int i = 0; i < cell.RowIndex; i++) y += grid.Rows[i].Height;
            int top = scrolled + grid.Top + y, bottom = top + grid.Rows[cell.RowIndex].Height;
            // The section's first row brings its heading with it.
            if (cell.RowIndex == 0)
            {
                Part part = _parts.First(p => p.Grid == grid);
                top = scrolled + part.Heading.Top;
            }
            if (top < now) return Clamped(top);
            if (bottom > now + ClientSize.Height) return Clamped(bottom - ClientSize.Height);
            return null;
        }

        /// <inheritdoc />
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _headingFont?.Dispose();
                _font?.Dispose();
                _italic?.Dispose();
                _headerFont?.Dispose();
            }
            base.Dispose(disposing);
        }

        /// <summary>
        /// Scrolls the page to a height: the page's own scroll. A test sets it to see where a wheel or a key asks the page to
        /// go, as a page never shown does not scroll.
        /// </summary>
        internal Action<int> ScrollTo { get; set; }

        private int Clamped(int y) => Math.Max(0, Math.Min(Math.Max(0, AutoScrollMinSize.Height - ClientSize.Height), y));

        // Every problem of the read, each on a line, prefixed as the grid's glyph says it (TableProblemWords): a problem of
        // the row shown or of a missing column also colours its row; one of no column (a wrong row count) or of another row
        // is seen only here.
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
                    if (_moduleOwn.TryGetValue(line, out Severity module) && !_colours.IsContrast && colour != _colours.Error)
                        colour = module == Severity.Error ? _colours.Error : _colours.Warning;
                    // A paste Windows refused, on the row being typed.
                    if (line == _pasteRefused && !_colours.IsContrast) colour = _colours.Error;
                    // The label and the value; a row with no colour goes back to the grid's, so a new theme recolours it.
                    foreach (string name in new[] { ColumnName, ValueName })
                    {
                        DataGridViewCellStyle style = line.Cells[name].Style;
                        style.ForeColor = style.SelectionForeColor = colour ?? Color.Empty;
                    }
                    // A value with no problem's colour takes its kind's, as the table's does (#1377 Q1 A); selected, the grid's.
                    DataGridViewCellStyle shown = line.Cells[ValueName].Style;
                    if (colour == null && shown.Tag is ValueKind kind) shown.ForeColor = _colours.TextOf(kind);
                }
            }
        }

        private int ProblemsHeight(int width)
        {
            if (_problems == null || !ShowsProblems) return 0;
            Size text = TextRenderer.MeasureText(_problems.Text, _problems.Font, new Size(width, int.MaxValue), TextFormatFlags.WordBreak);
            return text.Height + Scaled(GridGap);
        }

        // The grid's roles (TableEditor.RoleOf): an error's colour if any is an error, else a warning's; none under a
        // contrast theme, which keeps Windows' colours (#147 N4).
        private Color? RoleOf(IReadOnlyCollection<TableProblem> problems)
        {
            if (problems.Count == 0 || _colours.IsContrast) return null;
            return problems.Any(p => !p.IsWarning) ? _colours.Error : _colours.Warning;
        }

        private string Said(TableProblem problem) => _editor.Words.Prefixed(problem);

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
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.CellSelect,
                MultiSelect = false,
                ScrollBars = ScrollBars.None,
                ShowCellToolTips = true,
                StandardTab = true,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
                EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2,
                AccessibleName = section.Title,
                AccessibleDescription = section.Description,
                Name = "grid:" + section.Title,
            };
            grid.Columns.Add(TextColumn(ColumnName, ColumnHeader, DataGridViewAutoSizeColumnMode.None));
            DataGridViewTextBoxColumn values = TextColumn(ValueName, ValueHeader, DataGridViewAutoSizeColumnMode.None);
            values.CellTemplate = new RecordValueCell();
            grid.Columns.Add(values);
            grid.Columns.Add(TextColumn(UnitName, UnitHeader, DataGridViewAutoSizeColumnMode.None));
            grid.Columns.Add(TextColumn(SourceName, SourceHeader, DataGridViewAutoSizeColumnMode.Fill));
            grid.Columns[ValueName].HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight;
            // Individual cells stay read-only until Fill finds a bound value or unit that can be edited.
            grid.Columns[ValueName].ReadOnly = false;
            if (section.Rows.Any(r => r.UnitHeader != null)) grid.Columns[UnitName].ReadOnly = false;
            foreach (RecordRow record in section.Rows)
            {
                int i = grid.Rows.Add();
                DataGridViewRow line = grid.Rows[i];
                line.Cells[ColumnName].Value = record.IsFixed ? record.Label : _editor.Schema.FindColumn(record.Header).Header;
                line.Cells[SourceName].Value = record.Source ?? string.Empty;
                if (record.UnitHeader != null)
                {
                    var spec = _editor.Schema.FindColumn(record.UnitHeader);
                    var choice = new UnitCell { Tag = spec, FlatStyle = FlatStyle.Flat, DisplayStyleForCurrentCellOnly = false };
                    choice.Items.AddRange(spec.Choices.Cast<object>().ToArray());
                    line.Cells[UnitName] = choice;
                }
                line.Cells[UnitName].ReadOnly = true;
                if (record.IsFixed)
                {
                    line.Cells[ValueName].Value = record.FixedValue;
                    line.Cells[ValueName].ReadOnly = true;
                    line.Cells[ValueName].Style.Alignment = DataGridViewContentAlignment.MiddleRight;
                    line.Cells[UnitName].Value = record.FixedUnit ?? string.Empty;
                }
                else
                {
                    // A TRUE or FALSE value is a box (#1556): Windows' own check box, which a click or Space ticks or clears.
                    if (_editor.Schema.FindColumn(record.Header).Type == ColumnType.Boolean) line.Cells[ValueName] = new RecordBoxCell();
                    // A choice opens its list (#1721).
                    else if (_editor.Schema.FindColumn(record.Header).Type == ColumnType.Choice) line.Cells[ValueName] = new RecordChoiceCell();
                    line.Cells[ValueName].ReadOnly = true;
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
            // Windows' editor is the grid's child: focus moving into it leaves the cell where it is.
            grid.LostFocus += (s, e) => { if (!grid.ContainsFocus && !grid.IsCurrentCellInEditMode) Unselect(grid); };
            // A value's ReadOnly is Fill's; the table may take typing since (a TableEdits attached after the first read, a
            // workbook no longer read-only), so the cell the user enters asks again. BeginTyping still asks as the editor opens.
            grid.CellEnter += (s, e) =>
            {
                ColumnSpec spec = TypedSpec(grid, e.RowIndex, e.ColumnIndex);
                if (spec != null) FollowTyping(grid.Rows[e.RowIndex], spec);
                if (e.RowIndex >= 0 && e.ColumnIndex >= 0 && grid.Rows[e.RowIndex].Cells[e.ColumnIndex] is UnitCell unit)
                    SetUnitAccess(unit);
            };
            grid.CellBeginEdit += (s, e) => BeginTyping(grid, e);
            grid.EditingControlShowing += (s, e) => ShowEditor((DataGridView)s, e);
            grid.CellValidating += (s, e) => CheckTyping(grid, e);
            grid.CellEndEdit += (s, e) =>
            {
                if (grid.Rows[e.RowIndex].Cells[e.ColumnIndex] is UnitCell unit) ShowUnit(unit, RowShown());
                else EndTyping(grid, e.RowIndex);
                TypingEnded?.Invoke(this, EventArgs.Empty);
            };
            // A box takes its click or Space at once: the grid commits it, and the table takes TRUE or FALSE (Tick).
            grid.CurrentCellDirtyStateChanged += (s, e) =>
            {
                if (grid.IsCurrentCellDirty && (grid.CurrentCell is RecordBoxCell || grid.CurrentCell is UnitCell))
                    grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
            };
            grid.CellValueChanged += (s, e) =>
            {
                if (_showing || e.RowIndex < 0 || e.ColumnIndex < 0) return;
                if (grid.Rows[e.RowIndex].Cells[e.ColumnIndex] is UnitCell unit) ChangeUnit(unit);
                else Tick(grid, e.RowIndex, e.ColumnIndex);
            };
            grid.CellClick += (s, e) =>
            {
                if (grid.CurrentCell is UnitCell unit && !unit.ReadOnly && grid.CurrentCellAddress == new Point(e.ColumnIndex, e.RowIndex)
                    && grid.BeginEdit(false) && grid.EditingControl is ComboBox box) box.DroppedDown = true;
            };
            grid.KeyDown += (s, e) => { if (e.KeyCode == Keys.Space && !e.Alt && !e.Control && !e.Shift) EditBox(grid); };
            grid.CellMouseUp += (s, e) => OpenList(grid, e);
            grid.CellMouseDown += (s, e) =>
            {
                _arrowPressed = ArrowAt(grid, e);
                if (e.Button == MouseButtons.Left && grid.CurrentCellAddress == new Point(e.ColumnIndex, e.RowIndex)) EditBox(grid);
            };
            grid.CurrentCellChanged += (s, e) => { if (grid.Focused) ShowCell(grid); };
            grid.CellPainting += (s, e) =>
            {
                PaintCell(grid, e);
                PaintRing(e);
                PaintArrow(grid, e);
            };
            return grid;
        }

        // ---------------------------------------------------------------------------------------------------------------
        // Typing a value (#1319)

        // The table's row the record shows: its first, or -1 while it loads or holds none.
        private int RowShown() => !_editor.IsLoading && _editor.Rows.Count > 0 ? 0 : -1;

        // A value takes typing only where the table's cell would (TableEditor.TakesTyping).
        private void FollowTyping(DataGridViewRow line, ColumnSpec spec)
        {
            int row = RowShown();
            line.Cells[ValueName].ReadOnly = row < 0 || !_editor.TakesTyping(row, spec.Header);
        }

        // Closes the value's editor without sending what it holds: EndTyping finds nothing to type into, so nothing leaves.
        private static void DropEdit(DataGridView grid)
        {
            grid.CancelEdit();
            grid.EndEdit();
        }

        // The record row's column, or null for a fixed row or a cell other than a value.
        private ColumnSpec TypedSpec(DataGridView grid, int rowIndex, int columnIndex)
        {
            if (rowIndex < 0 || columnIndex < 0 || grid.Columns[columnIndex].Name != ValueName) return null;
            RecordRow record = _parts.First(p => p.Grid == grid).Section.Rows[rowIndex];
            return record.IsFixed ? null : _editor.Schema.FindColumn(record.Header);
        }

        private void BeginTyping(DataGridView grid, DataGridViewCellCancelEventArgs e)
        {
            if (grid.Rows[e.RowIndex].Cells[e.ColumnIndex] is UnitCell unit)
            {
                e.Cancel = !CanChoose(unit);
                return;
            }
            ColumnSpec spec = TypedSpec(grid, e.RowIndex, e.ColumnIndex);
            if (spec == null || !_editor.TakesTyping(0, spec.Header))
            {
                e.Cancel = true;
                return;
            }
            object raw = _editor.Rows[0].Cells[_editor.Columns[spec.Header].Index].Value;
            _editBlank = !(raw is CellValue) || ((CellValue)raw).IsBlank;
            _editOpens = _editBlank || ((CellValue)raw).Kind != CellKind.Number ? null : (grid.Rows[e.RowIndex].Cells[e.ColumnIndex] as RecordValueCell)?.Copies;
            _editShown = (grid.Rows[e.RowIndex].Cells[e.ColumnIndex].Value as string ?? string.Empty).Replace("\r\n", "\n");
        }

        /// <summary>Reads the clipboard's text, empty when it holds none. A test gives its own, so none touches the user's.</summary>
        internal Func<string> ReadClipboard { get; set; } = Clipboard.GetText;

        // A paste reader for each section's editing box, made once.
        private readonly Dictionary<TextBox, PasteReader> _pastes = new Dictionary<TextBox, PasteReader>();

        private void ShowEditor(DataGridView grid, DataGridViewEditingControlShowingEventArgs e)
        {
            // A blank value with a fallback shows its italic choice; the editor opens empty, so typing replaces it and Enter
            // keeps the blank, as in the table (TableEditor.OnEditingControlShowing).
            if (_editBlank && e.Control is TextBox) e.Control.Text = string.Empty;
            else if (_editOpens != null && e.Control is TextBox) e.Control.Text = _editOpens;
            e.Control.Font = _font;
            if (e.Control is TableChoiceBox choice && grid.CurrentCell != null)
                ShowChoices(choice, TypedSpec(grid, grid.CurrentCell.RowIndex, grid.CurrentCell.ColumnIndex));
            // A wrapping text's editor is a multi-line box, which DataGridView lets take
            // Return; no value takes a typed line break in the window, as main's one-line editor took none, so Enter and
            // Shift+Enter both keep the value.
            if (e.Control is TextBox box)
            {
                box.AcceptsReturn = false;
                // Excel keeps a line break as a lone LF, which a Windows edit box does not
                // break on; the editor shows each line, as the cell does, and EndTyping keeps Excel's LF.
                box.Text = box.Text.Replace("\r\n", "\n").Replace("\n", "\r\n");
                // A paste is read as the grid reads Excel's clipboard: one cell, unquoted,
                // without the line break that ends it; only a text of lines, such as notes, keeps its line breaks, as main's
                // one-line box stopped at the first.
                PasteReader reader;
                if (!_pastes.TryGetValue(box, out reader))
                {
                    _pastes[box] = reader = new PasteReader(_editor, box, () => ReadClipboard(), why => { if (why != null) RefusePaste(grid, why); else ClearPasteRefusal(); },
                                                                () => ShowCaret(box));
                    box.Disposed += (s, args) => _pastes.Remove(box);
                    box.TextChanged += (s, args) =>
                    {
                        GrowTyped(box);
                        ShowCaret(box);
                    };
                    // As it opens too, once it stands in its cell: the box is smaller than the cell, by the ring's room, so a
                    // saved text can take a line more in it.
                    box.GotFocus += (s, args) =>
                    {
                        GrowTyped(box);
                        ShowCaret(box);
                    };
                }
                ColumnSpec spec = grid.CurrentCell == null ? null
                                  : TypedSpec(grid, grid.CurrentCell.RowIndex, grid.CurrentCell.ColumnIndex);
                reader.Lines = spec != null && spec.Lines;
                reader.Header = spec?.Header;
            }
        }

        // The row grown for the text being typed, which a refit (the page's width changed) does not shrink; null when none is.
        private DataGridViewRow _typedRow;

        // The row grows as a wrapping text is typed (#1887), so that its lines show inside the ring, up to the page's height;
        // EndTyping's FitColumns gives the row its own height again, Escape included.
        private void GrowTyped(TextBox box)
        {
            var grid = (box as IDataGridViewEditingControl)?.EditingControlDataGridView;
            if (!box.Multiline || !box.WordWrap || !box.Visible || grid?.CurrentRow == null || !grid.IsCurrentCellInEditMode) return;
            // A line break at the end opens a line of its own, which a measure leaves out.
            string text = box.Text.Length == 0 || box.Text.EndsWith("\n", StringComparison.Ordinal) ? box.Text + " " : box.Text;
            int needed = TextRenderer.MeasureText(text, box.Font, new Size(Math.Max(1, box.ClientSize.Width), int.MaxValue),
                                                  TextFormatFlags.TextBoxControl | TextFormatFlags.WordBreak | TextFormatFlags.NoPadding
                                                  | TextFormatFlags.NoPrefix).Height;
            DataGridViewRow line = grid.CurrentRow;
            int most = Math.Min(TableEditor.MostWidth, Math.Max(line.Height, ClientSize.Height));
            int height = Math.Min(most, line.Height + needed - box.ClientSize.Height);
            if (height <= line.Height) return;
            _typedRow = line;
            line.Height = height;
            // Until it settles: Windows takes the page's new height for its scroll only at the layout after the one that sets
            // it, and a scroll bar that comes in narrows the page. Four at most, so that it always ends.
            Size before;
            int tries = 0;
            do
            {
                before = ClientSize;
                PerformLayout();
            }
            while (++tries < 2 || (tries < 4 && before != ClientSize));
            // The lines that had scrolled out of the smaller box come back, and the caret stays where it was.
            int start = box.SelectionStart, length = box.SelectionLength;
            box.Select(0, 0);
            box.ScrollToCaret();
            box.Select(start, length);
            box.ScrollToCaret();
            ShowCell(grid);
        }

        // The page follows the caret's line in a wrapping text, whether or not the row grew: lines pasted at once, an arrow key.
        private void ShowCaret(TextBox box)
        {
            if (!box.Multiline || !box.Visible || !box.IsHandleCreated) return;
            int line = box.GetLineFromCharIndex(box.SelectionStart + box.SelectionLength);
            int first = box.GetFirstCharIndexFromLine(line);
            int height = TextRenderer.MeasureText(" ", box.Font, Size.Empty, TextFormatFlags.TextBoxControl | TextFormatFlags.NoPadding).Height;
            // Windows gives no place for a line that holds nothing yet, at the text's end: it is under the one before it.
            int y = first < box.TextLength || line == 0 ? box.GetPositionFromCharIndex(Math.Max(0, first)).Y
                                                         : box.GetPositionFromCharIndex(box.GetFirstCharIndexFromLine(line - 1)).Y + height;
            int top = PointToClient(box.PointToScreen(new Point(0, y))).Y, bottom = top + height + TableEditorColours.RingWidth(_dpi) + 1;
            if (top < 0) ScrollTo(Clamped(top - AutoScrollPosition.Y));
            else if (bottom > ClientSize.Height) ScrollTo(Clamped(bottom - ClientSize.Height - AutoScrollPosition.Y));
        }

        // A value the platform's check refuses keeps the editor open, the row in the error's colour with the words on its
        // tooltip, as the record shows a read's problem; Escape takes the value back.
        private void CheckTyping(DataGridView grid, DataGridViewCellValidatingEventArgs e)
        {
            // A box holds no text to check: Tick sends TRUE or FALSE, which the table's check takes.
            if (!grid.IsCurrentCellInEditMode || grid.CurrentCell is RecordBoxCell || grid.CurrentCell is UnitCell) return;
            e.Cancel = Refuses(grid, e.RowIndex, e.ColumnIndex, e.FormattedValue as string);
        }

        // Whether the check refuses the text typed in a value, which its row then says.
        private bool Refuses(DataGridView grid, int rowIndex, int columnIndex, string text)
        {
            ColumnSpec spec = TypedSpec(grid, rowIndex, columnIndex);
            // No row to type into (a read with none, a load) or a table that takes nothing now: nothing to check, and
            // EndTyping sends nothing.
            int row = RowShown();
            if (spec == null || row < 0 || !_editor.TakesTyping(row, spec.Header)) return false;
            TableProblem refused = _editor.CheckTyped(row, spec.Header, text);
            if (refused == null) return false;
            // A refused value's words replace a refused paste's.
            ClearPasteRefusal();
            DataGridViewRow line = grid.Rows[rowIndex];
            line.Tag = new List<TableProblem> { refused };
            line.Cells[ValueName].ToolTipText = line.Cells[ColumnName].ToolTipText = Said(refused);
            ColourProblems();
            // A warning allows focus to move. EndTyping restores the stored number and retains the warning.
            return !refused.IsWarning;
        }

        // The row being typed when Windows refused a paste, until a paste
        // is read or its editor closes, and the tooltips the refusal covered.
        private DataGridViewRow _pasteRefused;
        private string _pasteValueTip, _pasteColumnTip;

        // A paste refused, as another program holds the clipboard or the new signs refuse the number, shown as
        // CheckTyping shows a refusal: the row in the error's colour, the grid's words on its tooltip (TableEditor's
        // PasteFromClipboard, #932), the editor open and its text as it was.
        private void RefusePaste(DataGridView grid, string why)
        {
            if (grid.CurrentCell == null) return;
            DataGridViewRow line = grid.Rows[grid.CurrentCell.RowIndex];
            if (_pasteRefused != line)
            {
                ClearPasteRefusal();
                _pasteValueTip = line.Cells[ValueName].ToolTipText;
                _pasteColumnTip = line.Cells[ColumnName].ToolTipText;
            }
            _pasteRefused = line;
            line.Cells[ValueName].ToolTipText = line.Cells[ColumnName].ToolTipText =
                _editor.Words.Prefixed(Severity.Error, why);
            ColourProblems();
        }

        // Any paste read that works clears a refusal, the clipboard
        // empty or not; the grid's paste clears only when the clipboard holds text (ClearRefusal). The row takes back its
        // colour and the tooltips the refusal covered. So does the editor closing.
        private void ClearPasteRefusal()
        {
            DataGridViewRow line = _pasteRefused;
            if (line == null) return;
            _pasteRefused = null;
            line.Cells[ValueName].ToolTipText = _pasteValueTip ?? string.Empty;
            line.Cells[ColumnName].ToolTipText = _pasteColumnTip ?? string.Empty;
            _pasteValueTip = _pasteColumnTip = null;
            ColourProblems();
        }

        private void EndTyping(DataGridView grid, int rowIndex)
        {
            _typedRow = null;
            ClearPasteRefusal();
            ColumnSpec spec = TypedSpec(grid, rowIndex, grid.Columns[ValueName].Index);
            if (spec == null) return;
            DataGridViewRow line = grid.Rows[rowIndex];
            // A box sent its value as it was ticked (Tick); it holds no text to send.
            if (line.Cells[ValueName] is RecordBoxCell) return;
            // The editor's CRLF back to Excel's LF.
            string text = (line.Cells[ValueName].Value as string ?? string.Empty).Replace("\r\n", "\n");
            int row = RowShown();
            // Escape, or the text the cell showed: nothing leaves it; nor does anything with no row to take it. Otherwise the
            // grid's commit; EndEdit closes the editor without validating (as when focus leaves), so a refused value never
            // leaves, and the row says why.
            TableProblem refused = text != _editShown && text != _editOpens && row >= 0 && _editor.TakesTyping(row, spec.Header) ? _editor.CommitTyped(row, spec.Header, text) : null;
            List<TableProblem> own;
            if (!_readOwn.TryGetValue(line, out own)) own = new List<TableProblem>();
            if (refused != null) own = new List<TableProblem> { refused };
            line.Tag = own.Count > 0 ? own : null;
            // What the grid holds now, in its own format.
            ShowValue(line, spec, own, row);
            ColourProblems();
            // The row takes the typed value's height at once, not at the next read.
            FitColumns();
        }

        /// <summary>
        /// A box ticked or cleared (#1556): the table takes TRUE or FALSE through the grid's commit, as a typed value does, and
        /// the record shows what the table holds then. A table that takes nothing now leaves it as the table holds it.
        /// </summary>
        private void Tick(DataGridView grid, int rowIndex, int columnIndex)
        {
            if (rowIndex < 0 || columnIndex < 0 || !(grid.Rows[rowIndex].Cells[columnIndex] is RecordBoxCell box)) return;
            ColumnSpec spec = TypedSpec(grid, rowIndex, columnIndex);
            if (spec == null) return;
            DataGridViewRow line = grid.Rows[rowIndex];
            int row = RowShown();
            string text = box.Value is bool ticked && ticked ? "TRUE" : "FALSE";
            TableProblem refused = row >= 0 && _editor.TakesTyping(row, spec.Header) ? _editor.CommitTyped(row, spec.Header, text) : null;
            List<TableProblem> own;
            if (!_readOwn.TryGetValue(line, out own)) own = new List<TableProblem>();
            if (refused != null) own = new List<TableProblem> { refused };
            line.Tag = own.Count > 0 ? own : null;
            ShowValue(line, spec, own, row);
            ColourProblems();
        }

        /// <summary>
        /// Shows the value of <paramref name="spec"/> from the table's grid's row <paramref name="row"/>, formatted by it, or
        /// a blank for -1 (no row, or a load); its unit, its tooltips with <paramref name="own"/> problems, and whether it
        /// takes typing. Fill and EndTyping both show a value through it.
        /// </summary>
        private void ShowValue(DataGridViewRow line, ColumnSpec spec, List<TableProblem> own, int row)
        {
            _showing = true;
            try
            {
                Show(line, spec, own, row);
                ShowSources(row);
            }
            finally
            {
                _showing = false;
            }
        }

        // The Sources that follow the record's other values (RecordRow.SourceOf), from the table's grid's row, or the ones
        // given for a table with no row. Any value shown may be one they follow, so each showing brings them up to date.
        private void ShowSources(int row)
        {
            foreach (Part part in _parts)
            {
                for (int i = 0; i < part.Grid.Rows.Count; i++)
                {
                    RecordRow record = part.Section.Rows[i];
                    if (record.SourceOf == null) continue;
                    string source = row < 0 ? record.Source
                                            : record.SourceOf(header => _editor.ShownValueAt(_editor.Columns[header].Index, row));
                    DataGridViewCell cell = part.Grid.Rows[i].Cells[SourceName];
                    if (!string.Equals(cell.Value as string, source ?? string.Empty, StringComparison.Ordinal)) cell.Value = source ?? string.Empty;
                }
            }
        }

        private void Show(DataGridViewRow line, ColumnSpec spec, List<TableProblem> own, int row)
        {
            DataGridViewCell value = line.Cells[ValueName];
            DataGridViewCell unit = line.Cells[UnitName];
            value.Style = new DataGridViewCellStyle();
            // A text value wraps (FitColumns sizes its row).
            if (spec.Type == ColumnType.Text) value.Style.WrapMode = DataGridViewTriState.True;
            KeepArrowRoom(value);
            FollowTyping(line, spec);
            if (row < 0)
            {
                // No row (a read with none, a load): no value, and a box draws none (PaintCell).
                value.Value = value is RecordBoxCell ? null : (object)string.Empty;
                if (value is RecordValueCell empty) empty.Copies = null;
                if (value is RecordBoxCell none) none.Neither = false;
                value.ToolTipText = Tip(own, null);
                if (!(unit is UnitCell)) unit.Value = _loading ? string.Empty : UnitOf(spec, null);
            }
            else
            {
                int column = _editor.Columns[spec.Header].Index;
                object raw = _editor.Rows[row].Cells[column].Value;
                DataGridViewCellFormattingEventArgs shown = _editor.FormatCell(column, row, raw, new DataGridViewCellStyle(_editor.DefaultCellStyle));
                if (value is RecordBoxCell box)
                {
                    box.Value = Ticked(_editor.ShownValueAt(column, row));
                    box.Neither = box.Value == null;
                }
                else
                {
                    value.Value = shown.Value as string ?? string.Empty;
                    if (value is RecordValueCell cell) cell.Copies = _editor.CopyTextAt(column, row);
                }
                // A box sits in the middle of its cell in every state (#1556's design, row 2): the table aligns a value that is
                // no TRUE or FALSE as a text, at the left.
                value.Style.Alignment = value is RecordBoxCell ? DataGridViewContentAlignment.MiddleCenter : shown.CellStyle.Alignment;
                if (shown.CellStyle.Font != null && shown.CellStyle.Font.Italic) value.Style.Font = _italic;
                // The value's kind (#1377 Q1 A), as the table's cell has it: its colour (ColourProblems) and an inherited
                // value's mark (RecordValueCell) follow from it.
                value.Style.Tag = shown.CellStyle.Tag;
                value.ToolTipText = Tip(own, _editor.ToolTipOf(column, row));
                if (!(unit is UnitCell)) unit.Value = UnitOf(spec, value.Value as string);
            }
            if (unit is UnitCell selector) ShowUnit(selector, row);
            // The module's findings on the value (TableEditor.ShowFindings), which the hidden grid alone would keep.
            bool module = _editor.TryModuleMark(row, spec.Header, out Severity severity, out string text);
            if (module)
            {
                _moduleOwn[line] = severity;
                if (!value.ToolTipText.Split(new[] { Environment.NewLine }, StringSplitOptions.None).Contains(text))
                    value.ToolTipText = value.ToolTipText.Length == 0 ? text : value.ToolTipText + Environment.NewLine + text;
            }
            else _moduleOwn.Remove(line);
            // A blank value draws no colour, so the row's label says the problem too, with the same tooltip.
            line.Cells[ColumnName].ToolTipText = own.Count > 0 || module ? value.ToolTipText : string.Empty;
        }

        /// <summary>
        /// Which kinds of value other than typed the record shows (#1377 Q1 A), for the page's legend
        /// (<see cref="TableView.MakeLegend"/>): an inherited one, a derived one, or both. A blank shows none.
        /// </summary>
        internal void KindsShown(out bool inherited, out bool derived)
        {
            inherited = derived = false;
            foreach (Part part in _parts)
            {
                foreach (DataGridViewRow line in part.Grid.Rows)
                {
                    DataGridViewCell value = line.Cells[ValueName];
                    if (!value.HasStyle || !(value.Style.Tag is ValueKind kind) || string.IsNullOrEmpty(value.Value as string)) continue;
                    inherited |= kind == ValueKind.Inherited;
                    derived |= kind == ValueKind.Derived;
                }
            }
        }

        /// <summary>
        /// The current box in its edit, so that Space or a click ticks it (#1556's design review, 8): a check box ticks only
        /// in its edit, which the grid begins as the box becomes current with the grid focused, and ends on Enter on the last
        /// row, where the box stays current. A box the table takes no press for begins none (BeginTyping).
        /// </summary>
        private static void EditBox(DataGridView grid)
        {
            if (grid.CurrentCell is RecordBoxCell box && !box.ReadOnly && !grid.IsCurrentCellInEditMode) grid.BeginEdit(false);
        }

        /// <summary>
        /// A box the grid holds in its edit, as it holds the current box so that Space and a click tick it, shows the value
        /// just set rather than the one it began with.
        /// </summary>
        private static void ShowBox(DataGridView grid, DataGridViewCell box)
        {
            if (grid.IsCurrentCellInEditMode && grid.CurrentCell == box) grid.RefreshEdit();
        }

        /// <summary>
        /// A box's value from the value the table's grid shows (#1556), by its kind as the read decides it
        /// (<see cref="TableReading"/>), never by the words it is drawn as: ticked for TRUE, cleared for FALSE, as the cell
        /// holds it or as its fallback fills a blank; null, Windows' mixed box (<see cref="RecordBoxCell.Neither"/>), for a
        /// blank with no fallback or any other value, a text "FALSE" too, which the read names as wrong.
        /// </summary>
        private static object Ticked(CellValue shown) => shown.Kind == CellKind.Boolean ? (object)shown.Boolean : null;

        // The selected cell's ring, over what the cell draws and as high as its row (#1887).
        private void PaintRing(DataGridViewCellPaintingEventArgs e)
        {
            if (_colours.IsContrast || _loading || e.RowIndex < 0 || e.ColumnIndex < 0 || (e.State & DataGridViewElementStates.Selected) == 0) return;
            if (!e.Handled) e.Paint(e.ClipBounds, DataGridViewPaintParts.All);
            e.Handled = true;
            _colours.DrawRing(e.Graphics, new Rectangle(e.CellBounds.X, e.CellBounds.Y, e.CellBounds.Width, e.CellBounds.Height - 1), _dpi,
                              AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right | AnchorStyles.Bottom);
        }

        private void PaintCell(DataGridView grid, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0)
            {
                _colours.PaintHeaderEdge(e);
                return;
            }
            // A box draws Windows' disabled box where the table takes no press now, as the editor says when it is drawn: the
            // cell's ReadOnly follows it only as the cell is entered (FollowTyping), so it can be stale.
            if (e.ColumnIndex >= 0 && grid.Rows[e.RowIndex].Cells[e.ColumnIndex] is RecordBoxCell drawn)
            {
                ColumnSpec spec = TypedSpec(grid, e.RowIndex, e.ColumnIndex);
                int shown = RowShown();
                drawn.Pressable = !_loading && spec != null && shown >= 0 && _editor.TakesTyping(shown, spec.Header);
            }
            // A box with no row draws no box: the record says nothing it does not hold. A value that is neither TRUE nor FALSE
            // draws Windows' mixed box (RecordBoxCell.Paint).
            if (!_loading && e.ColumnIndex >= 0 && e.Value == null && grid.Rows[e.RowIndex].Cells[e.ColumnIndex] is RecordBoxCell none
                && !none.Neither)
            {
                e.Paint(e.ClipBounds, DataGridViewPaintParts.Background | DataGridViewPaintParts.Border | DataGridViewPaintParts.SelectionBackground);
                e.Handled = true;
                return;
            }
            if (!_loading || e.ColumnIndex < 0) return;
            string name = grid.Columns[e.ColumnIndex].Name;
            var record = _parts.First(p => p.Grid == grid).Section.Rows[e.RowIndex];
            if (record.IsFixed || (name != ValueName && name != UnitName)) return;
            e.Paint(e.ClipBounds, DataGridViewPaintParts.Background | DataGridViewPaintParts.Border);
            Rectangle cell = e.CellBounds;
            Rectangle? block = SkeletonBlock.In(cell.X, cell.Width, cell.Y, cell.Height, _dpi);
            if (block.HasValue) SkeletonBlock.Fill(e.Graphics, _colours.Skeleton, block.Value, _dpi);
            e.Handled = true;
        }

        // The unit shares a record row with the number but edits a separate workbook column.
        private sealed class UnitCell : DataGridViewComboBoxCell
        {
            public override Type EditType => typeof(UnitEditor);
        }

        private sealed class UnitEditor : DataGridViewComboBoxEditingControl
        {
            public UnitEditor() { }

            protected override void OnMouseWheel(MouseEventArgs e)
            {
                if (DroppedDown) base.OnMouseWheel(e);
                else if (EditingControlDataGridView is RecordGrid grid) grid.Turn(e.Delta);
                if (e is HandledMouseEventArgs handled) handled.Handled = true;
            }
        }

        private bool CanChoose(UnitCell cell) =>
            RowShown() >= 0 && _editor.TakesTyping(0, ((ColumnSpec)cell.Tag).Header);

        // A table can be bound before its edit service is attached.
        internal void RefreshUnitAccess()
        {
            foreach (Part part in _parts)
                foreach (DataGridViewRow row in part.Grid.Rows)
                    if (row.Cells[UnitName] is UnitCell unit) SetUnitAccess(unit);
        }

        private void SetUnitAccess(UnitCell cell)
        {
            cell.ReadOnly = !CanChoose(cell);
            cell.DisplayStyle = cell.ReadOnly ? DataGridViewComboBoxDisplayStyle.Nothing : DataGridViewComboBoxDisplayStyle.DropDownButton;
            string header = ((ColumnSpec)cell.Tag).Header;
            cell.ToolTipText = header + (cell.ReadOnly ? " (read-only)" : string.Empty);
        }

        private void ShowUnit(UnitCell cell, int row)
        {
            var spec = (ColumnSpec)cell.Tag;
            bool showing = _showing;
            _showing = true;
            try
            {
                SetUnitAccess(cell);
                string selected = row < 0 ? null : spec.FindChoice(_editor.ShownValueAt(_editor.Columns[spec.Header].Index, row));
                cell.Value = _loading ? null : selected ?? spec.Choices[0];
            }
            finally { _showing = showing; }
        }

        private void ChangeUnit(UnitCell cell)
        {
            var spec = (ColumnSpec)cell.Tag;
            if (CanChoose(cell) && cell.Value is string selected)
                _editor.CommitTyped(0, spec.Header, selected);
            ShowUnit(cell, RowShown());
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
            if (_parts.Count == 0 || _parts.Any(p => !p.Grid.IsHandleCreated)) return;
            var widths = new Dictionary<string, int>(StringComparer.Ordinal);
            TableEditor.DiscardFirstMeasure(Font);
            // Column alone: Windows searches for a wrapping cell's preferred width step by step, minutes for a full cell's text.
            widths[ColumnName] = _parts.Max(p => p.Grid.Columns[ColumnName].GetPreferredWidth(DataGridViewAutoSizeColumnMode.AllCells, true));
            // Value's width comes from every value but the long texts (a column the
            // spec marks LongText: sentences or lines), each measured on one line, at most half of what Column and Unit leave,
            // so typing a sentence moves no column (Supabase table.mdx@86c813ec:57). A text wider than Value wraps within it
            // and its row grows (table.mdx:59; Windows typography, "wrap if multiple lines are enabled"): nothing in Value is
            // cut, so the keyboard reads it whole too.
            // A choice counts as its first, the value a new project shows, so no pick
            // and no refused value moves Value; one wider than Value wraps at its spaces, and its row grows.
            int value = _parts.Max(p => p.Grid.Columns[ValueName].HeaderCell.PreferredSize.Width);
            // A number, a box and a fixed value do not wrap, so Value is never narrower than the widest of them. A text in a
            // number's cell, which the read refuses, is not one: a sentence there would push the other columns out.
            int whole = value;
            foreach (Part part in _parts)
                foreach (DataGridViewRow line in part.Grid.Rows)
                {
                    if (IsLong(part, line)) continue;
                    DataGridViewCell cell = line.Cells[ValueName];
                    ColumnSpec choice = ChoiceOf(part, line);
                    int needs = choice != null ? FirstChoice(cell, choice) : IsText(part, line) ? OneLine(cell) : cell.PreferredSize.Width;
                    value = Math.Max(value, needs);
                    if (choice == null && !IsText(part, line) && !HoldsText(part, line)) whole = Math.Max(whole, needs);
                }
            if (_loading) value = Math.Max(value, SkeletonBlock.MinimumWidth(_dpi));
            // Unit's width comes from the table's columns,
            // never from the values shown: every unit on one line; in a list of three or more choices, its other choices
            // whole, as a new project shows them; and every word of every choice. A choice wider than that, such as a
            // two-choice list's other one, or a list's first, which Unit shows only after a pick or a refusal, keeps its
            // spaces and wraps at them, and its row grows; no line starts with a list's dot. So no pick and no refused
            // value moves a column; in RebarX's Settings, the record's one user, a list's widest other choice sets it.
            int unit = _parts.Max(p => p.Grid.Columns[UnitName].HeaderCell.PreferredSize.Width);
            int words = unit;
            foreach (Part part in _parts)
                foreach (DataGridViewRow line in part.Grid.Rows)
                {
                    DataGridViewCell cell = line.Cells[UnitName];
                    ColumnSpec choice = ChoiceOf(part, line);
                    if (choice == null)
                    {
                        words = Math.Max(words, OneLine(cell));
                        continue;
                    }
                    List<string> others = choice.Choices.Skip(1).ToList();
                    if (others.Count > 1) unit = Math.Max(unit, others.Max(c => Piece(cell, c)));
                    if (choice.Choices.Count > 0) words = Math.Max(words, choice.Choices.Max(c => WidestWord(cell, c + ListEnd)));
                }
            unit = Math.Max(unit, words);
            if (_loading) unit = Math.Max(unit, SkeletonBlock.MinimumWidth(_dpi));
            int left = ClientSize.Width - _edgeRoom - widths[ColumnName];
            widths[ValueName] = Math.Max(whole, Math.Min(value, (left - unit) / 2));
            // In a narrow page Source gives way first, then Unit's lists, which wrap at their spaces down to their widest word.
            unit = Math.Max(words, Math.Min(unit, left - widths[ValueName]));
            widths[UnitName] = unit;
            // What each choice row's Unit shows now: a list's choice that fits is held whole.
            if (!_loading)
                foreach (Part part in _parts)
                    foreach (DataGridViewRow line in part.Grid.Rows)
                    {
                        ColumnSpec choice = ChoiceOf(part, line);
                        if (choice == null) continue;
                        DataGridViewCell cell = line.Cells[UnitName];
                        string text = UnitOf(choice, line.Cells[ValueName].Value as string, c => Piece(cell, c) <= unit);
                        if (!Equals(cell.Value, text)) cell.Value = text;
                    }
            // The page is laid out by the columns' widths (LayoutSections), so again where one is another now.
            bool resized = false;
            foreach (Part part in _parts)
                foreach (KeyValuePair<string, int> width in widths)
                {
                    DataGridViewColumn column = part.Grid.Columns[width.Key];
                    int now = Math.Max(column.MinimumWidth, Math.Min(TableEditor.MostWidth, width.Value));
                    if (column.Width == now) continue;
                    column.Width = now;
                    resized = true;
                }
            // Each cell's wrap follows what it holds now; a row grows when
            // a cell's wrap makes it taller than the row on one line, measured on the row itself, and keeps the template's
            // spare height, so its label and its value both sit in its middle.
            foreach (Part part in _parts)
            {
                List<DataGridViewRow> lines = part.Grid.Rows.Cast<DataGridViewRow>().ToList();
                foreach (DataGridViewRow line in lines) Wrap(line, false, false);
                List<int> single = lines.Select(l => l.GetPreferredHeight(l.Index, DataGridViewAutoSizeRowMode.AllCells, true)).ToList();
                // A choice wraps in Value too, as a pick wider than its first may.
                foreach (DataGridViewRow line in lines)
                    Wrap(line, IsText(part, line) || IsChoice(part, line),
                         (line.Cells[UnitName].Value as string ?? string.Empty).Contains(ChoiceSeparator) || IsChoice(part, line));
                int template = part.Grid.RowTemplate.Height;
                foreach (DataGridViewRow line in lines)
                {
                    int grown = line.GetPreferredHeight(line.Index, DataGridViewAutoSizeRowMode.AllCells, true);
                    int one = single[line.Index];
                    int height = grown > one ? Math.Max(template, grown + Math.Max(0, template - one)) : template;
                    // Windows lets a row be no taller than a column is wide, and throws on a taller one (#1731).
                    height = Math.Min(TableEditor.MostWidth, height);
                    if (line.Height == height || (line == _typedRow && height < line.Height)) continue;
                    line.Height = height;
                    resized = true;
                }
            }
            if (resized) PerformLayout();
        }

        // A value the user types as text wraps when it is wider than Value; numbers, choices and fixed rows do not.
        private bool IsText(Part part, DataGridViewRow line)
        {
            RecordRow row = part.Section.Rows[line.Index];
            return !row.IsFixed && _editor.Schema.FindColumn(row.Header).Type == ColumnType.Text;
        }

        // A row whose cell in the sheet holds a text, whatever its column's kind.
        private bool HoldsText(Part part, DataGridViewRow line)
        {
            RecordRow row = part.Section.Rows[line.Index];
            int shown = RowShown();
            return !row.IsFixed && shown >= 0 && _editor.EditorRows[shown][_editor.Schema.FindColumn(row.Header).Header].Kind == CellKind.Text;
        }

        // A long text, sentences or lines, counts toward no width.
        private bool IsLong(Part part, DataGridViewRow line)
        {
            RecordRow row = part.Section.Rows[line.Index];
            return !row.IsFixed && _editor.Schema.FindColumn(row.Header).LongText;
        }

        // A choice the user picks, whose other choices Unit shows.
        private bool IsChoice(Part part, DataGridViewRow line)
        {
            RecordRow row = part.Section.Rows[line.Index];
            return !row.IsFixed && _editor.Schema.FindColumn(row.Header).Type == ColumnType.Choice;
        }

        // The width a single choice's widest word takes in its cell; the choice wraps at
        // its spaces, so no word of it is cut.
        private static int WidestWord(DataGridViewCell cell, string text)
        {
            if (text.Length == 0) return 0;
            Font font = cell.InheritedStyle.Font;
            return text.Split(' ').Max(word => TextRenderer.MeasureText(word, font).Width) + cell.InheritedStyle.Padding.Horizontal + 8;
        }

        // A row's Value and Unit wrap, or keep one line.
        private static void Wrap(DataGridViewRow line, bool value, bool unit)
        {
            line.Cells[ValueName].Style.WrapMode = value ? DataGridViewTriState.True : DataGridViewTriState.False;
            line.Cells[UnitName].Style.WrapMode = unit ? DataGridViewTriState.True : DataGridViewTriState.False;
        }

        // A cell's text measured on one line, as Widest measures a choice; a wrapping cell's
        // PreferredSize is its wrapped size, narrower than one line.
        private static int OneLine(DataGridViewCell cell)
        {
            string text = Convert.ToString(cell.FormattedValue, CultureInfo.CurrentCulture) ?? string.Empty;
            if (text.Length == 0) return 0;
            return TextRenderer.MeasureText(text, cell.InheritedStyle.Font).Width + cell.InheritedStyle.Padding.Horizontal + 8;
        }

        // The width one choice of a list takes in its cell, whole, with its dot.
        private static int Piece(DataGridViewCell cell, string choice) =>
            TextRenderer.MeasureText(choice + ListEnd, cell.InheritedStyle.Font).Width + cell.InheritedStyle.Padding.Horizontal + 8;

        // The column of a row that holds a choice, or null.
        private ColumnSpec ChoiceOf(Part part, DataGridViewRow line)
        {
            RecordRow row = part.Section.Rows[line.Index];
            if (row.IsFixed) return null;
            ColumnSpec spec = _editor.Schema.FindColumn(row.Header);
            return spec != null && spec.Type == ColumnType.Choice ? spec : null;
        }

        // The width a choice column's first choice, the value a new project shows, takes
        // on one line: upright as a typed one, or in italics with its inherited mark as a blank shows it (#1377 Q1 A).
        private int FirstChoice(DataGridViewCell cell, ColumnSpec spec)
        {
            if (spec.Choices.Count == 0) return 0;
            string first = spec.Choices[0];
            Font upright = _font ?? cell.InheritedStyle.Font;
            Font italic = _italic ?? upright;
            return Math.Max(TextRenderer.MeasureText(first, upright).Width,
                            TextRenderer.MeasureText(first + HeldMark, italic).Width)
                   + cell.InheritedStyle.Padding.Horizontal + 8;
        }

        /// <summary>
        /// The text a paste puts in the record's editor, read as the grid reads Excel's
        /// clipboard (<see cref="TablePaste.ClipboardBlock"/>): each cell unquoted, a row's cells apart by a tab, without
        /// the line break that ends the copy. A
        /// text of lines (<see cref="ColumnSpec.Lines"/>, such as notes) takes every line, as a text from another program
        /// brings them; any other text keeps no line break, as main's one-line box stopped at the first. The box's lines end
        /// in CRLF; EndTyping keeps Excel's LF.
        /// </summary>
        internal static string Pasted(string clipboard, bool lines)
        {
            if (string.IsNullOrEmpty(clipboard)) return string.Empty;
            List<string[]> block = TablePaste.ClipboardBlock(clipboard);
            // Any other value takes the block's first row whole, its cells apart by a tab
            // as Excel keeps them in a cell it edits, so no cell copied is dropped unseen.
            string text = lines ? string.Join("\n", block.Select(cells => string.Join("\t", cells))) : string.Join("\t", block[0]);
            text = text.Replace("\r\n", "\n").Replace('\r', '\n');
            if (!lines)
            {
                int end = text.IndexOf('\n');
                if (end >= 0) text = text.Substring(0, end);
            }
            return text.Replace("\n", "\r\n");
        }

        // Reads a paste into a section's editing box through Pasted: Ctrl+V and the box's
        // own menu send WM_PASTE, and Shift+Insert is taken as one. DataGridView makes the box's window again when a cell's
        // wrap turns it to or from many lines, so the reader follows the window.
        private sealed class PasteReader : NativeWindow
        {
            private const int WmPaste = 0x0302;
            private const int WmKeyDown = 0x0100;
            private const int VkInsert = 0x2D;
            private readonly TextBox _box;
            private readonly Func<string> _clipboard;
            private readonly Action<string> _read;
            private readonly Action _pressed;
            internal bool Lines;
            internal string Header;
            private readonly TableEditor _editor;

            // read: told of each read why it was refused, or null where it worked. pressed: told of each key the box has taken.
            internal PasteReader(TableEditor editor, TextBox box, Func<string> clipboard, Action<string> read, Action pressed)
            {
                _box = box;
                _editor = editor;
                _clipboard = clipboard;
                _read = read;
                _pressed = pressed;
                box.HandleCreated += (s, e) => AssignHandle(box.Handle);
                box.HandleDestroyed += (s, e) => ReleaseHandle();
                if (box.IsHandleCreated) AssignHandle(box.Handle);
            }

            protected override void WndProc(ref Message m)
            {
                bool shiftInsert = m.Msg == WmKeyDown && (int)(long)m.WParam == VkInsert && Control.ModifierKeys == Keys.Shift;
                if (m.Msg == WmPaste || shiftInsert)
                {
                    if (_box.ReadOnly) return;
                    // One read, as the grid's (#979). A clipboard another program
                    // holds refuses the paste on the row, with the grid's words, and is never thrown on Excel's thread
                    // (Rule 6); and the paste goes in as typing does, so the box's undo takes it back.
                    string text;
                    try
                    {
                        text = _clipboard();
                    }
                    catch (ExternalException)
                    {
                        _read(_editor.Words.ClipboardBusy);
                        return;
                    }
                    string shown = Pasted(text, Lines), value = _editor.OpenCellPaste(shown, Header);
                    // A read that works clears an earlier refusal.
                    _read(value == null ? _editor.OpenCellRefusal(shown, Header) : null);
                    if (!string.IsNullOrEmpty(value)) _box.Paste(value);
                    return;
                }
                base.WndProc(ref m);
                if (m.Msg == WmKeyDown) _pressed();
            }
        }

        // The cap follows the record's width.
        protected override void OnClientSizeChanged(EventArgs e)
        {
            base.OnClientSizeChanged(e);
            FitColumns();
        }

        /// <summary>
        /// A record's value: an inherited one carries its «↓» where it is drawn or measured, and nowhere it is copied, edited
        /// or read out, as the table's cell does (<see cref="TableCellWords.Shown"/>, #1377 Q1 A).
        /// </summary>
        internal class RecordValueCell : DataGridViewTextBoxCell
        {
            /// <summary>What a copy of the value gives, and what a number opens with: no separator between its thousands (#1395).</summary>
            internal string Copies { get; set; }

            /// <summary>The typing box stands inside the selection's ring (<see cref="RingRoom"/>, #1887).</summary>
            public override void PositionEditingControl(bool setLocation, bool setSize, Rectangle cellBounds, Rectangle cellClip,
                                                        DataGridViewCellStyle cellStyle, bool singleVerticalBorderAdded,
                                                        bool singleHorizontalBorderAdded, bool isFirstDisplayedColumn, bool isFirstDisplayedRow)
            {
                window.RingRoom.Take((DataGridView as RecordGrid)?.RingRoom ?? Padding.Empty, ref cellBounds, ref cellClip, ref cellStyle);
                base.PositionEditingControl(setLocation, setSize, cellBounds, cellClip, cellStyle, singleVerticalBorderAdded,
                                            singleHorizontalBorderAdded, isFirstDisplayedColumn, isFirstDisplayedRow);
            }

            /// <inheritdoc />
            protected override object GetFormattedValue(object value, int rowIndex, ref DataGridViewCellStyle cellStyle,
                                                        TypeConverter valueTypeConverter, TypeConverter formattedValueTypeConverter,
                                                        DataGridViewDataErrorContexts context)
            {
                if ((context & DataGridViewDataErrorContexts.ClipboardContent) != 0 && Copies != null) value = Copies;
                object shown = TableCellWords.Shown(base.GetFormattedValue(value, rowIndex, ref cellStyle, valueTypeConverter,
                                                                           formattedValueTypeConverter, context), cellStyle, context);
                // The record wraps its values, so the mark is held to its value by a
                // no-break space and never takes a line of its own.
                var text = shown as string;
                return text != null && text.EndsWith(TableEditor.InheritedMark, StringComparison.Ordinal)
                    ? text.Substring(0, text.Length - TableEditor.InheritedMark.Length) + HeldMark
                    : shown;
            }
        }

        /// <summary>
        /// A TRUE or FALSE value (#1556): Windows' own check box, drawn and toggled by the grid, ticked or cleared as the table
        /// holds it. Its value is the record's bool, never a cell of the table.
        /// </summary>
        internal sealed class RecordBoxCell : DataGridViewCheckBoxCell
        {
            internal RecordBoxCell()
            {
                ValueType = typeof(bool);
            }

            /// <summary>
            /// The row's value is neither TRUE nor FALSE (a wrong value, or a blank with no fallback): the box draws Windows'
            /// mixed box, which says so, and a press sets TRUE (#1556's design review, 6). False for no row, which draws none.
            /// </summary>
            internal bool Neither { get; set; }

            /// <summary>
            /// The table takes a press on the box now (TableEditor.TakesTyping, read as the record draws the box): where it takes
            /// none (a read-only workbook, a table with no store, a value worked out), the box draws Windows' disabled box.
            /// </summary>
            internal bool Pressable { get; set; } = true;

            /// <inheritdoc />
            /// <remarks>
            /// No value formats as a cleared box: the grid's own null value, an empty text, is no bool and would raise its
            /// DataError. PaintCell draws no box for no row, and Paint the mixed box for a value that is neither.
            /// </remarks>
            protected override object GetFormattedValue(object value, int rowIndex, ref DataGridViewCellStyle cellStyle,
                                                        TypeConverter valueTypeConverter, TypeConverter formattedValueTypeConverter,
                                                        DataGridViewDataErrorContexts context) =>
                base.GetFormattedValue(value ?? false, rowIndex, ref cellStyle, valueTypeConverter, formattedValueTypeConverter, context);

            /// <inheritdoc />
            /// <remarks>
            /// Windows draws a check box in each state (#1556's design review, 5 and 6): the mixed box for a value that is neither,
            /// and the disabled box where the table takes no press now (<see cref="Pressable"/>), which a live box would hide;
            /// its grid draws a read-only check box cell as a live one.
            /// </remarks>
            protected override void Paint(Graphics graphics, Rectangle clipBounds, Rectangle cellBounds, int rowIndex,
                                          DataGridViewElementStates cellState, object value, object formattedValue, string errorText,
                                          DataGridViewCellStyle cellStyle, DataGridViewAdvancedBorderStyle advancedBorderStyle,
                                          DataGridViewPaintParts paintParts)
            {
                if (Neither && value == null) formattedValue = CheckState.Indeterminate;
                if (Pressable || (paintParts & DataGridViewPaintParts.ContentForeground) == 0)
                {
                    base.Paint(graphics, clipBounds, cellBounds, rowIndex, cellState, value, formattedValue, errorText, cellStyle,
                               advancedBorderStyle, paintParts);
                    return;
                }
                base.Paint(graphics, clipBounds, cellBounds, rowIndex, cellState, value, formattedValue, errorText, cellStyle,
                           advancedBorderStyle, paintParts & ~DataGridViewPaintParts.ContentForeground);
                CheckBoxState state = formattedValue is CheckState mixed && mixed == CheckState.Indeterminate ? CheckBoxState.MixedDisabled
                                    : formattedValue is bool ticked && ticked ? CheckBoxState.CheckedDisabled
                                    : CheckBoxState.UncheckedDisabled;
                Rectangle edge = BorderWidths(advancedBorderStyle);
                var room = new Rectangle(cellBounds.X + edge.X, cellBounds.Y + edge.Y,
                                         cellBounds.Width - edge.X - edge.Width, cellBounds.Height - edge.Y - edge.Height);
                Size glyph = CheckBoxRenderer.GetGlyphSize(graphics, state);
                CheckBoxRenderer.DrawCheckBox(graphics, new Point(room.X + (room.Width - glyph.Width) / 2,
                                                                  room.Y + (room.Height - glyph.Height) / 2), state);
            }

            /// <inheritdoc />
            /// <remarks>
            /// A screen reader names the box as its row's label, as it would a check box beside its words (#1556's design
            /// review, 2; WCAG 2.5.3 and 4.1.2): the grid's own name, "Value Row n", says neither what it sets nor why.
            /// </remarks>
            protected override AccessibleObject CreateAccessibilityInstance() => new BoxAccessible(this);

            private sealed class BoxAccessible : DataGridViewCheckBoxCellAccessibleObject
            {
                internal BoxAccessible(DataGridViewCell owner)
                    : base(owner)
                {
                }

                public override string Name =>
                    Owner.OwningRow?.Cells[ColumnName].Value as string is string label && label.Length > 0 ? label : base.Name;

                /// <summary>
                /// The box as it is drawn (the review of #1626): mixed for a value that is neither TRUE nor FALSE, not cleared,
                /// and unavailable with no row, where no box is drawn and nothing is ticked or cleared. WinForms' own UIA toggle
                /// state, which Narrator reads, is out of its reach (#1656).
                /// </summary>
                public override AccessibleStates State
                {
                    get
                    {
                        var box = (RecordBoxCell)Owner;
                        if (box.Value != null) return base.State;
                        return (base.State & ~AccessibleStates.Checked) | (box.Neither ? AccessibleStates.Mixed : AccessibleStates.Unavailable);
                    }
                }

                /// <summary>The box's value as it is drawn: none for a box neither ticked nor cleared, which the grid's own says is False.</summary>
                public override string Value => ((RecordBoxCell)Owner).Value == null ? string.Empty : base.Value;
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

            /// <summary>The room the selected value's ring takes from its typing box; none in a contrast theme (#1887).</summary>
            internal Padding RingRoom => _record._colours.IsContrast ? Padding.Empty : new Padding(TableEditorColours.RingWidth(_record._dpi));

            /// <summary>In a pack the ring shows the current value, and Windows' dotted box would be a second frame (#1887).</summary>
            protected override bool ShowFocusCues => _record._colours.IsContrast && base.ShowFocusCues;

            /// <inheritdoc />
            protected override bool ProcessDataGridViewKey(KeyEventArgs e) =>
                ((e.KeyData & ~Keys.Shift) == Keys.Tab && !IsCurrentCellInEditMode && _record.TabToValue(this, e.Shift)) || base.ProcessDataGridViewKey(e);

            /// <summary>Tab while a value is typed: its editor hands it to the grid.</summary>
            protected override bool ProcessDialogKey(Keys keyData) =>
                ((keyData & ~Keys.Shift) == Keys.Tab && _record.TabToValue(this, (keyData & Keys.Shift) != 0)) || base.ProcessDialogKey(keyData);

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
