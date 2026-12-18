using System;
using System.Drawing;
using System.Windows.Forms;
using mbi.platform.hosting;
using mbi.window.core;

namespace mbi.platform.window
{
    /// <summary>
    /// A, the top row, which takes the place of Windows' caption: A3's caption buttons at its end and, everywhere else,
    /// the caption's own behaviour through the drawn frame's hit test (<see cref="ZoneAt"/>). It is
    /// <see cref="WindowSizes.TopRowHeight"/> high, its 1-pixel line under it in the theme's border (Claude's top bar
    /// measured 44 + 1, oxygen#5 -7483940503). No product or workbook name is drawn here: they stay in the Form's text
    /// (owner, #306 -7769626550, Q2). A1's and A2's buttons are W-S6 part 1's later commits on this row.
    /// </summary>
    internal sealed class TopRow : Control
    {
        private readonly CaptionButtons _caption;
        private WindowTheme _theme;
        private int _dpi = 96;

        /// <exception cref="ArgumentNullException"><paramref name="theme"/> or <paramref name="api"/> is null.</exception>
        public TopRow(WindowTheme theme, IWindowFrameApi api)
        {
            _theme = theme ?? throw new ArgumentNullException(nameof(theme));
            if (api == null) throw new ArgumentNullException(nameof(api));
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint
                | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            AccessibleRole = AccessibleRole.Grouping;
            AccessibleName = "Top row";
            _caption = new CaptionButtons(theme, api);
            Controls.Add(_caption);
            ApplyTheme(theme);
            ApplyDpi(96);
        }

        /// <summary>A3, the caption buttons.</summary>
        public CaptionButtons Caption => _caption;

        /// <summary>Draws A3 active or not.</summary>
        public void SetWindowActive(bool active) => _caption.WindowActive = active;

        public void ApplyTheme(WindowTheme theme)
        {
            _theme = theme ?? throw new ArgumentNullException(nameof(theme));
            BackColor = theme.Background;
            _caption.ApplyTheme(theme);
            Invalidate();
        }

        public void ApplyDpi(int dpi)
        {
            _dpi = dpi <= 0 ? 96 : dpi;
            _caption.ApplyDpi(_dpi);
            Height = Scale(WindowSizes.TopRowHeight);
            PerformLayout();
            Invalidate();
        }

        /// <summary>
        /// What lies at a point on the screen, for the drawn frame's hit test: <see cref="DrawnFrame.HTMAXBUTTON"/> over
        /// maximise (Snap layouts), <see cref="DrawnFrame.HTCLIENT"/> over minimise and close and outside the row, and
        /// <see cref="DrawnFrame.HTCAPTION"/> over the rest of the row.
        /// </summary>
        public int ZoneAt(Point screen)
        {
            if (!IsHandleCreated) return DrawnFrame.HTCLIENT;
            Point p = PointToClient(screen);
            if (!ClientRectangle.Contains(p)) return DrawnFrame.HTCLIENT;
            if (_caption.Bounds.Contains(p))
            {
                CaptionPart part = _caption.PartAt(new Point(p.X - _caption.Left, p.Y - _caption.Top));
                return part == CaptionPart.Maximize ? DrawnFrame.HTMAXBUTTON : DrawnFrame.HTCLIENT;
            }
            return DrawnFrame.HTCAPTION;
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            int width = _caption.PixelWidth;
            // The line under the row is the row's own: the caption buttons stop above it.
            _caption.Bounds = new Rectangle(Math.Max(0, ClientSize.Width - width), 0, width, Math.Max(0, Height - 1));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(_theme.Background);
            using (var line = new SolidBrush(_theme.Border)) e.Graphics.FillRectangle(line, 0, Height - 1, Width, 1);
        }

        private int Scale(int logical) => DpiScale.ToPixels(logical, _dpi);
    }
}
