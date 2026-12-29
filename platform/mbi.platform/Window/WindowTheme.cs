using System;
using System.Drawing;
using mbi.platform.designsystem;
using mbi.platform.drawing;
using mbi.window.core;
using Oxygen.Tokens;

namespace mbi.platform.window
{
    /// <summary>
    /// The colours the window's frame, top row (A) and status line (E) are drawn in: one Oxygen pack's roles
    /// (oxygen.json, v0.1.0, #626), each translucent role laid over what is under it, because GDI+ fills opaque. The
    /// window's pack is Clay (Oxygen rule <c>app-window-follows-claude</c>, decision 0029). A Windows contrast theme
    /// takes Windows' own colours instead (<see cref="Contrast"/>), as the profile keeps contrast themes native (section 3).
    /// Which role each part takes is listed on W-S6 part 1's reference sheet (#306). This holds the frame's roles; the
    /// parts that later stages draw add theirs.
    /// </summary>
    public sealed class WindowTheme
    {
        private WindowTheme(string name, bool isDark, bool isContrast, Color background, Color foreground, Color glyph,
            Color mutedForeground, Color inactiveForeground, Color border, Color hover, Color pressed, Color hoverForeground,
            Color closeHover, Color closeHoverForeground, Color focus, Color iconForeground, Color iconHover,
            Color iconDisabled, DrawingPalette drawing)
        {
            Name = name;
            IsDark = isDark;
            IsContrast = isContrast;
            Background = background;
            Foreground = foreground;
            Glyph = glyph;
            MutedForeground = mutedForeground;
            InactiveForeground = inactiveForeground;
            Border = border;
            Hover = hover;
            Pressed = pressed;
            HoverForeground = hoverForeground;
            CloseHover = closeHover;
            CloseHoverForeground = closeHoverForeground;
            Focus = focus;
            IconForeground = iconForeground;
            IconHover = iconHover;
            IconDisabled = iconDisabled;
            Drawing = drawing;
        }

        /// <summary>Makes the window's colours from one of Oxygen's packs.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="pack"/> is null.</exception>
        public static WindowTheme From(Pack pack)
        {
            if (pack == null) throw new ArgumentNullException(nameof(pack));
            var t = new WinFormsColors(pack.Colors);
            Color bg = t.Background;
            Color tertiary = Over(bg, t.TertiaryForeground);
            return new WindowTheme(
                pack.Id,
                PackColours.IsDark(pack),
                false,
                bg,
                Over(bg, t.Foreground),
                // A3's glyphs: Claude gives no caption, so Windows' own (owner's source rule, #306 -7800605080): the title
                // bar guide draws them in the primary text colour, and in the tertiary one while the window is inactive.
                Over(bg, t.Foreground),
                Over(bg, t.MutedForeground),
                tertiary,
                Over(bg, t.Border),
                Over(bg, t.Accent),
                // Pressed takes accent too, as Supabase's toggle (toggle.tsx@86c813ec:10): the owner's answer to
                // question 13 (#306 -7796198447).
                Over(bg, t.Accent),
                // The glyph over a hovered or pressed button: the active glyph colour, also in an inactive window, since
                // the pack has no accent-foreground role (#678, gate round 1).
                Over(bg, t.Foreground),
                Over(bg, t.Destructive),
                Over(Over(bg, t.Destructive), t.DestructiveForeground),
                Over(bg, t.Ring),
                // The icons in A and B at rest: Supabase's text-foreground-lighter (CollapseButton.tsx@86c813ec:37-48),
                // which its compat.css@86c813ec:17 maps to tertiary-foreground.
                tertiary,
                // Under the pointer or pressed: Supabase's hover:text-foreground-light, which compat.css@86c813ec:16 maps
                // to muted-foreground.
                Over(bg, t.MutedForeground),
                // Inactive: the rest colour at half opacity, as Supabase's Button and toggle draw a disabled one
                // (disabled:opacity-50, Button.tsx@86c813ec:108, toggle.tsx@86c813ec:10).
                Over(bg, Color.FromArgb(128, tertiary)),
                // A module's drawing canvases (T6a, #1167): the pack's palette, as DrawingPalettes names its roles.
                DrawingPalettes.From(pack))
            {
                // B2's avatar: Supabase's AvatarFallback fill, bg-surface-100 (avatar.tsx@86c813ec:36-41), which
                // compat.css@86c813ec:29 maps to card (#807, 2c).
                AvatarFill = Over(bg, t.Card),
                // C's banners, empty state and skeleton (W-S6 part 3, #903).
                Page = PageColours.From(pack),
                // A module's choice rows, such as Cage's pile type (#1299 part c).
                Choice = ChoiceRowColours.From(pack),
            };
        }

        /// <summary>
        /// Windows' own colours, for a contrast theme: the window draws nothing of the pack's while one is on.
        /// </summary>
        public static WindowTheme Contrast()
        {
            return new WindowTheme(
                "contrast", false, true,
                SystemColors.Window,
                SystemColors.WindowText,
                SystemColors.WindowText,
                SystemColors.WindowText,
                SystemColors.GrayText,
                SystemColors.WindowText,
                SystemColors.Highlight,
                SystemColors.Highlight,
                SystemColors.HighlightText,
                SystemColors.Highlight,
                SystemColors.HighlightText,
                SystemColors.WindowText,
                // The icons: WindowText at rest, HighlightText over Highlight under the pointer, GrayText when inactive.
                SystemColors.WindowText,
                SystemColors.HighlightText,
                SystemColors.GrayText,
                DrawingPalettes.Contrast())
            {
                // B2's avatar: Windows' own window colour, ringed in WindowText.
                AvatarFill = SystemColors.Window,
                Page = PageColours.Contrast(),
                Choice = ChoiceRowColours.Contrast(),
            };
        }

        /// <summary>
        /// The window's colours for what the user chose in Settings › Appearance (W-S6 part 5b, #961): the Look row
        /// (F3.3) gives the pack family, and the Theme row (F3.1) its light or dark pack. A Windows contrast theme comes
        /// first, whatever the choices (the profile, section 3, as for <see cref="ForStart"/>). Theme Light and Dark take
        /// the look's light or dark pack, whatever Office's theme is. Theme System is Office's theme (Oxygen decision
        /// 0012, as the stage-4 reference sheet row F3.1 cites it): the window follows Office until the user changes it
        /// in Settings › Appearance (the owner's answer, #717), and Office's light or dark is read from the signals as
        /// <see cref="ForStart"/> reads it. Mint is Oxygen's <c>supabase</c> packs and Clay its <c>clay</c> packs.
        /// </summary>
        /// <param name="look">The packs the window is drawn in: Clay's (<c>clay</c>) or Mint's (<c>supabase</c>).</param>
        /// <param name="theme">
        /// Whether the window follows Office's theme (<see cref="WindowThemeChoice.System"/>), or is light or dark of
        /// its own.
        /// </param>
        /// <param name="highContrast">Whether a Windows contrast theme is on.</param>
        /// <param name="officeUiTheme">
        /// Office's <c>UI Theme</c> value, or null when there is none. Read for Theme System.
        /// </param>
        /// <param name="windowsAppsLight">
        /// Whether Windows gives apps its light mode (<c>AppsUseLightTheme</c>). Read for Theme System, where Office is
        /// set to its system setting or gives no known value.
        /// </param>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="look"/> is not one of <see cref="WindowLook"/>, or <paramref name="theme"/> is not one of
        /// <see cref="WindowThemeChoice"/>. Both are checked before <paramref name="highContrast"/>.
        /// </exception>
        public static WindowTheme ForSettings(WindowLook look, WindowThemeChoice theme, bool highContrast,
            int? officeUiTheme, bool windowsAppsLight)
        {
            if (!Enum.IsDefined(typeof(WindowLook), look))
                throw new ArgumentOutOfRangeException(nameof(look), look, "The window's look is Clay or Mint.");
            if (!Enum.IsDefined(typeof(WindowThemeChoice), theme))
                throw new ArgumentOutOfRangeException(nameof(theme), theme,
                    "The window's theme is System, Light or Dark.");
            if (highContrast) return Contrast();
            bool dark;
            switch (theme)
            {
                case WindowThemeChoice.Light: dark = false; break;
                case WindowThemeChoice.Dark: dark = true; break;
                default: dark = SystemIsDark(officeUiTheme, windowsAppsLight); break;
            }
            Pack pack;
            switch (look)
            {
                case WindowLook.Mint:
                    pack = dark ? PackRegistry.SupabaseDark : PackRegistry.SupabaseLight;
                    break;
                default:
                    pack = dark ? PackRegistry.ClayDark : PackRegistry.ClayLight;
                    break;
            }
            return From(pack);
        }

        /// <summary>
        /// The window's colours when it opens. A Windows contrast theme comes first (the profile, section 3). Otherwise the
        /// window follows Excel's light or dark (Oxygen decision 0027; the owner's answer, #306 -7806971430): Office's
        /// Black and Dark Gray open Clay dark, White and Colorful open Clay light, and «Use system setting» opens in
        /// Windows' app mode. Office's <c>UI Theme</c> values are not documented by Microsoft
        /// (docs/stationx/facts-ui-build.md section 2.6); 0 Colorful, 3 Dark Gray, 4 Black and 5 White are from a Microsoft
        /// Q&amp;A answer (learn.microsoft.com/en-us/answers/questions/104915). No source gives «Use system setting» a
        /// number, so a missing value and every other value take Windows' app mode rather than an invented one.
        /// </summary>
        /// <param name="highContrast">Whether a Windows contrast theme is on.</param>
        /// <param name="officeUiTheme">Office's <c>UI Theme</c> value, or null when there is none.</param>
        /// <param name="windowsAppsLight">Whether Windows gives apps its light mode (<c>AppsUseLightTheme</c>).</param>
        public static WindowTheme ForStart(bool highContrast, int? officeUiTheme, bool windowsAppsLight)
        {
            return ForSettings(WindowLook.Clay, WindowThemeChoice.System, highContrast, officeUiTheme, windowsAppsLight);
        }

        /// <summary>
        /// Whether a window whose theme is System is dark: Office's Black (4) and Dark Gray (3) are, its White (5) and
        /// Colorful (0) are not, and «Use system setting», a missing value and every other value take Windows' app mode.
        /// <see cref="ForStart"/> gives the values' sources.
        /// </summary>
        private static bool SystemIsDark(int? officeUiTheme, bool windowsAppsLight)
        {
            switch (officeUiTheme)
            {
                case 3:
                case 4: return true;
                case 0:
                case 5: return false;
                default: return !windowsAppsLight;
            }
        }

        /// <summary>The pack's id ("clay.dark"), or "contrast".</summary>
        public string Name { get; }

        /// <summary>The pinned pack this theme was made from, or null for the contrast theme: the one lookup from a theme to
        /// its pack.</summary>
        /// <exception cref="InvalidOperationException">A theme that is not the contrast one names no pinned pack.</exception>
        public Pack Pack
        {
            get
            {
                if (IsContrast) return null;
                foreach (Pack p in PackRegistry.All)
                    if (p.Id == Name) return p;
                throw new InvalidOperationException("No pinned pack is named '" + Name + "'.");
            }
        }

        /// <summary>Whether the pack is a dark one.</summary>
        public bool IsDark { get; }

        /// <summary>Whether these are Windows' contrast colours: hover and press then also swap the words to HighlightText.</summary>
        public bool IsContrast { get; }

        /// <summary>C's colours: its banners, empty state and skeleton (W-S6 part 3, #903).</summary>
        public PageColours Page { get; private set; }

        /// <summary>A module's choice rows' colours (<see cref="ChoiceRow"/>, #1299 part c).</summary>
        public ChoiceRowColours Choice { get; private set; }

        /// <summary>
        /// The colours a module's drawing canvases are drawn in: <see cref="DrawingPalettes.From(Pack)"/> of the pack, or
        /// <see cref="DrawingPalettes.Contrast"/> in a contrast theme (#149; T6a, #1167).
        /// </summary>
        internal DrawingPalette Drawing { get; }

        /// <summary>
        /// The icons in A and B at rest: <c>tertiary-foreground</c> over the background (the source is cited where
        /// <see cref="From"/> sets it). In a contrast theme, WindowText.
        /// </summary>
        public Color IconForeground { get; }

        /// <summary>
        /// The icons in A and B under the pointer or pressed: <c>muted-foreground</c> over the background. In a contrast
        /// theme, HighlightText over Highlight.
        /// </summary>
        public Color IconHover { get; }

        /// <summary>
        /// An inactive icon: the rest colour at half opacity. In a contrast theme, GrayText.
        /// </summary>
        public Color IconDisabled { get; }

        /// <summary>
        /// <c>ring</c> over the background: the keyboard focus ring, 2 DIP inset at offset 0, the rule shared with the
        /// canvas (#149 -7800403240). In a contrast theme, WindowText.
        /// </summary>
        public Color Focus { get; }

        /// <summary><c>background</c>: the top row's and the status line's fill.</summary>
        public Color Background { get; }

        /// <summary><c>foreground</c>: the words the parts draw.</summary>
        public Color Foreground { get; }

        /// <summary>A3's glyphs while the window is active.</summary>
        public Color Glyph { get; }

        /// <summary><c>foreground-muted</c>: the status line's words.</summary>
        public Color MutedForeground { get; }

        /// <summary><c>foreground-lighter</c> (tertiary-foreground): A3's glyphs while the window is not active.</summary>
        public Color InactiveForeground { get; }

        /// <summary><c>border</c> over the background: the line under the top row and over the status line.</summary>
        public Color Border { get; }

        /// <summary>
        /// The window's 1-pixel edge that Windows 11 draws (<c>DWMWA_BORDER_COLOR</c>): the border, as the owner chose
        /// (#306 -7769626550).
        /// </summary>
        public Color Edge => Border;

        /// <summary><c>accent</c> over the background: a button under the pointer.</summary>
        public Color Hover { get; }

        /// <summary><c>accent</c> over the background: a button while it is pressed (question 13).</summary>
        public Color Pressed { get; }

        /// <summary>
        /// A3's minimise and maximise glyph over <see cref="Hover"/> or <see cref="Pressed"/>: the pack's glyph colour, or
        /// HighlightText over Windows' Highlight in a contrast theme.
        /// </summary>
        public Color HoverForeground { get; }

        /// <summary>
        /// <c>card</c> over the background: the fill of B2's avatar, Supabase's <c>bg-surface-100</c>. In a contrast theme,
        /// Window.
        /// </summary>
        public Color AvatarFill { get; private set; }

        /// <summary><c>destructive</c>: Close's fill under the pointer (titlebar-design: Close turns red).</summary>
        public Color CloseHover { get; }

        /// <summary><c>destructive-foreground</c>: Close's glyph under the pointer.</summary>
        public Color CloseHoverForeground { get; }

        private static Color Over(Color under, Color over) => PackColours.Over(under, over);
    }
}
