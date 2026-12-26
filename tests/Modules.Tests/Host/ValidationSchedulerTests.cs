using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using mbiXaddin.PlatformBridge;
using Xunit;

namespace Modules.Tests.Host
{
    /// <summary>
    /// The host's validation scheduler (#870 part 1): <c>After</c> runs once, on the thread that asked, after its delay and
    /// never inline, and a throw goes to the fault handler; <c>Background</c> runs off the calling thread, never inline, and
    /// keeps a throw in its task. Each timer test runs on an STA thread of its own with a message loop pumped by
    /// <see cref="Application.DoEvents"/>, bounded by a stopwatch; no test shows a window.
    /// </summary>
    public class ValidationSchedulerTests
    {
        private static readonly TimeSpan Bound = TimeSpan.FromSeconds(5);

        [Fact]
        public void After_RunsOnce_OnTheCallingThread_AfterTheDelay()
        {
            OnSta(() =>
            {
                var faults = new List<Exception>();
                var scheduler = new ValidationScheduler(faults.Add);
                var runs = new List<(int Thread, int Ms)>();
                int caller = Thread.CurrentThread.ManagedThreadId;

                // Measure in Windows ticks. A stopwatch can start partway through the timer's first tick
                // and report less than 190 ms even when 203 ms have elapsed on the timer clock (#1573).
                int start = Environment.TickCount;
                scheduler.After(TimeSpan.FromMilliseconds(200), () =>
                    runs.Add((Thread.CurrentThread.ManagedThreadId, unchecked(Environment.TickCount - start))));
                PumpUntil(() => runs.Count > 0);
                Pump(TimeSpan.FromMilliseconds(100));

                (int thread, int ms) = Assert.Single(runs);
                Assert.Equal(caller, thread);
                Assert.True(ms >= 190, "ran after " + ms + " ms");
                Assert.Empty(faults);
            });
        }

        [Fact]
        public void After_DisposedBefore_NeverRuns()
        {
            OnSta(() =>
            {
                int runs = 0;
                IDisposable pending = new ValidationScheduler(_ => { }).After(TimeSpan.FromMilliseconds(10), () => runs++);

                pending.Dispose();
                Pump(TimeSpan.FromMilliseconds(200));

                Assert.Equal(0, runs);
            });
        }

        [Fact]
        public void After_DisposeTwice_AndAfterRun_DoesNothing()
        {
            OnSta(() =>
            {
                var scheduler = new ValidationScheduler(_ => { });
                int runs = 0;
                IDisposable twice = scheduler.After(TimeSpan.FromMilliseconds(10), () => runs++);
                twice.Dispose();
                twice.Dispose();

                IDisposable ran = scheduler.After(TimeSpan.FromMilliseconds(10), () => runs++);
                PumpUntil(() => runs > 0);
                ran.Dispose();
                ran.Dispose();
                Pump(TimeSpan.FromMilliseconds(100));

                Assert.Equal(1, runs);
            });
        }

        [Fact]
        public void After_ActionThrows_GoesToFault_AndDoesNotThrow()
        {
            OnSta(() =>
            {
                var faults = new List<Exception>();
                var thrown = new FormatException("check failed");

                new ValidationScheduler(faults.Add).After(TimeSpan.FromMilliseconds(10), () => throw thrown);
                PumpUntil(() => faults.Count > 0);
                Pump(TimeSpan.FromMilliseconds(100));

                Assert.Same(thrown, Assert.Single(faults));
            });
        }

        [Fact]
        public void After_ZeroDelay_StillRunsLater_NotInline()
        {
            OnSta(() =>
            {
                int runs = 0;

                new ValidationScheduler(_ => { }).After(TimeSpan.Zero, () => runs++);

                Assert.Equal(0, runs);
                PumpUntil(() => runs > 0);
                Assert.Equal(1, runs);
            });
        }

        [Fact]
        public void After_Arguments()
        {
            var scheduler = new ValidationScheduler(_ => { });

            Assert.Throws<ArgumentNullException>(() => new ValidationScheduler(null));
            Assert.Throws<ArgumentNullException>(() => scheduler.After(TimeSpan.FromMilliseconds(10), null));
            Assert.Throws<ArgumentOutOfRangeException>(() => scheduler.After(TimeSpan.FromMilliseconds(-1), () => { }));
            // Thrown by the call itself, before any task: caught here rather than awaited.
            Assert.IsType<ArgumentNullException>(Record.Exception(() => { scheduler.Background<int>(null); }));
        }

        [Fact]
        public void Background_RunsOffTheCallingThread_AndReturnsTheResult()
        {
            // Called on a thread of its own, which waits here until the work has ended. A pool thread that awaited the work
            // would go back to the pool, which may then run the work on it, and the ids would be equal by chance (#1728).
            OnSta(() =>
            {
                int caller = Thread.CurrentThread.ManagedThreadId;
                int worker = caller;

                Task<int> task = new ValidationScheduler(_ => { }).Background(() =>
                {
                    worker = Thread.CurrentThread.ManagedThreadId;
                    return Task.FromResult(42);
                });

                PumpUntil(() => task.IsCompleted);
                Assert.Equal(42, task.Result);
                Assert.NotEqual(caller, worker);
            });
        }

        [Fact]
        public async Task Background_Throw_IsTheTasksFault()
        {
            var scheduler = new ValidationScheduler(_ => { });
            var before = new FormatException("before the task");
            var within = new FormatException("in the task");

            Task<int> sync = scheduler.Background<int>(() => throw before);
            Task<int> faulted = scheduler.Background(() => Task.FromException<int>(within));

            Assert.Same(before, await Assert.ThrowsAsync<FormatException>(() => Ended(sync)));
            Assert.Same(within, await Assert.ThrowsAsync<FormatException>(() => Ended(faulted)));
            Assert.True(sync.IsFaulted && faulted.IsFaulted);
        }

        [Fact]
        public async Task Background_NotInline()
        {
            using (var go = new ManualResetEventSlim())
            {
                bool done = false;

                Task<int> task = new ValidationScheduler(_ => { }).Background(() =>
                {
                    go.Wait(Bound);
                    done = true;
                    return Task.FromResult(1);
                });

                Assert.False(done);
                go.Set();
                Assert.Equal(1, await Ended(task));
                Assert.True(done);
            }
        }

        // The task, once it has ended within Bound; a task still running then fails the test.
        private static async Task<T> Ended<T>(Task<T> task)
        {
            Assert.Same(task, await Task.WhenAny(task, Task.Delay(Bound)));
            return await task;
        }

        // Runs the test on an STA thread of its own, which a WinForms timer ticks through, and rethrows what it threw. A throw
        // out of a timer tick leaves DoEvents as itself (ThrowException mode), never as WinForms' error dialog, and a stuck
        // test, as a background thread, cannot keep the test host alive.
        private static void OnSta(Action test)
        {
            Exception failure = null;
            var thread = new Thread(() =>
            {
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException, true);
                try
                {
                    test();
                }
                catch (Exception e)
                {
                    failure = e;
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.IsBackground = true;
            thread.Start();
            Assert.True(thread.Join(TimeSpan.FromSeconds(30)), "the STA test did not end");
            if (failure != null) throw new Xunit.Sdk.XunitException("On the STA thread: " + failure);
        }

        // Pumps the thread's messages until the condition holds, at most Bound.
        private static void PumpUntil(Func<bool> condition)
        {
            Stopwatch clock = Stopwatch.StartNew();
            while (!condition())
            {
                Assert.True(clock.Elapsed < Bound, "the condition did not hold within " + Bound);
                Application.DoEvents();
                Thread.Sleep(1);
            }
        }

        // Pumps the thread's messages for a while.
        private static void Pump(TimeSpan time)
        {
            Stopwatch clock = Stopwatch.StartNew();
            while (clock.Elapsed < time)
            {
                Application.DoEvents();
                Thread.Sleep(1);
            }
        }
    }
}
