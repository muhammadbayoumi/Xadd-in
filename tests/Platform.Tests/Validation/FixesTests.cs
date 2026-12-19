using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.validation;
using Platform.Tests.Editing;
using Xunit;

namespace Platform.Tests.Validation
{
    /// <summary>Applying a fix of each kind (SH-3 s5, #138's done criterion).</summary>
    public class FixesTests
    {
        private static CellValue N(double v) => CellValue.FromNumber(v);

        private static CellValue T(string v) => CellValue.FromText(v);

        private sealed class Actions : IFixActions
        {
            public readonly List<(string Id, IReadOnlyDictionary<string, string> Arguments)> Ran =
                new List<(string, IReadOnlyDictionary<string, string>)>();

            public Exception Throws;

            public void Run(string actionId, IReadOnlyDictionary<string, string> arguments)
            {
                if (Throws != null) throw Throws;
                Ran.Add((actionId, arguments));
            }
        }

        private sealed class Navigation : IFixNavigation
        {
            public readonly List<EntityRef> Went = new List<EntityRef>();

            public void GoTo(EntityRef target) => Went.Add(target);
        }

        private sealed class Rig
        {
            public readonly InMemoryTableStore Store = new InMemoryTableStore(TextHasher.Instance);
            public readonly EditService Edits;
            public readonly Actions Actions = new Actions();
            public readonly Navigation Navigation = new Navigation();
            public readonly Fixes Fixes;
            public readonly List<ModelChange> Changes = new List<ModelChange>();

            public Rig()
            {
                Store.Add("piles", "RebarX_Piles", 1, new[] { "Mark", "Length", "Count", "Active", "Support" },
                    new[] { new[] { T("P1"), N(10), CellValue.Empty, CellValue.Empty, CellValue.Empty },
                            new[] { T("P2"), T("long"), CellValue.Empty, CellValue.Empty, CellValue.Empty } });
                Edits = new EditService(new[] { Piles.Schema() }, Store, TextHasher.Instance);
                Edits.Reload();
                Edits.ModelChanged += (s, e) => Changes.Add(e);
                Fixes = new Fixes(Edits, Actions, Navigation);
            }

            public CellValue Length(string key) => Edits.Current.Tables["piles"].Rows.Single(r => r.Key == key)["Length"];

            public bool Untouched => Changes.Count == 0 && !Edits.CanUndo;
        }

        /// <summary>The module's fix for P2's length: set it to 20, built from the row the snapshot holds.</summary>
        private static FixCommand SetLength(List<WorkbookSnapshot> seen = null, double length = 20)
            => FixCommand.Edit("Set the length to 20", true, snapshot =>
            {
                seen?.Add(snapshot);
                RowSnapshot row = snapshot.Tables["piles"].Rows.Single(r => r.Key == "P2");
                return new EditBatch("Set the length").Set("piles", new RowRef(row.Key, row.SheetRow), "Length", N(length));
            });

        [Fact]
        public void An_edit_fix_builds_on_the_tables_as_last_read_and_is_written_as_one_undo_step()
        {
            var rig = new Rig();
            var seen = new List<WorkbookSnapshot>();
            WorkbookSnapshot current = rig.Edits.Current;

            EditTicket ticket = rig.Fixes.Apply(SetLength(seen));

            Assert.Same(current, Assert.Single(seen));
            Assert.Equal(EditStatus.Written, ticket.Status);
            Assert.Equal(20.0, rig.Length("P2").Number);
            Assert.Equal(ChangeOrigin.Window, Assert.Single(rig.Changes).Origin);
            Assert.Equal("Set the length", rig.Edits.UndoDescription);
            Assert.Equal(EditStatus.Written, rig.Edits.Undo().Status);
            Assert.Equal("long", rig.Length("P2").Text);
            Assert.False(rig.Edits.CanUndo);
            Assert.Empty(rig.Actions.Ran);
            Assert.Empty(rig.Navigation.Went);
        }

        [Fact]
        public void An_edit_fix_builds_on_the_snapshot_current_when_it_is_applied()
        {
            var rig = new Rig();
            WorkbookSnapshot before = rig.Edits.Current;
            rig.Edits.Submit(new EditBatch("other").Set("piles", new RowRef("P1", 2), "Length", N(11)));
            var seen = new List<WorkbookSnapshot>();

            rig.Fixes.Apply(SetLength(seen));

            Assert.NotSame(before, seen[0]);
            Assert.Equal(11.0, seen[0].Tables["piles"].Rows.Single(r => r.Key == "P1")["Length"].Number);
        }

        [Fact]
        public void An_edit_fix_waits_while_Excel_is_busy_like_any_edit()
        {
            var rig = new Rig();
            rig.Store.FailNext(WriteOutcome.Busy, 1);

            EditTicket ticket = rig.Fixes.Apply(SetLength());

            Assert.Equal(EditStatus.Waiting, ticket.Status);
            Assert.Single(rig.Edits.Pending);
            rig.Edits.RetryPending();
            Assert.Equal(20.0, rig.Length("P2").Number);
        }

        [Fact]
        public void An_edit_fix_whose_value_breaks_a_rule_is_refused_with_the_rule_and_writes_nothing()
        {
            var rig = new Rig();
            FixCommand wrong = FixCommand.Edit("Clear the mark", false, snapshot =>
                new EditBatch("Clear").Set("piles", new RowRef("P1", 2), "Mark", CellValue.Empty));

            EditTicket ticket = rig.Fixes.Apply(wrong);

            Assert.Equal(EditStatus.Refused, ticket.Status);
            Assert.Equal(EditRefusal.InvalidValue, ticket.Refusal);
            Assert.True(rig.Untouched);
        }

        [Fact]
        public void An_edit_fix_with_nothing_to_change_gives_no_ticket()
        {
            var rig = new Rig();

            Assert.Null(rig.Fixes.Apply(FixCommand.Edit("Nothing", false, snapshot => null)));
            Assert.True(rig.Untouched);
        }

        [Fact]
        public void An_action_fix_goes_to_the_module_s_action_plumbing_and_edits_nothing_itself()
        {
            var rig = new Rig();
            var arguments = new Dictionary<string, string> { { "from", "P2" } };

            Assert.Null(rig.Fixes.Apply(FixCommand.Action("Renumber the piles", true, "rebarx.renumber", arguments)));

            var ran = Assert.Single(rig.Actions.Ran);
            Assert.Equal("rebarx.renumber", ran.Id);
            Assert.Equal("P2", ran.Arguments["from"]);
            Assert.True(rig.Untouched);
            Assert.Empty(rig.Navigation.Went);
        }

        [Fact]
        public void A_navigate_fix_goes_to_its_target_and_changes_nothing()
        {
            var rig = new Rig();
            EntityRef cell = TableEntities.Cell("piles", "P2", "Length");

            Assert.Null(rig.Fixes.Apply(FixCommand.Navigate("Go to the length", false, cell)));

            Assert.Equal(cell, Assert.Single(rig.Navigation.Went));
            Assert.True(rig.Untouched);
            Assert.Empty(rig.Actions.Ran);
        }

        [Fact]
        public void A_build_that_throws_reaches_the_caller_and_writes_nothing()
        {
            var rig = new Rig();

            Assert.Throws<InvalidOperationException>(() =>
                rig.Fixes.Apply(FixCommand.Edit("Broken", false, snapshot => throw new InvalidOperationException())));
            Assert.True(rig.Untouched);
        }

        [Fact]
        public void An_action_that_throws_reaches_the_caller_and_writes_nothing()
        {
            var rig = new Rig();
            var broken = new InvalidOperationException("the module's action failed");
            rig.Actions.Throws = broken;

            Assert.Same(broken, Assert.Throws<InvalidOperationException>(() =>
                rig.Fixes.Apply(FixCommand.Action("Renumber the piles", false, "rebarx.renumber", null))));
            Assert.True(rig.Untouched);
        }

        [Fact]
        public void A_finding_s_edit_fix_clears_it_on_the_next_validation()
        {
            var rig = new Rig();
            var ui = new Queue<Action>();
            var clock = new ManualScheduler();
            using (var validator = new Validator(rig.Edits, (s, t) => System.Threading.Tasks.Task.FromResult(FindingSet.Empty), null,
                                                 clock, new QueueDispatcher(ui), new NullLog(), TimeSpan.Zero))
            {
                validator.Start();
                while (ui.Count > 0) ui.Dequeue()();
                Assert.Single(validator.Current.Findings, f => f.RuleId == TableRuleIds.WrongType);

                rig.Fixes.Apply(SetLength());
                clock.Elapse();
                while (ui.Count > 0) ui.Dequeue()();

                Assert.DoesNotContain(validator.Current.Findings, f => f.RuleId == TableRuleIds.WrongType);
            }
        }

        [Fact]
        public void Arguments_are_checked()
        {
            var rig = new Rig();
            Assert.Throws<ArgumentNullException>(() => rig.Fixes.Apply(null));
            Assert.Throws<ArgumentNullException>(() => new Fixes(null, rig.Actions, rig.Navigation));
            Assert.Throws<ArgumentNullException>(() => new Fixes(rig.Edits, null, rig.Navigation));
            Assert.Throws<ArgumentNullException>(() => new Fixes(rig.Edits, rig.Actions, null));
        }

        private sealed class ManualScheduler : IValidationScheduler
        {
            private readonly List<Action> _due = new List<Action>();

            public IDisposable After(TimeSpan delay, Action action)
            {
                _due.Add(action);
                return new Cancel(() => _due.Remove(action));
            }

            public System.Threading.Tasks.Task<T> Background<T>(Func<System.Threading.Tasks.Task<T>> work) => work();

            public void Elapse()
            {
                var due = _due.ToList();
                _due.Clear();
                foreach (Action action in due) action();
            }

            private sealed class Cancel : IDisposable
            {
                private readonly Action _cancel;

                public Cancel(Action cancel) => _cancel = cancel;

                public void Dispose() => _cancel();
            }
        }

        private sealed class QueueDispatcher : mbi.platform.hosting.IShellDispatcher
        {
            private readonly Queue<Action> _queue;

            public QueueDispatcher(Queue<Action> queue) => _queue = queue;

            public bool IsUiThread => true;

            public void Post(Action action) => _queue.Enqueue(action);
        }

        private sealed class NullLog : mbi.platform.modules.IModuleLog
        {
            public void Info(string message) { }

            public void Warning(string message) { }

            public void Error(string message, Exception exception) { }
        }
    }
}
