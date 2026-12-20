using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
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
            WindowLook.Mint, WindowThemeChoice.Dark, BannerTime.CloseByItself, false, true, SidebarCollapse.Icons);

        private readonly string _root = Path.Combine(Path.GetTempPath(), "mbi-shell-settings-" + Guid.NewGuid().ToString("N"));
        private readonly RecordingLog _log = new RecordingLog();
        private readonly ShellSettingsFile _store;

        public ShellSettingsFileTests() => _store = new ShellSettingsFile(_root, _log);

        public void Dispose()
        {
            if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
        }

        private string FilePath => Path.Combine(_root, Module, ShellSettingsFile.FileName);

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

        // The window's settings (W-S6 part 5b, #961): the windowSettings entry beside placements.

        [Fact]
        public void A_settings_write_then_a_read_gives_the_same_settings()
        {
            _store.WriteWindowSettings(Module, Apart);

            Assert.Equal(Apart, _store.ReadWindowSettings(Module));
            Assert.Empty(_log.Warnings);
        }

        [Fact]
        public void Each_module_keeps_its_own_settings()
        {
            _store.WriteWindowSettings(Module, Apart);
            _store.WriteWindowSettings("stationx", WindowSettings.Install);

            Assert.Equal(Apart, _store.ReadWindowSettings(Module));
            Assert.Equal(WindowSettings.Install, _store.ReadWindowSettings("stationx"));
        }

        [Fact]
        public void Without_a_file_or_an_entry_the_settings_read_null_without_a_warning()
        {
            Assert.Null(_store.ReadWindowSettings(Module));

            _store.WritePlacement(Module, Record(LayoutA));

            Assert.Null(_store.ReadWindowSettings(Module));
            Assert.Empty(_log.Warnings);
        }

        [Theory]
        [InlineData("{")]
        [InlineData("[]")]
        [InlineData("\"x\"")]
        [InlineData("")]
        public void Damaged_json_reads_null_settings_with_one_warning(string text)
        {
            WriteRaw(text);

            Assert.Null(_store.ReadWindowSettings(Module));
            Assert.Single(_log.Warnings);
        }

        [Theory]
        [InlineData("7")]
        [InlineData("[]")]
        [InlineData("\"x\"")]
        [InlineData("null")]
        public void An_entry_that_is_not_an_object_reads_null(string entry)
        {
            WriteRaw("{ \"windowSettings\": " + entry + " }");

            Assert.Null(_store.ReadWindowSettings(Module));
        }

        // A case names the value under test and gives the JSON the entry holds for it, or null where the entry lacks
        // it. The other five values are Apart's, as the file writes them.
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
            };
            entry.Remove(name);
            if (json != null) entry[name] = JToken.Parse(json);
            WriteRaw(new JObject { ["windowSettings"] = entry }.ToString());

            WindowSettings read = _store.ReadWindowSettings(Module);

            Assert.NotNull(read);
            Assert.Equal(name == "look" ? WindowSettings.Install.Look : Apart.Look, read.Look);
            Assert.Equal(name == "theme" ? WindowSettings.Install.Theme : Apart.Theme, read.Theme);
            Assert.Equal(name == "banners" ? WindowSettings.Install.Banners : Apart.Banners, read.Banners);
            Assert.Equal(name == "sidebarAtStart" ? WindowSettings.Install.SidebarAtStart : Apart.SidebarAtStart,
                read.SidebarAtStart);
            Assert.Equal(name == "sidePaneAtStart" ? WindowSettings.Install.SidePaneAtStart : Apart.SidePaneAtStart,
                read.SidePaneAtStart);
            Assert.Equal(name == "collapse" ? WindowSettings.Install.Collapse : Apart.Collapse, read.Collapse);
        }

        [Fact]
        public void A_settings_write_keeps_the_placements_and_other_names()
        {
            _store.WritePlacement(Module, Record(LayoutA, x: 6));
            var file = JObject.Parse(File.ReadAllText(FilePath));
            file["keep"] = 1;
            WriteRaw(file.ToString());

            _store.WriteWindowSettings(Module, Apart);

            Assert.Equal(6, _store.ReadPlacement(Module, LayoutA).Normal.X);
            Assert.Equal(1, (int)JObject.Parse(File.ReadAllText(FilePath))["keep"]);
        }

        [Fact]
        public void A_placement_write_keeps_the_settings()
        {
            _store.WriteWindowSettings(Module, Apart);

            _store.WritePlacement(Module, Record(LayoutA));

            Assert.Equal(Apart, _store.ReadWindowSettings(Module));
        }

        [Fact]
        public void A_damaged_file_is_replaced_by_a_settings_write()
        {
            WriteRaw("{ not json");

            _store.WriteWindowSettings(Module, Apart);

            Assert.Equal(Apart, _store.ReadWindowSettings(Module));
            Assert.NotNull(JObject.Parse(File.ReadAllText(FilePath)));
        }

        [Fact]
        public void A_file_that_cannot_be_read_is_never_replaced_by_a_settings_write()
        {
            _store.WritePlacement(Module, Record(LayoutA, x: 1));
            _log.Warnings.Clear();

            using (new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.Delete))
            {
                _store.WriteWindowSettings(Module, Apart);
            }

            Assert.Single(_log.Warnings);
            Assert.Equal(1, _store.ReadPlacement(Module, LayoutA).Normal.X);
            Assert.Null(_store.ReadWindowSettings(Module));
        }

        [Fact]
        public void A_settings_write_to_a_locked_file_warns_throws_nothing_and_leaves_no_temp()
        {
            _store.WriteWindowSettings(Module, Apart);
            _log.Warnings.Clear();

            using (new FileStream(FilePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                _store.WriteWindowSettings(Module, WindowSettings.Install);
            }

            Assert.NotEmpty(_log.Warnings);
            Assert.Equal(new[] { ShellSettingsFile.FileName }, ListNames());
            Assert.Equal(Apart, _store.ReadWindowSettings(Module));
        }

        [Fact]
        public void A_null_settings_is_refused()
        {
            Assert.Throws<ArgumentNullException>(() => _store.WriteWindowSettings(Module, null));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData(".")]
        [InlineData("..")]
        [InlineData("a\\b")]
        [InlineData("a/b")]
        [InlineData("a:b")]
        public void A_module_id_that_is_not_one_folder_name_is_refused_by_the_settings_too(string moduleId)
        {
            Assert.Throws<ArgumentException>(() => _store.ReadWindowSettings(moduleId));
            Assert.Throws<ArgumentException>(() => _store.WriteWindowSettings(moduleId, Apart));
        }

        [Fact]
        public void The_settings_are_written_by_their_names()
        {
            _store.WriteWindowSettings(Module, Apart);

            var entry = (JObject)JObject.Parse(File.ReadAllText(FilePath))["windowSettings"];
            Assert.Equal(WindowLook.Mint.ToString(), (string)entry["look"]);
            Assert.Equal(WindowThemeChoice.Dark.ToString(), (string)entry["theme"]);
            Assert.Equal(BannerTime.CloseByItself.ToString(), (string)entry["banners"]);
            Assert.False((bool)entry["sidebarAtStart"]);
            Assert.True((bool)entry["sidePaneAtStart"]);
            Assert.Equal(SidebarCollapse.Icons.ToString(), (string)entry["collapse"]);
        }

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
