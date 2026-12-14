using System;
using Xunit;

namespace Sync.Tests
{
    /// <summary>
    /// Guard G1a's wiring half (design 2.4.1, 2.4.2, 2.9): FinalizeStartup must call
    /// <c>StartupAudit.Unexpected</c> with the loaded assembly names and <c>ModuleSession.ActivatedIds</c>,
    /// and log an Error when any unexpected <c>mbi.*</c> assembly was loaded at start-up.
    /// </summary>
    public class StartupAuditWiringGuardTests
    {
        private const string FinalizeSignature = "privatestaticvoidFinalizeStartup(boolpipelineOk=true)";

        private static string FinalizeBody()
        {
            string dense = SourceTextGuard.Dense(SourceTextGuard.ReadScrubbed("mbiXaddin", "Bootstrap", "Bootstrapper.cs"));
            return SourceTextGuard.Body(dense, FinalizeSignature);
        }

        [Fact]
        public void FinalizeStartupCallsStartupAuditWithLoadedAssembliesAndSessionActivations()
        {
            string body = FinalizeBody();

            Assert.Contains("AppDomain.CurrentDomain.GetAssemblies()", body, StringComparison.Ordinal);
            Assert.Contains("StartupAudit.Unexpected(", body, StringComparison.Ordinal);
            Assert.Contains("ModuleSession.ActivatedIds", body, StringComparison.Ordinal);
        }

        [Fact]
        public void FinalizeStartupLogsAnErrorWhenAuditFindsUnexpectedAssemblies()
        {
            string body = FinalizeBody();

            int auditPos = body.IndexOf("StartupAudit.Unexpected(", StringComparison.Ordinal);
            Assert.True(auditPos >= 0, "FinalizeStartup does not call StartupAudit.Unexpected.");

            string afterAudit = body.Substring(auditPos);
            Assert.Contains(".Count>0", afterAudit, StringComparison.Ordinal);
            Assert.Contains("LogError(", afterAudit, StringComparison.Ordinal);
        }
    }
}
