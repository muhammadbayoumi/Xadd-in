using System;
using System.Text.RegularExpressions;
using Xunit;

namespace Sync.Tests
{
    /// <summary>
    /// The first-run setup group (issue #30) is decided by pure classes that UI.Tests proves. This proves
    /// the decisions are WIRED: that the ribbon, the boot pipeline and the HTTP layer actually consult
    /// them. Every file asserted here carries VSTO, COM or HTTP and cannot be compiled into a net8 test,
    /// and every break below is silent in the field — the ribbon simply comes back too early again, or a
    /// stalled download simply never counts as stalled.
    /// </summary>
    public class FirstRunSetupWiringGuardTests
    {
        private static string Code(params string[] parts)
            => SourceTextGuard.Dense(SourceTextGuard.ReadScrubbed(parts));

        private static string Boot() => Code("mbiXaddin", "Bootstrap", "Bootstrapper.cs");

        private static void Lacks(string code, string shape, string why)
            => Assert.True(code.IndexOf(shape, StringComparison.Ordinal) < 0, why);

        // ── The boot pipeline ──

        [Fact]
        public void TheLateLicenceRerunFetchesMetadataLive()
        {
            // 7A: a cache-built registry has no source links, so the re-run downloaded nothing and still
            // reported Succeeded.
            string code = Boot();
            Lacks(code, "forceMetaRefresh:false", "A boot sync runs on the URL-less cached registry again.");
            Assert.True(Regex.Matches(code, "forceMetaRefresh:true").Count >= 2,
                "The late-licence re-run no longer fetches metadata live.");
        }
    }
}
