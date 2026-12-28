using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using mbi.gallery;
using mbi.testing;
using Xunit;

namespace Gallery.Tests
{
    /// <summary>
    /// The owner's no-window rule (#879, #898, #1316): a run that would open windows refuses to start on the
    /// interactive desktop, the one the owner sees, instead of falling back to it. The desktop check is faked here, so
    /// these tests prove the decision without opening anything.
    /// </summary>
    public class HiddenDesktopGuardTests
    {
        private static readonly TimeSpan NoWindow = TimeSpan.FromSeconds(10);

        private static string Nothing(string name) => null;

        private static Func<string, string> Hosted(string actions, string environment) =>
            name => name == "GITHUB_ACTIONS" ? actions : name == "RUNNER_ENVIRONMENT" ? environment : null;

        [Theory]
        [InlineData("WinSta0", "Default")]
        [InlineData("winsta0", "default")]
        public void The_interactive_desktop_is_refused_with_its_reason_and_the_way_out(string station, string desktop)
        {
            string refusal = HiddenDesktop.Refusal("UI tests", station, desktop, Nothing);

            Assert.NotNull(refusal);
            Assert.Contains("UI tests", refusal);
            Assert.Contains(@"WinSta0\Default", refusal);
            Assert.Contains("#1316", refusal);
            Assert.Contains(HiddenDesktop.Runner, refusal);
        }

        [Theory]
        [InlineData("WinSta0", "mbi-capture-1a2b3c4d")]
        [InlineData("Service-0x0-3e7$", "Default")]
        public void A_hidden_desktop_or_another_window_station_is_allowed(string station, string desktop)
        {
            Assert.Null(HiddenDesktop.Refusal("UI tests", station, desktop, Nothing));
        }

        [Theory]
        [InlineData(null, "Default")]
        [InlineData("WinSta0", null)]
        [InlineData("", "")]
        public void A_desktop_that_cannot_be_read_is_refused(string station, string desktop)
        {
            string refusal = HiddenDesktop.Refusal("UI tests", station, desktop, Nothing);

            Assert.NotNull(refusal);
            Assert.Contains("could not read", refusal);
        }

        [Fact]
        public void A_github_hosted_runner_is_allowed_on_its_own_interactive_desktop()
        {
            Assert.Null(HiddenDesktop.Refusal("UI tests", "WinSta0", "Default", Hosted("true", "github-hosted")));
        }

        [Theory]
        [InlineData("true", "self-hosted")]
        [InlineData("true", null)]
        [InlineData(null, "github-hosted")]
        [InlineData("false", "github-hosted")]
        public void A_self_hosted_runner_or_a_half_set_environment_is_not_an_exception(string actions, string environment)
        {
            Assert.NotNull(HiddenDesktop.Refusal("UI tests", "WinSta0", "Default", Hosted(actions, environment)));
        }

        [Fact]
        public void This_process_desktop_can_be_read()
        {
            // The real check reads a name; a broken read would refuse every run, hidden or not.
            string station = HiddenDesktop.CurrentStation();
            string desktop = HiddenDesktop.CurrentDesktop();

            Assert.False(string.IsNullOrEmpty(station));
            Assert.False(string.IsNullOrEmpty(desktop));
        }

        [Theory]
        [InlineData("--capture")]
        [InlineData("--budget")]
        [InlineData("--web-start")]
        public void A_script_on_the_interactive_desktop_exits_3_before_any_window(string command)
        {
            string folder = Path.Combine(Path.GetTempPath(), "mbi-guard-" + Guid.NewGuid().ToString("N"));
            string[] args = command == "--capture" ? new[] { command, folder } : new[] { command, "1", folder };
            var error = new StringWriter();
            int code = -1;
            string asked = null;

            Sta.Run(() => code = Program.RunCommand(GalleryArguments.Parse(args), ScenarioCatalog.All, error,
                what => { asked = what; return "refused for the test"; }), NoWindow);

            Assert.Equal(3, code);
            Assert.Contains("refused for the test", error.ToString());
            Assert.Contains(command.Substring(2), asked);
            Assert.False(Directory.Exists(folder), "A refused run must not start: it created its folder.");
        }

        [Fact]
        public void A_usage_error_is_still_a_usage_error_and_does_not_ask_the_desktop()
        {
            var error = new StringWriter();
            bool asked = false;

            int code = Program.RunCommand(GalleryArguments.Parse(new[] { "--check" }), ScenarioCatalog.All, error,
                what => { asked = true; return "refused"; });

            Assert.Equal(2, code);
            Assert.False(asked);
        }

        /// <summary>Test projects that reference WinForms but open no window, each with the reason it needs no guard.</summary>
        private static readonly Dictionary<string, string> WinFormsWithoutWindows = new Dictionary<string, string>
        {
            // It loads the module assemblies, which reference WinForms, and reads their catalogues: no control is made.
            ["Modules.Tests"] = "loads the module assemblies; makes no control",
        };

        private static readonly Regex OpensAWindow = new Regex(
            @"\.Show\s*\(|\.ShowDialog\s*\(|\bApplication\s*\.\s*Run\s*\(|\.CreateControl\s*\(|\.Handle\b|\bShowAt\s*\(");

        [Fact]
        public void Every_test_project_that_references_WinForms_runs_under_the_hidden_desktop_framework()
        {
            string tests = Path.Combine(VisualTestScanner.RepoRoot(), "tests");
            var unguarded = new List<string>();
            int guarded = 0;

            foreach (string project in Directory.EnumerateFiles(tests, "*.csproj", SearchOption.AllDirectories))
            {
                string text = File.ReadAllText(project);
                if (text.IndexOf("System.Windows.Forms", StringComparison.Ordinal) < 0
                    && text.IndexOf("UseWindowsForms", StringComparison.Ordinal) < 0) continue;

                string name = Path.GetFileNameWithoutExtension(project);
                bool declares = text.Contains("Xunit.TestFrameworkAttribute")
                                && text.Contains("mbi.testing.HiddenDesktopFramework")
                                && text.Contains(@"Shared\HiddenDesktopFramework.cs");
                if (declares) { guarded++; continue; }
                if (!WinFormsWithoutWindows.ContainsKey(name)) unguarded.Add(name);
            }

            Assert.True(unguarded.Count == 0,
                "These test projects reference WinForms but do not refuse the interactive desktop (#1316): "
                + string.Join(", ", unguarded) + ". Add the hidden-desktop framework as Gallery.Tests.csproj does.");
            // Gallery.Tests, Platform.Tests and RebarX.UI.Tests: finding fewer means the scan broke.
            Assert.True(guarded >= 3, $"Only {guarded} guarded project(s) found.");
        }

        [Fact]
        public void A_WinForms_test_project_left_unguarded_opens_no_window()
        {
            string tests = Path.Combine(VisualTestScanner.RepoRoot(), "tests");
            var found = new List<string>();

            foreach (string name in WinFormsWithoutWindows.Keys)
            {
                string folder = Path.Combine(tests, name);
                Assert.True(Directory.Exists(folder), $"No folder for {name}: the list is stale.");
                found.AddRange(Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories)
                    .Where(file => file.IndexOf(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) < 0
                                   && file.IndexOf(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) < 0)
                    .Where(file => OpensAWindow.IsMatch(VisualTestScanner.CodeOnly(File.ReadAllText(file))))
                    .Select(file => name + ": " + Path.GetFileName(file)));
            }

            Assert.True(found.Count == 0,
                "These files look like they open a window, so their project needs the hidden-desktop framework: "
                + string.Join(", ", found));
        }
    }
}
