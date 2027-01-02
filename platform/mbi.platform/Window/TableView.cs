using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.validation;
using mbi.window.core;

namespace mbi.platform.window
{
    /// <summary>
    /// A module's table in the window (R4, #310; the coordinator's ruling A, #303 and #306): the window's
    /// <see cref="TableEditor"/>, and over its body, under its column headers, the shell's centred empty state while the table
    /// holds no row and is not being read (#915: the headers stay, so the user sees what the table holds). The window makes
    /// it (<see cref="IShellContext.CreateTable"/>) in its own colours and at its DPI, and draws it again when either changes,
    /// so no module themes a table itself. A module puts it in a page's or a tab's body and reads into it with
    /// <see cref="Bind"/>; it sets the grid up through <see cref="AddDerived"/>, <see cref="SetFallback"/>, <see cref="SetTip"/> and
    /// <see cref="NumberFormat"/>. UI thread only.
    /// </summary>
    public sealed class TableView : Panel, IShowsValueKinds
    {
        private readonly TableEditor _editor;
        private readonly IControlThemeApi _themeApi;
        private WindowTheme _theme;
        private int _dpi = DpiScale.Default;
        private Font _font;
        // Made only for a row whose key cannot be shown in full in its column.
        private TextBox _fullKey;
        private Label _keyLabel;
        private int _keyHeight;
        private EmptyState _empty;
        // Whether the empty state is meant to show: its own Visible reads false until the window is shown.
        private bool _emptyShown;
        // Until the window's words for a table are written (#296, paused), an empty table says so, as the editor does.
        private string _emptyText = TableEditorWords.Pending;
        private PageChoice _emptyChoice;
        private PageAction _emptyAction;
        // The least room, logical px, an empty table with no «*» row keeps for its empty state when a page sizes it to its rows.
        private const int EmptyRoom = 96;
        // The heading over the grid, made at the first caption; its font is the table's, in semibold.
        private Label _caption;
        private Font _captionFont;
        // A relayout of the page is posted and not yet run: the rows that change meanwhile need no other.
        private bool _relayoutPending;
        // ApplyDpi is sizing the grid, and lays the page out once when it is done.
        private bool _applyingDpi;
        // The table shown as its record (ShowAsRecord), over the grid, which stays hidden and bound; null shows the grid.
        private TableRecord _record;
        // The page's legend line where this view keeps it (MakeLegend), the page's parts whose kinds of value it names and
        // whose KindsChanged it watches (#1596), and its italic font (#1377 Q1 A); all null while the view keeps none.
        private FlowLayoutPanel _legend;
        private IReadOnlyList<IShowsValueKinds> _legendParts;
        private Font _legendItalic;
        // The last read the view was given, bound again when its row filter changes (ShowOnly); null before a read.
        private TableSnapshot _snapshot;
        // The findings the table marks (Follow); null while it follows none.
        private IFindingsView _findings;
        // The last read's problems, which the record shows; null before a read.
        private IReadOnlyList<TableProblem> _problems;
        // The sheet row of the first row the grid shows from the read, the one a record shows, or 0 for none.
        private int _sheetRow;
        // The page's Add button in the caption line (SetAdd), or null for none.
        private ActionButton _add;
        // A check of the «*» row is posted and not yet run: the edits that come meanwhile need no other.
        private bool _keepPosted;

        /// <summary>The id of the Add button's action (<see cref="SetAdd"/>), and the button's name.</summary>
        internal const string AddActionId = "table.add";

        /// <summary>Makes a table in <paramref name="theme"/> at <paramref name="dpi"/>; the window does, through <see cref="IShellView.CreateTable"/>.</summary>
        /// <param name="schema">The table.</param>
        /// <param name="theme">The window's colours.</param>
        /// <param name="dpi">The window's DPI; zero or less means 96.</param>
        /// <param name="themeApi">The host's seam for the grid's native parts in a dark pack, or null for Windows' default look.</param>
        /// <exception cref="ArgumentNullException"><paramref name="schema"/> or <paramref name="theme"/> is null.</exception>
        internal TableView(TableSchema schema, WindowTheme theme, int dpi, IControlThemeApi themeApi)
        {
            if (schema == null) throw new ArgumentNullException(nameof(schema));
            _theme = theme ?? throw new ArgumentNullException(nameof(theme));
            _themeApi = themeApi;
            BackColor = theme.Background;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
            _editor = new TableEditor(schema, TableEditorColours.For(theme)) { ThemeApi = themeApi };
            Controls.Add(_editor);
            // Rows change only through Bind and BeginLoading, which show or hide the empty state themselves (#975's gate: the
            // grid's own row events fire mid-read, before its loading flag is set). The input part, which adds rows of its
            // own, wires its rows to ShowEmpty with its tests. A new header height (a DPI, a font) moves the empty state.
            _editor.ColumnHeadersHeightChanged += (s, e) =>
            {
                PlaceEmpty();
                Parent?.PerformLayout();
            };
            // A row that grows (a font, the grid sizing its rows once shown) changes the height a page gives the table. The
            // grid sets each row's height in turn, so the page is laid out once, after them, not once a row (#987's gate,
            // performance MUST-1); a DPI change lays it out itself (ApplyDpi).
            _editor.RowHeightChanged += (s, e) => RelayoutSoon();
            // A column grown past the width, by a value, a finding's glyph or a drag, brings the horizontal bar, whose room the
            // card gives (GridHeight).
            _editor.ColumnWidthChanged += (s, e) => PlaceAgainForColumns();
            _editor.ColumnMinimumWidthChanged += (s, e) => PlaceAgainForColumns();
            _editor.MovedByKey += (s, e) => ScrollPageTo(_editor);
            // The «*» row that took a value is followed by a blank one, and one deleted comes back, from the next turn of the
            // message loop, never inside the grid's own edit (#1285 rule 6). Wired before any TableEdits, which sends first.
            _editor.CellEdited += (s, e) => KeepNewRowLineSoon();
            _editor.EditsCommitted += (s, e) => KeepNewRowLineSoon();
            _editor.DeleteRequested += (s, e) => KeepNewRowLineSoon();
            _editor.CellEndEdit += (s, e) => TakeNumbersSoon();
            _editor.CurrentCellChanged += (s, e) =>
            {
                CursorMoved?.Invoke(this, EventArgs.Empty);
                FollowTypedRow();
                if (!_binding && (_keyHeight > 0 || _editor.SelectedKeyOverflow() != null)) RelayoutSoon();
            };
            _editor.CellEdited += (s, e) =>
            {
                if (schema.KeyHeaders.Contains(e.Header) && (_keyHeight > 0 || _editor.SelectedKeyOverflow() != null)) RelayoutSoon();
            };
            // The view's own, not the grid's: the keys on the table's Add button are still in the table.
            Enter += (s, e) =>
            {
                _cursorLeft = false;
                FollowTypedRow();
            };
            Leave += (s, e) =>
            {
                _cursorLeft = true;
                CursorMoved?.Invoke(this, EventArgs.Empty);
                FollowTypedRow();
            };
            ApplyDpi(dpi);
        }

        /// <summary>
        /// The grid, for tests and the window. A module reaches it only through the members below, so that every read passes
        /// <see cref="Bind"/> and <see cref="BeginLoading"/>, which keep the empty state right, and the window alone themes it
        /// (#975's gate: the editor's own Bind or BeginLoading leaves the empty state stale).
        /// </summary>
        internal TableEditor Editor => _editor;

        // Excel's new separators, which wait while a cell is open; null for none.
        private NumberFormatInfo _nextNumbers;

        /// <summary>
        /// The separators numbers are read and shown with: Excel's (<see cref="TableEditor.NumberFormat"/>). New ones wait while a
        /// cell or a record's value is open, and are taken once it closes: a text typed as "1.234" is never read as 1234 because
        /// Excel's signs changed meanwhile.
        /// </summary>
        /// <exception cref="ArgumentNullException">The value is null.</exception>
        public NumberFormatInfo NumberFormat
        {
            get => _editor.NumberFormat;
            set
            {
                if (value == null) throw new ArgumentNullException(nameof(value));
                // The window sets them each time it comes forward: the same ones change nothing, and end a wait.
                _nextNumbers = TableNumberFormat.Same(value, _editor.NumberFormat) ? null : value;
                _editor.PasteNumbers = _nextNumbers;
                TakeNumbers();
            }
        }

        /// <summary>Raised when the table takes new separators, after any open edit has closed.</summary>
        public event EventHandler NumberFormatChanged;

        private void TakeNumbers()
        {
            if (_nextNumbers == null || _editor.IsCurrentCellInEditMode || _record?.Typing == true) return;
            _editor.NumberFormat = _nextNumbers;
            _nextNumbers = null;
            _editor.PasteNumbers = null;
            _record?.ShowNumbers();
            NumberFormatChanged?.Invoke(this, EventArgs.Empty);
        }

        // From the next turn of the message loop: a cell closes before its text is stored, and a read opens it again.
        private void TakeNumbersSoon()
        {
            if (_nextNumbers == null || !IsHandleCreated) return;
            BeginInvoke((MethodInvoker)(() => { if (!IsDisposed) TakeNumbers(); }));
        }

        /// <summary>Sets a column's description, the header's tooltip (<see cref="TableEditor.SetTip"/>).</summary>
        /// <exception cref="ArgumentException">The table has no such column.</exception>
        public void SetTip(string header, ColumnTip tip) => _editor.SetTip(header, tip);

        /// <summary>Adds a column the window derives (<see cref="TableEditor.AddDerived"/>).</summary>
        /// <exception cref="ArgumentNullException"><paramref name="derived"/> is null.</exception>
        /// <exception cref="ArgumentException">The table has a column of that header, or lacks the one it follows.</exception>
        public void AddDerived(DerivedColumn derived) => _editor.AddDerived(derived);

        /// <summary>
        /// Computes the derived columns again and fits them, for values that follow something outside the table
        /// (<see cref="TableEditor.RecomputeDerived"/>), and tells the page as a read does (<see cref="Bind"/>).
        /// </summary>
        public void RecomputeDerived()
        {
            _editor.RecomputeDerived();
            // A value can bring a kind the legend names, and a column fitted wider can bring the grid's scroll bar into the
            // view's height, which a page that stacks its tables gives it only when laid out again (#1607's gate). A record
            // shows only the schema's columns (TableRecord.Fill), so a derived value changes nothing it shows.
            LegendChanged();
            Parent?.PerformLayout();
        }

        /// <summary>Sets the italic value a blank cell of a column shows (<see cref="TableEditor.SetFallback"/>).</summary>
        /// <exception cref="ArgumentNullException"><paramref name="fallback"/> is null.</exception>
        /// <exception cref="ArgumentException">The table has no such column.</exception>
        public void SetFallback(BlankFallback fallback)
        {
            _editor.SetFallback(fallback);
            // A fallback set again, as a live follow does, changes the kinds of value the page shows.
            LegendChanged();
        }

        /// <summary>
        /// Makes the page's legend line, «Typed · Inherited ↓ · Derived» (#1377 Q1 A, -7954919905): it names each kind of
        /// value only while a grid or record of <paramref name="page"/>, or another of the page's <paramref name="parts"/>,
        /// shows one, in that kind's look, and hides while none does. This view keeps the line: it is made again each time
        /// one of them says its kinds may have changed (<see cref="IShowsValueKinds.KindsChanged"/>), as a view does after a
        /// read, a fallback or an added row, in the window's colours and at its DPI, and goes with this view. The page places
        /// it, above its first table.
        /// </summary>
        /// <param name="page">The page's table views, this one among them.</param>
        /// <param name="parts">
        /// The page's parts that show values outside its grids and records, such as Cage's type line (#1596); none for a page
        /// of tables alone.
        /// </param>
        /// <exception cref="ArgumentNullException"><paramref name="page"/> is null.</exception>
        public Control MakeLegend(IReadOnlyList<TableView> page, params IShowsValueKinds[] parts)
        {
            if (page == null) throw new ArgumentNullException(nameof(page));
            if (_legend != null && !_legend.IsDisposed) _legend.Dispose();
            Unwatch();
            IEnumerable<IShowsValueKinds> others = (parts ?? Array.Empty<IShowsValueKinds>()).Where(p => p != null);
            _legendParts = page.Where(v => v != null).Concat<IShowsValueKinds>(others).ToList();
            foreach (IShowsValueKinds part in _legendParts) part.KindsChanged += OnKindsChanged;
            _legend = new FlowLayoutPanel
            {
                Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = Padding.Empty,
            };
            LookLegend();
            return _legend;
        }

        /// <summary>The legend line this view keeps (<see cref="MakeLegend"/>), for tests; null while it keeps none.</summary>
        internal Control Legend => _legend;

        // The legend line again (MakeLegend), for the page's grids, records and other parts as they are now, in the window's
        // colours and at its DPI. The labels are made anew in this view's own fonts, so none keeps a font a DPI change
        // disposes (#1099, #1366); the old ones go before their italic font does.
        private void LookLegend()
        {
            if (_legend == null || _legend.IsDisposed || _font == null) return;
            bool inherited = false, derived = false;
            foreach (IShowsValueKinds part in _legendParts)
            {
                // A part gone with a page made again shows nothing.
                if (part is Control gone && gone.IsDisposed) continue;
                bool i, d;
                part.KindsShown(out i, out d);
                inherited |= i;
                derived |= d;
            }
            _legend.SuspendLayout();
            foreach (Control old in _legend.Controls.Cast<Control>().ToArray()) old.Dispose();
            _legendItalic?.Dispose();
            _legendItalic = new Font(_font, FontStyle.Italic);
            TableEditorColours colours = _editor.Colours;
            void Word(string text, Font face, Color colour) =>
                _legend.Controls.Add(new Label { Text = text, AutoSize = true, Font = face, ForeColor = colour, Margin = Padding.Empty, UseMnemonic = false });
            // Each kind's word in the kind's own look, as the cells take it (TableEditorColours.LookOf): a typed value's,
            // then the others'.
            void KindWord(string name, ValueKind kind)
            {
                ValueLook look = colours.LookOf(kind);
                Word(name + look.Mark, look.Italic ? _legendItalic : _font, look.Text.IsEmpty ? colours.Foreground : look.Text);
            }
            KindWord("Typed", ValueKind.Typed);
            if (inherited)
            {
                Word(LegendBetween, _font, colours.DerivedText);
                KindWord("Inherited", ValueKind.Inherited);
            }
            if (derived)
            {
                Word(LegendBetween, _font, colours.DerivedText);
                KindWord("Derived", ValueKind.Derived);
            }
            _legend.BackColor = _theme.Background;
            // The line is one of the page's blocks: the room between two is under it (#1698).
            _legend.Padding = new Padding(0, 0, 0, DpiScale.ToPixels(PageArea.BodyInset, _dpi));
            _legend.Visible = inherited || derived;
            _legend.ResumeLayout();
        }

        // A part of the page says its kinds may have changed: the line names them again.
        private void OnKindsChanged(object sender, EventArgs e) => LookLegend();

        // The page's parts stop telling this view's legend line of their kinds: before a line is made again, and when the
        // view goes.
        private void Unwatch()
        {
            if (_legendParts == null) return;
            foreach (IShowsValueKinds part in _legendParts) part.KindsChanged -= OnKindsChanged;
            _legendParts = null;
        }

        /// <summary>
        /// Whether the table shows an inherited value and a derived one now (#1377 Q1 A): what its record shows while it
        /// shows one (<see cref="ShowAsRecord"/>), else what its grid shows. A blank shows neither.
        /// </summary>
        public void KindsShown(out bool inherited, out bool derived)
        {
            if (_record != null) _record.KindsShown(out inherited, out derived);
            else _editor.KindsShown(out inherited, out derived);
        }

        /// <summary>
        /// The kinds of value the table shows may have changed (#1596): raised after each read, fallback and added row, and
        /// when the table is shown as its record.
        /// </summary>
        public event EventHandler KindsChanged;

        // Tells the page's legend line of each read, fallback, added row and record of this view's table.
        private void LegendChanged() => KindsChanged?.Invoke(this, EventArgs.Empty);

        /// <summary>
        /// Gives a column a list to pick from, and marks a value off it as a warning (<see cref="TableEditor.SetList"/>, #1301
        /// part c). The first call before the first <see cref="Bind"/> only.
        /// </summary>
        /// <exception cref="ArgumentNullException">An argument is null, or an item is.</exception>
        /// <exception cref="ArgumentException">The table has no such column, or it is a choice column.</exception>
        /// <exception cref="InvalidOperationException">The column is not a list column yet, and a read was shown.</exception>
        public void SetList(string header, IReadOnlyList<string> items, Func<string, string> offList) => _editor.SetList(header, items, offList);

        /// <summary>
        /// Marks the table's column of <paramref name="header"/> as one the page fills itself when it adds a row
        /// (<see cref="TableEdits.Attach"/>): read-only, in the derived look, and closed to a paste (<see cref="TableEditor.SetFilled"/>).
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="header"/> is null.</exception>
        /// <exception cref="ArgumentException">The table has no such column.</exception>
        public void SetFilled(string header) => _editor.SetFilled(header);

        /// <summary>
        /// Marks the cells, rows and column headers of this table that the findings name, now and at each change of them
        /// (#870 part 4; <see cref="TableEditor.ShowFindings"/>), until the view is disposed or follows others. Null follows
        /// none, and the marks go.
        /// </summary>
        public void Follow(IFindingsView findings)
        {
            if (_findings != null) _findings.Changed -= OnFindingsChanged;
            _findings = findings;
            if (findings != null) findings.Changed += OnFindingsChanged;
            _editor.ShowFindings(findings?.Current.Findings ?? new Finding[0]);
            _record?.Fill(_problems, _sheetRow);
        }

        // Raised on the window's dispatcher (IFindingsView.Changed), where the grid may be touched.
        private void OnFindingsChanged(object sender, FindingsChanged change)
        {
            if (IsDisposed || !ReferenceEquals(sender, _findings)) return;
            _editor.ShowFindings(_findings.Current.Findings);
            // A record draws the values itself: it shows the marks only when filled again.
            _record?.Fill(_problems, _sheetRow);
        }

        /// <summary>
        /// Raised when the user asks to delete a row the table allows to be deleted: the grid's × (<see cref="TableEditor.DeleteRequested"/>).
        /// The window never writes to Excel; the module that hears it does.
        /// </summary>
        public event EventHandler<RowDeleteEventArgs> DeleteRequested
        {
            add => _editor.DeleteRequested += value;
            remove => _editor.DeleteRequested -= value;
        }

        /// <summary>Whether the empty state shows: the table holds no row and is not being read.</summary>
        public bool ShowsEmpty => _emptyShown;

        /// <summary>
        /// Whether the table has a column at its left, with the current row's arrow and the new row's star; a click there selects
        /// the whole row. Concept v26 has one on Piles alone (the owner's answer 1 on #1698). False by default, and in a table
        /// without keys.
        /// </summary>
        public bool ShowRowMarks
        {
            get => _editor.ShowsRowMarks;
            set
            {
                _editor.ShowsRowMarks = value;
                Parent?.PerformLayout();
            }
        }

        /// <summary>The words after the star on the new-row line (<see cref="ShowNewRowLine"/>), such as "New pile"; null for the star alone.</summary>
        public string NewRowText
        {
            get => _editor.NewRowText;
            set => _editor.NewRowText = value;
        }

        /// <summary>
        /// Whether the table always ends in one blank row of the window's, which begins with a star (#1285 rule 6): typing
        /// in it adds a row (<see cref="TableEdits"/> sends nothing until it has a value, then <c>InsertRow</c>), and a fresh
        /// blank «*» row follows it. A read keeps exactly one at the end; a table being read, or one that cannot be changed,
        /// has none. It is Windows' new-row line in look only: the grid's own stays off (#147 item 9). The empty state shows
        /// while the table holds no row other than it. False by default.
        /// </summary>
        public bool ShowNewRowLine
        {
            get => _editor.NewRowLineOn;
            set
            {
                if (_editor.NewRowLineOn == value) return;
                _editor.NewRowLineOn = value;
                ShowEmpty();
                Parent?.PerformLayout();
            }
        }

        /// <summary>
        /// Shows a button of <paramref name="text"/> in the table's caption line, right of the caption (or alone where there
        /// is none), which adds a row as <see cref="AddRow"/> does: the page's own Add (#1285 rule 4; #147 stage 3, "Add
        /// pile"). A Secondary button, as the window draws an empty state's action. Null or empty removes it. A press while the
        /// table is read or cannot be changed does nothing.
        /// </summary>
        public void SetAdd(string text)
        {
            if (_add != null)
            {
                _caption.Controls.Remove(_add);
                _add.Dispose();
                _add = null;
            }
            if (!string.IsNullOrEmpty(text))
            {
                MakeCaptionLine();
                _add = new ActionButton(new PageAction(AddActionId, text, null, new ButtonAction(PressAdd)), _theme, _dpi, small: true, glyph: "plus") { Name = AddActionId };
                _caption.Controls.Add(_add);
            }
            if (_caption != null)
            {
                _caption.Visible = CaptionLineShown;
                LookCaption();
            }
            PlaceEmpty();
            Parent?.PerformLayout();
        }

        /// <summary>Whether <see cref="AddRow"/> can add a row now: the table is not being read and can be changed.</summary>
        public bool CanAddRow => !_editor.IsLoading && _editor.ReadOnlyReason == null;

        /// <summary>The Add button (<see cref="SetAdd"/>), for tests and the gallery; null where there is none.</summary>
        internal Button AddButton => _add;

        /// <summary>
        /// The heading drawn over the grid, in the window's colours, for a page that holds more than one table, such as
        /// RebarX's Cage and its three zone tables (R4, #310). Null or empty shows none, which is the default.
        /// </summary>
        public string Caption
        {
            get => _caption != null && _caption.Text.Length > 0 ? _caption.Text : null;
            set
            {
                string text = string.IsNullOrEmpty(value) ? string.Empty : value;
                if (_caption == null && text.Length == 0) return;
                MakeCaptionLine();
                _caption.Text = text;
                _caption.Visible = CaptionLineShown;
                PlaceEmpty();
                Parent?.PerformLayout();
            }
        }

        // The caption line, made once: the heading's words, and the Add button on its right (SetAdd).
        private void MakeCaptionLine()
        {
            if (_caption != null) return;
            _caption = new Label { Dock = DockStyle.Top, AutoSize = false, TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false };
            _caption.Resize += (s, e) => PlaceAdd();
            // Added after the grid, so it is docked first, at the top, and the grid fills what is left.
            Controls.Add(_caption);
            LookCaption();
        }

        // Whether the caption line shows: it has words, or the Add button.
        private bool CaptionLineShown => _caption != null && (_caption.Text.Length > 0 || _add != null);

        /// <summary>
        /// The height that shows the whole table at the width proposed: its heading, its column headers, every row, and the
        /// horizontal scroll bar when the columns need more than that width; with no row, room for the empty state. A page that
        /// stacks tables gives each this height, so that none runs into the next one's heading and none leaves empty room
        /// (RebarX's Cage, the owner's fix on #310 -7881554240).
        /// </summary>
        public override Size GetPreferredSize(Size proposedSize)
        {
            // Visible reads false until the window shows, so a caption counts by its words and its button.
            int height = CaptionLineShown ? _caption.Height : 0;
            if (_record != null)
            {
                int record = _emptyShown ? DpiScale.ToPixels(EmptyRoom, _dpi) : _record.ContentHeight;
                return new Size(proposedSize.Width > 0 && proposedSize.Width < int.MaxValue ? proposedSize.Width : Width, height + record);
            }
            int width = proposedSize.Width > 0 && proposedSize.Width < int.MaxValue ? proposedSize.Width : Width;
            // The columns that fill the grid shrink to their least widths first, and the grid scrolls only past those (#1377 task 3).
            height += GridHeight(width) + _keyHeight;
            // The empty state stands under the «*» row, with the room its words need at this width (#1887).
            if (_editor.RowsOtherThanNewRowLine == 0) height += EmptyHeight(width);
            // The grid's frame, by its style: its client size leaves the frame out only once its handle is made.
            height += FrameHeight(_editor.BorderStyle);
            return new Size(width, height);
        }

        /// <summary>
        /// Shows the table as its record (R4 step 1b, #1022): one column of <paramref name="sections"/>, each a heading, a line
        /// under it, and rows of Column · Value · Unit · Source, in place of the grid. For a table of one row,
        /// such as a module's Settings; the values are the first row's, of the rows a row filter (<see cref="ShowOnly"/>)
        /// accepts, formatted as the grid formats them (italic fallbacks included); the read's problems colour their values
        /// and are listed above the sections; while the table loads, the values show the skeleton; and the grid's read, empty
        /// state, theme and DPI hold as they do for the grid. Call once, before the table is shown.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="sections"/> is null.</exception>
        /// <exception cref="ArgumentException">There is no section, a section is null, a row names a column the table lacks,
        /// or two rows name the same column.</exception>
        /// <exception cref="InvalidOperationException">The table is already shown as a record.</exception>
        public void ShowAsRecord(IReadOnlyList<RecordSection> sections)
        {
            if (sections == null) throw new ArgumentNullException(nameof(sections));
            if (_record != null) throw new InvalidOperationException("The table is already shown as a record.");
            if (sections.Count == 0) throw new ArgumentException("A record needs at least one section.", nameof(sections));
            var seen = new HashSet<string>(TableHeaders.Comparer);
            foreach (RecordSection section in sections)
            {
                if (section == null) throw new ArgumentException("The sections hold a null.", nameof(sections));
                foreach (RecordRow row in section.Rows)
                {
                    if (row.IsFixed) continue;
                    ColumnSpec spec = _editor.Schema.FindColumn(row.Header);
                    if (spec == null) throw new ArgumentException("The table " + _editor.Schema.TableId + " has no column '" + row.Header + "'.", nameof(sections));
                    if (!seen.Add(spec.Header)) throw new ArgumentException("Two rows name the column '" + spec.Header + "'.", nameof(sections));
                    if (row.UnitHeader == null) continue;
                    ColumnSpec unit = _editor.Schema.FindColumn(row.UnitHeader);
                    if (spec.Type != ColumnType.Number || unit == null || unit.Type != ColumnType.Choice || !seen.Add(unit.Header))
                        throw new ArgumentException("A number's unit needs its own choice column.", nameof(sections));
                }
            }
            _record = new TableRecord(_editor, sections, _theme, _dpi, _themeApi) { Dock = DockStyle.Fill };
            _record.TypingEnded += (s, e) => TakeNumbersSoon();
            _editor.Visible = false;
            // Before the caption, so the caption docks first, at the top, and the record fills what is left.
            Controls.Add(_record);
            Controls.SetChildIndex(_record, _caption != null ? Controls.GetChildIndex(_caption) + 1 : Controls.Count - 1);
            if (_empty != null) Controls.SetChildIndex(_empty, 0);
            _record.Fill(_problems, _sheetRow);
            // The page's legend now names what the record shows, not the hidden grid.
            LegendChanged();
            ShowEmpty();
            Parent?.PerformLayout();
        }

        /// <summary>The record, for tests and the gallery; null while the table shows its grid.</summary>
        internal TableRecord Record => _record;

        /// <summary>The heading over the grid, for tests and the gallery; null until a caption is set.</summary>
        internal Label CaptionControl => _caption;

        /// <summary>The empty state, for tests and the gallery's markers; null until the view is made.</summary>
        internal Control EmptyStateControl => _empty;

        /// <summary>Shows a read of the table (<see cref="TableEditor.Bind"/>); with no row, the empty state under the headers.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="snapshot"/> is null.</exception>
        /// <exception cref="ArgumentException">The read is of another table.</exception>
        public void Bind(TableSnapshot snapshot)
        {
            // The grid moves its cursor as its rows are made again: the row typed is looked for once they stand.
            _binding = true;
            try
            {
                _editor.Bind(LeavesRowsToFindings && _findings != null ? snapshot.With(snapshot.Problems.Where(p => p.SheetRow <= 0).ToList()) : snapshot);
            }
            finally
            {
                _binding = false;
            }
            _snapshot = snapshot;
            _problems = snapshot.Problems;
            // A record shows the grid's first row: under a row filter (ShowOnly) that is the first row the filter accepted.
            _sheetRow = _editor.EditorRows.FirstOrDefault(r => !r.IsNew)?.SheetRow ?? 0;
            _record?.Fill(_problems, _sheetRow);
            // The page's legend names the kinds of value the read shows.
            LegendChanged();
            ShowEmpty();
            Parent?.PerformLayout();
            FollowTypedRow();
        }

        /// <summary>
        /// Whether the grid leaves what is wrong in a row to the findings the view follows (<see cref="Follow"/>), which hold the
        /// read's own problems too (<see cref="Validator"/>), so that a cell has one note and not two (#334, #1916). Its mark then
        /// comes with the findings, not with the read. A problem of the whole table or of a column is still the read's, and so
        /// is every one a record lists. Set before the first <see cref="Bind"/>; it does nothing in a view that follows none.
        /// </summary>
        public bool LeavesRowsToFindings { get; set; }

        /// <summary>Keep unwritten Add rows with their choice when its key changes or disappears.</summary>
        public void FollowDraftChoices(ModelChange change, TableSnapshot choices) => _editor.FollowDraftChoices(change, choices);

        /// <summary>
        /// Shows only the rows of a read that <paramref name="show"/> accepts, such as the zones of one pile type (#1299 part
        /// a). A row shown is the sheet table's own: it keeps its key and its sheet row, so an edit on it reaches that row and
        /// never the one at its place in the whole table. An unwritten Add row stays with its draftChoice, if supplied.
        /// The «*» row stays available under every choice. A row the filter hides is kept off the grid as the same row, with what waits on it: an
        /// edit of its that waits is written or refused as before, and shown again the row shows its wait or Excel's refusal.
        /// A problem of the read, or a refusal of Excel's, on such a row is listed above the table
        /// (<see cref="TableEditor.TableProblems"/>) with its key until the filter shows the row: then it is on its cell. A
        /// record (<see cref="ShowAsRecord"/>) shows the first row the filter accepted, and only that row's problems colour
        /// its values. <c>null</c> shows every row, the default. The values are the read's, under the schema's headers. The
        /// filter is kept and every later read passes it. A read already bound is bound again at once, so the rows, the empty
        /// state and the preferred height follow; before the first read, and while the table is being read
        /// (<see cref="BeginLoading"/>), only the filter is kept, and the read that comes applies it. As <see cref="Bind"/>,
        /// never called from a handler of the grid's <see cref="TableEditor.CellEdited"/> (#979). UI thread only.
        /// </summary>
        public void ShowOnly(Func<IReadOnlyDictionary<string, CellValue>, bool> show, string draftChoice = null)
        {
            _editor.DraftChoice = draftChoice;
            _editor.RowFilter = show;
            // A table being read shows no row to filter: binding the last read again would end its loading.
            if (_snapshot != null && !_editor.IsLoading) Bind(_snapshot);
        }

        /// <summary>
        /// Puts the cursor on the cell an entity names (<see cref="TableEntities"/>), as a finding's row asks (#1438, agreed with
        /// #1377's session): the row with the entity's key, in the entity's column where the grid shows one, else in the row's
        /// first shown cell; in a record (<see cref="ShowAsRecord"/>), on the column's line. A row whose key cell is blank is the
        /// one the read's problems name (<see cref="TableSnapshot.RowNamed"/>), never a row the window added, such as the «*»
        /// row: a correction typed there would make a new row (#1599's gate). A table or a column has no row to find, so it goes
        /// to its column in the current row where one is shown, else the cursor stays: the table is in view, and it is never
        /// <see cref="TableGoTo.Gone"/>. An edit open in the table ends first. The page scrolls the cell into
        /// view and the grid takes the keys. Where the cursor cannot go, nothing moves and the result says why. UI thread only.
        /// </summary>
        /// <param name="entity">The table, column, row or cell to go to.</param>
        /// <param name="at">The very row, where it is known: rows with no name, or with the same, are then told apart.</param>
        public TableGoTo GoTo(EntityRef entity, RowRef at = null)
        {
            string tableId, key, header;
            if (!TableEntities.TryRead(entity, out tableId, out key, out header)
                || !string.Equals(tableId, _editor.Schema.TableId, StringComparison.Ordinal)) return TableGoTo.NotThisTable;
            if (_editor.IsLoading) return TableGoTo.Reading;
            if (_record != null) return GoToLine(header);
            if (_editor.IsCurrentCellInEditMode && !_editor.EndEdit()) return TableGoTo.EditOpen;
            if (key == null) return GoToColumn(header);
            TableEditorRow row;
            if (at != null)
            {
                row = RowAt(at);
                if (row == null) return TableGoTo.Gone;
            }
            else if (key.Length > 0)
            {
                row = _editor.FindRow(key);
                if (row == null) return TableGoTo.Gone;
            }
            else
            {
                RowSnapshot named = _snapshot?.RowNamed(key, header);
                if (named == null) return TableGoTo.Gone;
                row = _editor.EditorRows.FirstOrDefault(r => !r.IsNew && r.Key.Length == 0 && r.SheetRow == named.SheetRow);
                if (row == null) return TableGoTo.Hidden;
            }
            DataGridViewRow line = _editor.Rows.Cast<DataGridViewRow>().FirstOrDefault(r => ReferenceEquals(r.Tag, row));
            if (line == null) return TableGoTo.Hidden;
            DataGridViewColumn column = header == null || !_editor.Columns.Contains(header) ? null : _editor.Columns[header];
            if (column == null || !column.Visible)
                column = _editor.Columns.GetFirstColumn(DataGridViewElementStates.Visible);
            if (column == null) return TableGoTo.Hidden;
            Reveal(_editor, column.Index, line.Index);
            return TableGoTo.Shown;
        }

        /// <summary>
        /// Takes a row off that left the workbook in a change not read back yet, as its × does: the read that comes would take away what
        /// is typed in it meanwhile. Nothing where the table does not show the row. UI thread only.
        /// </summary>
        public void TakeOff(RowRef gone)
        {
            // ShowOnly binds this read again until the next one arrives. Keep the old sheet coordinates for the other rows.
            if (_snapshot != null && _snapshot.Rows.Any(r => r.SheetRow == gone.SheetRow && TableReading.KeyComparer.Equals(r.Key, gone.Key)))
            {
                _snapshot = new TableSnapshot(_snapshot.TableId, _snapshot.ExcelName, _snapshot.Headers,
                    _snapshot.Rows.Where(r => r.SheetRow != gone.SheetRow).ToList(),
                    _snapshot.Problems.Where(p => p.SheetRow != gone.SheetRow).ToList(),
                    _snapshot.HasFormulas, _snapshot.Fingerprint, _snapshot.HeaderRow, _snapshot.BodyRowCount);
            }
            TableEditorRow row = RowAt(gone);
            if (row == null) return;
            _editor.EndRowDeleted(row);
            KeepNewRowLineSoon();
        }

        /// <summary>Keeps the position of a row being edited across an undo whose insert has yet to be read back.</summary>
        public void FollowInsert(EditService edits) => _editor.AfterInsert = edits.AfterInsert(_editor.Schema.TableId);

        private TableEditorRow RowAt(RowRef at) =>
            _editor.EditorRows.FirstOrDefault(r => !r.IsNew && r.SheetRow == at.SheetRow && TableReading.KeyComparer.Equals(r.Key, at.Key));

        // An entity with no row to find: its column, where the grid shows it, in the current row, else in the first; else the
        // cursor stays. The table is in view either way.
        private TableGoTo GoToColumn(string header)
        {
            DataGridViewColumn column = header == null || !_editor.Columns.Contains(header) ? null : _editor.Columns[header];
            if (column == null || !column.Visible || _editor.Rows.Count == 0) return TableGoTo.Shown;
            DataGridViewCell current = _editor.CurrentCell;
            Reveal(_editor, column.Index, current == null ? 0 : current.RowIndex);
            return TableGoTo.Shown;
        }

        // A record's line for a column: the Column cell of each section's grid names its column's header.
        private TableGoTo GoToLine(string header)
        {
            foreach (DataGridView grid in _record.Grids)
            {
                if (grid.IsCurrentCellInEditMode && !grid.EndEdit()) return TableGoTo.EditOpen;
            }
            ColumnSpec spec = header == null ? null : _editor.Schema.FindColumn(header);
            foreach (DataGridView grid in _record.Grids)
            {
                foreach (DataGridViewRow line in grid.Rows)
                {
                    bool unit = spec != null && line.Cells[TableRecord.UnitName].Tag == spec;
                    if (!unit && spec != null && !string.Equals(line.Cells[TableRecord.ColumnName].Value as string, spec.Header, StringComparison.Ordinal)) continue;
                    Reveal(grid, grid.Columns[unit ? TableRecord.UnitName : TableRecord.ValueName].Index, line.Index);
                    return TableGoTo.Shown;
                }
            }
            // No line names the column: the record is in view and the cursor stays, as GoTo's summary says of a column the grid
            // does not show. Gone is said of a row (#1438 round 3).
            return TableGoTo.Shown;
        }

        // The cursor on the cell, the grid with the keys, and the cell in view: the grid shows it, and the scrolling part the
        // page holds the table in scrolls to it.
        private static void Reveal(DataGridView grid, int column, int row)
        {
            grid.CurrentCell = grid.Rows[row].Cells[column];
            grid.Focus();
            ScrollPageTo(grid);
        }

        // The page that holds the table scrolls to the current cell's row, which has its place even where the cell itself is out of
        // view at the side.
        internal static void ScrollPageTo(DataGridView grid)
        {
            if (grid.CurrentCell == null) return;
            Rectangle row = grid.GetRowDisplayRectangle(grid.CurrentCell.RowIndex, false);
            if (row.IsEmpty) return;
            for (Control parent = grid.Parent; parent != null; parent = parent.Parent)
            {
                var scroll = parent as ScrollableControl;
                if (scroll == null || !scroll.AutoScroll) continue;
                Rectangle seen = scroll.RectangleToClient(grid.RectangleToScreen(row));
                int y = -scroll.AutoScrollPosition.Y;
                if (seen.Top < 0) y += seen.Top;
                else if (seen.Bottom > scroll.ClientSize.Height) y += Math.Min(seen.Top, seen.Bottom - scroll.ClientSize.Height);
                else return;
                scroll.AutoScrollPosition = new Point(-scroll.AutoScrollPosition.X, y);
                return;
            }
        }

        /// <summary>
        /// Adds one row the window made at the end (the editor's <see cref="TableEditor.InsertRow"/>, #1277), before the «*»
        /// row where there is one (<see cref="ShowNewRowLine"/>): blank, or with the values <see cref="AddedRow"/> gives, the
        /// window's until a value is typed in it unless WriteCopy sends the copy immediately
        /// (<see cref="TableEdits"/>), with the cursor in its first cell that takes input, and the grid the control the keys
        /// go to. The empty state goes, as the table now holds a row.
        /// </summary>
        /// <exception cref="InvalidOperationException">The table is still being read, or cannot be changed now.</exception>
        public void AddRow()
        {
            TableEditorRow last = AddedRow == null ? null : _editor.LastRowWithValues();
            IReadOnlyDictionary<string, CellValue> values = AddedRow?.Invoke(last?.Values);
            TableEditorRow row = _editor.InsertRow(values ?? new Dictionary<string, CellValue>(TableHeaders.Comparer), _editor.AddedRowPosition());
            row.CopiedFrom = last;
            row.DraftChoice = _editor.DraftChoice;
            DataGridViewRow gridRow = _editor.Rows.Cast<DataGridViewRow>().FirstOrDefault(r => r.Tag == row);
            DataGridViewColumn first = _editor.Columns.Cast<DataGridViewColumn>().Where(c => c.Visible && !c.ReadOnly)
                                              .OrderBy(c => c.DisplayIndex).FirstOrDefault();
            if (gridRow != null && first != null) _editor.CurrentCell = gridRow.Cells[first.Index];
            // The keys typed next go to the new row (#1357 fault 2): left on the Add button just pressed, they lost the first
            // value, Tab moved into the grid's first cell, and Enter pressed Add again. Select makes the grid the window's
            // active control, focused only while the window holds the focus, so it takes none from Excel.
            _editor.Select();
            if (WriteCopy && values?.Count > 0) _editor.SendCopy(row);
            // A blank row shows its columns' fallbacks, which the page's legend may not have named yet.
            LegendChanged();
            ShowEmpty();
            Parent?.PerformLayout();
            ScrollPageTo(_editor);
        }

        /// <summary>
        /// The values an added row (<see cref="AddRow"/>) starts with, from those of the last row shown that holds any, or from
        /// null where none does (<see cref="mbi.window.pages.TablePart.AddedRow"/>). Null, the default, starts it blank.
        /// </summary>
        public Func<IReadOnlyDictionary<string, CellValue>, IReadOnlyDictionary<string, CellValue>> AddedRow { get; set; }

        /// <summary>Send a copy as one insert on Add. An empty row waits for a value.</summary>
        public bool WriteCopy { get; set; }

        // The cursor went from the table to another control of the window.
        private bool _cursorLeft;

        /// <summary>
        /// The cursor went to another cell, or from the table to another control of the window (#1722). A read bound again raises
        /// it too, and it comes inside the grid's own move, so a page acts on it from the next turn of the message loop.
        /// </summary>
        public event EventHandler CursorMoved;

        /// <summary>
        /// Whether the table keeps the window's cursor: it has not gone to another control of the window. The window losing the
        /// keys, such as to Excel, leaves the cursor where it is.
        /// </summary>
        public bool HasCursor => !_cursorLeft;

        // The row added in the window that the cursor has not left since, the row whose typing was ended while the cursor is
        // still in it, the sheet row last told, and whether a read is being bound.
        private TableEditorRow _typedRow, _endedRow;
        private int _typedRowTold;
        private bool _binding;

        /// <summary>
        /// The sheet row of the new row the user is typing (#1916): added in this window, and the cursor has been in it since. 0
        /// for none, and while Excel does not hold the row yet. A row of the workbook, or one left and come back to, is none.
        /// </summary>
        public int TypedRow => _typedRow?.SheetRow ?? 0;

        /// <summary><see cref="TypedRow"/> changed. It may come inside the grid's own move, as <see cref="CursorMoved"/> does.</summary>
        public event EventHandler TypedRowChanged;

        /// <summary>Takes the row being typed as finished, though the cursor is still in it, as a press that needs the tables does.</summary>
        public void EndTypedRow()
        {
            // The blank «*» row holds nothing to finish, and is followed on: a press leaves the cursor in it, and what is typed
            // into it next is a new row's.
            if (_typedRow == null || ReferenceEquals(_typedRow, _editor.NewRowLine)) return;
            _endedRow = _typedRow;
            _typedRow = null;
            TellTypedRow();
        }

        private void FollowTypedRow()
        {
            if (_binding || IsDisposed) return;
            var row = _cursorLeft ? null : _editor.CurrentCell?.OwningRow?.Tag as TableEditorRow;
            if (!ReferenceEquals(row, _endedRow)) _endedRow = null;
            // The same row goes on through the read that makes it the table's (TableEditor.Bind).
            if (row == null || !ReferenceEquals(row, _typedRow)) _typedRow = row != null && row.IsNew && _endedRow == null ? row : null;
            TellTypedRow();
        }

        private void TellTypedRow()
        {
            if (TypedRow == _typedRowTold) return;
            _typedRowTold = TypedRow;
            TypedRowChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Whether the cursor is on the «*» row, with nothing typed there so far (<see cref="ShowNewRowLine"/>).</summary>
        public bool CursorOnNewRowLine =>
            _editor.CurrentCell != null && !_editor.IsCurrentCellInEditMode && _editor.NewRowLine != null && ReferenceEquals(_editor.CurrentCell.OwningRow.Tag, _editor.NewRowLine);

        /// <summary>
        /// Puts the cursor in the «*» row's first cell that takes input, and makes the grid the control the keys go to, so what is
        /// typed next adds a row (#1722), in a table with no other row too, whose empty state stands under this one (#1887). It
        /// takes no focus from Excel, as <see cref="AddRow"/> takes none. Nothing where the table shows no «*» row.
        /// </summary>
        public void GoToNewRowLine()
        {
            TableEditorRow star = _editor.NewRowLine;
            DataGridViewRow row = star == null ? null : _editor.Rows.Cast<DataGridViewRow>().FirstOrDefault(r => ReferenceEquals(r.Tag, star));
            DataGridViewCell cell = row?.Cells.Cast<DataGridViewCell>().Where(c => c.Visible && !c.ReadOnly).OrderBy(c => c.OwningColumn.DisplayIndex).FirstOrDefault();
            if (cell == null) return;
            _editor.CurrentCell = cell;
            _editor.Select();
        }

        /// <summary>
        /// A record scrolls by itself, so on a page's body it reaches the page's edges as the part that scrolls does
        /// (<see cref="PageBody.ReachEdges"/>), with the page's room inside it.
        /// </summary>
        protected override void SetBoundsCore(int x, int y, int width, int height, BoundsSpecified specified)
        {
            if (_record != null && Dock == DockStyle.Fill && Parent is PageBody page)
            {
                PageBody.ReachEdges(page, x, y, ref width, ref height);
                _record.EdgeRoom = page.Inset;
            }
            base.SetBoundsCore(x, y, width, height, specified);
        }

        /// <summary>Covers the grid with the editor's skeleton while the table is read; the empty state waits for the read.</summary>
        public void BeginLoading()
        {
            _editor.BeginLoading();
            _problems = null;
            _sheetRow = 0;
            _record?.Fill(null, 0);
            ShowEmpty();
            Parent?.PerformLayout();
        }

        /// <summary>
        /// What the empty state says and offers: its words, then a choice and an action, as a page's empty state
        /// (<see cref="WindowPage.EmptyText"/>, <see cref="WindowPage.EmptyChoice"/>, <see cref="WindowPage.EmptyAction"/>).
        /// Each may be null; with no words it says the pending placeholder (#296).
        /// </summary>
        public void SetEmpty(string text, PageChoice choice, PageAction action)
        {
            _emptyText = text ?? TableEditorWords.Pending;
            _emptyChoice = choice;
            _emptyAction = action;
            RemakeEmpty();
        }

        /// <summary>Draws the table in the window's new colours: the grid's, and the empty state's anew.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="theme"/> is null.</exception>
        internal void ApplyTheme(WindowTheme theme)
        {
            _theme = theme ?? throw new ArgumentNullException(nameof(theme));
            BackColor = theme.Background;
            _editor.Colours = TableEditorColours.For(theme);
            _record?.ApplyTheme(theme);
            LookFullKey();
            LookCaption();
            LookLegend();
            RemakeEmpty();
        }

        /// <summary>Sizes the table for the window's DPI: the grid's, and the empty state's words and gaps.</summary>
        /// <param name="dpi">The window's DPI; zero or less means 96.</param>
        internal void ApplyDpi(int dpi)
        {
            _dpi = dpi <= 0 ? DpiScale.Default : dpi;
            // The grid sets every row's height: the page and the table wait, and are laid out once at the end (#987's gate,
            // performance MUST-1: once a row was O(rows^2) on the UI thread for a stacked page).
            Control parent = Parent;
            parent?.SuspendLayout();
            SuspendLayout();
            _applyingDpi = true;
            try
            {
                _editor.ApplyDpi(_dpi);
                _record?.ApplyDpi(_dpi);
                // A font equal to the one held is dropped instead, as TopRow's is: WinForms' Control.Font keeps its font when
                // it is given an equal one, so the Add button would draw with the old one once it was disposed (#1357).
                Font made = PageArea.NewFont(_dpi);
                Font old = null;
                if (made.Equals(_font))
                {
                    made.Dispose();
                }
                else
                {
                    old = _font;
                    _font = made;
                }
                LookCaption();
                LookFullKey();
                // The legend's labels take the new font before the old one is disposed.
                LookLegend();
                RemakeEmpty();
                old?.Dispose();
            }
            finally
            {
                _applyingDpi = false;
                ResumeLayout(false);
                PerformLayout();
                if (parent != null)
                {
                    parent.ResumeLayout(false);
                    parent.PerformLayout();
                }
            }
        }

        // The Add button's press: a row, unless the table is read or cannot be changed now.
        private void PressAdd()
        {
            if (CanAddRow) AddRow();
        }

        // The Add button on the right of the caption line, in the middle of its height.
        private void PlaceAdd()
        {
            if (_add == null || _caption == null) return;
            Size size = _add.PreferredSize;
            _add.Size = size;
            _add.Location = new Point(Math.Max(0, _caption.ClientSize.Width - size.Width), _caption.Padding.Top + Math.Max(0, (_caption.ClientSize.Height - _caption.Padding.Vertical - size.Height) / 2));
        }

        // Checks the «*» row from the next turn of the message loop (#1285 rule 6); before the handle is made, at once.
        private void KeepNewRowLineSoon()
        {
            if (!_editor.NewRowLineOn || _keepPosted) return;
            if (!IsHandleCreated)
            {
                KeepNewRowLine();
                return;
            }
            _keepPosted = true;
            BeginInvoke((MethodInvoker)(() =>
            {
                _keepPosted = false;
                if (!IsDisposed) KeepNewRowLine();
            }));
        }

        private void KeepNewRowLine()
        {
            _editor.KeepNewRowLine();
            ShowEmpty();
            Parent?.PerformLayout();
        }

        // Posts one relayout of the page for the rows that change now. Before the handle is made nothing is posted: the
        // table's first layout sizes it.
        private void RelayoutSoon()
        {
            if (_applyingDpi || _relayoutPending || !IsHandleCreated) return;
            _relayoutPending = true;
            BeginInvoke((MethodInvoker)(() =>
            {
                _relayoutPending = false;
                if (IsDisposed) return;
                Parent?.PerformLayout();
                // A table that fills its page keeps its size there, so its card is placed again here.
                PerformLayout();
            }));
        }

        // The width the columns needed when the card was placed: a column that only fills the width changes none of it.
        private int _placedNeed;

        private void PlaceAgainForColumns()
        {
            if (_editor.ColumnsNeed() != _placedNeed) RelayoutSoon();
        }

        /// <inheritdoc />
        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            PlaceCard();
            PlaceEmpty();
        }

        // The card's corners at 96 DPI, and its edge, one pixel at every DPI as the lines between the rows are (#1698 -7980521223).
        private const int CardRadius = 12;
        private const int CardEdge = 1;

        /// <summary>
        /// The card the grid stands in (#1698, concept v26), or empty where none is drawn: under a contrast theme, whose grid is
        /// Windows' own, and for a record.
        /// </summary>
        internal Rectangle Card { get; private set; }

        private bool HasCard => _record == null && !_theme.IsContrast;

        private void LookFullKey()
        {
            if (_fullKey == null) return;
            _keyLabel.Font = _fullKey.Font = _font;
            _keyLabel.ForeColor = _editor.Colours.DerivedText;
            _fullKey.ForeColor = _theme.Foreground;
            _keyLabel.BackColor = _fullKey.BackColor = _theme.Background;
        }

        // Keep the grid's rows a single line. The selected name wraps below the card, with a
        // scrollbar for very long names. Leave the header, a row and the grid's scrollbar usable.
        private int FullKeyHeight(Rectangle room)
        {
            string text = _record == null && _font != null ? _editor.SelectedKeyOverflow() : null;
            int gap = DpiScale.ToPixels(8, _dpi);
            int spare = room.Height - _editor.ColumnHeadersHeight - _editor.RowTemplate.Height
                        - SystemInformation.HorizontalScrollBarHeight - 2 * CardEdge - gap;
            if (string.IsNullOrEmpty(text) || spare < _font.Height || room.Width <= 4 * gap)
            {
                if (_fullKey != null) _keyLabel.Visible = _fullKey.Visible = false;
                return 0;
            }
            if (_fullKey == null)
            {
                _keyLabel = new Label { AutoSize = true, UseMnemonic = false, Visible = false };
                _fullKey = new TextBox
                {
                    ReadOnly = true, Multiline = true, WordWrap = true, BorderStyle = BorderStyle.None,
                    TabStop = false, Visible = false
                };
                LookFullKey();
                Controls.Add(_keyLabel);
                Controls.Add(_fullKey);
            }
            _keyLabel.Text = _fullKey.AccessibleName = _editor.KeyTitle;
            _keyLabel.Left = gap;
            _fullKey.Left = Math.Min(room.Width / 3, _keyLabel.PreferredWidth + 2 * gap);
            _fullKey.Width = room.Width - _fullKey.Left - gap;
            if (_fullKey.Text != text) _fullKey.Text = text;
            int lines = 1 + _fullKey.GetLineFromCharIndex(text.Length - 1);
            int lineHeight = lines > 1 ? _fullKey.GetPositionFromCharIndex(_fullKey.GetFirstCharIndexFromLine(1)).Y
                                         - _fullKey.GetPositionFromCharIndex(0).Y : _font.Height;
            lineHeight = Math.Max(_font.Height, lineHeight);
            int limit = Math.Max(1, Math.Min(6, spare / lineHeight));
            _fullKey.ScrollBars = lines > limit ? ScrollBars.Vertical : ScrollBars.None;
            _fullKey.Height = Math.Min(spare, Math.Min(lines, limit) * lineHeight);
            return gap + _fullKey.Height;
        }

        // The card is as high as its rows, up to the room there is; one with no row or being read takes the whole room. The last
        // row's line lies under the card's edge, so that one line ends the table.
        private void PlaceCard()
        {
            _placedNeed = _editor.ColumnsNeed();
            int top = CaptionLineShown ? _caption.Height : 0;
            var room = new Rectangle(0, top, ClientSize.Width, Math.Max(0, ClientSize.Height - top));
            int keyHeight = FullKeyHeight(room);
            bool keepRow = keyHeight > _keyHeight && _editor.CurrentRow?.Displayed == true;
            if (_keyHeight != keyHeight) RelayoutSoon();
            _keyHeight = keyHeight;
            room.Height -= keyHeight;
            Rectangle before = Card;
            if (!HasCard || room.Width <= 2 * CardEdge || room.Height <= 2 * CardEdge)
            {
                Card = Rectangle.Empty;
                _editor.Bounds = room;
                CutTo(null);
            }
            else
            {
                bool rows = !_editor.IsLoading && _editor.RowsOtherThanNewRowLine > 0;
                bool scrollsAcross = _editor.ColumnsNeed() > room.Width - 2 * CardEdge;
                int need = rows ? GridHeight(room.Width) : room.Height;
                Card = new Rectangle(room.X, room.Y, room.Width, Math.Min(need, room.Height));
                bool endsAtRow = rows && !scrollsAcross && need <= room.Height;
                Rectangle grid = Rectangle.Inflate(Card, -CardEdge, -CardEdge);
                if (endsAtRow) grid.Height += CardEdge;
                _editor.Bounds = grid;
                using (GraphicsPath inside = Rounded(new RectangleF(0, 0, grid.Width, Card.Height - 2 * CardEdge), DpiScale.ToPixels(CardRadius, _dpi) - CardEdge))
                    CutTo(new Region(inside));
            }
            if (keyHeight > 0)
            {
                if (keepRow)
                {
                    int first = _editor.CurrentRow.Index - Math.Max(1, _editor.DisplayedRowCount(false)) + 1;
                    if (first > _editor.FirstDisplayedScrollingRowIndex) _editor.FirstDisplayedScrollingRowIndex = first;
                }
                _keyLabel.Top = _fullKey.Top = (Card.IsEmpty ? _editor.Bottom : Card.Bottom) + keyHeight - _fullKey.Height;
                _keyLabel.Visible = _fullKey.Visible = true;
            }
            // Beside its columns the grid shows the card, not the page.
            _editor.BackgroundColor = Card.IsEmpty ? _editor.Colours.Page : _editor.Colours.Background;
            if (Card != before) Invalidate();
        }

        // The height of the grid in its card at a width: its edge, its headers, every row, and the horizontal scroll bar when the
        // columns need more than the width. The last row's line is the edge under it.
        private int GridHeight(int width)
        {
            int height = _editor.Rows.GetRowsHeight(DataGridViewElementStates.Visible);
            if (_editor.ColumnHeadersVisible) height += _editor.ColumnHeadersHeight;
            if (!HasCard) return height + (_editor.ColumnsNeed() > width ? SystemInformation.HorizontalScrollBarHeight : 0);
            return _editor.ColumnsNeed() > width - 2 * CardEdge
                ? height + 2 * CardEdge + SystemInformation.HorizontalScrollBarHeight
                : height + CardEdge;
        }

        private void CutTo(Region region)
        {
            Region old = _editor.Region;
            if (old == null && region == null) return;
            _editor.Region = region;
            old?.Dispose();
        }

        /// <inheritdoc />
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (Card.IsEmpty) return;
            // Under the grid, whose corners are cut: the band's colour behind its top corners, the rows' behind its bottom ones,
            // and the edge over both, smoothed.
            TableEditorColours colours = _editor.Colours;
            // GDI+ counts a pixel from its middle, so a line on whole numbers fills one pixel.
            var line = new RectangleF(Card.X, Card.Y, Card.Width - 1, Card.Height - 1);
            SmoothingMode smoothing = e.Graphics.SmoothingMode;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath edge = Rounded(line, DpiScale.ToPixels(CardRadius, _dpi) - 0.5f))
            using (var ground = new SolidBrush(colours.Background))
            using (var band = new SolidBrush(colours.HeaderBack ?? colours.Background))
            using (var pen = new Pen(colours.GridLine))
            {
                e.Graphics.FillPath(ground, edge);
                if (_editor.ColumnHeadersVisible)
                {
                    GraphicsState state = e.Graphics.Save();
                    e.Graphics.SetClip(new Rectangle(Card.X, Card.Y, Card.Width, CardEdge + _editor.ColumnHeadersHeight));
                    e.Graphics.FillPath(band, edge);
                    e.Graphics.Restore(state);
                }
                e.Graphics.DrawPath(pen, edge);
            }
            e.Graphics.SmoothingMode = smoothing;
        }

        private static GraphicsPath Rounded(RectangleF box, float radius)
        {
            float d = Math.Max(1, Math.Min(2 * radius, Math.Min(box.Width, box.Height)));
            var path = new GraphicsPath();
            path.AddArc(box.X, box.Y, d, d, 180, 90);
            path.AddArc(box.Right - d, box.Y, d, d, 270, 90);
            path.AddArc(box.Right - d, box.Bottom - d, d, d, 0, 90);
            path.AddArc(box.X, box.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        /// <inheritdoc />
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_findings != null) _findings.Changed -= OnFindingsChanged;
                _findings = null;
                // The legend line goes with the view that keeps it, its labels before their italic font, and the page's parts
                // stop telling it of their kinds.
                Unwatch();
                if (_legend != null && !_legend.IsDisposed) _legend.Dispose();
                _legendItalic?.Dispose();
                _font?.Dispose();
                _captionFont?.Dispose();
            }
            base.Dispose(disposing);
        }

        // The empty state is made anew in the window's colours and at its DPI, as C makes its own (PageArea.Show); the control
        // that held the focus in it is found again by its name.
        private void RemakeEmpty()
        {
            string focused = FocusedName(_empty);
            EmptyState old = _empty;
            _empty = new EmptyState(_theme, _theme.Page, _emptyText, _emptyChoice, _emptyAction, _font, _dpi) { Visible = false };
            _empty.Refresh(_emptyChoice, _emptyAction);
            if (HasCard) _empty.StandOn(_editor.Colours.Background);
            Controls.Add(_empty);
            // Over the grid: the first child is drawn on top.
            Controls.SetChildIndex(_empty, 0);
            if (old != null)
            {
                Controls.Remove(old);
                old.Dispose();
            }
            ShowEmpty();
            if (focused == null) return;
            foreach (Control c in Descendants(_empty))
                if (c.Name == focused && c.CanFocus)
                {
                    c.Focus();
                    return;
                }
        }

        /// <summary>The height a grid's frame takes, top and bottom.</summary>
        internal static int FrameHeight(BorderStyle style) =>
            style == BorderStyle.FixedSingle ? 2 : style == BorderStyle.Fixed3D ? 2 * SystemInformation.Border3DSize.Height : 0;

        // The gap between a heading and its table at 96 DPI: concept v26's, measured on Cage (#1698 -7980521223).
        private const int CaptionGap = 6;

        /// <summary>
        /// Whether the table stands under another on its page, as Cage's second and third do: it then keeps the room between two
        /// blocks above it (#1698).
        /// </summary>
        public bool UnderAnother
        {
            get => _underAnother;
            set
            {
                if (_underAnother == value) return;
                _underAnother = value;
                LookCaption();
                Parent?.PerformLayout();
            }
        }

        private bool _underAnother;

        /// <summary>
        /// Whether the page holds other tables too, as Cage does: the table's current row is then shaded only while it holds
        /// the keys (<see cref="TableEditor.ShadesOnlyWithTheKeys"/>).
        /// </summary>
        public bool OneOfSeveral
        {
            get => _editor.ShadesOnlyWithTheKeys;
            set => _editor.ShadesOnlyWithTheKeys = value;
        }

        private int RoomAbove => _underAnother ? DpiScale.ToPixels(PageArea.BodyInset, _dpi) : 0;

        // The words between two of the legend's kinds.
        private const string LegendBetween = " \u00B7 ";

        // The heading in the window's colours and at its DPI: the table's font in semibold, with a gap above and below.
        private void LookCaption()
        {
            if (_caption == null || _font == null) return;
            // Through BoldFont.Swap: a caption font made again for the Add button, a theme or a DPI, equal to the one the
            // heading holds, is one the heading never takes, and the held one disposed painted it as a red X (#1357 fault 4).
            _captionFont = BoldFont.Swap(_captionFont, _font, f => _caption.Font = f);
            _caption.ForeColor = _theme.Foreground;
            _caption.BackColor = _theme.Background;
            int above = RoomAbove, gap = DpiScale.ToPixels(CaptionGap, _dpi);
            _caption.Padding = new Padding(0, above, 0, gap);
            int line = _captionFont.Height;
            if (_add != null)
            {
                // The button in the table's own font, not the heading's bold; the line as high as it needs.
                _add.Look(_theme, _dpi);
                _add.Font = _font;
                line = Math.Max(line, _add.PreferredSize.Height);
            }
            _caption.Height = above + line + gap;
            PlaceAdd();
        }

        private void ShowEmpty()
        {
            if (_empty == null) return;
            // A record whose read found problems stays in place of the empty state, so its list of them is seen: a table
            // that holds no row says so there (#1054's gate).
            bool show = !_editor.IsLoading && _editor.RowsOtherThanNewRowLine == 0 && (_record == null || !_record.ShowsProblems);
            PlaceCard();
            PlaceEmpty();
            _emptyShown = show;
            _empty.Visible = show;
            if (_record != null) _record.Visible = !show;
        }

        // What the empty state needs at a width: its words whole, and the card's corners under it clear, as PlaceEmpty leaves them.
        private int EmptyHeight(int width)
        {
            int least = _editor.NewRowLine != null ? 0 : DpiScale.ToPixels(EmptyRoom, _dpi);
            if (_empty == null) return least;
            int side = HasCard ? CardEdge : 0, under = HasCard ? DpiScale.ToPixels(CardRadius, _dpi) : 0;
            return Math.Max(least, _empty.HeightAt(width - 2 * side) + under);
        }

        // Under the headers and the «*» row, which stays in sight and takes a value (#1887), over the rest of the grid (#915).
        private void PlaceEmpty()
        {
            if (_empty == null) return;
            // A record has no headers to keep: its empty state takes the body under the caption.
            int top = _record != null ? _record.Top : _editor.Top + (_editor.ColumnHeadersVisible ? _editor.ColumnHeadersHeight : 0);
            int bar = 0;
            if (_record == null && _editor.NewRowLine != null && _editor.RowsOtherThanNewRowLine == 0)
            {
                top += _editor.Rows.GetRowsHeight(DataGridViewElementStates.Visible);
                // The grid's own bar scrolls the row's cells, so it stays in sight too.
                if (_editor.ColumnsNeed() > ClientSize.Width - (Card.IsEmpty ? 0 : 2 * CardEdge)) bar = SystemInformation.HorizontalScrollBarHeight;
            }
            top = Math.Min(top, ClientSize.Height);
            // On a card it leaves the edge and the rounded corners under it clear.
            int side = Card.IsEmpty ? 0 : CardEdge, under = Math.Max(bar > 0 && !Card.IsEmpty ? bar + CardEdge : bar, Card.IsEmpty ? 0 : DpiScale.ToPixels(CardRadius, _dpi));
            _empty.Bounds = new Rectangle(side, top, Math.Max(0, ClientSize.Width - 2 * side), Math.Max(0, ClientSize.Height - under - top));
        }

        private static string FocusedName(Control root)
        {
            if (root == null || !root.ContainsFocus) return null;
            foreach (Control c in Descendants(root))
                if (c.Focused) return c.Name;
            return null;
        }

        private static IEnumerable<Control> Descendants(Control parent)
        {
            foreach (Control child in parent.Controls)
            {
                yield return child;
                foreach (Control grandchild in Descendants(child)) yield return grandchild;
            }
        }
    }

    /// <summary>
    /// A part of a page that shows values of more than one kind (#1377 Q1 A, -7954919905): typed ones, another table's values
    /// taken as they are (<see cref="FallbackKind.Inherited"/>), or values worked out (<see cref="FallbackKind.Derived"/>).
    /// The page's legend line (<see cref="TableView.MakeLegend"/>) names each kind while one of the page's parts shows it,
    /// and asks again each time a part says its kinds may have changed (#1596). A <see cref="TableView"/> is one; a line
    /// outside the grids, such as Cage's type line, is another. UI thread only.
    /// </summary>
    public interface IShowsValueKinds
    {
        /// <summary>Whether the part shows an inherited value and a derived one now. A blank shows neither.</summary>
        /// <param name="inherited">Whether it shows another table's value taken as it is.</param>
        /// <param name="derived">Whether it shows a value worked out.</param>
        void KindsShown(out bool inherited, out bool derived);

        /// <summary>
        /// The kinds of value the part shows may have changed: raised after each change to the values it shows.
        /// </summary>
        event EventHandler KindsChanged;
    }
}
