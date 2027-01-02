using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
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
    /// <summary>A session for each table of the open page (#2216).</summary>
    public sealed class TablesViewTests : IValidationScheduler, IDisposable
    {
        private static readonly NumberFormatInfo English = new NumberFormatInfo { NumberDecimalSeparator = ".", NumberGroupSeparator = "," };

        private readonly WindowRegions regions = new(1100, true, KeptParts.Install, _ => { });
        private readonly Queue<Action> later = new();
        private readonly List<string> sent = new();
        // What the listener of a message does with it, besides keeping it.
        private Action<string> hears = _ => { };
        private readonly List<IDisposable> ends = new();
        private readonly WindowFrame frame;
        private readonly TablesView view;

        public TablesViewTests()
        {
            frame = new WindowFrame(sent.Add, later.Enqueue, regions);
            view = new TablesView(frame, text => { sent.Add(text); hears(text); }, later.Enqueue, English, clipboard);
        }

        public IDisposable After(TimeSpan delay, Action action) => new Idle();
        private sealed class Idle : IDisposable { public void Dispose() { } }
        public Task<T> Background<T>(Func<Task<T>> work) => work();
        public void Dispose()
        {
            view.Dispose();
            frame.Dispose();
            foreach (IDisposable end in ends) end.Dispose();
        }

        private SampleProject Ducts(string page = null, bool populated = false)
        {
            CellValue T(string value) => CellValue.FromText(value);
            CellValue N(double value) => CellValue.FromNumber(value);
            SampleProject project = !populated ? DuctX.Sample(this) : new SampleProject(new DuctX(), "Ducts", this,
                new[] { DuctX.Sizes, DuctX.Ducts, DuctX.Fittings, DuctX.Settings }, new[]
                {
                    new[] { new[] { T("A"), N(600), N(300) }, new[] { T("B"), N(400), N(250) } },
                    new[] { new[] { T("D-01"), T("A"), N(4200) }, new[] { T("D-02"), T("B"), N(3600) } },
                    new[] { new[] { T("D-01"), N(1), T("Bend") } },
                    new[] { new[] { T("Ducts"), CellValue.Empty } }
                });
            IProductPages pages = new DuctX().CreatePages(project, project.Open);
            ends.Add(pages);
            ends.Add(project);
            frame.Add(new FrameProject(project, pages, Array.Empty<string>()));
            if (page != null) Assert.True(frame.Open(project.Key, page));
            return project;
        }

        /// <summary>Runs the queue, and gives what was sent since the last time.</summary>
        private string[] Run()
        {
            while (later.Count > 0) later.Dequeue()();
            return Sent();
        }

        private string[] Sent()
        {
            string[] all = sent.ToArray();
            sent.Clear();
            return all;
        }

        private static string At(IProject project, string page = "ducts") => WindowFrame.PlaceOf(project.Key, page);

        private FrameAnswer Say(JsonText fields) => view.Receive(PageMessage.Read(fields.ToString()));

        private static JsonText Named(string name, string page, string table, int row, string column) => new JsonText().Add("t", name).Add("v", 1)
            .Add("page", page).Add("table", table).Add("row", row).Add("column", column);

        private FrameAnswer Type(int edit, string page, int row, string column, string text, string table = "ducts") =>
            Say(Named("typed", page, table, row, column).Add("edit", edit).Add("text", text).Add("back", false));

        private FrameAnswer Draft(string page, int row, string column, string text) =>
            Say(Named("draft", page, "ducts", row, column).Add("text", text).Add("open", true));

        private FrameAnswer Select(string page, string table) => Say(Named("select", page, table, 1, "Mark"));

        private FrameAnswer Choose(IProject project, string value, string page = "fittings", string tab = "") =>
            frame.Receive(PageMessage.Read(new JsonText().Add("t", "choose").Add("v", 1).Add("project", project.Key).Add("page", page)
                .Add("tab", tab).Add("what", "choice").Add("value", value).ToString()));

        // "frame", or the message's name and its table: what came, in order.
        private static string[] Kinds(IEnumerable<string> messages) => messages.Select(m =>
        {
            string name = m.Substring(6, m.IndexOf('"', 6) - 6);
            if (name == "frame" || name == "words") return name;
            int at = m.IndexOf("\"id\":\"", StringComparison.Ordinal) + 6;
            return name + " " + m.Substring(at, m.IndexOf('"', at) - at);
        }).ToArray();

        private static CellValue Length(IProject project, string mark) => project.Edits.Current.Tables["ducts"].Rows.Single(r => r.Key == mark)["Length"];

        [Fact]
        public void Settings_returns_from_results_with_the_same_session_and_a_whole_table()
        {
            var project = Ducts(DuctX.SettingsPage);
            void Whole()
            {
                string table = Assert.Single(Run(), m => m.StartsWith("{\"t\":\"table\""));
                Assert.Contains("\"page\":\"" + At(project, DuctX.SettingsPage) + "\",\"tables\":[\"settings\"],\"id\":\"settings\"", table);
                Assert.EndsWith(@"""rows"":[{""id"":1,""texts"":[""Level 3 ducts"",""1.20""],""more"":[{""at"":1,""open"":"""",""kind"":""inherited""}]}]}", table);
            }

            Whole();
            var session = view.SessionOf("settings");
            Assert.NotNull(session);
            Assert.True(frame.Open(project.Key, DuctX.LossesPage));
            Run();
            Assert.IsType<ResultsBody>(frame.PageBody);
            Assert.Null(view.SessionOf("settings"));
            Assert.Equal(1, view.Sessions);
            Assert.True(frame.Open(project.Key, DuctX.SettingsPage));
            Whole();
            Assert.Same(session, view.SessionOf("settings"));
        }

        [Fact]
        public void Settings_answers_typing_and_undo_returns_to_the_cell()
        {
            var project = Ducts(DuctX.SettingsPage);
            string page = At(project, DuctX.SettingsPage);
            CellValue Name() => project.Edits.Current.Tables["settings"].Rows.Single()["Project name"];
            Run();
            Assert.Equal(FrameAnswer.Done, Type(1, page, 1, "Project name", "Ducts", "settings"));
            Assert.Contains(Run(), m => m.StartsWith(@"{""t"":""answer"",""v"":1,""id"":""settings"",""edit"":1,"));
            Assert.Equal(CellValue.FromText("Ducts"), Name());
            Assert.Equal(FrameAnswer.Done, Step(page));
            CheckStep(page, 2, "settings", "Project name");
            Assert.Equal(CellValue.FromText("Level 3 ducts"), Name());
        }

        // A join with the file, or a change in Excel, can take the one row away and bring it back.
        [Fact]
        public void Settings_whose_row_goes_away_keeps_its_session_and_shows_it_again()
        {
            var project = Ducts(DuctX.SettingsPage);
            Run();
            var session = view.SessionOf("settings");
            var row = project.Edits.Current.Tables["settings"].Rows.Single();
            project.Edits.Submit(new EditBatch("Delete").DeleteRow("settings", new RowRef(row.Key, row.SheetRow)));
            Assert.NotEmpty(Run());
            // The page still shows the row, with nothing filled in, and a value typed there makes it again (#2974).
            Assert.Equal("", session.CellsOf(Assert.Single(session.Rows)).First().Text);
            Assert.Equal(FrameAnswer.Done, Type(1, At(project, DuctX.SettingsPage), 1, "Project name", "Late", "settings"));
            Run();
            Assert.Equal("Late", project.Edits.Current.Tables["settings"].Rows.Single()["Project name"].Text);
            project.Edits.Undo();
            project.Edits.Undo();
            Run();
            Assert.Same(session, view.SessionOf("settings"));
            Assert.Equal("Level 3 ducts", session.CellsOf(Assert.Single(session.Rows)).First().Text);
        }

        [Fact]
        public void A_refused_setting_stands_after_the_page_was_left()
        {
            var project = Ducts(DuctX.SettingsPage);
            Run();
            Type(1, At(project, DuctX.SettingsPage), 1, "Air density", "abc", "settings");
            Run();
            foreach (string page in new[] { "ducts", DuctX.LossesPage, "ducts", DuctX.SettingsPage })
            {
                frame.Open(project.Key, page);
                if (page != DuctX.SettingsPage) Run();
            }
            Assert.Contains(Run(), m => m.StartsWith("{\"t\":\"table\"") && m.Contains(@"""Level 3 ducts"",""abc""") && m.Contains(@"""state"":""refused"""));
        }

        [Fact]
        public void Settings_refuses_text_in_air_density_with_the_columns_reason()
        {
            var project = Ducts(DuctX.SettingsPage);
            Run();
            Assert.Equal(FrameAnswer.Done, Type(1, At(project, DuctX.SettingsPage), 1, "Air density", "abc", "settings"));
            Assert.Contains(Run(), m => m.Contains(@"""text"":""abc"",""side"":""left"",""state"":""refused"",""reason"":""'Air density' needs a number, not the text 'abc'."""));
            Assert.Equal(CellValue.Empty, project.Edits.Current.Tables["settings"].Rows.Single()["Air density"]);
        }

        private const string Refused = @"""text"":""3,1"",""side"":""left"",""state"":""refused"",""reason"":""'Length' needs a number, not the text '3,1'."",""held"":""3100""}";
        private const string StillRefused = @"""more"":[{""at"":2,""side"":""left"",""state"":""refused"",""reason"":""'Length' needs a number, not the text '3,1'."",""held"":""3100""}]";

        [Theory]
        [InlineData("Length", "abc", true)]
        [InlineData("Mark", "D-01", true)]
        [InlineData("Length", "1200", false)]
        public void The_cursor_row_holds_a_refusal_until_that_cell_is_corrected(string column, string text, bool refused)
        {
            using var selection = new PageSelections(frame, view.SessionOf, sent.Add);
            var page = At(Ducts());
            Run();
            selection.Select(PageMessage.Read(Named("select", page, "ducts", 2, column).Add("here", true).ToString()));
            Type(1, page, 2, column, text);
            Assert.Equal(refused, selection.RowBlocked);
            Assert.Equal(refused, Sent().Any(m => m.Contains("\"refused\"")));
            Type(2, page, 2, "Length", "18000");
            Assert.Equal(column == "Mark", selection.RowBlocked);
            if (column == "Mark") Type(3, page, 2, "Mark", "D-03");
            Assert.False(selection.RowBlocked);
            Assert.DoesNotContain(Sent(), m => m.Contains("\"refused\""));
        }

        private int[] Turns(IEnumerable<string> texts) => texts.Where(t => t.StartsWith("{\"t\":\"finish\"")).Select(t => PageMessage.Read(t).Number("turn")).ToArray();

        [Fact]
        public void Two_restarts_ask_after_the_tables_and_end_each_finish_once()
        {
            var project = Ducts();
            Run();
            Draft(At(project), 1, "Length", "50");
            var results = new List<string>();
            int first = Finish(project.Key, results.Add);
            view.Ready();
            view.Finish(project.Key, results.Add);
            Assert.Empty(Sent());
            view.Ready();
            frame.Ready();
            string[] again = Run();
            Assert.Equal(new[] { first, first + 1 }, Turns(again));
            Assert.Equal(new[] { first, first + 1 }, Turns(again.Skip(again.Length - 2)));
            view.Ready();
            frame.Ready();
            Assert.Equal(new[] { first, first + 1 }, Turns(Run()));
            Assert.Empty(results);
            Type(1, At(project), 1, "Length", "5000");
            Finished(first);
            Finished(first + 1);
            Finished(first);
            Assert.Equal(new string[] { null, null }, results);
        }

        [Fact]
        public void A_restart_at_a_page_with_no_table_ends_it_once_with_the_reason()
        {
            var project = Ducts();
            Run();
            Draft(At(project), 1, "Length", "5000");
            var results = new List<string>();
            int turn = Finish(project.Key, results.Add);
            frame.Open(project.Key, "start");
            view.Ready();
            frame.Ready();
            Assert.Empty(Turns(Run()));
            Assert.StartsWith("Ducts: '5000' in Length", Assert.Single(results));
            Assert.Equal(FrameAnswer.Dropped, Finished(turn));
            Assert.Single(results);
        }

        [Fact]
        public void An_end_that_closes_the_project_or_the_window_calls_none_twice()
        {
            SampleProject one = Ducts(), two = Ducts();
            Run();
            var results = new List<string>();
            view.Finish(one.Key, reason => { results.Add("a" + reason); view.Remove(one.Key); });
            view.Finish(one.Key, reason => results.Add("b" + reason));
            int[] turns = Turns(Sent());
            Type(1, At(one), 1, "Length", "x");
            Finished(turns[0]);
            Finished(turns[1]);
            Assert.Equal(new[] { "aDucts: 'Length' needs a number, not the text 'x'.", "b" }, results);
            frame.Remove(one.Key);
            Run();
            view.Finish(two.Key, _ => { results.Add("c"); view.Dispose(); });
            view.Finish(two.Key, _ => { results.Add("d"); view.Dispose(); });
            view.Remove(one.Key);
            Assert.Equal(2, results.Count);
            view.Ready();
            frame.Open(two.Key, "start");
            Run();
            Assert.Equal(3, results.Count);
            view.Finish(two.Key, _ => results.Add("e"));
            Assert.Equal(3, results.Count);
        }

        [Fact]
        public void Each_project_answers_for_itself()
        {
            SampleProject one = Ducts(), two = Ducts();
            Run();
            Type(1, At(one), 1, "Length", "x");
            Draft(At(one), 2, "Length", "5000");
            var results = new List<string>();
            view.Finish(two.Key, results.Add);
            Assert.DoesNotContain(Sent(), t => t.Contains("\"finish\""));
            Assert.Null(Assert.Single(results));
            Assert.False(view.IsTyping(two.Key));
            Assert.True(view.IsTyping(one.Key));
            Assert.Equal("5000", view.SessionOf("ducts").Open.Text);
        }

        [Fact]
        public void A_page_with_no_table_still_asks_for_the_cell_of_the_page_before()
        {
            var project = Ducts();
            Run();
            frame.Open(project.Key, "start");
            Run();
            var results = new List<string>();
            int turn = Finish(project.Key, results.Add);
            Draft(At(project), 1, "Length", "5000");
            Finished(turn);
            Assert.StartsWith("Ducts: '5000' in Length", Assert.Single(results));
        }

        [Fact]
        public void Typing_is_told_when_the_open_project_changes_closes_or_a_waiting_value_ends()
        {
            SampleProject two = Ducts();
            Gate gate = Open(new Gate());
            frame.Open(gate.Key, "ducts");
            Run();
            var told = new List<bool>();
            view.TypingChanged += () => told.Add(view.IsTyping(frame.ProjectKey));
            gate.Store.WritesBeforeFail = 0;
            Type(1, At(gate), 1, "Length", "42");
            gate.Edits.RetryPending();
            Assert.Equal(new[] { true, false }, told);
            Type(2, At(gate), 1, "Length", "x");
            frame.Open(two.Key, "ducts");
            Run();
            Assert.Equal(new[] { true, false, true, false }, told);
            frame.Open(gate.Key, "ducts");
            Run();
            view.Remove(gate.Key);
            Assert.Equal(new[] { true, false, true, false, true, false }, told);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void A_throwing_end_leaves_the_others_free_and_reports_the_first_fault_later(bool remove)
        {
            var project = Ducts();
            Run();
            var first = new InvalidOperationException("First");
            int calls = 0;
            view.Finish(project.Key, _ => throw first);
            view.Finish(project.Key, _ => throw new InvalidOperationException("Second"));
            view.Finish(project.Key, _ => calls++);
            if (remove)
            {
                view.Remove(project.Key);
                frame.Remove(project.Key);
            }
            else
            {
                view.Ready();
                frame.Open(project.Key, "start");
                while (calls == 0 && later.Count > 0) later.Dequeue()();
            }
            Assert.Equal(1, calls);
            Assert.Same(first, Assert.Throws<InvalidOperationException>(() => Run()));
            Run();
            Assert.Equal(1, calls);
        }

        private int Finish(string project, Action<string> ended)
        {
            view.Finish(project, ended);
            var request = PageMessage.Read(Assert.Single(Sent()));
            Assert.Equal("finish", request.Name);
            return request.Number("turn");
        }

        private FrameAnswer Finished(int turn) => Say(new JsonText().Add("t", "finished").Add("v", 1).Add("turn", turn));

        [Fact]
        public void Finish_waits_for_its_own_reply_after_the_edit()
        {
            var project = Ducts();
            Run();
            var changes = new List<bool>();
            view.TypingChanged += () => changes.Add(view.IsTyping(project.Key));
            Draft(At(project), 1, "Length", "5");
            Draft(At(project), 1, "Length", "50");
            var results = new List<string>();
            int first = Finish(project.Key, results.Add);
            int second = Finish(project.Key, reason =>
            {
                Assert.Equal(CellValue.FromNumber(5000), Length(project, "D-01"));
                results.Add(reason);
            });
            Assert.NotEqual(first, second);
            Assert.Equal(FrameAnswer.Dropped, Finished(second + 100));
            Type(1, At(project), 1, "Length", "5000");
            Assert.Contains("\"answer\"", Assert.Single(Sent()));
            Assert.Empty(results);
            Assert.Equal(FrameAnswer.Done, Finished(second));
            Assert.Equal(FrameAnswer.Dropped, Finished(second));
            Assert.Null(Assert.Single(results));
            Finished(first);
            Assert.Equal(new string[] { null, null }, results);
            Assert.Equal(new[] { true, false }, changes);
        }

        [Fact]
        public void Finish_finds_a_draft_or_a_refusal_on_another_page()
        {
            var project = Ducts();
            Run();
            Draft(At(project), 1, "Length", "5000");
            frame.Open(project.Key, "fittings");
            Run();
            Select(At(project, "fittings"), "fittings");
            var results = new List<string>();
            Finished(Finish(project.Key, results.Add));
            Assert.Equal("Ducts: '5000' in Length is not finished. Go to its cell and press Enter, or Esc.", Assert.Single(results));
            frame.Open(project.Key, "ducts");
            Assert.Contains(Run(), text => text.Contains("\"draft\""));
            Type(1, At(project), 1, "Length", "x");
            frame.Open(project.Key, "fittings");
            Run();
            Finished(Finish(project.Key, results.Add));
            Assert.Equal("Ducts: 'Length' needs a number, not the text 'x'.", results.Last());
            Assert.True(view.IsTyping(project.Key));
        }

        [Fact]
        public void Reload_repeats_the_turn_after_the_tables_and_removal_ends_it_once()
        {
            var project = Ducts();
            Run();
            var results = new List<string>();
            view.Finish("elsewhere", results.Add);
            Assert.Null(Assert.Single(results));
            int turn = Finish(project.Key, results.Add);
            view.Ready();
            frame.Ready();
            string[] again = Run();
            Assert.Contains("\"table\"", again[again.Length - 2]);
            Assert.Equal(turn, PageMessage.Read(again.Last()).Number("turn"));
            view.Remove(project.Key);
            Assert.Equal(FrameAnswer.Dropped, Finished(turn));
            Assert.Equal(new string[] { null, null }, results);
        }

        [Fact]
        public void Escape_ends_typing_and_disposal_forgets_the_callback()
        {
            var project = Ducts();
            Run();
            int changes = 0;
            view.TypingChanged += () => changes++;
            Draft(At(project), 1, "Length", "5");
            Say(Named("draft", At(project), "ducts", 1, "Length").Add("text", "").Add("open", false));
            Assert.Equal(2, changes);
            int turn = Finish(project.Key, _ => Assert.Fail("Disposed"));
            view.Dispose();
            Assert.Equal(FrameAnswer.Dropped, Finished(turn));
        }

        [Fact]
        public void A_walk_through_the_pages_loses_nothing_that_was_typed()
        {
            SampleProject project = Ducts();
            string ducts = At(project), fittings = At(project, "fittings");
            string[] first = Run();
            Assert.Equal(new[] { "frame", "table ducts", "table sizes" }, Kinds(first));
            Assert.Contains(new JsonText().Add("page", ducts).Add("tables", new[] { "ducts", "sizes" }).ToString().Trim('{', '}'), first[1]);
            Assert.Equal(2, view.Sessions);

            Assert.Equal(FrameAnswer.Done, Type(1, ducts, 1, "Length", "4200.5"));
            Assert.Equal(@"{""t"":""answer"",""v"":1,""id"":""ducts"",""edit"":1,""cells"":[{""row"":1,""at"":2,""text"":""4201"",""open"":""4200.5""}]}", Assert.Single(Sent()));

            Type(2, ducts, 2, "Length", "3,1");
            string refused = Assert.Single(Sent());
            Assert.StartsWith(@"{""t"":""answer"",""v"":1,""id"":""ducts"",""edit"":2,""state"":""refused"",", refused);
            Assert.Contains(Refused, refused);

            Assert.Equal(FrameAnswer.Done, Type(3, ducts, 1, "Width", "700", "sizes"));
            string[] width = Sent();
            Assert.Equal(new[] { "answer sizes", "rows ducts" }, Kinds(width));
            Assert.Contains(@"{""t"":""rows"",""v"":1,""id"":""ducts"",""cells"":[{""row"":1,""at"":3,""text"":""0.882""}]}", width);

            frame.Open(project.Key, "fittings");
            string[] opened = Run();
            Assert.Equal(new[] { "frame", "table fittings" }, Kinds(opened));
            Assert.Contains(@"""choice"":{""label"":""Duct"",""chosen"":""D-01"",", opened[0]);
            Assert.Contains(@"""last"":3,", opened[1]);
            Assert.Equal(3, view.Sessions);

            Assert.Equal(FrameAnswer.Done, Select(fittings, "fittings"));
            Assert.Equal(2, view.Sessions);
            Assert.Empty(Run());

            Assert.Equal(FrameAnswer.Done, Choose(project, "D-02"));
            string[] chosen = Run();
            Assert.Equal(new[] { "frame", "table fittings" }, Kinds(chosen));
            Assert.Contains(@"""chosen"":""D-02""", chosen[0]);
            Assert.EndsWith(@"""rows"":[]}", chosen[1]);
            Assert.Equal(FrameAnswer.Dropped, Choose(project, "D-09"));

            frame.Open(project.Key, "ducts");
            string[] back = Run();
            Assert.Equal(new[] { "frame", "table ducts", "table sizes" }, Kinds(back));
            Assert.Contains(StillRefused, back[1]);

            // On its way while the window opens another page: before the page is told, and after it.
            frame.Open(project.Key, "start");
            Assert.Equal(FrameAnswer.Done, Type(4, ducts, 1, "Length", "5000"));
            Assert.Equal(new[] { "answer ducts", "frame", "words" }, Kinds(Run()));
            Assert.Equal(FrameAnswer.Done, Type(5, ducts, 1, "Length", "5001"));
            Assert.Equal(CellValue.FromNumber(5001), Length(project, "D-01"));
            Assert.DoesNotContain(Kinds(Sent()), kind => kind != "frame");

            frame.Open(project.Key, "ducts");
            Run();
            view.Ready();
            frame.Ready();
            string[] again = Run();
            Assert.Equal(new[] { "frame", "table ducts", "table sizes" }, Kinds(again));
            Assert.All(again.Skip(1), table => Assert.Contains(@"""last"":5,", table));
            Assert.Contains(StillRefused, again[1]);
        }

        [Fact]
        public void A_value_goes_to_the_project_it_was_typed_in()
        {
            SampleProject one = Ducts();
            Run();
            SampleProject two = Ducts("ducts");
            Assert.Equal(new[] { "frame", "table ducts", "table sizes" }, Kinds(Run()));
            Assert.Equal(4, view.Sessions);

            Assert.Equal(FrameAnswer.Done, Type(1, At(one), 1, "Length", "1"));
            Assert.Equal(CellValue.FromNumber(1), Length(one, "D-01"));
            Assert.Equal(CellValue.FromNumber(4200), Length(two, "D-01"));
            Assert.DoesNotContain(Kinds(Run()), kind => kind != "frame");

            Select(At(two), "ducts");
            Assert.Equal(2, view.Sessions);
            Assert.Equal(FrameAnswer.Dropped, Type(2, At(one), 1, "Length", "2"));
            Assert.Equal(CellValue.FromNumber(1), Length(one, "D-01"));

            Type(3, At(two), 2, "Length", "3,1");
            view.Remove(two.Key);
            frame.Remove(two.Key);
            Assert.Equal(0, view.Sessions);
            Assert.Equal(new[] { "frame", "table ducts", "table sizes" }, Kinds(Run()).SkipWhile(k => k != "frame"));
        }

        [Fact]
        public void A_page_opened_again_before_it_was_let_go_keeps_its_sessions()
        {
            SampleProject project = Ducts();
            Run();
            frame.Open(project.Key, "start");
            Run();
            frame.Open(project.Key, "ducts");
            Run();
            Assert.Equal(2, view.Sessions);
            Assert.Equal(FrameAnswer.Done, Type(1, At(project), 1, "Length", "5000"));
            Assert.Equal(new[] { "answer ducts" }, Kinds(Sent()));
        }

        [Fact]
        public void A_project_that_was_closed_takes_no_value()
        {
            SampleProject one = Ducts();
            Run();
            Ducts("ducts");
            Run();
            view.Remove(one.Key);
            Assert.Equal(2, view.Sessions);
            Assert.Equal(FrameAnswer.Dropped, Type(1, At(one), 1, "Length", "5000"));
            Assert.Equal(CellValue.FromNumber(4200), Length(one, "D-01"));
        }

        [Fact]
        public void A_column_with_a_fault_does_not_keep_the_next_page_away()
        {
            SampleProject project = Ducts();
            Run();
            // The volume is no number then, and the product throws.
            // Both, since a 32-bit program works with greater numbers than it can keep.
            Record.Exception(() => Type(1, At(project), 1, "Width", "1e308", "sizes"));
            Assert.ThrowsAny<Exception>(() => Type(2, At(project), 1, "Height", "1e308", "sizes"));
            while (later.Count > 0) { try { later.Dequeue()(); } catch (ArgumentException) { } }
            Sent();
            frame.Open(project.Key, "fittings");
            Exception fault = Record.Exception(() => { while (later.Count > 0) later.Dequeue()(); });
            Assert.Equal(new[] { "frame", "table fittings" }, Kinds(Sent()));
            Assert.Null(fault);
        }

        [Fact]
        public void A_page_with_no_body_leaves_the_one_before_it_too()
        {
            SampleProject project = Ducts();
            Run();
            RowSnapshot[] rows = project.Edits.Current.Tables["ducts"].Rows.ToArray();
            var none = new EditBatch("Delete");
            foreach (RowSnapshot row in rows) none.DeleteRow("ducts", new RowRef(row.Key, row.SheetRow));
            Assert.Equal(EditStatus.Written, project.Edits.Submit(none).Status);
            frame.Open(project.Key, "fittings");
            Run();
            Assert.Equal(2, view.Sessions);
            Assert.Equal(FrameAnswer.Dropped, Select(At(project, "fittings"), "fittings"));
            Assert.Equal(0, view.Sessions);
        }

        [Fact]
        public void With_no_message_a_page_goes_when_the_user_has_moved_on_twice()
        {
            SampleProject project = Ducts();
            Run();
            frame.Open(project.Key, "start");
            Run();
            Assert.Equal(2, view.Sessions);
            frame.Open(project.Key, "losses");
            Run();
            Assert.Equal(0, view.Sessions);
            Assert.Equal(FrameAnswer.Dropped, Type(1, At(project), 1, "Length", "1"));
        }

        [Fact]
        public void A_renamed_size_sends_the_ducts_with_the_new_list_and_keeps_the_half_typed_cell()
        {
            SampleProject project = Ducts();
            Run();
            Assert.Equal(FrameAnswer.Done, Draft(At(project), 1, "Length", "42"));
            Assert.Equal(FrameAnswer.Done, Type(1, At(project), 2, "Size", "C", "sizes"));
            Sent();
            string table = Run().Single(m => m.StartsWith(@"{""t"":""table""", StringComparison.Ordinal) && m.Contains(@"""id"":""ducts"""));
            Assert.Contains(@"""list"":[""A"",""C""]", table);
            Assert.Contains(@"""draft"":{""row"":1,""at"":2,""text"":""42""}", table);
            Assert.Equal(2, view.Sessions);
        }

        [Fact]
        public void A_half_typed_cell_comes_back_after_a_restart_and_after_another_page()
        {
            SampleProject project = Ducts();
            Run();
            Draft(At(project), 1, "Length", "42");
            const string half = @"""draft"":{""row"":1,""at"":2,""text"":""42""}";
            view.Ready();
            frame.Ready();
            Assert.Contains(half, Run()[1]);

            frame.Open(project.Key, "fittings");
            Run();
            Select(At(project, "fittings"), "fittings");
            Assert.Equal(2, view.Sessions);
            frame.Open(project.Key, "ducts");
            Assert.Contains(half, Run()[1]);
        }

        [Fact]
        public void What_is_no_table_s_is_not_taken()
        {
            SampleProject project = Ducts();
            Run();
            Assert.Equal(FrameAnswer.Dropped, Type(1, At(project), 1, "Length", "1", "x"));
            Assert.Equal(FrameAnswer.Dropped, Select("x", "ducts"));
            foreach (string name in new[] { "choose", "open" })
                Assert.Equal(FrameAnswer.NotMine, Say(new JsonText().Add("t", name).Add("v", 1)));
            Assert.Empty(Sent());
        }

        private FrameAnswer Focus(string page, int row, bool here = true, string table = "ducts") =>
            Say(Named("select", page, table, row, "Mark").Add("here", here));

        private FrameAnswer Rows(string page, string rows = null, string table = "ducts")
        {
            var message = new JsonText().Add("v", 1).Add("page", page).Add("table", table);
            return Say(rows == null ? message.Add("t", "add") : message.Add("t", "delete").Add("rows", rows).Add("edit", 2));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Add_shows_one_local_row_before_sending_the_cursor(bool ready)
        {
            Gate gate = Open(new Gate());
            string page = At(gate);
            if (ready) view.Ready();
            foreach (string rows in new string[] { null, "1" })
            {
                Assert.Equal(FrameAnswer.Dropped, Rows("other", rows));
                Assert.Equal(FrameAnswer.Dropped, Rows(page, rows, "other"));
            }
            Assert.Empty(Sent());
            Assert.Equal(FrameAnswer.Done, Rows(page));
            string[] messages = Sent();
            Assert.Equal(2, messages.Length);
            Assert.StartsWith(ready ? "{\"t\":\"table\"" : "{\"t\":\"rows\"", messages[0]);
            Assert.Contains(ready ? "\"id\":3,\"state\":\"new\"" : "\"order\":[1,2,3]", messages[0]);
            Assert.Contains("\"state\":\"new\",\"says\":\"New, not saved yet\"", messages[0]);
            Assert.Equal(new JsonText().Add("t", "go").Add("v", 1).Add("page", page).Add("table", "ducts")
                .Add("row", 3).Add("column", "Mark").ToString(), messages[1]);
            Assert.Null(gate.Edits.UndoDescription);
            Focus(page, 3);
            Assert.Empty(gate.Typed);
            Type(1, page, 3, "Mark", "D-04");
            Assert.Equal(4, Assert.Single(gate.Typed).SheetRow);
        }

        [Fact]
        public void Selection_and_edits_count_across_reloads()
        {
            Gate gate = Open(new Gate());
            string page = At(gate);
            Focus(page, -1, false);
            Focus(page, -1, false, "sizes");
            Assert.Empty(gate.Typed);
            view.Ready();
            frame.Ready();
            Assert.All(Run().Skip(1), t => Assert.Contains("\"lowest\":-1", t));
            Type(1, page, -2, "Mark", "D-03");
            Sent();
            view.Ready();
            frame.Ready();
            Assert.All(Run().Skip(1), t => Assert.Contains("\"lowest\":-2", t));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Only_the_first_stay_on_a_row_counts(bool leaveBeforeWriting)
        {
            Gate gate = Open(new Gate());
            string page = At(gate);
            Focus(page, -1);
            if (leaveBeforeWriting) { Focus(page, -3); Focus(page, -1); }
            Assert.Empty(gate.Typed);
            Type(1, page, -1, "Mark", "D-03");
            Focus(page, -1);
            Focus(page, 1, false, "sizes");
            if (!leaveBeforeWriting)
            {
                TypedRow row = Assert.Single(gate.Typed);
                Assert.Equal(("ducts", 4), (row.TableId, row.SheetRow));
            }
            Focus(page, -1, false);
            Focus(page, -3);
            Focus(page, -1);
            Run();
            if (leaveBeforeWriting) Assert.Empty(gate.Typed);
            else Assert.Collection(gate.Typed, Assert.NotNull, Assert.Null);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_late_insert_never_restarts_typing(bool conflict)
        {
            Gate gate = Open(new Gate());
            string page = At(gate);
            gate.Store.InsertsBeforeFail = 0;
            Focus(page, -1);
            Type(1, page, -1, "Mark", "D-03");
            string answer = Assert.Single(Sent());
            Assert.Contains("\"state\":\"waiting\"", answer);
            Assert.Contains("\"marks\":[{\"row\":-1,\"state\":\"adding\",\"says\":\"New, not saved yet\"}]", answer);
            Focus(page, -3);
            if (conflict) gate.Store.FailInserts = WriteOutcome.Conflict;
            gate.Edits.RetryPending();
            Assert.Contains(conflict ? "\"row\":-1,\"state\":\"new\",\"says\":\"New, not saved yet\",\"reason\":" :
                "\"marks\":[{\"row\":-1}]", Sent().First());
            Run();
            Assert.Empty(gate.Typed);
        }

        [Fact]
        public void A_busy_delete_keeps_the_row_until_retry()
        {
            Gate gate = Open(new Gate());
            gate.Store.Inner.FailNext(WriteOutcome.Busy);
            Rows(At(gate), "1");
            Assert.Contains("\"marks\":[{\"row\":1,\"state\":\"deleting\",\"says\":\"Being deleted\"}]", Assert.Single(Sent()));
            gate.Edits.RetryPending();
            Assert.Contains("\"edit\":2,\"order\":[2]", Sent().First());
        }

        [Fact]
        public void A_moved_row_is_told_again_then_ended_when_deleted()
        {
            Gate gate = Open(new Gate());
            string page = At(gate);
            Focus(page, -1);
            Type(1, page, -1, "Mark", "D-03");
            gate.Store.Inner.DeleteRows(DuctX.Ducts, new[] { new RowRef("D-01", 2) });
            gate.Edits.Reload();
            Assert.Single(gate.Typed);
            Run();
            Assert.Equal(new[] { 4, 3 }, gate.Typed.Select(row => row.SheetRow));
            Rows(page, "-1");
            Assert.Null(gate.Typed.Last());
        }

        [Fact]
        public void Leaving_a_project_ends_typing_and_its_late_selection_does_nothing()
        {
            Gate gate = Open(new Gate());
            Focus(At(gate), -1);
            Type(1, At(gate), -1, "Mark", "D-03");
            Ducts("ducts");
            Run();
            Focus(At(gate), -1);
            Assert.Collection(gate.Typed, Assert.NotNull, Assert.Null);
        }

        [Fact]
        public void A_button_ends_typing_before_running()
        {
            Gate gate = Open(new Gate());
            Focus(At(gate), -1);
            Type(1, At(gate), -1, "Mark", "D-03");
            gate.CanRun = false;
            Assert.Equal(FrameAnswer.Dropped, frame.Receive(PageMessage.Read(@"{""t"":""press"",""v"":1,""button"":1,""confirmed"":false}")));
            Assert.Single(gate.Typed);
            gate.CanRun = true;
            gate.Job = () => Assert.Collection(gate.Typed, Assert.NotNull, Assert.Null);
            Assert.Equal(FrameAnswer.Done, frame.Receive(PageMessage.Read(@"{""t"":""press"",""v"":1,""button"":1,""confirmed"":false}")));
            Assert.Collection(gate.Typed, Assert.NotNull, Assert.Null);
        }

        [Fact]
        public void A_read_only_project_explains_both_buttons_and_refuses_the_edits()
        {
            Gate gate = Open(new Gate());
            gate.ReadOnlyReason = "Locked";
            gate.Edits.ReadOnly = true;
            frame.Ready();
            string head = Run().Single(m => m.Contains("\"id\":\"ducts\",\"last\""));
            foreach (string field in new[] { "addOff", "deleteOff", "readOnly" })
                Assert.Contains("\"" + field + "\":\"Locked\"", head);
            Assert.Contains("\"deletes\":true", head);
            Assert.DoesNotContain("\"newRow\"", head);
            Type(1, At(gate), 1, "Mark", "D-04");
            Rows(At(gate), "1");
            Rows(At(gate));
            string[] answers = Sent();
            Assert.Equal(2, answers.Length);
            Assert.All(answers, a => Assert.Contains("\"state\":\"refused\",\"reason\":\"Locked\"", a));
        }

        private Gate Typing(Gate gate = null)
        {
            gate = Open(gate ?? new Gate());
            Focus(At(gate), -1);
            Type(1, At(gate), -1, "Mark", "D-03");
            Run();
            Assert.Equal(4, Assert.Single(gate.Typed).SheetRow);
            return gate;
        }

        [Theory]
        [InlineData("loading")]
        [InlineData("removed table")]
        [InlineData("closed project")]
        [InlineData("closed window")]
        public void Typing_ends_when_the_table_disappears(string how)
        {
            Gate gate = Typing();
            switch (how)
            {
                case "loading": gate.Become(PageState.Loading); break;
                case "removed table": gate.Change("sizes"); break;
                case "closed project": view.Remove(gate.Key); break;
                case "closed window": view.Dispose(); break;
            }
            Run();
            Assert.Collection(gate.Typed, Assert.NotNull, Assert.Null);
        }

        [Fact]
        public void Returning_to_an_added_row_never_restarts_typing()
        {
            Gate gate = Open(new Gate());
            string page = At(gate);
            Rows(page);
            Focus(page, 3);
            Focus(page, 1);
            Focus(page, 3);
            Type(1, page, 3, "Mark", "D-03");
            Run();
            Assert.Equal(3, gate.Edits.Current.Tables["ducts"].Rows.Count);
            Assert.Empty(gate.Typed);
        }

        [Fact]
        public void A_late_selection_of_a_deleted_Add_row_leaves_no_typing_to_check()
        {
            Gate gate = Open(new Gate());
            string page = At(gate);
            Rows(page);
            Rows(page, "3");
            Assert.Contains(Sent(), text => text.Contains("\"order\":[1,2]"));
            Focus(page, 3);
            Run();
            // Unlike a negative new-row line, this id can never become a row later.
            gate.Edits.ReadOnly = true;
            view.FollowReadOnly();
            Assert.Contains(Sent(), text => text.Contains("\"readOnly\""));
            Assert.Empty(later);
            Assert.Empty(gate.Typed);
        }

        [Fact]
        public void A_retry_reports_the_sheet_row_after_the_answer_without_another_message()
        {
            Gate gate = Open(new Gate());
            gate.Store.InsertsBeforeFail = 0;
            Focus(At(gate), -1);
            Type(1, At(gate), -1, "Mark", "D-03");
            Assert.Contains("\"state\":\"waiting\"", Assert.Single(Run()));
            gate.Edits.RetryPending();
            Assert.Empty(gate.Typed);
            Run();
            Assert.Equal(4, Assert.Single(gate.Typed).SheetRow);
        }

        [Fact]
        public void Moving_the_table_alone_reports_the_new_sheet_row_without_an_answer()
        {
            Gate gate = Typing();
            string[] headers = { "Mark", "Size", "Length" };
            var rows = gate.Edits.Current.Tables["ducts"].Rows.Select(row => headers.Select(h => row[h]).ToArray()).ToArray();
            gate.Store.Inner.Remove("ducts");
            gate.Store.Inner.Add("ducts", "DuctX_Ducts", 8, headers, rows);
            gate.Edits.Reload();
            Assert.Single(gate.Typed);
            Assert.Empty(Run());
            Assert.Equal(new[] { 4, 11 }, gate.Typed.Select(row => row.SheetRow));
        }

        [Fact]
        public void A_late_selection_cannot_start_typing_on_the_previous_page()
        {
            Gate gate = Open(new Gate());
            Type(1, At(gate), -1, "Mark", "D-03");
            frame.Open(gate.Key, "start");
            Run();
            Assert.Equal(FrameAnswer.Done, Focus(At(gate), -1));
            Run();
            Assert.Empty(gate.Typed);
        }

        [Fact]
        public void A_late_add_reaches_the_previous_page_without_moving_the_cursor()
        {
            Gate gate = Open(new Gate());
            frame.Open(gate.Key, "start");
            Run();
            Assert.Equal(FrameAnswer.Done, Rows(At(gate)));
            Assert.Empty(Run());
            frame.Open(gate.Key, "ducts");
            Assert.Contains(Run(), text => text.Contains("\"id\":3,\"state\":\"new\""));
        }

        [Fact]
        public void A_button_that_asks_first_ends_typing_only_on_confirmation()
        {
            Gate gate = Typing(new Gate(confirm: new ConfirmRequest("Run?", null, "Run")));
            FrameAnswer Press(bool confirmed) => frame.Receive(PageMessage.Read(new JsonText().Add("t", "press").Add("v", 1)
                .Add("button", 1).Add("confirmed", confirmed).ToString()));
            Assert.Equal(FrameAnswer.Dropped, Press(false));
            Assert.Single(gate.Typed);
            gate.Job = () => Assert.Collection(gate.Typed, Assert.NotNull, Assert.Null);
            Assert.Equal(FrameAnswer.Done, Press(true));
            Assert.Collection(gate.Typed, Assert.NotNull, Assert.Null);
        }

        [Fact]
        public void Add_without_a_typed_column_shows_the_row_without_go()
        {
            Gate gate = Open(new Gate());
            gate.ChangeTo(new TablePart(DuctX.Ducts).WithWords(new TablePartWords("Add", "New", "Empty"))
                .WithNewRow(null, "Mark", "Size", "Length"));
            Run();
            Assert.Equal(FrameAnswer.Done, Rows(At(gate)));
            Assert.Contains("\"order\":[1,2,3]", Assert.Single(Run()));
        }

        [Fact]
        public void A_table_without_Add_still_explains_read_only_access()
        {
            Gate gate = Open(new Gate());
            gate.ChangeTo(new TablePart(DuctX.Ducts));
            Run();
            gate.ReadOnlyReason = "Locked";
            gate.Edits.ReadOnly = true;
            view.FollowReadOnly();
            string table = Assert.Single(Run());
            Assert.Contains("\"readOnly\":\"Locked\"", table);
            Assert.Contains("\"deleteOff\":\"Locked\"", table);
            Assert.DoesNotContain("\"addOff\"", table);
            Assert.DoesNotContain("\"add\"", table);
        }

        private readonly Clipboard clipboard = new();

        private sealed class Clipboard : IWindowClipboard
        {
            public string Text = "5", Xml;
            public bool Busy, Failed;
            public int Reads;
            public string ReadText()
            {
                Reads++;
                if (Busy) throw new System.Runtime.InteropServices.ExternalException();
                return Text;
            }

            public string ReadSpreadsheet(string text, out bool failed)
            {
                Assert.Equal(Text, text);
                failed = Failed;
                return Xml;
            }
        }

        private FrameAnswer Block(string page, string name = "paste", string rows = "1", string columns = "6:Length", int edit = 1) =>
            Say(new JsonText().Add("t", name).Add("v", 1).Add("page", page).Add("table", "ducts")
                .Add("edit", edit).Add("rows", rows).Add("columns", columns));

        private FrameAnswer Step(string page, int edit = 2, string name = "undo", string project = null) =>
            Say(new JsonText().Add("t", name).Add("v", 1).Add("page", page).Add("project", project ?? frame.ProjectKey ?? "").Add("edit", edit));

        private Gate EmptySavedRow(int row = -1)
        {
            var gate = Open(new Gate());
            string page = At(gate);
            if (row == 3) Rows(page);
            if (row == -3) Say(Named("add", page, "ducts", row, "Mark").Add("edit", 1));
            Focus(page, row);
            int edit = row == -3 ? 2 : 1;
            Type(edit, page, row, "Size", "B");
            Focus(page, -2);
            Say(Named("select", page, "ducts", row, "Size").Add("here", true));
            Assert.Equal(FrameAnswer.Done, Block(page, "clear", row.ToString(), "4:Size", edit + 1));
            Run();
            Assert.Equal(new[] { 1, 2, row }, view.SessionOf("ducts").Rows);
            return gate;
        }

        [Theory]
        [InlineData(3)]
        [InlineData(-3)]
        [InlineData(-1)]
        public void Empty_saved_row_takes_the_next_size(int row)
        {
            var gate = EmptySavedRow(row);
            Type(view.SessionOf("ducts").HighestEdit + 1, At(gate), row, "Size", "A7");
            var rows = gate.Edits.Current.Tables["ducts"].Rows;
            Assert.Equal("D-02", rows[1].Key);
            Assert.Equal(new[] { "A", "A", "A7" }, rows.Select(r => r["Size"].Text));
            Assert.Equal(row, view.SessionOf("ducts").Rows.Last());
        }

        [Theory]
        [InlineData("arrow")]
        [InlineData("press")]
        [InlineData("table")]
        [InlineData("page")]
        [InlineData("project")]
        public void Empty_saved_row_leaves_without_redirecting_the_cursor(string move)
        {
            using var selection = new PageSelections(frame, view.SessionOf, sent.Add);
            var gate = EmptySavedRow();
            var session = view.SessionOf("ducts");
            string page = At(gate);
            if (move == "project") Ducts("ducts");
            else if (move == "page") Assert.True(frame.Open(gate.Key, "start"));
            else
            {
                string table = move == "table" ? "sizes" : "ducts";
                int row = move == "arrow" ? 2 : 1;
                var message = PageMessage.Read(Named("select", page, table, row, "Size").Add("here", true).ToString());
                selection.Select(message);
                view.Receive(message);
                var current = gate.Content.Page("ducts").Selection.Current;
                Assert.Equal(table, current.TableId);
                Assert.Equal(row + 1, current.SheetRow);
            }
            Assert.DoesNotContain(Run(), m => m.StartsWith("{\"t\":\"go\""));
            Assert.Equal(new[] { 1, 2 }, session.Rows);
            if (move == "page") Assert.Equal("start", frame.PageId);
            if (move == "project") Assert.NotEqual(gate.Key, frame.ProjectKey);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Empty_saved_row_undo_restores_one_row_in_one_step(bool leave)
        {
            var gate = EmptySavedRow();
            if (leave) Focus(At(gate), 2);
            Step(At(gate), 3);
            Run();
            var session = view.SessionOf("ducts");
            Assert.Equal(3, session.Rows.Count);
            if (!leave) Assert.Equal(-1, session.Rows.Last());
            Assert.Equal("B", gate.Edits.Current.Tables["ducts"].Rows.Last()["Size"].Text);
            Step(At(gate), 4);
            Run();
            Assert.Equal(new[] { 1, 2 }, session.Rows);
        }

        [Fact]
        public void Empty_saved_row_does_not_block_finish_for_save_calculate_or_close()
        {
            var gate = EmptySavedRow();
            var reasons = new List<string>();
            Finished(Finish(gate.Key, reasons.Add));
            Assert.Null(Assert.Single(reasons));
            Assert.False(view.IsTyping(gate.Key));
            Assert.Equal(2, gate.Edits.Current.Tables["ducts"].Rows.Count);
            Assert.Equal(2, gate.Edits.Current.Tables["ducts"].BodyRowCount);
            Assert.Empty(view.SessionOf("ducts").Problems);
        }

        private static string Answer(string page, int edit) =>
            new JsonText().Add("t", "answer").Add("v", 1).Add("edit", edit).Add("page", page).ToString();

        [Fact]
        public void Paste_reads_once_and_uses_the_exact_number()
        {
            var project = Ducts();
            Run();
            Assert.Equal(FrameAnswer.Done, Block(At(project)));
            string answer = Assert.Single(Sent());
            Assert.Contains("\"edit\":1", answer);
            Assert.Contains("\"at\":2,\"text\":\"5\"", answer);
            Assert.Contains("\"at\":3,\"text\":\"0.001\"", answer);
            clipboard.Text = "12.12";
            const string ns = "urn:schemas-microsoft-com:office:spreadsheet";
            clipboard.Xml = $"<Workbook xmlns=\"{ns}\" xmlns:ss=\"{ns}\"><Worksheet><Table><Row><Cell>" +
                "<Data ss:Type=\"Number\">12.123456</Data></Cell></Row></Table></Worksheet></Workbook>";
            Block(At(project), edit: 2);
            Assert.Equal(CellValue.FromNumber(12.123456), Length(project, "D-01"));
            Assert.Equal(2, clipboard.Reads);
        }

        [Fact]
        public void A_paste_warns_when_excels_exact_numbers_could_not_be_read()
        {
            var project = Ducts();
            Run();
            clipboard.Text = "12.12";
            clipboard.Failed = true;
            Block(At(project));
            Assert.Contains("The numbers were pasted as Excel shows them", Assert.Single(Sent()));
            Assert.Equal(CellValue.FromNumber(12.12), Length(project, "D-01"));
        }

        [Theory]
        [InlineData("typed", true)]
        [InlineData("typed", false)]
        [InlineData("delete", true)]
        [InlineData("delete", false)]
        [InlineData("paste", true)]
        [InlineData("paste", false)]
        [InlineData("fill", true)]
        [InlineData("fill", false)]
        [InlineData("clear", true)]
        [InlineData("clear", false)]
        public void What_was_on_its_way_when_the_page_or_the_table_went_is_done(string name, bool page)
        {
            Gate gate = Open(new Gate());
            string ducts = At(gate);
            if (page) frame.Open(gate.Key, "start");
            else gate.Change("sizes");
            Run();

            FrameAnswer answer = name == "typed" ? Type(2, ducts, 1, "Length", "5") : name == "delete" ? Rows(ducts, "1")
                : name == "fill" ? Block(ducts, name, "1,2") : Block(ducts, name);
            Assert.Equal(FrameAnswer.Done, answer);
            if (name == "delete") Assert.Equal("D-02", Assert.Single(gate.Edits.Current.Tables["ducts"].Rows).Key);
            else Assert.Equal(name == "clear" ? CellValue.Empty : CellValue.FromNumber(name == "fill" ? 1001 : 5), Length(gate, name == "fill" ? "D-02" : "D-01"));
            // The page shows another body now, so nothing of this table goes to it.
            Assert.DoesNotContain(Run(), text => text.Contains("\"id\":\"ducts\""));
        }

        [Theory]
        [InlineData("paste", "1", true)]
        [InlineData("paste", "1", false)]
        [InlineData("fill", "2", true)]
        [InlineData("fill", "2", false)]
        public void A_late_block_that_needs_a_row_it_does_not_name_is_refused(string name, string rows, bool page)
        {
            Gate gate = Open(new Gate(3));
            string ducts = At(gate);
            if (page) frame.Open(gate.Key, "start");
            else gate.Change("sizes");
            // The rows change places meanwhile, and the page that asked never hears of it.
            string[] headers = { "Mark", "Size", "Length" };
            var read = gate.Edits.Current.Tables["ducts"].Rows.Select(row => headers.Select(h => row[h]).ToArray()).ToArray();
            gate.Store.Inner.Remove("ducts");
            gate.Store.Inner.Add("ducts", "DuctX_Ducts", 1, headers, new[] { read[0], read[2], read[1] });
            gate.Edits.Reload();
            Run();

            clipboard.Text = "5\n6";
            Assert.Equal(FrameAnswer.Done, Block(ducts, name, rows));
            Assert.Equal(new[] { 1001d, 1003, 1002 }, gate.Edits.Current.Tables["ducts"].Rows.Select(row => row["Length"].Number));
            string words = name == "paste" ? "The page changed before the paste arrived, so nothing was pasted. Paste it again."
                : "The page changed before the fill arrived, so nothing was filled. Fill it again.";
            Assert.Equal(new JsonText().Add("t", "answer").Add("v", 1).Add("edit", 1).Add("page", page ? At(gate, "start") : ducts)
                .Add("state", "refused").Add("says", words).ToString(), Assert.Single(Run()));
        }

        [Theory]
        [InlineData("1,2", "5\n6", 2)]
        [InlineData("1", "5", 2)]
        [InlineData("-1", "5\n6", 4)]
        public void A_late_paste_that_names_all_its_rows_is_done(string rows, string text, int count)
        {
            Gate gate = Open(new Gate());
            string ducts = At(gate);
            frame.Open(gate.Key, "start");
            Run();
            clipboard.Text = text;
            Block(ducts, "paste", rows, rows == "-1" ? "4:Mark" : "6:Length");
            Assert.Empty(Run());
            TableSnapshot table = gate.Edits.Current.Tables["ducts"];
            Assert.Equal(count, table.Rows.Count);
            if (rows == "-1") Assert.Equal(new[] { "5", "6" }, table.Rows.Skip(2).Select(row => row.Key));
            else Assert.Equal(CellValue.FromNumber(5), Length(gate, "D-01"));
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void A_restart_ends_what_was_on_its_way_before_it(bool page)
        {
            Gate gate = Open(new Gate());
            string ducts = At(gate);
            if (page) frame.Open(gate.Key, "start");
            else gate.Change("sizes");
            Run();
            view.Ready();
            Assert.Equal(FrameAnswer.Dropped, Block(ducts));
            Assert.Equal(0, clipboard.Reads);
            Assert.Equal(CellValue.FromNumber(1001), Length(gate, "D-01"));
        }

        [Theory]
        [InlineData("2", "6:Length", "5\n6", 3, 6)]
        [InlineData("-1", "4:Mark", "D-03\tA\t9", -1, 9)]
        public void Paste_writes_a_new_row(string rows, string columns, string text, int id, int length)
        {
            var project = Ducts();
            Run();
            clipboard.Text = text;
            Block(At(project), "paste", rows, columns);
            string answer = Sent().First();
            Assert.Contains("\"order\":[1,2," + id + "]", answer);
            Assert.DoesNotContain("\"state\":\"new\"", answer);
            Assert.Equal(CellValue.FromNumber(length), project.Edits.Current.Tables["ducts"].Rows.Last()["Length"]);
        }

        private void FittingBlock(string page, string name, string rows) =>
            Assert.Equal(FrameAnswer.Done, Say(new JsonText().Add("t", name).Add("v", 1).Add("page", page).Add("table", "fittings")
                .Add("edit", 1).Add("rows", rows).Add("columns", "4:Kind")));

        [Theory]
        [InlineData("2,-1", "Tee\nDamper", "Bend,Tee,Damper")]
        [InlineData("2,-1", "Tee", "Bend,Tee,Tee")]
        [InlineData("2,-1", "Tee\nBend\nDamper", "Bend,Tee,Bend,Damper")]
        [InlineData("-1", "Tee\nBend", "Bend,Damper,Tee,Bend")]
        [InlineData("2,-1", "Tee\n\n", "Bend,Tee")]
        public void New_line_paste_is_one_step(string rows, string text, string expected)
        {
            var project = Ducts("fittings");
            string page = At(project, "fittings");
            Run();
            string Kinds() => string.Join(",", project.Edits.Current.Tables["fittings"].Rows.Select(r => r["Kind"].Text));
            clipboard.Text = text;
            FittingBlock(page, "paste", rows);
            Assert.DoesNotContain(Run(), m => m.Contains("refused"));
            Assert.Equal(expected, Kinds());
            Step(page);
            Assert.Equal("Bend,Damper", Kinds());
        }

        [Theory]
        [InlineData("paste", false)]
        [InlineData("fill", false)]
        [InlineData("paste", true)]
        [InlineData("fill", true)]
        public void New_line_block_distinguishes_a_hidden_fitting_from_a_deleted_one(string name, bool deleted)
        {
            var project = Ducts("fittings");
            string page = At(project, "fittings");
            Run();
            var row = project.Edits.Current.Tables["fittings"].Rows[0];
            if (deleted) project.Edits.Submit(new EditBatch("Delete").DeleteRow("fittings", new RowRef(row.Key, row.SheetRow)));
            else Choose(project, "D-02");
            Run();
            clipboard.Text = "Tee";
            FittingBlock(page, name, "1");
            string reason = deleted ? "This row was deleted, so the value was not saved."
                : name == "paste" ? "The page changed before the paste arrived, so nothing was pasted. Paste it again."
                : "The page changed before the fill arrived, so nothing was filled. Fill it again.";
            Assert.Contains(Run(), m => m.Contains("refused") && m.Contains(reason));
            Assert.Equal(deleted ? 1 : 2, project.Edits.Current.Tables["fittings"].Rows.Count);
        }

        [Theory]
        [InlineData("paste", "pasted. Paste")]
        [InlineData("fill", "filled. Fill")]
        public void A_block_with_a_later_row_that_went_to_another_duct_is_refused_whole(string name, string words)
        {
            var project = Ducts("fittings");
            string page = At(project, "fittings");
            Run();
            var row = project.Edits.Current.Tables["fittings"].Rows[1];
            project.Edits.Submit(new EditBatch("Move").Set("fittings", new RowRef(row.Key, row.SheetRow), "Duct", CellValue.FromText("D-02")));
            Run();
            clipboard.Text = "Tee\nTee";
            FittingBlock(page, name, "1,2");
            Assert.Contains(Run(), m => m.Contains("refused") && m.Contains(words));
            Assert.Equal(new[] { "Bend", "Damper" }, project.Edits.Current.Tables["fittings"].Rows.Select(r => r["Kind"].Text));
        }

        [Fact]
        public void A_paste_on_the_new_row_line_alone_takes_the_place_of_its_draft()
        {
            var project = Ducts("fittings");
            string page = At(project, "fittings");
            Run();
            Say(Named("draft", page, "fittings", -1, "Kind").Add("text", "Da").Add("open", true));
            clipboard.Text = "Tee";
            FittingBlock(page, "paste", "-1");
            Assert.DoesNotContain(Run(), m => m.Contains("refused"));
            Assert.Equal("Tee", project.Edits.Current.Tables["fittings"].Rows[2]["Kind"].Text);
            Assert.Null(view.SessionOf("fittings").Open);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void New_line_paste_refuses_an_invalid_line_or_an_unfinished_draft(bool draft)
        {
            var project = Ducts("fittings");
            string page = At(project, "fittings");
            Run();
            if (draft) Say(Named("draft", page, "fittings", -1, "Kind").Add("text", "Da").Add("open", true));
            clipboard.Text = draft ? "Tee\nBend" : "Tee\nInvalid";
            FittingBlock(page, "paste", "2,-1");
            string answer = Assert.Single(Run(), m => m.Contains("\"edit\":1") && m.Contains("\"t\":\"answer\""));
            Assert.Contains("\"state\":\"refused\"", answer);
            Assert.Contains(draft ? "Da' in Kind is not finished" : "Line 2 of what you copied:", answer);
            Assert.Null(project.Edits.UndoDescription);
            Assert.Equal(new[] { "Bend", "Damper" }, project.Edits.Current.Tables["fittings"].Rows.Select(r => r["Kind"].Text));
            if (draft)
            {
                Type(2, page, -1, "Kind", "Tee", "fittings");
                Assert.Equal("Tee", project.Edits.Current.Tables["fittings"].Rows[2]["Kind"].Text);
            }
        }

        [Theory]
        [InlineData("fill")]
        [InlineData("clear")]
        public void New_line_fill_or_clear_does_not_create_a_row(string name)
        {
            var project = Ducts();
            Run();
            Block(At(project), name, "2,-1");
            var answers = Run();
            Assert.Equal(2, project.Edits.Current.Tables["ducts"].Rows.Count);
            if (name == "fill")
            {
                Assert.Contains(answers, m => m.Contains("refused"));
                Assert.Equal(CellValue.FromNumber(3100), Length(project, "D-02"));
            }
            else Assert.Equal(CellValue.Empty, Length(project, "D-02"));
        }

        [Fact]
        public void New_line_is_unavailable_in_a_fixed_table()
        {
            var gate = Open(new Gate());
            gate.ChangeTo(new TablePart(DuctX.Ducts));
            Run();
            clipboard.Text = "5\n6";
            Block(At(gate), rows: "2");
            Assert.Contains(Run(), m => m.Contains("You copied more rows than there are from here to the last one."));
            Assert.Null(gate.Edits.UndoDescription);
        }

        [Fact]
        public void New_line_is_not_needed_for_a_paste_in_filtered_selection_order()
        {
            var gate = Open(new Gate(3));
            gate.ChangeTo(new TablePart(DuctX.Ducts).Showing(row => row["Mark"].Text != "D-02"));
            Run();
            clipboard.Text = "5\n6";
            Block(At(gate), rows: "3,1");
            Assert.DoesNotContain(Run(), m => m.Contains("refused"));
            Assert.Equal(new[] { 6d, 1002d, 5d }, gate.Edits.Current.Tables["ducts"].Rows.Select(r => r["Length"].Number));
        }

        [Fact]
        public void Invalid_or_dropped_paste_never_reads_or_advances_the_number()
        {
            string page = At(Ducts());
            Run();
            foreach (string columns in new[] { "", "4:Mar", "x", "1:x", "4:Markx", "2147483647:x", "4:Mark4:Mark" })
                Assert.Throws<PageMessageException>(() => Block(page, columns: columns));
            foreach (string rows in new[] { "", "1,", "0", "1,1" })
                Assert.Throws<PageMessageException>(() => Block(page, rows: rows));
            Assert.Equal(FrameAnswer.Dropped, Block("other"));
            view.Ready();
            Assert.Equal(FrameAnswer.Dropped, Block(page));
            frame.Ready();
            Assert.Contains("\"last\":0", Run()[1]);
            Assert.Equal(0, clipboard.Reads);
        }

        [Fact]
        public void A_repeated_edit_number_does_not_read_the_clipboard()
        {
            string page = At(Ducts());
            Run();
            Step(page, 1);
            Assert.Throws<PageMessageException>(() => Block(page));
            Assert.Equal(0, clipboard.Reads);
        }

        [Fact]
        public void Empty_clipboard_and_missing_clear_row_do_nothing_and_busy_refuses_the_first_cell()
        {
            string page = At(Ducts());
            Run();
            clipboard.Text = null;
            Block(page);
            Assert.EndsWith("\"edit\":1,\"cells\":[]}", Assert.Single(Sent()));
            Block(page, "clear", "-1", edit: 2);
            Assert.EndsWith("\"edit\":2,\"cells\":[]}", Assert.Single(Sent()));
            clipboard.Busy = true;
            Block(page, edit: 3);
            string answer = Assert.Single(Sent());
            Assert.Contains("\"row\":1,\"at\":2", answer);
            Assert.Contains("\"state\":\"refused\"", answer);
            Assert.Contains("Another program is using the clipboard, so nothing was pasted. Try again.", answer);
        }

        [Theory]
        [InlineData("2")]
        [InlineData("1,2")]
        public void Fill_then_clear_four_cells_as_one_step(string rows)
        {
            var project = Ducts(populated: true);
            string page = At(project);
            Run();
            clipboard.Text = "x";
            Block(page, "paste", "1,2", "4:Mark4:Size", 3);
            string refused = Sent().First();
            Assert.Contains("\"state\":\"refused\"", refused);
            Assert.Contains("\"cells\":[{\"row\":", refused);
            Assert.Null(project.Edits.UndoDescription);
            Assert.Equal(CellValue.FromNumber(3600), Length(project, "D-02"));
            Block(page, "fill", rows, "4:Size", 4);
            var edits = project.Edits;
            Assert.Equal(CellValue.FromText("A"), edits.Current.Tables["ducts"].Rows.Last()["Size"]);
            Block(page, "clear", "1,2", "4:Size6:Length", 5);
            Assert.All(edits.Current.Tables["ducts"].Rows, r => Assert.True(r["Size"].IsBlank && r["Length"].IsBlank));
            Step(page, 6);
            Assert.All(edits.Current.Tables["ducts"].Rows, r => Assert.True(!r["Size"].IsBlank && !r["Length"].IsBlank));
        }

        [Fact]
        public void Sheet_order_alone_resends_the_head()
        {
            var gate = Open(new Gate());
            string[] headers = { "Mark", "Length", "Size" };
            var rows = gate.Edits.Current.Tables["ducts"].Rows.Select(r => headers.Select(h => r[h]).ToArray()).ToArray();
            gate.Store.Inner.Remove("ducts");
            gate.Store.Inner.Add("ducts", "DuctX_Ducts", 1, headers, rows);
            gate.Edits.Reload();
            Assert.Contains("\"copied\":[\"Mark\",\"Length\",\"Size\"]", Assert.Single(Run()));
        }

        [Fact]
        public void Undo_and_redo_tell_cells_then_the_answer_then_the_place()
        {
            string page = At(Ducts());
            Run();
            Type(1, page, 1, "Length", "5");
            Assert.Contains("\"edit\":1", Assert.Single(Sent()));
            foreach (int edit in new[] { 2, 3 })
            {
                Assert.Equal(FrameAnswer.Done, Step(page, edit, edit == 2 ? "undo" : "redo"));
                string[] messages = Sent();
                Assert.Equal(3, messages.Length);
                Assert.StartsWith("{\"t\":\"rows\"", messages[0]);
                Assert.Contains(edit == 2 ? "\"4200\"" : "\"5\"", messages[0]);
                Assert.Contains(edit == 2 ? "\"0.756\"" : "\"0.001\"", messages[0]);
                Assert.Equal(Answer(page, edit), messages[1]);
                Assert.EndsWith("\"table\":\"ducts\",\"row\":1,\"column\":\"Length\",\"edit\":" + edit + "}", messages[2]);
            }
        }

        [Fact]
        public void An_empty_step_counts_and_a_closed_page_does_not()
        {
            string page = At(Ducts());
            Run();
            Assert.Equal(FrameAnswer.Dropped, Step("other"));
            Step(page, 7);
            Assert.Equal(Answer(page, 7), Assert.Single(Sent()));
            view.Ready();
            frame.Ready();
            Assert.Contains("\"last\":7", Run()[1]);
        }

        [Theory]
        [InlineData("paste")]
        [InlineData("fill")]
        [InlineData("clear")]
        [InlineData("undo")]
        public void A_locked_project_explains_refusal(string name)
        {
            var gate = Open(new Gate());
            Type(1, At(gate), 1, "Length", "5");
            Sent();
            gate.ReadOnlyReason = "Locked";
            gate.Edits.ReadOnly = true;
            if (name == "undo") Step(At(gate));
            else Block(At(gate), name, "1,2", edit: 2);
            Assert.Contains(Sent(), m => m.Contains("\"state\":\"refused\"") && m.Contains("Locked"));
        }

        [Theory]
        [InlineData(WriteOutcome.Busy)]
        [InlineData(WriteOutcome.Locked)]
        public void Undo_and_redo_need_another_key_press_when_the_write_is_refused(WriteOutcome why)
        {
            var gate = Open(new Gate());
            string page = At(gate);
            Type(1, page, 1, "Length", "5");
            Run();

            void TryStep(string name, int edit, int before, int after, string words)
            {
                gate.Store.Inner.FailNext(why);
                Step(page, edit, name);
                Assert.Equal(new JsonText().Add("t", "answer").Add("v", 1).Add("edit", edit).Add("page", page)
                    .Add("state", "refused").Add("says", "Excel is busy, or the sheet is protected. " + words).ToString(),
                    Assert.Single(Sent()));
                Assert.Equal(CellValue.FromNumber(before), Length(gate, "D-01"));
                Assert.Empty(gate.Edits.Pending);
                gate.Edits.RetryPending();
                Assert.Empty(Run());
                Assert.Equal(CellValue.FromNumber(before), Length(gate, "D-01"));

                Step(page, edit + 1, name);
                Assert.Collection(Run(),
                    rows =>
                    {
                        Assert.StartsWith("{\"t\":\"rows\"", rows);
                        Assert.Contains("\"text\":\"" + after + "\"", rows);
                    },
                    answer => Assert.Equal(Answer(page, edit + 1), answer),
                    go => Assert.Equal(new JsonText().Add("t", "go").Add("v", 1).Add("page", page)
                        .Add("table", "ducts").Add("row", 1).Add("column", "Length").Add("edit", edit + 1).ToString(), go));
                Assert.Equal(CellValue.FromNumber(after), Length(gate, "D-01"));
            }

            TryStep("undo", 2, 5, 1001, "Nothing was undone. Press Ctrl+Z again.");
            TryStep("redo", 4, 1001, 5, "Nothing was brought back. Press Ctrl+Y again.");
        }

        [Fact]
        public void A_busy_undo_never_runs_in_either_project_after_switching()
        {
            var gate = Open(new Gate());
            Type(1, At(gate), 1, "Length", "5");
            Run();
            gate.Store.Inner.FailNext(WriteOutcome.Busy);
            Step(At(gate));
            string answer = Assert.Single(Sent());
            Assert.Contains("\"state\":\"refused\"", answer);
            Assert.Contains("Press Ctrl+Z again.", answer);

            var other = Ducts("ducts");
            Run();
            gate.Edits.RetryPending();
            other.Edits.RetryPending();
            Assert.Empty(Run());
            Assert.Equal(CellValue.FromNumber(5), Length(gate, "D-01"));
            Assert.Equal(CellValue.FromNumber(4200), Length(other, "D-01"));
        }

        [Fact]
        public void Undo_refuses_a_hand_change_without_moving_the_cursor()
        {
            var gate = Open(new Gate());
            Type(1, At(gate), 1, "Length", "5");
            Run();
            gate.Store.Inner.SetCell("ducts", 2, "Length", CellValue.FromNumber(9));
            gate.Edits.Reload();
            Run();
            Step(At(gate));
            string answer = Assert.Single(Run());
            Assert.Contains("\"state\":\"refused\"", answer);
            Assert.Contains("changed by hand", answer);
            Assert.Equal(CellValue.FromNumber(9), Length(gate, "D-01"));
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void An_absent_table_or_filtered_row_is_shown(bool move)
        {
            var project = Ducts("fittings");
            string page = At(project, "fittings");
            Run();
            Type(1, page, 1, "Kind", "Tee", "fittings");
            if (move) frame.Open(project.Key, "ducts");
            else Choose(project, "D-02");
            Run();
            Step(move ? At(project) : page);
            CheckStep(page, 2, "fittings", "Kind");
            Assert.Equal("D-01", ((TablesBody)frame.PageBody).Choice.Chosen);
            Step(page, 3, "redo");
            CheckStep(page, 3, "fittings", "Kind");
        }

        private void CheckStep(string page, int edit, string table, string column, int row = 1)
        {
            var messages = Sent();
            Assert.True(messages.Length >= 2, string.Join(Environment.NewLine, messages));
            Assert.Equal(Answer(page, edit), messages[messages.Length - 2]);
            Assert.StartsWith("{\"t\":\"go\"", messages[messages.Length - 1]);
            Assert.EndsWith("\"table\":\"" + table + "\",\"row\":" + (column == "" ? 0 : row) + ",\"column\":\"" + column + "\",\"edit\":" + edit + "}", messages[messages.Length - 1]);
        }

        [Fact]
        public void Removing_and_returning_a_fitting_choose_the_duct_even_from_another_page()
        {
            var project = Ducts("fittings");
            string page = At(project, "fittings");
            Run();
            Type(1, page, -1, "Kind", "Tee", "fittings");
            Choose(project, "D-02");
            frame.Open(project.Key, "ducts");
            Run();
            Step(At(project));
            CheckStep(page, 2, "fittings", "");
            Assert.Equal("D-01", ((TablesBody)frame.PageBody).Choice.Chosen);
            Choose(project, "D-02");
            Run();
            Step(page, 3, "redo");
            Assert.Equal("D-01", ((TablesBody)frame.PageBody).Choice.Chosen);
            Assert.EndsWith("\"row\":" + view.SessionOf("fittings").Rows.Last() + ",\"column\":\"Kind\",\"edit\":3}", Sent().Last());
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void A_table_this_window_never_showed_opens_for_undo(bool reopened)
        {
            // The undo list is the project's: a window before this one, or a fix, can have made the change.
            SampleProject project = Ducts(reopened ? "fittings" : null);
            Run();
            if (reopened)
            {
                Type(1, At(project, "fittings"), 1, "Kind", "Tee", "fittings");
                view.Dispose();
                frame.Dispose();
                sent.Clear();
                using var nextFrame = new WindowFrame(sent.Add, later.Enqueue, regions);
                using var next = new TablesView(nextFrame, sent.Add, later.Enqueue, English);
                nextFrame.Add(new FrameProject(project, (IProductPages)ends[0], Array.Empty<string>()));
                nextFrame.Open(project.Key, "ducts");
                Run();
                next.Receive(PageMessage.Read(new JsonText().Add("t", "undo").Add("v", 1).Add("page", At(project)).Add("edit", 2).ToString()));
            }
            else
            {
                RowSnapshot row = project.Edits.Current.Tables["fittings"].Rows[0];
                project.Edits.Submit(new EditBatch("Fix").Set("fittings", new RowRef(row.Key, row.SheetRow), "Kind", CellValue.FromText("Tee")));
                Run();
                Step(At(project));
            }
            CheckStep(At(project, "fittings"), 2, "fittings", "Kind");
        }

        [Fact]
        public void An_undo_takes_the_sign_of_a_refused_paste_away()
        {
            SampleProject project = Ducts();
            string page = At(project);
            Run();
            Type(1, page, 1, "Length", "5");
            clipboard.Text = "x";
            Block(page, edit: 2);
            Assert.Contains("\"state\":\"refused\"", Sent().Last());

            Step(page, 3);
            string rows = Sent().Last(text => text.StartsWith("{\"t\":\"rows\""));
            Assert.Contains("\"at\":2,\"text\":\"4200\"", rows);
            Assert.DoesNotContain("refused", rows);
            view.Ready();
            frame.Ready();
            Assert.DoesNotContain(Run(), text => text.Contains("refused"));
        }

        [Theory]
        [InlineData("undo")]
        [InlineData("redo")]
        public void A_step_that_changes_no_cell_still_tells_the_page_the_sign_is_gone(string name)
        {
            string page = At(Ducts());
            Run();
            clipboard.Text = "x";
            Block(page);
            Assert.Contains("\"state\":\"refused\"", Assert.Single(Sent()));
            Step(page, name: name);
            Assert.Collection(Sent(),
                rows =>
                {
                    Assert.StartsWith("{\"t\":\"rows\"", rows);
                    Assert.Contains("\"at\":2,\"text\":\"4200\"", rows);
                    Assert.DoesNotContain("refused", rows);
                },
                answer => Assert.Equal(Answer(page, 2), answer));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_listener_can_close_the_project_or_the_window_inside_an_undo(bool window)
        {
            Gate gate = Open(new Gate());
            string page = At(gate);
            Type(1, page, 1, "Length", "5");
            clipboard.Text = "x";
            Block(page, edit: 2);
            Run();
            hears = _ =>
            {
                if (window) view.Dispose();
                else view.Remove(gate.Key);
            };
            Step(page, 3);
            // Only the sign's going was told, and what is closed takes nothing back.
            Assert.StartsWith("{\"t\":\"rows\"", Assert.Single(Run()));
            Assert.Equal(CellValue.FromNumber(5), Length(gate, "D-01"));
        }

        [Fact]
        public void The_cursor_goes_nowhere_when_the_answer_closed_the_project()
        {
            Gate gate = Open(new Gate());
            string page = At(gate);
            Type(1, page, 1, "Length", "5");
            Run();
            hears = text =>
            {
                if (text.StartsWith("{\"t\":\"answer\"")) view.Remove(gate.Key);
            };
            Step(page);
            Assert.Collection(Run(), rows => Assert.StartsWith("{\"t\":\"rows\"", rows), answer => Assert.Equal(Answer(page, 2), answer));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void An_undo_waits_for_what_its_own_project_has_yet_to_send(bool other)
        {
            Gate gate = Open(new Gate());
            gate.Store.Inner.FailNext(WriteOutcome.Busy);
            Type(1, At(gate), -1, "Mark", "D-09");
            Type(2, At(gate), -1, "Length", "42");
            SampleProject second = null;
            if (other)
            {
                second = Ducts("ducts");
                Run();
                Type(3, At(second), 1, "Length", "5");
            }
            gate.Edits.RetryPending();
            Sent();

            // The row is written, and its length goes on a later turn: an undo now would take the row away from under it.
            Step(other ? At(second) : At(gate), 4);
            string[] messages = Sent();
            if (other) Assert.Equal(CellValue.FromNumber(4200), Length(second, "D-01"));
            else Assert.Contains("\"state\":\"refused\",\"says\":\"An edit is still waiting for Excel", Assert.Single(messages));
            Run();
            Assert.Equal(CellValue.FromNumber(42), Length(gate, "D-09"));
        }

        [Fact]
        public void Undo_in_one_project_leaves_the_other_alone()
        {
            var one = Ducts();
            Run();
            Type(1, At(one), 1, "Length", "5");
            var two = Ducts("ducts");
            Run();
            Type(2, At(two), 1, "Length", "6");
            frame.Open(two.Key, "fittings");
            Run();
            Step(At(two, "fittings"), 3);
            CheckStep(At(two), 3, "ducts", "Length");
            Assert.Equal(CellValue.FromNumber(5), Length(one, "D-01"));
            Assert.Equal(CellValue.FromNumber(4200), Length(two, "D-01"));
            Step(At(two), 4, "redo");
            CheckStep(At(two), 4, "ducts", "Length");
        }

        [Fact]
        public void Undo_of_an_insert_only_removes_the_row()
        {
            var gate = Open(new Gate());
            Type(1, At(gate), -1, "Mark", "D-03");
            Run();
            Step(At(gate));
            Assert.Collection(Sent(), m => Assert.Contains("\"order\":[1,2]", m), m => Assert.Equal(Answer(At(gate), 2), m),
                m => Assert.EndsWith("\"table\":\"ducts\",\"row\":0,\"column\":\"\",\"edit\":2}", m));
        }

        [Fact]
        public void Undo_of_a_setting_finds_the_only_row()
        {
            var gate = Open(new Gate());
            gate.ChangeTo(new TablePart(DuctX.Settings));
            Run();
            Type(1, At(gate), 1, "Project name", "Test", "settings");
            Run();
            Step(At(gate));
            Assert.EndsWith("\"table\":\"settings\",\"row\":1,\"column\":\"Project name\",\"edit\":2}", Sent().Last());
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_restored_row_explains_lost_formulas_before_its_place(bool away)
        {
            var gate = Open(new Gate());
            gate.ChangeTo(new TablePart(DuctX.Fittings).WithWords(new TablePartWords("Add", "New", "Empty")));
            Run();
            gate.Formulas = true;
            gate.Edits.Reload();
            gate.Formulas = false;
            Rows(At(gate), "1", "fittings");
            if (away) gate.Change("ducts");
            Run();
            Step(At(gate), 3);
            string[] messages = Sent();
            const string notice = "The deleted rows are back with their values, but without their formulas.";
            if (away) Assert.Contains(notice + " The change was in Fittings, which this page does not show.", Assert.Single(messages));
            else
            {
                Assert.Contains(notice, messages[1]);
                Assert.EndsWith("\"table\":\"fittings\",\"row\":2,\"column\":\"Duct\",\"edit\":3}", messages[2]);
            }
        }

        [Fact]
        public void A_removed_row_of_another_choice_is_chosen_on_the_same_page()
        {
            var project = Ducts("fittings");
            string page = At(project, "fittings");
            Run();
            Type(1, page, -1, "Kind", "Tee", "fittings");
            Choose(project, "D-02");
            Run();
            Step(page);
            CheckStep(page, 2, "fittings", "");
            Assert.Equal("D-01", ((TablesBody)frame.PageBody).Choice.Chosen);
        }

        [Fact]
        public void A_fitting_typed_before_the_undo_is_seen_belongs_to_the_duct_it_was_typed_for()
        {
            var project = Ducts("fittings");
            string page = At(project, "fittings");
            Run();
            Type(1, page, 1, "Kind", "Tee", "fittings");
            Choose(project, "D-02");
            Run();
            Step(page);
            Assert.Contains(Sent(), text => text.StartsWith("{\"t\":\"table\"") && text.Contains("\"lowest\":-2000,"));
            // The page had heard of the choice of D-02 as it gave out the first id, and of the undo as it gave out the second.
            Type(3, page, -1001, "Kind", "Damper", "fittings");
            Assert.Equal(CellValue.FromText("D-02"), project.Edits.Current.Tables["fittings"].Rows.Last()["Duct"]);
            Type(4, page, -2001, "Kind", "Damper", "fittings");
            Assert.Equal(CellValue.FromText("D-01"), project.Edits.Current.Tables["fittings"].Rows.Last()["Duct"]);
        }

        // The page shows D-01 and has heard of no choice yet, whether the window has shown them to it or not: its new row's id says so. The
        // user's own choice counts where no undo came after it.
        [Theory]
        [InlineData("typed", "", false)]
        [InlineData("typed", "", true)]
        [InlineData("paste", "", false)]
        [InlineData("paste", "", true)]
        [InlineData("add", "", false)]
        [InlineData("add", "", true)]
        [InlineData("draft", "", false)]
        [InlineData("draft", "", true)]
        [InlineData("typed", "undo", false)]
        [InlineData("typed", "undo", true)]
        [InlineData("typed", "redo", false)]
        [InlineData("typed", "redo", true)]
        [InlineData("paste", "undo", false)]
        [InlineData("paste", "undo", true)]
        [InlineData("add", "undo", false)]
        [InlineData("typed", "page", false)]
        public void A_new_row_goes_to_the_duct_that_the_page_shows_or_the_user_chose_last(string how, string step, bool shown)
        {
            var project = Ducts("fittings");
            string page = At(project, "fittings");
            Run();
            Type(1, page, 1, "Kind", "Tee", "fittings");
            if (step == "redo") Step(page, 2);
            Choose(project, "D-02");
            if (step == "page") frame.Open(project.Key, "ducts");
            if (shown) Run();
            if (step != "") Assert.Equal(FrameAnswer.Done, Step(page, 3, step == "redo" ? step : "undo"));
            if (step != "") Assert.Equal("D-01", ((TablesBody)frame.PageBody).Choice.Chosen);

            int before = project.Edits.Current.Tables["fittings"].Rows.Count;
            if (how == "draft")
                Say(Named("draft", page, "fittings", -1, "Kind").Add("text", "Da").Add("open", true));
            if (how == "add") Say(new JsonText().Add("t", "add").Add("v", 1).Add("page", page).Add("table", "fittings").Add("edit", 4).Add("row", -1));
            if (how == "draft" || how == "add") Run();
            if (how == "paste")
            {
                clipboard.Text = "Bend\nTee";
                Say(new JsonText().Add("t", "paste").Add("v", 1).Add("page", page).Add("table", "fittings").Add("edit", 5).Add("rows", "-1").Add("columns", "4:Kind"));
            }
            else Type(5, page, -1, "Kind", "Damper", "fittings");
            string duct = step == "" ? "D-02" : "D-01";
            var made = project.Edits.Current.Tables["fittings"].Rows.Skip(before).Select(r => r["Duct"]).ToArray();
            Assert.Equal(Enumerable.Repeat(CellValue.FromText(duct), how == "paste" ? 2 : 1), made);
        }

        [Theory]
        [InlineData("typed", "Damper", "Damper")]
        [InlineData("paste", "Tee", "Damper")]
        [InlineData("fill", "Bend", "Bend")]
        [InlineData("paste down", "Bend", "Tee")]
        public void A_block_or_value_in_rows_that_stand_goes_into_them_right_after_another_choice(string how, string first, string second)
        {
            var project = Ducts("fittings");
            string page = At(project, "fittings");
            Run();
            clipboard.Text = how == "paste down" ? "Tee\nDamper" : "Tee";
            Choose(project, "D-02");
            if (how == "typed") Type(1, page, 1, "Kind", "Damper", "fittings");
            else Say(new JsonText().Add("t", how.Split(' ')[0]).Add("v", 1).Add("page", page).Add("table", "fittings").Add("edit", 1)
                .Add("rows", how == "fill" ? "1,2" : how == "paste down" ? "2" : "1").Add("columns", "4:Kind"));
            Assert.DoesNotContain(Run(), text => text.Contains("refused"));
            var rows = project.Edits.Current.Tables["fittings"].Rows;
            Assert.Equal(new[] { first, second, "Damper" }.Take(how == "paste down" ? 3 : 2), rows.Select(row => row["Kind"].Text));
            Assert.All(rows, row => Assert.Equal("D-01", row["Duct"].Text));
            Assert.Equal("D-02", ((TablesBody)frame.PageBody).Choice.Chosen);
        }

        [Theory]
        [InlineData("undo", false)]
        [InlineData("undo", true)]
        [InlineData("redo", false)]
        [InlineData("redo", true)]
        public void A_step_from_the_project_being_left_waits_for_another_press(string key, bool shown)
        {
            var one = Ducts();
            Run();
            Type(1, At(one), 1, "Length", "5");
            if (key == "redo") Step(At(one), 2);
            var two = Ducts("ducts");
            if (shown) Run();
            Assert.Equal(FrameAnswer.Dropped, Step(At(one), 3, key, one.Key));
            Run();
            Assert.Equal(CellValue.FromNumber(key == "undo" ? 5 : 4200), Length(one, "D-01"));
            Assert.Equal(CellValue.FromNumber(4200), Length(two, "D-01"));
            frame.Open(one.Key, "ducts");
            Run();
            Assert.Equal(FrameAnswer.Done, Step(At(one), 4, key));
            Assert.Equal(CellValue.FromNumber(key == "undo" ? 4200 : 5), Length(one, "D-01"));
        }

        [Theory]
        [InlineData("rename", false)]
        [InlineData("rename", true)]
        [InlineData("deleted", false)]
        [InlineData("deleted", true)]
        [InlineData("hidden rename", false)]
        [InlineData("hidden rename", true)]
        [InlineData("switch", false)]
        [InlineData("switch", true)]
        [InlineData("saved", false)]
        [InlineData("saved", true)]
        public void A_fitting_keeps_its_duct_when_the_choice_changes(string how, bool shown)
        {
            var project = Ducts("fittings");
            string page = At(project, "fittings");
            Run();
            int row = how == "saved" ? 1 : -1;
            Say(Named("draft", page, "fittings", row, "Kind").Add("text", "Te").Add("open", true));
            if (how == "hidden rename") Choose(project, "D-02");
            if (how.EndsWith("rename") || how == "deleted")
            {
                var duct = project.Edits.Current.Tables["ducts"].Rows[0];
                var at = new RowRef(duct.Key, duct.SheetRow);
                project.Edits.Submit(how == "deleted" ? new EditBatch("Delete").DeleteRow("ducts", at)
                    : new EditBatch("Rename").Set("ducts", at, "Mark", CellValue.FromText("D-1")));
            }
            else Choose(project, "D-02");
            if (shown) Run();
            Type(1, page, row, "Kind", "Tee", "fittings");
            var messages = Run();
            if (how == "deleted")
            {
                Assert.DoesNotContain(project.Edits.Current.Tables["fittings"].Rows, r => r["Kind"].Text == "Tee");
                Assert.Contains(messages, m => m.Contains("This row was deleted, so the value was not saved."));
                return;
            }
            var fitting = Assert.Single(project.Edits.Current.Tables["fittings"].Rows, r => r["Kind"].Text == "Tee");
            Assert.Equal(how.EndsWith("rename") ? "D-1" : "D-01", fitting["Duct"].Text);
            if (row == 1) Assert.Equal(1, fitting["No."].Number);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Losing_all_ducts_explains_the_refusal_even_without_a_fittings_table(bool shown)
        {
            var project = Ducts("fittings");
            string page = At(project, "fittings");
            Run();
            Say(Named("draft", page, "fittings", -1, "Kind").Add("text", "Te").Add("open", true));
            var delete = new EditBatch("Delete");
            foreach (var duct in project.Edits.Current.Tables["ducts"].Rows)
                delete.DeleteRow("ducts", new RowRef(duct.Key, duct.SheetRow));
            project.Edits.Submit(delete);
            if (shown) Run();
            Type(1, page, -1, "Kind", "Tee", "fittings");
            Assert.Contains(Run(), m => m.Contains("This row was deleted, so the value was not saved."));
            Assert.DoesNotContain(project.Edits.Current.Tables["fittings"].Rows, r => r["Kind"].Text == "Tee");
        }

        [Fact]
        public void A_new_row_follows_the_new_name_of_its_duct()
        {
            var project = Ducts("fittings");
            string page = At(project, "fittings");
            Run();
            Type(7, page, 1, "Kind", "Tee", "fittings");
            var duct = project.Edits.Current.Tables["ducts"].Rows[0];
            project.Edits.Submit(new EditBatch("Rename").Set("ducts", new RowRef(duct.Key, duct.SheetRow), "Mark", CellValue.FromText("D-1")));
            Run();
            Assert.Equal("D-1", ((TablesBody)frame.PageBody).Choice.Chosen);
            Type(8, page, -1, "Kind", "Damper", "fittings");
            Assert.Equal(CellValue.FromText("D-1"), project.Edits.Current.Tables["fittings"].Rows.Last()["Duct"]);
            // Three undos: that fitting goes, the duct has its old name again on its own page, and the first fitting brings this one back.
            Step(page, 9);
            Step(page, 10);
            Assert.Equal("ducts", frame.PageId);
            Step(page, 11);
            Assert.Equal("D-01", ((TablesBody)frame.PageBody).Choice.Chosen);
            // Whatever ids the page has given out: a new name passes none.
            Type(12, page, -1001, "Kind", "Damper", "fittings");
            Assert.Equal(CellValue.FromText("D-01"), project.Edits.Current.Tables["fittings"].Rows.Last()["Duct"]);
        }

        // Both keys are sent while the page shows Fittings, whoever has left it and whether the window has shown the next page or not.
        [Theory]
        [InlineData("undo", false)]
        [InlineData("undo", true)]
        [InlineData("redo", false)]
        [InlineData("redo", true)]
        public void Two_quick_steps_are_both_taken_where_the_user_has_opened_another_page(string second, bool shown)
        {
            var project = Ducts();
            Run();
            Type(1, At(project), 2, "Length", "6");
            Type(2, At(project), 2, "Length", "7");
            frame.Open(project.Key, "fittings");
            Run();
            string page = At(project, "fittings");
            Select(page, "fittings");
            frame.Open(project.Key, "ducts");
            if (shown) Run();
            Assert.Equal(FrameAnswer.Done, Step(page, 3));
            Assert.Equal(FrameAnswer.Done, Step(page, 4, second));
            CheckStep(At(project), 4, "ducts", "Length", 2);
            Assert.Equal(CellValue.FromNumber(second == "undo" ? 3100 : 7), Length(project, "D-02"));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_page_that_the_user_opens_between_two_steps_loses_nothing(bool shown)
        {
            var project = Ducts();
            Run();
            Type(1, At(project), 2, "Length", "6");
            Type(2, At(project), 2, "Length", "7");
            frame.Open(project.Key, "fittings");
            Run();
            string page = At(project, "fittings");
            Select(page, "fittings");
            Step(page, 3);
            Assert.Equal("ducts", frame.PageId);
            frame.Open(project.Key, "start");
            if (shown) Run();
            Assert.Equal(FrameAnswer.Done, Step(page, 4));
            Assert.Equal(CellValue.FromNumber(3100), Length(project, "D-02"));
            Assert.Equal("ducts", frame.PageId);
            // Nor does a value that was typed there meanwhile.
            Assert.Equal(FrameAnswer.Done, Type(5, page, 1, "Kind", "Tee", "fittings"));
            Assert.Equal(CellValue.FromText("Tee"), project.Edits.Current.Tables["fittings"].Rows[0]["Kind"]);
        }

        // The page sends the second key before it hears that the first one opened another page.
        [Theory]
        [InlineData("undo", 3100)]
        [InlineData("redo", 7)]
        public void A_step_that_names_the_page_just_left_by_a_step_is_taken(string second, double length)
        {
            var project = Ducts();
            Run();
            Type(1, At(project), 1, "Length", "5");
            Type(2, At(project), 2, "Length", "6");
            Type(3, At(project), 2, "Length", "7");
            frame.Open(project.Key, "fittings");
            Run();
            string page = At(project, "fittings");
            Assert.Equal(FrameAnswer.Done, Step(page, 4));
            Assert.Equal(CellValue.FromNumber(6), Length(project, "D-02"));
            Assert.Equal(FrameAnswer.Done, Step(page, 5, second));
            CheckStep(At(project), 5, "ducts", "Length", 2);
            Assert.Equal(CellValue.FromNumber(length), Length(project, "D-02"));

            // It names the open page now, so it names the one before no more.
            Select(At(project), "ducts");
            Assert.Equal(FrameAnswer.Dropped, Step(page, 6));
        }

        [Fact]
        public void A_value_typed_on_a_page_that_two_steps_have_left_is_written()
        {
            var project = Ducts();
            Run();
            Type(1, At(project), 1, "Length", "5");
            var row = project.Edits.Current.Tables["settings"].Rows.Single();
            project.Edits.Submit(new EditBatch("Name").Set("settings", new RowRef(row.Key, row.SheetRow), "Project name", CellValue.FromText("Test")));
            frame.Open(project.Key, "fittings");
            Run();
            string page = At(project, "fittings");
            Step(page, 2);
            Assert.Equal("settings", frame.PageId);
            Step(page, 3);
            Assert.Equal("ducts", frame.PageId);
            Assert.Equal(FrameAnswer.Done, Type(4, page, 1, "Kind", "Tee", "fittings"));
            Assert.Equal(CellValue.FromText("Tee"), project.Edits.Current.Tables["fittings"].Rows[0]["Kind"]);
        }

        [Fact]
        public void An_undo_of_one_project_leaves_the_one_that_was_just_opened()
        {
            var one = Ducts();
            Run();
            Type(1, At(one), 1, "Length", "5");
            frame.Open(one.Key, "fittings");
            Run();
            // Opened, and the frame has yet to say so.
            var two = Ducts("ducts");
            Assert.Equal(FrameAnswer.Dropped, Step(At(one, "fittings")));
            Assert.Empty(Sent());
            Assert.Equal(CellValue.FromNumber(5), Length(one, "D-01"));
            Run();
            Assert.Equal(two.Key, frame.ProjectKey);
            Assert.Equal("ducts", frame.PageId);
            Assert.Equal(FrameAnswer.Dropped, Step(At(one, "fittings"), 3, "redo"));
            Assert.Equal(CellValue.FromNumber(5), Length(one, "D-01"));
        }

        [Fact]
        public void An_undo_from_a_page_with_no_table_leaves_a_project_that_was_just_opened_alone()
        {
            var one = Ducts("start");
            var two = Ducts("start");
            Run();
            var row = two.Edits.Current.Tables["ducts"].Rows[0];
            two.Edits.Submit(new EditBatch("Fix").Set("ducts", new RowRef(row.Key, row.SheetRow), "Length", CellValue.FromNumber(5)));
            Run();
            // The page still shows the first one, and shows no table of it.
            Assert.Equal(FrameAnswer.Dropped, Step("", 1, project: one.Key));
            Assert.Equal(CellValue.FromNumber(5), Length(two, "D-01"));
            Assert.Equal(FrameAnswer.Done, Step("", 2, project: two.Key));
            Assert.Equal(CellValue.FromNumber(4200), Length(two, "D-01"));
        }

        [Fact]
        public void A_page_loaded_again_hears_the_highest_number_also_where_it_shows_no_table()
        {
            var project = Ducts();
            Run();
            Type(7, At(project), 1, "Length", "5");
            frame.Open(project.Key, "start");
            Run();
            view.Ready();
            frame.Ready();
            Assert.Contains(Answer("", 7), Run());
            Assert.Equal(FrameAnswer.Done, Step("", 8));
            CheckStep(At(project), 8, "ducts", "Length");
        }

        // Excel was busy: the choice, or the other page, was taken and has yet to be shown as the undo comes.
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void An_undo_right_after_a_choice_shows_its_row(bool move)
        {
            var project = Ducts("fittings");
            string page = At(project, "fittings");
            Run();
            Type(1, page, 1, "Kind", "Tee", "fittings");
            if (move) frame.Open(project.Key, "ducts");
            else Choose(project, "D-02");
            Assert.Equal(FrameAnswer.Done, Step(page));
            string[] messages = Run();
            Assert.Equal("fittings", frame.PageId);
            Assert.Equal("D-01", ((TablesBody)frame.PageBody).Choice.Chosen);
            // Nothing of the choice comes after the place.
            Assert.DoesNotContain(messages.SkipWhile(m => !m.StartsWith("{\"t\":\"go\"")), m => m.StartsWith("{\"t\":\"table\""));
            Assert.Contains(messages, m => m.StartsWith("{\"t\":\"go\"") && m.EndsWith("\"row\":1,\"column\":\"Kind\",\"edit\":2}"));
        }

        [Fact]
        public void An_undo_says_where_its_row_goes_only_with_a_later_read()
        {
            var gate = Open(new Gate());
            Type(1, At(gate), -1, "Mark", "D-03");
            Run();
            gate.HideAfterWrite = true;
            Step(At(gate));
            string first = Assert.Single(Sent());
            Assert.StartsWith("{\"t\":\"answer\"", first);
            Assert.Contains("\"goes\":true", first);
            gate.Hidden = false;
            gate.Edits.Reload();
            string[] read = Run();
            Assert.Contains("\"order\":[1,2]", read[0]);
            Assert.Equal(Answer(At(gate), 2), read[1]);
        }

        [Fact]
        public void A_project_closed_by_the_page_that_the_undo_opens_gets_no_answer()
        {
            var project = Ducts();
            Run();
            Type(1, At(project), 1, "Length", "5");
            frame.Open(project.Key, "fittings");
            Run();
            hears = text => { if (text.StartsWith("{\"t\":\"table\"")) view.Remove(project.Key); };
            Step(At(project, "fittings"));
            Assert.DoesNotContain(Sent(), text => text.StartsWith("{\"t\":\"answer\"") || text.StartsWith("{\"t\":\"go\""));
        }

        [Fact]
        public void A_project_closed_as_it_is_asked_for_a_place_gets_no_answer()
        {
            var gate = Open(new Gate());
            Type(1, At(gate), 1, "Length", "5");
            frame.Open(gate.Key, "start");
            Run();
            gate.FindPlace = (_, _) => { view.Remove(gate.Key); return null; };
            Step("");
            Assert.Empty(Sent());
        }

        [Fact]
        public void A_project_first_shown_on_a_page_with_no_table_can_undo()
        {
            var project = Ducts("settings");
            Run();
            var row = project.Edits.Current.Tables["ducts"].Rows[0];
            project.Edits.Submit(new EditBatch("Fix").Set("ducts", new RowRef(row.Key, row.SheetRow), "Length", CellValue.FromNumber(5)));
            Run();
            Assert.Equal(FrameAnswer.Done, Step(""));
            CheckStep(At(project), 2, "ducts", "Length");
        }

        [Fact]
        public void The_product_gets_the_row_that_changed()
        {
            var gate = Open(new Gate());
            RowSnapshot asked = null;
            gate.FindPlace = (id, row) => { asked = row; return null; };
            var row = gate.Edits.Current.Tables["settings"].Rows.Single();
            gate.Edits.Submit(new EditBatch("Name").Set("settings", new RowRef(row.Key, row.SheetRow), "Project name", CellValue.FromText("Test")));
            Run();
            Step(At(gate));
            Assert.Same(gate.Edits.Current.Tables["settings"].Rows.Single(), asked);
        }

        [Fact]
        public void A_late_read_never_asks_for_another_page()
        {
            var gate = Open(new Gate());
            Type(1, At(gate), 1, "Length", "5");
            Run();
            gate.HideAfterWrite = true;
            Step(At(gate));
            frame.Open(gate.Key, "start");
            Run();
            gate.FindPlace = (_, _) => throw new InvalidOperationException();
            gate.Hidden = false;
            gate.Edits.Reload();
            Assert.Contains(Run(), m => m.Contains("The change was in Ducts"));
            Assert.Equal("start", frame.PageId);
        }

        [Fact]
        public void An_undo_from_another_page_opens_the_record_and_goes_to_its_cell()
        {
            var project = Ducts();
            Run();
            var row = project.Edits.Current.Tables["settings"].Rows.Single();
            project.Edits.Submit(new EditBatch("Name").Set("settings", new RowRef(row.Key, row.SheetRow), "Project name", CellValue.FromText("Test")));
            Run();
            Step(At(project));
            Assert.Equal("settings", frame.PageId);
            string[] undone = Sent();
            Assert.Contains(undone, m => m.StartsWith(@"{""t"":""go""", StringComparison.Ordinal)
                && m.Contains(@"""page"":""" + At(project, "settings") + @"""") && m.Contains(@"""row"":1") && m.Contains(@"""column"":""Project name"""));
            Step(At(project, "settings"), 3, "redo");
            string[] redone = Sent();
            Assert.Contains(redone, m => m.StartsWith(@"{""t"":""go""", StringComparison.Ordinal) && m.Contains(@"""column"":""Project name"""));
            Assert.DoesNotContain(redone, m => m.Contains("The change was in"));
        }

        [Fact]
        public void The_formula_notice_follows_the_page_that_restores_the_row()
        {
            var gate = Open(new Gate());
            gate.ChangeTo(new TablePart(DuctX.Fittings).WithWords(new TablePartWords("Add", "New", "Empty")));
            Run();
            gate.Formulas = true;
            gate.Edits.Reload();
            gate.Formulas = false;
            Rows(At(gate), "1", "fittings");
            frame.Open(gate.Key, "start");
            Run();
            gate.FindPlace = (id, row) => PagePlace.Of("ducts");
            Step("", 3);
            var messages = Sent();
            Assert.Equal("ducts", frame.PageId);
            Assert.Contains("without their formulas.", messages[messages.Length - 2]);
            Assert.Contains(At(gate), messages[messages.Length - 2]);
            Assert.StartsWith("{\"t\":\"go\"", messages.Last());
        }

        [Fact]
        public void A_late_read_sends_the_place_only_after_its_cells()
        {
            var gate = Open(new Gate());
            Type(1, At(gate), 1, "Length", "5");
            Run();
            gate.HideAfterWrite = true;
            Step(At(gate));
            Assert.EndsWith("\"says\":\"The change is saved. The table shows it once Excel is free.\"}", Assert.Single(Run()));
            gate.Hidden = false;
            gate.Edits.Reload();
            Assert.Collection(Run(), m => Assert.Contains("\"1001\"", m), m => Assert.Equal(Answer(At(gate), 2), m),
                m => Assert.StartsWith("{\"t\":\"go\"", m));
        }

        [Fact]
        public void A_late_read_says_nothing_to_the_page_of_another_project()
        {
            Gate gate = Open(new Gate());
            Type(1, At(gate), 1, "Length", "5");
            Run();
            gate.HideAfterWrite = true;
            Step(At(gate));
            Ducts("ducts");
            Run();
            gate.Hidden = false;
            gate.Edits.Reload();
            Assert.Empty(Run());
            Assert.Equal(CellValue.FromNumber(1001), Length(gate, "D-01"));
        }

        // ---- A project whose store can be busy ----

        private sealed class Gate : IProject, IProductPages, IContentHasher, ITableStore
        {
            public readonly GateStore Store;
            private readonly bool anew;
            private TablesBody body;
            private readonly WindowPage page;
            public readonly List<string> Chosen = new List<string>();
            public string[] Choices = { "One", "Two" };
            public Action Job = () => { };
            public bool CanRun = true;
            public string[] Shown = { "ducts", "sizes" };

            public Gate(int ducts = 2, bool anew = false, ConfirmRequest confirm = null)
            {
                this.anew = anew;
                Store = new GateStore(new InMemoryTableStore(this));
                CellValue T(string text) => CellValue.FromText(text);
                Store.Inner.Add("ducts", "DuctX_Ducts", 1, new[] { "Mark", "Size", "Length" },
                    Enumerable.Range(1, ducts).Select(i => new[] { T("D-0" + i), T("A"), CellValue.FromNumber(1000 + i) }).ToArray());
                Store.Inner.Add("sizes", "DuctX_Sizes", 1, new[] { "Size", "Width", "Height" }, new[] { new[] { T("A"), CellValue.FromNumber(600), CellValue.FromNumber(300) } });
                Store.Inner.Add("settings", "DuctX_Settings", 1, new[] { "Project name", "Air density" }, new[] { new[] { T("Example"), CellValue.Empty } });
                Store.Inner.Add("fittings", "DuctX_Fittings", 1, new[] { "Duct", "No.", "Kind" }, new[] { new[] { T("D-01"), CellValue.FromNumber(1), T("Bend") } });
                Edits = new EditService(new[] { DuctX.Sizes, DuctX.Ducts, DuctX.Settings, DuctX.Fittings }, this, this);
                Edits.Reload();
                page = new WindowPage("ducts", "Ducts", new[] { new PageAction("job", "Job", null, new ButtonAction(() => Job(), () => CanRun, confirm: confirm)) });
                Content = new WindowContent(new[] { new PageGroup("g", "G", PageGroupKind.Module, new[] { new PageElement("e", "E",
                    new[] { page, new WindowPage("start", "Start"), new WindowPage("more", "More") }) }) });
            }

            public bool Formulas, HideAfterWrite, Hidden;
            public ReadResult Read(TableSchema schema)
            {
                if (Hidden && schema == DuctX.Ducts) return ReadResult.Fail(WriteOutcome.Busy, "Busy");
                if (!Formulas || schema != DuctX.Fittings) return Store.Read(schema);
                object[,] Matrix() => (object[,])Array.CreateInstance(typeof(object), new[] { 1, 3 }, new[] { 1, 1 });
                var headers = Matrix();
                var body = Matrix();
                headers[1, 1] = "Duct"; headers[1, 2] = "No."; headers[1, 3] = "Kind";
                body[1, 1] = "D-01"; body[1, 2] = 1d; body[1, 3] = "Bend";
                return ReadResult.Of(TableReading.Read(schema, new RawTable("DuctX_Fittings", 1, 3, headers, 1, body, true), this));
            }
            public WriteResult Write(TableSchema schema, IReadOnlyList<CellWrite> writes)
            {
                Hidden = HideAfterWrite;
                return Store.Write(schema, writes);
            }
            public WriteResult InsertRows(TableSchema schema, int position, IReadOnlyList<IReadOnlyDictionary<string, CellValue>> rows) =>
                Store.InsertRows(schema, position, rows);
            public WriteResult DeleteRows(TableSchema schema, IReadOnlyList<RowRef> rows)
            {
                Hidden = HideAfterWrite;
                return Store.DeleteRows(schema, rows);
            }

            public string Key => "gate";
            public string Name => "Gate";
            public EditService Edits { get; }
            public IContentHasher Hasher => this;
            public IFindingsView Findings => null;
            public string ReadOnlyReason { get; set; }
            public void Check() { }
            public ProjectFileResults Results => throw new NotSupportedException();
            public ReadResult ReadResults(TableSchema schema) => throw new NotSupportedException();
            public ResultSheetsWrite WriteResults(ResultSheetSet results, string inputFingerprint) => throw new NotSupportedException();
            string IContentHasher.Sha256Hex(string text) => text.Length.ToString(CultureInfo.InvariantCulture);

            public WindowContent Content { get; }
            public event Action ContentChanged { add { } remove { } }
            public event Action StatusChanged;
            public event Action<PagePlace> Going { add { } remove { } }
            public event Action<string> BodyChanged;
            public readonly List<TypedRow> Typed = new();
            public Func<string, RowSnapshot, PagePlace> FindPlace = (id, row) => null;
            public PagePlace PlaceOf(string tableId, RowSnapshot row) => FindPlace(tableId, row);
            void IProductPages.Opened(string pageId) { }
            void IProductPages.Typing(TypedRow row) => Typed.Add(row);
            public void Dispose() { }

            public PageData Body(string id)
            {
                if (id != "ducts") return new StartBody("Nothing here");
                if (body == null || anew) body = new TablesBody(new RowChoice("Pick", Choices.Select(c => new ChoiceRowItem(c)), Choices[0], Chosen.Add), new[] { DuctX.Ducts, DuctX.Sizes }.Where(s => Shown.Contains(s.TableId)).Select(s => new TablePart(s).WithWords(new TablePartWords("Add", "New", "Empty"))).ToArray());
                return body;
            }

            public void ChangeTo(TablePart part)
            {
                body = new TablesBody(null, new[] { part });
                BodyChanged?.Invoke("ducts");
            }

            public void Become(PageState state)
            {
                page.State = state;
                StatusChanged?.Invoke();
            }

            public void Change(params string[] shown)
            {
                Shown = shown;
                body = null;
                BodyChanged?.Invoke("ducts");
            }
        }

        private Gate Open(Gate gate)
        {
            frame.Add(new FrameProject(gate, gate, Array.Empty<string>()));
            Assert.Equal(new[] { "frame", "table ducts", "table sizes" }, Kinds(Run()));
            return gate;
        }

        [Fact]
        public void Spreadsheet_target_follows_the_active_table_including_a_draft_and_clears_on_a_page_without_tables()
        {
            using var selection = new PageSelections(frame, view.SessionOf, sent.Add);
            Gate gate = Open(new Gate());
            Assert.Equal("DuctX_Ducts", selection.CurrentTableName);
            void Choose(string table, int row, string column) =>
                selection.Select(PageMessage.Read(Named("select", At(gate), table, row, column).Add("here", true).ToString()));
            Choose("sizes", 1, "Size");
            Assert.Equal("DuctX_Sizes", selection.CurrentTableName);
            Choose("ducts", -1, "Mark");
            Assert.Equal("DuctX_Ducts", selection.CurrentTableName);
            gate.Change("sizes");
            Run();
            Assert.Equal("DuctX_Sizes", selection.CurrentTableName);
            frame.Open(gate.Key, "start");
            Run();
            Assert.Null(selection.CurrentTableName);
        }

        [Fact]
        public void A_waiting_value_holds_only_its_own_row_until_written()
        {
            using var selection = new PageSelections(frame, view.SessionOf, sent.Add);
            Gate gate = Open(new Gate());
            void SelectRow(int row) => selection.Select(PageMessage.Read(Named("select", At(gate), "ducts", row, "Mark").Add("here", true).ToString()));
            SelectRow(1);
            gate.Store.WritesBeforeFail = 0;
            Type(1, At(gate), 1, "Length", "42");
            Assert.True(selection.RowBlocked);
            SelectRow(2);
            Assert.False(selection.RowBlocked);
            SelectRow(1);
            Assert.True(selection.RowBlocked);
            gate.Edits.RetryPending();
            Assert.False(selection.RowBlocked);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void An_edit_that_ends_after_a_restart_goes_in_a_whole_table_once(bool newPartsEachTime)
        {
            Gate gate = Open(new Gate(anew: newPartsEachTime));
            gate.Store.WritesBeforeFail = 0;
            Type(1, At(gate), 1, "Length", "42");
            Assert.Contains(@"""state"":""waiting""", Assert.Single(Sent()));

            view.Ready();
            frame.Ready();
            gate.Edits.RetryPending();
            string table = Assert.Single(Sent());
            Assert.StartsWith(@"{""t"":""table""", table);
            Assert.Contains(@"""last"":1,", table);
            Assert.Contains(@"""texts"":[""D-01"",""A"",""42""]", table);
            Assert.Equal(new[] { "frame", "table sizes" }, Kinds(Run()));
        }

        [Fact]
        public void A_page_is_kept_until_the_value_that_waits_is_written()
        {
            Gate gate = Open(new Gate());
            gate.Store.WritesBeforeFail = 0;
            Type(1, At(gate), 1, "Length", "42");
            frame.Open(gate.Key, "start");
            Run();
            frame.Open(gate.Key, "more");
            Run();
            Assert.Equal(1, view.Sessions);

            gate.Edits.RetryPending();
            Assert.Equal(CellValue.FromNumber(42), Length(gate, "D-01"));
            Assert.Equal(1, view.Sessions);
            Assert.Empty(Run());
            Assert.Equal(0, view.Sessions);
        }

        [Fact]
        public void A_page_is_kept_for_a_new_row_until_what_was_typed_in_it_later_is_written()
        {
            Gate gate = Open(new Gate());
            gate.Store.Inner.FailNext(WriteOutcome.Busy);
            Type(1, At(gate), -1, "Mark", "D-09");
            Type(2, At(gate), -1, "Length", "42");
            frame.Open(gate.Key, "start");
            Run();
            frame.Open(gate.Key, "more");
            Run();
            Assert.Equal(1, view.Sessions);

            // The length goes on a later turn, after the row it stands in.
            gate.Edits.RetryPending();
            Assert.True(Length(gate, "D-09").IsBlank);
            Run();
            Assert.Equal(CellValue.FromNumber(42), Length(gate, "D-09"));
            Assert.Equal(0, view.Sessions);
        }

        [Fact]
        public void A_value_typed_in_a_read_only_project_is_refused_with_the_projects_own_words()
        {
            Gate gate = Open(new Gate());
            gate.ReadOnlyReason = "Someone else has this file open.";
            gate.Edits.ReadOnly = true;
            Type(1, At(gate), 1, "Length", "42");
            Assert.Contains(sent, text => text.Contains("Someone else has this file open."));
            Assert.Equal(CellValue.FromNumber(1001), Length(gate, "D-01"));
        }

        [Fact]
        public void A_kept_page_keeps_what_is_refused_late()
        {
            Gate gate = Open(new Gate());
            gate.Store.WritesBeforeFail = 0;
            Type(1, At(gate), 1, "Length", "42");
            frame.Open(gate.Key, "start");
            Run();
            frame.Open(gate.Key, "more");
            Run();
            gate.Store.WritesBeforeFail = 0;
            gate.Store.FailWith = WriteOutcome.Failed;
            gate.Edits.RetryPending();
            Assert.Empty(Run());
            Assert.Equal(1, view.Sessions);

            frame.Open(gate.Key, "ducts");
            string[] back = Run();
            Assert.Equal(new[] { "frame", "table ducts", "table sizes" }, Kinds(back));
            Assert.Contains(@"""state"":""refused""", back[1]);
            Assert.Contains("\"42\"", back[1]);
        }

        [Fact]
        public void Another_set_of_tables_sends_each_whole_and_one_that_went_is_silent()
        {
            Gate gate = Open(new Gate());
            gate.Change("ducts");
            string only = Assert.Single(Run());
            Assert.Contains(@"""tables"":[""ducts""],""id"":""ducts""", only);
            // A value that was on its way to the other one is still written, and not told.
            Assert.Equal(FrameAnswer.Done, Type(1, At(gate), 1, "Width", "700", "sizes"));
            Assert.Empty(Run());
            gate.Change("ducts", "sizes");
            string[] both = Run();
            Assert.Equal(new[] { "table ducts", "table sizes" }, Kinds(both));
            Assert.Contains(@"""texts"":[""A"",""700"",""300""]", both[1]);
        }

        [Fact]
        public void A_choice_over_the_tables_is_the_open_page_s_as_it_is_now()
        {
            Gate gate = Open(new Gate());
            Assert.Equal(FrameAnswer.NotMine, Choose(gate, "Two", "ducts", "drawing"));
            Assert.Equal(FrameAnswer.Dropped, Choose(gate, "Two", "start"));
            SampleProject other = Ducts();
            Assert.Equal(FrameAnswer.Dropped, Choose(other, "Two", "ducts"));
            FrameAnswer during = FrameAnswer.NotMine;
            gate.Job = () => during = Choose(gate, "Two", "ducts");
            frame.Receive(PageMessage.Read(@"{""t"":""press"",""v"":1,""button"":1,""confirmed"":false}"));
            Assert.Equal(FrameAnswer.Dropped, during);
            Assert.Empty(gate.Chosen);

            Assert.Equal(FrameAnswer.Done, Choose(gate, "Two", "ducts"));
            gate.Choices = new[] { "One", "Three" };
            gate.Change("ducts", "sizes");
            Assert.Equal(FrameAnswer.Dropped, Choose(gate, "Two", "ducts"));
            Assert.Equal(FrameAnswer.Done, Choose(gate, "Three", "ducts"));
            Assert.Equal(new[] { "Two", "Three" }, gate.Chosen);
        }

        [Fact]
        public void A_page_that_shows_no_table_hears_nothing_and_gets_each_whole_again()
        {
            Gate gate = Open(new Gate());
            gate.Store.WritesBeforeFail = 0;
            Type(1, At(gate), 1, "Length", "42");
            Sent();
            gate.Become(PageState.Loading);
            Assert.Equal(new[] { "frame", "words" }, Kinds(Run()));
            Assert.Equal(2, view.Sessions);
            gate.Edits.RetryPending();
            Assert.Equal(FrameAnswer.Done, Type(2, At(gate), 1, "Width", "700", "sizes"));
            Assert.Empty(Sent());
            gate.Become(PageState.Content);
            string[] back = Run();
            Assert.Equal(new[] { "frame", "table ducts", "table sizes" }, Kinds(back));
            Assert.Contains(@"""texts"":[""D-01"",""A"",""42""]", back[1]);
            Assert.Contains(@"""last"":2,", back[2]);
        }

        [Fact]
        public void A_kept_page_goes_with_the_hidden_row_that_was_half_typed()
        {
            SampleProject project = Ducts("fittings");
            string fittings = At(project, "fittings");
            Run();
            Say(Named("draft", fittings, "fittings", 1, "Kind").Add("text", "Te").Add("open", true));
            Choose(project, "D-02");
            foreach (string page in new[] { "start", "losses" })
            {
                Run();
                frame.Open(project.Key, page);
            }
            Run();
            Assert.Equal(1, view.Sessions);
            RowSnapshot row = project.Edits.Current.Tables["fittings"].Rows.First();
            var delete = new EditBatch("Delete");
            delete.DeleteRow("fittings", new RowRef(row.Key, row.SheetRow));
            Assert.Equal(EditStatus.Written, project.Edits.Submit(delete).Status);
            Run();
            Assert.Equal(0, view.Sessions);
        }

        [Fact]
        public void A_value_that_comes_while_a_job_runs_is_written()
        {
            Gate gate = Open(new Gate());
            var taken = FrameAnswer.NotMine;
            gate.Job = () => taken = Type(1, At(gate), 1, "Length", "42");
            Assert.Equal(FrameAnswer.Done, frame.Receive(PageMessage.Read(@"{""t"":""press"",""v"":1,""button"":1,""confirmed"":false}")));
            Assert.Equal(FrameAnswer.Done, taken);
            Assert.Equal(new[] { "answer ducts" }, Kinds(Sent()));
            Assert.Equal(CellValue.FromNumber(42), Length(gate, "D-01"));
        }

        [Fact]
        public void A_project_that_can_no_longer_be_written_says_so_at_the_next_frame_and_once()
        {
            Gate gate = Open(new Gate());
            gate.ReadOnlyReason = "Someone else has this file open.";
            gate.Edits.ReadOnly = true;
            frame.Changed();
            string[] told = Run();
            Assert.Equal(new[] { "table ducts", "table sizes" }, Kinds(told));
            Assert.All(told, table => Assert.Contains(@"""readOnly"":""Someone else has this file open.""", table));
            frame.Changed();
            Assert.Empty(Run());
            gate.Edits.ReadOnly = false;
            frame.Changed();
            Assert.All(Run(), table => Assert.DoesNotContain("readOnly", table));
        }

        [Fact]
        public void Nothing_is_told_after_the_end()
        {
            Gate gate = Open(new Gate());
            gate.Store.WritesBeforeFail = 0;
            Type(1, At(gate), 1, "Length", "42");
            Sent();
            view.Dispose();
            Assert.Equal(0, view.Sessions);
            gate.Edits.RetryPending();
            Assert.Equal(CellValue.FromNumber(42), Length(gate, "D-01"));
            Assert.Empty(later);
            Assert.Empty(Sent());
            Assert.Equal(FrameAnswer.Dropped, Type(2, At(gate), 1, "Length", "43"));
        }
    }
}
