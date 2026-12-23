using System;
using System.Collections.Generic;
using System.Drawing;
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
        // What a press on an item that opens something calls: the open given at the last ShowItems, which a kept button reads
        // as it is pressed.
        private Action<StatusItem> _open;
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
        /// Shows E2: the open page's status items after E1, in their order, or none. While the list holds the items shown
        /// again, the same objects in the same order, the strip items are kept and read again (<see cref="RefreshItems"/>),
        /// as TopRow keeps its buttons and draws them again: a button keeps its place under the keyboard, and a page item's
        /// press does not free the button whose press is still running. This departs on purpose from #1128's words, that the
        /// line takes out every item it put before (the owner of #961 decided it at the gate). With any other list, the
        /// items shown before are taken out and their icons freed, and one strip item is made for each, named by the item's
        /// id and keeping it in its <see cref="ToolStripItem.Tag"/>. An item that carries an action is a button whose press
        /// presses it, then reads the items again; one that opens a tab or a page is a button whose press hands it to
        /// <paramref name="open"/>; one that does neither is a label, and only shows. E1 keeps its spring, so the items sit
        /// at the line's end, and the line is a tab stop while it holds a button.
        /// </summary>
        /// <param name="items">The open page's items (<see cref="PageOpener.StatusItems"/>), or null, which shows none.</param>
        /// <param name="open">What a press on an item that opens a tab or a page calls, with that item.</param>
        /// <exception cref="ArgumentNullException"><paramref name="open"/> is null.</exception>
        internal void ShowItems(IReadOnlyList<StatusItem> items, Action<StatusItem> open)
        {
            if (open == null) throw new ArgumentNullException(nameof(open));
            _open = open;
            if (Shows(items))
            {
                RefreshItems();
                return;
            }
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
                            SlotPress.Press((ToolStripItem)s, item.Place);
                            RefreshItems();
                        }
                        else
                        {
                            _open(item);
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

        // Whether the strip items shown are already these status items: the same objects, by reference, in the same order. A
        // product that shows the same items again keeps its strip items; one that makes its items anew, or reorders or
        // changes them, gets new ones.
        private bool Shows(IReadOnlyList<StatusItem> items)
        {
            int count = items?.Count ?? 0;
            if (count != _items.Count) return false;
            for (int i = 0; i < count; i++)
                if (!ReferenceEquals(items[i], _items[i].Tag)) return false;
            return true;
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
            BannerKind? kind = KindOf(item.Tone);
            part.Text = item.Text;
            part.AccessibleName = item.Text;
            part.ForeColor = _theme.MutedForeground;
            Image old = part.Image;
            part.DisplayStyle = kind == null ? ToolStripItemDisplayStyle.Text : ToolStripItemDisplayStyle.ImageAndText;
            part.Image = kind == null ? null
                : LucideIcons.Draw(BannerBar.IconOf(kind.Value), active ? _theme.Page.Icon(kind.Value) : _theme.IconDisabled, _dpi);
            // MOCK: D11's marks at none (#1438 round 9): a check sign in Fluent's success colour (A) or v26's green (B), or
            // Clay's info sign (C), before the words; D is today's words alone.
            if (kind == null && item.Tone == StatusTone.Success && MockLook.SuccessMark != 0)
            {
                part.DisplayStyle = ToolStripItemDisplayStyle.ImageAndText;
                part.Image = MockLook.SuccessMark == 3
                    ? LucideIcons.Draw("info", _theme.Page.Icon(BannerKind.Info), _dpi)
                    : LucideIcons.Draw("circle-check", MockLook.SuccessColour(_theme), _dpi);
            }
            old?.Dispose();
        }

        // The kind of banner whose sign and colour a tone's icon takes, as C's banners carry their kinds' (BannerBar.IconOf,
        // PageColours.Icon): Info is Info, Warning is Warning and Error is StopsWork. Neutral has no icon. Nor has Success,
        // for which the window has chosen none: its words show alone, as Neutral's do. The words stay muted for every tone
        // because an icon needs 3:1 where words need 4.5:1 (WCAG 1.4.11 and 1.4.3): on Supabase light the warning colour
        // reads 3.06:1 on the window's background, which is why the tone is an icon and not coloured words.
        private static BannerKind? KindOf(StatusTone tone)
        {
            switch (tone)
            {
                case StatusTone.Info: return BannerKind.Info;
                case StatusTone.Warning: return BannerKind.Warning;
                case StatusTone.Error: return BannerKind.StopsWork;
                default: return null;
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
        /// The line's own looks, from the theme: its fill, its 1-pixel line, E2's hover and pressed fills (#1128) and E2's
        /// muted words at rest. The rest is the window's, drawn by the rules it shares with the window's strips
        /// (<see cref="WindowRenderer"/>): the focus ring while the line holds the keyboard focus, IconHover under the
        /// pointer or pressed, the theme's words and icons where WinForms' base renderer would draw Windows' grey for an
        /// inactive item, and the hover foreground over a hover or pressed fill.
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
            // on it), and the theme's press while it is pressed (#1128). The ring the keyboard adds is the window's.
            protected override void OnRenderButtonBackground(ToolStripItemRenderEventArgs e)
            {
                ToolStripItem item = e.Item;
                Color fill = item.Pressed ? _theme.Pressed : item.Selected ? _theme.Hover : Color.Empty;
                if (fill != Color.Empty)
                    using (var brush = new SolidBrush(fill)) e.Graphics.FillRectangle(brush, 0, 0, item.Width, item.Height);
                WindowRenderer.DrawFocus(e, _theme, _dpi());
            }

            // The icon is already drawn in its colour, its tone's or the inactive one (LucideIcons): WinForms would draw a
            // grey copy of an inactive item's. Under the pointer or pressed, an enabled item's icon takes IconHover, as the
            // window's icons do.
            protected override void OnRenderItemImage(ToolStripItemImageRenderEventArgs e)
            {
                Image image = e.Item.Image;
                if (image == null || WindowRenderer.DrawIconHover(e, _theme)) return;
                e.Graphics.DrawImage(image, e.ImageRectangle);
            }

            // An inactive item's words take the theme's inactive colour, as the window's other strips draw them (#691), and
            // over a hover or pressed fill they take the hover foreground, as there too: HighlightText over the Highlight in a
            // contrast theme. At rest they stay muted, as E1's are, where the window's strips draw the foreground: the line's
            // own rule. The rest the base draws as it does.
            protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
            {
                if (!e.Item.Enabled)
                {
                    WindowRenderer.DrawInactiveWords(e, _theme);
                    return;
                }
                e.TextColor = e.Item.Selected || e.Item.Pressed ? _theme.HoverForeground : _theme.MutedForeground;
                base.OnRenderItemText(e);
            }
        }
    }
}
