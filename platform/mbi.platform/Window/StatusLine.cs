using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using mbi.window.core;
using ButtonState = mbi.window.core.ButtonState;

namespace mbi.platform.window
{
    /// <summary>
    /// E, the status line: a native <see cref="StatusStrip"/> <see cref="WindowSizes.StatusLineHeight"/> high, under the
    /// page (C) only, with a 1-pixel line over it in the theme's border (#181's map, row E: Supabase's grid footer,
    /// <c>GridFooter.tsx@86c813ec:4-16</c>). E1 at its start: the line's state and words, with Retry beside a line that
    /// waits for the host. E2 at its end: the product's items from <see cref="PageOpener.StatusItems"/>, each a button
    /// where pressing it does something (it opens a tab or a page, or runs its action through its place, as Calculate
    /// does, #526), and words where it does not. An item's words take its tone's colour.
    /// </summary>
    internal sealed class StatusLine : StatusStrip
    {
        private readonly ToolStripStatusLabel _line;
        private readonly ToolStripButton _retry;
        private readonly ToolStripStatusLabel _spring;
        private readonly ButtonSlot _retrySlot;
        private readonly string _host;
        private readonly List<ToolStripItem> _items = new List<ToolStripItem>();
        private readonly List<IDisposable> _owned = new List<IDisposable>();
        private WindowTheme _theme;
        private int _dpi = 96;
        private LineMessage _message = LineMessage.Ready;
        private IReadOnlyList<StatusItem> _status = new StatusItem[0];
        private Font _font;
        private int _fontDpi;

        public StatusLine(WindowTheme theme, ButtonPart e1, string host)
        {
            _theme = theme;
            _host = host;
            Name = "E";
            AccessibleName = "Status line";
            SizingGrip = false;
            GripStyle = ToolStripGripStyle.Hidden;
            AutoSize = false;
            Dock = DockStyle.Bottom;
            ShowItemToolTips = true;
            TabStop = true;
            Renderer = new WindowRenderer(theme);

            _line = new ToolStripStatusLabel { Name = "e1", TextAlign = ContentAlignment.MiddleLeft };
            _retrySlot = e1["e1.retry"];
            _retry = new ToolStripButton { Name = "e1.retry", DisplayStyle = ToolStripItemDisplayStyle.ImageAndText,
                ImageScaling = ToolStripItemImageScaling.None, AutoToolTip = false };
            _retry.Click += (s, e) => _retrySlot.Press();
            _spring = new ToolStripStatusLabel { Spring = true };
            Items.AddRange(new ToolStripItem[] { _line, _retry, _spring });
        }

        /// <summary>E1's words as the line shows them now.</summary>
        public string LineText => _line.Text;

        public ToolStripButton Retry => _retry;

        /// <summary>The items E2 shows, in their order.</summary>
        public IReadOnlyList<ToolStripItem> StatusItems => _items;

        public void ApplyTheme(WindowTheme theme)
        {
            _theme = theme;
            Renderer = new WindowRenderer(theme);
            BackColor = theme.Background;
            Refresh(_dpi);
        }

        public void ApplyDpi(int dpi)
        {
            _dpi = dpi;
            Refresh(dpi);
        }

        public void ShowLine(LineMessage message)
        {
            _message = message ?? LineMessage.Ready;
            Refresh(_dpi);
        }

        public void ShowItems(IReadOnlyList<StatusItem> items)
        {
            _status = items ?? new StatusItem[0];
            Refresh(_dpi);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var pen = new Pen(_theme.Border))
                e.Graphics.DrawLine(pen, 0, 0, Width, 0);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                DisposeOwned();
                _font?.Dispose();
            }
            base.Dispose(disposing);
        }

        private int Scale(int logical) => Math.Max(1, (int)Math.Round(logical * _dpi / 96.0));

        private void Refresh(int dpi)
        {
            // What the line drew with until now is disposed only once the new fonts and icons are in place.
            var previous = new List<IDisposable>(_owned);
            _owned.Clear();
            // The font is made once for each DPI and kept until it changes: an item may still measure with it.
            if (_font == null || _fontDpi != dpi)
            {
                if (_font != null) previous.Add(_font);
                _font = new Font("Segoe UI", 12f * dpi / 96f, GraphicsUnit.Pixel);
                _fontDpi = dpi;
            }
            Font = _font;
            Height = Scale(WindowSizes.StatusLineHeight);
            Padding = new Padding(Scale(12), Scale(1), Scale(12), 0);
            int itemHeight = Scale(28);
            int margin = Math.Max(0, (Height - Scale(1) - itemHeight) / 2);

            _line.Text = WindowWords.Line(_message, _host);
            _line.AccessibleName = _line.Text;
            _line.Margin = new Padding(0, margin, Scale(4), margin);

            _retry.Visible = _message.CanRetry;
            _retry.Text = WindowWords.Of("e1.retry");
            _retry.Enabled = _retrySlot.State == ButtonState.Active;
            _retry.ToolTipText = _retry.Enabled ? null : _retrySlot.ReasonText;
            Bitmap icon = LucideIcons.Draw("rotate-cw", _retry.Enabled ? _theme.Foreground : _theme.InactiveForeground, dpi);
            _owned.Add(icon);
            _retry.Image = icon;
            _retry.Margin = new Padding(0, margin, 0, margin);

            foreach (ToolStripItem old in _items)
            {
                Items.Remove(old);
                old.Dispose();
            }
            _items.Clear();
            foreach (StatusItem status in _status)
            {
                ToolStripItem item;
                bool pressable = status.Opens || status.Place != null;
                if (pressable)
                {
                    var button = new ToolStripButton(status.Text) { DisplayStyle = ToolStripItemDisplayStyle.Text, AutoToolTip = false };
                    StatusItem pressed = status;
                    button.Click += (s, e) => Press(pressed);
                    if (status.Place != null)
                    {
                        button.Enabled = status.Place.State == ButtonState.Active;
                        button.ToolTipText = button.Enabled ? null : status.Place.ReasonText;
                    }
                    item = button;
                }
                else
                {
                    item = new ToolStripStatusLabel(status.Text);
                }
                item.Name = status.Id;
                item.AccessibleName = status.Text;
                item.Margin = new Padding(Scale(4), margin, 0, margin);
                if (status.Tone != StatusTone.Neutral) item.Tag = new ToneTag(_theme.ToneColour(status.Tone));
                _items.Add(item);
                Items.Add(item);
            }
            Invalidate();
            foreach (IDisposable old in previous) old.Dispose();
        }

        /// <summary>Raised when an item that opens a tab or a page is pressed; the window opens it.</summary>
        public event EventHandler<StatusItem> ItemOpened;

        private void Press(StatusItem item)
        {
            if (item.Place != null)
            {
                item.Place.Press();
                return;
            }
            ItemOpened?.Invoke(this, item);
        }

        private void DisposeOwned()
        {
            foreach (IDisposable owned in _owned) owned.Dispose();
            _owned.Clear();
        }
    }
}
