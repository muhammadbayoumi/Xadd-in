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
        // Every stage limit is found by its name, whatever its value is written as, and StageLimits reads the value or
        // fails. A pattern that matched digits only let a limit written any other way drop out of every test below
        // unseen: 10 * 60_000, or BootLimits.X * 20 (re-review of #79, should fix).
        private static readonly Regex TimeoutDeclaration = new Regex(
            @"private const int (\w*(?:Timeout|Grace|Debounce)\w*)\s*=\s*([^;]+);", RegexOptions.Compiled);

        private static readonly Regex Literal = new Regex(@"^[\d_]+$", RegexOptions.Compiled);

        // A stage limit something outside the Bootstrapper honours too is defined once, in Core/BootLimits.cs, and the
        // Bootstrapper declares it as a reference (merge gate on #79, second pass: moving the licence limit there took it
        // out of every test below, and 600_000 passed).
        private static readonly Regex LimitReference = new Regex(@"^BootLimits\.(\w+)$", RegexOptions.Compiled);

        private static string BootstrapperSource() => Source("mbiXaddin", "Bootstrap", "Bootstrapper.cs");

        private static string Source(params string[] parts)
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null)
            {
                string candidate = Path.Combine(new[] { dir.FullName }.Concat(parts).ToArray());
                if (File.Exists(candidate)) return FakeAsyncGuardTests.BlankComments(File.ReadAllText(candidate));
                dir = dir.Parent;
            }
            return null;
        }

        /// <summary>
        /// Every stage limit the Bootstrapper declares, with its value in milliseconds: a literal, or a BootLimits
        /// constant that is itself a literal. Any other value fails here rather than drop out unseen.
        /// </summary>
        private static List<(string Name, int Ms)> StageLimits(string source)
        {
            var limits = new List<(string Name, int Ms)>();
            string bootLimits = null;

            foreach (Match m in TimeoutDeclaration.Matches(source))
            {
                string name = m.Groups[1].Value, value = m.Groups[2].Value.Trim();
                if (Literal.IsMatch(value))
                {
                    limits.Add((name, Ms(value)));
                    continue;
                }

                var reference = LimitReference.Match(value);
                Assert.True(reference.Success,
                    $"{name} is declared as '{value}', which this guard cannot read as a number. Write it as a literal, " +
                    "or as a BootLimits constant that is one.");

                bootLimits = bootLimits ?? Source("mbiXaddin", "Core", "BootLimits.cs");
                Assert.True(bootLimits != null, "Could not locate Core/BootLimits.cs - the limits declared from it went unchecked.");

                string member = reference.Groups[1].Value;
                var resolved = Regex.Match(bootLimits, @"public const int " + Regex.Escape(member) + @"\s*=\s*([\d_]+)\s*;");
                Assert.True(resolved.Success, $"{name} is declared from BootLimits.{member}, which this guard cannot read as a number.");
                limits.Add((name, Ms(resolved.Groups[1].Value)));
            }

            return limits;
        }

        private static int Ms(string digits) => int.Parse(digits.Replace("_", ""));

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

            foreach (var (name, _) in StageLimits(source))
            {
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
            var found = StageLimits(BootstrapperSource()).Select(l => l.Name).ToList();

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

            foreach (var (name, ms) in StageLimits(source))
            {
                Assert.True(ms <= 60_000,
                    $"{name} is {ms / 1000}s. A single boot stage that can hold the pipeline " +
                    "that long is indistinguishable from a hang.");
            }
        }

        [Fact]
        public void The_worst_case_boot_wait_stays_inside_two_minutes()
        {
            // The stages run one after another on the background pipeline, so their limits ADD UP. This
            // is the number nobody computes until a user on a captive network reports it: today it is
            // 10 + 15 + 10 + 10 + 50 = 95s. It bounds waiting, not working — but it is the bound.
            // Each stage is read through StageLimits, and a missing one fails. The digits-only reading skipped a limit kept
            // in BootLimits, so a 145 s worst case summed to 85 s and passed (re-review of #79).
            var limits = StageLimits(BootstrapperSource()).ToDictionary(l => l.Name, l => l.Ms);

            int total = 0;
            foreach (var name in new[]
            {
                "LicenseCacheSeedTimeoutMs", "RegistryPrimeTimeoutMs",
                "IconManifestTimeoutMs", "NetworkProbeTimeoutMs", "CloudSyncTimeoutMs",
            })
            {
                Assert.True(limits.TryGetValue(name, out int ms),
                    $"{name} is no longer declared, so the worst-case sum would leave it out. Name the stage limit that replaced it here.");
                total += ms;
            }

            Assert.InRange(total, 1, 120_000);
        }

        [Fact]
        public void The_scanner_finds_the_constants_it_is_looking_for()
        {
            // Guards the guard — a regex that matched nothing would make all of the above vacuous.
            var found = StageLimits(BootstrapperSource());
            Assert.True(found.Count >= 5, $"Only {found.Count} timeout constants found; the pattern has drifted.");
        }

        [Fact]
        public void A_limit_the_scanner_cannot_read_fails_rather_than_drop_out()
        {
            // Guards the scan by name: a limit written as an expression used to match nothing and leave every test above.
            var refused = Assert.ThrowsAny<Xunit.Sdk.XunitException>(
                () => StageLimits("private const int LicenseCacheSeedTimeoutMs = 10 * 60_000;"));
            Assert.Contains("LicenseCacheSeedTimeoutMs", refused.Message);
        }

        [Fact]
        public void A_limit_kept_in_BootLimits_is_checked_like_one_declared_here()
        {
            // Guards the second pattern: the licence limit is the one the Bootstrapper takes from BootLimits today.
            Assert.Contains(StageLimits(BootstrapperSource()), l => l.Name == "LicenseCheckTimeoutMs" && l.Ms > 0);
        }
    }
}
