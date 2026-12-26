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

        public DuctXTests()
        {
            _project = DuctX.Sample(_clock);
            _pages = ((IPagedProduct)new DuctX()).CreatePages(_project, _project.Open);
            _pages.BodyChanged += _changed.Add;
            _pages.ContentChanged += () => _changed.Add("the whole window");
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
            Assert.Equal(14, ((ResultsBody)_pages.Body(DuctX.LossesPage)).Table.Rows.Single()["Loss"].Number);

            double Longest() => ((DrawingBody)_pages.Body(DuctX.DrawingTab)).Shown.Scene.Layers.Single().Primitives.Max(p => p.Bounds.MaxX);
            Assert.Equal(4.2, Longest());

            Set(DuctX.Ducts, "D-01", "Length", CellValue.FromNumber(6000));

            Assert.Equal(new[] { DuctX.DrawingTab, DuctX.LossesPage }, _changed);
            Assert.Equal(20, ((ResultsBody)_pages.Body(DuctX.LossesPage)).Table.Rows.Single()["Loss"].Number);
            Assert.Equal(6, Longest());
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
        public void A_change_that_reaches_no_page_raises_nothing()
        {
            Set(DuctX.Settings, _project.Edits.Current.Tables["settings"].Rows.Single().Key, "Air density", CellValue.FromNumber(1.1));
            Assert.Empty(_changed);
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
            Assert.Same(before.Shown.Scene, after.Shown.Scene);   // so the window keeps its zoom

            _pages.Content.Page(DuctX.DuctsPage).Selection.Select(null, SelectionSource.Page);
            Assert.Empty(((DrawingBody)_pages.Body(DuctX.DrawingTab)).Marked);
        }

        [Fact]
        public void A_press_on_a_shape_and_on_a_finding_goes_to_its_row()
        {
            var drawing = (DrawingBody)_pages.Body(DuctX.DrawingTab);
            PagePlace shape = drawing.Picked(drawing.Shown.Scene.Layers.Single().Primitives[1].Entity);
            Assert.Equal((DuctX.DuctsPage, TableEntities.Row("ducts", "D-02")), (shape.PageId, shape.Entity));

            _project.Check();
            var issues = (FindingsBody)_pages.Body(DuctX.IssuesTab);
            Finding finding = Assert.Single(_project.Findings.Current.Findings);
            Assert.Equal((DuctX.DuctsPage, TableEntities.Row("ducts", "D-02")), (issues.GoTo(finding).PageId, issues.GoTo(finding).Entity));
            Assert.Equal("This duct can't be shown now.", issues.Unreached(finding, TableGoTo.Gone));
        }

        [Fact]
        public void The_row_being_typed_is_not_a_fault_until_it_is_left()
        {
            int row = _project.Edits.Current.Tables["ducts"].Rows.Single(r => r.Key == "D-02").SheetRow;
            _pages.Typing(new TypedRow("ducts", row));
            _project.Check();
            Assert.Empty(_project.Findings.Current.Findings);

            _pages.Typing(null);
            _project.Check();
            Assert.Equal("Duct D-02 has no size.", Assert.Single(_project.Findings.Current.Findings).Title);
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
