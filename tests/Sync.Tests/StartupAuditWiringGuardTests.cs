using System;
using Xunit;
using Xunit.Sdk;

namespace Sync.Tests
{
    /// <summary>
    /// Guard G1a's wiring half (design 2.4.1, 2.4.2, 2.9): FinalizeStartup must call
    /// <c>StartupAudit.Unexpected</c> with the loaded assembly names and <c>ModuleSession.ActivatedIds</c>,
    /// and log an Error when any unexpected <c>mbi.*</c> assembly was loaded at start-up. The audit's two statements
    /// are held whole, and its Error as the whole if-block that tests the audit's answer (#354, finding S5).
    /// </summary>
    public class StartupAuditWiringGuardTests
    {
        private const string FinalizeSignature = "privatestaticvoidFinalizeStartup(boolpipelineOk=true)";

        private const string LoadedNamesStatement =
            "varloadedNames=AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetName().Name);";

        private const string AuditStatement =
            "varunexpectedModules=StartupAudit.Unexpected(loadedNames,ModuleSession.ActivatedIds,"
            + "ModuleSession.PlatformLoadedForDialogs);";

        private const string AuditCondition = "if(unexpectedModules.Count>0)";

        private const string ErrorBlock = "{_logger?.LogError(+string.Join(,unexpectedModules)+,null,SourceName);}";

        private static string FinalizeBody()
        {
            string dense = SourceTextGuard.Dense(SourceTextGuard.ReadScrubbed("mbiXaddin", "Bootstrap", "Bootstrapper.cs"));
            return SourceTextGuard.Body(dense, FinalizeSignature);
        }

        /// <summary>
        /// The audit's two statements as written, then its Error as the whole if-block that tests the answer. An Error
        /// in the method's own catch does not count.
        /// </summary>
        private static void AssertAuditWiring(string finalizeBody)
        {
            Assert.Contains(LoadedNamesStatement, finalizeBody, StringComparison.Ordinal);
            Assert.Contains(AuditStatement, finalizeBody, StringComparison.Ordinal);
            Assert.Equal(ErrorBlock, SourceTextGuard.Body(finalizeBody, AuditCondition));
        }

        /// <summary>A planted FinalizeStartup body, dense and scrubbed, whose catch logs an Error of its own.</summary>
        private static string Planted(string audit, string condition, string block)
            => "{try{" + LoadedNamesStatement + audit + condition + block
               + "}catch(Exceptionex){_logger?.LogError(,ex,SourceName);}}";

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
            AssertAuditWiring(FinalizeBody());
        }

        [Fact]
        public void SelfTestPassesThePlantedWiring()
        {
            AssertAuditWiring(Planted(AuditStatement, AuditCondition, ErrorBlock));
        }

        [Fact]
        public void SelfTestCatchesAnErrorOnlyInTheCatch()
        {
            Assert.ThrowsAny<XunitException>(() => AssertAuditWiring(Planted(AuditStatement, AuditCondition, "{}")));
        }

        [Fact]
        public void SelfTestCatchesAWarningInPlaceOfTheError()
        {
            Assert.ThrowsAny<XunitException>(() => AssertAuditWiring(Planted(
                AuditStatement,
                AuditCondition,
                "{_logger?.LogWarning(+string.Join(,unexpectedModules)+,SourceName);}")));
        }

        [Fact]
        public void SelfTestCatchesTheAuditsArgumentsSwapped()
        {
            Assert.ThrowsAny<XunitException>(() => AssertAuditWiring(Planted(
                "varunexpectedModules=StartupAudit.Unexpected(ModuleSession.ActivatedIds,loadedNames,"
                + "ModuleSession.PlatformLoadedForDialogs);",
                AuditCondition,
                ErrorBlock)));
        }

        [Fact]
        public void SelfTestCatchesNoLoadedNamesPassed()
        {
            Assert.ThrowsAny<XunitException>(() => AssertAuditWiring(Planted(
                "varunexpectedModules=StartupAudit.Unexpected("
                + "Enumerable.Empty<string>(),ModuleSession.ActivatedIds,ModuleSession.PlatformLoadedForDialogs);",
                AuditCondition,
                ErrorBlock)));
        }

        [Fact]
        public void SelfTestCatchesTheDialogFlagNotPassed()
        {
            Assert.ThrowsAny<XunitException>(() => AssertAuditWiring(Planted(
                "varunexpectedModules=StartupAudit.Unexpected(loadedNames,ModuleSession.ActivatedIds);",
                AuditCondition,
                ErrorBlock)));
        }

        [Fact]
        public void SelfTestCatchesTheConditionInverted()
        {
            Assert.ThrowsAny<XunitException>(() => AssertAuditWiring(Planted(
                AuditStatement, "if(!(unexpectedModules.Count>0))", ErrorBlock)));
        }
    }
}
