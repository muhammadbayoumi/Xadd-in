using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using mbi.stationx.core;
using Xunit;

namespace StationX.Core.Tests
{
    /// <summary>
    /// The core's own rules, where a compiler cannot see them (design 2.3.1, 4.4.1; risk RK16): BCL only, C# 7.3,
    /// the product's one version, pure (no file, network, clock, randomness or culture), and named by the add-in's
    /// project only in the references that package it. The module system's piece (M1) widens these to every module
    /// assembly.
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

        // SX-1 kept the core out of the add-in until the module system could load it. M1 part (b2) ships the module with
        // the add-in (design 2.3.1 and 2.3.2), so the add-in's project now names it, but only in project references into
        // modules/stationx: never a linked source file, a binary reference or a copied DLL, any of which would put the
        // module in the add-in's own build. That each of those references is copy-local and under no condition is
        // ModuleCatalogTests' rule (Core.Tests). Which of the add-in's files may name a module type is G1c's rule
        // (design 2.9), which M1 part (b3) builds.
        [Fact]
        public void The_add_in_project_names_the_module_only_in_project_references_into_its_folder()
        {
            string[] stray = StrayModuleMentions(ReadRepoFile("mbiXaddin", "mbiXaddin.csproj"));

            Assert.True(stray.Length == 0,
                "The add-in's project names the module outside a project reference into modules/stationx: " + string.Join("; ", stray));
        }

        [Fact]
        public void The_project_reader_flags_a_linked_source_a_binary_reference_and_a_copied_dll_but_not_a_project_reference()
        {
            const string planted =
                "<Project xmlns=\"http://schemas.microsoft.com/developer/msbuild/2003\">\n"
                + "  <!-- mbi.stationx.ui ships with the add-in -->\n"
                + "  <ItemGroup>\n"
                + "    <ProjectReference Include=\"..\\modules\\stationx\\mbi.stationx.ui\\mbi.stationx.ui.csproj\"><Name>mbi.stationx.ui</Name></ProjectReference>\n"
                + "    <Compile Include=\"..\\modules\\stationx\\mbi.stationx.core\\Profile.cs\"><Link>Profile.cs</Link></Compile>\n"
                + "    <Reference Include=\"mbi.stationx.core\"><HintPath>..\\lib\\core.dll</HintPath></Reference>\n"
                + "    <Content Include=\"..\\modules\\stationx\\bin\\ui.dll\" />\n"
                + "    <ProjectReference Include=\"..\\elsewhere\\mbi.stationx.core.csproj\" />\n"
                + "  </ItemGroup>\n"
                + "</Project>";

            string[] stray = StrayModuleMentions(planted);

            Assert.Equal(new[] { "Compile", "Reference", "Content", "ProjectReference" }, stray.Select(s => s.Split(' ')[0]).ToArray());
        }

        /// <summary>What names the module in a project file: its assemblies' prefix, or its folder.</summary>
        private static readonly string[] ModuleTokens = { "mbi.stationx", @"modules\stationx", "modules/stationx" };

        /// <summary>
        /// Each element of a project file that names the module and is not inside a project reference into
        /// modules/stationx, as "element include". Comments are not elements, so they are not read.
        /// </summary>
        private static string[] StrayModuleMentions(string project)
        {
            return XDocument.Parse(project).Root.DescendantsAndSelf()
                .Where(e => NamesTheModule(e) && !InsideAModuleReference(e))
                .Select(e => e.Name.LocalName + " " + ((string)e.Attribute("Include") ?? e.Value.Trim()))
                .ToArray();
        }

        /// <summary>The element's own attributes and text, not its children's: each child is judged on its own.</summary>
        private static bool NamesTheModule(XElement element)
        {
            IEnumerable<string> own = element.Attributes().Select(a => a.Value)
                                             .Concat(element.Nodes().OfType<XText>().Select(t => t.Value));
            return own.Any(text => ModuleTokens.Any(token => text.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0));
        }

        private static bool InsideAModuleReference(XElement element)
        {
            XElement reference = element.AncestorsAndSelf().FirstOrDefault(e => e.Name.LocalName == "ProjectReference");
            string include = reference == null ? null : (string)reference.Attribute("Include");
            return include != null
                   && include.Replace('/', '\\').StartsWith(@"..\modules\stationx\", StringComparison.OrdinalIgnoreCase);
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
        /// an interpolated string hold code, and are searched as code.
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
