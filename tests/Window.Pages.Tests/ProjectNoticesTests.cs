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
    /// The banners of an open project (#1956, sections 4.1 and 4.4, pictures 09, 10, 16, 17, 21 and 23): what another program did to its file, the
    /// questions only the user can answer, and unsaved work that came back. Held to the real list of projects and its join.
    /// </summary>
    public sealed class ProjectNoticesTests : IDisposable
    {
        private static TableSchema Schema(string id, string sheet, string[] keys, params string[] headers) =>
            new TableSchema(id, "PileX_" + id, keys, headers.Select(h => new ColumnSpec(h, h == "Type" || h == "Mark" ? ColumnType.Text : ColumnType.Number, required: false)).ToArray(), new TableSheetLayout("PileX " + sheet));

        private static readonly ProjectFormat Format = new ProjectFormat("PileX", 1, new[]
        {
            Schema("types", "Pile types", new[] { "Type" }, "Type", "Diameter", "Cover"), Schema("zones", "Zones", new[] { "Type", "No." }, "Type", "No.", "Pitch"),
            Schema("piles", "Piles", new[] { "Mark" }, "Mark", "Type", "Level"), Schema("settings", "Settings", new string[0], "Cover", "Level"),
        }, new Dictionary<string, IReadOnlyList<IReadOnlyDictionary<string, CellValue>>> { ["settings"] = new[] { new Dictionary<string, CellValue> { ["Cover"] = CellValue.FromNumber(50) } } }, new[] { new KeyLink("zones", "Type", "types"), new KeyLink("piles", "Type", "types") });

        /// <summary>A window whose user says yes or no, and whose thread runs what was posted when the test says.</summary>
        private sealed class MadeUpWindow : IProjectWindow
        {
            private readonly System.Collections.Concurrent.ConcurrentQueue<Action> _posted = new System.Collections.Concurrent.ConcurrentQueue<Action>();
            internal readonly List<ConfirmRequest> Asked = new List<ConfirmRequest>();
            internal bool IsSure = true;
            internal string CannotEnd;
            internal Action Ending = () => { };

            /// <summary>A page that takes its time to finish the typing.</summary>
            internal bool IsSlow;
            internal Action EndsTyping;
            internal OpenProject Shown;
            internal ClosingAnswer Answer = ClosingAnswer.Save;

            public bool IsTyping(OpenProject project) => false;
            public void EndTyping(OpenProject project, Action<string> ended)
            {
                Ending();
                if (IsSlow) EndsTyping = () => ended(CannotEnd);
                else ended(CannotEnd);
            }

            public void AskWhere(OpenProject project, Action<string, bool> chosen) => chosen(Rig.Ramp, false);
            public void Ask(ClosingQuestion question, Action<ClosingAnswer> answered) => answered(Answer);
            public void AskWhatToOpen(Action<string> chosen) => chosen(null);
            public void ShowProjects() { }
            public void Confirm(ConfirmRequest question, Action<bool> answered) { Asked.Add(question); answered(IsSure); }
            public void Show(OpenProject project) => Shown = project;
            internal int Posts => System.Threading.Volatile.Read(ref _posts);
            private int _posts;

            public void Post(Action action)
            {
                _posted.Enqueue(action);
                System.Threading.Interlocked.Increment(ref _posts);
            }

            internal void Run() { while (_posted.TryDequeue(out Action action)) action(); }
        }

        private const string Types = "P1 600 75; P2 1000 75; P3 700 75", Zones = "P1 1 150; P1 2 200", Piles = "K1 P1 -1; K2 P2 -2";

        private Rig _rig;
        private MadeUpWindow _window;
        private ProjectPlaces _places;
        private ProjectActions _one;

        public ProjectNoticesTests()
        {
            Program(null);
            Excel();
            Open();
        }

        public void Dispose()
        {
            _places.Dispose();
            _rig.Projects.Dispose();
        }

        // A program begins. The one before it ended with no word.
        private void Program(Rig before, params mbi.platform.modules.IProduct[] more)
        {
            _rig = new Rig(before, new mbi.platform.modules.IProduct[] { new PileX(format: Format) }.Concat(more).ToArray());
            _window = new MadeUpWindow();
            _places = new ProjectPlaces(_rig.Projects, _window);
        }

        private void Open() => _one = _places.Of(_rig.Opened());

        private static TableContent Table(string id, string rows)
        {
            TableSchema schema = Format.Tables.First(t => t.TableId == id);
            return new TableContent(id, schema.DefaultName, 4, schema.Columns.Select(c => c.Header).ToArray(), rows.Split(new[] { "; " }, StringSplitOptions.RemoveEmptyEntries).Select(row =>
                row.Split(' ').Select((cell, i) => cell == "_" ? CellValue.Empty : schema.Columns[i].Type == ColumnType.Text ? CellValue.FromText(cell) : CellValue.FromNumber(double.Parse(cell, System.Globalization.CultureInfo.InvariantCulture))).ToArray()));
        }

        /// <summary>Another program saves the file.</summary>
        private void Excel(string types = Types, string zones = Zones, string piles = Piles, string readOnly = null, string questions = null, string settings = "50 0") =>
            _rig.Files.Files[Rig.TowerA] = ProjectFileRead.Of(new[] { Table("types", types), Table("zones", zones), Table("piles", piles), Table("settings", settings) }, new string[0], new UnreadCell[0], readOnly, questions, false);

        private void Save()
        {
            Assert.True(new ButtonSlot(ButtonScope.PerProduct, "a", null, _one.Save.Action).Press());
            _window.Run();
        }

        private void Press(string label)
        {
            PageAction button = _one.Banners.SelectMany(b => b.Actions).Single(a => a.Label == label);
            Assert.True(new ButtonSlot(ButtonScope.PerProduct, button.Id, null, button.Action).Press(), label);
            _window.Run();
        }

        private string Says => string.Join(" / ", _one.Banners.Select(b => b.Text + string.Concat(b.Actions.Select(a => " [" + a.Label + "]"))));

        private string Rows(string tableId) => string.Join("; ", _one.Project.Edits.Current.Tables[tableId].Rows.Select(r => string.Join(" ", Format.Tables.First(t => t.TableId == tableId).Columns.Select(c => r[c.Header].IsBlank ? "_" : r[c.Header].ToString()))));

        [Fact]
        public void What_came_is_told_by_table()
        {
            _one.Project.Set("types", "P3", "Cover", 50);
            Excel("P1 650 75; P2 1000 75; P3 700 75", piles: "K2 P2 -2; K3 P2 -3; K4 P2 -4");
            Save();
            Assert.Equal("Read from the file: 1 value changed in Pile types, 2 rows added and 1 deleted in Piles.", Says);
            Assert.Equal((BannerKind.Info, "P1 650 75; P2 1000 75; P3 700 50"), (_one.Banners.Single().Kind, Rows("types")));

            // What comes before that is closed is counted with it.
            _one.Project.Set("types", "P3", "Cover", 60);
            Excel("P1 650 75; P2 1100 75; P3 700 50", piles: "K2 P2 -2; K3 P2 -3; K4 P2 -4");
            Save();
            Assert.Equal("Read from the file: 2 rows added and 1 deleted in Piles, 2 values changed in Pile types.", Says);
            _one.Dismiss("project.news");
            Assert.Empty(_one.Banners);
        }

        [Fact]
        public void A_typed_value_that_was_replaced_is_named_with_both_and_one_press_puts_it_back()
        {
            _one.Project.Set("types", "P2", "Diameter", 1200);
            Excel("P1 600 75; P2 900 75; P3 700 75");
            Save();
            Assert.Equal("P2, Diameter: 900 from the file replaced 1200 typed here. [Use 1200]", Says);
            Assert.Equal(("P1 600 75; P2 900 75; P3 700 75", "Saved 09:15"), (Rows("types"), _one.State.Text));

            Press("Use 1200");
            Assert.Equal(("", "P1 600 75; P2 1200 75; P3 700 75", "Unsaved changes"), (Says, Rows("types"), _one.State.Text));
            Assert.Equal(EditStatus.Written, _one.Project.Edits.Undo().Status);
            Assert.Equal("P1 600 75; P2 900 75; P3 700 75", Rows("types"));
        }

        [Fact]
        public void Up_to_three_are_named_with_their_values_and_more_are_counted()
        {
            _one.Project.Set("types", "P1", "Diameter", 610);
            _one.Project.Set("types", "P1", "Cover", null);
            Excel("P1 620 60; P2 1000 80; P3 700 75");
            Save();

            // A value that replaced none is told beside them.
            Assert.Equal("2 values from the file replaced values typed here: P1, Diameter, 620 for 610; P1, Cover, 60 for a blank. [Use the typed values] / Read from the file: 1 value changed in Pile types.", Says);
            _one.Dismiss("project.taken");
            _one.Dismiss("project.news");

            foreach (string type in new[] { "P1", "P2", "P3" }) foreach (string header in new[] { "Diameter", "Cover" }) if (type + header != "P3Cover") _one.Project.Set("types", type, header, 1);
            Excel("P1 2 2; P2 2 2; P3 2 75");
            Save();
            Assert.Equal("5 values from the file replaced values typed here: P1, Diameter; P1, Cover; P2, Diameter and 2 more. [Use the typed values]", Says);
            Press("Use the typed values");
            Assert.Equal(("", "P1 1 1; P2 1 1; P3 1 75"), (Says, Rows("types")));
            _one.Project.Edits.Undo();
            Assert.Equal("P1 2 2; P2 2 2; P3 2 75", Rows("types"));
        }

        [Fact]
        public void A_value_the_user_changed_since_is_told_no_more()
        {
            _one.Project.Set("types", "P2", "Diameter", 1200);
            Excel("P1 600 75; P2 900 75; P3 700 75");
            Save();
            _one.Project.Set("types", "P2", "Diameter", 950);
            _window.Run();
            Assert.Equal("", Says);
        }

        [Fact]
        public void What_was_being_typed_as_the_button_was_pressed_stays()
        {
            foreach (string type in new[] { "P1", "P2" }) _one.Project.Set("types", type, "Diameter", 1200);
            Excel("P1 900 75; P2 900 75; P3 700 75");
            Save();
            _window.Ending = () => _one.Project.Set("types", "P2", "Diameter", 950);
            Press("Use the typed values");
            Assert.Equal(("", "P1 1200 75; P2 950 75; P3 700 75"), (Says, Rows("types")));
        }

        // The window calls P2 P9 by now, so a pile that the file gives P2 names P9 here.
        [Fact]
        public void A_replaced_name_is_told_by_the_name_the_window_has_for_it()
        {
            _one.Project.Rename("P2", "P9");
            _one.Project.Set("piles", "K1", "Type", "P3");
            Excel(piles: "K1 P2 -1; K2 P2 -2");
            Save();
            Assert.Equal("K1, Type: P9 from the file replaced P3 typed here. [Use P3]", Says);
            Press("Use P3");
            Assert.Equal("K1 P3 -1; K2 P2 -2", Rows("piles"));
        }

        [Fact]
        public void The_button_writes_into_the_row_it_named_whatever_that_is_called_by_now()
        {
            _one.Project.Set("types", "P2", "Diameter", 1200);
            Excel("P1 600 75; P2 900 75; P3 700 75");
            Save();
            _one.Project.Rename("P2", "P9");
            _one.Project.Add("P2", 900);
            _window.Run();
            Assert.Equal("P9, Diameter: 900 from the file replaced 1200 typed here. [Use 1200]", Says);
            Press("Use 1200");
            Assert.Equal("P1 600 75; P9 1200 75; P3 700 75; P2 900 _", Rows("types"));
        }

        [Fact]
        public void A_replaced_value_whose_row_goes_is_told_no_more_and_again_once_it_is_back()
        {
            _one.Project.Set("types", "P2", "Diameter", 1200);
            Excel("P1 600 75; P2 900 75; P3 700 75");
            Save();
            _one.Project.Delete("P2");
            Assert.Equal("", Says);
            _one.Project.Edits.Undo();
            Assert.Equal("P2, Diameter: 900 from the file replaced 1200 typed here. [Use 1200]", Says);
        }

        [Fact]
        public void The_one_row_of_a_table_with_no_key_has_its_button_too()
        {
            void Cover(double value) => _one.Project.Do(b => b.Set("settings", new RowRef("", _one.Project.Edits.Current.Tables["settings"].Rows[0].SheetRow), "Cover", CellValue.FromNumber(value)));
            Cover(60);
            Excel(settings: "80 0");
            Save();
            Assert.Equal("Settings, Cover: 80 from the file replaced 60 typed here. [Use 60]", Says);
            Press("Use 60");
            Assert.Equal(("", "60 0"), (Says, Rows("settings")));
        }

        [Fact]
        public void A_value_that_was_seen_to_is_told_no_more_though_it_is_typed_again_and_a_new_one_is_told_once()
        {
            _one.Project.Set("types", "P2", "Diameter", 1200);
            Excel("P1 600 75; P2 900 75; P3 700 75");
            Save();
            _one.Project.Set("types", "P2", "Diameter", 950);
            _one.Project.Set("types", "P2", "Diameter", 900);
            Assert.Equal("", Says);

            // The same cell once more.
            _one.Project.Set("types", "P2", "Diameter", 1300);
            Excel("P1 600 75; P2 901 75; P3 700 75");
            Save();
            Assert.Equal("P2, Diameter: 901 from the file replaced 1300 typed here. [Use 1300]", Says);
        }

        [Fact]
        public void An_answer_is_for_the_question_that_was_shown()
        {
            foreach (string type in new[] { "P1", "P2" }) _one.Project.Set("types", type, "Diameter", 1200);
            Excel("P3 700 75", piles: "K3 P3 -3");
            Save();
            Assert.StartsWith("P1 is gone from the file.", Says);
            _window.IsSlow = true;
            Press("Keep P1");
            _one.Project.Delete("P1");
            _window.Run();
            Assert.StartsWith("P2 is gone from the file.", Says);
            _window.EndsTyping();
            _window.Run();
            Assert.StartsWith("P2 is gone from the file.", Says);
        }

        [Fact]
        public void Two_values_that_show_the_same_are_told_with_all_their_digits()
        {
            var words = new JoinWords(new PileX(format: Format), "the file");
            var one = new TakenValue("piles", "K1", "Level", CellValue.FromNumber(1.2312345678901), CellValue.FromNumber(1.2312345678902));
            Assert.Equal("K1, Level: 1.2312345678902 from the file replaced 1.2312345678901 typed here.", words.Taken(new[] { one }));
            Assert.Equal("Use 1.2312345678901", words.Use(new[] { one }));
        }

        [Fact]
        public void A_read_only_project_says_why_its_question_cannot_be_answered()
        {
            _one.Project.Set("types", "P2", "Diameter", 1200);
            Excel("P1 600 75; P3 700 75", piles: "K1 P1 -1");
            Save();
            string questions = _rig.Files.Files[Rig.TowerA].OpenQuestions;
            _rig.Projects.Close(_one.Project);
            Excel("P1 600 75; P2 1200 75; P3 700 75", piles: "K1 P1 -1", readOnly: "A newer version of PileX saved this file.", questions: questions);
            Open();
            PageAction keep = _one.Banners.Single(b => b.Id == "project.question").Actions.Single();
            var slot = new ButtonSlot(ButtonScope.PerProduct, keep.Id, null, keep.Action);
            Assert.Equal((ButtonState.Inactive, "A newer version of PileX saved this file."), (slot.State, slot.ReasonText));
        }

        [Fact]
        public void A_type_renamed_there_is_asked_about_and_both_stay()
        {
            _one.Project.Set("types", "P2", "Diameter", 1200);
            Excel("P1 600 75; P9 1000 75; P3 700 75", piles: "K1 P1 -1; K2 P9 -2");
            Save();
            Assert.StartsWith("The file has no P2 any more, and P9 is new there. You changed P2 here, so both are kept. Both can count in the count. [Keep both] [P9 is P2 renamed]", Says);
            Assert.Equal("P1 600 75; P9 1000 75; P2 1200 75; P3 700 75", Rows("types"));

            Press("Keep both");
            Assert.DoesNotContain("Keep both", Says);
            Assert.Equal(("P1 600 75; P9 1000 75; P2 1200 75; P3 700 75", "Unsaved changes"), (Rows("types"), _one.State.Text));
            _one.Project.Edits.Undo();
            _window.Run();
            Press("P9 is P2 renamed");
            Assert.Equal("P1 600 75; P9 1200 75; P3 700 75", Rows("types"));
            Assert.DoesNotContain("renamed", Says);
        }

        [Fact]
        public void A_type_that_is_gone_there_and_one_with_several_new_ones_have_their_own_words()
        {
            _one.Project.Set("types", "P2", "Diameter", 1200);
            Excel("P1 600 75; P3 700 75", piles: "K1 P1 -1");
            Save();
            Assert.StartsWith("P2 is gone from the file. You changed it here, so it was kept. It can still count in the count. [Keep P2]", Says);
            Press("Keep P2");
            Save();

            _one.Project.Set("types", "P3", "Diameter", 720);
            Excel("P1 600 75; P2 1200 75; P7 1 75; P8 1 75", piles: "K1 P1 -1");
            Save();
            Assert.StartsWith("The file has no P3 any more, and P7 and P8 are new there. You changed P3 here, so all are kept. All can count in the count. If one of them replaces P3, delete P3. [Keep all]", Says);
        }

        [Fact]
        public void A_question_that_was_closed_comes_back_with_the_next_save_and_with_the_file()
        {
            _one.Project.Set("types", "P2", "Diameter", 1200);
            Excel("P1 600 75; P9 1000 75; P3 700 75", piles: "K1 P1 -1; K2 P9 -2");
            Save();
            _one.Dismiss("project.question");
            Assert.DoesNotContain("Keep both", Says);
            _one.Project.Set("types", "P1", "Cover", 80);
            Save();
            Assert.Contains("[Keep both]", Says);

            _rig.Projects.Close(_one.Project);
            Open();
            Assert.Contains("[Keep both]", Says);
        }

        [Fact]
        public void Closing_stops_once_where_a_typed_value_was_replaced_and_not_for_a_question()
        {
            bool Close()
            {
                bool? closed = null;
                _places.Close(new[] { _one.Project }, isClosed => closed = isClosed);
                _window.Run();
                return closed.Value;
            }
            _one.Project.Set("types", "P2", "Diameter", 1200);
            Excel("P1 600 75; P2 900 75; P3 700 75");
            Assert.False(Close());
            Assert.Equal((_one.Project, "P2, Diameter: 900 from the file replaced 1200 typed here. [Use 1200]"), (_window.Shown, Says));
            Assert.True(Close());

            // The file keeps the question.
            Open();
            _one.Project.Set("types", "P2", "Diameter", 1200);
            Excel("P1 600 75; P9 900 75; P3 700 75", piles: "K1 P1 -1; K2 P9 -2");
            Assert.True(Close());
            Open();
            Assert.Contains("[Keep both]", Says);
        }

        [Fact]
        public void A_row_that_cannot_be_finished_holds_an_answer_back()
        {
            _one.Project.Set("types", "P2", "Diameter", 1200);
            Excel("P1 600 75; P2 900 75; P3 700 75");
            Save();
            _window.CannotEnd = "The new pile type has no name.";
            Press("Use 1200");
            Assert.Equal(("The new pile type has no name. / P2, Diameter: 900 from the file replaced 1200 typed here. [Use 1200]", "P1 600 75; P2 900 75; P3 700 75"), (Says, Rows("types")));
        }

        [Fact]
        public void A_banner_that_says_the_same_is_the_same_one()
        {
            _one.Project.Set("types", "P2", "Diameter", 1200);
            Excel("P1 600 75; P2 900 75; P3 700 75");
            Save();
            PageBanner shown = _one.Banners.Single();
            _one.Project.Set("types", "P1", "Cover", 80);
            _window.Run();
            Assert.Same(shown, _one.Banners.Single());
        }

        [Fact]
        public void A_newer_versions_file_says_so_until_it_is_saved_under_another_name()
        {
            _rig.Projects.Close(_one.Project);
            Excel(readOnly: "A newer version of PileX saved this file.");
            Open();
            PageBanner banner = _one.Banners.Single();
            Assert.Equal(("A newer version of PileX saved this file.", BannerKind.StopsWork, true), (banner.Text, banner.Kind, banner.Stays));
            _one.Dismiss(ProjectActions.ReadOnlyId);
            Assert.Single(_one.Banners);
            new ButtonSlot(ButtonScope.PerProduct, "a", null, _one.SaveAs.Action).Press();
            _window.Run();
            Assert.Empty(_one.Banners);
        }

        // The program ends with unsaved work, and another one begins.
        private void ComesBack(TimeSpan later = default, params mbi.platform.modules.IProduct[] more)
        {
            _rig.CopyTimePasses();
            Rig before = _rig;
            Program(before, more);
            _rig.Now += later;
            _one = _places.Of(_rig.Projects.BringBackAsync().Result.Single());
            _window.Run();
        }

        [Fact]
        public void Unsaved_work_that_came_back_says_from_when_until_it_is_saved()
        {
            _one.Project.Set("types", "P2", "Diameter", 1200);
            ComesBack(TimeSpan.FromHours(2));
            Assert.Equal("Tower A has unsaved changes from 09:15. [Save] [Discard…]", Says);
            Press("Save");
            Assert.Equal(("", "Saved 11:15"), (Says, _one.State.Text));
        }

        [Fact]
        public void Unsaved_work_that_came_back_is_told_no_more_once_the_project_is_as_its_file()
        {
            _one.Project.Set("types", "P2", "Diameter", 1200);
            ComesBack();
            _one.Project.Set("types", "P2", "Diameter", 1000);
            _window.Run();
            Assert.Equal(("", "Saved"), (Says, _one.State.Text));
            _one.Project.Set("types", "P2", "Diameter", 1100);
            _window.Run();
            Assert.Equal("", Says);
        }

        [Fact]
        public void Of_another_day_it_names_the_day()
        {
            _one.Project.Set("types", "P2", "Diameter", 1200);
            ComesBack(TimeSpan.FromDays(2));
            Assert.StartsWith("Tower A has unsaved changes from 26 December, 09:15.", Says);
            _one.Dismiss(ProjectActions.CameBackId);
            Assert.Equal(("", "Unsaved changes"), (Says, _one.State.Text));
        }

        [Fact]
        public void Discard_asks_and_shows_the_file_as_it_was_saved()
        {
            _one.Project.Set("types", "P2", "Diameter", 1200);
            ComesBack();
            _window.IsSure = false;
            Press("Discard…");
            Assert.Equal(("Discard the changes to Tower A?", "It goes back to what its file has.", "Discard"), (_window.Asked.Single().Title, _window.Asked.Single().Message, _window.Asked.Single().Label));
            Assert.Equal(1200, _one.Project.Edits.Current.Tables["types"].Rows[1]["Diameter"].Number);

            // As the file is by now, and not as it was when the project was opened.
            Excel("P1 600 75; P2 1010 75; P3 700 75");
            _window.IsSure = true;
            OpenProject old = _one.Project;
            Press("Discard…");
            _one = _places.All.Single();
            Assert.NotSame(old, _one.Project);
            Assert.Equal((_one.Project, "", "P1 600 75; P2 1010 75; P3 700 75", "Saved"), (_window.Shown, Says, Rows("types"), _one.State.Text));
            Assert.Empty(_rig.Copies.Kept);
        }

        [Fact]
        public void Discard_keeps_the_work_where_the_file_cannot_be_read()
        {
            _one.Project.Set("types", "P2", "Diameter", 1200);
            ComesBack();
            _rig.Files.Files.Clear();
            Press("Discard…");
            Assert.Equal("It is gone. So nothing was discarded. / Tower A has unsaved changes from 09:15. [Save] [Discard…]", Says);
            Press("Save");
            Assert.Equal("Saved 09:15", _one.State.Text);
        }

        // The file is read on another thread, which can take its time.
        private void DiscardMeanwhile(Action meanwhile)
        {
            _one.Project.Set("types", "P2", "Diameter", 1250);
            ComesBack();
            _rig.Files.HeldOpening = new System.Threading.Tasks.TaskCompletionSource<bool>();
            Press("Discard…");
            meanwhile();
            int posts = _window.Posts;
            _rig.Files.HeldOpening.SetResult(true);
            Assert.True(System.Threading.SpinWait.SpinUntil(() => _window.Posts > posts, TimeSpan.FromSeconds(20)));
            _window.Run();
        }

        [Fact]
        public void What_is_typed_while_the_file_is_read_is_not_discarded()
        {
            DiscardMeanwhile(() => _one.Project.Set("types", "P3", "Diameter", 710));
            Assert.Equal("Tower A was changed while its file was read. So nothing was discarded. / Tower A has unsaved changes from 09:15. [Save] [Discard…]", Says);
            Assert.Equal("P1 600 75; P2 1250 75; P3 710 75", Rows("types"));
            Assert.Single(_rig.Projects.All);
        }

        [Fact]
        public void A_question_answered_while_the_file_is_read_is_not_discarded()
        {
            _one.Project.Set("types", "P2", "Diameter", 1200);
            Excel("P1 600 75; P3 700 75", piles: "K1 P1 -1");
            Save();
            DiscardMeanwhile(() => _one.Project.Keep(_one.Project.Questions[0]));
            Assert.StartsWith("Tower A was changed while its file was read. So nothing was discarded.", Says);
            Assert.Single(_rig.Projects.All);
        }

        [Fact]
        public void A_project_that_closes_as_the_file_was_read_already_leaves_nothing_to_show()
        {
            _one.Project.Set("types", "P2", "Diameter", 1200);
            ComesBack();
            PageAction discard = _one.Banners.Single().Actions[1];
            new ButtonSlot(ButtonScope.PerProduct, discard.Id, null, discard.Action).Press();
            Assert.True(System.Threading.SpinWait.SpinUntil(() => _window.Posts > 1, TimeSpan.FromSeconds(20)));
            _rig.Projects.Close(_one.Project);
            _window.Run();
            Assert.Null(_window.Shown);
            Assert.Empty(_places.All);
        }

        [Fact]
        public void A_closing_that_waits_for_a_discard_shows_no_project_that_is_gone()
        {
            bool? closed = null;
            OpenProject old = _one.Project;
            DiscardMeanwhile(() =>
            {
                old = _one.Project;
                _places.Close(new[] { old }, isClosed => closed = isClosed);
            });
            Assert.False(closed);
            Assert.NotSame(old, _window.Shown);
            Assert.Same(_places.All.Single().Project, _window.Shown);
        }

        [Fact]
        public void A_project_that_closed_meanwhile_is_not_shown_and_the_one_that_was_read_is_let_go()
        {
            DiscardMeanwhile(() => _rig.Projects.Close(_one.Project));
            Assert.Empty(_places.All);
            Assert.Null(_window.Shown);
            Assert.All(((PileX)_rig.Projects.Products[0]).All, opened => Assert.True(opened.Disposed));
        }

        [Fact]
        public void A_file_that_is_another_products_by_now_takes_no_projects_place()
        {
            _one.Project.Set("types", "P2", "Diameter", 1200);
            ComesBack(default, new PileX("WindX"));
            _rig.Files.Put(Rig.TowerA, product: "WindX");
            Press("Discard…");
            Assert.Single(_rig.Projects.All);
            Assert.StartsWith("This workbook holds no PileX project. So nothing was discarded.", Says);
        }

        [Fact]
        public void Discard_closes_a_project_with_no_file()
        {
            _rig.Projects.Close(_one.Project);
            _one = _places.Of(_rig.Projects.New(_rig.Projects.Products[0]));
            _one.Project.Do(b => b.InsertRow("types", 0, new Dictionary<string, CellValue> { ["Type"] = CellValue.FromText("P1") }));
            ComesBack();
            Assert.Equal("Project 1 has unsaved changes from 09:15. [Save] [Discard…]", Says);
            Press("Discard…");
            Assert.Equal("It has no file, so it closes.", _window.Asked.Single().Message);
            Assert.Empty(_places.All);
        }

        private static JoinCell Cell(string table, string key, string header, object here, object there, bool changedHere, bool changedThere)
        {
            CellValue Of(object value) => value == null ? CellValue.Empty : value is string text ? CellValue.FromText(text) : CellValue.FromNumber(Convert.ToDouble(value));
            return new JoinCell(table, key, header, Of(here), Of(there), changedHere, changedThere, 1, 1);
        }

        private static string Note(JoinNoteKind kind, params (string Table, string Key, JoinCell[] Cells)[] notes) =>
            new JoinWords(new PileX(format: Format), "the file").Note(notes.Select(n => new JoinNote(kind, n.Table, n.Key, n.Cells)).ToList());

        [Fact]
        public void Each_kind_of_note_has_its_words()
        {
            JoinCell[] twice = { Cell("types", "P1", "Diameter", 600, 620, false, true), Cell("types", "P1", "Cover", 80, 75, true, false), Cell("piles", "K1", "Level", -9, -1, true, false) }, none = new JoinCell[0];
            Assert.Equal("P1 was changed in both places: Diameter in the file, Cover; K1 in Piles, Level here. Check it.", Note(JoinNoteKind.ChangedTwice, ("types", "P1", twice)));
            Assert.Equal("2 rows were changed in both places, here and in the file: P1 and P2 in Pile types. Check them.", Note(JoinNoteKind.ChangedTwice, ("types", "P1", twice), ("types", "P2", twice)));
            Assert.Equal("P1 / 2 in Zones is gone from the file. You changed it here, so it was kept.", Note(JoinNoteKind.KeptGoneThere, ("zones", "P1\u001F2", none)));
            Assert.Equal("P1 and P2 in Pile types; K1 in Piles were deleted here and changed in the file, so they were kept.", Note(JoinNoteKind.KeptGoneHere, ("types", "P1", none), ("types", "P2", none), ("piles", "K1", none)));
            Assert.Equal("The rows of P1 in Zones were changed in both places, and a row's number can be another one there. So they are as one side has them. Check them. Typed here and not kept: P1 / 2, Pitch 150.",
                Note(JoinNoteKind.PartsTaken, ("zones", "P1", new[] { Cell("zones", "P1\u001F2", "Pitch", 150, 200, true, false) })));
            Assert.EndsWith(" Changed in the file and not taken: P1 / 2, Pitch 200.", Note(JoinNoteKind.PartsTaken, ("zones", "P1", new[] { Cell("zones", "P1\u001F2", "Pitch", 150, 200, false, true) })));
            Assert.Equal("The names in the file changed too, so P9 is P1 again and P8 is P2 again here.",
                Note(JoinNoteKind.NamesTakenBack, ("types", null, new[] { Cell("types", "P9", "Type", "P9", "P1", true, false), Cell("types", "P8", "Type", "P8", "P2", true, false) })));
            Assert.Equal("More than one row has the same name now: P1 in Pile types. Give each a name of its own.", Note(JoinNoteKind.NameTwice, ("types", "P1", none)));
            Assert.Equal("Rows with no name, or with one name, were changed in both places in Piles. Both sides' rows are there now. Check them.", Note(JoinNoteKind.NameTwice, ("piles", "", none)));
            Assert.Equal("The file has no Piles any more, so it is kept as here.", Note(JoinNoteKind.TableGone, ("piles", null, none)));
            Assert.Equal("The file has no longer every column that you typed in. Not kept: P1, Cover 80.", Note(JoinNoteKind.ColumnGone, ("types", "P1", new[] { Cell("types", "P1", "Cover", 80, null, true, false) })));
        }

        [Fact]
        public void Every_kind_of_note_is_told()
        {
            foreach (JoinNoteKind kind in Enum.GetValues(typeof(JoinNoteKind)).Cast<JoinNoteKind>().Where(k => k != JoinNoteKind.CellsTaken))
                Assert.EndsWith(".", Note(kind, ("types", "P1", new[] { Cell("types", "P1", "Cover", 80, 75, true, true) })));
        }
    }
}
