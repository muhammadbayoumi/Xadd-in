using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using mbi.platform.modules;
using mbi.platform.validation;
using Xunit;

namespace Platform.Tests.Validation
{
    /// <summary>The host's scheduler (SH-3 s4): a timer whose tick is posted to the UI thread, and the thread pool.</summary>
    public class ValidationSchedulerTests
    {
        private static readonly TimeSpan Bound = TimeSpan.FromSeconds(10);

        /// <summary>A UI thread the test drains by hand.</summary>
        private sealed class Ui : IUiDispatcher
        {
            public readonly BlockingCollection<Action> Posted = new BlockingCollection<Action>();

            public bool IsUiThread => true;

            public void Post(Action action) => Posted.Add(action);

            public Action Next() => Posted.TryTake(out Action action, Bound) ? action : null;
        }

        [Fact]
        public void A_wait_posts_its_action_to_the_ui_thread_once_the_delay_has_passed()
        {
            var ui = new Ui();
            int ran = 0;
            var clock = Stopwatch.StartNew();
            using (new ValidationScheduler(ui).After(TimeSpan.FromMilliseconds(50), () => ran++))
            {
                Action tick = ui.Next();
                Assert.NotNull(tick);
                Assert.True(clock.Elapsed >= TimeSpan.FromMilliseconds(40), clock.Elapsed.ToString());
                Assert.Equal(0, ran);   // posted, not run where the timer fired
                tick();
                Assert.Equal(1, ran);
                Assert.False(ui.Posted.TryTake(out _, TimeSpan.FromMilliseconds(100)));   // once
            }
        }

        [Fact]
        public void A_wait_disposed_before_its_delay_never_posts()
        {
            var ui = new Ui();
            new ValidationScheduler(ui).After(TimeSpan.FromMilliseconds(50), () => { }).Dispose();

            Assert.False(ui.Posted.TryTake(out _, TimeSpan.FromMilliseconds(300)));
        }

        [Fact]
        public void A_wait_disposed_after_its_tick_was_posted_does_not_run_its_action()
        {
            var ui = new Ui();
            int ran = 0;
            IDisposable wait = new ValidationScheduler(ui).After(TimeSpan.Zero, () => ran++);
            Action tick = ui.Next();
            wait.Dispose();
            tick();

            Assert.Equal(0, ran);
        }

        [Fact]
        public async Task Background_work_runs_off_the_calling_thread()
        {
            int caller = Thread.CurrentThread.ManagedThreadId;
            int worker = await new ValidationScheduler(new Ui()).Background(() => Task.FromResult(Thread.CurrentThread.ManagedThreadId));

            Assert.NotEqual(caller, worker);
        }

        [Fact]
        public void Background_work_that_throws_at_once_gives_a_faulted_task()
        {
            Task<int> task = new ValidationScheduler(new Ui()).Background<int>(() => throw new InvalidOperationException("boom"));

            Assert.Equal("boom", Assert.Throws<AggregateException>(() => task.Wait(Bound)).InnerException.Message);
        }

        [Fact]
        public void Arguments_are_checked()
        {
            var scheduler = new ValidationScheduler(new Ui());
            Assert.Throws<ArgumentNullException>(() => new ValidationScheduler(null));
            Assert.Throws<ArgumentNullException>(() => scheduler.After(TimeSpan.Zero, null));
            Assert.Throws<ArgumentOutOfRangeException>(() => scheduler.After(TimeSpan.FromTicks(-1), () => { }));
            Assert.IsType<ArgumentNullException>(Record.Exception(() => (object)scheduler.Background<int>(null)));
        }
    }
}
