using Oxygen.Tokens;

namespace mbi.platform.designsystem
{
    /// <summary>
    /// The window's own neutral surfaces and blue controls. Keep these apart from the generated Oxygen packs.
    /// Surfaces are sampled from the desktop frame in both modes and the light Appearance dialog.
    /// Reuse the corresponding Clay status colours for warnings, errors and drawings.
    /// </summary>
    internal static class MbiPacks
    {
        internal static readonly Pack Light = Make(false);
        internal static readonly Pack Dark = Make(true);

        private static Pack Make(bool dark)
        {
            Pack source = dark ? PackRegistry.ClayDark : PackRegistry.ClayLight;
            ThemeColors status = source.Colors;
            uint paper = dark ? 0xFF191919 : 0xFFFFFFFF;
            uint ink = dark ? 0xFFF2F2F2 : 0xFF202020;
            uint surface = dark ? 0xFF252525 : 0xFFFFFFFF;
            uint field = dark ? 0xFF303030 : 0xFFF3F3F3;
            uint quiet = dark ? 0xFFAEAEAE : 0xFF636363;
            uint dim = dark ? 0xFFA1A1A1 : 0xFF707070;
            uint blue = dark ? 0xFF75B2FF : 0xFF317FDD;
            // A stronger blue behind small white text keeps it legible on hover and press.
            uint action = dark ? blue : 0xFF155BB5;
            uint onAction = dark ? 0xFF101010 : 0xFFFFFFFF;
            string mode = source.Appearance;
            return new Pack("mbi." + mode, "mbi", mode, mode, "system.mbi", source.ThemeLabelKey,
                new ThemeColors(
                    background: paper, foreground: ink, foregroundContrast: paper,
                    card: surface, popover: surface, secondary: surface,
                    // Over the sidebar this gives #404040 in dark and #e1e1e1 in light.
                    tertiary: dark ? 0x26FFFFFFu : 0x20323232u,
                    // PackVariables draws the sidebar at 40% muted over paper (#1f1f1f or #fafafa).
                    muted: dark ? 0xFF282828 : field, accent: dark ? 0x13FFFFFFu : 0x0D000000u,
                    mutedForeground: quiet, tertiaryForeground: dim,
                    primary: action, primaryForeground: onAction, field: field, controlRaised: dark ? 0xFF2A2A2A : surface,
                    warning: status.Warning, destructive: status.Destructive, info: status.Info, success: status.Success,
                    warningForeground: status.WarningForeground, destructiveForeground: status.DestructiveForeground,
                    infoForeground: status.InfoForeground, borderDestructive: status.BorderDestructive,
                    borderWarning: status.BorderWarning, borderInfo: blue, borderBrand: blue,
                    border: dark ? 0xFF303030 : 0xFFE5E5E5, input: dark ? 0xFF767676 : 0xFF969696,
                    borderControlHover: dim, ring: blue, brandLink: action, brandDefault: blue,
                    brand600: ink, brandFillForeground: onAction, brandFillIcon: onAction,
                    brand500: blue, brand400: blue, brand300: blue, brand200: blue,
                    warning600: status.Warning600, warning500: status.Warning500, warning400: status.Warning400,
                    warning300: status.Warning300, warning200: status.Warning200,
                    destructiveDefault: status.DestructiveDefault, destructive600: status.Destructive600,
                    destructive500: status.Destructive500, destructive400: status.Destructive400,
                    destructive300: status.Destructive300, destructive200: status.Destructive200));
        }
    }
}
