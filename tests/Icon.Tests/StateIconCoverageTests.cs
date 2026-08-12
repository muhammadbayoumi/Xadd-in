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

        /// <summary>
        /// Labels that are deliberately NOT StateIcons keys. Exactly one, and the reason is the whole
        /// point: the first-run caption renders with a live progress bar appended
        /// ("Setting Up mbiX... [■■■■□□□□□□] 40%"), so no fixed key could ever equal it. That state
        /// names its icon through IconStates.FirstRun instead. Any OTHER entry added here is almost
        /// certainly a bug being suppressed rather than a rule being stated.
        /// </summary>
        private static readonly HashSet<string> LabelsKeyedByStateInstead =
            new HashSet<string>(StringComparer.Ordinal) { "Setting Up mbiX..." };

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

                // btnSyncIcons is the one control fed by BOTH schemes: every state is label-keyed
                // except the first-run caption, which carries a live percentage no fixed key can equal.
                { "IconStates",         "btnSyncIcons"     },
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

                foreach (string missing in labels[kv.Key]
                             .Except(icons[kv.Value])
                             .Except(LabelsKeyedByStateInstead)
                             .OrderBy(x => x))
                    problems.Add($"{kv.Value}: label \"{missing}\" has no StateIcons entry — it will fall back silently.");
            }

            Assert.True(problems.Count == 0, string.Join("\n", problems));
        }

        /// <summary>
        /// Every key a control's icons may legitimately carry: its label class, its explicit-state class,
        /// or both. btnSyncIcons is fed by both, so the two "no dead keys" checks had to become one —
        /// separately they each called the OTHER scheme's keys dead weight.
        /// </summary>
        private static HashSet<string> ExpectedKeys(string control)
        {
            var labels = LabelsByClass();
            var states = StatesByClass();
            var expected = new HashSet<string>(StringComparer.Ordinal);

            foreach (var kv in ControlOfLabelClass)
                if (kv.Value == control && labels.ContainsKey(kv.Key)) expected.UnionWith(labels[kv.Key]);

            foreach (var kv in ControlOfStateClass)
                if (kv.Value == control && states.ContainsKey(kv.Key)) expected.UnionWith(states[kv.Key]);

            return expected;
        }

        [Fact]
        public void NoStateIconKeyExists_ThatNothingCanProduce()
        {
            var icons = StateIconsByControl();
            var problems = new List<string>();

            var controls = ControlOfLabelClass.Values.Concat(ControlOfStateClass.Values).Distinct();

            foreach (string control in controls)
                foreach (string extra in icons[control].Except(ExpectedKeys(control)).OrderBy(x => x))
                    problems.Add(
                        $"{control}: StateIcons key \"{extra}\" is produced by no label and no state name " +
                        "— dead weight, or something renamed in code and not in the manifest.");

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
        public void TheFirstRunCaption_IsNamedByItsState_NotByItsLabel()
        {
            // The first-run caption renders as "Setting Up mbiX... [■■■■□□□□□□] 40%", so a key spelling
            // the bare label could never match it — the icon would silently fall back to the control's
            // default forever, with nothing in the log. It is keyed by an explicit STATE instead, which
            // IconCommand passes and the audit replays, exactly like btnSyncAssets and mnuNotifications.
            var icons = StateIconsByControlWithValues();

            Assert.True(icons.TryGetValue("btnSyncIcons", out var states),
                "icons_map.json has no entry for btnSyncIcons.");

            Assert.True(states.ContainsKey("firstrun"),
                "btnSyncIcons lost its 'firstrun' StateIcons key, so the first-run icon can never resolve.");

            Assert.False(states.ContainsKey("Setting Up mbiX..."),
                "The first-run LABEL is back as a StateIcons key. It can never match — the rendered " +
                "caption always carries a progress bar — so any file behind it would never be shown.");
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
