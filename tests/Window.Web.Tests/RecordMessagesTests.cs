using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Linq;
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
using Platform.Tests.Editing;
using Xunit;

namespace Window.Web.Tests
{
    public sealed class RecordMessagesTests : IValidationScheduler, IDisposable
    {
        private readonly Queue<Action> later = new();
        private readonly List<string> sent = new();
        private readonly List<IDisposable> ends = new();
        private readonly WindowRegions regions = new WindowRegions(1100, true, KeptParts.Install, _ => { });
        private readonly WindowFrame frame;
        private readonly TablesView view;
        private Action<string> heard;
        private string lastFrame;
        private const string Html = "<img src=x onerror=...>";
        private static readonly string[] Shapes = { "path M3 6h18", "polyline 1 2 3 4", "line 1 2 3 4", "circle 1 2 3", "rect 1 2 3 4", "rect 1 2 3 4 5" };

        public RecordMessagesTests()
        {
            frame = new WindowFrame(text =>
            {
                if (text.StartsWith("{\"t\":\"frame\"")) lastFrame = text;
                else sent.Add(text);
            }, later.Enqueue, regions);
            view = new TablesView(frame, text => { sent.Add(text); heard?.Invoke(text); }, later.Enqueue, NumberFormatInfo.InvariantInfo);
        }

        public IDisposable After(TimeSpan delay, Action action) => new Idle();
        private sealed class Idle : IDisposable { public void Dispose() { } }
        public Task<T> Background<T>(Func<Task<T>> work) => work();
        public void Dispose()
        {
            view.Dispose();
            frame.Dispose();
            foreach (var end in ends) end.Dispose();
        }

        private static RecordBody Body(bool includeName = false)
        {
            var settings = new List<RecordSetting> {
                new RecordSetting(RecordRow.Fixed("Fixed", "X", null, null)),
                new RecordSetting(RecordRow.Column("Air density", null), v => new RecordBlank(CellValue.Empty, v("Project name").Text))
            };
            if (includeName) settings.Add(new RecordSetting(RecordRow.Column("Project name", null)));
            var rows = new RecordTopic("a", "G", Html, Shapes, settings);
            var choices = new RecordChoices("Project name", new RecordChoiceWords("N", "V", "U", "One", "All", "Note"),
                new[] { new RecordChoice("i", "g", "T", "W", new[] { "A", "B" }, 0, "Hint"),
                    RecordChoice.Always("f", "g", "F", "Words", "Yes") },
                (v, _) => v.Text == Html ? 1 : 0, (_, _, _) => "", v => v.Text);
            return new RecordBody(new TablePart(DuctX.Settings), new[] { rows, new RecordTopic("b", "G", "Pick", Shapes, choices) }, "b");
        }

        private sealed class BusyProject(SampleProject sample, EditService edits) : IProject, IFindingsView
        {
            public string Key => sample.Key;
            public string Name => sample.Name;
            public EditService Edits => edits;
            public IContentHasher Hasher => sample;
            public string ReadOnlyReason { get; set; }
            public ProjectFileResults Results => null;
            public ReadResult ReadResults(TableSchema schema) => sample.ReadResults(schema);
            public ResultSheetsWrite WriteResults(ResultSheetSet results, string inputFingerprint) => throw new NotSupportedException();
            public IFindingsView Findings => this;
            public FindingSet Current { get; private set; } = FindingSet.Empty;
            public event EventHandler<FindingsChanged> Changed;
            public void Check() { }
            public void Tell(params Finding[] findings)
            {
                Current = new FindingSet(findings, 0, null);
                Changed?.Invoke(this, null);
            }
        }

        // What the Settings page shows, for a test that changes it.
        private PageData settings;
        private WindowTalkTests.WithBody shown;

        private (BusyProject Project, InMemoryTableStore Store) OpenSettings(RecordBody body, CellValue name, CellValue density)
        {
            var sample = DuctX.Sample(this);
            var store = new InMemoryTableStore(sample);
            store.Add("settings", "DuctX_Settings", 1, new[] { "Project name", "Air density" },
                new[] { new[] { name, density } });
            var edits = new EditService(new[] { DuctX.Settings }, new GateStore(store), sample);
            edits.Reload();
            var project = new BusyProject(sample, edits);
            var pages = new DuctX().CreatePages(sample, sample.Open);
            ends.Add(pages);
            ends.Add(sample);
            settings = body;
            shown = new WindowTalkTests.WithBody(pages, id => id == "settings" ? settings : pages.Body(id));
            frame.Add(new FrameProject(project, shown, Shapes));
            frame.Open(project.Key, "settings");
            Run();
            return (project, store);
        }

        [Fact]
        public void Waiting_values_and_findings_follow_the_session()
        {
            var (project, store) = OpenSettings(Body(true), CellValue.FromText("Test"), CellValue.Empty);
            var edits = project.Edits;
            store.FailNext(WriteOutcome.Busy);
            view.SessionOf("settings").Type(1, 1, "Project name", Html);
            Assert.Single(edits.Pending);
            Assert.Contains("\"blank\":\"" + Html + "\"", Record(Run()));
            edits.RetryPending();
            Assert.Contains("\"undo\":true", Record(Run()));
            Finding Mark(string header, Severity severity) => new("test", severity, "Check", null, null,
                new[] { TableEntities.Cell("settings", "", header) }, null, null);
            project.Tell(Mark("Air density", Severity.Warning), Mark("Project name", Severity.Error));
            var marked = Record(Run());
            Assert.Contains("\"fault\":\"error\",\"rows\"", marked);
            Assert.Contains("\"fault\":\"error\",\"choices\"", marked);
            project.Tell(Mark("Air density", Severity.Warning));
            Assert.Contains("\"fault\":\"warning\",\"rows\"", Record(Run()));
            project.Tell();
            Assert.DoesNotContain("\"fault\"", Record(Run()));
        }

        // Why the product refuses an edit, or null.
        private string refusal;

        private (BusyProject Project, InMemoryTableStore Store) OpenChoices(CellValue? density = null)
        {
            var choices = new RecordChoices("Project name", new RecordChoiceWords("N", "V", "U", "One", "All", "Note"),
                new[] { new RecordChoice("x", "g", "X", "X", new[] { "On", "Off" }, 0),
                    new RecordChoice("y", "g", "Y", "Y", new[] { "On", "Off" }, 0),
                    RecordChoice.Always("f", "g", "F", "Words", "Yes") },
                (v, id) => v.ToString().Contains(id) ? 1 : 0,
                (v, id, option) => v.ToString().Replace(id, "") + (option == 1 ? id : ""),
                v => v.ToString());
            return OpenSettings(new RecordBody(new TablePart(DuctX.Settings).WithRelatedEdits((_, _) => refusal),
                new[] { Body().Topics.First(), new RecordTopic("b", "G", "Pick", Shapes, choices) }, "b"), CellValue.Empty, density ?? CellValue.FromNumber(1));
        }

        private FrameAnswer Switch(BusyProject project, int edit, string line, int option = 1, string topic = "b") =>
            view.Receive(PageMessage.Read(WebMessages.Message("switch").Add("page", WindowFrame.PlaceOf(project.Key, "settings"))
                .Add("table", "settings").Add("edit", edit).Add("topic", topic).Add("line", line).Add("option", option).ToString()));

        private static CellValue Saved(BusyProject project) => project.Edits.Current.Tables["settings"].Rows.Single()["Project name"];

        [Fact]
        public void Switching_writes_the_products_text_and_can_clear_and_undo_it()
        {
            var (project, _) = OpenChoices();
            Assert.Equal(FrameAnswer.Done, Switch(project, 1, "x"));
            var changed = Run();
            Assert.Contains("\"edit\":1,", changed[0]);
            Assert.Contains("\"chosen\":1", Record(changed));
            Assert.Equal("x", Saved(project).Text);
            Assert.Equal(FrameAnswer.Done, Switch(project, 2, "x", 0));
            Assert.Equal(CellValue.Empty, Saved(project));
            Assert.DoesNotContain("\"chosen\":1", Record(Run()));
            project.Edits.Undo();
            Assert.Equal("x", Saved(project).Text);
        }

        [Fact]
        public void Two_switches_use_the_waiting_text_and_answer_both_edits()
        {
            var (project, store) = OpenChoices();
            store.FailNext(WriteOutcome.Busy);
            Assert.Equal(FrameAnswer.Done, Switch(project, 1, "x"));
            Assert.Single(project.Edits.Pending);
            Assert.Equal(FrameAnswer.Done, Switch(project, 2, "y"));
            project.Edits.RetryPending();
            var answers = Run().Where(m => m.StartsWith("{\"t\":\"answer\"")).ToArray();
            Assert.Contains(answers, m => m.Contains("\"edit\":1,"));
            Assert.Contains(answers, m => m.Contains("\"edit\":2,"));
            Assert.Equal("xy", Saved(project).Text);
        }

        [Theory]
        [InlineData("unknown", "x", 1)]
        [InlineData("a", "x", 1)]
        [InlineData("b", "unknown", 1)]
        [InlineData("b", "f", 0)]
        [InlineData("b", "x", -1)]
        [InlineData("b", "x", 2)]
        public void A_dropped_switch_still_answers(string topic, string line, int option)
        {
            var (project, _) = OpenChoices();
            Assert.Equal(FrameAnswer.Dropped, Switch(project, 17, line, option, topic));
            var answer = Assert.Single(Run());
            Assert.Equal("{\"t\":\"answer\",\"v\":1,\"id\":\"settings\",\"edit\":17,\"cells\":[]}", answer);
            Assert.False(project.Edits.CanUndo);
            Assert.Equal(CellValue.Empty, Saved(project));
        }

        [Fact]
        public void A_switch_in_flight_reaches_the_record_just_left()
        {
            var (project, _) = OpenChoices();
            frame.Open(project.Key, "ducts");
            Run();
            Assert.Equal(FrameAnswer.Done, Switch(project, 1, "x"));
            Assert.Equal("x", Saved(project).Text);
        }

        [Fact]
        public void The_fault_opens_the_matching_finding_even_after_a_different_error()
        {
            using var selection = new PageSelections(frame, view.SessionOf, sent.Add);
            Finding selected = null;
            selection.AtFinding += (_, f) => selected = f;
            var body = Body();
            var (project, _) = OpenSettings(new RecordBody(body.Table, body.Topics, body.Opening, "issues"),
                CellValue.FromText("Test"), CellValue.FromNumber(1));
            Finding Mark(string header) => new("Rule", Severity.Error, header, null, null,
                new[] { TableEntities.Cell("settings", "", header) }, null, null);
            var target = Mark("Project name");
            project.Tell(Mark("Air density"), target);
            void Press(bool fault) => selection.Select(PageMessage.Read(WebMessages.Message("select")
                .Add("page", WindowFrame.PlaceOf(project.Key, "settings")).Add("table", "settings")
                .Add("row", 1).Add("column", "Project name").Add("here", true).Add("fault", fault).ToString()));
            Press(false);
            Assert.Null(selected);
            Press(true);
            Assert.Same(target, selected);
        }

        [Fact]
        public void A_fixed_setting_reaches_Help_by_its_own_id_only()
        {
            using var selection = new PageSelections(frame, view.SessionOf, sent.Add);
            var owner = Open();
            Run();
            var channel = owner.Pages.Content.Page("settings").Selection;
            void Select(string column) => selection.Select(PageMessage.Read(WebMessages.Message("select")
                .Add("page", WindowFrame.PlaceOf(owner.Project.Key, "settings")).Add("table", "settings")
                .Add("row", view.SessionOf("settings").Rows.First()).Add("column", column).Add("here", true).ToString()));
            Select("Fixed");
            Assert.Equal("Fixed", channel.Current?.Column);
            Select("Unknown");
            Assert.Null(channel.Current);
        }

        [Fact]
        public void Spreadsheet_target_uses_the_settings_or_results_table_on_the_page()
        {
            using var selection = new PageSelections(frame, view.SessionOf, sent.Add);
            OpenChoices();
            Assert.Equal("DuctX_Settings", selection.CurrentTableName);
            ResultBlock Block(string name) => new ResultBlock(name, table: new ResultTable(name,
                new[] { new ResultColumn("Mark", ResultColumnKind.Text) }, new[] { new[] { CellValue.FromText("D-01") } }));
            var blocks = new[] { Block("Summary"), Block("Schedule") };
            settings = new ResultsBody(blocks, "Schedule");
            shown.TellBody("settings");
            Run();
            Assert.Equal("Schedule", selection.CurrentTableName);
            settings = new ResultsBody(blocks);
            shown.TellBody("settings");
            Run();
            Assert.Equal("Summary", selection.CurrentTableName);
        }

        // The page is the same, and shows no list any more: only an answer of the page itself is heard there.
        [Fact]
        public void A_refused_switch_is_heard_where_the_page_has_lost_its_record()
        {
            var (project, _) = OpenChoices();
            project.ReadOnlyReason = "Locked";
            project.Edits.ReadOnly = true;
            settings = new ResultsBody(new[] { new ResultBlock("Losses", table: new ResultTable("Losses",
                new[] { new ResultColumn("Mark", ResultColumnKind.Text) }, new[] { new[] { CellValue.FromText("D-01") } })) });
            shown.TellBody("settings");
            Run();
            Assert.Equal(FrameAnswer.Done, Switch(project, 1, "x"));
            string answer = Assert.Single(Run(), m => m.StartsWith("{\"t\":\"answer\"") && m.Contains("\"state\":\"refused\""));
            Assert.Contains("\"says\":\"Locked\"", answer);
            Assert.Contains("\"page\":\"" + WindowFrame.PlaceOf(project.Key, "settings"), answer);
            Assert.Equal(CellValue.Empty, Saved(project));
        }

        [Fact]
        public void A_read_only_switch_gets_the_typing_refusal()
        {
            var (project, _) = OpenChoices();
            project.ReadOnlyReason = "Locked";
            project.Edits.ReadOnly = true;
            Assert.Equal(FrameAnswer.Done, Switch(project, 1, "x"));
            Assert.Contains("\"state\":\"refused\",\"reason\":\"Locked\"", Assert.Single(Run(), m => m.StartsWith("{\"t\":\"answer\"")));
            Assert.Equal(CellValue.Empty, Saved(project));
        }

        private static readonly TableSchema Cover = new TableSchema("settings", "DuctX_Settings", new string[0], new[]
        {
            new ColumnSpec("Cover", ColumnType.Number, required: false),
            new ColumnSpec("Cover in", ColumnType.Choice, required: false, choices: new[] { "mm", "cm" }),
        }, DuctX.Settings.Layout);

        private static RecordTopic Topic(string id) => new RecordTopic(id, "G", id, Shapes, new[] {
            new RecordSetting(RecordRow.Column("Cover", null, null, "Cover in"), _ => new RecordBlank(CellValue.FromNumber(12))) });

        // Its own table, with "12" stored as text in a column of numbers.
        private (BusyProject Project, InMemoryTableStore Store, WindowTalkTests.WithBody Pages) OpenCover(Func<RecordBody> body)
        {
            var sample = DuctX.Sample(this);
            var store = new InMemoryTableStore(sample);
            store.Add("settings", "DuctX_Settings", 1, new[] { "Cover", "Cover in" }, new[] { new[] { CellValue.FromText("12"), CellValue.Empty } });
            var edits = new EditService(new[] { Cover }, new GateStore(store), sample);
            edits.Reload();
            var project = new BusyProject(sample, edits);
            var pages = new WindowTalkTests.WithBody(new DuctX().CreatePages(sample, sample.Open), _ => body());
            ends.Add(pages);
            ends.Add(sample);
            frame.Add(new FrameProject(project, pages, Shapes));
            frame.Open(project.Key, "settings");
            return (project, store, pages);
        }

        [Fact]
        public void A_unit_column_gives_its_unit_its_mark_and_what_is_own()
        {
            var body = new RecordBody(new TablePart(Cover), new[] { Topic("a") }, "a");
            var (project, store, _) = OpenCover(() => body);
            // The text "12" is not the number 12, though both open alike.
            Assert.Contains("\"unit\":\"mm\",\"unitColumn\":\"Cover in\",\"control\":\"text\",\"blank\":\"12 mm\",\"own\":true", Record(Run()));
            store.FailNext(WriteOutcome.Busy);
            view.SessionOf("settings").Type(1, 1, "Cover", "12");
            // The number is on its way.
            Assert.Contains("\"own\":0", Record(Run()));
            view.SessionOf("settings").Type(2, 1, "Cover in", "cm");
            Assert.Contains("\"unit\":\"cm\",\"unitColumn\":\"Cover in\",\"control\":\"text\",\"blank\":\"12 cm\",\"own\":true", Record(Run()));
            project.Tell(new Finding("test", Severity.Warning, "Check", null, null, new[] { TableEntities.Cell("settings", "", "Cover in") }, null, null));
            Assert.Contains("\"fault\":\"warning\"", Record(Run()));
        }

        // The product can give other topics for the same table: the table's own message stands.
        [Fact]
        public void Other_topics_for_the_same_table_go_alone()
        {
            var part = new TablePart(Cover);
            var body = new RecordBody(part, new[] { Topic("a") }, "a");
            var (_, _, pages) = OpenCover(() => body);
            Run();
            body = new RecordBody(part, new[] { Topic("a"), Topic("b") }, "b");
            pages.TellBody("settings");
            string[] told = Run();
            // The topic that is open stays open.
            Assert.Contains("\"opening\":\"a\"", Record(told));
            Assert.Contains("{\"id\":\"b\"", Record(told));
            Assert.DoesNotContain(told, m => m.StartsWith("{\"t\":\"table\""));
        }

        // A refused text is not in the project: what is worked out from the row goes on from the project's own value.
        [Fact]
        public void A_refused_text_is_not_the_projects_own()
        {
            Open();
            string before = Record(Run());
            var session = view.SessionOf("settings");
            session.Type(1, 1, "Air density", "heavy");
            Assert.StartsWith("{\"t\":\"answer\"", Assert.Single(Run()));
            Assert.Equal(CellState.Refused, session.CellsOf(1).Single(c => c.Header == "Air density").State);
            session.Type(2, 1, "Air density", "2");
            string own = Record(Run());
            Assert.NotEqual(before, own);
            session.Type(3, 1, "Air density", "heavy");
            Assert.StartsWith("{\"t\":\"answer\"", Assert.Single(Run()));
        }

        // The project reads no blank row, so a table with nothing filled in has none (#2974).
        [Theory]
        [InlineData(false, false)]
        [InlineData(false, true)]
        [InlineData(true, false)]
        [InlineData(true, true)]
        public void The_first_value_of_an_emptied_record_makes_its_row_again(bool emptied, bool chosen)
        {
            var (project, _) = OpenChoices(emptied ? CellValue.FromNumber(1) : CellValue.Empty);
            var session = view.SessionOf("settings");
            int edit = 0;
            if (emptied) session.Clear(++edit, new[] { (1, "Air density") });
            Assert.Empty(project.Edits.Current.Tables["settings"].Rows);
            int row = Assert.Single(session.Rows);
            Assert.False(session.HoldsTyped);
            Assert.Null(session.WhyNotFinished);
            Run();
            if (chosen) Switch(project, ++edit, "x");
            else session.Type(++edit, row, "Project name", "x");
            var told = Run();
            Assert.Equal(new string[0], told.Where(m => m.Contains("refused") || m.Contains("was deleted")));
            Assert.Contains("\"chosen\":1", Record(told));
            Assert.Equal("x", Saved(project).Text);
            Assert.Equal(row, Assert.Single(session.Rows));

            // Undone, it is the same row with nothing in it, and takes a value again.
            project.Edits.Undo();
            Assert.Empty(project.Edits.Current.Tables["settings"].Rows);
            Assert.Equal(row, Assert.Single(session.Rows));
            Assert.DoesNotContain("\"chosen\":1", Record(Run()));
            project.Edits.Redo();
            Assert.Equal("x", Saved(project).Text);
            Assert.Equal(row, Assert.Single(session.Rows));
            Assert.Contains("\"chosen\":1", Record(Run()));
            Switch(project, ++edit, "y");
            Assert.Equal("xy", Saved(project).Text);
        }

        // Undo and a read again can bring the row back while the page shows the empty one: the page's row stays the one row.
        [Fact]
        public void The_row_that_comes_back_takes_the_empty_ones_place()
        {
            var (project, _) = OpenChoices();
            var session = view.SessionOf("settings");
            session.Clear(1, new[] { (1, "Air density") });
            session.Type(2, 1, "Air density", "heavy");
            Assert.Empty(project.Edits.Current.Tables["settings"].Rows);
            project.Edits.Undo();
            Assert.Equal(1, project.Edits.Current.Tables["settings"].Rows.Single()["Air density"].Number);
            Assert.Equal(1, Assert.Single(session.Rows));
            session.TakeBack(3, 1, "Air density");
            Assert.Equal("1", session.CellsOf(1).Single(c => c.Header == "Air density").Opens);
            Switch(project, 4, "x");
            Assert.Equal("x", Saved(project).Text);
        }

        // Another program fills the empty table in while a value that could not be written stands in the page's row.
        [Fact]
        public void A_value_that_was_not_written_outlives_the_row_that_comes()
        {
            var (project, store) = OpenChoices(CellValue.Empty);
            var session = view.SessionOf("settings");
            int row = Assert.Single(session.Rows);
            store.FailNext(WriteOutcome.Failed);
            session.Type(1, row, "Project name", "x");
            Assert.Empty(project.Edits.Current.Tables["settings"].Rows);
            Assert.NotNull(session.WhyNotFinished);
            store.InsertRows(DuctX.Settings, 0, new[] { new Dictionary<string, CellValue> { ["Air density"] = CellValue.FromNumber(2) } });
            project.Edits.Reload();
            Assert.Equal(row, Assert.Single(session.Rows));
            ShownCell Cell(string header) => session.CellsOf(row).Single(c => c.Header == header);
            Assert.Equal((CellState.Refused, "x"), (Cell("Project name").State, Cell("Project name").Text));
            Assert.Equal("2", Cell("Air density").Opens);
            Assert.NotNull(session.WhyNotFinished);
            session.Type(2, row, "Project name", "x");
            Assert.Equal("x", Saved(project).Text);
            Assert.Null(session.WhyNotFinished);
        }

        [Fact]
        public void A_draft_in_the_blank_row_goes_with_a_table_that_is_gone()
        {
            var (project, store) = OpenChoices(CellValue.Empty);
            var session = view.SessionOf("settings");
            session.Draft(Assert.Single(session.Rows), "Project name", "half");
            Assert.NotNull(session.WhyNotFinished);
            store.Remove("settings");
            project.Edits.Reload();
            Assert.Empty(session.Rows);
            Assert.Null(session.WhyNotFinished);
            Assert.False(session.HoldsTyped);
        }

        [Fact]
        public void A_refused_first_value_does_not_hold_the_next_one_back()
        {
            var (project, _) = OpenChoices(CellValue.Empty);
            var session = view.SessionOf("settings");
            int row = Assert.Single(session.Rows);
            session.Type(1, row, "Air density", "heavy");
            ShownCell Cell(string header) => session.CellsOf(row).Single(c => c.Header == header);
            Assert.Equal((CellState.Refused, "heavy"), (Cell("Air density").State, Cell("Air density").Text));
            Assert.Equal(FrameAnswer.Done, Switch(project, 2, "x"));
            Assert.Equal("x", Saved(project).Text);
            Assert.Equal((CellState.Refused, "heavy"), (Cell("Air density").State, Cell("Air density").Text));
            Assert.Equal(row, Assert.Single(session.Rows));
        }

        // A write that is refused after the one before it waits: the next choice goes on from the one that waits.
        [Fact]
        public void A_choice_after_a_refused_one_keeps_the_one_that_waits()
        {
            var (project, store) = OpenChoices();
            store.FailNext(WriteOutcome.Busy);
            Switch(project, 1, "x");
            Assert.Single(project.Edits.Pending);
            var session = view.SessionOf("settings");
            refusal = "Not now.";
            Switch(project, 2, "y");
            refusal = null;
            ShownCell cell = session.CellsOf(1).Single(c => c.Header == "Project name");
            Assert.Equal((CellState.Refused, "x"), (cell.State, cell.Held));
            Switch(project, 3, "y");
            project.Edits.RetryPending();
            Run();
            Assert.Equal("xy", Saved(project).Text);
        }

        // An answered question is a step of undo that changes no cell, so no table tells of it.
        [Fact]
        public void A_step_that_changes_no_cell_updates_the_history()
        {
            var project = Open().Project;
            Run();
            typeof(EditService).GetMethod("Mark", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(project.Edits, new object[] { "Keep", (Action<bool>)(_ => { }) });
            frame.Open(project.Key, "settings");
            Assert.Contains("\"undo\":true,\"redo\":false", Record(Run()));
        }

        [Fact]
        public void Another_pages_change_updates_the_open_records_history()
        {
            var project = Open().Project;
            Run();
            using var other = new TableSession(project.Edits, new TablePart(DuctX.Ducts), new EditNumbers(), NumberFormatInfo.InvariantInfo);
            other.Type(1, 1, "Length", "1234");
            Assert.Contains("\"undo\":true,\"redo\":false", Record(Run()));
            project.Edits.Undo();
            Assert.Contains("\"undo\":false,\"redo\":true", Record(Run()));
            project.Edits.Redo();
            Assert.Contains("\"undo\":true,\"redo\":false", Record(Run()));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("checks")]
        public void A_record_names_its_faults_tab_only_when_supplied(string tab)
        {
            var body = Body();
            Open(new RecordBody(body.Table, body.Topics, body.Opening, faultsTab: tab));
            var record = Record(Run());
            if (tab == null) Assert.DoesNotContain("\"faultsTab\"", record);
            else Assert.Contains("\"faultsTab\":\"checks\"", record);
        }

        private FrameProject Open(RecordBody body = null)
        {
            var project = DuctX.Sample(this);
            var pages = new DuctX().CreatePages(project, project.Open);
            var owner = new FrameProject(project, new WindowTalkTests.WithBody(pages, id => id == "settings" ? body ?? Body() : pages.Body(id)), Shapes);
            ends.Add(owner.Pages);
            ends.Add(project);
            frame.Add(owner);
            Assert.True(frame.Open(project.Key, "settings"));
            return owner;
        }

        private string[] Run()
        {
            while (later.Count > 0) later.Dequeue()();
            var all = sent.ToArray();
            sent.Clear();
            return all;
        }

        private static string Record(string[] messages) => Assert.Single(messages, m => m.StartsWith("{\"t\":\"record\""));

        private FrameAnswer Topic(string page, string id, string table = "settings") =>
            view.Receive(PageMessage.Read(WebMessages.Message("topic").Add("page", page).Add("table", table).Add("topic", id).ToString()));

        private string[] Move(string direction)
        {
            using var reader = JsonReaderWriterFactory.CreateJsonReader(Encoding.UTF8.GetBytes(lastFrame), XmlDictionaryReaderQuotas.Max);
            int button = (int)XElement.Load(reader).Element(direction).Element("press");
            Assert.Equal(FrameAnswer.Done, frame.Receive(PageMessage.Read(WebMessages.Message("press")
                .Add("button", button).Add("confirmed", false).ToString())));
            return Run();
        }

        [Fact]
        public void Only_history_tells_the_page_to_change_topic()
        {
            string page = WindowFrame.PlaceOf(Open().Project.Key, "settings");
            Run();
            Assert.Equal(FrameAnswer.Dropped, Topic(page, "unknown"));
            Assert.Equal(FrameAnswer.Dropped, Topic("other", "a"));
            Assert.Equal(FrameAnswer.Dropped, Topic(page, "a", "other"));
            Assert.Equal(FrameAnswer.Done, Topic(page, "a"));
            Assert.Empty(Run());
            string Message(string id) => WebMessages.Message("topic").Add("page", page).Add("topic", id).ToString();
            Assert.Equal(Message("b"), Assert.Single(Move("back")));
            Assert.Equal(Message("a"), Assert.Single(Move("forward")));
            view.SessionOf("settings").Type(1, 1, "Air density", "2");
            Assert.Contains("\"opening\":\"a\"", Record(Run()));
        }

        [Fact]
        public void A_topic_reached_by_history_is_not_left_under_the_side_pane()
        {
            string page = WindowFrame.PlaceOf(Open().Project.Key, "settings");
            Run();
            Assert.Equal(FrameAnswer.Done, Topic(page, "a"));
            Run();
            regions.Change(s => { s.OpenSidePane(); s.ToggleExpand(); });
            Run();
            Assert.True(regions.Expanded);
            string told = Assert.Single(Move("back"));
            Assert.StartsWith("{\"t\":\"topic\"", told);
            Assert.False(regions.Expanded);
        }

        [Fact]
        public void Returning_by_history_or_the_list_remembers_each_projects_topic()
        {
            string key = Open().Project.Key;
            Run();
            Assert.Equal(FrameAnswer.Done, Topic(WindowFrame.PlaceOf(key, "settings"), "a"));
            Run();
            frame.Open(key, "ducts");
            Run();
            var back = Move("back");
            Assert.Contains("\"opening\":\"a\"", Record(back));
            Assert.DoesNotContain(back, m => m.StartsWith("{\"t\":\"topic\""));
            Open();
            Assert.Contains("\"opening\":\"b\"", Record(Run()));
            frame.Open(key, "settings");
            Assert.Contains("\"opening\":\"a\"", Record(Run()));
        }

        [Fact]
        public void Topics_precede_the_table_and_use_the_product_shapes_and_the_shown_values()
        {
            var owner = Open();
            string key = owner.Project.Key;
            var first = Run();
            Assert.Equal(2, first.Length);
            Assert.StartsWith("{\"t\":\"table\"", first[1]);
            string icon = "[" + string.Join(",", owner.Mark) + "]";
            string page = WindowFrame.PlaceOf(key, "settings");
            string rows = $$$"""
                {"id":"a","group":"G","title":"{{{Html}}}","icon":{{{icon}}},"own":0,"rows":[
                {"id":"Fixed","name":"Fixed","control":"words","value":"X","blank":"—","own":false},
                {"id":"Air density","name":"Air density","column":"Air density","unit":"kg/m³","control":"text","blank":"Level 3 ducts","own":false}]}
                """;
            string choices = $$$"""
                {"id":"b","group":"G","title":"Pick","icon":{{{icon}}},"own":0,"choices":{
                "column":"Project name","name":"N","value":"V","usual":"U","one":"One","all":"All","note":"Note","line":"Level 3 ducts","items":[
                {"id":"i","group":"g","title":"T","words":"W","note":"Hint","options":["A","B"],"chosen":0,"usual":0},
                {"id":"f","group":"g","title":"F","words":"Words","options":[],"chosen":-1,"usual":-1,"always":"Yes"}]}}
                """;
            string expected = $$"""
                {"t":"record","v":1,"page":"{{page}}","id":"settings","of":{"project":"{{key}}","page":"settings"},
                "opening":"b","undo":false,"redo":false,"topics":[{{rows}},{{choices}}]}
                """;
            Assert.Equal(expected.Replace("\r", "").Replace("\n", ""), first[0]);
            view.SessionOf("settings").Type(1, 1, "Project name", Html);
            var changed = Record(Run());
            Assert.Contains("\"blank\":\"" + Html + "\"", changed);
            Assert.Contains("\"own\":1,\"choices\"", changed);
            Assert.Contains("\"chosen\":1", changed);
        }

        [Fact]
        public void Only_changed_topics_follow_answers_and_undo()
        {
            var project = Open().Project;
            Run();
            var session = view.SessionOf("settings");
            session.Type(1, 1, "Air density", "2");
            var changed = Run();
            Assert.StartsWith("{\"t\":\"answer\"", changed[0]);
            Assert.Equal(Record(changed), changed[1]);
            Assert.Contains("\"own\":1,\"rows\"", changed[1]);
            Assert.Contains("\"own\":true", changed[1]);
            Assert.Contains("\"undo\":true,\"redo\":false", changed[1]);
            session.Type(2, 1, "Air density", "2");
            Assert.StartsWith("{\"t\":\"answer\"", Assert.Single(Run()));
            view.Receive(PageMessage.Read(WebMessages.Message("undo").Add("page", WindowFrame.PlaceOf(project.Key, "settings")).Add("edit", 3).ToString()));
            Assert.Contains("\"undo\":false,\"redo\":true", Record(Run()));
        }

        [Fact]
        public void Closing_on_the_record_stops_its_table()
        {
            var project = Open().Project;
            heard = text =>
            {
                if (!text.StartsWith("{\"t\":\"record\"")) return;
                view.Remove(project.Key);
                frame.Remove(project.Key);
            };
            var messages = Run();
            Record(messages);
            Assert.DoesNotContain(messages, m => m.StartsWith("{\"t\":\"table\""));
            Assert.Equal(0, view.Sessions);
        }

        [Fact]
        public void Returning_reloading_and_closing_send_the_right_record_again()
        {
            var first = Open().Project;
            string original = Record(Run());
            frame.Open(first.Key, "ducts");
            Run();
            frame.Open(first.Key, "settings");
            Assert.Equal(original, Record(Run()));
            view.Ready();
            frame.Ready();
            Assert.Equal(original, Record(Run()));
            var second = Open().Project;
            var next = Record(Run());
            Assert.Contains(second.Key, next);
            Assert.DoesNotContain(first.Key, next);
            view.Remove(second.Key);
            frame.Remove(second.Key);
            Assert.DoesNotContain(second.Key, string.Join("", Run()));
        }
    }
}
