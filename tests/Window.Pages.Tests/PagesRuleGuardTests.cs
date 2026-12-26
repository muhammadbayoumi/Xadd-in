using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using mbi.window.pages;
using Xunit;

namespace Window.Pages.Tests
{
    /// <summary>
    /// The pages' own rules (CLAUDE.md, "Separation"; #1956): what a product gives a window is data. The base class library and the
    /// three cores only: no control, no painter, no dispatcher, no file, no host and no product, so any window can draw it.
    /// </summary>
    public class PagesRuleGuardTests
    {
        private static readonly string PagesFolder = Path.Combine("platform", "mbi.window.pages");

        /// <summary>Code shapes the core must never contain.</summary>
        private static readonly string[] Forbidden =
        {
            "System.IO", "System.Net", "System.Windows", "System.Drawing.Imaging", "System.Drawing.Drawing2D", "Graphics", "Bitmap", "Microsoft.",
            "File.", "Directory.", "Registry.", "Dispatcher", "FileStream", "StreamWriter", "mbi.platform.hosting", "mbi.rebarx",
            "mbi.stationx", "mbi.cad",
        };

        private static string RepoRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "mbiXaddin.slnx")))
                dir = dir.Parent;
            Assert.True(dir != null, "Could not find the repository root from " + AppContext.BaseDirectory);
            return dir.FullName;
        }

        private static string ReadRepoFile(params string[] parts) => File.ReadAllText(Path.Combine(RepoRoot(), Path.Combine(parts)));

        // The forbidden shapes in a file's code. Comments are left out, since they may name what the core has none of. A
        // string is read: the core has no reason to spell a window's or a module's name either.
        private static IEnumerable<string> ForbiddenIn(string source)
        {
            string code = Regex.Replace(source, @"//[^\r\n]*|/\*.*?\*/", " ", RegexOptions.Singleline);
            return Forbidden.Where(shape => Regex.IsMatch(code, @"(?<![\w])" + (shape == "Dispatcher" ? @"\w*" : "") + Regex.Escape(shape)));
        }

        [Fact]
        public void The_pages_reference_the_base_class_library_and_the_three_cores_only()
        {
            List<string> references = typeof(PageData).Assembly.GetReferencedAssemblies().Select(a => a.Name)
                .Where(n => n != "mbi.window.core" && n != "mbi.project.core" && n != "mbi.drawing.core").ToList();

            Assert.Equal("mbi.window.pages", typeof(PageData).Assembly.GetName().Name);
            Assert.NotEmpty(references);
            Assert.All(references, name =>
            {
                Assert.True(name == "mscorlib" || name == "netstandard" || name == "System" || name.StartsWith("System.", StringComparison.Ordinal),
                    "The pages reference " + name + ", which is not the base class library.");
                Assert.DoesNotContain("Windows.Forms", name);
                Assert.DoesNotContain("Drawing", name);
                Assert.DoesNotContain(".Net.", name + ".");
            });
        }

        [Fact]
        public void The_source_holds_no_control_painter_host_module_file_or_network()
        {
            string obj = Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar;
            string[] files = Directory.GetFiles(Path.Combine(RepoRoot(), PagesFolder), "*.cs", SearchOption.AllDirectories)
                                      .Where(f => !f.Contains(obj)).ToArray();
            Assert.NotEmpty(files);

            string[] found = files.SelectMany(f => ForbiddenIn(File.ReadAllText(f)).Select(shape => Path.GetFileName(f) + ": " + shape)).ToArray();

            Assert.True(found.Length == 0, "The pages hold what belongs to another part: " + string.Join(", ", found));
        }

        public static IEnumerable<object[]> ForbiddenShapes() => Forbidden.Select(shape => new object[] { shape });

        [Theory]
        [MemberData(nameof(ForbiddenShapes))]
        public void The_reader_finds_each_shape_in_code_and_not_in_a_comment(string shape)
        {
            Assert.Contains(shape, ForbiddenIn("class C { object o = " + shape + "X; }"));
            Assert.Empty(ForbiddenIn("// " + shape + "X\n/* " + shape + "X\n */ class C { }"));
        }

        [Theory]
        [InlineData("IUiDispatcher ui;")]
        [InlineData("IShellDispatcher ui;")]
        public void The_reader_finds_a_dispatcher_by_any_name(string code) => Assert.Equal(new[] { "Dispatcher" }, ForbiddenIn(code));

        [Fact]
        public void The_project_targets_net48_and_net8_at_CSharp_7_3_with_the_product_version_and_the_three_cores()
        {
            string csproj = ReadRepoFile(PagesFolder, "mbi.window.pages.csproj");

            Assert.Contains("<TargetFrameworks>net48;net8.0</TargetFrameworks>", csproj);
            Assert.Contains("<LangVersion>7.3</LangVersion>", csproj);
            Assert.Contains("<Version>$(addinVersion)</Version>", csproj);
            Assert.DoesNotContain("PackageReference", csproj);
            Assert.Equal(new[] { "mbi.window.core", "mbi.project.core", "mbi.drawing.core" },
                         Regex.Matches(csproj, @"<ProjectReference Include=""\.\.\\([\w.]+)\\").Cast<Match>().Select(m => m.Groups[1].Value));
        }

        [Fact]
        public void The_solution_lists_the_pages_and_their_tests()
        {
            string solution = ReadRepoFile("mbiXaddin.slnx");

            Assert.Contains("platform/mbi.window.pages/mbi.window.pages.csproj", solution);
            Assert.Contains("tests/Window.Pages.Tests/Window.Pages.Tests.csproj", solution);
        }
    }
}
