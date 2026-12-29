using System;
using System.Reflection;
using mbi.window.core;
using Xunit;

namespace Window.Core.Tests
{
    /// <summary>
    /// The window's settings, W-S6 part 5b's model (#961): the values the window has at install, which are what it does
    /// today; what a With... method changes and keeps; and when two settings are equal. Nothing reads or saves the
    /// settings yet.
    /// </summary>
    public class WindowSettingsTests
    {
        // Settings other than Install's in every value.
        private static readonly WindowSettings Other = new WindowSettings(
            WindowLook.Mint, WindowThemeChoice.Dark, BannerTime.CloseByItself, false, true, SidebarCollapse.Icons);

        // Settings whose sidebar is on and whose side pane is open: the two booleans alike, where Install's differ.
        private static readonly WindowSettings BothOn = new WindowSettings(
            WindowLook.Mint, WindowThemeChoice.Dark, BannerTime.CloseByItself, true, true, SidebarCollapse.Icons);

        // The ArgumentOutOfRangeException that a constructor or method called by reflection threw.
        private static ArgumentOutOfRangeException RefusalOf(Action call)
        {
            return Assert.IsType<ArgumentOutOfRangeException>(
                Assert.Throws<TargetInvocationException>(call).InnerException);
        }

        // The settings with one value changed to Other's, by the With... method of that value. From Install the new
        // value is a new one, as the two differ in every value.
        private static WindowSettings Changed(WindowSettings settings, string value)
        {
            switch (value)
            {
                case "Look":
                    return settings.WithLook(Other.Look);
                case "Theme":
                    return settings.WithTheme(Other.Theme);
                case "Banners":
                    return settings.WithBanners(Other.Banners);
                case "SidebarAtStart":
                    return settings.WithSidebarAtStart(Other.SidebarAtStart);
                case "SidePaneAtStart":
                    return settings.WithSidePaneAtStart(Other.SidePaneAtStart);
                case "Collapse":
                    return settings.WithCollapse(Other.Collapse);
                default:
                    throw new ArgumentOutOfRangeException(nameof(value), value,
                        "No value of the settings has this name.");
            }
        }

        [Fact]
        public void Install_is_mbi_System_banners_stay_sidebar_on_side_pane_closed_collapse_hidden()
        {
            WindowSettings install = WindowSettings.Install;

            Assert.Equal(WindowLook.Mbi, install.Look);
            Assert.Equal(WindowThemeChoice.System, install.Theme);
            Assert.Equal(BannerTime.StayUntilClosed, install.Banners);
            Assert.True(install.SidebarAtStart);
            Assert.False(install.SidePaneAtStart);
            Assert.Equal(SidebarCollapse.Hidden, install.Collapse);
        }

        // The arguments are the first test's in WidthShareTests: the first of the six windows the parts page draws.
        [Fact]
        public void Install_matches_WidthShare_at_start()
        {
            var share = new WidthShare(1280, 280, 280);

            Assert.Equal(WindowSettings.Install.SidebarAtStart, share.SidebarOn);
            Assert.Equal(WindowSettings.Install.SidePaneAtStart, share.SidePaneOpen);
            Assert.Equal(WindowSettings.Install.Collapse, share.Collapse);
        }

        [Fact]
        public void The_constructor_keeps_each_value()
        {
            var settings = new WindowSettings(
                WindowLook.Mint, WindowThemeChoice.Dark, BannerTime.CloseByItself, false, true, SidebarCollapse.Icons);

            Assert.Equal(WindowLook.Mint, settings.Look);
            Assert.Equal(WindowThemeChoice.Dark, settings.Theme);
            Assert.Equal(BannerTime.CloseByItself, settings.Banners);
            Assert.False(settings.SidebarAtStart);
            Assert.True(settings.SidePaneAtStart);
            Assert.Equal(SidebarCollapse.Icons, settings.Collapse);
        }

        // An undefined value is one that no enum has, as (WindowLook)7. The constructor is called by reflection, so
        // that one case can make any of its four enum arguments undefined.
        [Theory]
        [InlineData(0, "look")]
        [InlineData(1, "theme")]
        [InlineData(2, "banners")]
        [InlineData(5, "collapse")]
        public void The_constructor_refuses_an_undefined_value(int argument, string parameter)
        {
            ConstructorInfo constructor = typeof(WindowSettings).GetConstructor(new[]
            {
                typeof(WindowLook), typeof(WindowThemeChoice), typeof(BannerTime), typeof(bool), typeof(bool),
                typeof(SidebarCollapse)
            });
            Assert.NotNull(constructor);
            // Install's values, with the enum argument at one place made undefined.
            object[] args =
            {
                WindowLook.Mbi, WindowThemeChoice.System, BannerTime.StayUntilClosed, true, false,
                SidebarCollapse.Hidden
            };
            args[argument] = Enum.ToObject(constructor.GetParameters()[argument].ParameterType, 7);

            ArgumentOutOfRangeException error = RefusalOf(() => constructor.Invoke(args));

            Assert.Equal(parameter, error.ParamName);
        }

        [Theory]
        [InlineData("Look")]
        [InlineData("Theme")]
        [InlineData("Banners")]
        [InlineData("SidebarAtStart")]
        [InlineData("SidePaneAtStart")]
        [InlineData("Collapse")]
        public void Each_With_changes_its_value_and_keeps_the_others(string changed)
        {
            WindowSettings install = WindowSettings.Install;

            WindowSettings settings = Changed(install, changed);

            Assert.Equal(changed == "Look" ? Other.Look : install.Look, settings.Look);
            Assert.Equal(changed == "Theme" ? Other.Theme : install.Theme, settings.Theme);
            Assert.Equal(changed == "Banners" ? Other.Banners : install.Banners, settings.Banners);
            Assert.Equal(changed == "SidebarAtStart" ? Other.SidebarAtStart : install.SidebarAtStart,
                settings.SidebarAtStart);
            Assert.Equal(changed == "SidePaneAtStart" ? Other.SidePaneAtStart : install.SidePaneAtStart,
                settings.SidePaneAtStart);
            Assert.Equal(changed == "Collapse" ? Other.Collapse : install.Collapse, settings.Collapse);
        }

        // From Install the theory above cannot tell a With... that sets both booleans from one that sets its own:
        // the sidebar turned off gives the side pane's own value, and the pane opened the sidebar's. From settings
        // whose two are alike, each change leaves the other as it was.
        [Fact]
        public void WithSidebarAtStart_changes_the_sidebar_only()
        {
            WindowSettings settings = BothOn.WithSidebarAtStart(false);

            Assert.False(settings.SidebarAtStart);
            Assert.True(settings.SidePaneAtStart);
        }

        [Fact]
        public void WithSidePaneAtStart_changes_the_side_pane_only()
        {
            WindowSettings settings = BothOn.WithSidePaneAtStart(false);

            Assert.True(settings.SidebarAtStart);
            Assert.False(settings.SidePaneAtStart);
        }

        // From Install Each_With_changes_its_value_and_keeps_the_others cannot tell a With... that sets the collapse
        // mode back to Hidden from one that keeps it, as it expects the kept mode to be Install's, Hidden. From
        // settings whose mode is Icons, each change of another value leaves it Icons.
        [Theory]
        [InlineData("Look")]
        [InlineData("Theme")]
        [InlineData("Banners")]
        [InlineData("SidebarAtStart")]
        [InlineData("SidePaneAtStart")]
        public void Each_other_With_keeps_the_collapse_mode(string changed)
        {
            WindowSettings start = WindowSettings.Install.WithCollapse(SidebarCollapse.Icons);

            WindowSettings settings = Changed(start, changed);

            Assert.Equal(SidebarCollapse.Icons, settings.Collapse);
        }

        // Each With... method of an enum value refuses an undefined one, as the constructor does. The methods are
        // called by reflection, so that one case can give any of the four an undefined value of its own type.
        [Theory]
        [InlineData("WithLook", "look")]
        [InlineData("WithTheme", "theme")]
        [InlineData("WithBanners", "banners")]
        [InlineData("WithCollapse", "collapse")]
        public void Each_With_refuses_an_undefined_value(string method, string parameter)
        {
            MethodInfo with = typeof(WindowSettings).GetMethod(method);
            Assert.NotNull(with);
            object undefined = Enum.ToObject(with.GetParameters()[0].ParameterType, 7);

            ArgumentOutOfRangeException error = RefusalOf(
                () => with.Invoke(WindowSettings.Install, new[] { undefined }));

            Assert.Equal(parameter, error.ParamName);
        }

        [Theory]
        [InlineData(WindowLook.Clay)]
        [InlineData(WindowLook.Mint)]
        [InlineData(WindowLook.Mbi)]
        public void Reset_gives_the_install_values_back(WindowLook look)
        {
            var changed = new WindowSettings(
                look, WindowThemeChoice.Dark, BannerTime.CloseByItself, false, true, SidebarCollapse.Icons);

            Assert.Equal(WindowSettings.Install, changed.Reset());
        }

        [Fact]
        public void Settings_with_the_same_values_are_equal_and_hash_alike()
        {
            var first = new WindowSettings(
                WindowLook.Mint, WindowThemeChoice.Dark, BannerTime.CloseByItself, false, true, SidebarCollapse.Icons);
            var second = new WindowSettings(
                WindowLook.Mint, WindowThemeChoice.Dark, BannerTime.CloseByItself, false, true, SidebarCollapse.Icons);

            Assert.Equal(first, second);
            Assert.True(first.Equals((object)second));
            Assert.True(first == second);
            Assert.False(first != second);
            Assert.Equal(first.GetHashCode(), second.GetHashCode());
        }

        [Theory]
        [InlineData("Look")]
        [InlineData("Theme")]
        [InlineData("Banners")]
        [InlineData("SidebarAtStart")]
        [InlineData("SidePaneAtStart")]
        [InlineData("Collapse")]
        public void Settings_that_differ_in_one_value_are_not_equal(string changed)
        {
            WindowSettings settings = Changed(WindowSettings.Install, changed);

            Assert.True(WindowSettings.Install != settings, changed);
            Assert.False(WindowSettings.Install.Equals(settings), changed);
            Assert.False(settings.Equals(WindowSettings.Install), changed);
            Assert.False(WindowSettings.Install.Equals((object)settings), changed);
        }

        [Fact]
        public void Null_is_equal_only_to_null()
        {
            Assert.False(WindowSettings.Install == null);
            Assert.False(null == WindowSettings.Install);
            Assert.True(null == (WindowSettings)null);
            Assert.False(WindowSettings.Install.Equals(null));
            Assert.True(WindowSettings.Install != null);
            Assert.True(null != WindowSettings.Install);
            Assert.False(null != (WindowSettings)null);
        }

        [Fact]
        public void The_banner_time_is_eight_seconds()
        {
            Assert.Equal(8, WindowSettings.BannerCloseSeconds);
        }
    }
}
