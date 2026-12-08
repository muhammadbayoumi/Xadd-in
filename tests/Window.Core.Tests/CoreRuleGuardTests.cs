using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using mbi.window.core;
using Xunit;
using Xunit.Abstractions;

namespace Window.Core.Tests
{
    /// <summary>
    /// The window core's own rules, where a compiler cannot see them: BCL only, so it depends on no module, on
    /// mbi.platform, WinForms or Excel (the owner, #231, issuecomment-7507302329); C# 7.3 (risk RK16); the
    /// product's one version; and not yet referenced by the add-in. Once G7 (#230) lands, its dependency table
    /// holds the first rule for every production project, this one included.
    /// </summary>
    public class CoreRuleGuardTests
    {
        private static readonly string CoreFolder = Path.Combine("platform", "mbi.window.core");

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

        [Fact]
        public void The_core_references_the_base_class_library_only()
        {
            var references = typeof(NavigationHistory).Assembly.GetReferencedAssemblies().Select(a => a.Name).ToList();

            Assert.NotEmpty(references);
            foreach (string name in references)
            {
                bool bcl = name == "mscorlib" || name == "netstandard" || name == "System"
                           || name.StartsWith("System.", StringComparison.Ordinal);
                Assert.True(bcl, "The window core references " + name + ", which is not the base class library.");
                Assert.DoesNotContain("Windows.Forms", name);
                Assert.DoesNotContain("Drawing", name);
            }
        }

        [Fact]
        public void The_core_embeds_no_interop_types()
        {
            // A reference with EmbedInteropTypes, the way the add-in references Excel, copies the interop types the code
            // uses into the core and leaves no assembly reference for the test above to see. Each copied type carries
            // [TypeIdentifier]. G7 (#230) finds embedded types the same way.
            var embedded = typeof(NavigationHistory).Assembly.GetTypes()
                .Where(type => type.IsDefined(typeof(TypeIdentifierAttribute), false))
                .Select(type => type.FullName)
                .ToList();

            Assert.Empty(embedded);
        }

        [Fact]
        public void The_core_carries_the_product_version()
        {
            var props = Regex.Match(ReadRepoFile("Directory.Build.props"), @"<addinVersion>\s*([^<\s]+)\s*</addinVersion>");
            Assert.True(props.Success, "Directory.Build.props does not declare <addinVersion>.");

            Assert.Equal(Version.Parse(props.Groups[1].Value), typeof(NavigationHistory).Assembly.GetName().Version);
        }

        [Fact]
        public void The_core_targets_net48_and_net8_at_CSharp_7_3_with_nothing_referenced()
        {
            string csproj = ReadRepoFile(CoreFolder, "mbi.window.core.csproj");

            Assert.Contains("<TargetFrameworks>net48;net8.0</TargetFrameworks>", csproj);
            Assert.Contains("<LangVersion>7.3</LangVersion>", csproj);
            Assert.Contains("<Version>$(addinVersion)</Version>", csproj);
            Assert.Contains("<TreatWarningsAsErrors>true</TreatWarningsAsErrors>", csproj);
            Assert.DoesNotContain("PackageReference", csproj);
            Assert.DoesNotContain("ProjectReference", csproj);
        }

        [Fact]
        public void The_add_in_does_not_reference_the_core_before_the_window_uses_it()
        {
            string addin = ReadRepoFile("mbiXaddin", "mbiXaddin.csproj");

            Assert.DoesNotContain("mbi.window", addin, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void The_solution_lists_the_core_and_its_tests()
        {
            string solution = ReadRepoFile("mbiXaddin.slnx");

            Assert.Contains("platform/mbi.window.core/mbi.window.core.csproj", solution);
            Assert.Contains("tests/Window.Core.Tests/Window.Core.Tests.csproj", solution);
        }
    }

    /// <summary>
    /// Which runtime and bitness ran these tests. CI's x86 leg sets CI_TEST_PROCESS_BITS=32, and a leg that silently
    /// ran 64-bit would fail here instead of passing as a second x64 run.
    /// </summary>
    public class RuntimeLegTests
    {
        private readonly ITestOutputHelper _output;

        public RuntimeLegTests(ITestOutputHelper output)
        {
            _output = output;
        }

        [Fact]
        public void The_process_has_the_bitness_the_leg_asked_for()
        {
            int bits = IntPtr.Size * 8;
            _output.WriteLine("CI-SUMMARY: " + RuntimeInformation.FrameworkDescription + ", " + bits + "-bit, "
                              + RuntimeInformation.ProcessArchitecture);

            string wanted = Environment.GetEnvironmentVariable("CI_TEST_PROCESS_BITS");
            if (!string.IsNullOrEmpty(wanted))
                Assert.Equal(int.Parse(wanted, CultureInfo.InvariantCulture), bits);
        }
    }
}
