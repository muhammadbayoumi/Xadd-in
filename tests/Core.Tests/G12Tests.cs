using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using mbiXaddin.Core.Modules;
using Xunit;

namespace Core.Tests
{
    /// <summary>
    /// Guard G12 (design 2.3.2 and 2.9): a release fails when the module system's DLLs are not in the package within
    /// their budgets (D-M9). No release runs on a pull request, so these tests run G12's script, tools/release-g12.ps1,
    /// with Windows PowerShell on publish outputs built here. They hold the step of release.yml that calls it, and the
    /// steps after it, so its failure stops a release. They read what G12 reports, never its text, so a row left out of
    /// its table or a total it does not add up fails them.
    /// </summary>
    public class G12Tests
    {
        private const string G12Step = "Guard - G12, the module assemblies are packaged within their budgets";

        // D-M9's budget for mbi.platform, which no catalogue descriptor carries (design 2.3.2).
        private const long PlatformBudget = 750000;

        // D-M9: the package grows at most 15 % over the 1.0.1.78 release zip, which MS 2.5 records as 6,006,604 bytes.
        private const long PackageBaseline = 6006604;
        private const double PackageGrowth = 0.15;

        // The 1.0.1.79 dry run's package (#308), 1.1 % over the baseline.
        private const long HealthyPackage = 6071053;

        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        // A row's line, as G12 reports one under 80 % of its budget: "<row>: <total> of <budget> bytes".
        private static readonly Regex RowLineShape = new Regex("^[^:\\s]+: [0-9,]+ of [0-9,]+ bytes$");

        // A key line of a release step: "      - " before its first key and eight spaces before each other, the key quoted
        // or not, then its value if it has one on that line.
        private static readonly Regex KeyLine = new Regex("^ {6}(- |  )(['\"]?)([A-Za-z][A-Za-z0-9_-]*)\\2:(?: (.*))?$");

        // GitHub's status check functions, in any letter case. An if: that calls one loses the implicit success(), so its
        // step can run after a step before it has failed.
        private static readonly Regex StatusFunction = new Regex("\\b(always|success|failure|cancelled)\\s*\\(", RegexOptions.IgnoreCase);

        public enum Outcome { Plain, Warning, Failure }

        [Fact]
        public void A_complete_package_passes_and_each_row_holds_the_catalogue_s_assemblies_and_budget()
        {
            List<Entry> entries = HealthyEntries();
            using (Publish publish = new Publish().WithManifest(entries).WithPackage(HealthyPackage))
            {
                G12Run run = RunG12(publish);

                Assert.True(run.ExitCode == 0, run.Report);
                Assert.Equal("G12 passed.", run.Lines.Last());
                Assert.Equal(Sorted(ExpectedRows().Select(row => RowLine(row, TotalOf(row, entries)))),
                             Sorted(run.Lines.Where(line => RowLineShape.IsMatch(line))));
                Assert.All(ExpectedRows().SelectMany(row => row.Assemblies), assembly =>
                {
                    Entry entry = entries.Single(e => e.Name == assembly);
                    Assert.Contains(string.Format(Invariant, "{0}: {1:N0} bytes, digest {2}", assembly, entry.Size, entry.Digest), run.Lines);
                });
                Assert.Contains(PackageLine(HealthyPackage), run.Lines);
                Assert.DoesNotContain(run.Lines, line => line.StartsWith("::", StringComparison.Ordinal));
            }
        }

        [Theory]
        [MemberData(nameof(ShippedAssemblies))]
        public void It_fails_when_an_assembly_is_missing_from_the_manifest(string assembly)
        {
            List<Entry> entries = HealthyEntries();
            entries.RemoveAll(e => e.Name == assembly);

            AssertFailsWith(entries, assembly + " is not installed by the application manifest.");
        }

        [Fact]
        public void It_fails_when_an_assembly_is_listed_but_not_installed()
        {
            string assembly = ModuleCatalog.All.First().Assemblies.First();
            List<Entry> entries = HealthyEntries();
            entries.Single(e => e.Name == assembly).Installed = false;

            AssertFailsWith(entries, assembly + " is not installed by the application manifest.");
        }

        [Theory]
        [MemberData(nameof(ShippedAssemblies))]
        public void It_fails_when_an_assembly_has_no_digest(string assembly)
        {
            List<Entry> entries = HealthyEntries();
            entries.Single(e => e.Name == assembly).Digest = null;

            AssertFailsWith(entries, assembly + " has no digest in the application manifest.");
        }

        [Fact]
        public void It_fails_when_an_assembly_s_digest_is_empty()
        {
            string assembly = ModuleCatalog.All.First().Assemblies.First();
            List<Entry> entries = HealthyEntries();
            entries.Single(e => e.Name == assembly).Digest = "";

            AssertFailsWith(entries, assembly + " has no digest in the application manifest.");
        }

        [Theory]
        [MemberData(nameof(RowTotals))]
        public void A_row_warns_from_80_percent_of_its_budget_and_fails_above_it(string rowName, long total, Outcome outcome)
        {
            Row row = ExpectedRows().Single(r => r.Name == rowName);
            List<Entry> entries = HealthyEntries();
            // The row's first assembly takes what the total needs beyond the others, so G12 reaches it only by adding them all.
            long others = row.Assemblies.Skip(1).Sum(a => entries.Single(e => e.Name == a).Size);
            entries.Single(e => e.Name == row.Assemblies[0]).Size = total - others;

            using (Publish publish = new Publish().WithManifest(entries).WithPackage(HealthyPackage))
            {
                AssertOutcome(RunG12(publish), RowLine(row, total), outcome);
            }
        }

        [Theory]
        [MemberData(nameof(PackageSizes))]
        public void The_package_warns_from_12_percent_growth_and_fails_above_15(long size, Outcome outcome)
        {
            using (Publish publish = new Publish().WithManifest(HealthyEntries()).WithPackage(size))
            {
                AssertOutcome(RunG12(publish), PackageLine(size), outcome);
            }
        }

        [Fact]
        public void It_fails_when_the_package_is_missing()
        {
            using (Publish publish = new Publish().WithManifest(HealthyEntries()))
            {
                G12Run run = RunG12(publish);

                Assert.True(run.ExitCode != 0, run.Report);
                Assert.DoesNotContain(run.Lines, line => line.StartsWith("the package:", StringComparison.Ordinal));
                Assert.DoesNotContain("G12 passed.", run.Lines);
            }
        }

        [Fact]
        public void It_fails_when_the_publish_output_has_no_manifest()
        {
            using (Publish publish = new Publish().WithPackage(HealthyPackage))
            {
                G12Run run = RunG12(publish);

                Assert.True(run.ExitCode != 0, run.Report);
                Assert.Contains("expected one mbiXaddin.dll.manifest in the publish output, found 0.", run.Errors);
            }
        }

        [Fact]
        public void It_fails_when_the_publish_output_has_two_manifests()
        {
            using (Publish publish = new Publish()
                .WithManifest(HealthyEntries(), "mbiXaddin_1_0_1_78")
                .WithManifest(HealthyEntries(), "mbiXaddin_1_0_1_79")
                .WithPackage(HealthyPackage))
            {
                G12Run run = RunG12(publish);

                Assert.True(run.ExitCode != 0, run.Report);
                Assert.Contains("expected one mbiXaddin.dll.manifest in the publish output, found 2.", run.Errors);
            }
        }

        [Fact]
        public void The_release_runs_the_script_on_every_run_once_the_package_is_built_and_before_anything_is_published()
        {
            Step[] steps = ReleaseSteps();
            int g12 = IndexOf(steps, G12Step);

            Assert.True(IndexOf(steps, "Package") < g12, "G12 reads the package and its manifest, so it must run after the Package step.");
            Assert.True(g12 < IndexOf(steps, "Create the release in every delivery repo"), "G12 must run before the release is created.");
            // These three keys and no other, quoted or not. The step's own if: would leave G12 out of dry runs or releases,
            // continue-on-error: would let a release publish past its failure, and any other key is one these tests have
            // not weighed. A dry run reaches every step, because the publishing steps skip themselves.
            Assert.Equal(new[] { "name", "run", "shell" }, steps[g12].Keys.OrderBy(k => k, StringComparer.Ordinal));
            Assert.Equal("pwsh", steps[g12].Value("shell"));
            Assert.Equal(@"./tools/release-g12.ps1 -ApplicationFiles 'mbiXaddin\bin\Release\app.publish\Application Files' -Package '${{ steps.pkg.outputs.zip }}'",
                steps[g12].Value("run"));
        }

        // G12's failure stops a release only while each step after it keeps Actions' implicit success(). An if: that calls
        // a status function runs its step whatever G12 said, as ${{ !cancelled() && ... }} or success() || ... would. Only
        // the two steps that clean up after every run may call one: they remove the signing certificate and write the
        // run's summary (#308's tests re-review).
        [Fact]
        public void No_step_after_G12_runs_once_a_step_has_failed_but_the_two_that_clean_up()
        {
            Step[] steps = ReleaseSteps();
            Step[] after = steps.Skip(IndexOf(steps, G12Step) + 1).ToArray();
            string[] cleanUp = { "Remove the signing certificate", "Summary" };

            Assert.NotNull(after[IndexOf(after, "Create the release in every delivery repo")].Value("if"));
            string[] runAnyway = after
                .Where(step => !cleanUp.Contains(step.Name) && step.Pairs.Any(p => p.Key == "if" && StatusFunction.IsMatch(p.Value)))
                .Select(step => step.Name)
                .ToArray();
            Assert.True(runAnyway.Length == 0, "These steps run after G12 even when it has failed: " + string.Join("; ", runAnyway) + ".");
        }

        public static IEnumerable<object[]> ShippedAssemblies()
            => ExpectedRows().SelectMany(row => row.Assemblies).Select(assembly => new object[] { assembly });

        // For each row: a byte under 80 % of its budget, 80 %, the whole budget, and a byte over it.
        public static IEnumerable<object[]> RowTotals()
        {
            foreach (Row row in ExpectedRows())
            {
                long at80 = (long)Math.Ceiling(row.Budget * 0.8m);
                yield return new object[] { row.Name, at80 - 1, Outcome.Plain };
                yield return new object[] { row.Name, at80, Outcome.Warning };
                yield return new object[] { row.Name, row.Budget, Outcome.Warning };
                yield return new object[] { row.Name, row.Budget + 1, Outcome.Failure };
            }
        }

        // 12 % of the baseline is 720,792.48 bytes and 15 % is 900,990.6, so each size is a byte from a line.
        public static IEnumerable<object[]> PackageSizes()
        {
            yield return new object[] { PackageBaseline + 720792, Outcome.Plain };
            yield return new object[] { PackageBaseline + 720793, Outcome.Warning };
            yield return new object[] { PackageBaseline + 900990, Outcome.Warning };
            yield return new object[] { PackageBaseline + 900991, Outcome.Failure };
        }

        private sealed class Row
        {
            public string Name;
            public string[] Assemblies;
            public long Budget;
        }

        // What G12 must check: a row per catalogue module, with its assemblies and its descriptor's budget, and the platform's.
        private static Row[] ExpectedRows()
            => ModuleCatalog.All
                .Select(m => new Row { Name = m.Id, Assemblies = m.Assemblies.ToArray(), Budget = m.SizeBudgetBytes })
                .Concat(new[] { new Row { Name = ModuleCatalog.PlatformAssembly, Assemblies = new[] { ModuleCatalog.PlatformAssembly }, Budget = PlatformBudget } })
                .ToArray();

        private static long TotalOf(Row row, List<Entry> entries) => row.Assemblies.Sum(a => entries.Single(e => e.Name == a).Size);

        private static string RowLine(Row row, long total)
            => string.Format(Invariant, "{0}: {1:N0} of {2:N0} bytes", row.Name, total, row.Budget);

        private static string PackageLine(long size)
            => string.Format(Invariant, "the package: {0:N0} bytes, {1:P1} over 1.0.1.78's {2:N0}, of at most {3:P0}",
                size, (double)(size - PackageBaseline) / PackageBaseline, PackageBaseline, PackageGrowth);

        private static string[] Sorted(IEnumerable<string> lines) => lines.OrderBy(l => l, StringComparer.Ordinal).ToArray();

        private static void AssertFailsWith(List<Entry> entries, string problem)
        {
            using (Publish publish = new Publish().WithManifest(entries).WithPackage(HealthyPackage))
            {
                G12Run run = RunG12(publish);

                Assert.True(run.ExitCode != 0, run.Report);
                Assert.Contains("::error::G12 " + problem, run.Lines);
                Assert.DoesNotContain("G12 passed.", run.Lines);
            }
        }

        private static void AssertOutcome(G12Run run, string line, Outcome outcome)
        {
            switch (outcome)
            {
                case Outcome.Plain:
                    Assert.True(run.ExitCode == 0, run.Report);
                    Assert.Contains(line, run.Lines);
                    Assert.DoesNotContain(run.Lines, l => l.StartsWith("::", StringComparison.Ordinal));
                    break;
                case Outcome.Warning:
                    Assert.True(run.ExitCode == 0, run.Report);
                    Assert.Contains("::warning::G12 " + line + ", at 80 % of its budget or more.", run.Lines);
                    Assert.Equal("G12 passed.", run.Lines.Last());
                    break;
                case Outcome.Failure:
                    Assert.True(run.ExitCode != 0, run.Report);
                    Assert.Contains("::error::G12 " + line + ", over its budget.", run.Lines);
                    Assert.DoesNotContain("G12 passed.", run.Lines);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(outcome), outcome, null);
            }
        }

        private sealed class Entry
        {
            public string Name;
            public long Size;
            public string Digest;          // null: no hash element at all
            public bool Installed = true;  // false: listed as a prerequisite, which the installer does not copy
        }

        // Each catalogue assembly and the platform at a quarter of its row's budget, each at its own size, beside an
        // installed assembly that no row covers and a prerequisite, as the real manifest lists them.
        private static List<Entry> HealthyEntries()
        {
            var entries = new List<Entry>();
            int n = 0;
            foreach (Row row in ExpectedRows())
            {
                foreach (string assembly in row.Assemblies)
                    entries.Add(new Entry { Name = assembly, Size = row.Budget / (4 * row.Assemblies.Length) + ++n, Digest = "sha256-of-" + assembly });
            }
            entries.Add(new Entry { Name = "Newtonsoft.Json", Size = 721320, Digest = "sha256-of-Newtonsoft.Json" });
            entries.Add(new Entry { Name = "Microsoft.Office.Tools.Common", Installed = false });
            return entries;
        }

        // A publish output in a folder of its own: Application Files, with the manifests given, and the release zip.
        private sealed class Publish : IDisposable
        {
            private readonly string root = Path.Combine(Path.GetTempPath(), "g12-" + Guid.NewGuid().ToString("N"));

            public Publish() => Directory.CreateDirectory(ApplicationFiles);

            public string ApplicationFiles => Path.Combine(root, "Application Files");

            public string Package => Path.Combine(root, "1.0.1.79.zip");

            public Publish WithManifest(IEnumerable<Entry> entries, string versionFolder = "mbiXaddin_1_0_1_79")
            {
                string folder = Path.Combine(ApplicationFiles, versionFolder);
                Directory.CreateDirectory(folder);
                File.WriteAllText(Path.Combine(folder, "mbiXaddin.dll.manifest"), Manifest(entries), new UTF8Encoding(false));
                return this;
            }

            // G12 reads only the package's length, so a file of that length stands in for the zip.
            public Publish WithPackage(long bytes)
            {
                using (FileStream zip = File.Create(Package)) zip.SetLength(bytes);
                return this;
            }

            public void Dispose() => Directory.Delete(root, recursive: true);
        }

        // mbiXaddin.dll.manifest as ClickOnce writes it, cut down to what G12 reads.
        private static string Manifest(IEnumerable<Entry> entries)
        {
            var xml = new StringBuilder()
                .Append("<?xml version=\"1.0\" encoding=\"utf-8\"?>\n")
                .Append("<asmv1:assembly xsi:schemaLocation=\"urn:schemas-microsoft-com:asm.v1 assembly.adaptive.xsd\" manifestVersion=\"1.0\"")
                .Append(" xmlns:asmv1=\"urn:schemas-microsoft-com:asm.v1\" xmlns=\"urn:schemas-microsoft-com:asm.v2\"")
                .Append(" xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\" xmlns:dsig=\"http://www.w3.org/2000/09/xmldsig#\">\n");
            foreach (Entry entry in entries)
            {
                string identity = "<assemblyIdentity name=\"" + entry.Name + "\" version=\"1.0.1.79\" language=\"neutral\" processorArchitecture=\"msil\" />";
                xml.Append("  <dependency>\n");
                if (!entry.Installed)
                {
                    xml.Append("    <dependentAssembly dependencyType=\"preRequisite\" allowDelayedBinding=\"true\">" + identity + "</dependentAssembly>\n");
                }
                else
                {
                    xml.Append("    <dependentAssembly dependencyType=\"install\" allowDelayedBinding=\"true\" codebase=\"" + entry.Name + ".dll\" size=\"")
                       .Append(entry.Size.ToString(Invariant)).Append("\">\n")
                       .Append("      " + identity + "\n");
                    if (entry.Digest != null)
                    {
                        xml.Append("      <hash>\n")
                           .Append("        <dsig:Transforms><dsig:Transform Algorithm=\"urn:schemas-microsoft-com:HashTransforms.Identity\" /></dsig:Transforms>\n")
                           .Append("        <dsig:DigestMethod Algorithm=\"http://www.w3.org/2000/09/xmldsig#sha256\" />\n")
                           .Append("        <dsig:DigestValue>" + entry.Digest + "</dsig:DigestValue>\n")
                           .Append("      </hash>\n");
                    }
                    xml.Append("    </dependentAssembly>\n");
                }
                xml.Append("  </dependency>\n");
            }
            return xml.Append("</asmv1:assembly>\n").ToString();
        }

        private sealed class G12Run
        {
            public int ExitCode;
            public string[] Lines;
            public string Errors;

            public string Report => "G12 exited " + ExitCode + ":\n" + string.Join("\n", Lines) + "\n" + Errors;
        }

        // Windows PowerShell 5.1, as on the CI runner; the release runner runs the same file with PowerShell 7.
        private static G12Run RunG12(Publish publish)
        {
            var start = new ProcessStartInfo("powershell.exe")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            foreach (string argument in new[]
            {
                "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-File", Path.Combine(RepoRoot(), "tools", "release-g12.ps1"),
                "-ApplicationFiles", publish.ApplicationFiles, "-Package", publish.Package,
            })
            {
                start.ArgumentList.Add(argument);
            }

            using (Process process = Process.Start(start))
            {
                Assert.NotNull(process);
                Task<string> errors = process.StandardError.ReadToEndAsync();
                string output = process.StandardOutput.ReadToEnd();
                Assert.True(process.WaitForExit(120000), "powershell.exe did not finish running G12.");
                return new G12Run
                {
                    ExitCode = process.ExitCode,
                    Lines = output.Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l.Length > 0).ToArray(),
                    Errors = errors.Result,
                };
            }
        }

        // A step of release.yml's job: its keys in order, each with its value.
        private sealed class Step
        {
            public readonly List<KeyValuePair<string, string>> Pairs = new List<KeyValuePair<string, string>>();

            public IEnumerable<string> Keys => Pairs.Select(p => p.Key);

            public string Name => Value("name");

            public string Value(string key) => Pairs.Where(p => p.Key == key).Select(p => p.Value).FirstOrDefault();
        }

        // The steps of release.yml's one job, written as it writes them: block style, each key on its own line, and a value
        // that goes on over deeper lines, which are joined to it. A key is read as the key it is, quoted or not. A second
        // job, or a line the reader cannot place, fails the test, so no step is passed unread.
        private static Step[] ReleaseSteps()
        {
            string[] lines = File.ReadAllText(Path.Combine(RepoRoot(), ".github", "workflows", "release.yml")).Replace("\r\n", "\n").Split('\n');
            int jobs = Array.IndexOf(lines, "jobs:");
            Assert.True(jobs >= 0, "release.yml has no 'jobs:' line.");
            string[] jobIds = lines.Skip(jobs + 1)
                .TakeWhile(line => line.Length == 0 || line[0] == ' ' || line[0] == '#')
                .Where(line => Regex.IsMatch(line, "^  [^ #]"))
                .Select(line => Regex.Match(line, "^  (['\"]?)([^'\":\\s]+)\\1:").Groups[2].Value)
                .ToArray();
            Assert.True(jobIds.SequenceEqual(new[] { "release" }),
                "release.yml has jobs besides release, whose steps these tests read: " + string.Join(", ", jobIds) + ".");
            int start = Array.IndexOf(lines, "    steps:");
            Assert.True(start >= 0, "release.yml has no '    steps:' line for its job.");
            var steps = new List<Step>();
            for (int i = start + 1; i < lines.Length; i++)
            {
                string text = lines[i].TrimStart();
                int indent = lines[i].Length - text.Length;
                if (text.Length == 0 || text.StartsWith("#", StringComparison.Ordinal))
                    continue;
                if (indent < 6)
                    break;
                if (indent > 8 && steps.Count > 0)
                {
                    List<KeyValuePair<string, string>> pairs = steps[steps.Count - 1].Pairs;
                    KeyValuePair<string, string> last = pairs[pairs.Count - 1];
                    pairs[pairs.Count - 1] = new KeyValuePair<string, string>(last.Key, last.Value + "\n" + text);
                    continue;
                }
                Match key = KeyLine.Match(lines[i]);
                Assert.True(key.Success, "The reader of release.yml's steps cannot read line " + (i + 1) + ": " + lines[i]);
                if (key.Groups[1].Value == "- ")
                    steps.Add(new Step());
                Assert.True(steps.Count > 0, "release.yml's steps do not begin with a step, at line " + (i + 1) + ".");
                steps[steps.Count - 1].Pairs.Add(new KeyValuePair<string, string>(key.Groups[3].Value, key.Groups[4].Value.Trim()));
            }
            return steps.ToArray();
        }

        // The step whose name is exactly this, so a step named after it, or one that only begins the same way, is not taken.
        private static int IndexOf(Step[] steps, string name)
        {
            int at = Array.FindIndex(steps, step => step.Name == name);
            Assert.True(at >= 0, "release.yml has no step named '" + name + "'.");
            return at;
        }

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
