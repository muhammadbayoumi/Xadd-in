using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using mbi.platform.designsystem;
using mbi.platform.hosting;
using mbi.window.core;
using Oxygen.Tokens;

namespace mbi.platform.window
{
    /// <summary>
    /// A button the window draws in its pack's colours, one shape wherever it stands (#1887): the message card's
    /// (<see cref="AlertCard.CardButton"/>) and the pages' (<see cref="PageButton"/>). It keeps whether it is under the
    /// pointer or pressed, by the mouse or Space, and draws the pack's focus ring outside its box.
    /// </summary>
    internal abstract class ThemedButton : Button
    {
        /// <summary>The box's corners at 96 DPI: Supabase's rounded-md, as the card's buttons have.</summary>
        internal const int Radius = 6;

        private bool _hot, _mouseDown, _spaceDown;

        protected ThemedButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            UseMnemonic = false;
        }

        /// <summary>Whether the pointer is on the button, or it is pressed: both take one fill, as the window's icons do (#306 -7796198447).</summary>
        internal bool Lit => Enabled && (_hot || _mouseDown || _spaceDown);

        protected override void OnMouseEnter(EventArgs e) { _hot = true; Invalidate(); base.OnMouseEnter(e); }

        protected override void OnMouseLeave(EventArgs e) { _hot = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e) { _mouseDown = e.Button == MouseButtons.Left; Invalidate(); base.OnMouseDown(e); }

        protected override void OnMouseUp(MouseEventArgs e) { _mouseDown = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Space) { _spaceDown = true; Invalidate(); } base.OnKeyDown(e); }

        protected override void OnKeyUp(KeyEventArgs e) { _spaceDown = false; Invalidate(); base.OnKeyUp(e); }

        protected override void OnLostFocus(EventArgs e) { _mouseDown = _spaceDown = false; Invalidate(); base.OnLostFocus(e); }

        // A disabled button gets no word that the pointer left it.
        protected override void OnEnabledChanged(EventArgs e) { if (!Enabled) _hot = _mouseDown = _spaceDown = false; Invalidate(); base.OnEnabledChanged(e); }

        /// <summary>
        /// The fill under the pointer or pressed: the pack's accent over it, and an edge only where it has one. Red words on a
        /// red tint keep their fill and take the red edge: the accent leaves Clay dark's at 3.90:1 and Mint light's at 4.39:1.
        /// </summary>
        protected static void Light(WinFormsColors c, bool redWords, ref Color fill, ref Color edge)
        {
            if (redWords)
            {
                edge = PackColours.Over(fill, c.BorderDestructive);
                return;
            }
            bool none = edge == fill;
            fill = PackColours.Over(fill, c.Accent);
            if (none) edge = fill;
        }

        /// <summary>
        /// Draws the button on its ground: its box <paramref name="margin"/> inside the control, then its glyph and words in
        /// the middle, then the ring round the box while the keys show it.
        /// </summary>
        protected void PaintBox(Graphics g, Color ground, Color fill, Color edge, Color words, Color ring, string glyph, int margin, int dpi)
        {
            int Px(int logical) => DpiScale.ToPixels(logical, dpi);
            g.Clear(ground);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            // Pixel i spans i..i+1, so a 1-px edge at n + 0.5 lands on one whole pixel row.
            g.PixelOffsetMode = PixelOffsetMode.Half;
            float inset = Px(margin) + 0.5f;
            using (GraphicsPath path = Round(new RectangleF(inset, inset, Width - 2 * inset - 1, Height - 2 * inset - 1), Px(Radius)))
            using (var b = new SolidBrush(fill))
            using (var p = new Pen(edge))
            {
                if (fill != ground) g.FillPath(b, path);
                if (edge != fill) g.DrawPath(p, path);
            }
            const TextFormatFlags Middle = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
            if (glyph == null)
            {
                TextRenderer.DrawText(g, Text, Font, ClientRectangle, words, Middle);
            }
            else
            {
                Size text = TextRenderer.MeasureText(g, Text, Font, Size.Empty, Middle);
                using (Bitmap image = LucideIcons.Draw(glyph, words, dpi))
                {
                    int all = image.Width + Px(GlyphGap) + text.Width, left = (Width - all) / 2;
                    bool rtl = RightToLeft == RightToLeft.Yes;
                    g.DrawImageUnscaled(image, rtl ? left + all - image.Width : left, (Height - image.Height) / 2);
                    TextRenderer.DrawText(g, Text, Font, new Rectangle(rtl ? left : left + image.Width + Px(GlyphGap), 0, text.Width, Height), words, Middle);
                }
            }
            if (!Focused || !ShowFocusCues) return;
            // Claude's measured ring: 1 logical, 2 outside the fill.
            float w = Math.Max(1, Px(1));
            using (var pen = new Pen(ring, w))
            using (GraphicsPath path = Round(new RectangleF(w / 2, w / 2, Width - w - 1, Height - w - 1), Px(Radius) + Px(2)))
                g.DrawPath(pen, path);
        }

        /// <summary>The room between the glyph and the words at 96 DPI: concept v26's <c>.btn</c> gap.</summary>
        internal const int GlyphGap = 6;

        private static GraphicsPath Round(RectangleF b, float r)
        {
            var path = new GraphicsPath();
            float d = r * 2;
            path.AddArc(b.Left, b.Top, d, d, 180, 90);
            path.AddArc(b.Right - d, b.Top, d, d, 270, 90);
            path.AddArc(b.Right - d, b.Bottom - d, d, d, 0, 90);
            path.AddArc(b.Left, b.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    /// <summary>
    /// A page's button: concept v26's <c>.btn</c> (v26.html), 30 high with an edge, filled where it is the page's primary
    /// (#1226), or its <c>.btn.ghost.sm</c>, 26 high with neither, for a table's Add. It stands on its parent's colour.
    /// </summary>
    internal class PageButton : ThemedButton
    {
        /// <summary>The room round the box for the focus ring, at 96 DPI.</summary>
        internal const int RingRoom = 3;
        private const int BoxHeight = 30, BoxSide = 12, SmallHeight = 26, SmallSide = 8;

        private WindowTheme _theme;
        private int _dpi;

        internal PageButton(WindowTheme theme, int dpi, ButtonEmphasis kind, bool small = false, string glyph = null)
        {
            _theme = theme ?? throw new ArgumentNullException(nameof(theme));
            _dpi = dpi;
            Kind = kind;
            Small = small;
            Glyph = glyph;
            Margin = new Padding(0);
            AutoSize = true;
        }

        /// <summary>How the button reads: a page's action may change it as it takes the same place.</summary>
        internal ButtonEmphasis Kind { get; set; }

        internal bool Small { get; }

        internal string Glyph { get; }

        /// <summary>The colour it stands on.</summary>
        internal Color Ground => Parent?.BackColor ?? _theme.Background;

        /// <summary>Takes the window's new colours and DPI.</summary>
        internal void Look(WindowTheme theme, int dpi)
        {
            _theme = theme;
            _dpi = dpi;
            Invalidate();
        }

        public override Size GetPreferredSize(Size proposedSize)
        {
            int Px(int logical) => DpiScale.ToPixels(logical, _dpi);
            // On .NET Framework, MeasureText honours NoPadding only with a device context, so the screen's is given.
            using (Graphics screen = Graphics.FromHwnd(IntPtr.Zero))
            {
                Size words = TextRenderer.MeasureText(screen, Text, Font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                int glyph = Glyph == null ? 0 : Px(LucideIcons.Size) + Px(GlyphGap);
                return new Size(words.Width + glyph + 2 * Px((Small ? SmallSide : BoxSide) + RingRoom),
                                Math.Max(Px(Small ? SmallHeight : BoxHeight), words.Height) + 2 * Px(RingRoom));
            }
        }

        /// <summary>The fill, edge and words as drawn now; an edge of the fill's colour is none.</summary>
        internal void Colours(out Color fill, out Color edge, out Color words)
        {
            Color ground = Ground;
            if (_theme.IsContrast)
            {
                // Plain whatever its emphasis: HighlightText on Highlight measures 4.4989:1 (#1226, #968).
                fill = SystemColors.ButtonFace;
                edge = !Enabled ? SystemColors.GrayText : Lit ? SystemColors.Highlight : SystemColors.WindowText;
                words = Enabled ? SystemColors.ControlText : SystemColors.GrayText;
                return;
            }
            WinFormsColors c = new WinFormsColors(AlertCard.PackOf(_theme).Colors);
            if (Enabled && Kind == ButtonEmphasis.Primary)
            {
                fill = edge = PackColours.Over(ground, c.Primary);
                words = PackColours.Over(fill, c.PrimaryForeground);
            }
            else if (Enabled && Kind == ButtonEmphasis.Destructive)
            {
                fill = edge = PackColours.Over(ground, c.Destructive300);
                words = PackColours.Over(fill, c.Destructive600);
            }
            else
            {
                fill = Small ? ground : PackColours.Over(ground, c.Card);
                edge = Small ? fill : PackColours.Over(ground, c.BorderControlHover);
                words = PackColours.Over(fill, Small ? c.MutedForeground : c.Foreground);
            }
            if (!Enabled)
            {
                // Half opacity, as Supabase's Button draws a disabled one (disabled:opacity-50, Button.tsx@86c813ec:108).
                if (edge != fill) edge = PackColours.Over(ground, Color.FromArgb(128, edge));
                words = PackColours.Over(fill, Color.FromArgb(128, words));
                return;
            }
            if (Lit) Light(c, Kind == ButtonEmphasis.Destructive, ref fill, ref edge);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Colours(out Color fill, out Color edge, out Color words);
            PaintBox(e.Graphics, Ground, fill, edge, words, _theme.IsContrast ? SystemColors.Highlight : _theme.Focus, Glyph, RingRoom, _dpi);
        }
    }
}
