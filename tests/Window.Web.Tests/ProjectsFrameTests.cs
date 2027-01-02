using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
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
using mbi.window.pages;
using mbi.window.web;
using Xunit;

namespace Window.Web.Tests
{
    public sealed class ProjectsFrameTests : IProjectWindow, IValidationScheduler, IDisposable
    {
        private readonly ConcurrentQueue<Action> later = new();
        private readonly WindowRegions regions = new(1200, true, KeptParts.Install, _ => { });
        private readonly string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        private readonly List<IProductPages> pages = new();
        private readonly SampleProject sample;
        private readonly Projects projects;
        private readonly WindowFrame frame;
        private ProjectPlaces places;
        private string message, problem;
        private string FileName => Path.Combine(folder, "Tower A.xlsx");

        public ProjectsFrameTests()
        {
            Directory.CreateDirectory(folder);
            sample = DuctX.Sample(this);
            projects = new Projects(new IProduct[] { new DuctX(), new PumpX() }, new ProjectFiles(), sample, this, sample,
                () => new DateTimeOffset(2026, 1, 1, 9, 15, 0, TimeSpan.Zero), TimeSpan.Zero);
            frame = new WindowFrame(m => message = m, later.Enqueue, regions);
        }

        public void Dispose()
        {
            frame.Dispose();
            places?.Dispose();
            foreach (var page in pages) page.Dispose();
            projects.Dispose();
            sample.Dispose();
            Directory.Delete(folder, true);
        }

        public IDisposable After(TimeSpan delay, Action action) => new Idle();
        private sealed class Idle : IDisposable { public void Dispose() { } }
        public Task<T> Background<T>(Func<Task<T>> work) => work();
        bool IProjectWindow.IsTyping(OpenProject project) => problem != null;
        private OpenProject visited;
        void IProjectWindow.GoToTyping(OpenProject project) => visited = project;
        void IProjectWindow.EndTyping(OpenProject project, Action<string> ended) => ended(problem);
        void IProjectWindow.AskWhere(OpenProject project, Action<string, bool> chosen) => chosen(FileName, false);
        void IProjectWindow.AskWhatToOpen(Action<string> chosen) => chosen(FileName);
        void IProjectWindow.Ask(ClosingQuestion question, Action<ClosingAnswer> answered) => throw new NotSupportedException();
        void IProjectWindow.Confirm(ConfirmRequest question, Action<bool> answered) => answered(true);
        string IProjectWindow.CurrentTableName(OpenProject project) => null;
        void IProjectWindow.Minimize() => throw new NotSupportedException();
        void IProjectWindow.Post(Action action) => later.Enqueue(action);
        void IProjectWindow.ShowProjects() => Assert.True(frame.Open("", "projects"));
        void IProjectWindow.Show(OpenProject project)
        {
            if (!frame.Show(project.Key))
            {
                var product = new DuctX().CreatePages(project, project.Work);
                pages.Add(product);
                frame.Add(new FrameProject(project, product, Array.Empty<string>()));
                // The fixture leaves new projects in the list. A file was opened to be shown.
                if (project.Path != null) Assert.True(frame.Show(project.Key));
            }
        }

        private void Start(ISpreadsheet program = null, ProjectWelcome welcome = null)
        {
            places = new ProjectPlaces(projects, this, program);
            frame.Follow(places, welcome);
            frame.Ready();
            Run();
        }

        [Fact]
        public void Optional_welcome_owns_no_project_and_does_not_replace_the_projects_list()
        {
            int runs = 0;
            var pick = new PageAction("begin.quick", "Quick start", null, new ButtonAction(() => { runs++; }));
            Start(welcome: new ProjectWelcome("Welcome to the sample", new PageChoice("begin", "New project", "plus",
                new[] { pick }, ButtonEmphasis.Primary)));
            Assert.Empty(projects.All);
            Assert.Contains("Welcome to the sample", message);
            Assert.Contains("\"page\":\"welcome\"", message);
            Assert.Contains("\"id\":\"projects.open\"", message);
            Press(Button("begin.quick"));
            Assert.Equal(1, runs);
            Press(Button(WindowButtons.ProjectsId));
            Assert.DoesNotContain("Welcome to the sample", message);
            Assert.Contains("Start or open a project", message);
            Press(Button(WindowButtons.NewId));
            Assert.Contains("Welcome to the sample", message);
            Assert.Empty(projects.All);
            Press(Button(NavigationButtons.BackId));
            Assert.Contains("Start or open a project", message);
        }

        private sealed class StartingForm : ProjectSetup
        {
            public override string Layout => "pricing";
            public override IReadOnlyDictionary<string, string> Values => new Dictionary<string, string> { ["market"] = Market };
            public override IReadOnlyDictionary<string, IReadOnlyList<string>> Choices =>
                new Dictionary<string, IReadOnlyList<string>> { ["market"] = new[] { "Local", "National" } };
            public string Market { get; private set; } = "";
            public int Accepted { get; private set; }
            public override void Change(string field, string value) { if (field == "market") Market = value; }
            public override bool Accept()
            {
                if (Market == "") return false;
                Accepted++;
                return true;
            }
        }

        [Fact]
        public void Setup_never_accepts_a_stale_cancelled_invalid_or_repeated_request()
        {
            ProjectWelcome welcome = null;
            var pick = new PageAction("begin.quick", "Quick start", null, new ButtonAction(() => welcome.Setup = new StartingForm()));
            welcome = new ProjectWelcome("Sample", new PageChoice("begin", "New project", "plus", new[] { pick }));
            Start(welcome: welcome);
            FrameAnswer Send(ProjectSetup form, string action)
            {
                var answer = frame.Receive(PageMessage.Read(WebMessages.Message("projectSetup").Add("session", form.Session)
                    .Add("action", action).Add("field", "market").Add("value", "Local").ToString()));
                Run();
                return answer;
            }
            Press(Button("begin.quick"));
            var old = Assert.IsType<StartingForm>(welcome.Setup);
            Assert.Contains(old.Session, message);
            Assert.Equal(FrameAnswer.Done, Send(old, "change"));
            Assert.Equal(FrameAnswer.Done, Send(old, "cancel"));
            Assert.Null(welcome.Setup);
            Assert.DoesNotContain(old.Session, message);
            Press(Button("begin.quick"));
            var current = Assert.IsType<StartingForm>(welcome.Setup);
            Assert.Equal(FrameAnswer.Dropped, Send(old, "continue"));
            Assert.Equal(FrameAnswer.Done, Send(current, "continue"));
            Assert.Same(current, welcome.Setup);
            Assert.Equal(FrameAnswer.Done, Send(current, "change"));
            Assert.Equal("Local", current.Market);
            Assert.Equal(FrameAnswer.Done, Send(current, "continue"));
            Assert.Null(welcome.Setup);
            Assert.Equal(FrameAnswer.Dropped, Send(current, "continue"));
            Assert.Equal(1, current.Accepted);
            Assert.Empty(projects.All);
        }

        private void Run()
        {
            while (later.TryDequeue(out var action)) action();
        }

        private void Wait(string words) =>
            Assert.True(SpinWait.SpinUntil(() => { Run(); return message.Contains(words); }, 10000), words);

        private string Number(string prefix) => Regex.Match(message, Regex.Escape(prefix) + @"(\d+)").Groups[1].Value;
        private string Button(string id) => Number($"\"id\":\"{id}\",\"press\":");
        private void Press(string number)
        {
            Assert.NotEmpty(number);
            Assert.Equal(FrameAnswer.Done, frame.Receive(PageMessage.Read(
                "{\"t\":\"press\",\"v\":1,\"button\":" + number + ",\"confirmed\":false}")));
            Run();
        }

        [Fact]
        public void Welcome_can_show_a_recent_project_and_return_without_creating_any_more()
        {
            var pick = new PageAction("start.one", "Blank", null, new ButtonAction(() =>
                places.StartNew(project => { })));
            Start(welcome: new ProjectWelcome("Welcome", new PageChoice("start", "New project", "plus", new[] { pick })));
            Press(Button("start.one"));
            var project = Assert.Single(projects.All);
            Press(Button("recent." + project.Key));
            Assert.Equal(project.Key, frame.ProjectKey);
            Press(Button(WindowButtons.NewId));
            Assert.Null(frame.ProjectKey);
            Assert.Contains("\"page\":\"welcome\"", message);
            Assert.Single(projects.All);
            Assert.Contains("Project 1", message);
        }

        [Fact]
        public void Welcome_failure_leaves_existing_work_in_place_and_reports_the_reason()
        {
            var pick = new PageAction("start.broken", "Copy", null, new ButtonAction(() =>
                places.StartNew(project => throw new InvalidOperationException("Check the input rows."))));
            Start(welcome: new ProjectWelcome("Welcome", new PageChoice("start", "New project", "plus", new[] { pick })));
            var original = projects.New(projects.Products[0]);
            Run();
            Press(Button("start.broken"));
            Assert.Same(original, Assert.Single(projects.All));
            Assert.Contains("Check the input rows.", message);
            Assert.Contains("\"page\":\"welcome\"", message);
        }

        [Fact]
        public void Start_then_two_projects_and_a_row_in_history()
        {
            Start();
            Assert.DoesNotContain("\"menu\":", message);
            Assert.DoesNotContain("\"openLines\":", message);
            Assert.Null(frame.ProjectKey);
            Assert.Null(frame.PageId);
            Assert.Contains("\"open\":{\"project\":\"\",\"page\":\"projects\",\"tab\":null}", message);
            Assert.Contains("\"title\":\"Projects\"", message);
            Assert.Contains("\"projects\":null", message);
            Assert.Contains(places.Start.Notice, message);
            Assert.Matches("Start or open a project.*Open….*New project", message);
            Assert.Contains("\"tabs\":[],\"status\":[]", message);
            Assert.Contains("\"sidePane\":null", message);
            var add = Button(WindowButtons.NewId);
            var list = Button(WindowButtons.ProjectsId);
            Press(Button("projects.new"));
            var show = Number("\"show\":");
            Press(add);
            Assert.Equal(add, Button(WindowButtons.NewId));
            Assert.Equal(show, Number("\"show\":"));
            Assert.Contains("\"headers\":[\"Project\",\"Product\",\"File\",\"State\"]", message);
            foreach (int i in new[] { 1, 2 })
                Assert.Contains($"[\"Project {i}\",\"DuctX\",\"\",\"Not saved yet\"]", message);
            Assert.Single(Regex.Matches(message, "\"current\":true").Cast<Match>());
            Press(show);
            Assert.Equal(projects.All[0].Key, frame.ProjectKey);
            Assert.Equal("ducts", frame.PageId);
            Assert.DoesNotContain("\"current\":", message);
            Press(Button(NavigationButtons.BackId));
            Assert.Null(frame.ProjectKey);
            Press(Button(NavigationButtons.ForwardId));
            Assert.Equal("ducts", frame.PageId);
            Assert.Equal(list, Button(WindowButtons.ProjectsId));
            var first = projects.All[0];
            frame.Remove(first.Key);
            projects.Close(first);
            Run();
            var last = projects.All.Single();
            Assert.Equal(last.Key, frame.ProjectKey);
            frame.Remove(last.Key);
            projects.Close(last);
            Run();
            Assert.Contains("\"page\":\"projects\"", message);
            Assert.Contains("Start or open a project", message);
        }

        [Fact]
        public void Products_can_each_have_their_own_projects_page()
        {
            Start();
            foreach (var product in projects.Products)
            {
                var project = projects.New(product);
                var productPages = new SameName();
                pages.Add(productPages);
                frame.Add(new FrameProject(project, productPages, Array.Empty<string>()));
                Run();
                Assert.Null(frame.ProjectKey);
            }
            foreach (var project in projects.All)
            {
                Assert.True(frame.Open(project.Key, "projects"));
                Run();
                Assert.Equal(project.Key, frame.ProjectKey);
                Assert.Equal("projects", frame.PageId);
                Assert.DoesNotContain("\"current\":true", message);
            }
            Press(Button(NavigationButtons.BackId));
            Assert.Equal(projects.All[0].Key, frame.ProjectKey);
            Press(Button(NavigationButtons.BackId));
            Assert.Null(frame.ProjectKey);
        }

        private sealed class SameName : IProductPages
        {
            public WindowContent Content { get; } = new(new[] { new PageGroup("group", "Group", PageGroupKind.Module,
                new[] { new PageElement("element", "Element", new[] { new WindowPage("projects", "Local") }) }) });
            public event Action ContentChanged { add { } remove { } }
            public event Action StatusChanged { add { } remove { } }
            public event Action<PagePlace> Going { add { } remove { } }
            public event Action<string> BodyChanged { add { } remove { } }
            public PageData Body(string id) => new StartBody("Local");
            public PagePlace PlaceOf(string tableId, RowSnapshot row) => null;
            public void Opened(string pageId) { }
            public void Typing(TypedRow row) { }
            public void Dispose() { }
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Menu_and_shortcut(bool excel)
        {
            Start(excel ? new Spreadsheet() : null);
            Press(Button(WindowButtons.NewId));
            Press(Number("\"show\":"));
            Assert.Equal(excel, message.Contains("Open in Excel"));
            if (excel) Assert.Matches("Open in Excel\",\"glyph\":\"excel\"[^}]*\"from\":1000.*\"label\":\"Save\"", message);
            Assert.Contains("\"label\":\"Save\",\"glyph\":\"save\"", message);
            Assert.Matches("\"label\":\"Save\"[^}]*\"from\":760.*Save as…[^}]*\"from\":0\\}\\]\\},\\{\"buttons\":\\[.*Close project[^}]*\"from\":0", message);
            Assert.Matches("\"keys\":\\[.*Open….*Ctrl\\+O", message);
            var save = Button("project.save");
            frame.Ready();
            Run();
            Assert.Equal(save, Button("project.save"));
        }

        // The shared pages know no program: its icon is its own to give.
        [Theory]
        [InlineData("table", "\"table\"")]
        [InlineData(null, "null")]
        public void A_program_gives_its_own_icon(string glyph, string written)
        {
            Start(new Spreadsheet { Glyph = glyph });
            Press(Button(WindowButtons.NewId));
            Assert.Contains("\"label\":\"Open in Excel\",\"glyph\":" + written, message);
        }

        [Fact]
        public void Saved_then_edited()
        {
            Start();
            Press(Button(WindowButtons.NewId));
            Press(Number("\"show\":"));
            Press(Button("project.save"));
            Wait("Saved 09:15");
            Assert.Contains("\"on\":false,\"why\":\"Tower A has no changes to save.\"", message);
            projects.All.Single().Edits.Submit(new EditBatch("Insert").InsertRow("ducts", 0,
                new Dictionary<string, CellValue> { ["Mark"] = CellValue.FromText("D-01") }));
            Wait("\"status\":[{\"id\":\"project.state\",\"text\":\"Unsaved changes\",\"tone\":\"warning\"");
            Press(Button(WindowButtons.ProjectsId));
            Assert.Contains("[\"Tower A\",\"DuctX\",\"" + FileName.Replace("\\", "\\\\") + "\",\"Unsaved changes\"]", message);
        }

        [Fact]
        public void Failed_open_can_be_dismissed()
        {
            File.WriteAllText(FileName, "Invalid");
            Start();
            Press(Button("projects.open"));
            Wait("Tower A.xlsx");
            Assert.Contains(places.Banners.Single().Text, message);
            Press(Number("\"close\":"));
            Assert.Empty(places.Banners);
            Assert.DoesNotContain("Tower A.xlsx", message);
        }

        [Fact]
        public void Project_warning_follows_the_project_and_leaves_the_page_warning_alone()
        {
            Start();
            Press(Button(WindowButtons.NewId));
            Press(Number("\"show\":"));
            problem = "Missing value";
            Press(Button("project.save"));
            Wait(problem);
            Press(Button("project.go-to-typing"));
            Assert.Same(projects.All.Single(), visited);
            var close = Number("\"close\":");
            pages.Single().Content.Page("settings").Show(new PageBanner("local", "Local"));
            frame.Open(frame.ProjectKey, "settings");
            Run();
            Assert.Matches("Missing value.*Local", message);
            Assert.Equal(close, Number("\"close\":"));
            Press(close);
            Assert.Empty(places.All.Single().Banners);
            Assert.Contains("Local", message);
        }

        [Theory]
        [InlineData(true, 1200)]
        [InlineData(false, 1200)]
        [InlineData(true, 300)]
        public void Returning_restores_only_a_pane_that_fits(bool open, int width)
        {
            Start();
            Press(Button(WindowButtons.NewId));
            Press(Number("\"show\":"));
            frame.ShowPane(true);
            Run();
            int previous = regions.SidePaneWidth;
            if (!open) frame.ShowPane(false);
            Assert.Equal(FrameAnswer.Done, frame.Receive(PageMessage.Read(
                "{\"t\":\"open\",\"v\":1,\"project\":\"\",\"page\":\"projects\",\"tab\":\"\"}")));
            Run();
            Assert.False(regions.SidePaneOpen);
            regions.Resize(width);
            Press(Number("\"show\":"));
            Assert.Equal(open && width == 1200 ? previous : 0, regions.SidePaneWidth);
            Assert.Equal(regions.SidePaneOpen, frame.TabId != null);
        }

        [Fact]
        public void The_tab_the_user_chose_comes_back_after_Projects()
        {
            Start();
            var project = projects.New(projects.Products[0]);
            var two = new TwoTabs();
            pages.Add(two);
            frame.Add(new FrameProject(project, two, Array.Empty<string>()));
            Run();
            frame.Open(project.Key, "one");
            frame.ShowTab("second");
            Run();
            Press(Button(WindowButtons.ProjectsId));
            Press(Button(NavigationButtons.BackId));
            Assert.True(regions.SidePaneOpen);
            Assert.Equal("second", frame.TabId);
        }

        [Fact]
        public void The_pane_comes_back_after_the_last_project_closes()
        {
            Start();
            Press(Button(WindowButtons.NewId));
            Press(Number("\"show\":"));
            frame.ShowPane(true);
            Run();
            var project = projects.All.Single();
            frame.Remove(project.Key);
            projects.Close(project);
            Run();
            Assert.False(regions.SidePaneOpen);
            Press(Button(WindowButtons.NewId));
            Press(Number("\"show\":"));
            Assert.True(regions.SidePaneOpen);
        }

        [Fact]
        public void The_windows_buttons_come_first_and_keys_only_on_a_page()
        {
            FrameButton Own(string id) => new(new ButtonSlot(ButtonScope.Fixed, id, "x", () => { }), id);
            FrameButton top = Own("own.top"), menu = Own("own.menu");
            using var own = new WindowFrame(m => message = m, later.Enqueue, regions,
                new FramePlaces(() => new[] { top }, key => new[] { new[] { menu } }));
            places = new ProjectPlaces(projects, this);
            own.Follow(places);
            Run();
            Assert.DoesNotContain("\"keys\":", message);
            Assert.Matches("b1a\\.new.*b1a\\.projects.*own\\.top", message);
            var project = projects.New(projects.Products[0]);
            var product = new DuctX().CreatePages(project, project.Work);
            pages.Add(product);
            own.Add(new FrameProject(project, product, Array.Empty<string>()));
            Run();
            Assert.DoesNotContain("\"keys\":", message);
            Assert.Matches("project\\.save.*project\\.close.*own\\.menu", message);
            Assert.True(own.Show(project.Key));
            Run();
            Assert.Contains("\"keys\":", message);
        }

        private sealed class TwoTabs : IProductPages
        {
            public WindowContent Content { get; } = new(new[] { new PageGroup("group", "Group", PageGroupKind.Module,
                new[] { new PageElement("element", "Element", new[] { new WindowPage("one", "One"), new WindowPage("two", "Two") }) }) },
                new[] { new SideTab("first", "First"), new SideTab("second", "Second") });
            public event Action ContentChanged { add { } remove { } }
            public event Action StatusChanged { add { } remove { } }
            public event Action<PagePlace> Going { add { } remove { } }
            public event Action<string> BodyChanged { add { } remove { } }
            public PageData Body(string id) => new StartBody("Local");
            public PagePlace PlaceOf(string tableId, RowSnapshot row) => null;
            public void Opened(string pageId) { }
            public void Typing(TypedRow row) { }
            public void Dispose() { }
        }

        private string Menu => Number("\"menu\":");
        private string Answer => Number("\"openLines\":{\"number\":");
        private string Tower => Regex.Match(message, "\"press\":(\\d+),\"label\":\"Tower A.xlsx\"").Groups[1].Value;

        [Fact]
        public void Only_asking_again_refreshes_the_workbooks()
        {
            var program = new Spreadsheet { Books = { new Book(FileName), new Book(Path.Combine(folder, "Tower B.xlsx")) } };
            Start(program);
            Assert.Empty(Answer);
            Press(Menu);
            Assert.Matches("\"openLines\":.*Project file….*Tower A.xlsx.*Tower B.xlsx.*Both workbooks open in Excel", message);
            var first = Answer;
            Assert.NotEmpty(first);
            var tower = Tower;
            program.Books.RemoveAt(1);
            Press(Button(WindowButtons.NewId));
            Assert.Equal(2, program.Looks);
            Assert.Equal((first, tower), (Answer, Tower));
            Assert.Contains("Tower B.xlsx", message);
            Press(Menu);
            Assert.NotEqual(first, Answer);
            Assert.NotEqual(tower, Tower);
            Assert.DoesNotContain("Tower B.xlsx", message);
            Assert.DoesNotContain("Both workbooks", message);
            program.Books[0] = new Book(FileName, "Other");
            Press(Menu);
            Assert.Matches("Project file….*projects.open.none.*\"on\":false,\"why\":\"No workbook that is open in Excel holds", message);
        }

        [Fact]
        public void A_line_opens_a_saved_project_and_expires_on_refresh()
        {
            var program = new Spreadsheet();
            Start(program);
            Press(Button(WindowButtons.NewId));
            Press(Number("\"show\":"));
            Press(Button("project.save"));
            Wait("Saved 09:15");
            var saved = projects.All.Single();
            frame.Remove(saved.Key);
            projects.Close(saved);
            Wait("Start or open a project");
            program.Books.Add(new Book(FileName));
            Press(Menu);
            var old = Tower;
            Press(old);
            Wait("\"page\":\"ducts\"");
            Assert.Empty(Menu);
            Assert.Equal(FileName, projects.All.Single().Path);
            Assert.Equal(projects.All.Single().Key, frame.ProjectKey);
            Press(Button(WindowButtons.ProjectsId));
            Press(Menu);
            Assert.Equal(FrameAnswer.Dropped, frame.Receive(PageMessage.Read(
                "{\"t\":\"press\",\"v\":1,\"button\":" + old + ",\"confirmed\":false}")));
        }

        [Fact]
        public void A_failed_look_reaches_the_guard_and_allows_another_press()
        {
            var program = new Spreadsheet { Fails = true };
            Assert.Throws<InvalidOperationException>(() => Start(program));
            Run();
            Assert.Throws<InvalidOperationException>(() => Press(Menu));
            Run();
            Assert.Empty(Answer);
            program.Fails = false;
            Press(Menu);
            Assert.NotEmpty(Answer);
            Assert.Equal(3, program.Looks);
        }

        private sealed class Book(string path, string table = "DuctX_Ducts") : IOpenBook
        {
            public string Path => path;
            public IReadOnlyCollection<string> TableNames => new[] { table };
            public ITableStore Cells => throw new NotSupportedException();
            public WriteResult ReadQuestions(out string questions) => throw new NotSupportedException();
            public WriteResult WriteQuestions(string questions) => throw new NotSupportedException();
            public string WriteResults(ProjectFileResults results) => throw new NotSupportedException();
            public WriteResult CanSave() => throw new NotSupportedException();
            public WriteResult Save() => throw new NotSupportedException();
            public void Show(string tableName) => throw new NotSupportedException();
        }

        private sealed class Spreadsheet : ISpreadsheet
        {
            public string Name => "Excel";
            public string Glyph { get; set; } = "excel";
            public IOpenBook Find(string path) => null;
            public IOpenBook Front() => null;
            public readonly List<IOpenBook> Books = new();
            public int Looks;
            public bool Fails;
            public IReadOnlyList<IOpenBook> All(out bool isWhole)
            {
                Looks++;
                if (Fails) throw new InvalidOperationException();
                isWhole = true;
                return Books;
            }
            public BookOpening Open(string path) => throw new NotSupportedException();
            public event Action<IOpenBook> Saved { add { } remove { } }
            public event Action<IOpenBook> Closed { add { } remove { } }
        }
    }
}
