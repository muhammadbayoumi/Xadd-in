using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;
using mbi.platform.hosting;

namespace mbi.platform.window
{
    /// <summary>
    /// The renderer of the window's own tool strips (A1 now; B1a with W-S6 part 2b): Windows' own
    /// <see cref="ToolStripProfessionalRenderer"/>, given the theme's colours through its colour table (profile section 3:
    /// native controls, customised, never rebuilt; #181's map, rows A1, B1a). It draws flat fills with no gradient, no grip
    /// and no border, a 2 DIP focus ring, and each icon in the colour of its state. Its corners are square: WinForms rounds
    /// no corner it does not own-draw (profile section 3). Ported from W-S6 part 1's reviewed mock
    /// (<c>claude/ws6-p1-stage4-mock</c> 1bbc653, design rounds 3 and 4), with only what the drawn strips use.
    /// </summary>
    internal sealed class WindowRenderer : ToolStripProfessionalRenderer
    {
        private readonly WindowTheme _theme;
        private readonly Func<int> _dpi;
        private readonly bool _dropDownEdge;

        /// <summary>
        /// Raised as an item's icon is drawn, with where it went: its left edge in its strip's coordinates. B1b lines its
        /// icon column up with B1a's this way, from where WinForms actually lays B1a's icons out (#1027).
        /// </summary>
        internal event Action<ToolStripItem, int> IconPlaced;

        /// <summary>
        /// Raised as an item's words are drawn, with where their box starts in its strip's coordinates, drawn with the
        /// strip's own text format: B1b starts its rows' words there (#1027).
        /// </summary>
        internal event Action<ToolStripItem, int> WordsPlaced;

        /// <summary>
        /// The tag of a menu item whose words take the pack's destructive colour while it is active; over the hover, the
        /// lighter red (G1's Delete).
        /// </summary>
        internal static readonly object Destructive = new object();

        /// <param name="theme">The colours.</param>
        /// <param name="dpi">
        /// The strip's DPI now, as its owner holds it: a strip's own <c>DeviceDpi</c> stays 96 for a Per Monitor v2 form in
        /// Excel (SP-S2, #131; IShellWindowApi), so the renderer never reads it.
        /// </param>
        /// <exception cref="ArgumentNullException"><paramref name="theme"/> or <paramref name="dpi"/> is null.</exception>
        public WindowRenderer(WindowTheme theme, Func<int> dpi) : this(theme, dpi, new WindowColorTable(theme), false)
        {
        }

        // A drop-down whose fills are another table's, as C's choice menu (W-S6 part 3, #903): the same words, icons and
        // focus, and the table's MenuBorder as its edge (Supabase DropdownMenu's border; #940's gate, adversary SHOULD-1).
        internal WindowRenderer(WindowTheme theme, Func<int> dpi, ProfessionalColorTable table) : this(theme, dpi, table, true)
        {
        }

        private WindowRenderer(WindowTheme theme, Func<int> dpi, ProfessionalColorTable table, bool dropDownEdge) : base(table)
        {
            _theme = theme ?? throw new ArgumentNullException(nameof(theme));
            _dpi = dpi ?? throw new ArgumentNullException(nameof(dpi));
            _dropDownEdge = dropDownEdge;
            RoundedEdges = false;
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            // The window's strips draw no border of their own: the parts' edges are their places'. A drop-down drawn from
            // another table, as C's choice menu, draws its edge in that table's MenuBorder.
            if (_dropDownEdge && e.ToolStrip is ToolStripDropDown) base.OnRenderToolStripBorder(e);
        }

        // D1's overflow button (#900 stage 4): the professional renderer fills it with its own gradient, white on a dark
        // pack. Here it is flat in the strip's colour, hovered as a button is, with Lucide's chevrons-right in the icon
        // colour: its own sign, not D2's ⌄ (#900 stage 5, could 9).
        protected override void OnRenderOverflowButtonBackground(ToolStripItemRenderEventArgs e)
        {
            ToolStripItem item = e.Item;
            Color fill = item.Pressed ? _theme.Pressed : item.Selected ? _theme.Hover : _theme.Background;
            using (var brush = new SolidBrush(fill)) e.Graphics.FillRectangle(brush, 0, 0, item.Width, item.Height);
            Color colour = item.Selected || item.Pressed ? _theme.IconHover : _theme.IconForeground;
            using (Bitmap chevrons = LucideIcons.Draw("chevrons-right", colour, _dpi()))
                e.Graphics.DrawImage(chevrons, (item.Width - chevrons.Width) / 2, (item.Height - chevrons.Height) / 2, chevrons.Width, chevrons.Height);
        }

        // A checked menu item (G5's open tab, G6's place and Expand; #900): Lucide's check, or a bullet for one of a
        // choice's items (a radio, AccessibleRole.RadioButton), in the words' colour, in place of Windows' black mark.
        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            if (!(e.Item is ToolStripMenuItem))
            {
                base.OnRenderItemCheck(e);
                return;
            }
            ToolStripItem item = e.Item;
            Color colour = !item.Enabled ? _theme.InactiveForeground : item.Selected || item.Pressed ? _theme.HoverForeground : _theme.Foreground;
            Rectangle r = e.ImageRectangle;
            if (item.AccessibleRole == AccessibleRole.RadioButton)
            {
                int d = Math.Max(2, DpiScale.ToPixels(6, _dpi()));
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var brush = new SolidBrush(colour))
                    e.Graphics.FillEllipse(brush, r.X + (r.Width - d) / 2f, r.Y + (r.Height - d) / 2f, d, d);
                return;
            }
            using (Bitmap check = LucideIcons.Draw("check", colour, _dpi()))
                e.Graphics.DrawImage(check, r.X + (r.Width - check.Width) / 2, r.Y + (r.Height - check.Height) / 2, check.Width, check.Height);
        }

        // A2.3's export split (#1191): Supabase's outline button, a 1-pixel border in the border role, the pack's hover or
        // press fill under the part pointed at, and a 1-pixel line between its words and its chevron; the chevron is Lucide's
        // chevron-down, as A2.1's ⌄ and B2's are, in the colour of its part's state. Ported from #1194's mock-up
        // (claude/ws6-1191-mock cd6595c9). A main part that cannot act takes no fill (ExportSplit.MainActive).
        protected override void OnRenderSplitButtonBackground(ToolStripItemRenderEventArgs e)
        {
            var split = (ToolStripSplitButton)e.Item;
            var export = split as ExportSplit;
            bool mainActive = export == null || export.MainActive;
            // Windows tells only that the button is pointed at or selected; which part, the button keeps (ExportSplit). A
            // keyboard selection, with no pointer on the chevron, is the main part's.
            bool pointerOnChevron = export != null ? export.PointerOnChevron : split.DropDownButtonSelected;
            SplitPart part = SplitFill(split.Enabled, mainActive, split.Selected && !pointerOnChevron, split.ButtonPressed,
                split.Selected && pointerOnChevron, split.DropDownButtonPressed);
            bool onChevron = part == SplitPart.Chevron || part == SplitPart.ChevronPressed;
            if (part != SplitPart.None)
            {
                Rectangle area = part == SplitPart.Main || part == SplitPart.MainPressed ? split.ButtonBounds : split.DropDownButtonBounds;
                bool pressed = part == SplitPart.MainPressed || part == SplitPart.ChevronPressed;
                using (var fill = new SolidBrush(pressed ? _theme.Pressed : _theme.Hover)) e.Graphics.FillRectangle(fill, area);
            }
            using (var pen = new Pen(_theme.Border))
            {
                e.Graphics.DrawRectangle(pen, 0, 0, split.Width - 1, split.Height - 1);
                int x = split.DropDownButtonBounds.Left;
                e.Graphics.DrawLine(pen, x, 0, x, split.Height - 1);
            }
            Rectangle arrow = split.DropDownButtonBounds;
            Color colour = !split.Enabled ? _theme.IconDisabled : onChevron ? _theme.IconHover : _theme.IconForeground;
            using (Bitmap chevron = LucideIcons.Draw("chevron-down", colour, _dpi()))
                e.Graphics.DrawImage(chevron, arrow.X + (arrow.Width - chevron.Width) / 2, arrow.Y + (arrow.Height - chevron.Height) / 2,
                    chevron.Width, chevron.Height);
            DrawFocus(e, _theme, _dpi());
        }

        /// <summary>Which part of a split takes a fill, and whether the press's or the hover's.</summary>
        internal enum SplitPart
        {
            None,
            Main,
            MainPressed,
            Chevron,
            ChevronPressed,
        }

        /// <summary>
        /// The part of a split button under the pointer or pressed that takes a fill: none while the button is disabled; the
        /// chevron's part whenever the pointer or a press is on it; else the main part, only while its command can act.
        /// </summary>
        internal static SplitPart SplitFill(bool enabled, bool mainActive, bool mainSelected, bool mainPressed,
            bool chevronSelected, bool chevronPressed)
        {
            if (!enabled) return SplitPart.None;
            if (chevronSelected || chevronPressed) return chevronPressed ? SplitPart.ChevronPressed : SplitPart.Chevron;
            if (!mainActive || !(mainSelected || mainPressed)) return SplitPart.None;
            return mainPressed ? SplitPart.MainPressed : SplitPart.Main;
        }

        protected override void OnRenderButtonBackground(ToolStripItemRenderEventArgs e)
        {
            base.OnRenderButtonBackground(e);
            DrawFocus(e, _theme, _dpi());
        }

        /// <summary>
        /// Keyboard focus: a 2 DIP ring in the pack's ring role round the selected item while its strip has the focus,
        /// inset at offset 0 (WCAG 2.2, 2.4.7 and 1.4.11; the rule shared with the canvas, #149 -7800403240). Under the
        /// pointer alone, the hover fill shows without the ring.
        /// <para>
        /// The window's strips draw it (<see cref="WindowRenderer"/>), and so does the status line round a status item's
        /// button (<c>StatusLine.LineRenderer</c>), from this one place. Its width is read at the <paramref name="dpi"/> the
        /// strip's owner holds, as every strip's is, never from the strip's own.
        /// </para>
        /// </summary>
        internal static void DrawFocus(ToolStripItemRenderEventArgs e, WindowTheme theme, int dpi)
        {
            if (!e.Item.Selected || e.ToolStrip == null || !e.ToolStrip.Focused) return;
            int width = Math.Max(1, DpiScale.ToPixels(2, dpi));
            using (var pen = new Pen(theme.Focus, width) { Alignment = PenAlignment.Inset })
                e.Graphics.DrawRectangle(pen, 0, 0, e.Item.Width, e.Item.Height);
        }

        // The icon of an item under the pointer or pressed, an enabled one's: drawn in IconHover (Supabase's CollapseButton),
        // or HighlightText over Highlight in a contrast theme (WCAG 2.2, 1.4.11), from this one place for the window's strips
        // and the status line's items. It returns false, and draws nothing, for any other item: its caller draws the icon as
        // it is, in the rest or inactive colour it was made in (LucideIcons), so the grey copy WinForms makes for a disabled
        // item is never drawn.
        internal static bool DrawIconHover(ToolStripItemImageRenderEventArgs e, WindowTheme theme)
        {
            Image image = e.Item.Image;
            if (image == null || !e.Item.Enabled || !(e.Item.Selected || e.Item.Pressed)) return false;
            Color c = theme.IconHover;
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
            return true;
        }

        protected override void OnRenderItemImage(ToolStripItemImageRenderEventArgs e)
        {
            Image image = e.Item.Image;
            if (image == null) return;
            if (!(e.Item is AccountButton)) IconPlaced?.Invoke(e.Item, e.Item.Bounds.Left + e.ImageRectangle.Left);
            if (e.Item is AccountButton account)
            {
                // B2's avatar is a picture of who is signed in, not an icon: it keeps its own colours under the pointer, and
                // its place tells the renderer where the words start.
                account.AvatarPlace = e.ImageRectangle;
                e.Graphics.DrawImage(image, e.ImageRectangle);
                return;
            }
            if (DrawIconHover(e, _theme)) return;
            e.Graphics.DrawImage(image, e.ImageRectangle);
        }

        // An inactive item's words, drawn here for the window's strips and the status line's items: WinForms' base renderer
        // swaps them to SystemColors.GrayText whatever TextColor says (#691: a colour from outside the pack). The pack's
        // inactive colour is drawn instead; UI Automation still reports the item disabled. In a contrast theme
        // InactiveForeground is GrayText, Windows' own.
        // One prefix rule for both: where the words' format hides the prefix, the ampersand is turned off as well, so an
        // ampersand in a module's words is never drawn as an underline.
        internal static void DrawInactiveWords(ToolStripItemTextRenderEventArgs e, WindowTheme theme)
        {
            TextFormatFlags format = e.TextFormat;
            if ((format & TextFormatFlags.HidePrefix) == TextFormatFlags.HidePrefix) format |= TextFormatFlags.NoPrefix;
            TextRenderer.DrawText(e.Graphics, e.Text, e.TextFont, e.TextRectangle, theme.InactiveForeground, format);
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            if (e.Item is AccountButton account)
            {
                DrawAccountWords(e, account);
                return;
            }
            WordsPlaced?.Invoke(e.Item, e.Item.Bounds.Left + e.TextRectangle.Left);
            // A2.3's main part that cannot act draws its words inactive while its chevron still opens the menu (#1191).
            if (!e.Item.Enabled || (e.Item is ExportSplit export && !export.MainActive))
            {
                DrawInactiveWords(e, _theme);
                return;
            }
            // Over a hovered or pressed fill the words take the theme's hover foreground: the pack's foreground, or HighlightText
            // over Highlight in a contrast theme, decided once in WindowTheme (#823's gate, architecture round 1).
            e.TextColor = e.Item.Selected || e.Item.Pressed ? _theme.HoverForeground : _theme.Foreground;
            // A menu's line that is not a command (G4.1, who is signed in; G6's «Move to») is muted. A destructive item
            // (G1's Delete) keeps the destructive colour at rest and takes the lighter red over the hover, so its words stay
            // at 4.5:1 on the menu's fill (#968).
            if (e.Item is ToolStripLabel && e.Item.Owner is ToolStripDropDown) e.TextColor = _theme.MutedForeground;
            else if (ReferenceEquals(e.Item.Tag, Destructive))
                e.TextColor = e.Item.Selected || e.Item.Pressed ? _theme.Page.StopTextHover : _theme.Page.StopText;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            if (!(e.Item is AccountButton account))
            {
                base.OnRenderArrow(e);
                return;
            }
            // B2's ⌄ (#807): Lucide's chevron-down, B2.1's glyph in #267's list, at the row's end (Supabase's example puts it
            // ml-auto, sidebar.mdx@86c813ec:620), in the colour of the button's state like every icon here.
            Rectangle place = ChevronPlace(account);
            Color colour = !account.Enabled ? _theme.IconDisabled
                : account.Selected || account.Pressed ? _theme.IconHover : _theme.IconForeground;
            using (Bitmap chevron = LucideIcons.Draw("chevron-down", colour, _dpi()))
                e.Graphics.DrawImage(chevron, place.X, place.Y, chevron.Width, chevron.Height);
        }

        // B2's words, one line, ending in an ellipsis before the ⌄ when they do not fit; the tooltip holds them whole. Inactive,
        // they take the pack's inactive colour, as every inactive item's words do here (#691).
        private void DrawAccountWords(ToolStripItemTextRenderEventArgs e, AccountButton account)
        {
            if (account.Compact) return;
            int left = account.AvatarPlace.Right + DpiScale.ToPixels(AccountButton.WordsGap, _dpi());
            int right = ChevronPlace(account).Left - DpiScale.ToPixels(AccountButton.ChevronGap, _dpi());
            var bounds = new Rectangle(left, 0, Math.Max(0, right - left), account.Height);
            Color colour = !account.Enabled ? _theme.InactiveForeground
                : account.Selected || account.Pressed ? _theme.HoverForeground : _theme.Foreground;
            TextRenderer.DrawText(e.Graphics, e.Text, e.TextFont, bounds, colour,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis
                | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        }

        // The ⌄'s square: an icon's 16, its right edge the button's right padding in from the end, centred in the height.
        private Rectangle ChevronPlace(AccountButton account)
        {
            int size = DpiScale.ToPixels(LucideIcons.Size, _dpi());
            int x = account.Width - account.Padding.Right - size;
            return new Rectangle(x, (account.Height - size) / 2, size, size);
        }
    }

    /// <summary>The colour table: every fill the professional renderer asks of a strip and its buttons, from the theme's roles.</summary>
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

        // D1's open tab and an open panel's toggle are raised, as Claude's pill is (oxygen#7, buttons.md, row D1): the
        // pressed fill, held.
        public override Color ButtonCheckedHighlight => _t.Pressed;
        public override Color ButtonCheckedGradientBegin => _t.Pressed;
        public override Color ButtonCheckedGradientMiddle => _t.Pressed;
        public override Color ButtonCheckedGradientEnd => _t.Pressed;
        public override Color ButtonCheckedHighlightBorder => _t.Pressed;
        public override Color CheckBackground => _t.Pressed;
        public override Color CheckSelectedBackground => _t.Pressed;
        public override Color CheckPressedBackground => _t.Pressed;

        public override Color GripDark => _t.Background;
        public override Color GripLight => _t.Background;
        public override Color SeparatorDark => _t.Border;
        public override Color SeparatorLight => _t.Border;
    }
}
