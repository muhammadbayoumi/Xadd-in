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
    /// their budgets (D-M9), except that the platform's size only warns (#2012), and when a file of the web window is not in it at any
    /// size (#2674). No release runs on a pull request, so these tests run G12's script, tools/release-g12.ps1,
    /// with Windows PowerShell on publish outputs built here. They hold the step of release.yml that calls it, and the
    /// steps around it, so G12 runs before anything is published and its failure stops a release. They read what G12
    /// reports, never its text, so a row left out of its table or a total it does not add up fails them.
    /// </summary>
    public class G12Tests
    {
        private const string G12Step = "Guard - G12, the module assemblies are packaged within their budgets";

        private const string G12Command = @"./tools/release-g12.ps1 -ApplicationFiles 'mbiXaddin\bin\Release\app.publish\Application Files' -Package '${{ steps.pkg.outputs.zip }}'";

        private const string CreateStep = "Create the release in every delivery repo";

        private const string RewriteStep = "Rewrite version.json in every delivery repo";

        // D-M9's budget for mbi.platform, which no catalogue descriptor carries (design 2.3.2).
        private const long PlatformBudget = 750000;

        // D-M9's budget for mbi.cad and ACadSharp, RebarX's DWG and DXF export (#1181): the owner's choice on #1182.
        private const long CadBudget = 2000000;

        // D-M9: the package grows at most 15 % over a measured release zip: 1.0.1.89's 6,447,911 bytes since the owner
        // rebaselined it, «Rebaseline at 1.0.1.89 (Recommended)» (#1182). It was 1.0.1.78's 6,006,604 bytes (MS 2.5).
        private const long PackageBaseline = 6447911;
        private const string PackageRelease = "1.0.1.89";
        private const double PackageGrowth = 0.15;

        // 1.0.1.89's own package: no growth over the baseline.
        private const long HealthyPackage = 6447911;

        // What the web window needs beside its own assemblies: WebView2's two, and its loader for 64-bit and 32-bit Excel, which
        // the manifest lists as files, by their path in the package.
        private static readonly string[] WebView2Files =
        {
            "Microsoft.Web.WebView2.Core", "Microsoft.Web.WebView2.WinForms",
            @"runtimes\win-x64\native\WebView2Loader.dll", @"runtimes\win-x86\native\WebView2Loader.dll",
        };

        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        // A row's line, as G12 reports one under 80 % of its budget: "<row>: <total> of <budget> bytes".
        private static readonly Regex RowLineShape = new Regex("^[^:\\s]+: [0-9,]+ of [0-9,]+ bytes$");

        // A key line of a release step: "      - " before its first key and eight spaces before each other, the key quoted
        // or not, then its value if it has one on that line.
        private static readonly Regex KeyLine = new Regex("^ {6}(- |  )(['\"]?)([A-Za-z][A-Za-z0-9_-]*)\\2:(?: (.*))?$");

        // GitHub's status check functions, in any letter case. An if: that calls one loses the implicit success(), so its
        // step can run after a step before it has failed.
        private static readonly Regex StatusFunction = new Regex("\\b(always|success|failure|cancelled)\\s*\\(", RegexOptions.IgnoreCase);

        // The steps release.yml runs before G12, each weighed by these tests: they check out, read and guard the version,
        // restore, import the signing certificate, build, guard the build and package it. None of them publishes.
        private static readonly string[] WeighedBeforeG12 =
        {
            "Checkout", "Read addinVersion", "Guard - tag matches addinVersion", "Guard - version is newer than what is published",
            "NuGet restore", "Import the signing certificate", "Publish (Release)", "Guard - built assembly reports addinVersion", "Package",
        };

        public enum Outcome { Plain, Warning, OverButPasses, Failure }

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
                Assert.All(ExpectedRows().SelectMany(row => row.Assemblies).Concat(WebWindow()), name =>
                {
                    Entry entry = entries.Single(e => e.Name == name);
                    Assert.Contains(string.Format(Invariant, "{0}: {1:N0} bytes, digest {2}", name, entry.Size, entry.Digest), run.Lines);
                });
                Assert.Contains(WebWindowLine(entries), run.Lines);
                Assert.Contains(PackageLine(HealthyPackage), run.Lines);
                Assert.DoesNotContain(run.Lines, line => line.StartsWith("::", StringComparison.Ordinal));
            }
        }

        // Every other file is missing and the rest have no digest, then the other way round, so each is named for its own fault.
        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        public void It_names_each_file_of_the_web_window_that_is_missing_and_each_one_without_a_digest(int missing)
        {
            string[] files = WebWindow();
            bool IsMissing(string name) => Array.IndexOf(files, name) % 2 == missing;
            List<Entry> entries = HealthyEntries();
            entries.RemoveAll(e => files.Contains(e.Name) && IsMissing(e.Name));
            entries.Where(e => files.Contains(e.Name)).ToList().ForEach(e => e.Digest = null);

            using (Publish publish = new Publish().WithManifest(entries).WithPackage(HealthyPackage))
            {
                G12Run run = RunG12(publish);

                Assert.True(run.ExitCode != 0, run.Report);
                Assert.Equal(
                    files.Select(name => "::error::G12 " + name + (IsMissing(name) ? " is not installed by" : " has no digest in") + " the application manifest."),
                    run.Lines.Where(line => line.StartsWith("::error::", StringComparison.Ordinal)));
            }
        }

        // The package's cap is the one limit that stops a release for its size (the owner, #2012).
        [Fact]
        public void The_web_window_s_files_pass_at_any_size()
        {
            List<Entry> entries = HealthyEntries();
            foreach (Entry entry in entries.Where(e => WebWindow().Contains(e.Name)))
                entry.Size *= 10;

            using (Publish publish = new Publish().WithManifest(entries).WithPackage(HealthyPackage))
            {
                AssertOutcome(RunG12(publish), WebWindowLine(entries), Outcome.Plain);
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
        public void A_row_warns_from_80_percent_of_its_budget_and_above_it_fails_unless_it_only_warns(string rowName, long total, Outcome outcome)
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
        public void The_release_runs_G12_on_every_run_once_the_package_is_built_and_publishes_nothing_before_it_or_after_it_fails()
        {
            string[] problems = ReleaseProblems(File.ReadAllText(Path.Combine(RepoRoot(), ".github", "workflows", "release.yml")));

            Assert.True(problems.Length == 0, string.Join("\n", problems));
        }

        [Theory]
        [MemberData(nameof(PlantedWorkflows))]
        public void The_release_checks_pass_only_a_workflow_that_keeps_G12_in_its_place(string shape, string workflow, string[] expected)
        {
            string[] problems = ReleaseProblems(workflow);

            Assert.True(expected.SequenceEqual(problems),
                shape + ": expected [" + string.Join(" | ", expected) + "], found [" + string.Join(" | ", problems) + "].");
        }

        // release.yml's shape, cut down to the steps the checks read, then each shape they must find wrong: one for each
        // branch of the reader and for each rule (#308's tests reviews 3 and 4). A shape the reader cannot read is a problem
        // at the line it stops on.
        public static IEnumerable<object[]> PlantedWorkflows()
        {
            var none = new string[0];
            yield return Planted("as release.yml writes it", Workflow(Plain()), none);
            yield return Planted("with G12's keys quoted and spaced out", Workflow(Replaced(Plain(), G12Step,
                "      - 'name': " + G12Step, "        \"shell\":   pwsh", "        'run': " + G12Command)), none);
            yield return Planted("with keys of its job after its steps",
                Workflow(Plain(), "    timeout-minutes: 60", "    env:", "      CONFIGURATION: Release"), none);

            // The reader.
            yield return Planted("with no jobs", "name: Release\non:\n  workflow_dispatch:\n", new[] { "release.yml has no 'jobs:' line." });
            yield return Planted("with a second job", Workflow(Plain(),
                    "  notify:", "    needs: release", "    if: always()", "    runs-on: ubuntu-latest", "    steps:", "      - run: gh release create v0 x.zip"),
                new[] { "release.yml must have one job, release, whose steps these tests read; it has release, notify." });
            yield return Planted("with a job that has no steps",
                "name: Release\non:\n  workflow_dispatch:\njobs:\n  release:\n    uses: ./.github/workflows/build.yml\n",
                new[] { "release.yml has no '    steps:' line for its job." });
            string wide = Workflow(Inserted(Plain(), "Stop here (dry run)", "      -   name: Publish whatever G12 said",
                "          if: ${{ !cancelled() && steps.ver.outputs.dry != 'true' }}", "          run: gh release create"));
            yield return Planted("with a step written with three spaces after its dash", wide,
                new[] { CannotRead(wide, "      -   name: Publish whatever G12 said") });
            string spaced = Workflow(Replaced(Plain(), CreateStep,
                StepLines(CreateStep, "        if : steps.ver.outputs.dry != 'true'", "        shell: pwsh", "        run: gh release create")));
            yield return Planted("with an if: that has a space before its colon", spaced,
                new[] { CannotRead(spaced, "        if : steps.ver.outputs.dry != 'true'") });
            string deep = Workflow(new[] { new[] { "          run: echo" } }.Concat(Plain()));
            yield return Planted("with a deeper line before the first step", deep, new[] { CannotRead(deep, "          run: echo") });
            string headless = Workflow(Replaced(Plain(), "Checkout", "        name: Checkout", "        uses: actions/checkout@v4"));
            yield return Planted("with steps that do not begin with a step", headless,
                new[] { "release.yml's steps do not begin with a step, at line " + LineOf(headless, "        name: Checkout") + "." });

            // The steps before G12.
            var noStep = new string[0];
            yield return Planted("with a step only named like G12", Workflow(Replaced(Plain(), G12Step,
                StepLines(G12Step + " (old)", "        shell: pwsh", "        run: " + G12Command))),
                new[] { "release.yml has no step named '" + G12Step + "'." });
            yield return Planted("with G12 before the package is built", Workflow(Moved(Plain(), G12Step, "Package")),
                new[] { NotWeighed(noStep, new[] { "Package" }) });
            yield return Planted("with the package step under another name", Workflow(Replaced(Plain(), "Package",
                StepLines("Package the add-in", "        id: pkg", "        shell: pwsh", "        run: echo"))),
                new[] { NotWeighed(new[] { "Package the add-in" }, new[] { "Package" }) });
            yield return Planted("with G12 after the release is created", Workflow(Moved(Plain(), G12Step, RewriteStep)),
                new[] { NotWeighed(new[] { "Stop here (dry run)", CreateStep }, noStep) });
            yield return Planted("with a step before G12 that publishes on a tag push", Workflow(Inserted(Plain(), G12Step,
                    StepLines("Create the release in the update mirror", "        if: startsWith(github.ref, 'refs/tags/')", "        env:",
                        "          GH_TOKEN: ${{ secrets.DELIVERY_REPO_TOKEN }}", "        run: gh release create"))),
                new[] { NotWeighed(new[] { "Create the release in the update mirror" }, noStep) });
            yield return Planted("with a step that publishes moved before G12 under another flag", Workflow(Moved(Replaced(Plain(), RewriteStep,
                    StepLines(RewriteStep, "        if: steps.ver.outputs.publish == 'true'", "        shell: pwsh", "        run: gh api")), RewriteStep, G12Step)),
                new[] { NotWeighed(new[] { RewriteStep }, noStep) });
            yield return Planted("with a step with no name before G12", Workflow(Inserted(Plain(), G12Step, "      - uses: actions/cache@v4")),
                new[] { NotWeighed(new[] { "(a step with no name)" }, noStep) });
            yield return Planted("with a weighed step twice", Workflow(Inserted(Plain(), G12Step, StepLines("NuGet restore", "        run: nuget restore"))),
                new[] { NotWeighed(new[] { "NuGet restore" }, noStep) });

            // G12's own step.
            yield return Planted("with G12 given an if: of its own", Workflow(Replaced(Plain(), G12Step,
                StepLines(G12Step, "        if: steps.ver.outputs.dry != 'true'", "        shell: pwsh", "        run: " + G12Command))),
                new[] { "G12's step must have the keys name, shell and run, and no other; it has name, if, shell, run." });
            yield return Planted("with G12 allowed to fail", Workflow(Replaced(Plain(), G12Step,
                StepLines(G12Step, "        shell: pwsh", "        run: " + G12Command, "        continue-on-error: true"))),
                new[] { "G12's step must have the keys name, shell and run, and no other; it has name, shell, run, continue-on-error." });
            yield return Planted("with G12 in another shell", Workflow(Replaced(Plain(), G12Step,
                StepLines(G12Step, "        shell: powershell", "        run: " + G12Command))),
                new[] { "G12's step must run in pwsh, not powershell." });
            string otherInputs = "./tools/release-g12.ps1 -ApplicationFiles 'publish' -Package '${{ steps.pkg.outputs.zip }}'";
            yield return Planted("with G12 given other inputs", Workflow(Replaced(Plain(), G12Step,
                StepLines(G12Step, "        shell: pwsh", "        run: " + otherInputs))),
                new[] { "G12's step must run " + G12Command + ", not " + otherInputs + "." });

            // The steps after G12.
            yield return Planted("with always() in another letter case", Workflow(Replaced(Plain(), CreateStep,
                StepLines(CreateStep, "        if: ${{ Always() && steps.ver.outputs.dry != 'true' }}", "        shell: pwsh", "        run: gh release create"))),
                new[] { RunAfterG12Failed(CreateStep) });
            yield return Planted("with success() in an if:", Workflow(Replaced(Plain(), RewriteStep,
                StepLines(RewriteStep, "        if: success() || steps.ver.outputs.dry != 'true'", "        shell: pwsh", "        run: gh api"))),
                new[] { RunAfterG12Failed(RewriteStep) });
            yield return Planted("with a step that runs on failure()", Workflow(Inserted(Plain(), "Remove the signing certificate",
                StepLines("Tell the owner the release failed", "        if: failure()", "        shell: pwsh", "        run: Write-Host 'The release failed.'"))),
                new[] { RunAfterG12Failed("Tell the owner the release failed") });
            yield return Planted("with !cancelled() on a deeper line", Workflow(Replaced(Plain(), CreateStep, StepLines(CreateStep,
                "        if: >-", "          ${{ !cancelled() && steps.ver.outputs.dry != 'true' }}", "        shell: pwsh", "        run: gh release create"))),
                new[] { RunAfterG12Failed(CreateStep) });
            yield return Planted("with a quoted if:", Workflow(Replaced(Plain(), CreateStep,
                StepLines(CreateStep, "        \"if\": ${{ always() && steps.ver.outputs.dry != 'true' }}", "        shell: pwsh", "        run: gh release create"))),
                new[] { RunAfterG12Failed(CreateStep) });
            yield return Planted("with a step that cleans up under another name", Workflow(Replaced(Plain(), "Summary",
                StepLines("Write the summary", "        if: always()", "        shell: pwsh", "        run: echo"))),
                new[] { RunAfterG12Failed("Write the summary") });
        }

        private static object[] Planted(string shape, string workflow, string[] problems) => new object[] { shape, workflow, problems };

        // The steps the checks read, each as release.yml writes it: the nine before G12, G12 under its comment, the dry-run
        // stop, two of the steps that publish, and the two that clean up.
        private static List<string[]> Plain() => new List<string[]>
        {
            StepLines("Checkout", "        uses: actions/checkout@v4"),
            StepLines("Read addinVersion", "        id: ver", "        shell: pwsh", "        run: |",
                "          \"dry=${{ inputs.dry_run || false }}\" >> $env:GITHUB_OUTPUT"),
            StepLines("Guard - tag matches addinVersion", "        if: startsWith(github.ref, 'refs/tags/')", "        shell: pwsh", "        run: echo"),
            StepLines("Guard - version is newer than what is published", "        shell: pwsh", "        run: echo"),
            StepLines("NuGet restore", "        run: nuget restore"),
            StepLines("Import the signing certificate", "        shell: pwsh", "        run: echo"),
            StepLines("Publish (Release)", "        run: msbuild"),
            StepLines("Guard - built assembly reports addinVersion", "        shell: pwsh", "        run: echo"),
            StepLines("Package", "        id: pkg", "        shell: pwsh", "        run: |", "          # The zip and its digest.",
                "          \"zip=$zip\" >> $env:GITHUB_OUTPUT"),
            new[] { "      # G12: the module assemblies are packaged within their budgets.", "      - name: " + G12Step, "        shell: pwsh", "        run: " + G12Command },
            StepLines("Stop here (dry run)", "        if: steps.ver.outputs.dry == 'true'", "        shell: pwsh", "        run: Write-Host 'Dry run, nothing published.'"),
            StepLines(CreateStep, "        if: steps.ver.outputs.dry != 'true'", "        shell: pwsh", "        run: gh release create"),
            StepLines(RewriteStep, "        if: steps.ver.outputs.dry != 'true'", "        shell: pwsh", "        run: gh api"),
            StepLines("Remove the signing certificate", "        if: always()", "        shell: pwsh", "        run: Remove-Item"),
            StepLines("Summary", "        if: always()", "        shell: pwsh", "        run: |", "          $s | Out-File $env:GITHUB_STEP_SUMMARY -Append"),
        };

        private static string[] StepLines(string name, params string[] keys) => new[] { "      - name: " + name }.Concat(keys).ToArray();

        // A workflow of these steps, each followed by a blank line as in release.yml, and then these lines.
        private static string Workflow(IEnumerable<string[]> steps, params string[] after)
            => string.Join("\n", new[] { "name: Release", "on:", "  workflow_dispatch:", "jobs:", "  release:", "    runs-on: windows-2022", "    steps:" }
                .Concat(steps.SelectMany(step => step.Concat(new[] { "" })))
                .Concat(after)) + "\n";

        // The steps, with the one named replaced by these lines.
        private static List<string[]> Replaced(List<string[]> steps, string name, params string[] lines)
        {
            steps[PlantedAt(steps, name)] = lines;
            return steps;
        }

        // The steps, with these lines as a step just before the one named.
        private static List<string[]> Inserted(List<string[]> steps, string before, params string[] lines)
        {
            steps.Insert(PlantedAt(steps, before), lines);
            return steps;
        }

        // The steps, with the one named moved to just before the other.
        private static List<string[]> Moved(List<string[]> steps, string name, string before)
        {
            string[] moved = steps[PlantedAt(steps, name)];
            steps.Remove(moved);
            return Inserted(steps, before, moved);
        }

        private static int PlantedAt(List<string[]> steps, string name)
        {
            int at = steps.FindIndex(step => step.Contains("      - name: " + name));
            Assert.True(at >= 0, "No planted step is named " + name + ".");
            return at;
        }

        private static string CannotRead(string workflow, string line)
            => "The reader of release.yml's steps cannot read line " + LineOf(workflow, line) + ": " + line;

        private static int LineOf(string workflow, string line)
        {
            int at = Array.IndexOf(workflow.Split('\n'), line);
            Assert.True(at >= 0, "The planted workflow has no line '" + line + "'.");
            return at + 1;
        }

        // The problem with the steps before G12: those these tests have not weighed, and those weighed that are not there.
        private static string NotWeighed(IEnumerable<string> unweighed, IEnumerable<string> missing)
            => "The steps before G12 must be the ones these tests have weighed, each once."
               + (unweighed.Any() ? " Not weighed: " + string.Join("; ", unweighed) + "." : "")
               + (missing.Any() ? " Missing: " + string.Join("; ", missing) + "." : "");

        private static string RunAfterG12Failed(params string[] steps)
            => "These steps run after G12 even when it has failed: " + string.Join("; ", steps) + ".";

        // What keeps release.yml from running G12 on every run once the package is built and before anything is published,
        // and from publishing anything once G12 has failed; empty when nothing does.
        // - The steps before G12 are the nine these tests have weighed, each once, and none of them publishes. A step added
        //   before G12 fails the checks until it is weighed and named in WeighedBeforeG12, whatever its if: says, and Package
        //   is one of the nine, so G12 runs once the package is built (#308's tests review 4). The list holds names: what a
        //   weighed step runs is for the review of the change that edits it.
        // - G12's step has the keys name, shell and run, and no other, quoted or not. An if: of its own would leave G12 out
        //   of dry runs or releases, continue-on-error: would let a release publish past its failure, and any other key is
        //   one these tests have not weighed. It runs the script in pwsh on the publish output and the package.
        // - No step after G12 but the two that clean up after every run calls a status function in its if:. One that does
        //   loses Actions' implicit success(), so it runs whatever G12 said, as ${{ !cancelled() && ... }} or
        //   success() || ... would. The two remove the signing certificate and write the run's summary (#308's tests
        //   re-review).
        private static string[] ReleaseProblems(string workflow)
        {
            Step[] steps;
            try
            {
                steps = ReleaseSteps(workflow);
            }
            catch (InvalidDataException unread)
            {
                return new[] { unread.Message };
            }

            int g12 = IndexOf(steps, G12Step);
            if (g12 < 0)
                return new[] { "release.yml has no step named '" + G12Step + "'." };
            var problems = new List<string>();
            List<string> unweighed = steps.Take(g12).Select(step => step.Name ?? "(a step with no name)").ToList();
            var missing = new List<string>();
            foreach (string name in WeighedBeforeG12)
            {
                if (!unweighed.Remove(name))
                    missing.Add(name);
            }
            if (unweighed.Count > 0 || missing.Count > 0)
                problems.Add(NotWeighed(unweighed, missing));

            Step guard = steps[g12];
            if (!guard.Keys.OrderBy(k => k, StringComparer.Ordinal).SequenceEqual(new[] { "name", "run", "shell" }))
                problems.Add("G12's step must have the keys name, shell and run, and no other; it has " + string.Join(", ", guard.Keys) + ".");
            if (guard.Value("shell") != "pwsh")
                problems.Add("G12's step must run in pwsh, not " + (guard.Value("shell") ?? "the default shell") + ".");
            if (guard.Value("run") != G12Command)
                problems.Add("G12's step must run " + G12Command + ", not " + (guard.Value("run") ?? "nothing") + ".");

            string[] cleanUp = { "Remove the signing certificate", "Summary" };
            string[] runAnyway = steps.Skip(g12 + 1)
                .Where(step => !cleanUp.Contains(step.Name) && Ifs(step).Any(value => StatusFunction.IsMatch(value)))
                .Select(step => step.Name)
                .ToArray();
            if (runAnyway.Length > 0)
                problems.Add(RunAfterG12Failed(runAnyway));
            return problems.ToArray();
        }

        private static IEnumerable<string> Ifs(Step step) => step.Pairs.Where(p => p.Key == "if").Select(p => p.Value);

        public static IEnumerable<object[]> ShippedAssemblies()
            => ExpectedRows().SelectMany(row => row.Assemblies).Select(assembly => new object[] { assembly });

        private static string[] WebWindow() => ModuleCatalog.WebWindowAssemblies.Concat(WebView2Files).ToArray();

        private static string WebWindowLine(List<Entry> entries)
            => string.Format(Invariant, "the web window's files: {0:N0} bytes, with no budget of their own",
                WebWindow().Sum(name => entries.Single(e => e.Name == name).Size));

        // For each row: a byte under 80 % of its budget, 80 %, the whole budget, and a byte over it. The platform's row is
        // also taken past the size that raised the question, 953,856 bytes (#1966).
        public static IEnumerable<object[]> RowTotals()
        {
            foreach (Row row in ExpectedRows())
            {
                long at80 = (long)Math.Ceiling(row.Budget * 0.8m);
                yield return new object[] { row.Name, at80 - 1, Outcome.Plain };
                yield return new object[] { row.Name, at80, Outcome.Warning };
                yield return new object[] { row.Name, row.Budget, Outcome.Warning };
                yield return new object[] { row.Name, row.Budget + 1, row.WarnOnly ? Outcome.OverButPasses : Outcome.Failure };
            }
            yield return new object[] { ModuleCatalog.PlatformAssembly, 953856L, Outcome.OverButPasses };
        }

        // 12 % of the baseline is 773,749.32 bytes and 15 % is 967,186.65, so each size is a byte from a line. The last
        // two are the cap #1182 names: 7,415,097 bytes passes and a byte more fails.
        public static IEnumerable<object[]> PackageSizes()
        {
            yield return new object[] { PackageBaseline + 773749, Outcome.Plain };
            yield return new object[] { PackageBaseline + 773750, Outcome.Warning };
            yield return new object[] { 7415097L, Outcome.Warning };
            yield return new object[] { 7415098L, Outcome.Failure };
        }

        private sealed class Row
        {
            public string Name;
            public string[] Assemblies;
            public long Budget;
            public bool WarnOnly;  // over its budget, it warns and the release goes on
        }

        // What G12 must check: a row per catalogue module, with its assemblies and its descriptor's budget, the platform's,
        // and the CAD export's (#1182). The platform's row alone never fails for its size: the package's cap is what stops a
        // release (the owner, 2026-12-26, #2012).
        private static Row[] ExpectedRows()
            => ModuleCatalog.All
                .Select(m => new Row { Name = m.Id, Assemblies = m.Assemblies.ToArray(), Budget = m.SizeBudgetBytes })
                .Concat(new[] { new Row { Name = ModuleCatalog.PlatformAssembly, Assemblies = ModuleCatalog.PlatformAssemblies.ToArray(), Budget = PlatformBudget, WarnOnly = true } })
                .Concat(new[] { new Row { Name = "mbi.cad", Assemblies = new[] { "mbi.cad", "ACadSharp" }, Budget = CadBudget } })
                .ToArray();

        private static long TotalOf(Row row, List<Entry> entries) => row.Assemblies.Sum(a => entries.Single(e => e.Name == a).Size);

        private static string RowLine(Row row, long total)
            => string.Format(Invariant, "{0}: {1:N0} of {2:N0} bytes", row.Name, total, row.Budget);

        private static string PackageLine(long size)
            => string.Format(Invariant, "the package: {0:N0} bytes, {1:P1} over {2}'s {3:N0}, of at most {4:P0}",
                size, (double)(size - PackageBaseline) / PackageBaseline, PackageRelease, PackageBaseline, PackageGrowth);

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
                case Outcome.OverButPasses:
                    Assert.True(run.ExitCode == 0, run.Report);
                    Assert.Contains("::warning::G12 " + line + ", over its budget; this row only warns (#2012).", run.Lines);
                    Assert.DoesNotContain(run.Lines, l => l.StartsWith("::error::", StringComparison.Ordinal));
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
            public bool IsFile;            // a file that is no assembly, by its path in the package
        }

        // Each catalogue assembly and the platform at a quarter of its row's budget, each at its own size, beside the web
        // window's files, an installed assembly that no row covers and a prerequisite, as the real manifest lists them.
        private static List<Entry> HealthyEntries()
        {
            var entries = new List<Entry>();
            int n = 0;
            foreach (Row row in ExpectedRows())
            {
                foreach (string assembly in row.Assemblies)
                    entries.Add(new Entry { Name = assembly, Size = row.Budget / (4 * row.Assemblies.Length) + ++n, Digest = "sha256-of-" + assembly });
            }
            foreach (string name in WebWindow())
                entries.Add(new Entry { Name = name, Size = 200000 + ++n, Digest = "sha256-of-" + name, IsFile = name.Contains('\\') });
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
            void Hash(Entry entry)
            {
                if (entry.Digest == null)
                    return;
                xml.Append("      <hash>\n")
                   .Append("        <dsig:Transforms><dsig:Transform Algorithm=\"urn:schemas-microsoft-com:HashTransforms.Identity\" /></dsig:Transforms>\n")
                   .Append("        <dsig:DigestMethod Algorithm=\"http://www.w3.org/2000/09/xmldsig#sha256\" />\n")
                   .Append("        <dsig:DigestValue>" + entry.Digest + "</dsig:DigestValue>\n")
                   .Append("      </hash>\n");
            }
            foreach (Entry entry in entries)
            {
                if (entry.IsFile)
                {
                    xml.Append("  <file name=\"" + entry.Name + "\" size=\"" + entry.Size.ToString(Invariant) + "\">\n");
                    Hash(entry);
                    xml.Append("  </file>\n");
                    continue;
                }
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
                    Hash(entry);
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
        // job, or a line the reader cannot place, throws, so no step is passed unread.
        private static Step[] ReleaseSteps(string workflow)
        {
            string[] lines = workflow.Replace("\r\n", "\n").Split('\n');
            int jobs = Array.IndexOf(lines, "jobs:");
            if (jobs < 0)
                throw new InvalidDataException("release.yml has no 'jobs:' line.");
            string[] jobIds = lines.Skip(jobs + 1)
                .TakeWhile(line => line.Length == 0 || line[0] == ' ' || line[0] == '#')
                .Where(line => Regex.IsMatch(line, "^  [^ #]"))
                .Select(line => Regex.Match(line, "^  (['\"]?)([^'\":\\s]+)\\1:").Groups[2].Value)
                .ToArray();
            if (!jobIds.SequenceEqual(new[] { "release" }))
                throw new InvalidDataException("release.yml must have one job, release, whose steps these tests read; it has "
                    + (jobIds.Length == 0 ? "none" : string.Join(", ", jobIds)) + ".");
            int start = Array.IndexOf(lines, "    steps:");
            if (start < 0)
                throw new InvalidDataException("release.yml has no '    steps:' line for its job.");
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
                if (!key.Success)
                    throw new InvalidDataException("The reader of release.yml's steps cannot read line " + (i + 1) + ": " + lines[i]);
                if (key.Groups[1].Value == "- ")
                    steps.Add(new Step());
                if (steps.Count == 0)
                    throw new InvalidDataException("release.yml's steps do not begin with a step, at line " + (i + 1) + ".");
                steps[steps.Count - 1].Pairs.Add(new KeyValuePair<string, string>(key.Groups[3].Value, key.Groups[4].Value.Trim()));
            }
            return steps.ToArray();
        }

        // The index of the step whose name is exactly this, or -1: a step named after it, or one that only begins the same
        // way, is not taken.
        private static int IndexOf(Step[] steps, string name) => Array.FindIndex(steps, step => step.Name == name);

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
