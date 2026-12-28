using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.platform.projects;
using mbi.platform.validation;
using mbi.project.file;
using mbi.stationx.core;
using mbi.stationx.ui;
using mbi.window.core;
using mbi.window.pages;
using mbi.window.web;
using Xunit;

namespace StationX.Pages.Tests
{
    public sealed partial class AlignmentPageTests : IDisposable, IValidationScheduler, IContentHasher, IModuleLog
    {
        private const string T1 = StationXLayout.ProjectTable, T2 = StationXLayout.AlignmentTable;
        private readonly StationProduct _product = new StationProduct();
        private readonly Projects _projects;
        private readonly OpenProject _project;
        private readonly IProductPages _pages;
        private readonly Queue<Action> _queue = new Queue<Action>();
        private readonly List<string> _errors = new List<string>();
        private readonly string _folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "sx-" + Guid.NewGuid().ToString("N"))).FullName;

        public AlignmentPageTests()
        {
            _projects = new Projects(new[] { _product }, new ProjectFiles(), this, this, this, () => DateTimeOffset.UtcNow, TimeSpan.Zero);
            _project = _projects.New(_product);
            _pages = _product.CreatePages(_project, _project.Work);
        }

        private StationProject Work => (StationProject)_project.Work;
        private TablesBody Alignment => Assert.IsType<TablesBody>(_pages.Body("alignment"));
        private RowSnapshot Setting(string name) => _project.Edits.Current.Tables[T1].Rows.Single(r => r.Key == name);
        private TableSession Session(TablePart part) => new TableSession(_project.Edits, part, new EditNumbers(),
            CultureInfo.InvariantCulture.NumberFormat, _project.Findings, _queue.Enqueue);

        private void Drain()
        {
            int turns = 0;
            while (_queue.Count > 0)
            {
                Assert.True(++turns < 500);
                _queue.Dequeue()();
            }
        }

        private void Start()
        {
            using (var settings = Session(Alignment.Tables[0]))
            {
                int edit = 0;
                void Type(string name, string value)
                {
                    var row = settings.Rows.Single(r => settings.SheetRowOf(r) == Setting(name).SheetRow);
                    settings.Type(++edit, row, "Value", value);
                    Drain();
                    Assert.Equal(CellKind.Number, Setting(name)["Value"].Kind);
                }
                Type("Alignment start station", "1000");
                Type("Alignment start E", "500000");
                Type("Alignment start N", "2500000");
                Type("Alignment start azimuth", "0");
                Assert.Equal(5, settings.Rows.Count);
                Assert.NotNull(settings.DeleteReason(settings.Rows[0]));
                settings.Type(++edit, settings.Rows[0], "Setting", "Other");
                Drain();
                Assert.DoesNotContain(_project.Edits.Current.Tables[T1].Rows, r => r.Key == "Other");
            }
        }

        private void Add(int number, string type, double length, double? radius = null)
        {
            var values = new Dictionary<string, CellValue> {
                ["No."] = CellValue.FromNumber(number), ["Type"] = CellValue.FromText(type),
                ["Length"] = CellValue.FromNumber(length) };
            if (radius.HasValue)
            {
                values["Turn"] = CellValue.FromText("Right");
                values["Start radius"] = CellValue.FromNumber(radius.Value);
            }
            var batch = new EditBatch("Add element").InsertRow(T2, _project.Edits.Current.Tables[T2].BodyRowCount, values);
            Assert.Equal(EditStatus.Written, _project.Edits.Submit(batch).Status);
            Drain();
        }

        [Fact]
        public async Task Alignment_round_trips_through_a_new_xlsx_with_no_other_product()
        {
            Assert.Null(_project.Path);
            Assert.Equal(1, Setting("Table layout version")["Value"].Number);
            Assert.Equal(.03, Setting("Matching tolerance")["Value"].Number);
            Assert.Null(Work.Read.Alignment);
            Start();
            Add(2, "Arc", 50, 300);
            Add(1, "Straight", 100);
            Add(3, "Clothoid", 60, 300);
            Assert.Equal(new[] { 1, 0, 2 }, Work.Read.ElementRows);
            Assert.Empty(Work.Read.Issues);
            var point = Work.Read.Alignment.At(1210).Value.Point;
            Assert.Equal(500018.024, point.E, 3);
            Assert.Equal(2500208.117, point.N, 3);
            Assert.IsType<DrawingBody>(_pages.Body("plan"));
            using (var session = Session(Alignment.Tables[1]))
            {
                Assert.Equal("1+100.000", session.CellsOf(session.Rows[0]).Single(c => c.Header == "Start station").Text);
                session.Type(1, session.Rows[1], "Length", "105");
                Drain();
                Assert.Equal(1215, Work.Read.Alignment.EndStation);
                Assert.Equal(EditStatus.Written, _project.Edits.Undo().Status);
                Assert.Equal(1210, Work.Read.Alignment.EndStation);
            }
            var path = Path.Combine(_folder, "A01.xlsx");
            Assert.Equal(FileProblem.None, (await _projects.SaveAsAsync(_project, path, false)).Problem);
            var before = File.ReadAllBytes(path);
            using (var again = new Projects(new[] { _product }, new ProjectFiles(), this, this, this, () => DateTimeOffset.UtcNow, TimeSpan.Zero))
            {
                var reopened = (await again.OpenAsync(path)).Project;
                Assert.Same(_product, reopened.Product);
                var read = ((StationProject)reopened.Work).Read;
                Assert.Empty(read.Issues);
                Assert.Equal(1210, read.Alignment.EndStation);
                Assert.Equal(point.E, read.Alignment.At(1210).Value.Point.E, 7);
                var fresh = again.New(_product);
                Assert.Null(fresh.Path);
                Assert.Empty(fresh.Edits.Current.Tables[T2].Rows);
                Assert.NotEqual(FileProblem.None, (await again.SaveAsAsync(fresh, path, false)).Problem);
            }
            Assert.Equal(before, File.ReadAllBytes(path));
        }

        [Fact]
        public void Typed_settings_keep_names_as_text_and_numeric_start_values_use_the_editors_separators()
        {
            var details = Assert.Single(Assert.IsType<TablesBody>(_pages.Body("project")).Tables);
            using (var session = Session(details))
            {
                Assert.Equal(3, session.Rows.Count);
                var id = session.Rows.Single(r => session.SheetRowOf(r) == Setting("Alignment name").SheetRow);
                session.Type(1, id, "Value", "001");
                Drain();
                Assert.Equal("001", Work.Read.AlignmentName);
            }
            var german = CultureInfo.GetCultureInfo("de-DE").NumberFormat;
            using (var session = new TableSession(_project.Edits, Alignment.Tables[0], new EditNumbers(), german, _project.Findings, _queue.Enqueue))
            {
                var id = session.Rows.Single(r => session.SheetRowOf(r) == Setting("Alignment start E").SheetRow);
                session.Type(1, id, "Value", "123,75");
                Drain();
                Assert.Equal(123.75, Setting("Alignment start E")["Value"].Number);
            }
        }

        [Fact]
        public void Type_a_row_into_the_web_table_and_follow_it_to_the_plan_and_back()
        {
            Start();
            using (var session = Session(Alignment.Tables[1]))
            {
                session.Type(1, -1, "No.", "1");
                Drain();
                var first = Assert.Single(session.Rows);
                session.Type(2, first, "Type", "Straight");
                session.Type(3, first, "Length", "100");
                Drain();
                Assert.Equal(1100, Work.Read.Alignment.EndStation);
                var row = Assert.Single(_project.Edits.Current.Tables[T2].Rows);
                var page = _pages.Content.Page("alignment");
                page.Selection.Select(new PageSelection(T2, row.Key, row.SheetRow, "Length"), SelectionSource.Page);
                var plan = Assert.IsType<DrawingBody>(_pages.Body("plan"));
                var mark = Assert.Single(plan.Marked);
                Assert.Equal(TableEntities.Row(T2, row.Key), mark);
                Assert.Equal(mark, plan.Picked(mark).Entity);
                var note = Assert.Single(plan.Notes, n => n.GoTo != null);
                Assert.Equal("No. 1 · Straight · Sta 1+000.000 – 1+100.000", note.Text);
                Assert.Equal(mark, note.GoTo().Entity);
                session.Type(4, first, "Length", "0");
                Drain();
                Assert.Null(Work.Read.Alignment);
                Assert.Empty(Assert.IsType<DrawingBody>(_pages.Body("plan")).Shown.Parts);
                Assert.Empty(session.CellsOf(first).Single(c => c.Header == "End station").Text);
            }
        }

        [Fact]
        public void An_unrecognized_version_blocks_both_editors_and_drops_the_drawing()
        {
            Start();
            Add(1, "Straight", 10);
            var version = Setting("Table layout version");
            var change = new EditBatch("Simulate a newer workbook").Set(T1, new RowRef(version.Key, version.SheetRow), "Value", CellValue.FromNumber(2));
            Assert.Equal(EditStatus.Written, _project.Edits.Submit(change).Status);
            Assert.IsType<StartBody>(_pages.Body("alignment"));
            Assert.IsType<StartBody>(_pages.Body("project"));
            Assert.Empty(Assert.IsType<DrawingBody>(_pages.Body("plan")).Shown.Parts);
            Assert.Equal(EditStatus.Written, _project.Edits.Undo().Status);
            Assert.Equal(2, Alignment.Tables.Count);
        }

        [Fact]
        public async Task Mistyped_element_has_one_core_finding_and_an_undoable_fix()
        {
            Start();
            Add(1, "Straigt", 100);
            var findings = await Work.ValidateAsync(_project.Edits.Current, CancellationToken.None);
            var finding = Assert.Single(findings.Findings);
            _project.Check();
            Assert.Equal("C-06", Assert.Single(_project.Findings.Current.Findings).RuleId);
            Assert.Equal("C-06", finding.RuleId);
            Assert.Contains(TableEntities.Cell(T2, "1", "Type"), finding.Subjects);
            var fix = finding.Fixes.Single(f => f.Kind == FixKind.Edit);
            Assert.Equal(EditStatus.Written, _project.Edits.Submit(fix.Build(_project.Edits.Current)).Status);
            Assert.Empty(Work.Read.Issues);
            Assert.NotNull(Work.Read.Alignment);
            Assert.Equal(EditStatus.Written, _project.Edits.Undo().Status);
            Assert.Null(Work.Read.Alignment);
        }

        [Fact]
        public void The_shared_web_protocol_sends_both_tables_and_the_plan_for_a_real_project()
        {
            Start();
            Add(1, "Straight", 100);
            var sent = new List<string>();
            byte[] font = File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf"));
            using (var talk = new WindowTalk(sent.Add, _queue.Enqueue, this, 1280, 800, WindowSettings.Install.WithSidePaneAtStart(true),
                KeptParts.Install, _ => { }, _ => @"{""t"":""theme"",""v"":1,""id"":""Clay System""}", _ => { },
                "StationX", "1.0", CultureInfo.InvariantCulture.NumberFormat, font))
            {
                talk.Add(new FrameProject(_project, _pages, Array.Empty<string>()));
                talk.Receive(PageMessage.Read(@"{""t"":""ready"",""v"":1,""protocol"":1}"));
                Drain();
                Assert.Contains(sent, s => s.Contains("Alignment start E"));
                Assert.Contains(sent, s => s.Contains("Straight") && s.Contains("Start station"));
                Assert.Contains(sent, s => s.Contains("<svg"));
                Assert.DoesNotContain(sent, s => s.Contains("RebarX"));
            }
        }

        public void Dispose()
        {
            _pages.Dispose();
            _projects.Dispose();
            foreach (var file in Directory.GetFiles(_folder)) File.Delete(file);
            Directory.Delete(_folder);
            Assert.Empty(_errors);
        }

        private sealed class Idle : IDisposable { public void Dispose() { } }
        public IDisposable After(TimeSpan delay, Action action) => new Idle();
        public Task<T> Background<T>(Func<Task<T>> work) => work();
        public string Sha256Hex(string text)
        {
            using (var sha = SHA256.Create())
                return string.Concat(sha.ComputeHash(Encoding.UTF8.GetBytes(text)).Select(b => b.ToString("x2")));
        }
        void IModuleLog.Info(string message) { }
        void IModuleLog.Warning(string message) { }
        void IModuleLog.Error(string message, Exception exception) => _errors.Add(message + " " + exception);
    }
}
