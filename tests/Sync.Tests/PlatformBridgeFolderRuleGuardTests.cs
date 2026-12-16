using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace Sync.Tests
{
    /// <summary>
    /// Guard G1c (design 2.4.2 rule L5, 2.9): no file outside <c>mbiXaddin/PlatformBridge/</c> may name an
    /// <c>mbi.*</c> type or a type declared in <c>PlatformBridge/</c>, except <c>ModuleSession.cs</c> calling
    /// <c>ModuleBridge</c>. <c>ThisAddIn.cs</c>, <c>Bootstrapper.cs</c> and <c>AddinServices.cs</c> name neither. And
    /// <c>ModuleBridge</c>'s public static signatures name host and BCL types only (rule L5; #354, finding S4).
    /// </summary>
    public class PlatformBridgeFolderRuleGuardTests
    {
        // A delegate's name follows its return type, so it is the word before "(" (or before its type parameters).
        private static readonly Regex TypeDeclRx = new Regex(
            @"\b(?:class|struct|interface|enum)\s+([A-Za-z_][A-Za-z0-9_]*)\b" +
            @"|\bdelegate\s+[^;({]*?\b([A-Za-z_][A-Za-z0-9_]*)\s*(?:<[^>]*>)?\s*\(",
            RegexOptions.Compiled);

        private static string DeclaredName(Match m) => m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;

        private static readonly Regex MbiTypeRx = new Regex(
            @"\bmbi\.[A-Za-z_][A-Za-z0-9_]*\b",
            RegexOptions.Compiled);

        private static readonly string[] StartupFiles =
        {
            "ThisAddIn.cs",
            "Bootstrap/Bootstrapper.cs",
            "Bootstrap/AddinServices.cs"
        };

        private static IReadOnlyCollection<string> DiscoverBridgeTypes(string platformBridgeDir)
        {
            Assert.True(Directory.Exists(platformBridgeDir), $"Missing PlatformBridge folder: {platformBridgeDir}");

            var types = new HashSet<string>(StringComparer.Ordinal);
            foreach (string file in Directory.EnumerateFiles(platformBridgeDir, "*.cs", SearchOption.AllDirectories))
            {
                string scrubbed = SourceTextGuard.Scrub(File.ReadAllText(file));
                foreach (Match m in TypeDeclRx.Matches(scrubbed))
                {
                    types.Add(DeclaredName(m));
                }
            }

            Assert.Contains("ModuleBridge", types);
            Assert.Contains("ModuleHostAdapter", types);
            Assert.Contains("ModuleRuntimeMap", types);
            return types;
        }

        private static List<string> FindViolations(
            string relativePath,
            string rawSource,
            IReadOnlyCollection<string> bridgeTypes)
        {
            string normalized = relativePath.Replace('\\', '/');
            if (normalized.StartsWith("PlatformBridge/", StringComparison.OrdinalIgnoreCase))
            {
                return new List<string>();
            }

            string scrubbed = SourceTextGuard.Scrub(rawSource);
            var violations = new List<string>();

            foreach (Match m in MbiTypeRx.Matches(scrubbed))
            {
                violations.Add($"{normalized}: names '{m.Value}' outside PlatformBridge/");
            }

            bool isModuleSession = string.Equals(normalized, "UI/Modules/ModuleSession.cs", StringComparison.OrdinalIgnoreCase);

            foreach (string bridgeType in bridgeTypes)
            {
                if (isModuleSession && string.Equals(bridgeType, "ModuleBridge", StringComparison.Ordinal))
                {
                    continue;
                }

                if (Regex.IsMatch(scrubbed, @"\b" + Regex.Escape(bridgeType) + @"\b"))
                {
                    violations.Add($"{normalized}: names PlatformBridge type '{bridgeType}'");
                }
            }

            return violations;
        }

        private static IReadOnlyCollection<string> DiscoverPlatformTypes(string platformDir)
        {
            Assert.True(Directory.Exists(platformDir), $"Missing platform folder: {platformDir}");

            var types = new HashSet<string>(StringComparer.Ordinal);
            foreach (string file in Directory.EnumerateFiles(platformDir, "*.cs", SearchOption.AllDirectories))
            {
                string rel = file.Substring(platformDir.Length).Replace('\\', '/');
                if (rel.Contains("/bin/") || rel.Contains("/obj/")) continue;

                foreach (Match m in TypeDeclRx.Matches(SourceTextGuard.Scrub(File.ReadAllText(file))))
                {
                    types.Add(DeclaredName(m));
                }
            }

            Assert.Contains("ModuleRuntime", types);
            Assert.Contains("IModule", types);
            return types;
        }

        /// <summary>
        /// The declaration head of each public static member in scrubbed source: from "public static" to the first
        /// "{", "=>" or ";" after it, with its whitespace collapsed.
        /// </summary>
        private static List<string> PublicStaticHeads(string scrubbed)
        {
            var heads = new List<string>();
            foreach (Match m in Regex.Matches(scrubbed, @"\bpublic\s+static\b"))
            {
                int end = scrubbed.Length;
                foreach (string stop in new[] { "{", "=>", ";" })
                {
                    int at = scrubbed.IndexOf(stop, m.Index, StringComparison.Ordinal);
                    if (at >= 0 && at < end) end = at;
                }

                heads.Add(Regex.Replace(scrubbed.Substring(m.Index, end - m.Index), @"\s+", " ").Trim());
            }

            return heads;
        }

        /// <summary>Each public static head that names an mbi.* type or one of the given types (rule L5).</summary>
        private static List<string> BridgeSignatureViolations(
            string scrubbed, IReadOnlyCollection<string> forbiddenTypes)
        {
            var violations = new List<string>();
            foreach (string head in PublicStaticHeads(scrubbed))
            {
                foreach (Match m in MbiTypeRx.Matches(head))
                {
                    violations.Add($"'{head}' names '{m.Value}'");
                }

                foreach (string type in forbiddenTypes)
                {
                    if (Regex.IsMatch(head, @"\b" + Regex.Escape(type) + @"\b"))
                    {
                        violations.Add($"'{head}' names '{type}'");
                    }
                }
            }

            return violations;
        }

        [Fact]
        public void NoFileOutsidePlatformBridgeNamesMbiOrBridgeTypesExceptModuleSessionCallingModuleBridge()
        {
            string addinRoot = Path.Combine(SourceTextGuard.RepoRoot(), "mbiXaddin");
            string bridgeDir = Path.Combine(addinRoot, "PlatformBridge");
            IReadOnlyCollection<string> bridgeTypes = DiscoverBridgeTypes(bridgeDir);

            var scanned = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var allViolations = new List<string>();

            foreach (string file in Directory.EnumerateFiles(addinRoot, "*.cs", SearchOption.AllDirectories))
            {
                string rel = file.Substring(addinRoot.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                                 .Replace('\\', '/');

                if (rel.StartsWith("obj/", StringComparison.OrdinalIgnoreCase) ||
                    rel.StartsWith("bin/", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                scanned.Add(rel);
                allViolations.AddRange(FindViolations(rel, File.ReadAllText(file), bridgeTypes));
            }

            foreach (string required in StartupFiles)
            {
                Assert.Contains(required, scanned);
            }
            Assert.Contains("UI/Modules/ModuleSession.cs", scanned);

            Assert.True(
                allViolations.Count == 0,
                "G1c folder-rule violations:\n" + string.Join("\n", allViolations));
        }

        [Fact]
        public void SelfTestCatchesMbiUsingAndBridgeFieldInRibbonAndStartupFiles()
        {
            var bridgeTypes = new[] { "ModuleBridge", "ModuleHostAdapter", "ModuleRuntimeMap" };

            // 1. using mbi.platform.modules; in mbiXRibbon.cs
            var v1 = FindViolations("mbiXRibbon.cs", "using mbi.platform.modules;\nclass mbiXRibbon {}", bridgeTypes);
            Assert.Single(v1);

            // 2. A field of a bridge type in mbiXRibbon.cs
            var v2 = FindViolations("mbiXRibbon.cs", "class mbiXRibbon { private ModuleHostAdapter _adapter; }", bridgeTypes);
            Assert.Single(v2);

            // 3. ModuleBridge in Bootstrapper.cs / ThisAddIn.cs / AddinServices.cs
            foreach (string startup in StartupFiles)
            {
                var vs = FindViolations(startup, "class X { void M() { ModuleBridge.ShutdownAll(\"x\"); } }", bridgeTypes);
                Assert.Single(vs);
            }

            // 4. ModuleSession.cs calling ModuleBridge is allowed, but naming ModuleHostAdapter or mbi.* is rejected
            var okSession = FindViolations(
                "UI/Modules/ModuleSession.cs",
                "using mbiXaddin.PlatformBridge;\nclass ModuleSession { void M() { ModuleBridge.ShutdownAll(\"x\"); } }",
                bridgeTypes);
            Assert.Empty(okSession);

            var badSession = FindViolations(
                "UI/Modules/ModuleSession.cs",
                "class ModuleSession { ModuleHostAdapter _a; }",
                bridgeTypes);
            Assert.Single(badSession);

            // 5. Comments and string literals mentioning mbi.* are allowed
            var okComment = FindViolations(
                "Core/Modules/ModuleCatalog.cs",
                "// mbi.platform.modules\nclass ModuleCatalog { const string A = \"mbi.stationx.ui\"; }",
                bridgeTypes);
            Assert.Empty(okComment);
        }

        [Fact]
        public void ModuleBridgePublicSignaturesNameHostAndBclTypesOnly()
        {
            string root = SourceTextGuard.RepoRoot();
            var forbidden = new HashSet<string>(
                DiscoverBridgeTypes(Path.Combine(root, "mbiXaddin", "PlatformBridge")), StringComparer.Ordinal);
            forbidden.UnionWith(DiscoverPlatformTypes(Path.Combine(root, "platform")));
            forbidden.Remove("ModuleBridge");

            string scrubbed = SourceTextGuard.ReadScrubbed("mbiXaddin", "PlatformBridge", "ModuleBridge.cs");
            List<string> heads = PublicStaticHeads(scrubbed);
            Assert.Contains(heads, h => h.Contains("OpenAsync("));
            Assert.Contains(heads, h => h.Contains("ShutdownAll("));

            List<string> violations = BridgeSignatureViolations(scrubbed, forbidden);
            Assert.True(
                violations.Count == 0,
                "L5: ModuleBridge's public signatures name host and BCL types only:\n" + string.Join("\n", violations));
        }

        [Fact]
        public void SelfTestCatchesAPlatformTypeInABridgeSignatureButNotInANestedClass()
        {
            var forbidden = new[] { "ModuleRuntime", "ModuleHostAdapter" };
            string planted =
                "internal static class ModuleBridge {\n" +
                "    public static Task<bool> OpenAsync(string id, string command, IntPtr owner) { return null; }\n" +
                "    public static ModuleRuntime RuntimeOf(string moduleId) => null;\n" +
                "    public static void Watch(mbi.platform.modules.IModule module) { }\n" +
                "    private sealed class ModuleEntry { public ModuleRuntime Runtime { get; } }\n" +
                "}";

            List<string> violations = BridgeSignatureViolations(SourceTextGuard.Scrub(planted), forbidden);

            Assert.Equal(2, violations.Count);
            Assert.Contains(violations, v => v.Contains("RuntimeOf("));
            Assert.Contains(violations, v => v.Contains("Watch("));
        }

        [Theory]
        [InlineData("private delegate bool MonitorEnumProc(IntPtr monitor);", "MonitorEnumProc")]
        [InlineData("public delegate Task<int> Load<T>(T key);", "Load")]
        [InlineData("internal sealed class ModuleBridge { }", "ModuleBridge")]
        public void A_declaration_gives_its_own_name_not_a_delegate_return_type(string source, string name)
        {
            Match m = TypeDeclRx.Match(source);
            Assert.True(m.Success);
            Assert.Equal(name, DeclaredName(m));
        }

        [Theory]
        [InlineData("Run(delegate { return Find(x); });")]
        [InlineData("Run(delegate (int x) { return x; });")]
        public void An_anonymous_method_declares_no_type(string source)
        {
            Assert.False(TypeDeclRx.IsMatch(source));
        }
    }
}
