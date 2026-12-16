/* ========================================================================================================
 * FILE: ShellSettingsFile.cs
 * NAMESPACE: mbiXaddin.PlatformBridge
 * --------------------------------------------------------------------------------------------------------
 * The host's IShellSettingsStore (design 3.10, STATIONX-DESIGN.md:1689-1700): the shell window's remembered placement,
 * per module and per monitor layout, in <modules root>\<module id>\window.json beside the module's settings.json. Local,
 * because a position depends on this machine's monitors; never in the workbook.
 *
 * A damaged file is ignored and logged, and the window opens at its first place. A write goes to a temp file swapped
 * in, as SetupRecordStore does, and never throws: its caller is the window procedure (WM_EXITSIZEMOVE), where an
 * exception would reach Excel. Names beside "placements" are kept, because H2 and W-S6 add the panes' state there.
 *
 * Its own file, so Platform.Tests links it and proves those paths (ShellSettingsFileTests). H1 task 4, #549.
 * ======================================================================================================== */

using mbi.platform.hosting;
using mbi.platform.modules;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Drawing;
using System.IO;

namespace mbiXaddin.PlatformBridge
{
    internal sealed class ShellSettingsFile : IShellSettingsStore
    {
        internal const string FileName = "window.json";
        private const string PlacementsName = "placements";
        private const string DamagedMessage = "window.json is damaged; the window opens at its first place.";

        private readonly string _modulesRoot;
        private readonly IModuleLog _log;

        /// <param name="modulesRoot">The folder that holds one folder per module: Paths.LocalRoot\Modules.</param>
        /// <param name="log">Where a damaged or unwritable file is reported.</param>
        public ShellSettingsFile(string modulesRoot, IModuleLog log)
        {
            _modulesRoot = modulesRoot ?? throw new ArgumentNullException(nameof(modulesRoot));
            _log = log ?? throw new ArgumentNullException(nameof(log));
        }

        /// <inheritdoc />
        /// <exception cref="ArgumentException"><paramref name="moduleId"/> is not one folder name.</exception>
        public WindowPlacementRecord ReadPlacement(string moduleId, string layoutKey)
        {
            string path = PathFor(moduleId);
            if (layoutKey == null) return null;

            JObject root = ReadRoot(path, out _);
            var entry = (root?[PlacementsName] as JObject)?[layoutKey] as JObject;
            if (entry == null) return null;

            WindowPlacementRecord record = ToRecord(layoutKey, entry);
            return record != null && record.IsUsable ? record : null;
        }

        /// <inheritdoc />
        /// <exception cref="ArgumentException"><paramref name="moduleId"/> is not one folder name.</exception>
        /// <exception cref="ArgumentNullException"><paramref name="record"/> is null.</exception>
        public void WritePlacement(string moduleId, WindowPlacementRecord record)
        {
            string path = PathFor(moduleId);
            if (record == null) throw new ArgumentNullException(nameof(record));
            if (!record.IsUsable)
            {
                // A bad save must never replace a good one.
                _log.Warning("A window placement that cannot be restored was not saved.");
                return;
            }

            JObject root = ReadRoot(path, out bool unreadable);
            if (unreadable) return;   // the read already warned; a write that cannot see the other layouts would drop them

            root = root ?? new JObject();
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

            Save(path, root.ToString(Formatting.Indented));
        }

        private string PathFor(string moduleId)
        {
            if (string.IsNullOrEmpty(moduleId) || moduleId == "." || moduleId == ".." ||
                moduleId.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                throw new ArgumentException("A module id is one folder name.", nameof(moduleId));
            return Path.Combine(_modulesRoot, moduleId, FileName);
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
                text = File.ReadAllText(path);
            }
            catch (Exception ex) when (ex is FileNotFoundException || ex is DirectoryNotFoundException)
            {
                return null;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                unreadable = true;
                _log.Warning($"window.json could not be read ({ex.GetType().Name}); the window opens at its first place.");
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

        /// <summary>Write then replace, with a temp name unique per write (SetupRecordStore.Write). Never throws.</summary>
        private void Save(string path, string text)
        {
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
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
