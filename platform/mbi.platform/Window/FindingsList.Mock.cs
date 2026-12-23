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
    // MOCK ONLY (#1438 stage 4, never merges): the options' looks the owner compares, and the parts the markers point at.
    public sealed partial class FindingsList
    {
        /// <summary>MOCK ONLY: holds the bars at full colour for a picture (#1438 round 6, review A optional 3).</summary>
        public void MockHoldPulse() => PulseClock = () => 0;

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
                parts.Add(Part(_state is SkeletonRows ? "The skeleton: Supabase's three bars" : "The empty state", _state, _state.ClientRectangle));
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
                DefaultCellStyle.WrapMode = DataGridViewTriState.True;
                DefaultCellStyle.Font = _list._text;
                DefaultCellStyle.Alignment = DataGridViewContentAlignment.TopLeft;
                DefaultCellStyle.Padding = new Padding(_list.Px(8), _list.Px(8), _list.Px(8), _list.Px(8));
                if (MockLook.TableRows)
                {
                    ColumnHeadersVisible = true;
                    EnableHeadersVisualStyles = false;
                    ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
                    ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
                    DataGridViewCellStyle head = ColumnHeadersDefaultCellStyle;
                    head.WrapMode = DataGridViewTriState.True;
                    head.Font = _list._text;
                    head.BackColor = theme.Background;
                    head.ForeColor = theme.MutedForeground;
                    head.SelectionBackColor = theme.Background;
                    head.SelectionForeColor = theme.MutedForeground;
                    head.Padding = DefaultCellStyle.Padding;
                    // The column that names a row keeps its words whole: as wide as its longest cell (round 2, A9).
                    DataGridViewTextBoxColumn rule = MockText("Rule", "Rule", 16);
                    rule.AutoSizeMode = DataGridViewAutoSizeColumnMode.AllCells;
                    Columns.Add(rule);
                    Columns.Add(MockText("Found", "What it found", 44));
                    Columns.Add(MockText("Stands", "If it stands", 22));
                    Columns.Add(MockText("Source", "Source", 18));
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
                        // The rule as the place line shows it (RebarXIssuesTab.RuleShown): none of the tables' own check ids, and
                        // none where the title begins with it; the place under the title, without the rule (round 3, A S9).
                        string rule = item.Finding.RuleId, place = item.Place;
                        bool shown = place != null && !string.IsNullOrEmpty(rule) && place.StartsWith(rule + " · ", StringComparison.Ordinal);
                        if (shown) place = place.Substring(rule.Length + 3);
                        row.Cells["Rule"].Value = (shown ? rule + "\n" : string.Empty) + WordOf(item.Finding.Severity);
                        row.Cells["Found"].Value = item.Finding.Title + (string.IsNullOrWhiteSpace(place) ? string.Empty : "\n" + place)
                                                   + (string.IsNullOrWhiteSpace(item.Finding.Detail) ? string.Empty : "\n" + item.Finding.Detail);
                        row.Cells["Stands"].Value = MockLook.Stands(item.Finding);
                        // The checks carry no source: the column stands empty, as the product would fill it (round 2, B10).
                        row.Cells["Source"].Value = null;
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
