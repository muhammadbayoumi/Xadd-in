using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.validation;
using Platform.Tests.Editing;
using Xunit;

namespace Platform.Tests.Hosting
{
    /// <summary>A project's findings as its window reads them (#1956, task 1): on the window's thread, and never out of date.</summary>
    public class WindowFindingsTests
    {
        private sealed class Project : IFindingsView
        {
            public FindingSet Current { get; private set; } = FindingSet.Empty;
            public event EventHandler<FindingsChanged> Changed;
            public bool Followed => Changed != null;

            /// <summary>A run on the tables as they are now ends with this one finding.</summary>
            public void Take(EditService tables, string rule)
            {
                var finding = new Finding(rule, Severity.Warning, "module says", null, "checks", new EntityRef[0], null, null);
                var next = new FindingSet(new[] { finding }, 0, tables.Current.Fingerprint);
                FindingsChanged change = FindingsDiff.Compare(Current, next, new ModelChange[0]);
                Current = next;
                Changed?.Invoke(this, change);
            }
        }

        private sealed class Ui : IShellDispatcher
        {
            public readonly Queue<Action> Posted = new Queue<Action>();
            public bool IsUiThread => true;
            public void Post(Action action) => Posted.Enqueue(action);
            public void Drain() { while (Posted.Count > 0) Posted.Dequeue()(); }
        }

        private readonly InMemoryTableStore _store = new InMemoryTableStore(TextHasher.Instance);
        private readonly EditService _tables;
        private readonly Project _project = new Project();
        private readonly Ui _ui = new Ui();
        private readonly WindowFindings _window;
        private readonly List<FindingsChanged> _told = new List<FindingsChanged>();

        public WindowFindingsTests()
        {
            _store.Add("piles", "RebarX_Piles", 1, new[] { "Mark", "Length", "Count", "Active", "Support" },
                new[] { new[] { CellValue.FromText("P1"), CellValue.FromNumber(10), CellValue.Empty, CellValue.Empty, CellValue.Empty } });
            _tables = new EditService(new[] { Piles.Schema() }, _store, TextHasher.Instance);
            _tables.Reload();
            _window = new WindowFindings(_project, _tables, _ui);
            _window.Changed += (s, e) =>
            {
                Assert.Same(e.Current, _window.Current);   // the set moves with the news of it
                _told.Add(e);
            };
        }

        private void Type(double length)
        {
            RowSnapshot row = _tables.Current.Tables["piles"].Rows.Single();
            _tables.Submit(new EditBatch("length").Set("piles", new RowRef(row.Key, row.SheetRow), "Length", CellValue.FromNumber(length)));
        }

        private string[] Told() => _told.Select(t => t.Current.Findings.Single().RuleId).ToArray();

        [Fact]
        public void A_result_is_told_on_the_windows_thread_and_the_set_does_not_move_before_it()
        {
            _project.Take(_tables, "RX-1");

            Assert.Empty(_told);
            Assert.Same(FindingSet.Empty, _window.Current);

            _ui.Drain();
            Assert.Equal(new[] { "RX-1" }, Told());
            Assert.Same(_project.Current, _window.Current);
        }

        [Fact]
        public void A_result_that_a_newer_change_overtook_is_told_with_the_next_one_and_never_alone()
        {
            _project.Take(_tables, "RX-OLD");   // posted, not yet run
            Type(20);
            _ui.Drain();
            Assert.Empty(_told);
            Assert.Same(FindingSet.Empty, _window.Current);

            _project.Take(_tables, "RX-NEW");
            _ui.Drain();

            Assert.Equal(new[] { "RX-OLD", "RX-NEW" }, Told());
            Assert.Same(FindingSet.Empty, _told[0].Previous);
            Assert.Same(_told[0].Current, _told[1].Previous);   // each difference starts from the set before it
        }

        [Fact]
        public void A_result_on_its_way_when_the_window_closes_is_dropped()
        {
            _project.Take(_tables, "RX-1");
            _window.Dispose();
            _ui.Drain();

            Assert.Empty(_told);
            Assert.False(_project.Followed);
            _window.Dispose();   // twice is fine
        }

        [Fact]
        public void It_starts_from_the_projects_findings()
        {
            _project.Take(_tables, "RX-1");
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
