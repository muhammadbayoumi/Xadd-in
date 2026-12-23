using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Windows.Forms.VisualStyles;
using mbi.platform.hosting;
using mbi.platform.validation;
using mbi.window.core;

namespace mbi.platform.window
{
    // MOCK ONLY (#1438 stage 4, never merges): the options' looks the owner compares, and the parts the markers point at.
    public sealed partial class FindingsList
    {
        /// <summary>
        /// MOCK ONLY: logs Q1 C's table once its state has settled: its columns' widths, all of them, and the list's own width,
        /// in device px (round 9). The grid sizes its columns to their cells as it lays them out, so a fill is too early.
        /// </summary>
        public void MockLogTable()
        {
            _grid.AutoResizeColumns(DataGridViewAutoSizeColumnsMode.AllCells);
            int all = _grid.Columns.Cast<DataGridViewColumn>().Sum(c => c.Width);
            MockLook.Log((FindForm()?.Text ?? "?") + ": Q1 C's table is " + all + " px wide in a " + _grid.ClientSize.Width + " px list; columns "
                         + string.Join(", ", _grid.Columns.Cast<DataGridViewColumn>().Select(c => c.Name + " " + c.Width)));
        }

        /// <summary>MOCK ONLY: holds the bars at full colour for a picture (#1438 round 6, review A optional 3).</summary>
        public void MockHoldPulse() => MockLook.PulseClock = () => 0;

        /// <summary>
        /// D8 B: the first row's sign with its tooltip open, where Windows shows one, under the pointer resting on the sign: the
        /// kind's word, a new line, then concept v26's phrase for it (<see cref="MockLook.Stands"/>), as the window words a
        /// tooltip (its name, a new line, then the rest: ActionButton's InactiveTip, PageArea.cs). MOCK: a capture holds no
        /// tooltip window of Windows', so the mock paints one in Windows' tooltip look on the form (round 8; the owner's note 6,
        /// IS-15/-20).
        /// </summary>
        public void MockShowSignTip()
        {
            Form form = FindForm();
            if (form == null || Grid.Items.Count == 0) return;
            FindingItem item = Grid.Items[0];
            Rectangle row = Grid.GetRowDisplayRectangle(0, false);
            var sign = new Rectangle(row.Left + Px(PadX), row.Top + Px(PadY), Px(Sign), Px(Sign));
            Point under = form.PointToClient(Grid.PointToScreen(new Point(sign.Left + sign.Width / 2, sign.Bottom + Px(8))));
            var tip = new MockTipView(WordOf(item.Finding.Severity) + "\n" + MockLook.Stands(item.Finding), Px(12), Px(8), Px(5));
            form.Controls.Add(tip);
            tip.Location = new Point(Math.Max(0, Math.Min(under.X, form.ClientSize.Width - tip.Width - Px(4))), under.Y);
            tip.BringToFront();
            MockLook.Log("D8 B's tooltip: " + tip.Text.Replace("\n", " / "));
        }

        /// <summary>
        /// MOCK ONLY: Q6's other looks while the checks run (#1438 round 9). B: Windows' progress bar in its marquee style, its
        /// height the control's own. C: Supabase's GenericSkeletonLoader, three bars of py-3 (24), space-y-2 (8), the second
        /// w-3/4 and the third w-1/2, in the Advisor panel's p-4 (16) (ShimmeringLoader/index.tsx@86c813ec:32-38;
        /// AdvisorPanelBody.tsx@86c813ec:68), in the pages' colour and pulse (Skeleton.Shade, Skeleton.FrameMs). This was the
        /// list's own loading look until round 8 (SkeletonRows).
        /// </summary>
        private sealed class MockLoading : Control
        {
            private const int Pad = 16;
            private const int Bar = 24;
            private const int Space = 8;
            private readonly FindingsList _list;
            private readonly Timer _timer;
            private readonly System.Diagnostics.Stopwatch _clock = new System.Diagnostics.Stopwatch();

            internal MockLoading(FindingsList list)
            {
                _list = list;
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                         | ControlStyles.ResizeRedraw, true);
                Name = "Issues.skeleton";
                TabStop = false;
                SetStyle(ControlStyles.Selectable, false);
                AccessibleRole = AccessibleRole.ProgressBar;
                AccessibleName = CheckingName;
                if (MockLook.Marquee)
                {
                    var marquee = new ProgressBar { Style = ProgressBarStyle.Marquee, MarqueeAnimationSpeed = 30, Name = "Issues.marquee" };
                    marquee.Height = list.Px(marquee.Height);
                    Controls.Add(marquee);
                }
                else if (list._animates != null && list._animates())
                {
                    _timer = new Timer { Interval = Skeleton.FrameMs };
                    _timer.Tick += (s, e) => Invalidate();
                    _clock.Start();
                    _timer.Start();
                }
            }

            protected override void OnLayout(LayoutEventArgs levent)
            {
                base.OnLayout(levent);
                int pad = _list.Px(Pad);
                foreach (Control marquee in Controls) marquee.Bounds = new Rectangle(pad, pad, Math.Max(0, Width - 2 * pad), marquee.Height);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                WindowTheme theme = _list._theme;
                e.Graphics.Clear(theme.Background);
                if (MockLook.Marquee) return;
                int pad = _list.Px(Pad), bar = _list.Px(Bar), space = _list.Px(Space);
                int full = Math.Max(0, Width - 2 * pad);
                int[] widths = { full, full * 3 / 4, full / 2 };
                Color fill = theme.Page.Skeleton;
                if (_timer != null) fill = Skeleton.Shade(fill, theme.Background, MockLook.PulseClock?.Invoke() ?? _clock.ElapsedMilliseconds);
                for (int i = 0; i < widths.Length; i++)
                    SkeletonBlock.Fill(e.Graphics, fill, new Rectangle(pad, pad + i * (bar + space), widths[i], bar), _list._dpi);
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing && _timer != null)
                {
                    _timer.Stop();
                    _timer.Dispose();
                }
                base.Dispose(disposing);
            }
        }

        // Windows' tooltip look (VisualStyleElement.ToolTip.Standard.Normal), in Segoe UI at 12 px, the size Windows gives a
        // tooltip's words at 100 % (9 pt).
        private sealed class MockTipView : Control
        {
            private readonly int _padX, _padY;

            internal MockTipView(string text, int fontPx, int padX, int padY)
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
                Font = new Font("Segoe UI", fontPx, FontStyle.Regular, GraphicsUnit.Pixel);
                Text = text;
                _padX = padX;
                _padY = padY;
                Size words = TextRenderer.MeasureText(text, Font, Size.Empty, TextFormatFlags.NoPrefix);
                Size = new Size(words.Width + 2 * padX, words.Height + 2 * padY);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Color ink = SystemColors.InfoText;
                if (VisualStyleRenderer.IsSupported && VisualStyleRenderer.IsElementDefined(VisualStyleElement.ToolTip.Standard.Normal))
                {
                    var look = new VisualStyleRenderer(VisualStyleElement.ToolTip.Standard.Normal);
                    look.DrawBackground(e.Graphics, ClientRectangle);
                    Color drawn = look.GetColor(ColorProperty.TextColor);
                    if (!drawn.IsEmpty && drawn.A != 0) ink = drawn;
                }
                else
                {
                    e.Graphics.Clear(SystemColors.Info);
                    ControlPaint.DrawBorder(e.Graphics, ClientRectangle, SystemColors.InfoText, ButtonBorderStyle.Solid);
                }
                TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(_padX, _padY, Width - 2 * _padX, Height - 2 * _padY), ink,
                                      TextFormatFlags.NoPrefix);
            }
        }

        private const TextFormatFlags Cut = TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix
                                            | TextFormatFlags.Left | TextFormatFlags.Top;

        private Control _mockDetail;

        /// <summary>MOCK ONLY: the parts the gallery's numbered markers point at, each with its control and its area there.</summary>
        public IEnumerable<Tuple<string, Control, Func<Rectangle>>> MockParts()
        {
            var parts = new List<Tuple<string, Control, Func<Rectangle>>>();
            List<FindingItem> items = _grid.Items.ToList();
            if (_mockDetail != null) return parts;
            if (_grid.Visible && items.Count > 0 && !MockLook.TableRows && !MockLook.Native)
            {
                parts.AddRange(RowParts(items[0], _grid.GetRowDisplayRectangle(0, false), true));
                int detailed = items.FindIndex(i => !string.IsNullOrWhiteSpace(i.Finding.Detail));
                if (detailed > 0 && !MockLook.Truncate)
                    parts.AddRange(RowParts(items[detailed], _grid.GetRowDisplayRectangle(detailed, false), false));
                int info = items.FindIndex(i => i.Finding.Severity == Severity.Info);
                Rectangle infoRow = info < 0 ? Rectangle.Empty : _grid.GetRowDisplayRectangle(info, false);
                if (!infoRow.IsEmpty)
                    parts.Add(Part("An Info row (" + items[info].Finding.RuleId + "), after the errors and the warnings", _grid, infoRow));
            }
            if (_failed != null)
            {
                parts.Add(Part("The failed banner: what did not finish, and what is listed under it", _failed, _failed.ClientRectangle));
                Button again = _failed.Controls.OfType<Button>().FirstOrDefault();
                if (again != null) parts.Add(Part("Check again: the checks run once more", again, again.ClientRectangle));
            }
            if (_note != null) parts.Add(Part("The note a press left: why it could not go, with its close", _note, _note.ClientRectangle));
            if (_state != null)
                parts.Add(Part(_state is Skeleton ? "The skeleton: the pages' own six bars"
                    : _state is MockLoading ? (MockLook.Marquee ? "Windows' progress bar" : "The Advisor panel's three bars")
                    : "The empty state", _state, _state.ClientRectangle));
            return parts;
        }

        private static Tuple<string, Control, Func<Rectangle>> Part(string name, Control control, Rectangle area) =>
            Tuple.Create(name, control, (Func<Rectangle>)(() => area));

        // Where PaintRow (or MockPaintCut) draws each part of a row, in the grid's client coordinates.
        private IEnumerable<Tuple<string, Control, Func<Rectangle>>> RowParts(FindingItem item, Rectangle bounds, bool all)
        {
            var parts = new List<Tuple<string, Control, Func<Rectangle>>>();
            if (bounds.IsEmpty) return parts;
            int padY = Px(PadY), padX = Px(PadX), sign = Px(Sign);
            int left = bounds.Left + WordsLeft, words = WordsWidth(bounds.Width, item.CanGoTo);
            string kind = "The " + WordOf(item.Finding.Severity) + " sign";
            if (MockLook.Truncate)
            {
                int text = _text.Height + (item.Place == null ? 0 : Px(LineGap) + _text.Height);
                int inner = bounds.Height - 1 - 2 * padY, textTop = bounds.Top + padY + (inner - text) / 2;
                parts.Add(Part(kind + ", centred on the words", _grid, new Rectangle(bounds.Left + padX, bounds.Top + padY + (inner - sign) / 2, sign, sign)));
                parts.Add(Part("The title, cut to one line", _grid, new Rectangle(left, textTop, words, _text.Height)));
                if (item.Place != null)
                    parts.Add(Part("The place line, cut to one line", _grid, new Rectangle(left, textTop + _text.Height + Px(LineGap), words, _text.Height)));
            }
            else
            {
                int titleHeight = Measure(item.Finding.Title, _text, words);
                int firstLine = Math.Min(titleHeight, _text.Height), box = LineBox(titleHeight);
                int top = bounds.Top + padY, titleTop = top + (box - firstLine) / 2;
                if (all)
                {
                    parts.Add(Part(kind + ", on the title's first line", _grid, new Rectangle(bounds.Left + padX, top + (box - sign) / 2, sign, sign)));
                    parts.Add(Part("The title, in full", _grid, new Rectangle(left, titleTop, words, titleHeight)));
                }
                int y = Math.Max(top + box, titleTop + titleHeight);
                bool hasDetail = !string.IsNullOrWhiteSpace(item.Finding.Detail);
                for (int i = 0; i < item.Lines.Count; i++)
                {
                    int h = Measure(item.Lines[i], _text, words);
                    y += Px(LineGap);
                    if (hasDetail && i == 0) parts.Add(Part("The detail, muted", _grid, new Rectangle(left, y, words, h)));
                    else if (all) parts.Add(Part("The place line, muted: the page, the table, the row, the column", _grid, new Rectangle(left, y, words, h)));
                    y += h;
                }
            }
            if (all)
            {
                if (item.CanGoTo)
                    parts.Add(Part("The chevron: the row goes to its cell", _grid,
                                   new Rectangle(bounds.Right - padX - sign, bounds.Top + (bounds.Height - 1 - sign) / 2, sign, sign)));
                parts.Add(Part("The line under the row", _grid, new Rectangle(bounds.Left, bounds.Bottom - 1, bounds.Width, 1)));
            }
            return parts;
        }

        // Q1 B: Supabase's row, the title and the place line cut to one line each, the sign centred on them (items-center).
        private int MockCutHeight(FindingItem item, int width)
        {
            int text = _text.Height + (item.Place == null ? 0 : Px(LineGap) + _text.Height);
            return Px(PadY) + Math.Max(Px(Sign), text) + Px(PadY) + 1;
        }

        private void MockPaintCut(Graphics g, Rectangle bounds, FindingItem item, bool hot, bool focused)
        {
            WindowTheme theme = _theme;
            using (var fill = new SolidBrush(hot ? theme.Hover : theme.Background)) g.FillRectangle(fill, bounds);
            int padY = Px(PadY), padX = Px(PadX), sign = Px(Sign);
            int left = bounds.Left + WordsLeft, words = WordsWidth(bounds.Width, item.CanGoTo);
            int text = _text.Height + (item.Place == null ? 0 : Px(LineGap) + _text.Height);
            int inner = bounds.Height - 1 - 2 * padY, textTop = bounds.Top + padY + (inner - text) / 2;
            BannerKind kind = KindOf(item.Finding.Severity);
            // Supabase's Badge on a critical row, before the chevron, gap-2 (AdvisorPanelBody.tsx@86c813ec:142-148; "Critical"
            // in the destructive variant, AdvisorPanel.utils.ts@86c813ec:165-176): here an Error row, in the product's word.
            if (item.Finding.Severity == Severity.Error)
            {
                string label = WordOf(item.Finding.Severity);
                Size size = TextRenderer.MeasureText(label, _text, Size.Empty, TextFormatFlags.NoPadding);
                int right = bounds.Right - padX - (item.CanGoTo ? sign + Px(ChevronGap) : 0);
                var badge = new Rectangle(right - size.Width - Px(16), bounds.Top + (bounds.Height - 1 - size.Height - Px(4)) / 2, size.Width + Px(16), size.Height + Px(4));
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using (var badgeFill = new SolidBrush(theme.Page.Fill(kind)))
                using (System.Drawing.Drawing2D.GraphicsPath path = SkeletonBlock.Rounded(badge, badge.Height / 2)) g.FillPath(badgeFill, path);
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.None;
                TextRenderer.DrawText(g, label, _text, badge, theme.Page.Text(kind),
                                      TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
                words = Math.Max(0, badge.Left - Px(8) - left);
            }
            g.DrawImage(Icon(BannerBar.IconOf(kind), Ink(theme.Page.Icon(kind), hot, 3.0)), bounds.Left + padX, bounds.Top + padY + (inner - sign) / 2, sign, sign);
            TextRenderer.DrawText(g, item.Finding.Title, _text, new Rectangle(left, textTop, words, _text.Height), hot ? theme.HoverForeground : theme.Foreground, Cut);
            if (item.Place != null)
                TextRenderer.DrawText(g, item.Place, _text, new Rectangle(left, textTop + _text.Height + Px(LineGap), words, _text.Height), Ink(theme.MutedForeground, hot, 4.5), Cut);
            if (item.CanGoTo)
                g.DrawImage(Icon("chevron-right", Ink(theme.InactiveForeground, hot, 3.0)), bounds.Right - padX - sign, bounds.Top + (bounds.Height - 1 - sign) / 2, sign, sign);
            using (var line = new SolidBrush(theme.Border)) g.FillRectangle(line, bounds.Left, bounds.Bottom - 1, bounds.Width, 1);
            if (focused)
                using (var pen = new Pen(theme.Focus, Math.Max(1, Px(2))) { Alignment = System.Drawing.Drawing2D.PenAlignment.Inset })
                    g.DrawRectangle(pen, bounds.Left, bounds.Top, bounds.Width, bounds.Height - 1);
        }

        // Q1 B: the first row's detail open in place of the list, as Supabase's panel shows a chosen item.
        private void MockDetail()
        {
            if (_mockDetail != null)
            {
                Controls.Remove(_mockDetail);
                _mockDetail.Dispose();
                _mockDetail = null;
            }
            if (!MockLook.Detail || _grid.Items.Count == 0) return;
            // The first row with a Detail, so the view shows what B's cut rows hide (round 2, B10: K-04 in the long tables).
            FindingItem open = _grid.Items.FirstOrDefault(i => !string.IsNullOrWhiteSpace(i.Finding.Detail)) ?? _grid.Items[0];
            _mockDetail = new MockDetailView(this, open) { Name = "Issues.detail" };
            Controls.Add(_mockDetail);
            _mockDetail.BringToFront();
        }

        /// <summary>
        /// MOCK ONLY: Supabase's detail of a chosen item. Its header (AdvisorPanelHeader.tsx@86c813ec:26-67): border-b px-4 py-3
        /// gap-3, the back button (ChevronLeft 16 in 28 × 28), the title and the line under it, the kind's badge, the close.
        /// Its body (AdvisorDetail.tsx@86c813ec:23-29): px-6 py-6, the finding's words, and the press that goes to the cell.
        /// </summary>
        private sealed class MockDetailView : ScrollableControl
        {
            private readonly FindingsList _list;
            private readonly FindingItem _item;
            private readonly Button _go;

            internal MockDetailView(FindingsList list, FindingItem item)
            {
                _list = list;
                _item = item;
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                _go = new Button { Text = "Go to cell", FlatStyle = FlatStyle.System, AutoSize = true, Font = list._heading, UseVisualStyleBackColor = true };
                Controls.Add(_go);
                // The detail scrolls where it is taller than the pane, so Description and Resolve stay reachable (round 3, A S8).
                // Set once Go to cell is there: AutoScroll lays the view out, and the layout places the button (round 4, A S2).
                AutoScroll = true;
            }

            private int Px(int v) => _list.Px(v);

            // The header as AdvisorPanelHeader.tsx@86c813ec:30-50 draws it: back, then the title (heading-default) and the line
            // under it (text-xs, foreground-light), both wrapped, never cut; the kind's badge and the close at its end.
            private int HeaderWords(out int titleHeight, out int placeHeight, out int left, out int right, out Rectangle badge)
            {
                int button = Px(28);
                string label = WordOf(_item.Finding.Severity);
                Size words = TextRenderer.MeasureText(label, _list._text, Size.Empty, TextFormatFlags.NoPadding);
                left = Px(16) + button + Px(8);
                int badgeWidth = words.Width + Px(20);
                right = ClientSize.Width - Px(16) - button - Px(8) - badgeWidth - Px(8);
                int span = Math.Max(1, right - left);
                titleHeight = _list.Measure(_item.Finding.Title, _list._heading, span);
                placeHeight = _item.Place == null ? 0 : _list.Measure(_item.Place, _list._text, span);
                int head = Px(12) * 2 + Math.Max(Px(28), titleHeight + placeHeight) + 1;
                int mid = (head - 1) / 2;
                badge = new Rectangle(right + Px(8), mid - (words.Height + Px(4)) / 2, badgeWidth, words.Height + Px(4));
                return head;
            }

            protected override void OnLayout(LayoutEventArgs e)
            {
                base.OnLayout(e);
                int resolve = Body(null);
                int end = resolve + _go.Height + Px(24);
                if (AutoScrollMinSize.Height != end) AutoScrollMinSize = new Size(0, end);
                _go.Location = new Point(Px(24) + AutoScrollPosition.X, resolve + AutoScrollPosition.Y);
            }

            // LintDetail.tsx@86c813ec:54-82: Entity (a chip), Issue, Description, Resolve; each heading text-sm mb-2, each part
            // mb-6. Here the place is the entity, the core's title the issue, the detail the description, and Go to cell
            // resolves. Draws where a graphics is given; returns where Resolve's buttons go.
            private int Body(Graphics g)
            {
                WindowTheme theme = _list._theme;
                int th, ph, left, right;
                Rectangle badge;
                int y = HeaderWords(out th, out ph, out left, out right, out badge) + Px(24);
                int x = Px(24), width = Math.Max(0, ClientSize.Width - Px(48));
                Func<string, int> heading = words =>
                {
                    if (g != null) TextRenderer.DrawText(g, words, _list._heading, new Point(x, y), theme.Foreground, TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
                    return _list._heading.Height + Px(8);
                };
                // LintDetail's Entity is the entity alone: the place without the rule's code before it.
                string entity = _item.Place;
                string rule = _item.Finding.RuleId;
                if (entity != null && !string.IsNullOrEmpty(rule) && entity.StartsWith(rule + " · ", StringComparison.Ordinal))
                    entity = entity.Substring(rule.Length + 3);
                if (entity != null)
                {
                    y += heading("Entity");
                    int chipWords = _list.Measure(entity, _list._text, Math.Max(1, width - Px(16) - 2));
                    Size one = TextRenderer.MeasureText(entity, _list._text, Size.Empty, TextFormatFlags.NoPadding);
                    int chipWidth = Math.Min(width, one.Width + Px(16) + 2);
                    var chip = new Rectangle(x, y, chipWidth, chipWords + Px(4) + 2);
                    if (g != null)
                    {
                        using (System.Drawing.Drawing2D.GraphicsPath path = SkeletonBlock.Rounded(chip, Px(8)))
                        using (var fill = new SolidBrush(theme.Hover))
                        using (var edge = new Pen(theme.Border))
                        {
                            g.FillPath(fill, path);
                            g.DrawPath(edge, path);
                        }
                        TextRenderer.DrawText(g, entity, _list._text, new Rectangle(x + Px(8) + 1, y + Px(2) + 1, chipWidth - Px(16) - 2, chipWords), theme.Foreground, Words);
                    }
                    y += chip.Height + Px(24);
                }
                y += heading("Issue");
                int issue = _list.Measure(_item.Finding.Title, _list._heading, width);
                if (g != null) TextRenderer.DrawText(g, _item.Finding.Title, _list._heading, new Rectangle(x, y, width, issue), theme.MutedForeground, Words);
                y += issue + Px(24);
                if (!string.IsNullOrWhiteSpace(_item.Finding.Detail))
                {
                    y += heading("Description");
                    int d = _list.Measure(_item.Finding.Detail, _list._heading, width);
                    if (g != null) TextRenderer.DrawText(g, _item.Finding.Detail, _list._heading, new Rectangle(x, y, width, d), theme.MutedForeground, Words);
                    y += d + Px(24);
                }
                y += heading("Resolve");
                return y;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                WindowTheme theme = _list._theme;
                Graphics g = e.Graphics;
                g.Clear(theme.Background);
                g.TranslateTransform(AutoScrollPosition.X, AutoScrollPosition.Y);
                int th, ph, left, right;
                Rectangle badge;
                int head = HeaderWords(out th, out ph, out left, out right, out badge), button = Px(28), icon = Px(16);
                int mid = (head - 1) / 2;
                g.DrawImage(_list.Icon("chevron-left", theme.Foreground), Px(16) + (button - icon) / 2, mid - icon / 2, icon, icon);
                g.DrawImage(_list.Icon("x", theme.Foreground), ClientSize.Width - Px(16) - button + (button - icon) / 2, mid - icon / 2, icon, icon);
                BannerKind kind = KindOf(_item.Finding.Severity);
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using (var fill = new SolidBrush(theme.Page.Fill(kind)))
                using (System.Drawing.Drawing2D.GraphicsPath path = SkeletonBlock.Rounded(badge, badge.Height / 2)) g.FillPath(fill, path);
                TextRenderer.DrawText(g, WordOf(_item.Finding.Severity), _list._text, badge, theme.Page.Text(kind),
                                      TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
                int top = mid - (th + ph) / 2, span = Math.Max(0, right - left);
                TextRenderer.DrawText(g, _item.Finding.Title, _list._heading, new Rectangle(left, top, span, th), theme.Foreground, Words);
                if (_item.Place != null)
                    TextRenderer.DrawText(g, _item.Place, _list._text, new Rectangle(left, top + th, span, ph), theme.MutedForeground, Words);
                using (var line = new SolidBrush(theme.Border)) g.FillRectangle(line, 0, head - 1, ClientSize.Width, 1);
                Body(g);
            }
        }

        internal sealed partial class FindingsGrid
        {
            // Q1 C's table and the grid's own drawing: native columns the grid draws itself, one colour a cell.
            private void MockColumns()
            {
                if (!MockLook.TableRows && !MockLook.Native) return;
                WindowTheme theme = _list._theme;
                Columns.Clear();
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
                AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
                // v26's cells never wrap (th,td{white-space:nowrap}, v26.html:73), and its pane scrolls (.pbody{overflow:auto},
                // :57): Q1 C's table keeps each cell on its lines and scrolls sideways (round 8, review A should 3).
                DefaultCellStyle.WrapMode = MockLook.TableRows ? DataGridViewTriState.False : DataGridViewTriState.True;
                ScrollBars = MockLook.TableRows ? ScrollBars.Both : ScrollBars.Vertical;
                DefaultCellStyle.Font = _list._text;
                DefaultCellStyle.Alignment = DataGridViewContentAlignment.TopLeft;
                DefaultCellStyle.Padding = new Padding(_list.Px(8), _list.Px(8), _list.Px(8), _list.Px(8));
                if (MockLook.TableRows)
                {
                    // Concept v26's table (.ct, v26.html:140-141): 12 px cells padded 5 by 6 with a line under each, the
                    // headers in weight 600 and --fg2, the rule's id in bold over its kind in small --fg3, the finding over its
                    // small --fg3 line, and a Go to button last (v26.html:292-293, 695). Round 8, from the UI lane's read
                    // (#1599 -7975100398: "Redraw it as v26's table, or stop calling it that").
                    var cell = new Padding(_list.Px(6), _list.Px(5), _list.Px(6), _list.Px(5));
                    DefaultCellStyle.Padding = cell;
                    ColumnHeadersVisible = true;
                    EnableHeadersVisualStyles = false;
                    ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
                    AdvancedColumnHeadersBorderStyle.All = DataGridViewAdvancedCellBorderStyle.None;
                    AdvancedColumnHeadersBorderStyle.Bottom = DataGridViewAdvancedCellBorderStyle.Single;
                    DataGridViewCellStyle head = ColumnHeadersDefaultCellStyle;
                    head.WrapMode = DataGridViewTriState.False;
                    // v26's headers: weight 600 (.ct th, v26.html:141), Segoe UI Semibold as the profile draws 600 (D9), on
                    // v26's band (th{background:var(--side)}, :74). --side (#f3f1ea) has no role in the window: the nearest is
                    // muted over the background, the skeleton's colour (#1644's G3). v26's --fg2 (#5e5d59 in Clay light) has no
                    // role either: the nearest is MutedForeground, #3d3d3a (G1).
                    head.Font = MockSemibold;
                    head.BackColor = theme.Page.Skeleton;
                    head.ForeColor = theme.MutedForeground;
                    head.SelectionBackColor = theme.Page.Skeleton;
                    head.SelectionForeColor = theme.MutedForeground;
                    head.Padding = cell;
                    // The column that names a row keeps its words whole: as wide as its longest cell (round 2, A9).
                    DataGridViewTextBoxColumn rule = MockText("Rule", "Rule", 16);
                    rule.AutoSizeMode = DataGridViewAutoSizeColumnMode.AllCells;
                    rule.CellTemplate = new MockTwoPartCell();
                    Columns.Add(rule);
                    DataGridViewTextBoxColumn found = MockText("Found", "What it found · what the rule checks", 44);
                    found.CellTemplate = new MockTwoPartCell();
                    Columns.Add(found);
                    Columns.Add(MockText("Stands", "If it stands", 22));
                    Columns.Add(MockText("Source", "Source", 18));
                    // Each column as wide as its widest cell, as v26's table lays itself out with no cell wrapped.
                    foreach (DataGridViewColumn column in Columns) column.AutoSizeMode = DataGridViewAutoSizeColumnMode.AllCells;
                    // The button's look is the shell's shared button, which Windows draws (ActionButton, FlatStyle.System;
                    // ruling 1, #1289 -7970104138); its place and words are v26's. The column is as wide as its widest button.
                    DataGridViewTextBoxColumn button = MockText("Go", string.Empty, 10);
                    button.AutoSizeMode = DataGridViewAutoSizeColumnMode.AllCells;
                    button.CellTemplate = new MockButtonCell();
                    Columns.Add(button);
                    CellPainting -= MockTableCells;
                    CellPainting += MockTableCells;
                    return;
                }
                // The grid's own selection, in the pack's colours where the grid takes them (DefaultCellStyle.Selection*): the
                // words take the hover foreground, HighlightText over Highlight in a contrast theme (round 2, A3). The sign and
                // the chevron are handed over per row (MockSelectedMarks).
                DefaultCellStyle.SelectionBackColor = theme.Hover;
                DefaultCellStyle.SelectionForeColor = theme.HoverForeground;
                // Row 4's spacing, as A draws it: 12 above and below, 16 at the row's ends, 12 between the parts (round 3, A S7 b).
                int padX = _list.Px(PadX), padY = _list.Px(PadY), gap = _list.Px(Gap);
                var sign = new DataGridViewImageColumn { Name = "Sign", ImageLayout = DataGridViewImageCellLayout.Normal, Width = _list.Px(PadX + Sign + Gap),
                                                         AutoSizeMode = DataGridViewAutoSizeColumnMode.None, SortMode = DataGridViewColumnSortMode.NotSortable };
                sign.DefaultCellStyle.Alignment = DataGridViewContentAlignment.TopLeft;
                sign.DefaultCellStyle.Padding = new Padding(padX, padY, gap, padY);
                sign.DefaultCellStyle.NullValue = null;
                Columns.Add(sign);
                DataGridViewTextBoxColumn words = MockText("Words", "Issue", 100);
                words.DefaultCellStyle.Padding = new Padding(0, padY, 0, padY);
                Columns.Add(words);
                var go = new DataGridViewImageColumn { Name = "Go", ImageLayout = DataGridViewImageCellLayout.Normal, Width = _list.Px(Gap + Sign + PadX),
                                                       AutoSizeMode = DataGridViewAutoSizeColumnMode.None, SortMode = DataGridViewColumnSortMode.NotSortable };
                go.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
                go.DefaultCellStyle.Padding = new Padding(gap, 0, padX, 0);
                go.DefaultCellStyle.NullValue = null;
                Columns.Add(go);
                CellFormatting -= MockSelectedMarks;
                CellFormatting += MockSelectedMarks;
            }

            private Font _mockBold, _mockSmall;

            // v26's bold rule id (.ct b) and its small words (.ct small), which the checklist measures at 10 px (FR-T16).
            private Font MockBold => _mockBold ?? (_mockBold = new Font(_list._text, FontStyle.Bold));

            private Font _mockSemibold;

            // v26's headers' weight 600, as the profile draws it (D9): Segoe UI Semibold.
            private Font MockSemibold => _mockSemibold ?? (_mockSemibold = new Font(mbi.platform.drawing.SceneRenderer.LabelTypeface + " Semibold",
                                                                                  _list._text.Size, FontStyle.Regular, _list._text.Unit));

            private Font MockSmall => _mockSmall ?? (_mockSmall = new Font(_list._text.FontFamily, _list._text.Size * 10f / 12f,
                                                                           _list._text.Style, _list._text.Unit));

            // Q1 C's two-part cells, as v26 draws them: the rule's id in bold over its kind in small --fg3, and the finding over
            // its Detail in small --fg3, where v26 puts the rule's own words, which the checks don't carry (IS-18, #1289).
            private void MockTableCells(object sender, DataGridViewCellPaintingEventArgs e)
            {
                if (!MockLook.TableRows || e.RowIndex < 0 || e.RowIndex >= _items.Count || e.ColumnIndex < 0) return;
                string column = Columns[e.ColumnIndex].Name;
                // v26 draws no line under the last row (tbody tr:last-child td{border-bottom:0}, v26.html:73; round 8, review A
                // should 3), as the list's own rows don't (FR-B19).
                DataGridViewPaintParts border = e.RowIndex == _items.Count - 1 ? DataGridViewPaintParts.None : DataGridViewPaintParts.Border;
                // The cell's background leaves its border's pixel to the border: with no border, that pixel is filled too, or
                // the grid's buffer shows through it in black (round 9's first capture).
                if (border == DataGridViewPaintParts.None)
                    using (var back = new SolidBrush(e.CellStyle.BackColor)) e.Graphics.FillRectangle(back, e.CellBounds);
                if (column != "Rule" && column != "Found" && column != "Go")
                {
                    e.Paint(e.ClipBounds, (DataGridViewPaintParts.All & ~DataGridViewPaintParts.Border) | border);
                    e.Handled = true;
                    return;
                }
                WindowTheme theme = _list._theme;
                FindingItem item = _items[e.RowIndex];
                e.Paint(e.ClipBounds, DataGridViewPaintParts.Background | border);
                Padding pad = e.CellStyle.Padding;
                if (column == "Go")
                {
                    // v26's small button (.btn.sm, v26.html:42): 26 px high, 8 px at its ends, at the cell's top.
                    string words = MockGoTo(item);
                    if (words != null)
                        ButtonRenderer.DrawButton(e.Graphics, new Rectangle(e.CellBounds.Location + new Size(pad.Left, pad.Top), MockButtonSize(e.Graphics, words)),
                                                  words, _list._text, false, PushButtonState.Normal);
                    e.Handled = true;
                    return;
                }
                var box = new Rectangle(e.CellBounds.Left + pad.Left, e.CellBounds.Top + pad.Top,
                                        Math.Max(0, e.CellBounds.Width - pad.Horizontal), Math.Max(0, e.CellBounds.Height - pad.Vertical));
                string top, under;
                Font first;
                MockParts(column, item, out top, out under, out first);
                int h = string.IsNullOrEmpty(top) ? 0 : MockHeight(e.Graphics, top, first, box.Width);
                if (h > 0) TextRenderer.DrawText(e.Graphics, top, first, new Rectangle(box.Left, box.Top, box.Width, h), theme.Foreground, MockFlags);
                if (!string.IsNullOrWhiteSpace(under))
                    TextRenderer.DrawText(e.Graphics, under, MockSmall, new Rectangle(box.Left, box.Top + h, box.Width, Math.Max(0, box.Height - h)),
                                          theme.InactiveForeground, MockFlags);
                e.Handled = true;
            }

            private const TextFormatFlags MockFlags = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl;

            // A two-part cell's parts: the rule's id in bold over its kind, or the finding, after its mark, over its Detail.
            private void MockParts(string column, FindingItem item, out string top, out string under, out Font first)
            {
                bool rule = column == "Rule";
                top = rule ? MockRuleId(item) : MockMark(item) + item.Finding.Title;
                under = rule ? WordOf(item.Finding.Severity) : item.Finding.Detail;
                first = rule ? MockBold : _list._text;
            }

            private static int MockHeight(IDeviceContext g, string words, Font font, int width) =>
                TextRenderer.MeasureText(g, words, font, new Size(Math.Max(1, width), 100000), MockFlags).Height;

            private Size MockButtonSize(IDeviceContext g, string words)
            {
                Size size = TextRenderer.MeasureText(g, words, _list._text, Size.Empty, TextFormatFlags.NoPrefix);
                return new Size(size.Width + 2 * _list.Px(8), Math.Max(_list.Px(26), size.Height + _list.Px(4)));
            }

            // Q1 C's two-part cells measure as MockTableCells draws them, the second part in the small font, so the grid sizes
            // each row to what it shows (round 8).
            private sealed class MockTwoPartCell : DataGridViewTextBoxCell
            {
                protected override Size GetPreferredSize(Graphics graphics, DataGridViewCellStyle cellStyle, int rowIndex, Size constraintSize)
                {
                    var grid = DataGridView as FindingsGrid;
                    if (grid == null || rowIndex < 0 || rowIndex >= grid._items.Count)
                        return base.GetPreferredSize(graphics, cellStyle, rowIndex, constraintSize);
                    string top, under;
                    Font first;
                    grid.MockParts(OwningColumn.Name, grid._items[rowIndex], out top, out under, out first);
                    Padding pad = cellStyle.Padding;
                    int width = constraintSize.Width > 0 ? constraintSize.Width - pad.Horizontal : 100000;
                    Size a = string.IsNullOrEmpty(top) ? Size.Empty : TextRenderer.MeasureText(graphics, top, first, new Size(Math.Max(1, width), 100000), MockFlags);
                    Size b = string.IsNullOrWhiteSpace(under) ? Size.Empty
                        : TextRenderer.MeasureText(graphics, under, grid.MockSmall, new Size(Math.Max(1, width), 100000), MockFlags);
                    return new Size(Math.Max(a.Width, b.Width) + pad.Horizontal, a.Height + b.Height + pad.Vertical);
                }
            }

            // Q1 C's button cell measures as its button: v26's small button and the cell's padding around it.
            private sealed class MockButtonCell : DataGridViewTextBoxCell
            {
                protected override Size GetPreferredSize(Graphics graphics, DataGridViewCellStyle cellStyle, int rowIndex, Size constraintSize)
                {
                    var grid = DataGridView as FindingsGrid;
                    string words = grid == null || rowIndex < 0 || rowIndex >= grid._items.Count ? null : MockGoTo(grid._items[rowIndex]);
                    if (words == null) return new Size(cellStyle.Padding.Horizontal, cellStyle.Padding.Vertical);
                    Size button = grid.MockButtonSize(graphics, words);
                    return new Size(button.Width + cellStyle.Padding.Horizontal, button.Height + cellStyle.Padding.Vertical);
                }
            }

            // The rule's id as v26's Rule column shows it: a module's rule ("Z-02"), and none for the tables' own checks, which
            // v26 doesn't list.
            private static string MockRuleId(FindingItem item)
            {
                string rule = item.Finding.RuleId;
                return !string.IsNullOrEmpty(rule) && System.Text.RegularExpressions.Regex.IsMatch(rule, "^[A-Z]+-[0-9]+$") ? rule : string.Empty;
            }

            // v26's finding begins with the pile type's mark ("${P[k.p].mark} · ${k.msg}", v26.html:695): here the row's key,
            // as a person reads it, where the finding names a row.
            private static string MockMark(FindingItem item)
            {
                string tableId, key, header;
                if (item.Finding.Subjects.Count == 0 || !TableEntities.TryRead(item.Finding.Subjects[0], out tableId, out key, out header)
                    || string.IsNullOrWhiteSpace(key)) return string.Empty;
                return mbi.platform.editing.TableReading.DisplayKey(key) + " · ";
            }

            // v26's button names where it goes ("Go to spiral zones", v26.html:292-293): here the place's page, in its words.
            private static string MockGoTo(FindingItem item)
            {
                if (!item.CanGoTo || string.IsNullOrWhiteSpace(item.Place)) return null;
                string[] parts = item.Place.Split(new[] { " · " }, StringSplitOptions.None);
                string page = parts.Length > 1 && parts[0] == item.Finding.RuleId ? parts[1] : parts[0];
                return "Go to " + page.ToLowerInvariant();
            }

            // Q5 B: the grid asks for each cell's value as it paints it, so the selected row's sign and chevron are handed over as
            // A's Ink draws them: their own colour where it keeps 3:1 on the selection, else the hover foreground, and the hover
            // foreground in a contrast theme; no drawing of ours (round 3, A S7 a; round 4, A optional 2).
            private void MockSelectedMarks(object sender, DataGridViewCellFormattingEventArgs e)
            {
                if (!MockLook.Native || e.RowIndex < 0 || e.RowIndex >= _items.Count || e.ColumnIndex < 0) return;
                string column = Columns[e.ColumnIndex].Name;
                if (column != "Sign" && column != "Go") return;
                WindowTheme theme = _list._theme;
                FindingItem item = _items[e.RowIndex];
                bool selected = Rows[e.RowIndex].Selected;
                if (column == "Sign")
                {
                    BannerKind kind = KindOf(item.Finding.Severity);
                    e.Value = _list.Icon(BannerBar.IconOf(kind), _list.Ink(theme.Page.Icon(kind), selected, 3.0));
                }
                else
                    e.Value = item.CanGoTo ? _list.Icon("chevron-right", _list.Ink(theme.InactiveForeground, selected, 3.0)) : null;
                e.FormattingApplied = true;
            }

            private static DataGridViewTextBoxColumn MockText(string name, string header, int weight) => new DataGridViewTextBoxColumn
            {
                Name = name,
                HeaderText = header,
                FillWeight = weight,
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                SortMode = DataGridViewColumnSortMode.NotSortable,
                ReadOnly = true,
            };

            // The native looks' values: the grid draws them and sizes each row to them.
            // MOCK: the table and native looks fill their cells and the grid sizes their rows (AllCells): each set makes every
            // row again and measures none, as before round 5.
            private bool MockRows(IReadOnlyList<FindingItem> after)
            {
                if (!MockLook.TableRows && !MockLook.Native) return false;
                _items = after;
                Rows.Clear();
                // Their cells hold values and the grid sizes their rows itself: not in virtual mode (round 6).
                VirtualMode = false;
                MockLook.LastFillPath = "filled every cell, and the grid sized each row itself";
                if (after.Count > 0) Rows.Add(after.Count);
                MockFill();
                return true;
            }

            private bool MockFill()
            {
                if (!MockLook.TableRows && !MockLook.Native) return false;
                WindowTheme theme = _list._theme;
                for (int i = 0; i < _items.Count; i++)
                {
                    FindingItem item = _items[i];
                    DataGridViewRow row = Rows[i];
                    if (MockLook.TableRows)
                    {
                        // The cells' values size the rows (AllCells); MockTableCells draws the Rule and Found cells as v26 does.
                        string rule = MockRuleId(item);
                        row.Cells["Rule"].Value = (rule.Length > 0 ? rule + "\n" : string.Empty) + WordOf(item.Finding.Severity);
                        row.Cells["Found"].Value = MockMark(item) + item.Finding.Title
                                                   + (string.IsNullOrWhiteSpace(item.Finding.Detail) ? string.Empty : "\n" + item.Finding.Detail);
                        row.Cells["Stands"].Value = MockLook.Stands(item.Finding);
                        // v26's source for the rule (MockLook.SourceOf); none for a rule v26 does not hold, or the tables' own
                        // checks (round 8, review B should 5).
                        row.Cells["Source"].Value = MockLook.SourceOf(item.Finding.RuleId);
                        row.Cells["Go"].Value = MockGoTo(item);
                    }
                    else
                    {
                        BannerKind kind = KindOf(item.Finding.Severity);
                        row.Cells["Sign"].Value = _list.Icon(BannerBar.IconOf(kind), theme.Page.Icon(kind));
                        row.Cells["Words"].Value = string.Join("\n", new[] { item.Finding.Title }.Concat(item.Lines));
                        row.Cells["Go"].Value = item.CanGoTo ? _list.Icon("chevron-right", theme.InactiveForeground) : null;
                    }
                }
                AutoResizeRows(DataGridViewAutoSizeRowsMode.AllCells);
                return true;
            }
        }
    }
}
