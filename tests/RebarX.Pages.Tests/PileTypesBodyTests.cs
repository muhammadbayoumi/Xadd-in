using System.Globalization;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.window;
using mbi.rebarx.pages;
using mbi.rebarx.project;
using mbi.rebarx.ui;
using mbi.window.pages;
using Xunit;

namespace RebarX.Pages.Tests
{
    public sealed partial class RebarXProductPagesTests
    {
        private TablePart Types => Assert.Single(Assert.IsType<TablesBody>(_pages.Body("pile-types")).Tables);

        private TableSession Session()
        {
            var session = new TableSession(_project.Edits, Types, new EditNumbers(), NumberFormatInfo.InvariantInfo, _project.Findings);
            _pages.BodyChanged += id => { if (id == "pile-types") session.Take(Types); };
            return session;
        }

        private static ShownCell Cell(TableSession session, string header, int? id = null) =>
            session.CellsOf(id ?? session.Rows.First()).Single(c => c.Header == header);

        private static void Results(TableSession session, string perPile, string mass, string checks, int? id = null)
        {
            Assert.Equal(perPile, Cell(session, "Mass per pile", id).Text.Replace(",", ""));
            Assert.Equal(mass, Cell(session, "Mass", id).Text.Replace(",", ""));
            Assert.Equal(checks, Cell(session, "Checks", id).Text);
        }

        private static RowRef Ref(RowSnapshot row) => new RowRef(row.Key, row.SheetRow);

        private void Change(string table, string column, CellValue value) =>
            Write(new EditBatch("Type").Set(table, Ref(_project.Edits.Current.Tables[table].Rows.First()), column, value));

        private void Write(EditBatch batch)
        {
            _events.Clear();
            Assert.Equal(EditStatus.Written, _project.Edits.Submit(batch).Status);
            Assert.Contains("pile-types", _events);
        }

        [Theory]
        [InlineData(WriteOutcome.Missing, "The table RebarX_PileTypes is not in this workbook.")]
        [InlineData(WriteOutcome.Failed, "Pile types could not be read. Choose Recognize again.")]
        public void An_unread_table_explains_why_there_are_no_types(WriteOutcome outcome, string expected)
        {
            Open();
            var work = (RebarXProject)_project.Work;
            var unread = ReadResult.Fail(outcome, null);
            var body = PileTypesBody.Of(schema => schema == RebarXTables.PileTypes ? unread : work.ReadOf(schema),
                new RebarXResults(work.Core));
            var part = Assert.Single(body.Tables);
            Assert.Equal(expected, part.WhyNoRows);
            Assert.True(part.FaultsInFindings);
            Assert.Equal("Add pile type", part.Words.Add);
        }

        [Theory]
        [InlineData("PileCaps", "Thickness")]
        [InlineData("LongitudinalZones", "Length")]
        [InlineData("RingZones", "Length")]
        public void Other_schedule_inputs_also_refresh_types(string table, string column)
        {
            Open();
            Change(table, column, CellValue.FromNumber(1250));
        }

        [Theory]
        [InlineData("01-simple-pile", "700.0", "2800.0", "1 warning")]
        [InlineData("11-four-sections", "653.9", "2615.7", "1 warning")]
        [InlineData("13-wrong-input", "700.0", "2800.0", "3 warnings")]
        public void Type_results_come_from_the_project(string name, string each, string total, string checks)
        {
            Open(name);
            using var session = Session();
            Results(session, each, total, checks);
        }

        [Theory]
        [InlineData("Cover")]
        [InlineData("Bottom cover")]
        public void Covers_follow_settings(string header)
        {
            Open();
            using var session = Session();
            var cell = Cell(session, header);
            Assert.Equal(("100", ValueKind.Inherited), (cell.Text, cell.Kind));
            Assert.Equal(header == "Cover" ? RebarXColumnWords.Cover : RebarXColumnWords.BottomCover, cell.Says);
            session.Draft(session.Rows.First(), "Diameter", "12.");
            Change("Settings", header, CellValue.Empty);
            Assert.Equal("12.", session.Open.Text);
            cell = Cell(session, header);
            if (header == "Cover")
            {
                Assert.Equal(("", ValueKind.Typed), (cell.Text, cell.Kind));
                Assert.Equal("–", Cell(session, "Mass per pile").Text);
                Assert.Equal("–", Cell(session, "Mass").Text);
            }
            else Assert.Equal(("75", ValueKind.Inherited), (cell.Text, cell.Kind));
        }

        [Theory]
        [InlineData("add", "5", "700.0", "3499.9", "1 warning")]
        [InlineData("delete", "", "700.1", "–", "1 warning")]
        [InlineData("rename", "", "700.1", "–", "2 warnings")]
        [InlineData("delete-zero", "0", "–", "0.0", "2 warnings")]
        [InlineData("zero", "0", "700.0", "2800.0", "2 warnings")]
        [InlineData("pitch", "4", "706.2", "2824.6", "2 warnings")]
        public void Count_and_results_follow_edits(string edit, string count, string each, string total, string checks)
        {
            Open();
            using var session = Session();
            var batch = new EditBatch(edit);
            Assert.Equal(("4", ValueKind.Derived), (Cell(session, "Pile count").Text, Cell(session, "Pile count").Kind));
            if (edit == "add")
            {
                var values = Piles.Headers.ToDictionary(h => h, h => Piles.Rows.First()[h]);
                values[Piles.Headers[0]] = CellValue.FromText("P-99");
                values["Easting"] = CellValue.FromNumber(1010);
                Write(batch.InsertRow("Piles", Piles.BodyRowCount, values));
            }
            if (edit.StartsWith("delete") || edit == "rename")
            {
                foreach (var row in Piles.Rows)
                    if (edit == "rename") batch.Set("Piles", Ref(row), "Type", CellValue.FromText("P9"));
                    else batch.DeleteRow("Piles", Ref(row));
                Write(batch);
            }
            if (count == "0") Change("PileTypes", "Pile count", CellValue.FromNumber(0));
            if (edit == "pitch") Change("SpiralZones", "Pitch", CellValue.FromNumber(148));
            Assert.Equal(count, Cell(session, "Pile count").Text);
            Results(session, each, total, checks);
            var issues = ((RebarXProject)_project.Work).Read.Schedule.Issues;
            if (edit == "zero") Assert.Contains(issues, issue => issue.RuleId == "P-06");
            if (edit == "pitch")
            {
                Assert.Contains(issues, issue => issue.RuleId == "Z-07");
                Assert.Contains(issues, issue => issue.RuleId == "Z-09");
            }
        }

        [Fact]
        public void Leaving_an_unfinished_type_updates_checks_without_an_edit()
        {
            Open();
            using var session = Session();
            // With no piles assigned, the missing length is the only finding for this type.
            var remove = new EditBatch("Remove piles");
            foreach (var row in Piles.Rows) remove.DeleteRow("Piles", Ref(row));
            Write(remove);
            session.Type(1, -1, "Type", "P9");
            session.Type(2, -1, "Diameter", "1200");
            _pages.Typing(new TypedRow("PileTypes", session.SheetRowOf(-1)));
            Assert.Equal("Cage not entered yet", Cell(session, "Checks", -1).Text);
            _pages.Typing(null);
            Assert.Equal("1 error", Cell(session, "Checks", -1).Text);
        }

        [Fact]
        public void Add_copies_only_stored_values_except_the_key()
        {
            Open("12-three-types");
            using var session = Session();
            int id = session.Add();
            foreach (var header in new[] { "Type", "Pile count" }) Assert.Empty(Cell(session, header, id).Text);
            foreach (var header in new[] { "Cover", "Bottom cover" })
            {
                var cell = Cell(session, header, id);
                Assert.Equal(("100", ValueKind.Inherited, ""), (cell.Text, cell.Kind, cell.Opens));
            }
            Assert.Equal("1500", Cell(session, "Diameter", id).Opens);
            Assert.Equal("9000", Cell(session, "Cage length", id).Opens);
            Results(session, "–", "–", "–", id);
        }

        [Fact]
        public void Add_with_no_type_has_nothing_to_copy()
        {
            Open(null);
            using var session = Session();
            int id = session.Add();
            foreach (var column in RebarXTables.PileTypes.Columns)
                Assert.Empty(Cell(session, column.Header, id).Opens);
            Results(session, "–", "–", "–", id);
        }

        [Fact]
        public void Duplicate_type_is_refused()
        {
            Open("12-three-types");
            using var session = Session();
            session.Type(1, session.Rows.First(), "Type", "P2");
            var cell = Cell(session, "Type");
            Assert.Equal(CellState.Refused, cell.State);
            var held = _project.Edits.Current.Tables["PileTypes"].Rows[1];
            Assert.Equal($"Type P2 is already on row {held.SheetRow} of Pile types. Type another name.", cell.Reason);
        }

        [Theory]
        [InlineData("Diameter", "900\t80\t8000\t4\t1\t1\t1\t75", "Mass per pile")]
        [InlineData("Mass", "1", "Mass")]
        [InlineData("Checks", "1", "Checks")]
        public void Paste_over_results_is_refused_whole(string start, string text, string result)
        {
            Open();
            using var session = Session();
            TableAnswer answer = null;
            session.Answered += (_, a) => answer = a;
            var before = _project.Edits.Current;
            session.Paste(1, session.Rows, new[] { start }, new CopiedText(text, null, false, false));
            Assert.Equal(CellState.Refused, answer.Became);
            Assert.Equal(result + " is worked out, so nothing can be pasted in it. Paste the columns on each side of it separately.", answer.Reason);
            Assert.Same(before, _project.Edits.Current);
        }
    }
}
