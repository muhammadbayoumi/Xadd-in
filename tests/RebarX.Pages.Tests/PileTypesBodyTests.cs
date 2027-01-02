using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using mbi.platform.editing;
using mbi.platform.projects;
using mbi.platform.window;
using mbi.project.file;
using mbi.rebarx.core;
using mbi.rebarx.pages;
using mbi.rebarx.project;
using mbi.rebarx.ui;
using mbi.window.pages;
using RebarX.UI.Tests;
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
        [InlineData("01-simple-pile", "700.0", "2800.0", "OK")]
        [InlineData("11-four-sections", "653.9", "2615.7", "OK")]
        [InlineData("13-wrong-input", "700.0", "2800.0", "2 warnings")]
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
        [InlineData("add", "5", "700.0", "3499.9", "OK")]
        [InlineData("delete", "", "700.1", "–", "OK")]
        [InlineData("rename", "", "700.1", "–", "1 warning")]
        [InlineData("delete-zero", "0", "–", "0.0", "1 warning")]
        [InlineData("zero", "0", "700.0", "2800.0", "1 warning")]
        [InlineData("pitch", "4", "706.2", "2824.6", "1 warning")]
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
            if (edit == "pitch") Assert.Contains(issues, issue => issue.RuleId == "Z-07");
        }

        [Theory]
        [InlineData(0, 0, "OK")]
        [InlineData(1, 0, "1 error")]
        [InlineData(0, 2, "2 warnings")]
        [InlineData(1, 2, "1 error · 2 warnings")]
        public void Checks_count_visible_findings(int errors, int warnings, string expected) =>
            Assert.Equal(expected, RebarXResults.ChecksWords(errors, warnings));

        [Fact]
        public void Checks_say_OK_when_the_only_warning_is_off()
        {
            Open();
            using var session = Session();
            Change("SpiralZones", "Pitch", CellValue.FromNumber(148));
            Assert.Equal("1 warning", Cell(session, "Checks").Text);
            Change("Settings", RebarXTables.HeaderOf("Settings", RebarXTables.WarningChoices), CellValue.FromText("Z-07 off"));
            Assert.Equal("OK", Cell(session, "Checks").Text);
        }

        [Fact]
        public void Only_pile_types_has_the_value_key()
        {
            Open("12-three-types");
            Assert.True(Types.Kinds);
            foreach (var page in _pages.Content.Groups.SelectMany(g => g.Elements).SelectMany(e => e.Pages))
            {
                _pages.Opened(page.Id);
                if (_pages.Body(page.Id) is TablesBody body)
                    Assert.All(body.Tables, part => Assert.Equal(page.Id == "pile-types", part.Kinds));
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

        private static readonly string[] ZoneIds = { "LongitudinalZones", "SpiralZones", "RingZones" };

        private RowSnapshot[] ZonesFor(string table, string name) =>
            _project.Edits.Current.Tables[table].Rows.Where(row => row["Type"].Text == name).ToArray();

        [Fact]
        public void Deleting_the_last_copied_zone_closes_the_banner()
        {
            Open("12-three-types");
            using var session = Session();
            session.Type(1, session.Add(), "Type", "P4");
            var batch = new EditBatch("Delete copied zones");
            foreach (string table in ZoneIds)
            foreach (var row in ZonesFor(table, "P4")) batch.DeleteRow(table, Ref(row));
            Write(batch);
            Assert.Empty(_pages.Content.Page("pile-types").Banners);
        }

        [Theory]
        [InlineData("delete")]
        [InlineData("refuse")]
        [InlineData("diameter")]
        public void An_unnamed_intermediate_copy_passes_on_its_source(string first)
        {
            Open("12-three-types");
            using var session = Session();
            int id = session.Add();
            if (first == "refuse") session.Type(1, id, "Type", "p3");
            if (first == "diameter") session.Type(1, id, "Diameter", "1300");
            int second = session.Add();
            if (first == "delete") session.Delete(2, new[] { id });
            session.Type(3, second, "Type", "P5");
            Assert.All(ZoneIds, table => Assert.Equal(ZonesFor(table, "P3").Length, ZonesFor(table, "P5").Length));
        }


        [Fact]
        public void The_second_of_two_added_types_can_be_named_first()
        {
            Open("12-three-types");
            using var session = Session();
            session.Add();
            session.Type(1, session.Add(), "Type", "P5");
            Assert.Equal("P5", _project.Edits.Current.Tables["PileTypes"].Rows.Last().Key);
            Assert.All(ZoneIds, table => Assert.Equal(ZonesFor(table, "P3").Length, ZonesFor(table, "P5").Length));
        }

        [Fact]
        public void The_copy_banner_goes_when_the_name_changes()
        {
            Open("12-three-types");
            using var session = Session();
            int id = session.Add();
            session.Type(1, id, "Type", "P4");
            session.Type(2, id, "Type", "P7");
            Assert.DoesNotContain(_pages.Content.Page("pile-types").Banners, b => b.Text.StartsWith("P4 starts with"));
        }

        [Fact]
        public void A_name_typed_after_the_first_was_undone_brings_the_zones()
        {
            Open("12-three-types");
            using var session = Session();
            int id = session.Add();
            session.Type(1, id, "Diameter", "1300");
            session.Type(2, id, "Type", "P4");
            Assert.Equal(EditStatus.Written, _project.Edits.Undo().Status);
            session.Type(3, id, "Type", "P5");
            Assert.All(ZoneIds, table => Assert.Equal(ZonesFor(table, "P3").Length, ZonesFor(table, "P5").Length));
        }

        [Fact]
        public void Undo_of_a_name_given_later_takes_its_banner_too()
        {
            Open("12-three-types");
            using var session = Session();
            int id = session.Add();
            session.Type(1, id, "Diameter", "1300");
            session.Type(2, id, "Type", "P4");
            Assert.Equal(EditStatus.Written, _project.Edits.Undo().Status);
            Assert.All(ZoneIds, table => Assert.Empty(ZonesFor(table, "P4")));
            Assert.Empty(_pages.Content.Page("pile-types").Banners);
        }

        [Fact]
        public void A_saved_copy_waiting_for_a_name_keeps_the_session()
        {
            Open("12-three-types");
            using var session = Session();
            session.Type(1, session.Add(), "Diameter", "1300");
            Assert.True(session.HoldsTyped);
        }

        [Fact]
        public void A_refused_name_writes_no_zones_and_shows_no_banner()
        {
            Open("12-three-types");
            using var session = Session();
            var batch = new EditBatch("Delete zones");
            foreach (string table in ZoneIds)
            foreach (var row in ZonesFor(table, "P2")) batch.DeleteRow(table, Ref(row));
            Write(batch);
            var counts = ZoneIds.Select(t => _project.Edits.Current.Tables[t].Rows.Count).ToArray();
            int id = session.Add();
            session.Type(1, id, "Type", "p2");
            Assert.NotEmpty(session.States[id].Reason);
            Assert.Equal(counts, ZoneIds.Select(t => _project.Edits.Current.Tables[t].Rows.Count));
            Assert.Empty(_pages.Content.Page("pile-types").Banners);
        }

        [Theory]
        [InlineData("LongitudinalZones")]
        [InlineData("SpiralZones")]
        [InlineData("RingZones")]
        public void One_old_zone_under_the_new_name_keeps_every_table_as_it_is(string orphanIn)
        {
            Open("12-three-types");
            using var session = Session();
            var table = _project.Edits.Current.Tables[orphanIn];
            var values = table.Headers.ToDictionary(h => h, h => table.Rows.Last()[h]);
            values["Type"] = CellValue.FromText("p4");
            values["No."] = CellValue.FromNumber(99);
            Write(new EditBatch("Old zone").InsertRow(orphanIn, table.BodyRowCount, values));
            var counts = ZoneIds.Select(t => _project.Edits.Current.Tables[t].Rows.Count).ToArray();
            session.Type(1, session.Add(), "Type", "P4");
            Assert.Equal("P4", _project.Edits.Current.Tables["PileTypes"].Rows.Last().Key);
            Assert.Equal(counts, ZoneIds.Select(t => _project.Edits.Current.Tables[t].Rows.Count));
            Assert.Empty(_pages.Content.Page("pile-types").Banners);
        }

        [Fact]
        public void Zones_typed_in_other_letters_are_copied_after_the_last_row()
        {
            Open("12-three-types");
            using var session = Session();
            var batch = new EditBatch("Type");
            foreach (string table in ZoneIds)
            foreach (var row in ZonesFor(table, "P3")) batch.Set(table, Ref(row), "Type", CellValue.FromText("p3"));
            Write(batch);
            var before = ZoneIds.ToDictionary(t => t, t => _project.Edits.Current.Tables[t].Rows.Select(r => r["Type"].Text).ToArray());
            session.Type(1, session.Add(), "Type", "P4");
            foreach (string table in ZoneIds)
                Assert.Equal(before[table].Concat(before[table].Where(t => t == "p3").Select(t => "P4")),
                    _project.Edits.Current.Tables[table].Rows.Select(r => r["Type"].Text));
        }

        [Fact]
        public void The_window_is_told_once_the_copy_banner_shows()
        {
            Open("12-three-types");
            using var session = Session();
            int shown = -1;
            _pages.StatusChanged += () => shown = _pages.Content.Page("pile-types").Banners.Count;
            session.Type(1, session.Add(), "Type", "P4");
            Assert.Equal(1, shown);
        }

        [Fact]
        public void A_type_of_several_zones_is_copied_in_their_order()
        {
            Open("11-four-sections");
            using var session = Session();
            session.Type(1, session.Add(), "Type", "P9");
            Assert.Contains(ZoneIds, table => ZonesFor(table, "P9").Length > 2);
            foreach (var part in Cage.Tables)
            foreach (var column in part.Schema.Columns.Where(c => c.Header != "Type"))
                Assert.Equal(ZonesFor(part.Schema.TableId, "P1").Select(r => r[column.Header]),
                    ZonesFor(part.Schema.TableId, "P9").Select(r => r[column.Header]));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Naming_an_added_type_copies_all_three_sets_of_zones_in_one_step(bool diameterFirst)
        {
            Open("12-three-types");
            using var session = Session();
            int id = session.Add();
            if (diameterFirst) session.Type(1, id, "Diameter", "1300");
            session.Type(2, id, "Type", "P4");
            Assert.Equal(4, _project.Edits.Current.Tables["PileTypes"].Rows.Count);
            foreach (var part in Cage.Tables)
            {
                var source = ZonesFor(part.Schema.TableId, "P3");
                var copy = ZonesFor(part.Schema.TableId, "P4");
                Assert.NotEmpty(source);
                Assert.Equal(source.Length, copy.Length);
                foreach (var column in part.Schema.Columns.Where(c => c.Header != "Type"))
                    Assert.Equal(source.Select(r => r[column.Header]), copy.Select(r => r[column.Header]));
            }
            Assert.Equal(diameterFirst ? "1300" : "1500", Cell(session, "Diameter", id).Opens);
            Assert.Equal(EditStatus.Written, _project.Edits.Undo().Status);
            Assert.All(ZoneIds, table => Assert.Empty(ZonesFor(table, "P4")));
            Assert.Equal(diameterFirst ? 4 : 3, _project.Edits.Current.Tables["PileTypes"].Rows.Count);
            if (diameterFirst) Assert.Equal(EditStatus.Written, _project.Edits.Undo().Status);
            Assert.Equal(3, _project.Edits.Current.Tables["PileTypes"].Rows.Count);
            if (diameterFirst) _project.Edits.Redo();
            Assert.Equal(EditStatus.Written, _project.Edits.Redo().Status);
            Assert.All(ZoneIds, table => Assert.NotEmpty(ZonesFor(table, "P4")));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Zones_are_read_at_naming_even_if_the_last_one_was_deleted(bool all)
        {
            Open("12-three-types");
            using var session = Session();
            int id = session.Add();
            var batch = new EditBatch("Delete zones");
            foreach (string table in ZoneIds)
            foreach (var row in ZonesFor(table, "P3").Reverse().Take(all ? int.MaxValue : table == "RingZones" ? 1 : 0))
                batch.DeleteRow(table, Ref(row));
            Write(batch);
            session.Type(1, id, "Type", "P4");
            foreach (string table in ZoneIds)
                Assert.Equal(ZonesFor(table, "P3").Length, ZonesFor(table, "P4").Length);
            Assert.Equal(all, !_pages.Content.Page("pile-types").Banners.Any());
        }

        [Theory]
        [InlineData("delete")]
        [InlineData("rename")]
        [InlineData("orphan")]
        [InlineData("duplicate")]
        [InlineData("empty line")]
        public void Zones_are_left_alone_when_there_is_no_copy_to_make(string how)
        {
            Open("12-three-types");
            using var session = Session();
            if (how == "orphan") session.Delete(1, new[] { session.Rows.Last() });
            int source = session.Rows.Last();
            int id = how == "empty line" ? -1 : session.Add();
            if (how == "delete")
            {
                session.Delete(2, new[] { source });
                var page = _pages.Content.Page("pile-types");
                Assert.Equal(RebarXWords.RemovedTypesId, Assert.Single(page.Banners).Id);
                Assert.True(page.Close(RebarXWords.RemovedTypesId));
            }
            // A rename outside the window leaves the source with no zones to copy.
            if (how == "rename") Rename("P3", "P9");
            var counts = ZoneIds.Select(t => _project.Edits.Current.Tables[t].Rows.Count).ToArray();
            session.Type(3, id, "Type", how == "duplicate" ? "p3" : how == "orphan" ? "P3" : "P4");
            Assert.Equal(counts, ZoneIds.Select(t => _project.Edits.Current.Tables[t].Rows.Count));
            Assert.Empty(_pages.Content.Page("pile-types").Banners);
            if (how == "duplicate")
            {
                Assert.NotEmpty(session.States[id].Reason);
                Assert.Equal("1500", Cell(session, "Diameter", id).Opens);
                Assert.Equal(3, _project.Edits.Current.Tables["PileTypes"].Rows.Count);
                session.Type(4, id, "Type", "P4");
                Assert.All(ZoneIds, table => Assert.NotEmpty(ZonesFor(table, "P4")));
            }
            else Assert.Equal(how == "orphan" ? "P3" : "P4", _project.Edits.Current.Tables["PileTypes"].Rows.Last().Key);
        }

        [Fact]
        public void The_new_schedule_has_its_own_marks_and_one_extra_warning_for_count()
        {
            Open("12-three-types");
            using var session = Session();
            int id = session.Add();
            session.Type(1, id, "Type", "P4");
            _pages.Typing(null);
            var schedule = ((RebarXProject)_project.Work).Read.Schedule;
            var source = schedule.Types.Single(t => t.Mark == "P3");
            var copy = schedule.Types.Single(t => t.Mark == "P4");
            Assert.NotEmpty(source.Bars);
            Assert.Equal(source.Bars.Select(b => b.Mark.Replace("P3", "P4")), copy.Bars.Select(b => b.Mark));
            Assert.Empty(Cell(session, "Pile count", id).Text);
            var warning = Assert.Single(schedule.Issues);
            Assert.Equal(mbi.rebarx.core.IssueSeverity.Warning, warning.Severity);
            var cell = Assert.Single(warning.Cells);
            Assert.Equal((copy.Row.Row, mbi.rebarx.core.PileTables.PileCount), (cell.Row, cell.Column));
        }

        [Fact]
        public void Pasting_five_types_into_an_added_row_copies_no_zones()
        {
            Open("12-three-types");
            using var session = Session();
            session.Paste(1, new[] { session.Add() }, new[] { "Type" }, new CopiedText("P4\nP5\nP6\nP7\nP8", null, false, false));
            Assert.Equal(8, _project.Edits.Current.Tables["PileTypes"].Rows.Count);
            foreach (string table in ZoneIds)
                Assert.All(_project.Edits.Current.Tables[table].Rows, r => Assert.Contains(r["Type"].Text, new[] { "P1", "P2", "P3" }));
            Assert.Empty(_pages.Content.Page("pile-types").Banners);
        }

        [Fact]
        public void A_named_source_deleted_before_the_name_leaves_the_type_alone()
        {
            Open("12-three-types");
            using var session = Session();
            int first = session.Add();
            session.Type(1, first, "Type", "P4");
            session.Type(2, first, "Diameter", "800");
            int second = session.Add();
            session.Delete(3, new[] { first });
            session.Type(4, second, "Type", "P8");
            Assert.Equal("P8", _project.Edits.Current.Tables["PileTypes"].Rows.Last().Key);
            Assert.All(ZoneIds, table => Assert.Empty(ZonesFor(table, "P8")));
            Assert.Empty(_pages.Content.Page("pile-types").Banners);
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

        private static CellValue CellOf(object cell) =>
            cell == null ? CellValue.Empty : cell is string text ? CellValue.FromText(text)
            : cell is bool flag ? CellValue.FromBoolean(flag) : CellValue.FromNumber(System.Convert.ToDouble(cell, CultureInfo.InvariantCulture));

        private async Task OpenRowsAsync(Dictionary<string, object[][]> rows)
        {
            var tables = RebarXTables.All.Select(schema =>
            {
                var held = rows.TryGetValue(schema.TableId, out var given) ? given : Example.Rows()[schema.TableId];
                var headers = schema.Columns.Select(c => c.Header).ToArray();
                return new TableContent(schema.TableId, schema.DefaultName, TableSheetLayout.HeaderRow, headers,
                    held.Select(r => (IReadOnlyList<CellValue>)Enumerable.Range(0, headers.Length)
                        .Select(i => CellOf(i < r.Length ? r[i] : null)).ToArray()));
            }).ToArray();
            string path = Path.Combine(_folder, System.Guid.NewGuid().ToString("N") + ".xlsx");
            File.WriteAllBytes(path, ProjectFileWriter.Write(_owner.Product.Format, new ProjectFileContent(tables)));
            _project = (await _projects.OpenAsync(path)).Project;
            Assert.NotNull(_project);
            _pages = _owner.CreatePages(_project, _project.Work);
            _pages.StatusChanged += () => _events.Add("count " + _pages.Content.Page("piles").Count);
            _pages.BodyChanged += _events.Add;
        }

        // Two zones of the copied type both have No. 1: the new type is added, and the repeated number is left blank.
        [Fact]
        public async Task A_zone_number_twice_does_not_refuse_the_new_type()
        {
            var rows = new Dictionary<string, object[][]>
            {
                [PileTables.Types] = new[] { Example.Rows()[PileTables.Types][0], Sheet.Row("P2", 900, 75, 12000, 4) },
                [PileTables.Longitudinal] = new[]
                {
                    Sheet.Row("P1", 1, 10000, 20, 25), Sheet.Row("P2", 1, 6000, 8, 20),
                    Sheet.Row("P1", 2, 8000, 10, 25), Sheet.Row("P2", 1, 6000, 8, 20),
                },
                [PileTables.Spiral] = new[] { Sheet.Row("P1", 1, 18000, 12, 100), Sheet.Row("P2", 1, 12000, 10, 150) },
                [PileTables.Rings] = new[] { Sheet.Row("P1", 1, 18000, 20, 2000) },
            };
            await OpenRowsAsync(rows);
            using var session = Session();
            session.Type(1, session.Add(), "Type", "P4");
            Assert.Contains(_project.Edits.Current.Tables["PileTypes"].Rows, r => r["Type"].Text == "P4");
            var copies = ZonesFor("LongitudinalZones", "P4");
            Assert.Equal(2, copies.Length);
            Assert.Equal(CellValue.FromNumber(1), copies[0]["No."]);
            Assert.True(copies[1]["No."].IsBlank);
        }

        // A spiral length that holds the text "abc" is copied as blank while valid lengths are kept.
        [Fact]
        public async Task Add_leaves_a_refused_spiral_length_blank()
        {
            var example = Example.Rows();
            example[PileTables.Spiral][0][2] = "abc";
            await OpenRowsAsync(example);
            using var session = Session();
            session.Type(1, session.Add(), "Type", "P2");
            var rows = _project.Edits.Current.Tables["SpiralZones"].Rows;
            Assert.Equal(4, rows.Count);
            Assert.True(rows[2]["Length"].IsBlank);
            Assert.Equal(rows[1]["Length"], rows[3]["Length"]);
        }

        // Typing a unit with Bar projection refuses the text in the column's words and leaves the stored number unchanged.
        [Fact]
        public void Typing_a_projection_with_its_unit_warns_and_leaves_the_stored_number_unchanged()
        {
            Open();
            var settingsRow = _project.Edits.Current.Tables["Settings"].Rows.Single();
            Assert.Equal(EditStatus.Written, _project.Edits.Submit(new EditBatch("Projection")
                .Set("Settings", Ref(settingsRow), "Bar projection", CellValue.FromNumber(40))).Status);
            var record = Assert.IsType<RecordBody>(_pages.Body("settings"));
            using var session = new TableSession(_project.Edits, record.Table, new EditNumbers(), NumberFormatInfo.InvariantInfo, _project.Findings);
            TableAnswer answer = null;
            session.Answered += (_, a) => answer = a;
            var before = _project.Edits.Current;
            session.Type(1, Assert.Single(session.Rows), "Bar projection", "40d");
            Assert.Equal(CellState.Refused, answer.Became);
            Assert.Contains("Choose d or mm", answer.Reason);
            var cell = Cell(session, "Bar projection");
            Assert.Equal(CellState.Refused, cell.State);
            Assert.Contains("Choose d or mm", cell.Reason);
            Assert.Equal("40", cell.Held);
            Assert.Equal(CellValue.FromNumber(40), _project.Edits.Current.Tables["Settings"].Rows[0]["Bar projection"]);
            Assert.Same(before, _project.Edits.Current);
        }
    }
}
