using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using mbi.platform.modules;
using mbiXaddin.Core.Modules;
using mbiXaddin.PlatformBridge;
using Xunit;

namespace Modules.Tests
{
    /// <summary>
    /// Guard G8 (design 2.9): host and platform runtime enums agree, and the bridge map covers every value.
    /// Access enums are deferred with CR-O9. The map also decides which dialog a reported failure shows, which cause
    /// the failure for the session names (design 2.4.4, as #180 rows 37, 40, 41 and 42 amend it) and the status a
    /// change of state publishes (design 2.5.6), so they are tested here rather than in the host's adapter and
    /// bridge, which no test project compiles.
    /// </summary>
    public class ModuleRuntimeMapTests
    {
#if DEBUG
        [Fact]
        public void New_window_explains_the_first_failure_and_leaves_the_second_to_the_reporter()
        {
            var runtime = new ModuleRuntime(HealthyModule.Id, Self, typeof(InitializeThrowsModule).FullName,
                new CountingLoader(), new RecordingReporter());
            Assert.False(runtime.EnsureReady(() => new FakeHost()));
            Assert.Equal("Couldn't start RebarX. Press New window again.",
                ModuleRuntimeMap.WebStartProblem(runtime, false, "RebarX"));
            Assert.True(runtime.RetryPending);

            Assert.False(runtime.EnsureReady(() => new FakeHost()));
            Assert.Null(ModuleRuntimeMap.WebStartProblem(runtime, false, "RebarX"));
            Assert.StartsWith("Restart Excel.", ModuleRuntimeMap.WebStartProblem(runtime, true, "RebarX"));
        }
#endif

        private const string Self = "Modules.Tests";

        [Fact]
        public void HostAndPlatformRuntimeEnumsAgreeOnEveryNameAndValue()
        {
            string[] platformNames = Enum.GetNames(typeof(ModuleRuntimeState));
            string[] hostNames = Enum.GetNames(typeof(ModuleRuntimeStatus));

            Assert.Equal(platformNames, hostNames);

            foreach (string name in platformNames)
            {
                int platformVal = (int)Enum.Parse(typeof(ModuleRuntimeState), name);
                int hostVal = (int)Enum.Parse(typeof(ModuleRuntimeStatus), name);
                Assert.Equal(platformVal, hostVal);
            }
        }

        [Fact]
        public void ToHostStatusMapsEveryPlatformStateAndRejectsUnknown()
        {
            foreach (ModuleRuntimeState state in Enum.GetValues(typeof(ModuleRuntimeState)))
            {
                ModuleRuntimeStatus mapped = ModuleRuntimeMap.ToHostStatus(state);
                Assert.Equal(state.ToString(), mapped.ToString());
            }

            Assert.Throws<ArgumentOutOfRangeException>(() =>
                ModuleRuntimeMap.ToHostStatus((ModuleRuntimeState)999));
        }

        [Fact]
        public void ReasonCodeMapsEveryFailureReasonToADistinctLowercaseCode()
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (ModuleFailureReason reason in Enum.GetValues(typeof(ModuleFailureReason)))
            {
                string code = ModuleRuntimeMap.ReasonCode(reason);
                Assert.False(string.IsNullOrWhiteSpace(code), $"Reason {reason} mapped to empty code.");
                Assert.Equal(code.ToLowerInvariant(), code);
                Assert.True(seen.Add(code), $"Duplicate reason code '{code}' for {reason}.");
            }

            Assert.Equal("assembly-missing", ModuleRuntimeMap.ReasonCode(ModuleFailureReason.AssemblyMissing));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                ModuleRuntimeMap.ReasonCode((ModuleFailureReason)999));
        }

        [Fact]
        public void StatusFailureCodeIsNullForNoneAndCodeOtherwise()
        {
            Assert.Null(ModuleRuntimeMap.StatusFailureCode(ModuleFailureReason.None));

            foreach (ModuleFailureReason reason in Enum.GetValues(typeof(ModuleFailureReason)))
            {
                if (reason == ModuleFailureReason.None) continue;
                Assert.Equal(ModuleRuntimeMap.ReasonCode(reason), ModuleRuntimeMap.StatusFailureCode(reason));
            }
        }

        [Theory]
        [InlineData(false, false, ModuleFailureDialogKind.StartFailed)]
        [InlineData(false, true, ModuleFailureDialogKind.None)]
        [InlineData(true, false, ModuleFailureDialogKind.None)]
        [InlineData(true, true, ModuleFailureDialogKind.None)]
        public void AStartFailureShowsItsDialogOnceAndNeverWhileItsRetryIsPending(
            bool retryPending, bool startFailedShown, ModuleFailureDialogKind expected)
        {
            foreach (string operation in new[] { ModuleOperations.Load, ModuleOperations.Initialize })
            {
                Assert.Equal(expected, ModuleRuntimeMap.FailureDialog(operation, retryPending, startFailedShown));
            }
        }

        [Theory]
        [InlineData(false, false)]
        [InlineData(false, true)]
        [InlineData(true, false)]
        [InlineData(true, true)]
        public void AFailedOpenShowsItsDialogOnEveryPress(bool retryPending, bool startFailedShown)
        {
            // "entry:" with no command id after it is an entry operation too.
            foreach (string operation in new[] { ModuleOperations.ForEntry("open"), "entry:" })
            {
                Assert.Equal(ModuleFailureDialogKind.OpenFailed,
                    ModuleRuntimeMap.FailureDialog(operation, retryPending, startFailedShown));
            }
        }

        [Theory]
        [InlineData(false, false)]
        [InlineData(false, true)]
        [InlineData(true, false)]
        [InlineData(true, true)]
        public void EveryOtherOperationOnlyLogs(bool retryPending, bool startFailedShown)
        {
            // "Load" differs in case and "entry" has no colon: the operation is compared as it is, by ordinal.
            string[] logOnly =
            {
                ModuleOperations.StateChanged, ModuleOperations.ForShutdown("excel-shutdown"),
                null, "", "Load", "entry",
            };

            foreach (string operation in logOnly)
            {
                Assert.Equal(ModuleFailureDialogKind.None,
                    ModuleRuntimeMap.FailureDialog(operation, retryPending, startFailedShown));
            }
        }

        [Theory]
        [InlineData(ModuleFailureReason.None, ModuleStartFailureCause.Other)]
        [InlineData(ModuleFailureReason.AssemblyMissing, ModuleStartFailureCause.FilesMissingOrDamaged)]
        [InlineData(ModuleFailureReason.AssemblyInvalid, ModuleStartFailureCause.FilesMissingOrDamaged)]
        [InlineData(ModuleFailureReason.TypeMissing, ModuleStartFailureCause.Other)]
        [InlineData(ModuleFailureReason.NotAModule, ModuleStartFailureCause.Other)]
        [InlineData(ModuleFailureReason.ConstructorFailed, ModuleStartFailureCause.Other)]
        [InlineData(ModuleFailureReason.IdentityMismatch, ModuleStartFailureCause.FilesOfAnotherVersion)]
        [InlineData(ModuleFailureReason.ContractMismatch, ModuleStartFailureCause.FilesOfAnotherVersion)]
        [InlineData(ModuleFailureReason.InitializeFailed, ModuleStartFailureCause.Other)]
        public void StartFailureCauseNamesTheCauseOfEachReason(
            ModuleFailureReason reason, ModuleStartFailureCause expected)
        {
            Assert.Equal(expected, ModuleRuntimeMap.StartFailureCause(reason));
        }

        [Fact]
        public void StartFailureCauseGivesEveryReasonACauseAndRefusesOneOutsideTheEnum()
        {
            // A reason added to the enum later must be given a cause: this throws until it has one.
            foreach (ModuleFailureReason reason in Enum.GetValues(typeof(ModuleFailureReason)))
            {
                ModuleRuntimeMap.StartFailureCause(reason);
            }

            Assert.Equal("reason", Assert.Throws<ArgumentOutOfRangeException>(() =>
                ModuleRuntimeMap.StartFailureCause((ModuleFailureReason)999)).ParamName);
        }

        [Fact]
        public void HostLogSourceIsModuleHost()
        {
            // Typed here, not read from the code: it is the name design 2.6.7 decided.
            Assert.Equal("ModuleHost", ModuleRuntimeMap.HostLogSource);
        }

        [Fact]
        public void TheGateShowsTheFailureForTheSessionOnceAndAFailedOpenOnEveryPress()
        {
            var gate = new ModuleFailureDialogGate();

            // A first Initialize failure has its retry pending, so it shows nothing yet.
            Assert.Equal(ModuleFailureDialogKind.None, gate.Next(ModuleOperations.Initialize, true));
            Assert.Equal(ModuleFailureDialogKind.StartFailed, gate.Next(ModuleOperations.Initialize, false));
            // The failure for the session has had its dialog: a load failure after it shows no second one.
            Assert.Equal(ModuleFailureDialogKind.None, gate.Next(ModuleOperations.Load, false));
            Assert.Equal(ModuleFailureDialogKind.OpenFailed, gate.Next(ModuleOperations.ForEntry("open"), false));
            Assert.Equal(ModuleFailureDialogKind.OpenFailed, gate.Next(ModuleOperations.ForEntry("open"), false));

            // Each gate keeps its own flag.
            var second = new ModuleFailureDialogGate();
            Assert.Equal(ModuleFailureDialogKind.StartFailed, second.Next(ModuleOperations.Load, false));
        }

        // The three below run the real runtime and ask the gate as the host's reporter does: about each failure, as it
        // is reported, with the retry the runtime reports at that moment.

        [Fact]
        public void AnInitializeThatThrowsTwiceShowsNoDialogThenTheFailureForTheSessionOnce()
        {
            var gate = new ModuleFailureDialogGate();
            var dialogs = new List<ModuleFailureDialogKind>();
            ModuleRuntime runtime = null;
            CallbackReporter reporter = null;
            reporter = new CallbackReporter(() =>
            {
                Report last = reporter.Reports.Last();
                dialogs.Add(gate.Next(last.Operation, runtime.RetryPending));
            });
            runtime = new ModuleRuntime(
                HealthyModule.Id, Self, typeof(InitializeThrowsModule).FullName, new CountingLoader(), reporter);

            // The first failure leaves a retry pending and the second fails the module for the session. The third press
            // reports nothing, so the gate is asked twice.
            Assert.False(runtime.EnsureReady(() => new FakeHost()));
            Assert.False(runtime.EnsureReady(() => new FakeHost()));
            Assert.False(runtime.EnsureReady(() => new FakeHost()));

            Assert.Equal(new[] { ModuleFailureDialogKind.None, ModuleFailureDialogKind.StartFailed }, dialogs);
        }

        [Fact]
        public void AMissingAssemblyShowsTheFailureForTheSessionOnceNamingTheMissingFiles()
        {
            var gate = new ModuleFailureDialogGate();
            var dialogs = new List<ModuleFailureDialogKind>();
            ModuleRuntime runtime = null;
            CallbackReporter reporter = null;
            reporter = new CallbackReporter(() =>
            {
                Report last = reporter.Reports.Last();
                dialogs.Add(gate.Next(last.Operation, runtime.RetryPending));
            });
            runtime = new ModuleRuntime(
                HealthyModule.Id, "mbi.no.such.module", "mbi.no.such.module.Entry", new CountingLoader(), reporter);

            Assert.False(runtime.EnsureReady(() => new FakeHost()));
            Assert.False(runtime.EnsureReady(() => new FakeHost()));

            Assert.Equal(new[] { ModuleFailureDialogKind.StartFailed }, dialogs);
            Report report = Assert.Single(reporter.Reports);
            Assert.Equal(ModuleStartFailureCause.FilesMissingOrDamaged,
                ModuleRuntimeMap.StartFailureCause(report.Reason));
        }

        [Fact]
        public async Task AnEntryThatThrowsShowsAFailedOpenOnEveryPress()
        {
            var gate = new ModuleFailureDialogGate();
            var dialogs = new List<ModuleFailureDialogKind>();
            ModuleRuntime runtime = null;
            CallbackReporter reporter = null;
            reporter = new CallbackReporter(() =>
            {
                Report last = reporter.Reports.Last();
                dialogs.Add(gate.Next(last.Operation, runtime.RetryPending));
            });
            runtime = new ModuleRuntime(
                HealthyModule.Id, Self, typeof(EntryThrowsAtOnceModule).FullName, new ProbingPathLoader(), reporter);

            Assert.True(runtime.EnsureReady(() => new FakeHost()));

            Assert.False(await runtime.RunEntryAsync(new EntryContext("open", null, IntPtr.Zero)));
            Assert.False(await runtime.RunEntryAsync(new EntryContext("open", null, IntPtr.Zero)));

            Assert.Equal(new[] { ModuleFailureDialogKind.OpenFailed, ModuleFailureDialogKind.OpenFailed }, dialogs);
        }

        // The four below ask Status, with which the bridge builds a module's status from its runtime after a change of
        // state (design 2.5.6). The last runs the real runtime.

        [Fact]
        public void TheStatusTakesTheRuntimesStateFailureAndRetryAndKeepsTheSwitch()
        {
            // The switch row is not the runtime's to say, so it comes from the status being replaced.
            var current = new ModuleStatus(ModuleRuntimeStatus.Ready, null, false, ModuleSwitchState.Off, "Paused");

            ModuleStatus status = ModuleRuntimeMap.Status(
                ModuleRuntimeState.Failed, ModuleFailureReason.InitializeFailed, true, current);

            Assert.Equal(ModuleRuntimeStatus.Failed, status.Runtime);
            Assert.Equal("initialize-failed", status.FailureReason);
            Assert.True(status.RetryPending);
            Assert.Equal(ModuleSwitchState.Off, status.Switch);
            Assert.Equal("Paused", status.SwitchReason);
        }

        [Fact]
        public void TheStatusOfARuntimeWithNoFailureNamesNoReason()
        {
            ModuleStatus status = ModuleRuntimeMap.Status(
                ModuleRuntimeState.Ready, ModuleFailureReason.None, false, ModuleStatus.Initial);

            Assert.Equal(ModuleRuntimeStatus.Ready, status.Runtime);
            Assert.Null(status.FailureReason);
            Assert.False(status.RetryPending);
            Assert.Equal(ModuleSwitchState.Unknown, status.Switch);
            Assert.Null(status.SwitchReason);
        }

        [Fact]
        public void TheStatusRefusesANullCurrentStatus()
        {
            Assert.Equal("current", Assert.Throws<ArgumentNullException>(() =>
                ModuleRuntimeMap.Status(ModuleRuntimeState.Ready, ModuleFailureReason.None, false, null)).ParamName);
        }

        [Fact]
        public void TheStatusOfAnInitializeThatThrowsPendsItsRetryOnlyAfterTheFirstFailure()
        {
            var runtime = new ModuleRuntime(
                HealthyModule.Id, Self, typeof(InitializeThrowsModule).FullName,
                new CountingLoader(), new RecordingReporter());

            // The first failure leaves the one retry pending, so the next press is still tried.
            Assert.False(runtime.EnsureReady(() => new FakeHost()));
            ModuleStatus first = ModuleRuntimeMap.Status(
                runtime.State, runtime.Failure, runtime.RetryPending, ModuleStatus.Initial);
            Assert.Equal(ModuleRuntimeStatus.Failed, first.Runtime);
            Assert.Equal("initialize-failed", first.FailureReason);
            Assert.True(first.RetryPending);

            // The retry fails too: the module is Failed for the session, with no retry pending.
            Assert.False(runtime.EnsureReady(() => new FakeHost()));
            ModuleStatus second = ModuleRuntimeMap.Status(
                runtime.State, runtime.Failure, runtime.RetryPending, ModuleStatus.Initial);
            Assert.Equal(ModuleRuntimeStatus.Failed, second.Runtime);
            Assert.Equal("initialize-failed", second.FailureReason);
            Assert.False(second.RetryPending);
        }
    }
}
