using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using mbi.window.core;
using Xunit;
using Xunit.Abstractions;
#if NETCOREAPP
using System.Text.Json;
#endif

namespace Window.Core.Tests
{
    /// <summary>
    /// The window core's own rules, where a compiler cannot see them: BCL only, so it depends on no module, on
    /// mbi.platform, WinForms or Excel (the owner, #231, issuecomment-7507302329); C# 7.3 (risk RK16); the
    /// product's one version; and not yet referenced by the add-in. Each is read from what the build made or from
    /// what MSBuild decides, never from a project file's text alone. Once G7 (#230) lands, its dependency table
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
            // A name that starts with "System." proves nothing: System.Data.SQLite, the add-in's own database library,
            // has one. So each reference must also be a file of the framework these tests run on, which a package is not.
            string framework = RuntimeEnvironment.GetRuntimeDirectory();
            var references = typeof(NavigationHistory).Assembly.GetReferencedAssemblies().Select(a => a.Name).ToList();

            Assert.NotEmpty(references);
            foreach (string name in references)
            {
                bool bcl = name == "mscorlib" || name == "netstandard" || name == "System"
                           || name.StartsWith("System.", StringComparison.Ordinal);
                Assert.True(bcl, "The window core references " + name + ", which is not the base class library.");
                Assert.True(File.Exists(Path.Combine(framework, name + ".dll")),
                    "The window core references " + name + ", which is not part of the framework in " + framework + ".");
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

#if NETCOREAPP
        /// <remarks>
        /// MSBuild is asked, as CI asks it for the frameworks (merge gate #101): a later property, a props file or an
        /// import can each override what one line of the project file says. One runtime asks for all of them, since
        /// the answer does not depend on the runtime that asks.
        /// </remarks>
        [Fact]
        public void MSBuild_builds_the_core_for_net48_and_net8_at_CSharp_7_3_with_nothing_referenced()
        {
            JsonElement outer = Evaluate(null);
            Assert.Equal("", Property(outer, "TargetFramework"));
            Assert.Equal(new[] { "net48", "net8.0" },
                Property(outer, "TargetFrameworks").Split(';').Select(f => f.Trim()).Where(f => f.Length > 0)
                    .OrderBy(f => f, StringComparer.Ordinal));

            foreach (string framework in new[] { "net48", "net8.0" })
            {
                JsonElement inner = Evaluate(framework);
                Assert.True(Property(inner, "LangVersion") == "7.3", framework + ": LangVersion is " + Property(inner, "LangVersion"));
                Assert.True(IsTrue(Property(inner, "TreatWarningsAsErrors")), framework + ": warnings are not errors.");
                Assert.True(IsTrue(Property(inner, "GenerateDocumentationFile")), framework + ": no documentation file.");
                Assert.DoesNotContain("1591", Property(inner, "NoWarn"));
                Assert.DoesNotContain("1591", Property(inner, "WarningsNotAsErrors"));
                Assert.Empty(Items(inner, "ProjectReference"));
                Assert.DoesNotContain(Items(inner, "PackageReference"), item => !IsTrue(Metadata(item, "IsImplicitlyDefined")));
            }
        }

        private static JsonElement Evaluate(string framework)
        {
            var start = new ProcessStartInfo("dotnet")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            start.ArgumentList.Add("msbuild");
            start.ArgumentList.Add(Path.Combine(RepoRoot(), CoreFolder, "mbi.window.core.csproj"));
            start.ArgumentList.Add("-nologo");
            if (framework != null)
                start.ArgumentList.Add("-p:TargetFramework=" + framework);
            foreach (string property in new[] { "TargetFramework", "TargetFrameworks", "LangVersion", "TreatWarningsAsErrors",
                                                "GenerateDocumentationFile", "NoWarn", "WarningsNotAsErrors" })
                start.ArgumentList.Add("-getProperty:" + property);
            start.ArgumentList.Add("-getItem:ProjectReference");
            start.ArgumentList.Add("-getItem:PackageReference");

            using var process = Process.Start(start);
            Assert.NotNull(process);
            var error = process.StandardError.ReadToEndAsync();
            string output = process.StandardOutput.ReadToEnd();
            Assert.True(process.WaitForExit(120000), "dotnet msbuild did not finish evaluating the window core.");
            Assert.True(process.ExitCode == 0, "dotnet msbuild could not evaluate the window core: " + error.Result + output);
            using var json = JsonDocument.Parse(output);
            return json.RootElement.Clone();
        }

        private static string Property(JsonElement evaluation, string name)
            => evaluation.GetProperty("Properties").GetProperty(name).GetString() ?? "";

        private static IEnumerable<JsonElement> Items(JsonElement evaluation, string type)
            => evaluation.GetProperty("Items").GetProperty(type).EnumerateArray().ToList();

        private static string Metadata(JsonElement item, string name)
            => item.TryGetProperty(name, out JsonElement value) ? value.GetString() ?? "" : "";

        private static bool IsTrue(string value)
            => string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);
#endif

        // The platform references the core from H2 on (#588, agreed with the window session), so the add-in ships it with
        // the platform: one copy-local reference, as Core.Tests' ModuleCatalogTests holds every shipped assembly. Before
        // H2 this guard held the add-in off the core until the window used it.
        [Fact]
        public void The_add_in_ships_the_core_with_the_platform_through_one_reference()
        {
            var references = XDocument.Parse(ReadRepoFile("mbiXaddin", "mbiXaddin.csproj")).Descendants()
                .Where(element => element.Name.LocalName == "ProjectReference")
                .Select(element => (string)element.Attribute("Include"))
                .Where(include => include != null && include.IndexOf("mbi.window.core", StringComparison.OrdinalIgnoreCase) >= 0)
                .ToList();

            Assert.Equal(new[] { @"..\platform\mbi.window.core\mbi.window.core.csproj" }, references);
        }

        [Fact]
        public void The_solution_lists_the_core_and_its_tests()
        {
            // Read as XML, so a line commented out, or a path that no longer names the project, does not count as listed.
            var listed = XDocument.Parse(ReadRepoFile("mbiXaddin.slnx")).Descendants()
                .Where(element => element.Name.LocalName == "Project")
                .Select(element => (string)element.Attribute("Path"))
                .ToList();

            foreach (string project in new[] { "platform/mbi.window.core/mbi.window.core.csproj",
                                               "tests/Window.Core.Tests/Window.Core.Tests.csproj" })
            {
                Assert.Contains(project, listed);
                Assert.True(File.Exists(Path.Combine(RepoRoot(), project)), "The solution lists " + project + ", which is not there.");
            }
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
