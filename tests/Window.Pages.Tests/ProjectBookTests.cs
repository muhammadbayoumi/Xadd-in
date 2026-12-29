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

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Open_in_Excel_keeps_the_table_at_the_press_even_when_the_page_changes_during_save(bool firstSave)
        {
            if (firstSave)
            {
                _one = _places.Of(_rig.Projects.New(_rig.PileX));
                _one.Project.Add("P7");
            }
            _window.TableName = "PileX_Types";
            _window.Typing = _one.Project;
            _window.Ending = () => _window.TableName = "PileX_Settings";
            Press(_one.OpenThere);
            Assert.Equal("PileX_Types", Book.ShownTable);
            Assert.Equal("PileX_Settings", _window.TableName);

            // Reuse the open workbook, then open it from a page with no table.
            Press(_one.OpenThere);
            Assert.Equal("PileX_Settings", Book.ShownTable);
            _window.TableName = null;
            Press(_one.OpenThere);
            Assert.Null(Book.ShownTable);
            Assert.Equal(3, Book.Shown);
        }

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
            Assert.Equal((1, "The new row has no name. [Go to cell]"), (_window.Minimized, Says));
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
        [InlineData(WriteOutcome.NoColumn, "Excel could not add a column to Types. Make room to the right of the table, or finish the cell that is being edited there. Then press Open in Excel again.")]
        [InlineData(WriteOutcome.RowsHidden, "Types has rows that are hidden in Excel while its sheet is filtered, so not all of it could be written there. Clear the filters on that sheet. Then press Open in Excel again.")]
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

        // Excel ended with unsaved work in the window. It starts again, the workbook is opened there, and the button is pressed: the first press is told before the work
        // of last time is back, and the file as it is must not take its place (#2681).
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void A_press_as_the_window_begins_shows_the_unsaved_work_of_its_workbook(bool isItsOwn)
        {
            _one.Project.Set("types", "P1", "Diameter", 700);
            _rig.CopyTimePasses();
            var rig = new Rig(_rig);
            var excel = new MadeUpExcel(rig.PileX.Format, rig.Files);
            rig.Files.Put(Rig.Ramp);
            excel.InFront = excel.Opens(isItsOwn ? Rig.TowerA : Rig.Ramp);
            using (var places = new ProjectPlaces(rig.Projects, _window, excel))
            {
                // The disk takes its time.
                var disk = new System.Threading.Tasks.TaskCompletionSource<object>();
                rig.Copies.Slow = disk.Task;
                places.Begin();
                places.Pressed();
                excel.InFront = null;
                disk.SetResult(null);
                Assert.True(System.Threading.SpinWait.SpinUntil(() => { _window.Run(); return places.All.Count == (isItsOwn ? 1 : 2) && _window.Shown?.Path == (isItsOwn ? Rig.TowerA : Rig.Ramp); },
                    TimeSpan.FromSeconds(20)), string.Join(", ", places.All.Select(a => a.Project.Path)) + "; shown " + _window.Shown?.Path);
                OpenProject back = places.All.Single(a => a.Project.Path == Rig.TowerA).Project;
                Assert.NotNull(back.CameBackFrom);
                Assert.Contains(back.Edits.Current.Tables["types"].Rows, r => r["Diameter"] == CellValue.FromNumber(700));
                Assert.Empty(places.Banners);
            }
        }

        // The presses that waited, in the order they came. What the user began here meanwhile stays in front.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Presses_that_waited_for_the_unsaved_work_open_each_workbook_and_take_nobody_away_from_a_newer_choice(bool isNewer)
        {
            _one.Project.Set("types", "P1", "Diameter", 700);
            _rig.CopyTimePasses();
            var rig = new Rig(_rig);
            var excel = new MadeUpExcel(rig.PileX.Format, rig.Files);
            rig.Files.Put(Rig.Ramp);
            var ramp = excel.Opens(Rig.Ramp);
            var tower = excel.Opens(Rig.TowerA);
            using (var places = new ProjectPlaces(rig.Projects, _window, excel))
            {
                var disk = new System.Threading.Tasks.TaskCompletionSource<object>();
                rig.Copies.Slow = disk.Task;
                places.Begin();
                excel.InFront = ramp;
                places.Pressed();
                excel.InFront = tower;
                places.Pressed();

                // Its press counts, though it is closed by the time that comes to its turn.
                ramp.Closes();
                if (isNewer) Press(places.New);
                disk.SetResult(null);
                bool isThere = System.Threading.SpinWait.SpinUntil(() => { _window.Run(); return places.All.Any(a => a.Project.Path == Rig.Ramp) && _window.Shown?.Path == Rig.TowerA; },
                    TimeSpan.FromSeconds(isNewer ? 1 : 20));
                Assert.Equal(!isNewer, isThere);
                Assert.Equal(isNewer ? "Project 1" : "Tower A", _window.Shown.Name);
                Assert.Contains(places.All, a => a.Project.Path == Rig.TowerA && a.Project.CameBackFrom != null);
            }
        }

        // The page hung, so the X closed the window with no question, and the project stayed in the list. Nobody heard then that its workbook was closed without
        // saving and opened again: the next window must not take the old values there for a change that the user made.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void The_next_window_keeps_the_unsaved_work_whatever_became_of_the_workbook_meanwhile(bool isOpenedAgain)
        {
            _one.Project.Set("types", "P1", "Diameter", 700);
            Press(_one.OpenThere);
            Assert.Contains("P1 700", There);
            _places.Dispose();
            Assert.Equal(0, _excel.Listeners);
            if (isOpenedAgain)
            {
                Book.Closes();
                _excel.Opens();
                Assert.Contains("P1 600", There);
            }

            _excel.InFront = Book;
            using (var next = new ProjectPlaces(_rig.Projects, _window, _excel))
            {
                _one = next.All.Single();
                next.Begin();
                next.Pressed();
                Assert.True(System.Threading.SpinWait.SpinUntil(() => { _window.Run(); return _window.Shown == _one.Project; }, TimeSpan.FromSeconds(20)));
                next.ComeBack();
                _window.Run();
                Assert.Contains("P1 700", Here);
                Assert.Equal(("", "Unsaved changes"), (Says, _one.State.Text));
                Press(_one.Save);
                Assert.Contains("P1 700", File());
                Assert.Contains("P1 700", There);
                Assert.StartsWith("Saved", _one.State.Text);
            }
        }

        // P1's diameter is a formula there. What is typed here does not go over it, and the window says what stands.
        [Fact]
        public void A_formula_there_stands_and_the_window_says_so()
        {
            _excel.Opens();
            Book.Sheets.Works("types", "P1", "Diameter", r => CellValue.FromNumber(640));
            _one.Project.Set("types", "P1", "Diameter", 700);
            Press(_one.OpenThere);
            Assert.Equal("P1, Diameter: a formula in Excel gives 640 and not 700. It was left as it is, and stands here too.", Says);
            Assert.Equal((1, There, 0), (_window.Minimized, Here, Book.Sheets.WrittenOver));

            // Two are told in one sentence.
            Book.Sheets.Works("types", "P2", "Diameter", r => CellValue.FromNumber(650));
            _one.Project.Set("types", "P2", "Diameter", 710);
            Press(_one.OpenThere);
            Assert.Equal("Formulas in Excel give 2 values other than here: P1, Diameter 640 and not 700; P2, Diameter 650 and not 710. They were left as they are, and stand here too.", Says);

            // P1's is told anew, and once: two values that would read alike, with every digit they need.
            Book.Sheets.Works("types", "P1", "Diameter", r => CellValue.FromNumber(1d / 3));
            _one.Project.Set("types", "P1", "Diameter", 0.3333333333334);
            Press(_one.OpenThere);
            Assert.StartsWith("Formulas in Excel give 2 values other than here: P1, Diameter 0.333333333333333 and not 0.3333333333334; P2, Diameter 650 and not 710.", Says);
        }

        // Two rows with no name, and Excel's own formula gives nothing for either: both values that were typed are told.
        [Fact]
        public void Each_row_with_no_name_is_told_of()
        {
            _excel.Opens();
            Book.Sheets.Formula = ("types", "Diameter", r => CellValue.Empty);
            foreach (double typed in new[] { 510d, 520d }) _one.Project.Do(e => e.InsertRow("types", 2, new Dictionary<string, CellValue> { ["Diameter"] = CellValue.FromNumber(typed) }));
            Press(_one.OpenThere);
            Assert.StartsWith("Formulas in Excel give 2 values other than here: A row with no name, Diameter a blank and not ", Says);
            Assert.Contains("a blank and not 510", Says);
            Assert.Contains("a blank and not 520", Says);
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
            Assert.Equal((1, 0), (Book.Saves, _rig.Files.Saves.Count));

            // The results were worked out from the joined tables, and are in the file.
            Assert.Equal(_one.Project.Edits.Current.Fingerprint, Book.SavedResults.InputFingerprint);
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

            Book.SaveAnswer = WriteResult.Fail(WriteOutcome.ReadOnly, "The workbook's file is read-only.");
            Press("Save again");
            Assert.Equal("Tower A was not saved. Tower A.xlsx is read-only, so Excel can't save it. Make the file writable, then close it in Excel and open it again. Or use Save as. [Save again] [Save as…]", Says);

            Book.SaveAnswer = WriteResult.Written;
            Press("Save again");
            Assert.Equal((1, Here), (Book.Saves, File()));
            Assert.DoesNotContain("not saved", Says);
        }

        // A read-only workbook is left as it was: its cells, its result sheets and its questions (#2816). No call that writes reaches it, so it does not count as
        // changed in Excel either.
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void A_read_only_workbook_is_refused_before_anything_is_written_into_it(bool isSave)
        {
            Press(_one.OpenThere);
            string was = File();
            _one.Project.Set("types", "P2", "Diameter", 700);
            Book.Sheets.Type("types", "P1", "Diameter", 650);
            string there = There, questions = Book.Questions;
            ProjectFileResults results = Book.Results;
            (int, int, int) writes = Book.Writes;
            Book.SaveAnswer = WriteResult.Fail(WriteOutcome.ReadOnly, "The workbook's file is read-only.");
            int shown = Book.Shown, minimized = _window.Minimized;

            Press(isSave ? _one.Save : _one.OpenThere);
            Assert.Equal(isSave ? "Tower A was not saved. Tower A.xlsx is read-only, so Excel can't save it. Make the file writable, then close it in Excel and open it again. Or use Save as. [Save again] [Save as…]"
                : "Tower A.xlsx is read-only, so Excel can't save it. Make the file writable, then close it in Excel and open it again. Or use Save as.",
                string.Join(" / ", _one.Banners.Where(b => b.Text.Contains("read-only")).Select(b => b.Text + string.Concat(b.Actions.Select(a => " [" + a.Label + "]")))));
            Assert.Equal(writes, Book.Writes);
            Assert.Equal((there, questions, was, 0), (There, Book.Questions, File(), Book.Saves));
            Assert.Same(results, Book.Results);
            Assert.Equal((shown, minimized), (Book.Shown, _window.Minimized));

            // Nothing is lost here, and what was typed there came in, and is told.
            Assert.Contains("Read from Excel: 1 value changed in", Says);
            Assert.Contains("P2 700", Here);
            Assert.Contains("P1 650", Here);
            Assert.Equal("Unsaved changes", _one.State.Text);

            // Writable again.
            Book.SaveAnswer = WriteResult.Written;
            Press(_one.Save);
            Assert.Equal((1, Here, Here), (Book.Saves, File(), There));
            Assert.DoesNotContain("read-only", Says);
        }

        // Everything is in its cells, unsaved, and the file is marked then. A save writes the result sheets too, and those are not written either.
        [Fact]
        public void A_read_only_workbook_that_has_every_cell_gets_no_result_sheets()
        {
            _one.Project.Set("types", "P2", "Diameter", 700);
            Press(_one.OpenThere);
            (int, int, int) writes = Book.Writes;
            Book.SaveAnswer = WriteResult.Fail(WriteOutcome.ReadOnly, "The workbook's file is read-only.");
            Press(_one.Save);
            Assert.Contains("is read-only, so Excel can't save it.", Says);
            Assert.Equal((writes, 0), (Book.Writes, Book.ResultWrites));
        }

        // Its place on the network does not answer, or Excel says nothing. It can be read-only for all that is known, so nothing is written into it.
        [Theory]
        [InlineData(WriteOutcome.Failed, true)]
        [InlineData(WriteOutcome.Failed, false)]
        [InlineData(WriteOutcome.Busy, true)]
        [InlineData(WriteOutcome.Busy, false)]
        public void A_workbook_that_may_be_read_only_is_not_written_into_either(WriteOutcome outcome, bool isSave)
        {
            Press(_one.OpenThere);
            _one.Project.Set("types", "P2", "Diameter", 700);
            string there = There;
            (int, int, int) writes = Book.Writes;
            Book.CannotTell = WriteResult.Fail(outcome, "Nobody knows.");
            Press(isSave ? _one.Save : _one.OpenThere);
            Assert.StartsWith((isSave ? "Tower A was not saved. " : "") + (outcome == WriteOutcome.Busy ? "Excel is busy."
                : "The file Tower A.xlsx can't be reached, so nothing was written into its workbook. Check its folder or the network, or use Save as."), Says);
            Assert.DoesNotContain("again.", outcome == WriteOutcome.Busy ? "" : Says);
            Assert.Equal((there, writes, 0), (There, Book.Writes, Book.Saves));
            Assert.Contains("P2 700", Here);
        }

        // Every cell is there, and only the questions are not: the workbook had been protected as they were to be written.
        [Fact]
        public void A_read_only_workbook_keeps_its_questions()
        {
            Press(_one.OpenThere);
            _one.Project.Set("types", "P1", "Diameter", 700);
            Book.Sheets.Deletes("types", 0);
            Book.Sheets.Adds("types", 0, ("Type", CellValue.FromText("P9")), ("Diameter", CellValue.FromNumber(600)));
            Book.QuestionsAnswer = WriteResult.Fail(WriteOutcome.Locked, "The workbook is protected.");
            Press(_one.OpenThere);
            Assert.Equal((1, Here), (Book.QuestionWrites, There));
            Assert.Single(_one.Project.Questions);
            Book.QuestionsAnswer = WriteResult.Written;
            Book.SaveAnswer = WriteResult.Fail(WriteOutcome.ReadOnly, "The workbook's file is read-only.");
            (int, int, int) writes = Book.Writes;
            Press(_one.OpenThere);
            Assert.Contains("is read-only, so Excel can't save it.", Says);
            Assert.Equal((writes, null), (Book.Writes, Book.Questions));
        }

        // K1 went, K2 took its name, and a new K2 is like the old one: every value stands there already, and the writing would still replace a row.
        [Fact]
        public void A_read_only_workbook_keeps_a_row_that_was_replaced_by_one_with_its_values()
        {
            _rig.Files.Put(Rig.Ramp, piles: new[] { "K1", "K2" });
            _one = _places.Of(_rig.Opened(Rig.Ramp));
            Press(_one.OpenThere);
            _one.Project.Do(b => b.DeleteRow("piles", _one.Project.Row("piles", "K1")));
            _one.Project.Rename("K2", "K1", "piles");
            _one.Project.Do(b => b.InsertRow("piles", 1, new Dictionary<string, CellValue> { ["Mark"] = CellValue.FromText("K2"), ["Type"] = CellValue.FromText("P1") }));
            Book.SaveAnswer = WriteResult.Fail(WriteOutcome.ReadOnly, "The workbook's file is read-only.");
            (int, int, int) writes = Book.Writes;
            int shown = Book.Shown;
            Press(_one.OpenThere);
            Assert.Equal((writes, shown + 1), (Book.Writes, Book.Shown));
        }

        [Fact]
        public void A_read_only_workbook_that_lacks_nothing_is_shown()
        {
            _excel.Opens();
            Book.SaveAnswer = WriteResult.Fail(WriteOutcome.ReadOnly, "The workbook's file is read-only.");
            Press(_one.OpenThere);
            Assert.Equal((1, 1, ""), (Book.Shown, _window.Minimized, Says));
            Assert.Equal((0, 0, 0), Book.Writes);
        }

        // Somebody marks the file in the moment between the question and the save. The cells are in the workbook by then. The file is as it was, the user is told, and
        // the work is here still.
        [Fact]
        public void A_file_that_turns_read_only_as_it_is_saved_stays_as_it_was()
        {
            Press(_one.OpenThere);
            string was = File();
            _one.Project.Set("types", "P2", "Diameter", 700);
            Book.SaveAnswer = WriteResult.Fail(WriteOutcome.ReadOnly, "The workbook's file is read-only.");
            Book.TurnsReadOnly = true;
            Press(_one.Save);
            Assert.Equal("Tower A was not saved. Tower A.xlsx is read-only, so Excel can't save it. Make the file writable, then close it in Excel and open it again. Or use Save as. [Save again] [Save as…]", Says);
            Assert.Equal((0, was, "Unsaved changes"), (Book.Saves, File(), _one.State.Text));
            Assert.Contains("P2 700", There);
            Assert.Contains("P2 700", Here);

            // The next one is refused before it writes, and once the file can be written it takes everything.
            Book.TurnsReadOnly = false;
            _one.Project.Set("types", "P1", "Diameter", 650);
            Press("Save again");
            Assert.DoesNotContain("P1 650", There);
            Book.SaveAnswer = WriteResult.Written;
            Press("Save again");
            Assert.Equal((1, Here, Here), (Book.Saves, File(), There));
        }

        // The sheet is protected, and the user closes the workbook: there is nothing to unprotect any more, and the next save writes the file here.
        [Fact]
        public void A_refusal_goes_with_the_workbook_that_refused()
        {
            Press(_one.OpenThere);
            _one.Project.Set("types", "P2", "Diameter", 700);
            Book.Sheets.RefuseAt = 1;
            Book.Sheets.Refusal = WriteOutcome.Locked;
            Press(_one.Save);
            Assert.Contains("is protected in Excel", Says);
            MadeUpExcel.Book book = Book;
            book.Closes();
            Assert.Equal(("", "Unsaved changes"), (Says, _one.State.Text));

            // What a Save as here could not do has nothing to do with it.
            Press(_one.OpenThere);
            Book.Sheets.RefuseAt = 1;
            _one.Project.Set("types", "P2", "Diameter", 710);
            Press(_one.Save);
            _rig.Files.Refusal = new ProjectFileSaved(FileProblem.NotAllowed, "You may not write there.", null, null, null);
            Press(_one.SaveAs);
            Book.Closes();
            Assert.Contains("You may not write there.", Says);
            _rig.Files.Refusal = null;
            _rig.Files.Saves.Clear();
            Press(_one.Save);
            Assert.Equal((1, Here), (_rig.Files.Saves.Count, File()));
        }

        [Fact]
        public void A_workbook_that_does_not_take_the_results_is_saved_and_says_so()
        {
            Press(_one.OpenThere);
            Book.NoResults = "The sheet Count is protected.";
            _one.Project.Set("types", "P2", "Diameter", 700);
            _rig.CopyTimePasses();
            var slow = new System.Threading.Tasks.TaskCompletionSource<bool>();
            _rig.Copies.Slow = slow.Task;
            Press(_one.Save);
            Assert.Equal("", Says);
            slow.SetResult(true);
            Assert.True(System.Threading.SpinWait.SpinUntil(() => { _window.Run(); return Says != ""; }, TimeSpan.FromSeconds(20)));
            Assert.Contains("Tower A was saved without its results. The sheet Count is protected.", Says);
            Assert.Equal((1, Here), (Book.Saves, File()));
        }

        [Theory]
        [InlineData(false, "Excel saved Tower A.xlsx, but it could not be read after that, so Tower A counts as unsaved. It cannot be read.")]
        [InlineData(true, "Excel did not say that it saved Tower A.xlsx, and the file could not be read after that, so Tower A counts as unsaved. It cannot be read.")]
        public void A_file_that_cannot_be_read_after_Excel_saved_it_counts_as_unsaved(bool isSilent, string says)
        {
            Press(_one.OpenThere);
            Book.IsSilent = isSilent;
            _one.Project.Set("types", "P2", "Diameter", 700);
            _rig.Files.OpeningProblem = FileProblem.Held;
            Press(_one.Save);
            Assert.Contains(says, Says);
            Assert.Equal("Unsaved changes", _one.State.Text);
            _rig.Files.OpeningProblem = FileProblem.None;
            Press(_one.Save);
            Assert.StartsWith("Saved", _one.State.Text);
            Assert.DoesNotContain("could not be read", Says);
        }

        // Excel saved 800, and neither the workbook nor the file can be read then. Or the workbook can, and the user changes 800 back here.
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void A_file_that_was_not_read_is_never_taken_for_the_one_from_before(bool isBusy)
        {
            Press(_one.OpenThere);
            Book.Sheets.Type("types", "P1", "Diameter", 800);
            if (isBusy) Book.Sheets.BusyTable = "types";
            _rig.Files.OpeningProblem = FileProblem.Held;
            Book.Save();
            _window.Run();
            if (!isBusy) _one.Project.Set("types", "P1", "Diameter", 600);
            Assert.Contains("P1 600", Here);
            Assert.Equal(("Unsaved changes", true), (_one.State.Text, _one.Project.HasUnsavedWork));
            _window.Answers.Enqueue(ClosingAnswer.Cancel);
            Press(_one.Close);
            Assert.Single(_window.Asked);

            // The next save there is read, and nothing is amiss any more.
            _rig.Files.OpeningProblem = FileProblem.None;
            Book.Sheets.BusyTable = null;
            Book.Save();
            _window.Run();
            Assert.DoesNotContain("could not be read", Says);
            Assert.DoesNotContain("busy", Says);
            Assert.Equal(isBusy ? "Saved" : "Unsaved changes", _one.State.Text.Split(' ')[0] == "Saved" ? "Saved" : _one.State.Text);
        }

        [Fact]
        public void A_file_with_a_formula_of_no_value_is_not_taken()
        {
            Press(_one.OpenThere);
            Book.Saving = () =>
            {
                ProjectFileRead file = _rig.Files.Files[Rig.TowerA];
                _rig.Files.Files[Rig.TowerA] = ProjectFileRead.Of(file.Tables, file.Missing, new[] { new UnreadCell("types", "Diameter", 5, UnreadReason.NoSavedValue) }, null, null, file.Date1904);
            };
            _one.Project.Set("types", "P2", "Diameter", 700);
            Press(_one.Save);
            Assert.Contains("so Tower A counts as unsaved. A cell in it has no value that can be read, such as a formula that was never worked out.", Says);
            Assert.DoesNotContain("everything", Says);
            Assert.Equal("Unsaved changes", _one.State.Text);
        }

        // All was written, and what Excel made of that could not be seen: nothing is saved on that.
        [Fact]
        public void A_write_that_cannot_be_seen_is_not_saved()
        {
            Press(_one.OpenThere);
            _one.Project.Set("types", "P2", "Diameter", 700);
            Book.Sheets.Went = () => Book.Sheets.BusyTable = "types";
            Press(_one.Save);
            Assert.Equal(0, Book.Saves);
            Assert.StartsWith("Tower A was not saved. Excel is busy.", Says);
            Book.Sheets.BusyTable = null;
            Book.Sheets.Went = () => { };
            Press("Save again");
            Assert.Equal((1, Here), (Book.Saves, File()));
        }

        [Fact]
        public void Questions_that_cannot_be_read_or_written_keep_it_from_being_saved()
        {
            Press(_one.OpenThere);
            _one.Project.Set("types", "P1", "Diameter", 700);
            Book.Sheets.Deletes("types", 0);
            Book.Sheets.Adds("types", 0, ("Type", CellValue.FromText("P9")), ("Diameter", CellValue.FromNumber(600)));
            Book.QuestionsAnswer = WriteResult.Fail(WriteOutcome.Locked, "The workbook is protected.");
            Press(_one.Save);
            Assert.Contains("Tower A was not saved. Tower A.xlsx is protected in Excel. Unprotect it.", Says);
            Assert.Equal((0, null), (Book.Saves, Book.Questions));

            Book.QuestionsAnswer = WriteResult.Written;
            Press("Save again");
            Assert.Contains("P1", Book.Questions);
            string asked = Book.Questions;

            // None is taken for answered because it could not be read.
            Book.ReadAnswer = WriteResult.Fail(WriteOutcome.Busy, "Busy.");
            ComesBack();
            Assert.Contains("Excel is busy.", Says);
            Assert.Single(_one.Project.Questions);
            Book.ReadAnswer = WriteResult.Written;
            ComesBack();
            Assert.Equal((asked, 1), (Book.Questions, _one.Project.Questions.Count));
        }

        // The question is answered here, and Excel refuses to take it out. Whether it has it still or lost it, the answer stands.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void An_answered_question_does_not_come_back_with_a_refusal(bool isLost)
        {
            Press(_one.OpenThere);
            _one.Project.Set("types", "P1", "Diameter", 700);
            Book.Sheets.Deletes("types", 0);
            Book.Sheets.Adds("types", 0, ("Type", CellValue.FromText("P9")), ("Diameter", CellValue.FromNumber(600)));
            Press(_one.Save);
            Assert.Contains("P1", Book.Questions);
            _one.Project.Keep(_one.Project.Questions.Single());
            Assert.Empty(_one.Project.Questions);

            Book.LosesQuestions = isLost;
            Book.QuestionsAnswer = WriteResult.Fail(WriteOutcome.Busy, "Busy.");
            Press(_one.Save);
            Assert.Equal(isLost, Book.Questions == null);
            Book.QuestionsAnswer = WriteResult.Written;
            ComesBack();
            Assert.Empty(_one.Project.Questions);
            Press("Save again");
            Assert.Equal((null, 0), (Book.Questions, _one.Project.Questions.Count));
        }

        // Another add-in keeps Excel's events back, so Excel says nothing of the save. The file says whether it took place.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_save_that_Excel_says_nothing_of_goes_by_the_file(bool isSaved)
        {
            Press(_one.OpenThere);
            string was = File();
            _one.Project.Set("types", "P2", "Diameter", 777);
            Book.IsSilent = true;
            Book.SavesNothing = !isSaved;
            Press(_one.Save);
            Assert.Equal(isSaved ? Here : was, File());
            Assert.StartsWith(isSaved ? "Saved" : "Unsaved changes", _one.State.Text);
            if (isSaved)
            {
                Assert.Contains("Excel saved Tower A.xlsx with everything changed in it.", Says);
                return;
            }
            Assert.Equal("Tower A was not saved. Excel did not say that it saved Tower A.xlsx, and the file holds something else than the workbook. [Save again] [Save as…]", Says);
            Book.SavesNothing = Book.IsSilent = false;
            Press("Save again");
            Assert.Equal(Here, File());
            Assert.StartsWith("Saved", _one.State.Text);
            Assert.DoesNotContain("was not saved", Says);
        }

        // Only a question was answered, so no cell tells whether the save took place.
        [Fact]
        public void An_answer_that_Excel_did_not_save_is_not_told_as_saved()
        {
            Press(_one.OpenThere);
            _one.Project.Set("types", "P1", "Diameter", 700);
            Book.Sheets.Deletes("types", 0);
            Book.Sheets.Adds("types", 0, ("Type", CellValue.FromText("P9")), ("Diameter", CellValue.FromNumber(600)));
            Press(_one.Save);
            Assert.Contains("with everything changed in it", Says);
            _one.Project.Keep(_one.Project.Questions.Single());
            Book.IsSilent = Book.SavesNothing = true;
            Press(_one.Save);
            Assert.DoesNotContain("with everything changed in it", Says);
            Assert.Contains("Tower A was not saved. Excel did not say that it saved Tower A.xlsx", Says);
            Assert.StartsWith("Unsaved changes", _one.State.Text);
        }

        // Excel refused the new questions. Whether it has the old ones still or lost them, none counts as answered, and all go in the next time.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Questions_that_were_refused_there_are_put_in_again(bool isLost)
        {
            Press(_one.OpenThere);
            _one.Project.Set("types", "P1", "Diameter", 700);
            Book.Sheets.Deletes("types", 0);
            Book.Sheets.Adds("types", 0, ("Type", CellValue.FromText("P9")), ("Diameter", CellValue.FromNumber(600)));
            Press(_one.Save);
            Assert.Contains("P1", Book.Questions);

            // The second type goes there too, though it was changed here.
            _one.Project.Set("types", "P2", "Diameter", 777);
            Book.Sheets.Deletes("types", Book.Sheets.Rows("types").FindIndex(r => r.Key == "P2"));
            Book.LosesQuestions = isLost;
            Book.QuestionsAnswer = WriteResult.Fail(WriteOutcome.Busy, "Busy.");
            int saves = Book.Saves;
            Press(_one.Save);
            Assert.Equal((saves, 2, isLost), (Book.Saves, _one.Project.Questions.Count, Book.Questions == null));
            Book.QuestionsAnswer = WriteResult.Written;
            Press("Save again");
            Assert.Equal((saves + 1, 2), (Book.Saves, _one.Project.Questions.Count));
            Assert.All(new[] { "P1", "P2" }, type => Assert.Contains(type, Book.Questions));

            // That is over. Questions that go from the workbook now were answered by another program.
            Book.Questions = null;
            ComesBack();
            Assert.Empty(_one.Project.Questions);
        }

        // A question waits, and another table is gone there. The rows it is about are in the workbook, and so is it.
        [Fact]
        public void A_question_goes_with_its_rows_though_a_table_is_gone()
        {
            Press(_one.OpenThere);
            _one.Project.Do(e => e.InsertRow("piles", 0, new Dictionary<string, CellValue> { ["Mark"] = CellValue.FromText("K1"), ["Type"] = CellValue.FromText("P2") }));
            Press(_one.OpenThere);
            _one.Project.Set("types", "P1", "Diameter", 700);
            Book.Sheets.Deletes("types", 0);
            Book.Sheets.Adds("types", 0, ("Type", CellValue.FromText("P9")), ("Diameter", CellValue.FromNumber(600)));
            Book.Sheets.Removes("piles");
            Press(_one.OpenThere);
            Assert.Contains("P1 700", There);
            Assert.Contains("P1", Book.Questions);
        }

        // 800 came from Excel, and is 600 again here, as the file has it. The workbook has 800 still.
        [Fact]
        public void A_value_that_was_changed_back_can_be_saved()
        {
            Press(_one.OpenThere);
            Book.Sheets.Type("types", "P1", "Diameter", 800);
            ComesBack();
            _one.Project.Set("types", "P1", "Diameter", 600);
            Assert.False(_one.Project.HasUnsavedWork);

            // A refusal is told, though nothing is unsaved here.
            Book.Sheets.RefuseAt = 1;
            Book.Sheets.Refusal = WriteOutcome.Locked;
            Press(_one.Save);
            Assert.Contains("Tower A was not saved. The sheet Types is protected in Excel. Unprotect it. [Save again] [Save as…]", Says);

            // The cells are in by now, and the disk is full: the file is as it was, and that is told too.
            Book.SaveAnswer = WriteResult.Fail(WriteOutcome.Failed, "The disk is full.");
            Press("Save again");
            Assert.Equal(Here, There);
            Assert.Contains("Tower A was not saved. Excel refused it.", Says);
            Book.SaveAnswer = WriteResult.Written;
            Press("Save again");
            Assert.DoesNotContain("not saved", Says);
            Assert.Equal((Here, Here, 1), (There, File(), Book.Saves));
            Assert.False(new ButtonSlot(ButtonScope.PerProduct, "a", null, _one.Save.Action).Press());
        }

        // Whoever reads "Saved" finds no unsaved work of before it, should Excel end at that moment.
        [Fact]
        public void Saved_is_told_once_the_copy_of_unsaved_work_is_gone()
        {
            Press(_one.OpenThere);
            _one.Project.Set("types", "P2", "Diameter", 700);
            _rig.CopyTimePasses();
            Assert.Single(_rig.Copies.Kept);
            var slow = new System.Threading.Tasks.TaskCompletionSource<bool>();
            _rig.Copies.Slow = slow.Task;
            Press(_one.Save);
            Assert.False(new ButtonSlot(ButtonScope.PerProduct, "a", null, _one.SaveAs.Action).Press());

            // Not by the way either, as another project changes and the window reads them all.
            _places.Of(_rig.Projects.New(_rig.PileX)).Project.Add("P7");
            _window.Run();
            Assert.Equal(("Unsaved changes", ""), (_one.State.Text, Says));
            slow.SetResult(true);
            Assert.True(System.Threading.SpinWait.SpinUntil(() => { _window.Run(); return _one.State.Text.StartsWith("Saved", StringComparison.Ordinal); }, TimeSpan.FromSeconds(20)));
            Assert.Equal("Excel saved Tower A.xlsx with everything changed in it.", Says);
            Assert.DoesNotContain(_rig.Copies.Kept.Values, k => k.Path == Rig.TowerA);
        }

        // The file is read on another thread, and nothing is taken in before the window's own turn.
        [Fact]
        public void What_Excel_saved_is_read_in_the_background_and_told_on_the_windows_thread()
        {
            Press(_one.OpenThere);
            _one.Project.Set("types", "P2", "Diameter", 700);
            _window.Run();
            int posts = _window.Posts;
            _rig.IsThreaded = true;
            Assert.True(new ButtonSlot(ButtonScope.PerProduct, "a", null, _one.Save.Action).Press());
            Assert.True(System.Threading.SpinWait.SpinUntil(() => _window.Posts > posts, TimeSpan.FromSeconds(20)));
            Assert.NotEqual(Environment.CurrentManagedThreadId, _rig.Files.OpenedOn);
            Assert.Equal((1, "Unsaved changes", true), (Book.Saves, _one.State.Text, _one.Project.HasUnsavedWork));
            Assert.True(System.Threading.SpinWait.SpinUntil(() => { _window.Run(); return _one.State.Text != "Unsaved changes"; }, TimeSpan.FromSeconds(20)));
            Assert.False(_one.Project.HasUnsavedWork);
        }

        [Fact]
        public void Closing_stops_where_a_typed_value_was_replaced()
        {
            Press(_one.OpenThere);
            _one.Project.Set("types", "P1", "Diameter", 700);
            Book.Sheets.Type("types", "P1", "Diameter", 800);
            _window.Answers.Enqueue(ClosingAnswer.Save);
            Press(_one.Close);
            Assert.Single(_rig.Projects.All);
            Assert.Contains("P1, Diameter: 800 from Excel replaced 700 typed here. [Use 700]", Says);
            Assert.Contains("P1 800", File());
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
            Assert.Equal((Rig.Ramp, 1, 0, false), (_one.Project.Path, _rig.Files.Saves.Count, Book.Saves, _one.Project.HasBook));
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

        // It was opened there, and is no project of this version: a Save as over its own name goes no way around that.
        [Fact]
        public void A_newer_versions_file_is_not_saved_over_through_Excel()
        {
            _rig.Files.Put(Rig.Ramp, readOnly: "A newer version saved it.");
            _one = _places.Of(_rig.Opened(Rig.Ramp));
            Press(_one.OpenThere);
            _rig.Files.Refusal = new ProjectFileSaved(FileProblem.NewerVersion, "A newer version saved it. Save the project under another name.", null, null, null);
            _window.Chosen.Enqueue(Rig.Ramp);
            _window.MayGo = true;
            Press(_one.SaveAs);
            Assert.Contains("A newer version saved it. Save the project under another name.", Says);
            Assert.Equal((0, null, 0), (Book.Saves, Book.Results, Book.Asked));
            Assert.Throws<InvalidOperationException>(() => _one.Project.GiveTo(Book));
        }

        // ---- What is being typed

        // 700 is typed here and not finished, and 800 stands there.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void What_is_being_typed_is_finished_before_anything_comes_in(bool isSave)
        {
            Press(_one.OpenThere);
            Book.Sheets.Type("types", "P1", "Diameter", 800);
            _window.Typing = _one.Project;
            _window.Ending = () => _one.Project.Set("types", "P1", "Diameter", 700);
            _window.IsSlow = true;
            int asked = Book.Asked;
            if (isSave) Book.Save();
            else _places.ComeBack();
            _window.Run();
            Assert.Equal((asked, true), (Book.Asked, Here.Contains("P1 600")));
            _window.IsSlow = false;
            _window.EndsTyping();
            _window.Run();
            Assert.Equal("P1, Diameter: 800 from Excel replaced 700 typed here. [Use 700]", Says);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Nothing_comes_in_under_a_row_that_cannot_be_finished(bool isSave)
        {
            Press(_one.OpenThere);
            Book.Sheets.Type("types", "P1", "Diameter", 800);
            _window.Typing = _one.Project;
            _window.CannotEnd = "The new row has no name.";
            if (isSave) Book.Save();
            else _places.ComeBack();
            _window.Run();
            Assert.Contains("P1 600", Here);
            Assert.StartsWith("The new row has no name. Then press Read again, for what changed in Excel. [Read again]", Says);
            Assert.Equal(isSave, _one.Project.HasUnsavedWork);

            _window.CannotEnd = null;
            Press("Read again");
            Assert.Contains("P1 800", Here);
            Assert.DoesNotContain("no name", Says);
        }

        [Fact]
        public void What_was_saved_in_a_workbook_that_is_closed_comes_in_with_the_next_save()
        {
            Press(_one.OpenThere);
            Book.Sheets.Type("types", "P1", "Diameter", 800);
            _window.Typing = _one.Project;
            _window.CannotEnd = "The new row has no name.";
            _rig.Files.HeldOpening = new System.Threading.Tasks.TaskCompletionSource<bool>();
            MadeUpExcel.Book book = Book;
            book.Sheets.BusyTable = "types";
            book.Save();
            book.Closes();
            _rig.Files.HeldOpening.SetResult(true);
            Assert.True(System.Threading.SpinWait.SpinUntil(() => { _window.Run(); return !_one.Project.HasBook; }, TimeSpan.FromSeconds(20)));
            Assert.Contains("P1 600", Here);
            Assert.True(_one.Project.HasUnsavedWork);
            Assert.Equal("The new row has no name. What Excel saved comes in with the next save after that.", Says);

            _window.CannotEnd = null;
            Press(_one.Save);
            Assert.Contains("P1 800", Here);
            Assert.StartsWith("Saved", _one.State.Text);
        }

        // ---- When data moves

        [Fact]
        public void Nothing_moves_at_any_other_time()
        {
            Press(_one.OpenThere);
            Book.Sheets.Type("types", "P1", "Diameter", 800);
            _one.Project.Set("types", "P1", "Diameter", 700);
            ComesBack();
            int asked = Book.Asked;
            Press("Use 700");
            _one.Project.Set("types", "P2", "Diameter", 650);
            _one.Dismiss("project.news.there");
            _places.Of(_rig.Projects.New(_rig.PileX));
            _window.Run();
            Assert.Equal((asked, true), (Book.Asked, There.Contains("P1 800")));
        }

        // Excel changes the cell twice before the user has seen to it: what they typed is still there to put back.
        [Fact]
        public void A_replaced_value_stays_told_when_Excel_changes_the_cell_again()
        {
            Press(_one.OpenThere);
            _one.Project.Set("types", "P1", "Diameter", 700);
            Book.Sheets.Type("types", "P1", "Diameter", 800);
            Book.Save();
            _window.Run();
            Book.Sheets.Type("types", "P1", "Diameter", 900);
            Book.Save();
            _window.Run();
            Assert.Contains("P1, Diameter: 900 from Excel replaced 700 typed here. [Use 700]", Says);
            Press("Use 700");
            Assert.Contains("P1 700", Here);
            Assert.DoesNotContain("replaced", Says);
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

            // The file settled what the busy Excel had left open.
            Assert.Equal("Read from Excel: 1 value changed in Types.", Says);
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

            // A save that is refused does not make that untrue.
            _rig.Files.Refusal = new ProjectFileSaved(FileProblem.DiskFull, "The disk is full.", null, null, null);
            Press(_one.Save);
            Assert.Contains("The disk is full.", Says);
            Assert.Contains("so it is not Tower A's any more", Says);
            _rig.Files.Refusal = null;
            Press(_one.Save);
            Assert.Equal((2, Here), (_rig.Files.Saves.Count, File()));
        }

        // The user gives it a place on the web that no folder here holds, and its own file again after that.
        [Fact]
        public void A_place_that_is_not_known_here_is_told_until_the_workbook_has_its_file_again()
        {
            Press(_one.OpenThere);
            MadeUpExcel.Book book = Book;
            book.SavesAs(null);
            _window.Run();
            Assert.Equal("Excel saved the workbook in a place that is not known here, so it is not Tower A's any more. What you change there does not come into Tower A.", Says);
            book.Sheets.Type("types", "P1", "Diameter", 800);
            ComesBack();
            Assert.DoesNotContain("800", Here);

            book.SavesAs(Rig.TowerA);
            _window.Run();
            Assert.DoesNotContain("any more", Says);
            Assert.Contains("P1 800", Here);
        }

        // That one is closed, and the project's own file is opened there again: what is changed there comes in, so the banner is over.
        [Fact]
        public void The_banner_of_another_place_goes_when_the_file_is_opened_there_again()
        {
            Press(_one.OpenThere);
            MadeUpExcel.Book book = Book;
            book.SavesAs(null);
            _window.Run();
            Assert.Contains("a place that is not known here", Says);
            book.Closes();
            _window.Run();
            Press(_one.OpenThere);
            Assert.DoesNotContain("not known here", Says);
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

        // Saved with 800, changed to 900, saved again, and closed, or given another name, before the window had its turn.
        [Theory]
        [InlineData(false, false)]
        [InlineData(false, true)]
        [InlineData(true, false)]
        [InlineData(true, true)]
        public void Two_saves_there_and_what_follows_are_all_heard(bool isRenamed, bool isReadBetween)
        {
            Press(_one.OpenThere);
            MadeUpExcel.Book book = Book;
            var held = new System.Threading.Tasks.TaskCompletionSource<bool>();
            if (!isReadBetween) _rig.Files.HeldOpening = held;
            book.Sheets.Type("types", "P1", "Diameter", 800);
            book.Save();
            book.Sheets.Type("types", "P1", "Diameter", 900);
            book.Save();
            if (isRenamed)
            {
                book.Sheets.Type("types", "P1", "Diameter", 950);
                book.SavesAs(Rig.Ramp);
            }
            else book.Closes();
            held.TrySetResult(true);
            Assert.True(System.Threading.SpinWait.SpinUntil(() => { _window.Run(); return !_one.Project.HasBook; }, TimeSpan.FromSeconds(20)));
            _window.Run();
            Assert.Contains("P1 900", Here);
            Assert.Contains("P1 900", File());
            Assert.StartsWith("Saved", _one.State.Text);
            Assert.Equal(isRenamed, Says.Contains("Excel saved the workbook as Ramp.xlsx"));
        }

        // 800 is saved there, and its file is not read yet. The window comes back, 900 is saved, and the workbook is closed: the save is heard before the
        // window looks for a workbook that is not there any more.
        [Theory]
        [InlineData(900)]
        [InlineData(600)]
        public void Coming_back_between_two_saves_and_a_closing_takes_nothing_from_the_second(int second)
        {
            Press(_one.OpenThere);
            MadeUpExcel.Book book = Book;
            _rig.Files.HeldOpening = new System.Threading.Tasks.TaskCompletionSource<bool>();
            book.Sheets.Type("types", "P1", "Diameter", 800);
            book.Save();
            _places.ComeBack();
            book.Sheets.Type("types", "P1", "Diameter", second);
            book.Save();
            book.Closes();
            _rig.Files.HeldOpening.SetResult(true);
            Assert.True(System.Threading.SpinWait.SpinUntil(() => { _window.Run(); return !_one.Project.HasBook; }, TimeSpan.FromSeconds(20)));
            _window.Run();
            Assert.Equal((true, true), (Here.Contains("P1 " + second), File().Contains("P1 " + second)));
            Assert.StartsWith("Saved", _one.State.Text);
        }

        // The page takes its time to finish the typing. Meanwhile the workbook gets another name and 950: that is Ramp's, and nothing of Tower A's.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Another_name_while_the_typing_is_finished_brings_nothing_of_that_file(bool isSave)
        {
            Press(_one.OpenThere);
            MadeUpExcel.Book book = Book;
            _window.IsSlow = true;
            book.Sheets.Type("types", "P1", "Diameter", 800);
            if (isSave) book.Save();
            else _places.ComeBack();
            book.Sheets.Type("types", "P1", "Diameter", 950);
            book.SavesAs(Rig.Ramp);
            _window.IsSlow = false;
            _window.EndsTyping();
            _window.Run();
            Assert.Contains(isSave ? "P1 800" : "P1 600", Here);
            Assert.Equal((Here, false), (File(), _one.Project.HasBook));
            Assert.StartsWith("Saved", _one.State.Text);
            Assert.Contains("Excel saved the workbook as Ramp.xlsx", Says);
        }

        // 800 came from Excel, 700 is typed here, and Excel has 600 again, as the file. The window comes back, and the user closes it while it reads: they see
        // first that their 700 is gone.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Closing_waits_for_a_look_and_stops_where_that_replaced_a_typed_value(bool isOpenThere)
        {
            Press(_one.OpenThere);
            Book.Sheets.Type("types", "P1", "Diameter", 800);
            ComesBack();
            _one.Project.Set("types", "P1", "Diameter", 700);
            Book.Sheets.Type("types", "P1", "Diameter", 600);
            _window.IsSlow = true;
            if (isOpenThere) Assert.True(new ButtonSlot(ButtonScope.PerProduct, "a", null, _one.OpenThere.Action).Press());
            else _places.ComeBack();
            Assert.True(new ButtonSlot(ButtonScope.PerProduct, "a", null, _one.Close.Action).Press());
            _window.IsSlow = false;
            _window.EndsTyping();
            _window.Run();
            Assert.Single(_rig.Projects.All);
            Assert.Contains("P1, Diameter: 600 from Excel replaced 700 typed here. [Use 700]", Says);
        }

        // The user closes, and is asked. Excel saves 800 over their 700 before they answer Save, or after that while the page finishes the typing: the closing
        // stops, though nothing is left to save.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_closing_stops_where_a_save_there_replaced_a_typed_value(bool isAnswered)
        {
            Press(_one.OpenThere);
            _one.Project.Set("types", "P1", "Diameter", 700);
            Press(_one.Close);
            Assert.NotNull(_window.Waits);
            void SavesThere()
            {
                Book.Sheets.Type("types", "P1", "Diameter", 800);
                Book.Save();
            }
            if (isAnswered)
            {
                _window.IsSlow = true;
                _window.Waits(ClosingAnswer.Save);
                SavesThere();
                _window.IsSlow = false;
                _window.EndsTyping();
            }
            else
            {
                SavesThere();
                _window.Run();
                _window.Waits(ClosingAnswer.Save);
            }
            _window.Run();
            Assert.Single(_rig.Projects.All);
            Assert.Contains("P1, Diameter: 800 from Excel replaced 700 typed here. [Use 700]", Says);
            Assert.Contains("P1 800", File());

            // They have seen it: the next one closes.
            Press(_one.Close);
            Assert.Empty(_rig.Projects.All);
        }

        // Open in Excel, or coming back, waits for the page. A save there comes first, and while its file is read the user begins a row that cannot be
        // finished: the answer from before that does not count any more.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void What_waited_asks_for_the_typing_again(bool isOpenThere)
        {
            Press(_one.OpenThere);
            _window.IsSlow = true;
            if (isOpenThere) Assert.True(new ButtonSlot(ButtonScope.PerProduct, "a", null, _one.OpenThere.Action).Press());
            else _places.ComeBack();
            Book.Sheets.Type("types", "P1", "Diameter", 800);
            _rig.Files.HeldOpening = new System.Threading.Tasks.TaskCompletionSource<bool>();
            Book.Save();
            _window.IsSlow = false;
            _window.EndsTyping();
            _window.Run();
            Assert.Contains("P1 800", Here);
            _window.Typing = _one.Project;
            _window.CannotEnd = "The new row has no name.";
            Book.Sheets.Type("types", "P1", "Diameter", 900);
            _rig.Files.HeldOpening.SetResult(true);
            Assert.True(System.Threading.SpinWait.SpinUntil(() => { _window.Run(); return Says.Contains("The new row has no name."); }, TimeSpan.FromSeconds(20)));
            Assert.Contains("P1 800", Here);
            Assert.Equal(1, _window.Minimized);
        }

        // The user said yes to letting go of what there was. What they changed after that, while something of Excel's was read, they did not.
        [Fact]
        public void Discard_lets_go_of_no_more_than_was_said()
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
                PageAction discard = back.Banners.SelectMany(b => b.Actions).Single(a => a.Label == "Discard…");
                excel.Opens();
                rig.Files.HeldOpening = new System.Threading.Tasks.TaskCompletionSource<bool>();
                excel.Only.Save();
                Press(discard);
                back.Project.Set("types", "P2", "Diameter", 750);
                rig.Files.HeldOpening.SetResult(true);
                Assert.True(System.Threading.SpinWait.SpinUntil(() => { _window.Run(); return back.Banners.Any(b => b.Text.Contains("So nothing was discarded.")); }, TimeSpan.FromSeconds(20)));
                Assert.Contains(back.Project.Edits.Current.Tables["types"].Rows, r => r["Diameter"] == CellValue.FromNumber(750));
            }
        }

        // A save there is read, the user types on there, and the window comes back meanwhile: what came after the save comes in after it.
        [Fact]
        public void Coming_back_during_a_read_happens_after_it()
        {
            Press(_one.OpenThere);
            _one.Project.Set("types", "P1", "Diameter", 800);
            _rig.Files.HeldOpening = new System.Threading.Tasks.TaskCompletionSource<bool>();
            Press(_one.Save);
            Book.Sheets.Type("types", "P1", "Diameter", 900);
            ComesBack();
            Assert.Contains("P1 800", Here);
            Assert.False(new ButtonSlot(ButtonScope.PerProduct, "a", null, _one.OpenThere.Action).Press());
            _rig.Files.HeldOpening.SetResult(true);
            Assert.True(System.Threading.SpinWait.SpinUntil(() => { _window.Run(); return Here.Contains("P1 900"); }, TimeSpan.FromSeconds(20)));
            Assert.Contains("P1 800", File());
            Assert.Equal("Unsaved changes", _one.State.Text);
        }

        // Excel saves twice, and the user closes the project with a save while the first is read: each has its turn, and none ends another.
        [Fact]
        public void A_closing_save_waits_for_all_that_came_before_it()
        {
            Press(_one.OpenThere);
            _one.Project.Set("types", "P2", "Diameter", 700);
            _rig.Files.HeldOpening = new System.Threading.Tasks.TaskCompletionSource<bool>();
            Book.Sheets.Type("types", "P1", "Diameter", 800);
            Book.Save();
            Book.Sheets.Type("types", "P1", "Diameter", 900);
            Book.Save();
            Action late = null;
            _places.Later = (time, action) => late = action;
            _window.Answers.Enqueue(ClosingAnswer.Save);
            Assert.True(new ButtonSlot(ButtonScope.PerProduct, "a", null, _one.Close.Action).Press());
            late();
            _window.Run();
            Assert.Single(_window.Asked);
            _rig.Files.HeldOpening.SetResult(true);
            Assert.True(System.Threading.SpinWait.SpinUntil(() => { _window.Run(); return _rig.Projects.All.Count == 0; }, TimeSpan.FromSeconds(20)));
            Assert.Equal((3, "P1 900; P2 700"), (Book.Saves, File()));
        }

        // Two saves there, each read in its time, and a closing: it waits until the second is read too, and has nothing to ask then.
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void A_closing_waits_until_nothing_runs_and_stops_where_one_of_them_failed(bool isRead)
        {
            Press(_one.OpenThere);
            var first = new System.Threading.Tasks.TaskCompletionSource<bool>();
            var second = new System.Threading.Tasks.TaskCompletionSource<bool>();
            _rig.Files.HeldOpening = first;
            Book.Sheets.Type("types", "P1", "Diameter", 800);
            Book.Save();
            Book.Sheets.Type("types", "P1", "Diameter", 900);
            Book.Save();
            _places.Later = (time, action) => { };
            Assert.True(new ButtonSlot(ButtonScope.PerProduct, "a", null, _one.Close.Action).Press());
            int openings = _rig.Files.Openings.Count;
            _rig.Files.HeldOpening = second;
            first.SetResult(true);
            Assert.True(System.Threading.SpinWait.SpinUntil(() => { _window.Run(); return _rig.Files.Openings.Count > openings; }, TimeSpan.FromSeconds(20)));
            _window.Run();
            Assert.Equal((0, 1), (_window.Asked.Count, _rig.Projects.All.Count));
            if (!isRead) _rig.Files.OpeningProblem = FileProblem.Held;
            second.SetResult(true);
            Assert.True(System.Threading.SpinWait.SpinUntil(() => { _window.Run(); return isRead ? _rig.Projects.All.Count == 0 : Says.Contains("could not be read"); }, TimeSpan.FromSeconds(20)));
            _window.Run();

            // One that failed is shown, and nothing is asked over it.
            Assert.Equal((0, isRead ? 0 : 1), (_window.Asked.Count, _rig.Projects.All.Count));
        }

        // The question names Tower A. Before it is answered, Ramp gets something from Excel: Don't save lets go of Tower A's changes, and Ramp is asked about.
        [Fact]
        public void Dont_save_lets_go_only_of_what_was_asked_about()
        {
            _rig.Files.Put(Rig.Ramp);
            ProjectActions ramp = _places.Of(_rig.Opened(Rig.Ramp));
            Press(ramp.OpenThere);
            _one.Project.Set("types", "P2", "Diameter", 700);
            bool? isClosed = null;
            _places.CloseAll(ended => isClosed = ended);
            _window.Run();
            Assert.Equal("Save the changes to Tower A?", _window.Asked.Single().Title);
            Book.Sheets.Type("types", "P1", "Diameter", 800);
            ComesBack();
            _window.Waits(ClosingAnswer.DontSave);
            _window.Run();
            Assert.Equal((2, null), (_rig.Projects.All.Count, isClosed));
            Assert.Equal("Save the changes to 2 projects?", _window.Asked.Last().Title);
            Assert.EndsWith("If you don't save them, they are lost. What went into an open workbook already stays in it.", _window.Asked.Last().Message);
            _window.Waits(ClosingAnswer.DontSave);
            _window.Run();
            Assert.Equal((0, true), (_rig.Projects.All.Count, isClosed));
        }

        // Ramp is as its file, though its workbook has another value. While the question about Tower A stands, Excel saves 900 there, over what was typed in
        // Ramp: it is as its file again, and nobody has seen that.
        [Fact]
        public void Dont_save_does_not_close_another_one_whose_typed_value_was_replaced()
        {
            _rig.Files.Put(Rig.Ramp);
            ProjectActions ramp = _places.Of(_rig.Opened(Rig.Ramp));
            Press(ramp.OpenThere);
            Book.Sheets.Type("types", "P1", "Diameter", 800);
            ComesBack();
            ramp.Project.Set("types", "P1", "Diameter", 600);
            _one.Project.Set("types", "P2", "Diameter", 700);
            _places.CloseAll(_ => { });
            _window.Run();
            Assert.Equal("Save the changes to Tower A?", _window.Asked.Single().Title);
            Book.Sheets.Type("types", "P1", "Diameter", 900);
            Book.Save();
            _window.Run();
            Assert.False(ramp.Project.HasUnsavedWork);
            _window.Waits(ClosingAnswer.DontSave);
            _window.Run();
            Assert.Equal((2, ramp.Project), (_rig.Projects.All.Count, _window.Shown));
            Assert.Contains(ramp.Banners, b => b.Text == "P1, Diameter: 900 from Excel replaced 600 typed here.");
        }

        // The dialog for a name fails. What waited behind it goes on.
        [Fact]
        public void A_job_that_throws_leaves_the_next_one_its_turn()
        {
            Press(_one.OpenThere);
            Book.Sheets.Type("types", "P1", "Diameter", 800);
            _window.IsSlow = true;
            Assert.True(new ButtonSlot(ButtonScope.PerProduct, "a", null, _one.SaveAs.Action).Press());
            _places.ComeBack();
            _window.IsSlow = false;
            _window.Throws = new InvalidOperationException("No dialog.");
            Assert.Throws<InvalidOperationException>(() => _window.EndsTyping());
            Assert.Contains("P1 800", Here);
            _window.Throws = null;

            // The failed dialog answers late, while another job runs. That is none of its business.
            _window.IsSlow = true;
            Assert.True(new ButtonSlot(ButtonScope.PerProduct, "a", null, _one.SaveAs.Action).Press());
            _window.IsSlow = false;
            _window.Late(@"C:\Jobs\Late.xlsx", false);
            _window.Run();
            Assert.Empty(_rig.Files.Saves);
            _window.EndsTyping();
            _window.Run();
            Assert.Equal(Rig.Ramp, _one.Project.Path);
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
            _window.IsSlow = false;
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
