using System;
using System.Collections.Generic;
using Xunit;
using Xunit.Sdk;

namespace Sync.Tests
{
    /// <summary>
    /// Guard G1d (design 2.4.2 rules L5 and L7, 2.6.2): the module wiring that no test compiles is held as written.
    /// <c>ModuleSession</c> records each press before it opens the module, and calls <c>ModuleBridge</c> only to
    /// open a module and, when one was pressed, to stop them all. <c>ModuleBridge</c> gives each adapter the start-up
    /// UI context and the service map, and publishes the runtime's own retry state. The adapter's failure report
    /// logs under the host's source and asks for the next dialog with the runtime's retry state (#354, finding S4).
    /// </summary>
    public class ModuleBridgeWiringGuardTests
    {
        private const string OpenSignature =
            "publicstaticTask<bool>OpenAsync(stringmoduleId,stringcommandId,IntPtrownerWindow)";

        private const string OpenTail =
            "Activations.Record(moduleId);returnModuleBridge.OpenAsync(moduleId,commandId,ownerWindow);}";

        private const string ShutdownSignature = "publicstaticvoidShutdownIfActivated(stringreasonCode=null)";

        private const string ShutdownBody =
            "{if(!Activations.HasActivations)return;"
            + "ModuleBridge.ShutdownAll(ModuleActivations.ShutdownReason(reasonCode));}";

        private const string BridgeOpen =
            "[MethodImpl(MethodImplOptions.NoInlining)]publicstaticasyncTask<bool>OpenAsync(";

        private const string BridgeShutdown =
            "[MethodImpl(MethodImplOptions.NoInlining)]publicstaticvoidShutdownAll(";

        private const string AdapterArguments =
            "descriptor.Id,descriptor.DisplayName,logger,Bootstrapper.UiContext,Thread.CurrentThread.ManagedThreadId,"
            + "cts.Token,hostVersion,_services";

        private const string PublishSignature = "privatestaticvoidPublishStatus(stringmoduleId,ModuleRuntimeruntime)";

        private const string StatusStatement =
            "ModuleStatusupdated=ModuleRuntimeMap.Status(runtime.State,runtime.Failure,runtime.RetryPending,current);"
            + "state.SetModuleStatus(moduleId,updated);";

        private const string ReportSignature =
            "publicvoidReport(stringmoduleId,stringoperation,ModuleFailureReasonreason,Exceptionexception)";

        private const string NextStatement =
            "ModuleFailureDialogKinddialog=_dialogs.Next(operation,_runtime!=null&&_runtime.RetryPending);";

        private const string ReportLogTail = ",null,ModuleRuntimeMap.HostLogSource";

        private static string DenseSource(params string[] relativeParts)
            => SourceTextGuard.Dense(SourceTextGuard.ReadScrubbed(relativeParts));

        private static string Session() => DenseSource("mbiXaddin", "UI", "Modules", "ModuleSession.cs");

        private static string Bridge() => DenseSource("mbiXaddin", "PlatformBridge", "ModuleBridge.cs");

        private static string Adapter() => DenseSource("mbiXaddin", "PlatformBridge", "ModuleHostAdapter.cs");

        /// <summary>The number of times <paramref name="part"/> occurs in <paramref name="text"/>.</summary>
        private static int Count(string text, string part)
        {
            int count = 0;
            for (int at = text.IndexOf(part, StringComparison.Ordinal); at >= 0;
                 at = text.IndexOf(part, at + part.Length, StringComparison.Ordinal))
            {
                count++;
            }

            return count;
        }

        /// <summary>
        /// The session records the press last before it opens the module, stops the modules only after one was pressed,
        /// with the reason ModuleActivations decides, and names ModuleBridge in those two calls only (rule L7).
        /// </summary>
        private static void AssertSession(string session)
        {
            Assert.EndsWith(OpenTail, SourceTextGuard.Body(session, OpenSignature), StringComparison.Ordinal);
            Assert.Equal(ShutdownBody, SourceTextGuard.Body(session, ShutdownSignature));
            Assert.Equal(2, Count(session, "ModuleBridge."));
        }

        /// <summary>
        /// The bridge's two entry points keep NoInlining, so mbi.platform loads only when one runs. Each adapter gets
        /// the start-up UI context and the service map, and the published status carries the runtime's own retry
        /// state.
        /// </summary>
        private static void AssertBridge(string bridge)
        {
            Assert.Contains(BridgeOpen, bridge, StringComparison.Ordinal);
            Assert.Contains(BridgeShutdown, bridge, StringComparison.Ordinal);

            List<string> adapters = SourceTextGuard.CallArguments(bridge, "newModuleHostAdapter(");
            Assert.Equal(new[] { AdapterArguments }, adapters);

            Assert.Contains(StatusStatement, SourceTextGuard.Body(bridge, PublishSignature), StringComparison.Ordinal);
        }

        /// <summary>
        /// The report logs its first Error under the host's source with no exception, then asks for the next dialog
        /// with the runtime's retry state.
        /// </summary>
        private static void AssertAdapter(string adapter)
        {
            string report = SourceTextGuard.Body(adapter, ReportSignature);
            List<string> errors = SourceTextGuard.CallArguments(report, "_logger?.LogError(");
            Assert.NotEmpty(errors);
            Assert.EndsWith(ReportLogTail, errors[0], StringComparison.Ordinal);
            Assert.Contains(NextStatement, report, StringComparison.Ordinal);
        }

        /// <summary>
        /// The real text with <paramref name="from"/> replaced once; fails unless it occurs exactly once.
        /// </summary>
        private static string Mutated(string text, string from, string to)
        {
            Assert.Equal(1, Count(text, from));
            return text.Replace(from, to);
        }

        [Fact]
        public void ModuleSessionRecordsEachPressAndCallsTheBridgeOnlyToOpenAndToStopAfterAPress()
        {
            AssertSession(Session());
        }

        [Fact]
        public void ModuleBridgeGivesEachAdapterTheUiContextAndServicesAndPublishesTheRetryState()
        {
            AssertBridge(Bridge());
        }

        [Fact]
        public void TheAdaptersReportLogsUnderTheHostSourceAndAsksForTheNextDialogWithTheRetryState()
        {
            AssertAdapter(Adapter());
        }

        [Fact]
        public void SelfTestCatchesTheSessionsMutants()
        {
            string session = Session();
            var mutants = new[]
            {
                Mutated(session, "Activations.Record(moduleId);", ""),
                Mutated(session, "if(!Activations.HasActivations)return;", ""),
                Mutated(session, "ModuleActivations.ShutdownReason(reasonCode)", "reasonCode"),
                Mutated(session, "(stringreasonCode=null)", "(stringreasonCode=null,boolforce=false)"),
                Mutated(
                    session,
                    "returnModuleBridge.OpenAsync(",
                    "ModuleBridge.ShutdownAll(null);returnModuleBridge.OpenAsync("),
            };

            foreach (string mutant in mutants)
            {
                Assert.ThrowsAny<XunitException>(() => AssertSession(mutant));
            }
        }

        [Fact]
        public void SelfTestCatchesTheBridgesMutants()
        {
            string bridge = Bridge();
            var mutants = new[]
            {
                Mutated(bridge, "Bootstrapper.UiContext,", "null,"),
                Mutated(bridge, "hostVersion,_services)", "hostVersion,null)"),
                Mutated(bridge, "runtime.Failure,runtime.RetryPending,current", "runtime.Failure,false,current"),
                Mutated(bridge, BridgeShutdown, "publicstaticvoidShutdownAll("),
            };

            foreach (string mutant in mutants)
            {
                Assert.ThrowsAny<XunitException>(() => AssertBridge(mutant));
            }
        }

        [Fact]
        public void SelfTestCatchesTheAdaptersMutants()
        {
            string adapter = Adapter();
            var mutants = new[]
            {
                Mutated(adapter, NextStatement, ""),
                Mutated(adapter, "_runtime!=null&&_runtime.RetryPending)", "_runtime!=null&&!_runtime.RetryPending)"),
                Mutated(
                    adapter,
                    ",null,ModuleRuntimeMap.HostLogSource);ModuleFailureDialogKind",
                    ",null,);ModuleFailureDialogKind"),
            };

            foreach (string mutant in mutants)
            {
                Assert.ThrowsAny<XunitException>(() => AssertAdapter(mutant));
            }
        }
    }
}
