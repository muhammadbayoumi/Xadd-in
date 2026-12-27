using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using mbi.rebarx.pages;
using Xunit;

namespace RebarX.Pages.Tests
{
    /// <summary>
    /// The rules of RebarX's pages (CLAUDE.md, "Separation"; #1956 task 11): what RebarX gives a window is data. The base class library, the window's own
    /// pages and core, the project and drawing cores, and RebarX's core and project half: no control, no painter, no dispatcher, no file, no host and
    /// no other product, so any window can draw it.
    /// </summary>
    public class PagesRuleGuardTests
    {
        private static readonly string Folder = Path.Combine("modules", "rebarx", "mbi.rebarx.pages");

        /// <summary>Code shapes the pages must never contain.</summary>
        private static readonly string[] Forbidden =
        {
            "System.IO", "System.Xml", "XDocument", "XmlWriter", "XmlReader", "ZipFile", "System.Net", "System.Windows", "System.Drawing.Imaging", "System.Drawing.Drawing2D", "Graphics", "Bitmap", "Microsoft.", "File.", "Directory.", "FileStream",
            "FileInfo", "DirectoryInfo", "StreamReader", "StreamWriter", "Registry.", "Process.", "Dispatcher", "TableEditor.", "TableView", "RebarXContent", "mbi.window.web", "mbi.platform.hosting", "mbi.stationx", "mbi.cad",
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
        public void It_references_the_base_class_library_and_what_is_data_only()
        {
            string[] data = { "mbi.window.pages", "mbi.window.core", "mbi.project.core", "mbi.drawing.core", "mbi.rebarx.core", "mbi.rebarx.project" };
            List<string> references = typeof(RebarXPaged).Assembly.GetReferencedAssemblies().Select(a => a.Name).ToList();

            Assert.Equal("mbi.rebarx.pages", typeof(RebarXPaged).Assembly.GetName().Name);
            Assert.Contains("mbi.window.pages", references);
            Assert.All(references.Except(data), name =>
            {
                Assert.True(name == "mscorlib" || name == "netstandard" || name == "System" || name.StartsWith("System.", StringComparison.Ordinal),
                    "RebarX's pages' half references " + name + ", which is not the base class library.");
                Assert.DoesNotContain("Windows.Forms", name);
                Assert.True(name == "System.Drawing" || name == "System.Drawing.Primitives" || !name.Contains("Drawing"), "RebarX's pages' half references " + name + ", which paints.");
            });
        }

        [Fact]
        public void Its_source_holds_no_painter_window_host_file_or_network()
        {
            string obj = Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar;
            string[] files = Directory.GetFiles(Path.Combine(RepoRoot(), Folder), "*.cs", SearchOption.AllDirectories).Where(f => !f.Contains(obj)).ToArray();
            Assert.True(files.Length > 7, files.Length + " files");

            string[] found = files.SelectMany(f => ForbiddenIn(File.ReadAllText(f)).Select(shape => Path.GetFileName(f) + ": " + shape)).ToArray();

            Assert.True(found.Length == 0, "RebarX's pages hold what belongs to another part: " + string.Join(", ", found));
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
        public void It_targets_net48_and_net8_at_CSharp_7_3_with_the_product_version_and_what_is_data_alone()
        {
            string csproj = File.ReadAllText(Path.Combine(RepoRoot(), Folder, "mbi.rebarx.pages.csproj")), solution = File.ReadAllText(Path.Combine(RepoRoot(), "mbiXaddin.slnx"));

            Assert.Contains("<TargetFrameworks>net48;net8.0</TargetFrameworks>", csproj);
            Assert.Contains("<LangVersion>7.3</LangVersion>", csproj);
            Assert.Contains("<Version>$(addinVersion)</Version>", csproj);
            Assert.DoesNotContain("PackageReference", csproj);
            Assert.Equal(6, Regex.Matches(csproj, "<ProjectReference ").Count);
            Assert.Contains("modules/rebarx/mbi.rebarx.pages/mbi.rebarx.pages.csproj", solution);
            Assert.Contains("tests/RebarX.Pages.Tests/RebarX.Pages.Tests.csproj", solution);
        }
    }
}
