using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.samples;
using mbi.window.core;
using mbi.window.pages;
using mbi.window.web;
using Platform.Tests.Editing;
using Xunit;
#if NET8_0_OR_GREATER
using System.Text.Json;
#endif

namespace Window.Web.Tests
{
    /// <summary>A table as one message, and its changes as a small one (#2125).</summary>
    public class TableMessagesTests
    {
        private static readonly NumberFormatInfo English = new NumberFormatInfo { NumberDecimalSeparator = ".", NumberGroupSeparator = "," };

        [Fact]
        public void Only_a_table_asking_for_the_value_key_sends_kinds()
        {
            var page = new Page(DuctX.DuctsPage);
            var original = page.Sessions[0].Part;
            var part = original.WithKinds().WithCaption("Table");
            Assert.False(original.Kinds);
            Assert.DoesNotContain("\"kinds\"", page.Tables[0].Whole());
            Assert.True(part.Kinds);
            using var session = new TableSession(page.Project.Edits, part, page.Numbers, English, page.Project.Findings);
            Assert.Contains("\"kinds\":true", new TableMessages("page", new[] { part.Schema.TableId }, session).Whole());
        }

        [Fact]
        public void Only_a_table_with_a_column_tab_names_it_in_the_head()
        {
            var page = new Page(DuctX.DuctsPage);
            var original = page.Sessions[0].Part;
            Assert.Null(original.About);
            Assert.DoesNotContain("\"about\"", page.Tables[0].Whole());
            foreach (var blank in new[] { null, "", "  " })
                Assert.Throws<ArgumentException>(() => original.WithAbout(blank));
            var part = original.WithAbout("guide").WithCaption("Table");
            Assert.Null(original.About);
            Assert.Equal("guide", part.About);
            using var session = new TableSession(page.Project.Edits, part, page.Numbers, English, page.Project.Findings);
            Assert.Contains("\"about\":\"guide\"", new TableMessages("page", new[] { part.Schema.TableId }, session).Whole());
        }

        private sealed class Clock : IValidationScheduler, IDisposable
        {
            private Action _due;
            public IDisposable After(TimeSpan delay, Action action) { _due = action; return this; }
            public Task<T> Background<T>(Func<Task<T>> work) => work();
            public void Dispose() => _due = null;
            public void Elapse() { Action due = _due; _due = null; due(); }
        }

        private sealed class Findings : IFindingsView
        {
            public FindingSet Current { get; private set; } = FindingSet.Empty;
            public event EventHandler<FindingsChanged> Changed;
            public void Say(params Finding[] findings)
            {
                Current = new FindingSet(findings, 0, null);
                Changed?.Invoke(this, null);
            }
        }

        /// <summary>One page of DuctX open in a window: a session for each of its tables, one count of edits, and what each table was told.</summary>
        private sealed class Page
        {
            public readonly EditNumbers Numbers = new EditNumbers();
            public readonly List<TableSession> Sessions = new List<TableSession>();
            public readonly List<TableMessages> Tables = new List<TableMessages>();
            public readonly List<List<TableAnswer>> Told = new List<List<TableAnswer>>();

            public readonly Clock Checks = new Clock();
            public readonly IProductPages Pages;
            public readonly SampleProject Project;

            public Page(string id, IFindingsView findings = null)
            {
                Project = DuctX.Sample(Checks);
                Pages = new DuctX().CreatePages(Project, Project.Open);
                PageData body = Pages.Body(id);
                TablePart[] parts = body is TablesBody tables ? tables.Tables.ToArray() : new[] { ((RecordBody)body).Table };
                foreach (TablePart part in parts)
                {
                    var session = new TableSession(Project.Edits, part, Numbers, English, findings ?? Project.Findings);
                    var told = new List<TableAnswer>();
                    session.Answered += (sender, answer) => told.Add(answer);
                    Sessions.Add(session);
                    Told.Add(told);
                    Tables.Add(new TableMessages(id, parts.Select(p => p.Schema.TableId), session));
                }
            }

            /// <summary>The cells of the last answer, as the page gets them.</summary>
            public string Cells(int table)
            {
                var message = new JsonText();
                Tables[table].Add(message, Told[table].Last());
                return message.ToString();
            }
        }

        private const string Ducts = @"{""t"":""table"",""v"":1,""page"":""ducts"",""tables"":[""ducts"",""sizes""],""id"":""ducts"",""last"":0,""lowest"":0," +
            @"""head"":{""caption"":""Ducts"",""add"":""Add duct"",""newRow"":""New duct"",""empty"":""No ducts yet."",""numbered"":false,""deletes"":true,""deleting"":""This row is already being deleted."",""keys"":[0],""copied"":[""Mark"",""Size"",""Length""],""columns"":[" +
            @"{""name"":""Mark"",""title"":""Mark"",""side"":""left"",""kind"":""typed""}," +
            @"{""name"":""Size"",""title"":""Size"",""side"":""left"",""kind"":""typed"",""list"":[""A"",""B""]}," +
            @"{""name"":""Length"",""title"":""Length (mm)"",""side"":""right"",""kind"":""typed""}," +
            @"{""name"":""Volume"",""title"":""Volume (m³)"",""side"":""right"",""kind"":""derived"",""says"":""The size's area by the length.""}]}," +
            @"""rows"":[{""id"":1,""texts"":[""D-01"",""A"",""4200"",""0.756""]},{""id"":2,""texts"":[""D-02"","""",""3100"",""""]}]}";

        private const string Refused = @"""side"":""left"",""state"":""refused"",""reason"":""'Length' needs a number, not the text '3,1'."",""held"":""3100""}";

        [Fact]
        public void A_page_gets_its_whole_table()
        {
            Assert.Equal(Ducts, new Page(DuctX.DuctsPage).Tables[0].Whole());
        }

        [Fact]
        public void A_typed_value_goes_as_its_cells_and_stands_in_the_next_whole_table()
        {
            var page = new Page(DuctX.DuctsPage);
            page.Tables[0].Whole();

            page.Sessions[0].Type(1, 1, "Length", "4200.5");
            Assert.Equal(@"{""cells"":[{""row"":1,""at"":2,""text"":""4201"",""open"":""4200.5""}]}", page.Cells(0));

            page.Sessions[0].Type(2, 2, "Length", "3,1");
            Assert.Equal(@"{""cells"":[{""row"":2,""at"":2,""text"":""3,1""," + Refused + "]}", page.Cells(0));

            string whole = page.Tables[0].Whole();
            Assert.Contains(@"""id"":""ducts"",""last"":2,", whole);
            Assert.EndsWith(@"""rows"":[{""id"":1,""texts"":[""D-01"",""A"",""4201"",""0.756""],""more"":[{""at"":2,""open"":""4200.5""}]}," +
                            @"{""id"":2,""texts"":[""D-02"","""",""3,1"",""""],""more"":[{""at"":2," + Refused + "]}]}", whole);
            // The page's other table counts on from the same number.
            Assert.Contains(@"""id"":""sizes"",""last"":2,", page.Tables[1].Whole());
        }

        [Fact]
        public void What_another_table_changed_goes_as_rows()
        {
            var page = new Page(DuctX.DuctsPage);
            page.Tables[0].Whole();

            page.Sessions[1].Type(1, 1, "Width", "700");

            Assert.Equal(@"{""t"":""rows"",""v"":1,""id"":""ducts"",""cells"":[{""row"":1,""at"":3,""text"":""0.882""}]}", page.Tables[0].Changed(Assert.Single(page.Told[0])));
        }

        [Fact]
        public void What_the_page_fills_and_what_a_list_offers_stand_in_the_columns_alone()
        {
            Assert.Equal(@"{""t"":""table"",""v"":1,""page"":""fittings"",""tables"":[""fittings""],""id"":""fittings"",""last"":0,""lowest"":0," +
                @"""head"":{""add"":""Add fitting"",""newRow"":""New fitting"",""empty"":""No fittings on this duct."",""numbered"":false,""deletes"":true,""deleting"":""This row is already being deleted."",""keys"":[0,1],""copied"":[""Duct"",""No."",""Kind""],""columns"":[" +
                @"{""name"":""Duct"",""title"":""Duct"",""side"":""left"",""kind"":""filled""}," +
                @"{""name"":""No."",""title"":""No."",""side"":""right"",""kind"":""filled""}," +
                @"{""name"":""Kind"",""title"":""Kind"",""side"":""left"",""kind"":""typed"",""list"":[""Bend"",""Damper"",""Tee""]}]}," +
                @"""rows"":[{""id"":1,""texts"":[""D-01"",""1"",""Bend""]},{""id"":2,""texts"":[""D-01"",""2"",""Damper""]}]}", new Page(DuctX.FittingsPage).Tables[0].Whole());
        }

        [Fact]
        public void Settings_opens_its_one_topic_with_the_usual_density_for_a_blank()
        {
            var page = new Page(DuctX.SettingsPage);
            var body = Assert.IsType<RecordBody>(page.Pages.Body(DuctX.SettingsPage));
            var topic = Assert.Single(body.Topics);
            Assert.Equal(topic.Id, body.Opening);
            Assert.Equal(new[] { "Project name", "Air density" }, topic.Settings.Select(setting => setting.Id));
            Assert.Equal(CellValue.FromNumber(1.2), topic.Settings[1].BlankOf(_ => CellValue.Empty).Value);
        }

        [Fact]
        public void A_table_that_takes_no_row_says_none_of_a_new_one()
        {
            string whole = new Page(DuctX.SettingsPage).Tables[0].Whole();

            Assert.Contains("\"deletes\":false", whole);
            Assert.Contains("\"deleteOff\":\"This table always has one row, so it can't be deleted.\"", whole);
            Assert.DoesNotContain("\"addOff\"", whole);
            Assert.Contains(@"{""name"":""Air density"",""title"":""Air density (kg/m³)"",""side"":""right"",""kind"":""typed"",""says"":""The usual density.""}", whole);
            Assert.EndsWith(@"""rows"":[{""id"":1,""texts"":[""Level 3 ducts"",""1.20""],""more"":[{""at"":1,""open"":"""",""kind"":""inherited""}]}]}", whole);
        }

        [Fact]
        public void Paste_without_a_clipboard_is_answered_without_cells()
        {
            var page = new Page(DuctX.DuctsPage);
            var messages = page.Tables[0];
            messages.Whole();
            Assert.True(messages.Take(PageMessage.Read("""{"t":"paste","v":1,"page":"ducts","table":"ducts","edit":1,"rows":"1","columns":"6:Length"}""")));
            Assert.EndsWith("\"edit\":1,\"cells\":[]}", Assert.Single(messages.Texts(Assert.Single(page.Told[0]))));
            Assert.Null(page.Project.Edits.UndoDescription);
        }

        private static PageMessage Delete(string rows) => PageMessage.Read(new JsonText().Add("t", "delete").Add("v", 1)
            .Add("page", "ducts").Add("table", "ducts").Add("edit", 2).Add("rows", rows).ToString());

        [Theory]
        [InlineData("")]
        [InlineData("1,x")]
        [InlineData("1.5")]
        [InlineData("1,,2")]
        [InlineData("1,0")]
        [InlineData("-8,2147483648")]
        public void A_bad_list_counts_nothing(string rows)
        {
            var page = new Page(DuctX.DuctsPage);
            Assert.Throws<PageMessageException>(() => page.Tables[0].Take(Delete(rows)));
            Assert.Equal((0, 0), (page.Numbers.Highest, page.Numbers.LowestRow));
            Assert.Null(page.Project.Edits.UndoDescription);
        }

        [Fact]
        public void A_page_row_is_written_then_deleted_with_another_in_one_step()
        {
            var page = new Page(DuctX.DuctsPage);
            var table = page.Tables[0];
            table.Whole();
            table.Take(Edit(1, -1, "D-03", "Mark"));
            string answer = Assert.Single(table.Texts(page.Told[0].Last()));
            Assert.StartsWith(Answer + "1,\"order\":[1,2,-1],", answer);
            Assert.Contains("\"row\":-1,\"at\":0,\"text\":\"D-03\"", answer);
            Assert.DoesNotContain("\"state\"", answer);
            Assert.True(table.Take(Delete("1,-1,1")));
            Assert.StartsWith(Answer + "2,\"order\":[2]", Assert.Single(table.Texts(page.Told[0].Last())));
            Assert.Equal("Delete rows", page.Project.Edits.UndoDescription);
            page.Project.Edits.Undo();
            Assert.Equal(3, page.Project.Edits.Current.Tables["ducts"].Rows.Count);
        }

        [Fact]
        public void A_draft_an_empty_text_and_a_refusal_keep_the_pages_number()
        {
            var page = new Page(DuctX.DuctsPage);
            var table = page.Tables[0];
            table.Take(PageMessage.Read(Draft.Replace("\"row\":1", "\"row\":-1")));
            Assert.Contains("\"lowest\":-1,\"draft\":{\"row\":-1", table.Whole());
            table.Take(Edit(1, -1, ""));
            Assert.Equal(Answer + "1,\"cells\":[]}", Assert.Single(table.Texts(page.Told[0].Last())));
            table.Take(Edit(2, -1, "x"));
            Assert.Contains("\"state\":\"refused\"", Assert.Single(table.Texts(page.Told[0].Last())));
            Assert.Contains("\"id\":-1,\"state\":\"new\",\"says\":\"New, not saved yet\"", table.Whole());
            table.Take(Edit(3, -1, "D-03", "Mark"));
            Assert.Contains("\"marks\":[{\"row\":-1}]", page.Cells(0));
        }

        [Fact]
        public void Add_copies_the_last_edit_and_go_skips_filled_columns()
        {
            var page = new Page(DuctX.DuctsPage);
            var session = page.Sessions[0];
            session.Take(session.Part.WithAddCopyingLast());
            var table = page.Tables[0];
            table.Whole();
            table.Take(Edit(1, -1, "B", "Size"));
            Assert.True(table.Take(PageMessage.Read("""{"t":"add","v":1,"page":"ducts","table":"ducts"}""")));
            Assert.Contains("\"row\":3,\"at\":1,\"text\":\"B\"", page.Cells(0));
            Assert.Contains("\"column\":\"Kind\"", new Page(DuctX.FittingsPage).Tables[0].Go(3));
            session.Take(session.Part.WithNewRow(null, "Mark", "Size", "Length"));
            Assert.Null(table.Go(3));
        }

        [Fact]
        public void Add_takes_over_the_row_that_the_page_made()
        {
            var page = new Page(DuctX.DuctsPage);
            var session = page.Sessions[0];
            session.Take(session.Part.WithAddCopyingLast());
            var table = page.Tables[0];
            table.Whole();
            var texts = Listen(table, session);
            PageMessage Add(int edit, int row) => PageMessage.Read("{\"t\":\"add\",\"v\":1,\"page\":\"ducts\",\"table\":\"ducts\",\"edit\":" + edit + ",\"row\":" + row + "}");
            Assert.True(table.Take(Add(1, -4), out int added));
            // The cursor is there already, so no go follows. The answer has the row's place and the last row's values.
            Assert.Equal(0, added);
            string answer = Assert.Single(texts);
            Assert.StartsWith("{\"t\":\"answer\"", answer);
            Assert.Contains("\"edit\":1", answer);
            Assert.Contains("\"order\":[1,2,-4]", answer);
            Assert.Equal(-4, session.LowestRow);
            table.Take(Edit(2, -4, "D-77", "Mark"));
            Assert.Equal(new[] { 1, 2, -4 }, session.Rows);
            Assert.Throws<PageMessageException>(() => table.Take(Add(2, -5)));
            Assert.Throws<PageMessageException>(() => table.Take(Add(3, 5)));
            // A row that is there, or was deleted, is not made again.
            texts.Clear();
            table.Take(Add(3, -4));
            Assert.Contains("\"state\":\"refused\"", Assert.Single(texts));
            Assert.Equal(new[] { 1, 2, -4 }, session.Rows);
            table.Take(Add(4, -5));
            table.Take(PageMessage.Read("{\"t\":\"delete\",\"v\":1,\"page\":\"ducts\",\"table\":\"ducts\",\"edit\":5,\"rows\":\"-5\"}"));
            table.Take(Add(6, -5));
            Assert.Equal(new[] { 1, 2, -4 }, session.Rows);
        }

        [Fact]
        public void The_row_of_Add_has_the_last_row_s_values_and_stays_when_its_first_text_is_erased()
        {
            var page = new Page(DuctX.DuctsPage);
            var session = page.Sessions[0];
            var table = page.Tables[0];
            table.Whole();
            var texts = Listen(table, session);
            PageMessage Add(int edit, int row) => PageMessage.Read("{\"t\":\"add\",\"v\":1,\"page\":\"ducts\",\"table\":\"ducts\",\"edit\":" + edit + ",\"row\":" + row + "}");
            table.Take(Add(1, -4));
            // Erased before the answer: the user is in the next cell of this row already.
            table.Take(Edit(2, -4, "", "Mark"));
            Assert.Equal(new[] { 1, 2, -4 }, session.Rows);
            table.Take(Edit(3, -4, "A", "Size"));
            Assert.Equal(new[] { 1, 2, -4 }, session.Rows);
            session.Take(session.Part.WithAddCopyingLast());
            texts.Clear();
            table.Take(Edit(4, -4, "4100", "Length"));
            table.Take(Add(5, -6));
            Assert.Contains("\"row\":-6,\"at\":2,\"text\":\"4100\"", texts.Last());
        }

        [Fact]
        public void A_refused_Add_makes_no_row_later()
        {
            var page = new Page(DuctX.DuctsPage);
            var session = page.Sessions[0];
            var table = page.Tables[0];
            table.Whole();
            var texts = Listen(table, session);
            page.Project.Edits.ReadOnly = true;
            table.Take(PageMessage.Read("{\"t\":\"add\",\"v\":1,\"page\":\"ducts\",\"table\":\"ducts\",\"edit\":1,\"row\":-4}"));
            // The whole table goes, since Add is off now, and it holds the edit's number and why.
            Assert.Contains("\"last\":1", texts.Last());
            Assert.Contains("\"addOff\":\"The project is read-only", texts.Last());
            page.Project.Edits.ReadOnly = false;
            table.Take(Edit(2, -4, "D-77", "Mark"));
            Assert.Equal(new CellState?[] { CellState.Refused, CellState.Refused }, page.Told[0].Where(a => a.Number.HasValue).Select(a => a.Became));
            Assert.Equal(new[] { 1, 2 }, session.Rows);
        }

        [Fact]
        public void A_name_refused_in_the_row_of_Add_stays_in_its_cell()
        {
            var page = new Page(DuctX.DuctsPage);
            var session = page.Sessions[0];
            var table = page.Tables[0];
            table.Whole();
            var texts = Listen(table, session);
            table.Take(PageMessage.Read("{\"t\":\"add\",\"v\":1,\"page\":\"ducts\",\"table\":\"ducts\",\"edit\":1,\"row\":-4}"));
            page.Project.Edits.ReadOnly = true;
            table.Take(Edit(2, -4, "D-77", "Mark"));
            Assert.Contains("\"row\":-4", page.Cells(0) + texts.Last());
            ShownCell cell = session.CellsOf(-4)[0];
            Assert.Equal(("D-77", CellState.Refused), (cell.Text, cell.State));
            Assert.StartsWith("The project is read-only", cell.Reason);
            // Writable again, Escape gives the empty cell back, and the row takes a name.
            page.Project.Edits.ReadOnly = false;
            session.TakeBack(3, -4, "Mark");
            Assert.Equal("", session.CellsOf(-4)[0].Text);
            table.Take(Edit(4, -4, "D-78", "Mark"));
            Assert.Equal("D-78", session.CellsOf(-4)[0].Text);
            // The name is written now. What comes after it is kept as well.
            page.Project.Edits.ReadOnly = true;
            table.Take(Edit(5, -4, "4100"));
            ShownCell length = session.CellsOf(-4).Single(c => c.Header == "Length");
            Assert.Equal(("4100", CellState.Refused), (length.Text, length.State));
            Assert.Equal(CellValue.Empty, page.Project.Edits.Current.Tables["ducts"].Rows.Last()["Length"]);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("D-01")]
        public void A_blank_or_repeated_key_needs_the_saved_sheet_row(string key)
        {
            var store = new InMemoryTableStore(new NoHash());
            var mark = key == null ? CellValue.Empty : CellValue.FromText(key);
            store.Add("ducts", "DuctX_Ducts", 1, new[] { "Mark", "Size", "Length" }, new[] {
                new[] { mark, CellValue.Empty, CellValue.FromNumber(10) },
                new[] { mark, CellValue.Empty, CellValue.FromNumber(20) } });
            var edits = new EditService(new[] { DuctX.Ducts }, store, new NoHash());
            edits.Reload();
            using var session = new TableSession(edits, new TablePart(DuctX.Ducts), new EditNumbers(), English);
            var table = new TableMessages("ducts", new[] { "ducts" }, session);
            table.Cursor = () => new PageSelection("ducts", key, 3, "Length");
            Assert.Contains("\"cursor\":{\"row\":2,\"column\":\"Length\"}", table.Whole());
            table.Cursor = () => new PageSelection("ducts", key, 4, "Length");
            Assert.DoesNotContain("\"cursor\"", table.Whole());
            // The same key and column in another table of the page: this table is not the one the cursor stands in.
            table.Cursor = () => new PageSelection("sizes", key, 3, "Size");
            Assert.DoesNotContain("\"cursor\"", table.Whole());
            table.Cursor = () => new PageSelection("ducts", key, 3, "Width");
            Assert.DoesNotContain("\"cursor\"", table.Whole());
        }

        [Fact]
        public void A_mark_and_a_pending_delete_share_one_entry()
        {
            var found = new Findings();
            var store = new GateStore(new InMemoryTableStore(new NoHash()));
            store.Inner.Add("ducts", "DuctX_Ducts", 1, new[] { "Mark", "Size", "Length" },
                new[] { new[] { CellValue.FromText("D-01"), CellValue.Empty, CellValue.FromNumber(42) } });
            var edits = new EditService(new[] { DuctX.Ducts }, store, new NoHash());
            edits.Reload();
            var session = new TableSession(edits, new TablePart(DuctX.Ducts), new EditNumbers(), English, found);
            var table = new TableMessages("ducts", new[] { "ducts" }, session);
            found.Say(Wrong("Short.", TableEntities.Row("ducts", "D-01")));
            table.Whole();
            var texts = Listen(table, session);
            store.Inner.FailNext(WriteOutcome.Busy);
            table.Take(Delete("1"));
            const string status = "\"mark\":\"error\",\"note\":\"Error: Short.\",\"state\":\"deleting\",\"says\":\"Being deleted\"";
            Assert.Contains("\"marks\":[{\"row\":1," + status + "}]", Assert.Single(texts));
            Assert.Contains("\"id\":1," + status, table.Whole());
        }

        private const string Answer = @"{""t"":""answer"",""v"":1,""id"":""ducts"",""edit"":";
        private const string Typed = """{"t":"typed","v":1,"edit":1,"page":"ducts","table":"ducts","row":1,"column":"Length","text":"4200.5","back":false}""";
        private const string Draft = """{"t":"draft","v":1,"page":"ducts","table":"ducts","row":1,"column":"Length","text":"42","open":true}""";

        private static PageMessage Edit(int number, int row, string text, string column = "Length", bool back = false) =>
            PageMessage.Read(new JsonText().Add("t", "typed").Add("v", 1).Add("edit", number).Add("page", "ducts").Add("table", "ducts")
                .Add("row", row).Add("column", column).Add("text", text).Add("back", back).ToString());

        private static List<string> Listen(TableMessages table, TableSession session)
        {
            var texts = new List<string>();
            session.Answered += (sender, answer) => texts.AddRange(table.Texts(answer));
            return texts;
        }

        [Fact]
        public void Typed_values_refusals_and_escape_answer_their_own_numbers()
        {
            var page = new Page(DuctX.DuctsPage);
            var table = page.Tables[0];
            table.Whole();
            var texts = Listen(table, page.Sessions[0]);
            Assert.True(table.Take(PageMessage.Read(Typed)));
            Assert.True(table.Take(Edit(2, 2, "3,1")));
            Assert.True(table.Take(Edit(3, 2, "", back: true)));
            Assert.Equal(new[] {
                Answer + """1,"cells":[{"row":1,"at":2,"text":"4201","open":"4200.5"}]}""",
                Answer + """2,"state":"refused","reason":"'Length' needs a number, not the text '3,1'.","cells":[{"row":2,"at":2,"text":"3,1",""" + Refused + "]}",
                Answer + """3,"cells":[{"row":2,"at":2,"text":"3100"}]}"""
            }, texts);
        }

        [Fact]
        public void Even_an_unchanged_value_gets_its_cell_and_a_new_page_gets_last()
        {
            var page = new Page(DuctX.DuctsPage);
            var table = page.Tables[0];
            var texts = Listen(table, page.Sessions[0]);
            table.Take(Edit(3, 1, "4200"));
            Assert.Equal(Ducts.Replace("\"last\":0", "\"last\":3"), Assert.Single(texts));
            table.Take(Edit(4, 1, "4200.0"));
            Assert.Equal(Answer + """4,"cells":[{"row":1,"at":2,"text":"4200"}]}""", texts.Last());
        }

        [Fact]
        public void A_retry_keeps_its_number_and_a_deleted_row_has_no_cell()
        {
            var store = new GateStore(new InMemoryTableStore(new NoHash()));
            store.Inner.Add("ducts", "DuctX_Ducts", 1, new[] { "Mark", "Size", "Length" }, new[] {
                new[] { CellValue.FromText("D-01"), CellValue.Empty, CellValue.FromNumber(4200) },
                new[] { CellValue.FromText("D-02"), CellValue.Empty, CellValue.FromText("16") } });
            var edits = new EditService(new[] { DuctX.Ducts }, store, new NoHash());
            edits.Reload();
            var session = new TableSession(edits, new TablePart(DuctX.Ducts), new EditNumbers(), English);
            var table = new TableMessages("ducts", new[] { "ducts" }, session);
            table.Whole();
            var texts = Listen(table, session);
            store.WritesBeforeFail = 0;
            table.Take(Edit(5, 1, "42"));
            table.Take(Edit(6, 2, "x"));
            edits.RetryPending();
            Assert.Collection(texts,
                s => Assert.StartsWith(Answer + """5,"state":"waiting","cells":""", s),
                s => Assert.StartsWith(Answer + """6,"state":"refused","reason":""", s),
                s => Assert.StartsWith(Answer + """5,"cells":""", s));

            store.Inner.DeleteRows(DuctX.Ducts, new[] { new RowRef("D-01", 2) });
            edits.Reload();
            Assert.StartsWith(Rows, texts.Last());
            table.Take(Edit(7, 1, "42"));
            Assert.Equal(Answer + """7,"state":"refused","reason":"This row was deleted, so the value was not saved.","cells":[]}""", texts.Last());
            int writes = store.Inner.Calls;
            table.Take(Edit(8, 2, "16", back: true));
            Assert.StartsWith(Answer + """8,"cells":[{"row":2,"at":2,"text":"16",""", texts.Last());
            Assert.Equal(writes, store.Inner.Calls);
            Assert.Equal(CellValue.FromText("16"), edits.Current.Tables["ducts"].Rows.Single()["Length"]);
        }

        [Fact]
        public void The_session_decides_what_can_be_written()
        {
            var page = new Page(DuctX.DuctsPage);
            var table = page.Tables[0];
            table.Whole();
            var texts = Listen(table, page.Sessions[0]);
            table.Take(Edit(1, 0, "1"));
            table.Take(Edit(2, 1, "1", "Volume"));
            table.Take(Edit(3, 1, "١٢"));
            table.Take(Edit(4, 1, "١٢", "Mark"));
            Assert.Contains("This row was deleted, so the value was not saved.", texts[0]);
            Assert.Contains("This column is worked out, so nothing can be typed in it.", texts[1]);
            Assert.Contains("'Length' needs a number, not the text '١٢'.", texts[2]);
            Assert.StartsWith(Answer + """4,"cells":[{"row":1,"at":0,"text":"١٢"}""", texts[3]);
        }

        [Fact]
        public void A_mark_that_goes_sends_a_table_after_the_answer()
        {
            var found = new Findings();
            var page = new Page(DuctX.DuctsPage, found);
            var table = page.Tables[0];
            found.Say(Wrong("Odd.", TableEntities.Column("ducts", "Length")));
            Assert.Contains("\"mark\"", table.Whole());
            var texts = Listen(table, page.Sessions[0]);
            page.Project.Edits.ModelChanged += (sender, change) => found.Say();
            table.Take(PageMessage.Read(Typed));
            Assert.Equal(2, texts.Count);
            Assert.StartsWith(Answer + "1,", texts[0]);
            Assert.StartsWith("""{"t":"table",""", texts[1]);
            Assert.DoesNotContain("\"mark\"", texts[1]);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_draft_survives_a_new_list_until_closed_or_typed(bool sizeInUse)
        {
            var page = new Page(DuctX.DuctsPage);
            var table = page.Tables[0];
            if (sizeInUse) table.Take(Edit(1, 2, "B", "Size"));
            Assert.True(table.Take(PageMessage.Read(Draft)));
            const string open = @"""draft"":{""row"":1,""at"":2,""text"":""42""}";
            Assert.Contains(open, table.Whole());
            page.Sessions[1].Type(2, 2, "Size", "C");
            var texts = Listen(table, page.Sessions[0]);
            page.Sessions[0].Take(((TablesBody)page.Pages.Body(DuctX.DuctsPage)).Tables.First());
            string changed = Assert.Single(texts);
            Assert.StartsWith(@"{""t"":""table"",", changed);
            Assert.Contains(open, changed);
            Assert.Contains(@"""list"":[""A"",""C""]", changed);
            table.Take(PageMessage.Read(Draft.Replace("true", "false").Replace("Length", "x")));
            Assert.DoesNotContain("\"draft\"", table.Whole());
            table.Take(PageMessage.Read(Draft.Replace("42", @" 4\n2 ")));
            Assert.Equal(" 4\n2 ", page.Sessions[0].Open.Text);
            table.Take(Edit(3, 1, "42"));
            Assert.DoesNotContain("\"draft\"", table.Whole());
        }

        [Fact]
        public void An_unused_size_renamed_while_an_edit_waits_sends_one_table_with_the_draft()
        {
            var page = new Page(DuctX.DuctsPage);
            var store = new GateStore(new InMemoryTableStore(new NoHash()));
            store.Inner.Add("ducts", "DuctX_Ducts", 1, new[] { "Mark", "Size", "Length" }, new[] {
                new[] { CellValue.FromText("D-01"), CellValue.FromText("A"), CellValue.FromNumber(4200) },
                new[] { CellValue.FromText("D-02"), CellValue.Empty, CellValue.FromNumber(3100) } });
            var edits = new EditService(new[] { DuctX.Ducts }, store, new NoHash());
            edits.Reload();
            var session = new TableSession(edits, page.Sessions[0].Part, page.Numbers, English);
            var table = new TableMessages("ducts", new[] { "ducts", "sizes" }, session);
            Assert.Equal(Ducts, table.Whole());
            var texts = Listen(table, session);
            store.WritesBeforeFail = 0;
            table.Take(Edit(1, 2, "3200"));
            Assert.StartsWith(Answer + """1,"state":"waiting",""", Assert.Single(texts));
            texts.Clear();
            table.Take(PageMessage.Read(Draft));
            page.Pages.BodyChanged += id =>
            {
                if (id == DuctX.DuctsPage) session.Take(((TablesBody)page.Pages.Body(id)).Tables.First());
            };

            page.Sessions[1].Type(2, 2, "Size", "C");

            string whole = Assert.Single(texts);
            Assert.StartsWith("""{"t":"table",""", whole);
            Assert.Contains(@"""last"":2,""lowest"":0,""draft"":{""row"":1,""at"":2,""text"":""42""}", whole);
            Assert.Contains(@"""list"":[""A"",""C""]", whole);
            Assert.Contains(@"""id"":2,""texts"":[""D-02"","""",""3200"",""""],""more"":[{""at"":2,""state"":""waiting""}]", whole);
            Assert.Single(edits.Pending);
            texts.Clear();
            edits.RetryPending();
            Assert.StartsWith(Answer + """1,"cells":""", Assert.Single(texts));
        }

        [Fact]
        public void Unrelated_or_malformed_messages_leave_the_edit_count_and_draft_alone()
        {
            var page = new Page(DuctX.DuctsPage);
            var table = page.Tables[0];
            table.Take(PageMessage.Read(Draft));
            Assert.False(table.Take(PageMessage.Read(Typed.Replace("\"table\":\"ducts\"", "\"table\":\"sizes\""))));
            Assert.False(table.Take(PageMessage.Read(Typed.Replace("\"page\":\"ducts\"", "\"page\":\"x\""))));
            Assert.False(table.Take(PageMessage.Read("""{"t":"select","v":1}""")));
            foreach (string bad in new[] { Typed.Replace(",\"back\":false", ""), Typed.Replace("\"edit\":1", "\"edit\":\"8\""),
                Typed.Replace("Length", "x"), Draft.Replace("Length", "x"), Draft.Replace("true", "false").Replace("\"42\"", "42") })
                Assert.Throws<PageMessageException>(() => table.Take(PageMessage.Read(bad)));
            Assert.Equal(0, page.Numbers.Highest);
            Assert.Equal("42", page.Sessions[0].Open.Text);
            Assert.Empty(page.Told[0]);
        }

        private const string Rows = @"{""t"":""rows"",""v"":1,""id"":""ducts"",";
        private const string NoSize = @"""mark"":""warning"",""note"":""Warning: Duct D-02 has no size.""";

        [Fact]
        public void A_row_warning_comes_and_goes_without_a_cell()
        {
            var page = new Page(DuctX.DuctsPage);
            TableMessages table = page.Tables[0];
            table.Whole();
            page.Project.Check();
            Assert.Equal(Rows + @"""marks"":[{""row"":2," + NoSize + @"}],""cells"":[]}", table.Changed(Assert.Single(page.Told[0])));
            Assert.Equal(Ducts.Replace(@"""id"":2,", @"""id"":2," + NoSize + ","), table.Whole());

            page.Sessions[0].Type(1, 2, "Size", "A");
            page.Checks.Elapse();
            Assert.Equal(Rows + @"""marks"":[{""row"":2}],""cells"":[]}", table.Changed(page.Told[0].Last()));
        }

        [Fact]
        public void A_returning_row_brings_its_mark_and_every_cell()
        {
            var page = new Page(DuctX.DuctsPage);
            page.Project.Check();
            bool all = true;
            TablePart part = page.Sessions[0].Part.Showing(row => all || row["Mark"].Text != "D-02");
            page.Tables[0].Whole();
            page.Told[0].Clear();
            page.Sessions[0].Take(part);
            string changed = page.Tables[0].Changed(Assert.Single(page.Told[0]));
            Assert.Equal(page.Tables[0].Whole(), changed);

            all = false;
            page.Sessions[0].Take(part);
            Assert.Equal(Rows + @"""order"":[1],""cells"":[]}", page.Tables[0].Changed(page.Told[0].Last()));
            all = true;
            page.Sessions[0].Take(part);
            Assert.Equal(Rows + @"""order"":[1,2],""marks"":[{""row"":2," + NoSize + @"}],""cells"":[" +
                @"{""row"":2,""at"":0,""text"":""D-02""},{""row"":2,""at"":1,""text"":""""},{""row"":2,""at"":2,""text"":""3100""},{""row"":2,""at"":3,""text"":""""}]}",
                page.Tables[0].Changed(page.Told[0].Last()));
        }

        private static void FollowDucts(Page page)
        {
            page.Pages.BodyChanged += id =>
            {
                if (id == DuctX.DuctsPage) page.Sessions[0].Take(((TablesBody)page.Pages.Body(id)).Tables.First());
            };
        }

        [Fact]
        public void Renaming_an_unused_size_sends_one_whole_table_with_the_draft_at_once()
        {
            var page = new Page(DuctX.DuctsPage);
            page.Tables[0].Whole();
            page.Sessions[0].Draft(1, "Length", "42");
            FollowDucts(page);
            var messages = new List<string>();
            page.Sessions[0].Answered += (sender, answer) => messages.Add(page.Tables[0].Changed(answer));

            page.Sessions[1].Type(1, 2, "Size", "C");

            Assert.True(Assert.Single(page.Told[0]).NewPart);
            Assert.Equal(Ducts.Replace(@"""last"":0,""lowest"":0,", @"""last"":1,""lowest"":0,""draft"":{""row"":1,""at"":2,""text"":""42""},")
                              .Replace(@"""list"":[""A"",""B""]", @"""list"":[""A"",""C""]"), Assert.Single(messages));
        }

        [Fact]
        public void A_new_list_sends_the_table_with_the_old_choice_marked()
        {
            var page = new Page(DuctX.DuctsPage);
            page.Tables[0].Whole();
            FollowDucts(page);
            page.Sessions[0].Type(1, 2, "Size", "B");
            page.Sessions[1].Type(2, 2, "Size", "C");
            string changed = page.Tables[0].Changed(page.Told[0].Last());
            Assert.StartsWith(@"{""t"":""table"",", changed);
            Assert.Contains(@"""list"":[""A"",""C""]", changed);
            Assert.Contains(@"""texts"":[""D-02"",""B"",""3100"",""""],""more"":[{""at"":1,""mark"":""warning"",""note"":""Warning: B is not a size in Duct sizes.""}]", changed);
        }

        private static Finding Wrong(string text, EntityRef subject, string rule = "test") => new Finding(rule, Severity.Error, text, null, null, new[] { subject }, null, null);

        [Fact]
        public void A_finding_changes_a_cell_by_itself_and_stays_beside_a_refusal()
        {
            var found = new Findings();
            var page = new Page(DuctX.DuctsPage, found);
            page.Tables[0].Whole();
            found.Say(Wrong("Short.", TableEntities.Cell("ducts", "D-02", "Length")));
            const string mark = @"""mark"":""error"",""note"":""Error: Short.""";
            Assert.Equal(Rows + @"""cells"":[{""row"":2,""at"":2,""text"":""3100""," + mark + "}]}", page.Tables[0].Changed(Assert.Single(page.Told[0])));
            page.Sessions[0].Type(1, 2, "Length", "x");
            Assert.Equal(@"{""cells"":[{""row"":2,""at"":2,""text"":""x"",""side"":""left"",""state"":""refused"",""reason"":""'Length' needs a number, not the text 'x'."",""held"":""3100""," + mark + "}]}", page.Cells(0));
        }

        [Fact]
        public void A_numbered_answer_carries_a_changed_row_mark()
        {
            var found = new Findings();
            var page = new Page(DuctX.DuctsPage, found);
            page.Tables[0].Whole();
            page.Project.Edits.ModelChanged += (sender, change) => found.Say(Wrong("Short.", TableEntities.Row("ducts", "D-02")));
            page.Sessions[0].Type(1, 2, "Length", "1");
            Assert.Equal(1, Assert.Single(page.Told[0]).Number);
            Assert.Equal(@"{""marks"":[{""row"":2,""mark"":""error"",""note"":""Error: Short.""}],""cells"":[{""row"":2,""at"":2,""text"":""1""}]}", page.Cells(0));
        }

        [Fact]
        public void A_changed_header_sends_the_table_after_the_numbered_answer()
        {
            var found = new Findings();
            var page = new Page(DuctX.DuctsPage, found);
            TableMessages table = page.Tables[0];
            table.Whole();
            page.Project.Edits.ModelChanged += (sender, change) => found.Say(Wrong("Odd.", TableEntities.Column("ducts", "Length")));
            page.Sessions[0].Type(1, 2, "Length", "1");
            TableAnswer answer = Assert.Single(page.Told[0]);
            Assert.Equal(1, answer.Number);
            Assert.Equal(@"{""cells"":[{""row"":2,""at"":2,""text"":""1""}]}", page.Cells(0));
            var texts = table.Texts(answer);
            Assert.Equal(2, texts.Count);
            Assert.StartsWith(Answer + "1,", texts[0]);
            string next = texts[1];
            Assert.StartsWith(@"{""t"":""table"",", next);
            Assert.Contains(@"""mark"":""error"",""note"":""Error: Odd.""", next);
            page.Sessions[0].Type(2, 2, "Length", "2");
            Assert.StartsWith(Answer + "2,", Assert.Single(table.Texts(page.Told[0].Last())));
        }

        [Fact]
        public void Two_findings_have_one_note()
        {
            var found = new Findings();
            var page = new Page(DuctX.DuctsPage, found);
            EntityRef cell = TableEntities.Cell("ducts", "D-02", "Length");
            found.Say(Wrong("Short.", cell), Wrong("Odd.", cell, "other"));
            Assert.Contains(@"""more"":[{""at"":2,""mark"":""error"",""note"":""Error: Short.\u000aOdd.""}]", page.Tables[0].Whole());
        }

        [Theory]
        [InlineData("42")]
        [InlineData("")]
        public void Only_the_whole_table_has_the_open_cell(string text)
        {
            var page = new Page(DuctX.DuctsPage);
            page.Sessions[0].Draft(1, "Length", text);
            Assert.Equal(Ducts.Replace(@"""last"":0,""lowest"":0,", @"""last"":0,""lowest"":0,""draft"":{""row"":1,""at"":2,""text"":""" + text + @"""},"), page.Tables[0].Whole());
            page.Sessions[1].Type(1, 1, "Width", "700");
            Assert.Equal(Rows + @"""cells"":[{""row"":1,""at"":3,""text"":""0.882""}]}", page.Tables[0].Changed(Assert.Single(page.Told[0])));
            page.Sessions[0].CloseDraft();
            Assert.DoesNotContain(@"""draft""", page.Tables[0].Whole());
        }

        [Fact]
        public void A_whole_row_has_the_extra_values_in_sheet_order_even_after_a_reread()
        {
            var store = new InMemoryTableStore(new NoHash());
            store.Add("ducts", "DuctX_Ducts", 1, new[] { "Mark", "Other", "Size", "Length", "Last" }, new[] {
                new[] { CellValue.FromText("D-01"), CellValue.FromText("note"), CellValue.Empty, CellValue.FromNumber(42), CellValue.FromNumber(7) } });
            var edits = new EditService(new[] { DuctX.Ducts }, store, new NoHash());
            edits.Reload();
            using var session = new TableSession(edits, new TablePart(DuctX.Ducts), new EditNumbers(), English);
            var table = new TableMessages("ducts", new[] { "ducts" }, session);
            string whole = table.Whole();
            Assert.Contains(@"""copied"":[""Mark"","""",""Size"",""Length"",""""]", whole);
            Assert.Contains(@"""extra"":{""1"":[""note"",""7""]}", whole);
            Assert.True(table.Take(PageMessage.Read("""{"t":"paste","v":1,"page":"ducts","table":"ducts","edit":1,"rows":"1","columns":"4:Mark0:4:Size6:Length0:"}""")));
            TableAnswer change = null;
            session.Answered += (_, answer) => change = answer;
            store.SetCell("ducts", 2, "Other", CellValue.FromText("changed"));
            edits.Reload();
            Assert.Contains(@"""extra"":{""1"":[""changed"",""7""]}", table.Changed(change));
        }

        [Fact]
        public void Copied_rows_land_in_their_columns_after_the_sheet_has_others()
        {
            var store = new InMemoryTableStore(new NoHash());
            store.Add("ducts", "DuctX_Ducts", 1, new[] { "Mark", "Size", "Length" }, new[] {
                new[] { CellValue.FromText("D-01"), CellValue.Empty, CellValue.FromNumber(42) } });
            var edits = new EditService(new[] { DuctX.Ducts }, store, new NoHash());
            edits.Reload();
            using var session = new TableSession(edits, new TablePart(DuctX.Ducts), new EditNumbers(), English);
            // Copied while the user's own column stood between Mark and Size. It has gone since.
            var copied = new CopiedText("D-01\tnote\t\t77\r\n", null, false, false);
            session.Paste(1, new[] { 1 }, new[] { "Mark", "", "Size", "Length" }, copied);
            Assert.Equal(CellValue.FromNumber(77), edits.Current.Tables["ducts"].Rows[0]["Length"]);

            // Another program has put a text of other columns on the clipboard since the page looked at it.
            TableAnswer answer = null;
            session.Answered += (_, told) => answer = told;
            session.Paste(2, new[] { 1 }, new[] { "Mark", "", "Size", "Length" }, new CopiedText("5\t6\r\n", null, false, false));
            Assert.Equal(CellState.Refused, answer.Became);
            Assert.Equal((CellValue.FromText("D-01"), CellValue.FromNumber(77)), (edits.Current.Tables["ducts"].Rows[0]["Mark"], edits.Current.Tables["ducts"].Rows[0]["Length"]));

            var table = new TableMessages("ducts", new[] { "ducts" }, session);
            table.Whole();
            Assert.True(table.Take(PageMessage.Read(@"{""t"":""paste"",""v"":1,""page"":""ducts"",""table"":""ducts"",""edit"":3,""rows"":""1"",""columns"":""4:Mark0:4:Size6:Length""}")));
        }

        [Fact]
        public void A_header_and_a_hidden_problem_change_the_head()
        {
            var store = new InMemoryTableStore(new NoHash());
            store.Add("ducts", "DuctX_Ducts", 1, new[] { "Mark", "Size", "Length" }, new[] {
                new[] { CellValue.FromText("D-01"), CellValue.Empty, CellValue.FromNumber(42) },
                new[] { CellValue.FromText("D-02"), CellValue.Empty, CellValue.FromText("x") } });
            var edits = new EditService(new[] { DuctX.Ducts }, store, new NoHash());
            edits.Reload();
            var found = new Findings();
            var session = new TableSession(edits, new TablePart(DuctX.Ducts).Showing(row => row["Mark"].Text == "D-01"), new EditNumbers(), English, found);
            var table = new TableMessages("ducts", new[] { "ducts" }, session);
            TableAnswer change = null;
            session.Answered += (sender, answer) => change = answer;
            table.Whole();
            found.Say(Wrong("Odd.", TableEntities.Column("ducts", "Length")));
            string whole = table.Changed(change);
            Assert.StartsWith(@"{""t"":""table"",", whole);
            Assert.Contains(@"""name"":""Length"",""title"":""Length (mm)"",""side"":""right"",""kind"":""typed"",""mark"":""error"",""note"":""Error: Odd.""", whole);
            Assert.EndsWith(@"""problems"":[""'Length' needs a number, not the text 'x'.""]},""rows"":[{""id"":1,""texts"":[""D-01"","""",""42""]}]}", whole);
            store.SetCell("ducts", 3, "Length", CellValue.FromNumber(1));
            edits.Reload();
            Assert.Equal(table.Changed(change), table.Whole());
            Assert.DoesNotContain(@"""problems""", table.Whole());
        }

        // ---- A made-up table, for what DuctX has none of ----

        private const string Id = "t", Name = "Name", A = "A", B = "B", C = "C", D = "D", Depth = "Depth";

        [Theory]
        [InlineData("4:a,\nb", 0)]
        [InlineData("6:4:Mark", 1)]
        [InlineData("3:é😀", 2)]
        public void Column_lengths_count_utf16_and_skip_any_punctuation(string columns, int index)
        {
            string[] headers = { "a,\nb", "4:Mark", "é😀" };
            var schema = new TableSchema(Id, "T", Array.Empty<string>(), headers.Select(h =>
                new ColumnSpec(h, ColumnType.Text, false)).ToArray(), new TableSheetLayout("T"));
            var store = new InMemoryTableStore(new NoHash());
            store.Add(Id, "T", 1, headers, new[] { headers.Select(CellValue.FromText).ToArray() });
            var edits = new EditService(new[] { schema }, store, new NoHash());
            edits.Reload();
            using var session = new TableSession(edits, new TablePart(schema), new EditNumbers(), English);
            var messages = new TableMessages("p", new[] { Id }, session);
            Assert.True(messages.Take(PageMessage.Read(new JsonText().Add("t", "clear").Add("v", 1).Add("page", "p")
                .Add("table", Id).Add("edit", 1).Add("rows", "1").Add("columns", columns).ToString())));
            for (int i = 0; i < headers.Length; i++)
                Assert.Equal(i == index, edits.Current.Tables[Id].Rows.Single()[headers[i]].IsBlank);
        }

        private sealed class NoHash : IContentHasher
        {
            public string Sha256Hex(string text) => text.Length.ToString(CultureInfo.InvariantCulture);
        }

        private sealed class Desk
        {
            public readonly InMemoryTableStore Store = new InMemoryTableStore(new NoHash());
            public readonly EditService Edits;
            public readonly TableSession Session;
            public readonly TableMessages Messages;
            public readonly List<TableAnswer> Told = new List<TableAnswer>();

            public Desk(Func<TablePart, TablePart> more = null, params CellValue[][] rows)
            {
                string[] headers = { Name, A, B, C, D, Depth };
                var schema = new TableSchema(Id, "T", new[] { Name }, headers.Select(h => new ColumnSpec(h, h == Depth ? ColumnType.Number : ColumnType.Text, h == Name, numberFormat: h == Depth ? "0.00" : null)).ToArray(), new TableSheetLayout("T"));
                if (rows.Length == 0) rows = new[] { "R1", "R2", "R3" }.Select(n => Line(n)).ToArray();
                Store.Add(Id, "T", 1, headers, rows);
                Edits = new EditService(new[] { schema }, Store, new NoHash());
                Edits.Reload();
                var part = new TablePart(schema);
                Session = new TableSession(Edits, more == null ? part : more(part), new EditNumbers(), English);
                Session.Answered += (sender, answer) => Told.Add(answer);
                Messages = new TableMessages("p", new[] { Id }, Session);
            }

            public static CellValue[] Line(string name, double? depth = null) =>
                new[] { CellValue.FromText(name), CellValue.Empty, CellValue.Empty, CellValue.Empty, CellValue.Empty, depth.HasValue ? CellValue.FromNumber(depth.Value) : CellValue.Empty };

            public string Cells()
            {
                var message = new JsonText();
                Messages.Add(message, Told.Last());
                return message.ToString();
            }
        }

        [Fact]
        public void An_edit_that_waits_says_so_and_then_no_more()
        {
            var desk = new Desk();
            desk.Store.FailNext(WriteOutcome.Busy);

            desk.Session.Type(1, 1, Depth, "-21");
            Assert.Equal(@"{""cells"":[{""row"":1,""at"":5,""text"":""-21.00"",""open"":""-21"",""state"":""waiting""}]}", desk.Cells());

            // A page that starts anew gets the mark and the number with its whole table.
            string whole = desk.Messages.Whole();
            Assert.Contains(@"""last"":1,", whole);
            Assert.Contains(@"""more"":[{""at"":5,""open"":""-21"",""state"":""waiting""}]", whole);

            // The cell comes whole: with no state it is written, and not as it was before.
            desk.Edits.RetryPending();
            Assert.Equal(@"{""cells"":[{""row"":1,""at"":5,""text"":""-21.00"",""open"":""-21""}]}", desk.Cells());
        }

        [Fact]
        public void Rows_that_come_and_go_are_told_by_their_order()
        {
            var desk = new Desk();
            desk.Messages.Whole();
            var step = new EditBatch("Both");
            step.DeleteRow(Id, new RowRef("R2", 3));
            step.InsertRow(Id, 0, new Dictionary<string, CellValue> { [Name] = CellValue.FromText("R0"), [Depth] = CellValue.FromNumber(1) });

            desk.Edits.Submit(step);

            // Every cell of the row that came is there, the blank ones too.
            Assert.Equal(@"{""t"":""rows"",""v"":1,""id"":""t"",""order"":[4,1,3],""cells"":[{""row"":4,""at"":0,""text"":""R0""},{""row"":4,""at"":1,""text"":""""},{""row"":4,""at"":2,""text"":""""}," +
                         @"{""row"":4,""at"":3,""text"":""""},{""row"":4,""at"":4,""text"":""""},{""row"":4,""at"":5,""text"":""1.00"",""open"":""1""}]}", desk.Messages.Changed(Assert.Single(desk.Told)));
        }

        [Fact]
        public void An_answer_to_an_edit_is_no_change_and_a_change_needs_a_table()
        {
            var desk = new Desk();
            desk.Session.Type(1, 1, Depth, "3");
            TableAnswer answer = desk.Told.Single(), change = TableAnswerOf(desk);

            // Also while the page has no table: its number would be lost in one.
            Assert.Equal("answer", Assert.Throws<ArgumentException>(() => desk.Messages.Changed(answer)).ParamName);
            // The page has no table yet, so it gets the whole one, once.
            Assert.StartsWith(@"{""t"":""table"",", desk.Messages.Changed(change));
            Assert.StartsWith(@"{""t"":""rows"",", desk.Messages.Changed(change));
            Assert.Equal("answer", Assert.Throws<ArgumentException>(() => desk.Messages.Changed(answer)).ParamName);
            Assert.Throws<ArgumentNullException>(() => desk.Messages.Changed(null));
        }

        // A change that no edit of the window made.
        private static TableAnswer TableAnswerOf(Desk desk)
        {
            desk.Store.SetCell(Id, 3, Depth, CellValue.FromNumber(8));
            desk.Edits.Reload();
            return desk.Told.Last();
        }

        [Fact]
        public void A_table_that_is_not_there_says_why()
        {
            var desk = new Desk(part => part.WithNoRows("The table is not here."));
            desk.Store.Remove(Id);
            desk.Edits.Reload();

            string whole = desk.Messages.Whole();

            Assert.Contains(@"""head"":{""none"":""The table is not here."",", whole);
            Assert.EndsWith(@"""rows"":[]}", whole);
        }

        [Fact]
        public void The_worked_out_columns_stand_after_the_ones_they_follow_and_carry_their_tip()
        {
            DerivedColumn Worked(string header, string after, ColumnTip tip = null, string says = null) => new DerivedColumn(header, after, rows => null, tip: tip, description: says);
            var desk = new Desk(part => part.WithWords(new TablePartWords("Add", "New", "None.", rowMarks: true))
                .WithDerived(new[] { Worked("Y", A), Worked("X", Name, new ColumnTip("X", "What X is.")), Worked("Z", A) }));

            string whole = desk.Messages.Whole();

            Assert.Contains(@"""numbered"":true,", whole);
            Assert.Contains(@"{""name"":""Name"",""title"":""Name"",""side"":""left"",""kind"":""typed""},{""name"":""X"",""title"":""X"",""side"":""left"",""kind"":""derived"",""tip"":""What X is.""}," +
                            @"{""name"":""A"",""title"":""A"",""side"":""left"",""kind"":""typed""},{""name"":""Y"",""title"":""Y"",""side"":""left"",""kind"":""derived""},{""name"":""Z"",", whole);
            // A blank worked-out cell is of its column's kind, and says nothing more.
            Assert.DoesNotContain(@"""more""", whole);
        }

        [Fact]
        public void A_cell_says_only_what_is_not_its_column_s()
        {
            // A worked-out value a blank cell shows, in a column whose own words are the fallback's.
            var desk = new Desk(part => part.WithFallbacks(new[]
            {
                new BlankFallback(A, row => CellValue.FromText("from B"), "B's.", kind: FallbackKind.Derived),
                new BlankFallback(D, row => CellValue.FromNumber(4), "Four."),
            }), Desk.Line("R1", 2));

            string whole = desk.Messages.Whole();

            Assert.Contains(@"{""name"":""A"",""title"":""A"",""side"":""left"",""kind"":""typed"",""says"":""B's.""}", whole);
            Assert.Contains(@"{""name"":""D"",""title"":""D"",""side"":""left"",""kind"":""typed"",""says"":""Four.""}", whole);
            Assert.EndsWith(@"""rows"":[{""id"":1,""texts"":[""R1"",""from B"","""","""",""4"",""2.00""],""more"":[{""at"":1,""open"":"""",""kind"":""derived""}," +
                            @"{""at"":4,""open"":"""",""side"":""right"",""kind"":""inherited""},{""at"":5,""open"":""2""}]}]}", whole);
        }

        [Fact]
        public void A_typed_value_is_silent_where_a_blank_one_speaks_and_stands_on_its_own_side()
        {
            var desk = new Desk(part => part.WithFallbacks(new[] { new BlankFallback(Depth, row => CellValue.FromNumber(4), "The usual one.") }), Desk.Line("R1", 2), Desk.Line("R2"));
            Assert.Contains(@"{""id"":1,""texts"":[""R1"","""","""","""","""",""2.00""],""more"":[{""at"":5,""open"":""2""}]}", desk.Messages.Whole());

            // TRUE is no number: it is refused, and stands where such a value stands.
            desk.Session.Type(1, 1, Depth, "TRUE");
            Assert.Contains(@"{""row"":1,""at"":5,""text"":""TRUE"",""side"":""middle"",""state"":""refused"",", desk.Cells());
        }

        [Fact]
        public void Words_that_are_not_written_yet_are_not_said()
        {
            const string pending = TableEditorWords.Pending;
            var desk = new Desk(part => part.WithDerived(new[] { new DerivedColumn("X", Name, rows => rows.Select(r => CellValue.FromText("x")).ToList(), tip: new ColumnTip("X", pending), description: pending) })
                .WithFallbacks(new[] { new BlankFallback(Depth, row => CellValue.FromNumber(4), pending) }), Desk.Line("R1"), Desk.Line("R2", 2));

            string whole = desk.Messages.Whole();
            Assert.Contains(@"{""name"":""X"",""title"":""X"",""side"":""left"",""kind"":""derived""}", whole);
            Assert.Contains(@"{""name"":""Depth"",""title"":""Depth"",""side"":""right"",""kind"":""typed""}", whole);
            Assert.Contains(@"""more"":[{""at"":6,""open"":"""",""kind"":""inherited""}]", whole);

            // An answer is as silent: the cell goes back to what a blank one shows.
            desk.Session.Type(1, 2, Depth, "");
            Assert.Equal(@"{""cells"":[{""row"":2,""at"":6,""text"":""4.00"",""open"":"""",""kind"":""inherited""}]}", desk.Cells());
            Assert.DoesNotContain("says", whole + desk.Cells());
            Assert.DoesNotContain(pending, whole + desk.Cells());
        }

        [Fact]
        public void A_value_the_page_filled_does_not_take_the_words_of_a_blank_one()
        {
            var desk = new Desk(part => part.WithFallbacks(new[] { new BlankFallback(Depth, row => CellValue.FromNumber(4), "The usual one.") }).WithNewRow(read => null, Depth),
                                Desk.Line("R1", 2), Desk.Line("R2"));

            Assert.EndsWith(@"""rows"":[{""id"":1,""texts"":[""R1"","""","""","""","""",""2.00""],""more"":[{""at"":5,""says"":""""}]}," +
                            @"{""id"":2,""texts"":[""R2"","""","""","""","""",""4.00""],""more"":[{""at"":5,""kind"":""inherited""}]}]}", desk.Messages.Whole());
        }

#if NET8_0_OR_GREATER
        [Fact]
        public void A_name_comes_back_as_it_was_typed()
        {
            const string name = "R \"1\"\n</script>\u2028 شركة";
            var desk = new Desk(null, Desk.Line(name));

            using (JsonDocument whole = JsonDocument.Parse(desk.Messages.Whole()))
                Assert.Equal(name, whole.RootElement.GetProperty("rows")[0].GetProperty("texts")[0].GetString());
        }
#endif

        [Fact]
        public void A_table_of_500_rows_is_no_heavier_than_what_it_says()
        {
            string[] headers = { "Pile", "Type", "Cap", "Easting", "Northing", "Cut-off", "Toe", "Length", "Note" };
            var schema = new TableSchema(Id, "T", new[] { "Pile" }, headers.Select((h, i) => new ColumnSpec(h, i >= 3 && i <= 7 ? ColumnType.Number : ColumnType.Text, i == 0, numberFormat: i >= 3 && i <= 7 ? "0.00" : null)).ToArray(), new TableSheetLayout("T"));
            var store = new InMemoryTableStore(new NoHash());
            store.Add(Id, "T", 1, headers, Enumerable.Range(1, 500).Select(r => headers.Select((h, i) => i == 0 ? CellValue.FromText("P-" + r.ToString("000", CultureInfo.InvariantCulture))
                : i >= 3 && i <= 7 ? CellValue.FromNumber(100.125 + r + i) : i == 8 ? CellValue.Empty : CellValue.FromText("T" + i)).ToArray()));
            var edits = new EditService(new[] { schema }, store, new NoHash());
            edits.Reload();
            var session = new TableSession(edits, new TablePart(schema), new EditNumbers(), English);
            var messages = new TableMessages("p", new[] { Id }, session);
            TableAnswer told = null;
            session.Answered += (sender, answer) => told = answer;

            Assert.InRange(messages.Whole().Length, 50000, 124999);
            store.SetCell(Id, 2, "Length", CellValue.FromNumber(20.125));
            edits.Reload();
            Assert.InRange(messages.Changed(told).Length, 50, 199);
        }
    }
}
