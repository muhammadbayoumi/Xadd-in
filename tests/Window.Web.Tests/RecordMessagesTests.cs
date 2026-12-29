using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Linq;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.platform.projects;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.samples;
using mbi.window.core;
using mbi.window.pages;
using mbi.window.web;
using Platform.Tests.Editing;
using Xunit;

namespace Window.Web.Tests
{
    public sealed class RecordMessagesTests : IValidationScheduler, IDisposable
    {
        private readonly Queue<Action> later = new();
        private readonly List<string> sent = new();
        private readonly List<IDisposable> ends = new();
        private readonly WindowFrame frame;
        private readonly TablesView view;
        private Action<string> heard;
        private string lastFrame;
        private const string Html = "<img src=x onerror=...>";
        private static readonly string[] Shapes = { "path M3 6h18", "polyline 1 2 3 4", "line 1 2 3 4", "circle 1 2 3", "rect 1 2 3 4", "rect 1 2 3 4 5" };

        public RecordMessagesTests()
        {
            frame = new WindowFrame(text =>
            {
                if (text.StartsWith("{\"t\":\"frame\"")) lastFrame = text;
                else sent.Add(text);
            }, later.Enqueue, new WindowRegions(1100, true, KeptParts.Install, _ => { }));
            view = new TablesView(frame, text => { sent.Add(text); heard?.Invoke(text); }, later.Enqueue, NumberFormatInfo.InvariantInfo);
        }

        public IDisposable After(TimeSpan delay, Action action) => new Idle();
        private sealed class Idle : IDisposable { public void Dispose() { } }
        public Task<T> Background<T>(Func<Task<T>> work) => work();
        public void Dispose()
        {
            view.Dispose();
            frame.Dispose();
            foreach (var end in ends) end.Dispose();
        }

        private static RecordBody Body(bool includeName = false)
        {
            var settings = new List<RecordSetting> {
                new RecordSetting(RecordRow.Fixed("Fixed", "X", null, null)),
                new RecordSetting(RecordRow.Column("Air density", null), v => new RecordBlank(CellValue.Empty, v("Project name").Text))
            };
            if (includeName) settings.Add(new RecordSetting(RecordRow.Column("Project name", null)));
            var rows = new RecordTopic("a", "G", Html, Shapes, settings);
            var choices = new RecordChoices("Project name", new RecordChoiceWords("N", "V", "U", "One", "All", "Note"),
                new[] { new RecordChoice("i", "g", "T", "W", new[] { "A", "B" }, 0, "Hint"),
                    RecordChoice.Always("f", "g", "F", "Words", "Yes") },
                (v, _) => v.Text == Html ? 1 : 0, (_, _, _) => "", v => v.Text);
            return new RecordBody(new TablePart(DuctX.Settings), new[] { rows, new RecordTopic("b", "G", "Pick", Shapes, choices) }, "b");
        }

        private sealed class BusyProject(SampleProject sample, EditService edits) : IProject, IFindingsView
        {
            public string Key => sample.Key;
            public string Name => sample.Name;
            public EditService Edits => edits;
            public IContentHasher Hasher => sample;
            public string ReadOnlyReason => null;
            public ProjectFileResults Results => null;
            public ReadResult ReadResults(TableSchema schema) => sample.ReadResults(schema);
            public ResultSheetsWrite WriteResults(ResultSheetSet results, string inputFingerprint) => throw new NotSupportedException();
            public IFindingsView Findings => this;
            public FindingSet Current { get; private set; } = FindingSet.Empty;
            public event EventHandler<FindingsChanged> Changed;
            public void Check() { }
            public void Tell(params Finding[] findings)
            {
                Current = new FindingSet(findings, 0, null);
                Changed?.Invoke(this, null);
            }
        }

        [Fact]
        public void Waiting_values_and_findings_follow_the_session()
        {
            using var sample = DuctX.Sample(this);
            var store = new InMemoryTableStore(sample);
            store.Add("settings", "DuctX_Settings", 1, new[] { "Project name", "Air density" },
                new[] { new[] { CellValue.FromText("Test"), CellValue.Empty } });
            var edits = new EditService(new[] { DuctX.Settings }, new GateStore(store), sample);
            edits.Reload();
            var project = new BusyProject(sample, edits);
            var pages = new DuctX().CreatePages(sample, sample.Open);
            ends.Add(pages);
            frame.Add(new FrameProject(project, new WindowTalkTests.WithBody(pages, _ => Body(true)), Shapes));
            frame.Open(project.Key, "settings");
            Run();
            store.FailNext(WriteOutcome.Busy);
            view.SessionOf("settings").Type(1, 1, "Project name", Html);
            Assert.Single(edits.Pending);
            Assert.Contains("\"blank\":\"" + Html + "\"", Record(Run()));
            edits.RetryPending();
            Assert.Contains("\"undo\":true", Record(Run()));
            Finding Mark(string header, Severity severity) => new("test", severity, "Check", null, null,
                new[] { TableEntities.Cell("settings", "", header) }, null, null);
            project.Tell(Mark("Air density", Severity.Warning), Mark("Project name", Severity.Error));
            var marked = Record(Run());
            Assert.Contains("\"fault\":\"error\",\"rows\"", marked);
            Assert.Contains("\"fault\":\"error\",\"choices\"", marked);
            project.Tell(Mark("Air density", Severity.Warning));
            Assert.Contains("\"fault\":\"warning\",\"rows\"", Record(Run()));
            project.Tell();
            Assert.DoesNotContain("\"fault\"", Record(Run()));
        }

        [Fact]
        public void Another_pages_change_updates_the_open_records_history()
        {
            var project = Open().Project;
            Run();
            using var other = new TableSession(project.Edits, new TablePart(DuctX.Ducts), new EditNumbers(), NumberFormatInfo.InvariantInfo);
            other.Type(1, 1, "Length", "1234");
            Assert.Contains("\"undo\":true,\"redo\":false", Record(Run()));
            project.Edits.Undo();
            Assert.Contains("\"undo\":false,\"redo\":true", Record(Run()));
            project.Edits.Redo();
            Assert.Contains("\"undo\":true,\"redo\":false", Record(Run()));
        }

        private FrameProject Open()
        {
            var project = DuctX.Sample(this);
            var pages = new DuctX().CreatePages(project, project.Open);
            var owner = new FrameProject(project, new WindowTalkTests.WithBody(pages, id => id == "settings" ? Body() : pages.Body(id)), Shapes);
            ends.Add(owner.Pages);
            ends.Add(project);
            frame.Add(owner);
            Assert.True(frame.Open(project.Key, "settings"));
            return owner;
        }

        private string[] Run()
        {
            while (later.Count > 0) later.Dequeue()();
            var all = sent.ToArray();
            sent.Clear();
            return all;
        }

        private static string Record(string[] messages) => Assert.Single(messages, m => m.StartsWith("{\"t\":\"record\""));

        private FrameAnswer Topic(string page, string id, string table = "settings") =>
            view.Receive(PageMessage.Read(WebMessages.Message("topic").Add("page", page).Add("table", table).Add("topic", id).ToString()));

        private string[] Move(string direction)
        {
            using var reader = JsonReaderWriterFactory.CreateJsonReader(Encoding.UTF8.GetBytes(lastFrame), XmlDictionaryReaderQuotas.Max);
            int button = (int)XElement.Load(reader).Element(direction).Element("press");
            Assert.Equal(FrameAnswer.Done, frame.Receive(PageMessage.Read(WebMessages.Message("press")
                .Add("button", button).Add("confirmed", false).ToString())));
            return Run();
        }

        [Fact]
        public void Only_history_tells_the_page_to_change_topic()
        {
            string page = WindowFrame.PlaceOf(Open().Project.Key, "settings");
            Run();
            Assert.Equal(FrameAnswer.Dropped, Topic(page, "unknown"));
            Assert.Equal(FrameAnswer.Dropped, Topic("other", "a"));
            Assert.Equal(FrameAnswer.Dropped, Topic(page, "a", "other"));
            Assert.Equal(FrameAnswer.Done, Topic(page, "a"));
            Assert.Empty(Run());
            string Message(string id) => WebMessages.Message("topic").Add("page", page).Add("topic", id).ToString();
            Assert.Equal(Message("b"), Assert.Single(Move("back")));
            Assert.Equal(Message("a"), Assert.Single(Move("forward")));
            view.SessionOf("settings").Type(1, 1, "Air density", "2");
            Assert.Contains("\"opening\":\"a\"", Record(Run()));
        }

        [Fact]
        public void Returning_by_history_or_the_list_remembers_each_projects_topic()
        {
            string key = Open().Project.Key;
            Run();
            Assert.Equal(FrameAnswer.Done, Topic(WindowFrame.PlaceOf(key, "settings"), "a"));
            Run();
            frame.Open(key, "ducts");
            Run();
            var back = Move("back");
            Assert.Contains("\"opening\":\"a\"", Record(back));
            Assert.DoesNotContain(back, m => m.StartsWith("{\"t\":\"topic\""));
            Open();
            Assert.Contains("\"opening\":\"b\"", Record(Run()));
            frame.Open(key, "settings");
            Assert.Contains("\"opening\":\"a\"", Record(Run()));
        }

        [Fact]
        public void Topics_precede_the_table_and_use_the_product_shapes_and_the_shown_values()
        {
            var owner = Open();
            string key = owner.Project.Key;
            var first = Run();
            Assert.Equal(2, first.Length);
            Assert.StartsWith("{\"t\":\"table\"", first[1]);
            string icon = "[" + string.Join(",", owner.Mark) + "]";
            string page = WindowFrame.PlaceOf(key, "settings");
            string rows = $$$"""
                {"id":"a","group":"G","title":"{{{Html}}}","icon":{{{icon}}},"own":0,"rows":[
                {"id":"Fixed","name":"Fixed","control":"words","value":"X","blank":"—","own":false},
                {"id":"Air density","name":"Air density","column":"Air density","unit":"kg/m³","control":"text","blank":"Level 3 ducts","own":false}]}
                """;
            string choices = $$$"""
                {"id":"b","group":"G","title":"Pick","icon":{{{icon}}},"own":0,"choices":{
                "name":"N","value":"V","usual":"U","one":"One","all":"All","note":"Note","line":"Level 3 ducts","items":[
                {"id":"i","group":"g","title":"T","words":"W","note":"Hint","options":["A","B"],"chosen":0,"usual":0},
                {"id":"f","group":"g","title":"F","words":"Words","options":[],"chosen":-1,"usual":-1,"always":"Yes"}]}}
                """;
            string expected = $$"""
                {"t":"record","v":1,"page":"{{page}}","id":"settings","of":{"project":"{{key}}","page":"settings"},
                "opening":"b","undo":false,"redo":false,"topics":[{{rows}},{{choices}}]}
                """;
            Assert.Equal(expected.Replace("\r", "").Replace("\n", ""), first[0]);
            view.SessionOf("settings").Type(1, 1, "Project name", Html);
            var changed = Record(Run());
            Assert.Contains("\"blank\":\"" + Html + "\"", changed);
            Assert.Contains("\"own\":1,\"choices\"", changed);
            Assert.Contains("\"chosen\":1", changed);
        }

        [Fact]
        public void Only_changed_topics_follow_answers_and_undo()
        {
            var project = Open().Project;
            Run();
            var session = view.SessionOf("settings");
            session.Type(1, 1, "Air density", "2");
            var changed = Run();
            Assert.StartsWith("{\"t\":\"answer\"", changed[0]);
            Assert.Equal(Record(changed), changed[1]);
            Assert.Contains("\"own\":1,\"rows\"", changed[1]);
            Assert.Contains("\"own\":true", changed[1]);
            Assert.Contains("\"undo\":true,\"redo\":false", changed[1]);
            session.Type(2, 1, "Air density", "2");
            Assert.StartsWith("{\"t\":\"answer\"", Assert.Single(Run()));
            view.Receive(PageMessage.Read(WebMessages.Message("undo").Add("page", WindowFrame.PlaceOf(project.Key, "settings")).Add("edit", 3).ToString()));
            Assert.Contains("\"undo\":false,\"redo\":true", Record(Run()));
        }

        [Fact]
        public void Closing_on_the_record_stops_its_table()
        {
            var project = Open().Project;
            heard = text =>
            {
                if (!text.StartsWith("{\"t\":\"record\"")) return;
                view.Remove(project.Key);
                frame.Remove(project.Key);
            };
            var messages = Run();
            Record(messages);
            Assert.DoesNotContain(messages, m => m.StartsWith("{\"t\":\"table\""));
            Assert.Equal(0, view.Sessions);
        }

        [Fact]
        public void Returning_reloading_and_closing_send_the_right_record_again()
        {
            var first = Open().Project;
            string original = Record(Run());
            frame.Open(first.Key, "ducts");
            Run();
            frame.Open(first.Key, "settings");
            Assert.Equal(original, Record(Run()));
            view.Ready();
            frame.Ready();
            Assert.Equal(original, Record(Run()));
            var second = Open().Project;
            var next = Record(Run());
            Assert.Contains(second.Key, next);
            Assert.DoesNotContain(first.Key, next);
            view.Remove(second.Key);
            frame.Remove(second.Key);
            Assert.DoesNotContain(second.Key, string.Join("", Run()));
        }
    }
}
