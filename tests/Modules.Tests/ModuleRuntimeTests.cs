using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using mbi.platform.modules;
using Xunit;

namespace Modules.Tests
{
    /// <summary>
    /// Guard G9: the runtime contains failures (design 2.4.4 and 2.6.1, ring 1; MS 3.5 and 8.2). Every row of the failure
    /// table runs against fake modules loaded by name. For each one, no exception escapes, the state and the reason are
    /// the table's, the reporter hears of each failure once, and a healthy module in a second runtime still opens.
    /// </summary>
    public class ModuleRuntimeTests
    {
        private const string Self = "Modules.Tests";
        private static readonly EntryContext Open = new EntryContext("open", null, IntPtr.Zero);

        private static string NameOf<T>() => typeof(T).FullName;

        private static ModuleRuntime Runtime(string assemblyName, string entryTypeName, IModuleLoader loader, IModuleFailureReporter reporter)
            => new ModuleRuntime(HealthyModule.Id, assemblyName, entryTypeName, loader, reporter);

        private static List<ModuleRuntimeState> Watch(ModuleRuntime runtime)
        {
            var states = new List<ModuleRuntimeState>();
            runtime.StateChanged += (sender, e) => states.Add(((ModuleRuntime)sender).State);
            return states;
        }

        private static void AssertFailed(ModuleRuntime runtime, ModuleFailureReason reason)
        {
            Assert.Equal(ModuleRuntimeState.Failed, runtime.State);
            Assert.Equal(reason, runtime.Failure);
        }

        private static async Task AssertAHealthyModuleInASecondRuntimeStillOpens()
        {
            var reporter = new RecordingReporter();
            var runtime = Runtime(Self, NameOf<HealthyModule>(), new ProbingPathLoader(), reporter);

            Assert.True(runtime.EnsureReady(() => new FakeHost()));
            Assert.True(await runtime.RunEntryAsync(Open));
            Assert.Empty(reporter.Reports);
        }

        [Fact]
        public async Task A_healthy_module_is_loaded_and_initialised_once_and_runs_each_entry_command()
        {
            var module = new HealthyModule();
            var loader = new ScriptedLoader(() => ModuleLoadResult.Loaded(module));
            var reporter = new RecordingReporter();
            var host = new FakeHost();
            var runtime = Runtime(Self, NameOf<HealthyModule>(), loader, reporter);
            List<ModuleRuntimeState> states = Watch(runtime);

            Assert.Equal(ModuleRuntimeState.NotLoaded, runtime.State);
            Assert.True(runtime.EnsureReady(() => host));
            Assert.True(runtime.EnsureReady(() => throw new InvalidOperationException("a ready module asks for no host")));

            Assert.Equal(new[] { ModuleRuntimeState.Loading, ModuleRuntimeState.Ready }, states);
            Assert.Equal(ModuleRuntimeState.Ready, runtime.State);
            Assert.Equal(ModuleFailureReason.None, runtime.Failure);
            Assert.Equal(1, loader.Calls);
            Assert.Equal(1, module.InitializeCalls);
            Assert.Same(host, module.Host);
            Assert.Equal(new Version(1, 2, 3, 4), runtime.ModuleVersion);

            Assert.True(await runtime.RunEntryAsync(Open));
            Assert.True(await runtime.RunEntryAsync(new EntryContext("open", new WorkbookRef("book-2", "Two.xlsx"), new IntPtr(7))));

            Assert.Equal(2, module.Entries.Count);
            Assert.Same(Open, module.Entries[0]);
            Assert.Equal("book-2", module.Entries[1].Workbook.Key);
            Assert.All(module.Tokens, token => Assert.Equal(host.ShutdownToken, token));
            Assert.Empty(reporter.Reports);
        }

        // Each timing covers its own step and nothing of the other. Each is held between spans the test measures on the
        // same clock: the step itself, inside it, and the stretch around it that ends before the other step begins. So
        // this is no budget, which design 2.4.5 keeps out of CI: a slow runner widens both sides of each bound alike.
        [Fact]
        public void The_load_and_the_initialisation_are_timed_apart()
        {
            long loadBegan = 0, loadEnded = 0, initializeBegan = 0, initializeEnded = 0;
            var module = new CallbackModule();
            module.DuringInitialize = () =>
            {
                initializeBegan = Stopwatch.GetTimestamp();
                Thread.Sleep(100);
                initializeEnded = Stopwatch.GetTimestamp();
            };
            var loader = new ScriptedLoader(() =>
            {
                loadBegan = Stopwatch.GetTimestamp();
                Thread.Sleep(100);
                loadEnded = Stopwatch.GetTimestamp();
                return ModuleLoadResult.Loaded(module);
            });
            var runtime = Runtime(Self, NameOf<CallbackModule>(), loader, new RecordingReporter());

            long pressed = Stopwatch.GetTimestamp();
            Assert.True(runtime.EnsureReady(() => new FakeHost()));
            long answered = Stopwatch.GetTimestamp();

            Assert.InRange(runtime.LoadTime, Span(loadBegan, loadEnded), Span(pressed, initializeBegan));
            Assert.InRange(runtime.InitializeTime, Span(initializeBegan, initializeEnded), Span(loadEnded, answered));
        }

        /// <summary>The time between two Stopwatch timestamps, converted as Stopwatch.Elapsed converts its own.</summary>
        private static TimeSpan Span(long from, long to)
            => new TimeSpan((long)((to - from) * (TimeSpan.TicksPerSecond / (double)Stopwatch.Frequency)));

        [Fact]
        public async Task An_entry_command_before_the_first_load_does_nothing()
        {
            var loader = new CountingLoader();
            var reporter = new RecordingReporter();
            var runtime = Runtime(Self, NameOf<HealthyModule>(), loader, reporter);

            Assert.False(await runtime.RunEntryAsync(Open));

            Assert.Equal(ModuleRuntimeState.NotLoaded, runtime.State);
            Assert.Equal(0, loader.Calls);
            Assert.Empty(reporter.Reports);
        }

        /// <summary>The version every fake module reports (<see cref="HealthyModule.Identify"/>).</summary>
        private static readonly Version Reported = new Version(1, 2, 3, 4);

        // The last column is the version the host can log with the failure: the module's, once its identity was read
        // (design 2.4.4 and 2.6.7); null where none was read, so there is none to keep.
        public static TheoryData<string, string, ModuleFailureReason, Type, Version> LoadFailures => new TheoryData<string, string, ModuleFailureReason, Type, Version>
        {
            { "mbi.no.such.module", "mbi.no.such.module.Entry", ModuleFailureReason.AssemblyMissing, typeof(FileNotFoundException), null },
            { Self, "Modules.Tests.NoSuchModule", ModuleFailureReason.TypeMissing, typeof(TypeLoadException), null },
            { Self, NameOf<NotAModuleAtAll>(), ModuleFailureReason.NotAModule, null, null },
            { Self, NameOf<ThrowingConstructorModule>(), ModuleFailureReason.ConstructorFailed, typeof(InvalidOperationException), null },
            { Self, NameOf<WrongIdModule>(), ModuleFailureReason.IdentityMismatch, null, Reported },
            { Self, NameOf<IdentityThrowsModule>(), ModuleFailureReason.IdentityMismatch, typeof(InvalidOperationException), null },
            { Self, NameOf<NullIdentityModule>(), ModuleFailureReason.IdentityMismatch, null, null },
            { Self, NameOf<NewerMinorModule>(), ModuleFailureReason.ContractMismatch, null, Reported },
            { Self, NameOf<NewerMajorModule>(), ModuleFailureReason.ContractMismatch, null, Reported },
            { Self, NameOf<OlderMajorModule>(), ModuleFailureReason.ContractMismatch, null, Reported },
        };

        [Theory]
        [MemberData(nameof(LoadFailures))]
        public async Task A_module_that_cannot_be_loaded_is_Failed_for_the_session_and_reported_once(
            string assemblyName, string entryTypeName, ModuleFailureReason reason, Type exceptionType, Version version)
        {
            var loader = new CountingLoader();
            ModuleRuntime runtime = null;
            var versionsAtReport = new List<Version>();
            var reporter = new CallbackReporter(() => versionsAtReport.Add(runtime.ModuleVersion));
            runtime = Runtime(assemblyName, entryTypeName, loader, reporter);
            List<ModuleRuntimeState> states = Watch(runtime);

            Assert.False(runtime.EnsureReady(() => new FakeHost()));

            AssertFailed(runtime, reason);
            Assert.Equal(new[] { ModuleRuntimeState.Loading, ModuleRuntimeState.Failed }, states);
            Report report = Assert.Single(reporter.Reports);
            Assert.Equal(HealthyModule.Id, report.ModuleId);
            Assert.Equal(ModuleOperations.Load, report.Operation);
            Assert.Equal(reason, report.Reason);
            Assert.Equal(exceptionType, report.Exception?.GetType());
            Assert.Equal(new[] { version }, versionsAtReport);
            Assert.Equal(version, runtime.ModuleVersion);

            // Failed lasts the session: the runtime caches a failed bind, so a second press loads and reports nothing.
            Assert.False(runtime.RetryPending);
            Assert.False(runtime.EnsureReady(() => new FakeHost()));
            Assert.False(await runtime.RunEntryAsync(Open));
            AssertFailed(runtime, reason);
            Assert.Equal(1, loader.Calls);
            Assert.Single(reporter.Reports);

            await AssertAHealthyModuleInASecondRuntimeStillOpens();
        }

        [Fact]
        public async Task A_damaged_assembly_is_Failed_as_invalid_and_reported_once()
        {
            string name = "mbi.damaged." + Guid.NewGuid().ToString("N");
            string path = Path.Combine(AppContext.BaseDirectory, name + ".dll");
            File.WriteAllBytes(path, new byte[] { 0x4D, 0x5A, 0x00, 0x01, 0x02, 0x03 });
            try
            {
                var reporter = new RecordingReporter();
                var runtime = Runtime(name, name + ".Entry", new ProbingPathLoader(), reporter);

                Assert.False(runtime.EnsureReady(() => new FakeHost()));

                AssertFailed(runtime, ModuleFailureReason.AssemblyInvalid);
                Report report = Assert.Single(reporter.Reports);
                Assert.Equal(ModuleOperations.Load, report.Operation);
                Assert.IsType<BadImageFormatException>(report.Exception);
            }
            finally
            {
                File.Delete(path);
            }

            await AssertAHealthyModuleInASecondRuntimeStillOpens();
        }

        [Fact]
        public async Task An_Initialize_that_throws_is_retried_once_with_a_new_instance_then_Failed_for_the_session()
        {
            var loader = new CountingLoader();
            ModuleRuntime runtime = null;
            var versionsAtReport = new List<Version>();
            var reporter = new CallbackReporter(() => versionsAtReport.Add(runtime.ModuleVersion));
            runtime = Runtime(Self, NameOf<InitializeThrowsModule>(), loader, reporter);

            Assert.False(runtime.EnsureReady(() => new FakeHost()));
            AssertFailed(runtime, ModuleFailureReason.InitializeFailed);
            Assert.Single(reporter.Reports);
            Assert.Equal(1, loader.Calls);

            // The cause can be transient, so the next press tries once more, with a new instance.
            Assert.False(runtime.EnsureReady(() => new FakeHost()));
            AssertFailed(runtime, ModuleFailureReason.InitializeFailed);
            Assert.Equal(2, reporter.Reports.Count);
            Assert.Equal(2, loader.Calls);

            // Then it stays Failed for the session.
            Assert.False(runtime.EnsureReady(() => new FakeHost()));
            Assert.False(await runtime.RunEntryAsync(Open));
            Assert.Equal(2, reporter.Reports.Count);
            Assert.Equal(2, loader.Calls);
            Assert.All(reporter.Reports, report =>
            {
                Assert.Equal(ModuleOperations.Initialize, report.Operation);
                Assert.Equal(ModuleFailureReason.InitializeFailed, report.Reason);
                Assert.Equal("initialize", report.Exception.Message);
            });
            Assert.Equal(new[] { Reported, Reported }, versionsAtReport);

            await AssertAHealthyModuleInASecondRuntimeStillOpens();
        }

        [Fact]
        public void An_Initialize_that_fails_once_opens_on_the_retry_with_a_new_instance()
        {
            var first = new InitializeThrowsModule();
            var second = new HealthyModule();
            var loader = new ScriptedLoader(() => ModuleLoadResult.Loaded(first), () => ModuleLoadResult.Loaded(second));
            var reporter = new RecordingReporter();
            var host = new FakeHost();
            var runtime = Runtime(Self, NameOf<HealthyModule>(), loader, reporter);
            List<ModuleRuntimeState> states = Watch(runtime);

            Assert.False(runtime.EnsureReady(() => host));
            Assert.True(runtime.EnsureReady(() => host));

            Assert.Equal(ModuleRuntimeState.Ready, runtime.State);
            Assert.Equal(ModuleFailureReason.None, runtime.Failure);
            Assert.Equal(new[] { ModuleRuntimeState.Loading, ModuleRuntimeState.Failed, ModuleRuntimeState.Loading, ModuleRuntimeState.Ready }, states);
            Assert.Equal(1, second.InitializeCalls);
            Assert.Same(host, second.Host);
            Assert.Single(reporter.Reports);
        }

        // The host keeps the button enabled while a retry is pending and disables it only after the second failure (design
        // 2.5.5, row 5, as the owner's answer on #274 amends it). The bridge publishes the status from a state listener,
        // and the reporter decides on its dialog when it hears of the failure, so both must already see the right answer.
        [Fact]
        public void A_retry_is_pending_only_between_a_first_Initialize_failure_and_the_press_that_retries()
        {
            var loader = new CountingLoader();
            ModuleRuntime runtime = null;
            var pendingAtReport = new List<bool>();
            var reporter = new CallbackReporter(() => pendingAtReport.Add(runtime.RetryPending));
            runtime = Runtime(Self, NameOf<InitializeThrowsModule>(), loader, reporter);
            var heard = new List<(ModuleRuntimeState, bool)>();
            runtime.StateChanged += (sender, e) => heard.Add((runtime.State, runtime.RetryPending));

            Assert.False(runtime.RetryPending);
            Assert.False(runtime.EnsureReady(() => new FakeHost()));
            Assert.True(runtime.RetryPending);
            Assert.False(runtime.EnsureReady(() => new FakeHost()));
            Assert.False(runtime.RetryPending);

            Assert.Equal(
                new[]
                {
                    (ModuleRuntimeState.Loading, false), (ModuleRuntimeState.Failed, true),
                    (ModuleRuntimeState.Loading, false), (ModuleRuntimeState.Failed, false),
                },
                heard);
            Assert.Equal(new[] { true, false }, pendingAtReport);
        }

        [Fact]
        public void A_retry_that_opens_the_module_or_a_Stop_leaves_no_retry_pending()
        {
            var opened = Runtime(Self, NameOf<HealthyModule>(), new ScriptedLoader(
                () => ModuleLoadResult.Loaded(new InitializeThrowsModule()), () => ModuleLoadResult.Loaded(new HealthyModule())), new RecordingReporter());
            var stoppedLoader = new CountingLoader();
            var stopped = Runtime(Self, NameOf<InitializeThrowsModule>(), stoppedLoader, new RecordingReporter());
            Assert.False(opened.EnsureReady(() => new FakeHost()));
            Assert.False(stopped.EnsureReady(() => new FakeHost()));
            Assert.True(opened.RetryPending);
            Assert.True(stopped.RetryPending);

            Assert.True(opened.EnsureReady(() => new FakeHost()));
            stopped.Stop("excel-closing");

            Assert.False(opened.RetryPending);
            Assert.False(stopped.RetryPending);
            Assert.False(stopped.EnsureReady(() => new FakeHost()));
            // A stopped module is never loaded again, though its retry was pending when it stopped: the press must not
            // load it and fail it a second time (merge gate on #290, code quality finding 1).
            Assert.Equal(ModuleRuntimeState.Stopped, stopped.State);
            Assert.Equal(1, stoppedLoader.Calls);
        }

        [Theory]
        [InlineData(typeof(EntryThrowsAtOnceModule))]
        [InlineData(typeof(EntryThrowsAfterAwaitModule))]
        public async Task An_entry_command_that_throws_is_reported_each_time_and_the_module_stays_Ready(Type moduleType)
        {
            var reporter = new RecordingReporter();
            var runtime = Runtime(Self, moduleType.FullName, new ProbingPathLoader(), reporter);
            Assert.True(runtime.EnsureReady(() => new FakeHost()));

            Assert.False(await runtime.RunEntryAsync(Open));
            Assert.False(await runtime.RunEntryAsync(Open));

            Assert.Equal(ModuleRuntimeState.Ready, runtime.State);
            Assert.Equal(ModuleFailureReason.None, runtime.Failure);
            Assert.Equal(2, reporter.Reports.Count);
            Assert.All(reporter.Reports, report =>
            {
                Assert.Equal(ModuleFailureReason.None, report.Reason);
                Assert.IsType<InvalidOperationException>(report.Exception);
                Assert.Equal(ModuleOperations.ForEntry("open"), report.Operation);
            });

            await AssertAHealthyModuleInASecondRuntimeStillOpens();
        }

        [Fact]
        public async Task An_entry_command_cancelled_because_Excel_is_closing_is_not_reported()
        {
            var reporter = new RecordingReporter();
            var host = new FakeHost();
            var runtime = Runtime(Self, NameOf<EntryCancelledModule>(), new ProbingPathLoader(), reporter);
            Assert.True(runtime.EnsureReady(() => host));
            host.Closing.Cancel();

            Assert.False(await runtime.RunEntryAsync(Open));

            Assert.Empty(reporter.Reports);
            Assert.Equal(ModuleRuntimeState.Ready, runtime.State);
        }

        [Fact]
        public async Task A_cancellation_the_module_raised_by_itself_is_reported()
        {
            var reporter = new RecordingReporter();
            var runtime = Runtime(Self, NameOf<EntryCancelledModule>(), new ProbingPathLoader(), reporter);
            Assert.True(runtime.EnsureReady(() => new FakeHost()));

            Assert.False(await runtime.RunEntryAsync(Open));

            Report report = Assert.Single(reporter.Reports);
            Assert.IsType<OperationCanceledException>(report.Exception);
        }

        // The two above throw with the host's own token, so these two tell the host's token from the exception's: the
        // runtime reads the host's.
        [Fact]
        public async Task A_cancellation_that_carries_no_token_once_Excel_is_closing_is_not_reported()
        {
            var module = new CallbackModule { DuringEntry = token => throw new OperationCanceledException() };
            var reporter = new RecordingReporter();
            var host = new FakeHost();
            var runtime = Runtime(Self, NameOf<CallbackModule>(), new ScriptedLoader(() => ModuleLoadResult.Loaded(module)), reporter);
            Assert.True(runtime.EnsureReady(() => host));
            host.Closing.Cancel();

            Assert.False(await runtime.RunEntryAsync(Open));

            Assert.Empty(reporter.Reports);
            Assert.Equal(ModuleRuntimeState.Ready, runtime.State);
        }

        [Fact]
        public async Task A_cancellation_on_a_token_of_the_modules_own_while_Excel_is_open_is_reported()
        {
            using var own = new CancellationTokenSource();
            own.Cancel();
            var module = new CallbackModule { DuringEntry = token => throw new OperationCanceledException(own.Token) };
            var reporter = new RecordingReporter();
            var runtime = Runtime(Self, NameOf<CallbackModule>(), new ScriptedLoader(() => ModuleLoadResult.Loaded(module)), reporter);
            Assert.True(runtime.EnsureReady(() => new FakeHost()));

            Assert.False(await runtime.RunEntryAsync(Open));

            Report report = Assert.Single(reporter.Reports);
            Assert.Equal(own.Token, Assert.IsType<OperationCanceledException>(report.Exception).CancellationToken);
            Assert.Equal(ModuleOperations.ForEntry("open"), report.Operation);
        }

        [Fact]
        public async Task Stop_shuts_a_Ready_module_down_once_and_refuses_every_later_call()
        {
            var module = new HealthyModule();
            var loader = new ScriptedLoader(() => ModuleLoadResult.Loaded(module));
            var reporter = new RecordingReporter();
            var runtime = Runtime(Self, NameOf<HealthyModule>(), loader, reporter);
            Assert.True(runtime.EnsureReady(() => new FakeHost()));
            List<ModuleRuntimeState> states = Watch(runtime);

            runtime.Stop("excel-closing");

            Assert.Equal(ModuleRuntimeState.Stopped, runtime.State);
            Assert.Equal(1, module.ShutdownCalls);
            Assert.False(runtime.EnsureReady(() => new FakeHost()));
            Assert.False(await runtime.RunEntryAsync(Open));
            Assert.Empty(module.Entries);

            runtime.Stop("excel-closing");
            Assert.Equal(1, module.ShutdownCalls);
            Assert.Equal(new[] { ModuleRuntimeState.Stopped }, states);
            Assert.Equal(1, loader.Calls);
            Assert.Empty(reporter.Reports);
        }

        [Fact]
        public void The_module_is_given_only_while_it_is_ready()
        {
            var module = new HealthyModule();
            var runtime = Runtime(Self, NameOf<HealthyModule>(), new ScriptedLoader(() => ModuleLoadResult.Loaded(module)), new RecordingReporter());
            Assert.Null(runtime.Module);
            Assert.True(runtime.EnsureReady(() => new FakeHost()));
            Assert.Same(module, runtime.Module);
            runtime.Stop("excel-closing");
            Assert.Null(runtime.Module);

            var failed = Runtime(Self, NameOf<InitializeThrowsModule>(), new CountingLoader(), new RecordingReporter());
            Assert.False(failed.EnsureReady(() => new FakeHost()));
            Assert.Null(failed.Module);
        }

        [Fact]
        public void Stop_before_the_first_press_loads_nothing()
        {
            var loader = new CountingLoader();
            var runtime = Runtime(Self, NameOf<HealthyModule>(), loader, new RecordingReporter());

            runtime.Stop("switched-off");

            Assert.Equal(ModuleRuntimeState.Stopped, runtime.State);
            Assert.False(runtime.EnsureReady(() => new FakeHost()));
            Assert.Equal(0, loader.Calls);
        }

        [Fact]
        public void Stop_after_a_failed_Initialize_shuts_nothing_down()
        {
            var module = new InitializeThrowsModule();
            var runtime = Runtime(Self, NameOf<InitializeThrowsModule>(), new ScriptedLoader(() => ModuleLoadResult.Loaded(module)), new RecordingReporter());
            Assert.False(runtime.EnsureReady(() => new FakeHost()));

            runtime.Stop("excel-closing");

            Assert.Equal(ModuleRuntimeState.Stopped, runtime.State);
            Assert.Equal(0, module.ShutdownCalls);
        }

        [Fact]
        public void A_Shutdown_that_throws_is_reported_and_kept_inside()
        {
            var module = new ShutdownThrowsModule();
            var reporter = new RecordingReporter();
            var runtime = Runtime(Self, NameOf<ShutdownThrowsModule>(), new ScriptedLoader(() => ModuleLoadResult.Loaded(module)), reporter);
            Assert.True(runtime.EnsureReady(() => new FakeHost()));

            runtime.Stop("switched-off");

            Assert.Equal(ModuleRuntimeState.Stopped, runtime.State);
            Assert.Equal(1, module.ShutdownCalls);
            Report report = Assert.Single(reporter.Reports);
            Assert.Equal(ModuleFailureReason.None, report.Reason);
            Assert.Equal("shutdown", report.Exception.Message);
            Assert.Equal(ModuleOperations.ForShutdown("switched-off"), report.Operation);
        }

        // A host that cannot be built fails the initialisation. Its cause can be transient, as an Initialize's can, so
        // the next press tries once more (design 2.4.4).
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void A_host_factory_that_throws_or_gives_no_host_fails_the_initialisation_and_the_next_press_tries_once_more(bool throws)
        {
            var reporter = new RecordingReporter();
            var runtime = Runtime(Self, NameOf<HealthyModule>(), new ProbingPathLoader(), reporter);
            Func<IModuleHost> noHost = throws ? (Func<IModuleHost>)(() => throw new InvalidOperationException("host")) : () => null;

            Assert.False(runtime.EnsureReady(noHost));

            AssertFailed(runtime, ModuleFailureReason.InitializeFailed);
            Report report = Assert.Single(reporter.Reports);
            Assert.Equal(ModuleOperations.Initialize, report.Operation);
            Assert.IsType<InvalidOperationException>(report.Exception);
            Assert.Equal(Reported, runtime.ModuleVersion);   // the identity was read before the host was asked for
            Assert.True(runtime.RetryPending);

            Assert.True(runtime.EnsureReady(() => new FakeHost()));
            Assert.Single(reporter.Reports);
        }

        [Fact]
        public void A_loader_that_throws_or_answers_nothing_fails_the_load()
        {
            var reporter = new RecordingReporter();
            var throwing = Runtime(Self, NameOf<HealthyModule>(), new ThrowingLoader(), reporter);
            var silent = Runtime(Self, NameOf<HealthyModule>(), new SilentLoader(), reporter);

            Assert.False(throwing.EnsureReady(() => new FakeHost()));
            Assert.False(silent.EnsureReady(() => new FakeHost()));

            AssertFailed(throwing, ModuleFailureReason.AssemblyInvalid);
            AssertFailed(silent, ModuleFailureReason.AssemblyInvalid);
            Assert.Equal(2, reporter.Reports.Count);
            Assert.Equal("loader", reporter.Reports[0].Exception.Message);
            Assert.All(reporter.Reports, report => Assert.Equal(ModuleOperations.Load, report.Operation));
        }

        [Fact]
        public void A_state_listener_that_throws_is_reported_and_the_listeners_after_it_still_hear()
        {
            var reporter = new RecordingReporter();
            var runtime = Runtime(Self, NameOf<HealthyModule>(), new ProbingPathLoader(), reporter);
            runtime.StateChanged += (sender, e) => throw new InvalidOperationException("listener");
            List<ModuleRuntimeState> states = Watch(runtime);

            Assert.True(runtime.EnsureReady(() => new FakeHost()));

            Assert.Equal(ModuleRuntimeState.Ready, runtime.State);
            Assert.Equal(new[] { ModuleRuntimeState.Loading, ModuleRuntimeState.Ready }, states);
            Assert.Equal(2, reporter.Reports.Count);   // Loading, then Ready
            Assert.All(reporter.Reports, report =>
            {
                Assert.Equal("listener", report.Exception.Message);
                Assert.Equal(ModuleOperations.StateChanged, report.Operation);
                Assert.Equal(ModuleFailureReason.None, report.Reason);
            });
        }

        [Fact]
        public async Task A_press_while_the_module_is_loading_answers_false_and_loads_nothing_twice()
        {
            var loader = new CountingLoader();
            var runtime = Runtime(Self, NameOf<HealthyModule>(), loader, new RecordingReporter());
            var answers = new List<bool>();
            Task<bool> entryWhileLoading = null;
            runtime.StateChanged += (sender, e) =>
            {
                if (runtime.State != ModuleRuntimeState.Loading) return;
                answers.Add(runtime.EnsureReady(() => new FakeHost()));
                entryWhileLoading = runtime.RunEntryAsync(Open);
            };

            Assert.True(runtime.EnsureReady(() => new FakeHost()));

            Assert.Equal(new[] { false }, answers);
            Assert.False(await entryWhileLoading);
            Assert.Equal(1, loader.Calls);
            Assert.True(await runtime.RunEntryAsync(Open));
        }

        [Fact]
        public void Stop_as_loading_begins_loads_nothing()
        {
            var loader = new CountingLoader();
            var runtime = Runtime(Self, NameOf<HealthyModule>(), loader, new RecordingReporter());
            runtime.StateChanged += (sender, e) =>
            {
                if (runtime.State == ModuleRuntimeState.Loading) runtime.Stop("excel-closing");
            };

            Assert.False(runtime.EnsureReady(() => new FakeHost()));

            Assert.Equal(ModuleRuntimeState.Stopped, runtime.State);
            Assert.Equal(0, loader.Calls);
        }

        [Fact]
        public void Stop_during_Initialize_shuts_the_module_down_and_it_never_becomes_Ready()
        {
            var module = new CallbackModule();
            var reporter = new RecordingReporter();
            var runtime = Runtime(Self, NameOf<CallbackModule>(), new ScriptedLoader(() => ModuleLoadResult.Loaded(module)), reporter);
            module.DuringInitialize = () => runtime.Stop("excel-closing");
            List<ModuleRuntimeState> states = Watch(runtime);

            Assert.False(runtime.EnsureReady(() => new FakeHost()));

            Assert.Equal(new[] { ModuleRuntimeState.Loading, ModuleRuntimeState.Stopped }, states);
            Assert.Equal(1, module.InitializeCalls);
            Assert.Equal(1, module.ShutdownCalls);
            Assert.Empty(reporter.Reports);
        }

        [Fact]
        public void A_Shutdown_that_throws_after_a_Stop_during_Initialize_is_reported_and_kept_inside()
        {
            var module = new CallbackModule();
            var reporter = new RecordingReporter();
            var runtime = Runtime(Self, NameOf<CallbackModule>(), new ScriptedLoader(() => ModuleLoadResult.Loaded(module)), reporter);
            module.DuringInitialize = () => runtime.Stop("excel-closing");
            module.DuringShutdown = () => throw new InvalidOperationException("shutdown");

            Assert.False(runtime.EnsureReady(() => new FakeHost()));

            Assert.Equal(ModuleRuntimeState.Stopped, runtime.State);
            Assert.Equal(1, module.ShutdownCalls);
            Report report = Assert.Single(reporter.Reports);
            Assert.Equal(ModuleOperations.ForShutdown("excel-closing"), report.Operation);
            Assert.Equal(ModuleFailureReason.None, report.Reason);
            Assert.Equal("shutdown", report.Exception.Message);
        }

        [Fact]
        public async Task Stop_from_a_listener_as_the_module_becomes_Ready_shuts_it_down_and_the_press_answers_false()
        {
            var module = new HealthyModule();
            var reporter = new RecordingReporter();
            var runtime = Runtime(Self, NameOf<HealthyModule>(), new ScriptedLoader(() => ModuleLoadResult.Loaded(module)), reporter);
            List<ModuleRuntimeState> states = Watch(runtime);
            runtime.StateChanged += (sender, e) =>
            {
                if (runtime.State == ModuleRuntimeState.Ready) runtime.Stop("excel-closing");
            };

            Assert.False(runtime.EnsureReady(() => new FakeHost()));

            Assert.Equal(new[] { ModuleRuntimeState.Loading, ModuleRuntimeState.Ready, ModuleRuntimeState.Stopped }, states);
            Assert.Equal(1, module.ShutdownCalls);
            Assert.False(await runtime.RunEntryAsync(Open));
            Assert.Empty(module.Entries);
            Assert.Empty(reporter.Reports);
        }

        [Fact]
        public void An_Initialize_that_stops_the_runtime_and_then_throws_leaves_it_Stopped_and_reports_once()
        {
            var module = new CallbackModule();
            var reporter = new RecordingReporter();
            var runtime = Runtime(Self, NameOf<CallbackModule>(), new ScriptedLoader(() => ModuleLoadResult.Loaded(module)), reporter);
            module.DuringInitialize = () =>
            {
                runtime.Stop("excel-closing");
                throw new InvalidOperationException("initialize");
            };

            Assert.False(runtime.EnsureReady(() => new FakeHost()));
            Assert.False(runtime.EnsureReady(() => new FakeHost()));

            Assert.Equal(ModuleRuntimeState.Stopped, runtime.State);
            Assert.Equal(0, module.ShutdownCalls);   // its Initialize never finished
            Report report = Assert.Single(reporter.Reports);
            Assert.Equal(ModuleFailureReason.InitializeFailed, report.Reason);
            Assert.Equal(ModuleOperations.Initialize, report.Operation);
        }

        [Fact]
        public async Task A_reporter_that_throws_is_kept_inside()
        {
            var reporter = new ThrowingReporter();
            var failing = Runtime(Self, NameOf<NotAModuleAtAll>(), new ProbingPathLoader(), reporter);
            var throwingEntry = Runtime(Self, NameOf<EntryThrowsAtOnceModule>(), new ProbingPathLoader(), reporter);

            Assert.False(failing.EnsureReady(() => new FakeHost()));
            Assert.True(throwingEntry.EnsureReady(() => new FakeHost()));
            Assert.False(await throwingEntry.RunEntryAsync(Open));

            AssertFailed(failing, ModuleFailureReason.NotAModule);
            Assert.Equal(ModuleRuntimeState.Ready, throwingEntry.State);
            Assert.Equal(2, reporter.Calls);
        }

        // The other fakes throw InvalidOperationException, so a catch narrowed to that type would pass them all. Here each
        // guarded call throws an exception of either type, and ring 1 holds for both: nothing gets out, and each failure
        // is reported once (design 2.6.1).
        [Theory]
        [InlineData(typeof(InvalidOperationException))]
        [InlineData(typeof(UnforeseenException))]
        public async Task Every_guard_holds_whatever_the_type_of_the_exception(Type exceptionType)
        {
            Func<string, Exception> fault = message => (Exception)Activator.CreateInstance(exceptionType, message);
            var reporter = new RecordingReporter();
            ModuleRuntime RuntimeFor(CallbackModule module)
                => Runtime(Self, NameOf<CallbackModule>(), new ScriptedLoader(() => ModuleLoadResult.Loaded(module)), reporter);

            // The loader, the module's identity, the host factory and Initialize: each fails its press.
            Assert.False(Runtime(Self, NameOf<CallbackModule>(), new ScriptedLoader(() => throw fault("loader")), reporter).EnsureReady(() => new FakeHost()));
            Assert.False(RuntimeFor(new CallbackModule { ReadingIdentity = () => throw fault("identity") }).EnsureReady(() => new FakeHost()));
            Assert.False(RuntimeFor(new CallbackModule()).EnsureReady(() => throw fault("host")));
            Assert.False(RuntimeFor(new CallbackModule { DuringInitialize = () => throw fault("initialize") }).EnsureReady(() => new FakeHost()));

            // An entry command and Shutdown, on a Ready module.
            ModuleRuntime ready = RuntimeFor(new CallbackModule { DuringEntry = token => throw fault("entry"), DuringShutdown = () => throw fault("shutdown") });
            Assert.True(ready.EnsureReady(() => new FakeHost()));
            Assert.False(await ready.RunEntryAsync(Open));
            ready.Stop("excel-closing");

            // A state listener, which hears Loading and then Ready.
            ModuleRuntime heard = RuntimeFor(new CallbackModule());
            heard.StateChanged += (sender, e) => throw fault("listener");
            Assert.True(heard.EnsureReady(() => new FakeHost()));

            Assert.Equal(new[] { "loader", "identity", "host", "initialize", "entry", "shutdown", "listener", "listener" },
                         reporter.Reports.Select(report => report.Exception.Message));
            Assert.All(reporter.Reports, report => Assert.IsType(exceptionType, report.Exception));

            // And a reporter that throws is kept inside too.
            var silenced = Runtime(Self, NameOf<CallbackModule>(),
                                   new ScriptedLoader(() => ModuleLoadResult.Loaded(new CallbackModule { DuringEntry = token => throw fault("entry") })),
                                   new CallbackReporter(() => throw fault("reporter")));
            Assert.True(silenced.EnsureReady(() => new FakeHost()));
            Assert.False(await silenced.RunEntryAsync(Open));
        }

        [Fact]
        public async Task The_runtime_refuses_a_missing_argument()
        {
            var loader = new ProbingPathLoader();
            var reporter = new RecordingReporter();

            Assert.Equal("moduleId", Assert.Throws<ArgumentNullException>(() => new ModuleRuntime(null, Self, "T", loader, reporter)).ParamName);
            Assert.Equal("assemblyName", Assert.Throws<ArgumentNullException>(() => new ModuleRuntime("m", null, "T", loader, reporter)).ParamName);
            Assert.Equal("entryTypeName", Assert.Throws<ArgumentNullException>(() => new ModuleRuntime("m", Self, null, loader, reporter)).ParamName);
            Assert.Equal("loader", Assert.Throws<ArgumentNullException>(() => new ModuleRuntime("m", Self, "T", null, reporter)).ParamName);
            Assert.Equal("reporter", Assert.Throws<ArgumentNullException>(() => new ModuleRuntime("m", Self, "T", loader, null)).ParamName);

            var runtime = Runtime(Self, NameOf<HealthyModule>(), loader, reporter);
            Assert.Equal("hostFactory", Assert.Throws<ArgumentNullException>(() => runtime.EnsureReady(null)).ParamName);
            Assert.Equal("context", (await Assert.ThrowsAsync<ArgumentNullException>(() => runtime.RunEntryAsync(null))).ParamName);
            Assert.Equal("reasonCode", Assert.Throws<ArgumentNullException>(() => runtime.Stop(null)).ParamName);
            Assert.Equal(ModuleRuntimeState.NotLoaded, runtime.State);
        }
    }
}
