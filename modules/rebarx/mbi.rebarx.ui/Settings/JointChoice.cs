using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using mbi.platform.window;

namespace mbi.rebarx.ui
{
    /// <summary>Layout A's native joint picker and schematic (#1948). No workbook or calculation binding.</summary>
    internal sealed class JointChoice : UserControl
    {
        private readonly ApprovedField _field;
        private readonly ComboBox _list;
        private Color _highlight;

        internal JointChoice(ApprovedField field, WindowTheme theme)
        {
            if (field == null || field.Id != "joint" || field.Options.Count == 0)
                throw new ArgumentException("Expected the joint choice list.", nameof(field));
            _field = field;
            AccessibleName = field.Label;
            DoubleBuffered = true;
            ResizeRedraw = true;
            _list = new ComboBox
            {
                AccessibleName = field.Label,
                AccessibleDescription = field.Help,
                Dock = DockStyle.Bottom,
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            _list.Items.Add("Select detail…");
            foreach (var option in field.Options)
                _list.Items.Add(option.Conditional ? option.Label + " (check applicability)" : option.Label);
            _list.SelectedIndex = 0;
            _list.DrawItem += DrawChoice;
            _list.FontChanged += (sender, args) => MeasureList();
            _list.MouseWheel += WheelOverChoice;
            _list.SelectedIndexChanged += (sender, args) =>
            {
                Invalidate();
                SelectionChanged?.Invoke(this, EventArgs.Empty);
            };
            Controls.Add(_list);
            ApplyTheme(theme);
        }

        internal event EventHandler SelectionChanged;

        internal ApprovedField.Option Selected => _list.SelectedIndex <= 0 ? null : _field.Options[_list.SelectedIndex - 1];

        internal void ApplyTheme(WindowTheme theme)
        {
            if (theme == null) throw new ArgumentNullException(nameof(theme));
            BackColor = theme.Page.Card;
            ForeColor = theme.Page.Foreground;
            _list.BackColor = theme.Choice.Background;
            _list.ForeColor = theme.Choice.Words;
            _list.DrawMode = theme.IsContrast ? DrawMode.Normal : DrawMode.OwnerDrawFixed;
            MeasureList();
            _highlight = theme.Focus;
            Invalidate();
        }

        private void MeasureList()
        {
            if (_list.DrawMode == DrawMode.OwnerDrawFixed) _list.ItemHeight = _list.Font.Height;
            int width = 0;
            foreach (string text in _list.Items)
                width = Math.Max(width, TextRenderer.MeasureText(text, _list.Font).Width);
            _list.DropDownWidth = width + SystemInformation.VerticalScrollBarWidth;
        }

        private void DrawChoice(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= _list.Items.Count) return;
            e.DrawBackground();
            TextRenderer.DrawText(e.Graphics, _list.GetItemText(_list.Items[e.Index]), e.Font, e.Bounds, e.ForeColor,
                TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            e.DrawFocusRectangle();
        }

        // Forward a wheel turn to the page without silently changing the closed list (#1937).
        private void WheelOverChoice(object sender, MouseEventArgs e)
        {
            if (_list.DroppedDown) return;
            if (e is HandledMouseEventArgs handled) handled.Handled = true;
            Point at = PointToClient(_list.PointToScreen(e.Location));
            OnMouseWheel(new HandledMouseEventArgs(e.Button, e.Clicks, at.X, at.Y, e.Delta));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            int height = _list.Top - Font.Height * 2;
            int width = ClientSize.Width;
            if (height < 2 || width < 2) return;
            var caption = new Rectangle(0, height, width, _list.Top - height);
            string label = Selected?.Label ?? _field.Label;
            TextRenderer.DrawText(e.Graphics, label, Font, caption, ForeColor, TextFormatFlags.HorizontalCenter |
                TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            var graphics = e.Graphics;
            var saved = graphics.Save();
            try
            {
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                float scale = Math.Min(width / 220f, height / 100f);
                graphics.TranslateTransform(width / 2f, height / 2f);
                graphics.ScaleTransform(scale, scale);
                using (var ink = new Pen(ForeColor, 1.5f))
                using (var accent = new Pen(_highlight, 2.4f))
                {
                    // Use the same detail for the elevation and its enlarged crop.
                    graphics.TranslateTransform(-54, 0);
                    Detail(graphics, ink, accent, Selected?.Id);
                    graphics.TranslateTransform(108, 0);
                    graphics.DrawRectangle(ink, -48, -25, 96, 50);
                    graphics.SetClip(new Rectangle(-47, -24, 94, 48), CombineMode.Intersect);
                    graphics.ScaleTransform(1.65f, 1.65f);
                    Detail(graphics, ink, accent, Selected?.Id);
                }
            }
            finally { graphics.Restore(saved); }
        }

        private static void Detail(Graphics g, Pen ink, Pen accent, string id)
        {
            foreach (int side in new[] { -1, 1 })
            {
                foreach (int x in new[] { -28, -22, 22, 28 }) g.DrawLine(ink, x, side * 7, x, side * 42);
                for (int y = 14; y <= 40; y += 8) g.DrawLine(ink, -32, side * y + 2, 32, side * y - 2);
            }
            if (id == "lap" || id == "both")
            {
                g.DrawLine(accent, -32, -12, 32, -5);
                g.DrawLine(accent, 32, -5, -32, 4);
                g.DrawLine(accent, -32, 4, 32, 12);
                g.DrawLine(ink, -32, 12, 32, 4);
            }
            if (id == "lap") return;
            if (id == "turns" || id == "both")
            {
                foreach (int y in new[] { -10, -6, 6, 10 }) g.DrawLine(accent, -32, y, 32, y);
            }
            else if (id == "mechanical" || id == "welded")
            {
                g.DrawLine(accent, -32, -12, -9, 0);
                g.DrawLine(accent, 9, 0, 32, 12);
                if (id == "mechanical") g.DrawRectangle(accent, -9, -5, 18, 10);
                else
                {
                    g.DrawLine(accent, -9, 0, 9, 0);
                    g.DrawLine(accent, -5, -6, 5, 6);
                    g.DrawLine(accent, -5, 6, 5, -6);
                }
            }
            else
            {
                // Blank and future, unillustrated options deliberately share the unresolved marker.
                g.DrawEllipse(accent, -7, -7, 14, 14);
                g.DrawLine(accent, 0, -4, 0, 1);
                g.DrawLine(accent, -1, 4, 1, 4);
            }
        }
    }
}
