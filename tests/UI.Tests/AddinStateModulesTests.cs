using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using mbiXaddin.Core;
using mbiXaddin.Core.Modules;
using Xunit;

namespace UI.Tests
{
    /// <summary>
    /// The state's half of M1 part (b1) (design 2.5.6), against the real AddinState.cs: every snapshot carries the map of
    /// module statuses, a write replaces the map under the state's lock, and a write posts once to the UI thread, as
    /// every other write does (Rule 1, UI-thread affinity).
    /// </summary>
    public class AddinStateModulesTests
    {
        private static ModuleStatus Ready => new ModuleStatus(ModuleRuntimeStatus.Ready, null, false, ModuleSwitchState.None, null);

        /// <summary>The service, created where the UI context is <paramref name="ui"/>, as the add-in creates it on Excel's
        /// UI thread. With none, it notifies at once on the writer's thread.</summary>
        private static AddinStateService NewState(SynchronizationContext ui = null)
        {
            SynchronizationContext previous = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(ui);
            try { return new AddinStateService(null); }
            finally { SynchronizationContext.SetSynchronizationContext(previous); }
        }

        /// <summary>A UI context that counts its posts and runs each at once.</summary>
        private sealed class CountingContext : SynchronizationContext
        {
            public int Posts;

            public override void Post(SendOrPostCallback d, object state)
            {
                Interlocked.Increment(ref Posts);
                d(state);
            }

            public override void Send(SendOrPostCallback d, object state)
                => throw new InvalidOperationException("The state posts its notifications; it never sends them.");
        }

        [Fact]
        public void Writers_on_many_threads_lose_no_module_s_status()
        {
            AddinStateService state = NewState();
            const int threads = 8, writes = 500;
            ModuleStatus ready = Ready;

            using (var go = new ManualResetEventSlim(false))
            {
                var writers = new List<Task>();
                for (int t = 0; t < threads; t++)
                {
                    int thread = t;
                    writers.Add(Task.Factory.StartNew(() =>
                    {
                        go.Wait();
                        for (int i = 0; i < writes; i++)
                        {
                            state.SetModuleStatus("m" + thread + "_" + i, ready);
                            if (i % 7 == 0) state.SetIconSyncProgress(i, i); // another field's writer in between
                        }
                    }, TaskCreationOptions.LongRunning));
                }

                go.Set();
                Task.WaitAll(writers.ToArray());
            }

            Assert.Equal(threads * writes, state.Snapshot.Modules.Count);
        }

        [Fact]
        public void A_snapshot_shares_the_map_until_a_module_s_write_replaces_it()
        {
            AddinStateService state = NewState();
            ModuleStatus ready = Ready;
            AddinSnapshot before = state.Snapshot;

            state.SetModuleStatus("stationx", ready);
            AddinSnapshot afterWrite = state.Snapshot;
            state.SetConnectivity(ConnectivityStatus.Online);
            AddinSnapshot afterOther = state.Snapshot;

            Assert.Empty(before.Modules);
            Assert.Same(ready, ModuleStatuses.Of(afterWrite.Modules, "stationx"));
            Assert.Same(afterWrite.Modules, afterOther.Modules);
            Assert.Throws<NotSupportedException>(() => ((IDictionary<string, ModuleStatus>)afterOther.Modules).Remove("stationx"));
        }

        [Fact]
        public void A_module_s_write_posts_once_to_the_UI_thread()
        {
            var ui = new CountingContext();
            AddinStateService state = NewState(ui);
            int heard = 0;
            state.Changed += snapshot => heard++;

            state.SetModuleStatus("stationx", Ready);

            Assert.Equal(1, ui.Posts);
            Assert.Equal(1, heard);
        }

        [Fact]
        public void A_refused_write_leaves_the_state_as_it_was_and_raises_nothing()
        {
            AddinStateService state = NewState();
            int heard = 0;
            state.Changed += snapshot => heard++;
            AddinSnapshot before = state.Snapshot;

            Assert.Throws<ArgumentException>(() => state.SetModuleStatus("", Ready));
            Assert.Throws<ArgumentNullException>(() => state.SetModuleStatus("stationx", null));

            Assert.Same(before, state.Snapshot);
            Assert.Equal(0, heard);

            state.SetModuleStatus("stationx", Ready);
            Assert.Single(state.Snapshot.Modules);
        }
    }
}
