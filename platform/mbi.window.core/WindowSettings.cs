using System;

namespace mbi.window.core
{
    /// <summary>
    /// The window's settings: the five values its Settings sheet (F) shows and keeps, W-S6 part 5b's model (#961). They
    /// are the look, the theme, how long banners stay, and whether the sidebar is on and the side pane open when the
    /// window starts. The model does not change: each <c>With...</c> method returns a new one with one value changed,
    /// and two settings are equal when all five values are. <see cref="Install"/> holds the values the window has at
    /// install, and <see cref="Reset"/> gives them back. Nothing saves the settings yet, and nothing reads them: a
    /// later task draws the sheet and keeps them per user.
    /// </summary>
    public sealed class WindowSettings : IEquatable<WindowSettings>
    {
        /// <summary>
        /// How many seconds a banner stays before it closes by itself
        /// (<see cref="BannerTime.CloseAfterEightSeconds"/>): the study mock's value, the stage-4 reference sheet's row
        /// F3.6 (#961). It is the study session's own, not the owner's, and is to be measured again on the real build.
        /// </summary>
        public const int BannerCloseSeconds = 8;

        /// <summary>Makes the window's settings.</summary>
        /// <param name="look">The packs the window is drawn in: the Look row, F3.3.</param>
        /// <param name="theme">
        /// Whether the window follows Office's theme, or is light or dark: the Theme row, F3.1.
        /// </param>
        /// <param name="banners">How long a banner stays: the Banners row, F3.6.</param>
        /// <param name="sidebarAtStart">Whether the sidebar is on when the window starts.</param>
        /// <param name="sidePaneAtStart">Whether the side pane is open when the window starts.</param>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="look"/> is not one of <see cref="WindowLook"/>, <paramref name="theme"/> is not one of
        /// <see cref="WindowThemeChoice"/>, or <paramref name="banners"/> is not one of <see cref="BannerTime"/>.
        /// </exception>
        public WindowSettings(WindowLook look, WindowThemeChoice theme, BannerTime banners, bool sidebarAtStart,
            bool sidePaneAtStart)
        {
            if (!Enum.IsDefined(typeof(WindowLook), look))
                throw new ArgumentOutOfRangeException(nameof(look), look, "The window's look is Clay or Mint.");
            if (!Enum.IsDefined(typeof(WindowThemeChoice), theme))
                throw new ArgumentOutOfRangeException(nameof(theme), theme,
                    "The window's theme is System, Light or Dark.");
            if (!Enum.IsDefined(typeof(BannerTime), banners))
                throw new ArgumentOutOfRangeException(nameof(banners), banners,
                    "A banner stays until it is closed, or closes by itself.");
            Look = look;
            Theme = theme;
            Banners = banners;
            SidebarAtStart = sidebarAtStart;
            SidePaneAtStart = sidePaneAtStart;
        }

        /// <summary>The packs the window is drawn in: the Look row, F3.3.</summary>
        public WindowLook Look { get; }

        /// <summary>
        /// Whether the window follows Office's theme, or is light or dark: the Theme row, F3.1.
        /// </summary>
        public WindowThemeChoice Theme { get; }

        /// <summary>How long a banner stays: the Banners row, F3.6.</summary>
        public BannerTime Banners { get; }

        /// <summary>Whether the sidebar is on when the window starts.</summary>
        public bool SidebarAtStart { get; }

        /// <summary>Whether the side pane is open when the window starts.</summary>
        public bool SidePaneAtStart { get; }

        /// <summary>
        /// The values the window has today, so a user who never opens Settings sees no change: what the Window
        /// section's Reset row puts back (<see cref="Reset"/>). The source of each value stands beside it.
        /// </summary>
        public static WindowSettings Install { get; } = new WindowSettings(
            // The window's pack is Clay: Oxygen rule app-window-follows-claude, decision 0029, cited in WindowTheme's
            // summary.
            WindowLook.Clay,
            // The window opens in Office's light or dark (WindowTheme.ForStart, Oxygen decision 0027).
            WindowThemeChoice.System,
            // Today only the banner's × closes it (PageArea.CloseBanner).
            BannerTime.StayUntilClosed,
            // WidthShare starts with the sidebar on.
            true,
            // WidthShare starts with the side pane closed.
            false);

        /// <summary>The same settings with another look, and the other four values kept.</summary>
        /// <param name="look">The look.</param>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="look"/> is not one of <see cref="WindowLook"/>.
        /// </exception>
        public WindowSettings WithLook(WindowLook look)
        {
            return new WindowSettings(look, Theme, Banners, SidebarAtStart, SidePaneAtStart);
        }

        /// <summary>The same settings with another theme, and the other four values kept.</summary>
        /// <param name="theme">Whether the window follows Office's theme, or is light or dark.</param>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="theme"/> is not one of <see cref="WindowThemeChoice"/>.
        /// </exception>
        public WindowSettings WithTheme(WindowThemeChoice theme)
        {
            return new WindowSettings(Look, theme, Banners, SidebarAtStart, SidePaneAtStart);
        }

        /// <summary>The same settings with another time for banners, and the other four values kept.</summary>
        /// <param name="banners">How long a banner stays.</param>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="banners"/> is not one of <see cref="BannerTime"/>.
        /// </exception>
        public WindowSettings WithBanners(BannerTime banners)
        {
            return new WindowSettings(Look, Theme, banners, SidebarAtStart, SidePaneAtStart);
        }

        /// <summary>
        /// The same settings with the sidebar on or off when the window starts, and the other four values kept.
        /// </summary>
        /// <param name="sidebarAtStart">Whether the sidebar is on when the window starts.</param>
        public WindowSettings WithSidebarAtStart(bool sidebarAtStart)
        {
            return new WindowSettings(Look, Theme, Banners, sidebarAtStart, SidePaneAtStart);
        }

        /// <summary>
        /// The same settings with the side pane open or closed when the window starts, and the other four values kept.
        /// </summary>
        /// <param name="sidePaneAtStart">Whether the side pane is open when the window starts.</param>
        public WindowSettings WithSidePaneAtStart(bool sidePaneAtStart)
        {
            return new WindowSettings(Look, Theme, Banners, SidebarAtStart, sidePaneAtStart);
        }

        /// <summary>
        /// The settings as they were at install (<see cref="Install"/>), as the Window section's Reset row says: "Puts
        /// the window's settings back as they were at install".
        /// </summary>
        public WindowSettings Reset()
        {
            return Install;
        }

        /// <summary>Whether two settings have the same five values.</summary>
        public static bool operator ==(WindowSettings left, WindowSettings right)
        {
            return ReferenceEquals(left, null) ? ReferenceEquals(right, null) : left.Equals(right);
        }

        /// <summary>Whether two settings differ in a value.</summary>
        public static bool operator !=(WindowSettings left, WindowSettings right)
        {
            return !(left == right);
        }

        /// <summary>Whether the other settings have the same five values.</summary>
        /// <param name="other">The other settings, or null.</param>
        public bool Equals(WindowSettings other)
        {
            return !ReferenceEquals(other, null)
                && Look == other.Look
                && Theme == other.Theme
                && Banners == other.Banners
                && SidebarAtStart == other.SidebarAtStart
                && SidePaneAtStart == other.SidePaneAtStart;
        }

        /// <summary>Whether the object is settings with the same five values.</summary>
        /// <param name="obj">The object, or null.</param>
        public override bool Equals(object obj)
        {
            return Equals(obj as WindowSettings);
        }

        /// <summary>A hash from the five values.</summary>
        public override int GetHashCode()
        {
            unchecked
            {
                int hash = (int)Look;
                hash = hash * 31 + (int)Theme;
                hash = hash * 31 + (int)Banners;
                hash = hash * 31 + (SidebarAtStart ? 1 : 0);
                return hash * 31 + (SidePaneAtStart ? 1 : 0);
            }
        }
    }
}
