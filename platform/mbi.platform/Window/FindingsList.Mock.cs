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
            _mockDetail = new MockDetailView(this, _grid.Items[0]) { Name = "Issues.detail" };
            Controls.Add(_mockDetail);
            _mockDetail.BringToFront();
        }

        /// <summary>
        /// MOCK ONLY: Supabase's detail of a chosen item. Its header (AdvisorPanelHeader.tsx@86c813ec:26-67): border-b px-4 py-3
        /// gap-3, the back button (ChevronLeft 16 in 28 × 28), the title and the line under it, the kind's badge, the close.
        /// Its body (AdvisorDetail.tsx@86c813ec:23-29): px-6 py-6, the finding's words, and the press that goes to the cell.
        /// </summary>
        private sealed class MockDetailView : Control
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
            }

            private int Px(int v) => _list.Px(v);

            private int HeaderHeight => Px(12) * 2 + Math.Max(Px(28), _list._heading.Height + (_item.Place == null ? 0 : _list._text.Height)) + 1;

            protected override void OnLayout(LayoutEventArgs e)
            {
                base.OnLayout(e);
                int y = BodyBottom();
                _go.Location = new Point(Px(24), y + Px(12));
            }

            private int BodyBottom()
            {
                int words = Math.Max(0, Width - Px(48));
                int y = HeaderHeight + Px(24) + _list.Measure(_item.Finding.Title, _list._heading, words);
                if (!string.IsNullOrWhiteSpace(_item.Finding.Detail)) y += Px(8) + _list.Measure(_item.Finding.Detail, _list._heading, words);
                return y;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                WindowTheme theme = _list._theme;
                Graphics g = e.Graphics;
                g.Clear(theme.Background);
                int head = HeaderHeight, button = Px(28), icon = Px(16);
                int mid = (head - 1) / 2;
                g.DrawImage(_list.Icon("chevron-left", theme.Foreground), Px(16) + (button - icon) / 2, mid - icon / 2, icon, icon);
                g.DrawImage(_list.Icon("x", theme.Foreground), Width - Px(16) - button + (button - icon) / 2, mid - icon / 2, icon, icon);
                BannerKind kind = KindOf(_item.Finding.Severity);
                string label = WordOf(_item.Finding.Severity);
                Size words = TextRenderer.MeasureText(label, _list._text, Size.Empty, TextFormatFlags.NoPadding);
                var badge = new Rectangle(Width - Px(16) - button - Px(12) - words.Width - Px(20), mid - (words.Height + Px(4)) / 2, words.Width + Px(20), words.Height + Px(4));
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using (var fill = new SolidBrush(theme.Page.Fill(kind)))
                using (System.Drawing.Drawing2D.GraphicsPath path = SkeletonBlock.Rounded(badge, badge.Height / 2)) g.FillPath(fill, path);
                TextRenderer.DrawText(g, label, _list._text, badge, theme.Page.Text(kind),
                                      TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
                int left = Px(16) + button + Px(12), right = badge.Left - Px(12);
                int top = mid - (_list._heading.Height + (_item.Place == null ? 0 : _list._text.Height)) / 2;
                TextRenderer.DrawText(g, _item.Finding.Title, _list._heading, new Rectangle(left, top, Math.Max(0, right - left), _list._heading.Height), theme.Foreground, Cut);
                if (_item.Place != null)
                    TextRenderer.DrawText(g, _item.Place, _list._text, new Rectangle(left, top + _list._heading.Height, Math.Max(0, right - left), _list._text.Height), theme.MutedForeground, Cut);
                using (var line = new SolidBrush(theme.Border)) g.FillRectangle(line, 0, head - 1, Width, 1);
                int x = Px(24), width = Math.Max(0, Width - Px(48)), y = head + Px(24);
                int h = _list.Measure(_item.Finding.Title, _list._heading, width);
                TextRenderer.DrawText(g, _item.Finding.Title, _list._heading, new Rectangle(x, y, width, h), theme.Foreground, Words);
                y += h;
                if (!string.IsNullOrWhiteSpace(_item.Finding.Detail))
                {
                    y += Px(8);
                    int d = _list.Measure(_item.Finding.Detail, _list._heading, width);
                    TextRenderer.DrawText(g, _item.Finding.Detail, _list._heading, new Rectangle(x, y, width, d), theme.MutedForeground, Words);
                }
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
                    Columns.Add(MockText("Rule", "Rule", 16));
                    Columns.Add(MockText("Found", "What it found · what the rule checks", 44));
                    Columns.Add(MockText("Stands", "If it stands", 22));
                    Columns.Add(MockText("Source", "Source", 18));
                    return;
                }
                // The grid's own selection, in the pack's colours where the grid takes them (DefaultCellStyle.Selection*).
                DefaultCellStyle.SelectionBackColor = theme.Hover;
                DefaultCellStyle.SelectionForeColor = theme.Foreground;
                var sign = new DataGridViewImageColumn { Name = "Sign", ImageLayout = DataGridViewImageCellLayout.Normal, Width = _list.Px(PadX + Sign + Gap),
                                                         AutoSizeMode = DataGridViewAutoSizeColumnMode.None, SortMode = DataGridViewColumnSortMode.NotSortable };
                sign.DefaultCellStyle.Alignment = DataGridViewContentAlignment.TopCenter;
                sign.DefaultCellStyle.NullValue = null;
                Columns.Add(sign);
                Columns.Add(MockText("Words", "Issue", 100));
                var go = new DataGridViewImageColumn { Name = "Go", ImageLayout = DataGridViewImageCellLayout.Normal, Width = _list.Px(Gap + Sign + PadX),
                                                       AutoSizeMode = DataGridViewAutoSizeColumnMode.None, SortMode = DataGridViewColumnSortMode.NotSortable };
                go.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
                go.DefaultCellStyle.NullValue = null;
                Columns.Add(go);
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
                        row.Cells["Rule"].Value = item.Finding.RuleId + "\n" + WordOf(item.Finding.Severity);
                        row.Cells["Found"].Value = item.Finding.Title + (string.IsNullOrWhiteSpace(item.Finding.Detail) ? string.Empty : "\n" + item.Finding.Detail);
                        row.Cells["Stands"].Value = MockLook.Stands(item.Finding);
                        row.Cells["Source"].Value = MockLook.SourceOf(item.Finding.RuleId);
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
