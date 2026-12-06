using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using mbi.stationx.ui;
using Xunit;

namespace StationX.Ui.Tests
{
    /// <summary>
    /// The ui assembly's own rules, where a compiler cannot see them (STATIONX-DESIGN.md 2.3.1; risk RK16): it
    /// references what the dependency table allows it (the base class library, WinForms and Drawing,
    /// <c>mbi.platform</c> and the core) and nothing of Office, VSTO or the add-in; C# 7.3; the product's one
    /// version; one line each in the solution. That the add-in references no StationX assembly yet is the core's
    /// guard (<c>CoreRuleGuardTests</c>), which reads "mbi.stationx" and so covers this one too.
    /// </summary>
    public class UiRuleGuardTests
    {
        private static readonly string UiFolder = Path.Combine("modules", "stationx", "mbi.stationx.ui");

        private static string RepoRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "mbiXaddin.slnx")))
                dir = dir.Parent;
            Assert.True(dir != null, "Could not find the repository root from " + AppContext.BaseDirectory);
            return dir.FullName;
        }

        private static string ReadRepoFile(params string[] parts)
        {
            string path = Path.Combine(RepoRoot(), Path.Combine(parts));
            Assert.True(File.Exists(path), "Expected a file at " + path);
            return File.ReadAllText(path);
        }

        /// <summary>Design 2.3.1's row for mbi.stationx.ui: the BCL (WinForms and Drawing are in it), the platform, the core.</summary>
        internal static bool Allowed(string assembly)
        {
            return assembly == "mscorlib" || assembly == "netstandard" || assembly == "System"
                   || assembly.StartsWith("System.", StringComparison.Ordinal)
                   || assembly == "mbi.platform" || assembly == "mbi.stationx.core";
        }

        [Fact]
        public void The_ui_references_only_what_the_dependency_table_allows()
        {
            var references = typeof(TableGrid).Assembly.GetReferencedAssemblies().Select(a => a.Name).ToList();

            Assert.Contains("mscorlib", references);
            var refused = references.Where(name => !Allowed(name)).ToList();
            Assert.True(refused.Count == 0, "mbi.stationx.ui references what design 2.3.1 does not allow it: "
                                            + string.Join(", ", refused));
        }

        [Theory]
        [InlineData("Microsoft.Office.Interop.Excel")]
        [InlineData("Microsoft.Office.Tools.Excel")]
        [InlineData("Microsoft.VisualStudio.Tools.Applications.Runtime")]
        [InlineData("mbiXaddin")]
        [InlineData("Newtonsoft.Json")]
        public void The_dependency_rule_refuses_Office_VSTO_the_add_in_and_anything_else(string assembly)
        {
            Assert.False(Allowed(assembly));
        }

        [Fact]
        public void The_ui_carries_the_product_version()
        {
            var props = Regex.Match(ReadRepoFile("Directory.Build.props"), @"<addinVersion>\s*([^<\s]+)\s*</addinVersion>");
            Assert.True(props.Success, "Directory.Build.props does not declare <addinVersion>.");

            Assert.Equal(Version.Parse(props.Groups[1].Value), typeof(TableGrid).Assembly.GetName().Version);
        }

        [Fact]
        public void The_ui_targets_net48_at_CSharp_7_3_and_its_project_references_only_the_core_and_the_platform()
        {
            string csproj = ReadRepoFile(UiFolder, "mbi.stationx.ui.csproj");

            Assert.Contains("<TargetFramework>net48</TargetFramework>", csproj);
            Assert.Contains("<LangVersion>7.3</LangVersion>", csproj);
            Assert.Contains("<Version>$(addinVersion)</Version>", csproj);
            Assert.DoesNotContain("<PackageReference", csproj);

            var projects = Regex.Matches(csproj, "<ProjectReference\\s+Include=\"([^\"]+)\"").Cast<Match>()
                                .Select(m => Path.GetFileName(m.Groups[1].Value.Replace('\\', '/').Split('/').Last()))
                                .ToList();
            Assert.Contains("mbi.stationx.core.csproj", projects);
            Assert.All(projects, p => Assert.Contains(p, new[] { "mbi.stationx.core.csproj", "mbi.platform.csproj" }));

            var references = Regex.Matches(csproj, "<Reference\\s+Include=\"([^\",]+)").Cast<Match>()
                                  .Select(m => m.Groups[1].Value.Trim())
                                  .ToList();
            Assert.All(references, r => Assert.True(Allowed(r), "mbi.stationx.ui.csproj references " + r));
        }

        [Fact]
        public void The_solution_lists_the_ui_and_its_tests()
        {
            string solution = ReadRepoFile("mbiXaddin.slnx");

            Assert.Contains("modules/stationx/mbi.stationx.ui/mbi.stationx.ui.csproj", solution);
            Assert.Contains("tests/StationX.Ui.Tests/StationX.Ui.Tests.csproj", solution);
        }
    }
}
