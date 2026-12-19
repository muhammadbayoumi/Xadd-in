using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.hosting;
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

        private sealed class Ui : IShellDispatcher
        {
            public readonly Queue<Action> Posted = new Queue<Action>();

            public bool IsUiThread => true;

            public void Post(Action action) => Posted.Enqueue(action);

            public void Drain()
            {
                while (Posted.Count > 0) Posted.Dequeue()();
            }
        }

        private sealed class Log : IModuleLog
        {
            public readonly List<string> Lines = new List<string>();

            public void Info(string message) => Lines.Add("info: " + message);

            public void Warning(string message) => Lines.Add("warning: " + message);

            public void Error(string message, Exception exception) => Lines.Add("error: " + message + " " + exception.Message);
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
            public readonly Ui Ui = new Ui();
            public readonly Log Log = new Log();
            public readonly Checks Checks = new Checks();
            public readonly Validator Validator;
            public readonly List<FindingsChanged> Raised = new List<FindingsChanged>();

            public Rig(Func<WorkbookSnapshot, CancellationToken, Task<FindingSet>> stageTwo = null, bool read = true)
            {
                Store.Add("piles", "RebarX_Piles", 1, new[] { "Mark", "Length", "Count", "Active", "Support" },
                    new[] { new[] { T("P1"), N(10), CellValue.Empty, CellValue.Empty, CellValue.Empty }, new[] { T("P2"), T("long"), CellValue.Empty, CellValue.Empty, CellValue.Empty } });
                Edits = new EditService(new[] { Piles.Schema() }, Store, TextHasher.Instance);
                if (read) Edits.Reload();
                Validator = new Validator(Edits, stageTwo ?? Checks.Validate, id => "inputs", Clock, Ui, Log, Debounce);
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
        public void Start_merges_stage_one_and_stage_two_on_the_snapshot_read_and_raises_changed_on_the_ui_thread()
        {
            using (var rig = new Rig())
            {
                rig.Validator.Start();
                WorkbookSnapshot snapshot = Assert.Single(rig.Checks.Calls).Snapshot;
                Assert.Same(rig.Edits.Current, snapshot);
                Assert.Same(FindingSet.Empty, rig.Validator.Current);

                rig.Checks.Answer(0, Module("RX-01", TableEntities.Row("piles", "P1")));
                Assert.Empty(rig.Raised);   // the result waits for the UI thread
                rig.Ui.Drain();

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
        public void A_change_waits_the_debounce_then_runs_stage_two_off_the_ui_thread()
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
                rig.Ui.Drain();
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
                rig.Ui.Drain();
                Assert.Empty(rig.Raised);
                Assert.Same(FindingSet.Empty, rig.Validator.Current);

                rig.Clock.Elapse();
                rig.Checks.Answer(1, Module("RX-NEW"));
                rig.Ui.Drain();
                Assert.Equal(new[] { "RX-NEW" }, Assert.Single(rig.Raised).Current.Findings.Select(f => f.RuleId));
            }
        }

        [Fact]
        public void A_result_posted_before_a_newer_change_is_dropped_when_it_reaches_the_ui_thread()
        {
            using (var rig = new Rig())
            {
                rig.Validator.Start();
                rig.Checks.Answer(0, Module("RX-OLD"));   // posted, not yet run
                rig.Edits.Submit(new EditBatch("fix").Set("piles", rig.Row("P2"), "Length", N(20)));
                rig.Ui.Drain();

                Assert.Empty(rig.Raised);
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
                rig.Ui.Drain();
                Finding before = rig.Validator.Current.Findings.Single(f => f.RuleId == "RX-01");

                rig.Edits.Submit(new EditBatch("rename").Set("piles", rig.Row("P1"), "Mark", T("P9")));
                rig.Edits.Submit(new EditBatch("length").Set("piles", rig.Row("P9"), "Length", N(12)));
                rig.Clock.Elapse();
                rig.Checks.Answer(1, Module("RX-01", TableEntities.Row("piles", "P9")));
                rig.Ui.Drain();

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
                rig.Ui.Drain();

                rig.Edits.Submit(new EditBatch("rename").Set("piles", rig.Row("P1"), "Mark", T("P9")));
                rig.Clock.Elapse();                                         // run 1 starts...
                rig.Edits.Submit(new EditBatch("length").Set("piles", rig.Row("P9"), "Length", N(12)));   // ...and is cancelled
                rig.Clock.Elapse();
                rig.Checks.Answer(2, Module("RX-01", TableEntities.Row("piles", "P9")));
                rig.Ui.Drain();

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
                rig.Ui.Drain();

                rig.Edits.Submit(new EditBatch("length").Set("piles", rig.Row("P9"), "Length", N(12)));
                rig.Clock.Elapse();
                rig.Checks.Answer(1, Module("RX-01", TableEntities.Row("piles", "P1")));
                rig.Ui.Drain();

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
                rig.Ui.Drain();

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
                rig.Ui.Drain();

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
                rig.Ui.Drain();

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
                rig.Ui.Drain();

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
                rig.Ui.Drain();
                Assert.Single(rig.Validator.Current.Findings);
                Assert.Contains(rig.Log.Lines, line => line.EndsWith("at once", StringComparison.Ordinal));
            }
            using (var rig = new Rig((s, t) => Task.FromResult<FindingSet>(null)))
            {
                rig.Validator.Start();
                rig.Ui.Drain();
                Assert.Single(rig.Validator.Current.Findings);
                Assert.Single(rig.Log.Lines, line => line.StartsWith("warning: ", StringComparison.Ordinal));
            }
            using (var rig = new Rig((s, t) => Task.FromCanceled<FindingSet>(new CancellationToken(true))))
            {
                rig.Validator.Start();
                rig.Ui.Drain();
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
            rig.Ui.Drain();
            rig.Validator.Start();
            Assert.Empty(rig.Raised);
            Assert.Single(rig.Checks.Calls);
            rig.Validator.Dispose();   // twice is fine
        }

        [Fact]
        public void Arguments_are_checked()
        {
            var rig = new Rig();
            Func<WorkbookSnapshot, CancellationToken, Task<FindingSet>> two = rig.Checks.Validate;
            Assert.Throws<ArgumentNullException>(() => new Validator(null, two, null, rig.Clock, rig.Ui, rig.Log, Debounce));
            Assert.Throws<ArgumentNullException>(() => new Validator(rig.Edits, null, null, rig.Clock, rig.Ui, rig.Log, Debounce));
            Assert.Throws<ArgumentNullException>(() => new Validator(rig.Edits, two, null, null, rig.Ui, rig.Log, Debounce));
            Assert.Throws<ArgumentNullException>(() => new Validator(rig.Edits, two, null, rig.Clock, null, rig.Log, Debounce));
            Assert.Throws<ArgumentNullException>(() => new Validator(rig.Edits, two, null, rig.Clock, rig.Ui, null, Debounce));
            Assert.Throws<ArgumentOutOfRangeException>(() => new Validator(rig.Edits, two, null, rig.Clock, rig.Ui, rig.Log, TimeSpan.FromTicks(-1)));
            using (var none = new Validator(rig.Edits, two, null, rig.Clock, rig.Ui, rig.Log, TimeSpan.Zero))
            {
                none.Start();
                rig.Checks.Answer(0);
                rig.Ui.Drain();
                Assert.All(none.Current.Findings, f => Assert.Null(f.SectionId));
            }
            rig.Dispose();
        }
    }
}
