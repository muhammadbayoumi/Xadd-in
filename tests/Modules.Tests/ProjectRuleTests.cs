using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace Modules.Tests
{
    /// <summary>
    /// The rules every production project keeps, over the one list of them (Repo.ProductionProjects).
    ///
    /// Risk RK16's guard: every production project compiles at C# 7.3 (design 2.3.1). The add-in's legacy project
    /// compiles at 7.3 on the release runner and CI never builds it, so a newer syntax in a library CI builds at a
    /// higher level would first fail in a release. The rule is read from the project files, as MSBuild reads them:
    /// one unconditional LangVersion property, 7.3, that no Directory.Build.targets above the project can override.
    ///
    /// Guard G10's version rule: every production assembly carries addinVersion, so one release has one number
    /// (design 2.3.1, 2.6.6). It reads the built assemblies, so a literal version or an override from anywhere fails it.
    /// It lives here rather than in Core.Tests' VersionConsistencyTests, on the owner's answer of 2026-12-09 (#127).
    /// </summary>
    public class ProjectRuleTests
    {
        [Fact]
        public void Every_production_project_compiles_at_CSharp_7_3()
        {
            IReadOnlyList<string> projects = Repo.ProductionProjects();

            // The first piece's three are among them, so a search that finds nothing cannot pass.
            var names = projects.Select(Repo.AssemblyNameOf).ToList();
            foreach (string expected in new[] { "mbi.platform", "mbi.stationx.core", "mbi.stationx.ui" })
                Assert.Contains(expected, names);

            string root = Repo.Root();
            var problems = projects
                .Select(path => new { path, problem = LangVersionProblem(File.ReadAllText(path)) ?? OverridingTargets(path, root) })
                .Where(p => p.problem != null)
                .Select(p => Relative(p.path, root) + ": " + p.problem)
                .ToList();

            Assert.True(problems.Count == 0, "Production projects compile at C# 7.3 (risk RK16): " + string.Join("; ", problems));
        }

        [Fact]
        public void Every_production_assembly_carries_the_addin_version()
        {
            string expected = AddinVersion(File.ReadAllText(Path.Combine(Repo.Root(), "Directory.Build.props")));
            var names = Repo.ProductionProjects().Select(Repo.AssemblyNameOf).ToList();

            // The first piece's three are among them, so a search that finds nothing cannot pass.
            foreach (string required in new[] { "mbi.platform", "mbi.stationx.core", "mbi.stationx.ui" })
                Assert.Contains(required, names);

            var problems = names
                .Select(name => VersionProblem(Assembly.Load(new AssemblyName(name)), expected))
                .Where(problem => problem != null)
                .ToList();

            Assert.True(problems.Count == 0,
                "Every production assembly carries addinVersion " + expected + " (guard G10, design 2.3.1): " + string.Join("; ", problems));
        }

        [Fact]
        public void The_version_rule_reads_addinVersion_and_holds_both_the_assembly_and_the_file_version()
        {
            Assert.Equal("1.2.3.4", AddinVersion("<Project><PropertyGroup><addinVersion> 1.2.3.4 </addinVersion></PropertyGroup></Project>"));
            Assert.Throws<InvalidOperationException>(() => AddinVersion("<Project><PropertyGroup /></Project>"));

            // This test assembly takes no version from addinVersion, which makes it a known case.
            Assembly own = typeof(ProjectRuleTests).Assembly;
            string ownVersion = own.GetName().Version.ToString();
            Assert.Null(VersionProblem(own, ownVersion));
            Assert.Equal("Modules.Tests's assembly version is " + ownVersion, VersionProblem(own, "0.0.0.1"));

            // mscorlib keeps assembly version 4.0.0.0 while its file version moves with each release of the framework,
            // so it is a known case of a matching assembly version and a different file version.
            Assembly corlib = typeof(object).Assembly;
            Assert.StartsWith("mscorlib's file version is 4.", VersionProblem(corlib, corlib.GetName().Version.ToString()));
        }

        [Theory]
        [InlineData("<Project><PropertyGroup><LangVersion>7.3</LangVersion></PropertyGroup></Project>", null)]
        [InlineData("<Project><PropertyGroup><LangVersion> 7.3 </LangVersion></PropertyGroup></Project>", null)]
        [InlineData("<Project xmlns=\"http://schemas.microsoft.com/developer/msbuild/2003\"><PropertyGroup><LangVersion>7.3</LangVersion></PropertyGroup></Project>", null)]
        [InlineData("<Project><PropertyGroup><TargetFramework>net48</TargetFramework></PropertyGroup></Project>", "declares no LangVersion")]
        [InlineData("<Project><PropertyGroup><!-- <LangVersion>7.3</LangVersion> --></PropertyGroup></Project>", "declares no LangVersion")]
        [InlineData("<Project><PropertyGroup><LangVersion>latest</LangVersion></PropertyGroup></Project>", "LangVersion is latest, not 7.3")]
        [InlineData("<Project><PropertyGroup><LangVersion>7</LangVersion></PropertyGroup></Project>", "LangVersion is 7, not 7.3")]
        [InlineData("<Project><PropertyGroup><LangVersion>7.3</LangVersion><LangVersion>latest</LangVersion></PropertyGroup></Project>", "declares LangVersion 2 times")]
        [InlineData("<Project><PropertyGroup Condition=\"'$(TargetFramework)' == 'net48'\"><LangVersion>7.3</LangVersion></PropertyGroup></Project>", "LangVersion is not an unconditional project property")]
        [InlineData("<Project><PropertyGroup><LangVersion Condition=\"'$(Configuration)' == 'Release'\">7.3</LangVersion></PropertyGroup></Project>", "LangVersion is not an unconditional project property")]
        [InlineData("<Project><Choose><When Condition=\"true\"><PropertyGroup><LangVersion>7.3</LangVersion></PropertyGroup></When></Choose></Project>", "LangVersion is not an unconditional project property")]
        public void The_rule_reads_LangVersion_as_MSBuild_would(string project, string expected)
        {
            Assert.Equal(expected, LangVersionProblem(project));
        }

        [Fact]
        public void A_Directory_Build_targets_that_sets_LangVersion_is_found_from_the_project_up_to_the_root()
        {
            string scratch = Path.Combine(Path.GetTempPath(), "rk16-" + Guid.NewGuid().ToString("N"));
            string root = Path.Combine(scratch, "repo");
            string project = Path.Combine(root, "platform", "mbi.example", "mbi.example.csproj");
            Directory.CreateDirectory(Path.GetDirectoryName(project));
            const string Sets = "<Project><PropertyGroup><LangVersion>latest</LangVersion></PropertyGroup></Project>";
            try
            {
                File.WriteAllText(project, "<Project />");
                Assert.Null(OverridingTargets(project, root));

                // Above the root is outside the repository, and not read.
                File.WriteAllText(Path.Combine(scratch, "Directory.Build.targets"), Sets);
                Assert.Null(OverridingTargets(project, root));

                // One that sets something else overrides nothing.
                File.WriteAllText(Path.Combine(root, "Directory.Build.targets"), "<Project><PropertyGroup><Deterministic>true</Deterministic></PropertyGroup></Project>");
                Assert.Null(OverridingTargets(project, root));

                File.WriteAllText(Path.Combine(root, "Directory.Build.targets"), Sets);
                Assert.Equal("Directory.Build.targets sets LangVersion after the project", OverridingTargets(project, root));

                File.WriteAllText(Path.Combine(root, "platform", "Directory.Build.targets"), Sets);
                Assert.Equal(Path.Combine("platform", "Directory.Build.targets") + " sets LangVersion after the project",
                             OverridingTargets(project, root));
            }
            finally
            {
                Directory.Delete(scratch, recursive: true);
            }
        }

        /// <summary>Why a project file does not pin C# 7.3, or null when it does.</summary>
        public static string LangVersionProblem(string projectXml)
        {
            XElement root = XDocument.Parse(projectXml).Root;
            var declared = root.Descendants().Where(e => e.Name.LocalName == "LangVersion").ToList();

            if (declared.Count == 0) return "declares no LangVersion";
            if (declared.Count > 1) return "declares LangVersion " + declared.Count + " times";

            XElement property = declared[0];
            XElement group = property.Parent;
            bool unconditional = property.Attribute("Condition") == null
                                 && group != null && group.Name.LocalName == "PropertyGroup" && group.Attribute("Condition") == null
                                 && group.Parent == root;
            if (!unconditional) return "LangVersion is not an unconditional project property";

            string value = property.Value.Trim();
            return value == "7.3" ? null : "LangVersion is " + value + ", not 7.3";
        }

        /// <summary>
        /// The product's one version, as Directory.Build.props declares it. VersionConsistencyTests (Core.Tests) and the
        /// window core's CoreRuleGuardTests read the same property with this same pattern, so the three cannot read it
        /// differently; making them one reader is recorded as an issue.
        /// </summary>
        public static string AddinVersion(string propsText)
        {
            Match declared = Regex.Match(propsText, @"<addinVersion>\s*([^<\s]+)\s*</addinVersion>");
            if (!declared.Success) throw new InvalidOperationException("Directory.Build.props declares no addinVersion.");
            return declared.Groups[1].Value;
        }

        /// <summary>Why a built assembly does not carry the expected version, or null when it does.</summary>
        public static string VersionProblem(Assembly assembly, string expected)
        {
            AssemblyName name = assembly.GetName();
            string file = assembly.GetCustomAttribute<AssemblyFileVersionAttribute>()?.Version;
            if (name.Version.ToString() != expected) return name.Name + "'s assembly version is " + name.Version;
            if (file != expected) return name.Name + "'s file version is " + (file ?? "missing");
            return null;
        }

        /// <summary>
        /// A Directory.Build.targets between the project and the repository root is imported after the project body,
        /// so a LangVersion there would win over the project's own. Null when there is none.
        /// </summary>
        public static string OverridingTargets(string projectPath, string repositoryRoot)
        {
            string root = Path.GetFullPath(repositoryRoot).TrimEnd(Path.DirectorySeparatorChar);
            for (var dir = new DirectoryInfo(Path.GetDirectoryName(projectPath)); dir != null; dir = dir.Parent)
            {
                string targets = Path.Combine(dir.FullName, "Directory.Build.targets");
                if (File.Exists(targets) && File.ReadAllText(targets).IndexOf("LangVersion", StringComparison.OrdinalIgnoreCase) >= 0)
                    return Relative(targets, root) + " sets LangVersion after the project";
                if (string.Equals(dir.FullName.TrimEnd(Path.DirectorySeparatorChar), root, StringComparison.OrdinalIgnoreCase))
                    break;
            }
            return null;
        }

        private static string Relative(string path, string root)
            => path.Substring(root.TrimEnd(Path.DirectorySeparatorChar).Length).TrimStart(Path.DirectorySeparatorChar);
    }
}
