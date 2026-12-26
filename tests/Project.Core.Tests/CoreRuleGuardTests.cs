using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using mbi.platform.editing;
using Xunit;

namespace Project.Core.Tests
{
    /// <summary>
    /// The project core's own rules (CLAUDE.md, "Separation"; #1956): the base class library only, so no window, no host, no
    /// module and no dispatcher; and no file and no network, which the base class library itself would give it. G7
    /// (tests/Modules.Tests) reads the net48 build's references; this reads them on each runtime the tests run on.
    /// </summary>
    public class CoreRuleGuardTests
    {
        private static readonly string CoreFolder = Path.Combine("platform", "mbi.project.core");

        /// <summary>Code shapes the core must never contain.</summary>
        private static readonly string[] Forbidden =
        {
            "System.IO", "System.Net", "System.Windows", "System.Drawing", "Microsoft.", "File.", "Directory.", "FileStream", "StreamWriter", "Registry",
            "Dispatcher", "SynchronizationContext", "mbi.window", "mbi.rebarx", "mbi.stationx", "mbi.cad",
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
        public void The_core_references_the_base_class_library_only()
        {
            List<string> references = typeof(EditService).Assembly.GetReferencedAssemblies().Select(a => a.Name).ToList();

            Assert.Equal("mbi.project.core", typeof(EditService).Assembly.GetName().Name);
            Assert.NotEmpty(references);
            Assert.All(references, name =>
            {
                Assert.True(name == "mscorlib" || name == "netstandard" || name == "System" || name.StartsWith("System.", StringComparison.Ordinal),
                    "The project core references " + name + ", which is not the base class library.");
                Assert.DoesNotContain("Windows.Forms", name);
                Assert.DoesNotContain("Drawing", name);
                Assert.DoesNotContain(".Net.", name + ".");
            });
        }

        [Fact]
        public void The_core_source_holds_no_window_host_module_file_or_network()
        {
            string obj = Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar;
            string[] files = Directory.GetFiles(Path.Combine(RepoRoot(), CoreFolder), "*.cs", SearchOption.AllDirectories)
                                      .Where(f => !f.Contains(obj)).ToArray();
            Assert.NotEmpty(files);

            string[] found = files.SelectMany(f => ForbiddenIn(File.ReadAllText(f)).Select(shape => Path.GetFileName(f) + ": " + shape)).ToArray();

            Assert.True(found.Length == 0, "The project core holds what belongs to another part: " + string.Join(", ", found));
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
        public void The_core_targets_net48_and_net8_at_CSharp_7_3_with_the_product_version_and_nothing_referenced()
        {
            string csproj = ReadRepoFile(CoreFolder, "mbi.project.core.csproj");

            Assert.Contains("<TargetFrameworks>net48;net8.0</TargetFrameworks>", csproj);
            Assert.Contains("<LangVersion>7.3</LangVersion>", csproj);
            Assert.Contains("<Version>$(addinVersion)</Version>", csproj);
            Assert.DoesNotContain("PackageReference", csproj);
            Assert.DoesNotContain("ProjectReference", csproj);
        }

        [Fact]
        public void The_solution_lists_the_core_and_its_tests()
        {
            string solution = ReadRepoFile("mbiXaddin.slnx");

            Assert.Contains("platform/mbi.project.core/mbi.project.core.csproj", solution);
            Assert.Contains("tests/Project.Core.Tests/Project.Core.Tests.csproj", solution);
        }
    }
}
