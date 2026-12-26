using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.modules;
using mbi.platform.validation;
using Platform.Tests.Editing;
using Xunit;

namespace Platform.Tests.Validation
{
    /// <summary>The validation pipeline (SH-3 s4): debounce, cancel, drop, merge, diff; no clock and no thread.</summary>
    public class ValidatorTests
    {
        private static readonly TimeSpan Debounce = TimeSpan.FromMilliseconds(250);

        private static CellValue N(double v) => CellValue.FromNumber(v);

        private static CellValue T(string v) => CellValue.FromText(v);

        /// <summary>The debounce's waits, run when the test says, and stage 2 started inline.</summary>
        private sealed class Clock : IValidationScheduler
        {
            public readonly List<(TimeSpan Delay, Action Action, Box Handle)> Waits = new List<(TimeSpan, Action, Box)>();
            public int Started;

            /// <summary>When set, stage 2 starts only on <see cref="RunBackground"/>, as on a thread that starts late.</summary>
            public bool Defer;
            public readonly Queue<Action> Late = new Queue<Action>();

            public IDisposable After(TimeSpan delay, Action action)
            {
                var handle = new Box();
                Waits.Add((delay, action, handle));
                return handle;
            }

            public Task<T> Background<T>(Func<Task<T>> work)
            {
                Started++;
                if (!Defer) return work();
                var start = new TaskCompletionSource<bool>();
                Late.Enqueue(() => start.SetResult(true));
                return start.Task.ContinueWith(_ => work(), TaskContinuationOptions.ExecuteSynchronously).Unwrap();
            }

            public void RunBackground()
            {
                while (Late.Count > 0) Late.Dequeue()();
            }

            /// <summary>Runs every wait still live, as the timer would.</summary>
            public void Elapse()
            {
                var due = Waits.Where(w => !w.Handle.Disposed).ToList();
                Waits.Clear();
                foreach (var wait in due) wait.Action();
            }

            public int Live => Waits.Count(w => !w.Handle.Disposed);
        }

        private sealed class Box : IDisposable
        {
            public bool Disposed;

            public void Dispose() => Disposed = true;
        }

        private sealed class Log : IModuleLog
        {
            public readonly List<string> Lines = new List<string>();

            /// <summary>Runs before each line is written, as a slow disk would.</summary>
            public Action Writing;

            public void Info(string message) => Lines.Add("info: " + message);

            public void Warning(string message) => Write("warning: " + message);

            public void Error(string message, Exception exception) => Write("error: " + message + " " + exception.Message);

            private void Write(string line)
            {
                Writing?.Invoke();
                Lines.Add(line);
            }
        }

        /// <summary>The module's checks: each call waits for the test to answer it.</summary>
        private sealed class Checks
        {
            public readonly List<(WorkbookSnapshot Snapshot, CancellationToken Token, TaskCompletionSource<FindingSet> Answer)> Calls =
                new List<(WorkbookSnapshot, CancellationToken, TaskCompletionSource<FindingSet>)>();

            public Task<FindingSet> Validate(WorkbookSnapshot snapshot, CancellationToken token)
            {
                var answer = new TaskCompletionSource<FindingSet>();
                Calls.Add((snapshot, token, answer));
                return answer.Task;
            }

            public void Answer(int call, params Finding[] findings) => Calls[call].Answer.SetResult(new FindingSet(findings, 3, "the module's word"));
        }

        private sealed class Rig : IDisposable
        {
            public readonly InMemoryTableStore Store = new InMemoryTableStore(TextHasher.Instance);
            public readonly EditService Edits;
            public readonly Clock Clock = new Clock();
            public readonly Log Log = new Log();
            public readonly Checks Checks = new Checks();
            public readonly Validator Validator;
            public readonly List<FindingsChanged> Raised = new List<FindingsChanged>();

            public Rig(Func<WorkbookSnapshot, CancellationToken, Task<FindingSet>> stageTwo = null, bool read = true, Func<string, string> sectionOf = null)
            {
                Store.Add("piles", "RebarX_Piles", 1, new[] { "Mark", "Length", "Count", "Active", "Support" },
                    new[] { new[] { T("P1"), N(10), CellValue.Empty, CellValue.Empty, CellValue.Empty }, new[] { T("P2"), T("long"), CellValue.Empty, CellValue.Empty, CellValue.Empty } });
                Edits = new EditService(new[] { Piles.Schema() }, Store, TextHasher.Instance);
                if (read) Edits.Reload();
                Validator = new Validator(Edits, stageTwo ?? Checks.Validate, sectionOf ?? (id => "inputs"), Clock, Log, Debounce);
                Validator.Changed += (s, e) => Raised.Add(e);
            }

            public RowRef Row(string key)
            {
                RowSnapshot row = Edits.Current.Tables["piles"].Rows.Single(r => r.Key == key);
                return new RowRef(row.Key, row.SheetRow);
            }

            public void Dispose() => Validator.Dispose();
        }

        private static Finding Module(string rule, params EntityRef[] subjects)
            => new Finding(rule, Severity.Warning, "module says", null, "checks", subjects, null, null);

        [Fact]
        public void Start_merges_stage_one_and_stage_two_on_the_snapshot_read_and_raises_changed_once()
        {
            using (var rig = new Rig())
            {
                rig.Validator.Start();
                WorkbookSnapshot snapshot = Assert.Single(rig.Checks.Calls).Snapshot;
                Assert.Same(rig.Edits.Current, snapshot);
                Assert.Same(FindingSet.Empty, rig.Validator.Current);

                rig.Checks.Answer(0, Module("RX-01", TableEntities.Row("piles", "P1")));

                FindingsChanged changed = Assert.Single(rig.Raised);
                FindingSet set = rig.Validator.Current;
                Assert.Same(set, changed.Current);
                Assert.Same(FindingSet.Empty, changed.Previous);
                Assert.Equal(new[] { TableRuleIds.WrongType, "RX-01" }, set.Findings.Select(f => f.RuleId));
                Assert.Equal("inputs", set.Findings[0].SectionId);
                Assert.Equal(3, set.PassedCount);
                Assert.Equal(snapshot.Fingerprint, set.InputFingerprint);   // the snapshot's, never the module's word
                Assert.Equal(2, changed.Added.Count);
            }
        }

        [Fact]
        public void Nothing_runs_before_start_or_before_the_tables_were_read()
        {
            using (var rig = new Rig(read: false))
            {
                rig.Validator.Start();
                Assert.Empty(rig.Checks.Calls);
                Assert.Equal(0, rig.Clock.Started);
            }
            using (var rig = new Rig())
            {
                Assert.Empty(rig.Checks.Calls);
                Assert.Equal(0, rig.Clock.Live);
            }
        }

        [Fact]
        public void A_change_waits_the_debounce_then_runs_stage_two_in_the_background()
        {
            using (var rig = new Rig())
            {
                rig.Edits.Submit(new EditBatch("fix").Set("piles", rig.Row("P2"), "Length", N(20)));

                var wait = Assert.Single(rig.Clock.Waits);
                Assert.Equal(Debounce, wait.Delay);
                Assert.Empty(rig.Checks.Calls);

                rig.Clock.Elapse();
                Assert.Equal(1, rig.Clock.Started);
                Assert.Same(rig.Edits.Current, Assert.Single(rig.Checks.Calls).Snapshot);
                rig.Checks.Answer(0);
                Assert.Empty(rig.Validator.Current.Findings);   // the typed value fixed stage 1's finding
            }
        }

        [Fact]
        public void A_newer_change_restarts_the_debounce_so_one_run_follows_both()
        {
            using (var rig = new Rig())
            {
                rig.Edits.Submit(new EditBatch("a").Set("piles", rig.Row("P1"), "Length", N(11)));
                rig.Edits.Submit(new EditBatch("b").Set("piles", rig.Row("P1"), "Length", N(12)));

                Assert.Equal(2, rig.Clock.Waits.Count);
                Assert.Equal(1, rig.Clock.Live);
                rig.Clock.Elapse();
                Assert.Single(rig.Checks.Calls);
            }
        }

        [Fact]
        public void A_newer_change_cancels_the_run_in_progress_and_its_late_result_is_dropped()
        {
            using (var rig = new Rig())
            {
                rig.Validator.Start();
                CancellationToken first = rig.Checks.Calls[0].Token;

                rig.Edits.Submit(new EditBatch("fix").Set("piles", rig.Row("P2"), "Length", N(20)));
                Assert.True(first.IsCancellationRequested);

                rig.Checks.Answer(0, Module("RX-OLD"));
                Assert.Empty(rig.Raised);
                Assert.Same(FindingSet.Empty, rig.Validator.Current);

                rig.Clock.Elapse();
                rig.Checks.Answer(1, Module("RX-NEW"));
                Assert.Equal(new[] { "RX-NEW" }, Assert.Single(rig.Raised).Current.Findings.Select(f => f.RuleId));
            }
        }

        [Fact]
        public void Start_replaces_a_waiting_debounce_and_a_run_in_progress()
        {
            using (var rig = new Rig())
            {
                rig.Validator.Start();
                rig.Edits.Submit(new EditBatch("fix").Set("piles", rig.Row("P2"), "Length", N(20)));
                rig.Validator.Start();

                Assert.Equal(0, rig.Clock.Live);
                Assert.True(rig.Checks.Calls[0].Token.IsCancellationRequested);
                Assert.False(rig.Checks.Calls[1].Token.IsCancellationRequested);
            }
        }

        [Fact]
        public void A_finding_follows_its_row_through_every_change_since_the_set_before()
        {
            using (var rig = new Rig())
            {
                rig.Validator.Start();
                rig.Checks.Answer(0, Module("RX-01", TableEntities.Row("piles", "P1")));
                Finding before = rig.Validator.Current.Findings.Single(f => f.RuleId == "RX-01");

                rig.Edits.Submit(new EditBatch("rename").Set("piles", rig.Row("P1"), "Mark", T("P9")));
                rig.Edits.Submit(new EditBatch("length").Set("piles", rig.Row("P9"), "Length", N(12)));
                rig.Clock.Elapse();
                rig.Checks.Answer(1, Module("RX-01", TableEntities.Row("piles", "P9")));

                KeptFinding kept = Assert.Single(rig.Raised.Last().Kept, k => k.Current.RuleId == "RX-01");
                Assert.Same(before, kept.Previous);
                Assert.Empty(rig.Raised.Last().Removed);
            }
        }

        [Fact]
        public void A_dropped_run_s_changes_are_kept_for_the_next_comparison()
        {
            using (var rig = new Rig())
            {
                rig.Validator.Start();
                rig.Checks.Answer(0, Module("RX-01", TableEntities.Row("piles", "P1")));

                rig.Edits.Submit(new EditBatch("rename").Set("piles", rig.Row("P1"), "Mark", T("P9")));
                rig.Clock.Elapse();                                         // run 1 starts...
                rig.Edits.Submit(new EditBatch("length").Set("piles", rig.Row("P9"), "Length", N(12)));   // ...and is cancelled
                rig.Clock.Elapse();
                rig.Checks.Answer(2, Module("RX-01", TableEntities.Row("piles", "P9")));

                Assert.Contains(rig.Raised.Last().Kept, k => k.Current.RuleId == "RX-01");
            }
        }

        [Fact]
        public void A_comparison_follows_only_the_changes_since_the_set_before()
        {
            using (var rig = new Rig())
            {
                rig.Edits.Submit(new EditBatch("rename").Set("piles", rig.Row("P1"), "Mark", T("P9")));   // P1 becomes P9
                rig.Clock.Elapse();
                rig.Checks.Answer(0, Module("RX-01", TableEntities.Row("piles", "P1")));

                rig.Edits.Submit(new EditBatch("length").Set("piles", rig.Row("P9"), "Length", N(12)));
                rig.Clock.Elapse();
                rig.Checks.Answer(1, Module("RX-01", TableEntities.Row("piles", "P1")));

                // The rename was compared already; followed again, it would move P1 to P9 and call the finding new.
                Assert.Contains(rig.Raised.Last().Kept, k => k.Current.RuleId == "RX-01");
            }
        }

        [Fact]
        public void A_stage_two_finding_with_a_stage_one_key_is_the_same_finding_and_shown_once()
        {
            using (var rig = new Rig())
            {
                rig.Validator.Start();
                Finding again = new Finding(TableRuleIds.WrongType, Severity.Error, "again", null, null,
                    new[] { TableEntities.Row("piles", "P2"), TableEntities.Cell("piles", "P2", "Length") }, null, null);
                rig.Checks.Answer(0, again);

                Finding shown = Assert.Single(rig.Validator.Current.Findings);
                Assert.Same(again, shown);   // the module's copy, which may carry blocks and fixes stage 1 never has
            }
        }

        [Fact]
        public void A_stage_two_finding_with_a_stage_one_key_takes_its_place_and_keeps_its_blocks()
        {
            using (var rig = new Rig())
            {
                rig.Validator.Start();
                Finding blocks = new Finding(TableRuleIds.WrongType, Severity.Error, "again", null, null,
                    new[] { TableEntities.Row("piles", "P2"), TableEntities.Cell("piles", "P2", "Length") }, null, new[] { "draw" });
                Finding later = Module("RX-02", TableEntities.Row("piles", "P1"));
                rig.Checks.Answer(0, later, blocks);

                Assert.Equal(new[] { blocks, later }, rig.Validator.Current.Findings);   // in stage 1's place, stage 2's own after
                Assert.True(rig.Validator.Current.IsBlocked("draw"));
            }
        }

        [Fact]
        public void Stage_two_checks_the_snapshot_stage_one_read_even_when_its_thread_starts_after_a_change()
        {
            using (var rig = new Rig())
            {
                rig.Clock.Defer = true;
                WorkbookSnapshot read = rig.Edits.Current;
                rig.Validator.Start();
                rig.Edits.Submit(new EditBatch("length").Set("piles", rig.Row("P2"), "Length", N(20)));
                Assert.NotSame(read, rig.Edits.Current);

                rig.Clock.RunBackground();
                Assert.Same(read, rig.Checks.Calls[0].Snapshot);
                Assert.True(rig.Checks.Calls[0].Token.IsCancellationRequested);
            }
        }

        [Fact]
        public void Current_holds_the_new_set_when_changed_is_raised()
        {
            using (var rig = new Rig())
            {
                FindingSet seen = null;
                rig.Validator.Changed += (s, e) => seen = rig.Validator.Current;
                rig.Validator.Start();
                rig.Checks.Answer(0);

                Assert.NotNull(seen);
                Assert.Same(Assert.Single(rig.Raised).Current, seen);
            }
        }

        [Fact]
        public void When_the_module_s_checks_fail_stage_one_is_still_shown_and_the_failure_logged()
        {
            using (var rig = new Rig())
            {
                rig.Validator.Start();
                rig.Checks.Calls[0].Answer.SetException(new InvalidOperationException("boom"));

                Assert.Equal(new[] { TableRuleIds.WrongType }, rig.Validator.Current.Findings.Select(f => f.RuleId));
                Assert.Equal(0, rig.Validator.Current.PassedCount);
                Assert.Contains(rig.Log.Lines, line => line.StartsWith("error: ", StringComparison.Ordinal) && line.EndsWith("boom", StringComparison.Ordinal));
            }
        }

        [Fact]
        public void A_check_that_throws_at_once_or_answers_null_or_cancels_itself_still_shows_stage_one()
        {
            using (var rig = new Rig((s, t) => { throw new InvalidOperationException("at once"); }))
            {
                rig.Validator.Start();
                Assert.Single(rig.Validator.Current.Findings);
                Assert.Contains(rig.Log.Lines, line => line.EndsWith("at once", StringComparison.Ordinal));
            }
            using (var rig = new Rig((s, t) => Task.FromResult<FindingSet>(null)))
            {
                rig.Validator.Start();
                Assert.Single(rig.Validator.Current.Findings);
                Assert.Single(rig.Log.Lines, line => line.StartsWith("warning: ", StringComparison.Ordinal));
            }
            using (var rig = new Rig((s, t) => Task.FromCanceled<FindingSet>(new CancellationToken(true))))
            {
                rig.Validator.Start();
                Assert.Single(rig.Validator.Current.Findings);
                Assert.Single(rig.Log.Lines, line => line.StartsWith("warning: ", StringComparison.Ordinal));
            }
        }

        [Fact]
        public void Dispose_cancels_a_waiting_debounce()
        {
            var rig = new Rig();
            rig.Edits.Submit(new EditBatch("fix").Set("piles", rig.Row("P2"), "Length", N(20)));
            rig.Validator.Dispose();

            Assert.Equal(0, rig.Clock.Live);
        }

        [Fact]
        public void A_result_after_dispose_is_dropped_and_no_later_change_is_heard()
        {
            var rig = new Rig();
            rig.Validator.Start();
            rig.Validator.Dispose();

            Assert.True(rig.Checks.Calls[0].Token.IsCancellationRequested);
            rig.Edits.Submit(new EditBatch("more").Set("piles", rig.Row("P2"), "Length", N(21)));
            Assert.Equal(0, rig.Clock.Live);
            rig.Checks.Answer(0);
            rig.Validator.Start();
            Assert.Empty(rig.Raised);
            Assert.Single(rig.Checks.Calls);
            rig.Validator.Dispose();   // twice is fine
        }

        // From here on with no window and no dispatcher: the project itself keeps the order (#1956, task 1).

        [Fact]
        public void A_newer_check_that_ends_first_keeps_its_findings_when_the_older_one_ends_on_another_thread()
        {
            using (var rig = new Rig())
            {
                rig.Validator.Start();
                rig.Edits.Submit(new EditBatch("fix").Set("piles", rig.Row("P2"), "Length", N(20)));
                rig.Clock.Elapse();

                OnAnotherThread(() => rig.Checks.Answer(1, Module("RX-B")));
                OnAnotherThread(() => rig.Checks.Answer(0, Module("RX-A")));

                Assert.Equal(new[] { "RX-B" }, rig.Validator.Current.Findings.Select(f => f.RuleId));
                Assert.Single(rig.Raised);
            }
        }

        [Fact]
        public void A_listener_may_wait_for_another_threads_change()
        {
            using (var rig = new Rig())
            {
                bool ended = false;
                rig.Validator.Changed += (s, e) => ended = Task.Run(() =>
                    rig.Edits.Submit(new EditBatch("fix").Set("piles", rig.Row("P2"), "Length", N(20)))).Wait(TimeSpan.FromSeconds(10));
                rig.Validator.Start();

                OnAnotherThread(() => rig.Checks.Answer(0));

                Assert.True(ended, "The change waited for the listener, and the listener for the change.");
            }
        }

        [Fact]
        public void A_check_that_has_ended_before_it_is_followed_raises_with_the_lock_released()
        {
            using (var rig = new Rig((snapshot, token) => Task.FromResult(FindingSet.Empty)))
            {
                bool ended = false;
                rig.Validator.Changed += (s, e) => ended = Task.Run(() => rig.Validator.Current).Wait(TimeSpan.FromSeconds(10));

                rig.Validator.Start();

                Assert.True(ended, "Changed was raised inside the lock.");
            }
        }

        [Fact]
        public void The_log_is_written_with_the_lock_released()
        {
            using (var rig = new Rig((snapshot, token) => Task.FromResult<FindingSet>(null)))
            {
                bool ended = false;
                rig.Log.Writing = () => ended = Task.Run(() => rig.Validator.Current).Wait(TimeSpan.FromSeconds(10));

                rig.Validator.Start();

                Assert.Single(rig.Log.Lines);
                Assert.True(ended, "The log was written inside the lock.");
            }
        }

        [Fact]
        public async Task Two_results_reach_a_listener_in_the_order_they_were_taken()
        {
            using (var rig = new Rig())
            using (var first = new ManualResetEventSlim())
            using (var second = new ManualResetEventSlim())
            {
                var heard = new List<string>();
                rig.Validator.Changed += (s, e) =>
                {
                    if (heard.Count == 0)
                    {
                        first.Set();
                        Assert.True(second.Wait(TimeSpan.FromSeconds(10)));
                    }
                    heard.Add(e.Current.Findings.Last().RuleId);
                };
                rig.Validator.Start();
                Task slow = Task.Run(() => rig.Checks.Answer(0, Module("RX-1")));
                Assert.True(first.Wait(TimeSpan.FromSeconds(10)));   // the first is being told

                rig.Validator.Start();
                OnAnotherThread(() => rig.Checks.Answer(1, Module("RX-2")));   // taken meanwhile, and left to the thread telling
                second.Set();
                await slow;

                Assert.Equal(new[] { "RX-1", "RX-2" }, heard);
            }
        }

        [Theory]
        [InlineData("a newer change")]
        [InlineData("a start")]
        [InlineData("the end")]
        public void A_debounce_that_ends_too_late_starts_nothing(string overtakenBy)
        {
            using (var rig = new Rig())
            {
                rig.Edits.Submit(new EditBatch("a").Set("piles", rig.Row("P1"), "Length", N(11)));
                Action late = rig.Clock.Waits.Last().Action;   // its timer has fired, and its thread is about to run it
                if (overtakenBy == "a newer change") rig.Edits.Submit(new EditBatch("b").Set("piles", rig.Row("P1"), "Length", N(12)));
                else if (overtakenBy == "a start") rig.Validator.Start();
                else rig.Validator.Dispose();
                int before = rig.Checks.Calls.Count;

                late();

                Assert.Equal(before, rig.Checks.Calls.Count);
            }
        }

        [Fact]
        public async Task A_change_waits_for_a_start_in_progress_and_then_overtakes_it()
        {
            using (var starting = new ManualResetEventSlim())
            using (var go = new ManualResetEventSlim())
            {
                Rig rig = null;
                Task change = null;
                // Stage 1 asks for a section inside the lock: the start is held there while another thread changes the tables.
                rig = new Rig(sectionOf: id =>
                {
                    if (change == null)
                    {
                        change = Task.Run(() => { starting.Set(); rig.Edits.Submit(new EditBatch("fix").Set("piles", rig.Row("P2"), "Length", N(20))); });
                        Assert.True(starting.Wait(TimeSpan.FromSeconds(10)));
                        go.Wait(TimeSpan.FromMilliseconds(300));   // time for a change that does not wait to go first
                    }
                    return "inputs";
                });
                using (rig)
                {
                    rig.Validator.Start();
                    await change;

                    rig.Checks.Answer(0, Module("RX-OLD"));
                    Assert.Empty(rig.Raised);
                    Assert.True(rig.Validator.Pending);
                }
            }
        }

        [Fact]
        public void Pending_is_true_from_a_change_or_a_start_until_its_result_is_taken()
        {
            using (var rig = new Rig())
            {
                Assert.False(rig.Validator.Pending);
                rig.Validator.Start();
                Assert.True(rig.Validator.Pending);
                rig.Checks.Answer(0);
                Assert.False(rig.Validator.Pending);

                rig.Edits.Submit(new EditBatch("a").Set("piles", rig.Row("P1"), "Length", N(11)));
                Assert.True(rig.Validator.Pending);   // it waits
                rig.Clock.Elapse();
                Assert.True(rig.Validator.Pending);   // it runs
                rig.Checks.Answer(1);
                Assert.False(rig.Validator.Pending);
            }
        }

        [Fact]
        public void A_result_that_waits_to_be_told_when_the_project_closes_is_never_told()
        {
            using (var rig = new Rig())
            {
                int told = 0;
                rig.Validator.Changed += (s, e) =>
                {
                    told++;
                    rig.Validator.Start();
                    OnAnotherThread(() => rig.Checks.Answer(1, Module("RX-2")));   // taken while the first is told
                    rig.Validator.Dispose();
                };
                rig.Validator.Start();
                rig.Checks.Answer(0, Module("RX-1"));

                Assert.Equal(1, told);
            }
        }

        [Fact]
        public void A_listener_that_throws_is_logged_and_the_next_result_is_still_told()
        {
            using (var rig = new Rig())
            {
                int told = 0;
                rig.Validator.Changed += (s, e) => { if (told++ == 0) throw new InvalidOperationException("the view broke"); };
                rig.Validator.Start();
                rig.Checks.Answer(0, Module("RX-1"));
                rig.Validator.Start();
                rig.Checks.Answer(1, Module("RX-2"));

                Assert.Equal(2, told);
                Assert.Contains(rig.Log.Lines, line => line.StartsWith("error: ", StringComparison.Ordinal) && line.EndsWith("the view broke", StringComparison.Ordinal));
            }
        }

        private static void OnAnotherThread(Action action) => Assert.True(Task.Run(action).Wait(TimeSpan.FromSeconds(10)));

        [Fact]
        public void Arguments_are_checked()
        {
            var rig = new Rig();
            Func<WorkbookSnapshot, CancellationToken, Task<FindingSet>> two = rig.Checks.Validate;
            Assert.Throws<ArgumentNullException>(() => new Validator(null, two, null, rig.Clock, rig.Log, Debounce));
            Assert.Throws<ArgumentNullException>(() => new Validator(rig.Edits, null, null, rig.Clock, rig.Log, Debounce));
            Assert.Throws<ArgumentNullException>(() => new Validator(rig.Edits, two, null, null, rig.Log, Debounce));
            Assert.Throws<ArgumentNullException>(() => new Validator(rig.Edits, two, null, rig.Clock, null, Debounce));
            Assert.Throws<ArgumentOutOfRangeException>(() => new Validator(rig.Edits, two, null, rig.Clock, rig.Log, TimeSpan.FromTicks(-1)));
            using (var none = new Validator(rig.Edits, two, null, rig.Clock, rig.Log, TimeSpan.Zero))
            {
                none.Start();
                rig.Checks.Answer(0);
                Assert.All(none.Current.Findings, f => Assert.Null(f.SectionId));
            }
            rig.Dispose();
        }
    }
}
