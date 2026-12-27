using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.projects;
using Platform.Tests.Editing;
using Xunit;

namespace Platform.Tests.ProjectList
{
    /// <summary>
    /// A project and a workbook of it that is open in a spreadsheet program (#1956, sections 4.1 and 4.3): what is changed there comes in, what is
    /// changed here goes out, and each version is compared with its own. The workbook is a store in memory, as Excel's is one of cells.
    /// </summary>
    public class BookTests
    {
        private const string Types = "P1 600 150; P2 700 200", Zones = "P1 1 10; P1 2 20; P2 1 30", Piles = "K1 P1 -1; K2 P1 -2; K3 P2 -3";

        private readonly PileX _product = new PileX(format: ProjectQuestionTests.Format);
        private readonly Rig _rig;
        private OpenProject _project;
        private ExcelLike _excel;

        public BookTests()
        {
            _rig = new Rig(_product);
            _rig.Files.Files[Rig.TowerA] = ProjectFileRead.Of(Tables(Types, Zones, Piles), new string[0], new UnreadCell[0], null, null, false);
            _project = _rig.Opened();
            Workbook();
        }

        private static TableContent[] Tables(string types, string zones, string piles) => new[]
        {
            ProjectJoinTests.Table("types", types, "Type", "Diameter", "Pitch"), ProjectJoinTests.Table("zones", zones, "Type", "No.", "Length"), ProjectJoinTests.Table("piles", piles, "Mark", "Type", "Level"),
        };

        // Excel opens the workbook with this in it.
        private void Workbook(string types = Types, string zones = Zones, string piles = Piles) => _excel = new ExcelLike(_product.Format, Tables(types, zones, piles));

        private TableSchema Schema(string id) => _product.Format.Tables.First(t => t.TableId == id);

        private static string Rows(IEnumerable<IReadOnlyList<CellValue>> rows) => string.Join("; ", rows.Select(r => string.Join(" ", r.Select(c => c.IsBlank ? "_" : c.ToString()))));

        private string Excel(string id) => Rows(_excel.Rows(id).Select(r => Enumerable.Range(0, _project.Tables.ContentOf(id).Headers.Count).Select(r.At).ToArray()));

        private string Here(string id) => Rows(_project.Tables.ContentOf(id).Rows.Where(r => r.Any(c => !c.IsBlank)));

        private void Cell(string id, string key, string header, object value) => _excel.Type(id, key, header, value);

        private void Gone(string id, string key) => _excel.Deletes(id, _excel.Rows(id).FindIndex(r => r.Key == key));

        private void InHere(string id, int row, string header, object value) =>
            _project.Do(b => b.Set(id, new RowRef(_project.Edits.Current.Tables[id].Rows[row].Key, _project.Edits.Current.Tables[id].Rows[row].SheetRow), header, CellValue.FromNumber(Convert.ToDouble(value))));

        private void GoneHere(string id, int row) => _project.Do(b => b.DeleteRow(id, new RowRef(_project.Edits.Current.Tables[id].Rows[row].Key, _project.Edits.Current.Tables[id].Rows[row].SheetRow)));

        // A project and its workbook whose piles have a column of the user's own.
        private void WithNotes(string[] headers, params CellValue[][] piles)
        {
            TableContent[] tables = Tables(Types, Zones, Piles);
            tables[2] = new TableContent("piles", tables[2].ExcelName, 4, headers, piles);
            _rig.Projects.Close(_project);
            _rig.Files.Files[Rig.TowerA] = ProjectFileRead.Of(tables, new string[0], new UnreadCell[0], null, null, false);
            _project = _rig.Opened();
            _excel = new ExcelLike(_product.Format, tables);
        }

        private static CellValue[] Pile(string mark, double level, string note) => new[] { mark == null ? CellValue.Empty : CellValue.FromText(mark), CellValue.FromText("P1"), CellValue.FromNumber(level), CellValue.FromText(note) };

        private static readonly string[] Noted = { "Mark", "Type", "Level", "Mine" };

        private void Meets(string questions = null) => Assert.Equal(WriteOutcome.Written, _project.Meet(_excel, questions).Outcome);

        // Excel saves the workbook to the project's file. The window looks at the workbook, and reads the file.
        private void Saves()
        {
            _rig.Files.Files[Rig.TowerA] = ProjectFileRead.Of(_product.Format.Tables.Select(t => _excel.Read(t).Found ? OpenProject.ContentOf(_excel.Read(t).Snapshot) : _product.Format.Starting(t)).ToList(),
                _product.Format.Tables.Where(t => !_excel.Read(t).Found).Select(t => t.TableId).ToList(), new UnreadCell[0], null, _project.QuestionsForBook, false);
            _project.BookSaved(new MadeUpFiles.Version(_rig.Files.Files[Rig.TowerA], ++_versions), _project.Meet(_excel, _project.QuestionsForBook).Outcome == WriteOutcome.Written);
        }

        private int _versions = 100;

        private void Writes() => Assert.Equal(WriteOutcome.Written, _project.WriteTo(_excel).Outcome);

        [Fact]
        public void What_was_changed_here_goes_into_the_cells_and_what_was_changed_there_comes_in()
        {
            _project.Set("types", "P1", "Pitch", 160);
            Cell("types", "P2", "Diameter", 710);
            Cell("piles", "K3", "Level", -9);
            ProjectNews news = _project.Meet(_excel, null).News;
            Assert.Equal(new[] { ("types", 1), ("piles", 1) }, news.Arrivals.Select(a => (a.TableId, a.Changed)));
            Assert.Equal(("P1 600 160; P2 710 200", "K1 P1 -1; K2 P1 -2; K3 P2 -9"), (Here("types"), Here("piles")));
            Assert.Equal("P1 600 150; P2 710 200", Excel("types"));

            Writes();
            Assert.Equal((Here("types"), Here("zones"), Here("piles")), (Excel("types"), Excel("zones"), Excel("piles")));

            // The file is as it was, so the project is not saved.
            Assert.Equal((ProjectState.UnsavedChanges, 0), (_project.State, _rig.Files.Saves.Count));
            Assert.Null(_project.Meet(_excel, null).News);
        }

        [Fact]
        public void A_value_that_came_and_was_changed_back_here_is_the_windows_change()
        {
            Cell("types", "P2", "Diameter", 710);
            Meets();
            _project.Set("types", "P2", "Diameter", 700);
            Meets();
            Assert.Equal("P1 600 150; P2 700 200", Here("types"));
            Writes();
            Assert.Equal("P1 600 150; P2 700 200", Excel("types"));
        }

        [Fact]
        public void The_same_cell_on_both_sides_is_the_workbooks_and_is_told()
        {
            Meets();
            _project.Set("types", "P2", "Diameter", 720);
            Cell("types", "P2", "Diameter", 710);
            JoinNote note = _project.Meet(_excel, null).News.Notes.Single();
            Assert.Equal((JoinNoteKind.CellsTaken, 720d, 710d), (note.Kind, note.Cells.Single().Here.Number, note.Cells.Single().There.Number));
            Assert.Equal("P1 600 150; P2 710 200", Here("types"));
        }

        [Fact]
        public void Rows_come_and_go_on_both_sides()
        {
            Meets();
            _project.Do(b => b.DeleteRow("piles", _project.Row("piles", "K1")));
            _project.Do(b => b.InsertRow("piles", 0, new Dictionary<string, CellValue> { ["Mark"] = CellValue.FromText("K0"), ["Type"] = CellValue.FromText("P2") }));
            Gone("piles", "K2");
            _excel.Adds("piles", 2, ("Mark", CellValue.FromText("K9")), ("Type", CellValue.FromText("P1")));
            Meets();
            Assert.Equal(new[] { "K0", "K3", "K9" }, _project.Edits.Current.Tables["piles"].Rows.Select(r => r.Key).OrderBy(k => k));
            Writes();
            Assert.Equal(Here("piles"), Excel("piles"));
        }

        [Fact]
        public void A_rename_here_goes_into_the_cells_of_its_own_row()
        {
            Meets();
            _project.Rename("P2", "P9");
            Cell("types", "P2", "Diameter", 710);
            Meets();
            Assert.Equal("P1 600 150; P9 710 200", Here("types"));
            Writes();
            Assert.Equal(("P1 600 150; P9 710 200", Here("piles")), (Excel("types"), Excel("piles")));

            // Its row is the one it was, with whatever the user gave it: none came and none went.
            Assert.Equal(new[] { "write types 1" }, _excel.Calls);
            Assert.Null(_project.Meet(_excel, null).News);
        }

        [Fact]
        public void A_type_that_is_gone_there_and_was_changed_here_is_kept_and_asked_about()
        {
            Meets();
            _project.Set("types", "P2", "Diameter", 720);
            Cell("types", "P2", "Type", "P9");
            Meets();
            ProjectQuestion question = _project.Questions.Single();
            Assert.Equal(("P2", "P9"), (question.Key, question.News.Single()));
            Writes();
            Assert.Equal(Here("types"), Excel("types"));
            string asked = _project.QuestionsForBook;
            Assert.NotNull(asked);
            _project.WroteQuestions();

            // The workbook holds the question too, so it is asked once.
            Meets(asked);
            Assert.Single(_project.Questions);
        }

        [Fact]
        public void A_busy_program_changes_nothing()
        {
            _project.Set("types", "P1", "Pitch", 160);
            Cell("types", "P2", "Diameter", 710);
            _excel.BusyTable = "piles";
            BookAnswer read = _project.Meet(_excel, null);
            Assert.Equal((WriteOutcome.Busy, Schema("piles").DefaultName), (read.Outcome, read.Table));
            Assert.Equal(("P1 600 160; P2 700 200", false), (Here("types"), _project.HasBook));
        }

        [Fact]
        public void A_table_that_refuses_stops_the_rest_and_is_written_the_next_time()
        {
            Meets();
            _project.Set("types", "P1", "Pitch", 160);
            _project.Do(b => b.Set("zones", _project.Edits.Current.Tables["zones"].Rows.Select(r => new RowRef(r.Key, r.SheetRow)).First(), "Length", CellValue.FromNumber(11)));
            _project.Set("piles", "K1", "Level", -7);
            _excel.RefuseAt = 2;
            _excel.Refusal = WriteOutcome.Locked;
            BookAnswer answer = _project.WriteTo(_excel);
            Assert.Equal((WriteOutcome.Locked, Schema("zones").DefaultName), (answer.Outcome, answer.Table));
            Assert.Equal(("P1 600 160; P2 700 200", Zones, Piles), (Excel("types"), Excel("zones"), Excel("piles")));

            // What was written is known to be there: the user puts the old value back, and that is their change.
            Cell("types", "P1", "Pitch", 150);
            Assert.DoesNotContain(_project.Meet(_excel, null).News.Notes, n => n.Kind == JoinNoteKind.CellsTaken);
            Assert.Equal("P1 600 150; P2 700 200", Here("types"));
            Writes();
            Assert.Equal((Here("types"), Here("zones"), Here("piles")), (Excel("types"), Excel("zones"), Excel("piles")));
        }

        [Fact]
        public void A_workbook_that_was_closed_unsaved_takes_nothing_from_the_project_and_is_compared_with_the_file_again()
        {
            _project.Set("types", "P1", "Pitch", 160);
            Meets();
            Writes();
            _project.BookClosed();
            Assert.Equal(("P1 600 160; P2 700 200", ProjectState.UnsavedChanges), (Here("types"), _project.State));

            // It is opened again, as the file has it.
            Workbook();
            Assert.Null(_project.Meet(_excel, null).News);
            Assert.Equal("P1 600 160; P2 700 200", Here("types"));
            Writes();
            Assert.Equal("P1 600 160; P2 700 200", Excel("types"));
        }

        [Fact]
        public void A_workbook_that_the_program_saved_is_the_file_from_then_on()
        {
            _project.Set("types", "P1", "Pitch", 160);
            Gone("piles", "K3");
            Meets();
            Writes();
            _rig.Now = _rig.Now.AddMinutes(5);
            Saves();
            Assert.Equal((ProjectState.Saved, false, _rig.Now), (_project.State, _project.HasUnsavedWork, _project.SavedAt));

            // It is closed, and somebody changes the file, and puts K3 in it again: a new one, since the file had none.
            _project.BookClosed();
            _rig.Files.Files[Rig.TowerA] = ProjectFileRead.Of(Tables("P1 600 160; P2 705 200", Zones, "K1 P1 -1; K2 P1 -2; K3 P2 -3"), new string[0], new UnreadCell[0], null, null, false);
            _project.Set("types", "P1", "Pitch", 165);
            Assert.Equal(FileProblem.None, _rig.Projects.SaveAsync(_project).Result.Problem);
            _project.TakeIn();
            Assert.Equal(("P1 600 165; P2 705 200", "K1 P1 -1; K2 P1 -2; K3 P2 -3"), (Here("types"), Here("piles")));
        }

        [Fact]
        public void What_was_typed_after_the_last_write_is_unsaved_though_the_program_saved()
        {
            Meets();
            Writes();
            _project.Set("types", "P1", "Pitch", 160);
            Saves();
            Assert.Equal((ProjectState.UnsavedChanges, true), (_project.State, _project.HasUnsavedWork));
        }

        [Fact]
        public void A_table_that_is_gone_there_stays_here_and_is_told()
        {
            _excel.Removes("piles");
            JoinNote note = _project.Meet(_excel, null).News.Notes.Single();
            Assert.Equal((JoinNoteKind.TableGone, "piles", Piles), (note.Kind, note.TableId, Here("piles")));

            // Told once. It cannot be written there, and a save of that workbook does not save it.
            Assert.Null(_project.Meet(_excel, null).News);
            BookAnswer written = _project.WriteTo(_excel);
            Assert.Equal((WriteOutcome.Missing, Schema("piles").DefaultName), (written.Outcome, written.Table));
            Saves();
            Assert.Equal((ProjectState.UnsavedChanges, true), (_project.State, _project.HasUnsavedWork));
        }

        // ---- Rows that no name tells apart, and what the user wrote beside them

        [Theory]
        [InlineData("K1")]
        [InlineData(null)]
        public void Of_two_piles_of_one_mark_or_none_each_keeps_its_own_note(string mark)
        {
            // Also where the one that stays gets the very level of the one that went.
            foreach (int level in new[] { -5, -1 })
            {
                WithNotes(Noted, Pile(mark, -1, "North"), Pile(mark, -2, "South"), Pile("K7", -3, "East"));
                Meets();
                int east = _excel.Numbers("piles")[2];
                GoneHere("piles", 0);
                InHere("piles", 0, "Level", level);
                Meets();
                Writes();
                string wanted = (mark ?? "_") + " P1 " + level + " South; K7 P1 -3 East";
                Assert.Equal((wanted, wanted, east), (Excel("piles"), Here("piles"), _excel.Numbers("piles")[1]));
            }
        }

        // The note came from the workbook, which was closed unsaved then. The project has it still, and the workbook gets it back.
        [Fact]
        public void A_note_that_came_from_a_workbook_that_was_closed_unsaved_is_not_lost()
        {
            CellValue[] pile = Pile("K1", -1, "North");
            WithNotes(Noted, pile);
            Meets();
            Cell("piles", "K1", "Mine", "007");
            Meets();
            _project.BookClosed();
            _excel = new ExcelLike(_product.Format, Tables(Types, Zones, "").Take(2).Concat(new[] { new TableContent("piles", "PileX_piles", 4, Noted, new[] { pile }) }));
            Meets();
            Writes();
            Assert.Equal(("K1 P1 -1 007", "K1 P1 -1 007"), (Here("piles"), Excel("piles")));
            Assert.Equal(CellValue.FromText("007"), _excel.Rows("piles")[0]["Mine"]);
        }

        [Fact]
        public void A_new_type_with_a_renamed_ones_old_name_and_values_does_not_take_its_row()
        {
            Meets();
            int row = _excel.Numbers("types")[1];
            _project.Rename("P2", "P9");
            _project.Do(b => b.InsertRow("types", 2, new Dictionary<string, CellValue> { ["Type"] = CellValue.FromText("P2"), ["Diameter"] = CellValue.FromNumber(700), ["Pitch"] = CellValue.FromNumber(200) }));
            Meets();
            Writes();
            Assert.Equal(("P1 600 150; P9 700 200; P2 700 200", row), (Excel("types"), _excel.Numbers("types")[1]));
        }

        [Fact]
        public void A_blank_row_that_the_user_left_in_a_table_stays_and_stops_nothing()
        {
            Workbook(piles: "K1 P1 -1; _ _ _; K2 P1 -2; K3 P2 -3; _ _ _");
            int[] blanks = { _excel.Numbers("piles")[1], _excel.Numbers("piles")[4] };
            _project.Set("piles", "K1", "Level", -7);
            Cell("piles", "K2", "Level", -8);
            Meets();
            _project.Do(b => b.InsertRow("piles", _project.Edits.Current.Tables["piles"].BodyRowCount, new Dictionary<string, CellValue> { ["Mark"] = CellValue.FromText("K4") }));
            Meets();
            Writes();
            Assert.Equal("K1 P1 -7; K2 P1 -8; K3 P2 -3; K4 _ _", Excel("piles"));
            Assert.All(blanks, b => Assert.Contains(b, _excel.Numbers("piles")));
            Assert.Null(_project.Meet(_excel, null).News);
            Saves();
            Assert.Equal((ProjectState.Saved, false), (_project.State, _project.HasUnsavedWork));
        }

        [Fact]
        public void A_pile_with_no_mark_is_not_taken_for_a_blank_row()
        {
            Workbook(piles: Piles + "; _ _ _");
            Meets();
            _project.Do(b => b.InsertRow("piles", 3, new Dictionary<string, CellValue> { ["Type"] = CellValue.FromText("P1"), ["Level"] = CellValue.FromNumber(-4) }));
            Meets();
            Writes();
            Assert.Equal(Piles + "; _ P1 -4", Excel("piles"));
            Assert.Null(_project.Meet(_excel, null).News);
        }

        [Fact]
        public void A_row_that_comes_back_keeps_its_text_as_text()
        {
            WithNotes(new[] { "Mark", "Type", "Level", "Mine", "" }, Pile("K1", -1, "007").Concat(new[] { CellValue.FromText("1-01") }).ToArray(), Pile("K2", -2, "b").Concat(new[] { CellValue.Empty }).ToArray());
            Meets();
            _excel.Deletes("piles", 0);
            InHere("piles", 0, "Level", -7);
            Meets();
            var seen = new Seeing(_excel);
            Assert.Equal(WriteOutcome.Written, _project.WriteTo(seen).Outcome);
            RowCells row = Assert.IsType<RowCells>(seen.Came.Single());
            Assert.Equal(("007", "1-01"), (row["Mine"].Text, row.Nameless.Single().Value.Text));
        }

        // What a row that comes is given as, which Excel's store goes by: a RowCells has each text written as text.
        private sealed class Seeing : ITableStore
        {
            private readonly ITableStore _store;
            internal readonly List<IReadOnlyDictionary<string, CellValue>> Came = new List<IReadOnlyDictionary<string, CellValue>>();
            internal Seeing(ITableStore store) => _store = store;
            public ReadResult Read(TableSchema schema) => _store.Read(schema);
            public WriteResult Write(TableSchema schema, IReadOnlyList<CellWrite> writes) => _store.Write(schema, writes);
            public WriteResult DeleteRows(TableSchema schema, IReadOnlyList<RowRef> rows) => _store.DeleteRows(schema, rows);

            public WriteResult InsertRows(TableSchema schema, int position, IReadOnlyList<IReadOnlyDictionary<string, CellValue>> rows)
            {
                Came.AddRange(rows);
                return _store.InsertRows(schema, position, rows);
            }
        }

        // ---- What Excel does by itself

        [Fact]
        public void A_formulas_value_that_is_one_bit_off_is_not_written_over()
        {
            Cell("piles", "K1", "Level", 1d / 3);
            Meets();
            Writes();
            Cell("piles", "K1", "Level", BitConverter.Int64BitsToDouble(BitConverter.DoubleToInt64Bits(1d / 3) + 1));
            _excel.Calls.Clear();
            Meets();
            Writes();
            Assert.Empty(_excel.Calls);
            Saves();
            Assert.Equal((ProjectState.Saved, false), (_project.State, _project.HasUnsavedWork));
        }

        [Fact]
        public void A_column_that_fills_itself_is_the_users_and_brings_no_deleted_pile_back()
        {
            WithNotes(Noted, Pile("K1", -1, "10"));
            _excel.Formula = ("piles", "Mine", r => CellValue.FromText((r["Level"].Number * -10).ToString()));
            Meets();
            _project.Do(b => b.InsertRow("piles", 1, new Dictionary<string, CellValue> { ["Mark"] = CellValue.FromText("K2"), ["Level"] = CellValue.FromNumber(-2) }));
            Meets();
            Writes();
            Assert.Null(_project.Meet(_excel, null).News);
            Assert.Equal(("K1 P1 -1 10; K2 _ -2 20", "K1 P1 -1 10; K2 _ -2 20"), (Here("piles"), Excel("piles")));

            GoneHere("piles", 1);
            Assert.Null(_project.Meet(_excel, null).News);
            Writes();
            Assert.Equal(("K1 P1 -1 10", "K1 P1 -1 10"), (Here("piles"), Excel("piles")));
        }

        // The same, where the next call is refused, Excel cannot be read, and the pile is deleted here before anyone looks again.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_filled_pile_that_is_deleted_here_before_the_next_look_stays_deleted(bool isRefused)
        {
            WithNotes(Noted, Pile("K1", -1, "10"));
            _excel.Formula = ("piles", "Mine", r => CellValue.FromText("filled"));
            Meets();
            _project.Do(b => b.InsertRow("piles", 1, new Dictionary<string, CellValue> { ["Mark"] = CellValue.FromText("K2"), ["Level"] = CellValue.FromNumber(-2) }));
            _project.Set("piles", "K1", "Level", -10);
            Meets();
            if (isRefused) _excel.RefuseAt = 2;
            _project.WriteTo(_excel);
            GoneHere("piles", 1);
            _excel.BusyTable = "piles";
            Assert.Equal(WriteOutcome.Busy, _project.Meet(_excel, null).Outcome);
            _excel.BusyTable = null;
            Assert.Null(_project.Meet(_excel, null).News);
            Writes();
            Assert.Equal(("K1 P1 -10 10", "K1 P1 -10 10"), (Here("piles"), Excel("piles")));
        }

        // A new pile with no mark has no name to find it by.
        [Fact]
        public void A_filled_pile_with_no_mark_is_written_once_and_is_saved()
        {
            WithNotes(Noted, Pile("K1", -1, "10"));
            _excel.Formula = ("piles", "Mine", r => CellValue.FromText("filled"));
            Meets();
            _project.Do(b => b.InsertRow("piles", 1, new Dictionary<string, CellValue> { ["Type"] = CellValue.FromText("P1"), ["Level"] = CellValue.FromNumber(-2) }));
            Meets();
            Writes();
            Assert.Null(_project.Meet(_excel, null).News);
            _excel.Calls.Clear();
            Writes();
            Assert.Empty(_excel.Calls);
            Assert.Equal(("K1 P1 -1 10; _ P1 -2 filled", "K1 P1 -1 10; _ P1 -2 filled"), (Here("piles"), Excel("piles")));
            Saves();
            Assert.Equal(ProjectState.Saved, _project.State);
        }

        // A formula of the user's in a product's column: what it gives is news.
        [Fact]
        public void A_products_column_that_fills_itself_is_told()
        {
            _excel.Formula = ("piles", "Level", r => CellValue.FromNumber(-50));
            Meets();
            _project.Do(b => b.InsertRow("piles", 3, new Dictionary<string, CellValue> { ["Mark"] = CellValue.FromText("K4") }));
            Meets();
            Writes();
            Assert.Equal(("piles", 1), (_project.Meet(_excel, null).News.Arrivals.Single().TableId, 1));
            Assert.Equal(Piles + "; K4 _ -50", Here("piles"));
        }

        // ---- A refusal in the middle of one table: which call is refused, and what the user does before the next try

        [Fact]
        public void A_write_that_stopped_anywhere_loses_no_pile_and_brings_none_back()
        {
            for (int call = 1; call <= 3; call++)
            for (int done = 0; done <= 8; done++)
            foreach (bool isBusyAfter in new[] { false, true })
            {
                Workbook();
                _project.BookClosed();
                while (_project.Edits.CanUndo) _project.Edits.Undo();
                Meets();
                GoneHere("piles", 0);
                GoneHere("piles", 0);
                _project.Do(b => b.InsertRow("piles", 0, new Dictionary<string, CellValue> { ["Mark"] = CellValue.FromText("K4"), ["Type"] = CellValue.FromText("P2") }).InsertRow("piles", 0, new Dictionary<string, CellValue> { ["Mark"] = CellValue.FromText("K5"), ["Level"] = CellValue.FromNumber(-5) }));
                _project.Set("piles", "K3", "Level", -30);
                _project.Set("piles", "K3", "Type", "P1");
                string wanted = Here("piles");
                Meets();
                _excel.RefuseAt = call;
                _excel.Done = done;
                BookAnswer answer = _project.WriteTo(_excel);
                Assert.Equal((WriteOutcome.Busy, Schema("piles").DefaultName), (answer.Outcome, answer.Table));
                if (isBusyAfter)
                {
                    _excel.BusyTable = "piles";
                    Assert.Equal(WriteOutcome.Busy, _project.Meet(_excel, null).Outcome);
                    _excel.BusyTable = null;
                }
                string where = $"call {call}, {done} done: ";
                ProjectNews news = _project.Meet(_excel, null).News;
                Assert.True(news == null, where + "news");
                Assert.Equal(where + wanted, where + Here("piles"));
                Writes();
                Assert.Equal(where + wanted, where + Excel("piles"));
                Assert.Null(_project.Meet(_excel, null).News);
            }
        }

        // The user, or a macro of theirs, changes a cell in the very moment that a call is refused. That is their change.
        [Fact]
        public void What_was_changed_there_as_a_call_was_refused_is_no_part_of_ours()
        {
            Meets();
            _project.Do(b => b.InsertRow("piles", 3, new Dictionary<string, CellValue> { ["Mark"] = CellValue.FromText("K4") }));
            Meets();
            _excel.RefuseAt = 1;
            _excel.Refusing = () => Cell("piles", "K1", "Level", -7);
            Assert.Equal(WriteOutcome.Busy, _project.WriteTo(_excel).Outcome);
            Assert.Equal(1, _project.Meet(_excel, null).News.Arrivals.Single().Changed);
            Writes();
            Assert.Equal(("K1 P1 -7; K2 P1 -2; K3 P2 -3; K4 _ _", Here("piles")), (Excel("piles"), Excel("piles")));
        }

        // The first of two cells was written. The user puts the old value back there, and that is their change.
        [Fact]
        public void A_cell_that_was_written_before_the_refusal_is_known()
        {
            Meets();
            _project.Set("types", "P1", "Diameter", 610);
            _project.Set("types", "P2", "Pitch", 210);
            Meets();
            _excel.RefuseAt = 1;
            _excel.Done = 1;
            _project.WriteTo(_excel);
            Assert.Equal("P1 610 150; P2 700 200", Excel("types"));
            Meets();
            Cell("types", "P1", "Diameter", 600);
            Meets();
            Writes();
            Assert.Equal(("P1 600 150; P2 700 210", "P1 600 150; P2 700 210"), (Here("types"), Excel("types")));
        }

        // Mark and level were to change, and only the mark did.
        [Fact]
        public void A_rename_that_was_written_by_half_is_one_pile_still()
        {
            Meets();
            _project.Rename("K1", "K9", "piles");
            _project.Set("piles", "K9", "Level", -2);
            Meets();
            _excel.RefuseAt = 1;
            _excel.Done = 1;
            _project.WriteTo(_excel);
            Assert.StartsWith("K9 P1 -1", Excel("piles"));
            Assert.Null(_project.Meet(_excel, null).News);
            Writes();
            Assert.Equal(("K9 P1 -2; K2 P1 -2; K3 P2 -3", Here("piles")), (Excel("piles"), Excel("piles")));
        }

        // The note stands after an empty column, so Excel writes it by itself: refused before that, the window has it still.
        [Fact]
        public void A_row_that_comes_back_by_half_does_not_take_the_note_from_the_window()
        {
            WithNotes(Noted, Pile("K1", -1, "North"), Pile("K2", -2, "x"));
            Meets();
            _excel.Deletes("piles", 0);
            InHere("piles", 0, "Level", -7);
            Meets();
            _excel.RefuseAt = 1;
            _excel.Done = 4;
            _project.WriteTo(_excel);
            Meets();
            Assert.Contains("K1 P1 -7 North", Here("piles"));
            Writes();
            Assert.Contains("K1 P1 -7 North", Excel("piles"));
        }

        [Fact]
        public void Two_piles_that_move_are_both_there_after_one_went_and_the_other_did_not()
        {
            Workbook(piles: "K1 P1 -1; K2 P1 -2; K3 P2 -3; K4 P1 -4");
            Meets();
            foreach (string mark in new[] { "K1", "K2" }) _project.Do(b => b.DeleteRow("piles", _project.Row("piles", mark)));
            _project.Do(b => b.InsertRow("piles", 2, new Dictionary<string, CellValue> { ["Mark"] = CellValue.FromText("K1"), ["Type"] = CellValue.FromText("P1"), ["Level"] = CellValue.FromNumber(-1) }));
            _project.Do(b => b.InsertRow("piles", 3, new Dictionary<string, CellValue> { ["Mark"] = CellValue.FromText("K2"), ["Type"] = CellValue.FromText("P1"), ["Level"] = CellValue.FromNumber(-2) }));
            Meets();
            string wanted = "K3 P2 -3; K4 P1 -4; K1 P1 -1; K2 P1 -2";
            Assert.Equal(wanted, Here("piles"));
            _excel.RefuseAt = 1;
            _excel.Done = 1;
            _project.WriteTo(_excel);
            Meets();
            Assert.Equal(wanted, Here("piles"));
            Writes();
            Assert.Equal(wanted, Excel("piles"));
        }

        [Fact]
        public void A_store_that_throws_leaves_what_it_did_to_the_next_look()
        {
            Meets();
            _project.Do(b => b.InsertRow("piles", 3, new Dictionary<string, CellValue> { ["Mark"] = CellValue.FromText("K4") }));
            _project.Set("piles", "K1", "Level", -7);
            Meets();
            _excel.RefuseAt = 2;
            _excel.Refusing = () => throw new InvalidOperationException("Gone.");
            Assert.Throws<InvalidOperationException>(() => _project.WriteTo(_excel));
            Assert.Throws<InvalidOperationException>(() => _project.WriteTo(_excel));
            _project.Do(b => b.DeleteRow("piles", _project.Row("piles", "K4")));
            Assert.Null(_project.Meet(_excel, null).News);
            Writes();
            Assert.Equal("K1 P1 -7; K2 P1 -2; K3 P2 -3", Excel("piles"));
        }

        [Fact]
        public void A_new_pile_that_was_written_before_a_refusal_and_deleted_here_since_stays_deleted()
        {
            Meets();
            _project.Do(b => b.InsertRow("piles", 3, new Dictionary<string, CellValue> { ["Mark"] = CellValue.FromText("K4") }));
            _project.Set("piles", "K1", "Level", -10);
            Meets();
            _excel.RefuseAt = 2;
            Assert.Equal(WriteOutcome.Busy, _project.WriteTo(_excel).Outcome);
            Assert.Equal(Piles + "; K4 _ _", Excel("piles"));
            _project.Do(b => b.DeleteRow("piles", _project.Row("piles", "K4")));
            Meets();
            Writes();
            Assert.Equal(("K1 P1 -10; K2 P1 -2; K3 P2 -3", Here("piles")), (Excel("piles"), Excel("piles")));
        }

        // The window's order goes over by a row that goes and comes again. Refused between the two, it is no row that the user deleted there.
        [Fact]
        public void A_pile_that_is_on_its_way_to_another_place_is_not_lost()
        {
            Meets();
            GoneHere("piles", 0);
            _project.Do(b => b.InsertRow("piles", 2, new Dictionary<string, CellValue> { ["Mark"] = CellValue.FromText("K1"), ["Type"] = CellValue.FromText("P1"), ["Level"] = CellValue.FromNumber(-1) }));
            Assert.Equal("K2 P1 -2; K3 P2 -3; K1 P1 -1", Here("piles"));
            _excel.RefuseAt = 2;
            _project.WriteTo(_excel);
            Meets();
            Writes();
            Assert.Equal(("K2 P1 -2; K3 P2 -3; K1 P1 -1", "K2 P1 -2; K3 P2 -3; K1 P1 -1"), (Here("piles"), Excel("piles")));
        }

        // ---- What Excel saved, and the file

        [Fact]
        public void What_was_typed_and_saved_there_between_two_looks_is_what_the_file_holds()
        {
            Meets();
            Cell("types", "P1", "Pitch", 160);
            Saves();
            Assert.Equal(("P1 600 160; P2 700 200", ProjectState.Saved), (Here("types"), _project.State));

            // It is changed back here: the file holds 160.
            _project.Set("types", "P1", "Pitch", 150);
            Assert.Equal((ProjectState.UnsavedChanges, true), (_project.State, _project.HasUnsavedWork));
        }

        // Excel is busy as it has saved 160. The next look brings that, and the user changes it back: the file has 160 still.
        [Fact]
        public void A_save_there_that_could_not_be_looked_at_is_known_after_the_next_look()
        {
            Meets();
            Cell("types", "P1", "Pitch", 160);
            ProjectFileRead file = ProjectFileRead.Of(Tables("P1 600 160; P2 700 200", Zones, Piles), new string[0], new UnreadCell[0], null, null, false);
            _excel.BusyTable = "zones";
            _project.BookSaved(new MadeUpFiles.Version(file, 7), _project.Meet(_excel, null).Outcome == WriteOutcome.Written);
            Assert.Equal(("P1 600 150; P2 700 200", (DateTimeOffset?)null), (Here("types"), _project.SavedAt));

            _excel.BusyTable = null;
            Meets();
            Assert.Equal(("P1 600 160; P2 700 200", ProjectState.Saved), (Here("types"), _project.State));
            _project.Set("types", "P1", "Pitch", 150);
            Assert.Equal(ProjectState.UnsavedChanges, _project.State);
        }

        // P2 came from the workbook alone and was renamed here. The file's P2 is another one, which somebody added there.
        [Fact]
        public void A_type_that_only_the_workbook_brought_is_not_the_files_of_its_name()
        {
            Workbook("P1 600 150; P2 700 200; P3 800 1");
            Meets();
            _project.Rename("P3", "P9");
            _project.BookClosed();
            _rig.Files.Files[Rig.TowerA] = ProjectFileRead.Of(Tables("P1 600 150; P2 700 200; P3 900 2", Zones, Piles), new string[0], new UnreadCell[0], null, null, false);
            Assert.Equal(FileProblem.None, _rig.Projects.SaveAsync(_project).Result.Problem);
            _project.TakeIn();
            Assert.Equal(new[] { "P1 600 150", "P2 700 200", "P3 900 2", "P9 800 1" }, Here("types").Split(new[] { "; " }, StringSplitOptions.None).OrderBy(r => r));
        }

        [Fact]
        public void What_came_from_the_workbook_is_kept_for_the_day_the_program_ends()
        {
            Cell("types", "P1", "Pitch", 160);
            Meets();
            _project.BookClosed();
            _rig.CopyTimePasses();
            Assert.Equal(160, _rig.Copies.Kept.Values.Single().Content.Tables[0].Rows[0][2].Number);
        }

        [Fact]
        public void An_answer_to_a_question_holds_until_the_workbook_has_it()
        {
            Meets();
            _project.Set("types", "P2", "Diameter", 720);
            Cell("types", "P2", "Type", "P9");
            Meets();
            Writes();
            string asked = _project.QuestionsForBook;
            _project.WroteQuestions();
            _project.Keep(_project.Questions.Single());

            // The workbook asks still, since the answer was not written.
            Meets(asked);
            Assert.Empty(_project.Questions);
            Assert.Null(_project.QuestionsForBook);
        }

        [Fact]
        public void A_name_given_here_is_known_after_a_look_that_brought_nothing()
        {
            _project.Rename("P2", "P9");
            _project.Do(b => b.DeleteRow("types", _project.Row("types", "P9")));
            Assert.Null(_project.Meet(_excel, null).News);
            Assert.Equal(EditStatus.Written, _project.Edits.Undo().Status);
            Cell("types", "P2", "Diameter", 710);
            Meets();
            Assert.Equal("P1 600 150; P9 710 200", Here("types"));
        }

        [Fact]
        public void A_workbook_with_none_of_the_tables_is_no_workbook_of_the_project()
        {
            foreach (TableSchema schema in _product.Format.Tables) _excel.Removes(schema.TableId);
            Assert.Equal((WriteOutcome.Missing, false), (_project.Meet(_excel, null).Outcome, _project.HasBook));
        }

        // Both sides are changed at random, round after round: values, rows, names, marks that repeat, blank rows and the rows' order; and now and then a
        // call is refused. Each pile there has a note of its own, so the test knows which one it is, whatever its mark. After each round both hold the
        // same, no note is beside another row, and one that nobody deleted is there.
        [Fact]
        public void Random_histories_end_alike_on_both_sides_and_lose_no_pile()
        {
            for (int seed = 0; seed < 300; seed++)
            {
                var random = new Random(seed);
                WithNotes(Noted, Enumerable.Range(1, 4).Select(i => Pile("K" + (seed % 3 == 0 ? (i + 1) / 2 : i), -i, "n" + i)).ToArray());
                int next = 10;
                for (int round = 0; round < 4; round++)
                {
                    string Where() => $"Seed {seed}, round {round}";
                    var gone = new HashSet<string>();
                    void ChangesHere()
                    {
                        for (int i = random.Next(3); i > 0; i--)
                        {
                            IReadOnlyList<RowSnapshot> here = _project.Edits.Current.Tables["piles"].Rows;
                            int row = here.Count == 0 ? -1 : random.Next(here.Count), kind = random.Next(6);
                            if (kind == 0 || row < 0) _project.Do(b => b.InsertRow("piles", random.Next(_project.Edits.Current.Tables["piles"].BodyRowCount + 1), new Dictionary<string, CellValue> { ["Mark"] = CellValue.FromText("K" + ++next), ["Type"] = CellValue.FromText("P2") }));
                            else if (kind == 1) { gone.Add(here[row]["Mine"].ToString()); GoneHere("piles", row); }
                            else if (kind == 2) InHere("types", random.Next(2), "Pitch", random.Next(200, 210));
                            else if (kind == 3) _project.Rename(_project.Edits.Current.Tables["types"].Rows[1].Key, "R" + ++next);
                            else if (kind == 4) InHere("zones", random.Next(3), "Length", random.Next(10, 19));
                            else InHere("piles", row, "Level", -random.Next(1, 5));
                        }
                    }

                    Dictionary<int, string> notes = _excel.Numbers("piles").Zip(_excel.Read(Schema("piles")).Snapshot.BodyRowCount == 0 ? new string[0] : NotesThere(), (n, note) => (n, note)).ToDictionary(p => p.n, p => p.note);
                    HashSet<string> before = new HashSet<string>(notes.Values.Where(n => n.Length > 0));
                    for (int i = random.Next(3); i > 0; i--)
                    {
                        string[] there = NotesThere();
                        int[] filled = Enumerable.Range(0, there.Length).Where(r => there[r].Length > 0).ToArray();
                        int row = filled.Length == 0 ? -1 : filled[random.Next(filled.Length)], kind = random.Next(7);
                        if (kind == 0 || row < 0) _excel.Adds("piles", random.Next(there.Length + 1), ("Mark", CellValue.FromText("K" + (seed % 3 == 0 ? random.Next(1, 4) : ++next))), ("Type", CellValue.FromText("P1")), ("Mine", CellValue.FromText("n" + ++next)));
                        else if (kind == 1) { gone.Add(there[row]); _excel.Deletes("piles", row); }
                        else if (kind == 2) _excel.Moves("piles", row, random.Next(there.Length));
                        else if (kind == 3) _excel.Type("types", random.Next(2), "Pitch", CellValue.FromNumber(random.Next(100, 110)));
                        else if (kind == 4) _excel.Adds("piles", random.Next(there.Length + 1));
                        else if (kind == 5) _excel.Type("zones", random.Next(3), "Length", CellValue.FromNumber(random.Next(1, 9)));
                        else _excel.Type("piles", row, "Level", CellValue.FromNumber(-random.Next(1, 5)));
                    }
                    ChangesHere();
                    Assert.Equal(WriteOutcome.Written, _project.Meet(_excel, _project.QuestionsForBook).Outcome);
                    if (random.Next(3) == 0)
                    {
                        _excel.RefuseAt = random.Next(1, 4);
                        _excel.Done = random.Next(6);
                        _project.WriteTo(_excel);
                        _excel.RefuseAt = 0;

                        // The user goes on here, and nobody touches the workbook: the next look brings nothing, and takes nothing away.
                        ChangesHere();
                        string mine = Here("types") + " | " + Here("zones") + " | " + Here("piles");
                        Assert.True(_project.Meet(_excel, _project.QuestionsForBook).News == null, Where() + ": a refusal is news.");
                        Assert.True(mine == Here("types") + " | " + Here("zones") + " | " + Here("piles"), $"{Where()}:\n{mine}\n{Here("types")} | {Here("zones")} | {Here("piles")}");
                    }
                    BookAnswer written = _project.WriteTo(_excel);
                    Assert.True(written.Outcome == WriteOutcome.Written, $"{Where()}: {written.Outcome} {written.Table} {written.Detail}");
                    foreach (string id in new[] { "types", "zones", "piles" }) Assert.True(Here(id) == Excel(id), $"{Where()}, {id}:\n{Here(id)}\n{Excel(id)}");
                    string[] now = NotesThere();
                    foreach ((int number, string note) in _excel.Numbers("piles").Zip(now, (n, note) => (n, note)))
                        Assert.True(!notes.TryGetValue(number, out string was) || was == note, $"{Where()}: a row has the note '{note}' and had '{was}'.");
                    Assert.True(before.Where(n => !gone.Contains(n)).All(now.Contains), $"{Where()}: a pile that nobody deleted is gone. {string.Join(" ", before)} - {string.Join(" ", gone)} -> {string.Join(" ", now)}");
                    Assert.True(_project.Meet(_excel, _project.QuestionsForBook).News == null, Where() + ": something is left to take in.");
                    if (random.Next(4) != 0) continue;
                    Saves();
                    Assert.True(_project.State == ProjectState.Saved && !_project.HasUnsavedWork, Where() + ": it is saved.");
                }
            }
        }

        // The note of each row there, blank rows too.
        private string[] NotesThere()
        {
            TableSnapshot table = _excel.Read(Schema("piles")).Snapshot;
            return Enumerable.Range(table.HeaderRow + 1, table.BodyRowCount).Select(r => table.Rows.FirstOrDefault(row => row.SheetRow == r)?["Mine"].ToString() ?? "").ToArray();
        }

        [Fact]
        public void A_pile_that_both_sides_added_is_one()
        {
            Meets();
            _project.Do(b => b.InsertRow("piles", 3, new Dictionary<string, CellValue> { ["Mark"] = CellValue.FromText("K4"), ["Level"] = CellValue.FromNumber(-4) }));
            _excel.Adds("piles", 3, ("Mark", CellValue.FromText("K4")), ("Type", CellValue.FromText("P1")));
            Meets();
            Writes();
            Assert.Equal((Piles + "; K4 P1 -4", Piles + "; K4 P1 -4"), (Here("piles"), Excel("piles")));
        }

        // A zone put in at the top gives the others another number, and each keeps its length and its row's own things.
        [Fact]
        public void Zones_that_were_numbered_again_here_are_written_as_they_are()
        {
            Meets();
            _project.Do(b => b.InsertRow("zones", 0, new Dictionary<string, CellValue> { ["Type"] = CellValue.FromText("P1"), ["No."] = CellValue.FromNumber(3), ["Length"] = CellValue.FromNumber(5) }));
            foreach ((int row, int no) in new[] { (2, 13), (1, 12), (0, 11), (2, 3), (1, 2), (0, 1) }) InHere("zones", row, "No.", no);
            Assert.Equal("P1 1 5; P1 2 10; P1 3 20; P2 1 30", Here("zones"));
            Meets();
            Writes();
            Assert.Equal(("P1 1 5; P1 2 10; P1 3 20; P2 1 30", (ProjectNews)null), (Excel("zones"), _project.Meet(_excel, null).News));
        }

        [Fact]
        public void Two_projects_know_each_its_own_workbook()
        {
            _rig.Files.Files[Rig.Ramp] = ProjectFileRead.Of(Tables(Types, Zones, Piles), new string[0], new UnreadCell[0], null, null, false);
            OpenProject ramp = _rig.Opened(Rig.Ramp);
            var other = new ExcelLike(_product.Format, Tables(Types, Zones, Piles));
            Meets();
            Assert.Equal(WriteOutcome.Written, ramp.Meet(other, null).Outcome);
            ramp.Set("types", "P1", "Pitch", 111);
            _project.Set("types", "P1", "Pitch", 160);
            _excel.RefuseAt = 1;
            _project.WriteTo(_excel);
            _project.BookClosed();
            other.Type("types", "P2", "Pitch", 222);
            Assert.Equal(1, ramp.Meet(other, null).News.Arrivals.Single().Changed);
            Assert.Equal(WriteOutcome.Written, ramp.WriteTo(other).Outcome);
            Assert.Equal((111d, 222d, 150d), (other.Rows("types")[0]["Pitch"].Number, other.Rows("types")[1]["Pitch"].Number, _excel.Rows("types")[0]["Pitch"].Number));
        }

        // K1 was renamed here and the write of it stopped. A save onto the file, which another program had changed, joins that before anyone looks at the
        // workbook again.
        [Fact]
        public void A_save_between_a_refusal_and_the_next_look_keeps_the_names()
        {
            Meets();
            _project.Rename("K1", "K9", "piles");
            _project.Do(b => b.InsertRow("piles", 3, new Dictionary<string, CellValue> { ["Mark"] = CellValue.FromText("K4") }));
            Meets();
            _excel.RefuseAt = 2;
            Assert.Equal(WriteOutcome.Busy, _project.WriteTo(_excel).Outcome);
            _project.Rename("K4", "K5", "piles");
            _rig.Files.Files[Rig.TowerA] = ProjectFileRead.Of(Tables("P1 610 150; P2 700 200", Zones, Piles), new string[0], new UnreadCell[0], null, null, false);
            Assert.Equal(FileProblem.None, _rig.Projects.SaveAsync(_project).Result.Problem);
            string wanted = "K9 P1 -1; K2 P1 -2; K3 P2 -3; K5 _ _";
            Assert.Null(_project.Meet(_excel, null).News);
            Assert.Equal(("P1 610 150; P2 700 200", wanted), (Here("types"), Here("piles")));
            Writes();
            Assert.Equal(wanted, Excel("piles"));
        }

        [Fact]
        public void A_save_to_the_file_and_the_workbook_are_two_ways()
        {
            Meets();
            _project.Set("types", "P1", "Pitch", 160);
            _rig.Files.Files[Rig.TowerA] = ProjectFileRead.Of(Tables("P1 610 150; P2 700 200", Zones, Piles), new string[0], new UnreadCell[0], null, null, false);
            Assert.Equal(FileProblem.None, _rig.Projects.SaveAsync(_project).Result.Problem);
            Cell("types", "P2", "Pitch", 210);
            Meets();
            Assert.Equal("P1 610 160; P2 700 210", Here("types"));
            Writes();
            Assert.Equal("P1 610 160; P2 700 210", Excel("types"));
        }
    }
}
