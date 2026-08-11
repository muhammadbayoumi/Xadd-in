using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace Core.Tests
{
    /// <summary>
    /// The boot pipeline's own doc comment promises "each stage has a strict time limit to ensure
    /// startup never freezes". These check the parts of that promise a compiler cannot.
    ///
    /// <para>
    /// A blanket "every await must be bounded" rule was considered and rejected: the five lane-level
    /// awaits are bounded one level up by the shared cloud-sync cap, so such a rule would report five
    /// false positives on correct code — and a guard that cries wolf gets suppressed, which is worse
    /// than no guard. These assert narrower properties that are actually true, and each maps to a way
    /// the promise has already been broken once.
    /// </para>
    /// </summary>
    public class BootTimeoutGuardTests
    {
        private static readonly Regex TimeoutConstant = new Regex(
            @"private const int (\w*(?:Timeout|Grace|Debounce)\w*)\s*=\s*([\d_]+)\s*;", RegexOptions.Compiled);

        private static string BootstrapperSource()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null)
            {
                string candidate = Path.Combine(dir.FullName, "mbiXaddin", "Bootstrap", "Bootstrapper.cs");
                if (File.Exists(candidate)) return FakeAsyncGuardTests.BlankComments(File.ReadAllText(candidate));
                dir = dir.Parent;
            }
            return null;
        }

        [Fact]
        public void Every_declared_stage_timeout_is_actually_used()
        {
            // A declared-but-unreferenced timeout is a limit that does not exist, while reading exactly
            // like one that does. This is the static half of the defect that shipped: RegistryPrimeTimeoutMs
            // WAS referenced, but the task it bounded had already completed, so the number was decorative.
            // The compiler says nothing about either shape.
            string source = BootstrapperSource();
            Assert.True(source != null, "Could not locate Bootstrapper.cs — the guard scanned nothing.");

            var unused = new List<string>();

            foreach (Match m in TimeoutConstant.Matches(source))
            {
                string name = m.Groups[1].Value;

                // One occurrence is the declaration itself; a real limit is referenced at least once more.
                int uses = Regex.Matches(source, @"\b" + Regex.Escape(name) + @"\b").Count;
                if (uses < 2) unused.Add(name);
            }

            Assert.True(unused.Count == 0,
                "These timeouts are declared and never applied — they read as limits but bound nothing: "
                + string.Join(", ", unused));
        }

        [Fact]
        public void The_pipeline_declares_at_least_the_stage_timeouts_it_documents()
        {
            string source = BootstrapperSource();
            var found = TimeoutConstant.Matches(source).Cast<Match>().Select(m => m.Groups[1].Value).ToList();

            // Not an exhaustive list — a floor. If someone deletes a stage's limit, the deletion has to
            // be deliberate enough to also delete the test line naming it.
            foreach (var required in new[]
            {
                "RegistryPrimeTimeoutMs",   // the SQLite prime — the stage that could stall the whole boot
                "NetworkProbeTimeoutMs",
                "IconManifestTimeoutMs",
                "CloudSyncTimeoutMs",
            })
                Assert.Contains(required, found);
        }

        [Fact]
        public void No_stage_timeout_is_long_enough_to_read_as_a_hang()
        {
            // Every individual limit must be shorter than a user's patience. The stages run sequentially,
            // so the sum is what a user on a bad network actually waits — the next test covers that.
            string source = BootstrapperSource();

            foreach (Match m in TimeoutConstant.Matches(source))
            {
                int ms = int.Parse(m.Groups[2].Value.Replace("_", ""));
                Assert.True(ms <= 60_000,
                    $"{m.Groups[1].Value} is {ms / 1000}s. A single boot stage that can hold the pipeline " +
                    "that long is indistinguishable from a hang.");
            }
        }

        [Fact]
        public void The_worst_case_boot_wait_stays_inside_two_minutes()
        {
            // The stages run one after another on the background pipeline, so their limits ADD UP. This
            // is the number nobody computes until a user on a captive network reports it: today it is
            // 10 + 15 + 10 + 10 + 50 = 95s. It bounds waiting, not working — but it is the bound.
            string source = BootstrapperSource();

            int total = 0;
            foreach (var name in new[]
            {
                "LicenseCacheSeedTimeoutMs", "RegistryPrimeTimeoutMs",
                "IconManifestTimeoutMs", "NetworkProbeTimeoutMs", "CloudSyncTimeoutMs",
            })
            {
                var m = Regex.Match(source, @"private const int " + name + @"\s*=\s*([\d_]+)\s*;");
                if (m.Success) total += int.Parse(m.Groups[1].Value.Replace("_", ""));
            }

            Assert.InRange(total, 1, 120_000);
        }

        [Fact]
        public void The_scanner_finds_the_constants_it_is_looking_for()
        {
            // Guards the guard — a regex that matched nothing would make all of the above vacuous.
            var found = TimeoutConstant.Matches(BootstrapperSource()).Cast<Match>().ToList();
            Assert.True(found.Count >= 5, $"Only {found.Count} timeout constants found; the pattern has drifted.");
        }
    }
}
