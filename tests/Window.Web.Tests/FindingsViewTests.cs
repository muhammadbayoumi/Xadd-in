using System;
using System.IO;
using System.Linq;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.platform.projects;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.samples;
using mbi.window.core;
using mbi.window.pages;
using mbi.window.web;
using Xunit;

namespace Window.Web.Tests
{
    public sealed partial class PaneViewTests
    {
        internal static void AssertFixture(string message, string key) =>
            Assert.Equal(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "../../../../Web.Tests/js/findings.data.js")).Trim(),
                "export const findings = " + message.Replace(key, "ductx") + ";");

        private sealed class Checks(SampleProject sample) : IProject, IFindingsView
        {
            public string Key => sample.Key;
            public string Name => sample.Name;
            public EditService Edits => sample.Edits;
            public IContentHasher Hasher => sample.Hasher;
            public string ReadOnlyReason => sample.ReadOnlyReason;
            public ProjectFileResults Results => sample.Results;
            public ReadResult ReadResults(TableSchema schema) => sample.ReadResults(schema);
            public ResultSheetsWrite WriteResults(ResultSheetSet results, string inputFingerprint) => sample.WriteResults(results, inputFingerprint);
            public IFindingsView Findings => this;
            public FindingSet Current { get; private set; } = FindingSet.Empty;
            public event EventHandler<FindingsChanged> Changed;
            public int Runs;
            public Action Finish;
            public void Check() { Runs++; Finish?.Invoke(); }
            public void Tell(params Finding[] rows)
            {
                var previous = Current;
                Current = new FindingSet(rows, 0, "read", checksFailed: rows.Length == 0);
                Changed?.Invoke(this, FindingsDiff.Compare(previous, Current, null));
            }
        }

        private FrameAnswer PressIssue(FindingsView view, string what, string value = "", string key = null) =>
            view.Receive(PageMessage.Read(WebMessages.Message("choose").Add("project", key ?? project.Key)
                .Add("tab", "issues").Add("what", what).Add("value", value).ToString()));

        private void Issues(Checks checks, IProductPages pages)
        {
            frame.Add(new FrameProject(checks, pages, Array.Empty<string>()));
            frame.Open(checks.Key, DuctX.SettingsPage);
            frame.ShowTab("issues");
            Flush();
            sent.Clear();
        }

        [Fact]
        public void Again_waits_for_one_answer_even_if_it_comes_inside_Check()
        {
            var checks = new Checks(project);
            using var pages = new DuctX().CreatePages(checks, project.Open);
            using var view = new FindingsView(frame, selections, sent.Add, later.Enqueue);
            Issues(checks, pages);
            checks.Tell();
            Assert.Contains("""{"text":"DuctX's checks failed. Reading the tables found nothing wrong.","again":"Check again","off":null}""", Assert.Single(sent));
            Assert.Equal(FrameAnswer.Done, PressIssue(view, "again"));
            Assert.Contains("\"off\":\"The checks are running again.\"", sent.Last());
            Assert.Equal(FrameAnswer.Dropped, PressIssue(view, "again"));
            Assert.Equal(1, checks.Runs);
            checks.Tell();
            Assert.Equal(sent.First(), sent.Last());
            checks.Finish = () => checks.Tell();
            Assert.Equal(FrameAnswer.Done, PressIssue(view, "again"));
            Assert.Equal(5, sent.Count);
            Assert.Equal(sent.First(), sent.Last());
        }

        [Fact]
        public void A_late_press_cannot_reach_the_replacement_at_the_same_position()
        {
            var checks = new Checks(project);
            using var pages = new DuctX().CreatePages(checks, project.Open);
            using var view = new FindingsView(frame, selections, sent.Add, later.Enqueue);
            Issues(checks, pages);
            Finding Column(string header) => new("column", Severity.Info, "Check", null, "ducts",
                new[] { TableEntities.Column("ducts", header) }, null, null);
            checks.Tell(Column("Size"));
            Assert.Contains("\"id\":1", Assert.Single(sent));
            checks.Tell(Column("Length"));
            Assert.Equal(FrameAnswer.Dropped, PressIssue(view, "finding", "1"));
            Assert.Equal(FrameAnswer.Dropped, PressIssue(view, "finding", "2", "other"));
            Assert.Equal(FrameAnswer.Done, PressIssue(view, "finding", "2"));
            Assert.Contains("\"row\":1,\"column\":\"Length\",\"stay\":false", sent.Last());
            checks.Tell(Column("Size"));
            Assert.Contains("\"id\":1", sent.Last());
            checks.Tell(new Finding("no-place", Severity.Info, "Check", null, "ducts", Array.Empty<EntityRef>(), null, null));
            Assert.Contains("\"go\":false", sent.Last());
            Assert.Equal(FrameAnswer.Dropped, PressIssue(view, "finding", "3"));
        }

        [Fact]
        public void A_missing_duct_keeps_its_note_only_for_the_same_results()
        {
            using var view = new FindingsView(frame, selections, sent.Add, later.Enqueue);
            StartGoing(DuctX.SettingsPage);
            frame.ShowTab("issues");
            project.Check();
            Flush();
            Edit(new EditBatch("Delete").DeleteRow("ducts", Row("D-02")));
            sent.Clear();
            Assert.Equal(FrameAnswer.Done, PressIssue(view, "finding", "1"));
            Assert.Equal("ducts", frame.PageId);
            Assert.Contains("This duct can't be shown now.", Assert.Single(sent));
            frame.ShowPane(false);
            Flush();
            frame.ShowTab("issues");
            Flush();
            Assert.Contains("This duct can't be shown now.", sent.Last());
            Assert.Equal(FrameAnswer.Done, PressIssue(view, "close"));
            Assert.Contains("\"note\":null", sent.Last());
            project.Check();
            Assert.Contains("\"empty\":\"No issues.\",\"note\":null", sent.Last());
        }

        [Fact]
        public void The_note_survives_a_narrow_pane_closing_but_not_an_unseen_check()
        {
            var checks = new Checks(project);
            using var pages = new DuctX().CreatePages(checks, project.Open);
            using var view = new FindingsView(frame, selections, sent.Add, later.Enqueue);
            Issues(checks, pages);
            var missing = new Finding("missing", Severity.Error, "Missing", null, "ducts",
                new[] { TableEntities.Row("ducts", "gone") }, null, null);
            checks.Tell(missing);
            regions.Resize(360);
            Flush();
            Assert.Equal(FrameAnswer.Done, PressIssue(view, "finding", "1"));
            Flush();
            Assert.Null(frame.TabId);
            frame.ShowTab("issues");
            Flush();
            Assert.Contains("This duct can't be shown now.", sent.Last());
            checks.Tell(missing);
            Assert.Contains("This duct can't be shown now.", sent.Last());
            frame.ShowPane(false);
            Flush();
            checks.Tell(missing);
            frame.ShowTab("issues");
            Flush();
            Assert.Contains("\"note\":null", sent.Last());
            using var other = DuctX.Sample(this);
            using var others = new DuctX().CreatePages(other, other.Open);
            frame.Add(new FrameProject(other, others, Array.Empty<string>()));
            frame.Show(other.Key);
            Flush();
            sent.Clear();
            checks.Tell();
            Assert.Empty(sent);
        }

        [Fact]
        public void Going_and_a_drawing_note_focus_the_issue_once_per_request()
        {
            using var view = new FindingsView(frame, selections, sent.Add, later.Enqueue);
            project.Check();
            var place = PagePlace.Of("issues", project.Findings.Current.Findings.Single());
            var source = (DrawingBody)ducts.Body("drawing");
            Open(new DrawingBody(source.Views, source.Shown.Id, source.Show, notes: new[] { new BodyNote("Issue", () => place) }));
            sent.Clear();
            Assert.Equal(FrameAnswer.Done, Choose("note", "Issue"));
            Flush();
            Assert.Contains("\"at\":1", Assert.Single(sent));
            Going(place);
            Flush();
            Assert.Equal(2, sent.Count);
            Assert.Equal(sent.First(), sent.Last());
            project.Check();
            Assert.Equal(2, sent.Count);
            Edit(new EditBatch("Size").Set("ducts", Row("D-02"), "Size", CellValue.FromText("A")));
            project.Check();
            Assert.Contains("\"at\":null", sent.Last());
            // An issue that is gone opens its tab, and says nothing that the page does not know.
            int before = sent.Count;
            Going(place);
            Flush();
            Assert.Equal("issues", frame.TabId);
            Assert.Equal(before, sent.Count);
        }

        [Fact]
        public void A_cell_problem_on_the_second_duplicate_goes_to_its_own_row()
        {
            var product = new DuctX();
            var mark = CellValue.FromText("D-01");
            var size = CellValue.FromText("A");
            using var sample = new SampleProject(product, "Ducts", this,
                new[] { DuctX.Sizes, DuctX.Ducts, DuctX.Fittings, DuctX.Settings },
                new[] { Array.Empty<CellValue[]>(), new[]
                {
                    new[] { mark, size, CellValue.FromNumber(10) },
                    new[] { mark, size, CellValue.FromText("wrong") }
                }, Array.Empty<CellValue[]>(), Array.Empty<CellValue[]>() });
            var checks = new Checks(sample);
            using var pages = product.CreatePages(checks, sample.Open);
            using var view = new FindingsView(frame, selections, sent.Add, later.Enqueue);
            Issues(checks, pages);
            var table = sample.Edits.Current.Tables["ducts"];
            checks.Tell(Assert.Single(TableFindings.Of(table, "ducts"), f => f.RuleId == TableRuleIds.WrongType));
            Assert.Equal(FrameAnswer.Done, PressIssue(view, "finding", "1", sample.Key));
            var go = PageMessage.Read(Assert.Single(sent, m => m.StartsWith("{\"t\":\"go\"")));
            Assert.Equal("Length", go.Text("column"));
            Assert.Equal(table.Rows[1].SheetRow, tables.SessionOf("ducts").SheetRowOf(go.Number("row")));
        }

        private static Finding About(string rule, EntityRef subject) =>
            new(rule, Severity.Error, rule, null, "ducts", new[] { subject }, null, null);

        private IProductPages Listing(IProductPages pages, FindingsBody list) =>
            new WindowTalkTests.WithBody(pages, id => id == "issues" ? list : pages.Body(id));

        [Fact]
        public void A_persistent_notice_is_independent_of_the_navigation_error()
        {
            var checks = new Checks(project);
            using var pages = new DuctX().CreatePages(checks, project.Open);
            using var view = new FindingsView(frame, selections, sent.Add, later.Enqueue);
            var list = (FindingsBody)pages.Body("issues");
            Issues(checks, Listing(pages, new FindingsBody(_ => "Settings", _ => null, (_, _) => "Missing", list.Options,
                notice: () => "One hidden", action: _ => "Go to setting")));
            checks.Tell(About("a", TableEntities.Column("settings", "Air density")));
            Assert.Contains("\"action\":\"Go to setting\"", sent.Last());
            Assert.Contains("\"place\":\"Settings\"", sent.Last());
            Assert.Equal(FrameAnswer.Done, PressIssue(view, "finding", "1"));
            Assert.Contains("\"note\":\"Missing\"", sent.Last());
            Assert.Equal(FrameAnswer.Done, PressIssue(view, "close"));
            Assert.Contains("\"note\":null", sent.Last());
            Assert.Contains("\"notice\":\"One hidden\"", sent.Last());
        }

        [Fact]
        public void A_row_the_page_does_not_show_is_said_until_a_press_reaches_one()
        {
            var checks = new Checks(project);
            using var pages = new DuctX().CreatePages(checks, project.Open);
            using var view = new FindingsView(frame, selections, sent.Add, later.Enqueue);
            var list = (FindingsBody)pages.Body("issues");
            Issues(checks, Listing(pages, new FindingsBody(list.Place, f => PagePlace.Of("fittings", f.Subjects[0]), (_, ended) => ended.ToString(), list.Options)));
            var last = project.Edits.Current.Tables["fittings"].Rows[1];
            Edit(new EditBatch("Duct").Set("fittings", new RowRef(last.Key, last.SheetRow), "Duct", CellValue.FromText("D-02")));
            sent.Clear();
            var fittings = project.Edits.Current.Tables["fittings"].Rows;
            var other = fittings[1];
            checks.Tell(About("a", TableEntities.Row("fittings", other.Key)), About("b", TableEntities.Row("fittings", fittings[0].Key)));
            Assert.Equal(FrameAnswer.Done, PressIssue(view, "finding", "1"));
            Assert.Contains("\"note\":\"Hidden\"", sent.Last());
            Assert.Equal(FrameAnswer.Done, PressIssue(view, "finding", "2"));
            Assert.Contains(sent, m => m.StartsWith("{\"t\":\"go\""));
            Assert.Contains("\"note\":null", sent.Last());
        }

        [Fact]
        public void A_product_that_fails_holds_back_neither_the_other_listeners_nor_the_next_press()
        {
            var checks = new Checks(project);
            using var pages = new DuctX().CreatePages(checks, project.Open);
            using var view = new FindingsView(frame, selections, sent.Add, later.Enqueue);
            bool broken = false;
            T Or<T>(T value) => broken ? throw new InvalidOperationException("Product") : value;
            Issues(checks, Listing(pages, new FindingsBody(_ => Or("Here"), _ => null, (_, _) => Or("Lost"),
                new FindingsListOptions(_ => true, "Failed.", "None.", () => Or(0)))));
            void Fails() => Assert.Equal("Product", Assert.Throws<InvalidOperationException>(Flush).Message);
            var subject = TableEntities.Column("ducts", "Size");
            checks.Tell(About("a", subject));
            Assert.Equal(FrameAnswer.Done, PressIssue(view, "finding", "1"));
            Assert.Contains("\"note\":\"Lost\"", sent.Last());
            int heard = 0;
            checks.Changed += (_, _) => heard++;
            broken = true;
            checks.Tell(About("b", subject));
            Assert.Equal(1, heard);
            Fails();
            // The list is still the one the page has.
            Assert.Equal(FrameAnswer.Done, PressIssue(view, "finding", "1"));
            Fails();
            broken = false;
            checks.Tell();
            Assert.Contains("\"text\":\"None.\"", sent.Last());
            broken = true;
            Assert.Throws<InvalidOperationException>(() => PressIssue(view, "again"));
            Assert.Contains("\"off\":null", sent.Last());
            broken = false;
            Assert.Equal(FrameAnswer.Done, PressIssue(view, "again"));
        }

        [Fact]
        public void A_list_that_cannot_be_updated_says_so_over_the_rows_it_has_until_it_is()
        {
            var checks = new Checks(project);
            using var pages = new DuctX().CreatePages(checks, project.Open);
            using var view = new FindingsView(frame, selections, sent.Add, later.Enqueue);
            bool broken = false;
            var subject = TableEntities.Column("ducts", "Size");
            // The words of a row come last: by then the new rows are known, and the page does not have them.
            Issues(checks, Listing(pages, new FindingsBody(_ => "Here", f => PagePlace.Of("ducts", f.Subjects[0]), (_, _) => "Lost",
                new FindingsListOptions(_ => true, "Failed.", "None.", () => { }),
                action: _ => broken ? throw new InvalidOperationException("Product") : "Go")));
            string Said() => "\"note\":\"" + FindingsView.NotUpdatedText + "\"";
            void Logged() => Assert.Equal("Product", Assert.Throws<InvalidOperationException>(Flush).Message);

            checks.Tell(About("a", subject));
            string good = Assert.Single(sent);
            broken = true;
            checks.Tell(About("b", subject));
            Assert.Equal(good.Replace("\"note\":null", Said()), sent.Last());
            Logged();
            // A press still reaches the row that the page shows.
            Assert.Equal(FrameAnswer.Done, PressIssue(view, "finding", "1"));
            Logged();
            // The same failure again says nothing new.
            int count = sent.Count;
            checks.Tell(About("c", subject));
            Logged();
            Assert.Equal(count, sent.Count);
            // Close takes the words away and asks the product nothing.
            Assert.Equal(FrameAnswer.Done, PressIssue(view, "close"));
            Assert.Equal(good, sent.Last());
            Flush();
            checks.Tell(About("d", subject));
            Assert.Contains(Said(), sent.Last());
            Logged();
            broken = false;
            checks.Tell(About("e", subject));
            Assert.Contains("\"note\":null", sent.Last());
            Assert.NotEqual(good, sent.Last());
        }

        [Fact]
        public void A_list_that_never_showed_says_it_could_not_be_updated_and_shows_no_check_under_way()
        {
            var checks = new Checks(project);
            using var pages = new DuctX().CreatePages(checks, project.Open);
            using var view = new FindingsView(frame, selections, sent.Add, later.Enqueue);
            bool broken = true;
            var options = new FindingsListOptions(_ => true, "Failed.", "None.", () => { });
            var shown = new FrameProject(checks, Listing(pages, new FindingsBody(_ => "Here", _ => null, (_, _) => "Lost", options,
                notice: () => broken ? throw new InvalidOperationException("Product") : null)), Array.Empty<string>());
            frame.Add(shown);
            frame.Open(checks.Key, DuctX.SettingsPage);
            frame.ShowTab("issues");
            Assert.Throws<InvalidOperationException>(Flush);
            string last = sent.Last(m => m.StartsWith("{\"t\":\"findings\""));
            Assert.Contains("\"rows\":[],\"failed\":null,\"checking\":null,\"empty\":null,\"note\":\"" + FindingsView.NotUpdatedText, last);
            Assert.Equal(FrameAnswer.Dropped, PressIssue(view, "finding", "1"));
            Assert.Equal(FrameAnswer.Dropped, PressIssue(view, "again"));
            Assert.Equal(FrameAnswer.Done, PressIssue(view, "close"));
            Assert.Contains("\"note\":null", sent.Last());

            // The list works again while the checks are under way, and says that they are. Then it fails: no skeleton stays.
            broken = false;
            var finding = About("a", TableEntities.Column("ducts", "Size"));
            selections.Go(shown, PagePlace.Of("issues", finding));
            Flush();
            Assert.Contains("\"checking\":{", sent.Last(m => m.StartsWith("{\"t\":\"findings\"")));
            broken = true;
            checks.Tell(finding);
            Assert.Contains("\"checking\":null", sent.Last());
            Assert.Contains(FindingsView.NotUpdatedText, sent.Last());
            Assert.Throws<InvalidOperationException>(Flush);
        }

        [Fact]
        public void A_page_that_takes_no_message_holds_back_no_other_listener()
        {
            var checks = new Checks(project);
            using var pages = new DuctX().CreatePages(checks, project.Open);
            bool gone = false;
            using var view = new FindingsView(frame, selections, m => { if (gone) throw new InvalidOperationException("Page"); sent.Add(m); }, later.Enqueue);
            Issues(checks, pages);
            int heard = 0;
            checks.Changed += (_, _) => heard++;
            gone = true;
            checks.Tell(About("a", TableEntities.Column("ducts", "Size")));
            Assert.Equal(1, heard);
            Assert.Equal("Page", Assert.Throws<InvalidOperationException>(Flush).Message);
        }

        [Fact]
        public void A_tab_opened_again_has_new_numbers_a_free_button_and_no_old_request()
        {
            var checks = new Checks(project);
            using var pages = new DuctX().CreatePages(checks, project.Open);
            var view = new FindingsView(frame, selections, sent.Add, later.Enqueue);
            Issues(checks, pages);
            var finding = About("a", TableEntities.Column("ducts", "Size"));
            checks.Tell(finding);
            Assert.Contains("\"id\":1", sent.Last());
            void Again(Action away)
            {
                away();
                frame.ShowPane(false);
                Flush();
                sent.Clear();
                frame.ShowTab("issues");
                Flush();
            }
            Again(() => { });
            Assert.Contains("\"id\":2", Assert.Single(sent));
            Assert.Equal(FrameAnswer.Dropped, PressIssue(view, "finding", "1"));
            frame.ShowPane(false);
            Flush();
            Again(() => selections.Go(new FrameProject(checks, pages, Array.Empty<string>()), PagePlace.Of("issues", finding)));
            Assert.Contains("\"at\":null", Assert.Single(sent));
            checks.Tell();
            Assert.Equal(FrameAnswer.Done, PressIssue(view, "again"));
            Again(() => { });
            Assert.Contains("\"off\":null", Assert.Single(sent));
            view.Dispose();
            sent.Clear();
            checks.Tell(finding);
            Assert.Empty(sent);
        }
    }
}
