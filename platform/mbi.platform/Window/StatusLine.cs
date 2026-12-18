using System;
using System.Drawing;
using System.Windows.Forms;
using mbi.platform.hosting;
using mbi.window.core;

namespace mbi.platform.window
{
    /// <summary>
    /// E, the status line under the page: a native <see cref="StatusStrip"/> (the profile's native rule; the status-bar
    /// guide), <see cref="WindowSizes.StatusLineHeight"/> high, with its 1-pixel line over it in the theme's border. E1,
    /// the line's words, is drawn in <c>foreground-muted</c>. Retry and the status items (E2) are W-S6 part 1's later
    /// commits on this line.
    /// </summary>
    internal sealed class StatusLine : StatusStrip
    {
        private readonly ToolStripStatusLabel _line;
        private WindowTheme _theme;

        /// <exception cref="ArgumentNullException"><paramref name="theme"/> is null.</exception>
        public StatusLine(WindowTheme theme)
        {
            _theme = theme ?? throw new ArgumentNullException(nameof(theme));
            SizingGrip = false;
            AutoSize = false;
            Dock = DockStyle.Bottom;
            AccessibleName = "Status";
            _line = new ToolStripStatusLabel
            {
                Spring = true,
                TextAlign = ContentAlignment.MiddleLeft,
                // E1 is announced as it changes, as a status bar's words are.
                AccessibleRole = AccessibleRole.StaticText,
            };
            Items.Add(_line);
            ApplyTheme(theme);
            ApplyDpi(96);
        }

        /// <summary>E1's words as drawn.</summary>
        public string LineText => _line.Text;

        public void ApplyTheme(WindowTheme theme)
        {
            _theme = theme ?? throw new ArgumentNullException(nameof(theme));
            Renderer = new LineRenderer(theme);
            BackColor = theme.Background;
            _line.ForeColor = theme.MutedForeground;
            Invalidate();
        }

        public void ApplyDpi(int dpi)
        {
            if (dpi <= 0) dpi = 96;
            Height = DpiScale.ToPixels(WindowSizes.StatusLineHeight, dpi);
        }

        /// <summary>Shows E1: the line's words, or none.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="message"/> is null.</exception>
        public void ShowLine(LineMessage message)
        {
            if (message == null) throw new ArgumentNullException(nameof(message));
            _line.Text = message.Words ?? string.Empty;
        }

        /// <summary>The line's fill and its line over it, from the theme.</summary>
        private sealed class LineRenderer : ToolStripSystemRenderer
        {
            private readonly WindowTheme _theme;

            public LineRenderer(WindowTheme theme)
            {
                _theme = theme;
            }

            protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
            {
                using (var fill = new SolidBrush(_theme.Background)) e.Graphics.FillRectangle(fill, e.AffectedBounds);
            }

            protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
            {
                using (var line = new SolidBrush(_theme.Border)) e.Graphics.FillRectangle(line, 0, 0, e.ToolStrip.Width, 1);
            }
        }
    }
}
