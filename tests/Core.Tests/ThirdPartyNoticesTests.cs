using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace Core.Tests
{
    /// <summary>
    /// #625: the published add-in carries the notices of the third-party work in it, in <c>THIRD-PARTY-NOTICES.txt</c>
    /// beside its DLL. These tests hold the file to what ships, which they read from the add-in's project: its
    /// packages, and through its project references every module project's packages and notice files. A package with no
    /// section, a section of another version or of a package that left, a notice whose text differs from its source, and
    /// a project that stops shipping the file each fail.
    ///
    /// When a package is added or bumped, read its copyright line and licence from the package itself (its licence file,
    /// or its nuspec) and look inside its DLLs for work that needs a section of its own, as <c>Svg.dll</c> carries W3C's
    /// SVG 1.1 DTD and <c>SQLite.Interop.dll</c> carries zlib. WebView2's four files carry none (1.0.3537.50, read 2026-12-28): the
    /// two works its own notice names, ANTLR's runtime and StringTemplate, are in the package's build tools, which do not ship.
    ///
    /// What the add-in takes in Debug alone does not count: an item under exactly that condition is in no release.
    /// </summary>
    public class ThirdPartyNoticesTests
    {
        private const string FileName = "THIRD-PARTY-NOTICES.txt";
        private const string AddIn = "mbiXaddin/mbiXaddin.csproj";

        // What the add-in's project lists that needs no section, and why.
        private static readonly Dictionary<string, string> NoSection = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "System.Data.SQLite.Core", "Holds no file: it only brings Stub.System.Data.SQLite.Core.NetFramework, which has the DLLs." },
            { "System.IO.Compression", "Its DLL (4.1.2.0) does not ship: the build takes .NET Framework 4.8's own, which is newer (4.2.0.0)." },
            { "Microsoft.Office.Tools.Common.v4.0.Utilities", "Microsoft's own file for Office add-ins, which Visual Studio's redistribution list lets a program ship. No notice comes with it." },
        };

        // The works of others that a package's own DLLs carry, found by reading the DLLs, by the package that brings them.
        private static readonly Dictionary<string, string> InsidePackages = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "Microsoft.Extensions.DependencyInjection", "Third-party notices of .NET 10.0.1" },
            { "Stub.System.Data.SQLite.Core.NetFramework", "zlib 1.3.1" },
            { "Svg", "SVG 1.1 DTD" },
        };

        // How each licence the file names ends, so a text that was cut short fails.
        private static readonly Dictionary<string, string> LastWords = new Dictionary<string, string>
        {
            // With no full stop: Microsoft's file for WinUI, which mbi's notice copies, ends without one.
            { "MIT License", "OTHER DEALINGS IN THE SOFTWARE" },
            // WebView2's alone. The works in its own notice end in the same words, so the notice's first line stands with them.
            { "BSD 3-Clause License", "EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE. --- NOTICE.txt ---" },
            { "for the works in its notice too", "StringTemplate4 4.0.9-rc1 - BSD 3-Clause" },
            { "Microsoft Public License (MS-PL)", "fitness for a particular purpose and non-infringement." },
            { "Apache License 2.0", "END OF TERMS AND CONDITIONS" },
            { "ISC License", "THE USE OR PERFORMANCE OF THIS SOFTWARE." },
            { "zlib License", "This notice may not be removed or altered from any source distribution." },
            { "W3C permission notice", "It is provided \"as is\" without expressed or implied warranty." },
            { "Public domain", "for any purpose, commercial or non-commercial, and by any means." },
            { "Several, each with its notice below", "License notice for Avx512Vbmi base64 encoding / decoding" },
        };

        // ── the file holds what ships ──

        [Fact]
        public void The_file_has_a_section_for_every_third_party_work_that_ships_and_for_nothing_else()
        {
            string[] problems = Problems(ReadRepoFile("mbiXaddin/" + FileName), Shipped.Read(RepoRoot(), AddIn));

            Assert.True(problems.Length == 0, FileName + ": " + string.Join(" ", problems));
        }

        // A package's section names its version, which the test above holds. React is no package of the add-in's: the web window's
        // page is built with it, so its version is the page's.
        [Fact]
        public void React_s_section_names_the_version_that_the_page_is_built_with()
        {
            using (JsonDocument page = JsonDocument.Parse(ReadRepoFile("platform/mbi.window.web/app/package.json")))
            {
                string version = page.RootElement.GetProperty("dependencies").GetProperty("react").GetString();
                Assert.Contains("\nReact " + version + "\n", Lines(ReadRepoFile("mbiXaddin/" + FileName)));
            }
        }

        // The reader reaches each place a third-party work comes from, so the test above cannot pass by finding nothing.
        [Fact]
        public void What_ships_is_read_from_packages_config_the_module_projects_and_their_notice_files()
        {
            Shipped shipped = Shipped.Read(RepoRoot(), AddIn);

            Assert.Contains("Newtonsoft.Json", shipped.Works.Select(w => w.Name));
            Assert.Contains("Microsoft.Office.Tools.Common.v4.0.Utilities", shipped.Works.Select(w => w.Name));
            Assert.Contains("mbi.platform.dll", shipped.Assemblies);
            Assert.Contains("mbi.cad.dll", shipped.Assemblies);
            Assert.Contains("mbi.window.web.dll", shipped.Assemblies);
            Assert.Equal(
                new[]
                {
                    "platform/mbi.cad/ACadSharp-LICENSE.txt",
                    "platform/mbi.platform/DesignSystem/Generated/clay-NOTICE.txt",
                    "platform/mbi.platform/DesignSystem/Generated/mbi-NOTICE.txt",
                    "platform/mbi.platform/DesignSystem/Generated/supabase-NOTICE.txt",
                    "platform/mbi.platform/Window/lucide-LICENSE.txt",
                    "platform/mbi.window.web/app/react-LICENSE.txt",
                },
                shipped.Notices.Keys.OrderBy(k => k, StringComparer.Ordinal));
        }

        [Fact]
        public void Every_work_that_needs_no_section_is_still_one_the_add_in_lists()
        {
            string[] listed = Shipped.Read(RepoRoot(), AddIn).Works.Select(w => w.Name).ToArray();

            Assert.All(NoSection.Keys, name => Assert.Contains(name, listed, StringComparer.OrdinalIgnoreCase));
        }

        private const string DebugOnly = " Condition=\" '$(Configuration)' == 'Debug' \"";
        private const string PlantedReference = "<ProjectReference Include=\"..\\part\\part.csproj\" />";
        private const string PlantedPlace = "<Reference Include=\"Pack\"><HintPath>..\\packages\\Pack.1.0\\lib\\Pack.dll</HintPath></Reference>";

        private static string Group(string items, string condition = "") => "<ItemGroup" + condition + ">" + items + "</ItemGroup>";

        // A project that references one of ours, which has a notice beside it, and names the folder of a package it lists.
        [Theory]
        [InlineData("both in Debug alone", DebugOnly, DebugOnly, "", "")]
        [InlineData("both without a condition", "", "", "", "Pack 1.0; part/icons-NOTICE.txt")]
        [InlineData("the package alone in Debug", "", DebugOnly, "", "part/icons-NOTICE.txt")]
        [InlineData("not Release", " Condition=\" '$(Configuration)' != 'Release' \"", " Condition=\" '$(Configuration)' != 'Release' \"", "", "Pack 1.0; part/icons-NOTICE.txt")]
        [InlineData("where the file exists", " Condition=\"Exists('x')\"", " Condition=\"Exists('x')\"", "", "Pack 1.0; part/icons-NOTICE.txt")]
        [InlineData("one of the package's two places in every build", DebugOnly, DebugOnly, "<Import Project=\"..\\packages\\Pack.1.0\\build\\Pack.targets\" />", "Pack 1.0")]
        public void What_only_a_Debug_build_takes_does_not_ship(string shape, string onReference, string onPackage, string more, string expected)
        {
            string root = Path.Combine(Path.GetTempPath(), "mbi-notices-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(Path.Combine(root, "app"));
                Directory.CreateDirectory(Path.Combine(root, "part"));
                File.WriteAllText(Path.Combine(root, "app", "packages.config"), "<packages><package id=\"Pack\" version=\"1.0\" /></packages>");
                File.WriteAllText(Path.Combine(root, "app", "app.csproj"),
                    "<Project>" + Group(PlantedReference, onReference) + Group(PlantedPlace, onPackage) + more + "</Project>");
                File.WriteAllText(Path.Combine(root, "part", "part.csproj"), "<Project />");
                File.WriteAllText(Path.Combine(root, "part", "icons-NOTICE.txt"), PlantedNotice);

                Shipped shipped = Shipped.Read(root, "app/app.csproj");

                Assert.True(expected == string.Join("; ", shipped.Works.Select(w => w.Name + " " + w.Version).Concat(shipped.Notices.Keys)), shape);
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }

        // Nothing in the project says that such a package stays out of a release.
        [Fact]
        public void A_package_that_the_project_names_nowhere_ships()
        {
            string root = Path.Combine(Path.GetTempPath(), "mbi-notices-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(root);
                File.WriteAllText(Path.Combine(root, "packages.config"), "<packages><package id=\"Pack\" version=\"1.0\" /></packages>");
                File.WriteAllText(Path.Combine(root, "app.csproj"), "<Project />");

                Assert.Equal(("Pack", "1.0"), Assert.Single(Shipped.Read(root, "app.csproj").Works));
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }

        private const string PlantedNotice = "Copyright (c) Planted\nOTHER DEALINGS IN THE SOFTWARE.";

        private static string Section(string title, string body = PlantedNotice, string inside = null, string licence = "MIT License")
            => new string('=', 80) + "\n" + title + "\n" + new string('=', 80) + "\n" + (inside == null ? "" : "Inside:     " + inside + "\n")
               + "Used for:   Testing.\nLicence:    " + licence + "\nCopyright:  Copyright (c) Planted\n\n" + body + "\n\n";

        // One of each: a package, a work inside that package, and a work whose notice sits in a module project's source.
        private static readonly string Pack = Section("Pack 1.0"), InPack = Section("Part", inside: "Pack 1.0"),
            InSource = Section("Icons", "The icons' notice.\n" + PlantedNotice, "mbi.planted.dll");

        public static IEnumerable<object[]> PlantedFiles()
        {
            object[] Planted(string shape, string file, params string[] problems) => new object[] { shape, file, problems };
            const string noticeLost = "No section starts with planted/icons-NOTICE.txt word for word.";

            yield return Planted("whole", "Words before the first section.\n\n" + Pack + InPack + InSource);
            yield return Planted("whole, with Windows line endings", (Pack + InPack + InSource).Replace("\n", "\r\n"));
            yield return Planted("without the package's section", InPack + InSource, "Pack 1.0 ships and has no section.");
            yield return Planted("with another version", Section("Pack 0.9") + InPack + InSource,
                "Pack 1.0 ships and has no section.", "The section 'Pack 0.9' names nothing that ships.");
            yield return Planted("with a package that left", Pack + InPack + InSource + Section("Gone 2.0"), "The section 'Gone 2.0' names nothing that ships.");
            yield return Planted("with a package that ships no file", Pack + InPack + InSource + Section("System.IO.Compression 4.3.0"),
                "The section 'System.IO.Compression 4.3.0' names nothing that ships.");
            yield return Planted("with a section twice", Pack + Pack + InPack + InSource, "Pack 1.0 has 2 sections.");
            yield return Planted("with a work inside a package that left", Pack + Section("Part", inside: "Pack 1.0, Gone 2.0") + InSource,
                "The section 'Part' is inside Gone 2.0, which does not ship.");
            yield return Planted("with a notice whose text differs", Pack + InPack + InSource.Replace("icons' notice", "icons notice"),
                noticeLost, "The section 'Icons' is inside mbi.planted.dll and starts with no notice from its source.");
            yield return Planted("without the notice's section", Pack + InPack, noticeLost);
            yield return Planted("with the notice under another section's title", Pack + InPack + InSource.Substring(InSource.IndexOf("Used for:", StringComparison.Ordinal)), noticeLost);
            yield return Planted("with a section whose notice left the source", Pack + InPack + InSource + Section("Old icons", inside: "mbi.planted.dll"),
                "The section 'Old icons' is inside mbi.planted.dll and starts with no notice from its source.");
            yield return Planted("without a copyright line", Pack.Replace("Copyright:  Copyright (c) Planted\n", "") + InPack + InSource,
                "The section 'Pack 1.0' has no 'Copyright:' line.");
            yield return Planted("with a licence cut short", Section("Pack 1.0", "Copyright (c) Planted") + InPack + InSource,
                "The section 'Pack 1.0' does not hold the MIT License to its end.");
            yield return Planted("with a licence this test does not know", Section("Pack 1.0", licence: "Some License") + InPack + InSource,
                "The section 'Pack 1.0' names no licence in LastWords.");
            yield return Planted("empty", "", "Pack 1.0 ships and has no section.", noticeLost);
        }

        [Theory]
        [MemberData(nameof(PlantedFiles))]
        public void The_file_s_reader_finds_what_is_wrong_and_passes_the_whole_file(string shape, string file, string[] expected)
        {
            var shipped = new Shipped();
            shipped.Works.Add(("Pack", "1.0"));
            shipped.Works.Add(("System.IO.Compression", "4.3.0"));
            shipped.Assemblies.Add("mbi.planted.dll");
            shipped.Notices.Add("planted/icons-NOTICE.txt", "The icons' notice.\r\n" + PlantedNotice.Replace("\n", "\r\n") + "\r\n");

            string[] problems = Problems(file, shipped);

            Assert.True(expected.SequenceEqual(problems),
                shape + ": expected [" + string.Join(" | ", expected) + "], found [" + string.Join(" | ", problems) + "].");
        }

        // ── the project ships the file ──

        // The shape System.Data.SQLite.dll.config ships in (#291): a Content item with no folder, so it lands beside the
        // DLL, copied to the output and published, under no condition. The Office targets publish every Content item
        // (ResolveManifestFiles over ContentWithTargetPath). CI cannot build the add-in, so any other shape fails here.
        private static string ShippingProblem(string project)
        {
            XElement root = XDocument.Parse(project).Root;
            XElement[] items = root.Descendants()
                .Where(e => e.Attributes().Any(a => a.Value.Contains(FileName, StringComparison.OrdinalIgnoreCase))).ToArray();
            if (items.Length != 1)
                return items.Length + " items name the file; it ships through one.";
            XElement item = items[0], group = item.Parent;
            string found = item.Name.LocalName + "(" + string.Join(", ", item.Attributes().Select(a => a.Name.LocalName + "=" + a.Value)) + ") "
                + string.Join(", ", item.Elements().Select(e => e.Name.LocalName + e.Attributes().FirstOrDefault() + "=" + e.Value.Trim()));
            if (found != "Content(Include=" + FileName + ") CopyToOutputDirectory=PreserveNewest, PublishState=Include")
                return "The item that names the file is " + found + ".";
            return group.Name.LocalName == "ItemGroup" && !group.HasAttributes && group.Parent == root
                ? null : "The item is not in an unconditional ItemGroup directly under <Project>.";
        }

        [Fact]
        public void The_add_in_s_project_ships_the_file_beside_its_DLL()
        {
            Assert.Null(ShippingProblem(ReadRepoFile(AddIn)));
        }

        private const string Copied = "<CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory>", Published = "<PublishState>Include</PublishState>";

        [Theory]
        [InlineData("<ItemGroup><Content Include=\"THIRD-PARTY-NOTICES.txt\">" + Copied + Published + "</Content></ItemGroup>", true)]
        [InlineData("<ItemGroup><!-- <Content Include=\"THIRD-PARTY-NOTICES.txt\">" + Copied + Published + "</Content> --></ItemGroup>", false)]
        [InlineData("<ItemGroup><None Include=\"THIRD-PARTY-NOTICES.txt\">" + Copied + Published + "</None></ItemGroup>", false)]
        [InlineData("<ItemGroup><Content Include=\"THIRD-PARTY-NOTICES.txt\">" + Copied + "</Content></ItemGroup>", false)]
        [InlineData("<ItemGroup><Content Include=\"THIRD-PARTY-NOTICES.txt\">" + Copied + "<PublishState>Exclude</PublishState></Content></ItemGroup>", false)]
        [InlineData("<ItemGroup><Content Include=\"THIRD-PARTY-NOTICES.txt\">" + Published + "</Content></ItemGroup>", false)]
        [InlineData("<ItemGroup><Content Include=\"Notes\\THIRD-PARTY-NOTICES.txt\">" + Copied + Published + "</Content></ItemGroup>", false)]
        [InlineData("<ItemGroup><Content Include=\"THIRD-PARTY-NOTICES.txt\"><Link>Notes\\N.txt</Link>" + Copied + Published + "</Content></ItemGroup>", false)]
        [InlineData("<ItemGroup Condition=\"'$(Configuration)' == 'Debug'\"><Content Include=\"THIRD-PARTY-NOTICES.txt\">" + Copied + Published + "</Content></ItemGroup>", false)]
        [InlineData("<ItemGroup><Content Include=\"THIRD-PARTY-NOTICES.txt\">" + Copied + Published + "</Content><Content Remove=\"THIRD-PARTY-NOTICES.txt\" /></ItemGroup>", false)]
        public void Only_the_plain_published_Content_item_passes(string body, bool ships)
        {
            string problem = ShippingProblem("<Project xmlns=\"http://schemas.microsoft.com/developer/msbuild/2003\">" + body + "</Project>");

            Assert.True(ships == (problem == null), body + ": " + (problem ?? "passed."));
        }

        // ── the readers ──

        private static readonly Regex Head = new Regex("^={80}\n(?<title>.+)\n={80}\n", RegexOptions.Multiline);

        // What is wrong with the file, against what ships. A section is a title between two rules of 80 =, its lines
        // (Inside:, Used for:, Licence:, Copyright:), an empty line and its text. Without Inside: it is a package's, and
        // its title is the package and its version. With it, the work sits inside those packages, or inside a DLL of our
        // own, and then its text starts with the notice that sits in that project's source.
        private static string[] Problems(string file, Shipped shipped)
        {
            string text = Lines(file);
            Match[] heads = Head.Matches(text).ToArray();
            var sections = heads.Select((head, i) =>
            {
                int start = head.Index + head.Length, end = i + 1 < heads.Length ? heads[i + 1].Index : text.Length;
                string[] halves = text.Substring(start, end - start).Split("\n\n", 2);
                return (Title: head.Groups["title"].Value, Fields: halves[0], Body: "\n" + halves.Last().Trim('\n') + "\n");
            }).ToArray();
            string[] works = shipped.Works.Where(w => !NoSection.ContainsKey(w.Name)).Select(w => (w.Name + " " + w.Version).Trim()).ToArray();
            string[] titles = works.Concat(InsidePackages.Where(p => shipped.Works.Any(w => w.Name == p.Key)).Select(p => p.Value)).ToArray();
            string[] notices = shipped.Notices.Values.Select(n => "\n" + Lines(n).Trim('\n') + "\n").ToArray();
            string Field(string fields, string name) => Regex.Match(fields, "^" + name + ": +(.+)$", RegexOptions.Multiline).Groups[1].Value;
            var problems = new List<string>();

            foreach (string work in titles)
            {
                int count = sections.Count(s => s.Title == work);
                if (count != 1)
                    problems.Add(count == 0 ? work + " ships and has no section." : work + " has " + count + " sections.");
            }
            problems.AddRange(shipped.Notices.Keys.Where((_, i) => !sections.Any(s => s.Body.StartsWith(notices[i], StringComparison.Ordinal)))
                .Select(path => "No section starts with " + path + " word for word."));

            foreach (var section in sections)
            {
                string its = "The section '" + section.Title + "' ", licence = Field(section.Fields, "Licence");
                string[] inside = Field(section.Fields, "Inside").Split(", ", StringSplitOptions.RemoveEmptyEntries);
                if (inside.Length == 0 && !works.Contains(section.Title))
                    problems.Add(its + "names nothing that ships.");
                problems.AddRange(inside.Where(i => !works.Contains(i) && !shipped.Assemblies.Contains(i)).Select(i => its + "is inside " + i + ", which does not ship."));
                problems.AddRange(inside.Where(shipped.Assemblies.Contains).Where(_ => !notices.Any(n => section.Body.StartsWith(n, StringComparison.Ordinal)))
                    .Select(i => its + "is inside " + i + " and starts with no notice from its source."));

                problems.AddRange(new[] { "Used for", "Licence", "Copyright" }.Where(f => Field(section.Fields, f) == "").Select(f => its + "has no '" + f + ":' line."));
                string[] known = LastWords.Keys.Where(l => licence.Contains(l, StringComparison.Ordinal)).ToArray();
                if (licence != "" && known.Length == 0)
                    problems.Add(its + "names no licence in LastWords.");
                string body = Regex.Replace(section.Body, "\\s+", " ");
                problems.AddRange(known.Where(l => !body.Contains(LastWords[l], StringComparison.Ordinal)).Select(l => its + "does not hold the " + l + " to its end."));
            }
            return problems.ToArray();
        }

        // What a set of projects puts in the add-in's package, read from the projects and every project they reference.
        private sealed class Shipped
        {
            // A notice file in source, by the names this repository and its packages give them: x-LICENSE.txt, x-NOTICE.txt.
            private static readonly Regex NoticeFile = new Regex(@"(^|[-_. ])(licen[cs]e|notices?|copying)(\.(txt|md))?$", RegexOptions.IgnoreCase);

            /// <summary>Each package with its version, and each DLL copied from elsewhere, with none.</summary>
            public readonly HashSet<(string Name, string Version)> Works = new HashSet<(string, string)>();

            /// <summary>The DLLs our own projects build.</summary>
            public readonly HashSet<string> Assemblies = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            /// <summary>The notice files beside our own source: the path from the repository root, and the text.</summary>
            public readonly SortedDictionary<string, string> Notices = new SortedDictionary<string, string>(StringComparer.Ordinal);

            public static Shipped Read(string root, params string[] projects)
            {
                var shipped = new Shipped();
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var open = new Queue<string>(projects.Select(p => Path.GetFullPath(Path.Combine(root, p))));
                while (open.Count > 0)
                {
                    string path = open.Dequeue();
                    if (!seen.Add(path))
                        continue;
                    string folder = Path.GetDirectoryName(path), config = Path.Combine(folder, "packages.config");
                    XElement[] items = XDocument.Load(path).Descendants().ToArray();
                    XElement[] Of(string name) => items.Where(e => e.Name.LocalName == name && e.Attribute("Include") != null).ToArray();
                    // A package this project takes in Debug alone: every place that names its folder stands under that condition.
                    // One that the project names nowhere counts, since nothing says that it stays out.
                    bool OnlyInDebug(XElement package)
                    {
                        string named = @"packages\" + (string)package.Attribute("id") + "." + (string)package.Attribute("version") + @"\";
                        bool Names(string text) => text.Replace('/', '\\').IndexOf(named, StringComparison.OrdinalIgnoreCase) >= 0;
                        XElement[] places = items.Where(e => e.Attributes().Any(a => Names(a.Value)) || e.Nodes().OfType<XText>().Any(t => Names(t.Value))).ToArray();
                        return places.Length > 0 && places.All(DebugOnly);
                    }
                    string Child(XElement item, string name) => item.Elements().FirstOrDefault(e => e.Name.LocalName == name)?.Value.Trim() ?? "";

                    shipped.Assemblies.Add((items.FirstOrDefault(e => e.Name.LocalName == "AssemblyName")?.Value ?? Path.GetFileNameWithoutExtension(path)) + ".dll");
                    foreach (XElement package in Of("PackageReference"))
                        shipped.Works.Add(((string)package.Attribute("Include"), (string)package.Attribute("Version") ?? Child(package, "Version")));
                    if (File.Exists(config))
                        foreach (XElement package in XDocument.Load(config).Root.Elements("package").Where(p => !OnlyInDebug(p)))
                            shipped.Works.Add(((string)package.Attribute("id"), (string)package.Attribute("version")));
                    foreach (XElement copied in Of("Reference").Where(r => Child(r, "Private") == "True" && !Child(r, "HintPath").StartsWith(@"..\packages\")))
                        shipped.Works.Add((((string)copied.Attribute("Include")).Split(',')[0], ""));

                    foreach (string file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Where(f => NoticeFile.IsMatch(Path.GetFileName(f))))
                    {
                        string relative = Path.GetRelativePath(root, file).Replace('\\', '/');
                        if (Path.GetFileName(file) != FileName && !relative.Split('/').Any(part => part == "bin" || part == "obj" || part == "node_modules"))
                            shipped.Notices[relative] = File.ReadAllText(file);
                    }
                    foreach (XElement reference in Of("ProjectReference").Where(r => !DebugOnly(r)))
                        open.Enqueue(Path.GetFullPath(Path.Combine(folder, ((string)reference.Attribute("Include")).Replace('\\', Path.DirectorySeparatorChar))));
                }
                return shipped;
            }

            // Whether an item is taken in a Debug build alone: it, or an element over it, has this condition to the letter.
            // Any other condition counts as shipping, also one that comes to the same.
            private static bool DebugOnly(XElement item) =>
                item.AncestorsAndSelf().Any(e => ((string)e.Attribute("Condition"))?.Trim() == "'$(Configuration)' == 'Debug'");
        }

        private static string Lines(string text) => text.Replace("\r\n", "\n");

        private static string ReadRepoFile(string path) => File.ReadAllText(Path.Combine(RepoRoot(), path));

        private static string RepoRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "mbiXaddin.slnx")))
                dir = dir.Parent;

            Assert.True(dir != null, "Could not locate the repository root from " + AppContext.BaseDirectory);
            return dir.FullName;
        }
    }
}
