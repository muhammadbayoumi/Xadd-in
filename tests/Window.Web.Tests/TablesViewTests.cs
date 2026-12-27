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
        private readonly List<IDisposable> ends = new();
        private readonly WindowFrame frame;
        private readonly TablesView view;

        public TablesViewTests()
        {
            frame = new WindowFrame(sent.Add, later.Enqueue, regions);
            view = new TablesView(frame, sent.Add, later.Enqueue, English);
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

        private SampleProject Ducts(string page = null)
        {
            SampleProject project = DuctX.Sample(this);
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

        private const string Refused = @"""text"":""3,1"",""side"":""left"",""state"":""refused"",""reason"":""'Length' needs a number, not the text '3,1'."",""held"":""3100""}";
        private const string StillRefused = @"""more"":[{""at"":2,""side"":""left"",""state"":""refused"",""reason"":""'Length' needs a number, not the text '3,1'."",""held"":""3100""}]";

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
            frame.Open(project.Key, "settings");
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
            foreach (string name in new[] { "paste", "clear", "choose", "open" })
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

        // ---- A project whose store can be busy ----

        private sealed class Gate : IProject, IProductPages, IContentHasher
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
                Edits = new EditService(new[] { DuctX.Sizes, DuctX.Ducts }, Store, this);
                Edits.Reload();
                page = new WindowPage("ducts", "Ducts", new[] { new PageAction("job", "Job", null, new ButtonAction(() => Job(), () => CanRun, confirm: confirm)) });
                Content = new WindowContent(new[] { new PageGroup("g", "G", PageGroupKind.Module, new[] { new PageElement("e", "E",
                    new[] { page, new WindowPage("start", "Start"), new WindowPage("more", "More") }) }) });
            }

            public string Key => "gate";
            public string Name => "Gate";
            public EditService Edits { get; }
            public IContentHasher Hasher => this;
            public IFindingsView Findings => null;
            public string ReadOnlyReason { get; set; }
            public void Check() { }
            public ReadResult ReadResults(TableSchema schema) => throw new NotSupportedException();
            public ResultSheetsWrite WriteResults(ResultSheetSet results, string inputFingerprint) => throw new NotSupportedException();
            string IContentHasher.Sha256Hex(string text) => text.Length.ToString(CultureInfo.InvariantCulture);

            public WindowContent Content { get; }
            public event Action ContentChanged { add { } remove { } }
            public event Action StatusChanged;
            public event Action<PagePlace> Going { add { } remove { } }
            public event Action<string> BodyChanged;
            public readonly List<TypedRow> Typed = new();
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
            foreach (string page in new[] { "start", "settings" })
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
