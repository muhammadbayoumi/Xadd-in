using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using mbi.platform.editing;
using mbi.platform.modules;
using mbi.platform.projects;
using mbi.platform.validation;
using mbi.project.file;
using mbi.samples;
using mbi.window.core;
using mbi.window.web;
using Xunit;

namespace Window.Web.Tests
{
    public sealed class WindowProjectsTests : IWindowHost, IValidationScheduler, IModuleLog, IDisposable
    {
        private static readonly byte[] Font = File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf"));
        private readonly string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        private readonly ConcurrentQueue<Action> later = new();
        private readonly List<string> errors = new(), ended = new();
        private readonly SampleProject sample;
        private readonly WindowTalk talk;
        private readonly Projects projects;
        private readonly RecoveryFolder copies;
        private string frame = "", widths = "", choice, fail, throwOnEnd;
        private bool receiving, over, dialogThrows;
        private int finishes, edit, minimized;
        private int sightings;
        private PageMessage go;
        private string draft;
        private Program program;
        private Action typed;
        private readonly List<(string, string)> asked = new();
        private string FileName => Path.Combine(folder, "Tower A.xlsx");

        public WindowProjectsTests()
        {
            Directory.CreateDirectory(folder);
            sample = DuctX.Sample(this);
            copies = new RecoveryFolder(folder, this);
            projects = List(copies);
            talk = new WindowTalk(Sent, later.Enqueue, this, 1100, 700, WindowSettings.Install, KeptParts.Install,
                _ => { }, _ => "{}", _ => { }, "DuctX", "1", NumberFormatInfo.InvariantInfo, Font);
        }

        private Projects List(RecoveryFolder recovery = null, IProduct product = null) =>
            new(new[] { product ?? new DuctX() }, new ProjectFiles(), sample, this, sample,
                () => new DateTimeOffset(2026, 1, 1, 9, 15, 0, TimeSpan.Zero), TimeSpan.Zero, recovery);

        public void Dispose()
        {
            talk.Dispose();
            projects.Dispose();
            copies.Dispose();
            sample.Dispose();
            Directory.Delete(folder, true);
        }

        public IDisposable After(TimeSpan delay, Action action) => new Idle();
        private sealed class Idle : IDisposable { public void Dispose() { } }
        public Task<T> Background<T>(Func<Task<T>> work) => work();
        void IModuleLog.Info(string message) { }
        void IModuleLog.Warning(string message) => errors.Add(message);
        void IModuleLog.Error(string message, Exception exception) => errors.Add(message);
        void IWindowHost.AskWhere(string name, string path, Action<string, bool> chosen)
        {
            Assert.False(receiving);
            asked.Add((name, path));
            if (dialogThrows)
            {
                dialogThrows = false;
                throw new InvalidOperationException();
            }
            chosen(choice, over);
        }
        void IWindowHost.AskWhatToOpen(Action<string> chosen) { Assert.False(receiving); chosen(choice); }
        void IWindowHost.Minimize()
        {
            Assert.False(receiving);
            minimized++;
        }
        void IWindowHost.ComeInSight() { Assert.False(receiving); sightings++; }

        private FrameProject Make(OpenProject project)
        {
            if (fail == project.Key) throw new InvalidOperationException();
            var pages = new DuctX().CreatePages(project, project.Work);
            return new FrameProject(project, pages, Array.Empty<string>(), () => "Wrong", () =>
            {
                ended.Add(project.Key);
                pages.Dispose();
                if (throwOnEnd == project.Key) throw new InvalidOperationException();
            });
        }

        private void Sent(string message)
        {
            if (message.StartsWith("{\"t\":\"go\"")) go = PageMessage.Read(message);
            if (message.StartsWith("{\"t\":\"table\"") && message.Contains("\"draft\":")) draft = message;
            if (message.StartsWith("{\"t\":\"frame\"")) frame = message;
            if (message.StartsWith("{\"t\":\"widths\"")) widths = message;
            if (!message.StartsWith("{\"t\":\"finish\"")) return;
            finishes++;
            later.Enqueue(() =>
            {
                typed?.Invoke();
                typed = null;
                Say(WebMessages.Message("finished").Add("turn", PageMessage.Read(message).Number("turn")));
            });
        }

        private void Say(JsonText message)
        {
            receiving = true;
            try { talk.Receive(PageMessage.Read(message.ToString())); }
            finally { receiving = false; }
        }

        private void Run() { while (later.TryDequeue(out var action)) action(); }
        private void Wait(Func<bool> done) => Assert.True(SpinWait.SpinUntil(() => { Run(); return done(); }, 10000), frame);
        private void Wait(string words) => Wait(() => frame.Contains(words));
        private void Follow() => talk.Follow(new WindowProjects(projects, Make, program), this);
        private void Ready() { Say(WebMessages.Message("ready").Add("protocol", 1)); Run(); }

        private void Press(string id, int index = 0)
        {
            var buttons = Regex.Matches(frame, "\"" + (id.Contains(".") ? "id" : "answer") + "\":\"" + Regex.Escape(id) + "\",\"press\":(\\d+)");
            Assert.True(buttons.Count > index, id);
            Say(WebMessages.Message("press").Add("button", int.Parse(buttons[index].Groups[1].Value)).Add("confirmed", false));
            Run();
        }

        private static void Insert(OpenProject project, string mark)
        {
            if (mark == "D-01")
                project.Edits.Submit(new EditBatch("Size").InsertRow("sizes", 0, new Dictionary<string, CellValue>
                {
                    ["Size"] = CellValue.FromText("A"), ["Width"] = CellValue.FromNumber(600), ["Height"] = CellValue.FromNumber(300)
                }));
            project.Edits.Submit(new EditBatch("Insert").InsertRow("ducts", 0,
                new Dictionary<string, CellValue> { ["Mark"] = CellValue.FromText(mark), ["Size"] = CellValue.FromText("A"), ["Length"] = CellValue.FromNumber(4200) }));
        }

        private OpenProject Start()
        {
            Follow();
            Ready();
            Assert.Contains("Start or open a project", frame);
            Press("projects.new");
            Assert.Contains("\"title\":\"Project 1\"", frame);
            Assert.Contains("\"page\":\"ducts\"", frame);
            var project = projects.All.Single();
            Insert(project, "D-01");
            Run();
            return project;
        }

        private void Draft(OpenProject project, string text = "5000", int row = 1, string column = "Length")
        {
            JsonText Cell(string name) => WebMessages.Message(name).Add("page", WindowFrame.PlaceOf(project.Key, "ducts"))
                .Add("table", "ducts").Add("row", row).Add("column", column).Add("text", text);
            Say(Cell("draft").Add("open", true));
            Run();
            typed = () => Say(Cell("typed").Add("edit", ++edit).Add("back", false));
        }

        private static double Length(OpenProject project) => project.Edits.Current.Tables["ducts"].Rows.First()["Length"].Number;
        private async Task<double> Saved()
        {
            using var other = List();
            return Length((await other.OpenAsync(FileName)).Project);
        }

        private void Save()
        {
            choice = FileName;
            Press("project.save");
            Wait("Saved 09:15");
            Assert.Contains("\"title\":\"Tower A\"", frame);
        }

        // The cursor stands in a row that was emptied: the window keeps the line, the project has no row for it.
        private OpenProject WithAnEmptiedRow()
        {
            var project = Start();
            project.Edits.Submit(new EditBatch("Insert").InsertRow("ducts", 1, new Dictionary<string, CellValue> { ["Length"] = CellValue.FromNumber(3000) }));
            Run();
            string page = WindowFrame.PlaceOf(project.Key, "ducts");
            JsonText To(string name) => WebMessages.Message(name).Add("page", page).Add("table", "ducts");
            Say(To("select").Add("row", 2).Add("column", "Length").Add("here", true));
            Say(To("clear").Add("edit", ++edit).Add("rows", "2").Add("columns", "6:Length"));
            Run();
            Assert.Equal("D-01", Assert.Single(project.Edits.Current.Tables["ducts"].Rows).Key);
            Assert.Equal(1, project.Edits.Current.Tables["ducts"].BodyRowCount);
            return project;
        }

        private async Task<string[]> SavedMarks()
        {
            using var other = List();
            return (await other.OpenAsync(FileName)).Project.Edits.Current.Tables["ducts"].Rows.Select(row => row.Key + "=" + row["Length"].Number).ToArray();
        }

        [Fact]
        public async Task A_save_beside_an_emptied_row_writes_no_row_for_it_and_the_next_value_goes_there()
        {
            var project = WithAnEmptiedRow();
            Save();
            Assert.False(project.HasUnsavedWork);
            Assert.Equal(new[] { "D-01=4200" }, await SavedMarks());
            Draft(project, "5000", 2);
            Press("project.save");
            Wait(() => !project.HasUnsavedWork);
            Assert.Equal(new[] { "D-01=4200", "=5000" }, await SavedMarks());
            Assert.Empty(errors);
        }

        [Fact]
        public void Calculate_beside_an_emptied_row_takes_the_other_rows()
        {
            var project = WithAnEmptiedRow();
            var button = Regex.Match(frame, "\"id\":\"calculate\"[^{}]*?\"press\":(\\d+)");
            Assert.True(button.Success, frame);
            Say(WebMessages.Message("press").Add("button", int.Parse(button.Groups[1].Value)).Add("confirmed", false));
            Run();
            Wait("Pressure loss calculated");
            Assert.Single(project.Edits.Current.Tables["ducts"].Rows);
            Assert.Empty(errors);
        }

        [Fact]
        public async Task A_close_beside_an_emptied_row_asks_once_and_saves_the_rest()
        {
            WithAnEmptiedRow();
            choice = FileName;
            Press("project.close");
            Wait("Save the changes to");
            Press("action");
            Wait(() => projects.All.Count == 0);
            Assert.Equal(new[] { "D-01=4200" }, await SavedMarks());
            Assert.Empty(errors);
        }

        [Fact]
        public void A_dialog_that_fails_is_a_cancelled_one()
        {
            Start();
            dialogThrows = true;
            Assert.Throws<InvalidOperationException>(() => Press("project.save"));
            Run();
            Save();
        }

        [Fact]
        public void A_save_of_another_project_that_fails_brings_it_to_the_front()
        {
            var first = Start();
            Save();
            Insert(first, "D-02");
            var second = projects.New(projects.Products.Single());
            Run();
            Assert.True(talk.Show(second.Key));
            Run();
            Assert.Contains("\"open\":{\"project\":\"" + second.Key, frame);
            using (File.Open(FileName, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                Press("project.save");
                Wait("project.not-saved");
            }
            Assert.Contains("\"open\":{\"project\":\"" + first.Key, frame);
            Assert.True(first.HasUnsavedWork);
        }

        [Fact]
        public void A_failed_save_at_the_close_is_seen_beside_an_expanded_pane()
        {
            var project = Start();
            Save();
            if (!frame.Contains("\"move\"")) Press(WindowButtons.SidePaneToggleId);
            Insert(project, "D-02");
            Press(WindowButtons.ExpandId);
            Assert.Contains("\"expanded\":true", widths);
            using (File.Open(FileName, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                bool? closed = null;
                Assert.True(talk.CloseAll(done => closed = done));
                Wait("Save the changes to");
                Press("action");
                Wait(() => closed.HasValue);
                Assert.False(closed);
            }
            Assert.Contains("project.not-saved", frame);
            Assert.DoesNotContain("\"expanded\":true", widths);
        }

        [Fact]
        public void Each_answer_has_its_own_word()
        {
            Start();
            Press("project.close");
            Wait("Save the changes to");
            string ask = frame.Substring(frame.IndexOf("\"ask\"", StringComparison.Ordinal));
            string Word(string answer) => Regex.Match(ask, "\\{[^{}]*\"answer\":\"" + answer + "\"[^{}]*\\}").Value;
            Assert.Contains("\"Cancel\"", Word("cancel"));
            Assert.Contains("\"Don't save\"", Word("second"));
            Assert.Contains("\"Save\"", Word("action"));
        }

        [Fact]
        public async Task A_file_there_goes_only_with_the_users_word()
        {
            using (var other = List())
            {
                var before = other.New(other.Products.Single());
                Insert(before, "D-01");
                await other.SaveAsAsync(before, FileName, false);
            }
            var project = Start();
            Draft(project);
            choice = FileName;
            Press("project.save");
            Wait("project.not-saved");
            Assert.Null(project.Path);
            Assert.Equal(4200, await Saved());
            over = true;
            Press("project.save");
            Wait("Saved 09:15");
            Assert.Equal(5000, await Saved());
        }

        [Fact]
        public void Cancel_keeps_what_Discard_asked_about()
        {
            using (var previous = new RecoveryFolder(folder, this))
            using (var before = List(previous))
            {
                Insert(before.New(before.Products.Single()), "D-01");
                Assert.True(before.KeepUnsavedAsync().Wait(10000));
            }
            Follow();
            Ready();
            Wait("has unsaved changes from 09:15.");
            Press("project.discard");
            Press("cancel");
            Assert.Single(projects.All.Single().Edits.Current.Tables["ducts"].Rows);
            Assert.NotNull(projects.All.Single().CameBackFrom);
        }

        [Fact]
        public void The_program_is_looked_in_when_the_window_comes_back_and_let_go_at_its_end()
        {
            program = new Program();
            Start();
            Save();
            program.Found.Clear();
            talk.ComeBack();
            Run();
            Assert.Contains(FileName, program.Found);
            Assert.NotEqual(0, program.Listeners);
            talk.Dispose();
            Assert.Equal(0, program.Listeners);
        }

        [Fact]
        public void The_window_is_minimized_on_a_turn_of_its_own()
        {
            using var frames = new WindowFrame(_ => { }, later.Enqueue, new WindowRegions(1100, true, KeptParts.Install, _ => { }));
            using var tables = new TablesView(frames, _ => { }, later.Enqueue, NumberFormatInfo.InvariantInfo);
            var view = new ProjectsView(new WindowProjects(projects, Make), this, talk, frames, tables, later.Enqueue, this);
            bool ran = false;
            view.Post(() => ran = true);
            Assert.False(ran);
            view.Minimize();
            Assert.Equal(0, minimized);
            Run();
            Assert.Equal(1, minimized);
            Assert.True(ran);
            view.Places.Dispose();
        }

        [Fact]
        public async Task Why_a_file_was_not_opened_comes_to_the_front_over_an_open_project()
        {
            string budget = Path.Combine(folder, "Budget.xlsx");
            using (var other = List(product: new PumpX()))
                await other.SaveAsAsync(other.New(other.Products.Single()), budget, false);
            Start();
            choice = budget;
            Press("projects.open");
            Wait("'Budget.xlsx' holds no DuctX tables");
            Assert.Contains("\"open\":{\"project\":\"\",\"page\":\"projects\"", frame);
        }

        [Fact]
        public void A_window_has_the_projects_that_were_open_before_it()
        {
            projects.New(projects.Products.Single());
            Follow();
            Ready();
            Assert.Contains("\"Ducts\"", frame);
        }

        [Fact]
        public void Nothing_closes_after_the_end()
        {
            Follow();
            Ready();
            talk.Dispose();
            Assert.False(talk.CloseAll(_ => Assert.Fail()));
        }

        [Fact]
        public async Task Save_both_saves_and_closes_both()
        {
            Start();
            Save();
            Insert(projects.All.Single(), "D-02");
            Insert(projects.New(projects.Products.Single()), "D-01");
            Run();
            choice = Path.Combine(folder, "Tower B.xlsx");
            bool? closed = null;
            Assert.True(talk.CloseAll(done => closed = done));
            Wait("Save both");
            Press("action");
            Wait(() => closed.HasValue);
            Assert.True(closed);
            Assert.Empty(projects.All);
            Assert.Equal(2, ended.Count);
            Assert.True(File.Exists(choice));
            using var other = List();
            Assert.Equal(2, (await other.OpenAsync(FileName)).Project.Edits.Current.Tables["ducts"].Rows.Count);
        }

        /// <summary>The product's button was pressed in the spreadsheet program (#2681).</summary>
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task A_press_in_the_program_shows_the_project_of_the_workbook_in_front(bool isPageReady)
        {
            using (var other = List())
            {
                var made = other.New(other.Products.Single());
                Insert(made, "D-01");
                Assert.Equal(FileProblem.None, (await other.SaveAsAsync(made, FileName, false)).Problem);
            }
            program = new Program { InFront = new Book { Path = FileName, TableNames = projects.Products.Single().Format.Tables.Select(t => t.DefaultName).ToList() } };

            // Before the window has its list there is nothing to show it in.
            talk.Pressed();
            Assert.Equal(0, program.Fronts);
            Follow();
            if (isPageReady) Ready();
            talk.Pressed();
            Run();
            if (!isPageReady) Ready();
            Wait("\"title\":\"Tower A\"");
            var project = projects.All.Single();
            Assert.Equal(FileName, project.Path);

            // Again, and in a workbook that is none of the product's: the window stays at what it shows.
            talk.Pressed();
            Run();
            program.InFront = null;
            talk.Pressed();
            Run();
            Assert.Same(project, projects.All.Single());
            Assert.Contains("\"title\":\"Tower A\"", frame);

            int asked = program.Fronts;
            talk.Dispose();
            talk.Pressed();
            Assert.Equal(asked, program.Fronts);
        }

        private sealed class Book : IOpenBook
        {
            public string Path { get; set; }
            public IReadOnlyCollection<string> TableNames { get; set; }
            public ITableStore Cells => null;
            public WriteResult ReadQuestions(out string questions) => throw new NotSupportedException();
            public WriteResult WriteQuestions(string questions) => throw new NotSupportedException();
            public string WriteResults(ProjectFileResults results) => throw new NotSupportedException();
            public WriteResult CanSave() => throw new NotSupportedException();
            public WriteResult Save() => throw new NotSupportedException();
            public void Show(string tableName) => throw new NotSupportedException();
        }

        private sealed class Program : ISpreadsheet
        {
            internal readonly List<string> Found = new();
            public string Name => "Excel";
            public string Glyph => "excel";
            public IOpenBook Find(string path) { Found.Add(path); return null; }
            public IReadOnlyList<IOpenBook> All(out bool isWhole) { isWhole = true; return Array.Empty<IOpenBook>(); }
            internal IOpenBook InFront;
            internal int Fronts;
            public IOpenBook Front() { Fronts++; return InFront; }
            public BookOpening Open(string path) => BookOpening.Refused("No.");
            public event Action<IOpenBook> Saved, Closed;
            internal int Listeners => (Saved?.GetInvocationList().Length ?? 0) + (Closed?.GetInvocationList().Length ?? 0);
        }

        [Fact]
        public async Task Save_finishes_the_cell_and_save_as_can_be_cancelled()
        {
            var project = Start();
            Press("project.save");
            Assert.Equal(("Project 1", (string)null), Assert.Single(asked));
            Assert.Contains("Not saved yet", frame);
            Assert.False(File.Exists(FileName));
            Draft(project);
            int before = finishes;
            Save();
            Assert.True(finishes > before);
            Assert.Equal(5000, await Saved());
            choice = null;
            Press("project.save-as");
            Assert.Equal(("Tower A", FileName), asked.Last());
            Assert.Equal(FileName, project.Path);
        }

        private void OpenPage(OpenProject project, string page)
        {
            Say(WebMessages.Message("open").Add("project", project.Key).Add("page", page).Add("tab", ""));
            Run();
            Assert.Contains("\"page\":\"" + page + "\"", frame);
        }

        private void AtCell(OpenProject project, string page, int row, string column)
        {
            Assert.NotNull(go);
            Assert.Equal(WindowFrame.PlaceOf(project.Key, page), go.Text("page"));
            Assert.Equal(page, go.Text("table"));
            Assert.Equal((row, column), (go.Number("row"), go.Text("column")));
            Assert.False(go.Flag("stay"));
            Assert.Contains("\"open\":{\"project\":\"" + project.Key + "\",\"page\":\"" + page + "\"", frame);
        }

        [Theory]
        [InlineData("here")]
        [InlineData("settings")]
        [InlineData("corrected")]
        [InlineData("behind")]
        [InlineData("closed")]
        public void Go_to_typing_follows_the_refused_mark_while_it_remains(string where)
        {
            var project = Start();
            Insert(project, "D-02");
            Run();
            Draft(project, "D-01", 2, "Mark");
            typed();
            typed = null;
            Run();
            if (where == "settings") OpenPage(project, "settings");
            Press("project.save");
            Wait("project.typing");
            if (where == "corrected")
            {
                Draft(project, "D-03", 2, "Mark");
                typed();
                typed = null;
                OpenPage(project, "settings");
            }
            var second = where == "behind" ? projects.New(projects.Products.Single()) : null;
            Run();
            var button = Regex.Match(frame, "\"id\":\"project.go-to-typing\",\"press\":(\\d+)");
            Assert.True(button.Success);
            int before = sightings;
            if (where == "closed") projects.Close(project);
            Say(WebMessages.Message("press").Add("button", int.Parse(button.Groups[1].Value)).Add("confirmed", false));
            if (second != null) Assert.True(talk.Show(second.Key));
            Run();
            if (where == "closed" || where == "corrected")
            {
                Assert.Null(go);
                Assert.Equal(before, sightings);
                Assert.Empty(errors);
                if (where == "corrected") Assert.Contains("\"page\":\"settings\"", frame);
                return;
            }
            AtCell(project, "ducts", 2, "Mark");
            if (second != null) Assert.True(sightings > before);
        }

        [Theory]
        [InlineData(1, true)]
        [InlineData(1, false)]
        [InlineData(-1, false)]
        public void Go_to_typing_restores_the_duct_of_a_hidden_fitting(int row, bool halfTyped)
        {
            var project = Start();
            Insert(project, "D-02");
            project.Edits.Submit(new EditBatch("Fitting").InsertRow("fittings", 0, new Dictionary<string, CellValue>
            {
                ["Duct"] = CellValue.FromText("D-01"), ["No."] = CellValue.FromNumber(1), ["Kind"] = CellValue.FromText("Bend")
            }));
            OpenPage(project, "fittings");
            Say(WebMessages.Message(halfTyped ? "draft" : "typed").Add("page", WindowFrame.PlaceOf(project.Key, "fittings"))
                .Add("table", "fittings").Add("row", row).Add("column", "Kind").Add("text", halfTyped ? "Tee" : "Elbow")
                .Add("open", true).Add("edit", ++edit).Add("back", false));
            Run();
            Say(WebMessages.Message("choose").Add("project", project.Key).Add("page", "fittings").Add("tab", "")
                .Add("what", "choice").Add("value", "D-02"));
            Run();
            Assert.Contains("\"chosen\":\"D-02\"", frame);
            if (row > 0) OpenPage(project, "ducts");
            Press("project.save");
            Wait("project.typing");
            draft = null;
            Press("project.go-to-typing");
            AtCell(project, "fittings", row, "Kind");
            Assert.Contains("\"chosen\":\"D-01\"", frame);
            if (halfTyped) Assert.Contains("Tee", draft);
        }

        [Fact]
        public void X_saves_and_closes_after_the_duct_of_a_refused_fitting_is_deleted()
        {
            var project = Start();
            Insert(project, "D-02");
            project.Edits.Submit(new EditBatch("Fitting").InsertRow("fittings", 0, new Dictionary<string, CellValue>
            {
                ["Duct"] = CellValue.FromText("D-01"), ["No."] = CellValue.FromNumber(1), ["Kind"] = CellValue.FromText("Bend")
            }));
            OpenPage(project, "fittings");
            Say(WebMessages.Message("typed").Add("page", WindowFrame.PlaceOf(project.Key, "fittings"))
                .Add("table", "fittings").Add("row", 1).Add("column", "Kind").Add("text", "Elbow")
                .Add("edit", ++edit).Add("back", false));
            Run();
            OpenPage(project, "ducts");
            Press("project.save");
            Wait("project.typing");
            var duct = project.Edits.Current.Tables["ducts"].Rows.Single(r => r.Key == "D-01");
            var deletion = new EditBatch("Delete").DeleteRow("ducts", new RowRef(duct.Key, duct.SheetRow));
            Assert.Equal(EditStatus.Written, project.Edits.Submit(deletion).Status);
            Assert.Equal("D-02", Assert.Single(project.Edits.Current.Tables["ducts"].Rows).Key);
            Run();
            choice = FileName;
            bool? closed = null;
            Assert.True(talk.CloseAll(done => closed = done));
            Wait(() => closed.HasValue || frame.Contains("Save the changes to"));
            Assert.Null(closed);
            Press("action");
            Wait(() => closed.HasValue);
            Assert.True(closed);
            Assert.True(File.Exists(FileName));
        }

        [Fact]
        public void Go_to_typing_reopens_the_new_row_line()
        {
            var project = Start();
            Draft(project, "5000", -1);
            typed = null;
            OpenPage(project, "settings");
            Press("project.save");
            Wait("project.typing");
            draft = null;
            Press("project.go-to-typing");
            AtCell(project, "ducts", -1, "Length");
            Assert.Contains("5000", draft);
        }

        [Fact]
        public void Go_to_typing_opens_the_cell_that_the_banner_names()
        {
            var project = Start();
            Draft(project, "5000", -1);
            typed = null;
            OpenPage(project, "fittings");
            Say(WebMessages.Message("draft").Add("page", WindowFrame.PlaceOf(project.Key, "fittings"))
                .Add("table", "fittings").Add("row", -1).Add("column", "Kind").Add("text", "Elb").Add("open", true));
            Run();
            OpenPage(project, "settings");
            Press("project.save");
            Wait("'5000' in Length is not finished");
            Assert.DoesNotContain("'Elb' in Kind", frame);
            Press("project.go-to-typing");
            AtCell(project, "ducts", -1, "Length");

            Say(WebMessages.Message("draft").Add("page", WindowFrame.PlaceOf(project.Key, "ducts"))
                .Add("table", "ducts").Add("row", -1).Add("column", "Length").Add("text", "").Add("open", false));
            Run();
            Press("project.save");
            Wait("'Elb' in Kind is not finished");
            Press("project.go-to-typing");
            AtCell(project, "fittings", -1, "Kind");
        }

        [Fact]
        public void A_refused_mark_blocks_save_and_close()
        {
            var project = Start();
            Insert(project, "D-02");
            Run();
            Draft(project, "D-01", 2, "Mark");
            choice = FileName;
            Press("project.save");
            Wait("project.typing");
            Assert.Matches("\"project.typing\",\"text\":\"[^\"]*D-01", frame);
            Assert.Empty(asked);
            bool? closed = null;
            Assert.True(talk.CloseAll(done => closed = done));
            Wait(() => closed.HasValue);
            Assert.False(closed);
            Assert.Single(projects.All);
            Assert.False(File.Exists(FileName));
        }

        [Theory]
        [InlineData("cancel")]
        [InlineData("second")]
        [InlineData("action")]
        public async Task Close_asks_even_for_a_change_still_in_the_cell(string answer)
        {
            var project = Start();
            Save();
            Assert.Contains("has no changes to save", frame);
            Draft(project);
            Assert.DoesNotContain("has no changes to save", frame);
            Press("project.close");
            Wait("Save the changes to Tower A?");
            Assert.Contains("If you don't save them, they are lost.", frame);
            Assert.Contains("Don't save", frame);
            Press(answer);
            if (answer == "cancel")
            {
                Assert.True(projects.All.Single().HasUnsavedWork);
                Assert.Empty(ended);
            }
            else
            {
                Wait("Start or open a project");
                talk.Dispose();
                Assert.Equal(project.Key, Assert.Single(ended));
            }
            Assert.Equal(answer == "action" ? 5000 : 4200, await Saved());
        }

        [Fact]
        public async Task Cancelling_the_second_name_leaves_both_open()
        {
            var first = Start();
            Save();
            var second = projects.New(projects.Products.Single());
            Insert(second, "D-01");
            Run();
            Draft(first);
            choice = null;
            bool? closed = null;
            Assert.True(talk.CloseAll(done => closed = done));
            Wait("Save the changes to 2 projects?");
            Assert.Contains("Save both", frame);
            Press("action");
            Wait(() => closed.HasValue);
            Assert.False(closed);
            Assert.Equal(2, projects.All.Count);
            Assert.Equal(2, asked.Count);
            Assert.Equal(second.Name, asked.Last().Item1);
            Assert.Contains("\"open\":{\"project\":\"" + second.Key, frame);
            Assert.Equal(5000, await Saved());
        }

        [Fact]
        public void Close_all_needs_a_list_and_a_ready_page()
        {
            void Never(bool _) => Assert.Fail();
            Assert.False(talk.CloseAll(Never));
            Follow();
            Assert.False(talk.CloseAll(Never));
            Ready();
            Press("projects.new");
            Save();
            talk.Gone();
            Assert.False(talk.CloseAll(Never));
            Assert.Single(projects.All);
            Ready();
            bool? closed = null;
            Assert.True(talk.CloseAll(done => closed = done));
            Wait(() => closed.HasValue);
            Assert.True(closed);
            Assert.Empty(projects.All);
            Assert.DoesNotContain("\"ask\"", frame);
        }

        [Fact]
        public async Task Saving_the_other_project_keeps_the_edit_in_its_own_table()
        {
            var first = Start();
            var second = projects.New(projects.Products.Single());
            Insert(second, "D-01");
            Run();
            Draft(first);
            choice = FileName;
            Press("project.save", 1);
            Wait(() => second.Path != null);
            Assert.Null(first.Path);
            Assert.Equal(4200, await Saved());
            Press("project.close");
            Wait("Save the changes to");
            Assert.Equal(5000, Length(first));
        }

        [Fact]
        public void Failed_pages_retry_on_show_and_each_end_runs_once_even_if_one_throws()
        {
            var first = projects.New(projects.Products.Single());
            fail = first.Key;
            Follow();
            Ready();
            var second = projects.New(projects.Products.Single());
            Assert.True(talk.Show(second.Key));
            Run();
            Assert.Contains(first.Name, Assert.Single(errors));
            fail = null;
            Assert.True(talk.Show(first.Key));
            Insert(first, "D-01");
            throwOnEnd = second.Key;
            talk.Dispose();
            talk.Dispose();
            Assert.Contains(first.Key, ended);
            Assert.Contains(second.Key, ended);
            Assert.Equal(2, ended.Count);
            Assert.Contains(second.Name, errors.Last());
            Assert.Equal(2, projects.All.Count);
            Assert.True(first.HasUnsavedWork);
            Assert.Equal(4200, Length(first));
        }

        [Fact]
        public async Task Opening_a_file_without_ducts_explains_why()
        {
            choice = Path.Combine(folder, "Budget.xlsx");
            using var other = List(product: new PumpX());
            await other.SaveAsAsync(other.New(other.Products.Single()), choice, false);
            Follow();
            Ready();
            Press("projects.open");
            Wait("'Budget.xlsx' holds no DuctX tables, so there is no project to open in it.");
            Assert.Contains("\"page\":\"projects\"", frame);
        }

        [Fact]
        public async Task Recovered_changes_wait_for_confirmation_before_discard()
        {
            using (var previous = new RecoveryFolder(folder, this))
            using (var before = List(previous))
            {
                var project = before.New(before.Products.Single());
                Insert(project, "D-01");
                await before.SaveAsAsync(project, FileName, false);
                Insert(project, "D-02");
                await before.KeepUnsavedAsync();
            }
            Follow();
            Ready();
            Wait("Tower A has unsaved changes from 09:15.");
            Assert.Contains("project.save", frame);
            Press("project.discard");
            Assert.DoesNotContain("\"answer\":\"second\"", frame);
            Assert.Equal(2, projects.All.Single().Edits.Current.Tables["ducts"].Rows.Count);
            Press("action");
            Wait(() => projects.All.Count == 1 && projects.All.Single().CameBackFrom == null && frame.Contains("\"page\":\"ducts\""));
            var back = projects.All.Single();
            Assert.Single(back.Edits.Current.Tables["ducts"].Rows);
            Assert.False(back.Edits.CanUndo);
            Assert.Contains("\"open\":{\"project\":\"" + back.Key, frame);
        }
    }
}
