using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.window.core;
using mbiXaddin.PlatformBridge;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Platform.Tests.Hosting
{
    /// <summary>The host's window.json store (H1 task 4, #549; design 3.10).</summary>
    public sealed class ShellSettingsFileTests : IDisposable
    {
        private const string Module = "rebarx";
        private const string LayoutA = "0,0,1920x1080@96";
        private const string LayoutB = "0,0,2560x1440@144;2560,0,1920x1080@96";

        // Settings other than Install's in every value, so a read that took a value from the wrong name, or gave another
        // value Install's, shows.
        private static readonly WindowSettings Apart = new WindowSettings(
            WindowLook.Mint, WindowThemeChoice.Dark, BannerTime.CloseByItself, false, true, SidebarCollapse.Icons, false,
            new DrawingColours(DrawingColour.Ochre, DrawingColour.Teal, DrawingColour.Magenta));

        private readonly string _root = Path.Combine(Path.GetTempPath(), "mbi-shell-settings-" + Guid.NewGuid().ToString("N"));
        private readonly RecordingLog _log = new RecordingLog();
        private readonly ShellSettingsFile _store;

        public ShellSettingsFileTests() => _store = new ShellSettingsFile(_root, _log);

        public void Dispose()
        {
            if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
        }

        private string FilePath => Path.Combine(_root, Module, ShellSettingsFile.FileName);

        // The web window's own file, under no module.
        private string SharedPath => Path.Combine(_root, ShellSettingsFile.FileName);

        private void WriteShared(string text)
        {
            Directory.CreateDirectory(_root);
            File.WriteAllText(SharedPath, text);
        }

        private void WriteRaw(string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
            File.WriteAllText(FilePath, text);
        }

        private static WindowPlacementRecord Record(string layout, int x = 10, int y = 20, int w = 900, int h = 600, bool max = false, int dpi = 144) =>
            new WindowPlacementRecord(layout, new Rectangle(x, y, w, h), max, dpi);

        [Fact]
        public void A_write_then_a_read_gives_the_same_placement()
        {
            _store.WritePlacement(Module, Record(LayoutA, -1200, 35, 1000, 700, max: true, dpi: 120));

            var read = _store.ReadPlacement(Module, LayoutA);

            Assert.NotNull(read);
            Assert.Equal(LayoutA, read.LayoutKey);
            Assert.Equal(new Rectangle(-1200, 35, 1000, 700), read.Normal);
            Assert.True(read.Maximized);
            Assert.Equal(120, read.Dpi);
            Assert.Empty(_log.Warnings);
        }

        [Fact]
        public void Each_layout_reads_its_own_and_a_write_keeps_the_others()
        {
            _store.WritePlacement(Module, Record(LayoutA, x: 1));
            _store.WritePlacement(Module, Record(LayoutB, x: 2));

            Assert.Equal(1, _store.ReadPlacement(Module, LayoutA).Normal.X);
            Assert.Equal(2, _store.ReadPlacement(Module, LayoutB).Normal.X);
        }

        [Fact]
        public void A_second_write_for_a_layout_replaces_it()
        {
            _store.WritePlacement(Module, Record(LayoutA, x: 1));
            _store.WritePlacement(Module, Record(LayoutA, x: 7));

            Assert.Equal(7, _store.ReadPlacement(Module, LayoutA).Normal.X);
        }

        [Fact]
        public void A_layout_with_no_entry_reads_null()
        {
            _store.WritePlacement(Module, Record(LayoutA));

            Assert.Null(_store.ReadPlacement(Module, LayoutB));
            Assert.Null(_store.ReadPlacement(Module, null));
        }

        [Fact]
        public void Modules_keep_separate_files()
        {
            _store.WritePlacement(Module, Record(LayoutA, x: 1));
            _store.WritePlacement("stationx", Record(LayoutA, x: 2));

            Assert.Equal(1, _store.ReadPlacement(Module, LayoutA).Normal.X);
            Assert.Equal(2, _store.ReadPlacement("stationx", LayoutA).Normal.X);
        }

        [Fact]
        public void A_name_beside_placements_is_kept_by_a_write()
        {
            WriteRaw("{ \"sidebar\": { \"open\": true }, \"placements\": {} }");

            _store.WritePlacement(Module, Record(LayoutA));

            var root = JObject.Parse(File.ReadAllText(FilePath));
            Assert.True((bool)root["sidebar"]["open"]);
            Assert.NotNull(root["placements"][LayoutA]);
        }

        [Fact]
        public void A_missing_file_reads_null_without_a_warning()
        {
            Assert.Null(_store.ReadPlacement(Module, LayoutA));
            Assert.Empty(_log.Warnings);
        }

        [Theory]
        [InlineData("{")]
        [InlineData("[]")]
        [InlineData("\"x\"")]
        [InlineData("")]
        public void Damaged_json_reads_null_with_one_warning(string text)
        {
            WriteRaw(text);

            Assert.Null(_store.ReadPlacement(Module, LayoutA));
            Assert.Single(_log.Warnings);
        }

        [Theory]
        [InlineData("{ \"y\": 0, \"width\": 900, \"height\": 600, \"maximized\": false, \"dpi\": 96 }")]
        [InlineData("{ \"x\": \"0\", \"y\": 0, \"width\": 900, \"height\": 600, \"maximized\": false, \"dpi\": 96 }")]
        [InlineData("{ \"x\": 0, \"y\": 0, \"width\": 900, \"height\": 600, \"maximized\": 0, \"dpi\": 96 }")]
        [InlineData("{ \"x\": 0, \"y\": 0, \"width\": 900, \"height\": 600, \"maximized\": false }")]
        [InlineData("{ \"x\": 0, \"y\": 0, \"width\": 9999999999, \"height\": 600, \"maximized\": false, \"dpi\": 96 }")]
        [InlineData("{ \"x\": 0, \"y\": 0, \"width\": 0, \"height\": 600, \"maximized\": false, \"dpi\": 96 }")]
        [InlineData("{ \"x\": 0, \"y\": 0, \"width\": 900, \"height\": 600, \"maximized\": false, \"dpi\": 0 }")]
        [InlineData("{ \"x\": 99999999999999999999, \"y\": 0, \"width\": 900, \"height\": 600, \"maximized\": false, \"dpi\": 96 }")]
        [InlineData("{ \"x\": 0, \"y\": 0, \"width\": 900, \"height\": 600, \"maximized\": false, \"dpi\": -99999999999999999999 }")]
        [InlineData("{ \"x\": 0, \"width\": 900, \"height\": 600, \"maximized\": false, \"dpi\": 96 }")]
        [InlineData("{ \"x\": 0, \"y\": 0, \"height\": 600, \"maximized\": false, \"dpi\": 96 }")]
        [InlineData("{ \"x\": 0, \"y\": 0, \"width\": 900, \"maximized\": false, \"dpi\": 96 }")]
        [InlineData("{ \"x\": 0, \"y\": 0, \"width\": 900, \"height\": 600, \"dpi\": 96 }")]
        [InlineData("{ \"x\": 0, \"y\": 0, \"width\": 900, \"height\": 600, \"maximized\": null, \"dpi\": 96 }")]
        [InlineData("7")]
        public void A_damaged_or_unusable_entry_reads_null(string entry)
        {
            WriteRaw("{ \"placements\": { \"" + LayoutA + "\": " + entry + " } }");

            Assert.Null(_store.ReadPlacement(Module, LayoutA));
        }

        [Fact]
        public void A_damaged_file_is_replaced_on_write()
        {
            WriteRaw("{ not json");

            _store.WritePlacement(Module, Record(LayoutA, x: 3));

            Assert.Equal(3, _store.ReadPlacement(Module, LayoutA).Normal.X);
            Assert.NotNull(JObject.Parse(File.ReadAllText(FilePath)));
        }

        [Fact]
        public void A_placements_value_that_is_not_an_object_is_replaced_on_write()
        {
            WriteRaw("{ \"placements\": 5, \"keep\": 1 }");

            _store.WritePlacement(Module, Record(LayoutA, x: 4));

            Assert.Equal(4, _store.ReadPlacement(Module, LayoutA).Normal.X);
            Assert.Equal(1, (int)JObject.Parse(File.ReadAllText(FilePath))["keep"]);
        }

        [Fact]
        public void An_unusable_record_is_not_written()
        {
            _store.WritePlacement(Module, Record(LayoutA, x: 5));
            string before = File.ReadAllText(FilePath);
            _log.Warnings.Clear();

            _store.WritePlacement(Module, Record(LayoutA, w: 0));

            Assert.Equal(before, File.ReadAllText(FilePath));
            Assert.Single(_log.Warnings);
        }

        [Fact]
        public void A_null_record_is_refused()
        {
            Assert.Throws<ArgumentNullException>(() => _store.WritePlacement(Module, null));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData(".")]
        [InlineData("..")]
        [InlineData("a\\b")]
        [InlineData("a/b")]
        [InlineData("a:b")]
        public void A_module_id_that_is_not_one_folder_name_is_refused(string moduleId)
        {
            Assert.Throws<ArgumentException>(() => _store.ReadPlacement(moduleId, LayoutA));
            Assert.Throws<ArgumentException>(() => _store.WritePlacement(moduleId, Record(LayoutA)));
        }

        [Fact]
        public void The_constructor_refuses_null_arguments()
        {
            Assert.Throws<ArgumentNullException>(() => new ShellSettingsFile(null, _log));
            Assert.Throws<ArgumentNullException>(() => new ShellSettingsFile(_root, null));
        }

        [Fact]
        public void A_write_leaves_no_temp_file()
        {
            _store.WritePlacement(Module, Record(LayoutA));
            _store.WritePlacement(Module, Record(LayoutB));

            Assert.Equal(new[] { ShellSettingsFile.FileName }, ListNames());
        }

        [Fact]
        public void A_write_to_a_locked_file_warns_throws_nothing_and_leaves_no_temp()
        {
            _store.WritePlacement(Module, Record(LayoutA, x: 1));
            _log.Warnings.Clear();

            using (new FileStream(FilePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                _store.WritePlacement(Module, Record(LayoutA, x: 2));
            }

            Assert.NotEmpty(_log.Warnings);
            Assert.Equal(new[] { ShellSettingsFile.FileName }, ListNames());
            Assert.Equal(1, _store.ReadPlacement(Module, LayoutA).Normal.X);
        }

        [Fact]
        public void A_file_that_cannot_be_read_is_never_replaced_by_a_write()
        {
            _store.WritePlacement(Module, Record(LayoutA, x: 1));
            _log.Warnings.Clear();

            // Reads are denied but a delete or rename is shared, so a write that went on would swap in a file that has
            // lost layout A. It must not go on.
            using (new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.Delete))
            {
                _store.WritePlacement(Module, Record(LayoutB, x: 2));
            }

            Assert.Single(_log.Warnings);
            Assert.Equal(1, _store.ReadPlacement(Module, LayoutA).Normal.X);
            Assert.Null(_store.ReadPlacement(Module, LayoutB));
        }

        [Fact]
        public void A_write_that_cannot_replace_the_file_warns_and_leaves_no_temp()
        {
            _store.WritePlacement(Module, Record(LayoutA, x: 1));
            _log.Warnings.Clear();

            // Readable, so the write reaches the swap, which then fails: the file is open without delete sharing.
            using (new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                _store.WritePlacement(Module, Record(LayoutA, x: 2));
            }

            Assert.Single(_log.Warnings);
            Assert.Equal(new[] { ShellSettingsFile.FileName }, ListNames());
            Assert.Equal(1, _store.ReadPlacement(Module, LayoutA).Normal.X);
        }

        [Fact]
        public void A_read_of_a_locked_file_reads_null_with_a_warning()
        {
            _store.WritePlacement(Module, Record(LayoutA));

            using (new FileStream(FilePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                Assert.Null(_store.ReadPlacement(Module, LayoutA));
            }

            Assert.Single(_log.Warnings);
        }

        [Fact]
        public void No_warning_carries_the_file_path()
        {
            WriteRaw("{");
            _store.ReadPlacement(Module, LayoutA);
            using (new FileStream(FilePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                _store.WritePlacement(Module, Record(LayoutA));
            }

            Assert.NotEmpty(_log.Warnings);
            Assert.All(_log.Warnings, w => Assert.DoesNotContain(_root, w, StringComparison.OrdinalIgnoreCase));
        }

        // The window's settings (W-S6 part 5b, #961): the windowSettings entry of the shared file, which is
        // the web window's and no module's (#1969, 2.11).

        [Theory]
        [InlineData(WindowLook.Clay, "Clay")]
        [InlineData(WindowLook.Mint, "Mint")]
        [InlineData(WindowLook.Mbi, "Mbi")]
        public void A_settings_write_then_a_read_gives_the_same_settings(WindowLook look, string storedName)
        {
            var settings = Apart.WithLook(look);
            _store.ChangeWindowSettings(_ => settings);

            Assert.Equal(storedName, (string)JObject.Parse(File.ReadAllText(SharedPath))["windowSettings"]["look"]);
            Assert.Equal(settings, _store.ReadWindowSettings());
            Assert.Empty(_log.Warnings);
        }

        [Fact]
        public void Without_a_file_or_an_entry_the_settings_read_null_without_a_warning()
        {
            Assert.Null(_store.ReadWindowSettings());

            _store.WriteWindowPlacement(Record(LayoutA));

            Assert.Null(_store.ReadWindowSettings());
            Assert.Empty(_log.Warnings);
        }

        [Theory]
        [InlineData("{")]
        [InlineData("[]")]
        [InlineData("\"x\"")]
        [InlineData("")]
        public void Damaged_json_reads_null_settings_with_one_warning(string text)
        {
            WriteShared(text);

            Assert.Null(_store.ReadWindowSettings());
            Assert.Single(_log.Warnings);
        }

        [Theory]
        [InlineData("7")]
        [InlineData("[]")]
        [InlineData("\"x\"")]
        [InlineData("null")]
        public void An_entry_that_is_not_an_object_reads_null(string entry)
        {
            WriteShared("{ \"windowSettings\": " + entry + " }");

            Assert.Null(_store.ReadWindowSettings());
        }

        // A case names the value under test and gives the JSON the entry holds for it, or null where the entry lacks
        // it. The others are Apart's, as the file writes them.
        [Theory]
        [InlineData("look", null)]
        [InlineData("look", "\"Purple\"")]
        [InlineData("look", "\"mint\"")]
        [InlineData("look", "\"7\"")]
        [InlineData("look", "7")]
        [InlineData("look", "true")]
        [InlineData("look", "[]")]
        [InlineData("look", "{}")]
        [InlineData("theme", null)]
        [InlineData("theme", "\"Black\"")]
        [InlineData("theme", "\"2\"")]
        [InlineData("theme", "2")]
        [InlineData("banners", null)]
        [InlineData("banners", "\"Never\"")]
        [InlineData("banners", "\"1\"")]
        [InlineData("banners", "1")]
        [InlineData("sidebarAtStart", null)]
        [InlineData("sidebarAtStart", "\"false\"")]
        [InlineData("sidebarAtStart", "0")]
        [InlineData("sidePaneAtStart", null)]
        [InlineData("sidePaneAtStart", "\"true\"")]
        [InlineData("sidePaneAtStart", "1")]
        [InlineData("collapse", null)]
        [InlineData("collapse", "\"Shown\"")]
        [InlineData("collapse", "\"icons\"")]
        [InlineData("collapse", "1")]
        [InlineData("barColour", null)]
        [InlineData("barColour", "\"Red\"")]
        [InlineData("barColour", "\"teal\"")]
        [InlineData("barColour", "2")]
        [InlineData("spiralColour", null)]
        [InlineData("spiralColour", "\"Red\"")]
        [InlineData("spiralColour", "\"teal\"")]
        [InlineData("spiralColour", "2")]
        [InlineData("ringColour", null)]
        [InlineData("ringColour", "\"Red\"")]
        [InlineData("ringColour", "\"teal\"")]
        [InlineData("ringColour", "2")]
        public void A_value_missing_or_not_taken_is_the_install_value_and_the_others_are_kept(string name, string json)
        {
            var entry = new JObject
            {
                ["look"] = Apart.Look.ToString(),
                ["theme"] = Apart.Theme.ToString(),
                ["banners"] = Apart.Banners.ToString(),
                ["sidebarAtStart"] = Apart.SidebarAtStart,
                ["sidePaneAtStart"] = Apart.SidePaneAtStart,
                ["collapse"] = Apart.Collapse.ToString(),
                ["barColour"] = "Ochre",
                ["spiralColour"] = "Teal",
                ["ringColour"] = "Magenta",
            };
            entry.Remove(name);
            if (json != null) entry[name] = JToken.Parse(json);
            WriteShared(new JObject { ["windowSettings"] = entry }.ToString());

            WindowSettings read = _store.ReadWindowSettings();

            Assert.NotNull(read);
            Assert.Equal(name == "look" ? WindowSettings.Install.Look : Apart.Look, read.Look);
            Assert.Equal(name == "theme" ? WindowSettings.Install.Theme : Apart.Theme, read.Theme);
            Assert.Equal(name == "banners" ? WindowSettings.Install.Banners : Apart.Banners, read.Banners);
            Assert.Equal(name == "sidebarAtStart" ? WindowSettings.Install.SidebarAtStart : Apart.SidebarAtStart,
                read.SidebarAtStart);
            Assert.Equal(name == "sidePaneAtStart" ? WindowSettings.Install.SidePaneAtStart : Apart.SidePaneAtStart,
                read.SidePaneAtStart);
            Assert.Equal(name == "collapse" ? WindowSettings.Install.Collapse : Apart.Collapse, read.Collapse);
            Assert.Equal(name == "barColour" ? DrawingColour.Standard : DrawingColour.Ochre, read.Drawing.Bars);
            Assert.Equal(name == "spiralColour" ? DrawingColour.Standard : DrawingColour.Teal, read.Drawing.Spiral);
            Assert.Equal(name == "ringColour" ? DrawingColour.Standard : DrawingColour.Magenta, read.Drawing.Rings);
        }

        [Fact]
        public void A_settings_write_keeps_the_placements_and_other_names()
        {
            _store.WriteWindowPlacement(Record(LayoutA, x: 6));
            var file = JObject.Parse(File.ReadAllText(SharedPath));
            file["keep"] = 1;
            WriteShared(file.ToString());

            _store.ChangeWindowSettings(_ => Apart);

            Assert.Equal(6, _store.ReadWindowPlacement(LayoutA, Module).Normal.X);
            Assert.Equal(1, (int)JObject.Parse(File.ReadAllText(SharedPath))["keep"]);
        }

        [Fact]
        public void A_placement_write_keeps_the_settings()
        {
            _store.ChangeWindowSettings(_ => Apart);

            _store.WriteWindowPlacement(Record(LayoutA));

            Assert.Equal(Apart, _store.ReadWindowSettings());
        }

        [Fact]
        public void A_damaged_file_is_replaced_by_a_settings_write()
        {
            WriteShared("{ not json");

            _store.ChangeWindowSettings(_ => Apart);

            Assert.Equal(Apart, _store.ReadWindowSettings());
            Assert.NotNull(JObject.Parse(File.ReadAllText(SharedPath)));
        }

        [Fact]
        public void A_file_that_cannot_be_read_is_never_replaced_by_a_settings_write()
        {
            _store.WriteWindowPlacement(Record(LayoutA, x: 1));
            _log.Warnings.Clear();

            using (new FileStream(SharedPath, FileMode.Open, FileAccess.Read, FileShare.Delete))
            {
                _store.ChangeWindowSettings(_ => Apart);
            }

            Assert.Single(_log.Warnings);
            Assert.Equal(1, _store.ReadWindowPlacement(LayoutA, Module).Normal.X);
            Assert.Null(_store.ReadWindowSettings());
        }

        [Fact]
        public void A_settings_write_to_a_locked_file_warns_throws_nothing_and_leaves_no_temp()
        {
            _store.ChangeWindowSettings(_ => Apart);
            _log.Warnings.Clear();

            using (new FileStream(SharedPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                _store.ChangeWindowSettings(_ => WindowSettings.Install);
            }

            Assert.NotEmpty(_log.Warnings);
            Assert.Equal(new[] { ShellSettingsFile.FileName }, ListShared());
            Assert.Equal(Apart, _store.ReadWindowSettings());
        }

        [Fact]
        public void A_null_change_is_refused()
        {
            Assert.Throws<ArgumentNullException>(() => _store.ChangeWindowSettings(null));
        }

        [Fact]
        public void The_page_mark_defaults_off_and_round_trips()
        {
            WriteShared("""{"windowSettings":{"theme":"Dark"}}""");
            Assert.False(_store.ReadWindowSettings().PageBar);
            _store.ChangeWindowSettings(s => s.WithPageBar(true));
            var saved = JObject.Parse(File.ReadAllText(SharedPath))["windowSettings"];
            Assert.Equal("Dark", (string)saved["theme"]);
            Assert.True((bool)saved["pageBar"]);
            Assert.True(_store.ReadWindowSettings().PageBar);
            _store.ChangeWindowSettings(s => s.Reset());
            Assert.False(_store.ReadWindowSettings().PageBar);
        }

        [Fact]
        public void The_settings_are_written_by_their_names()
        {
            _store.ChangeWindowSettings(_ => Apart);

            var entry = (JObject)JObject.Parse(File.ReadAllText(SharedPath))["windowSettings"];
            Assert.Equal(WindowLook.Mint.ToString(), (string)entry["look"]);
            Assert.Equal(WindowThemeChoice.Dark.ToString(), (string)entry["theme"]);
            Assert.Equal(BannerTime.CloseByItself.ToString(), (string)entry["banners"]);
            Assert.False((bool)entry["sidebarAtStart"]);
            Assert.True((bool)entry["sidePaneAtStart"]);
            Assert.Equal(SidebarCollapse.Icons.ToString(), (string)entry["collapse"]);
        }

        // The shared place: one for the web window, whatever product is open in it.

        [Fact]
        public void The_shared_place_is_the_old_modules_until_the_window_has_one_of_its_own()
        {
            _store.WritePlacement("web", Record(LayoutA, x: 1));

            Assert.Equal(1, _store.ReadWindowPlacement(LayoutA, "web").Normal.X);
            Assert.False(File.Exists(SharedPath));

            _store.WriteWindowPlacement(Record(LayoutA, x: 2));

            Assert.Equal(2, _store.ReadWindowPlacement(LayoutA, "web").Normal.X);
            Assert.Equal(1, _store.ReadPlacement("web", LayoutA).Normal.X);
            Assert.Empty(_log.Warnings);
        }

        [Fact]
        public void A_layout_the_shared_file_lacks_comes_from_the_old_module()
        {
            _store.WriteWindowPlacement(Record(LayoutB, x: 2));
            _store.WritePlacement("web", Record(LayoutA, x: 1));

            Assert.Equal(1, _store.ReadWindowPlacement(LayoutA, "web").Normal.X);
            Assert.Null(_store.ReadWindowPlacement(null, "web"));
        }

        [Fact]
        public void A_damaged_shared_file_gives_the_old_modules_place_with_one_warning()
        {
            _store.WritePlacement("web", Record(LayoutA, x: 1));
            WriteShared("{");

            Assert.Equal(1, _store.ReadWindowPlacement(LayoutA, "web").Normal.X);
            Assert.Contains("what it kept is not used", Assert.Single(_log.Warnings));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData(".")]
        [InlineData("..")]
        [InlineData("a\\b")]
        [InlineData("a/b")]
        [InlineData("a:b")]
        public void A_wrong_old_module_is_refused_even_when_the_shared_file_answers(string moduleId)
        {
            _store.WriteWindowPlacement(Record(LayoutA));

            Assert.Throws<ArgumentException>(() => _store.ReadWindowPlacement(LayoutA, moduleId));
        }

        [Fact]
        public void A_shared_place_that_cannot_be_restored_is_not_written()
        {
            Assert.Throws<ArgumentNullException>(() => _store.WriteWindowPlacement(null));
            _store.WriteWindowPlacement(Record(LayoutA, w: 0));

            Assert.Single(_log.Warnings);
            Assert.False(File.Exists(SharedPath));
        }

        // A change: what the file holds now, with one thing changed.

        [Fact]
        public void A_window_that_opened_earlier_changes_its_one_value_and_puts_no_old_one_back()
        {
            var other = new ShellSettingsFile(_root, _log);
            _store.ReadWindowSettings();

            other.ChangeWindowSettings(s => s.WithLook(WindowLook.Mint));
            _store.ChangeWindowSettings(s => s.WithTheme(WindowThemeChoice.Dark));

            WindowSettings read = _store.ReadWindowSettings();
            Assert.Equal(WindowLook.Mint, read.Look);
            Assert.Equal(WindowThemeChoice.Dark, read.Theme);
        }

        [Fact]
        public void A_change_to_what_the_file_holds_writes_nothing()
        {
            WriteShared("{\"windowSettings\":{\"look\":\"Mint\"},   \"parts\":{\"paneOnLeft\":true}}");
            string before = File.ReadAllText(SharedPath);

            _store.ChangeWindowSettings(s => s.WithLook(WindowLook.Mint));
            _store.ChangeParts(p => new KeptParts(null, null, true));

            Assert.Equal(before, File.ReadAllText(SharedPath));
        }

        [Fact]
        public void Where_the_file_has_no_entry_every_answer_is_written()
        {
            _store.ChangeWindowSettings(s => s);
            _store.ChangeParts(p => p);

            Assert.Equal(WindowSettings.Install, _store.ReadWindowSettings());
            Assert.Equal(KeptParts.Install, _store.ReadParts());
        }

        [Fact]
        public void A_change_that_gives_null_or_throws_writes_nothing_and_leaves_the_file_free()
        {
            Assert.Throws<InvalidOperationException>(() => _store.ChangeWindowSettings(_ => null));
            Assert.Throws<InvalidOperationException>(() => _store.ChangeParts(_ => null));
            Assert.Throws<FormatException>(() => _store.ChangeWindowSettings(_ => throw new FormatException()));
            Assert.Throws<ArgumentNullException>(() => _store.ChangeParts(null));
            Assert.Empty(ListShared());

            // A turn still held would leave this one unwritten, with a warning.
            _store.ChangeWindowSettings(_ => Apart);

            Assert.Equal(Apart, _store.ReadWindowSettings());
            Assert.Empty(_log.Warnings);
        }

        [Fact]
        public void The_place_the_settings_and_the_parts_stand_side_by_side()
        {
            WriteShared("{ \"keep\": 1 }");

            _store.WriteWindowPlacement(Record(LayoutA, x: 6));
            _store.ChangeWindowSettings(_ => Apart);
            _store.ChangeParts(_ => new KeptParts(300, 500, true));
            _store.WriteWindowPlacement(Record(LayoutB, x: 7));

            Assert.Equal(6, _store.ReadWindowPlacement(LayoutA, Module).Normal.X);
            Assert.Equal(7, _store.ReadWindowPlacement(LayoutB, Module).Normal.X);
            Assert.Equal(Apart, _store.ReadWindowSettings());
            Assert.Equal(new KeptParts(300, 500, true), _store.ReadParts());
            Assert.Equal(1, (int)JObject.Parse(File.ReadAllText(SharedPath))["keep"]);
        }

        // Two programs at once: a write holds its turn from its read to its swap.

        [Fact]
        public void A_change_inside_another_change_is_not_written_and_is_logged_once()
        {
            var other = new ShellSettingsFile(_root, _log);

            _store.ChangeWindowSettings(s =>
            {
                other.ChangeWindowSettings(o => o.WithTheme(WindowThemeChoice.Dark));
                return s.WithLook(WindowLook.Mint);
            });

            Assert.Single(_log.Warnings);
            WindowSettings read = _store.ReadWindowSettings();
            Assert.Equal(WindowLook.Mint, read.Look);
            Assert.Equal(WindowSettings.Install.Theme, read.Theme);
        }

        [Fact]
        public void A_write_waits_for_a_turn_that_is_given_back_soon()
        {
            Directory.CreateDirectory(_root);
            FileStream held = HoldTurn();
            var free = new Thread(() => { Thread.Sleep(50); held.Dispose(); });
            free.Start();

            _store.ChangeWindowSettings(_ => Apart);

            free.Join();
            Assert.Equal(Apart, _store.ReadWindowSettings());
            Assert.Empty(_log.Warnings);
        }

        [Fact]
        public void A_turn_left_by_a_power_cut_stops_nobody()
        {
            Directory.CreateDirectory(_root);
            File.WriteAllText(TurnPath, "");

            _store.ChangeWindowSettings(_ => Apart);

            Assert.Equal(Apart, _store.ReadWindowSettings());
            Assert.Empty(_log.Warnings);
            Assert.Equal(new[] { ShellSettingsFile.FileName }, ListShared());
        }

        [Fact]
        public void A_write_with_no_turn_warns_once_and_changes_nothing()
        {
            Directory.CreateDirectory(_root);
            bool called = false;

            using (HoldTurn())
            {
                _store.ChangeWindowSettings(s => { called = true; return Apart; });
                Assert.Single(_log.Warnings);
            }

            Assert.False(called);
            Assert.Empty(ListShared());
        }

        [Fact]
        public void A_read_with_no_turn_reads_all_the_same()
        {
            _store.WriteWindowPlacement(Record(LayoutA, x: 5));

            using (HoldTurn())
            {
                Assert.Equal(5, _store.ReadWindowPlacement(LayoutA, Module).Normal.X);
            }

            Assert.Empty(_log.Warnings);
        }

        [Fact]
        public void A_read_shares_the_file_with_a_program_that_is_swapping_it()
        {
            _store.WriteWindowPlacement(Record(LayoutA, x: 5));

            // A swap opens the file to remove it, which a reader that does not share that would stop, or be stopped by.
            using (new FileStream(SharedPath, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite | FileShare.Delete, 1, FileOptions.DeleteOnClose))
            {
                Assert.Equal(5, _store.ReadWindowPlacement(LayoutA, Module).Normal.X);
            }

            Assert.Empty(_log.Warnings);
        }

        [Fact]
        public void A_read_where_the_folder_is_not_there_makes_none()
        {
            Assert.Null(_store.ReadWindowPlacement(LayoutA, Module));
            Assert.Null(_store.ReadWindowSettings());
            Assert.Null(_store.ReadParts());

            Assert.False(Directory.Exists(_root));
            Assert.Empty(_log.Warnings);
        }

        // The dragged widths and the pane's side.

        [Fact]
        public void The_parts_are_written_by_their_names_and_come_back()
        {
            _store.ChangeParts(_ => new KeptParts(300, 500, true));

            Assert.Equal(new KeptParts(300, 500, true), _store.ReadParts());
            var entry = (JObject)JObject.Parse(File.ReadAllText(SharedPath))["parts"];
            Assert.Equal(300, (int)entry["sidebarWidth"]);
            Assert.Equal(500, (int)entry["sidePaneWidth"]);
            Assert.True((bool)entry["paneOnLeft"]);
        }

        [Theory]
        [InlineData(PaneDock.Top)]
        [InlineData(PaneDock.Bottom)]
        public void A_pane_remembers_both_dimensions_when_stacked(PaneDock dock)
        {
            var parts = new KeptParts(300, 500, dock, 240);
            _store.ChangeParts(_ => parts);
            Assert.Equal(parts, _store.ReadParts());
            WriteShared("{ \"parts\": { \"paneOnLeft\": true, \"paneDock\": \"Unknown\", \"sidePaneHeight\": -1 } }");
            Assert.Equal(new KeptParts(null, null, true), _store.ReadParts());
        }

        [Fact]
        public void An_edge_never_dragged_is_not_written()
        {
            _store.ChangeParts(_ => KeptParts.Install);

            var entry = (JObject)JObject.Parse(File.ReadAllText(SharedPath))["parts"];
            Assert.Equal("paneOnLeft", Assert.Single(entry.Properties()).Name);
        }

        [Theory]
        [InlineData("\"300\"")]
        [InlineData("300.5")]
        [InlineData("0")]
        [InlineData("-1")]
        [InlineData("9999999999")]
        [InlineData("null")]
        public void A_width_that_is_not_one_reads_as_never_dragged_and_the_others_are_kept(string width)
        {
            WriteShared("{ \"parts\": { \"sidebarWidth\": " + width + ", \"sidePaneWidth\": 500, \"paneOnLeft\": true } }");

            Assert.Equal(new KeptParts(null, 500, true), _store.ReadParts());
        }

        [Fact]
        public void A_side_that_is_not_one_reads_as_the_right()
        {
            WriteShared("{ \"parts\": { \"sidebarWidth\": 300, \"paneOnLeft\": \"true\" } }");

            Assert.Equal(new KeptParts(300, null, false), _store.ReadParts());
        }

        private string TurnPath => SharedPath + ".lock";

        // Another program's turn at the shared file.
        private FileStream HoldTurn() =>
            new FileStream(TurnPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose);

        private string[] ListShared() =>
            Directory.Exists(_root) ? Directory.GetFiles(_root).Select(Path.GetFileName).ToArray() : new string[0];

        private string[] ListNames()
        {
            var names = new List<string>();
            foreach (var f in Directory.GetFiles(Path.GetDirectoryName(FilePath))) names.Add(Path.GetFileName(f));
            return names.ToArray();
        }

        private sealed class RecordingLog : IModuleLog
        {
            public List<string> Warnings { get; } = new List<string>();

            public void Info(string message) { }

            public void Warning(string message) => Warnings.Add(message);

            public void Error(string message, Exception exception) => Warnings.Add("ERROR " + message);
        }
    }
}
