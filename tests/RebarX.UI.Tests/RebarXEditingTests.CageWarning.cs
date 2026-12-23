using System.Linq;
using System.Windows.Forms;
using mbi.platform.editing;
using mbi.platform.window;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.window.core;
using Xunit;

namespace RebarX.UI.Tests
{
    // Where Pile types holds no type to choose, Cage draws no row of pile types (#1299 part c; ruling 6, #1644 -7973764542,
    // which gives a table never read and an empty list to the shell's shared components; the coordinator's «build A» for
    // 1299c). Where Pile types was not read, Cage's page says why in a Warning, in the words Pile types' own page says it with
    // under its headers (RebarXContent.Unread). Where it was read and holds no type, Cage's body is the Pile types table, whose
    // empty state says so and adds the first (#1299 part b): no banner repeats it. The Warning goes once Pile types is read,
    // and the window's × closes it until then. Beside the undo notice, the two keep the order they were first shown in, as
    // PageArea draws a page's banners, across a Recognize too.
    public partial class RebarXEditingTests
    {
        // The Warning's id, as the window knows a banner by it (PageArea.CloseBanner).
        private const string TypesUnreadId = "rebarx.pile-types-unread";

        [Fact]
        public void Cage_PileTypesNotInTheWorkbook_DrawsNoRow_AndItsPageSaysWhyInAWarning()
        {
            var store = TwoTypes();
            store.Tables.Remove(PileTables.Types);
            With(store, rig =>
            {
                TableView[] views = rig.Open(RebarXContent.CagePage);

                Assert.Empty(Descendants(rig.Form).OfType<ChoiceRow>());
                Assert.Null(rig.Content.TypeRow);
                PageBanner warning = Assert.Single(CagePage(rig).Banners);
                Assert.Equal(TypesUnreadId, warning.Id);
                Assert.Equal(BannerKind.Warning, warning.Kind);
                Assert.Equal("The table " + RebarXTables.PileTypes.DefaultName + " is not in this workbook.", warning.Text);
                Assert.Empty(warning.Actions);
                // Cage's body is its three zone tables, as before #1299.
                Assert.Equal(new[] { PileTables.Longitudinal, PileTables.Spiral, PileTables.Rings }, views.Select(v => Grid(v).Schema.TableId));

                // Pile types' own page says it under its headers, as before, and no other page has a banner.
                TableView types = Assert.Single(rig.Open(RebarXContent.PileTypesPage));
                Assert.True(types.ShowsEmpty);
                Assert.Contains(warning.Text, Descendants(types).OfType<Label>().Select(l => l.Text));
                Assert.All(new[] { RebarXContent.PileTypesPage, RebarXContent.PilesPage, RebarXContent.PileCapsPage,
                                   RebarXContent.SchedulePage, RebarXContent.SettingsPage },
                           page => Assert.Empty(rig.Content.Content.Page(page).Banners));
            });
        }

        [Fact]
        public void Cage_PileTypesRefused_SaysSoInTheWarning_AndRecognizeAgainBringsTheRowBack()
        {
            // Excel refuses the table while a cell in it is being edited; Recognize again, in the page's ⋯ More, reads it again
            // (#992).
            var store = TwoTypes();
            store.Counted.Refused.Add(PileTables.Types);
            With(store, rig =>
            {
                rig.Open(RebarXContent.CagePage);
                Assert.Empty(Descendants(rig.Form).OfType<ChoiceRow>());
                PageBanner warning = Assert.Single(CagePage(rig).Banners);
                Assert.Equal(TypesUnreadId, warning.Id);
                Assert.Equal(BannerKind.Warning, warning.Kind);
                Assert.Equal("The table " + RebarXTables.PileTypes.DefaultName + " could not be read (Busy).", warning.Text);

                store.Counted.Refused.Clear();
                Press(RecognizeAgain(rig, RebarXContent.CagePage));
                rig.Context.RunPosted();
                Application.DoEvents();

                Assert.Empty(CagePage(rig).Banners);
                ChoiceRow row = Assert.Single(Descendants(rig.Form).OfType<ChoiceRow>());
                Assert.Same(rig.Content.TypeRow, row);
                Assert.Equal(new[] { "P1", "P2" }, row.Items.Select(i => i.Text));
                Assert.Equal("P1", row.Chosen);
            });
        }

        [Fact]
        public void Cage_PileTypesComesBack_TheWarningGoes_AndTheRowShowsItsTypes()
        {
            // The table is added again, and the store signals it: Cage's body is made again with its row (RefillCageSoon), and
            // the Warning goes with no Recognize.
            var store = TwoTypes();
            store.Tables.Remove(PileTables.Types);
            With(store, rig =>
            {
                TableView[] views = rig.Open(RebarXContent.CagePage);
                Assert.Single(CagePage(rig).Banners);

                store.Put(PileTables.Types, TwoTypesRows()[PileTables.Types]);
                store.Changed(PileTables.Types);
                rig.Context.RunPosted();
                Application.DoEvents();

                Assert.Empty(CagePage(rig).Banners);
                Assert.All(views, view => Assert.True(view.IsDisposed));
                ChoiceRow row = Assert.Single(Descendants(rig.Form).OfType<ChoiceRow>());
                Assert.Equal(new[] { "P1", "P2" }, row.Items.Select(i => i.Text));
                Assert.Equal("P1", row.Chosen);
                Assert.Equal("P1", row.Line[0].Words);
                TableView[] now = Descendants(rig.Form).OfType<TableView>().ToArray();
                Assert.Equal(new[] { "P1|1", "P1|2" }, Shown(now[0]));
            });
        }

        [Fact]
        public void Cage_PileTypesGoes_TheRowIsHiddenUntilCageIsMadeAgain_AndTheWarningSaysWhy()
        {
            // Pile types goes from the workbook while Cage shows P1's zones. The change is read in one turn of the message loop,
            // and Cage's body is made again in the next (RefillCageSoon): between the two the row holds no type to choose, and
            // is hidden, never drawn empty, and no press on a type gone reaches it. The form is shown, as a control of a form
            // never shown reads as hidden whatever it is.
            var store = TwoTypes();
            With(store, rig =>
            {
                rig.Open(RebarXContent.CagePage);
                rig.Form.Show();
                ChoiceRow row = Assert.Single(Descendants(rig.Form).OfType<ChoiceRow>());
                Assert.True(row.Visible);
                Assert.Empty(CagePage(rig).Banners);

                store.Tables.Remove(PileTables.Types);
                store.Changed(PileTables.Types);
                rig.Context.RunOnePosted();

                Assert.False(row.IsDisposed);
                Assert.False(row.Visible);
                Assert.Equal(1, rig.Context.Posted);
                PageBanner warning = Assert.Single(CagePage(rig).Banners);
                Assert.Equal(TypesUnreadId, warning.Id);
                Assert.Equal("The table " + RebarXTables.PileTypes.DefaultName + " is not in this workbook.", warning.Text);

                rig.Context.RunPosted();
                Application.DoEvents();

                Assert.True(row.IsDisposed);
                Assert.Empty(Descendants(rig.Form).OfType<ChoiceRow>());
                Assert.Null(rig.Content.TypeRow);
                Assert.Single(CagePage(rig).Banners, b => b.Id == TypesUnreadId);
            });
        }

        /// <summary>
        /// #1831: a table deleted in Excel while its page is open takes its rows off the page, which says so in the words of
        /// the open; the table back, its rows are there again. No Recognize in either.
        /// </summary>
        [Theory]
        [InlineData(PileTables.Types, RebarXContent.PileTypesPage)]
        [InlineData(PileTables.Longitudinal, RebarXContent.CagePage)]
        [InlineData(PileTables.Spiral, RebarXContent.CagePage)]
        [InlineData(PileTables.Rings, RebarXContent.CagePage)]
        [InlineData(PileTables.Piles, RebarXContent.PilesPage)]
        [InlineData(PileTables.Caps, RebarXContent.PileCapsPage)]
        [InlineData(PileTables.Settings, RebarXContent.SettingsPage)]
        public void A_table_that_goes_while_its_page_is_open_takes_its_rows_off_it_and_the_page_says_so(string tableId, string page)
        {
            var store = TwoTypes();
            With(store, rig =>
            {
                rig.Open(page);
                TableView View() => Assert.Single(Descendants(rig.Form).OfType<TableView>(), v => Grid(v).Schema.TableId == tableId);
                void Read()
                {
                    store.Changed(tableId);
                    rig.Context.RunPosted();
                    rig.Context.RunPosted();
                    Application.DoEvents();
                }
                string gone = "The table " + RebarXTables.Find(tableId).DefaultName + " is not in this workbook.";
                int rows = Grid(View()).EditorRows.Count(r => !r.IsNew);
                Assert.True(rows > 0);

                store.Tables.Remove(tableId);
                Read();

                Assert.True(View().ShowsEmpty);
                Assert.Contains(gone, Descendants(View()).OfType<Label>().Select(l => l.Text));
                Assert.Equal(0, Grid(View()).EditorRows.Count(r => !r.IsNew));

                object[][] typed;
                store.Put(tableId, TwoTypesRows().TryGetValue(tableId, out typed) ? typed : Example.Rows()[tableId]);
                Read();

                Assert.False(View().ShowsEmpty);
                Assert.Equal(rows, Grid(View()).EditorRows.Count(r => !r.IsNew));
            });
        }

        /// <summary>
        /// #1831: where one of Cage's three tables goes, the other two stay as they are, with a value being typed in one, and
        /// the page keeps its order: the tables, the Tab order, and the legend line and the pile type row above them. A table
        /// that is back takes data again.
        /// </summary>
        [Fact]
        public void Cage_OneTableGoes_TheOthersKeepWhatIsBeingTyped_AndTheOneBackTakesData()
        {
            var store = TwoTypes();
            With(store, rig =>
            {
                TableView[] before = rig.Open(RebarXContent.CagePage);
                TableView[] Now() => Descendants(rig.Form).OfType<TableView>().OrderBy(v => v.Top).ToArray();
                string[] Ids() => Now().Select(v => Grid(v).Schema.TableId).ToArray();
                Control body = rig.Form.Controls.Cast<Control>().Single();
                string[] Parts() => body.Controls.Cast<Control>().Select(c => c.GetType().Name).ToArray();
                void Read()
                {
                    store.Changed(PileTables.Longitudinal);
                    rig.Context.RunPosted();
                    rig.Context.RunPosted();
                    Application.DoEvents();
                }
                TableView Longitudinal() => Now().Single(v => Grid(v).Schema.TableId == PileTables.Longitudinal);
                bool HasAdd() => Descendants(Longitudinal()).OfType<Button>().Any(b => b.Name == "table.add");
                Assert.True(HasAdd());
                string heading = Longitudinal().Caption;
                Assert.False(string.IsNullOrEmpty(heading));
                string[] ids = Ids();
                string[] parts = Parts();
                int[] tabs = Now().Select(v => v.TabIndex).ToArray();
                TableView rings = before.Single(v => Grid(v).Schema.TableId == PileTables.Rings);
                TableEditor grid = Grid(rings);
                grid.CurrentCell = grid.Rows[0].Cells.Cast<DataGridViewCell>().First(c => c.Visible && !c.ReadOnly && c is DataGridViewTextBoxCell);
                Assert.True(grid.BeginEdit(false));
                grid.EditingControl.Text = "77";

                store.Tables.Remove(PileTables.Longitudinal);
                Read();

                Assert.Equal(ids, Ids());
                Assert.Equal(tabs, Now().Select(v => v.TabIndex));
                Assert.Equal(parts, Parts());
                Assert.False(rings.IsDisposed);
                Assert.True(grid.IsCurrentCellInEditMode);
                Assert.Equal("77", grid.EditingControl.Text);
                Assert.True(Longitudinal().ShowsEmpty);
                Assert.False(HasAdd());
                Assert.Equal(heading, Longitudinal().Caption);

                store.Put(PileTables.Longitudinal, TwoTypesRows()[PileTables.Longitudinal]);
                Read();

                Assert.Equal(ids, Ids());
                Assert.Equal(parts, Parts());
                Assert.False(Longitudinal().ShowsEmpty);
                Assert.True(HasAdd());
                Assert.Equal(heading, Longitudinal().Caption);
                Assert.True(grid.IsCurrentCellInEditMode);
                Type(Grid(Longitudinal()), 0, LengthHeader, "9123");
                Assert.Contains(store.Tables.Read(RebarXTables.LongitudinalZones).Snapshot.Rows, r => r[LengthHeader].Number == 9123);
            });
        }

        [Fact]
        public void Cage_LastTypeGoes_TheRowIsHiddenUntilCageShowsPileTypes_AndNoBannerRepeatsItsEmptyState()
        {
            var store = TwoTypes();
            With(store, rig =>
            {
                rig.Open(RebarXContent.CagePage);
                rig.Form.Show();
                ChoiceRow row = Assert.Single(Descendants(rig.Form).OfType<ChoiceRow>());

                store.Tables.DeleteRows(RebarXTables.PileTypes, new[] { new RowRef("P1", Sheet.HeaderRow + 1), new RowRef("P2", Sheet.HeaderRow + 2) });
                store.Changed(PileTables.Types);
                rig.Context.RunOnePosted();

                Assert.False(row.IsDisposed);
                Assert.False(row.Visible);
                Assert.Empty(CagePage(rig).Banners);

                rig.Context.RunPosted();
                Application.DoEvents();

                Assert.True(row.IsDisposed);
                Assert.Empty(Descendants(rig.Form).OfType<ChoiceRow>());
                TableView types = Assert.Single(Descendants(rig.Form).OfType<TableView>());
                Assert.Equal(PileTables.Types, Grid(types).Schema.TableId);
                Assert.True(types.ShowsEmpty);
                Assert.Contains("No pile types yet.", Descendants(types).OfType<Label>().Select(l => l.Text));
                Assert.Empty(CagePage(rig).Banners);
            });
        }

        [Fact]
        public void Cage_WarningThenTheUndoNotice_KeepTheirOrder_AcrossRecognizeAgain()
        {
            // Pile types is not in the workbook as Cage opens: the Warning is shown as the page is made. The window's first
            // write, a zone's length typed on Cage, shows the undo notice on Cage's page after it (rule 9).
            var store = TwoTypes();
            store.Tables.Remove(PileTables.Types);
            With(store, rig =>
            {
                TableView[] views = rig.Open(RebarXContent.CagePage);
                Type(Grid(views[0]), 0, LengthHeader, "11000");

                Assert.Equal(new[] { TypesUnreadId, RebarXWords.UndoNoticeId }, CagePage(rig).Banners.Select(b => b.Id));
                Assert.Equal(BannerKind.Warning, CagePage(rig).Banners[0].Kind);
                Assert.Equal(BannerKind.Info, CagePage(rig).Banners[1].Kind);

                Press(RecognizeAgain(rig, RebarXContent.CagePage));
                Assert.Equal(new[] { TypesUnreadId, RebarXWords.UndoNoticeId }, CagePage(rig).Banners.Select(b => b.Id));
            }, make: context => new RebarXContent(context, store.Counted, hasher: TextHasher.Instance, workbook: Workbook, store: store,
                                                  claimUndoNotice: () => true));
        }

        [Fact]
        public void Cage_UndoNoticeThenTheWarning_KeepTheirOrder_AcrossRecognizeAgain()
        {
            // The undo notice came first, at a zone's length typed on Cage; Pile types then goes from the workbook, and the
            // Warning is shown after it. A Recognize makes the pages again, and the two keep the order they were first shown in.
            var store = TwoTypes();
            With(store, rig =>
            {
                TableView[] views = rig.Open(RebarXContent.CagePage);
                Type(Grid(views[0]), 0, LengthHeader, "11000");
                Assert.Equal(new[] { RebarXWords.UndoNoticeId }, CagePage(rig).Banners.Select(b => b.Id));

                store.Tables.Remove(PileTables.Types);
                store.Changed(PileTables.Types);
                rig.Context.RunPosted();
                Application.DoEvents();
                Assert.Equal(new[] { RebarXWords.UndoNoticeId, TypesUnreadId }, CagePage(rig).Banners.Select(b => b.Id));

                Press(RecognizeAgain(rig, RebarXContent.CagePage));
                Assert.Equal(new[] { RebarXWords.UndoNoticeId, TypesUnreadId }, CagePage(rig).Banners.Select(b => b.Id));

                // Got it closes the notice alone.
                Press(CagePage(rig).Banners[0].Actions.Single());
                Assert.Equal(new[] { TypesUnreadId }, CagePage(rig).Banners.Select(b => b.Id));
            }, make: context => new RebarXContent(context, store.Counted, hasher: TextHasher.Instance, workbook: Workbook, store: store,
                                                  claimUndoNotice: () => true));
        }

        [Fact]
        public void Cage_WarningClosedByItsX_StaysClosedUntilPileTypesIsReadAgain()
        {
            // The ×, as PageArea.CloseBanner closes a banner: on the page, with nothing said to the content. It counts as seen,
            // as the undo notice's does (rule 9), while Pile types stays unread; once it is read, a table that goes again is
            // said again.
            var store = TwoTypes();
            store.Tables.Remove(PileTables.Types);
            With(store, rig =>
            {
                rig.Open(RebarXContent.CagePage);
                Assert.True(CagePage(rig).Close(TypesUnreadId));

                Press(RecognizeAgain(rig, RebarXContent.CagePage));
                Assert.Empty(CagePage(rig).Banners);
                store.Changed(PileTables.Types);
                rig.Context.RunPosted();
                Application.DoEvents();
                Assert.Empty(CagePage(rig).Banners);

                store.Put(PileTables.Types, TwoTypesRows()[PileTables.Types]);
                Press(RecognizeAgain(rig, RebarXContent.CagePage));
                Assert.Empty(CagePage(rig).Banners);
                Assert.Equal(new[] { "P1", "P2" }, Assert.Single(Descendants(rig.Form).OfType<ChoiceRow>()).Items.Select(i => i.Text));

                store.Tables.Remove(PileTables.Types);
                store.Changed(PileTables.Types);
                rig.Context.RunPosted();
                Application.DoEvents();
                Assert.Single(CagePage(rig).Banners, b => b.Id == TypesUnreadId);
                Assert.Empty(Descendants(rig.Form).OfType<ChoiceRow>());
            });
        }

        [Fact]
        public void Cage_WarningsWordsFollowTheCause_AndOneClosedStaysClosed()
        {
            // Refused, then gone from the workbook: the same Warning says the new cause, in its place. Closed by its × while
            // refused, it stays closed when the table then goes, as Pile types is unread all along.
            foreach (bool closed in new[] { false, true })
            {
                var store = TwoTypes();
                store.Counted.Refused.Add(PileTables.Types);
                With(store, rig =>
                {
                    rig.Open(RebarXContent.CagePage);
                    Assert.Equal("The table " + RebarXTables.PileTypes.DefaultName + " could not be read (Busy).",
                                 Assert.Single(CagePage(rig).Banners).Text);
                    if (closed) Assert.True(CagePage(rig).Close(TypesUnreadId));

                    store.Counted.Refused.Clear();
                    store.Tables.Remove(PileTables.Types);
                    Press(RecognizeAgain(rig, RebarXContent.CagePage));
                    rig.Context.RunPosted();
                    Application.DoEvents();

                    if (closed) Assert.Empty(CagePage(rig).Banners);
                    else
                    {
                        PageBanner warning = Assert.Single(CagePage(rig).Banners);
                        Assert.Equal(TypesUnreadId, warning.Id);
                        Assert.Equal("The table " + RebarXTables.PileTypes.DefaultName + " is not in this workbook.", warning.Text);
                    }
                });
            }
        }

        private static WindowPage CagePage(Rig rig) => rig.Content.Content.Page(RebarXContent.CagePage);
    }
}
