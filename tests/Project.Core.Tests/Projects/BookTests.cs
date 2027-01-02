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

        [Fact]
        public void ProjectDataFollowsUndoAndTheOtherProgramsChangeWins()
        {
            const string ours = "<data xmlns='urn:mbi:project' version='1'/>";
            const string theirs = "<data xmlns='urn:mbi:project' version='2'/>";
            Assert.Null(_project.ProjectData);
            _project.ReplaceData("Add", ours);
            Assert.True(_project.HasUnsavedWork);
            Assert.Equal(ours, _project.Unsaved().Content.ProjectData);
            Assert.DoesNotContain(ours, _project.Mark);
            _project.Edits.Undo();
            Assert.False(_project.HasUnsavedWork);
            _project.Edits.Redo();
            Assert.Equal(ours, _project.ProjectData);
            Assert.Equal(WriteOutcome.Written, _project.Meet(_excel, null, theirs).Outcome);
            Assert.Equal(theirs, _project.ProjectData);
        }

        private sealed class DataBook : IOpenBook, IBookData
        {
            public string Data;
            public string Path => Rig.TowerA;
            public IReadOnlyCollection<string> TableNames => Array.Empty<string>();
            public ITableStore Cells { get; set; }
            public WriteResult ReadQuestions(out string value) { value = null; return WriteResult.Written; }
            public WriteResult WriteQuestions(string value) => WriteResult.Written;
            public WriteResult ReadData(out string value) { value = Data; return WriteResult.Written; }
            public WriteResult WriteData(string value, string name) { Data = value; return WriteResult.Written; }
            public WriteResult CanSave() => WriteResult.Written;
            public WriteResult Saved;
            public WriteResult Save() => Saved ?? throw new NotSupportedException();
            public string WriteResults(ProjectFileResults results) => null;
            public void Show(string name) => throw new NotSupportedException();
        }

        [Fact]
        public async System.Threading.Tasks.Task ProjectDataGoesToTheBookAndSaveAs()
        {
            var book = new DataBook { Cells = _excel };
            const string data = "<data xmlns='urn:mbi:project'/>";
            _project.ReplaceData("Add", data);
            Assert.Equal(WriteOutcome.Written, _project.GiveTo(book).Outcome);
            Assert.Equal(data, book.Data);
            Assert.False(_project.IsAheadOfBook);
            Assert.True(_project.HasUnsavedWork);
            var saved = await _rig.Projects.SaveAsAsync(_project, Rig.TowerA + ".xlsx", false);
            Assert.Equal(FileProblem.None, saved.Problem);
            Assert.Equal(data, saved.Version.Content.ProjectData);
            Assert.False(_project.HasUnsavedWork);
        }

        [Fact]
        public void ProjectDataDamageCannotBeWrittenToTheBook()
        {
            var book = new DataBook { Cells = _excel, Data = string.Empty };
            var answer = _project.GiveTo(book);
            Assert.Equal(WriteOutcome.Failed, answer.Outcome);
            Assert.Equal(ProjectDocument.Damaged(_project.Product.Format.DataName), answer.Detail);
            Assert.Equal(string.Empty, book.Data);
        }

        [Fact]
        public void ProjectDataFormattingInExcelDoesNotDisplaceAnEdit()
        {
            const string xml = "<data xmlns='urn:mbi:project' version='1'/>";
            var book = new DataBook { Cells = _excel, Data = xml };
            _project.LookAt(book);
            _project.ReplaceData("Remove", null);
            book.Data = "<?xml version='1.0'?>\r\n<data xmlns=\"urn:mbi:project\" version=\"1\" />";
            Assert.Equal(WriteOutcome.Written, _project.GiveTo(book).Outcome);
            Assert.Null(book.Data);
        }

        [Fact]
        public async System.Threading.Tasks.Task ProjectDataConcurrentDiskSaveUsesTheOtherChange()
        {
            const string theirs = "<data xmlns='urn:mbi:project' version='3'/>";
            _project.ReplaceData("Add", "<data xmlns='urn:mbi:project' version='1'/>");
            _rig.Files.Files[Rig.TowerA] = ProjectFileRead.Of(Tables(Types, Zones, Piles), new string[0],
                new UnreadCell[0], null, null, false, projectData: theirs);
            var result = await _rig.Projects.SaveAsync(_project);
            Assert.Equal(FileProblem.None, result.Problem);
            Assert.Equal(theirs, result.Version.Content.ProjectData);
            Assert.Single(_project.TakeIn().Notes);
            Assert.Equal(theirs, _project.ProjectData);
            Assert.False(_project.HasUnsavedWork);
        }

        [Fact]
        public void ProjectDataUndoDoesNotOverwriteAnIncomingReplacement()
        {
            const string theirs = "<data xmlns='urn:mbi:project' version='2'/>";
            _project.ReplaceData("Add", "<data xmlns='urn:mbi:project' version='1'/>");
            _project.Meet(_excel, null, theirs);
            _project.Edits.Undo();
            Assert.Equal(theirs, _project.ProjectData);
        }

#if NET8_0_OR_GREATER
        [Fact]
        public void ProjectDataRepeatedLookReusesTheWorkbookSpelling()
        {
            var bytes = new byte[65536];
            var xml = "<data xmlns='urn:mbi:project'>" + string.Concat(Enumerable.Repeat("<party>" +
                string.Concat(Enumerable.Repeat("<image>" + Convert.ToBase64String(bytes) + "</image>", 3)) + "</party>", 6)) + "</data>";
            var book = new DataBook { Cells = _excel, Data = xml };
            _project.LookAt(book);
            book.Data = "<?xml version='1.0'?>" + xml;
            _project.LookAt(book);
            long start = GC.GetAllocatedBytesForCurrentThread();
            _project.LookAt(book);
            long allocated = GC.GetAllocatedBytesForCurrentThread() - start;
            Assert.True(allocated < xml.Length);
        }
#endif

        [Theory]
        [InlineData(null)]
        [InlineData("<data xmlns='urn:mbi:project'/>")]
        public void ProjectDataCanReplaceUnreadableParts(string replacement)
        {
            var book = new DataBook { Cells = _excel, Data = string.Empty };
            Assert.Equal(WriteOutcome.Failed, _project.GiveTo(book).Outcome);
            _project.ReplaceData("Repair", replacement);
            Assert.Equal(WriteOutcome.Written, _project.GiveTo(book).Outcome);
            Assert.Equal(replacement, book.Data);
            Assert.Equal(replacement, _project.ProjectData);
        }

        [Fact]
        public void ProjectDataUnreadableFileStaysRefusedWhenExcelDropsThePart()
        {
            _project.Meet(_excel, null, string.Empty);
            var book = new DataBook { Cells = _excel };
            _project.LookAt(book);
            Assert.Equal(WriteOutcome.Failed, _project.GiveTo(book).Outcome);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("<data xmlns='urn:mbi:project'/>")]
        public void ProjectDataRepairRemovesAllDuplicateDocuments(string replacement)
        {
            var documents = new List<string> { "first", "second", "third" };
            ProjectDocument.Replace(documents.ToArray(), replacement == null ? (Func<string>)null : () => { documents.Add(replacement); return replacement; }, d => documents.Remove(d));
            if (replacement == null) Assert.Empty(documents);
            else Assert.Equal(replacement, Assert.Single(documents));
        }

        [Fact]
        public void ProjectDataARefusedDocumentLeavesTheOldOne()
        {
            var documents = new List<string> { "old" };
            Assert.Throws<InvalidOperationException>(() => ProjectDocument.Replace<string>(documents.ToArray(), () => throw new InvalidOperationException(), d => documents.Remove(d)));
            Assert.Equal(new[] { "old" }, documents);
            Assert.Throws<InvalidOperationException>(() => ProjectDocument.Replace(documents.ToArray(), () => { documents.Add("new"); return "new"; },
                d => { if (d == "old") throw new InvalidOperationException(); documents.Remove(d); }));
            Assert.Equal(new[] { "old" }, documents);
        }

        [Fact]
        public void ProjectDataAloneChangesWhatASaveWouldWrite()
        {
            string before = _project.Mark;
            _project.ReplaceData("Add", "<data xmlns='urn:mbi:project'/>");
            Assert.NotEqual(before, _project.Mark);
        }

        private sealed class SeenFile : FileVersion { public SeenFile(ProjectFileRead content) : base(content) { } }

        [Fact]
        public void ProjectDataAFileWithoutItIsNotSaved()
        {
            const string data = "<data xmlns='urn:mbi:project'/>";
            _project.ReplaceData("Add", data);
            var book = new DataBook { Cells = _excel, Saved = WriteResult.WrittenUnseen };
            Assert.Equal(WriteOutcome.Written, _project.SaveIn(book, out _).Outcome);
            FileVersion File(string held) => new SeenFile(ProjectFileRead.Of(Tables(Types, Zones, Piles), new string[0], new UnreadCell[0], null, null, false, projectData: held));
            Assert.True(_project.IsNotSaved(File(null)));
            Assert.False(_project.IsNotSaved(File(data)));
        }

        [Fact]
        public void ProjectDataNoConflictWhenOnlyTheOtherSideChangedOrBothAgree()
        {
            const string xml = "<data xmlns='urn:mbi:project'/>";
            Assert.Null(_project.Meet(_excel, null, xml).News);
            _project.ReplaceData("Remove", null);
            Assert.Null(_project.Meet(_excel, null, null).News);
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
        private void WithNotes(string[] headers, params CellValue[][] piles) => WithNotes(false, headers, piles);

        // isOld: made before the product had a pitch and a length.
        private void WithNotes(bool isOld, string[] headers, params CellValue[][] piles)
        {
            TableContent[] tables = Tables(Types, Zones, Piles);
            if (isOld)
            {
                tables[0] = ProjectJoinTests.Table("types", "P1 600; P2 700", "Type", "Diameter");
                tables[1] = ProjectJoinTests.Table("zones", "P1 1; P1 2; P2 1", "Type", "No.");
            }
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
        private void Saves(bool isRead = true)
        {
            _rig.Files.Files[Rig.TowerA] = ProjectFileRead.Of(_product.Format.Tables.Select(t => _excel.Read(t).Found ? OpenProject.ContentOf(_excel.Read(t).Snapshot) : _product.Format.Starting(t)).ToList(),
                _product.Format.Tables.Where(t => !_excel.Read(t).Found).Select(t => t.TableId).ToList(), new UnreadCell[0], null, _asked, false, _product.Format.Tables.SelectMany(t => _excel.Formulas(t.TableId)).ToList());
            if (isRead) Meets(_asked);
            _project.BookSaved(new MadeUpFiles.Version(_rig.Files.Files[Rig.TowerA], ++_versions), isRead);
        }

        private int _versions = 100;

        // The questions in the workbook.
        private string _asked;

        // As the window does it: the questions go in once every table is written.
        private BookAnswer WritesAll()
        {
            BookAnswer answer = _project.WriteTo(_excel);
            if (answer.Outcome != WriteOutcome.Written) return answer;
            _asked = _project.QuestionsForBook;
            _project.WroteQuestions();
            return answer;
        }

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
            Assert.Equal((WriteOutcome.Busy, "piles"), (read.Outcome, read.TableId));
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
            Assert.Equal((WriteOutcome.Locked, "zones"), (answer.Outcome, answer.TableId));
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
            Assert.Equal((WriteOutcome.Missing, "piles"), (written.Outcome, written.TableId));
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

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_value_that_is_one_bit_off_is_not_written_over(bool isFormula)
        {
            Cell("piles", "K1", "Level", 1d / 3);
            Meets();
            Writes();
            if (isFormula) _excel.Works("piles", "K1", "Level", r => CellValue.FromNumber(BitConverter.Int64BitsToDouble(BitConverter.DoubleToInt64Bits(1d / 3) + 1)));
            else Cell("piles", "K1", "Level", BitConverter.Int64BitsToDouble(BitConverter.DoubleToInt64Bits(1d / 3) + 1));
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
            BusyAfter(true, "piles");
            _project.WriteTo(_excel);
            GoneHere("piles", 1);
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
            JoinArrival came = _project.WriteTo(_excel).News.Arrivals.Single();
            Assert.Equal(("piles", 0, 0, 1), (came.TableId, came.Added, came.Deleted, came.Changed));
            Assert.Equal(Piles + "; K4 _ -50", Here("piles"));
        }

        // The user's own column is worked out again from a cell that is written here. That is no change of theirs: the pile that is deleted here then stays
        // deleted.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_formula_beside_a_pile_that_gives_something_else_brings_no_deleted_pile_back(bool isBusyAfter)
        {
            WithNotes(new[] { "Mark", "Type", "Level", "Mine" }, Pile("K1", -1, "-2"), Pile("K2", -2, "-4"));
            foreach (string key in new[] { "K1", "K2" }) _excel.Works("piles", key, "Mine", Twice);
            Meets();
            _project.Set("piles", "K1", "Level", -10);
            Meets();
            BusyAfter(isBusyAfter, "piles");
            Assert.Null(_project.WriteTo(_excel).News);
            if (!isBusyAfter) Assert.Equal("K1 P1 -10 -20; K2 P1 -2 -4", Here("piles"));
            _excel.BusyTable = null;
            GoneHere("piles", 0);
            Assert.Null(_project.Meet(_excel, null).News);
            Writes();
            Assert.Equal(("K2 P1 -2 -4", "K2 P1 -2 -4"), (Here("piles"), Excel("piles")));
        }

        // The workbook is written, and where the look after that is refused, that is the answer.
        private void Writes(bool isBusyAfter) => Assert.Equal(isBusyAfter ? WriteOutcome.Busy : WriteOutcome.Written, _project.WriteTo(_excel).Outcome);

        // From the next call on that goes through, or is refused, the table cannot be read.
        private void BusyAfter(bool isBusy, string tableId)
        {
            _excel.Went = _excel.Refusing = () =>
            {
                if (isBusy) _excel.BusyTable = tableId;
                _excel.Went = _excel.Refusing = () => { };
            };
        }

        // The workbook has all that the window wrote, new pile and changed one. Whatever the user does there then is the user's, also where Excel could not
        // be read right after the write.
        [Theory]
        [InlineData("deletes", "K1 P1 -10; K2 P1 -2; K3 P2 -3")]
        [InlineData("renames", "K1 P1 -10; K2 P1 -2; K3 P2 -3; K9 P2 -4")]
        [InlineData("clears", "K1 P1 -10; K2 P1 -2; K3 P2 -3; K4 P2 _")]
        [InlineData("puts back", "K1 P1 -1; K2 P1 -2; K3 P2 -3; K4 P2 -4")]
        [InlineData("sorts", "K4 P2 -4; K1 P1 -10; K2 P1 -2; K3 P2 -3")]
        public void What_the_user_does_there_after_a_write_stands(string does, string wanted)
        {
            foreach (bool isBusyAfter in new[] { false, true })
            {
                Workbook();
                _rig.Projects.Close(_project);
                _project = _rig.Opened();
                Meets();
                _project.Set("piles", "K1", "Level", -10);
                _project.Do(b => b.InsertRow("piles", 3, new Dictionary<string, CellValue> { ["Mark"] = CellValue.FromText("K4"), ["Type"] = CellValue.FromText("P2"), ["Level"] = CellValue.FromNumber(-4) }));
                Meets();
                BusyAfter(isBusyAfter, "piles");
                Writes(isBusyAfter);
                _excel.BusyTable = null;
                if (does == "deletes") _excel.Deletes("piles", 3);
                else if (does == "renames") Name("piles", 3, "K9");
                else if (does == "clears") _excel.Type("piles", 3, "Level", CellValue.Empty);
                else if (does == "puts back") Cell("piles", "K1", "Level", -1);
                else _excel.Moves("piles", 3, 0);
                Meets();
                Writes();
                Assert.Equal((wanted, wanted), (Here("piles"), Excel("piles")));
            }
        }

        private void Name(string tableId, int row, string name) => _excel.Type(tableId, row, "Mark", CellValue.FromText(name));

        // A new pile with no mark gets one there: typed by the user, or worked out by a formula.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_new_pile_that_gets_its_mark_there_is_one_pile(bool isFormula)
        {
            if (isFormula) _excel.Formula = ("piles", "Mark", r => CellValue.FromText("K4"));
            Meets();
            _project.Do(b => b.InsertRow("piles", 3, new Dictionary<string, CellValue> { ["Type"] = CellValue.FromText("P1"), ["Level"] = CellValue.FromNumber(-4) }));
            Meets();
            Writes();
            if (!isFormula) Name("piles", 3, "K4");
            Meets();
            _excel.Calls.Clear();
            Writes();
            Assert.Empty(_excel.Calls);
            Assert.Equal((Piles + "; K4 P1 -4", Piles + "; K4 P1 -4"), (Here("piles"), Excel("piles")));
        }

        // The formula gave -50 where the pile came blank, Excel could not be read, and -8 is typed here. Excel's is used, and the window says so.
        [Fact]
        public void What_a_formula_gave_goes_over_nothing_that_was_typed_here_without_a_word()
        {
            _excel.Formula = ("piles", "Level", r => CellValue.FromNumber(-50));
            Meets();
            _project.Do(b => b.InsertRow("piles", 3, new Dictionary<string, CellValue> { ["Mark"] = CellValue.FromText("K4") }));
            Meets();
            BusyAfter(true, "piles");
            Writes(true);
            _excel.BusyTable = null;
            _project.Set("piles", "K4", "Level", -8);
            Assert.Null(_project.Meet(_excel, null).News);
            JoinNote note = _project.WriteTo(_excel).News.Notes.Single();
            Assert.Equal((JoinNoteKind.FormulaStands, -8d, -50d), (note.Kind, note.Cells.Single().Here.Number, note.Cells.Single().There.Number));
        }

        // The new pile has no mark, the formula beside it gave something, Excel could not be read, and something else is changed here.
        [Fact]
        public void A_filled_pile_with_no_mark_stays_one_after_a_refused_look()
        {
            WithNotes(Noted, Pile("K1", -1, "10"));
            _excel.Formula = ("piles", "Mine", r => CellValue.FromText("filled"));
            Meets();
            _project.Do(b => b.InsertRow("piles", 1, new Dictionary<string, CellValue> { ["Type"] = CellValue.FromText("P1"), ["Level"] = CellValue.FromNumber(-2) }));
            Meets();
            BusyAfter(true, "piles");
            Writes(true);
            _excel.BusyTable = null;
            _project.Set("piles", "K1", "Level", -7);
            Meets();
            Writes();
            Assert.Equal(("K1 P1 -7 10; _ P1 -2 filled", "K1 P1 -7 10; _ P1 -2 filled"), (Here("piles"), Excel("piles")));
        }

        [Fact]
        public void A_blank_row_of_the_window_is_no_row_for_the_workbook()
        {
            Meets();
            _project.Do(b => b.InsertRow("piles", 1, new Dictionary<string, CellValue>()));
            Meets();
            _excel.Calls.Clear();
            Writes();
            Assert.Equal((0, 3), (_excel.Calls.Count, _excel.Numbers("piles").Count));
        }

        // No formula is in the table, so what stands in a cell that came blank was typed.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_note_that_is_typed_beside_a_new_pile_is_the_users(bool isBusyAfter)
        {
            WithNotes(Noted, Pile("K1", -1, "North"));
            Meets();
            _project.Do(b => b.InsertRow("piles", 1, new Dictionary<string, CellValue> { ["Mark"] = CellValue.FromText("K2"), ["Type"] = CellValue.FromText("P1") }));
            Meets();
            BusyAfter(isBusyAfter, "piles");
            Writes(isBusyAfter);
            _excel.BusyTable = null;
            Cell("piles", "K2", "Mine", "South");
            GoneHere("piles", 1);
            Assert.Equal(JoinNoteKind.KeptGoneHere, _project.Meet(_excel, null).News.Notes.Single().Kind);
            Writes();
            Assert.Equal(("K1 P1 -1 North; K2 P1 _ South", "K1 P1 -1 North; K2 P1 _ South"), (Here("piles"), Excel("piles")));
        }

        // A cell that came blank: -7 is typed there and -8 here. Excel's is used, and the window says what was typed.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_cell_that_came_blank_and_is_typed_on_both_sides_is_excels(bool isBusyAfter)
        {
            Meets();
            _project.Do(b => b.InsertRow("piles", 3, new Dictionary<string, CellValue> { ["Mark"] = CellValue.FromText("K4") }));
            Meets();
            BusyAfter(isBusyAfter, "piles");
            Writes(isBusyAfter);
            _excel.BusyTable = null;
            Cell("piles", "K4", "Level", -7);
            _project.Set("piles", "K4", "Level", -8);
            JoinNote note = _project.Meet(_excel, null).News.Notes.Single();
            Assert.Equal((JoinNoteKind.CellsTaken, -8d, -7d), (note.Kind, note.Cells.Single().Here.Number, note.Cells.Single().There.Number));
            Assert.Equal(Piles + "; K4 _ -7", Here("piles"));
        }

        // The cell that is refused holds a third value by then.
        [Fact]
        public void A_value_that_came_as_the_write_was_refused_is_excels()
        {
            Meets();
            _project.Set("types", "P1", "Diameter", 610);
            Meets();
            _excel.RefuseAt = 1;
            _excel.Refusing = () => Cell("types", "P1", "Diameter", 620);
            JoinNote note = _project.WriteTo(_excel).News.Notes.Single();
            Assert.Equal((JoinNoteKind.CellsTaken, 610d, 620d), (note.Kind, note.Cells.Single().Here.Number, note.Cells.Single().There.Number));
            Assert.Equal("P1 620 150; P2 700 200", Here("types"));
        }

        // The write stopped after K1, and Excel could not be read. The user puts K1 back here, and sorts the piles there.
        [Fact]
        public void Piles_that_were_sorted_there_after_a_refusal_are_told_apart()
        {
            Workbook(piles: "K1 P1 -1; K2 P1 -2");
            Meets();
            _project.Set("piles", "K1", "Level", -10);
            _project.Set("piles", "K2", "Level", -20);
            Meets();
            _excel.RefuseAt = 1;
            _excel.Done = 1;
            BusyAfter(true, "piles");
            Assert.Equal(WriteOutcome.Busy, _project.WriteTo(_excel).Outcome);
            _excel.BusyTable = null;
            _project.Set("piles", "K1", "Level", -1);
            _excel.Moves("piles", 1, 0);
            Assert.Equal("K2 P1 -2; K1 P1 -10", Excel("piles"));
            Meets();
            Writes();
            Assert.Equal(("K2 P1 -20; K1 P1 -1", "K2 P1 -20; K1 P1 -1"), (Here("piles"), Excel("piles")));
        }

        // 610 was written before the refusal, and the user types beside it and puts a column in. The window puts 600 back, and that is its change.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_row_that_was_changed_there_as_well_is_found_by_its_name(bool hasNewColumn)
        {
            Meets();
            _project.Set("types", "P1", "Diameter", 610);
            _project.Set("types", "P2", "Pitch", 210);
            Meets();
            _excel.RefuseAt = 1;
            _excel.Done = 1;
            BusyAfter(true, "types");
            _project.WriteTo(_excel);
            _excel.BusyTable = null;
            _project.Set("types", "P1", "Diameter", 600);
            Cell("types", "P1", "Pitch", 155);
            if (hasNewColumn) _excel.AddsColumn("types", 0, "Mine");
            Meets();
            Writes();
            string[] diameters = _excel.Rows("types").Select(r => r["Diameter"] + " " + r["Pitch"]).ToArray();
            Assert.Equal(new[] { "600 155", "700 210" }, diameters);
        }

        // Two piles of one mark, whose levels differ in the last digits only. The row that stays is the one that was not deleted.
        [Fact]
        public void Two_piles_that_are_nearly_the_same_are_told_apart()
        {
            WithNotes(Noted, Pile("K1", 1.00000000000001, "x"), Pile("K1", 1.00000000000002, "x"));
            Meets();
            int second = _excel.Numbers("piles")[1];
            GoneHere("piles", 0);
            Meets();
            Writes();
            Assert.Equal(second, _excel.Numbers("piles").Single());
        }

        // The level there is one bit off, on the other side of any rounding. The pile has no mark, and its row stays its own.
        [Fact]
        public void A_pile_with_no_mark_and_a_level_one_bit_off_keeps_its_row()
        {
            WithNotes(Noted, Pile(null, 1.0000000000049998, "North"));
            _excel.Type("piles", 0, "Level", CellValue.FromNumber(1.000000000005));
            Meets();
            _excel.Calls.Clear();
            Writes();
            Assert.Empty(_excel.Calls);
        }

        // The project has South from a workbook that was closed unsaved. Another cell holds a formula, and this one does not: the note goes back.
        [Fact]
        public void A_note_is_written_beside_a_formula()
        {
            NoteFromAWorkbookThatWasClosed();
            _excel.Works("piles", "K1", "Level", r => CellValue.FromNumber(-1));
            Meets();
            Writes();
            Saves();
            Assert.Equal(("K1 P1 -1 South", "K1 P1 -1 South", ProjectState.Saved, 0), (Here("piles"), Excel("piles"), _project.State, _excel.WrittenOver));
        }

        // The host tells only that a formula is somewhere: then no cell of the user's own columns is written. Each side keeps its own, and that is not saved.
        [Fact]
        public void Where_nobody_can_tell_the_formulas_no_note_is_written_over()
        {
            NoteFromAWorkbookThatWasClosed();
            _excel.IsVague = true;
            _excel.Works("piles", "K1", "Level", r => CellValue.FromNumber(-1));
            Meets();
            Writes();
            Saves();
            Assert.Equal(("K1 P1 -1 South", "K1 P1 -1 North", ProjectState.UnsavedChanges), (Here("piles"), Excel("piles"), _project.State));
        }

        private void NoteFromAWorkbookThatWasClosed(string note = "South")
        {
            WithNotes(Noted, Pile("K1", -1, "North"));
            Meets();
            Cell("piles", "K1", "Mine", note);
            Meets();
            _project.BookClosed();
            _excel.Type("piles", 0, "Mine", CellValue.FromText("North"));
        }

        private static CellValue Twice(RowSnapshot row) => CellValue.FromText((2 * row["Level"].Number).ToString(System.Globalization.CultureInfo.InvariantCulture));

        // K3's type is a formula that gives P1 always, and P1 is renamed here. The formula is not written over: the window says what stands.
        [Fact]
        public void A_formula_that_names_a_type_stands_when_the_type_is_renamed_here()
        {
            _excel.Works("piles", "K3", "Type", r => CellValue.FromText("P2"));
            Meets();
            _project.Rename("P2", "P9");
            _project.Set("piles", "K3", "Type", "P9");
            Assert.Null(_project.Meet(_excel, null).News);
            Assert.Contains("K3 P9 -3", Here("piles"));
            JoinNote note = _project.WriteTo(_excel).News.Notes.Single();
            Assert.Equal((JoinNoteKind.FormulaStands, "K3", "Type", "P9", "P2"), (note.Kind, note.Key, note.Cells.Single().Header, note.Cells.Single().Here.Text, note.Cells.Single().There.Text));
            Assert.Equal(("K1 P1 -1; K2 P1 -2; K3 P2 -3", "K1 P1 -1; K2 P1 -2; K3 P2 -3", 0), (Here("piles"), Excel("piles"), _excel.WrittenOver));
            Assert.Contains("P9 700 200", Excel("types"));

            // It is told once, and nothing is left to do.
            Assert.False(_project.IsAheadOfBook);
            _excel.Calls.Clear();
            Assert.Null(_project.Meet(_excel, null).News);
            Assert.Null(_project.WriteTo(_excel).News);
            Assert.Empty(_excel.Calls);
        }

        // This one takes the type's name from its own cell, so it follows once that is written: nothing is told before that.
        [Fact]
        public void A_formula_that_follows_what_is_written_is_waited_for()
        {
            _excel.Works("piles", "K3", "Type", r => _excel.Rows("types")[1]["Type"]);
            Meets();
            _project.Rename("P2", "P9");
            _project.Set("piles", "K3", "Type", "P9");
            Assert.Null(_project.Meet(_excel, null).News);
            Assert.Null(_project.WriteTo(_excel).News);
            Assert.Equal(("K1 P1 -1; K2 P1 -2; K3 P9 -3", "K1 P1 -1; K2 P1 -2; K3 P9 -3", 0), (Here("piles"), Excel("piles"), _excel.WrittenOver));
            Assert.True(_excel.HasFormula("piles", "K3", "Type"));
        }

        [Fact]
        public void A_value_that_is_typed_here_over_a_formula_there_does_not_go_in()
        {
            _excel.Works("piles", "K1", "Level", r => CellValue.FromNumber(-50));
            Meets();
            Assert.Contains("K1 P1 -50", Here("piles"));
            _project.Set("piles", "K1", "Level", -5);
            Assert.Null(_project.Meet(_excel, null).News);
            Assert.True(_project.IsAheadOfBook);
            JoinNote note = _project.WriteTo(_excel).News.Notes.Single();
            Assert.Equal((JoinNoteKind.FormulaStands, -5d, -50d), (note.Kind, note.Cells.Single().Here.Number, note.Cells.Single().There.Number));
            Assert.Equal((Excel("piles"), 0, false), (Here("piles"), _excel.WrittenOver, _project.IsAheadOfBook));
        }

        // The diameter is changed there, and a formula beside each pile goes by it. K1 was deleted here: the user changed nothing of it.
        [Fact]
        public void A_formula_that_gives_something_else_there_is_no_change_of_the_users()
        {
            WithNotes(Noted, Pile("K1", -1, "600"), Pile("K2", -2, "600"));
            foreach (string key in new[] { "K1", "K2" }) _excel.Works("piles", key, "Mine", r => CellValue.FromText(_excel.Rows("types")[0]["Diameter"].ToString()));
            Meets();
            GoneHere("piles", 0);
            Cell("types", "P1", "Diameter", 800);
            ProjectNews news = _project.Meet(_excel, null).News;
            Assert.Empty(news.Notes);
            Assert.Equal(("types", 1), (news.Arrivals.Single().TableId, news.Arrivals.Single().Changed));
            Writes();
            Assert.Equal(("K2 P1 -2 800", "K2 P1 -2 800"), (Here("piles"), Excel("piles")));
        }

        // Each pile has a formula in a column of the user's own. One that goes and comes back by an Undo gets its formula from Excel, and not a value of ours.
        [Fact]
        public void A_pile_that_comes_back_gets_its_formula()
        {
            WithNotes(Noted, Pile("K1", -1, "-2"), Pile("K2", -2, "-4"));
            foreach (string key in new[] { "K1", "K2" }) _excel.Works("piles", key, "Mine", Twice);
            _excel.Formula = ("piles", "Mine", Twice);
            _excel.WorksOut = true;
            Meets();
            GoneHere("piles", 0);
            Meets();
            Writes();
            Assert.Equal("K2 P1 -2 -4", Excel("piles"));
            Assert.Equal(EditStatus.Written, _project.Edits.Undo().Status);
            Assert.Contains("K1 P1 -1 -2", Here("piles"));
            Meets();
            Writes();
            Assert.Equal(("K1 P1 -1 -2; K2 P1 -2 -4", "K1 P1 -1 -2; K2 P1 -2 -4"), (Here("piles"), Excel("piles")));
            Assert.Equal((true, true, 0), (_excel.HasFormula("piles", "K1", "Mine"), _excel.HasFormula("piles", "K2", "Mine"), _excel.WrittenOver));
        }

        // The user typed over one cell of a calculated column. Excel fills the pile that comes back all the same, before it takes its values.
        [Fact]
        public void A_formula_that_Excel_fills_in_a_new_row_is_not_written_over_where_another_row_has_none()
        {
            Calculated();
            Cell("piles", "K2", "Mine", "typed");
            Meets();
            GoneHere("piles", 0);
            Meets();
            Writes();
            _project.Edits.Undo();
            Meets();
            Writes();
            Assert.Equal(("K1 P1 -1 -2; K2 P1 -2 typed", "K1 P1 -1 -2; K2 P1 -2 typed", true), (Here("piles"), Excel("piles"), _excel.HasFormula("piles", "K1", "Mine")));
        }

        private void Calculated()
        {
            WithNotes(Noted, Pile("K1", -1, "-2"), Pile("K2", -2, "-4"));
            foreach (string key in new[] { "K1", "K2" }) _excel.Works("piles", key, "Mine", Twice);
            _excel.Formula = ("piles", "Mine", Twice);
            _excel.WorksOut = true;
        }

        // K1 is deleted here and moved there, and comes back here by an Undo at its old place. Its row was never gone there: it stays, with its number, its
        // formula and what the user typed over the column's, and the window takes the workbook's order.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void The_workbooks_order_stands_and_no_row_goes_out_for_it(bool isVague)
        {
            Calculated();
            _excel.IsVague = isVague;
            Cell("piles", "K2", "Mine", "typed");
            Meets();
            GoneHere("piles", 0);
            Meets();
            _excel.Moves("piles", 0, 1);
            Meets();
            Assert.Equal(EditStatus.Written, _project.Edits.Undo().Status);
            _project.Set("piles", "K1", "Level", -9);
            IReadOnlyList<int> numbers = _excel.Numbers("piles");
            Assert.Equal("K1 P1 -9 -2; K2 P1 -2 typed", Here("piles"));

            // Also where nobody looked since.
            Assert.Null(_project.WriteTo(_excel).News?.Notes.FirstOrDefault());
            Assert.Equal("K2 P1 -2 typed; K1 P1 -9 -18", Excel("piles"));
            Assert.Equal(numbers, _excel.Numbers("piles"));
            Meets();
            Assert.Equal(Excel("piles"), Here("piles"));
            Assert.Equal((true, 0, false), (_excel.HasFormula("piles", "K1", "Mine"), _excel.WrittenOver, _project.IsAheadOfBook));
            _excel.Calls.Clear();
            Writes();
            Assert.Empty(_excel.Calls);
        }

        // The piles were sorted there, and that workbook was closed unsaved. In the next one the new pile follows the one it was typed under.
        [Fact]
        public void A_new_pile_follows_the_one_it_was_typed_under_in_the_workbooks_order()
        {
            Meets();
            _excel.Moves("piles", 0, 2);
            Meets();
            Assert.Equal("K2 P1 -2; K3 P2 -3; K1 P1 -1", Here("piles"));
            _project.BookClosed();
            _project.Do(b => b.InsertRow("piles", 1, new Dictionary<string, CellValue> { ["Mark"] = CellValue.FromText("K4"), ["Type"] = CellValue.FromText("P1") }));
            Workbook();
            IReadOnlyList<int> numbers = _excel.Numbers("piles");
            Meets();
            Writes();
            Assert.Equal(("K1 P1 -1; K2 P1 -2; K4 P1 _; K3 P2 -3", "K1 P1 -1; K2 P1 -2; K4 P1 _; K3 P2 -3"), (Here("piles"), Excel("piles")));
            Assert.Equal(numbers, _excel.Numbers("piles").Where(numbers.Contains));
        }

        // Excel's own formula names each pile, and K99 is typed here: it is one pile, and the window says what its name is there. Also where Excel could not be
        // read after that, where it stopped as the row had come, with none or all of its cells, and where a later call was refused; and where another pile came
        // or went there before the next look.
        [Theory]
        [InlineData(null, 0)]
        [InlineData("busy", 0)]
        [InlineData("come", 1)]
        [InlineData("come", 4)]
        [InlineData("later", 0)]
        [InlineData("added", 4)]
        [InlineData("deleted", 4)]
        public void A_new_pile_whose_mark_is_a_formula_there_is_one_pile(string stopped, int done)
        {
            _excel.Formula = ("piles", "Mark", r => CellValue.FromText("K4"));
            Meets();
            _project.Do(b => b.InsertRow("piles", 3, new Dictionary<string, CellValue> { ["Mark"] = CellValue.FromText("K99"), ["Type"] = CellValue.FromText("P1"), ["Level"] = CellValue.FromNumber(-4) }));
            if (stopped == "later") _project.Set("piles", "K1", "Level", -9);
            bool isOther = stopped == "added" || stopped == "deleted";
            BusyAfter(stopped == "busy" || isOther, "piles");
            _excel.RefuseAt = stopped == "come" || isOther ? 1 : stopped == "later" ? 2 : 0;
            _excel.Done = done;
            BookAnswer answer = _project.WriteTo(_excel);
            if (stopped != null)
            {
                Assert.Equal((WriteOutcome.Busy, null), (answer.Outcome, answer.News));
                _excel.BusyTable = null;
                Assert.Contains("K99 P1 -4", Here("piles"));
                if (stopped == "busy") _project.Set("piles", "K1", "Level", -9);
                if (stopped == "added") _excel.Adds("piles", 3, ("Mark", CellValue.FromText("K8")), ("Type", CellValue.FromText("P2")), ("Level", CellValue.FromNumber(-8)));
                if (stopped == "deleted") Gone("piles", "K1");
                ProjectNews met = _project.Meet(_excel, null).News;
                Assert.Equal(isOther, met != null);
                Assert.True(met == null || met.Notes.Count == 0);
                answer = _project.WriteTo(_excel);
            }
            JoinNote note = answer.News.Notes.Single();
            Assert.Equal((JoinNoteKind.FormulaStands, "K99", "Mark", "K99", "K4"), (note.Kind, note.Key, note.Cells.Single().Header, note.Cells.Single().Here.Text, note.Cells.Single().There.Text));
            Assert.Equal((Excel("piles"), stopped == "added" ? 5 : stopped == "deleted" ? 3 : 4), (Here("piles"), _excel.Rows("piles").Count));
            Assert.Contains("K4 P1 -4", Here("piles"));
            _excel.Calls.Clear();
            Assert.Null(_project.Meet(_excel, null).News);
            Assert.Null(_project.WriteTo(_excel).News);
            Assert.Empty(_excel.Calls);
        }

        // Two new piles, and Excel gives the first the name that was typed for the second's neighbour: each goes by its place. One has nothing but its mark.
        [Fact]
        public void New_piles_whose_marks_are_formulas_go_by_their_places()
        {
            _excel.Formula = ("piles", "Mark", r => CellValue.FromText(r["Level"].Equals(CellValue.FromNumber(-5)) ? "K5" : "K4"));
            Meets();
            _project.Do(b => b.InsertRow("piles", 3, new Dictionary<string, CellValue> { ["Mark"] = CellValue.FromText("K5") }));
            _project.Do(b => b.InsertRow("piles", 4, new Dictionary<string, CellValue> { ["Mark"] = CellValue.FromText("K99"), ["Level"] = CellValue.FromNumber(-5) }));
            JoinNote[] notes = _project.WriteTo(_excel).News.Notes.ToArray();
            Assert.Equal(new[] { (JoinNoteKind.FormulaStands, "K5", "K4"), (JoinNoteKind.FormulaStands, "K99", "K5") }, notes.Select(n => (n.Kind, n.Key, n.Cells.Single().There.Text)));
            Assert.Equal((Piles + "; K4 _ _; K5 _ -5", Piles + "; K4 _ _; K5 _ -5"), (Here("piles"), Excel("piles")));
        }

        // Excel's formulas give the first of the new piles another mark, and the last the mark the first had here: a step on the first is not the last's.
        // With isTwice, a third new pile gets the first one's new mark too.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Undo_never_writes_in_a_row_that_a_formula_gave_its_rows_mark(bool isTwice)
        {
            string after = Piles + (isTwice ? "; K4 P2 _; K4 P1 _; K5 P2 -5" : "; K4 P2 _; K5 P2 -5");
            _excel.Formula = ("piles", "Mark", r => CellValue.FromText(r["Level"].Equals(CellValue.FromNumber(-5)) ? "K5" : "K4"));
            Meets();
            _project.Do(b => b.InsertRow("piles", 3, new Dictionary<string, CellValue> { ["Mark"] = CellValue.FromText("K5"), ["Type"] = CellValue.FromText("P1") }));
            if (isTwice) _project.Do(b => b.InsertRow("piles", 4, new Dictionary<string, CellValue> { ["Mark"] = CellValue.FromText("K6"), ["Type"] = CellValue.FromText("P1") }));
            _project.Do(b => b.InsertRow("piles", isTwice ? 5 : 4, new Dictionary<string, CellValue> { ["Mark"] = CellValue.FromText("K99"), ["Type"] = CellValue.FromText("P2"), ["Level"] = CellValue.FromNumber(-5) }));
            _project.Do(b => b.Set("piles", new RowRef("K5", _project.Edits.Current.Tables["piles"].Rows[3].SheetRow), "Type", CellValue.FromText("P2")));
            _project.WriteTo(_excel);
            Assert.Equal(after, Here("piles"));
            Assert.Equal(EditRefusal.Conflict, _project.Edits.Undo().Refusal);
            Assert.Equal(after, Here("piles"));
        }

        // The formula takes the first pile's mark away and gives it to the second, and no other pile is there.
        [Fact]
        public void Undo_never_writes_in_a_row_that_got_its_rows_mark_where_that_has_none()
        {
            foreach (int row in new[] { 2, 1, 0 }) GoneHere("piles", row);
            _excel.Formula = ("piles", "Mark", r => r["Level"].Equals(CellValue.FromNumber(-5)) ? CellValue.FromText("K5") : CellValue.Empty);
            Meets();
            _project.WriteTo(_excel);
            _project.Do(b => b.InsertRow("piles", 0, new Dictionary<string, CellValue> { ["Mark"] = CellValue.FromText("K5"), ["Type"] = CellValue.FromText("P1"), ["Level"] = CellValue.FromNumber(-4) }));
            _project.Do(b => b.InsertRow("piles", 1, new Dictionary<string, CellValue> { ["Type"] = CellValue.FromText("P2"), ["Level"] = CellValue.FromNumber(-5) }));
            _project.Do(b => b.Set("piles", new RowRef("K5", _project.Edits.Current.Tables["piles"].Rows[0].SheetRow), "Type", CellValue.FromText("P2")));
            _project.WriteTo(_excel);
            Assert.Equal("_ P2 -4; K5 P2 -5", Here("piles"));
            Assert.Equal(EditRefusal.Conflict, _project.Edits.Undo().Refusal);
            Assert.Equal("_ P2 -4; K5 P2 -5", Here("piles"));
        }

        // The formula gives no mark before the pile has a type, and K99 is all that was typed. It is not lost without a word.
        [Fact]
        public void A_mark_that_a_formula_leaves_blank_is_told()
        {
            _excel.Formula = ("piles", "Mark", r => r["Type"].IsBlank ? CellValue.Empty : CellValue.FromText("K4"));
            _excel.WorksOut = true;
            Meets();
            _project.Do(b => b.InsertRow("piles", 3, new Dictionary<string, CellValue> { ["Mark"] = CellValue.FromText("K99") }));
            ProjectNews news = _project.WriteTo(_excel).News;
            Assert.Empty(news.Arrivals);
            JoinNote note = news.Notes.Single();
            Assert.Equal((JoinNoteKind.FormulaStands, "K99", true), (note.Kind, note.Key, note.Cells.Single().There.IsBlank));
            Assert.Equal((Piles, 4), (Here("piles"), _excel.Read(Schema("piles")).Snapshot.BodyRowCount));

            // It gets one with its type.
            _excel.Type("piles", 3, "Type", CellValue.FromText("P1"));
            Meets();
            Assert.Equal(Piles + "; K4 P1 _", Here("piles"));
        }

        // Nor is a level, where that is a formula which gives nothing yet, and no mark was typed.
        [Fact]
        public void A_level_that_a_formula_leaves_blank_is_told()
        {
            _excel.Formula = ("piles", "Level", r => r["Type"].IsBlank ? CellValue.Empty : CellValue.FromNumber(-50));
            _excel.WorksOut = true;
            Meets();
            _project.Do(b => b.InsertRow("piles", 3, new Dictionary<string, CellValue> { ["Level"] = CellValue.FromNumber(-5) }));
            ProjectNews news = _project.WriteTo(_excel).News;
            Assert.Empty(news.Arrivals);
            Assert.Equal((JoinNoteKind.FormulaStands, -5d, true), (news.Notes.Single().Kind, news.Notes.Single().Cells.Single().Here.Number, news.Notes.Single().Cells.Single().There.IsBlank));
            Assert.Equal(Piles, Here("piles"));
        }

        // A row is blank there but for its formula, and K4 under it has nothing but its mark, which is one. Of a new pile the right name is told.
        [Fact]
        public void A_row_that_was_blank_before_takes_no_piles_place()
        {
            _excel.Formula = ("piles", "Mark", r => CellValue.FromText("K5"));
            Workbook(piles: "K1 P1 -1; _ _ _; K4 _ _");
            _excel.Works("piles", 1, "Mark", r => CellValue.Empty);
            _excel.Works("piles", 2, "Mark", r => CellValue.FromText("K4"));
            _excel.Formula = ("piles", "Mark", r => CellValue.FromText("K5"));
            Meets();
            _project.Do(b => b.InsertRow("piles", _project.Edits.Current.Tables["piles"].BodyRowCount, new Dictionary<string, CellValue> { ["Mark"] = CellValue.FromText("K99") }));
            ProjectNews news = _project.WriteTo(_excel).News;
            Assert.Empty(news.Arrivals);
            Assert.Equal(("K99", "K5"), (news.Notes.Single().Key, news.Notes.Single().Cells.Single().There.Text));
            Assert.Equal(("K1 P1 -1; K4 _ _; K5 _ _", "K1 P1 -1; K4 _ _; K5 _ _"), (Here("piles"), Excel("piles")));
        }

        // A pile that no name tells is changed here, and a cell of the user's own beside it holds a formula, which no other has. The row stays, so the formula does.
        [Theory]
        [InlineData(null, null)]
        [InlineData("K1", "K1")]
        public void A_pile_that_no_name_tells_keeps_its_row_and_its_formula_when_it_is_changed(string first, string second)
        {
            WithNotes(Noted, Pile("K7", -3, "a"), Pile(first, -1, "-2"), Pile(second, -1, "b"), Pile("K8", -3, "c"));
            _excel.Works("piles", 1, "Mine", Twice);
            Meets();
            IReadOnlyList<int> numbers = _excel.Numbers("piles");
            InHere("piles", 1, "Level", -5);
            InHere("piles", 2, "Level", -6);
            Meets();
            Writes();
            string name = first ?? "_";
            Assert.Equal((Excel("piles"), $"K7 P1 -3 a; {name} P1 -5 -10; {name} P1 -6 b; K8 P1 -3 c"), (Here("piles"), Here("piles")));
            Assert.Equal(numbers, _excel.Numbers("piles"));
            Assert.Single(_excel.Formulas("piles"));

            // One goes and another is typed in its place: that one is new.
            _project.Do(b => b.DeleteRow("piles", new RowRef(first ?? "", _project.Edits.Current.Tables["piles"].Rows[1].SheetRow)));
            _project.Do(b => b.InsertRow("piles", 1, new Dictionary<string, CellValue> { ["Type"] = CellValue.FromText("P1"), ["Level"] = CellValue.FromNumber(-9) }));
            Meets();
            Writes();
            Assert.Equal((Excel("piles"), $"K7 P1 -3 a; _ P1 -9 _; {name} P1 -6 b; K8 P1 -3 c"), (Here("piles"), Here("piles")));
            Assert.Empty(_excel.Formulas("piles"));
        }

        // Two piles with no mark have the same beside them, typed in one and a formula in the other. One goes here and the other is changed: its type tells it.
        [Fact]
        public void Of_two_changed_piles_with_no_mark_the_most_alike_keeps_its_row()
        {
            WithNotes(Noted, new[] { CellValue.Empty, CellValue.FromText("P2"), CellValue.FromNumber(-1), CellValue.FromText("-4") }, Pile(null, -2, "-4"));
            _excel.Works("piles", 1, "Mine", Twice);
            Meets();
            IReadOnlyList<int> numbers = _excel.Numbers("piles");
            _project.Do(b => b.DeleteRow("piles", new RowRef("", _project.Edits.Current.Tables["piles"].Rows[0].SheetRow)));
            InHere("piles", 0, "Level", -5);
            Meets();
            Writes();
            Assert.Equal(("_ P1 -5 -10", "_ P1 -5 -10"), (Here("piles"), Excel("piles")));
            Assert.Equal(numbers.Skip(1), _excel.Numbers("piles"));
        }

        // ---- Which row is which, where no name tells

        private void Unnamed(int position, double level) => _project.Do(b => b.InsertRow("piles", position, new Dictionary<string, CellValue> { ["Type"] = CellValue.FromText("P1"), ["Level"] = CellValue.FromNumber(level) }));

        // Two are typed above K1, and the one like them under it is deleted. Nobody can tell which of the two that one is, so it says nothing of the order.
        [Fact]
        public void Piles_with_no_mark_that_are_more_here_than_there_tell_no_order()
        {
            Workbook(piles: "K1 P1 -1; _ P1 -1");
            Meets();
            _project.Do(b => b.DeleteRow("piles", new RowRef("", _project.Edits.Current.Tables["piles"].Rows[1].SheetRow)));
            Unnamed(0, -1);
            Unnamed(0, -1);
            Meets();
            Assert.Equal("_ P1 -1; _ P1 -1; K1 P1 -1", Here("piles"));
            Writes();
            Meets();
            Assert.Equal((Excel("piles"), 3), (Here("piles"), _excel.Rows("piles").Count));
        }

        // K1 was moved to the top there, and that workbook was closed unsaved. The two under it are alike, and keep their rows in the next one.
        [Fact]
        public void Two_alike_with_no_mark_keep_their_rows_across_another_pile()
        {
            Workbook(piles: "_ P1 -1; _ P1 -1; K1 P1 -3");
            Meets();
            _excel.Moves("piles", 2, 0);
            Meets();
            Assert.Equal("K1 P1 -3; _ P1 -1; _ P1 -1", Here("piles"));
            _project.BookClosed();
            Workbook(piles: "_ P1 -1; _ P1 -1; K1 P1 -3");
            IReadOnlyList<int> numbers = _excel.Numbers("piles");
            Meets();
            Writes();
            Assert.Equal(("_ P1 -1; _ P1 -1; K1 P1 -3", "_ P1 -1; _ P1 -1; K1 P1 -3"), (Here("piles"), Excel("piles")));
            Assert.Equal(numbers, _excel.Numbers("piles"));
        }

        // K2 is deleted here, and K99 is typed in its place with the same type: it is not K2, whose row has what the user wrote beside it.
        [Fact]
        public void A_pile_that_is_typed_in_the_place_of_another_gets_a_row_of_its_own()
        {
            Meets();
            int number = _excel.Numbers("piles")[1];
            GoneHere("piles", 1);
            _project.Do(b => b.InsertRow("piles", 1, new Dictionary<string, CellValue> { ["Mark"] = CellValue.FromText("K99"), ["Type"] = CellValue.FromText("P1"), ["Level"] = CellValue.FromNumber(-2) }));
            Meets();
            Writes();
            Assert.Equal("K1 P1 -1; K99 P1 -2; K3 P2 -3", Excel("piles"));
            Assert.DoesNotContain(number, _excel.Numbers("piles"));
        }

        // Excel names each new pile. It stopped once K99 had come as K4, and could not be read; and the user put an empty row above it, which got the name K5.
        // The row that has all of K99 is K99's.
        [Fact]
        public void The_row_that_has_all_of_a_new_pile_is_its_own()
        {
            _excel.Formula = ("piles", "Mark", r => CellValue.FromText(r["Level"].IsBlank ? "K5" : "K4"));
            _excel.WorksOut = true;
            Meets();
            _project.Do(b => b.InsertRow("piles", 3, new Dictionary<string, CellValue> { ["Mark"] = CellValue.FromText("K99"), ["Type"] = CellValue.FromText("P1"), ["Level"] = CellValue.FromNumber(-4) }));
            BusyAfter(true, "piles");
            _excel.RefuseAt = 1;
            _excel.Done = 4;
            Assert.Equal(WriteOutcome.Busy, _project.WriteTo(_excel).Outcome);
            _excel.BusyTable = null;
            _excel.Adds("piles", 3);
            Meets();
            JoinNote note = _project.WriteTo(_excel).News.Notes.Single();
            Assert.Equal(("K99", "K4"), (note.Key, note.Cells.Single().There.Text));
            Assert.Equal((Piles + "; K5 _ _; K4 P1 -4", Piles + "; K5 _ _; K4 P1 -4"), (Here("piles"), Excel("piles")));
        }

        // A level was written, Excel could not be read, and the user moved that pile, which has no mark, under K7, and changed the level here once more.
        [Fact]
        public void A_pile_with_no_mark_that_moved_after_a_refused_look_is_found()
        {
            Workbook(piles: "_ P1 -1; K7 P1 -3");
            Meets();
            InHere("piles", 0, "Level", -5);
            BusyAfter(true, "piles");
            Writes(true);
            _excel.BusyTable = null;
            _excel.Moves("piles", 0, 1);
            InHere("piles", 0, "Level", -6);
            Assert.Null(_project.Meet(_excel, null).News);
            Assert.Equal(("_ P1 -6; K7 P1 -3", "K7 P1 -3; _ P1 -5"), (Here("piles"), Excel("piles")));
            Writes();
            Assert.Equal((2, Here("piles")), (_excel.Rows("piles").Count, Excel("piles")));
        }

        [Fact]
        public void A_row_has_one_pair()
        {
            var pairs = new AlignedRows(4, 3);
            pairs.Put(1, 1);
            pairs.Put(2, 1);
            pairs.Put(1, 2);
            pairs.Put(3, -1);
            Assert.Equal(new[] { -1, 1, -1, -1 }, pairs.Others);
            var between = new List<(int, int, int)>();
            pairs.Between((row, after, before) => { between.Add((row, after, before)); return row == 0 ? 0 : row == 2 ? 2 : -1; });
            Assert.Equal(new[] { (0, -1, 1), (2, 1, 3), (3, 2, 3) }, between);
            Assert.Equal(new[] { 0, 1, 2, -1 }, pairs.Others);
        }

        // Two piles with no mark hold the same, with another between them, and one of the two levels is a formula. The one that goes is the one above that one,
        // whether that has a name or only a level of its own.
        [Theory]
        [InlineData("K7")]
        [InlineData("_")]
        public void Of_two_piles_that_are_alike_each_goes_by_the_ones_around_it(string mark)
        {
            Workbook(piles: "_ P1 -1; " + mark + " P1 -3; _ P1 -1");
            _excel.Works("piles", 2, "Level", r => CellValue.FromNumber(-1));
            Meets();
            IReadOnlyList<int> numbers = _excel.Numbers("piles");
            _project.Do(b => b.DeleteRow("piles", new RowRef("", _project.Edits.Current.Tables["piles"].Rows[0].SheetRow)));
            Assert.Equal(mark + " P1 -3; _ P1 -1", Here("piles"));
            Meets();
            Writes();
            Assert.Equal((mark + " P1 -3; _ P1 -1", mark + " P1 -3; _ P1 -1"), (Here("piles"), Excel("piles")));
            Assert.Equal(numbers.Skip(1), _excel.Numbers("piles"));
            Assert.Single(_excel.Formulas("piles"));

            // Another one like it is typed above that one, under K6: it comes there.
            _project.Do(b => b.InsertRow("piles", 0, new Dictionary<string, CellValue> { ["Mark"] = CellValue.FromText("K6"), ["Type"] = CellValue.FromText("P1") }));
            _project.Do(b => b.InsertRow("piles", 1, new Dictionary<string, CellValue> { ["Type"] = CellValue.FromText("P1"), ["Level"] = CellValue.FromNumber(-1) }));
            Meets();
            Writes();
            Assert.Equal(("K6 P1 _; _ P1 -1; " + mark + " P1 -3; _ P1 -1", "K6 P1 _; _ P1 -1; " + mark + " P1 -3; _ P1 -1"), (Here("piles"), Excel("piles")));
            Assert.Equal(numbers.Skip(1), _excel.Numbers("piles").Where(numbers.Contains));
        }

        // The pile with no mark was moved to the top there, that workbook was closed unsaved, and another one with no mark is typed under it.
        [Fact]
        public void A_pile_with_no_mark_tells_the_order_by_what_it_holds()
        {
            Workbook(piles: "K1 P1 -1; K2 P1 -2; _ P1 -1");
            _rig.Projects.Close(_project);
            _rig.Files.Files[Rig.TowerA] = ProjectFileRead.Of(Tables(Types, Zones, "K1 P1 -1; K2 P1 -2; _ P1 -1"), new string[0], new UnreadCell[0], null, null, false);
            _project = _rig.Opened();
            Meets();
            _excel.Moves("piles", 2, 0);
            Meets();
            Assert.Equal("_ P1 -1; K1 P1 -1; K2 P1 -2", Here("piles"));
            _project.BookClosed();
            _project.Do(b => b.InsertRow("piles", 1, new Dictionary<string, CellValue> { ["Type"] = CellValue.FromText("P1"), ["Level"] = CellValue.FromNumber(-9) }));
            Workbook(piles: "K1 P1 -1; K2 P1 -2; _ P1 -1");
            Meets();
            Writes();
            Assert.Equal(("K1 P1 -1; K2 P1 -2; _ P1 -1; _ P1 -9", "K1 P1 -1; K2 P1 -2; _ P1 -1; _ P1 -9"), (Here("piles"), Excel("piles")));
        }

        // P1's zones are put in another order there, and one gets another length. Nobody changed anything here.
        [Fact]
        public void Another_order_there_is_no_change_of_the_windows()
        {
            Meets();
            _excel.Moves("zones", 0, 1);
            _excel.Type("zones", 0, "Length", CellValue.FromNumber(25));
            ProjectNews news = _project.Meet(_excel, null).News;
            Assert.Empty(news.Notes);
            Assert.Equal((Excel("zones"), "P1 2 25; P1 1 10; P2 1 30"), (Here("zones"), Here("zones")));
        }

        // A zone is added here. There the zones are sorted, which says nothing, and one gets another length: the window's zones stand, and what is not taken is told.
        [Fact]
        public void What_was_typed_there_beside_a_new_zone_here_is_told()
        {
            Meets();
            _project.Do(b => b.InsertRow("zones", 2, new Dictionary<string, CellValue> { ["Type"] = CellValue.FromText("P1"), ["No."] = CellValue.FromNumber(3), ["Length"] = CellValue.FromNumber(30) }));
            _excel.Moves("zones", 0, 1);
            _excel.Type("zones", 0, "Length", CellValue.FromNumber(25));
            JoinNote note = _project.Meet(_excel, null).News.Notes.Single();
            Assert.Equal((JoinNoteKind.PartsTaken, "P1"), (note.Kind, note.Key));
            Assert.Contains(note.Cells, cell => cell.Header == "Length" && cell.There.Number == 25);
            Writes();
            Assert.Equal(Excel("zones"), Here("zones"));
            Assert.Equal(4, _excel.Rows("zones").Count);
        }

        // A pile's mark is worked out of its type, which is renamed here: the pile has another name there by then, and the file still the old one.
        [Fact]
        public void A_mark_that_goes_by_what_was_written_stays_the_piles()
        {
            _excel.Works("piles", "K3", "Mark", r => CellValue.FromText(r["Type"].Text == "P2" ? "K3" : "Q3"));
            Meets();
            _project.Rename("P2", "P9");
            _project.Set("piles", "K3", "Type", "P9");
            Assert.Empty(_project.WriteTo(_excel).News.Notes);
            Assert.Equal(("K1 P1 -1; K2 P1 -2; Q3 P9 -3", "K1 P1 -1; K2 P1 -2; Q3 P9 -3"), (Here("piles"), Excel("piles")));

            // The workbook is closed and not saved, and somebody gives the file's K3 another level: that is this pile's.
            _project.BookClosed();
            _rig.Files.Files[Rig.TowerA] = ProjectFileRead.Of(Tables(Types, Zones, "K1 P1 -1; K2 P1 -2; K3 P2 -8"), new string[0], new UnreadCell[0], null, null, false);
            Assert.Equal(FileProblem.None, _rig.Projects.SaveAsync(_project).Result.Problem);
            _project.TakeIn();
            Assert.Equal("K1 P1 -1; K2 P1 -2; Q3 P9 -8", Here("piles"));
        }

        // K1 is deleted here, and the user puts a column of formulas beside the piles there. Nobody changed K1, so it does not come back.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_new_column_of_formulas_brings_no_deleted_pile_back(bool isTyped)
        {
            Meets();
            GoneHere("piles", 0);
            _excel.AddsColumn("piles", 1, "Mine");
            foreach (string key in new[] { "K1", "K2", "K3" }) _excel.Works("piles", key, "Mine", Twice);
            if (isTyped) Cell("piles", "K1", "Mine", "typed");
            _project.Meet(_excel, null);
            Writes();
            Assert.Equal(isTyped, _excel.Rows("piles").Any(r => r.Key == "K1"));
            Assert.Equal(new[] { "-4", "-6" }, _excel.Rows("piles").Where(r => r.Key != "K1").Select(r => r["Mine"].Text));
            Assert.Equal(new[] { "-4", "-6" }, _project.Edits.Current.Tables["piles"].Rows.Where(r => r.Key != "K1").Select(r => r["Mine"].Text));
        }

        // The host tells only that a formula is somewhere: a pile that comes back brings no note either, since its cell can be filled there.
        [Fact]
        public void Where_nobody_can_tell_the_formulas_a_pile_that_comes_back_brings_no_note()
        {
            WithNotes(Noted, Pile("K1", -1, "North"), Pile("K2", -2, "South"));
            _excel.IsVague = true;
            _excel.Works("piles", "K2", "Level", r => CellValue.FromNumber(-2));
            Meets();
            GoneHere("piles", 0);
            Meets();
            Writes();
            _project.Edits.Undo();
            Meets();
            Writes();
            Assert.Equal(("K1 P1 -1 North; K2 P1 -2 South", "K1 P1 -1 _; K2 P1 -2 South"), (Here("piles"), Excel("piles")));
        }

        // Nor does the window say of a cell that it holds a formula, though all is written.
        [Fact]
        public void Where_nobody_can_tell_the_formulas_none_is_said_to_stand()
        {
            NoteFromAWorkbookThatWasClosed();
            _excel.IsVague = true;
            _excel.Works("piles", "K1", "Type", r => CellValue.FromText("P1"));
            _project.Set("piles", "K1", "Level", -8);
            Assert.Null(_project.Meet(_excel, null).News);
            Assert.Null(_project.WriteTo(_excel).News);
            Assert.Equal(("K1 P1 -8 South", "K1 P1 -8 North"), (Here("piles"), Excel("piles")));
        }

        // The user's own column: the project has South, or nothing any more, from a workbook that was closed unsaved, and the cell holds a formula by now.
        [Theory]
        [InlineData("South")]
        [InlineData(null)]
        public void A_formula_in_the_users_own_column_stands_and_is_told(string note)
        {
            NoteFromAWorkbookThatWasClosed(note);
            _excel.Works("piles", "K1", "Mine", r => CellValue.FromText("North"));
            Assert.Null(_project.Meet(_excel, null).News);
            Assert.Equal("K1 P1 -1 " + (note ?? "_"), Here("piles"));
            JoinNote told = _project.WriteTo(_excel).News.Notes.Single();
            Assert.Equal((JoinNoteKind.FormulaStands, "Mine", note, "North"), (told.Kind, told.Cells.Single().Header, told.Cells.Single().Here.Text, told.Cells.Single().There.Text));
            Assert.Equal(("K1 P1 -1 North", "K1 P1 -1 North", 0, true), (Here("piles"), Excel("piles"), _excel.WrittenOver, _excel.HasFormula("piles", "K1", "Mine")));
            Assert.Null(_project.Meet(_excel, null).News);
            Assert.Null(_project.WriteTo(_excel).News);
        }

        // A macro puts a formula in K1's level between the look and the write. It gives what the cell held, so no value tells it.
        [Fact]
        public void A_formula_that_came_since_the_look_is_not_written_over()
        {
            Meets();
            _project.Set("types", "P1", "Pitch", 160);
            _project.Set("piles", "K1", "Level", -5);
            _excel.Went = () =>
            {
                _excel.Went = () => { };
                _excel.Works("piles", "K1", "Level", r => CellValue.FromNumber(-1));
            };
            Assert.Equal(WriteOutcome.Conflict, _project.WriteTo(_excel).Outcome);
            Assert.Equal(("K1 P1 -5; K2 P1 -2; K3 P2 -3", 0), (Here("piles"), _excel.WrittenOver));
            JoinNote note = _project.WriteTo(_excel).News.Notes.Single();
            Assert.Equal((JoinNoteKind.FormulaStands, 0, true), (note.Kind, _excel.WrittenOver, _excel.HasFormula("piles", "K1", "Level")));
            Assert.Equal(Excel("piles"), Here("piles"));
        }

        // K4 is added on both sides, and its level there goes by a pitch that is written next: it is waited for, as in any other row.
        [Theory]
        [InlineData(-5)]
        [InlineData(-6)]
        public void A_formula_in_a_pile_that_both_sides_added_is_waited_for(double typed)
        {
            Meets();
            _excel.Adds("piles", 3, ("Mark", CellValue.FromText("K4")), ("Type", CellValue.FromText("P1")));
            _excel.Works("piles", "K4", "Level", r => CellValue.FromNumber(_excel.Rows("types")[0]["Pitch"].Number == 160 ? -5 : -1));
            _project.Do(b => b.InsertRow("piles", 3, new Dictionary<string, CellValue> { ["Mark"] = CellValue.FromText("K4"), ["Type"] = CellValue.FromText("P1"), ["Level"] = CellValue.FromNumber(typed) }));
            _project.Set("types", "P1", "Pitch", 160);
            ProjectNews met = _project.Meet(_excel, null).News;
            Assert.True(met == null || met.Notes.All(n => n.Kind != JoinNoteKind.CellsTaken), string.Join(", ", met?.Notes.Select(n => n.Kind) ?? new JoinNoteKind[0]));
            Assert.Contains("K4 P1 " + typed, Here("piles"));
            ProjectNews news = _project.WriteTo(_excel).News;
            Assert.Equal(typed == -5 ? 0 : 1, news?.Notes.Count(n => n.Kind == JoinNoteKind.FormulaStands) ?? 0);
            Assert.Equal((Excel("piles"), 0), (Here("piles"), _excel.WrittenOver));
            Assert.Contains("K4 P1 -5", Here("piles"));
        }

        // Refused, a writing is no last word: the formula goes by what is not written yet. So too where a table is gone there.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_formula_is_waited_for_while_something_is_not_written(bool isGone)
        {
            _excel.Works("piles", "K1", "Level", r => CellValue.FromNumber(_excel.Rows("types")[0]["Pitch"].Number == 160 ? -5 : -1));
            Meets();
            _project.Set("types", "P1", "Pitch", 160);
            _project.Set("piles", "K1", "Level", -5);
            if (isGone)
            {
                _excel.Removes("zones");
                _excel.Works("piles", "K1", "Level", r => CellValue.FromNumber(-1));
                _project.Meet(_excel, null);
            }
            else _excel.RefuseAt = 1;
            BookAnswer answer = _project.WriteTo(_excel);
            Assert.Equal(isGone ? WriteOutcome.Missing : WriteOutcome.Busy, answer.Outcome);
            Assert.Null(answer.News);
            Assert.Contains("K1 P1 -5", Here("piles"));
            if (isGone) return;
            Assert.Null(_project.WriteTo(_excel).News);
            Assert.Equal(("K1 P1 -5; K2 P1 -2; K3 P2 -3", Here("piles")), (Excel("piles"), Excel("piles")));
        }

        // While Excel was busy the user took a column out there, and the formula gave something else: it is waited for all the same.
        [Fact]
        public void A_formula_is_waited_for_after_a_column_went_in_a_refusal()
        {
            WithNotes(Noted, Pile("K1", -1, "10"), Pile("K2", -2, "20"));
            _excel.Works("piles", "K1", "Level", r => CellValue.FromNumber(-50));
            Meets();
            _project.Set("piles", "K1", "Level", -5);
            _project.Set("piles", "K2", "Level", -7);
            _excel.RefuseAt = 1;
            _excel.Done = 1;
            BusyAfter(true, "piles");
            Assert.Equal(WriteOutcome.Busy, _project.WriteTo(_excel).Outcome);
            _excel.BusyTable = null;
            _excel.RemovesColumn("piles", "Mine");
            _excel.Works("piles", "K1", "Level", r => CellValue.FromNumber(-60));
            Assert.DoesNotContain(_project.Meet(_excel, null).News?.Notes ?? new JoinNote[0], n => n.Kind == JoinNoteKind.CellsTaken);
            Assert.Contains("K1 P1 -5", Here("piles"));
            JoinNote note = _project.WriteTo(_excel).News.Notes.Single();
            Assert.Equal((JoinNoteKind.FormulaStands, -5d, -60d), (note.Kind, note.Cells.Single().Here.Number, note.Cells.Single().There.Number));
        }

        // Excel saved the workbook, and cannot be looked at. A column was moved there, and K1, K2 and K3 are deleted here. K1's formula gives something else, so
        // nobody changed K1. The user changed K2, and typed over K3's formula.
        [Fact]
        public void The_file_of_a_save_that_was_not_looked_at_goes_by_its_formulas_too()
        {
            WithNotes(Noted, Pile("K1", -1, "a"), Pile("K2", -2, "b"), Pile("K3", -1, "c"));
            double level = -1;
            foreach (string key in new[] { "K1", "K3" }) _excel.Works("piles", key, "Level", r => CellValue.FromNumber(level));
            Meets();
            for (int i = 0; i < 3; i++) GoneHere("piles", 0);
            level = -10;
            Cell("piles", "K2", "Level", -20);
            Cell("piles", "K3", "Level", -30);
            _excel.MovesColumn("piles", 3, 2);
            Saves(false);
            Assert.Equal(new[] { "K2", "K3" }, _project.Edits.Current.Tables["piles"].Rows.Select(r => r.Key).OrderBy(k => k));
        }

        [Fact]
        public void A_change_and_a_formula_that_goes_by_it_come_as_one_table()
        {
            _excel.Works("piles", "K1", "Level", r => CellValue.FromNumber(r["Type"].Text == "P2" ? -8 : -1));
            Meets();
            Cell("piles", "K1", "Type", "P2");
            ProjectNews news = _project.Meet(_excel, null).News;
            Assert.Equal(("piles", 2), (news.Arrivals.Single().TableId, news.Arrivals.Single().Changed));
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
                BusyAfter(isBusyAfter, "piles");
                BookAnswer answer = _project.WriteTo(_excel);
                Assert.Equal((WriteOutcome.Busy, "piles"), (answer.Outcome, answer.TableId));
                if (isBusyAfter)
                {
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
            BookAnswer answer = _project.WriteTo(_excel);
            Assert.Equal((WriteOutcome.Busy, 1), (answer.Outcome, answer.News.Arrivals.Single().Changed));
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

        // The row came with its mark, type and level, and Excel stopped before the note.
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
            Assert.Contains("K1 P1 -7 _", Excel("piles"));
            Meets();
            Assert.Contains("K1 P1 -7 North", Here("piles"));
            Writes();
            Assert.Contains("K1 P1 -7 North", Excel("piles"));
        }

        // Both are deleted here, and typed again with another level under the last pile: by their names they are the same two, and each keeps its row there.
        [Fact]
        public void Two_piles_that_are_typed_anew_keep_their_rows()
        {
            Workbook(piles: "K1 P1 -1; K2 P1 -2; K3 P2 -3; K4 P1 -4");
            Meets();
            foreach (string mark in new[] { "K1", "K2" }) _project.Do(b => b.DeleteRow("piles", _project.Row("piles", mark)));
            _project.Do(b => b.InsertRow("piles", 2, new Dictionary<string, CellValue> { ["Mark"] = CellValue.FromText("K1"), ["Type"] = CellValue.FromText("P1"), ["Level"] = CellValue.FromNumber(-11) }));
            _project.Do(b => b.InsertRow("piles", 3, new Dictionary<string, CellValue> { ["Mark"] = CellValue.FromText("K2"), ["Type"] = CellValue.FromText("P1"), ["Level"] = CellValue.FromNumber(-12) }));
            Meets();
            IReadOnlyList<int> numbers = _excel.Numbers("piles");
            _excel.RefuseAt = 1;
            _excel.Done = 1;
            _project.WriteTo(_excel);
            Assert.Equal("K1 P1 -11; K2 P1 -2; K3 P2 -3; K4 P1 -4", Excel("piles"));
            Meets();
            Writes();
            Assert.Equal(("K1 P1 -11; K2 P1 -12; K3 P2 -3; K4 P1 -4", Here("piles")), (Excel("piles"), Excel("piles")));
            Assert.Equal(numbers, _excel.Numbers("piles"));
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

        // K1 is deleted here, and typed again as it was under the last pile. There it is one row that holds the very same, so it stays where it stands.
        [Fact]
        public void A_pile_that_is_typed_again_as_it_was_keeps_its_row()
        {
            Meets();
            GoneHere("piles", 0);
            _project.Do(b => b.InsertRow("piles", 2, new Dictionary<string, CellValue> { ["Mark"] = CellValue.FromText("K1"), ["Type"] = CellValue.FromText("P1"), ["Level"] = CellValue.FromNumber(-1) }));
            Assert.Equal("K2 P1 -2; K3 P2 -3; K1 P1 -1", Here("piles"));
            _excel.Calls.Clear();
            Writes();
            Assert.Empty(_excel.Calls);
            Assert.Equal((Piles, Piles), (Here("piles"), Excel("piles")));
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

        // Excel saved 160, and is busy then. The file says what it held, and the user changes it back here: the file has 160 still.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_save_there_that_could_not_be_looked_at_is_known_by_its_file(bool isWrittenHere)
        {
            Meets();
            if (isWrittenHere)
            {
                _project.Set("types", "P1", "Pitch", 160);
                Writes();
            }
            else Cell("types", "P1", "Pitch", 160);
            _excel.Adds("piles", 3, ("Mark", CellValue.FromText("K4")));
            Saves(false);
            _project.BookClosed();
            Assert.Equal(("P1 600 160; P2 700 200", Piles + "; K4 _ _", ProjectState.Saved), (Here("types"), Here("piles"), _project.State));
            _project.Set("types", "P1", "Pitch", 150);
            Assert.Equal((ProjectState.UnsavedChanges, true), (_project.State, _project.HasUnsavedWork));
            Assert.Equal(FileProblem.None, _rig.Projects.SaveAsync(_project).Result.Problem);
            Assert.Equal(("P1 600 150; P2 700 200", Piles + "; K4 _ _"), (Here("types"), Here("piles")));
        }

        // 160 is saved, and the user types 170 there before the window looks.
        [Fact]
        public void What_was_typed_there_after_the_save_is_unsaved()
        {
            Meets();
            Cell("types", "P1", "Pitch", 160);
            ProjectFileRead file = ProjectFileRead.Of(Tables("P1 600 160; P2 700 200", Zones, Piles), new string[0], new UnreadCell[0], null, null, false);
            Cell("types", "P1", "Pitch", 170);
            Meets();
            Assert.Null(_project.BookSaved(new MadeUpFiles.Version(file, ++_versions), true).News);
            Assert.Equal(("P1 600 170; P2 700 200", ProjectState.UnsavedChanges), (Here("types"), _project.State));
            _project.Set("types", "P1", "Pitch", 160);
            Assert.Equal(ProjectState.Saved, _project.State);
        }

        // P3 came to the workbook after its save, so the file never had it. The one that another program puts there is another type.
        [Fact]
        public void A_type_that_came_after_the_save_is_not_the_files()
        {
            Meets();
            ProjectFileRead file = ProjectFileRead.Of(Tables(Types, Zones, Piles), new string[0], new UnreadCell[0], null, null, false);
            _excel.Adds("types", 2, ("Type", CellValue.FromText("P3")), ("Diameter", CellValue.FromNumber(800)));
            Meets();
            _project.BookSaved(new MadeUpFiles.Version(file, ++_versions), true);
            _project.Rename("P3", "P9");
            _project.BookClosed();
            _rig.Files.Files[Rig.TowerA] = ProjectFileRead.Of(Tables(Types + "; P3 900 _", Zones, Piles), new string[0], new UnreadCell[0], null, null, false);
            Assert.Equal(FileProblem.None, _rig.Projects.SaveAsync(_project).Result.Problem);
            _project.TakeIn();
            Assert.Contains("P9 800 _", Here("types"));
            Assert.Contains("P3 900 _", Here("types"));
        }

        // Somebody who is told of a change throws. What came is in the project all the same, its file is known, and a copy of it is kept.
        [Fact]
        public void A_listener_that_throws_leaves_nothing_half_known()
        {
            Meets();
            bool isDue = true;
            _project.Edits.ModelChanged += (sender, change) =>
            {
                if (!isDue) return;
                isDue = false;
                throw new InvalidOperationException("No.");
            };
            ProjectFileRead file = ProjectFileRead.Of(Tables("P1 600 160; P2 700 200", Zones, Piles), new string[0], new UnreadCell[0], null, null, false);
            Assert.Throws<InvalidOperationException>(() => _project.BookSaved(new MadeUpFiles.Version(file, ++_versions), false));
            _project.BookClosed();
            Assert.Equal(("P1 600 160; P2 700 200", ProjectState.Saved), (Here("types"), _project.State));
            _project.Set("types", "P1", "Pitch", 150);
            Assert.Equal(ProjectState.UnsavedChanges, _project.State);
        }

        [Fact]
        public void What_came_as_a_listener_threw_is_kept_for_the_day_the_program_ends()
        {
            Cell("types", "P1", "Pitch", 160);
            bool isDue = true;
            _project.Edits.ModelChanged += (sender, change) =>
            {
                if (!isDue) return;
                isDue = false;
                throw new InvalidOperationException("No.");
            };
            Assert.Throws<InvalidOperationException>(() => _project.Meet(_excel, null));
            _project.BookClosed();
            _rig.CopyTimePasses();
            Assert.Equal(160, _rig.Copies.Kept.Values.Single().Content.Tables[0].Rows[0][2].Number);
        }

        // K1 went here and changed there, so it is kept, and is K9 here then. The workbook is closed unsaved. What another program changes in the file's K1 is
        // K9's: the file's record knows the pile that came back.
        [Fact]
        public void A_pile_that_came_back_from_the_workbook_is_the_files_still()
        {
            Meets();
            GoneHere("piles", 0);
            Cell("piles", "K1", "Level", -7);
            Assert.Equal(JoinNoteKind.KeptGoneHere, _project.Meet(_excel, null).News.Notes.Single().Kind);
            _project.Rename("K1", "K9", "piles");
            _project.BookClosed();
            AnotherSaves("K1 P2 -1; K2 P1 -2; K3 P2 -3");
            Assert.Equal("K9 P2 -7; K2 P1 -2; K3 P2 -3", Here("piles"));
        }

        // K1 is K9 here, and was deleted. A look brings something else, an Undo brings K9 back, and the workbook is closed unsaved.
        [Fact]
        public void A_pile_that_an_undo_brings_back_after_a_look_is_the_files_still()
        {
            Meets();
            _project.Rename("K1", "K9", "piles");
            GoneHere("piles", 0);
            Cell("types", "P2", "Pitch", 210);
            Meets();
            Assert.Equal(EditStatus.Written, _project.Edits.Undo().Status);
            _project.BookClosed();
            AnotherSaves("K1 P1 -7; K2 P1 -2; K3 P2 -3");
            Assert.Equal("K9 P1 -7; K2 P1 -2; K3 P2 -3", Here("piles"));
        }

        // Another program changes the piles in the file, and the project is saved onto that.
        private void AnotherSaves(string piles)
        {
            _rig.Files.Files[Rig.TowerA] = ProjectFileRead.Of(Tables(Types, Zones, piles), new string[0], new UnreadCell[0], null, null, false);
            Assert.Equal(FileProblem.None, _rig.Projects.SaveAsync(_project).Result.Problem);
            _project.TakeIn();
        }

        // The file was not taken, and the workbook brings something after that. The project is unsaved still, also with the value it had.
        [Fact]
        public void A_file_that_was_not_taken_is_another_one_after_a_look_too()
        {
            Meets();
            var file = ProjectFileRead.Of(Tables("P1 600 160; P2 700 200", Zones, Piles), new string[0], new UnreadCell[0], null, null, true);
            _project.BookSaved(new MadeUpFiles.Version(file, ++_versions), true);
            Cell("types", "P1", "Pitch", 160);
            Meets();
            _project.Set("types", "P1", "Pitch", 150);
            Assert.Equal((Types, ProjectState.UnsavedChanges), (Here("types"), _project.State));
        }

        // No workbook of it is known: what the file holds comes in, and none is known after it.
        [Fact]
        public void A_saved_file_with_no_workbook_open_leaves_none()
        {
            var file = ProjectFileRead.Of(Tables("P1 600 160; P2 700 200", Zones, Piles), new string[0], new UnreadCell[0], null, null, false);
            Assert.Equal(1, _project.BookSaved(new MadeUpFiles.Version(file, ++_versions), false).News.Arrivals.Single().Changed);
            Assert.Equal((false, "P1 600 160; P2 700 200", ProjectState.Saved), (_project.HasBook, Here("types"), _project.State));
        }

        // The table was given another name there for a while. K1, which is K9 here, is that pile still once it is back.
        [Fact]
        public void A_table_that_comes_back_there_has_the_same_rows()
        {
            Meets();
            _project.Rename("K1", "K9", "piles");
            _excel.Removes("piles");
            Assert.Equal(JoinNoteKind.TableGone, _project.Meet(_excel, null).News.Notes.Single().Kind);
            _project.Set("piles", "K2", "Level", -20);
            Workbook(piles: "K1 P1 -7; K2 P1 -2; K3 P2 -3");
            Assert.Empty(_project.Meet(_excel, null).News.Notes);
            Writes();
            Assert.Equal(("K9 P1 -7; K2 P1 -20; K3 P2 -3", "K9 P1 -7; K2 P1 -20; K3 P2 -3"), (Here("piles"), Excel("piles")));
        }

        // The file has 160, with dates of another year, so it was not taken. The window has 150 as before, or another value, and the program ends: the project
        // is unsaved still when it comes back, also once it has 150 again.
        [Theory]
        [InlineData(150)]
        [InlineData(170)]
        public void A_file_that_was_not_taken_leaves_the_project_unsaved_after_the_program_ends(int pitch)
        {
            Meets();
            var file = ProjectFileRead.Of(Tables("P1 600 160; P2 700 200", Zones, Piles), new string[0], new UnreadCell[0], null, null, true);
            _project.BookSaved(new MadeUpFiles.Version(file, ++_versions), true);
            _project.BookClosed();
            if (pitch != 150) _project.Set("types", "P1", "Pitch", pitch);
            _rig.CopyTimePasses();
            OpenProject back = new Rig(_rig, _product).Projects.BringBackAsync().Result.Single();
            if (pitch != 150) back.Set("types", "P1", "Pitch", 150);
            Assert.Equal((ProjectState.UnsavedChanges, true), (back.State, back.HasUnsavedWork));
        }

        // A formula with no saved value, or dates that count from another year: the file is not taken, and a save does not go over it.
        [Theory]
        [InlineData(false, true)]
        [InlineData(true, true)]
        [InlineData(false, false)]
        [InlineData(true, false)]
        public void A_saved_file_that_cannot_be_taken_whole_is_not_taken(bool isDate, bool isRead)
        {
            Meets();
            var unread = isDate ? new UnreadCell[0] : new[] { new UnreadCell("types", "Diameter", 5, UnreadReason.NoSavedValue) };
            var file = ProjectFileRead.Of(Tables("P1 _ 150; P2 700 200", Zones, Piles), new string[0], unread, null, null, isDate);
            _rig.Files.Files[Rig.TowerA] = file;
            Assert.False(_project.BookSaved(new MadeUpFiles.Version(file, ++_versions), isRead).IsTaken);
            _project.BookClosed();
            Assert.Equal((Types, ProjectState.UnsavedChanges, true), (Here("types"), _project.State, _project.HasUnsavedWork));
            _project.Set("types", "P1", "Pitch", 160);
            Assert.NotEqual(FileProblem.None, _rig.Projects.SaveAsync(_project).Result.Problem);
            Assert.Same(file, _rig.Files.Files[Rig.TowerA]);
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
            for (int seed = 0; seed < 450; seed++)
            {
                var random = new Random(seed);
                bool hasFormulas = seed % 3 == 1;

                // Then a third of them start with tables that lack a column of the product's: it comes with its first value, from whichever side (#2643).
                WithNotes(seed >= 300, hasFormulas ? Noted.Concat(new[] { "Twice" }).ToArray() : Noted, Enumerable.Range(1, 4).Select(i => Pile("K" + (seed % 3 == 0 ? (i + 1) / 2 : i), -i, "n" + i).Concat(hasFormulas ? new[] { CellValue.FromText((-2 * i).ToString()) } : new CellValue[0]).ToArray()).ToArray());
                if (hasFormulas)
                {
                    CellValue TwiceOrNone(RowSnapshot r) => r["Level"].IsBlank ? CellValue.FromText("none") : Twice(r);
                    foreach (string key in new[] { "K1", "K2", "K3", "K4" }) _excel.Works("piles", key, "Twice", TwiceOrNone);
                    _excel.Formula = ("piles", "Twice", TwiceOrNone);
                    _excel.WorksOut = true;
                }
                int next = 10;
                var typedOver = new HashSet<string>();
                for (int round = 0; round < 4; round++)
                {
                    string Where() => $"Seed {seed}, round {round}";
                    var gone = new HashSet<string>();
                    bool wasRefused = false;
                    void ChangesThere()
                    {
                        for (int i = random.Next(3); i > 0; i--)
                        {
                            string[] there = NotesThere();
                            int[] filled = Enumerable.Range(0, there.Length).Where(r => _excel.IsFilled("piles", r)).ToArray();
                            int row = filled.Length == 0 ? -1 : filled[random.Next(filled.Length)], kind = random.Next(hasFormulas ? 8 : 7);
                            if (kind == 0 || row < 0) _excel.Adds("piles", random.Next(there.Length + 1), ("Mark", CellValue.FromText("K" + (seed % 3 == 0 ? random.Next(1, 4) : ++next))), ("Type", CellValue.FromText("P1")), ("Mine", CellValue.FromText("n" + ++next)));
                            else if (kind == 1) { gone.Add(there[row]); typedOver.Remove(there[row]); _excel.Deletes("piles", row); }
                            else if (kind == 2) _excel.Moves("piles", row, random.Next(there.Length));
                            else if (kind == 3) Types(random.Next(2), "types", "Pitch", CellValue.FromNumber(random.Next(100, 110)));
                            else if (kind == 4) _excel.Adds("piles", random.Next(there.Length + 1));
                            else if (kind == 5 && random.Next(2) == 0) _excel.Moves("zones", random.Next(3), random.Next(3));
                            else if (kind == 5) Types(random.Next(3), "zones", "Length", CellValue.FromNumber(random.Next(1, 9)));
                            else if (kind == 6) _excel.Type("piles", row, "Level", CellValue.FromNumber(-random.Next(1, 5)));
                            else if (there[row].Length > 0) { typedOver.Add(there[row]); _excel.Type("piles", row, "Twice", CellValue.FromText("typed")); }
                        }
                    }

                    // Where the table lacks the column, the user gives it one, as they had to before the window could.
                    void Types(int row, string id, string header, CellValue value)
                    {
                        _excel.HasColumn(id, header);
                        _excel.Type(id, row, header, value);
                    }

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
                    ChangesThere();
                    ChangesHere();
                    Assert.Equal(WriteOutcome.Written, _project.Meet(_excel, _asked).Outcome);
                    if (random.Next(3) == 0)
                    {
                        _excel.RefuseAt = random.Next(1, 4);
                        _excel.Done = random.Next(6);
                        _excel.TakesBack = random.Next(2) == 0;
                        bool isBusyAfter = random.Next(2) == 0;
                        BusyAfter(isBusyAfter, "piles");
                        wasRefused = _project.WriteTo(_excel).Outcome != WriteOutcome.Written;
                        _excel.RefuseAt = 0;
                        _excel.BusyTable = null;
                        BusyAfter(false, null);

                        // The user goes on here, and nobody touches the workbook: the next look brings nothing, and takes nothing away.
                        ChangesHere();
                        string mine = Typed();
                        Assert.True(_project.Meet(_excel, _asked).News == null, Where() + ": a refusal is news.");
                        Assert.True(mine == Typed(), $"{Where()}:\n{mine}\n{Typed()}");
                    }
                    BusyAfter(random.Next(3) == 0, "piles");
                    BookAnswer written = WritesAll();
                    bool isUnseen = _excel.BusyTable != null;
                    _excel.BusyTable = null;
                    BusyAfter(false, null);
                    if (isUnseen)
                    {
                        // As the user presses it again. Not in every round: what is done there before the next look is the user's then too.
                        Assert.True(written.Outcome == WriteOutcome.Busy, Where() + ": it cannot be seen.");
                        written = new BookAnswer(null);
                        if (random.Next(2) == 0 || hasFormulas)
                        {
                            Assert.True(_project.Meet(_excel, _asked).News == null, Where() + ": nothing was done there.");
                            written = WritesAll();
                        }
                    }
                    Assert.True(written.Outcome == WriteOutcome.Written, $"{Where()}: {written.Outcome} {written.TableId} {written.Detail}");
                    foreach (string id in new[] { "types", "zones", "piles" }) Assert.True(Here(id) == Excel(id) && AreAlike(id), $"{Where()}, {id}:\n{Here(id)}\n{Excel(id)}");
                    string[] now = NotesThere();
                    Assert.True(_excel.WrittenOver == 0, Where() + ": a formula was written over.");
                    if (hasFormulas)
                        foreach (RowSnapshot pile in _excel.Rows("piles"))
                        {
                            bool isTyped = typedOver.Contains(pile["Mine"].ToString());
                            Assert.True(_excel.Formulas("piles").Any(f => f.SheetRow == pile.SheetRow && f.Column == _excel.Read(Schema("piles")).Snapshot.Headers.ToList().IndexOf("Twice")) != isTyped && (!isTyped || pile["Twice"].Text == "typed"), $"{Where()}: {pile.Key} has a formula, or what was typed over it, no longer.");
                        }

                    // A name that is alone on both sides is one row, so one of two of a name takes the row of the other where that went since a refusal.
                    foreach ((int number, string note) in _excel.Numbers("piles").Zip(now, (n, note) => (n, note)).Where(_ => !wasRefused || seed % 3 != 0))
                        Assert.True(!notes.TryGetValue(number, out string was) || was == note, $"{Where()}: a row has the note '{note}' and had '{was}'.");
                    if (seed % 3 != 0) foreach (KeyValuePair<int, string> row in notes.Where(n => n.Value.Length > 0 && now.Contains(n.Value) && !gone.Contains(n.Value))) Assert.True(_excel.Numbers("piles").Contains(row.Key), $"{Where()}: the row of '{row.Value}' went out and came again.");
                    Assert.True(before.Where(n => !gone.Contains(n)).All(now.Contains), $"{Where()}: a pile that nobody deleted is gone. {string.Join(" ", before)} - {string.Join(" ", gone)} -> {string.Join(" ", now)}");
                    if (random.Next(2) == 0)
                    {
                        // Only the workbook is changed now, right after the write: the window ends as Excel has it.
                        ChangesThere();
                        Meets(_asked);
                        foreach (string id in new[] { "types", "zones", "piles" }) Assert.True(Here(id) == Excel(id) && AreAlike(id), $"{Where()}, {id}, from Excel alone:\n{Here(id)}\n{Excel(id)}");
                    }
                    Assert.True(_project.Meet(_excel, _asked).News == null, Where() + ": something is left to take in.");
                    if (random.Next(4) != 0) continue;

                    // What came can have ended a question, which is still in the workbook.
                    Assert.Equal(WriteOutcome.Written, WritesAll().Outcome);
                    Saves();
                    Assert.True(_project.State == ProjectState.Saved && !_project.HasUnsavedWork, Where() + ": it is saved.");
                }
            }
        }

        // Not only in how they are written: 7 is no text.
        private bool AreAlike(string id)
        {
            IReadOnlyList<CellValue>[] here = _project.Tables.ContentOf(id).Rows.Where(r => r.Any(c => !c.IsBlank)).ToArray();
            List<RowSnapshot> there = _excel.Rows(id);
            return here.Length == there.Count && here.Zip(there, (mine, row) => mine.Select((cell, c) => ProjectJoin.Alike(cell, row.At(c))).All(alike => alike)).All(alike => alike);
        }

        // All that the project holds but what formulas give, which comes in by itself.
        private string Typed() => Here("types") + " | " + Here("zones") + " | " + Rows(_project.Tables.ContentOf("piles").Rows.Where(r => r.Any(c => !c.IsBlank)).Select(r => (IReadOnlyList<CellValue>)r.Take(Noted.Length).ToArray()));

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
            List<int> rows = _excel.Numbers("zones").ToList();
            _project.Do(b => b.InsertRow("zones", 0, new Dictionary<string, CellValue> { ["Type"] = CellValue.FromText("P1"), ["No."] = CellValue.FromNumber(3), ["Length"] = CellValue.FromNumber(5) }));
            foreach ((int row, int no) in new[] { (2, 13), (1, 12), (0, 11), (2, 3), (1, 2), (0, 1) }) InHere("zones", row, "No.", no);
            Assert.Equal("P1 1 5; P1 2 10; P1 3 20; P2 1 30", Here("zones"));
            Meets();
            Writes();
            Assert.Equal(("P1 1 5; P1 2 10; P1 3 20; P2 1 30", (ProjectNews)null), (Excel("zones"), _project.Meet(_excel, null).News));

            // The rows of the three zones that were there are theirs still.
            Assert.Equal(rows, _excel.Numbers("zones").Skip(1));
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

        [Fact]
        public void A_pile_that_was_renamed_here_and_written_is_known_there_by_its_new_name()
        {
            Meets();
            _project.Rename("K1", "K9", "piles");
            Meets();
            Writes();
            _excel.Deletes("piles", 0);
            Assert.Equal(1, _project.Meet(_excel, null).News.Arrivals.Single().Deleted);
            Assert.Equal("K2 P1 -2; K3 P2 -3", Here("piles"));
        }

        // K4 came there before the write stopped, and is renamed here then. What Excel changes in its row goes to the new name.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_rename_after_a_refusal_is_followed(bool isBusyAfter)
        {
            Meets();
            _project.Do(b => b.InsertRow("piles", 3, new Dictionary<string, CellValue> { ["Mark"] = CellValue.FromText("K4") }));
            _project.Set("piles", "K1", "Level", -7);
            Meets();
            _excel.RefuseAt = 2;
            BusyAfter(isBusyAfter, "piles");
            Assert.Equal(WriteOutcome.Busy, _project.WriteTo(_excel).Outcome);
            _excel.BusyTable = null;
            int row = _excel.Numbers("piles")[3];
            _project.Rename("K4", "K5", "piles");
            Cell("piles", "K4", "Level", -9);
            Meets();
            Writes();
            string wanted = "K1 P1 -7; K2 P1 -2; K3 P2 -3; K5 _ -9";
            Assert.Equal((wanted, wanted, row), (Here("piles"), Excel("piles"), _excel.Numbers("piles")[3]));
        }

        // K1 is K9 here, and was deleted. Excel refused that, and an Undo brings K9 back: it is the K1 of the workbook still.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void An_undo_after_a_refused_deletion_brings_the_same_pile_back(bool isBusyAfter)
        {
            Meets();
            _project.Rename("K1", "K9", "piles");
            GoneHere("piles", 0);
            Meets();
            _excel.RefuseAt = 1;
            BusyAfter(isBusyAfter, "piles");
            Assert.Equal(WriteOutcome.Busy, _project.WriteTo(_excel).Outcome);
            _excel.BusyTable = null;
            Assert.Equal(EditStatus.Written, _project.Edits.Undo().Status);
            Cell("piles", "K1", "Level", -7);
            Assert.Empty(_project.Meet(_excel, null).News.Notes);
            Writes();
            Assert.Equal(("K9 P1 -7; K2 P1 -2; K3 P2 -3", "K9 P1 -7; K2 P1 -2; K3 P2 -3"), (Here("piles"), Excel("piles")));
        }

        // The same after a look that brought something else.
        [Fact]
        public void An_undo_after_a_look_that_brought_something_brings_the_same_pile_back()
        {
            Meets();
            _project.Rename("K1", "K9", "piles");
            GoneHere("piles", 0);
            Cell("types", "P2", "Pitch", 210);
            Meets();
            Assert.Equal(EditStatus.Written, _project.Edits.Undo().Status);
            Cell("piles", "K1", "Level", -7);
            Meets();
            Assert.Equal("K9 P1 -7; K2 P1 -2; K3 P2 -3", Here("piles"));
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
            BusyAfter(true, "piles");
            Assert.Equal(WriteOutcome.Busy, _project.WriteTo(_excel).Outcome);
            int row = _excel.Numbers("piles")[3];
            _project.Rename("K4", "K5", "piles");
            _rig.Files.Files[Rig.TowerA] = ProjectFileRead.Of(Tables("P1 610 150; P2 700 200", Zones, Piles), new string[0], new UnreadCell[0], null, null, false);
            Assert.Equal(FileProblem.None, _rig.Projects.SaveAsync(_project).Result.Problem);
            string wanted = "K9 P1 -1; K2 P1 -2; K3 P2 -3; K5 _ _";
            _excel.BusyTable = null;
            Assert.Null(_project.Meet(_excel, null).News);
            Assert.Equal(("P1 610 150; P2 700 200", wanted), (Here("types"), Here("piles")));
            Writes();
            Assert.Equal((wanted, row), (Excel("piles"), _excel.Numbers("piles")[3]));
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
