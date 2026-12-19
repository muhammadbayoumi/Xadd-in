using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using mbi.rebarx.core;
using Tests.Shared;
using Xunit;

namespace RebarX.Core.Tests
{
    /// <summary>
    /// The core's own rules, where a compiler cannot see them, the same StationX's core keeps (STATIONX-DESIGN.md
    /// 2.3.1, 4.4.1; risk RK16): BCL only, C# 7.3, the product's one version, pure (no file, network, clock,
    /// randomness or culture), apart from StationX, and named by the add-in's project only in project references into its
    /// folder (part R5 of plan #310).
    /// </summary>
    public class CoreRuleGuardTests
    {
        private static readonly string CoreFolder = Path.Combine("modules", "rebarx", "mbi.rebarx.core");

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
            var references = typeof(BarCutting).Assembly.GetReferencedAssemblies().Select(a => a.Name).ToList();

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

            Assert.Equal(Version.Parse(props.Groups[1].Value), typeof(BarCutting).Assembly.GetName().Version);
        }

        [Fact]
        public void The_core_targets_net48_and_net8_at_CSharp_7_3_with_the_product_version()
        {
            string csproj = ReadRepoFile(CoreFolder, "mbi.rebarx.core.csproj");

            Assert.Contains("<TargetFrameworks>net48;net8.0</TargetFrameworks>", csproj);
            Assert.Single(Regex.Matches(csproj, "<LangVersion>"));
            Assert.Contains("<LangVersion>7.3</LangVersion>", csproj);
            Assert.Contains("<Version>$(addinVersion)</Version>", csproj);
            Assert.DoesNotContain("PackageReference", csproj);
            Assert.DoesNotContain("ProjectReference", csproj);
        }

        // The core stayed out of the add-in until the module system could load it. Part R5 of plan #310 ships RebarX with
        // the add-in, as M1 part (b2) shipped StationX, so the add-in's project now names it, but only in project
        // references into modules/rebarx (ModuleProjectMentions, the rule StationX's core guard reads too).
        [Fact]
        public void The_add_in_project_names_the_module_only_in_project_references_into_its_folder()
        {
            string addin = ReadRepoFile("mbiXaddin", "mbiXaddin.csproj");

            string[] stray = ModuleProjectMentions.Stray(addin, "rebarx");

            Assert.True(stray.Length == 0,
                "The add-in's project names the module outside a project reference into modules/rebarx: " + string.Join("; ", stray));
            Assert.Contains(@"..\modules\rebarx\mbi.rebarx.ui\mbi.rebarx.ui.csproj", addin);
        }

        [Fact]
        public void The_project_reader_flags_a_rebarx_mention_outside_a_project_reference_into_its_folder()
        {
            const string planted =
                "<Project>\n"
                + "  <ItemGroup>\n"
                + "    <ProjectReference Include=\"..\\modules\\rebarx\\mbi.rebarx.ui\\mbi.rebarx.ui.csproj\" />\n"
                + "    <Compile Include=\"..\\modules\\rebarx\\mbi.rebarx.core\\Piles.cs\" />\n"
                + "    <ProjectReference Include=\"..\\modules\\stationx\\mbi.rebarx.core.csproj\" />\n"
                + "  </ItemGroup>\n"
                + "</Project>";

            Assert.Equal(new[] { "Compile", "ProjectReference" },
                ModuleProjectMentions.Stray(planted, "rebarx").Select(s => s.Split(' ')[0]).ToArray());
        }

        [Fact]
        public void The_solution_lists_the_core_and_its_tests()
        {
            string solution = ReadRepoFile("mbiXaddin.slnx");

            Assert.Contains("modules/rebarx/mbi.rebarx.core/mbi.rebarx.core.csproj", solution);
            Assert.Contains("tests/RebarX.Core.Tests/RebarX.Core.Tests.csproj", solution);
        }

        /// <summary>Code shapes the pure core must never contain (STATIONX-DESIGN.md 4.4.1, rules 1 and 2).</summary>
        private static readonly string[] Forbidden =
        {
            "System.IO", "System.Net", "System.Windows", "System.Drawing", "DateTime.Now", "DateTime.UtcNow",
            "DateTime.Today", "DateTimeOffset.Now", "DateTimeOffset.UtcNow", "Stopwatch", "Random(", "Environment.",
            "Console.", "CurrentCulture", "CurrentUICulture", "Thread.Sleep", "Microsoft.Office", "mbi.platform",
            "mbi.stationx",
        };

        [Fact]
        public void The_core_source_holds_no_file_network_clock_randomness_thread_culture_or_StationX()
        {
            string folder = Path.Combine(RepoRoot(), CoreFolder);
            var files = Directory.GetFiles(folder, "*.cs", SearchOption.AllDirectories)
                                 .Where(f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar)
                                          && !f.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar))
                                 .ToList();
            Assert.NotEmpty(files);

            var found = new List<string>();
            foreach (string file in files)
                found.AddRange(ForbiddenIn(File.ReadAllText(file)).Select(token => Path.GetFileName(file) + ": " + token));

            Assert.True(found.Count == 0, "The core must stay pure: " + string.Join(", ", found));
        }

        public static IEnumerable<object[]> ForbiddenShapes()
        {
            return Forbidden.Select(token => new object[] { token });
        }

        [Theory]
        [MemberData(nameof(ForbiddenShapes))]
        public void The_purity_scanner_finds_each_forbidden_shape_in_code_and_not_in_a_comment_or_a_string(string token)
        {
            // Each entry, followed by more code as it is in real use, is found; the same text out of the code is not.
            Assert.Contains(token, ForbiddenIn("var x = " + token + "Member;"));
            Assert.Empty(ForbiddenIn("// " + token + "\n/* " + token + " */\n"
                                     + "var s = \"" + token + "\";\nvar t = @\"" + token + "\";"));
        }

        /// <summary>The forbidden shapes in a source text's code, its comments and strings left out.</summary>
        private static List<string> ForbiddenIn(string source)
        {
            string code = CodeOnly(source);
            return Forbidden.Where(token => code.Contains(token)).ToList();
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

        [Fact]
        public void The_purity_scanner_sees_code_inside_an_interpolated_strings_braces()
        {
            // The braces of $"..." hold code in every form; their text, doubled braces and nested strings do not.
            const string planted = "var a = $\"{DateTime.Now}\";\n"
                                   + "var b = $@\"{System.IO.File.Exists(\"\"x\"\")}\";\n"
                                   + "var c = @$\"{{Stopwatch}} {Environment.TickCount}\";\n"
                                   + "var d = $\"{(f ? \"Console.\" : \"\")} {g:F2} Thread.Sleep\";";

            string code = CodeOnly(planted);

            Assert.Contains("DateTime.Now", code);
            Assert.Contains("System.IO", code);
            Assert.Contains("Environment.", code);
            Assert.DoesNotContain("Stopwatch", code);
            Assert.DoesNotContain("Console.", code);
            Assert.DoesNotContain("Thread.Sleep", code);
        }

        /// <summary>
        /// The source with comments, strings and character literals blanked, so only code is searched. The braces of
        /// an interpolated string hold code, and are searched as code. (StationX's guard has the same scanner; the
        /// modules share no code, so each keeps its own.)
        /// </summary>
        private static string CodeOnly(string source)
        {
            var sb = new StringBuilder(source.Length);
            int i = 0;
            Code(source, ref i, sb, false);
            return sb.ToString();
        }

        /// <summary>Copies code from <paramref name="i"/>; in an interpolation's braces, stops after the closing one.</summary>
        private static void Code(string s, ref int i, StringBuilder sb, bool inBraces)
        {
            int depth = 0;
            while (i < s.Length)
            {
                char c = s[i];
                char next = i + 1 < s.Length ? s[i + 1] : '\0';
                char third = i + 2 < s.Length ? s[i + 2] : '\0';
                if (c == '/' && next == '/')
                {
                    while (i < s.Length && s[i] != '\n') i++;
                }
                else if (c == '/' && next == '*')
                {
                    i += 2;
                    while (i + 1 < s.Length && !(s[i] == '*' && s[i + 1] == '/')) i++;
                    i += 2;
                }
                else if (((c == '$' && next == '@') || (c == '@' && next == '$')) && third == '"')
                {
                    i += 3;
                    Literal(s, ref i, sb, '"', true, true);
                }
                else if (c == '$' && next == '"')
                {
                    i += 2;
                    Literal(s, ref i, sb, '"', false, true);
                }
                else if (c == '@' && next == '"')
                {
                    i += 2;
                    Literal(s, ref i, sb, '"', true, false);
                }
                else if (c == '"' || c == '\'')
                {
                    i++;
                    Literal(s, ref i, sb, c, false, false);
                }
                else
                {
                    if (inBraces && c == '{') depth++;
                    if (inBraces && c == '}' && depth-- == 0)
                    {
                        i++;
                        return;
                    }
                    sb.Append(c);
                    i++;
                }
            }
        }

        /// <summary>Skips a literal's text from just after its opening quote, searching any interpolation braces as code.</summary>
        private static void Literal(string s, ref int i, StringBuilder sb, char quote, bool verbatim, bool interpolated)
        {
            sb.Append(quote).Append(quote);
            while (i < s.Length)
            {
                char c = s[i];
                char next = i + 1 < s.Length ? s[i + 1] : '\0';
                if (!verbatim && c == '\\')
                {
                    i += 2;
                }
                else if (verbatim && c == '"' && next == '"')
                {
                    i += 2;
                }
                else if (c == quote)
                {
                    i++;
                    return;
                }
                else if (interpolated && (c == '{' || c == '}') && next == c)
                {
                    i += 2;
                }
                else if (interpolated && c == '{')
                {
                    i++;
                    sb.Append(' ');
                    Code(s, ref i, sb, true);
                    sb.Append(' ');
                }
                else
                {
                    i++;
                }
            }
        }
    }
}
