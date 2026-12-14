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
    /// <c>ModuleBridge</c>. <c>ThisAddIn.cs</c>, <c>Bootstrapper.cs</c> and <c>AddinServices.cs</c> name neither.
    /// </summary>
    public class PlatformBridgeFolderRuleGuardTests
    {
        private static readonly Regex TypeDeclRx = new Regex(
            @"\b(?:class|struct|interface|enum|delegate)\s+([A-Za-z_][A-Za-z0-9_]*)\b",
            RegexOptions.Compiled);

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
                    types.Add(m.Groups[1].Value);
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
    }
}
