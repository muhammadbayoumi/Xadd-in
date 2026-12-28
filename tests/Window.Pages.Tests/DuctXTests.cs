using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.samples;
using mbi.window.core;
using mbi.window.pages;
using Xunit;

namespace Window.Pages.Tests
{
    /// <summary>The checks run when the test says.</summary>
    internal sealed class Clock : IValidationScheduler, IDisposable
    {
        private Action _due;
        public IDisposable After(TimeSpan delay, Action action) { _due = action; return this; }
        public Task<T> Background<T>(Func<Task<T>> work) => work();
        public void Dispose() => _due = null;
        public void Elapse() { Action due = _due; _due = null; due(); }
    }

    /// <summary>
    /// The interface, proved with a product no window knows (#1956, section 5): every page and tab has a body, and a typed cell
    /// reaches the pages it changes and nothing else.
    /// </summary>
    public sealed class DuctXTests : IDisposable
    {
        private readonly Clock _clock = new Clock();
        private readonly SampleProject _project;
        private readonly IProductPages _pages;
        private readonly List<string> _changed = new List<string>();
        private readonly List<PagePlace> _went = new List<PagePlace>();

        public DuctXTests()
        {
            _project = DuctX.Sample(_clock);
            _pages = ((IPagedProduct)new DuctX()).CreatePages(_project, _project.Open);
            _pages.BodyChanged += _changed.Add;
            _pages.ContentChanged += () => _changed.Add("the whole window");
            _pages.StatusChanged += () => _changed.Add("the status");
            _pages.Going += _went.Add;
        }

        public void Dispose()
        {
            _pages.Dispose();
            _project.Dispose();
        }

        private void Set(TableSchema table, string key, string header, CellValue value)
        {
            RowSnapshot row = _project.Edits.Current.Tables[table.TableId].Rows.Single(r => r.Key == key);
            Assert.Equal(EditStatus.Written, _project.Edits.Submit(new EditBatch(header).Set(table.TableId, new RowRef(row.Key, row.SheetRow), header, value)).Status);
        }

        [Fact]
        public void Every_page_and_tab_has_a_body_and_the_six_kinds_are_all_there()
        {
            string[] ids = _pages.Content.Groups.SelectMany(g => g.Elements).SelectMany(e => e.Pages).Select(p => p.Id)
                                 .Concat(_pages.Content.Tabs.Select(t => t.Id)).ToArray();

            Assert.Equal(6, ids.Select(id => _pages.Body(id).GetType()).Distinct().Count());
            Assert.Throws<ArgumentException>(() => _pages.Body("no such page"));
        }

        [Fact]
        public void A_typed_length_reaches_the_drawing_and_the_results_and_never_the_whole_window()
        {
            void CheckLoss(double loss)
            {
                var blocks = Assert.IsType<ResultsBody>(_pages.Body(DuctX.LossesPage)).Blocks;
                Assert.Equal(new[] { "Summary", "Pressure loss" }, blocks.Select(b => b.Title));
                Assert.Equal("Ducts with a loss: 1 of 2.", Assert.Single(blocks[0].Lines));
                Assert.Null(blocks[0].Table);
                Assert.Equal("Losses in Pa.", Assert.Single(blocks[1].Lines));
                var table = blocks[1].Table;
                Assert.Equal(new[] { "Mark", "Loss" }, table.Columns.Select(c => c.Header));
                Assert.Equal("0.0", table.Columns[1].NumberFormat);
                Assert.Equal(new[] { CellValue.FromText("D-01"), CellValue.FromNumber(loss) }, Assert.Single(table.Rows));
                Assert.Equal(new[] { CellValue.FromText("Total"), CellValue.FromNumber(loss) }, table.TotalRow);
            }

            CheckLoss(14);

            double Longest() => ((DrawingBody)_pages.Body(DuctX.DrawingTab)).Shown.Parts.Single().Scene.Layers.Single().Primitives.Max(p => p.Bounds.MaxX);
            Assert.Equal(4.2, Longest());

            Set(DuctX.Ducts, "D-01", "Length", CellValue.FromNumber(6000));

            Assert.Equal(new[] { "the status", DuctX.FittingsPage, DuctX.DrawingTab, DuctX.LossesPage }, _changed);
            CheckLoss(20);
            Assert.Equal(6, Longest());
        }

        [Fact]
        public void The_summary_counts_the_ducts_with_losses()
        {
            Set(DuctX.Ducts, "D-02", "Size", CellValue.FromText("B"));
            var blocks = Assert.IsType<ResultsBody>(_pages.Body(DuctX.LossesPage)).Blocks;
            Assert.Equal("Ducts with a loss: 2 of 2.", Assert.Single(blocks[0].Lines));
            Assert.Equal(26.4, blocks[1].Table.TotalRow[1].Number);
        }

        [Fact]
        public void A_renamed_size_reaches_the_list_that_offers_it()
        {
            Assert.Equal(new[] { "A", "B" }, ((TablesBody)_pages.Body(DuctX.DuctsPage)).Tables[0].Lists.Single().Items);

            Set(DuctX.Sizes, "B", "Size", CellValue.FromText("C"));

            Assert.Contains(DuctX.DuctsPage, _changed);
            Assert.Equal(new[] { "A", "C" }, ((TablesBody)_pages.Body(DuctX.DuctsPage)).Tables[0].Lists.Single().Items);
        }

        [Fact]
        public void A_worked_out_column_follows_the_sizes_and_stays_blank_where_it_cannot()
        {
            DerivedColumn volume = ((TablesBody)_pages.Body(DuctX.DuctsPage)).Tables[0].Derived.Single();
            TableEditorRow[] rows = _project.Edits.Current.Tables["ducts"].Rows
                .Select(r => new TableEditorRow(r.Key, r.SheetRow, DuctX.Ducts.Columns.ToDictionary(c => c.Header, c => r[c.Header]))).ToArray();
            Assert.Equal(new[] { CellValue.FromNumber(0.756), CellValue.Empty }, volume.Values(rows));   // 0.6 × 0.3 × 4.2, and no size

            Set(DuctX.Sizes, "A", "Height", CellValue.FromNumber(200));
            Assert.Equal(CellValue.FromNumber(0.504), volume.Values(rows)[0]);
        }

        [Fact]
        public void With_no_length_the_sheet_says_why_it_is_empty()
        {
            foreach (string key in new[] { "D-01", "D-02" }) Set(DuctX.Ducts, key, "Length", CellValue.Empty);
            ((DrawingBody)_pages.Body(DuctX.DrawingTab)).Show("sheet");
            Assert.Equal("No duct has a length yet.", ((DrawingBody)_pages.Body(DuctX.DrawingTab)).Shown.WhyNone);
        }

        [Fact]
        public void A_change_that_reaches_no_page_tells_the_status_alone()
        {
            Set(DuctX.Settings, _project.Edits.Current.Tables["settings"].Rows.Single().Key, "Air density", CellValue.FromNumber(1.1));
            Assert.Equal(new[] { "the status" }, _changed);
        }

        [Fact]
        public void A_selected_row_is_marked_in_the_drawing_which_stays_the_same_drawing()
        {
            var before = (DrawingBody)_pages.Body(DuctX.DrawingTab);
            Assert.Empty(before.Marked);

            _pages.Content.Page(DuctX.DuctsPage).Selection.Select(new PageSelection("ducts", "D-02", column: "Length"), SelectionSource.Page);

            Assert.Equal(new[] { DuctX.DrawingTab }, _changed);
            var after = (DrawingBody)_pages.Body(DuctX.DrawingTab);
            Assert.Equal(TableEntities.Row("ducts", "D-02"), Assert.Single(after.Marked));
            Assert.Same(before.Shown.Parts.Single().Scene, after.Shown.Parts.Single().Scene);   // so the window keeps its zoom

            _pages.Content.Page(DuctX.DuctsPage).Selection.Select(null, SelectionSource.Page);
            Assert.Empty(((DrawingBody)_pages.Body(DuctX.DrawingTab)).Marked);
        }

        [Fact]
        public void A_press_on_a_shape_and_on_a_finding_goes_to_its_row()
        {
            var drawing = (DrawingBody)_pages.Body(DuctX.DrawingTab);
            PagePlace shape = drawing.Picked(drawing.Shown.Parts.Single().Scene.Layers.Single().Primitives[1].Entity);
            Assert.Equal((DuctX.DuctsPage, TableEntities.Row("ducts", "D-02")), (shape.PageOrTabId, shape.Entity));

            _project.Check();
            var issues = (FindingsBody)_pages.Body(DuctX.IssuesTab);
            Finding finding = Assert.Single(_project.Findings.Current.Findings);
            Assert.Equal((DuctX.DuctsPage, TableEntities.Row("ducts", "D-02")), (issues.GoTo(finding).PageOrTabId, issues.GoTo(finding).Entity));
            Assert.Equal("This duct can't be shown now.", issues.Unreached(finding, TableGoTo.Gone));
        }

        [Fact]
        public void The_row_being_typed_is_not_a_fault_and_is_one_as_soon_as_it_is_left()
        {
            int row = _project.Edits.Current.Tables["ducts"].Rows.Single(r => r.Key == "D-02").SheetRow;
            _pages.Typing(new TypedRow("ducts", row));
            Assert.NotNull(_project.Findings.Current.InputFingerprint);   // it was checked
            Assert.Empty(_project.Findings.Current.Findings);

            _pages.Typing(null);   // left, with its size blank and no edit: nobody else asks for a check
            Assert.Equal("Duct D-02 has no size.", Assert.Single(_project.Findings.Current.Findings).Title);
        }

        // ---- What the gate of #2001 found missing: each sequence of a real page, on the sample (636ee699's verdicts) ----

        // As a window presses a page's button: through a slot.
        private static void Press(PageAction action) => Assert.True(new ButtonSlot(ButtonScope.PerProduct, action.Id, action.Glyph, action.Action).Press());

        private TablesBody FittingsOf() => (TablesBody)_pages.Body(DuctX.FittingsPage);

        [Fact]
        public void The_place_of_a_fitting_selects_its_duct_before_returning()
        {
            FittingsOf().Choice.Choose("D-02");
            var row = _project.Edits.Current.Tables["fittings"].Rows[0];
            Assert.Equal("fittings", _pages.PlaceOf("fittings", row).PageOrTabId);
            Assert.Equal("D-01", FittingsOf().Choice.Chosen);
            Assert.Equal("ducts", _pages.PlaceOf("sizes", null).PageOrTabId);
            Assert.Equal("settings", _pages.PlaceOf("settings", null).PageOrTabId);
            Assert.Null(_pages.PlaceOf("unknown", null));
        }

        private static string[] Shown(TablesBody body, IEnumerable<RowSnapshot> rows)
            => rows.Where(r => body.Tables[0].Shows(body.Tables[0].Schema.Columns.ToDictionary(c => c.Header, c => r[c.Header]))).Select(r => r["Kind"].Text).ToArray();

        [Fact]
        public void A_choice_over_a_table_says_what_is_chosen_what_is_wrong_and_shows_the_chosen_ones_rows()
        {
            IReadOnlyList<RowSnapshot> rows = _project.Edits.Current.Tables["fittings"].Rows;
            TablesBody first = FittingsOf();
            Assert.Equal(("Duct", "D-01"), (first.Choice.Label, first.Choice.Chosen));
            Assert.Equal(new[] { ("D-01", null), ("D-02", "Duct D-02 has no size.") }, first.Choice.Items.Select(i => (i.Text, i.Error)));
            Assert.Equal(new[] { "D-01", "size A", 4200 + " mm", "2 fittings" }, first.Choice.Line.Select(run => run.Words + run.Value));
            Assert.Equal(new FallbackKind?[] { null, null, null, FallbackKind.Derived }, first.Choice.Line.Select(run => run.Kind));
            Assert.Equal(new[] { "Bend", "Damper" }, Shown(first, rows));

            first.Choice.Choose("D-02");

            Assert.Equal(new[] { DuctX.FittingsPage }, _changed);
            Assert.Equal("D-02", FittingsOf().Choice.Chosen);
            Assert.Empty(Shown(FittingsOf(), rows));
        }

        [Fact]
        public void A_column_the_page_fills_takes_no_typing_and_a_new_row_gets_its_value()
        {
            TablePart part = FittingsOf().Tables[0];
            Assert.Equal(new[] { "Duct", "No." }, part.Filled);

            var read = new NewRowRead(_project.Edits.Current.Tables["fittings"], new NewRowPlaced[0]);
            NewRowFill fill = part.NewRow(read);
            Assert.Equal((CellValue.FromText("D-01"), CellValue.FromNumber(3), 2), (fill.Values["Duct"], fill.Values["No."], fill.Position));

            RowSnapshot[] rows = read.Table.Rows.ToArray();
            RowSet number = Assert.Single(part.AfterDelete(new RowsDeleted(read.Table, new[] { rows[0] }, new[] { rows[1] })));
            Assert.Equal((rows[1], "No.", CellValue.FromNumber(1)), (number.Row, number.Header, number.Value));
        }

        [Fact]
        public void A_view_the_user_chooses_stays_after_an_edit_and_is_made_only_then()
        {
            var plan = (DrawingBody)_pages.Body(DuctX.DrawingTab);
            Assert.Equal(new[] { true, false }, plan.Views.Select(v => v.IsMade));

            plan.Show("sheet");
            Assert.Equal(new[] { DuctX.DrawingTab }, _changed);
            Set(DuctX.Ducts, "D-01", "Length", CellValue.FromNumber(6000));

            DrawingView shown = ((DrawingBody)_pages.Body(DuctX.DrawingTab)).Shown;
            Assert.Equal("sheet", shown.Id);
            Assert.Equal(2, shown.Sheet.Viewports.Count);
        }

        [Fact]
        public void A_line_over_a_drawing_says_what_is_left_out_and_goes_there()
        {
            Assert.Empty(((DrawingBody)_pages.Body(DuctX.DrawingTab)).Notes);
            Set(DuctX.Ducts, "D-02", "Length", CellValue.Empty);

            BodyNote note = Assert.Single(((DrawingBody)_pages.Body(DuctX.DrawingTab)).Notes);
            Assert.Equal("Not drawn: D-02 (no length)", note.Text);
            Assert.Equal(TableEntities.Cell("ducts", "D-02", "Length"), note.GoTo().Entity);
        }

        [Fact]
        public void A_button_sends_the_user_to_another_page_and_to_a_new_row_there()
        {
            WindowPage ducts = _pages.Content.Page(DuctX.DuctsPage);
            ducts.Selection.Select(new PageSelection("ducts", "D-02"), SelectionSource.Page);

            Press(ducts.OtherActions.Single(a => a.Id == "add-fitting"));

            PagePlace place = Assert.Single(_went);
            Assert.Equal((DuctX.FittingsPage, "fittings"), (place.PageOrTabId, place.NewRowOf));
            Assert.Equal("D-02", FittingsOf().Choice.Chosen);   // the place is ready before the window goes there
        }

        [Fact]
        public void The_status_line_and_the_counts_never_go_on_saying_what_was_true_before_an_edit()
        {
            Press(_pages.Content.Page(DuctX.DuctsPage).MainAction);   // Calculate
            Assert.Equal("Pressure loss calculated", _pages.Content.Status(DuctX.LossesItem).Text);
            Assert.Equal(DuctX.DrawingTab, Assert.Single(_went).PageOrTabId);
            WindowContent content = _pages.Content;
            _changed.Clear();

            Set(DuctX.Ducts, "D-01", "Length", CellValue.FromNumber(6000));

            Assert.Contains("the status", _changed);
            Assert.DoesNotContain("the whole window", _changed);
            Assert.Same(content, _pages.Content);
            Assert.Equal("Calculate \u00b7 inputs changed", _pages.Content.Status(DuctX.LossesItem).Text);
            Assert.Equal(2, _pages.Content.Page(DuctX.DuctsPage).Count);
        }

        [Fact]
        public void A_chosen_duct_renamed_in_its_letter_case_alone_stays_the_one_chosen()
        {
            FittingsOf().Choice.Choose("D-02");

            Set(DuctX.Ducts, "D-02", "Mark", CellValue.FromText("d-02"));

            Assert.Equal("d-02", FittingsOf().Choice.Chosen);
        }

        [Fact]
        public void A_page_that_goes_draws_the_whole_window_again_and_the_others_keep_their_selection()
        {
            WindowPage ducts = _pages.Content.Page(DuctX.DuctsPage);
            ducts.Selection.Select(new PageSelection("ducts", "D-01"), SelectionSource.Page);

            Set(DuctX.Ducts, "D-01", "Size", CellValue.Empty);   // no duct has a pressure loss any more

            Assert.Contains("the whole window", _changed);
            Assert.Null(_pages.Content.Page(DuctX.LossesPage));
            Assert.Equal("Give a duct a size and a length to see its pressure loss.", Assert.IsType<StartBody>(_pages.Body(DuctX.LossesPage)).Title);
            // Its body is not told of any more: a window that asked for it would be refused.
            Assert.DoesNotContain(DuctX.LossesPage, _changed);
            Assert.Same(ducts, _pages.Content.Page(DuctX.DuctsPage));
            Assert.Equal("D-01", _pages.Content.Page(DuctX.DuctsPage).Selection.Current.Key);
        }

        [Fact]
        public void Check_again_runs_the_projects_checks()
        {
            Assert.Null(_project.Findings.Current.InputFingerprint);
            ((FindingsBody)_pages.Body(DuctX.IssuesTab)).Options.CheckAgain();
            Assert.Single(_project.Findings.Current.Findings);
        }

        [Fact]
        public void Pages_closed_with_their_project_hear_no_more()
        {
            _pages.Dispose();
            Set(DuctX.Ducts, "D-01", "Length", CellValue.FromNumber(6000));
            Assert.Empty(_changed);
        }
    }
}
