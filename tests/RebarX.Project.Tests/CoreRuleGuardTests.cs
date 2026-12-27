using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using mbi.rebarx.project;
using Xunit;

namespace RebarX.Project.Tests
{
    /// <summary>
    /// The rules of RebarX's project half (CLAUDE.md, "Separation"; #1956 task 11): the base class library, the project core, the drawing core and
    /// RebarX's own core. Nothing here opens a file, paints, or knows a window, a page, a host or another product, so RebarX is the same on every
    /// host. DependencyRuleTests reads the built assembly; this reads the source too, so the reason is named.
    /// </summary>
    public class CoreRuleGuardTests
    {
        private static readonly string Folder = Path.Combine("modules", "rebarx", "mbi.rebarx.project");

        /// <summary>Code shapes the project half must never contain.</summary>
        private static readonly string[] Forbidden =
        {
            "System.Net", "System.Windows", "System.Drawing.Imaging", "System.Drawing.Drawing2D", "Graphics", "Bitmap", "Microsoft.", "File.", "Directory.", "FileStream",
            "FileInfo", "DirectoryInfo", "StreamReader", "StreamWriter", "Registry.", "Process.", "Dispatcher", "mbi.window", "mbi.platform.window", "mbi.stationx", "mbi.cad",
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
        public void It_references_the_base_class_library_and_the_three_cores_only()
        {
            string[] cores = { "mbi.project.core", "mbi.drawing.core", "mbi.rebarx.core" };
            List<string> references = typeof(RebarXProduct).Assembly.GetReferencedAssemblies().Select(a => a.Name).ToList();

            Assert.Equal("mbi.rebarx.project", typeof(RebarXProduct).Assembly.GetName().Name);
            Assert.All(cores, core => Assert.Contains(core, references));
            Assert.All(references.Except(cores), name =>
            {
                Assert.True(name == "mscorlib" || name == "netstandard" || name == "System" || name.StartsWith("System.", StringComparison.Ordinal),
                    "RebarX's project half references " + name + ", which is not the base class library.");
                Assert.DoesNotContain("Windows.Forms", name);
                Assert.True(name == "System.Drawing" || name == "System.Drawing.Primitives" || !name.Contains("Drawing"), "RebarX's project half references " + name + ", which paints.");
            });
        }

        [Fact]
        public void Its_source_holds_no_painter_window_host_file_or_network()
        {
            string obj = Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar;
            string[] files = Directory.GetFiles(Path.Combine(RepoRoot(), Folder), "*.cs", SearchOption.AllDirectories).Where(f => !f.Contains(obj)).ToArray();
            Assert.True(files.Length > 40, files.Length + " files");

            string[] found = files.SelectMany(f => ForbiddenIn(File.ReadAllText(f)).Select(shape => Path.GetFileName(f) + ": " + shape)).ToArray();

            // From before the rule: the sheets' font is read from Windows' folder, once. #2486 has the host hand it over, and takes this line out.
            Assert.Equal(new[] { "SheetFont.cs: File." }, found);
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
        public void It_targets_net48_and_net8_at_CSharp_7_3_with_the_product_version_and_the_three_cores_alone()
        {
            string csproj = File.ReadAllText(Path.Combine(RepoRoot(), Folder, "mbi.rebarx.project.csproj")), solution = File.ReadAllText(Path.Combine(RepoRoot(), "mbiXaddin.slnx"));

            Assert.Contains("<TargetFrameworks>net48;net8.0</TargetFrameworks>", csproj);
            Assert.Contains("<LangVersion>7.3</LangVersion>", csproj);
            Assert.Contains("<Version>$(addinVersion)</Version>", csproj);
            Assert.DoesNotContain("PackageReference", csproj);
            Assert.Equal(3, Regex.Matches(csproj, "<ProjectReference ").Count);
            Assert.Contains("modules/rebarx/mbi.rebarx.project/mbi.rebarx.project.csproj", solution);
            Assert.Contains("tests/RebarX.Project.Tests/RebarX.Project.Tests.csproj", solution);
        }
    }
}
