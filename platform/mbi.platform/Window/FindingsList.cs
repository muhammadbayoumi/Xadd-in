using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.hosting;
using mbi.platform.validation;
using mbi.window.core;

namespace mbi.platform.window
{
    /// <summary>
    /// The window's list of a content's findings (#1438; #870 part 5), as Supabase's Advisor panel lists a project's issues
    /// (apps/studio/components/ui/AdvisorPanel/AdvisorPanelBody.tsx@86c813ec:113-157). One row per finding: Errors first,
    /// then Warnings, then Info, each kind in the set's order (sortAdvisorItems, AdvisorPanel.utils.ts@86c813ec:91-101,
    /// which orders by date next, and a finding has none). A row is the kind's sign, 16, as a status item carries a tone
    /// (circle-x, triangle-alert, info; BannerBar.IconOf); the title in full; the finding's detail under it, muted; the
    /// line the content gives for where it is (its rule, page, row and column), muted; a chevron at its end and a line under
    /// it. Supabase cuts the title to one line because its row opens a detail view; here a row goes to the cell, so its words
    /// are read in the list and wrap (#1438 stage 2, rows 5 and 6).
    /// <para>
    /// Before the first run the list shows the skeleton (GenericSkeletonLoader, AdvisorPanelBody.tsx@86c813ec:65-71); with
    /// no finding, "No issues detected" (EmptyAdvisor.tsx@86c813ec:13-49); and while the module's checks gave nothing
    /// (<see cref="FindingSet.ChecksFailed"/>), a line at its top says so in the words the validator logs. It follows the
    /// findings at each change: a row that keeps its finding stays, so the focus stays on it. UI thread only.
    /// </para>
    /// </summary>
    public sealed class FindingsList : Panel
    {
        // Supabase's row: py-3 px-4, the sign and the words gap-3 apart, the sign and the chevron 16, the title and the line
        // under it gap-0.5 apart (AdvisorPanelBody.tsx@86c813ec:118-151); text-sm for the title, text-xs for the lines.
        internal const int PadY = 12;
        internal const int PadX = 16;
        internal const int Gap = 12;
        internal const int Sign = 16;
        internal const int LineGap = 2;
        internal const int TitleSize = 14;
        internal const int LineSize = 12;

        /// <summary>The words of the line at the top while the module's checks gave nothing: the validator's log line.</summary>
        public const string ChecksFailedText = "The module's checks failed; only the tables' own findings are shown.";

        /// <summary>The empty state's words (EmptyAdvisor.tsx@86c813ec:23).</summary>
        public const string EmptyText = "No issues detected";

        // TextBoxControl breaks a word wider than the box, as BannerBar's words do.
        private const TextFormatFlags Words = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl
                                              | TextFormatFlags.Left | TextFormatFlags.Top;

        private readonly IFindingsView _findings;
        private readonly Func<Finding, string> _place;
        private readonly List<FindingRow> _rows = new List<FindingRow>();
        private readonly Dictionary<string, Bitmap> _icons = new Dictionary<string, Bitmap>(StringComparer.Ordinal);
        private readonly List<Font> _fonts = new List<Font>();
        private WindowTheme _theme;
        private int _dpi;
        private Font _title;
        private Font _line;
        private Control _top;
        private Control _state;
        private bool _arranging;

        /// <summary>Made by the window's view, in its theme and at its DPI (<c>WindowView.CreateFindingsList</c>).</summary>
        internal FindingsList(IFindingsView findings, Func<Finding, string> place, WindowTheme theme, int dpi)
        {
            _findings = findings ?? throw new ArgumentNullException(nameof(findings));
            _place = place;
            _theme = theme ?? throw new ArgumentNullException(nameof(theme));
            _dpi = dpi <= 0 ? DpiScale.Default : dpi;
            AutoScroll = true;
            AccessibleRole = AccessibleRole.List;
            AccessibleName = "Issues";
            BackColor = theme.Background;
            MakeFonts();
            _findings.Changed += OnChanged;
            Fill();
        }

        /// <summary>Raised when a row is chosen: pressed, or Enter or Space on it.</summary>
        public event EventHandler<FindingEventArgs> Chosen;

        /// <summary>The findings the rows show, in the list's order.</summary>
        public IReadOnlyList<Finding> Shown => _rows.Select(r => r.Finding).ToList();

        /// <summary>Whether the line at the top says the module's checks gave nothing.</summary>
        public bool ShowsChecksFailed => _top != null;

        /// <summary>Whether the list shows its skeleton, before the first run.</summary>
        public bool ShowsSkeleton => _state is SkeletonRows;

        /// <summary>Whether the list shows its empty state.</summary>
        public bool ShowsEmpty => _state is EmptyState;

        /// <summary>Chooses the row of the finding with that key, as a press does; false where no row shows it.</summary>
        public bool Choose(string key)
        {
            FindingRow row = _rows.FirstOrDefault(r => string.Equals(r.Finding.Key, key, StringComparison.Ordinal));
            if (row == null) return false;
            OnRowChosen(row);
            return true;
        }

        /// <summary>
        /// MOCK ONLY (#1438 stage 4, never merges): the parts the gallery's numbered markers point at, each with its control
        /// and its area in that control's client coordinates.
        /// </summary>
        public IEnumerable<Tuple<string, Control, Func<Rectangle>>> MockParts()
        {
            FindingRow first = _rows.FirstOrDefault();
            if (first != null)
                foreach (var part in first.MockParts()) yield return part;
            FindingRow detailed = _rows.FirstOrDefault(r => !string.IsNullOrWhiteSpace(r.Finding.Detail));
            if (detailed != null && detailed != first)
                foreach (var part in detailed.MockParts().Where(p => p.Item1.StartsWith("The detail", StringComparison.Ordinal)))
                    yield return part;
            FindingRow info = _rows.FirstOrDefault(r => r.Finding.Severity == Severity.Info);
            if (info != null)
                yield return Tuple.Create("An Info row (" + info.Finding.RuleId + "), after the errors and the warnings", (Control)info,
                    (Func<Rectangle>)(() => info.ClientRectangle));
            Control top = _top, state = _state;
            if (top != null)
                yield return Tuple.Create("The checks-failed line", top, (Func<Rectangle>)(() => top.ClientRectangle));
            if (state != null)
                yield return Tuple.Create(state is SkeletonRows ? "The skeleton rows" : "The empty state", state,
                    (Func<Rectangle>)(() => state.ClientRectangle));
        }

        internal void ApplyTheme(WindowTheme theme)
        {
            _theme = theme ?? throw new ArgumentNullException(nameof(theme));
            BackColor = theme.Background;
            FreeIcons();
            Fill(remake: true);
        }

        internal void ApplyDpi(int dpi)
        {
            _dpi = dpi <= 0 ? DpiScale.Default : dpi;
            FreeIcons();
            MakeFonts();
            Fill(remake: true);
        }

        /// <summary>Lays the rows out again at the new width: their words wrap at it.</summary>
        protected override void OnClientSizeChanged(EventArgs e)
        {
            base.OnClientSizeChanged(e);
            Arrange();
        }

        /// <summary>Stops following the findings, and frees the fonts and icons.</summary>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _findings.Changed -= OnChanged;
                FreeIcons();
                foreach (Font font in _fonts) font.Dispose();
                _fonts.Clear();
            }
            base.Dispose(disposing);
        }

        // Raised on the window's dispatcher (IFindingsView.Changed), where the list may be touched.
        private void OnChanged(object sender, FindingsChanged change)
        {
            if (IsDisposed) return;
            Fill();
        }

        private void Fill(bool remake = false)
        {
            FindingSet set = _findings.Current;
            List<Finding> order = Ordered(set).ToList();
            bool hadFocus = ContainsFocus;
            string focusedKey = _rows.FirstOrDefault(r => r.Focused)?.Finding.Key;
            int focusedAt = _rows.FindIndex(r => r.Focused);
            SuspendLayout();
            try
            {
                // A row whose finding stays is kept, so the focus stays on it; a remake (theme, DPI) makes each again.
                var kept = new Dictionary<string, FindingRow>(StringComparer.Ordinal);
                foreach (FindingRow row in _rows)
                {
                    if (!remake && order.Any(f => string.Equals(f.Key, row.Finding.Key, StringComparison.Ordinal))) kept[row.Finding.Key] = row;
                    else
                    {
                        Controls.Remove(row);
                        row.Dispose();
                    }
                }
                _rows.Clear();
                foreach (Finding finding in order)
                {
                    FindingRow row;
                    if (kept.TryGetValue(finding.Key, out row)) row.Show(finding, PlaceOf(finding));
                    else
                    {
                        row = new FindingRow(this, finding, PlaceOf(finding));
                        Controls.Add(row);
                    }
                    _rows.Add(row);
                }
                Replace(ref _top, set.ChecksFailed && !MockLook.NoFailedLine ? new NoticeRow(this, ChecksFailedText)
                                  : MockLook.TableRows && order.Count > 0 ? new NoticeRow(this, null) : null, remake);
                Control state = set.InputFingerprint == null ? new SkeletonRows(this)
                    : order.Count == 0 && (!set.ChecksFailed || MockLook.NoFailedLine) ? (Control)Empty()
                    : null;
                Replace(ref _state, state, remake);
                // One tab stop for the list: its first row (WAI-ARIA APG, listbox: the list is one stop, the arrows move in it).
                for (int i = 0; i < _rows.Count; i++) _rows[i].TabStop = i == 0;
            }
            finally
            {
                ResumeLayout(false);
            }
            Arrange();
            if (hadFocus && _rows.Count > 0)
            {
                FindingRow again = _rows.FirstOrDefault(r => string.Equals(r.Finding.Key, focusedKey, StringComparison.Ordinal))
                    ?? _rows[Math.Max(0, Math.Min(_rows.Count - 1, focusedAt))];
                again.Focus();
            }
        }

        // Keeps the part that is the same kind as before, unless a remake asks for a new one.
        private void Replace(ref Control held, Control next, bool remake)
        {
            if (held != null && next != null && held.GetType() == next.GetType() && !remake)
            {
                next.Dispose();
                return;
            }
            if (held != null)
            {
                Controls.Remove(held);
                held.Dispose();
            }
            held = next;
            if (next != null) Controls.Add(next);
        }

        private EmptyState Empty() => new EmptyState(_theme, _theme.Page, EmptyText, null, null, null, _title, _dpi) { Name = "Issues.empty" };

        private string PlaceOf(Finding finding)
        {
            string place = _place?.Invoke(finding);
            return string.IsNullOrWhiteSpace(place) ? null : place;
        }

        private static IEnumerable<Finding> Ordered(FindingSet set) =>
            set.Findings.Where(f => f.Severity == Severity.Error)
                .Concat(set.Findings.Where(f => f.Severity == Severity.Warning))
                .Concat(set.Findings.Where(f => f.Severity == Severity.Info));

        // The rows one under another at the list's width, the line at the top first; the empty state and the skeleton fill
        // what is left. The width is the client's, so a scroll bar that shows narrows the rows.
        private void Arrange()
        {
            if (_arranging || IsDisposed) return;
            _arranging = true;
            try
            {
                int width = ClientSize.Width;
                int y = AutoScrollPosition.Y;
                if (_top != null)
                {
                    int h = ((NoticeRow)_top).HeightAt(width);
                    _top.SetBounds(0, y, width, h);
                    y += h;
                }
                foreach (FindingRow row in _rows)
                {
                    int h = row.HeightAt(width);
                    row.SetBounds(0, y, width, h);
                    y += h;
                }
                if (_state != null) _state.SetBounds(0, y, width, Math.Max(Px(48), ClientSize.Height - y));
            }
            finally
            {
                _arranging = false;
            }
        }

        private void OnRowChosen(FindingRow row) => Chosen?.Invoke(this, new FindingEventArgs(row.Finding));

        // Up and Down move between the rows, Home and End to the first and the last, as a list box does.
        private void MoveFocus(FindingRow from, Keys key)
        {
            int at = _rows.IndexOf(from);
            if (at < 0) return;
            int to = key == Keys.Up ? at - 1 : key == Keys.Down ? at + 1 : key == Keys.Home ? 0 : _rows.Count - 1;
            if (to < 0 || to >= _rows.Count || to == at) return;
            _rows[to].Focus();
            ScrollControlIntoView(_rows[to]);
        }

        private void MakeFonts()
        {
            _title = new Font(mbi.platform.drawing.SceneRenderer.LabelTypeface, Px(TitleSize), FontStyle.Regular, GraphicsUnit.Pixel);
            _line = new Font(mbi.platform.drawing.SceneRenderer.LabelTypeface, Px(LineSize), FontStyle.Regular, GraphicsUnit.Pixel);
            // Each font is kept until the list goes: one freed at a DPI change could still be drawn by a paint already queued.
            _fonts.Add(_title);
            _fonts.Add(_line);
        }

        private Bitmap Icon(string name, Color colour)
        {
            string key = name + "|" + colour.ToArgb().ToString(System.Globalization.CultureInfo.InvariantCulture);
            Bitmap icon;
            if (!_icons.TryGetValue(key, out icon))
            {
                icon = LucideIcons.Draw(name, colour, _dpi);
                _icons[key] = icon;
            }
            return icon;
        }

        private void FreeIcons()
        {
            foreach (Bitmap icon in _icons.Values) icon.Dispose();
            _icons.Clear();
        }

        private int Px(int logical) => DpiScale.ToPixels(logical, _dpi);

        private static BannerKind KindOf(Severity severity) =>
            severity == Severity.Error ? BannerKind.StopsWork : severity == Severity.Warning ? BannerKind.Warning : BannerKind.Info;

        /// <summary>The kind's word, for a row's accessible name: Error, Warning or Info.</summary>
        internal static string WordOf(Severity severity) =>
            severity == Severity.Error ? "Error" : severity == Severity.Warning ? "Warning" : "Info";

        // The height of words at a width, with the list's flags.
        private int Measure(string text, Font font, int width) =>
            string.IsNullOrEmpty(text) || width <= 0 ? 0
                : TextRenderer.MeasureText(text, font, new Size(width, int.MaxValue), Words).Height;

        /// <summary>One finding's row: the button Supabase's row is, drawn by the window.</summary>
        private sealed class FindingRow : Control
        {
            private readonly FindingsList _list;
            private string _place;
            private bool _hot;
            private int _measuredWidth = -1;
            private int _measured;

            internal FindingRow(FindingsList list, Finding finding, string place)
            {
                _list = list;
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                         | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
                AccessibleRole = AccessibleRole.ListItem;
                AccessibleDefaultActionDescription = "Go to";
                Cursor = Cursors.Hand;
                Show(finding, place);
            }

            internal Finding Finding { get; private set; }

            internal void Show(Finding finding, string place)
            {
                Finding = finding;
                _place = place;
                _measuredWidth = -1;
                Name = "Issue " + finding.Key;
                AccessibleName = WordOf(finding.Severity) + ": " + finding.Title;
                AccessibleDescription = string.Join(" ", new[] { finding.Detail, place }.Where(t => !string.IsNullOrWhiteSpace(t)));
                Invalidate();
            }

            internal int HeightAt(int width)
            {
                if (MockLook.TableRows)
                {
                    int[] c = MockColumns(width);
                    int a = _list.Measure(Finding.RuleId, _list._title, c[0]) + _list.Px(LineGap) + _list.Measure(WordOf(Finding.Severity), _list._line, c[0]);
                    int b = _list.Measure(Finding.Title, _list._title, c[1]) + (string.IsNullOrWhiteSpace(Finding.Detail) ? 0 : _list.Px(LineGap) + _list.Measure(Finding.Detail, _list._line, c[1]));
                    return _list.Px(8) * 2 + Math.Max(a, b) + 1;
                }
                if (MockLook.Truncate)
                    return _list.Px(PadY) + Math.Max(_list.Px(Sign), _list._title.Height)
                           + (_place == null ? 0 : _list.Px(LineGap) + _list._line.Height) + _list.Px(PadY) + 1;
                if (width != _measuredWidth)
                {
                    int words = WordsWidth(width);
                    int h = _list.Px(PadY) + Math.Max(_list.Px(Sign), _list.Measure(Finding.Title, _list._title, words));
                    if (!string.IsNullOrWhiteSpace(Finding.Detail)) h += _list.Px(LineGap) + _list.Measure(Finding.Detail, _list._line, words);
                    if (_place != null) h += _list.Px(LineGap) + _list.Measure(_place, _list._line, words);
                    _measured = h + _list.Px(PadY) + 1;
                    _measuredWidth = width;
                }
                return _measured;
            }

            // The words' column: after the sign and its gap, before the chevron and its gap.
            private int WordsLeft => _list.Px(PadX) + _list.Px(Sign) + _list.Px(Gap);

            private int WordsWidth(int width) => Math.Max(0, width - WordsLeft - _list.Px(Gap) - _list.Px(Sign) - _list.Px(PadX));

            // MOCK ONLY (#1438 stage 4, never merges): where OnPaint draws each part, for the gallery's markers.
            internal IEnumerable<Tuple<string, Control, Func<Rectangle>>> MockParts()
            {
                int padY = _list.Px(PadY), padX = _list.Px(PadX), sign = _list.Px(Sign), words = WordsWidth(Width);
                int titleHeight = _list.Measure(Finding.Title, _list._title, words);
                int firstLine = Math.Min(titleHeight, _list._title.Height);
                yield return Part("The " + WordOf(Finding.Severity) + " sign", new Rectangle(padX, padY + Math.Max(0, (firstLine - sign) / 2), sign, sign));
                yield return Part("The title, in full", new Rectangle(WordsLeft, padY, words, titleHeight));
                int y = padY + Math.Max(sign, titleHeight);
                if (!string.IsNullOrWhiteSpace(Finding.Detail))
                {
                    int h = _list.Measure(Finding.Detail, _list._line, words);
                    y += _list.Px(LineGap);
                    yield return Part("The detail, muted", new Rectangle(WordsLeft, y, words, h));
                    y += h;
                }
                if (_place != null)
                {
                    int h = _list.Measure(_place, _list._line, words);
                    y += _list.Px(LineGap);
                    yield return Part("The place line, muted", new Rectangle(WordsLeft, y, words, h));
                }
                yield return Part("The chevron", new Rectangle(Width - padX - sign, (Height - 1 - sign) / 2, sign, sign));
                yield return Part("The line under the row", new Rectangle(0, Height - 1, Width, 1));
            }

            private Tuple<string, Control, Func<Rectangle>> Part(string name, Rectangle area) =>
                Tuple.Create(name, (Control)this, (Func<Rectangle>)(() => area));

            protected override bool IsInputKey(Keys keyData)
            {
                switch (keyData)
                {
                    case Keys.Up:
                    case Keys.Down:
                    case Keys.Home:
                    case Keys.End:
                    case Keys.Enter:
                        return true;
                    default:
                        return base.IsInputKey(keyData);
                }
            }

            protected override void OnKeyDown(KeyEventArgs e)
            {
                base.OnKeyDown(e);
                if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
                {
                    e.Handled = true;
                    _list.OnRowChosen(this);
                }
                else if (e.KeyCode == Keys.Up || e.KeyCode == Keys.Down || e.KeyCode == Keys.Home || e.KeyCode == Keys.End)
                {
                    e.Handled = true;
                    _list.MoveFocus(this, e.KeyCode);
                }
            }

            protected override void OnMouseEnter(EventArgs e)
            {
                base.OnMouseEnter(e);
                _hot = true;
                Invalidate();
            }

            protected override void OnMouseLeave(EventArgs e)
            {
                base.OnMouseLeave(e);
                _hot = false;
                Invalidate();
            }

            protected override void OnMouseClick(MouseEventArgs e)
            {
                base.OnMouseClick(e);
                if (e.Button != MouseButtons.Left) return;
                Focus();
                _list.OnRowChosen(this);
            }

            protected override void OnGotFocus(EventArgs e)
            {
                base.OnGotFocus(e);
                Invalidate();
            }

            protected override void OnLostFocus(EventArgs e)
            {
                base.OnLostFocus(e);
                Invalidate();
            }

            // MOCK: the concept's four columns, Rule, What it found, If it stands, Source, at the list's width.
            internal int[] MockColumns(int width)
            {
                int pad = _list.Px(8), rule = _list.Px(52), stands = _list.Px(72), source = _list.Px(56);
                return new[] { rule, Math.Max(0, width - rule - stands - source - pad * 8), stands, source };
            }

            private void PaintMock(Graphics g)
            {
                WindowTheme theme = _list._theme;
                g.Clear(_hot ? theme.Hover : theme.Background);
                int[] c = MockColumns(Width);
                int pad = _list.Px(8), x = pad;
                int h = _list.Measure(Finding.RuleId, _list._title, c[0]);
                TextRenderer.DrawText(g, Finding.RuleId, _list._title, new Rectangle(x, pad, c[0], h), theme.Foreground, Words);
                TextRenderer.DrawText(g, WordOf(Finding.Severity), _list._line, new Rectangle(x, pad + h + _list.Px(LineGap), c[0], Height), theme.MutedForeground, Words);
                x += c[0] + pad * 2;
                int t = _list.Measure(Finding.Title, _list._title, c[1]);
                TextRenderer.DrawText(g, Finding.Title, _list._title, new Rectangle(x, pad, c[1], t), theme.Foreground, Words);
                if (!string.IsNullOrWhiteSpace(Finding.Detail))
                    TextRenderer.DrawText(g, Finding.Detail, _list._line, new Rectangle(x, pad + t + _list.Px(LineGap), c[1], Height), theme.MutedForeground, Words);
                using (var line = new SolidBrush(theme.Border))
                {
                    int edge = c[0] + pad * 2;
                    for (int i = 1; i < 4; i++)
                    {
                        g.FillRectangle(line, edge, 0, 1, Height);
                        edge += c[i] + pad * 2;
                    }
                    g.FillRectangle(line, 0, Height - 1, Width, 1);
                }
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                if (MockLook.TableRows)
                {
                    PaintMock(e.Graphics);
                    return;
                }
                WindowTheme theme = _list._theme;
                Graphics g = e.Graphics;
                // Supabase's text button: the hover takes the hover fill and the foreground (hover:text-foreground).
                g.Clear(_hot ? theme.Hover : theme.Background);
                Color fore = _hot ? theme.HoverForeground : theme.Foreground;
                Color muted = _hot ? theme.HoverForeground : theme.MutedForeground;
                int padY = _list.Px(PadY), padX = _list.Px(PadX), sign = _list.Px(Sign), words = WordsWidth(Width);
                if (MockLook.Truncate)
                {
                    // MOCK ONLY: Supabase's row as it draws it, the title cut to one line (truncate), the entity line under it.
                    const TextFormatFlags Cut = TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix
                                                | TextFormatFlags.Left | TextFormatFlags.Top;
                    int line1 = _list._title.Height;
                    g.DrawImage(_list.Icon(BannerBar.IconOf(KindOf(Finding.Severity)), theme.Page.Icon(KindOf(Finding.Severity))),
                        padX, padY + Math.Max(0, (line1 - sign) / 2), sign, sign);
                    TextRenderer.DrawText(g, Finding.Title, _list._title, new Rectangle(WordsLeft, padY, words, line1), fore, Cut);
                    if (_place != null)
                        TextRenderer.DrawText(g, _place, _list._line,
                            new Rectangle(WordsLeft, padY + Math.Max(sign, line1) + _list.Px(LineGap), words, _list._line.Height), muted, Cut);
                    g.DrawImage(_list.Icon("chevron-right", theme.MutedForeground), Width - padX - sign, (Height - 1 - sign) / 2, sign, sign);
                    using (var cutLine = new SolidBrush(theme.Border)) g.FillRectangle(cutLine, 0, Height - 1, Width, 1);
                    return;
                }
                int titleHeight = _list.Measure(Finding.Title, _list._title, words);
                // The sign sits on the title's first line; the chevron in the row's middle (items-center).
                int firstLine = Math.Min(titleHeight, _list._title.Height);
                g.DrawImage(_list.Icon(BannerBar.IconOf(KindOf(Finding.Severity)), theme.Page.Icon(KindOf(Finding.Severity))),
                    padX, padY + Math.Max(0, (firstLine - sign) / 2), sign, sign);
                int y = padY;
                TextRenderer.DrawText(g, Finding.Title, _list._title, new Rectangle(WordsLeft, y, words, titleHeight), fore, Words);
                y += Math.Max(sign, titleHeight);
                if (!string.IsNullOrWhiteSpace(Finding.Detail))
                {
                    int h = _list.Measure(Finding.Detail, _list._line, words);
                    y += _list.Px(LineGap);
                    TextRenderer.DrawText(g, Finding.Detail, _list._line, new Rectangle(WordsLeft, y, words, h), muted, Words);
                    y += h;
                }
                if (_place != null)
                {
                    int h = _list.Measure(_place, _list._line, words);
                    y += _list.Px(LineGap);
                    TextRenderer.DrawText(g, _place, _list._line, new Rectangle(WordsLeft, y, words, h), muted, Words);
                }
                g.DrawImage(_list.Icon("chevron-right", theme.MutedForeground), Width - padX - sign, (Height - 1 - sign) / 2, sign, sign);
                using (var line = new SolidBrush(theme.Border)) g.FillRectangle(line, 0, Height - 1, Width, 1);
                // Keyboard focus: the window's 2 DIP ring in the pack's ring role (WindowRenderer.DrawFocus).
                if (Focused && ShowFocusCues)
                {
                    int ring = Math.Max(1, _list.Px(2));
                    using (var pen = new Pen(theme.Focus, ring) { Alignment = System.Drawing.Drawing2D.PenAlignment.Inset })
                        g.DrawRectangle(pen, 0, 0, Width, Height - 1);
                }
            }
        }

        /// <summary>The line at the top while the module's checks gave nothing: Warning's sign, then the log's words.</summary>
        private sealed class NoticeRow : Control
        {
            private readonly FindingsList _list;
            private int _measuredWidth = -1;
            private int _measured;

            internal NoticeRow(FindingsList list, string text)
            {
                _list = list;
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                         | ControlStyles.ResizeRedraw, true);
                Name = "Issues.checksFailed";
                Text = text;
                AccessibleRole = AccessibleRole.StaticText;
                AccessibleName = text;
            }

            private int WordsLeft => _list.Px(PadX) + _list.Px(Sign) + _list.Px(Gap);

            private int WordsWidth(int width) => Math.Max(0, width - WordsLeft - _list.Px(PadX));

            internal int HeightAt(int width)
            {
                if (Text.Length == 0) return _list.Px(8) * 2 + _list._line.Height + 1;
                if (width != _measuredWidth)
                {
                    _measured = _list.Px(PadY) * 2 + Math.Max(_list.Px(Sign), _list.Measure(Text, _list._title, WordsWidth(width))) + 1;
                    _measuredWidth = width;
                }
                return _measured;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                WindowTheme theme = _list._theme;
                Graphics g = e.Graphics;
                g.Clear(theme.Background);
                if (Text.Length == 0)
                {
                    // MOCK: the concept's table header.
                    int pad = _list.Px(8), x = pad, w = Width - _list.Px(52) - _list.Px(72) - _list.Px(56) - pad * 8;
                    string[] heads = { "Rule", "What it found · what the rule checks", "If it stands", "Source" };
                    int[] widths = { _list.Px(52), Math.Max(0, w), _list.Px(72), _list.Px(56) };
                    for (int i = 0; i < 4; i++)
                    {
                        TextRenderer.DrawText(g, heads[i], _list._line, new Rectangle(x, pad, widths[i], Height - pad), theme.MutedForeground, Words);
                        x += widths[i] + pad * 2;
                    }
                    using (var rule = new SolidBrush(theme.Border)) g.FillRectangle(rule, 0, Height - 1, Width, 1);
                    return;
                }
                int padY = _list.Px(PadY), padX = _list.Px(PadX), sign = _list.Px(Sign), words = WordsWidth(Width);
                int h = _list.Measure(Text, _list._title, words);
                int firstLine = Math.Min(h, _list._title.Height);
                g.DrawImage(_list.Icon(BannerBar.IconOf(BannerKind.Warning), theme.Page.Icon(BannerKind.Warning)),
                    padX, padY + Math.Max(0, (firstLine - sign) / 2), sign, sign);
                TextRenderer.DrawText(g, Text, _list._title, new Rectangle(WordsLeft, padY, words, h), theme.Foreground, Words);
                using (var line = new SolidBrush(theme.Border)) g.FillRectangle(line, 0, Height - 1, Width, 1);
            }
        }

        /// <summary>The list before the first run: three rows of the window's skeleton, a sign's block and a line's.</summary>
        private sealed class SkeletonRows : Control
        {
            private const int Rows = 3;
            private readonly FindingsList _list;

            internal SkeletonRows(FindingsList list)
            {
                _list = list;
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                         | ControlStyles.ResizeRedraw, true);
                Name = "Issues.skeleton";
                AccessibleRole = AccessibleRole.ProgressBar;
                AccessibleName = "Checking";
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                WindowTheme theme = _list._theme;
                int dpi = _list._dpi;
                e.Graphics.Clear(theme.Background);
                int padY = _list.Px(PadY), padX = _list.Px(PadX), sign = _list.Px(Sign);
                int row = padY * 2 + sign;
                int left = padX + sign + _list.Px(Gap);
                for (int i = 0; i < Rows; i++)
                {
                    int top = i * row + padY;
                    SkeletonBlock.Fill(e.Graphics, theme.Page.Skeleton, new Rectangle(padX, top, sign, sign), dpi);
                    int width = Math.Max(sign, (Width - left - padX) * (i == 1 ? 1 : 3) / (i == 1 ? 2 : 4));
                    SkeletonBlock.Fill(e.Graphics, theme.Page.Skeleton, new Rectangle(left, top, width, sign), dpi);
                }
            }
        }
    }

    /// <summary>The finding a list's row was chosen for (<see cref="FindingsList.Chosen"/>).</summary>
    public sealed class FindingEventArgs : EventArgs
    {
        internal FindingEventArgs(Finding finding)
        {
            Finding = finding;
        }

        /// <summary>The chosen row's finding.</summary>
        public Finding Finding { get; }
    }
}
