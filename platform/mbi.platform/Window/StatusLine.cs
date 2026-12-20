using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;
using mbi.platform.hosting;
using mbi.window.core;

namespace mbi.platform.window
{
    /// <summary>
    /// E, the status line under the page: a native <see cref="StatusStrip"/> (the profile's native rule; the status-bar
    /// guide), <see cref="WindowSizes.StatusLineHeight"/> high, with its 1-pixel line over it in the theme's border. E1,
    /// the line's words, is drawn in <c>foreground-muted</c>. E2, the open page's status items (<see cref="ShowItems"/>),
    /// sit after E1 at the line's end (#1128): each shows its words in the same muted colour, with its tone as a 16 icon
    /// before them, and is a button where it runs an action or opens a tab or a page, or a label where it only shows. Each
    /// is read again at <see cref="RefreshItems"/>: after a press, and at each new theme and DPI. Retry (E1.1) is a later
    /// commit on this line.
    /// </summary>
    internal sealed class StatusLine : StatusStrip
    {
        private readonly ToolStripStatusLabel _line;
        // E2's strip items in the line's order, each holding its status item in its Tag.
        private readonly List<ToolStripItem> _items = new List<ToolStripItem>();
        private WindowTheme _theme;
        private int _dpi = DpiScale.Default;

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
            Renderer = new LineRenderer(theme, () => _dpi);
            BackColor = theme.Background;
            _line.ForeColor = theme.MutedForeground;
            // The items' icons are drawn again in the new colours.
            RefreshItems();
            Invalidate();
        }

        public void ApplyDpi(int dpi)
        {
            if (dpi <= 0) dpi = 96;
            _dpi = dpi;
            Height = DpiScale.ToPixels(WindowSizes.StatusLineHeight, dpi);
            // The items' icons are drawn again at the new size.
            RefreshItems();
        }

        /// <summary>Shows E1: the line's words, or none.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="message"/> is null.</exception>
        public void ShowLine(LineMessage message)
        {
            if (message == null) throw new ArgumentNullException(nameof(message));
            _line.Text = message.Words ?? string.Empty;
        }

        /// <summary>
        /// Shows E2: the open page's status items after E1, in their order, or none. The items shown before are taken out
        /// and their icons freed, and one strip item is made for each, named by the item's id and keeping it in its
        /// <see cref="ToolStripItem.Tag"/>. An item that carries an action is a button whose press presses it, then reads
        /// the items again; one that opens a tab or a page is a button whose press hands it to <paramref name="open"/>; one
        /// that does neither is a label, and only shows. E1 keeps its spring, so the items sit at the line's end, and the
        /// line is a tab stop while it holds a button.
        /// </summary>
        /// <param name="items">The open page's items (<see cref="PageOpener.StatusItems"/>), or null, which shows none.</param>
        /// <param name="open">What a press on an item that opens a tab or a page calls, with that item.</param>
        /// <exception cref="ArgumentNullException"><paramref name="open"/> is null.</exception>
        internal void ShowItems(IReadOnlyList<StatusItem> items, Action<StatusItem> open)
        {
            if (open == null) throw new ArgumentNullException(nameof(open));
            foreach (ToolStripItem old in _items)
            {
                Items.Remove(old);
                old.Image?.Dispose();
                old.Dispose();
            }
            _items.Clear();
            bool button = false;
            foreach (StatusItem item in items ?? new StatusItem[0])
            {
                ToolStripItem part;
                if (item.Place != null || item.Opens)
                {
                    var press = new ToolStripButton { AutoToolTip = false };
                    press.Click += (s, e) =>
                    {
                        // As TopRow presses its main action and draws its buttons again. An item that opens something is the view's to open.
                        if (item.Place != null)
                        {
                            item.Place.Press();
                            RefreshItems();
                        }
                        else
                        {
                            open(item);
                        }
                    };
                    part = press;
                    button = true;
                }
                else
                {
                    // It only shows: read as text, as E1 is, not as a button.
                    part = new ToolStripStatusLabel { AccessibleRole = AccessibleRole.StaticText };
                }
                part.Name = item.Id;
                part.Tag = item;
                // Drawn at the window's DPI (LucideIcons): never squeezed into WinForms' 16.
                part.ImageScaling = ToolStripItemImageScaling.None;
                _items.Add(part);
                Items.Add(part);
                Put(part, item);
            }
            TabStop = button;
        }

        /// <summary>
        /// Puts every status item shown again (<see cref="Put"/>), reading its words, tone and state afresh. The core
        /// signals no change (<see cref="StatusItem"/>): this is the pull, after a press and at each new theme and DPI.
        /// </summary>
        internal void RefreshItems()
        {
            foreach (ToolStripItem part in _items) Put(part, (StatusItem)part.Tag);
        }

        // Puts a status item on its strip item, reading its words, tone and state again. The words stay muted for every
        // tone: the tone is the icon before them, which the one it replaces is freed after.
        private void Put(ToolStripItem part, StatusItem item)
        {
            // An item that carries an action has a place: pressable only while its action can run, and saying why in its
            // tooltip and accessible description while it cannot (#267). The others show as they are.
            bool active = item.Place == null || SlotLook.PutState(part, item.Place, item.Text);
            part.Text = item.Text;
            part.AccessibleName = item.Text;
            part.ForeColor = _theme.MutedForeground;
            Image old = part.Image;
            string icon = IconOf(item.Tone);
            part.DisplayStyle = icon == null ? ToolStripItemDisplayStyle.Text : ToolStripItemDisplayStyle.ImageAndText;
            part.Image = icon == null ? null : LucideIcons.Draw(icon, active ? ToneColour(item.Tone) : _theme.IconDisabled, _dpi);
            old?.Dispose();
        }

        // A tone's icon, as C's banners carry their kinds' (BannerBar.IconName). Neutral has none. Nor has Success, for
        // which the window has chosen none: its words show alone, as Neutral's do.
        private static string IconOf(StatusTone tone)
        {
            switch (tone)
            {
                case StatusTone.Info: return "info";
                case StatusTone.Warning: return "triangle-alert";
                case StatusTone.Error: return "circle-x";
                default: return null;
            }
        }

        // A tone's colour, C's for its banners' icons. An icon needs 3:1 where words need 4.5:1 (WCAG 1.4.11 and 1.4.3):
        // on Supabase light the warning colour reads 3.06:1 on the window's background, which is why the tone is an icon
        // and not coloured words.
        private Color ToneColour(StatusTone tone)
        {
            switch (tone)
            {
                case StatusTone.Info: return _theme.Page.Info;
                case StatusTone.Warning: return _theme.Page.WarningText;
                case StatusTone.Error: return _theme.Page.StopText;
                default: return _theme.MutedForeground;
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                foreach (ToolStripItem part in _items) part.Image?.Dispose();
                _items.Clear();
            }
            base.Dispose(disposing);
        }

        /// <summary>
        /// The line's fill and its line over it, from the theme, and E2's buttons as the window's strips draw theirs
        /// (<see cref="WindowRenderer"/>): nothing at rest, the hover while a button is selected and the press while it is
        /// pressed, the focus ring while the line holds the keyboard focus, and the theme's words and icons where WinForms'
        /// base renderer would draw Windows' grey for an inactive item.
        /// </summary>
        private sealed class LineRenderer : ToolStripSystemRenderer
        {
            private readonly WindowTheme _theme;
            private readonly Func<int> _dpi;

            public LineRenderer(WindowTheme theme, Func<int> dpi)
            {
                _theme = theme;
                _dpi = dpi;
            }

            protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
            {
                using (var fill = new SolidBrush(_theme.Background)) e.Graphics.FillRectangle(fill, e.AffectedBounds);
            }

            protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
            {
                using (var line = new SolidBrush(_theme.Border)) e.Graphics.FillRectangle(line, 0, 0, e.ToolStrip.Width, 1);
            }

            // An E2 button draws nothing at rest, the theme's hover while it is selected (the pointer on it, or the keyboard
            // on it), and the theme's press while it is pressed (#1128).
            protected override void OnRenderButtonBackground(ToolStripItemRenderEventArgs e)
            {
                ToolStripItem item = e.Item;
                Color fill = item.Pressed ? _theme.Pressed : item.Selected ? _theme.Hover : Color.Empty;
                if (fill != Color.Empty)
                    using (var brush = new SolidBrush(fill)) e.Graphics.FillRectangle(brush, 0, 0, item.Width, item.Height);
                // Keyboard focus: the window's 2 DIP ring round the selected button while the line has the focus, inset at
                // offset 0 (WindowRenderer.DrawFocus; WCAG 2.2, 2.4.7 and 1.4.11). The pointer alone shows the fill.
                if (item.Selected && e.ToolStrip != null && e.ToolStrip.Focused)
                {
                    int width = Math.Max(1, DpiScale.ToPixels(2, _dpi()));
                    using (var pen = new Pen(_theme.Focus, width) { Alignment = PenAlignment.Inset })
                        e.Graphics.DrawRectangle(pen, 0, 0, item.Width, item.Height);
                }
            }

            // The icon is already drawn in its colour, its tone's or the inactive one (LucideIcons): WinForms would draw a
            // grey copy of an inactive item's. Under the pointer or pressed, an enabled item's icon takes IconHover, as the
            // window's icons do (WindowRenderer): HighlightText over the Highlight in a contrast theme.
            protected override void OnRenderItemImage(ToolStripItemImageRenderEventArgs e)
            {
                Image image = e.Item.Image;
                if (image == null) return;
                if (!e.Item.Enabled || !(e.Item.Selected || e.Item.Pressed))
                {
                    e.Graphics.DrawImage(image, e.ImageRectangle);
                    return;
                }
                Color c = _theme.IconHover;
                var matrix = new ColorMatrix(new[]
                {
                    new float[] { 0, 0, 0, 0, 0 },
                    new float[] { 0, 0, 0, 0, 0 },
                    new float[] { 0, 0, 0, 0, 0 },
                    new float[] { 0, 0, 0, 1, 0 },
                    new float[] { c.R / 255f, c.G / 255f, c.B / 255f, 0, 1 },
                });
                using (var attributes = new ImageAttributes())
                {
                    attributes.SetColorMatrix(matrix);
                    Rectangle r = e.ImageRectangle;
                    e.Graphics.DrawImage(image, r, 0, 0, image.Width, image.Height, GraphicsUnit.Pixel, attributes);
                }
            }

            // An inactive item's words take the theme's inactive colour: WinForms' base renderer would draw them in
            // SystemColors.GrayText whatever TextColor says (#691). Over a hover or pressed fill they take the hover
            // foreground, as the window's other strips draw them (WindowRenderer): HighlightText over the Highlight in a
            // contrast theme. The rest the base draws as it does.
            protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
            {
                if (e.Item.Enabled && !e.Item.Selected && !e.Item.Pressed)
                {
                    base.OnRenderItemText(e);
                    return;
                }
                if (e.TextRectangle.IsEmpty || string.IsNullOrEmpty(e.Text) || !e.Item.Visible) return;
                e.TextColor = e.Item.Enabled ? _theme.HoverForeground : _theme.InactiveForeground;
                TextFormatFlags format = e.TextFormat;
                if ((format & TextFormatFlags.HidePrefix) == TextFormatFlags.HidePrefix) format |= TextFormatFlags.NoPrefix;
                TextRenderer.DrawText(e.Graphics, e.Text, e.TextFont, e.TextRectangle, e.TextColor, format);
            }
        }
    }
}
