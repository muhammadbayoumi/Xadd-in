using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using mbi.platform.drawing;
using Xunit;

namespace Drawing.Core.Tests
{
    /// <summary>
    /// The drawings' own rules (CLAUDE.md, "Separation"; #1956 task 11): the base class library, the project core for a row's
    /// name, and System.Drawing's value types. Nothing here paints, opens a file or knows a window, a host or a module, so a
    /// drawing is the same on every host. The net8.0 build has no GDI+, so a Bitmap or a Font fails to compile there; this
    /// reads the source too, so the reason is named.
    /// </summary>
    public class CoreRuleGuardTests
    {
        private static readonly string CoreFolder = Path.Combine("platform", "mbi.drawing.core");

        /// <summary>Code shapes the core must never contain.</summary>
        private static readonly string[] Forbidden =
        {
            "System.Net", "System.Windows", "System.Drawing.Imaging", "System.Drawing.Drawing2D", "Graphics", "Bitmap", "Microsoft.",
            "File.", "Directory.", "FileStream", "StreamWriter", "Registry.", "Dispatcher", "mbi.window", "mbi.platform.window", "mbi.platform.hosting", "mbi.rebarx",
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
        public void The_core_references_the_base_class_library_and_the_project_core_only()
        {
            List<string> references = typeof(Scene).Assembly.GetReferencedAssemblies().Select(a => a.Name).Where(n => n != "mbi.project.core").ToList();

            Assert.Equal("mbi.drawing.core", typeof(Scene).Assembly.GetName().Name);
            Assert.NotEmpty(references);
            Assert.All(references, name =>
            {
                Assert.True(name == "mscorlib" || name == "netstandard" || name == "System" || name.StartsWith("System.", StringComparison.Ordinal),
                    "The drawing core references " + name + ", which is not the base class library.");
                Assert.DoesNotContain("Windows.Forms", name);
                Assert.True(name == "System.Drawing" || name == "System.Drawing.Primitives" || !name.Contains("Drawing"), "The drawing core references " + name + ", which paints.");
                Assert.DoesNotContain(".Net.", name + ".");
            });
        }

        [Fact]
        public void The_core_source_holds_no_painter_window_host_module_file_or_network()
        {
            string obj = Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar;
            string[] files = Directory.GetFiles(Path.Combine(RepoRoot(), CoreFolder), "*.cs", SearchOption.AllDirectories)
                                      .Where(f => !f.Contains(obj)).ToArray();
            Assert.NotEmpty(files);

            string[] found = files.SelectMany(f => ForbiddenIn(File.ReadAllText(f)).Select(shape => Path.GetFileName(f) + ": " + shape)).ToArray();

            Assert.True(found.Length == 0, "The drawing core holds what belongs to another part: " + string.Join(", ", found));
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
        public void The_core_targets_net48_and_net8_at_CSharp_7_3_with_the_product_version_and_the_project_core_alone()
        {
            string csproj = ReadRepoFile(CoreFolder, "mbi.drawing.core.csproj");

            Assert.Contains("<TargetFrameworks>net48;net8.0</TargetFrameworks>", csproj);
            Assert.Contains("<LangVersion>7.3</LangVersion>", csproj);
            Assert.Contains("<Version>$(addinVersion)</Version>", csproj);
            Assert.DoesNotContain("PackageReference", csproj);
            Assert.Single(Regex.Matches(csproj, "<ProjectReference ").Cast<Match>());
            Assert.Contains(@"..\mbi.project.core\mbi.project.core.csproj", csproj);
        }

        [Fact]
        public void The_solution_lists_the_core_and_its_tests()
        {
            string solution = ReadRepoFile("mbiXaddin.slnx");

            Assert.Contains("platform/mbi.drawing.core/mbi.drawing.core.csproj", solution);
            Assert.Contains("tests/Drawing.Core.Tests/Drawing.Core.Tests.csproj", solution);
        }
    }
}
