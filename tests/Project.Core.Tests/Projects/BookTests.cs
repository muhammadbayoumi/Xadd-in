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
        private readonly OpenProject _project;
        private InMemoryTableStore _excel = new InMemoryTableStore(Sha256Hasher.Instance);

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
        private void Workbook(string types = Types, string zones = Zones, string piles = Piles)
        {
            _excel = new InMemoryTableStore(Sha256Hasher.Instance);
            foreach (TableContent table in Tables(types, zones, piles)) _excel.Add(table.TableId, table.ExcelName, table.HeaderRow, table.Headers, table.Rows);
        }

        private TableSchema Schema(string id) => _product.Format.Tables.First(t => t.TableId == id);

        private static string Rows(IEnumerable<IReadOnlyList<CellValue>> rows) => string.Join("; ", rows.Select(r => string.Join(" ", r.Select(c => c.IsBlank ? "_" : c.ToString()))));

        private string Excel(string id) => Rows(_excel.Read(Schema(id)).Snapshot.Rows.Select(r => Enumerable.Range(0, 3).Select(r.At).ToArray()));

        private string Here(string id) => Rows(_project.Tables.ContentOf(id).Rows);

        private void Cell(string id, string key, string header, object value) =>
            _excel.SetCell(id, _excel.Read(Schema(id)).Snapshot.Rows.Single(r => r.Key == key).SheetRow, header, value is string text ? CellValue.FromText(text) : CellValue.FromNumber(Convert.ToDouble(value)));

        private void Gone(string id, string key)
        {
            RowSnapshot row = _excel.Read(Schema(id)).Snapshot.Rows.Single(r => r.Key == key);
            _excel.DeleteRows(Schema(id), new[] { new RowRef(row.Key, row.SheetRow) });
        }

        private void Meets(string questions = null) => Assert.Equal(WriteOutcome.Written, _project.Meet(_excel, questions).Outcome);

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
            _excel.InsertRows(Schema("piles"), 2, new[] { new Dictionary<string, CellValue> { ["Mark"] = CellValue.FromText("K9"), ["Type"] = CellValue.FromText("P1") } });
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
            BookAnswer read = _project.Meet(new Refusing(_excel, "piles"), null);
            Assert.Equal((WriteOutcome.Busy, Schema("piles").DefaultName), (read.Outcome, read.Table));
            Assert.Equal(("P1 600 160; P2 700 200", false), (Here("types"), _project.HasBook));
        }

        // Excel answers Busy for one table.
        private sealed class Refusing : ITableStore
        {
            private readonly ITableStore _store;
            private readonly string _table;

            internal Refusing(ITableStore store, string table)
            {
                _store = store;
                _table = table;
            }

            public ReadResult Read(TableSchema schema) => schema.TableId == _table ? ReadResult.Fail(WriteOutcome.Busy, "A cell is being edited.") : _store.Read(schema);
            public WriteResult Write(TableSchema schema, IReadOnlyList<CellWrite> writes) => schema.TableId == _table ? WriteResult.Fail(WriteOutcome.Locked, "Locked.") : _store.Write(schema, writes);
            public WriteResult InsertRows(TableSchema schema, int position, IReadOnlyList<IReadOnlyDictionary<string, CellValue>> rows) => _store.InsertRows(schema, position, rows);
            public WriteResult DeleteRows(TableSchema schema, IReadOnlyList<RowRef> rows) => _store.DeleteRows(schema, rows);
        }

        [Fact]
        public void A_table_that_refuses_stops_the_rest_and_is_written_the_next_time()
        {
            Meets();
            _project.Set("types", "P1", "Pitch", 160);
            _project.Do(b => b.Set("zones", _project.Edits.Current.Tables["zones"].Rows.Select(r => new RowRef(r.Key, r.SheetRow)).First(), "Length", CellValue.FromNumber(11)));
            _project.Set("piles", "K1", "Level", -7);
            BookAnswer answer = _project.WriteTo(new Refusing(_excel, "zones"));
            Assert.Equal((WriteOutcome.Locked, Schema("zones").DefaultName), (answer.Outcome, answer.Table));
            Assert.Equal(("P1 600 160; P2 700 200", Zones, Piles), (Excel("types"), Excel("zones"), Excel("piles")));

            // What was written is not written again, though it was changed there since.
            Cell("types", "P1", "Pitch", 170);
            Meets();
            Assert.Equal("P1 600 170; P2 700 200", Here("types"));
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
            _project.BookSaved();
            Assert.Equal((ProjectState.Saved, false, _rig.Now), (_project.State, _project.HasUnsavedWork, _project.SavedAt));

            // It is closed, and somebody changes the file. The row that was deleted there stays deleted.
            _project.BookClosed();
            _rig.Files.Files[Rig.TowerA] = ProjectFileRead.Of(Tables("P1 600 160; P2 705 200", Zones, "K1 P1 -1; K2 P1 -2"), new string[0], new UnreadCell[0], null, null, false);
            _project.Set("types", "P1", "Pitch", 165);
            Assert.Equal(FileProblem.None, _rig.Projects.SaveAsync(_project).Result.Problem);
            _project.TakeIn();
            Assert.Equal(("P1 600 165; P2 705 200", "K1 P1 -1; K2 P1 -2"), (Here("types"), Here("piles")));
        }

        [Fact]
        public void What_was_typed_after_the_last_write_is_unsaved_though_the_program_saved()
        {
            Meets();
            Writes();
            _project.Set("types", "P1", "Pitch", 160);
            _project.BookSaved();
            Assert.Equal((ProjectState.UnsavedChanges, true), (_project.State, _project.HasUnsavedWork));
        }

        [Fact]
        public void A_table_that_is_gone_there_stays_here_and_is_told()
        {
            _excel.Remove("piles");
            JoinNote note = _project.Meet(_excel, null).News.Notes.Single();
            Assert.Equal((JoinNoteKind.TableGone, "piles", Piles), (note.Kind, note.TableId, Here("piles")));
        }

        [Fact]
        public void A_workbook_with_none_of_the_tables_is_no_workbook_of_the_project()
        {
            foreach (TableSchema schema in _product.Format.Tables) _excel.Remove(schema.TableId);
            Assert.Equal((WriteOutcome.Missing, false), (_project.Meet(_excel, null).Outcome, _project.HasBook));
        }

        // Both sides are changed at random, round after round: values, rows, names and the rows' order. After each round the workbook holds what the
        // project does, and nothing is left to take in. What the user wrote beside a pile, in a column of their own, stays beside it.
        [Fact]
        public void Random_histories_end_alike_on_both_sides_and_lose_no_note()
        {
            for (int seed = 0; seed < 250; seed++)
            {
                var random = new Random(seed);
                var rig = new Rig(new PileX(format: ProjectQuestionTests.Format));
                TableContent[] tables = Tables(Types, Zones, Piles);
                tables[2] = new TableContent("piles", tables[2].ExcelName, 4, new[] { "Mark", "Type", "Level", "Mine" }, tables[2].Rows.Select(r => r.Concat(new[] { CellValue.FromText("of " + r[0].Text) }).ToArray()));
                rig.Files.Files[Rig.TowerA] = ProjectFileRead.Of(tables, new string[0], new UnreadCell[0], null, null, false);
                OpenProject project = rig.Opened();
                var excel = new InMemoryTableStore(Sha256Hasher.Instance);
                foreach (TableContent table in tables) excel.Add(table.TableId, table.ExcelName, table.HeaderRow, table.Headers, table.Rows);
                TableSchema schema = ProjectQuestionTests.Format.Tables[2], types = ProjectQuestionTests.Format.Tables[0];
                List<RowSnapshot> There(TableSchema of) => excel.Read(of).Snapshot.Rows.ToList();
                int next = 10;
                for (int round = 0; round < 4; round++)
                {
                    for (int i = random.Next(3); i > 0; i--)
                    {
                        List<RowSnapshot> rows = There(schema);
                        RowSnapshot row = rows.Count == 0 ? null : rows[random.Next(rows.Count)];
                        int kind = random.Next(5);
                        if (kind == 0 || row == null) excel.InsertRows(schema, random.Next(rows.Count + 1), new[] { new Dictionary<string, CellValue> { ["Mark"] = CellValue.FromText("K" + ++next), ["Type"] = CellValue.FromText("P1"), ["Mine"] = CellValue.FromText("of K" + next) } });
                        else if (kind == 1) excel.DeleteRows(schema, new[] { new RowRef(row.Key, row.SheetRow) });
                        else if (kind == 2 && rows.Count > 1) excel.MoveRow("piles", row.SheetRow, rows[random.Next(rows.Count)].SheetRow);
                        else if (kind == 3) excel.SetCell("types", There(types)[random.Next(There(types).Count)].SheetRow, "Pitch", CellValue.FromNumber(random.Next(100, 110)));
                        else excel.SetCell("piles", row.SheetRow, "Level", CellValue.FromNumber(-random.Next(100)));
                    }
                    for (int i = random.Next(3); i > 0; i--)
                    {
                        TableSnapshot rows = project.Edits.Current.Tables["piles"];
                        RowSnapshot row = rows.Rows.Count == 0 ? null : rows.Rows[random.Next(rows.Rows.Count)];
                        int kind = random.Next(4);
                        if (kind == 0 || row == null) project.Do(b => b.InsertRow("piles", random.Next(rows.BodyRowCount + 1), new Dictionary<string, CellValue> { ["Mark"] = CellValue.FromText("K" + ++next), ["Type"] = CellValue.FromText("P2") }));
                        else if (kind == 1) project.Do(b => b.DeleteRow("piles", new RowRef(row.Key, row.SheetRow)));
                        else if (kind == 2) project.Set("types", project.Edits.Current.Tables["types"].Rows[0].Key, "Pitch", random.Next(200, 210));
                        else project.Set("piles", row.Key, "Level", -random.Next(100, 200));
                    }
                    HashSet<string> noted = new HashSet<string>(There(schema).Where(r => !r["Mine"].IsBlank).Select(r => r.Key));
                    Assert.Equal(WriteOutcome.Written, project.Meet(excel, null).Outcome);
                    BookAnswer written = project.WriteTo(excel);
                    Assert.True(written.Outcome == WriteOutcome.Written, $"Seed {seed}, round {round}: {written.Outcome} {written.Table} {written.Detail}");
                    foreach (TableSchema of in ProjectQuestionTests.Format.Tables)
                    {
                        string here = Rows(project.Tables.ContentOf(of.TableId).Rows), there = Rows(There(of).Select(r => Enumerable.Range(0, project.Tables.ContentOf(of.TableId).Headers.Count).Select(r.At).ToArray()));
                        Assert.True(here == there, $"Seed {seed}, round {round}, {of.TableId}:\n{here}\n{there}");
                    }

                    // One that was deleted there and changed here is back with its note. One made here has none.
                    Assert.All(There(schema), r => Assert.True(r["Mine"].ToString() == "of " + r.Key || (r["Mine"].IsBlank && !noted.Contains(r.Key)), $"Seed {seed}, round {round}: {r.Key} has the note '{r["Mine"]}'."));
                    Assert.Null(project.Meet(excel, project.QuestionsForBook).News);
                }
            }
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
