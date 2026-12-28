using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.platform.window;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.rebarx.ui.results;
using mbi.window.core;
using Xunit;

namespace RebarX.UI.Tests
{
    public partial class RebarXEditingTests
    {
        [Fact]
        public void Elevation_ring_labels_offer_three_choices_and_support_undo() => DrawingTabTests.OnSta(() =>
        {
            var store = new Store();
            With(store, rig =>
            {
                var view = rig.Open(RebarXContent.SettingsPage).Single();
                var grid = Descendants(view).OfType<DataGridView>().Single(g => g.AccessibleName == "Pile elevation");
                var cell = grid.Rows.Cast<DataGridViewRow>().Single(r => r.Cells["Column"].Value as string == "Ring labels").Cells["Value"];
                RingLabelMode Read() => PileInput.Read(Example.Workbook(store.Tables.Read(RebarXTables.Settings).Snapshot)).Project.Preferences.Elevation.RingLabels;
                Assert.Equal(RingLabelMode.Grouped, Read());
                grid.CurrentCell = cell;
                Assert.True(grid.BeginEdit(true));
                var choices = Assert.IsAssignableFrom<ComboBox>(grid.EditingControl);
                Assert.Equal(new[] { "B - Group matching zones", "A - One label per zone", "C - Ring table" }, choices.Items.Cast<string>());
                choices.SelectedItem = "C - Ring table";
                Assert.True(grid.EndEdit());
                Application.DoEvents();
                Assert.Equal(RingLabelMode.Table, Read());
                Service(rig).Undo();
                Assert.Equal(RingLabelMode.Grouped, Read());
                Service(rig).Redo();
                Assert.Equal(RingLabelMode.Table, Read());
            });
        });

        [Fact]
        public void Custom_section_switches_edit_the_settings_row_and_undo()
        {
            var store = new Store();
            store.Tables.SetCell(PileTables.Settings, Sheet.HeaderRow + 1, "Section profile", CellValue.FromText("Custom"));
            With(store, rig =>
            {
                var view = rig.Open(RebarXContent.SettingsPage).Single();
                var grid = Descendants(view).OfType<DataGridView>().Single(g => g.AccessibleName == "Pile sections");
                DataGridViewCell Value(string label) => grid.Rows.Cast<DataGridViewRow>()
                    .Single(r => r.Cells["Column"].Value as string == label).Cells["Value"];
                SectionOptions Read() => PileInput.Read(Example.Workbook(store.Tables.Read(RebarXTables.Settings).Snapshot)).Project.Preferences.Sections;
                Assert.Equal("Custom", Value("Section profile").Value);
                Assert.False(Read().MainLeader);
                var box = Assert.IsAssignableFrom<DataGridViewCheckBoxCell>(Value("Main bar leader"));
                grid.CurrentCell = box;
                box.Value = true;
                grid.EndEdit();
                Application.DoEvents();
                Assert.True(Read().MainLeader);
                Service(rig).Undo();
                Assert.False(Read().MainLeader);
                Service(rig).Redo();
                Assert.True(Read().MainLeader);
            });
        }

        /// <summary>Both cap values take part in Settings undo and redo.</summary>
        [Fact]
        public void Cap_settings_undo_and_redo()
        {
            var store = new Store();
            With(store, rig =>
            {
                var view = rig.Open(RebarXContent.SettingsPage).Single();
                DataGridViewCell Value(string label) => Descendants(view).OfType<DataGridView>().Where(g => g != Grid(view))
                    .SelectMany(g => g.Rows.Cast<DataGridViewRow>()).Single(r => r.Cells["Column"].Value as string == label).Cells["Value"];
                var head = Value("Spiral and rings 75 mm from head");
                Assert.True((bool)head.Value);
                head.DataGridView.CurrentCell = head;
                head.Value = false;
                head.DataGridView.EndEdit();
                Application.DoEvents();
                Assert.False(Read().TransverseBelowHead);
                var box = Value("Spiral into the pile cap");
                var height = Value("Spiral height in the pile cap");
                var grid = box.DataGridView;
                grid.CurrentCell = box;
                box.Value = true;
                grid.EndEdit();
                Application.DoEvents();
                grid.CurrentCell = height;
                Assert.True(grid.BeginEdit(true));
                grid.EditingControl.Text = "500";
                grid.NotifyCurrentCellDirty(true);
                grid.EndEdit();
                Application.DoEvents();
                PilePreferences Read() => PileInput.Read(Example.Workbook(store.Tables.Read(RebarXTables.Settings).Snapshot)).Project.Preferences;
                Assert.True(Read().SpiralIntoCap);
                Assert.Equal(500, Read().SpiralIntoCapLength);
                Service(rig).Undo();
                Assert.True(double.IsNaN(Read().SpiralIntoCapLength));
                Service(rig).Undo();
                Assert.False(Read().SpiralIntoCap);
                Service(rig).Redo();
                Service(rig).Redo();
                Assert.True(Read().SpiralIntoCap);
                Assert.Equal(500, Read().SpiralIntoCapLength);
            });
        }
    }

    /// <summary>
    /// RebarX's page bodies in a real window's tables (R4 step 1, #310; #987's gate, tests MUST-1), the press that joins
    /// RebarX's window to the workbook's tables (tests MUST-2), and Recognize again, which fills the bodies again (R4 step
    /// 2a). No window is shown: the view's tables are made in a form whose handle is made and which is never shown, as
    /// Platform.Tests' TableViewTests do.
    /// </summary>
    public class PageBodyTests
    {
        [Fact]
        public void A_one_table_page_fills_the_page_with_the_table_bound_to_its_read()
        {
            WithWindow(Reader.Of(RebarXTables.All.Select(t => Example.Table(t.TableId))), (content, form) =>
            {
                Panel body = Body(content, RebarXContent.PilesPage);
                form.Controls.Add(body);
                IntPtr made = form.Handle;
                Assert.Equal(DockStyle.Fill, body.Dock);
                TableView piles = Child<TableView>(body);
                Assert.Equal(DockStyle.Fill, piles.Dock);
                Assert.Null(piles.Caption);
                Assert.False(piles.ShowsEmpty);
                Assert.Equal(Example.Rows()[PileTables.Piles].Length, Grid(piles).RowCount);
            });
        }

        [Fact]
        public void Cage_stacks_its_three_zone_tables_under_their_headings_in_a_page_that_scrolls()
        {
            WithWindow(Reader.Of(RebarXTables.All.Select(t => Example.Table(t.TableId))), (content, form) =>
            {
                Panel body = Body(content, RebarXContent.CagePage);
                form.Controls.Add(body);
                IntPtr made = form.Handle;
                Assert.Equal(DockStyle.Fill, body.Dock);
                Panel page = Scroll(body);
                Assert.Equal(DockStyle.Fill, page.Dock);
                Assert.True(page.AutoScroll);

                TableLayoutPanel stack = Child<TableLayoutPanel>(page);
                Assert.True(stack.AutoSize);
                Assert.Equal(DockStyle.Top, stack.Dock);
                TableView[] views = Enumerable.Range(0, 3).Select(row => Assert.IsType<TableView>(stack.GetControlFromPosition(0, row))).ToArray();
                Assert.Equal(new[] { "Longitudinal", "Spiral", "Rings" }, views.Select(v => v.Caption));
                Assert.Equal(new[] { PileTables.Longitudinal, PileTables.Spiral, PileTables.Rings }.Select(t => Example.Rows()[t].Length),
                             views.Select(v => Grid(v).RowCount));
                // Each after the first stands off the one above, and only the one with the keys shades its row (#1698).
                Assert.Equal(new[] { false, true, true }, views.Select(v => v.UnderAnother));
                Assert.All(views, v => Assert.True(v.OneOfSeveral));
                foreach (TableView view in views)
                {
                    // Each as high as its rows and as wide as the page (the owner's fix, #310 -7881554240).
                    Assert.True(view.AutoSize);
                    Assert.Equal(AutoSizeMode.GrowAndShrink, view.AutoSizeMode);
                    Assert.Equal(DockStyle.None, view.Dock);
                    Assert.Equal(AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top, view.Anchor);
                    Assert.False(view.ShowsEmpty);
                }
            });
        }

        [Fact]
        public void The_pages_show_the_values_the_reading_derives_in_italics()
        {
            // #986, #1377 Q1 A: Cage's zones with their From–to; a type's blank Cover and Pile count from Settings and Piles.
            TableSnapshot types = Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1200, null, 18000, null));
            WithWindow(Reader.Of(RebarXTables.All.Select(t => t == RebarXTables.PileTypes ? types : Example.Table(t.TableId))), (content, form) =>
            {
                Panel body = Body(content, RebarXContent.CagePage);
                form.Controls.Add(body);
                IntPtr made = form.Handle;
                TableLayoutPanel stack = CageStack(body);
                PileProject project = PileInput.Read(Example.Workbook()).Project;
                var zones = new IReadOnlyList<PileZoneRow>[] { project.Longitudinal, project.Spiral, project.Rings };
                for (int t = 0; t < 3; t++)
                {
                    DataGridView grid = Grid(Assert.IsType<TableView>(stack.GetControlFromPosition(0, t)));
                    for (int i = 0; i < grid.RowCount; i++)
                    {
                        PileZoneRow zone = zones[t].Single(z => z.Row == i);
                        Assert.Equal(CellValue.FromText(zone.From + "\u2013" + zone.To),
                                     grid.Rows[i].Cells[RebarXDerived.SpanHeader].Value);
                        // Text, set on the right as the numbers beside it are.
                        Assert.Equal(DataGridViewContentAlignment.MiddleRight,
                                     Formatted(grid.Rows[i].Cells[RebarXDerived.SpanHeader]).Alignment);
                    }
                }

                Panel types = Body(content, RebarXContent.PileTypesPage);
                TableView typesView = Child<TableView>(types);
                form.Controls.Add(types);
                DataGridViewRow p1 = Grid(typesView).Rows[0];
                Assert.Equal("75", p1.Cells[RebarXTables.HeaderOf(PileTables.Types, PileTables.Cover)].FormattedValue);
                Assert.Equal("24", p1.Cells[RebarXTables.HeaderOf(PileTables.Types, PileTables.PileCount)].FormattedValue);
            });
        }

        [Fact]
        public void Cage_shows_each_zones_results_after_its_last_column()
        {
            // #1378 part 2: the core's own numbers for the example's P1 (ResultColumnsTests pins each against the core).
            var reader = Reader.Of(RebarXTables.All.Select(t => Example.Table(t.TableId)));
            WithWindow(context => new RebarXContent(context, reader, hasher: TextHasher.Instance), (content, form) =>
            {
                Panel body = Body(content, RebarXContent.CagePage);
                form.Controls.Add(body);
                IntPtr made = form.Handle;
                TableView[] views = CageTables(body);
                var results = new[]
                {
                    (PileTables.Longitudinal, new[] { RebarXResults.ClearSpacing }),
                    (PileTables.Spiral, new[] { RebarXResults.Turns, RebarXResults.SpiralLength, RebarXResults.Bars }),
                    (PileTables.Rings, new[] { RebarXResults.Rings, RebarXResults.CutLength }),
                };
                for (int t = 0; t < 3; t++)
                {
                    DataGridView grid = Grid(views[t]);
                    int last = grid.Columns[RebarXTables.Find(results[t].Item1).Columns.Last().Header].Index;
                    Assert.Equal(Enumerable.Range(last + 1, results[t].Item2.Length), results[t].Item2.Select(header => grid.Columns[header].Index));
                }

                DataGridView longitudinal = Grid(views[0]), spiral = Grid(views[1]), rings = Grid(views[2]);
                Assert.Equal(new[] { "132", "284" }, longitudinal.Rows.Cast<DataGridViewRow>().Select(r => r.Cells[RebarXResults.ClearSpacing].FormattedValue));
                Assert.Equal(new[] { CellValue.FromNumber(30.75), CellValue.FromNumber(101.94111954104861) },
                             spiral.Rows.Cast<DataGridViewRow>().Select(r => (CellValue)r.Cells[RebarXResults.Turns].Value));
                Assert.Equal(new[] { "100322", "332779" }, spiral.Rows.Cast<DataGridViewRow>().Select(r => r.Cells[RebarXResults.SpiralLength].FormattedValue));
                Assert.Equal(new[] { "9 (last 10100)", "30 (last 5550, 11400)" },
                             spiral.Rows.Cast<DataGridViewRow>().Select(r => r.Cells[RebarXResults.Bars].FormattedValue));
                Assert.Equal("10", rings.Rows[0].Cells[RebarXResults.Rings].FormattedValue);
                Assert.Equal("4225", rings.Rows[0].Cells[RebarXResults.CutLength].FormattedValue);
            });
        }

        [Fact]
        public void Pile_types_shows_each_types_masses_and_Checks_right_after_Pile_count()
        {
            // #1378 part 2 (#1377 task 5's rows 16-17): the example's P1, its 24 piles' masses as the sheet prints them (#1449).
            WorkbookSnapshot book = Example.Workbook();
            var reads = RebarXTables.All.ToDictionary(schema => schema, schema => ReadResult.Of(book.Tables[schema.TableId]));
            PileTypeSchedule type = RebarXRead.Of(reads, TextHasher.Instance).Schedule.Types.Single();
            var reader = Reader.Of(RebarXTables.All.Select(t => Example.Table(t.TableId)));
            WithWindow(context => new RebarXContent(context, reader, hasher: TextHasher.Instance), (content, form) =>
            {
                Panel body = Body(content, RebarXContent.PileTypesPage);
                form.Controls.Add(body);
                IntPtr made = form.Handle;
                DataGridView grid = Grid(Child<TableView>(body));
                string[] results = { RebarXResults.MassPerPile, RebarXResults.Mass, RebarXResults.Checks };
                // Right after Pile count, as the study's map places them (row 11, #1378 -7943814720) and concept v26 draws them.
                int count = grid.Columns[RebarXTables.HeaderOf(PileTables.Types, PileTables.PileCount)].Index;
                Assert.Equal(Enumerable.Range(count + 1, results.Length), results.Select(header => grid.Columns[header].Index));

                DataGridViewRow p1 = grid.Rows[0];
                Assert.Equal(CellValue.FromNumber(BbsMasses.KgPerPile(type).Value), p1.Cells[RebarXResults.MassPerPile].Value);
                Assert.Equal(CellValue.FromNumber(BbsMasses.TypeKg(type).Value), p1.Cells[RebarXResults.Mass].Value);
                // The last ring gap, which the bottom ring shortens (#2470).
                Assert.Equal(CellValue.FromText("1 warning"), p1.Cells[RebarXResults.Checks].Value);
            });
        }

        [Fact]
        public void The_Drawing_tab_draws_from_the_read_the_result_columns_made()
        {
            // #1377 task 5's «one schedule per change, shared with the Drawing tab», moved to #1378 part 2 (-7961871097): the
            // tab builds no snapshot of its own once the columns have read the tables, so the hasher every snapshot is
            // fingerprinted with is not asked again.
            var hasher = new CountingHasher();
            var reader = Reader.Of(RebarXTables.All.Select(t => Example.Table(t.TableId)));
            WithWindow(context => new RebarXContent(context, reader, hasher: hasher), (content, form) =>
            {
                Panel body = Body(content, RebarXContent.PileTypesPage);
                form.Controls.Add(body);
                IntPtr made = form.Handle;
                Assert.Equal(CellValue.FromText("1 warning"), Grid(Child<TableView>(body)).Rows[0].Cells[RebarXResults.Checks].Value);
                int once = hasher.Calls;
                Assert.True(once > 0, "The columns read the tables through a snapshot.");

                using (var tab = Assert.IsAssignableFrom<Panel>(content.CreateTabBody(RebarXDrawingTab.TabId)))
                    Assert.Equal(new[] { "P1" }, tab.Controls.OfType<ComboBox>().Single().Items.Cast<string>());
                Assert.Equal(once, hasher.Calls);
            });
        }

        private sealed class CountingHasher : IContentHasher
        {
            internal int Calls;

            public string Sha256Hex(string text)
            {
                Calls++;
                return TextHasher.Instance.Sha256Hex(text);
            }
        }

        [Fact]
        public void A_pages_legend_sits_above_its_first_table_and_names_the_kinds_its_tables_show()
        {
            // #1377 Q1 A: a blank Cover and Bottom cover show Settings' values as they are (inherited); a blank Pile count is
            // counted from Piles, and each zone's From–to is worked out from the Lengths (derived).
            Shows(RebarXContent.PileTypesPage, Sheet.Row("P1", 1200, null, 18000, null), "Typed \u00B7 Inherited \u2193 \u00B7 Derived");
            // Pile count alone blank: the page shows a derived value alone, so Pile count is not taken for an inherited one.
            Shows(RebarXContent.PileTypesPage, Sheet.Row("P1", 1200, 75, 18000, null, 75), "Typed \u00B7 Derived");
            // Cage's tables show no inherited value, but its row's line shows P1's blank Cover as Settings' own (#1596), so the
            // legend names it; with Cover typed it does not, as Bottom cover is not on the line.
            Shows(RebarXContent.CagePage, Sheet.Row("P1", 1200, null, 18000, null), "Typed \u00B7 Inherited \u2193 \u00B7 Derived");
            Shows(RebarXContent.CagePage, Sheet.Row("P1", 1200, 75, 18000, null), "Typed \u00B7 Derived");

            void Shows(string pageId, object[] type, string words)
            {
                TableSnapshot types = Sheet.Read(RebarXTables.PileTypes, type);
                WithWindow(Reader.Of(RebarXTables.All.Select(t => t == RebarXTables.PileTypes ? types : Example.Table(t.TableId))), (content, form) =>
                {
                    Panel body = Body(content, pageId);
                    form.Controls.Add(body);
                    IntPtr made = form.Handle;
                    body.PerformLayout();
                    // The tables first and the legend after them, so the legend is docked before them: above the tables. Cage's
                    // row of pile types comes last, so it is docked first: at the top, the legend under it (#1299 part c).
                    Control[] children = body.Controls.Cast<Control>().ToArray();
                    bool cage = pageId == RebarXContent.CagePage;
                    Assert.Equal(cage ? 3 : 2, children.Length);
                    FlowLayoutPanel legend = Assert.IsType<FlowLayoutPanel>(children[1]);
                    Assert.Equal(DockStyle.Top, legend.Dock);
                    Assert.True(VisibleSet(legend), pageId);
                    Assert.Equal(words, Words(legend));
                    if (cage)
                    {
                        ChoiceRow row = Assert.IsType<ChoiceRow>(children[2]);
                        Assert.Equal(DockStyle.Top, row.Dock);
                        Assert.Equal(0, row.Top);
                        Assert.Equal(row.Bottom, legend.Top);
                    }
                    else Assert.Equal(0, legend.Top);
                    Assert.True(legend.Height > 0, pageId);
                    Assert.Equal(legend.Bottom, children[0].Top);
                });
            }
        }

        [Fact]
        public void A_pages_legend_counts_every_table_on_the_page_not_only_the_first()
        {
            // Cage with no longitudinal zone: its first table works nothing out, while Spiral's and Rings' From–to are. With no
            // Pile types read, Cage draws no row of pile types (ruling 6, #1299 part c), so only the tables can name a kind (a
            // row's line names its own too, #1596: its mass per pile is derived).
            TableSnapshot longitudinal = Sheet.Read(RebarXTables.LongitudinalZones);
            WithWindow(Reader.Of(RebarXTables.All.Where(t => t != RebarXTables.PileTypes)
                                                 .Select(t => t == RebarXTables.LongitudinalZones ? longitudinal : Example.Table(t.TableId))),
                       (content, form) =>
            {
                Panel body = Body(content, RebarXContent.CagePage);
                form.Controls.Add(body);
                IntPtr made = form.Handle;
                body.PerformLayout();
                Assert.Empty(body.Controls.OfType<ChoiceRow>());
                Assert.True(Grid(CageTables(body)[0]).Rows.Cast<DataGridViewRow>().All(r => r.IsNewRow));
                FlowLayoutPanel legend = Legend(body);
                Assert.True(VisibleSet(legend));
                Assert.Equal("Typed \u00B7 Derived", Words(legend));
            });
        }

        [Fact]
        public void A_page_that_shows_typed_values_alone_hides_its_legend()
        {
            WithWindow(Reader.Of(RebarXTables.All.Select(t => Example.Table(t.TableId))), (content, form) =>
            {
                Panel body = Body(content, RebarXContent.PilesPage);
                form.Controls.Add(body);
                IntPtr made = form.Handle;
                body.PerformLayout();
                Assert.False(VisibleSet(Legend(body)));
                // The table takes the page from its top.
                Assert.Equal(0, Child<TableView>(body).Top);
            });
        }

        [Fact]
        public void At_the_windows_least_page_the_legend_fits_and_the_first_row_shows_under_it()
        {
            // The least page: 320 DIP wide beside the open side pane, and as high as the least window less its top row and
            // status line (WindowSizes), at 96 DPI. Measured here, not on the gallery's pictures, drawn 30 DIP taller (#1526).
            var least = new Size(WindowSizes.PageFloor, WindowSizes.MinimumHeight - WindowSizes.TopRowHeight - WindowSizes.StatusLineHeight);
            TableSnapshot types = Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1200, null, 18000, null));
            WithWindow(Reader.Of(RebarXTables.All.Select(t => t == RebarXTables.PileTypes ? types : Example.Table(t.TableId))), (content, form) =>
            {
                form.ClientSize = least;
                foreach (string pageId in new[] { RebarXContent.PileTypesPage, RebarXContent.CagePage })
                {
                    Panel body = Body(content, pageId);
                    form.Controls.Add(body);
                    IntPtr made = form.Handle;
                    body.PerformLayout();
                    Assert.Equal(least, body.ClientSize);
                    FlowLayoutPanel legend = Legend(body);
                    Assert.True(VisibleSet(legend), pageId);
                    Assert.True(legend.PreferredSize.Width <= least.Width, $"{pageId}: the legend needs {legend.PreferredSize.Width} px");
                    // On Cage the first table sits under the row of pile types too, the type's line wrapped to the page
                    // (#1299 part c).
                    DataGridView first = Grid(pageId == RebarXContent.CagePage ? CageTables(body)[0] : Child<TableView>(body));
                    int bottom = TopIn(first, body) + first.ColumnHeadersHeight + first.Rows[0].Height;
                    Assert.True(bottom <= least.Height, $"{pageId}: the first row ends at {bottom} px, the legend at {legend.Bottom} px");
                    form.Controls.Remove(body);
                }
            });
        }

        [Fact]
        public void A_table_the_workbook_does_not_hold_shows_its_headers_and_says_why()
        {
            WithWindow(Reader.Of(new[] { Example.Table(PileTables.Piles) }), (content, form) =>
            {
                Panel body = Body(content, RebarXContent.PileCapsPage);
                TableView caps = Child<TableView>(body);
                form.Controls.Add(body);
                IntPtr made = form.Handle;
                Assert.True(caps.ShowsEmpty);
                Assert.Equal(0, Grid(caps).RowCount);
                string words = RebarXContent.Unread(RebarXTables.PileCaps, ReadResult.Fail(WriteOutcome.Missing, null));
                // The empty state is the shell's; its words are a label in it, found through the controls alone.
                Assert.Contains(words, Descendants(caps).OfType<Label>().Select(l => l.Text));
            });
        }

        [Fact]
        public void Recognize_again_refills_the_open_pages_body_with_the_new_read()
        {
            var reader = Reader.Of(RebarXTables.All.Select(t => Example.Table(t.TableId)));
            WithWindow(reader, (content, form) =>
            {
                Panel body = Body(content, RebarXContent.PilesPage);
                form.Controls.Add(body);
                IntPtr made = form.Handle;
                TableView before = Child<TableView>(body);
                FlowLayoutPanel legendBefore = Legend(body);
                Assert.Equal(Example.Rows()[PileTables.Piles].Length, Grid(before).RowCount);

                // The workbook keeps one pile of its 24 while the page's body stays the window's.
                reader.Add(new[] { OnePile() });
                RecognizeAgain(content, RebarXContent.PilesPage);

                TableView after = Child<TableView>(body);
                Assert.Equal(1, Grid(after).RowCount);
                Assert.True(before.IsDisposed);
                // The legend line is made again with the tables, and still comes after them, so it is docked above them
                // (#1377 Q1 A).
                Assert.True(legendBefore.IsDisposed);
                Assert.Same(Legend(body), body.Controls[1]);
            });
        }

        [Fact]
        public void Recognize_again_refills_Cage_with_its_three_tables()
        {
            var reader = Reader.Of(RebarXTables.All.Select(t => Example.Table(t.TableId)));
            WithWindow(reader, (content, form) =>
            {
                Panel body = Body(content, RebarXContent.CagePage);
                form.Controls.Add(body);
                IntPtr made = form.Handle;
                TableView[] before = CageTables(body);

                // The longitudinal zones fall from two to one.
                reader.Add(new[] { Sheet.Read(RebarXTables.LongitudinalZones, Sheet.Row("P1", 1, 18000, 20, 25)) });
                RecognizeAgain(content, RebarXContent.CagePage);

                Assert.True(Scroll(body).AutoScroll);
                TableView[] after = CageTables(body);
                Assert.Equal(new[] { "Longitudinal", "Spiral", "Rings" }, after.Select(v => v.Caption));
                Assert.Equal(new[] { 1, 2, 1 }, after.Select(v => Grid(v).RowCount));
                Assert.All(before, view => Assert.True(view.IsDisposed));
            });
        }

        [Fact]
        public void Recognize_again_refills_every_body_the_window_keeps_not_only_the_open_one()
        {
            // The window keeps the body of a page it has left until that page opens again (WindowView), so a press on one page
            // fills the others too (#1094 rule 6, "for each kept container"; #1141's gate, tests SHOULD-1).
            var reader = Reader.Of(RebarXTables.All.Select(t => Example.Table(t.TableId)));
            WithWindow(reader, (content, form) =>
            {
                Panel piles = Body(content, RebarXContent.PilesPage);
                Panel cage = Body(content, RebarXContent.CagePage);
                form.Controls.Add(piles);
                IntPtr made = form.Handle;
                TableView pilesBefore = Child<TableView>(piles);
                TableView[] cageBefore = CageTables(cage);

                reader.Add(new[] { OnePile(), Sheet.Read(RebarXTables.LongitudinalZones, Sheet.Row("P1", 1, 18000, 20, 25)) });
                RecognizeAgain(content, RebarXContent.PilesPage);

                Assert.Equal(1, Grid(Child<TableView>(piles)).RowCount);
                Assert.Equal(new[] { 1, 2, 1 }, CageTables(cage).Select(v => Grid(v).RowCount));
                Assert.True(pilesBefore.IsDisposed);
                Assert.All(cageBefore, view => Assert.True(view.IsDisposed));
            });
        }

        [Fact]
        public void Recognize_again_skips_a_body_the_window_has_disposed()
        {
            var reader = Reader.Of(RebarXTables.All.Select(t => Example.Table(t.TableId)));
            WithWindow(reader, (content, form) =>
            {
                Control gone = Body(content, RebarXContent.PilesPage);
                gone.Dispose();
                reader.Add(new[] { OnePile() });
                PageAction again = Assert.Single(content.Content.Page(RebarXContent.PilesPage).OtherActions);

                // No exception reaches the press, and the disposed body is left as it is.
                Press(again);
                Assert.Empty(gone.Controls);

                // The page's next body is a new container, holding the new read's table.
                Panel body = Body(content, RebarXContent.PilesPage);
                Assert.NotSame(gone, body);
                Assert.Equal(1, Grid(Child<TableView>(body)).RowCount);
            });
        }

        [Fact]
        public void Recognize_again_leaves_to_the_window_a_body_whose_page_is_gone()
        {
            var reader = Reader.Of(RebarXTables.All.Select(t => Example.Table(t.TableId)));
            WithWindow(reader, (content, form) =>
            {
                Panel body = Body(content, RebarXContent.PilesPage);
                form.Controls.Add(body);
                IntPtr made = form.Handle;
                TableView before = Child<TableView>(body);

                // Every table gone: the content returns to the first open, which has no Piles page.
                reader.Clear();
                RecognizeAgain(content, RebarXContent.PilesPage);

                Assert.Equal(RebarXContent.NoElementPage, content.Content.Groups.Single().Elements.Single().Pages.Single().Id);
                // The content neither fills the body nor disposes it: the window does, when it redraws.
                Assert.False(body.IsDisposed);
                Assert.Same(before, Child<TableView>(body));
            });
        }

        [Fact]
        public void Settings_keeps_its_record_after_Recognize_again()
        {
            WithWindow(Reader.Of(RebarXTables.All.Select(t => Example.Table(t.TableId))), (content, form) =>
            {
                Panel body = Body(content, RebarXContent.SettingsPage);
                form.Controls.Add(body);
                IntPtr made = form.Handle;
                TableView before = Child<TableView>(body);

                RecognizeAgain(content, RebarXContent.SettingsPage);

                TableView settings = Child<TableView>(body);
                Assert.True(before.IsDisposed);
                // TableView.Record is the platform's own internal, out of this project's reach: the record is found as the
                // two tests above find it, by the grids of its sections, over the table's own grid.
                DataGridView table = Grid(settings);
                Assert.Equal(new[] { "Design and code", "Detailing and fabrication", "Drawing sheet", "Pile sections", "Pile elevation" },
                             Descendants(settings).OfType<DataGridView>().Where(g => g != table).Select(g => g.AccessibleName));
            });
        }

        [Fact]
        public async Task The_press_reads_its_own_workbooks_tables_and_opens_the_tree()
        {
            var tables = new Tables();
            var shell = new Shell();
            var module = new RebarXModule();
            module.Initialize(new Host(shell, tables));
            var workbook = new WorkbookRef("wb-1", "Piles.xlsx");

            await module.RunEntryAsync(new EntryContext(RebarXModule.OpenCommand, workbook, IntPtr.Zero), CancellationToken.None);

            Assert.Same(workbook, Assert.Single(tables.Asked));
            Assert.Same(workbook, Assert.Single(shell.Opens).Workbook);
            using (IShellContent content = shell.Opens[0].Factory.Create(null))
            {
                WindowPage[] pages = content.Content.Groups.Single().Elements.Single().Pages.ToArray();
                Assert.DoesNotContain(pages, p => p.Id == RebarXContent.NoElementPage);
                Assert.Equal(RebarXContent.PileTypesPage, pages[0].Id);
            }
        }

        [Fact]
        public async Task A_press_with_no_workbook_never_asks_for_a_reader()
        {
            var tables = new Tables();
            var shell = new Shell();
            var module = new RebarXModule();
            module.Initialize(new Host(shell, tables));

            await module.RunEntryAsync(new EntryContext(RebarXModule.OpenCommand, null, IntPtr.Zero), CancellationToken.None);

            Assert.Empty(tables.Asked);
            using (IShellContent content = Assert.Single(shell.Opens).Factory.Create(null))
                Assert.Equal(RebarXContent.NoElementPage, content.Content.Groups.Single().Elements.Single().Pages.Single().Id);
        }

        // The grid under the view: TableView.Editor is the platform's own, so the test finds it among the controls.
        [Fact]
        public void Settings_Sections_InOrder()
        {
            // The first three groups keep their order. The section profile and its custom switches follow them.
            WithWindow(Reader.Of(RebarXTables.All.Select(t => Example.Table(t.TableId))), (content, form) =>
            {
                Panel body = Body(content, RebarXContent.SettingsPage);
                TableView settings = Child<TableView>(body);
                form.Controls.Add(body);
                IntPtr made = form.Handle;
                Assert.False(settings.ShowsEmpty);
                DataGridView table = Grid(settings);
                List<DataGridView> sections = Sections(settings);
                string H(string core) => RebarXTables.HeaderOf(PileTables.Settings, core);
                Assert.Equal(new[] { "Design and code", "Detailing and fabrication", "Drawing sheet", "Pile sections", "Pile elevation" }, sections.Select(g => g.AccessibleName));
                // Design and code, ACI 315R-18 Part A: the rows no column holds first, the steel's density and the bar mass
                // (#1024), then the code's minimum lap, then the engineer's columns.
                Assert.Equal(new[]
                {
                    RebarXSettings.DensityLabel, RebarXSettings.MassLabel, "Minimum lap", H(PileTables.BarShapeReference), H(PileTables.RoundAsCode), H(PileTables.DetailingReference), H(RebarXTables.BarSizes), H(PileTables.LapLongitudinal), H(PileTables.LapSpiral),
                    H(PileTables.LapRing), H(PileTables.Cover), H(PileTables.BottomCover), H(PileTables.MinClearSpacing), H(PileTables.LapClearSpacing),
                    H(PileTables.SpiralEndTurns), H(PileTables.Projection), H(PileTables.Embedment),
                    "Spiral and rings 75 mm from head", H(PileTables.SpiralIntoCap), H(PileTables.SpiralIntoCapLength),
                    H(PileTables.BarsPastZoneChange), H(PileTables.BarsPastZoneChangeLength), H(PileTables.BundleLapStagger),
                    // #1132's: the materials and the method, the specification's figures, then the testing.
                    H(PileTables.ConcreteGrade), H(PileTables.Slump), H(PileTables.MaxAggregateSize), H(PileTables.SteelGrade), H(PileTables.ConcreteMethod),
                    H(PileTables.OverCasting), H(PileTables.PositionTolerance), H(PileTables.VerticalityTolerance),
                    H(PileTables.ConcreteTests), H(PileTables.CslTubeDiameter), H(PileTables.CslAboveCutOff),
                }, Column(sections[0]));
                // Detailing and fabrication, ACI 315R-18 Part B: the supplier's stock length, then how the detailer cuts and places.
                Assert.Equal(new[]
                {
                    H(PileTables.StockLength), H(PileTables.MaxLiftedCageLength), H(PileTables.FullStockBars), H(PileTables.SpiralAtCageJoint), H(PileTables.BarPastSizeChange),
                    H(PileTables.AddedBarsStart), H(PileTables.RingDistribution),
                    H(PileTables.SpacerFewest), H(PileTables.SpacerSpacing),
                }, Column(sections[1]));
                // The drawing sheet's values: its key plan, then its title block and notes (#755, #681).
                Assert.Equal(new[]
                {
                    H(PileTables.KeyPlanPiles), H(PileTables.ShowLapSections), H(PileTables.TestPileTitle), H(PileTables.SettingOutPiles), H(PileTables.CoordinateGrid),
                    H(RebarXTables.ProjectName), H(RebarXTables.DrawnBy), H(RebarXTables.CheckedBy),
                    H(RebarXTables.ApprovedBy), H(RebarXTables.Notes),
                }, Column(sections[2]));
                Assert.Equal(new[] {
                    "Section profile",
                    "Section diameter", "Section cover", "Bar counts at centre", "Main bar leader",
                    "Spiral leader", "Ring leader", "Spiral detail", "Spiral outside diameter",
                    "Pitch and axial rise", "Stock length and turns", "Spiral lap on detail", "Cuts per cage",
                    "End turns on detail", "Ring detail", "Ring diameter and lap length", "Ring count and length",
                }, Column(sections[3]));
                Assert.Equal(new[] {
                    "Elevation profile", "Ring labels", "Elevation main leader", "Elevation bundles", "Elevation spiral leader", "Elevation ring leader",
                }, Column(sections[4]));
                // The values are the table's one row's: the stock length as the grid shows it, with its unit.
                DataGridViewRow stock = Row(sections, H(PileTables.StockLength));
                int stockColumn = table.Columns[H(PileTables.StockLength)].Index;
                Assert.Equal(table.Rows[0].Cells[stockColumn].FormattedValue, stock.Cells["Value"].Value);
                Assert.Equal("mm", stock.Cells["Unit"].Value);
                // The third fixed row is the schedule's own minimum lap (K-03), after the density and the mass.
                string minimum = PilePreferences.MinimumLap.ToString(System.Globalization.CultureInfo.InvariantCulture);
                Assert.Equal(minimum, sections[0].Rows[2].Cells["Value"].Value);
                Assert.Equal("mm", sections[0].Rows[2].Cells["Unit"].Value);
            });
        }

        [Fact]
        public void Settings_EveryColumnInExactlyOneSection()
        {
            // #1291 Q4, option A: the sections share Settings' columns among them, so each value is in one section alone,
            // and the fixed rows (the steel's density, the bar mass and the code's minimum lap) are the rows that are no column's.
            WithWindow(Reader.Of(RebarXTables.All.Select(t => Example.Table(t.TableId))), (content, form) =>
            {
                Panel body = Body(content, RebarXContent.SettingsPage);
                form.Controls.Add(body);
                IntPtr made = form.Handle;
                EveryColumnOnce(Child<TableView>(body));
            });

            // A sheet that holds the columns in another order than the table lists them (#1300 rule 3): each is read by its
            // header, so the record shows the same rows from the same values.
            object[] headers = RebarXTables.Settings.Columns.Select(c => (object)c.Header).ToArray();
            object[] cells = new object[headers.Length];
            Array.Copy(Example.SettingsRow(), cells, Example.SettingsRow().Length);
            Array.Reverse(headers);
            Array.Reverse(cells);
            TableSnapshot moved = Sheet.ReadUnder(RebarXTables.Settings, headers, cells);
            WithWindow(Reader.Of(RebarXTables.All.Select(t => t.TableId == PileTables.Settings ? moved : Example.Table(t.TableId))), (content, form) =>
            {
                Panel body = Body(content, RebarXContent.SettingsPage);
                form.Controls.Add(body);
                IntPtr made = form.Handle;
                EveryColumnOnce(Child<TableView>(body));
            });
        }

        [Fact]
        public void Settings_SectionSources()
        {
            // #1291 Q4, option A: each section's line says who decides and cites its source, ACI 315R-18's part. The rows keep
            // the Sources they had, as a grouping alone moves no value (#1300).
            WithWindow(Reader.Of(RebarXTables.All.Select(t => Example.Table(t.TableId))), (content, form) =>
            {
                Panel body = Body(content, RebarXContent.SettingsPage);
                TableView settings = Child<TableView>(body);
                form.Controls.Add(body);
                IntPtr made = form.Handle;
                List<DataGridView> sections = Sections(settings);
                string H(string core) => RebarXTables.HeaderOf(PileTables.Settings, core);
                // A screen reader hears the line under a heading with the section's grid.
                Assert.Equal(new[]
                {
                    "What the engineer sets from the code, the specification and the design drawings. ACI 315R-18, Part A.",
                    "What the detailer and the supplier decide. ACI 315R-18, Part B.",
                    "What every drawing sheet prints in its title block and notes.",
                    "Choose Custom to use the switches below. The other profiles keep your choices for later.",
                    "Ring labels apply whenever rings are labelled. Choose Custom to use the four switches.",
                }, sections.Select(g => g.AccessibleDescription));
                // The rows that say where their value comes from; every other row says nothing.
                var sources = new Dictionary<string, string>
                {
                    // The bar mass's two fixed rows (#1024).
                    { RebarXSettings.DensityLabel, "Nominal density of steel bars" },
                    { RebarXSettings.MassLabel, "Steel density 7850 kg/m\u00B3 times the bar's nominal area; d in mm" },
                    { "Minimum lap", "ACI 318-19 Table 25.5.2.1 and §25.7.3.6" },
                    // The code's lap a blank cell takes (#1368); the ring's is not from the code, and says so.
                    { H(PileTables.LapLongitudinal), "ACI 318-25 §25.4.2.3, §25.5.2.1 Class B (f'c 30, fy 420): blank = 48d to 19 mm, 60d from 20 mm" },
                    { H(PileTables.LapSpiral), "ACI 318-25 §13.4.4.1.1(e) Class B, min. 48d §25.7.3.6 (f'c 30, fy 420): blank = 48d to 19 mm, 60d from 20 mm" },
                    { H(PileTables.BundleLapStagger), "EN 1992-1-1 §8.9.3(3): 1.3 laps. ACI 318-25 §25.6.1.7: one lap. A blank lap is 20 % longer for 3 bars, §25.6.1.5" },
                    { H(PileTables.LapRing), "Not from the code: blank = 48d, as a spiral under 20 mm; a welded ring takes its weld" },
                    { H(PileTables.RoundAsCode), "BS 8666: cut lengths up to the next 25 mm, dimensions to 5 mm. Cleared: cut lengths up to the next mm, dimensions as worked out" },
                    { H(PileTables.Cover), "The engineer; a pile type may give its own" },
                    { H(PileTables.Projection), "Above pile cut-off, excluding embedment. Blank uses ACI 318-25 tension development length (Ld). Enter 0 for none, or a number in d or mm." },
                    { H(PileTables.BottomCover), "The engineer; a pile type may give its own; blank = 75 mm" },
                    { H(PileTables.MinClearSpacing), "At 100 mm, laps allow 80 mm with aggregate up to 20 mm. Other limits apply everywhere." },
                    // A new project's 100 mm and the code's minimum, each with its source (#1635 -7967481323, -7967496042).
                    { H(PileTables.Embedment), "Min. 75 mm: IBC 2018 §1810.3.11. Default 100 mm: CRSI pile caps guide, 4 in. for concrete piles" },
                    { "Spiral and rings 75 mm from head", "ACI MNL-66(20), FND-150 item 9. Cleared: they start at the pile head" },
                    { H(PileTables.SpiralIntoCap), "Off: the spiral and rings stop at the pile head. On: they go on round the bars in the cap" },
                    { H(PileTables.SpiralIntoCapLength), "Above pile cut-off; blank = 75 mm below the bars' ends" },
                    { H(PileTables.BarsPastZoneChange), "Default: the design drawing's zone end" },
                    { H(PileTables.AddedBarsStart), "Default is the zone top. At lower cage start extends matching bars only." },
                    { H(PileTables.BarPastSizeChange), "Lap: the larger bar's, ACI 318-19 §25.5.2.2. Smaller: the designer decides, §25.4.1.1" },
                    { H(PileTables.StockLength), "The supplier" },
                    { H(PileTables.MaxLiftedCageLength), "The crane; blank = the stock length" },
                    { H(PileTables.FullStockBars), "The detailer" },
                    { H(PileTables.DetailingReference), "Checks each pile's cage and warns; no bar changes" },
                    // #1132's: who decides, and what a blank takes.
                    { H(PileTables.ConcreteGrade), "The engineer" },
                    { H(PileTables.Slump), "The engineer" },
                    { H(PileTables.MaxAggregateSize), "Leave blank to keep the minimum clear spacing at laps." },
                    { H(PileTables.ShowLapSections), "Show the tightest gap where spacing fails or the bar count changes within a lap." },
                    { H(PileTables.SteelGrade), "The engineer" },
                    { H(PileTables.OverCasting), "Blank = 1000 mm" },
                    { H(PileTables.PositionTolerance), "The engineer; blank = 75 mm" },
                    { H(PileTables.VerticalityTolerance), "The engineer; blank = 75, for 1:75" },
                    { H(PileTables.ConcreteTests), "The engineer" },
                    { H(PileTables.CslTubeDiameter), "The engineer; blank = 50 mm" },
                    { H(PileTables.CslAboveCutOff), "Blank = 1000 mm" },
                    { H(PileTables.SpacerFewest), "The detailer; blank = 4" },
                    { H(PileTables.SpacerSpacing), "The detailer; blank = 2400 mm" },
                };
                Assert.Equal(sources.OrderBy(p => p.Key, StringComparer.Ordinal),
                             Sources(sections).Where(p => p.Value != string.Empty).OrderBy(p => p.Key, StringComparer.Ordinal));
            });
        }

        [Fact]
        public void Settings_shows_the_steel_density_and_the_bar_mass_first_in_Design_and_code()
        {
            // #1024, the owner's «المعادلة الدقيقة»: the density, then the formula, as v26's bar-mass line (review-v26.html:209-212).
            // The value, unit and formula are written here, not taken from the code under test.
            WithWindow(Reader.Of(RebarXTables.All.Select(t => Example.Table(t.TableId))), (content, form) =>
            {
                Panel body = Body(content, RebarXContent.SettingsPage);
                TableView settings = Child<TableView>(body);
                form.Controls.Add(body);
                IntPtr made = form.Handle;
                DataGridView design = Sections(settings)[0];
                Assert.Equal("Design and code", design.AccessibleName);

                DataGridViewRow density = design.Rows[0];
                Assert.Equal(RebarXSettings.DensityLabel, density.Cells["Column"].Value);
                Assert.Equal("7850", density.Cells["Value"].Value);
                Assert.Equal("kg/m\u00B3", density.Cells["Unit"].Value);
                Assert.Equal(RebarXSettings.DensitySource, density.Cells["Source"].Value);

                DataGridViewRow mass = design.Rows[1];
                Assert.Equal(RebarXSettings.MassLabel, mass.Cells["Column"].Value);
                Assert.Equal("\u03C1 \u00D7 \u03C0 \u00D7 (d / 1000)\u00B2 / 4", mass.Cells["Value"].Value);
                Assert.Equal("kg/m", mass.Cells["Unit"].Value);
                // The formula's source names the density and unit the row above shows, the core's own, in the ruled words.
                Assert.Equal("Steel density " + density.Cells["Value"].Value + " " + density.Cells["Unit"].Value
                             + " times the bar's nominal area; d in mm", mass.Cells["Source"].Value);
            });
        }

        [Fact]
        public void A_blank_Settings_option_shows_the_choice_RebarX_takes_in_italics()
        {
            // #1022's review, MUST 1: the reading takes choice 0 for a blank option (PileInput.Option), so the record shows it.
            TableSnapshot blank = Example.Settings(Sheet.Row(12000, 60, 60, 60, 100, 75));
            var tables = RebarXTables.All.Select(t => t.TableId == PileTables.Settings ? blank : Example.Table(t.TableId));
            WithWindow(Reader.Of(tables), (content, form) =>
            {
                Panel body = Body(content, RebarXContent.SettingsPage);
                TableView settings = Child<TableView>(body);
                form.Controls.Add(body);
                IntPtr made = form.Handle;
                DataGridView table = Grid(settings);
                List<DataGridView> sections = Descendants(settings).OfType<DataGridView>().Where(g => g != table).ToList();
                // Each option's choice numbered 0 (the core's enums, mbi.rebarx.core/Inputs.cs), in its words: the
                // expectation is written here, not taken from the code under test (#1054's gate, tests MUST-2).
                string H(string core) => RebarXTables.HeaderOf(PileTables.Settings, core);
                var expected = new Dictionary<string, string>
                {
                    { H(PileTables.BarPastSizeChange), "Larger" },
                    { H(PileTables.AddedBarsStart), "At zone top" },
                    { H(PileTables.LapClearSpacing), "Pair as one bar" },
                    { H(PileTables.RingDistribution), "From top with bottom ring" },
                    { H(PileTables.SpiralEndTurns), "One and a half" },
                    { H(PileTables.SpiralAtCageJoint), "Lap" },
                    { H(PileTables.FullStockBars), "From top" },
                    { H(PileTables.DetailingReference), "ACI 318-25" },
                    { H(PileTables.BarShapeReference), "BS 8666:2020" },     // a new project's (#1555 -7963703376)
                    { H(PileTables.KeyPlanPiles), "Type" },
                    { H(PileTables.BarsPastZoneChange), "None" },
                    { H(PileTables.BundleLapStagger), "1.3 laps" },
                    { H(PileTables.TestPileTitle), "TEST PILE TYPE <type>" },
                    { H(PileTables.SettingOutPiles), "Key plan piles" },
                    { H(PileTables.CoordinateGrid), "WGS 84 / UTM zone 38N" },
                    { "Section profile", "Standard" },
                    { "Elevation profile", "Standard" },
                    { "Ring labels", "B - Group matching zones" },
                };
                // The box beside the code (#1556) is an option too: blank, it is ticked, as the reading takes it.
                Assert.Equal("d", Row(sections, H(PileTables.Projection)).Cells["Unit"].Value);
                Assert.True((bool)Assert.IsAssignableFrom<DataGridViewCheckBoxCell>(Row(sections, "Spiral and rings 75 mm from head").Cells["Value"]).Value);
                var cap = Row(sections, H(PileTables.SpiralIntoCap));
                Assert.False((bool)Assert.IsAssignableFrom<DataGridViewCheckBoxCell>(cap.Cells["Value"]).Value);
                Assert.True(string.IsNullOrEmpty(cap.Cells["Unit"].Value as string));
                Assert.Equal("mm", Row(sections, H(PileTables.SpiralIntoCapLength)).Cells["Unit"].Value);
                var switches = Column(sections[3]).Skip(1).ToList();
                foreach (string header in switches)
                {
                    var cell = Assert.IsAssignableFrom<DataGridViewCheckBoxCell>(Row(sections, header).Cells["Value"]);
                    Assert.Equal(!header.EndsWith(" leader", StringComparison.Ordinal), cell.Value);
                }
                foreach (string header in Column(sections[4]).Skip(2))
                {
                    var cell = Assert.IsAssignableFrom<DataGridViewCheckBoxCell>(Row(sections, header).Cells["Value"]);
                    Assert.Equal(header == "Elevation spiral leader" || header == "Elevation ring leader", cell.Value);
                    switches.Add(header);
                }
                Assert.Equal(expected.Keys.Concat(switches).Concat(new[] { H(PileTables.RoundAsCode), H(PileTables.ShowLapSections), H(PileTables.SpiralIntoCap), "Spiral and rings 75 mm from head", H(PileTables.ProjectionUnit) }).OrderBy(k => k, StringComparer.Ordinal),
                             RebarXTables.BlankChoices(PileTables.Settings).Select(c => c.Key).OrderBy(k => k, StringComparer.Ordinal));
                DataGridViewCell box = sections.SelectMany(g => g.Rows.Cast<DataGridViewRow>())
                                               .Single(r => string.Equals(r.Cells["Column"].Value as string, H(PileTables.RoundAsCode), StringComparison.Ordinal))
                                               .Cells["Value"];
                Assert.IsAssignableFrom<DataGridViewCheckBoxCell>(box);
                Assert.Equal(true, box.Value);
                var lapBox = Row(sections, H(PileTables.ShowLapSections)).Cells["Value"];
                Assert.IsAssignableFrom<DataGridViewCheckBoxCell>(lapBox);
                Assert.Equal(true, lapBox.Value);
                foreach (KeyValuePair<string, string> option in expected)
                {
                    DataGridViewRow row = sections.SelectMany(g => g.Rows.Cast<DataGridViewRow>())
                                                  .Single(r => string.Equals(r.Cells["Column"].Value as string, option.Key, StringComparison.Ordinal));
                    DataGridViewCell value = row.Cells["Value"];
                    Assert.Equal(option.Value, value.Value);
                    Assert.True(value.Style.Font.Italic, option.Key);
                    // Unit holds each choice, and the dot after it, with no-break spaces (#1504).
                    Assert.DoesNotContain(option.Value, ((string)row.Cells["Unit"].Value).Replace((char)0xA0, ' ').Split(new[] { " · " }, StringSplitOptions.None));
                }
            });
        }

        [Fact]
        public void Settings_words_are_in_sentence_case_and_show_no_internal_code()
        {
            // #1022 -7883720469: no rule id or issue number reaches users; the lines and Sources start with a capital.
            IEnumerable<string> words = RebarXSettings.Sections.SelectMany(s => new[] { s.Title, s.Description }
                .Concat(s.Rows.Select(r => r.Source)).Concat(s.Rows.Select(r => r.Label))).Where(w => w != null);
            foreach (string word in words)
            {
                Assert.DoesNotMatch(InternalCode, word);
                Assert.True(char.IsUpper(word[0]), word);
            }
        }

        // An internal code: an issue number (#296), or the project's ids, one or two capitals, an optional dash and capital,
        // then one or two digits as a whole word: rules (K-03), rulings (B1, D1), plan steps (R4), design items (S7, W-S5),
        // versions (V-1). A standard's name (ACI 318-19, BS 8666:2005, MNL-66) and a clause (25.5.2.1) are not codes.
        private const string InternalCode = @"#\d|\b[A-Z]{1,2}(-[A-Z]{1,2})?-?\d{1,2}\b";

        [Theory]
        [InlineData("The engineer (ruling B1)")]
        [InlineData("Decided in R4 step 1b")]
        [InlineData("As W-S5 says")]
        [InlineData("Rule K-03")]
        [InlineData("Design item S7")]
        [InlineData("Concept V-1")]
        [InlineData("Words pending #296")]
        public void The_internal_code_guard_catches_the_project_s_ids(string words)
        {
            Assert.Matches(InternalCode, words);
        }

        [Theory]
        [InlineData("ACI 318-19 Table 25.5.2.1 and §25.7.3.6")]
        [InlineData("BS 8666:2005")]
        [InlineData("Default: MNL-66 drilled pier detail")]
        [InlineData("The engineer; at least 300 mm")]
        // A section's line, which cites ACI 315R-18's part (#1291 Q4).
        [InlineData("What the engineer sets from the code, the specification and the design drawings. ACI 315R-18, Part A.")]
        // The verticality tolerance's (#1132).
        [InlineData("The engineer; blank = 75, for 1:75")]
        public void The_internal_code_guard_lets_a_standard_s_name_through(string words)
        {
            Assert.DoesNotMatch(InternalCode, words);
        }

        [Fact]
        public void Every_Settings_column_shows_once_in_the_sections()
        {
            List<string> shown = RebarXSettings.Sections.SelectMany(s => s.Rows).Where(r => !r.IsFixed)
                .SelectMany(r => new[] { r.Header, r.UnitHeader }).Where(h => h != null).ToList();
            Assert.Equal(shown.Count, shown.Distinct(StringComparer.OrdinalIgnoreCase).Count());
            Assert.Equal(RebarXTables.Settings.Columns.Select(c => c.Header).OrderBy(h => h, StringComparer.Ordinal),
                         shown.OrderBy(h => h, StringComparer.Ordinal));
        }

        // ---- Bar schedule (R4 step 2d, #1097) ----

        private static readonly WorkbookRef Book = new WorkbookRef("wb-1", "Piles.xlsx");

        // The moment of the press: fixed, so the stamp is the same at each run.
        private static readonly DateTimeOffset Pressed = new DateTimeOffset(2026, 12, 21, 0, 0, 0, TimeSpan.Zero);

        [Fact]
        public void BbsTable_has_BbsSchedules_columns_in_order_with_their_types_and_formats()
        {
            TableSchema schema = BbsTable.Schema;
            Assert.Equal(("RebarX_BBS", "RebarX_BBS", "RebarX BBS"), (schema.TableId, schema.DefaultName, schema.Layout.SheetName));
            Assert.Equal(new[] { "Bar mark" }, schema.KeyHeaders);
            Assert.Equal(BbsSchedule.Columns.Count, schema.Columns.Count);
            for (int i = 0; i < BbsSchedule.Columns.Count; i++)
            {
                ResultColumn written = BbsSchedule.Columns[i];
                ColumnSpec read = schema.Columns[i];
                Assert.Equal(written.Header, read.Header);
                Assert.Equal(written.Kind == ResultColumnKind.Number ? ColumnType.Number : ColumnType.Text, read.Type);
                // A text column has none: its "@" is the write's alone.
                Assert.Equal(written.Kind == ResultColumnKind.Number ? written.NumberFormat : null, read.NumberFormat);
                Assert.False(read.Required, read.Header);
            }
            // The same, typed here and not read from the code: the twelve columns' formats as the sheet shows them.
            Assert.Equal(new[] { null, null, null, "0", "0", "0", "0", null, "0", "0", "0.00", "0.0" }, schema.Columns.Select(c => c.NumberFormat));
        }

        [Fact]
        public void Bar_schedule_shows_the_BBS_read_in_one_table_with_no_caption()
        {
            TableSnapshot schedule = WindowContentTests.ExampleSchedule();
            WithWindow(Reader.Of(RebarXTables.All.Select(t => Example.Table(t.TableId)).Concat(new[] { schedule })), (content, form) =>
            {
                Panel body = Body(content, RebarXContent.SchedulePage);
                form.Controls.Add(body);
                IntPtr made = form.Handle;
                Assert.Equal(DockStyle.Fill, body.Dock);
                TableView view = Child<TableView>(body);
                Assert.Equal(DockStyle.Fill, view.Dock);
                Assert.Null(view.Caption);
                Assert.False(view.ShowsEmpty);
                DataGridView grid = Grid(view);
                Assert.Equal(schedule.Rows.Count, grid.RowCount);
                // Each row's values are the read's, column by column; the first bar is the first type's first mark.
                for (int r = 0; r < schedule.Rows.Count; r++)
                {
                    foreach (ResultColumn column in BbsSchedule.Columns)
                        Assert.Equal(schedule.Rows[r][column.Header], grid.Rows[r].Cells[column.Header].Value);
                }
                Assert.Equal(CellValue.FromText("P1-01"), grid.Rows[0].Cells["Bar mark"].Value);
            });
        }

        [Fact]
        public void Bar_schedule_without_the_BBS_table_says_it_is_not_in_this_workbook()
        {
            WithWindow(Reader.Of(RebarXTables.All.Select(t => Example.Table(t.TableId))), (content, form) =>
            {
                Panel body = Body(content, RebarXContent.SchedulePage);
                TableView view = Child<TableView>(body);
                form.Controls.Add(body);
                IntPtr made = form.Handle;
                Assert.True(view.ShowsEmpty);
                Assert.Equal(0, Grid(view).RowCount);
                string words = RebarXContent.Unread(BbsTable.Schema, ReadResult.Fail(WriteOutcome.Missing, null));
                Assert.Equal("The table RebarX_BBS is not in this workbook.", words);
                Assert.Contains(words, Descendants(view).OfType<Label>().Select(l => l.Text));
            });
        }

        [Fact]
        public void A_written_Calculate_refills_Bar_schedule_with_the_new_rows()
        {
            // The sheet holds one bar from an earlier press; this press writes the example's schedule over it.
            var reader = Reader.Of(RebarXTables.All.Select(t => Example.Table(t.TableId)).Concat(new[] { OneBar() }));
            var sheets = new WrittenSheets(reader);
            WithWindow(context => new RebarXContent(context, reader, sheets, TextHasher.Instance, Book, () => Pressed), (content, form) =>
            {
                Panel body = Body(content, RebarXContent.SchedulePage);
                form.Controls.Add(body);
                IntPtr made = form.Handle;
                TableView before = Child<TableView>(body);
                Assert.Equal(1, Grid(before).RowCount);

                Assert.True(Assert.Single(content.Content.StatusItems).Place.Press());

                TableView after = Child<TableView>(body);
                Assert.True(before.IsDisposed);
                int rows = WindowContentTests.ExampleSchedule().Rows.Count;
                Assert.Equal(rows, Grid(after).RowCount);
                Assert.Equal(rows, content.Content.Page(RebarXContent.SchedulePage).Count);
            });
        }

        [Fact]
        public void Bar_schedule_takes_no_data_even_with_a_store()
        {
            // Calculate's output (#1097 -7917307686 and its correction -7917315912): no Add above the table, no «*» row under it.
            RebarXEditingTests.Store store = StoreWithSchedule();
            WithWindow(context => new RebarXContent(context, store.Counted, hasher: TextHasher.Instance, workbook: Book, store: store), (content, form) =>
            {
                TableView schedule = Open(content, form, RebarXContent.SchedulePage);
                Assert.False(schedule.ShowsEmpty);
                Assert.DoesNotContain(Descendants(schedule).OfType<Button>(), b => b.Name == "table.add");
                Assert.False(schedule.ShowNewRowLine);

                // The same store makes an input table take data: the schedule's own rule keeps it out.
                TableView piles = Open(content, form, RebarXContent.PilesPage);
                Assert.True(piles.ShowNewRowLine);
                Assert.Contains(Descendants(piles).OfType<Button>(), b => b.Name == "table.add");
            });
        }

        [Fact]
        public void A_value_typed_in_Bar_schedule_is_written_nowhere()
        {
            // The view is never joined to the edits (#1097 -7917307686): with no words for an Add or a «*» row, the test above
            // cannot see that, so a value is typed into it, and no store is called.
            RebarXEditingTests.Store store = StoreWithSchedule();
            WithWindow(context => new RebarXContent(context, store.Counted, hasher: TextHasher.Instance, workbook: Book, store: store), (content, form) =>
            {
                TableEditor grid = Open(content, form, RebarXContent.SchedulePage).Controls.OfType<TableEditor>().Single();
                RebarXEditingTests.Type(grid, 0, "Mass", "1");
                Application.DoEvents();
                Assert.Equal(0, store.Tables.Calls);
            });
        }

        [Fact]
        public void Recognize_again_reads_Bar_schedule_again_with_a_store()
        {
            // In Excel the module always gives the host's store (#1285), and Recognize then reads the ten tables through the
            // service: the schedule is read again on that path too, and the page counts the new read (#1416's gate, tests
            // SHOULD-2).
            RebarXEditingTests.Store store = StoreWithSchedule();
            WithWindow(context => new RebarXContent(context, store.Counted, hasher: TextHasher.Instance, workbook: Book, store: store), (content, form) =>
            {
                int reads = store.Counted.ReadsOf(BbsTable.Schema.TableId);
                IReadOnlyList<IReadOnlyList<CellValue>> rows = BbsSchedule.Of(PileInput.Read(Example.Workbook())).Table.Rows;
                Assert.Equal(rows.Count, content.Content.Page(RebarXContent.SchedulePage).Count);

                // The sheet's schedule changes outside the window: its last row is gone.
                store.Tables.Remove(BbsTable.Schema.TableId);
                store.Tables.Add(BbsTable.Schema.TableId, BbsTable.Schema.DefaultName, Sheet.HeaderRow,
                                 BbsTable.Schema.Columns.Select(c => c.Header).ToArray(), rows.Take(rows.Count - 1));
                RecognizeAgain(content, RebarXContent.SchedulePage);

                Assert.Equal(reads + 1, store.Counted.ReadsOf(BbsTable.Schema.TableId));
                Assert.Equal(rows.Count - 1, content.Content.Page(RebarXContent.SchedulePage).Count);
            });
        }

        // #1377 task 3 (Q2 A; the sheet's rows 8, 9 and 21): in the window, each header shows its unit after its words, and a
        // number column's header stands on the right over its numbers. A unit is the schema's (RebarXTables), From–to's is its
        // Length's, and a result's is the owner's answer on #1378 (-7945365417): masses in kg, a zone's lengths in mm. A list
        // column (SetList) keeps its unit. Each column keeps its words as its name, as Excel's headers do.
        [Fact]
        public void Each_tables_headers_show_their_units_and_a_number_columns_header_stands_on_the_right()
        {
            WithWindow(Reader.Of(RebarXTables.All.Select(t => Example.Table(t.TableId))), (content, form) =>
            {
                DataGridView piles = Grid(Open(content, form, RebarXContent.PilesPage));
                EveryUnit(piles);
                Heads(piles, new[] { "Pile", "Type" },
                      "Easting (m)", "Northing (m)", "Cut-off (m)", "Toe (m)");
                Assert.IsType<DataGridViewComboBoxColumn>(piles.Columns["Type"]);
                form.Controls.Clear();

                DataGridView types = Grid(Open(content, form, RebarXContent.PileTypesPage));
                EveryUnit(types);
                Heads(types, new[] { "Type", RebarXResults.Checks },
                      "Diameter (mm)", "Cover (mm)", "Cage length (mm)", "Pile count", "Bottom cover (mm)",
                      "Mass per pile (kg)", "Mass (kg)");
                form.Controls.Clear();

                Panel cage = Body(content, RebarXContent.CagePage);
                form.Controls.Add(cage);
                IntPtr made = form.Handle;
                Dictionary<string, DataGridView> zones = CageTables(cage).Select(Grid)
                    .ToDictionary(g => ((TableEditor)g).Schema.TableId, StringComparer.Ordinal);
                foreach (DataGridView zone in zones.Values)
                {
                    EveryUnit(zone);
                    // No. names a zone, so its header is on the left as its values are (#1694).
                    Heads(zone, new[] { "Type", "No." }, "Length (mm)", RebarXDerived.SpanHeader + " (mm)", "Bar (mm)");
                    Assert.IsType<DataGridViewComboBoxColumn>(zone.Columns["Bar"]);
                }
                Heads(zones[PileTables.Longitudinal], new string[0], "Count", "Clear spacing (mm)");
                Heads(zones[PileTables.Spiral], new string[0], "Pitch (mm)", "Turns", "Spiral length (mm)", "Bars");
                Heads(zones[PileTables.Rings], new string[0], "Spacing (mm)", "Rings", "Cut length (mm)");
            });
        }

        // Each named column's header in the grid, found by its name, the header's own words: the words alone and on the left
        // for the names in left; for each of right's, the header shown, its unit after its words, on the right.
        private static void Heads(DataGridView grid, string[] left, params string[] right)
        {
            foreach (string words in left)
            {
                DataGridViewColumn column = grid.Columns[words];
                Assert.True(column != null, words);
                Assert.Equal(words, column.HeaderText);
                Assert.Equal(DataGridViewContentAlignment.MiddleLeft, column.HeaderCell.InheritedStyle.Alignment);
            }
            foreach (string shown in right)
            {
                int unit = shown.EndsWith(")", StringComparison.Ordinal) ? shown.LastIndexOf(" (", StringComparison.Ordinal) : -1;
                string words = unit < 0 ? shown : shown.Substring(0, unit);
                DataGridViewColumn column = grid.Columns[words];
                Assert.True(column != null, words);
                Assert.Equal(shown, column.HeaderText);
                Assert.Equal(DataGridViewContentAlignment.MiddleRight, column.HeaderCell.InheritedStyle.Alignment);
            }
        }

        // Every column of the grid's table shows its own unit after its words, and only that (ColumnSpec.Unit, #310 answer 2).
        private static void EveryUnit(DataGridView grid)
        {
            foreach (ColumnSpec spec in ((TableEditor)grid).Schema.Columns)
                Assert.Equal(spec.Unit == null ? spec.Header : spec.Header + " (" + spec.Unit + ")", grid.Columns[spec.Header].HeaderText);
        }

        // The editing rig's store, which holds the example's ten tables, with the example's schedule as Calculate wrote it.
        private static RebarXEditingTests.Store StoreWithSchedule()
        {
            var store = new RebarXEditingTests.Store();
            store.Tables.Add(BbsTable.Schema.TableId, BbsTable.Schema.DefaultName, Sheet.HeaderRow,
                             BbsTable.Schema.Columns.Select(c => c.Header).ToArray(),
                             BbsSchedule.Of(PileInput.Read(Example.Workbook())).Table.Rows);
            return store;
        }

        // A page's one table, in the form, with every handle made.
        private static TableView Open(RebarXContent content, Form form, string pageId)
        {
            Panel body = Body(content, pageId);
            form.Controls.Add(body);
            IntPtr made = form.Handle;
            TableView view = Child<TableView>(body);
            IntPtr own = view.Handle;
            return view;
        }

        // RebarX_BBS with one bar, as an earlier press left it.
        private static TableSnapshot OneBar() =>
            Sheet.Read(BbsTable.Schema, Sheet.Row("P1", "P1-01", "H25", 24, 20, 480, 18000, "00", null, null, null, 1234.5));

        private static string[] Column(DataGridView grid) =>
            grid.Rows.Cast<DataGridViewRow>().Select(r => (string)r.Cells["Column"].Value).ToArray();

        // The record's grids, one per section in its order, under a Settings view. TableView.Record is the platform's own
        // internal, so they are found as the tests above find them, over the table's own grid.
        private static List<DataGridView> Sections(TableView settings) =>
            Descendants(settings).OfType<DataGridView>().Where(g => g != Grid(settings)).ToList();

        // A record row by the words in its Column cell.
        private static DataGridViewRow Row(IReadOnlyList<DataGridView> sections, string label) =>
            sections.SelectMany(g => g.Rows.Cast<DataGridViewRow>())
                     .Single(r => string.Equals((string)r.Cells["Column"].Value, label, StringComparison.Ordinal));

        // Each record row's Source, by the words in its Column cell.
        private static Dictionary<string, string> Sources(IReadOnlyList<DataGridView> sections) =>
            sections.SelectMany(g => g.Rows.Cast<DataGridViewRow>())
                     .ToDictionary(r => (string)r.Cells["Column"].Value, r => (string)r.Cells["Source"].Value, StringComparer.Ordinal);

        // What a Settings record owes the table it is made from: every column is a row of one section alone, the fixed rows
        // (the steel's density, the bar mass and the code's minimum lap) are the rows that are no column's, and each row shows its own column's value from the table's one row.
        private static void EveryColumnOnce(TableView settings)
        {
            DataGridView table = Grid(settings);
            string[] columns = RebarXTables.Settings.Columns.Select(c => c.Header).ToArray();
            List<DataGridView> sections = Sections(settings);
            List<string> rows = sections.SelectMany(Column).ToList();
            string unitHeader = RebarXTables.HeaderOf(PileTables.Settings, PileTables.ProjectionUnit);
            var projection = Row(sections, RebarXTables.HeaderOf(PileTables.Settings, PileTables.Projection));
            var unit = Assert.IsAssignableFrom<DataGridViewComboBoxCell>(projection.Cells["Unit"]);
            Assert.Equal(new[] { "d", "mm" }, unit.Items.Cast<string>());
            rows.Add(unitHeader);
            Assert.Equal(new[] { RebarXSettings.DensityLabel, RebarXSettings.MassLabel, "Minimum lap" },
                         rows.Where(r => !columns.Contains(r, StringComparer.OrdinalIgnoreCase)));
            Assert.Equal(columns.OrderBy(h => h, StringComparer.Ordinal),
                         rows.Where(r => columns.Contains(r, StringComparer.OrdinalIgnoreCase)).OrderBy(h => h, StringComparer.Ordinal));
            foreach (string header in columns)
            {
                string shown = table.Rows[0].Cells[header].FormattedValue as string ?? string.Empty;
                if (header == unitHeader)
                {
                    Assert.Equal(string.IsNullOrEmpty(shown) ? "d" : shown, unit.Value);
                    continue;
                }
                object value = Row(sections, header).Cells["Value"].Value;
                // A TRUE or FALSE column is a box (#1556): ticked for the table's TRUE.
                if (value is bool ticked) Assert.Equal(shown, ticked ? "TRUE" : "FALSE");
                else Assert.Equal(shown, value);
            }
        }

        private static DataGridView Grid(TableView view) => view.Controls.OfType<DataGridView>().Single();

        // The style a cell is drawn in. The editor raises DataGridView's CellFormatting first and then sets its own look
        // on the same arguments (TableEditor.OnCellFormatting), so the arguments the event saw hold the whole style.
        private static DataGridViewCellStyle Formatted(DataGridViewCell cell)
        {
            DataGridViewCellFormattingEventArgs formatted = null;
            DataGridViewCellFormattingEventHandler capture = (s, e) => formatted = e;
            cell.DataGridView.CellFormatting += capture;
            try { Assert.IsType<string>(cell.FormattedValue); }
            finally { cell.DataGridView.CellFormatting -= capture; }
            return Assert.IsType<DataGridViewCellFormattingEventArgs>(formatted).CellStyle;
        }

        // A page's body as the window gets it from the content (RebarXContent.CreatePageBody): the container the window
        // keeps, which holds the page's tables and, above them, the page's legend line.
        private static Panel Body(RebarXContent content, string pageId) => Assert.IsType<PageBody>(content.CreatePageBody(pageId));

        // The one control a container holds. A page's body also holds the page's legend line, and Cage's its row of pile types
        // (#1299 part c), which are not counted.
        private static T Child<T>(Control container) where T : Control =>
            Assert.IsType<T>(Assert.Single(container.Controls.Cast<Control>(), c => !(c is FlowLayoutPanel) && !(c is ChoiceRow)));

        // A page's legend line (#1377 Q1 A), in the page's body beside its tables.
        private static FlowLayoutPanel Legend(Control body) => Assert.Single(body.Controls.OfType<FlowLayoutPanel>());

        // The legend's words, as its labels read in their order.
        private static string Words(Control legend) => string.Concat(legend.Controls.Cast<Control>().Select(c => c.Text));

        // A control's own Visible, set or not: the getter reads false for every control of a form never shown.
        private static bool VisibleSet(Control control) =>
            (bool)typeof(Control).GetMethod("GetState", BindingFlags.NonPublic | BindingFlags.Instance, null, new[] { typeof(int) }, null)
                                 .Invoke(control, new object[] { 0x2 });

        // A control's top in one of its ancestors.
        private static int TopIn(Control control, Control ancestor)
        {
            int top = 0;
            for (Control c = control; c != ancestor; c = c.Parent) top += c.Top;
            return top;
        }

        // Cage's stack of its three zone tables, in the page that scrolls.
        private static TableLayoutPanel CageStack(Control body) => Child<TableLayoutPanel>(Scroll(body));

        // The part of Cage's body that scrolls (PageBody.MakeScroll).
        private static Panel Scroll(Control body) =>
            Assert.Single(body.Controls.OfType<Panel>(), p => !(p is FlowLayoutPanel) && !(p is ChoiceRow));

        // Cage's three zone tables, in the order its page stacks them.
        private static TableView[] CageTables(Control body)
        {
            TableLayoutPanel stack = CageStack(body);
            return Enumerable.Range(0, 3).Select(row => Assert.IsType<TableView>(stack.GetControlFromPosition(0, row))).ToArray();
        }

        // The Piles table with one pile, as a workbook holds it after the example's 24 were cut to one.
        private static TableSnapshot OnePile() => Sheet.Read(RebarXTables.Piles, Sheet.Row("P1", "P1", 1000, 2000, -2.5, -20.575, null, null, "PC1"));

        // Presses Recognize again on a page, as the window does.
        private static void RecognizeAgain(RebarXContent content, string pageId) =>
            Press(Assert.Single(content.Content.Page(pageId).OtherActions));

        // Presses a page's action as the window does: the place holds the action, and a press runs its job.
        private static void Press(PageAction action) =>
            Assert.True(new ButtonSlot(ButtonScope.Fixed, action.Id, null, action.Action).Press());

        // RebarX's content over a window's view whose handle is never made, with a form, never shown, for the page's body.
        private static void WithWindow(ITableReader reader, Action<RebarXContent, Form> act) =>
            WithWindow(context => new RebarXContent(context, reader), act);

        // The same, with the content made as the test makes it over the window's side.
        private static void WithWindow(Func<IShellContext, RebarXContent> make, Action<RebarXContent, Form> act)
        {
            using (var owner = new Form { ShowInTaskbar = false })
            using (var window = new ShellWindow(new WindowApi(), owner.Handle, 600, 400))
            using (var view = new WindowView(window, WindowTheme.Contrast(), new FrameApi()))
            using (var content = make(new Context(view)))
            using (var form = new Form { ShowInTaskbar = false, Size = new Size(800, 400) })
                act(content, form);
        }

        private static IEnumerable<Control> Descendants(Control parent)
        {
            foreach (Control child in parent.Controls)
            {
                yield return child;
                foreach (Control grandchild in Descendants(child)) yield return grandchild;
            }
        }

        /// <summary>The window's side of RebarX's content, as the gallery's: its tables are the view's.</summary>
        private sealed class Context : IShellContext
        {
            private readonly WindowView _view;

            public Context(WindowView view)
            {
                _view = view;
            }

            public IWorkbookInfo Workbook => null;
            public IShellDispatcher Dispatcher => null;
            public IDialogs Dialogs => null;
            public IModuleLog Log => null;
            public void Redraw() { }
            public TableView CreateTable(TableSchema schema) => _view.CreateTable(schema);
            // The canvas is named in full: a using of mbi.platform.drawing would make the file's Label (the control's)
            // ambiguous with the scene's.
            public mbi.platform.drawing.DrawingCanvas CreateCanvas(string caption) =>
                new mbi.platform.drawing.DrawingCanvas { AccessibleName = caption };
            public ChoiceRow CreateChoiceRow(string label) => _view.CreateChoiceRow(label);
        }

        /// <summary>A workbook's tables by id; a table it does not hold is missing.</summary>
        private sealed class Reader : ITableReader
        {
            private readonly Dictionary<string, TableSnapshot> _tables = new Dictionary<string, TableSnapshot>(StringComparer.Ordinal);

            public static Reader Of(IEnumerable<TableSnapshot> tables)
            {
                var reader = new Reader();
                reader.Add(tables);
                return reader;
            }

            /// <summary>
            /// The tables as the workbook holds them now: each given takes the place of the one of its id, and the rest stay.
            /// </summary>
            public void Add(IEnumerable<TableSnapshot> tables)
            {
                foreach (TableSnapshot table in tables) _tables[table.TableId] = table;
            }

            /// <summary>The workbook without a table.</summary>
            public void Clear() => _tables.Clear();

            public ReadResult Read(TableSchema schema)
            {
                TableSnapshot found;
                return _tables.TryGetValue(schema.TableId, out found) ? ReadResult.Of(found) : ReadResult.Fail(WriteOutcome.Missing, null);
            }
        }

        /// <summary>
        /// The host's result sheets over the reader's workbook: each write puts the set's RebarX_BBS table in it, as Excel holds
        /// it then, and is Written.
        /// </summary>
        private sealed class WrittenSheets : IResultSheets
        {
            private readonly Reader _workbook;

            public WrittenSheets(Reader workbook)
            {
                _workbook = workbook;
            }

            public ResultSheetsWrite Write(WorkbookRef workbook, ResultSheetSet set, string inputFingerprint, ResultSheetAgreements agreed)
            {
                _workbook.Add(new[] { WindowContentTests.ScheduleOf(set) });
                return ResultSheetsWrite.Written(new[]
                {
                    new WrittenResultSheet(RebarXBbs.SheetName, created: true, isDiverted: false, outputFingerprint: new string('b', 64),
                                           droppedTables: null, changedTables: null, pageSetupApplied: false),
                });
            }
        }

        /// <summary>The host's tables: each workbook asked for, and a reader that holds the Piles table.</summary>
        private sealed class Tables : IWorkbookTables
        {
            public List<WorkbookRef> Asked { get; } = new List<WorkbookRef>();

            public ITableReader ReaderFor(WorkbookRef workbook)
            {
                Asked.Add(workbook);
                return Reader.Of(new[] { Example.Table(PileTables.Piles) });
            }
        }

        private sealed class Shell : IShell
        {
            public List<(IShellContentFactory Factory, WorkbookRef Workbook)> Opens { get; } = new List<(IShellContentFactory, WorkbookRef)>();

            public void OpenOrActivate(IShellContentFactory factory, WorkbookRef workbook) => Opens.Add((factory, workbook));
        }

        private sealed class Host : IModuleHost
        {
            private readonly IWorkbookTables _tables;

            public Host(IShell shell, IWorkbookTables tables)
            {
                Shell = shell;
                _tables = tables;
            }

            public IModuleLog Log => null;
            public IDialogs Dialogs => null;
            public IUiDispatcher Ui => null;
            public CancellationToken ShutdownToken => CancellationToken.None;
            public Version HostVersion { get; } = new Version(1, 0, 1, 0);
            public IShell Shell { get; }

            public bool TryGetService<T>(out T service) where T : class
            {
                service = _tables as T;
                return service != null;
            }
        }

        /// <summary>The window's native calls, none of which a window never shown makes.</summary>
        private sealed class WindowApi : IShellWindowApi
        {
            private static readonly MonitorInfo Screen = new MonitorInfo(new Rectangle(0, 0, 1920, 1080), new Rectangle(0, 0, 1920, 1040), 96, true);

            public int DpiOf(IntPtr hwnd) => 96;
            public bool TryGetPlacement(IntPtr hwnd, out Rectangle normal, out bool maximized)
            {
                normal = Rectangle.Empty;
                maximized = false;
                return false;
            }
            public bool SetPlacement(IntPtr hwnd, Rectangle normal) => true;
            public void SetBounds(IntPtr hwnd, Rectangle bounds) { }
            public IReadOnlyList<MonitorInfo> Monitors() => new[] { Screen };
            public MonitorInfo MonitorOf(IntPtr hwnd) => Screen;
            public Point PrimaryWorkAreaOrigin() => Point.Empty;
            public bool IsWindow(IntPtr hwnd) => true;
            public void Restore(IntPtr hwnd) { }
            public IntPtr Foreground() => IntPtr.Zero;
            public void Activate(IntPtr hwnd) { }

            public IDisposable RouteKeys(Control window) => new NoRoute();

            private sealed class NoRoute : IDisposable
            {
                public void Dispose() { }
            }
        }

        private sealed class FrameApi : IWindowFrameApi
        {
            public IntPtr DefWindowProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam) => IntPtr.Zero;
            public int ResizeFrameHeight(IntPtr hwnd) => 8;
            public int ResizeFrameWidth(IntPtr hwnd) => 8;
            public int ResizeCornerWidth(IntPtr hwnd) => 20;
            public bool IsMaximized(IntPtr hwnd) => false;
            public void FrameChanged(IntPtr hwnd) { }
            public bool SetEdgeColour(IntPtr hwnd, Color colour) => true;
            public bool SetCorner(IntPtr hwnd) => true;
            public void SystemCommand(IntPtr hwnd, int command) { }
            public void TrackNonClientLeave(IntPtr hwnd) { }
            public void SetExplorerLook(IntPtr hwnd, bool on, bool dark) { }
            public bool AnimatesClientArea() => false;
        }
    }
}
