using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using mbi.platform;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.platform.editing;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.samples;
using mbi.window.core;
using mbi.window.pages;
using mbi.window.web;
using Xunit;

namespace Window.Web.Tests
{
    public sealed class PaneViewTests : IProductPages, IValidationScheduler
    {
        private readonly SampleProject project;
        private readonly IProductPages ducts;
        private readonly WindowRegions regions = new(1600, true, KeptParts.Install, _ => { });
        private readonly WindowFrame frame;
        private readonly PaneView pane;
        private readonly Queue<Action> later = new();
        private readonly List<string> sent = new();
        private static readonly TrueTypeFont Font = new(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
        private DrawingBody drawing;

        public PaneViewTests()
        {
            project = DuctX.Sample(this);
            ducts = new DuctX().CreatePages(project, project.Open);
            frame = new WindowFrame(_ => { }, later.Enqueue, regions);
            pane = new PaneView(frame, regions, Font, sent.Add, () => 600);
        }

        public IDisposable After(TimeSpan delay, Action action) => new Idle();
        private sealed class Idle : IDisposable { public void Dispose() { } }
        public Task<T> Background<T>(Func<Task<T>> work) => work();
        public void Dispose() { pane.Dispose(); frame.Dispose(); ducts.Dispose(); project.Dispose(); }
        public WindowContent Content => ducts.Content;
        public event Action ContentChanged { add { } remove { } }
        public event Action StatusChanged { add { } remove { } }
        public event Action<PagePlace> Going { add { } remove { } }
        public event Action<string> BodyChanged;
        public PageData Body(string id) => id == "drawing" ? drawing : ducts.Body(id);
        void IProductPages.Typing(TypedRow row) { }

        private void Flush() { while (later.Count > 0) later.Dequeue()(); }
        private void Open(DrawingBody body = null)
        {
            drawing = body;
            frame.Add(new FrameProject(project, body == null ? ducts : this, Array.Empty<string>()));
            frame.ShowTab("drawing");
            Flush();
            Assert.Equal(2, sent.Count);
            Assert.StartsWith("{\"t\":\"pane\"", sent[0]);
            Assert.StartsWith("{\"t\":\"drawing\"", sent[1]);
        }

        private FrameAnswer Choose(string what, string value, string tab = "drawing", string key = null) =>
            pane.Receive(PageMessage.Read(new JsonText().Add("t", "choose").Add("v", 1).Add("project", key ?? project.Key)
                .Add("tab", tab).Add("what", what).Add("value", value).ToString()));

        private void Drag(string state, int width) => pane.Drag(PageMessage.Read(new JsonText().Add("t", "drag").Add("v", 1)
            .Add("edge", "pane").Add("state", state).Add("width", width).ToString()));

        [Fact]
        public void An_edit_replaces_only_the_drawing_and_ready_repeats_both()
        {
            Open();
            sent.Clear();
            var row = project.Edits.Current.Tables["ducts"].Rows.Single(r => r.Key == "D-01");
            var batch = new EditBatch("Length").Set("ducts", new RowRef(row.Key, row.SheetRow), "Length", CellValue.FromNumber(5600));
            Assert.Equal(EditStatus.Written, project.Edits.Submit(batch).Status);
            Flush();
            Assert.StartsWith("{\"t\":\"drawing\"", Assert.Single(sent));
            pane.Ready();
            Assert.Equal(3, sent.Count);
            Assert.Equal(sent[0], sent[2]);
        }

        [Fact]
        public void Only_the_final_width_changes_the_fit_and_sheets_keep_their_size()
        {
            Open();
            string first = sent[1];
            Assert.Contains("viewBox=\\\"0 0 79.375 ", first);
            sent.Clear();
            Drag("moving", 500);
            Assert.Empty(sent);
            Drag("done", 500);
            Assert.Contains("viewBox=\\\"0 0 123.825 ", Assert.Single(sent));
            Drag("restored", 0);
            Assert.Equal(first, sent[1]);
            regions.Change(s => s.ToggleExpand());
            Assert.Equal(3, sent.Count);
            regions.Change(s => s.ToggleExpand());
            Assert.Equal(first, sent[3]);
            Assert.Equal(FrameAnswer.Done, Choose("view", "sheet"));
            Flush();
            Assert.DoesNotContain("data-at", sent.Last());
            Assert.Contains("viewBox=\\\"0 0 297 210", sent.Last());
            sent.Clear();
            regions.Change(s => s.ToggleExpand());
            Assert.Empty(sent);
        }

        [Fact]
        public void Parts_fit_separately_and_picks_keep_the_whole_key()
        {
            var entity = new EntityRef("row", "t/a:b/c");
            var line = new Polyline(entity, new[] { new Point2(0, 0), new Point2(1, 8) }, false,
                new StrokeStyle("drawing.structure", LineKind.Solid, 1, SizeUnit.Device));
            var scene = new Scene(default, new[] { new Layer("a", "drawing.structure", new[] { line }, 0) }, 1, "v");
            var view = DrawingView.Of("v", "View", new[] { new DrawingPart("One", scene, 480, "{shown}/{all}"), new DrawingPart("Two", scene, 240) });
            var picks = new List<EntityRef>();
            Open(new DrawingBody(new[] { view }, "v", picked: e => { picks.Add(e); return PagePlace.Of("ducts"); }));
            Assert.Contains(" 118.533\\\"", sent[1]);
            Assert.Contains(" 55.033\\\"", sent[1]);
            Assert.Contains("\"height\":480,\"hidden\":\"{shown}/{all}\"", sent[1]);
            Assert.Contains("\"height\":240,\"hidden\":\"\"", sent[1]);
            FrameAnswer Pick(string key) => pane.Receive(PageMessage.Read(new JsonText().Add("t", "picked").Add("v", 1).Add("entity", key).ToString()));
            Assert.Equal(FrameAnswer.Done, Pick("row:t/a:b/c"));
            Assert.Equal(FrameAnswer.Dropped, Pick("row:missing"));
            Pick("");
            Assert.Equal(entity, Assert.Single(picks));
            sent.Clear();
            drawing = new DrawingBody(new[] { view }, "v", notes: new[] { new BodyNote("New") });
            BodyChanged("drawing");
            Flush();
            Assert.Contains("New", Assert.Single(sent));
        }

        [Fact]
        public void Only_the_current_body_hears_a_choice()
        {
            var heard = new List<string>();
            DrawingBody BodyFor(string name) => new(new[] { DrawingView.None("v", "View", "No data"), DrawingView.NotMade("w", "Other") },
                "v", heard.Add, new RowChoice("Type", new[] { new ChoiceRowItem("A") }, "A", _ => heard.Add(name)),
                new[] { new BodyNote(name, () => { heard.Add("note"); return PagePlace.Of("ducts"); }) });
            Open(BodyFor("old"));
            Assert.Contains("\"none\":\"No data\"", sent[0]);
            Assert.Equal("""{"t":"drawing","v":1,"parts":[]}""", sent[1]);
            drawing = BodyFor("new");
            BodyChanged("drawing");
            Assert.Equal(FrameAnswer.Done, Choose("choice", "A"));
            Assert.Contains("new", sent.Last());
            Assert.Equal(FrameAnswer.Done, Choose("view", "w"));
            Assert.Equal(FrameAnswer.Done, Choose("note", "new"));
            foreach (string what in new[] { "choice", "view", "note" })
                Assert.Equal(FrameAnswer.Dropped, Choose(what, "old"));
            Assert.Equal(FrameAnswer.NotMine, Choose("choice", "A", ""));
            Assert.Equal(FrameAnswer.Dropped, Choose("choice", "A", key: "other"));
            frame.ShowTab("issues");
            Assert.Equal(FrameAnswer.Dropped, Choose("choice", "A"));
            frame.ShowTab("drawing");
            Assert.Equal(FrameAnswer.Done, Choose("choice", "A"));
            frame.Dispose();
            Assert.Equal(FrameAnswer.Dropped, Choose("choice", "A"));
            Assert.Equal(new[] { "new", "w", "note", "new" }, heard);
        }
    }
}
