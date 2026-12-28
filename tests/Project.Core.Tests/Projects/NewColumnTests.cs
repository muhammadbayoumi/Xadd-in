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
    /// A project made before the product had a column takes a value in it (#2643): the column comes with its first value, as the table's last one, in the
    /// project, in its file, in its open workbook, and where two versions are joined. Opening the project changes nothing, and an Undo leaves nothing unsaved.
    /// </summary>
    public class NewColumnTests
    {
        private readonly Rig _rig = new Rig(new PileX(format: ProjectQuestionTests.Format));
        private OpenProject _project;

        public NewColumnTests()
        {
            Saves(Types("P1 600; P2 700"));
            _project = _rig.Opened();
        }

        private static TableContent Types(string rows, params string[] more) => ProjectJoinTests.Table("types", rows, new[] { "Type", "Diameter" }.Concat(more).ToArray());

        private static TableContent[] Tables(TableContent types) =>
            new[] { types, ProjectJoinTests.Table("zones", "P1 1 10", "Type", "No.", "Length"), ProjectJoinTests.Table("piles", "K1 P1 -1", "Mark", "Type", "Level") };

        // Another program saves the file.
        private void Saves(TableContent types) => _rig.Files.Files[Rig.TowerA] = ProjectFileRead.Of(Tables(types), new string[0], new UnreadCell[0], null, null, false);

        private static string Text(TableContent table) =>
            string.Join(",", table.Headers) + ": " + string.Join("; ", table.Rows.Select(r => string.Join(" ", r.Select(c => c.IsBlank ? "_" : c.ToString()))));

        private string Here => Text(_project.Tables.ContentOf("types"));

        private string File => Text(_rig.Files.Files[Rig.TowerA].Tables.Single(t => t.TableId == "types"));

        private string Saved()
        {
            Assert.Equal(FileProblem.None, _rig.Projects.SaveAsync(_project).Result.Problem);
            return File;
        }

        [Fact]
        public void The_column_comes_with_its_first_value_and_goes_into_the_file()
        {
            Assert.Equal(("Type,Diameter: P1 600; P2 700", ProjectState.Saved), (Here, _project.State));
            _project.Set("types", "P2", "Pitch", 200);
            Assert.Equal(("Type,Diameter,Pitch: P1 600 _; P2 700 200", ProjectState.UnsavedChanges), (Here, _project.State));
            Assert.Equal(Here, Saved());
            Assert.DoesNotContain(_project.Edits.Current.Tables["types"].Problems, p => p.Header == "Pitch");

            _rig.Projects.Close(_project);
            _project = _rig.Opened();
            Assert.Equal("Type,Diameter,Pitch: P1 600 _; P2 700 200", Here);
        }

        [Fact]
        public void A_project_that_never_uses_it_never_gets_it()
        {
            _project.Set("types", "P2", "Diameter", 710);
            _project.Set("types", "P2", "Pitch", null);
            Assert.Equal("Type,Diameter: P1 600; P2 710", Saved());
        }

        [Fact]
        public void An_undo_leaves_nothing_unsaved_and_a_redo_brings_the_value_back()
        {
            _project.Set("types", "P1", "Pitch", 150);
            Assert.Equal(EditStatus.Written, _project.Edits.Undo().Status);
            Assert.Equal((ProjectState.Saved, false), (_project.State, _project.HasUnsavedWork));
            Assert.True(_project.Edits.Current.Tables["types"].Rows.All(r => r["Pitch"].IsBlank));
            Assert.Equal(EditStatus.Written, _project.Edits.Redo().Status);
            Assert.Equal(("Type,Diameter,Pitch: P1 600 150; P2 700 _", ProjectState.UnsavedChanges), (Here, _project.State));
            Assert.Equal(Here, Saved());
        }

        // A new type typed or pasted with a pitch lost that pitch without a word.
        [Fact]
        public void A_new_row_brings_it_too()
        {
            _project.Do(b => b.InsertRow("types", 2, new Dictionary<string, CellValue> { ["Type"] = CellValue.FromText("P3"), ["Diameter"] = CellValue.FromNumber(800), ["Pitch"] = CellValue.FromNumber(250) }));
            Assert.Equal("Type,Diameter,Pitch: P1 600 _; P2 700 _; P3 800 250", Here);
            _project.Delete("P3");
            _project.Edits.Undo();
            Assert.Equal("Type,Diameter,Pitch: P1 600 _; P2 700 _; P3 800 250", Here);
        }

        // A renamed type that was deleted, and comes back by an Undo while the column stays, is the file's one still. Else the join would keep both.
        [Fact]
        public void A_renamed_type_that_an_undo_brings_back_beside_it_is_known()
        {
            _project.Rename("P2", "P5");
            _project.Delete("P5");
            _project.Set("types", "P1", "Pitch", 150);
            _project.Edits.Undo();
            _project.Edits.Undo();
            Assert.Equal("Type,Diameter,Pitch: P1 600 _; P5 700 _", Here);
            Saves(Types("P1 600; P2 710"));
            Assert.Equal("Type,Diameter: P1 600; P5 710", Saved());
        }

        // One that is typed under that name, and has a value in the column, is a new type: the one that went had none.
        [Fact]
        public void A_new_type_with_the_name_of_a_renamed_one_that_went_is_a_new_one()
        {
            _project.Rename("P2", "P5");
            _project.Delete("P5");
            _project.Do(b => b.InsertRow("types", 1, new Dictionary<string, CellValue> { ["Type"] = CellValue.FromText("P5"), ["Diameter"] = CellValue.FromNumber(700), ["Pitch"] = CellValue.FromNumber(250) }));
            Saves(Types("P1 600; P2 710"));
            Assert.Equal("Type,Diameter,Pitch: P1 600 _; P2 710 _; P5 700 250", Saved());
        }

        // ---- Two versions

        [Fact]
        public void Another_programs_file_that_lacks_it_gets_it_in_the_join()
        {
            _project.Set("types", "P1", "Pitch", 150);
            Saves(Types("P1 600 mine; P2 710 _", "Notes"));
            Assert.Equal("Type,Diameter,Notes,Pitch: P1 600 mine 150; P2 710 _ _", Saved());
            Assert.DoesNotContain(_project.TakeIn().Notes, n => n.Kind == JoinNoteKind.ColumnGone);
            Assert.Equal((File, ProjectState.Saved), (Here, _project.State));
        }

        [Fact]
        public void One_that_both_sides_added_is_one_column()
        {
            _project.Set("types", "P1", "Pitch", 150);
            Saves(ProjectJoinTests.Table("types", "160 P1 600; 200 P2 700", "Pitch", "Type", "Diameter"));
            Assert.Equal("Pitch,Type,Diameter: 160 P1 600; 200 P2 700", Saved());
            JoinCell twice = _project.TakeIn().Notes.Single().Cells.Single();
            Assert.Equal((150, 160), (twice.Here.Number, twice.There.Number));
        }

        // It was there, with something in it, and another program took it out: that is the other program's change, and told as ever.
        [Fact]
        public void One_that_went_there_with_what_it_held_is_not_brought_back()
        {
            _project.Set("types", "P2", "Pitch", 200);
            Saved();
            _project.Set("types", "P2", "Pitch", 210);
            Saves(Types("P1 600; P2 700"));
            Assert.Equal("Type,Diameter: P1 600; P2 700", Saved());
            Assert.Equal(JoinNoteKind.ColumnGone, _project.TakeIn().Notes.Single().Kind);
        }

        // An Undo left it with nothing in it, that was saved, and another program saved the file as it knows it.
        [Fact]
        public void One_that_held_nothing_and_went_there_comes_again_with_a_value()
        {
            _project.Set("types", "P2", "Pitch", 200);
            _project.Edits.Undo();
            _project.Set("types", "P1", "Diameter", 610);
            Assert.Equal("Type,Diameter,Pitch: P1 610 _; P2 700 _", Saved());
            _project.Set("types", "P2", "Pitch", 210);
            Saves(Types("P1 610; P2 720"));
            Assert.Equal("Type,Diameter,Pitch: P1 610 _; P2 720 210", Saved());
            Assert.DoesNotContain(_project.TakeIn().Notes, n => n.Kind == JoinNoteKind.ColumnGone);
        }

        // ---- The open workbook

        private ExcelLike _excel;

        private string There() => Text(OpenProject.ContentOf(_excel.Read(ProjectQuestionTests.Format.Tables[0]).Snapshot));

        private void Meets() => Assert.Equal(WriteOutcome.Written, _project.Meet(_excel, null).Outcome);

        [Fact]
        public void The_open_workbook_gets_it_behind_the_users_own()
        {
            _excel = new ExcelLike(ProjectQuestionTests.Format, Tables(Types("P1 600 mine; P2 700 _", "Notes")));
            _project.Set("types", "P1", "Pitch", 150);
            Meets();
            Assert.Equal("Type,Diameter,Notes: P1 600 mine; P2 700 _", There());
            Assert.Equal(WriteOutcome.Written, _project.WriteTo(_excel).Outcome);
            Assert.Equal(("Type,Diameter,Notes,Pitch: P1 600 mine 150; P2 700 _ _", There()), (There(), Here));

            // The next look finds nothing new, and a value typed there comes in as in any column.
            Assert.Null(_project.Meet(_excel, null).News);
            _excel.Type("types", "P2", "Pitch", 220);
            Meets();
            Assert.Equal("Type,Diameter,Notes,Pitch: P1 600 mine 150; P2 700 _ 220", Here);
        }

        // Excel makes the column and the value by two calls, and can stop before either.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_write_that_was_refused_is_done_the_next_time(bool isColumnThere)
        {
            _excel = new ExcelLike(ProjectQuestionTests.Format, Tables(Types("P1 600; P2 700"))) { RefuseAt = 1 };
            if (isColumnThere) _excel.Refusing = () => _excel.HasColumn("types", "Pitch");
            _project.Set("types", "P1", "Pitch", 150);
            Meets();
            BookAnswer answer = _project.WriteTo(_excel);
            Assert.Equal((WriteOutcome.Busy, null), (answer.Outcome, answer.News));
            Assert.Equal("Type,Diameter,Pitch: P1 600 150; P2 700 _", Here);
            _excel.Refusing = () => { };
            Assert.Null(_project.Meet(_excel, null).News);
            Assert.Equal(WriteOutcome.Written, _project.WriteTo(_excel).Outcome);
            Assert.Equal(Here, There());
        }

        // Excel stopped in the deletion, before it came to the new column, and was busy still when the window looked. What went there is known at the next look
        // all the same, so what the Undo brought back here meanwhile was not deleted there.
        [Fact]
        public void A_type_that_an_undo_brings_back_after_half_a_deletion_stays()
        {
            Saves(Types("P1 600; P2 700; P3 800"));
            _rig.Projects.Close(_project);
            _project = _rig.Opened();
            _excel = new ExcelLike(ProjectQuestionTests.Format, Tables(Types("P1 600; P2 700; P3 800"))) { RefuseAt = 1, Done = 1 };
            _project.Set("types", "P1", "Pitch", 150);
            _project.Do(b => b.DeleteRow("types", _project.Row("types", "P2")).DeleteRow("types", _project.Row("types", "P3")));
            Meets();
            _excel.Refusing = () => _excel.BusyTable = "types";
            Assert.Equal(WriteOutcome.Busy, _project.WriteTo(_excel).Outcome);
            _excel.Refusing = () => { };
            _excel.BusyTable = null;
            Assert.Equal("Type,Diameter: P1 600; P2 700", There());

            _project.Edits.Undo();
            Meets();
            Assert.Equal("Type,Diameter,Pitch: P1 600 150; P2 700 _; P3 800 _", Here);
            Assert.Equal(WriteOutcome.Written, _project.WriteTo(_excel).Outcome);
            Assert.Equal(Here, There());
        }

        // The file has the empty column that an Undo left, and the user takes it out in Excel: nothing is changed by that.
        [Fact]
        public void An_empty_one_that_goes_in_Excel_is_no_change()
        {
            Saves(Types("P1 600 _; P2 700 _", "Pitch"));
            _rig.Projects.Close(_project);
            _project = _rig.Opened();
            _excel = new ExcelLike(ProjectQuestionTests.Format, Tables(Types("P1 600; P2 700")));
            Assert.Null(_project.Meet(_excel, null).News);
            Assert.Equal((ProjectState.Saved, false), (_project.State, _project.HasUnsavedWork));
            Assert.Equal(WriteOutcome.Written, _project.WriteTo(_excel).Outcome);
            Assert.Equal("Type,Diameter: P1 600; P2 700", There());
        }

        // A save by the window would lose it otherwise.
        [Fact]
        public void An_empty_column_of_the_users_own_comes_in()
        {
            _excel = new ExcelLike(ProjectQuestionTests.Format, Tables(Types("P1 600; P2 700")));
            Meets();
            _excel.HasColumn("types", "Notes");
            Meets();
            Assert.Equal("Type,Diameter,Notes: P1 600 _; P2 700 _", Here);
        }

        // Where Excel only tells that a formula is somewhere in the table, a column that is not there yet can hold none.
        [Fact]
        public void Where_nobody_can_tell_the_formulas_it_comes_all_the_same()
        {
            _excel = new ExcelLike(ProjectQuestionTests.Format, Tables(Types("P1 600 _; P2 700 _", "Notes"))) { IsVague = true };
            _excel.Works("types", "P1", "Notes", r => CellValue.FromText("d" + r["Diameter"]));
            _project.Set("types", "P1", "Pitch", 150);
            Meets();
            Assert.Equal(WriteOutcome.Written, _project.WriteTo(_excel).Outcome);
            Assert.EndsWith("Pitch: P1 600 d600 150; P2 700 _ _", There());
        }
    }
}
