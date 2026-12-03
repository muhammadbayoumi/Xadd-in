using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using mbi.stationx.core;
using Xunit;

namespace StationX.Core.Tests
{
    /// <summary>
    /// The core's own rules, where a compiler cannot see them (design 2.3.1, 4.4.1; risk RK16): BCL only, C# 7.3,
    /// the product's one version, pure (no file, network, clock, randomness or culture), and not yet referenced by
    /// the add-in. The module system's piece (M1) widens these to every module assembly.
    /// </summary>
    public class CoreRuleGuardTests
    {
        private static readonly string CoreFolder = Path.Combine("modules", "stationx", "mbi.stationx.core");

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
            var references = typeof(Precision).Assembly.GetReferencedAssemblies().Select(a => a.Name).ToList();

            Assert.NotEmpty(references);
            foreach (string name in references)
            {
                bool bcl = name == "mscorlib" || name == "netstandard" || name == "System"
                           || name.StartsWith("System.", StringComparison.Ordinal);
                Assert.True(bcl, "The core references " + name + ", which is not the base class library.");
                Assert.DoesNotContain("Windows.Forms", name);
                Assert.DoesNotContain("Drawing", name);
                Assert.DoesNotContain(".Net.", name + ".");
            }
        }

        [Fact]
        public void The_core_carries_the_product_version()
        {
            var props = Regex.Match(ReadRepoFile("Directory.Build.props"), @"<addinVersion>\s*([^<\s]+)\s*</addinVersion>");
            Assert.True(props.Success, "Directory.Build.props does not declare <addinVersion>.");

            Assert.Equal(Version.Parse(props.Groups[1].Value), typeof(Precision).Assembly.GetName().Version);
        }

        [Fact]
        public void The_core_targets_net48_and_net8_at_CSharp_7_3_with_the_product_version()
        {
            string csproj = ReadRepoFile(CoreFolder, "mbi.stationx.core.csproj");

            Assert.Contains("<TargetFrameworks>net48;net8.0</TargetFrameworks>", csproj);
            Assert.Contains("<LangVersion>7.3</LangVersion>", csproj);
            Assert.Contains("<Version>$(addinVersion)</Version>", csproj);
            Assert.DoesNotContain("PackageReference", csproj);
            Assert.DoesNotContain("ProjectReference", csproj);
        }

        [Fact]
        public void The_add_in_does_not_reference_the_core_before_the_module_system_loads_it()
        {
            string addin = ReadRepoFile("mbiXaddin", "mbiXaddin.csproj");

            Assert.DoesNotContain("mbi.stationx", addin, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void The_solution_lists_the_core_and_its_tests()
        {
            string solution = ReadRepoFile("mbiXaddin.slnx");

            Assert.Contains("modules/stationx/mbi.stationx.core/mbi.stationx.core.csproj", solution);
            Assert.Contains("tests/StationX.Core.Tests/StationX.Core.Tests.csproj", solution);
        }

        /// <summary>Code shapes the pure core must never contain (design 4.4.1, rules 1 and 2).</summary>
        private static readonly string[] Forbidden =
        {
            "System.IO", "System.Net", "System.Windows", "System.Drawing", "DateTime.Now", "DateTime.UtcNow",
            "DateTime.Today", "DateTimeOffset.Now", "DateTimeOffset.UtcNow", "Stopwatch", "Random(", "Environment.",
            "Console.", "CurrentCulture", "CurrentUICulture", "Thread.Sleep", "Microsoft.Office", "mbi.platform",
        };

        [Fact]
        public void The_core_source_holds_no_file_network_clock_randomness_or_thread_culture()
        {
            string folder = Path.Combine(RepoRoot(), CoreFolder);
            var files = Directory.GetFiles(folder, "*.cs", SearchOption.AllDirectories)
                                 .Where(f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar)
                                          && !f.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar))
                                 .ToList();
            Assert.NotEmpty(files);

            var found = new List<string>();
            foreach (string file in files)
            {
                string code = CodeOnly(File.ReadAllText(file));
                found.AddRange(Forbidden.Where(token => code.Contains(token))
                                        .Select(token => Path.GetFileName(file) + ": " + token));
            }

            Assert.True(found.Count == 0, "The core must stay pure: " + string.Join(", ", found));
        }

        [Fact]
        public void The_purity_scanner_sees_a_forbidden_shape_in_code_and_not_in_a_comment_or_a_string()
        {
            const string planted = "// DateTime.Now in a comment\n/* System.IO */\nvar s = \"Console.\";\nvar t = DateTime.UtcNow;";

            string code = CodeOnly(planted);

            Assert.Contains("DateTime.UtcNow", code);
            Assert.DoesNotContain("DateTime.Now", code);
            Assert.DoesNotContain("System.IO", code);
            Assert.DoesNotContain("Console.", code);
        }

        /// <summary>The source with comments, strings and character literals blanked, so only code is searched.</summary>
        private static string CodeOnly(string source)
        {
            var sb = new StringBuilder(source.Length);
            int i = 0;
            while (i < source.Length)
            {
                char c = source[i];
                char next = i + 1 < source.Length ? source[i + 1] : '\0';
                if (c == '/' && next == '/')
                {
                    while (i < source.Length && source[i] != '\n') i++;
                }
                else if (c == '/' && next == '*')
                {
                    i += 2;
                    while (i + 1 < source.Length && !(source[i] == '*' && source[i + 1] == '/')) i++;
                    i += 2;
                }
                else if (c == '@' && next == '"')
                {
                    i += 2;
                    while (i < source.Length)
                    {
                        if (source[i] == '"' && i + 1 < source.Length && source[i + 1] == '"') i += 2;
                        else if (source[i] == '"') { i++; break; }
                        else i++;
                    }
                    sb.Append("\"\"");
                }
                else if (c == '"' || c == '\'')
                {
                    char quote = c;
                    i++;
                    while (i < source.Length && source[i] != quote)
                    {
                        if (source[i] == '\\') i++;
                        i++;
                    }
                    i++;
                    sb.Append(quote).Append(quote);
                }
                else
                {
                    sb.Append(c);
                    i++;
                }
            }
            return sb.ToString();
        }
    }
}
