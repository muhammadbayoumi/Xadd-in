using System;
using System.Collections.Generic;
using System.IO;
using System.Security;
using mbi.platform.window;
using mbi.window.core;
using Xunit;

namespace Platform.Tests.Window
{
    /// <summary>
    /// The signals the window's colours start from (design-shell.md, "One signal source": one test per stored value),
    /// read through a fake of the user's registry hive. No real registry is read.
    /// </summary>
    public class ThemeSignalSourceTests
    {
        private const string Policy = ThemeSignalSource.OfficePolicyKey;
        private const string User = ThemeSignalSource.OfficeUserKey;
        private const string Personalize = ThemeSignalSource.PersonalizeKey;

        [Fact]
        public void Twenty_changes_read_each_value_again_but_warn_once_per_value_per_window()
        {
            var hive = new Hive();
            hive.Throws[Policy + "|UI Theme"] = new SecurityException();
            hive.Throws[User + "|UI Theme"] = new SecurityException();
            hive.Throws[Personalize + "|AppsUseLightTheme"] = new SecurityException();
            var source = hive.Source();
            for (int i = 0; i < 20; i++) source.ThemeFor(WindowSettings.Install);
            Assert.Equal(60, hive.Asked.Count);
            Assert.Equal(3, hive.Logged.Count);
            hive.Source().ThemeFor(WindowSettings.Install);
            Assert.Equal(6, hive.Logged.Count);
            hive.Throws.Clear();
            hive.Values[User + "|UI Theme"] = 4;
            Assert.Equal(4, source.OfficeUiTheme());
        }

        private sealed class Hive
        {
            public readonly Dictionary<string, object> Values = new Dictionary<string, object>();
            public readonly Dictionary<string, Exception> Throws = new Dictionary<string, Exception>();
            public readonly List<string> Asked = new List<string>();
            public readonly List<Tuple<string, Exception>> Logged = new List<Tuple<string, Exception>>();

            public object Read(string key, string name)
            {
                Asked.Add(key + "|" + name);
                Exception ex;
                if (Throws.TryGetValue(key + "|" + name, out ex)) throw ex;
                object v;
                return Values.TryGetValue(key + "|" + name, out v) ? v : null;
            }

            public ThemeSignalSource Source(bool highContrast = false) =>
                new ThemeSignalSource(Read, () => highContrast, (m, e) => Logged.Add(Tuple.Create(m, e)));
        }

        [Theory]
        [InlineData(WindowLook.Clay, WindowThemeChoice.System, false, 4, 1, "clay.dark")]
        [InlineData(WindowLook.Mint, WindowThemeChoice.System, false, 5, 0, "supabase.light")]
        [InlineData(WindowLook.Mint, WindowThemeChoice.Dark, false, 5, 1, "supabase.dark")]
        [InlineData(WindowLook.Mint, WindowThemeChoice.Dark, true, 5, 1, null)]
        [InlineData(WindowLook.Mbi, WindowThemeChoice.System, false, 5, 0, "mbi.light")]
        [InlineData(WindowLook.Mbi, WindowThemeChoice.System, false, 4, 1, "mbi.dark")]
        [InlineData(WindowLook.Mbi, WindowThemeChoice.Light, false, 4, 0, "mbi.light")]
        [InlineData(WindowLook.Mbi, WindowThemeChoice.Dark, false, 5, 1, "mbi.dark")]
        [InlineData(WindowLook.Mbi, WindowThemeChoice.Dark, true, 5, 1, null)]
        public void The_theme_follows_the_choices_and_the_signals_as_they_are_now(WindowLook look, WindowThemeChoice theme, bool contrast, int office, int apps, string pack)
        {
            var hive = new Hive();
            ThemeSignalSource source = hive.Source(contrast);
            hive.Values[User + "|UI Theme"] = office;
            hive.Values[Personalize + "|AppsUseLightTheme"] = apps;
            WindowTheme now = source.ThemeFor(WindowSettings.Install.WithLook(look).WithTheme(theme));
            Assert.Equal(contrast, now.IsContrast);
            Assert.Equal(pack, now.Pack?.Id);
            // Each call reads them again.
            if (look != WindowLook.Mbi || theme != WindowThemeChoice.System || pack != "mbi.dark") return;
            hive.Values[User + "|UI Theme"] = 5;
            Assert.Equal("mbi.light", source.ThemeFor(WindowSettings.Install).Pack.Id);
        }

        [Fact]
        public void The_start_theme_matches_the_install_settings()
        {
            // Office's theme as it can be stored, one it does not know, and none.
            foreach (object office in new object[] { null, 0, 1, 3, 4, 5, 6, 7, 99, "4" })
                foreach (object apps in new object[] { null, 0, 1 })
                    foreach (bool contrast in new[] { false, true })
                    {
                        var hive = new Hive();
                        hive.Values[User + "|UI Theme"] = office;
                        hive.Values[Personalize + "|AppsUseLightTheme"] = apps;
                        WindowTheme before = hive.Source(contrast).StartTheme(), now = hive.Source(contrast).ThemeFor(WindowSettings.Install);
                        Assert.Equal(before.IsContrast, now.IsContrast);
                        Assert.Same(before.Pack, now.Pack);
                    }
        }

        [Fact]
        public void No_settings_give_no_theme() => Assert.Throws<ArgumentNullException>(() => new Hive().Source().ThemeFor(null));

        [Fact]
        public void The_policy_key_comes_before_the_user_s_own()
        {
            var hive = new Hive();
            hive.Values[Policy + "|UI Theme"] = 4;
            hive.Values[User + "|UI Theme"] = 5;
            Assert.Equal(4, hive.Source().OfficeUiTheme());
        }

        [Fact]
        public void The_user_s_key_answers_when_the_policy_holds_none()
        {
            var hive = new Hive();
            hive.Values[User + "|UI Theme"] = 3;
            Assert.Equal(3, hive.Source().OfficeUiTheme());
            Assert.Equal(new[] { Policy + "|UI Theme", User + "|UI Theme" }, hive.Asked);
        }

        [Fact]
        public void No_UI_Theme_in_either_key_is_none()
        {
            Assert.Null(new Hive().Source().OfficeUiTheme());
        }

        [Theory]
        [InlineData("4")]
        [InlineData(4L)]
        public void A_UI_Theme_that_is_not_a_DWORD_counts_as_none(object stored)
        {
            var hive = new Hive();
            hive.Values[Policy + "|UI Theme"] = stored;
            hive.Values[User + "|UI Theme"] = 0;
            Assert.Equal(0, hive.Source().OfficeUiTheme());
        }

        [Fact]
        public void A_policy_key_that_cannot_be_read_is_logged_and_the_user_s_key_answers()
        {
            var hive = new Hive();
            var denied = new SecurityException("denied");
            hive.Throws[Policy + "|UI Theme"] = denied;
            hive.Values[User + "|UI Theme"] = 5;
            Assert.Equal(5, hive.Source().OfficeUiTheme());
            Assert.Single(hive.Logged);
            Assert.Same(denied, hive.Logged[0].Item2);
            Assert.Contains("ThemeSignalSource", hive.Logged[0].Item1);
            Assert.Contains("SecurityException", hive.Logged[0].Item1);
        }

        public static IEnumerable<object[]> Unreadable()
        {
            yield return new object[] { new SecurityException("s") };
            yield return new object[] { new UnauthorizedAccessException("u") };
            yield return new object[] { new IOException("io") };
        }

        [Theory]
        [MemberData(nameof(Unreadable))]
        public void Each_unreadable_key_counts_as_no_value_and_is_logged(Exception ex)
        {
            var hive = new Hive();
            hive.Throws[Policy + "|UI Theme"] = ex;
            hive.Throws[User + "|UI Theme"] = ex;
            hive.Throws[Personalize + "|AppsUseLightTheme"] = ex;
            ThemeSignalSource source = hive.Source();
            Assert.Null(source.OfficeUiTheme());
            Assert.True(source.AppsUseLightTheme());
            Assert.Equal(3, hive.Logged.Count);
            Assert.All(hive.Logged, l => Assert.Same(ex, l.Item2));
            Assert.All(hive.Logged, l => Assert.Contains(ex.GetType().Name, l.Item1));
        }

        [Fact]
        public void Another_exception_is_not_swallowed()
        {
            var hive = new Hive();
            hive.Throws[Policy + "|UI Theme"] = new InvalidOperationException("bug");
            Assert.Throws<InvalidOperationException>(() => hive.Source().OfficeUiTheme());
        }

        [Fact]
        public void AppsUseLightTheme_0_is_dark()
        {
            var hive = new Hive();
            hive.Values[Personalize + "|AppsUseLightTheme"] = 0;
            Assert.False(hive.Source().AppsUseLightTheme());
        }

        [Fact]
        public void AppsUseLightTheme_1_is_light()
        {
            var hive = new Hive();
            hive.Values[Personalize + "|AppsUseLightTheme"] = 1;
            Assert.True(hive.Source().AppsUseLightTheme());
        }

        [Fact]
        public void A_missing_AppsUseLightTheme_is_light_Windows_default()
        {
            Assert.True(new Hive().Source().AppsUseLightTheme());
        }

        [Fact]
        public void An_AppsUseLightTheme_that_is_not_a_DWORD_is_light()
        {
            var hive = new Hive();
            hive.Values[Personalize + "|AppsUseLightTheme"] = "0";
            Assert.True(hive.Source().AppsUseLightTheme());
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void The_contrast_flag_is_Windows_own(bool on)
        {
            Assert.Equal(on, new Hive().Source(on).HighContrast());
        }

        [Fact]
        public void The_window_s_start_theme_is_made_from_the_three_signals()
        {
            var hive = new Hive();
            hive.Values[User + "|UI Theme"] = 4;
            hive.Values[Personalize + "|AppsUseLightTheme"] = 1;
            Assert.Equal("mbi.dark", hive.Source().StartTheme().Name);
            Assert.Equal("contrast", hive.Source(true).StartTheme().Name);
        }

        [Fact]
        public void Every_argument_is_needed()
        {
            Func<string, string, object> read = (k, n) => null;
            Func<bool> contrast = () => false;
            Action<string, Exception> log = (m, e) => { };
            Assert.Throws<ArgumentNullException>(() => new ThemeSignalSource(null, contrast, log));
            Assert.Throws<ArgumentNullException>(() => new ThemeSignalSource(read, null, log));
            Assert.Throws<ArgumentNullException>(() => new ThemeSignalSource(read, contrast, null));
        }
    }
}
