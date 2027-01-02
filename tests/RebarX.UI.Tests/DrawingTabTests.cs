using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using mbi.rebarx.pages;
using System.Windows.Forms;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.platform.window;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.rebarx.ui.drawing;
using mbi.window.core;
using Xunit;
using DrawingCanvas = mbi.platform.drawing.DrawingCanvas;
using PlaceKeepingPanel = mbi.platform.drawing.PlaceKeepingPanel;
using Label = System.Windows.Forms.Label;
using Scene = mbi.platform.drawing.Scene;

namespace RebarX.UI.Tests
{
    /// <summary>
    /// The side pane's Drawing tab of RebarX's window (T6b of #1167, #1196): the tab in the tree, and its body, a list of the
    /// drawn pile types and the chosen type's elevation and sections, one canvas each. No window is shown: the canvases are
    /// made by a context of the test's own, as PageBodyTests' context makes them, and never drawn.
    /// </summary>
    public class DrawingTabTests
    {
        private sealed class FolderProbe : ISheetExport
        {
            public void OnWindow(Action action) => action();
            public FolderResult Result;
            public Func<RebarXSheets, string, bool> Allowed = (_, _) => true;
            public readonly List<string> Asked = new();
            public bool Can(RebarXSheets sheets, string mark) => Allowed(sheets, mark);
            public string WhyNot(RebarXSheets sheets, string mark) => null;
            public string Run(bool cad, RebarXSheets sheets, string mark, string name, Func<bool> alive) => throw new NotSupportedException();
            public IDisposable After(int ms, Action action) => throw new NotSupportedException();
            public Task<FolderResult> Folder(RebarXSheets sheets, string mark, string name, bool apart, Action<string> progress,
                System.Threading.CancellationToken stop)
            {
                Asked.Add(mark);
                return Task.FromResult(Result);
            }
        }

        /// <summary>A type with no drawing still exports the pile layout sheet, alone or with the project; with no layout either, nothing runs.</summary>
        [Fact]
        public void The_folder_export_runs_for_the_layout_sheet_alone()
        {
            RebarXSheets Site(params object[][] piles)
            {
                var book = Example.Workbook(Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P4", 1200, 75, null, 4)), Sheet.Read(RebarXTables.Piles, piles));
                return RebarXSheets.Of(RebarXRead.Of(RebarXTables.All.ToDictionary(t => t, t => ReadResult.Of(book.Tables[t.TableId])), TextHasher.Instance));
            }
            string[] Asked(RebarXSheets sheets)
            {
                var probe = new FolderProbe { Allowed = RebarXExport.CanExport };
                foreach (string mark in new[] { "P4", null })
                    new mbi.rebarx.pages.SheetExport().Write(probe, sheets, mark, "Bridge", default, _ => { }, () => { }).GetAwaiter().GetResult();
                return probe.Asked.ToArray();
            }
            Assert.False(RebarXExport.CanExport(Site(Sheet.Row("A", "P4", 1, 2)), "P4"));
            Assert.Equal(new[] { "P4", null }, Asked(Site(Sheet.Row("A", "P4", 1, 2))));
            Assert.Empty(Asked(Site(Sheet.Row("A", "P4"))));
        }

        [Theory]
        [InlineData(9, false)]
        [InlineData(9, true)]
        [InlineData(0, true)]
        public void Folder_notice_has_the_right_tone_and_stays_closed(int count, bool skip)
        {
            string skipped = skip ? "RebarX skipped P2." : "";
            string kept = count > 0 ? "1 file is still in the folder." : "";
            string details = string.Join(Environment.NewLine, new[] { skipped, kept }.Where(s => s.Length > 0));
            var result = new FolderResult(count, "Out", skipped, kept);
            using var content = Content(new Context(), Reader.Of(TwoTypes()));
            WindowPage Page() => content.Content.Page(RebarXContent.PilesPage);
            void Export()
            {
                var sheets = RebarXSheets.Of(RebarXRead.Of(content.Reads, TextHasher.Instance));
                content.Folder.Write(new FolderProbe { Result = result }, sheets, null, "Bridge", default,
                    _ => RecognizeAgain(content), () => { }).GetAwaiter().GetResult();
            }
            Export();
            var notice = Assert.Single(Page().Banners, b => b.Text == details);
            Assert.Equal(skip ? BannerKind.Warning : BannerKind.Info, notice.Kind);
            // A cancelled export keeps the notice of the one before.
            var exported = result;
            result = null;
            Export();
            Assert.Contains(Page().Banners, b => b.Text == details);
            Assert.Contains(content.Content.Page(RebarXContent.CagePage).Banners, b => b.Id == notice.Id);
            // One × closes it on every page at once, and for good.
            Assert.True(Page().Close(notice.Id));
            Assert.DoesNotContain(content.Content.Page(RebarXContent.CagePage).Banners, b => b.Id == notice.Id);
            RecognizeAgain(content);
            Export();
            Assert.DoesNotContain(Page().Banners, b => b.Id == notice.Id);
            Assert.DoesNotContain(content.Content.Page(RebarXContent.CagePage).Banners, b => b.Id == notice.Id);
            result = exported;
            Export();
            Assert.Contains(Page().Banners, b => b.Text == details);
        }

        [Fact]
        public void Export_follows_the_selected_type()
        {
            using var content = Content(new Context(), Reader.Of(TwoTypes()));
            using var body = Body(content);
            PageAction Export() => content.Content.Groups.Single().Elements.Single().Pages
                .First(page => page.OpensWithTab == RebarXDrawingTab.TabId).Export;
            Assert.Equal("Export P1", Export().Label);
            Picker(body).SelectedItem = "P2";
            Assert.Equal("Export P2", Export().Label);
            Assert.Equal(new[] { "Export P2", "Export all pile types", "Export PDF", "Export CAD (DWG + DXF)" },
                Export().Alternatives.Select(a => a.Label));
        }

        [Fact]
        public void The_tree_has_the_Drawing_tab_and_the_input_pages_open_with_it()
        {
            using (var content = new RebarXContent(null, Reader.Of(RebarXTables.All.Select(t => Example.Table(t.TableId)))))
            {
                SideTab tab = Assert.Single(content.Content.Tabs);
                Assert.Equal(("rebarx.drawing", "Drawing", true), (tab.Id, tab.Title, tab.IsActive));
                Assert.Empty(tab.Buttons);
                WindowPage[] pages = content.Content.Groups.Single().Elements.Single().Pages.ToArray();
                Assert.Equal(new[] { "rebarx.drawing", "rebarx.drawing", "rebarx.drawing", null, "rebarx.drawing", null, null }, pages.Select(p => p.OpensWithTab));
                Assert.Equal(new[] { RebarXContent.PileTypesPage, RebarXContent.CagePage, RebarXContent.PilesPage,
                                     RebarXContent.PileCapsPage, "title-block", RebarXContent.SchedulePage, RebarXContent.SettingsPage }, pages.Select(p => p.Id));
            }

            // The first open, with no element, has no tab.
            using (var content = new RebarXContent(null, new Reader()))
            {
                Assert.Empty(content.Content.Tabs);
                Assert.All(content.Content.Groups.Single().Elements.Single().Pages, p => Assert.Null(p.OpensWithTab));
            }
        }

        [Fact]
        public void The_Drawing_tab_shows_the_first_types_elevation_and_its_sections()
        {
            var context = new Context();
            using (var content = Content(context, Reader.Of(RebarXTables.All.Select(t => Example.Table(t.TableId)))))
            using (Panel body = Body(content))
            {
                PileTypeDrawing expected = Assert.Single(Expected(Example.Workbook()).Types);
                Assert.NotEmpty(expected.Sections);
                Assert.Equal(DockStyle.Fill, body.Dock);
                Assert.True(body.AutoScroll);
                // a click on a canvas half scrolled out keeps the pane where it is (#1288)
                Assert.IsType<PlaceKeepingPanel>(body);

                ComboBox picker = Picker(body);
                Assert.Equal(ComboBoxStyle.DropDownList, picker.DropDownStyle);
                Assert.Equal("Pile type", picker.AccessibleName);
                Assert.Equal(new[] { "P1" }, picker.Items.Cast<string>());
                Assert.Equal("P1", picker.SelectedItem);
                Assert.Empty(body.Controls.OfType<Label>());

                AssertDraws(expected, Canvases(body));
                // The list is on top, the canvases under it; the elevation is the tallest.
                Assert.Same(picker, Shown(body).First());
                DrawingCanvas[] canvases = Canvases(body);
                Assert.All(canvases.Skip(1), c => Assert.True(canvases[0].Height > c.Height));
                Assert.Equal(canvases.Select(c => c.AccessibleName), context.Captions);
                // in the pane, the wheel scrolls the pane and Ctrl+wheel zooms (the owner, 2026-12-21, #1288 Q1)
                Assert.All(canvases, c => Assert.False(c.PlainWheelZooms));
            }
        }

        [Fact]
        public void Choosing_a_type_draws_that_type()
        {
            using (var content = Content(new Context(), Reader.Of(TwoTypes())))
            using (Panel body = Body(content))
            {
                PileDrawings expected = Expected(Sheet.Workbook(TwoTypes().ToArray()));
                Assert.Equal(new[] { "P1", "P2" }, expected.Types.Select(t => t.Mark));
                // P2's one spiral zone gives it fewer sections than P1, so its section canvases are made again.
                Assert.NotEqual(expected.Types[0].Sections.Count, expected.Types[1].Sections.Count);
                ComboBox picker = Picker(body);
                Assert.Equal(new[] { "P1", "P2" }, picker.Items.Cast<string>());
                AssertDraws(expected.Types[0], Canvases(body));
                DrawingCanvas[] before = Canvases(body);

                picker.SelectedIndex = 1;

                AssertDraws(expected.Types[1], Canvases(body));
                Assert.Same(before[0], Canvases(body)[0]);
                Assert.All(before.Skip(1), c => Assert.True(c.IsDisposed));

                picker.SelectedIndex = 0;
                AssertDraws(expected.Types[0], Canvases(body));
            }
        }

        [Fact]
        public void A_type_left_out_is_listed_with_its_reason_and_not_offered()
        {
            // P2's rings stand no further apart than their bar's size: they run into each other, the one stop (#1839).
            TableSnapshot[] tables = TwoTypes(p2RingSpacing: 16).ToArray();
            PileDrawings expected = Expected(Sheet.Workbook(tables));
            PileLeftOut left = Assert.Single(expected.LeftOut);
            Assert.Equal(("P2", PileLeftOutReason.BarsCollide), (left.Mark, left.Reason));

            using (var content = Content(new Context(), Reader.Of(tables)))
            using (Panel body = Body(content))
            {
                Assert.Equal(new[] { "P1" }, Picker(body).Items.Cast<string>());
                Label label = Assert.Single(body.Controls.OfType<Label>());
                Assert.Equal("Not drawn: P2 (bars run into each other)", label.Text);
                // Under the list, above the canvases.
                Assert.Equal(1, Array.IndexOf(Shown(body), label));
                AssertDraws(expected.Types.Single(), Canvases(body));
            }
        }

        [Theory]
        [InlineData(WriteOutcome.Busy, "Spiral zones could not be read while Excel was busy. Choose Recognize again.")]
        [InlineData(WriteOutcome.Failed, "Spiral zones could not be read. Choose Recognize again.")]
        public void A_refused_table_draws_nothing_and_says_so(WriteOutcome outcome, string expected)
        {
            var reader = Reader.Of(RebarXTables.All.Select(t => Example.Table(t.TableId)));
            reader.Refuse(RebarXTables.SpiralZones, outcome);
            using (var content = Content(new Context(), reader))
            using (Panel body = Body(content))
                AssertNothingDrawn(body, expected);
        }

        [Fact]
        public void A_refused_block_table_draws_nothing()
        {
            // Calculate and the result columns read the seven pile tables alone (#1598); a sheet's blocks print Parties,
            // Revisions and References as well, so a refusal of any of them still stops the drawing.
            foreach (TableSchema block in RebarXTables.All.Except(RebarXTables.BbsTables))
            {
                var reader = Reader.Of(RebarXTables.All.Select(t => Example.Table(t.TableId)));
                reader.Refuse(block, WriteOutcome.Busy);
                using (var content = Content(new Context(), reader))
                using (Panel body = Body(content))
                    AssertNothingDrawn(body, RebarXTables.Words(block.TableId) + " could not be read while Excel was busy. Choose Recognize again.");
            }
        }

        // The tab's own catch holds a failure past the core read the results give it, such as a core that throws, or its
        // drawing (#1607's gate, tests SHOULD-4).
        [Fact]
        public void Reads_that_lack_a_table_still_say_which_one_was_refused()
        {
            var reads = new Dictionary<TableSchema, ReadResult> { [RebarXTables.SpiralZones] = ReadResult.Fail(WriteOutcome.Busy, null) };
            using (var tab = new RebarXDrawingTab(new Context(), r => null))
            using (Panel body = Assert.IsAssignableFrom<Panel>(tab.CreateBody(reads)))
                AssertNothingDrawn(body, "Spiral zones could not be read while Excel was busy. Choose Recognize again.");
        }

        [Fact]
        public void A_failure_the_tab_meets_is_logged_by_type_and_draws_nothing()
        {
            var context = new Context();
            var book = Example.Workbook();
            IReadOnlyDictionary<TableSchema, ReadResult> reads =
                RebarXTables.All.ToDictionary(schema => schema, schema => ReadResult.Of(book.Tables[schema.TableId]));
            using (var tab = new RebarXDrawingTab(context, r => throw new InvalidOperationException(ThrowingHasher.Message)))
            using (Panel body = Assert.IsAssignableFrom<Panel>(tab.CreateBody(reads)))
            {
                AssertNothingDrawn(body, "RebarX could not draw the pile types. The log has the cause.");
                Assert.Equal(new[] { "RebarX could not draw the pile types (InvalidOperationException)." }, context.Warnings);
            }
        }

        [Fact]
        public void No_type_drawn_draws_nothing_and_says_so()
        {
            // Every table is there, but Pile types holds no row.
            var reader = Reader.Of(RebarXTables.All.Select(t => t == RebarXTables.PileTypes || t == RebarXTables.Piles ? Sheet.Read(t) : Example.Table(t.TableId)));
            using (var content = Content(new Context(), reader))
            using (Panel body = Body(content))
                AssertNothingDrawn(body);
        }

        [Fact]
        public void When_no_type_is_drawn_the_types_left_out_are_still_listed()
        {
            // P1's spiral turns run into each other, so nothing is drawn: the list still says why (#1357 -7913350717).
            TableSnapshot changed = Sheet.Read(RebarXTables.SpiralZones, Sheet.Row("P1", 1, 18000, 12, 12));
            TableSnapshot[] tables = RebarXTables.All.Select(t => t.TableId == changed.TableId ? changed : Example.Table(t.TableId)).ToArray();
            PileDrawings expected = Expected(Sheet.Workbook(tables));
            Assert.Empty(expected.Types);
            Assert.Equal(("P1", PileLeftOutReason.BarsCollide), (Assert.Single(expected.LeftOut).Mark, expected.LeftOut[0].Reason));

            using (var content = Content(new Context(), Reader.Of(tables)))
            using (Panel body = Body(content))
            {
                Assert.Equal("Not drawn: P1 (bars run into each other)", Assert.Single(Shown(body).OfType<Label>()).Text);
                Assert.Equal("Sheet 1", Assert.Single(Canvases(body)).AccessibleName);
                Assert.Empty(body.Controls.OfType<ComboBox>());
            }
        }

        [Fact]
        public void Blank_laps_take_the_codes_and_P1_is_drawn()
        {
            // #1357's other input: Settings' three laps left empty. Since #1368 each takes the code's lap, so P1 is drawn.
            TableSnapshot settings = Example.Settings(Sheet.Row(12000, null, null, null, 100, 75, "Larger",
                                                                "One lap above", "Pair as one bar", "From top with bottom ring",
                                                                "One and a half", true, "BS 8666:2005", "Type", null, null));
            TableSnapshot[] tables = RebarXTables.All.Select(t => t.TableId == settings.TableId ? settings : Example.Table(t.TableId)).ToArray();
            PileDrawings expected = Expected(Sheet.Workbook(tables));
            Assert.Empty(expected.LeftOut);
            using (var content = Content(new Context(), Reader.Of(tables)))
            using (Panel body = Body(content))
            {
                Assert.Equal(new[] { "P1" }, Picker(body).Items.Cast<string>());
                AssertDraws(Assert.Single(expected.Types), Canvases(body));
            }
        }

        [Fact]
        public void Two_types_left_out_and_none_drawn_are_listed_one_to_a_line_in_full()
        {
            // Neither type has a Diameter: P1 and P2 are both left out, with the longest reason.
            TableSnapshot[] tables = TwoTypes().Select(t => t.TableId != PileTables.Types ? t
                : Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 0, 75, 18000, 24), Sheet.Row("P2", null, 75, 12000, null))).ToArray();
            PileDrawings expected = Expected(Sheet.Workbook(tables));
            Assert.Empty(expected.Types);
            Assert.Equal(new[] { "P1", "P2" }, expected.LeftOut.Select(t => t.Mark));

            using (var content = Content(new Context(), Reader.Of(tables)))
            using (Panel body = Body(content))
            {
                // One line for each type (#1439), in the types' order, each tall enough for its words.
                Label[] lines = Shown(body).Take(2).Cast<Label>().ToArray();
                Assert.Equal(new[] { "Not drawn: P1 (needs a valid Diameter, Cover and Cage length)", "Not drawn: P2 (needs a valid Diameter, Cover and Cage length)" }, lines.Select(l => l.Text));
                Assert.All(lines, line => Assert.True(line.Height >= line.PreferredHeight, "height " + line.Height + " < preferred " + line.PreferredHeight));
                Assert.True(lines[1].Top >= lines[0].Bottom);
            }
        }

        // The coordinator's input of #1357 with the owner's rule of #1839: P1 without its spiral zones is drawn with the rest.
        [Fact]
        public void A_type_with_no_spiral_zone_is_drawn()
        {
            TableSnapshot changed = Sheet.Read(RebarXTables.SpiralZones);
            TableSnapshot[] tables = RebarXTables.All.Select(t => t.TableId == changed.TableId ? changed : Example.Table(t.TableId)).ToArray();
            PileDrawings expected = Expected(Sheet.Workbook(tables));

            using (var content = Content(new Context(), Reader.Of(tables)))
            using (Panel body = Body(content))
            {
                Assert.DoesNotContain(Shown(body).OfType<Label>(), l => l.Text.StartsWith("Not drawn", StringComparison.Ordinal));
                AssertDraws(expected.Types.Single(), Canvases(body));
            }
        }

        [Fact]
        public void An_exception_while_drawing_is_logged_by_type_and_draws_nothing()
        {
            var context = new Context();
            using (var content = new RebarXContent(context, Reader.Of(RebarXTables.All.Select(t => Example.Table(t.TableId))),
                                                   hasher: new ThrowingHasher()))
            using (Panel body = Body(content))
            {
                AssertNothingDrawn(body, "RebarX could not draw the pile types. The log has the cause.");
                // The hasher's failure is the core read's, which the results catch and log themselves (RebarXReads.ReadOf):
                // the tab shares that read, and draws nothing.
                Assert.Equal(new[] { "RebarX could not work out the results (InvalidOperationException)." }, context.Warnings);
            }
        }

        [Fact]
        public void Recognize_again_refills_the_tab_and_keeps_the_chosen_type()
        {
            var context = new Context();
            var reader = Reader.Of(TwoTypes());
            using (var content = Content(context, reader))
            using (Panel body = Body(content))
            {
                Picker(body).SelectedIndex = 1;
                DrawingCanvas[] before = Canvases(body);
                ComboBox pickerBefore = Picker(body);

                // P2's cage is cut shorter; P1 stays.
                reader.Add(TwoTypes(p2CageLength: 10000));
                RecognizeAgain(content);

                PileDrawings expected = Expected(Sheet.Workbook(TwoTypes(p2CageLength: 10000).ToArray()));
                Assert.Equal("P2", Picker(body).SelectedItem);
                AssertDraws(expected.Types[1], Canvases(body));
                // The list and the canvases are those the tab had (#1574, #1603).
                Assert.Equal(before, Canvases(body));
                Assert.Same(pickerBefore, Picker(body));
                Assert.False(pickerBefore.IsDisposed);
                Assert.Equal(2, context.Redraws); // The picker also changes the export label.

                // A chosen type no longer drawn gives the first.
                reader.Add(TwoTypes(p2RingSpacing: 16));
                RecognizeAgain(content);
                Assert.Equal("P1", Picker(body).SelectedItem);
                AssertDraws(Expected(Sheet.Workbook(TwoTypes(p2RingSpacing: 16).ToArray())).Types[0], Canvases(body));
            }
        }

        // #1574: a press on the list or on a view first moves the focus, which confirms a value left open in a table, and that
        // model change refills the tab inside the press. So a refill keeps the list and the views, with the view chosen: a
        // control made again in their place never saw the press begin (the press itself: Gallery.Tests' RebarXFirstPressTests).
        [Fact]
        public void A_refill_keeps_the_list_and_the_views_with_the_view_chosen()
        {
            var reader = Reader.Of(TwoTypes());
            using (var content = Content(new Context(), reader))
            using (Panel body = Body(content))
            {
                ComboBox picker = Picker(body);
                RadioButton[] views = Views(body);
                views[2].Checked = true;
                DrawingCanvas[] canvases = body.Controls.OfType<DrawingCanvas>().ToArray();

                // P2's cage is cut shorter; both types are drawn still.
                reader.Add(TwoTypes(p2CageLength: 10000));
                RecognizeAgain(content);

                // The canvases too, in the same order, so a press on a drawing is not lost either (#1603).
                Assert.Equal(canvases, body.Controls.OfType<DrawingCanvas>());
                Assert.All(canvases, c => Assert.False(c.IsDisposed));
                Assert.Same(picker, Picker(body));
                Assert.Equal(views, Views(body));
                Assert.All(views, v => Assert.False(v.IsDisposed));
                Assert.Equal((false, true), (views[0].Checked, views[2].Checked));
                Assert.Equal(new[] { "P1", "P2" }, picker.Items.Cast<string>());
                // Top to bottom as before: the list, the views, then the canvases.
                Assert.Equal(new Control[] { picker, views[0].Parent }, Shown(body).Take(2));

                // The list takes the reads' marks: P2 is left out, so it holds P1 alone, and the reason shows between it and the views.
                reader.Add(TwoTypes(p2RingSpacing: 16));
                RecognizeAgain(content);
                Assert.Same(picker, Picker(body));
                Assert.Equal(new[] { "P1" }, picker.Items.Cast<string>());
                Assert.Equal("P1", picker.SelectedItem);
                Assert.Equal("Not drawn: P2 (bars run into each other)", Assert.IsType<Label>(Shown(body)[1]).Text);
                Assert.Same(views[0].Parent, Shown(body)[2]);
                Assert.True(views[2].Checked);
            }
        }

        // As before #1574: with nothing drawn the list and the views go, and when types are drawn again the tab shows them anew,
        // on the elevation and sections.
        [Fact]
        public void Nothing_drawn_takes_the_list_and_the_views_and_types_drawn_again_start_on_the_drawings()
        {
            var reader = Reader.Of(TwoTypes());
            using (var content = Content(new Context(), reader))
            using (Panel body = Body(content))
            {
                ComboBox picker = Picker(body);
                RadioButton[] views = Views(body);
                views[2].Checked = true;

                // Pile types holds no row.
                reader.Add(new[] { Sheet.Read(RebarXTables.PileTypes), Sheet.Read(RebarXTables.Piles) });
                RecognizeAgain(content);
                AssertNothingDrawn(body);
                Assert.True(picker.IsDisposed);
                Assert.All(views, v => Assert.True(v.IsDisposed));

                reader.Add(TwoTypes());
                RecognizeAgain(content);
                Assert.NotSame(picker, Picker(body));
                Assert.Equal((true, false), (Views(body)[0].Checked, Views(body)[2].Checked));
                Assert.Equal(new[] { "P1", "P2" }, Picker(body).Items.Cast<string>());
            }
        }

        [Fact]
        public void Inside_a_held_press_the_export_and_the_click_ask_about_the_type_the_body_shows() => OnSta(() =>
        {
            // A press on the elevation sheet in the order Windows makes it (#1574): the view takes the focus with the button down, a value
            // left open is confirmed and the reads change, the view takes the capture, the click checks it, and the capture
            // ends. The change leaves P2 out, the type shown. Until the press is over the body shows P2, so the export and the
            // click ask for P2's sheet in the reads that draw it, and no "no elevation sheet" is logged (#1605's gate). Then P1, on
            // The elevation sheet.
            var reader = Reader.Of(TwoTypes());
            var context = new Context();
            using (var content = Content(context, reader))
            using (var form = new Form { StartPosition = FormStartPosition.Manual, Location = new System.Drawing.Point(-20000, -20000), ShowInTaskbar = false })
            {
                Panel body = Body(content);
                form.Controls.Add(body);
                form.Show();
                ComboBox picker = Picker(body);
                picker.SelectedItem = "P2";
                RadioButton sheet = Views(body)[2];
                PageAction export = content.Content.Groups.Single().Elements.Single().Pages
                    .First(page => page.OpensWithTab == RebarXDrawingTab.TabId).Export;
                try
                {
                    LeftButton(down: true);
                    Assert.True(sheet.Focus());
                    reader.Add(TwoTypes(p2RingSpacing: 16));
                    RecognizeAgain(content);
                    sheet.Capture = true;
                    Assert.Equal(("P2", mbi.window.core.ButtonState.Active),
                                 (picker.SelectedItem, new ButtonSlot(ButtonScope.Fixed, export.Id, null, export.Action).State));
                    sheet.Checked = true;
                    LeftButton(down: false);
                    sheet.Capture = false;
                }
                finally
                {
                    LeftButton(down: false);
                }
                Application.DoEvents();

                Assert.Empty(context.Warnings);
                Assert.Equal(new[] { "P1" }, picker.Items.Cast<string>());
                Assert.Equal("P1", picker.SelectedItem);
                Assert.True(sheet.Checked);
                Assert.False(sheet.IsDisposed);
            }
        });

        // A press on the sections sheet holds a change as a press on the elevation sheet does (#1574's hold, #1521's view). The change leaves P2 out,
        // the type shown, whose sections sheet the view shows. Until the press is over the body shows P2 and its view of the sections sheet;
        // then P1, which has no sections sheet, on its elevation sheet in its place.
        // The bar schedule's view, for P2 holds it too, and stays chosen for P1 (#2549).
        [Theory]
        [InlineData(2)]
        [InlineData(3)]
        public void A_press_on_Sheet_3_holds_a_change_until_it_ends(int pressed) => OnSta(() =>
        {
            var reader = Reader.Of(TwoTypes(fourCuts: true));
            var context = new Context();
            using (var content = Content(context, reader))
            using (var form = new Form { StartPosition = FormStartPosition.Manual, Location = new System.Drawing.Point(-20000, -20000), ShowInTaskbar = false })
            {
                Panel body = Body(content);
                form.Controls.Add(body);
                form.Show();
                ComboBox picker = Picker(body);
                picker.SelectedItem = "P2";
                RadioButton view = Views(body)[pressed + 1];
                Assert.Equal(pressed == 2 ? "Sheet 5" : "Sheet 6", view.Text);
                try
                {
                    LeftButton(down: true);
                    Assert.True(view.Focus());
                    reader.Add(TwoTypes(p2RingSpacing: 16, fourCuts: true));
                    RecognizeAgain(content);
                    view.Capture = true;
                    Assert.Equal(new[] { "P1", "P2" }, picker.Items.Cast<string>());
                    Assert.False(view.IsDisposed);
                    view.Checked = true;
                    LeftButton(down: false);
                    view.Capture = false;
                }
                finally
                {
                    LeftButton(down: false);
                }
                Application.DoEvents();

                Assert.Empty(context.Warnings);
                Assert.Equal(new[] { "P1" }, picker.Items.Cast<string>());
                Assert.Equal(pressed == 2, view.IsDisposed);
                Assert.Equal(new[] { false, false, pressed == 2, pressed == 3 }, Views(body).Select(v => v.Checked));
            }
        });

        // A press on the sections sheet whose change keeps the type's sections sheet ends on the sections sheet (#1574's hold, #1521's view; #1597's
        // requirements review): the views are kept, the sections sheet stays chosen, and once the press is over the body shows the
        // sections sheet of the reads the change brought.
        [Fact]
        public void A_press_on_Sheet_3_ends_on_it_where_the_change_keeps_the_sections_sheet() => OnSta(() =>
        {
            IEnumerable<TableSnapshot> changed = TwoTypes(p2CageLength: 12500, fourCuts: true);
            Assert.NotEqual(Sheet3OfP2(TwoTypes(fourCuts: true)).Version, Sheet3OfP2(changed).Version);
            var reader = Reader.Of(TwoTypes(fourCuts: true));
            var context = new Context();
            using (var content = Content(context, reader))
            using (var form = new Form { StartPosition = FormStartPosition.Manual, Location = new System.Drawing.Point(-20000, -20000), ShowInTaskbar = false })
            {
                Panel body = Body(content);
                form.Controls.Add(body);
                form.Show();
                ComboBox picker = Picker(body);
                picker.SelectedItem = "P2";
                RadioButton sections = Views(body)[3];
                try
                {
                    LeftButton(down: true);
                    Assert.True(sections.Focus());
                    reader.Add(changed);
                    RecognizeAgain(content);
                    sections.Capture = true;
                    sections.Checked = true;
                    LeftButton(down: false);
                    sections.Capture = false;
                }
                finally
                {
                    LeftButton(down: false);
                }
                Application.DoEvents();

                Assert.Empty(context.Warnings);
                Assert.Equal(new[] { "P1", "P2" }, picker.Items.Cast<string>());
                Assert.Same(sections, Views(body)[3]);
                Assert.Equal(new[] { false, false, false, true, false }, Views(body).Select(view => view.Checked));
                AssertSame(Sheet3OfP2(changed), Sheet3Shown(body));
            }
        });

        // A refill with the sections sheet chosen, whose change keeps the type's sections sheet, stays on the sections sheet and shows the sections
        // sheet of the new reads (#1574's kept views, #1521's view; #1597's requirements review).
        [Fact]
        public void A_refill_on_Sheet_3_stays_on_it_where_the_change_keeps_the_sections_sheet() => OnSta(() =>
        {
            IEnumerable<TableSnapshot> changed = TwoTypes(p2CageLength: 12500, fourCuts: true);
            var reader = Reader.Of(TwoTypes(fourCuts: true));
            var context = new Context();
            using (var content = Content(context, reader))
            using (var form = new Form { StartPosition = FormStartPosition.Manual, Location = new System.Drawing.Point(-20000, -20000), ShowInTaskbar = false })
            {
                Panel body = Body(content);
                form.Controls.Add(body);
                form.Show();
                ComboBox picker = Picker(body);
                picker.SelectedItem = "P2";
                RadioButton sections = Views(body)[3];
                sections.Checked = true;
                AssertSame(Sheet3OfP2(TwoTypes(fourCuts: true)), Sheet3Shown(body));

                reader.Add(changed);
                RecognizeAgain(content);
                Application.DoEvents();

                Assert.Empty(context.Warnings);
                Assert.Equal(new[] { "P1", "P2" }, picker.Items.Cast<string>());
                Assert.Same(sections, Views(body)[3]);
                Assert.Equal(new[] { false, false, false, true, false }, Views(body).Select(view => view.Checked));
                AssertSame(Sheet3OfP2(changed), Sheet3Shown(body));
            }
        });

        // A press holds a change, and the window lets the body go inside the press: the view's capture change comes inside
        // the body's Dispose, and the press's end makes no canvas in the body going (#1605's gate).
        [Fact]
        public void A_press_whose_body_the_window_lets_go_makes_no_canvas() => OnSta(() =>
        {
            var reader = Reader.Of(TwoTypes());
            var context = new Context();
            using (var content = Content(context, reader))
            using (var form = new Form { StartPosition = FormStartPosition.Manual, Location = new System.Drawing.Point(-20000, -20000), ShowInTaskbar = false })
            {
                Panel body = Body(content);
                form.Controls.Add(body);
                form.Show();
                RadioButton sheet = Views(body)[2];
                int made;
                try
                {
                    LeftButton(down: true);
                    Assert.True(sheet.Focus());
                    reader.Add(TwoTypes(p2RingSpacing: 16));
                    RecognizeAgain(content);
                    sheet.Capture = true;
                    made = context.Captions.Count;
                    body.Dispose();
                }
                finally
                {
                    LeftButton(down: false);
                }
                Application.DoEvents();

                Assert.True(body.IsDisposed);
                Assert.Equal(made, context.Captions.Count);
                Assert.Empty(context.Warnings);
            }
        });

        // A press on a section holds a change that takes the section away: its type has fewer sections, or nothing is drawn. The
        // section goes as its own press ends, and nothing is thrown (#1603).
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_section_the_change_takes_away_goes_once_its_press_ends(bool nothingDrawn) => OnSta(() =>
        {
            var reader = Reader.Of(TwoTypes(twoSpirals: true));
            var context = new Context();
            using (var content = Content(context, reader))
            using (var form = new Form { StartPosition = FormStartPosition.Manual, Location = new System.Drawing.Point(-20000, -20000), ShowInTaskbar = false })
            {
                Panel body = Body(content);
                form.Controls.Add(body);
                form.Show();
                Picker(body).SelectedItem = "P2";
                DrawingCanvas section = Canvases(body).Last();
                int before = Canvases(body).Length;
                try
                {
                    LeftButton(down: true);
                    Assert.True(section.Focus());
                    reader.Add(nothingDrawn ? new[] { Sheet.Read(RebarXTables.PileTypes), Sheet.Read(RebarXTables.Piles) } : TwoTypes());
                    RecognizeAgain(content);
                    Assert.False(section.IsDisposed);
                    Assert.Equal(before, Canvases(body).Length);
                    section.Capture = true;
                    section.Capture = false;
                }
                finally
                {
                    LeftButton(down: false);
                }
                Application.DoEvents();

                Assert.True(section.IsDisposed);
                if (nothingDrawn) AssertNothingDrawn(body);
                else
                {
                    Assert.True(Canvases(body).Length < before);
                    AssertDraws(Expected(Sheet.Workbook(TwoTypes().ToArray())).Types[1], Canvases(body));
                }
                Assert.Empty(context.Warnings);
            }
        });

        // A pane scrolled down to a section stays there when a value changes, as its drawings stay (#1603).
        [Fact]
        public void A_refill_keeps_the_panes_place() => OnSta(() =>
        {
            var reader = Reader.Of(TwoTypes());
            using (var content = Content(new Context(), reader))
            using (var form = new Form { StartPosition = FormStartPosition.Manual, Location = new System.Drawing.Point(-20000, -20000), ShowInTaskbar = false })
            {
                Panel body = Body(content);
                form.Controls.Add(body);
                form.Show();
                body.AutoScrollPosition = new System.Drawing.Point(0, 200);
                Assert.Equal(-200, body.AutoScrollPosition.Y);

                reader.Add(TwoTypes(p2CageLength: 10000));
                RecognizeAgain(content);
                Application.DoEvents();

                Assert.Equal(-200, body.AutoScrollPosition.Y);
            }
        });

        // A press holds a change that leaves P2 out. Before the press ends, a change outside it (the button reads up) draws P2
        // again. The press's end draws nothing over it: neither the reads it held, nor no reads at all (#1605's gate).
        [Fact]
        public void A_refill_outside_a_held_press_stays_when_the_press_ends() => OnSta(() =>
        {
            var reader = Reader.Of(TwoTypes());
            var context = new Context();
            using (var content = Content(context, reader))
            using (var form = new Form { StartPosition = FormStartPosition.Manual, Location = new System.Drawing.Point(-20000, -20000), ShowInTaskbar = false })
            {
                Panel body = Body(content);
                form.Controls.Add(body);
                form.Show();
                RadioButton sheet = Views(body)[2];
                try
                {
                    LeftButton(down: true);
                    Assert.True(sheet.Focus());
                    reader.Add(TwoTypes(p2RingSpacing: 16));
                    RecognizeAgain(content);
                    sheet.Capture = true;
                    Assert.Equal(new[] { "P1", "P2" }, Picker(body).Items.Cast<string>());
                    LeftButton(down: false);
                    reader.Add(TwoTypes(p2CageLength: 10000));
                    RecognizeAgain(content);
                    Assert.Equal(new[] { "P1", "P2" }, Picker(body).Items.Cast<string>());
                    sheet.Capture = false;
                }
                finally
                {
                    LeftButton(down: false);
                }
                Application.DoEvents();

                Assert.Equal(new[] { "P1", "P2" }, Picker(body).Items.Cast<string>());
                Assert.DoesNotContain(Shown(body).OfType<Label>(), l => l.Text.StartsWith("Not drawn", StringComparison.Ordinal));
                Assert.Empty(context.Warnings);
            }
        });

        [Theory]
        [InlineData(WriteOutcome.Busy)]
        [InlineData(WriteOutcome.Locked)]
        [InlineData(WriteOutcome.Failed)]
        public void A_refused_table_P1_does_not_need_still_draws_nothing(WriteOutcome refusal)
        {
            // Pile caps missing still lets P1 be drawn (the next test), so here the refusal alone stops the drawing.
            var reader = Reader.Of(RebarXTables.All.Select(t => Example.Table(t.TableId)));
            reader.Refuse(RebarXTables.PileCaps, refusal);
            using (var content = Content(new Context(), reader))
            using (Panel body = Body(content))
                AssertNothingDrawn(body, refusal == WriteOutcome.Busy
                    ? "Pile caps could not be read while Excel was busy. Choose Recognize again."
                    : "Pile caps could not be read. Choose Recognize again.");
        }

        [Fact]
        public void A_missing_table_is_not_a_refusal_and_the_rest_is_drawn()
        {
            TableSnapshot[] tables = RebarXTables.All.Where(t => t != RebarXTables.PileCaps).Select(t => Example.Table(t.TableId)).ToArray();
            using (var content = Content(new Context(), Reader.Of(tables)))
            using (Panel body = Body(content))
            {
                Assert.Equal(new[] { "P1" }, Picker(body).Items.Cast<string>());
                AssertDraws(Assert.Single(Expected(Sheet.Workbook(tables)).Types), Canvases(body));
            }
        }

        [Fact]
        public void A_host_without_a_hasher_draws_nothing_and_logs_nothing()
        {
            var context = new Context();
            using (var content = new RebarXContent(context, Reader.Of(RebarXTables.All.Select(t => Example.Table(t.TableId)))))
            using (Panel body = Body(content))
            {
                AssertNothingDrawn(body, "RebarX could not draw the pile types. The log has the cause.");
                Assert.Empty(context.Warnings);
                Assert.Empty(context.Captions);
            }
        }

        [Fact]
        public void Choosing_a_type_with_as_many_sections_keeps_the_canvases_and_names_them_for_it()
        {
            TableSnapshot[] tables = TwoTypes(twoSpirals: true).ToArray();
            using (var content = Content(new Context(), Reader.Of(tables)))
            using (Panel body = Body(content))
            {
                PileDrawings expected = Expected(Sheet.Workbook(tables));
                Assert.Equal(expected.Types[0].Sections.Count, expected.Types[1].Sections.Count);
                DrawingCanvas[] before = Canvases(body);

                Picker(body).SelectedIndex = 1;

                DrawingCanvas[] after = Canvases(body);
                Assert.Equal(before.Length, after.Length);
                for (int i = 0; i < before.Length; i++) Assert.Same(before[i], after[i]);
                AssertDraws(expected.Types[1], after);
            }
        }

        [Fact]
        public void A_type_whose_paint_failed_does_not_mark_the_next_type_failed()
        {
            using (var content = Content(new Context(), Reader.Of(TwoTypes(twoSpirals: true))))
            using (Panel body = Body(content))
            {
                DrawingCanvas[] before = Canvases(body);
                // The canvas says a paint failed, as it does when its renderer throws: it keeps the failure by the scene's
                // version, which both types of one read share.
                RaiseDrawFailed(before[0]);
                RaiseDrawFailed(before[2]);

                Picker(body).SelectedIndex = 1;

                DrawingCanvas[] after = Canvases(body);
                Assert.True(before[0].IsDisposed);
                Assert.True(before[2].IsDisposed);
                Assert.NotSame(before[0], after[0]);
                Assert.Same(before[1], after[1]);
                Assert.NotSame(before[2], after[2]);
                AssertDraws(Expected(Sheet.Workbook(TwoTypes(twoSpirals: true).ToArray())).Types[1], after);
                Assert.All(after, c => Assert.Null(c.Message));
                Assert.All(after, c => Assert.False(c.PlainWheelZooms));   // a canvas made again is set as the first (#1288)
            }
        }

        [Fact]
        public void A_failed_paint_logs_one_warning_with_the_types_row_and_the_exceptions_type()
        {
            var context = new Context();
            using (var content = Content(context, Reader.Of(TwoTypes())))
            using (Panel body = Body(content))
            {
                Picker(body).SelectedIndex = 1;
                Assert.Empty(context.Warnings);

                RaiseDrawFailed(Canvases(body)[0]);

                string warning = Assert.Single(context.Warnings);
                Assert.Equal("RebarX could not draw Pile types, row 2 (InvalidOperationException).", warning);
                Assert.DoesNotContain("paint", warning);
            }
        }

        [Fact]
        public void A_canvas_height_follows_the_DPI_the_window_gives_it()
        {
            using (var content = Content(new Context(), Reader.Of(RebarXTables.All.Select(t => Example.Table(t.TableId)))))
            using (Panel body = Body(content))
            {
                DrawingCanvas[] canvases = Canvases(body);
                int[] at96 = canvases.Select(c => c.Height).ToArray();
                Assert.Equal(480, at96[0]);
                Assert.All(at96.Skip(1), h => Assert.Equal(240, h));
                // A canvas redraws at a new DPI only once it has a handle; made here, never shown.
                foreach (DrawingCanvas canvas in canvases)
                {
                    IntPtr made = canvas.Handle;
                    canvas.ApplyDpi(192);
                }
                Assert.Equal(at96.Select(h => h * 2), canvases.Select(c => c.Height));
            }
        }

        [Fact]
        public void Recognize_after_the_window_disposed_the_body_makes_no_canvas()
        {
            var context = new Context();
            var reader = Reader.Of(RebarXTables.All.Select(t => Example.Table(t.TableId)));
            using (var content = Content(context, reader))
            {
                Panel body = Body(content);
                int made = context.Captions.Count;
                body.Dispose();

                RecognizeAgain(content);

                Assert.Equal(made, context.Captions.Count);
                Assert.Equal(1, context.Redraws);
            }
        }

        [Fact]
        public void Another_tab_id_has_no_body()
        {
            using (var content = Content(new Context(), Reader.Of(RebarXTables.All.Select(t => Example.Table(t.TableId)))))
            {
                Assert.Null(content.CreateTabBody("any"));
                Assert.Null(content.CreateTabBody(null));
                Assert.Null(content.CreateTabBody("Rebarx.Drawing"));
            }
        }

        // The drawings the tab must show, built from the workbook's tables as the core builds them.
        // Each scene's version is the inputs' fingerprint: the found tables' snapshot's, as the tab builds it.
        private static PileDrawings Expected(WorkbookSnapshot workbook) =>
            PileDrawings.Draw(PileSchedule.Build(PileInput.Read(workbook).Project), workbook.Fingerprint);

        // The example's tables with a second type, P2: 1000 mm across, its cage 12000 mm long unless given, one longitudinal,
        // one spiral and one ring zone, and two piles of its own.
        // With twoSpirals, P2's cage is shaped as P1's, so it has as many sections: a closer spiral pitch over its top 3000 mm,
        // then a wider one, and fewer longitudinal bars below 6000 mm. With fourCuts the spiral closes up again over its last
        // 3000 mm as well: four cuts, A to D, so P2's sections are on its sections sheet (#1521).
        private static IEnumerable<TableSnapshot> TwoTypes(int p2CageLength = 12000, int p2RingSpacing = 2500, bool twoSpirals = false,
                                                           bool fourCuts = false)
        {
            Dictionary<string, object[][]> rows = Example.Rows();
            object[][] p2Spiral = fourCuts
                ? new[] { Sheet.Row("P2", 1, 3000, 10, 100), Sheet.Row("P2", 2, p2CageLength - 6000, 10, 150), Sheet.Row("P2", 3, 3000, 10, 100) }
                : twoSpirals
                ? new[] { Sheet.Row("P2", 1, 3000, 10, 100), Sheet.Row("P2", 2, p2CageLength - 3000, 10, 150) }
                : new[] { Sheet.Row("P2", 1, p2CageLength, 10, 150) };
            yield return Sheet.Read(RebarXTables.PileTypes, rows[PileTables.Types].Concat(new[] { Sheet.Row("P2", 1000, 75, p2CageLength, null) }).ToArray());
            object[][] p2Longitudinal = twoSpirals || fourCuts
                ? new[] { Sheet.Row("P2", 1, 6000, 16, 20), Sheet.Row("P2", 2, p2CageLength - 6000, 8, 20) }
                : new[] { Sheet.Row("P2", 1, p2CageLength, 16, 20) };
            yield return Sheet.Read(RebarXTables.LongitudinalZones, rows[PileTables.Longitudinal].Concat(p2Longitudinal).ToArray());
            yield return Sheet.Read(RebarXTables.SpiralZones, rows[PileTables.Spiral].Concat(p2Spiral).ToArray());
            yield return Sheet.Read(RebarXTables.RingZones, rows[PileTables.Rings].Concat(new[] { Sheet.Row("P2", 1, p2CageLength, 16, p2RingSpacing) }).ToArray());
            yield return Sheet.Read(RebarXTables.Piles, rows[PileTables.Piles].Concat(new[]
            {
                Sheet.Row("Q1", "P2", 1100, 2100, -2.5, -14.575, null, null, "PC1"),
                Sheet.Row("Q2", "P2", 1110, 2100, -2.5, -14.575, null, null, "PC1"),
            }).ToArray());
            yield return Example.Table(PileTables.Settings);
            yield return Example.Table(PileTables.Caps);
        }

        private static RebarXContent Content(Context context, ITableReader reader) =>
            new RebarXContent(context, reader, hasher: TextHasher.Instance);

        private static Panel Body(RebarXContent content) => Assert.IsAssignableFrom<Panel>(content.CreateTabBody("rebarx.drawing"));

        // The body's controls from top to bottom: each docked to the top, the one in front lowest.
        private static Control[] Shown(Panel body) => body.Controls.Cast<Control>().Reverse().ToArray();

        private static ComboBox Picker(Panel body) => Assert.Single(body.Controls.OfType<ComboBox>());

        // The views, «Elevation and sections» then the layout, the elevation sheet, and the sections sheet after them while the type shown has a sections sheet.
        private static RadioButton[] Views(Panel body) =>
            body.Controls.Cast<Control>().Single(c => c.AccessibleName == "View").Controls.OfType<RadioButton>().ToArray();

        private static DrawingCanvas[] Canvases(Panel body) => Shown(body).OfType<DrawingCanvas>().ToArray();

        private static void AssertNothingDrawn(Panel body, string expected = null)
        {
            Control only = Assert.Single(body.Controls.Cast<Control>());
            Assert.Equal(expected ?? DrawingCanvas.EmptyText, Assert.IsType<Label>(only).Text);
        }

        // The canvases show the type: its elevation, then a section at each cut, each named and with the core's scene.
        private static void AssertDraws(PileTypeDrawing type, DrawingCanvas[] canvases)
        {
            Assert.Equal(1 + type.Sections.Count, canvases.Length);
            Assert.Equal(new[] { "Elevation, " + type.Mark }.Concat(type.Sections.Select(s =>
                            "Section " + s.Cut.Letter + ", " + type.Mark + (s.Cut.AtLap ? ", at lap" : ""))),
                         canvases.Select(c => c.AccessibleName));
            AssertSame(type.Elevation, canvases[0].Scene);
            Assert.NotNull(canvases[0].ArrangeAnnotations);   // its words are laid out for its size; a section's are not
            Assert.All(canvases.Skip(1), c => Assert.Null(c.ArrangeAnnotations));
            for (int i = 0; i < type.Sections.Count; i++) AssertSame(type.Sections[i].Scene, canvases[i + 1].Scene);
        }

        // Scene has no equality: two scenes are the same drawing when their version, exaggeration, extents and layers agree,
        // each layer by its role and its count of shapes.
        private static void AssertSame(Scene expected, Scene actual)
        {
            Assert.NotNull(actual);
            Assert.Equal(expected.Version, actual.Version);
            Assert.Equal(expected.VerticalExaggeration, actual.VerticalExaggeration);
            Assert.Equal(expected.Extents, actual.Extents);
            Assert.Equal(expected.Layers.Select(l => (l.Role, l.Primitives.Count)), actual.Layers.Select(l => (l.Role, l.Primitives.Count)));
        }

        // The sections sheet the body shows: the canvas of the sections sheet of P2.
        private static Scene Sheet3Shown(Panel body) => Canvases(body).Single(c => c.AccessibleName == "Sheet 5, P2").Scene;

        // The sections sheet of P2 as a tab of its own draws it from these reads, with the sections sheet chosen.
        private static Scene Sheet3OfP2(IEnumerable<TableSnapshot> tables)
        {
            using (var content = Content(new Context(), Reader.Of(tables)))
            using (Panel body = Body(content))
            {
                Picker(body).SelectedItem = "P2";
                Views(body)[3].Checked = true;
                return Sheet3Shown(body);
            }
        }

        // Raises the canvas's DrawFailed, as its paint does when the renderer throws.
        private static void RaiseDrawFailed(DrawingCanvas canvas)
        {
            var handler = (EventHandler<Exception>)typeof(DrawingCanvas)
                .GetField(nameof(DrawingCanvas.DrawFailed), System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .GetValue(canvas);
            handler(canvas, new InvalidOperationException("paint"));
        }

        private static void RecognizeAgain(RebarXContent content) =>
            Assert.True(new ButtonSlot(ButtonScope.Fixed, RebarXContent.RecognizeAgainAction, null,
                                       Assert.Single(content.Content.Page(RebarXContent.PilesPage).OtherActions).Action).Press());

        // A test that focuses and captures runs on a thread of its own, single-threaded as a window's is; what it threw fails it.
        internal static void OnSta(Action body)
        {
            Exception failure = null;
            var thread = new System.Threading.Thread(() =>
            {
                try
                {
                    body();
                }
                catch (Exception ex)
                {
                    failure = ex;
                }
            });
            thread.SetApartmentState(System.Threading.ApartmentState.STA);
            thread.Start();
            Assert.True(thread.Join(TimeSpan.FromSeconds(120)), "the test's thread ended");
            if (failure != null) throw new Xunit.Sdk.XunitException(failure.ToString());
        }

        // The left button down or up in the thread's key state, which Control.MouseButtons reads: a press's own, which a
        // radio's Enter and the tab's hold both ask about.
        private static void LeftButton(bool down)
        {
            var keys = new byte[256];
            Assert.True(GetKeyboardState(keys));
            keys[(int)Keys.LButton] = down ? (byte)0x80 : (byte)0;
            Assert.True(SetKeyboardState(keys));
            Assert.Equal(down ? MouseButtons.Left : MouseButtons.None, Control.MouseButtons & MouseButtons.Left);
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool GetKeyboardState(byte[] keys);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool SetKeyboardState(byte[] keys);

        /// <summary>A hasher that throws, so building the drawings' snapshot does.</summary>
        private sealed class ThrowingHasher : IContentHasher
        {
            public const string Message = "C:\\secret\\path";

            public string Sha256Hex(string text) => throw new InvalidOperationException(Message);
        }

        /// <summary>The window's side: it makes canvases as PageBodyTests' context does, keeps the warnings and counts redraws.</summary>
        private sealed class Context : IShellContext, IModuleLog
        {
            public List<string> Warnings { get; } = new List<string>();
            public List<string> Captions { get; } = new List<string>();
            public int Redraws { get; private set; }

            public IWorkbookInfo Workbook => null;
            public IShellDispatcher Dispatcher => null;
            public IDialogs Dialogs => null;
            public IModuleLog Log => this;
            public void Redraw() => Redraws++;
            public TableView CreateTable(TableSchema schema) => throw new InvalidOperationException("No window.");
            public ChoiceRow CreateChoiceRow(string label) => throw new InvalidOperationException("No window.");

            public DrawingCanvas CreateCanvas(string caption)
            {
                Captions.Add(caption);
                return new DrawingCanvas { AccessibleName = caption };
            }

            public void Info(string message) { }
            public void Warning(string message) => Warnings.Add(message);
            public void Error(string message, Exception exception) { }
        }

        /// <summary>A workbook's tables by id; a table it does not hold is missing, and one refused is read as refused.</summary>
        private sealed class Reader : ITableReader
        {
            private readonly Dictionary<string, TableSnapshot> _tables = new Dictionary<string, TableSnapshot>(StringComparer.Ordinal);
            private readonly Dictionary<string, WriteOutcome> _refused = new Dictionary<string, WriteOutcome>(StringComparer.Ordinal);

            public static Reader Of(IEnumerable<TableSnapshot> tables)
            {
                var reader = new Reader();
                reader.Add(tables);
                return reader;
            }

            public void Add(IEnumerable<TableSnapshot> tables)
            {
                foreach (TableSnapshot table in tables) _tables[table.TableId] = table;
            }

            public void Refuse(TableSchema schema, WriteOutcome outcome) => _refused[schema.TableId] = outcome;

            public ReadResult Read(TableSchema schema)
            {
                WriteOutcome refused;
                if (_refused.TryGetValue(schema.TableId, out refused)) return ReadResult.Fail(refused, null);
                TableSnapshot found;
                return _tables.TryGetValue(schema.TableId, out found) ? ReadResult.Of(found) : ReadResult.Fail(WriteOutcome.Missing, null);
            }
        }
    }
}
