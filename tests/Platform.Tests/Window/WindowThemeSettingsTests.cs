using System;
using mbi.platform.window;
using mbi.window.core;
using Oxygen.Tokens;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>
    /// The theme the user's choices in Settings › Appearance give the window, W-S6 part 5b (#961, #1041): what
    /// <see cref="WindowTheme.ForSettings"/> makes of the Look row (F3.3), the Theme row (F3.1) and Windows' and
    /// Office's signals, and that <see cref="WindowTheme.ForStart"/> is its Look = Clay, Theme = System case. A theme
    /// is told by its pack's id (<see cref="WindowTheme.Name"/>), and an expected pack is one of
    /// <see cref="PackRegistry"/>'s, never a typed id.
    /// </summary>
    public class WindowThemeSettingsTests
    {
        // The pack a look is drawn in: Mint is Oxygen's supabase family and Clay its clay one (WindowLook's summary).
        private static Pack PackOf(WindowLook look, bool dark)
        {
            if (look == WindowLook.Mint) return dark ? PackRegistry.SupabaseDark : PackRegistry.SupabaseLight;
            return dark ? PackRegistry.ClayDark : PackRegistry.ClayLight;
        }

        // Office is Black and Windows' apps are dark: against these and against the Theme row, a contrast theme still wins.
        [Theory]
        [InlineData(WindowLook.Clay, WindowThemeChoice.System)]
        [InlineData(WindowLook.Clay, WindowThemeChoice.Light)]
        [InlineData(WindowLook.Clay, WindowThemeChoice.Dark)]
        [InlineData(WindowLook.Mint, WindowThemeChoice.System)]
        [InlineData(WindowLook.Mint, WindowThemeChoice.Light)]
        [InlineData(WindowLook.Mint, WindowThemeChoice.Dark)]
        public void A_contrast_theme_wins_over_every_choice(WindowLook look, WindowThemeChoice theme)
        {
            WindowTheme colours = WindowTheme.ForSettings(look, theme, true, 4, false);

            Assert.True(colours.IsContrast);
            Assert.Equal(WindowTheme.Contrast().Name, colours.Name);
        }

        // Office Black (4) or White (5), with Windows' apps dark: a Light or Dark choice is the user's own, not Office's.
        [Theory]
        [InlineData(WindowLook.Clay, WindowThemeChoice.Light, 4)]
        [InlineData(WindowLook.Clay, WindowThemeChoice.Light, 5)]
        [InlineData(WindowLook.Clay, WindowThemeChoice.Dark, 4)]
        [InlineData(WindowLook.Clay, WindowThemeChoice.Dark, 5)]
        [InlineData(WindowLook.Mint, WindowThemeChoice.Light, 4)]
        [InlineData(WindowLook.Mint, WindowThemeChoice.Light, 5)]
        [InlineData(WindowLook.Mint, WindowThemeChoice.Dark, 4)]
        [InlineData(WindowLook.Mint, WindowThemeChoice.Dark, 5)]
        public void Light_and_Dark_take_the_look_s_pack_whatever_Office_says(WindowLook look,
            WindowThemeChoice theme, int officeUiTheme)
        {
            WindowTheme colours = WindowTheme.ForSettings(look, theme, false, officeUiTheme, false);

            Assert.Equal(PackOf(look, theme == WindowThemeChoice.Dark).Id, colours.Name);
        }

        // Office's UI Theme value (WindowPartsTests, Oxygen decision 0027): 0 Colorful, 3 Dark Gray, 4 Black, 5 White.
        // Windows' app mode gives the other answer each time, so only Office's value can give the expected pack.
        [Theory]
        [InlineData(WindowLook.Clay, 3, true)]  // Dark Gray
        [InlineData(WindowLook.Clay, 4, true)]  // Black
        [InlineData(WindowLook.Clay, 0, false)] // Colorful
        [InlineData(WindowLook.Clay, 5, false)] // White
        [InlineData(WindowLook.Mint, 3, true)]
        [InlineData(WindowLook.Mint, 4, true)]
        [InlineData(WindowLook.Mint, 0, false)]
        [InlineData(WindowLook.Mint, 5, false)]
        public void System_follows_Office_s_theme(WindowLook look, int officeUiTheme, bool dark)
        {
            WindowTheme colours = WindowTheme.ForSettings(look, WindowThemeChoice.System, false, officeUiTheme,
                !dark);

            Assert.Equal(PackOf(look, dark).Id, colours.Name);
        }

        // No source gives "Use system setting" a number, and 7 is none of Office's (ForStart's doc): Windows' app mode
        // decides, light for its light mode and dark for its dark one.
        [Theory]
        [InlineData(WindowLook.Clay, null, true)]
        [InlineData(WindowLook.Clay, null, false)]
        [InlineData(WindowLook.Clay, 7, true)]
        [InlineData(WindowLook.Clay, 7, false)]
        [InlineData(WindowLook.Mint, null, true)]
        [InlineData(WindowLook.Mint, null, false)]
        [InlineData(WindowLook.Mint, 7, true)]
        [InlineData(WindowLook.Mint, 7, false)]
        public void System_without_a_known_Office_value_follows_Windows_app_mode(WindowLook look, int? officeUiTheme,
            bool windowsAppsLight)
        {
            WindowTheme colours = WindowTheme.ForSettings(look, WindowThemeChoice.System, false, officeUiTheme,
                windowsAppsLight);

            Assert.Equal(PackOf(look, !windowsAppsLight).Id, colours.Name);
        }

        // Office Dark Gray while Windows' apps are light, Colorful while they are dark, no Office value in either app
        // mode, and a contrast theme: ForStart's answer is ForSettings' for Clay and System each time.
        [Theory]
        [InlineData(false, 3, true)]
        [InlineData(false, 0, false)]
        [InlineData(false, null, true)]
        [InlineData(false, null, false)]
        [InlineData(true, 5, true)]
        public void ForStart_is_Clay_and_System(bool highContrast, int? officeUiTheme, bool windowsAppsLight)
        {
            WindowTheme start = WindowTheme.ForStart(highContrast, officeUiTheme, windowsAppsLight);
            WindowTheme settings = WindowTheme.ForSettings(WindowLook.Clay, WindowThemeChoice.System, highContrast,
                officeUiTheme, windowsAppsLight);

            Assert.Equal(settings.Name, start.Name);
        }

        // An undefined value is one that no enum has, as (WindowLook)9. It is refused before the contrast theme is
        // looked at, so a contrast theme on does not hide it.
        [Theory]
        [InlineData("look", false)]
        [InlineData("look", true)]
        [InlineData("theme", false)]
        [InlineData("theme", true)]
        public void An_undefined_choice_is_refused(string undefined, bool highContrast)
        {
            WindowLook look = undefined == "look" ? (WindowLook)9 : WindowLook.Clay;
            WindowThemeChoice theme = undefined == "theme" ? (WindowThemeChoice)9 : WindowThemeChoice.System;

            ArgumentOutOfRangeException error = Assert.Throws<ArgumentOutOfRangeException>(
                () => WindowTheme.ForSettings(look, theme, highContrast, 4, true));

            Assert.Equal(undefined, error.ParamName);
        }
    }
}
