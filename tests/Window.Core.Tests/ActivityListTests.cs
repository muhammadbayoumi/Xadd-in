using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using mbi.window.core;
using Xunit;

namespace Window.Core.Tests
{
    /// <summary>
    /// The runs the window holds, as D5 shows them (#456, part 6 of plan #306): a running run with the
    /// product's words, a short record of each run once it ends, at most
    /// <see cref="ActivityList.KeepEnded"/> of them, each failure reported, and every run asked to stop
    /// when the window closes. A run whose place a part removed is still held, as the gate of #348 asks
    /// (item 5).
    /// </summary>
    public class ActivityListTests
    {
        // Letter case: none. The list has no ids, and holds runs by reference, so no test reads a name
        // in upper or lower case.

        // A run of work that waits on the task the test completes, as a press starts it. The work watches
        // its token by handing it to the watcher, where the test gives one.
        private static ButtonRun Start(TaskCompletionSource<bool> tcs, Action<CancellationToken> watch = null)
        {
            var slot = new ButtonSlot(ButtonScope.PerProduct, "rebarx.write", null,
                new ButtonAction((token, progress) =>
                {
                    if (watch != null)
                        watch(token);
                    return tcs.Task;
                }));
            Assert.True(slot.Press());
            return slot.Running;
        }

        [Fact]
        public void A_held_run_is_running_with_its_words()
        {
            var tcs = new TaskCompletionSource<bool>();
            ButtonRun run = Start(tcs);
            var list = new ActivityList();

            ActivityRun entry = list.Hold("Write", run);

            Assert.Equal("Write", entry.Label);
            Assert.Equal(RunOutcome.Running, entry.Outcome);
            Assert.Same(run, entry.Run);
            Assert.Null(entry.Failure);
            Assert.True(list.IsRunning);
            Assert.Same(entry, Assert.Single(list.Runs));
        }

        [Fact]
        public void A_run_that_ends_is_recorded_done_and_let_go()
        {
            var tcs = new TaskCompletionSource<bool>();
            var list = new ActivityList();
            ActivityRun entry = list.Hold("Write", Start(tcs));

            tcs.SetResult(true);

            Assert.True(list.Refresh());
            Assert.Equal(RunOutcome.Done, entry.Outcome);
            Assert.Null(entry.Run);
            Assert.Null(entry.Failure);
            Assert.False(list.IsRunning);
            Assert.Same(entry, Assert.Single(list.Runs));
            Assert.False(list.Refresh());
        }

        [Fact]
        public void A_failed_run_reports_its_failure()
        {
            var tcs = new TaskCompletionSource<bool>();
            var list = new ActivityList();
            ActivityRun entry = list.Hold("Write", Start(tcs));

            tcs.SetException(new InvalidOperationException("The sheet is locked."));

            Assert.True(list.Refresh());
            Assert.Equal(RunOutcome.Failed, entry.Outcome);
            Assert.Equal("The sheet is locked.", entry.Failure);
            Assert.Null(entry.Run);
            Assert.False(list.IsRunning);
        }

        [Fact]
        public void A_nested_fault_gives_the_inner_exception_s_words()
        {
            var tcs = new TaskCompletionSource<bool>();
            var list = new ActivityList();
            ActivityRun entry = list.Hold("Write", Start(tcs));

            tcs.SetException(new AggregateException(new InvalidOperationException("The sheet is locked.")));

            Assert.True(list.Refresh());
            Assert.Equal(RunOutcome.Failed, entry.Outcome);
            Assert.Equal("The sheet is locked.", entry.Failure);
            Assert.Null(entry.Run);
        }

        [Fact]
        public void A_fault_with_an_empty_aggregate_ends_the_run_with_words()
        {
            var tcs = new TaskCompletionSource<bool>();
            var list = new ActivityList();
            ActivityRun entry = list.Hold("Write", Start(tcs));

            tcs.SetException(new AggregateException());

            Assert.True(list.Refresh());
            Assert.Equal(RunOutcome.Failed, entry.Outcome);
            Assert.Null(entry.Run);
            Assert.False(string.IsNullOrEmpty(entry.Failure));
            Assert.False(list.IsRunning);
        }

        [Fact]
        public void A_cancelled_run_is_recorded_cancelled()
        {
            var tcs = new TaskCompletionSource<bool>();
            var list = new ActivityList();
            ActivityRun entry = list.Hold("Write", Start(tcs));

            tcs.SetCanceled();

            Assert.True(list.Refresh());
            Assert.Equal(RunOutcome.Cancelled, entry.Outcome);
            Assert.Null(entry.Failure);
            Assert.Null(entry.Run);
            Assert.False(list.IsRunning);
        }

        [Fact]
        public void A_run_that_ended_before_it_was_held_is_recorded_at_once()
        {
            var tcs = new TaskCompletionSource<bool>();
            ButtonRun run = Start(tcs);
            tcs.SetResult(true);
            var list = new ActivityList();

            ActivityRun entry = list.Hold("Write", run);

            Assert.Equal(RunOutcome.Done, entry.Outcome);
            Assert.Null(entry.Run);
            Assert.False(list.IsRunning);
            Assert.Same(entry, Assert.Single(list.Runs));
            Assert.False(list.Refresh());
        }

        [Fact]
        public void Holding_one_run_twice_keeps_one_entry()
        {
            var tcs = new TaskCompletionSource<bool>();
            ButtonRun run = Start(tcs);
            var list = new ActivityList();
            ActivityRun entry = list.Hold("Write", run);

            Assert.Same(entry, list.Hold("Write", run));
            Assert.Same(entry, Assert.Single(list.Runs));
        }

        [Fact]
        public void An_ended_run_held_again_adds_a_second_entry()
        {
            var tcs = new TaskCompletionSource<bool>();
            ButtonRun run = Start(tcs);
            var list = new ActivityList();
            ActivityRun first = list.Hold("Write", run);
            tcs.SetResult(true);
            Assert.True(list.Refresh());

            ActivityRun second = list.Hold("Write", run);

            Assert.Equal(2, list.Runs.Count);
            Assert.Same(first, list.Runs[0]);
            Assert.Same(second, list.Runs[1]);
            Assert.NotSame(first, second);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void Hold_refuses_null_or_blank_words_and_a_null_run(string words)
        {
            var list = new ActivityList();
            ButtonRun run = Start(new TaskCompletionSource<bool>());

            Exception error = Assert.Throws(words == null ? typeof(ArgumentNullException) : typeof(ArgumentException),
                () => list.Hold(words, run));

            Assert.Equal("label", ((ArgumentException)error).ParamName);
            // The message ends with the parameter's name, in the words of each runtime.
            if (words != null)
                Assert.StartsWith("A run needs words that are not empty.", error.Message);
            Assert.Equal("run", Assert.Throws<ArgumentNullException>(() => list.Hold("Write", null)).ParamName);
            Assert.Empty(list.Runs);
            Assert.False(list.IsRunning);
        }

        [Fact]
        public void CancelAll_asks_every_running_run_to_stop()
        {
            var first = new TaskCompletionSource<bool>();
            var second = new TaskCompletionSource<bool>();
            CancellationToken firstToken = default(CancellationToken);
            CancellationToken secondToken = default(CancellationToken);
            var list = new ActivityList();
            list.Hold("First", Start(first, token => { firstToken = token; }));
            list.Hold("Second", Start(second, token => { secondToken = token; }));

            list.CancelAll();

            Assert.True(firstToken.IsCancellationRequested);
            Assert.True(secondToken.IsCancellationRequested);
            // It does not read the runs again: the window does, by Refresh.
            Assert.True(list.IsRunning);
        }

        [Fact]
        public void CancelAll_asks_the_rest_when_one_throws()
        {
            var first = new TaskCompletionSource<bool>();
            var second = new TaskCompletionSource<bool>();
            CancellationToken secondToken = default(CancellationToken);
            var list = new ActivityList();
            list.Hold("First", Start(first, token => token.Register(
                () => { throw new InvalidOperationException("The first run's callback failed."); })));
            list.Hold("Second", Start(second, token => { secondToken = token; }));

            AggregateException error = Assert.Throws<AggregateException>(() => list.CancelAll());

            Assert.True(secondToken.IsCancellationRequested);
            Assert.Equal("The first run's callback failed.", Assert.Single(error.Flatten().InnerExceptions).Message);
            Assert.True(list.IsRunning);
        }

        [Fact]
        public void The_list_keeps_at_most_KeepEnded_ended_runs_and_drops_the_oldest()
        {
            var list = new ActivityList();

            // The run that keeps running is held first, so it is the oldest entry of all.
            var runningTcs = new TaskCompletionSource<bool>();
            ActivityRun running = list.Hold("Still running", Start(runningTcs));
            var ended = new List<ActivityRun>();
            for (int i = 0; i < ActivityList.KeepEnded + 2; i++)
            {
                var tcs = new TaskCompletionSource<bool>();
                ended.Add(list.Hold("Run " + i, Start(tcs)));
                tcs.SetResult(true);
            }
            Assert.Equal(ActivityList.KeepEnded + 3, list.Runs.Count);

            Assert.True(list.Refresh());

            IReadOnlyList<ActivityRun> held = list.Runs;
            Assert.Equal(ActivityList.KeepEnded + 1, held.Count);
            Assert.Equal(RunOutcome.Running, running.Outcome);
            Assert.NotNull(running.Run);
            Assert.Equal(ActivityList.KeepEnded, held.Count(entry => entry.Outcome != RunOutcome.Running));
            Assert.Same(running, held[0]);
            Assert.Same(ended[2], held[1]);
            Assert.Same(ended[ActivityList.KeepEnded + 1], held[held.Count - 1]);
            Assert.DoesNotContain(ended[0], held);
            Assert.DoesNotContain(ended[1], held);
        }

        [Fact]
        public void A_run_that_ends_late_is_kept_over_runs_that_ended_before_it()
        {
            var longTcs = new TaskCompletionSource<bool>();
            var list = new ActivityList();
            // The long run is held first, so it is the oldest entry of all.
            ActivityRun longRun = list.Hold("Long", Start(longTcs));
            var ended = new List<ActivityRun>();
            for (int i = 0; i < ActivityList.KeepEnded; i++)
            {
                var tcs = new TaskCompletionSource<bool>();
                ended.Add(list.Hold("Run " + i, Start(tcs)));
                tcs.SetResult(true);
            }
            Assert.True(list.Refresh());
            Assert.Equal(ActivityList.KeepEnded + 1, list.Runs.Count);

            longTcs.SetException(new InvalidOperationException("The sheet is locked."));
            Assert.True(list.Refresh());

            Assert.Contains(longRun, list.Runs);
            Assert.Equal(RunOutcome.Failed, longRun.Outcome);
            Assert.Equal("The sheet is locked.", longRun.Failure);
            Assert.DoesNotContain(ended[0], list.Runs);
            Assert.Equal(ActivityList.KeepEnded, list.Runs.Count);
        }

        [Fact]
        public void Ended_runs_are_dropped_in_the_order_they_ended()
        {
            var first = new TaskCompletionSource<bool>();
            var second = new TaskCompletionSource<bool>();
            var list = new ActivityList();
            ActivityRun firstEntry = list.Hold("A", Start(first));
            ActivityRun secondEntry = list.Hold("B", Start(second));

            // B ends first, though it was held second.
            second.SetResult(true);
            Assert.True(list.Refresh());
            first.SetResult(true);
            Assert.True(list.Refresh());
            for (int i = 0; i < ActivityList.KeepEnded - 1; i++)
            {
                var tcs = new TaskCompletionSource<bool>();
                list.Hold("Run " + i, Start(tcs));
                tcs.SetResult(true);
            }
            Assert.True(list.Refresh());

            Assert.Equal(ActivityList.KeepEnded, list.Runs.Count);
            Assert.Same(firstEntry, list.Runs[0]);
            Assert.DoesNotContain(secondEntry, list.Runs);
        }

        [Fact]
        public void A_run_whose_place_was_cleared_is_still_held_and_reports_its_failure()
        {
            var g4 = new ButtonPart("G4", id => null);
            var tcs = new TaskCompletionSource<bool>();
            ButtonSlot place = g4.AddOwn("rebarx.own", null, new ButtonAction((token, progress) => tcs.Task));
            Assert.True(place.Press());
            var list = new ActivityList();
            ActivityRun entry = list.Hold("Write", place.Running);

            g4.ClearOwn();
            tcs.SetException(new InvalidOperationException("The sheet is locked."));

            Assert.Null(g4["rebarx.own"]);
            Assert.True(list.Refresh());
            Assert.Equal(RunOutcome.Failed, entry.Outcome);
            Assert.Equal("The sheet is locked.", entry.Failure);
            Assert.Same(entry, Assert.Single(list.Runs));
        }

        // Empty.
        [Fact]
        public void An_empty_list_holds_nothing_and_does_nothing()
        {
            var list = new ActivityList();

            Assert.Empty(list.Runs);
            Assert.False(list.IsRunning);
            Assert.False(list.Refresh());

            list.CancelAll();
        }

        // Copy.
        [Fact]
        public void A_runs_list_read_before_a_change_does_not_change_under_its_reader()
        {
            var first = new TaskCompletionSource<bool>();
            var list = new ActivityList();
            ActivityRun firstEntry = list.Hold("First", Start(first));
            IReadOnlyList<ActivityRun> before = list.Runs;

            var second = new TaskCompletionSource<bool>();
            ActivityRun secondEntry = list.Hold("Second", Start(second));
            Assert.Equal("First", Assert.Single(before).Label);
            Assert.Equal(2, list.Runs.Count);

            IReadOnlyList<ActivityRun> both = list.Runs;
            first.SetResult(true);
            second.SetResult(true);
            for (int i = 0; i < ActivityList.KeepEnded; i++)
            {
                var tcs = new TaskCompletionSource<bool>();
                list.Hold("Run " + i, Start(tcs));
                tcs.SetResult(true);
            }
            list.Refresh();
            Assert.Equal(ActivityList.KeepEnded, list.Runs.Count);
            Assert.Equal(2, both.Count);
            Assert.Same(firstEntry, both[0]);
            Assert.Same(secondEntry, both[1]);
            Assert.Equal("First", Assert.Single(before).Label);

            int seen = 0;
            foreach (ActivityRun run in list.Runs)
            {
                seen++;
                list.Hold("During " + seen, Start(new TaskCompletionSource<bool>()));
            }
            Assert.Equal(ActivityList.KeepEnded, seen);
            Assert.Equal(ActivityList.KeepEnded * 2, list.Runs.Count);
        }

        // Copy.
        [Fact]
        public void An_entry_read_earlier_changes_in_place_when_its_run_ends()
        {
            var tcs = new TaskCompletionSource<bool>();
            var list = new ActivityList();
            list.Hold("Write", Start(tcs));
            IReadOnlyList<ActivityRun> before = list.Runs;
            Assert.Equal(RunOutcome.Running, before[0].Outcome);

            tcs.SetResult(true);
            Assert.True(list.Refresh());

            Assert.Single(before);
            Assert.Equal(RunOutcome.Done, before[0].Outcome);
            Assert.Null(before[0].Run);
        }

        // Copy.
        [Fact]
        public void The_runs_list_cannot_be_changed_from_outside()
        {
            var list = new ActivityList();
            list.Hold("Write", Start(new TaskCompletionSource<bool>()));

            Assert.Throws<NotSupportedException>(() => ((IList<ActivityRun>)list.Runs)[0] = null);
        }
    }
}
