using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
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
    public sealed class FactsViewTests : IProductPages, IValidationScheduler
    {
        private readonly SampleProject project;
        private readonly IProductPages pages;
        private readonly Queue<Action> later = new();
        private readonly List<string> sent = new();
        private readonly WindowFrame frame;
        private readonly FactsView view;
        private readonly mbi.platform.drawing.pdf.TrueTypeFont font;
        private PageData body, list;

        public FactsViewTests()
        {
            project = DuctX.Sample(this);
            pages = new DuctX().CreatePages(project, project.Open);
            frame = new WindowFrame(_ => { }, later.Enqueue, new WindowRegions(1600, true, KeptParts.Install, _ => { }));
            font = new mbi.platform.drawing.pdf.TrueTypeFont(
                File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
            view = new FactsView(frame, sent.Add, font);
            frame.Add(new FrameProject(project, this, Array.Empty<string>()));
        }

        public WindowContent Content => pages.Content;
        public event Action ContentChanged { add { } remove { } }
        public event Action StatusChanged { add { } remove { } }
        public event Action<PagePlace> Going { add { } remove { } }
        public event Action<string> BodyChanged;
        public PageData Body(string id) => id == DuctX.DuctsPage && tables != null ? tables : id == "drawing" ? body : id == "issues" && list != null ? list : pages.Body(id);
        private TablesBody tables;

        [Fact]
        public void Table_sketch_follows_the_open_tab_and_refreshes_on_its_own()
        {
            var guide = DuctX.SizeGuide();
            string caption = "Size";
            tables = new TablesBody(null, new[] { new TablePart(DuctX.Ducts) },
                () => new TableSketch("drawing", caption, guide.Says, guide.Scene, 480, 128, guide.Print));
            using var viewOfTables = new TablesView(frame, sent.Add, later.Enqueue, System.Globalization.NumberFormatInfo.InvariantInfo,
                font: font);
            frame.Open(project.Key, DuctX.DuctsPage);
            frame.ShowPane(false);
            var first = Read();
            Assert.True(Array.Exists(first, m => m.Contains("\"sketch\"") && m.Contains("Size")), "Closed pane left no sketch");
            caption = "Changed width";
            BodyChanged?.Invoke(DuctX.DuctsPage);
            var update = Assert.Single(Read());
            Assert.Contains("Changed width", update);
            Assert.DoesNotContain("style=", update);
            frame.ShowTab("drawing");
            Assert.Contains("\"sketch\":null", Assert.Single(Read()));
            frame.ShowTab("issues");
            Assert.Contains("Changed width", Assert.Single(Read()));
            void Pin(string tab, string action) => frame.Receive(PageMessage.Read(WebMessages.Message("pin")
                .Add("project", project.Key).Add("tab", tab).Add("action", action).ToString()));
            Pin("drawing", "show");
            Assert.Contains("\"sketch\":null", Assert.Single(Read()));
            Pin("", "page");
            Assert.Contains("Changed width", Assert.Single(Read()));
        }

        public PagePlace PlaceOf(string tableId, RowSnapshot row) => pages.PlaceOf(tableId, row);
        void IProductPages.Opened(string pageId) { }
        void IProductPages.Typing(TypedRow row) { }
        public IDisposable After(TimeSpan delay, Action action) => new Idle();
        private sealed class Idle : IDisposable { public void Dispose() { } }
        public Task<T> Background<T>(Func<Task<T>> work) => work();
        public void Dispose() { view.Dispose(); frame.Dispose(); pages.Dispose(); project.Dispose(); }

        private string[] Read()
        {
            while (later.Count > 0) later.Dequeue()();
            var messages = sent.ToArray();
            sent.Clear();
            return messages;
        }

        private void Change(PageData next)
        {
            body = next;
            BodyChanged?.Invoke("drawing");
        }

        private static FactsBody Details(string value) => new("Details", new[] {
            new FactSection("Pile", new[] { new Fact("Type", value, true), new Fact("Count", "2") }, true, "Selected row.")
        });

        [Fact]
        public void Each_look_is_sent_whole_only_when_it_changes()
        {
            body = Details("<b>P1</b>");
            frame.ShowTab("drawing");
            string values = Assert.Single(Read());
            Change(Details("<b>P1</b>"));
            Assert.Empty(Read());
            Change(Details("P2"));
            Assert.Equal(values.Replace("<b>P1</b>", "P2"), Assert.Single(Read()));
            Change(new FactsBody("Help", new[] { new FactSection(null, new[] { new Fact("Type", "Choose a type.") }) }, look: FactsLook.Words));
            string words = Assert.Single(Read());
            var fixture = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "../../../../Web.Tests/js/facts.data.js"));
            Assert.Equal(new[] { fixture[0], fixture[1] }, new[] { "export const values = " + values.Replace(project.Key, "ductx") + ";",
                "export const words = " + words.Replace(project.Key, "ductx") + ";" });
        }

        [Fact]
        public void A_guide_and_an_override_travel_with_their_section()
        {
            FactsBody Guide() => new("Sizes", new[] {
                new FactSection(null, sketches: new[] { DuctX.SizeGuide() }, look: FactsLook.Values),
                new FactSection(null, new[] { new Fact("Width", "Across the opening.") })
            }, look: FactsLook.Words);
            body = Guide();
            frame.ShowTab("drawing");
            string message = Assert.Single(Read());
            Change(Guide());
            Assert.Empty(Read());
            Assert.Contains("viewBox=\\\"0 0 63.5 33.867", message);
            Assert.Equal(File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "../../../../Web.Tests/js/facts.data.js"))[2],
                "export const guide = " + message.Replace(project.Key, "ductx") + ";");
        }

        [Fact]
        public void Leaving_the_tab_or_closing_the_pane_forgets_the_last_message()
        {
            body = Details("P1");
            frame.ShowTab("drawing");
            string first = Assert.Single(Read());
            frame.ShowTab("issues");
            Assert.Empty(Read());
            Change(Details("P1"));
            Assert.Empty(Read());
            frame.ShowTab("drawing");
            Assert.Equal(first, Assert.Single(Read()));
            frame.ShowPane(false);
            Assert.Empty(Read());
            frame.ShowTab("drawing");
            Assert.Equal(first, Assert.Single(Read()));
        }

        [Fact]
        public void A_second_tab_and_a_second_project_stand_in_their_own_messages()
        {
            body = list = Details("P1");
            frame.ShowTab("drawing");
            string first = Assert.Single(Read());
            frame.ShowTab("issues");
            Assert.Equal(first.Replace("\"tab\":\"drawing\"", "\"tab\":\"issues\""), Assert.Single(Read()));
            frame.ShowTab("drawing");
            Assert.Equal(first, Assert.Single(Read()));

            using var second = DuctX.Sample(this);
            frame.Add(new FrameProject(second, this, Array.Empty<string>()));
            frame.Open(second.Key, "ducts");
            string other = Assert.Single(Read());
            Assert.Equal(first.Replace(project.Key, second.Key), other);
            body = null;
            frame.Open(project.Key, "ducts");
            Assert.Empty(Read());
            body = Details("P1");
            frame.Open(second.Key, "ducts");
            Assert.Equal(other, Assert.Single(Read()));
        }

        [Fact]
        public void A_page_told_again_sends_no_facts()
        {
            body = Details("P1");
            frame.ShowTab("drawing");
            Assert.Single(Read());
            BodyChanged?.Invoke("ducts");
            Change(Details("P1"));
            Assert.Empty(Read());
        }

        [Fact]
        public void Another_kind_in_the_same_tab_forgets_the_last_message()
        {
            body = Details("P1");
            frame.ShowTab("drawing");
            string first = Assert.Single(Read());
            Change(pages.Body("drawing"));
            Assert.Empty(Read());
            Change(Details("P1"));
            Assert.Equal(first, Assert.Single(Read()));
        }
    }
}
