using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Xunit;

namespace Icon.Tests
{
    /// <summary>
    /// Every label a ribbon button can display must have an icon in icons_map.json, and no StateIcons key
    /// may exist that no label can ever produce.
    ///
    /// IconService picks a control's icon by its current Label. A label with no matching StateIcons entry
    /// does not fail — it falls back silently, so the button just shows the wrong picture and nobody finds
    /// out. That is exactly what happened: "Up to Date" and "Deferred" were producible by DataLabels and
    /// had no icon for months.
    ///
    /// Both files are read from disk rather than linked, because the constants live in the VSTO project
    /// (which no test project can compile) and the manifest is data.
    /// </summary>
    public class StateIconCoverageTests
    {
        // Tier names double as labels (LicenseButtonView uses the tier as the label when active).
        private static readonly string[] Tiers = { "Free", "Standard", "Premium", "Admin" };

        private static readonly Dictionary<string, string> ControlOfLabelClass =
            new Dictionary<string, string>
            {
                { "LicenseLabels", "btnSubscription" },
                { "DataLabels",    "splitbtnData"    },
                { "UpdateLabels",  "btnCheckUpdates" },
                { "IconLabels",    "btnSyncIcons"    },
            };

        /// <summary>
        /// Controls whose icon is keyed by an EXPLICIT state string rather than by the label — because
        /// the label is fixed (mnuNotifications) or carries a count (btnSyncAssets), so it cannot
        /// identify the state. The failure mode is identical to the label-keyed controls: an unmatched
        /// key falls back silently and the button just shows the wrong picture.
        /// </summary>
        private static readonly Dictionary<string, string> ControlOfStateClass =
            new Dictionary<string, string>
            {
                { "NotificationStates", "mnuNotifications" },
                { "AssetStates",        "btnSyncAssets"    },
            };

        private static string RepoRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "mbiXaddin.slnx")))
                dir = dir.Parent;

            Assert.True(dir != null, "Could not locate the repository root from " + AppContext.BaseDirectory);
            return dir.FullName;
        }

        /// <summary>
        /// Every label each class can put on a button. Constants whose value starts with a space are
        /// SUFFIXES, not labels: they are appended to a tier name (label = tier + GraceSuffix), so they
        /// are expanded rather than listed. Missing that distinction makes eight legitimate composed
        /// labels look like dead entries.
        /// </summary>
        private static Dictionary<string, HashSet<string>> LabelsByClass()
        {
            string src = File.ReadAllText(Path.Combine(RepoRoot(), "mbiXaddin", "Core", "UI", "RibbonButtonView.cs"));
            var result = new Dictionary<string, HashSet<string>>();

            foreach (Match cls in Regex.Matches(src, @"public static class (\w*Labels)\b(.*?)\n    \}", RegexOptions.Singleline))
            {
                string name = cls.Groups[1].Value;
                var plain = new HashSet<string>(StringComparer.Ordinal);
                var suffixes = new List<string>();

                foreach (Match c in Regex.Matches(cls.Groups[2].Value, @"public const string \w+\s*=\s*""([^""]*)"""))
                {
                    string v = c.Groups[1].Value;
                    if (v.StartsWith(" ", StringComparison.Ordinal)) suffixes.Add(v);
                    else plain.Add(v);
                }

                if (name == "LicenseLabels")
                {
                    foreach (string t in Tiers)
                    {
                        plain.Add(t);
                        foreach (string s in suffixes) plain.Add(t + s);
                    }
                }

                result[name] = plain;
            }

            return result;
        }

        /// <summary>
        /// Every state name each *States class declares. Simpler than LabelsByClass: no suffix
        /// composition, because these are opaque keys rather than displayed text.
        /// </summary>
        private static Dictionary<string, HashSet<string>> StatesByClass()
        {
            string src = File.ReadAllText(Path.Combine(RepoRoot(), "mbiXaddin", "Core", "UI", "RibbonButtonView.cs"));
            var result = new Dictionary<string, HashSet<string>>();

            foreach (Match cls in Regex.Matches(src, @"public static class (\w*States)\b(.*?)\n    \}", RegexOptions.Singleline))
            {
                var values = new HashSet<string>(StringComparer.Ordinal);
                foreach (Match c in Regex.Matches(cls.Groups[2].Value, @"public const string \w+\s*=\s*""([^""]*)"""))
                    values.Add(c.Groups[1].Value);

                result[cls.Groups[1].Value] = values;
            }

            return result;
        }

        private static Dictionary<string, HashSet<string>> StateIconsByControl()
        {
            string json = File.ReadAllText(Path.Combine(RepoRoot(), "Icons", "icons_map.json"));
            using var doc = JsonDocument.Parse(json);

            var result = new Dictionary<string, HashSet<string>>();
            foreach (var entry in doc.RootElement.GetProperty("Icons").EnumerateArray())
            {
                string control = entry.GetProperty("ControlName").GetString();
                var keys = new HashSet<string>(StringComparer.Ordinal);
                if (entry.TryGetProperty("StateIcons", out var states) && states.ValueKind == JsonValueKind.Object)
                    foreach (var p in states.EnumerateObject()) keys.Add(p.Name);
                result[control] = keys;
            }
            return result;
        }

        [Fact]
        public void EveryProducibleLabel_HasAnIcon()
        {
            var labels = LabelsByClass();
            var icons = StateIconsByControl();
            var problems = new List<string>();

            foreach (var kv in ControlOfLabelClass)
            {
                Assert.True(labels.ContainsKey(kv.Key), $"RibbonButtonView.cs no longer declares {kv.Key}.");
                Assert.True(icons.ContainsKey(kv.Value), $"icons_map.json has no entry for {kv.Value}.");

                foreach (string missing in labels[kv.Key].Except(icons[kv.Value]).OrderBy(x => x))
                    problems.Add($"{kv.Value}: label \"{missing}\" has no StateIcons entry — it will fall back silently.");
            }

            Assert.True(problems.Count == 0, string.Join("\n", problems));
        }

        [Fact]
        public void NoStateIconExists_ThatNoLabelCanProduce()
        {
            var labels = LabelsByClass();
            var icons = StateIconsByControl();
            var problems = new List<string>();

            foreach (var kv in ControlOfLabelClass)
                foreach (string extra in icons[kv.Value].Except(labels[kv.Key]).OrderBy(x => x))
                    problems.Add($"{kv.Value}: StateIcons key \"{extra}\" is never produced by {kv.Key} — dead weight, or a renamed label.");

            Assert.True(problems.Count == 0, string.Join("\n", problems));
        }

        [Fact]
        public void EveryExplicitState_HasAnIcon()
        {
            var states = StatesByClass();
            var icons = StateIconsByControl();
            var problems = new List<string>();

            foreach (var kv in ControlOfStateClass)
            {
                Assert.True(states.ContainsKey(kv.Key), $"RibbonButtonView.cs no longer declares {kv.Key}.");
                Assert.True(icons.ContainsKey(kv.Value), $"icons_map.json has no entry for {kv.Value}.");

                foreach (string missing in states[kv.Key].Except(icons[kv.Value]).OrderBy(x => x))
                    problems.Add($"{kv.Value}: state \"{missing}\" has no StateIcons entry — it will fall back silently.");
            }

            Assert.True(problems.Count == 0, string.Join("\n", problems));
        }

        [Fact]
        public void NoExplicitStateIconExists_ThatNoStateCanProduce()
        {
            var states = StatesByClass();
            var icons = StateIconsByControl();
            var problems = new List<string>();

            foreach (var kv in ControlOfStateClass)
                foreach (string extra in icons[kv.Value].Except(states[kv.Key]).OrderBy(x => x))
                    problems.Add($"{kv.Value}: StateIcons key \"{extra}\" is never produced by {kv.Key} — dead weight, or a renamed state.");

            Assert.True(problems.Count == 0, string.Join("\n", problems));
        }

        [Fact]
        public void TheFirstRunKey_MustStayUnset_BecauseItsLabelCarriesAPercent()
        {
            // Every other label here is rendered verbatim, so IconService can match it against a
            // StateIcons key. The first-run caption is not: it renders as
            // "Setting Up mbiX... [■■■■□□□□□□] 40%", and no fixed key can ever equal that.
            //
            // The empty value is therefore not a placeholder waiting to be filled — it is the ONLY
            // correct value, because empty already means "use the control's default icon" and that is
            // exactly what this state gets. Point it at a file and the file will never be shown, with
            // nothing in the log to say why. The key itself must stay: EveryProducibleLabel_HasAnIcon
            // reads the constant, not the rendered caption, and would fail without it.
            var icons = StateIconsByControlWithValues();

            Assert.True(icons.TryGetValue("btnSyncIcons", out var states),
                "icons_map.json has no entry for btnSyncIcons.");
            Assert.True(states.TryGetValue("Setting Up mbiX...", out string file),
                "btnSyncIcons lost its 'Setting Up mbiX...' StateIcons key.");

            Assert.True(string.IsNullOrEmpty(file),
                $"'Setting Up mbiX...' points at \"{file}\", which can never be selected: the rendered " +
                "label appends a progress bar, so it never equals this key. Leave it empty — that " +
                "already resolves to the control's default icon, which is what this state shows today.");
        }

        private static Dictionary<string, Dictionary<string, string>> StateIconsByControlWithValues()
        {
            string json = File.ReadAllText(Path.Combine(RepoRoot(), "Icons", "icons_map.json"));
            using var doc = JsonDocument.Parse(json);

            var result = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
            foreach (var entry in doc.RootElement.GetProperty("Icons").EnumerateArray())
            {
                var map = new Dictionary<string, string>(StringComparer.Ordinal);
                if (entry.TryGetProperty("StateIcons", out var states) && states.ValueKind == JsonValueKind.Object)
                    foreach (var p in states.EnumerateObject()) map[p.Name] = p.Value.GetString();
                result[entry.GetProperty("ControlName").GetString()] = map;
            }
            return result;
        }

        [Fact]
        public void EveryFileTheManifestNames_ExistsOnDisk()
        {
            string root = RepoRoot();
            string json = File.ReadAllText(Path.Combine(root, "Icons", "icons_map.json"));
            using var doc = JsonDocument.Parse(json);

            var referenced = new List<string>();
            foreach (var entry in doc.RootElement.GetProperty("Icons").EnumerateArray())
            {
                string fn = entry.GetProperty("FileName").GetString();
                if (!string.IsNullOrEmpty(fn) && fn.Contains(".")) referenced.Add(fn);
                if (entry.TryGetProperty("StateIcons", out var st) && st.ValueKind == JsonValueKind.Object)
                    foreach (var p in st.EnumerateObject()) referenced.Add(p.Value.GetString());
            }
            if (doc.RootElement.TryGetProperty("PreloadAssets", out var pre))
                foreach (var a in pre.EnumerateArray()) referenced.Add(a.GetString());

            var missing = referenced
                .Where(f => !string.IsNullOrEmpty(f))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Where(f => !File.Exists(Path.Combine(root, "Icons", f.Replace('/', Path.DirectorySeparatorChar))))
                .OrderBy(f => f)
                .ToList();

            // A named-but-absent file is recorded as a pending retry that re-fires on every sync forever.
            Assert.True(missing.Count == 0,
                "icons_map.json names files that do not exist:\n  " + string.Join("\n  ", missing));
        }

        [Fact]
        public void PreloadAssets_ContainsNoUnexpandedFolders()
        {
            string json = File.ReadAllText(Path.Combine(RepoRoot(), "Icons", "icons_map.json"));
            using var doc = JsonDocument.Parse(json);

            if (!doc.RootElement.TryGetProperty("PreloadAssets", out var pre)) return;

            var folders = pre.EnumerateArray()
                .Select(a => a.GetString())
                .Where(a => !string.IsNullOrEmpty(a) && (a.EndsWith("/") || a.EndsWith("\\")))
                .ToList();

            // Authors may write a folder; it must be expanded into its files before shipping, because
            // raw.githubusercontent.com has no directory listing and a client cannot expand it.
            Assert.True(folders.Count == 0,
                "PreloadAssets still contains unexpanded folder(s): " + string.Join(", ", folders) +
                "\nExpand them into their file paths — a client cannot list a remote directory.");
        }
    }
}
