using System;
using System.Drawing;
using System.Windows.Forms;

namespace mbi.platform.window
{
    /// <summary>
    /// The top row's and the status line's renderer: Windows' own <see cref="ToolStripProfessionalRenderer"/>, given the
    /// theme's colours through its colour table (profile section 3: native controls, customised, never rebuilt). It
    /// draws flat fills with no gradient, no grip and no border, and the words in the theme's foreground, or
    /// tertiary-foreground for an inactive button. Its corners are square: WinForms rounds no corner it does not
    /// own-draw (profile section 3, what the platform imposes).
    /// </summary>
    internal sealed class WindowRenderer : ToolStripProfessionalRenderer
    {
        private readonly WindowTheme _theme;

        public WindowRenderer(WindowTheme theme) : base(new WindowColorTable(theme))
        {
            _theme = theme;
            RoundedEdges = false;
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            // A drop-down keeps its 1-pixel border, in the theme's border; the bars draw none of their own.
            if (e.ToolStrip is ToolStripDropDown)
            {
                using (var pen = new Pen(_theme.Border))
                    e.Graphics.DrawRectangle(pen, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
            }
        }

        protected override void OnRenderButtonBackground(ToolStripItemRenderEventArgs e)
        {
            base.OnRenderButtonBackground(e);
            var button = e.Item as ToolStripButton;
            // A toggle that is on keeps a 1-pixel edge in border-control-hover (3:1 and more), since its fill alone is
            // under 1.5:1 against the row (WCAG 2.2, 1.4.11).
            if (button != null && button.Checked)
            {
                using (var pen = new Pen(_theme.ToggleEdge))
                    e.Graphics.DrawRectangle(pen, 0, 0, e.Item.Width - 1, e.Item.Height - 1);
            }
            DrawFocus(e);
        }

        protected override void OnRenderDropDownButtonBackground(ToolStripItemRenderEventArgs e)
        {
            base.OnRenderDropDownButtonBackground(e);
            DrawFocus(e);
        }

        // Keyboard focus: a 2-pixel ring in the pack's ring role round the selected item while its strip has the focus
        // (WCAG 2.2, 2.4.7 and 1.4.11). Under the pointer alone, the hover fill shows without the ring.
        private void DrawFocus(ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Selected || e.ToolStrip == null || !e.ToolStrip.Focused) return;
            // 2 DIP, inset inside the control's edge at offset 0: the rule shared with the canvas (#149 -7800403240).
            int w = Math.Max(1, (int)Math.Round(2 * e.ToolStrip.DeviceDpi / 96.0));
            using (var pen = new Pen(_theme.Focus, w) { Alignment = System.Drawing.Drawing2D.PenAlignment.Inset })
                e.Graphics.DrawRectangle(pen, 0, 0, e.Item.Width, e.Item.Height);
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            var tone = e.Item.Tag as ToneTag;
            if (!e.Item.Enabled)
            {
                // WinForms' base renderer swaps a disabled item's words to SystemColors.GrayText whatever TextColor
                // says (#691: #6D6D6D, 2.93:1 in dark, a colour from outside the pack). The pack's inactive colour,
                // tertiary-foreground, is drawn here instead; UI Automation still reports the item disabled. In a
                // contrast theme InactiveForeground is GrayText, Windows' own.
                TextRenderer.DrawText(e.Graphics, e.Text, e.TextFont, e.TextRectangle, _theme.InactiveForeground, e.TextFormat);
                return;
            }
            if (_theme.IsContrast && (e.Item.Selected || e.Item.Pressed)) e.TextColor = SystemColors.HighlightText;
            else if (tone != null) e.TextColor = tone.Colour;
            else if (e.ToolStrip is StatusStrip) e.TextColor = _theme.MutedForeground;
            // The page's title keeps the colour the row gives it: tertiary-foreground while the window is not active.
            else if (e.Item is ToolStripLabel) e.TextColor = e.Item.ForeColor;
            else e.TextColor = _theme.Foreground;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderItemImage(ToolStripItemImageRenderEventArgs e)
        {
            // The window draws each icon in the colour of its state itself (LucideIcons), so the grey copy WinForms
            // makes for a disabled item is never drawn.
            Image image = e.Item.Image;
            if (image == null) return;
            var button = e.Item as ToolStripButton;
            bool on = e.Item.Enabled && button != null && button.Checked;
            bool onHighlight = e.Item.Enabled && (e.Item.Selected || e.Item.Pressed || on);
            // In a contrast theme hover, press and on fill with Highlight, so the icon takes HighlightText, as the words
            // do: Windows' own pair, never the pack's (WCAG 2.2, 1.4.11). Otherwise an icon that is on takes foreground,
            // and one under the pointer or pressed muted-foreground (Supabase's toggle and CollapseButton, WindowTheme).
            if (onHighlight && !(e.ToolStrip is StatusStrip))
            {
                Color c = _theme.IsContrast ? SystemColors.HighlightText : on ? _theme.Foreground : _theme.IconHover;
                var matrix = new System.Drawing.Imaging.ColorMatrix(new[]
                {
                    new float[] { 0, 0, 0, 0, 0 },
                    new float[] { 0, 0, 0, 0, 0 },
                    new float[] { 0, 0, 0, 0, 0 },
                    new float[] { 0, 0, 0, 1, 0 },
                    new float[] { c.R / 255f, c.G / 255f, c.B / 255f, 0, 1 },
                });
                using (var attributes = new System.Drawing.Imaging.ImageAttributes())
                {
                    attributes.SetColorMatrix(matrix);
                    Rectangle r = e.ImageRectangle;
                    e.Graphics.DrawImage(image, r, 0, 0, image.Width, image.Height, GraphicsUnit.Pixel, attributes);
                }
                return;
            }
            e.Graphics.DrawImage(image, e.ImageRectangle);
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = e.Item != null && !e.Item.Enabled ? _theme.InactiveForeground : _theme.Foreground;
            base.OnRenderArrow(e);
        }
    }

    /// <summary>The colour a status item's words take for its tone, kept on the item.</summary>
    internal sealed class ToneTag
    {
        public ToneTag(Color colour)
        {
            Colour = colour;
        }

        public Color Colour { get; }
    }

    /// <summary>The colour table: every fill the professional renderer asks for, from the theme's roles.</summary>
    internal sealed class WindowColorTable : ProfessionalColorTable
    {
        private readonly WindowTheme _t;

        public WindowColorTable(WindowTheme theme)
        {
            _t = theme;
            UseSystemColors = false;
        }

        public override Color ToolStripGradientBegin => _t.Background;
        public override Color ToolStripGradientMiddle => _t.Background;
        public override Color ToolStripGradientEnd => _t.Background;
        public override Color ToolStripBorder => _t.Background;
        public override Color StatusStripGradientBegin => _t.Background;
        public override Color StatusStripGradientEnd => _t.Background;

        public override Color ButtonSelectedHighlight => _t.Hover;
        public override Color ButtonSelectedGradientBegin => _t.Hover;
        public override Color ButtonSelectedGradientMiddle => _t.Hover;
        public override Color ButtonSelectedGradientEnd => _t.Hover;
        public override Color ButtonSelectedBorder => _t.Hover;
        public override Color ButtonSelectedHighlightBorder => _t.Hover;

        public override Color ButtonPressedHighlight => _t.Pressed;
        public override Color ButtonPressedGradientBegin => _t.Pressed;
        public override Color ButtonPressedGradientMiddle => _t.Pressed;
        public override Color ButtonPressedGradientEnd => _t.Pressed;
        public override Color ButtonPressedBorder => _t.Pressed;
        public override Color ButtonPressedHighlightBorder => _t.Pressed;

        public override Color ButtonCheckedHighlight => _t.Pressed;
        public override Color ButtonCheckedGradientBegin => _t.Pressed;
        public override Color ButtonCheckedGradientMiddle => _t.Pressed;
        public override Color ButtonCheckedGradientEnd => _t.Pressed;
        public override Color ButtonCheckedHighlightBorder => _t.Pressed;
        public override Color CheckBackground => _t.Pressed;
        public override Color CheckSelectedBackground => _t.Pressed;
        public override Color CheckPressedBackground => _t.Pressed;

        public override Color MenuItemSelected => _t.PopoverHover;
        public override Color MenuItemSelectedGradientBegin => _t.PopoverHover;
        public override Color MenuItemSelectedGradientEnd => _t.PopoverHover;
        public override Color MenuItemBorder => _t.PopoverHover;
        public override Color MenuItemPressedGradientBegin => _t.Pressed;
        public override Color MenuItemPressedGradientMiddle => _t.Pressed;
        public override Color MenuItemPressedGradientEnd => _t.Pressed;
        public override Color MenuBorder => _t.Border;
        public override Color ToolStripDropDownBackground => _t.Popover;
        public override Color ImageMarginGradientBegin => _t.Popover;
        public override Color ImageMarginGradientMiddle => _t.Popover;
        public override Color ImageMarginGradientEnd => _t.Popover;

        public override Color SeparatorDark => _t.Border;
        public override Color SeparatorLight => _t.Border;
        public override Color GripDark => _t.Background;
        public override Color GripLight => _t.Background;
        public override Color OverflowButtonGradientBegin => _t.Background;
        public override Color OverflowButtonGradientMiddle => _t.Background;
        public override Color OverflowButtonGradientEnd => _t.Background;
    }
}
