using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.rebarx.ui;
using mbi.window.core;
using Xunit;

namespace RebarX.UI.Tests
{
    /// <summary>
    /// What the Issues tab counts and says (#1438 round 4): the counts in the window's one wording, a count of none left out,
    /// the failure said first, and the wait for tables Excel would not give at the open.
    /// </summary>
    public class IssuesCountTests
    {
        private sealed class Context : mbi.platform.hosting.IShellContext
        {
            public mbi.platform.editing.IWorkbookInfo Workbook => null;
            public mbi.platform.hosting.IShellDispatcher Dispatcher => null;
            public mbi.platform.IDialogs Dialogs => null;
            public mbi.platform.modules.IModuleLog Log => null;
            public void Redraw() { }
            public TableView CreateTable(TableSchema schema) => throw new NotSupportedException();
            public mbi.platform.drawing.DrawingCanvas CreateCanvas(string caption) => throw new NotSupportedException();
            public ChoiceRow CreateChoiceRow(string label) => throw new NotSupportedException();
        }

        private sealed class Findings : IFindingsView
        {
            public FindingSet Current { get; private set; } = FindingSet.Empty;

            public event EventHandler<FindingsChanged> Changed;

            public void Raise(FindingSet next)
            {
                FindingsChanged change = FindingsDiff.Compare(Current, next, null);
                Current = next;
                Changed?.Invoke(this, change);
            }
        }

        // A workbook's tables, every read of which Excel refuses while Refuse holds: busy, or a cell being edited.
        private sealed class Refusing : ITableStore
        {
            private readonly InMemoryTableStore _tables;

            public Refusing(InMemoryTableStore tables)
            {
                _tables = tables;
            }

            public bool Refuse { get; set; } = true;

            public ReadResult Read(TableSchema schema) => Refuse ? ReadResult.Fail(WriteOutcome.Busy, "Excel is busy.") : _tables.Read(schema);

            public WriteResult Write(TableSchema schema, IReadOnlyList<CellWrite> writes) => _tables.Write(schema, writes);

            public WriteResult InsertRows(TableSchema schema, int position, IReadOnlyList<IReadOnlyDictionary<string, CellValue>> rows) =>
                _tables.InsertRows(schema, position, rows);

            public WriteResult DeleteRows(TableSchema schema, IReadOnlyList<RowRef> rows) => _tables.DeleteRows(schema, rows);
        }

        private static RebarXIssuesTab Tab(IFindingsView findings, EditService edits = null, params TableSchema[] notRead) =>
            new RebarXIssuesTab(new Context(), findings, RebarXContent.SectionOf, page => page, tableId => null,
                                entity => TableGoTo.Shown, null, null, edits, () => notRead.Select(s => s.TableId).ToList());

        private static Finding Found(Severity severity, string key) =>
            new Finding("P-05", severity, "P-05 " + severity, null, RebarXContent.PilesPage,
                        new[] { TableEntities.Row(RebarXTables.Piles.TableId, key) }, null, null);

        private static FindingSet Set(bool failed, params Finding[] findings) => new FindingSet(findings, 0, "run", failed);

        [Fact]
        public void The_counts_leave_a_count_of_none_out_and_say_so_where_both_are_none()
        {
            var findings = new Findings();
            using (RebarXIssuesTab tab = Tab(findings))
            {
                findings.Raise(Set(false, Found(Severity.Error, "A-01")));
                Assert.Equal("1 error", tab.Item.Text);

                findings.Raise(Set(false, Found(Severity.Warning, "A-01"), Found(Severity.Warning, "A-02")));
                Assert.Equal("2 warnings", tab.Item.Text);

                // An Info alone: the item says there is no Error or Warning.
                findings.Raise(Set(false, Found(Severity.Info, "A-01")));
                Assert.Equal(RebarXIssuesTab.NoErrorsText, tab.Item.Text);
                // Nothing to fix is good news, as concept v26's status dot says (IS-27; #1438 round 6, the concept check).
                Assert.Equal(StatusTone.Success, tab.Item.Tone);
                findings.Raise(Set(false));
                Assert.Equal((RebarXIssuesTab.NoErrorsText, StatusTone.Success), (tab.Item.Text, tab.Item.Tone));
            }
        }

        [Fact]
        public void With_nothing_found_the_item_names_the_tables_the_checks_did_not_read_and_gives_no_good_sign()
        {
            var findings = new Findings();
            using (RebarXIssuesTab tab = Tab(findings, null, RebarXTables.PileCaps))
            {
                findings.Raise(Set(false));
                Assert.Equal((RebarXContent.PileCapsPage + " not checked", StatusTone.Neutral), (tab.Item.Text, tab.Item.Tone));
                // What was found still counts, and a failed run still says so.
                findings.Raise(Set(false, Found(Severity.Error, "A-01")));
                Assert.Equal(("1 error", StatusTone.Error), (tab.Item.Text, tab.Item.Tone));
                findings.Raise(Set(true));
                Assert.Equal((RebarXIssuesTab.ChecksFailedText, StatusTone.Error), (tab.Item.Text, tab.Item.Tone));
            }
            using (RebarXIssuesTab tab = Tab(findings, null, RebarXTables.PileCaps, RebarXTables.RingZones))
            {
                findings.Raise(Set(false));
                Assert.Equal(("2 tables not checked", StatusTone.Neutral), (tab.Item.Text, tab.Item.Tone));
            }
        }

        [Fact]
        public void While_the_checks_failed_the_item_says_so_whatever_is_listed()
        {
            var findings = new Findings();
            using (RebarXIssuesTab tab = Tab(findings))
            {
                findings.Raise(Set(true, Found(Severity.Error, "A-01")));
                Assert.Equal((RebarXIssuesTab.ChecksFailedText, StatusTone.Error), (tab.Item.Text, tab.Item.Tone));

                findings.Raise(Set(true));
                Assert.Equal((RebarXIssuesTab.ChecksFailedText, StatusTone.Error), (tab.Item.Text, tab.Item.Tone));
            }
        }

        [Fact]
        public void While_Excel_refused_every_read_at_the_open_the_item_says_it_waits_for_the_tables_and_checking_once_read()
        {
            var tables = new InMemoryTableStore(TextHasher.Instance);
            foreach (TableSchema schema in RebarXTables.All)
                tables.Add(schema.TableId, schema.DefaultName, Sheet.HeaderRow, schema.Columns.Select(c => c.Header).ToArray(),
                           new IReadOnlyList<CellValue>[0]);
            var store = new Refusing(tables);
            var edits = new EditService(RebarXTables.All, store, TextHasher.Instance);
            edits.Reload();
            Assert.Equal(0, edits.Current.Version);

            using (RebarXIssuesTab tab = Tab(new Findings(), edits))
            {
                // No check has started: the item says what it waits for, not that it is checking (#1438 round 4).
                Assert.Equal(RebarXIssuesTab.WaitingText, tab.Item.Text);

                // Excel gives the tables at the next change it reports: the checks start, and the item says so.
                store.Refuse = false;
                edits.MarkChanged(ChangeOrigin.Manual);
                edits.ReadChanged();
                Assert.NotEqual(0, edits.Current.Version);
                Assert.Equal(RebarXIssuesTab.CheckingText, tab.Item.Text);
            }
        }

        [Fact]
        public void The_status_words_for_a_wait_end_in_concept_v26_s_ellipsis()
        {
            // Ruling 6 gives the content v26's voice, and v26 writes the ellipsis ("Copy zones from…", v26.html:501), not
            // three dots (#1438 round 8, from the UI lane's read, #1599 -7975100398).
            Assert.Equal("Checking for issues…", RebarXIssuesTab.CheckingText);
            Assert.Equal("Waiting to read the tables…", RebarXIssuesTab.WaitingText);
        }
    }
}
