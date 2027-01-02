using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using mbi.stationx.project;
using Xunit;

namespace StationX.Project.Tests
{
    /// <summary>
    /// The rules of StationX's project half (CLAUDE.md, "Separation"): the base class library, the project core and
    /// StationX's own core. Nothing here opens a file, paints, or knows a window, a page, a host or another product, so
    /// StationX is the same on every host. DependencyRuleTests reads the built assembly; this reads the source too, so
    /// the reason is named.
    /// </summary>
    public class ProjectRuleGuardTests
    {
        private static readonly string Folder = Path.Combine("modules", "stationx", "mbi.stationx.project");

        /// <summary>Code shapes the project half must never contain.</summary>
        private static readonly string[] Forbidden =
        {
            "System.Net", "System.Windows", "System.Drawing", "System.Drawing.Imaging", "System.Drawing.Drawing2D", "Graphics", "Bitmap", "Microsoft.", "File.", "Directory.", "FileStream",
            "FileInfo", "DirectoryInfo", "StreamReader", "StreamWriter", "Registry.", "Process.", "Dispatcher", "mbi.window", "mbi.platform.window", "mbi.rebarx", "mbi.drawing", "mbi.cad",
            "mbi.project.file", "WorkbookRef", "IWorkbook", "IResultSheets",
        };

        private static string RepoRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "mbiXaddin.slnx"))) dir = dir.Parent;
            Assert.True(dir != null, "Could not find the repository root from " + AppContext.BaseDirectory);
            return dir.FullName;
        }

        // The forbidden shapes in a file's code, each as often as it stands there. Comments are left out, since they may name what it has none of.
        private static IEnumerable<string> ForbiddenIn(string source)
        {
            string code = Regex.Replace(source, @"//[^\r\n]*|/\*.*?\*/", " ", RegexOptions.Singleline);
            return Forbidden.SelectMany(shape => Regex.Matches(code, @"(?<![\w])" + (shape == "Dispatcher" ? @"\w*" : "") + Regex.Escape(shape)).Cast<Match>().Select(_ => shape));
        }

        [Fact]
        public void It_references_the_base_class_library_and_the_two_cores_only()
        {
            string[] cores = { "mbi.project.core", "mbi.stationx.core" };
            List<string> references = typeof(StationXTables).Assembly.GetReferencedAssemblies().Select(a => a.Name).ToList();

            Assert.Equal("mbi.stationx.project", typeof(StationXTables).Assembly.GetName().Name);
            Assert.All(cores, core => Assert.Contains(core, references));
            Assert.All(references.Except(cores), name =>
            {
                Assert.True(name == "mscorlib" || name == "netstandard" || name == "System" || name.StartsWith("System.", StringComparison.Ordinal),
                    "StationX's project half references " + name + ", which is not the base class library.");
                Assert.DoesNotContain("Windows.Forms", name);
                Assert.DoesNotContain("Drawing", name);
            });
        }

        [Fact]
        public void Its_source_holds_no_painter_window_host_file_or_network()
        {
            string obj = Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar;
            string bin = Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar;
            string[] files = Directory.GetFiles(Path.Combine(RepoRoot(), Folder), "*.cs", SearchOption.AllDirectories)
                .Where(f => !f.Contains(obj) && !f.Contains(bin))
                .ToArray();
            Assert.NotEmpty(files);

            string[] found = files.SelectMany(f => ForbiddenIn(File.ReadAllText(f)).Select(shape => Path.GetFileName(f) + ": " + shape)).ToArray();

            Assert.True(found.Length == 0, "StationX's project half holds what belongs to another part: " + string.Join(", ", found));
        }

        public static IEnumerable<object[]> ForbiddenShapes() => Forbidden.Select(shape => new object[] { shape });

        [Theory]
        [MemberData(nameof(ForbiddenShapes))]
        public void The_reader_finds_each_shape_in_code_and_not_in_a_comment(string shape)
        {
            Assert.Contains(shape, ForbiddenIn("class C { object o = " + shape + "X; }"));
            Assert.Equal(2, ForbiddenIn("a(" + shape + "X, " + shape + "Y);").Count(found => found == shape));
            Assert.Empty(ForbiddenIn("// " + shape + "X\n/* " + shape + "X\n */ class C { }"));
        }

        [Fact]
        public void It_targets_net48_and_net8_at_CSharp_7_3_with_the_product_version_and_the_two_cores_alone()
        {
            string csproj = File.ReadAllText(Path.Combine(RepoRoot(), Folder, "mbi.stationx.project.csproj"));
            string solution = File.ReadAllText(Path.Combine(RepoRoot(), "mbiXaddin.slnx"));

            Assert.Contains("<TargetFrameworks>net48;net8.0</TargetFrameworks>", csproj);
            Assert.Contains("<LangVersion>7.3</LangVersion>", csproj);
            Assert.Contains("<Version>$(addinVersion)</Version>", csproj);
            Assert.DoesNotContain("PackageReference", csproj);
            Assert.Equal(2, Regex.Matches(csproj, "<ProjectReference ").Count);
            Assert.Contains("modules/stationx/mbi.stationx.project/mbi.stationx.project.csproj", solution);
            Assert.Contains("tests/StationX.Project.Tests/StationX.Project.Tests.csproj", solution);
        }
    }
}
