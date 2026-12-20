using System;
using System.Drawing;
using System.Windows.Forms;
using mbi.platform.hosting;
using mbi.window.core;

namespace mbi.platform.window
{
    /// <summary>
    /// F, Settings: Claude's sheet over the window (the owner's answer 1, #961 -7868595598), as W-S6 part 5b builds it
    /// (#1043). This holds the sheet itself, which is placed (<see cref="Place"/>), coloured (<see cref="ApplyTheme"/>) and
    /// closed once, whichever way (<see cref="Dismiss"/>); its header F1, with the title and F1.1's ×; and two empty panels,
    /// F2 (<see cref="Sections"/>) and F3 (<see cref="Body"/>). F2's sections and F3's rows come in the next tasks, and
    /// nothing opens the sheet yet. UI thread only.
    /// </summary>
    internal sealed class SettingsSheet : Form
    {
        // Claude's sheet, about 1,026 by 581 in a 1,280 by 672 window, its header 44 (Claude's parts study, oxygen
        // build_parts_page.py:43-44).
        /// <summary>The sheet's width at most, in logical pixels.</summary>
        internal const int MostWidth = 1026;

        /// <summary>F1's height, in logical pixels.</summary>
        internal const int HeaderHeight = 44;

        // Above and below the sheet: the stage-4 mock's reading of 581 in 672, the session's own value (#961 stage 4
        // reference sheet, marker 2).
        /// <summary>The room left above and below the sheet, in logical pixels.</summary>
        internal const int Inset = 45;

        /// <summary>The room left at each side of the sheet, at least, in logical pixels.</summary>
        internal const int SideInset = 32;

        // F2's width: the stage-4 mock's, the session's own reading of Claude's parts study.
        /// <summary>F2's width, in logical pixels.</summary>
        internal const int NavWidth = 220;

        private WindowTheme _theme;
        private readonly int _dpi;
        private readonly Panel _header;
        private readonly Label _title;
        private readonly Font _titleFont;
        private readonly ToolStrip _closeStrip;
        private readonly ToolStripButton _close;
        private readonly ButtonSlot _closePlace;
        private readonly string _openSection;
        // The ×'s icon, as SlotLook.Put last drew it: freed when it is drawn again, and with the sheet.
        private Bitmap _closeImage;
        // The size Place last asked for. Windows may give the form another (it caps a form at its largest window, and a
        // tiny one grows), so a move is told from a resize by this, never by Width and Height.
        private Size _asked;
        private bool _placed;
        private bool _dismissed;

        /// <summary>
        /// Makes the sheet in <paramref name="theme"/>, scaled for <paramref name="dpi"/>. It is not shown:
        /// <see cref="Place"/> puts it, and its owner shows it.
        /// </summary>
        /// <param name="theme">The colours.</param>
        /// <param name="dpi">The sheet's DPI, as its owner holds it.</param>
        /// <param name="section">The section F opens at (<see cref="OpenSection"/>), or null for Appearance.</param>
        /// <exception cref="ArgumentNullException"><paramref name="theme"/> is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="dpi"/> is zero or less.</exception>
        internal SettingsSheet(WindowTheme theme, int dpi, string section)
        {
            _theme = theme ?? throw new ArgumentNullException(nameof(theme));
            _dpi = dpi;
            _openSection = section ?? "f2.appearance";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            // Room for the 1-px edge OnPaint draws round the sheet.
            Padding = new Padding(1);
            Text = WindowWords.Of(WindowButtons.SettingsId);
            AccessibleName = Text;

            // F1, the header. Its TabIndex is 2: Search and the sections, then the rows, then × (the stage-4 mock's round 1).
            _header = new Panel { Name = "F1", Dock = DockStyle.Top, Height = S(HeaderHeight), TabIndex = 2 };
            // Supabase's text-base in the profile's Semibold face (D9); 16, and the title's place, are the stage-4 mock's.
            _titleFont = new Font("Segoe UI Semibold", S(16), FontStyle.Regular, GraphicsUnit.Pixel);
            _title = new Label
            {
                Name = "f1.title",
                Text = WindowWords.Of(WindowButtons.SettingsId),
                Font = _titleFont,
                AutoSize = true,
                Location = new Point(S(20), S(12)),
            };
            // F1.1's place: its press dismisses the sheet. 28 is Claude's top-bar icon button (oxygen#5 -7483940503).
            _closePlace = new ButtonPart("F1", id => new ButtonAction(Dismiss))["f1.close"];
            _close = SlotLook.Button(_closePlace);
            _close.Size = new Size(S(28), S(28));
            _closeStrip = new ToolStrip
            {
                Name = "F1.close",
                Dock = DockStyle.Right,
                GripStyle = ToolStripGripStyle.Hidden,
                Padding = new Padding(0, S(8), S(8), 0),
                // × is the last stop of Tab, and shows its tooltip.
                TabStop = true,
                ShowItemToolTips = true,
            };
            _closeStrip.Items.Add(_close);
            _header.Controls.Add(_title);
            _header.Controls.Add(_closeStrip);

            // F2 and F3, empty until the next tasks.
            Sections = new Panel { Name = "F2", Dock = DockStyle.Left, Width = S(NavWidth), TabIndex = 0 };
            Body = new Panel { Name = "F3", Dock = DockStyle.Fill, AutoScroll = true, TabIndex = 1 };
            // Fill first, then the edges: WinForms docks the last added first, so F1 is on top, F2 at the left under it and
            // F3 filling the rest.
            Controls.Add(Body);
            Controls.Add(Sections);
            Controls.Add(_header);
            ApplyTheme(theme);
        }

        /// <summary>The section F opens at: the one asked for, or Appearance (F2.3's place).</summary>
        internal string OpenSection => _openSection;

        /// <summary>F2, the sections.</summary>
        internal Panel Sections { get; }

        /// <summary>F3, the rows of the open section.</summary>
        internal Panel Body { get; }

        /// <summary>Raised once when the sheet is dismissed: by Esc, by ×, or by a close that is not Dismiss.</summary>
        internal event EventHandler Dismissed;

        /// <summary>
        /// Puts the sheet over <paramref name="under"/>, the window below its top row (in screen pixels): centred in it,
        /// its insets kept, and no wider than <see cref="MostWidth"/>.
        /// </summary>
        /// <returns>
        /// True at the first call and whenever the sheet's width or height changed; false when only its place moved.
        /// </returns>
        internal bool Place(Rectangle under)
        {
            int w = Math.Max(1, Math.Min(S(MostWidth), under.Width - 2 * S(SideInset)));
            int h = Math.Max(1, under.Height - 2 * S(Inset));
            bool changed = !_placed || _asked.Width != w || _asked.Height != h;
            _placed = true;
            _asked = new Size(w, h);
            Bounds = new Rectangle(under.Left + (under.Width - w) / 2, under.Top + (under.Height - h) / 2, w, h);
            return changed;
        }

        /// <summary>Draws the sheet in other colours.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="theme"/> is null.</exception>
        internal void ApplyTheme(WindowTheme theme)
        {
            _theme = theme ?? throw new ArgumentNullException(nameof(theme));
            BackColor = theme.Background;
            ForeColor = theme.Foreground;
            foreach (Control part in new Control[] { _header, Sections, Body, _closeStrip })
            {
                part.BackColor = theme.Background;
                part.ForeColor = theme.Foreground;
            }
            _title.ForeColor = theme.Foreground;
            _closeStrip.Renderer = new WindowRenderer(theme, () => _dpi);
            // The × is put again in the new colours; the old icon is freed once the new one is in place. Its tooltip is
            // F1.1's own, not the place's name alone, which SlotLook.Put writes.
            Image old = _closeImage;
            _closeImage = SlotLook.Put(_close, _closePlace, WindowWords.Of("f1.close"), theme, _dpi);
            _close.ToolTipText = WindowWords.CloseSettingsTip;
            old?.Dispose();
        }

        /// <summary>
        /// Closes the sheet: the first call raises <see cref="Dismissed"/>, then closes it; a later call does nothing.
        /// </summary>
        internal void Dismiss()
        {
            if (_dismissed) return;
            _dismissed = true;
            Dismissed?.Invoke(this, EventArgs.Empty);
            Close();
        }

        /// <summary>Takes a key the sheet answers, as <see cref="ProcessDialogKey"/> does: Esc dismisses; else false.</summary>
        internal bool Key(Keys keyData)
        {
            switch (keyData)
            {
                case Keys.Escape:
                    Dismiss();
                    return true;
                default:
                    return false;
            }
        }

        // Esc in ProcessDialogKey (the stage-4 mock's round 2), as WindowRoot asks its Key in ProcessCmdKey.
        protected override bool ProcessDialogKey(Keys keyData)
        {
            return Key(keyData) || base.ProcessDialogKey(keyData);
        }

        // Closed another way than Dismiss, as Alt+F4 or Windows close the sheet: Dismissed is raised once still.
        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            base.OnFormClosed(e);
            if (_dismissed) return;
            _dismissed = true;
            Dismissed?.Invoke(this, EventArgs.Empty);
        }

        // A 1-px edge round the sheet, inside the room its Padding keeps.
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var pen = new Pen(_theme.Border)) e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _titleFont.Dispose();
                _closeImage?.Dispose();
                _closeImage = null;
            }
            base.Dispose(disposing);
        }

        private int S(int logical) => DpiScale.ToPixels(logical, _dpi);
    }
}
