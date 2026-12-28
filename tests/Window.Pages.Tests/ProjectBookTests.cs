using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.projects;
using mbi.window.core;
using mbi.window.pages;
using Platform.Tests.ProjectList;
using Xunit;

namespace Window.Pages.Tests
{
    /// <summary>
    /// A project and its workbook in the spreadsheet program, as a window has them (#1956, sections 4.1 and 4.3): Open in Excel, coming back, saving through
    /// the open workbook, and what the user does there. What the join itself does is held in the core (<c>BookTests</c>).
    /// </summary>
    public sealed class ProjectBookTests : IDisposable
    {
        private readonly Rig _rig;
        private readonly MadeUpWindow _window = new MadeUpWindow();
        private readonly MadeUpExcel _excel;
        private readonly ProjectPlaces _places;
        private ProjectActions _one;

        public ProjectBookTests()
        {
            _rig = new Rig();
            _excel = new MadeUpExcel(_rig.PileX.Format, _rig.Files);
            _places = new ProjectPlaces(_rig.Projects, _window, _excel);
            _one = _places.Of(_rig.Opened());
        }

        public void Dispose()
        {
            _places.Dispose();
            _rig.Projects.Dispose();
        }

        private MadeUpExcel.Book Book => _excel.Only;

        private void Press(PageAction button)
        {
            Assert.True(new ButtonSlot(ButtonScope.PerProduct, button.Id, null, button.Action).Press(), button.Label);
            _window.Run();
        }

        private void Press(string label) => Press(_one.Banners.SelectMany(b => b.Actions).Single(a => a.Label == label));

        private void ComesBack()
        {
            _places.ComeBack();
            _window.Run();
        }

        private string Says => string.Join(" / ", _one.Banners.Select(b => b.Text + string.Concat(b.Actions.Select(a => " [" + a.Label + "]"))));

        private static string Rows(IEnumerable<RowSnapshot> rows) => string.Join("; ", rows.Select(r => r["Type"] + " " + (r["Diameter"].IsBlank ? "_" : r["Diameter"].ToString())));

        private string Here => Rows(_one.Project.Edits.Current.Tables["types"].Rows);

        private string There => Rows(Book.Sheets.Rows("types"));

        private string File(string path = Rig.TowerA) => string.Join("; ", _rig.Files.Files[path].Tables.Single(t => t.TableId == "types").Rows.Select(r => r[0] + " " + (r[1].IsBlank ? "_" : r[1].ToString())));

        // ---- Open in Excel

        [Fact]
        public void Open_in_Excel_writes_what_is_unsaved_into_the_workbook_and_saves_nothing()
        {
            string was = File();
            _one.Project.Set("types", "P1", "Diameter", 700);
            Assert.Equal("Open in Excel", _one.OpenThere.Label);
            Press(_one.OpenThere);
            Assert.Equal((Here, was), (There, File()));
            Assert.Equal((1, 1, 0, 0), (_window.Minimized, Book.Shown, Book.Saves, _rig.Files.Saves.Count));
            Assert.Equal(("", "Unsaved changes"), (Says, _one.State.Text));

            // Once more: the workbook that is open is shown.
            Press(_one.OpenThere);
            Assert.Equal((2, 2), (_window.Minimized, Book.Shown));
        }

        [Fact]
        public void A_project_with_no_file_is_saved_first()
        {
            _one = _places.Of(_rig.Projects.New(_rig.PileX));
            _one.Project.Add("P7");
            _window.Chosen.Enqueue(null);
            Press(_one.OpenThere);
            Assert.Equal((0, null), (_window.Minimized, _one.Project.Path));

            Press(_one.OpenThere);
            Assert.Equal((1, Rig.Ramp, Rig.Ramp, "P7 900"), (_window.Minimized, _one.Project.Path, Book.Path, There));
            Assert.StartsWith("Saved", _one.State.Text);
        }

        [Fact]
        public void What_is_being_typed_is_finished_first()
        {
            _window.Typing = _one.Project;
            _window.Ending = () => _one.Project.Set("types", "P1", "Diameter", 700);
            Press(_one.OpenThere);
            Assert.Contains("P1 700", There);

            _window.CannotEnd = "The new row has no name.";
            Press(_one.OpenThere);
            Assert.Equal((1, "The new row has no name."), (_window.Minimized, Says));
        }

        [Fact]
        public void A_file_that_does_not_open_there_leaves_the_window_as_it_is_and_says_why()
        {
            _excel.Refusal = "Excel can't open two files named Tower A.xlsx. Close the other one first.";
            Press(_one.OpenThere);
            Assert.Equal((0, _excel.Refusal), (_window.Minimized, Says));
            _excel.Refusal = null;
            Press(_one.OpenThere);
            Assert.Equal((1, ""), (_window.Minimized, Says));
        }

        [Theory]
        [InlineData(WriteOutcome.Busy, "Excel is busy. Finish the cell that is being edited there, or close its dialog. Then press Open in Excel again.")]
        [InlineData(WriteOutcome.Locked, "The sheet Types is protected in Excel. Unprotect it. Then press Open in Excel again.")]
        [InlineData(WriteOutcome.Moved, "Excel changed Types just now. Press Open in Excel again.")]
        [InlineData(WriteOutcome.Failed, "Excel refused it in Types. The reason is in the Log Viewer. Press Open in Excel again.")]
        public void A_table_that_is_refused_is_named_and_the_window_stays(WriteOutcome refusal, string says)
        {
            _one.Project.Set("types", "P1", "Diameter", 700);
            _excel.Opens();
            Book.Sheets.RefuseAt = 1;
            Book.Sheets.Refusal = refusal;
            Press(_one.OpenThere);
            Assert.Equal((0, 0, says), (_window.Minimized, Book.Shown, Says));
            Assert.Equal(refusal == WriteOutcome.Failed, _rig.Logged.Any(l => l.Contains("Excel says no.")));
            Press(_one.OpenThere);
            Assert.Equal((1, "", Here), (_window.Minimized, Says, There));
        }

        // The table is gone from the workbook. The user is told, and gets there to see to it; a save would leave out what the project has.
        [Fact]
        public void A_table_that_is_gone_there_keeps_nobody_from_going_there()
        {
            Press(_one.OpenThere);
            Book.Sheets.Removes("types");
            _one.Project.Set("types", "P2", "Diameter", 700);
            Press(_one.OpenThere);
            Assert.Equal((2, "Excel has no Types any more, so it is kept as here."), (_window.Minimized, Says));
            Press(_one.Save);
            Assert.Equal(0, Book.Saves);
            Assert.Contains("Tower A was not saved. Tower A.xlsx has no Types in Excel any more, so what the project has there cannot go into it. [Save again] [Save as…]", Says);
            Press("Save as…");
            Assert.Equal((Rig.Ramp, Here), (_one.Project.Path, File(Rig.Ramp)));
        }

        // Unsaved work came back, and the user goes on with it in Excel. Discard would bring it back from there.
        [Fact]
        public void Work_that_came_back_and_went_to_Excel_is_not_discarded_any_more()
        {
            _one.Project.Set("types", "P1", "Diameter", 700);
            _rig.CopyTimePasses();
            var rig = new Rig(_rig);
            var excel = new MadeUpExcel(rig.PileX.Format, rig.Files);
            using (var places = new ProjectPlaces(rig.Projects, _window, excel))
            {
                places.Begin();
                Assert.True(System.Threading.SpinWait.SpinUntil(() => { _window.Run(); return places.All.Count == 1; }, TimeSpan.FromSeconds(20)));
                ProjectActions back = places.All.Single();
                Assert.Contains(back.Banners.SelectMany(b => b.Actions), a => a.Label == "Discard…");
                Press(back.OpenThere);
                Assert.Empty(back.Banners);
                Assert.Contains("P1 700", Rows(excel.Only.Sheets.Rows("types")));
            }
        }

        [Fact]
        public void A_newer_versions_file_opens_as_it_is()
        {
            _rig.Files.Put(Rig.Ramp, readOnly: "A newer version saved it.");
            _one = _places.Of(_rig.Opened(Rig.Ramp));
            Press(_one.OpenThere);
            Assert.Equal((1, 1), (_window.Minimized, Book.Shown));
            Book.Sheets.Type("types", "P1", "Diameter", 777);
            ComesBack();
            Assert.DoesNotContain("777", Here);
        }

        [Fact]
        public void A_host_with_no_such_program_has_no_button()
        {
            var places = new ProjectPlaces(_rig.Projects, _window);
            Assert.Null(places.Of(_one.Project).OpenThere);
            places.ComeBack();
            places.Dispose();
        }

        // ---- Coming back

        [Fact]
        public void What_changed_there_comes_in_as_the_window_comes_back()
        {
            Press(_one.OpenThere);
            Book.Sheets.Type("types", "P1", "Diameter", 800);
            ComesBack();
            Assert.Contains("P1 800", Here);
            Assert.Equal(("Read from Excel: 1 value changed in Types.", "Unsaved changes"), (Says, _one.State.Text));

            // Nothing came since: the same is said, and no more.
            ComesBack();
            Assert.Equal("Read from Excel: 1 value changed in Types.", Says);
            _one.Dismiss("project.news.there");
            Assert.Equal("", Says);
        }

        [Fact]
        public void A_typed_value_that_Excels_replaced_is_named_and_one_press_puts_it_back()
        {
            Press(_one.OpenThere);
            Book.Sheets.Type("types", "P1", "Diameter", 800);
            _one.Project.Set("types", "P1", "Diameter", 700);
            ComesBack();
            Assert.Equal("P1, Diameter: 800 from Excel replaced 700 typed here. [Use 700]", Says);
            Press("Use 700");
            Assert.Contains("P1 700", Here);
            Assert.Equal("", Says);
        }

        [Fact]
        public void While_Excel_is_busy_the_window_shows_what_it_had_and_reads_again_on_a_press()
        {
            Press(_one.OpenThere);
            Book.Sheets.Type("types", "P1", "Diameter", 800);
            Book.Sheets.BusyTable = "types";
            string was = Here;
            ComesBack();
            Assert.Equal("Excel is busy. Finish the cell that is being edited there, or close its dialog. Until then this shows what it held before. [Read again]", Says);
            Assert.Equal(was, Here);
            Book.Sheets.BusyTable = null;
            Press("Read again");
            Assert.Equal("Read from Excel: 1 value changed in Types.", Says);
        }

        [Fact]
        public void A_question_is_asked_in_Excels_name_and_is_written_there()
        {
            Press(_one.OpenThere);
            _one.Project.Set("types", "P1", "Diameter", 700);
            Book.Sheets.Deletes("types", 0);
            Book.Sheets.Adds("types", 0, ("Type", CellValue.FromText("P9")), ("Diameter", CellValue.FromNumber(600)));
            ComesBack();
            Assert.Contains("Excel has no P1 any more, and P9 is new there.", Says);
            Press(_one.OpenThere);
            Assert.Contains("P1", Book.Questions);
            Press("P9 is P1 renamed");
            Press(_one.OpenThere);
            Assert.Null(Book.Questions);
        }

        // A workbook that the user opened there, with something typed and not saved.
        [Fact]
        public void A_file_that_is_open_there_already_brings_what_is_unsaved_in_it()
        {
            _rig.Files.Put(Rig.Ramp);
            _excel.Opens(Rig.Ramp).Sheets.Type("types", "P1", "Diameter", 800);
            _window.ToOpen.Enqueue(Rig.Ramp);
            Press(_places.Open);

            // Another thread ends the opening.
            Assert.True(System.Threading.SpinWait.SpinUntil(() => { _window.Run(); return _window.Shown?.Path == Rig.Ramp; }, TimeSpan.FromSeconds(20)));
            _one = _places.Of(_window.Shown);
            Assert.Contains("P1 800", Here);
        }

        // ---- Save, with the workbook open

        [Fact]
        public void Save_goes_through_the_open_workbook()
        {
            Press(_one.OpenThere);
            Book.Sheets.Type("types", "P1", "Diameter", 800);
            _one.Project.Set("types", "P2", "Diameter", 700);
            Press(_one.Save);
            Assert.Equal((Here, Here), (There, File()));
            Assert.Contains("P1 800; P2 700", Here);
            Assert.Equal((1, 1, 0), (Book.Saves, Book.Results, _rig.Files.Saves.Count));
            Assert.Equal("Read from Excel: 1 value changed in Types. / Excel saved Tower A.xlsx with everything changed in it.", string.Join(" / ", _one.Banners.Select(b => b.Text).OrderByDescending(t => t)));
            Assert.StartsWith("Saved", _one.State.Text);

            // It is said once for a workbook, and the next save goes the same way.
            _one.Dismiss(ProjectActions.SavedThereId);
            _one.Dismiss("project.news.there");
            _one.Project.Set("types", "P2", "Diameter", 750);
            Press(_one.Save);
            Assert.Equal((2, "", Here), (Book.Saves, Says, File()));
        }

        [Fact]
        public void A_save_that_Excel_refuses_saves_nothing_and_can_be_pressed_again()
        {
            Press(_one.OpenThere);
            string was = File();
            _one.Project.Set("types", "P2", "Diameter", 700);
            Book.Sheets.RefuseAt = 1;
            Press(_one.Save);
            Assert.Equal("Tower A was not saved. Excel is busy. Finish the cell that is being edited there, or close its dialog. [Save again] [Save as…]", Says);
            Assert.Equal((0, was, "Unsaved changes"), (Book.Saves, File(), _one.State.Text));

            Book.SaveAnswer = WriteResult.Fail(WriteOutcome.Failed, "The disk is full.");
            Press("Save again");
            Assert.Contains("Excel refused it. The reason is in the Log Viewer.", Says);
            Assert.Contains(_rig.Logged, l => l.Contains("The disk is full."));

            Book.SaveAnswer = WriteResult.Written;
            Press("Save again");
            Assert.Equal((1, Here), (Book.Saves, File()));
            Assert.DoesNotContain("not saved", Says);
        }

        [Fact]
        public void A_workbook_that_does_not_take_the_results_is_saved_and_says_so()
        {
            Press(_one.OpenThere);
            Book.NoResults = "The sheet Count is protected.";
            _one.Project.Set("types", "P2", "Diameter", 700);
            Press(_one.Save);
            Assert.Contains("Tower A was saved without its results. The sheet Count is protected.", Says);
            Assert.Equal((1, Here), (Book.Saves, File()));
        }

        [Fact]
        public void A_file_that_cannot_be_read_after_Excel_saved_it_counts_as_unsaved()
        {
            Press(_one.OpenThere);
            _one.Project.Set("types", "P2", "Diameter", 700);
            _rig.Files.OpeningProblem = FileProblem.Held;
            Press(_one.Save);
            Assert.Contains("Excel saved Tower A.xlsx, but it could not be read after that, so Tower A counts as unsaved. It cannot be read.", Says);
            Assert.Equal("Unsaved changes", _one.State.Text);
            _rig.Files.OpeningProblem = FileProblem.None;
            Press(_one.Save);
            Assert.StartsWith("Saved", _one.State.Text);
            Assert.DoesNotContain("could not be read", Says);
        }

        [Fact]
        public void Closing_with_a_save_goes_through_the_workbook_too()
        {
            Press(_one.OpenThere);
            _one.Project.Set("types", "P2", "Diameter", 700);
            string here = Here;
            _window.Answers.Enqueue(ClosingAnswer.Save);
            Press(_one.Close);
            Assert.Empty(_rig.Projects.All);
            Assert.Equal((1, here), (Book.Saves, File()));
        }

        [Fact]
        public void Save_as_writes_another_file_and_the_workbook_is_the_old_ones()
        {
            Press(_one.OpenThere);
            _one.Project.Set("types", "P2", "Diameter", 700);
            Press(_one.SaveAs);
            Assert.Equal((Rig.Ramp, 1, 0), (_one.Project.Path, _rig.Files.Saves.Count, Book.Saves));
            Book.Sheets.Type("types", "P1", "Diameter", 800);
            ComesBack();
            Assert.DoesNotContain("800", Here);
        }

        // The user names the very file that is open there.
        [Fact]
        public void Save_as_over_its_own_file_goes_through_the_workbook()
        {
            Press(_one.OpenThere);
            _one.Project.Set("types", "P2", "Diameter", 700);
            _window.Chosen.Enqueue(Rig.TowerA);
            _window.MayGo = true;
            Press(_one.SaveAs);
            Assert.Equal((1, 0, Here), (Book.Saves, _rig.Files.Saves.Count, File()));
        }

        // ---- What the user does there

        [Fact]
        public void A_save_there_saves_the_project()
        {
            Press(_one.OpenThere);
            Book.Sheets.Type("types", "P1", "Diameter", 800);
            Book.Save();
            _window.Run();
            Assert.Contains("P1 800", Here);
            Assert.StartsWith("Saved", _one.State.Text);
            Assert.Equal("Read from Excel: 1 value changed in Types.", Says);

            // The window's own value was not in it.
            _one.Project.Set("types", "P2", "Diameter", 700);
            Book.Save();
            _window.Run();
            Assert.Equal("Unsaved changes", _one.State.Text);
        }

        [Fact]
        public void A_save_there_while_Excel_cannot_be_read_goes_by_the_file()
        {
            Press(_one.OpenThere);
            Book.Sheets.Type("types", "P1", "Diameter", 800);
            Book.Saving = () => Book.Sheets.BusyTable = "types";
            Book.Save();
            _window.Run();
            Assert.Contains("P1 800", Here);
            Assert.StartsWith("Saved", _one.State.Text);
        }

        [Fact]
        public void Another_name_there_makes_it_another_projects_workbook()
        {
            Press(_one.OpenThere);
            Book.Sheets.Type("types", "P1", "Diameter", 800);
            Book.SavesAs(Rig.Ramp);
            _window.Run();
            Assert.Equal("Excel saved the workbook as Ramp.xlsx, so it is not Tower A's any more. Open that file here to go on with it.", Says);
            Assert.DoesNotContain("800", Here);
            _one.Project.Set("types", "P2", "Diameter", 700);
            Press(_one.Save);
            Assert.Equal((1, Here), (_rig.Files.Saves.Count, File()));
        }

        [Fact]
        public void A_workbook_that_is_closed_unsaved_takes_nothing_from_the_project()
        {
            Press(_one.OpenThere);
            Book.Sheets.Type("types", "P1", "Diameter", 800);
            ComesBack();
            Book.Closes();
            Assert.Contains("P1 800", Here);
            Assert.Equal("Unsaved changes", _one.State.Text);
            Press(_one.Save);
            Assert.Equal((1, Here), (_rig.Files.Saves.Count, File()));

            // Opened again, it is compared with the file.
            Press(_one.OpenThere);
            ComesBack();
            Assert.Equal((Here, 2), (There, _window.Minimized));
        }

        // The workbook is saved and closed at once, before its file was read.
        [Fact]
        public void A_save_and_a_close_there_leave_the_project_saved()
        {
            Press(_one.OpenThere);
            Book.Sheets.Type("types", "P1", "Diameter", 800);
            MadeUpExcel.Book book = Book;
            book.Save();
            book.Closes();
            _window.Run();
            Assert.Contains("P1 800", Here);
            Assert.StartsWith("Saved", _one.State.Text);
            Assert.False(_one.Project.HasBook);
        }

        [Fact]
        public void What_happens_there_during_a_save_waits_for_it()
        {
            Press(_one.OpenThere);
            Book.Sheets.Type("types", "P1", "Diameter", 800);
            _one.Project.Set("types", "P2", "Diameter", 700);
            _window.IsSlow = true;
            Press(_one.Save);
            Assert.False(new ButtonSlot(ButtonScope.PerProduct, "a", null, _one.Save.Action).Press());
            ComesBack();
            Assert.DoesNotContain("800", Here);
            _window.EndsTyping();
            _window.Run();
            Assert.Equal((Here, 1), (File(), Book.Saves));
            Assert.Contains("P1 800; P2 700", Here);
        }

        [Fact]
        public void Each_workbook_is_its_own_projects()
        {
            _rig.Files.Put(Rig.Ramp);
            ProjectActions ramp = _places.Of(_rig.Opened(Rig.Ramp));
            Press(_one.OpenThere);
            MadeUpExcel.Book tower = Book;
            Press(ramp.OpenThere);
            ((MadeUpExcel.Book)_excel.Find(Rig.Ramp)).Sheets.Type("types", "P1", "Diameter", 800);
            tower.Closes();
            ComesBack();
            Assert.DoesNotContain("800", Here);
            Assert.Contains(ramp.Project.Edits.Current.Tables["types"].Rows, r => r["Diameter"] == CellValue.FromNumber(800));
            Assert.Equal((false, true), (_one.Project.HasBook, ramp.Project.HasBook));
        }

        [Fact]
        public void A_window_that_is_gone_hears_nothing_more_of_it()
        {
            Assert.Equal(2, _excel.Listeners);
            _places.Dispose();
            Assert.Equal(0, _excel.Listeners);
        }
    }
}
