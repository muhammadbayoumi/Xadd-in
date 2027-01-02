/* ========================================================================================================
 * FILE: ShellSettingsFile.cs
 * NAMESPACE: mbiXaddin.PlatformBridge
 * --------------------------------------------------------------------------------------------------------
 * The host's IShellSettingsStore (design 3.10, STATIONX-DESIGN.md:1689-1700), in two files of one name, window.json:
 * - <modules root>\<module id>\window.json, beside the module's settings.json: the remembered place of a module's own
 *   window, per monitor layout.
 * - <modules root>\window.json, under no module: the web window's, whatever product is open in it (#1969, 2.11; #1189 T2).
 *   Its place, per monitor layout; the six window settings (W-S6 part 5b, #961), under windowSettings; and the dragged
 *   widths and the pane's side, under parts.
 * Local, because a position depends on this machine's monitors; never in the workbook.
 *
 * A damaged file is ignored and logged, and the next write replaces it. A write goes to a temp file swapped in, as
 * SetupRecordStore does. No read or write throws for the disk's sake: their caller is the window procedure
 * (WM_EXITSIZEMOVE), where an exception would reach Excel. Names beside the ones it writes are kept.
 *
 * Two Excel processes share these files, and a write puts the whole file back with one thing changed. So a write takes a
 * turn first, a lock file beside window.json, and holds it from its read to its swap.
 *
 * Its own file, so Platform.Tests links it and proves those paths (ShellSettingsFileTests). H1 task 4, #549.
 * ======================================================================================================== */

using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.window.core;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;

namespace mbiXaddin.PlatformBridge
{
    internal sealed class ShellSettingsFile : IShellSettingsStore
    {
        internal const string FileName = "window.json";
        private const string PlacementsName = "placements";
        private const string WindowSettingsName = "windowSettings";
        private const string ColouredBarsName = "colouredBars";
        private const string PageBarName = "pageBar";
        private const string BarColourName = "barColour";
        private const string SpiralColourName = "spiralColour";
        private const string RingColourName = "ringColour";
        private const string LookName = "look";
        private const string ThemeName = "theme";
        private const string BannersName = "banners";
        private const string SidebarAtStartName = "sidebarAtStart";
        private const string SidePaneAtStartName = "sidePaneAtStart";
        private const string CollapseName = "collapse";
        private const string PartsName = "parts";
        private const string SidebarWidthName = "sidebarWidth";
        private const string SidePaneWidthName = "sidePaneWidth";
        private const string SidePaneHeightName = "sidePaneHeight";
        private const string PaneDockName = "paneDock";
        private const string PaneOnLeftName = "paneOnLeft";
        private const string DamagedMessage = "window.json is damaged; what it kept is not used.";

        // How long a turn is waited for, and between two tries. The session's own values (#2063): a write takes a few
        // milliseconds, and its caller is on Excel's thread.
        private const int TurnWaitMs = 200, TurnTryMs = 5;

        private readonly string _modulesRoot;
        private readonly string _shared;
        private readonly IModuleLog _log;

        /// <param name="modulesRoot">The folder that holds one folder per module: Paths.LocalRoot\Modules.</param>
        /// <param name="log">Where a damaged or unwritable file is reported.</param>
        public ShellSettingsFile(string modulesRoot, IModuleLog log)
        {
            _modulesRoot = modulesRoot ?? throw new ArgumentNullException(nameof(modulesRoot));
            _log = log ?? throw new ArgumentNullException(nameof(log));
            _shared = Path.Combine(modulesRoot, FileName);
        }

        /// <inheritdoc />
        /// <exception cref="ArgumentException"><paramref name="moduleId"/> is not one folder name.</exception>
        public WindowPlacementRecord ReadPlacement(string moduleId, string layoutKey)
        {
            return PlacementIn(PathFor(moduleId), layoutKey);
        }

        /// <inheritdoc />
        /// <exception cref="ArgumentException"><paramref name="moduleId"/> is not one folder name.</exception>
        /// <exception cref="ArgumentNullException"><paramref name="record"/> is null.</exception>
        public void WritePlacement(string moduleId, WindowPlacementRecord record)
        {
            SavePlacement(PathFor(moduleId), record);
        }

        /// <inheritdoc />
        /// <exception cref="ArgumentException"><paramref name="oldModuleId"/> is not one folder name.</exception>
        public WindowPlacementRecord ReadWindowPlacement(string layoutKey, string oldModuleId)
        {
            string old = PathFor(oldModuleId);   // refused even when the shared file answers
            return PlacementIn(_shared, layoutKey) ?? PlacementIn(old, layoutKey);
        }

        /// <inheritdoc />
        /// <exception cref="ArgumentNullException"><paramref name="record"/> is null.</exception>
        public void WriteWindowPlacement(WindowPlacementRecord record)
        {
            SavePlacement(_shared, record);
        }

        /// <inheritdoc />
        public WindowSettings ReadWindowSettings()
        {
            return SettingsIn(Read(_shared));
        }

        /// <inheritdoc />
        /// <exception cref="ArgumentNullException"><paramref name="change"/> is null.</exception>
        /// <exception cref="InvalidOperationException"><paramref name="change"/> gave null.</exception>
        public void ChangeWindowSettings(Func<WindowSettings, WindowSettings> change)
        {
            if (change == null) throw new ArgumentNullException(nameof(change));
            Change(_shared, root =>
            {
                WindowSettings had = SettingsIn(root);
                WindowSettings now = change(had ?? WindowSettings.Install) ?? throw NoAnswer();
                if (now == had) return false;
                root[WindowSettingsName] = new JObject
                {
                    [ColouredBarsName] = now.ColouredBars,
                    [PageBarName] = now.PageBar,
                    [BarColourName] = now.Drawing.Bars.ToString(),
                    [SpiralColourName] = now.Drawing.Spiral.ToString(),
                    [RingColourName] = now.Drawing.Rings.ToString(),
                    [LookName] = now.Look.ToString(),
                    [ThemeName] = now.Theme.ToString(),
                    [BannersName] = now.Banners.ToString(),
                    [SidebarAtStartName] = now.SidebarAtStart,
                    [SidePaneAtStartName] = now.SidePaneAtStart,
                    [CollapseName] = now.Collapse.ToString(),
                };
                return true;
            });
        }

        /// <inheritdoc />
        public KeptParts ReadParts()
        {
            return PartsIn(Read(_shared));
        }

        /// <inheritdoc />
        /// <exception cref="ArgumentNullException"><paramref name="change"/> is null.</exception>
        /// <exception cref="InvalidOperationException"><paramref name="change"/> gave null.</exception>
        public void ChangeParts(Func<KeptParts, KeptParts> change)
        {
            if (change == null) throw new ArgumentNullException(nameof(change));
            Change(_shared, root =>
            {
                KeptParts had = PartsIn(root);
                KeptParts now = change(had ?? KeptParts.Install) ?? throw NoAnswer();
                if (now == had) return false;
                var entry = new JObject();   // an edge never dragged is not written, so a later opening width reaches it
                if (now.SidebarWidth != null) entry[SidebarWidthName] = now.SidebarWidth;
                if (now.SidePaneWidth != null) entry[SidePaneWidthName] = now.SidePaneWidth;
                if (now.SidePaneHeight != null) entry[SidePaneHeightName] = now.SidePaneHeight;
                if (now.Dock == PaneDock.Top || now.Dock == PaneDock.Bottom) entry[PaneDockName] = now.Dock.ToString();
                entry[PaneOnLeftName] = now.PaneOnLeft;
                root[PartsName] = entry;
                return true;
            });
        }

        private static InvalidOperationException NoAnswer() =>
            new InvalidOperationException("A change gives back what the window keeps from now on, never null.");

        private string PathFor(string moduleId)
        {
            if (string.IsNullOrEmpty(moduleId) || moduleId == "." || moduleId == ".." ||
                moduleId.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                throw new ArgumentException("A module id is one folder name.", nameof(moduleId));
            return Path.Combine(_modulesRoot, moduleId, FileName);
        }

        // The place a file holds for a layout, or null when it holds none that can be restored.
        private WindowPlacementRecord PlacementIn(string path, string layoutKey)
        {
            if (layoutKey == null) return null;
            var entry = (Read(path)?[PlacementsName] as JObject)?[layoutKey] as JObject;
            WindowPlacementRecord record = entry == null ? null : ToRecord(layoutKey, entry);
            return record != null && record.IsUsable ? record : null;
        }

        private void SavePlacement(string path, WindowPlacementRecord record)
        {
            if (record == null) throw new ArgumentNullException(nameof(record));
            if (!record.IsUsable)
            {
                // A bad save must never replace a good one.
                _log.Warning("A window placement that cannot be restored was not saved.");
                return;
            }

            Change(path, root =>
            {
                if (!(root[PlacementsName] is JObject placements))
                {
                    placements = new JObject();
                    root[PlacementsName] = placements;
                }

                placements[record.LayoutKey] = new JObject
                {
                    ["x"] = record.Normal.X,
                    ["y"] = record.Normal.Y,
                    ["width"] = record.Normal.Width,
                    ["height"] = record.Normal.Height,
                    ["maximized"] = record.Maximized,
                    ["dpi"] = record.Dpi,
                };
                return true;
            });
        }

        // The settings a file's object holds, or null with no entry. A value that is missing or not taken has Install's; the
        // others are kept.
        private static WindowSettings SettingsIn(JObject root)
        {
            var entry = root?[WindowSettingsName] as JObject;
            if (entry == null) return null;

            WindowSettings install = WindowSettings.Install;
            return new WindowSettings(
                EnumOf(entry, LookName, install.Look),
                EnumOf(entry, ThemeName, install.Theme),
                EnumOf(entry, BannersName, install.Banners),
                BoolOf(entry, SidebarAtStartName, install.SidebarAtStart),
                BoolOf(entry, SidePaneAtStartName, install.SidePaneAtStart),
                EnumOf(entry, CollapseName, install.Collapse),
                BoolOf(entry, ColouredBarsName, install.ColouredBars),
                new DrawingColours(
                    EnumOf(entry, BarColourName, install.Drawing.Bars),
                    EnumOf(entry, SpiralColourName, install.Drawing.Spiral),
                    EnumOf(entry, RingColourName, install.Drawing.Rings)),
                BoolOf(entry, PageBarName, install.PageBar));
        }

        // The parts a file's object holds, or null with no entry. A width that is missing, not a whole number or under 1 is
        // one never dragged.
        private static KeptParts PartsIn(JObject root)
        {
            var entry = root?[PartsName] as JObject;
            if (entry == null) return null;

            int? Size(string name) => IntOf(entry, name) is int size && size >= 1 ? size : (int?)null;
            var side = BoolOf(entry, PaneOnLeftName, KeptParts.Install.PaneOnLeft) ? PaneDock.Left : PaneDock.Right;
            return new KeptParts(Size(SidebarWidthName), Size(SidePaneWidthName), EnumOf(entry, PaneDockName, side), Size(SidePaneHeightName));
        }

        // A read's object. It takes a turn too, because another program's swap leaves a moment with no file. With no turn it
        // reads all the same: the file is whole at any other moment.
        private JObject Read(string path)
        {
            using (TakeTurn(path, out _)) return ReadRoot(path, out _);
        }

        // A write: the file's object as it is now, changed, and swapped in, all in one turn. The change says whether there is
        // anything to write. It is not called when no turn is had, or when the file is there and cannot be read: a write that
        // cannot see the other names would drop them. What it throws passes, with nothing written.
        private void Change(string path, Func<JObject, bool> change)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                _log.Warning($"window.json could not be saved ({ex.GetType().Name}).");
                return;
            }

            using (FileStream turn = TakeTurn(path, out string why))
            {
                if (turn == null)
                {
                    _log.Warning($"window.json could not be saved (no turn in {TurnWaitMs} ms, {why}).");
                    return;
                }

                JObject root = ReadRoot(path, out bool unreadable);
                if (unreadable) return;   // the read already warned

                root = root ?? new JObject();
                if (change(root)) Save(path, root.ToString(Formatting.Indented));
            }
        }

        /// <summary>
        /// A turn at a file: a lock file beside it that no one else can open until it is disposed, or null when there was
        /// none in <see cref="TurnWaitMs"/>, or no folder to hold it. Windows removes it when the program ends, even by a
        /// crash, and one a power cut left behind is taken like a new one. Not a named mutex: waiting for one on Excel's
        /// thread can let other calls run inside the window procedure.
        /// </summary>
        private static FileStream TakeTurn(string path, out string why)
        {
            why = null;
            var clock = Stopwatch.StartNew();
            while (true)
            {
                try
                {
                    return new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose);
                }
                catch (DirectoryNotFoundException ex)
                {
                    why = ex.GetType().Name;
                    return null;
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    // Another holds it, or it is just being removed, which Windows answers as a denied access.
                    why = ex.GetType().Name;
                }

                if (clock.ElapsedMilliseconds >= TurnWaitMs) return null;
                Thread.Sleep(TurnTryMs);
            }
        }

        /// <summary>
        /// The file's object; null when there is none or it is damaged (warned). <paramref name="unreadable"/> is set when
        /// the file exists but could not be read (warned), so a write does not replace what it could not see.
        /// </summary>
        private JObject ReadRoot(string path, out bool unreadable)
        {
            unreadable = false;
            string text;
            try
            {
                // Shared with all, so a reader never stops another program's swap.
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var reader = new StreamReader(stream))
                    text = reader.ReadToEnd();
            }
            catch (Exception ex) when (ex is FileNotFoundException || ex is DirectoryNotFoundException)
            {
                return null;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                unreadable = true;
                _log.Warning($"window.json could not be read ({ex.GetType().Name}); what it kept is not used.");
                return null;
            }

            try
            {
                if (JToken.Parse(text) is JObject root) return root;
            }
            catch (JsonException)
            {
                // Falls through to the one warning below.
            }

            _log.Warning(DamagedMessage);
            return null;
        }

        private static WindowPlacementRecord ToRecord(string layoutKey, JObject entry)
        {
            int? x = IntOf(entry, "x"), y = IntOf(entry, "y"), width = IntOf(entry, "width"),
                height = IntOf(entry, "height"), dpi = IntOf(entry, "dpi");
            var maximized = entry["maximized"];
            if (x == null || y == null || width == null || height == null || dpi == null ||
                maximized == null || maximized.Type != JTokenType.Boolean)
                return null;

            return new WindowPlacementRecord(
                layoutKey, new Rectangle(x.Value, y.Value, width.Value, height.Value), (bool)maximized, dpi.Value);
        }

        private static int? IntOf(JObject entry, string name)
        {
            var token = entry[name];
            // An integer too big for 64 bits is a BigInteger here, still typed Integer; a cast to long would throw.
            if (token == null || token.Type != JTokenType.Integer || !(((JValue)token).Value is long value)) return null;
            return value < int.MinValue || value > int.MaxValue ? (int?)null : (int)value;
        }

        /// <summary>
        /// The entry's enum value under <paramref name="name"/>, or <paramref name="fallback"/> where it is missing,
        /// is not a string, or is not a value's own name as the file writes it (<c>value.ToString()</c>). Enum.TryParse
        /// alone also takes a number's text, and Enum.IsDefined does not refuse the number of a value: "2" would be
        /// Dark, as MenuLayoutParser.Parse says of the menu sheet.
        /// </summary>
        private static T EnumOf<T>(JObject entry, string name, T fallback) where T : struct
        {
            var token = entry[name];
            if (token == null || token.Type != JTokenType.String) return fallback;

            string text = (string)token;
            T value;
            if (!Enum.TryParse(text, ignoreCase: false, out value) || !Enum.IsDefined(typeof(T), value) ||
                value.ToString() != text) return fallback;
            return value;
        }

        /// <summary>
        /// The entry's bool under <paramref name="name"/>, or <paramref name="fallback"/> where it is missing or is not
        /// a bool.
        /// </summary>
        private static bool BoolOf(JObject entry, string name, bool fallback)
        {
            var token = entry[name];
            return token != null && token.Type == JTokenType.Boolean ? (bool)token : fallback;
        }

        /// <summary>Write then replace, with a temp name unique per write (SetupRecordStore.Write). Never throws.</summary>
        private void Save(string path, string text)
        {
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temp, text);

                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                DeleteTemp(temp);
                _log.Warning($"window.json could not be saved ({ex.GetType().Name}).");
            }
        }

        private static void DeleteTemp(string temp)
        {
            try { File.Delete(temp); }   // no file is not an error: the write may have failed before creating it
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // Left behind, it is never read: only window.json is. The write's own warning already says it failed.
            }
        }
    }
}
