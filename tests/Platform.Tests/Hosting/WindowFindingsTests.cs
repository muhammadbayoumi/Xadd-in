using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.platform.validation;
using Platform.Tests.Editing;
using Xunit;

namespace Platform.Tests.Hosting
{
    /// <summary>
    /// A project's findings as its window reads them (#1956, task 1): on the window's thread, and never one that a newer
    /// check overtook. The project's checks are the real ones; their time, their end and the window's loop are the test's.
    /// </summary>
    public sealed class WindowFindingsTests : IDisposable
    {
        private sealed class Ui : IShellDispatcher
        {
            public readonly Queue<Action> Posted = new Queue<Action>();
            public bool IsUiThread => true;
            public void Post(Action action) => Posted.Enqueue(action);
            public void Drain() { while (Posted.Count > 0) Posted.Dequeue()(); }
        }

        /// <summary>The debounce ends when the test says; a check starts at once and ends when the test answers it.</summary>
        private sealed class Clock : IValidationScheduler, IDisposable
        {
            private Action _due;
            public IDisposable After(TimeSpan delay, Action action) { _due = action; return this; }
            public Task<T> Background<T>(Func<Task<T>> work) => work();
            public void Dispose() => _due = null;
            public void Elapse() { Action due = _due; _due = null; due(); }
        }

        private sealed class NoLog : IModuleLog
        {
            public void Info(string message) { }
            public void Warning(string message) { }
            public void Error(string message, Exception exception) => throw exception;
        }

        private readonly EditService _tables;
        private readonly Clock _clock = new Clock();
        private readonly Ui _ui = new Ui();
        private readonly List<TaskCompletionSource<FindingSet>> _checks = new List<TaskCompletionSource<FindingSet>>();
        private readonly Validator _project;
        private readonly WindowFindings _window;
        private readonly List<FindingsChanged> _told = new List<FindingsChanged>();

        public WindowFindingsTests()
        {
            var store = new InMemoryTableStore(TextHasher.Instance);
            store.Add("piles", "RebarX_Piles", 1, new[] { "Mark", "Length", "Count", "Active", "Support" },
                new[] { new[] { CellValue.FromText("P1"), CellValue.FromNumber(10), CellValue.Empty, CellValue.Empty, CellValue.Empty } });
            _tables = new EditService(new[] { Piles.Schema() }, store, TextHasher.Instance);
            _tables.Reload();
            _project = new Validator(_tables, (snapshot, token) =>
            {
                var check = new TaskCompletionSource<FindingSet>();
                _checks.Add(check);
                return check.Task;
            }, null, _clock, new NoLog(), TimeSpan.Zero);
            _window = new WindowFindings(_project, _tables, _ui);
            _window.Changed += (s, e) =>
            {
                Assert.Same(e.Current, _window.Current);   // the set moves with the news of it
                _told.Add(e);
            };
        }

        public void Dispose()
        {
            _window.Dispose();
            _project.Dispose();
        }

        /// <summary>The project takes the result of a check: a finding of this rule about P1.</summary>
        private void End(int check, string rule, string about = "P1") => _checks[check].SetResult(new FindingSet(
            new[] { new Finding(rule, Severity.Warning, "module says", null, "checks", new[] { TableEntities.Row("piles", about) }, null, null) }, 0, null));

        private void Set(string header, CellValue value)
        {
            RowSnapshot row = _tables.Current.Tables["piles"].Rows.Single();
            Assert.Equal(EditStatus.Written, _tables.Submit(new EditBatch(header).Set("piles", new RowRef(row.Key, row.SheetRow), header, value)).Status);
        }

        private string[] Told() => _told.Select(t => t.Current.Findings.Single().RuleId).ToArray();

        [Fact]
        public void A_result_is_told_on_the_windows_thread_and_the_set_does_not_move_before_it()
        {
            _project.Start();
            End(0, "RX-1");

            Assert.Empty(_told);
            Assert.Same(FindingSet.Empty, _window.Current);

            _ui.Drain();
            Assert.Equal(new[] { "RX-1" }, Told());
            Assert.Same(_project.Current, _window.Current);
        }

        [Fact]
        public void A_result_that_a_change_overtook_is_never_told_and_the_next_one_starts_from_the_set_last_seen()
        {
            _project.Start();
            End(0, "RX-OLD");   // posted, not yet run
            Set("Length", CellValue.FromNumber(20));
            _ui.Drain();
            Assert.Empty(_told);

            _clock.Elapse();
            _ui.Drain();
            Assert.Empty(_told);   // the newer check runs now

            End(1, "RX-NEW");
            _ui.Drain();
            Assert.Equal(new[] { "RX-NEW" }, Told());
            Assert.Same(FindingSet.Empty, _told[0].Previous);
        }

        [Fact]
        public void A_result_that_a_restart_on_the_same_tables_overtook_is_never_told()
        {
            _project.Start();
            End(0, "RX-OLD");
            _project.Start();   // as the row being typed changes, or Check again is pressed
            _ui.Drain();
            Assert.Empty(_told);

            End(1, "RX-NEW");
            _ui.Drain();
            Assert.Equal(new[] { "RX-NEW" }, Told());
        }

        [Fact]
        public void Two_results_on_their_way_together_are_told_once_as_the_latest()
        {
            _project.Start();
            End(0, "RX-1");
            _project.Start();
            End(1, "RX-2");
            _ui.Drain();

            Assert.Equal(new[] { "RX-2" }, Told());
        }

        [Fact]
        public void A_finding_follows_its_row_to_a_new_key_through_a_result_that_was_never_told()
        {
            _project.Start();
            End(0, "RX-1");
            _ui.Drain();

            Set("Mark", CellValue.FromText("P9"));
            _clock.Elapse();
            End(1, "RX-1", "P9");
            Set("Length", CellValue.FromNumber(20));   // overtakes it
            _ui.Drain();
            _clock.Elapse();
            End(2, "RX-1", "P9");
            _ui.Drain();

            Assert.Equal(2, _told.Count);
            Assert.Empty(_told[1].Added);     // the same finding, on the row's new key
            Assert.Empty(_told[1].Removed);
        }

        [Fact]
        public void A_result_on_its_way_when_the_window_closes_is_dropped()
        {
            _project.Start();
            End(0, "RX-1");
            _window.Dispose();
            _ui.Drain();
            Assert.Empty(_told);

            _project.Start();
            End(1, "RX-2");
            Assert.Empty(_ui.Posted);   // it follows no longer
            _window.Dispose();          // twice is fine
        }

        [Fact]
        public void It_starts_from_the_projects_findings()
        {
            _project.Start();
            End(0, "RX-1");
            using (var second = new WindowFindings(_project, _tables, _ui)) Assert.Same(_project.Current, second.Current);
        }

        [Fact]
        public void Arguments_are_checked()
        {
            Assert.Throws<ArgumentNullException>(() => new WindowFindings(null, _tables, _ui));
            Assert.Throws<ArgumentNullException>(() => new WindowFindings(_project, null, _ui));
            Assert.Throws<ArgumentNullException>(() => new WindowFindings(_project, _tables, null));
        }
    }
}
