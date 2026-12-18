/* ========================================================================================================
 * FILE: FluentButton.cs
 * NAMESPACE: mbiXaddin.Infrastructure.UI
 * --------------------------------------------------------------------------------------------------------
 * The system's shared flat, rounded push-button — one button style for every custom dialog.
 * (Promoted from ModernDialog's private FlatRoundedButton so LicenseActivationDialog and any future
 *  dialog use the identical look instead of hand-rolling their own.)
 *
 * - IsPrimary=true  → filled with AccentColor, white text, hover/press lighten, focus ring.
 * - IsPrimary=false → white fill, gray border, hover tint; border turns accent on focus.
 * - Cached GDI resources: zero allocations inside OnPaint.
 * - Clears to the PARENT's background so it blends on any surface (white panel or gray footer).
 * ======================================================================================================== */

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace mbiXaddin.Infrastructure.UI
{
    public sealed class FluentButton : Button
    {
        public bool IsPrimary { get; set; }
        public Color AccentColor { get; set; } = DialogTheme.AccentPrimary;

        // SX-367 study mock (#778), never merged: option C2, Supabase's `danger` Button variant
        // (packages/ui/src/components/Button/Button.tsx@86c813ec:80-87). Light theme, packages/ui/build/css/themes/light.css@86c813ec:
        // fill destructive-300 hsl(7.1 100% 96.7%) (:58), hover destructive-400 hsl(7.1 91.3% 91%) (:57); border
        // border-destructive = destructive at 30 % (source/semantic.css@86c813ec:247), approximated with destructive-default
        // hsl(10.2 77.9% 53.9%) (:54) over the fill; hover border destructive. Text: the family's black (Supabase: text-foreground).
        public bool IsDanger { get; set; }
        private static readonly Color DangerFill = Color.FromArgb(255, 240, 238);
        private static readonly Color DangerFillHover = Color.FromArgb(253, 216, 211);
        private static readonly Color DangerBorder = Color.FromArgb(247, 191, 180);
        private static readonly Color DangerBorderStrong = Color.FromArgb(229, 77, 46);

        private bool _isHovered;
        private bool _isPressed;

        // GDI resource cache
        private GraphicsPath _cachedPath;
        private Rectangle _lastRect;
        private SolidBrush _fillBrush;
        private Pen _borderPen;
        private Pen _focusDotPen;

        public FluentButton()
        {
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Font = new Font("Segoe UI", 9.5f);
            BackColor = Color.Transparent;
        }

        private Color SurfaceBehind => Parent != null ? Parent.BackColor : DialogTheme.Surface;

        protected override void OnMouseEnter(EventArgs e) { _isHovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _isHovered = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { _isPressed = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _isPressed = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        private void RefreshCache(Rectangle rect, Color bgColor, Color borderColor, float borderWidth)
        {
            if (_cachedPath == null || rect != _lastRect)
            {
                _cachedPath?.Dispose();
                _cachedPath = DialogTheme.RoundRect(rect, 5);
                _lastRect = rect;
            }

            if (_fillBrush == null || _fillBrush.Color != bgColor)
            {
                _fillBrush?.Dispose();
                _fillBrush = new SolidBrush(bgColor);
            }

            if (_borderPen == null || _borderPen.Color != borderColor || Math.Abs(_borderPen.Width - borderWidth) > 0.01f)
            {
                _borderPen?.Dispose();
                _borderPen = new Pen(borderColor, borderWidth);
            }

            if (_focusDotPen == null)
                _focusDotPen = new Pen(Color.White, 1.5f) { DashStyle = DashStyle.Dot };
        }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            var g = pevent.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(SurfaceBehind);

            var rect = new Rectangle(0, 0, Width - 1, Height - 1);

            if (IsDanger)
            {
                Color bg = (_isHovered || _isPressed) ? DangerFillHover : DangerFill;
                Color border = (_isHovered || Focused) ? DangerBorderStrong : DangerBorder;
                float bw = Focused ? 2f : 1f;

                RefreshCache(rect, bg, border, bw);
                g.FillPath(_fillBrush, _cachedPath);
                g.DrawPath(_borderPen, _cachedPath);

                TextRenderer.DrawText(g, Text, Font, rect, Color.Black,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
            else if (IsPrimary)
            {
                Color bg = _isPressed ? DialogTheme.Lighten(AccentColor, -0.1f)
                         : _isHovered ? DialogTheme.Lighten(AccentColor, 0.1f)
                         : AccentColor;

                RefreshCache(rect, bg, AccentColor, 1f);
                g.FillPath(_fillBrush, _cachedPath);

                if (Focused && !_isPressed)
                {
                    using (var fp = DialogTheme.RoundRect(new Rectangle(2, 2, Width - 5, Height - 5), 3))
                        g.DrawPath(_focusDotPen, fp);
                }

                TextRenderer.DrawText(g, Text, Font, rect, Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
            else
            {
                Color bg = _isPressed ? DialogTheme.Lighten(DialogTheme.ButtonSecondaryHover, -0.05f)
                             : _isHovered ? DialogTheme.ButtonSecondaryHover
                             : SurfaceBehind;
                Color border = Focused ? AccentColor : DialogTheme.ButtonSecondaryBorder;
                float bw = Focused ? 2f : 1f;

                RefreshCache(rect, bg, border, bw);
                g.FillPath(_fillBrush, _cachedPath);
                g.DrawPath(_borderPen, _cachedPath);

                TextRenderer.DrawText(g, Text, Font, rect, Color.Black,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _cachedPath?.Dispose();
                _fillBrush?.Dispose();
                _borderPen?.Dispose();
                _focusDotPen?.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
