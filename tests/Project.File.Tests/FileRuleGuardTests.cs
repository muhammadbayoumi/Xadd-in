using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using mbi.platform.projects;
using mbi.project.file;
using Xunit;

namespace Project.File.Tests
{
    /// <summary>
    /// The project file's own rules (CLAUDE.md, "Separation"; #1956): the base class library and the project core only, so no window, no
    /// host, no product, no network and no package. G7 (tests/Modules.Tests) reads the net48 build's references; this reads them on each
    /// runtime the tests run on, and the source, since the base class library itself would give it most of these.
    /// </summary>
    public class FileRuleGuardTests
    {
        private static readonly string Folder = Path.Combine("platform", "mbi.project.file");

        /// <summary>Code shapes it must never contain.</summary>
        private static readonly string[] Forbidden =
        {
            "System.Net", "System.Windows", "System.Drawing", "System.Diagnostics", "Microsoft.", "Registry", "Dispatcher", "SynchronizationContext",
            "mbi.window", "mbi.drawing", "mbi.cad", "mbi.rebarx", "mbi.stationx", "RebarX", "StationX",
        };

        private static string RepoRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !System.IO.File.Exists(Path.Combine(dir.FullName, "mbiXaddin.slnx"))) dir = dir.Parent;
            Assert.True(dir != null, "Could not find the repository root from " + AppContext.BaseDirectory);
            return dir.FullName;
        }

        private static string ReadRepoFile(params string[] parts) => System.IO.File.ReadAllText(Path.Combine(RepoRoot(), Path.Combine(parts)));

        // The forbidden shapes in a file's code. Comments are left out, since they may name what it has none of.
        private static IEnumerable<string> ForbiddenIn(string source)
        {
            string code = Regex.Replace(source, @"//[^\r\n]*|/\*.*?\*/", " ", RegexOptions.Singleline);
            return Forbidden.Where(shape => Regex.IsMatch(code, @"(?<![\w])" + (shape == "Dispatcher" ? @"\w*" : "") + Regex.Escape(shape)));
        }

        [Fact]
        public void It_references_the_base_class_library_and_the_project_core_only()
        {
            List<string> references = typeof(ProjectFileReader).Assembly.GetReferencedAssemblies().Select(a => a.Name).ToList();

            Assert.Equal("mbi.project.file", typeof(ProjectFileReader).Assembly.GetName().Name);
            Assert.Contains("mbi.project.core", references);
            Assert.All(references.Where(name => name != "mbi.project.core"), name =>
            {
                Assert.True(name == "mscorlib" || name == "netstandard" || name == "System" || name.StartsWith("System.", StringComparison.Ordinal),
                    "The project file references " + name + ", which is not the base class library.");
                Assert.DoesNotContain("Windows.Forms", name);
                Assert.DoesNotContain("Drawing", name);
                Assert.DoesNotContain(".Net.", name + ".");
            });
        }

        [Fact]
        public void Its_source_holds_no_window_host_product_or_network()
        {
            string obj = Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar;
            string[] files = Directory.GetFiles(Path.Combine(RepoRoot(), Folder), "*.cs", SearchOption.AllDirectories).Where(f => !f.Contains(obj)).ToArray();
            Assert.NotEmpty(files);

            string[] found = files.SelectMany(f => ForbiddenIn(System.IO.File.ReadAllText(f)).Select(shape => Path.GetFileName(f) + ": " + shape)).ToArray();

            Assert.True(found.Length == 0, "The project file holds what belongs to another part: " + string.Join(", ", found));
        }

        public static IEnumerable<object[]> ForbiddenShapes() => Forbidden.Select(shape => new object[] { shape });

        [Theory]
        [MemberData(nameof(ForbiddenShapes))]
        public void The_guard_finds_each_shape_in_code_and_not_in_a_comment(string shape)
        {
            Assert.Contains(shape, ForbiddenIn("class C { object o = " + shape + "X; }"));
            Assert.Empty(ForbiddenIn("// " + shape + "X\n/* " + shape + "X\n */ class C { }"));
        }

        [Fact]
        public void It_targets_net48_and_net8_at_CSharp_7_3_with_the_product_version_and_no_package()
        {
            string csproj = ReadRepoFile(Folder, "mbi.project.file.csproj");

            Assert.Contains("<TargetFrameworks>net48;net8.0</TargetFrameworks>", csproj);
            Assert.Contains("<LangVersion>7.3</LangVersion>", csproj);
            Assert.Contains("<Version>$(addinVersion)</Version>", csproj);
            Assert.DoesNotContain("PackageReference", csproj);
            Assert.Equal(@"..\mbi.project.core\mbi.project.core.csproj", Assert.Single(Regex.Matches(csproj, "<ProjectReference Include=\"([^\"]+)\"").Cast<Match>()).Groups[1].Value);
        }

        [Fact]
        public void The_solution_lists_it_and_its_tests()
        {
            string solution = ReadRepoFile("mbiXaddin.slnx");

            Assert.Contains("platform/mbi.project.file/mbi.project.file.csproj", solution);
            Assert.Contains("tests/Project.File.Tests/Project.File.Tests.csproj", solution);
        }
    }
}
