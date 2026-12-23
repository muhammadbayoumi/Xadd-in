using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.rebarx.ui.results;
using mbi.window.core;
using Xunit;

namespace RebarX.UI.Tests
{
    // The Issues tab in RebarX's own content (#1438): a row's press goes through the content to its cell, a press that cannot
    // is said on the list, and the count, the status item, Check again and the first read all reach the window.
    public partial class RebarXEditingTests
    {
        // The Issues tab's list as the window shows it: in the form, visible, the pages opening as they are asked for.
        private static FindingsList Issues(Rig rig)
        {
            var list = (FindingsList)rig.Content.CreateTabBody(RebarXIssuesTab.TabId);
            rig.Form.Controls.Add(list);
            rig.Context.OpenPage = page => rig.Open(page);
            return list;
        }

        private static string Broken(Store store, string table, int row, string column)
        {
            string header = RebarXTables.HeaderOf(table, column);
            store.Tables.SetCell(table, Sheet.HeaderRow + row, header, CellValue.FromText("abc"));
            return header;
        }

        private static Finding At(FindingsList list, string table, string key) => list.Shown.First(f =>
            f.Subjects.Count > 0 && TableEntities.TryRead(f.Subjects[0], out string id, out string row, out _) && id == table && row == key);

        private static string KeyOf(Store store, string table, int row) => store.Tables.Read(RebarXTables.Find(table)).Snapshot.Rows[row - 1].Key;

        [Fact]
        public void Issues_ARowsPress_OpensItsPage_AndPutsTheCursorOnItsCell()
        {
            var clock = new FakeScheduler();
            var store = new Store();
            string header = Broken(store, PileTables.Piles, 3, PileTables.CutOff), key = KeyOf(store, PileTables.Piles, 3);
            With(store, rig =>
            {
                rig.Context.RunPosted();
                FindingsList list = Issues(rig);
                TableView[] opened = null;
                rig.Context.OpenPage = page => opened = rig.Open(page);

                Assert.True(list.Choose(At(list, PileTables.Piles, key).Key));

                Assert.Equal(new[] { RebarXContent.PilesPage }, rig.Context.PagesShown);
                DataGridViewCell cell = Grid(Assert.Single(opened)).CurrentCell;
                Assert.Equal((2, header), (cell.RowIndex, cell.OwningColumn.Name));
                Assert.Null(list.Note);
            }, make: WithScheduler(store, clock));
        }

        [Fact]
        public void Issues_AZoneOfAnotherType_ShowsThatTypeInCage_AndGoesToItsRow()
        {
            var clock = new FakeScheduler();
            Store store = TwoTypes();
            string header = Broken(store, PileTables.Longitudinal, 4, PileTables.Bar), key = KeyOf(store, PileTables.Longitudinal, 4);
            With(store, rig =>
            {
                rig.Context.RunPosted();
                Assert.Equal("P1", rig.Content.CageType);
                FindingsList list = Issues(rig);
                TableView[] opened = null;
                rig.Context.OpenPage = page => opened = rig.Open(page);

                Assert.True(list.Choose(At(list, PileTables.Longitudinal, key).Key));

                Assert.Equal("P2", rig.Content.CageType);
                DataGridViewCell cell = Grid(opened[0]).CurrentCell;
                Assert.Equal((1, header), (cell.RowIndex, cell.OwningColumn.Name));
                Assert.Null(list.Note);
            }, make: WithScheduler(store, clock));
        }

        // #1439: a type's "Not drawn" line opens the tab on the first Error that stops that type, not another's.
        [Fact]
        public void Issues_ANotDrawnLine_OpensTheTabOnThatTypesFirstError()
        {
            var clock = new FakeScheduler();
            // Each type's spiral pitch is its bar's size, so its turns run into each other (#1839).
            Dictionary<string, object[][]> typed = TwoTypesRows();
            typed[PileTables.Spiral] = new[] { Sheet.Row("P1", 1, 18000, 12, 12), Sheet.Row("P2", 1, 12000, 10, 10) };
            var store = new Store(typed);
            string p2 = KeyOf(store, PileTables.Spiral, 2);
            With(store, rig =>
            {
                rig.Context.RunPosted();
                Control drawing = rig.Content.CreateTabBody(RebarXDrawingTab.TabId);
                rig.Form.Controls.Add(drawing);
                FindingsList list = Issues(rig);
                LinkLine[] lines = Descendants(drawing).OfType<LinkLine>().OrderBy(l => l.Text).ToArray();
                Assert.Equal(new[] { "Not drawn: P1 (bars run into each other)", "Not drawn: P2 (bars run into each other)" }, lines.Select(l => l.Text));

                Follow(lines[1]);

                Assert.Equal(new[] { RebarXIssuesTab.TabId }, rig.Context.TabsShown);
                Finding at = list.Shown.ElementAt(Descendants(list).OfType<DataGridView>().Single().CurrentCellAddress.Y);
                Assert.True(RebarXFindings.StopsDrawingOf(at, "P2"), at.Title);
                Assert.True(TableEntities.TryRead(at.Subjects[0], out string table, out string key, out _));
                Assert.Equal((PileTables.Spiral, p2), (table, key));
                // Only moved to: nothing opened its page.
                Assert.Empty(rig.Context.PagesShown);
            }, make: WithScheduler(store, clock));
        }

        // A type with no Diameter has no drawings though its finding is a Warning (#1839): its line opens that finding.
        [Fact]
        public void Issues_ANotDrawnLine_OfATypeWithNoDiameter_OpensItsWarning()
        {
            var clock = new FakeScheduler();
            Dictionary<string, object[][]> typed = TwoTypesRows();
            typed[PileTables.Types] = new[] { typed[PileTables.Types][0], Sheet.Row("P2", 0, 75, 12000, 4) };
            typed[PileTables.Rings] = new[] { Sheet.Row("P1", 1, 18000, 0, 2000) };      // another Warning, above P2's or below it
            var store = new Store(typed);
            With(store, rig =>
            {
                rig.Context.RunPosted();
                Control drawing = rig.Content.CreateTabBody(RebarXDrawingTab.TabId);
                rig.Form.Controls.Add(drawing);
                FindingsList list = Issues(rig);

                Follow(Assert.Single(Descendants(drawing).OfType<LinkLine>()));

                Finding at = list.Shown.ElementAt(Descendants(list).OfType<DataGridView>().Single().CurrentCellAddress.Y);
                Assert.Equal((Severity.Warning, "Diameter is 0 mm; it must be more than 0 and at most 10,000 mm."), (at.Severity, at.Title));
            }, make: WithScheduler(store, clock));
        }

        // A type whose cage is not entered yet (#1886): the Drawing tab's line opens what it misses, and Cage says nothing red.
        [Fact]
        public void Issues_ANotDrawnLine_OfATypeWithNoZones_OpensWhatItMisses_AndCageDoesNotMarkIt()
        {
            var clock = new FakeScheduler();
            Dictionary<string, object[][]> typed = TwoTypesRows();
            foreach (string zones in new[] { PileTables.Longitudinal, PileTables.Spiral, PileTables.Rings })
                typed[zones] = typed.TryGetValue(zones, out object[][] rows) ? rows.Where(r => (string)r[0] != "P2").ToArray() : new object[0][];
            var store = new Store(typed);
            With(store, rig =>
            {
                rig.Context.RunPosted();
                Control drawing = rig.Content.CreateTabBody(RebarXDrawingTab.TabId);
                rig.Form.Controls.Add(drawing);
                FindingsList list = Issues(rig);
                LinkLine line = Assert.Single(Descendants(drawing).OfType<LinkLine>());
                Assert.Equal("Not drawn: P2 (cage not entered yet)", line.Text);

                Follow(line);

                Finding at = list.Shown.ElementAt(Descendants(list).OfType<DataGridView>().Single().CurrentCellAddress.Y);
                Assert.Equal((Severity.Info, "P2 has no main bar zones."), (at.Severity, at.Title));

                rig.Open(RebarXContent.CagePage);
                ChoiceRow row = Descendants(rig.Form).OfType<ChoiceRow>().Single();
                Assert.Equal(new[] { ("P1", (string)null), ("P2", (string)null) }, row.Items.Select(i => (i.Text, i.Error)));
                rig.Content.ChooseCageType("P2");
                Assert.DoesNotContain(row.Line, p => p.Words.StartsWith("Not drawn", StringComparison.Ordinal));
            }, make: WithScheduler(store, clock));
        }

        // Before the tab was ever opened there is no list: the line asks for the tab, and nothing throws.
        [Fact]
        public void Issues_ANotDrawnLine_WithNoListYet_OpensTheTab()
        {
            var clock = new FakeScheduler();
            var store = new Store(new Dictionary<string, object[][]> { [PileTables.Spiral] = new[] { Sheet.Row("P1", 1, 18000, 12, 12) } });
            With(store, rig =>
            {
                Control drawing = rig.Content.CreateTabBody(RebarXDrawingTab.TabId);
                rig.Form.Controls.Add(drawing);
                Follow(Assert.Single(Descendants(drawing).OfType<LinkLine>()));
                Assert.Equal(new[] { RebarXIssuesTab.TabId }, rig.Context.TabsShown);
            }, make: WithScheduler(store, clock));
        }

        // The link followed as Enter on it does (LinkLabel.OnLinkClicked, a left button).
        private static void Follow(LinkLine link) =>
            typeof(LinkLabel).GetMethod("OnLinkClicked", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .Invoke(link, new object[] { new LinkLabelLinkClickedEventArgs(link.Links[0]) });

        [Fact]
        public void Issues_ARowDeletedSinceTheRun_IsSaidOnTheList()
        {
            var clock = new FakeScheduler();
            var store = new Store();
            Broken(store, PileTables.Piles, 3, PileTables.CutOff);
            string key = KeyOf(store, PileTables.Piles, 3);
            With(store, rig =>
            {
                rig.Context.RunPosted();
                FindingsList list = Issues(rig);
                Finding finding = At(list, PileTables.Piles, key);
                store.Tables.DeleteRows(RebarXTables.Piles, new[] { new RowRef(key, Sheet.HeaderRow + 3) });
                store.Changed(PileTables.Piles);
                rig.Context.RunPosted();   // the read, and no run yet: the debounce waits

                Assert.True(list.Choose(finding.Key));

                Assert.Equal("Row " + TableReading.DisplayKey(key) + " is no longer in Piles.", list.Note);
            }, make: WithScheduler(store, clock));
        }

        // A good sign beside a table nothing checked would mislead (#1805): one of the piles' seven that is missing or refused is
        // named, and one of the sheet's blocks' three only where Excel refused it, as an older workbook lacks those rightly.
        [Theory]
        [InlineData(PileTables.Rings, false, "Rings not checked")]
        [InlineData(PileTables.Rings, true, "Rings not checked")]
        [InlineData("RebarX_Parties", true, "Parties not checked")]
        [InlineData("RebarX_Parties", false, RebarXIssuesTab.NoErrorsText)]
        [InlineData("RebarX_Revisions", false, RebarXIssuesTab.NoErrorsText)]
        [InlineData("RebarX_References", false, RebarXIssuesTab.NoErrorsText)]
        public void Issues_WithNothingFound_TheStatusItemNamesATableTheChecksRanWithout(string table, bool refused, string words)
        {
            var clock = new FakeScheduler();
            var store = new Store();
            TableSchema schema = RebarXTables.All.Single(s => s.TableId == table || s.DefaultName == table);
            if (refused) store.Counted.Refused.Add(schema.TableId); else store.Tables.Remove(schema.TableId);
            With(store, rig =>
            {
                rig.Context.RunPosted();
                StatusItem item = rig.Content.Content.StatusItems.Single(i => i.Id == RebarXIssuesTab.TabId);
                Assert.Equal((words, words == RebarXIssuesTab.NoErrorsText ? StatusTone.Success : StatusTone.Neutral), (item.Text, item.Tone));
            }, make: WithScheduler(store, clock));
        }

        // #1823: the tab says it too, and where to look; once the table is read, a run that finds nothing says "No issues."
        [Fact]
        public void Issues_WithNothingFound_TheListNamesATableNotChecked_UntilItIsRead()
        {
            var findings = new RaisedFindings();
            var missing = new List<TableSchema> { RebarXTables.RingZones };
            bool cageShowsTypes = false;
            With(new Store(), rig =>
            {
                using (var tab = new RebarXIssuesTab(rig.Context, findings, RebarXContent.SectionOf, page => page == RebarXContent.CagePage ? "Cage" : "Pile caps",
                                                     table => table == PileTables.Rings ? "Rings" : null, entity => TableGoTo.Shown, null, () => cageShowsTypes, null,
                                                     () => missing.Select(s => s.TableId).ToList()))
                {
                    var list = (FindingsList)tab.CreateBody();
                    rig.Form.Controls.Add(list);
                    rig.Form.Show();
                    findings.Raise(new FindingSet(new Finding[0], 0, "one"));
                    Assert.Equal("Rings not checked. The Cage page says why.", list.StateWords);

                    missing.Add(RebarXTables.PileCaps);
                    findings.Raise(new FindingSet(new Finding[0], 0, "two"));
                    Assert.Equal("Not checked: Rings, Pile caps. Each table's page says why.", list.StateWords);

                    // With no pile type, Cage shows Pile types in place of its tables, so it says nothing of Rings.
                    cageShowsTypes = true;
                    findings.Raise(new FindingSet(new Finding[0], 0, "types"));
                    Assert.Equal("Not checked: Rings, Pile caps.", list.StateWords);
                    missing.RemoveAt(1);
                    findings.Raise(new FindingSet(new Finding[0], 0, "types alone"));
                    Assert.Equal("Rings not checked.", list.StateWords);
                    cageShowsTypes = false;

                    // No page shows Parties.
                    missing.Add(RebarXTables.Parties);
                    findings.Raise(new FindingSet(new Finding[0], 0, "parties"));
                    Assert.EndsWith(".", list.StateWords);
                    Assert.DoesNotContain("says why", list.StateWords);

                    missing.Clear();
                    missing.Add(RebarXTables.PileCaps);
                    findings.Raise(new FindingSet(new Finding[0], 0, "three"));
                    Assert.Equal("Pile caps not checked. The Pile caps page says why.", list.StateWords);

                    missing.Clear();
                    findings.Raise(new FindingSet(new Finding[0], 0, "four"));
                    Assert.Equal("No issues.", list.StateWords);
                }
            });
        }

        private sealed class RaisedFindings : IFindingsView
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

        [Fact]
        public void Issues_ACountThatChanges_DrawsTheWindowAgain_AndTheStatusItemOpensTheTab()
        {
            var clock = new FakeScheduler();
            var store = new Store();
            With(store, rig =>
            {
                StatusItem item = Assert.Single(rig.Content.Content.StatusItems, i => i.Id == RebarXIssuesTab.TabId);
                Assert.True(item.Opens);
                Assert.Equal(RebarXIssuesTab.CheckingText, item.Text);
                rig.Context.RunPosted();
                int before = rig.Context.Redraws;
                string words = item.Text;

                Broken(store, PileTables.Piles, 3, PileTables.CutOff);
                store.Changed(PileTables.Piles);
                rig.Context.RunPosted();
                int read = rig.Context.Redraws;
                clock.Elapse();
                rig.Context.RunPosted();

                Assert.NotEqual(words, item.Text);
                Assert.True(rig.Context.Redraws > read, "the new count draws the window again: " + before + ", " + read);
            }, make: WithScheduler(store, clock));
        }

        // A zone row with no key: its Type is blank, or its No. is (#1599's gate). Cage shows P1. The press went to P1's «*» row,
        // where the correction made a new zone of P1.
        [Theory]
        [InlineData(null, 2)]
        [InlineData("P2", null)]
        public void Issues_AZoneWithNoKey_GoesToThatRow_OrSaysItIsNotShown_NeverToTheNewRowLine(string type, int? no)
        {
            Dictionary<string, object[][]> rows = TwoTypesRows();
            rows[PileTables.Longitudinal][3] = Sheet.Row(type, no, 6000, null, 20);
            var clock = new FakeScheduler();
            var store = new Store(rows);
            With(store, rig =>
            {
                rig.Context.RunPosted();
                FindingsList list = Issues(rig);
                TableView[] opened = rig.Open(RebarXContent.CagePage);
                rig.Context.OpenPage = page => { };
                string count = RebarXTables.HeaderOf(PileTables.Longitudinal, PileTables.Count);
                Finding finding = list.Shown.First(f => f.Subjects.Count > 0 && f.Subjects[0].Equals(TableEntities.Cell(PileTables.Longitudinal, "", count)));
                TableEditor grid = Grid(opened[0]);

                Assert.True(list.Choose(finding.Key));

                if (type == null)
                {
                    Assert.Equal("P1", rig.Content.CageType);
                    Assert.StartsWith("The row isn't shown: its type is blank", list.Note);
                    Assert.False(grid.Focused);
                }
                else
                {
                    Assert.Equal("P2", rig.Content.CageType);
                    Assert.Null(list.Note);
                    var row = (TableEditorRow)grid.CurrentCell.OwningRow.Tag;
                    Assert.False(row.IsNew);
                    Assert.Equal((Sheet.HeaderRow + 4, count), (row.SheetRow, grid.CurrentCell.OwningColumn.Name));
                }
            }, make: WithScheduler(store, clock));
        }

        [Fact]
        public void Issues_CheckAgain_RunsRebarXsChecksAgain()
        {
            var clock = new FakeScheduler { Fails = true };
            var store = new Store();
            With(store, rig =>
            {
                rig.Context.RunPosted();
                FindingsList list = Issues(rig);
                Assert.True(list.ShowsChecksFailed);
                Button again = Descendants(list).OfType<Button>().Single(b => b.Text == RebarXIssuesTab.CheckAgainText);
                int started = clock.Started;
                clock.Fails = false;

                Press(again);
                rig.Context.RunPosted();

                Assert.Equal(started + 1, clock.Started);
                Assert.False(rig.Content.Findings.Current.ChecksFailed);
            }, make: WithScheduler(store, clock));
        }

        [Fact]
        public void Issues_TheTablesReadAtLast_ReachTheList()
        {
            var store = new Store();
            var refusing = new RefusingReads(store.Tables);
            With(store, rig =>
            {
                var edits = new EditService(RebarXTables.All, refusing, TextHasher.Instance);
                edits.Reload();
                using (var tab = new RebarXIssuesTab(rig.Context, new NoFindings(), RebarXContent.SectionOf, page => page, tableId => null,
                                                     entity => TableGoTo.Shown, null, null, edits))
                {
                    var list = (FindingsList)tab.CreateBody();
                    rig.Form.Controls.Add(list);
                    rig.Form.Show();
                    Assert.True(list.WaitsForTables);
                    int before = rig.Context.Redraws;

                    refusing.Refuse = false;
                    edits.MarkChanged(ChangeOrigin.Manual);
                    edits.ReadChanged();

                    Assert.False(list.WaitsForTables);
                    Assert.True(list.ShowsSkeleton);
                    Assert.Equal(before + 1, rig.Context.Redraws);
                }
            });
        }

        private sealed class NoFindings : IFindingsView
        {
            public FindingSet Current => FindingSet.Empty;

            public event EventHandler<FindingsChanged> Changed { add { } remove { } }
        }

        // The tables, every read of which Excel refuses while Refuse holds.
        private sealed class RefusingReads : ITableStore
        {
            private readonly ITableStore _tables;

            public RefusingReads(ITableStore tables)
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
    }
}
