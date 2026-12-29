using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Xml.Linq;
using mbi.platform;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.platform.drawing.svg;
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
    public sealed partial class PaneViewTests : IProductPages, IValidationScheduler
    {
        private readonly SampleProject project;
        private readonly IProductPages ducts;
        private readonly WindowRegions regions = new(1600, true, KeptParts.Install, _ => { });
        private readonly WindowFrame frame;
        private readonly PaneView pane;
        private readonly PageSelections selections;
        private readonly TablesView tables;
        private readonly List<string> tabled = new();
        private readonly Queue<Action> later = new();
        private readonly List<string> sent = new();
        private readonly List<string> framed = new();
        private static readonly TrueTypeFont Font = new(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
        private DrawingBody drawing;
        private int room = 600;

        public PaneViewTests()
        {
            project = DuctX.Sample(this);
            ducts = new DuctX().CreatePages(project, project.Open);
            frame = new WindowFrame(framed.Add, later.Enqueue, regions);
            tables = new TablesView(frame, tabled.Add, later.Enqueue, NumberFormatInfo.InvariantInfo);
            selections = new PageSelections(frame, tables.SessionOf, sent.Add);
            pane = new PaneView(frame, regions, Font, sent.Add, selections, false, () => room);
            regions.Changed += pane.Changed;
        }

        public IDisposable After(TimeSpan delay, Action action) => new Idle();
        private sealed class Idle : IDisposable { public void Dispose() { } }
        public Task<T> Background<T>(Func<Task<T>> work) => work();
        public void Dispose() { pane.Dispose(); selections.Dispose(); tables.Dispose(); frame.Dispose(); ducts.Dispose(); project.Dispose(); }
        private WindowContent replacement;
        public WindowContent Content => replacement ?? ducts.Content;
        public event Action ContentChanged;
        public event Action StatusChanged { add { } remove { } }
        public event Action<PagePlace> Going;
        public event Action<string> BodyChanged;
        private Action reading;
        public PageData Body(string id)
        {
            if (id != "drawing") return ducts.Body(id);
            reading?.Invoke();
            return drawing ?? throw new InvalidOperationException("No drawing");
        }

        public PagePlace PlaceOf(string tableId, RowSnapshot row) => ducts.PlaceOf(tableId, row);
        void IProductPages.Opened(string pageId) { }
        void IProductPages.Typing(TypedRow row) { }

        private void Flush() { while (later.Count > 0) later.Dequeue()(); }

        [Fact]
        public void A_drawing_note_takes_the_keys_to_the_missing_length()
        {
            Open();
            Edit(new EditBatch("Clear").Set("ducts", Row("D-02"), "Length", CellValue.Empty));
            frame.Open(project.Key, "fittings");
            Flush();
            sent.Clear();
            Assert.Equal(FrameAnswer.Done, Choose("note", "Not drawn: D-02 (no length)"));
            Flush();
            Assert.Equal("ducts", frame.PageId);
            Assert.Contains("\"table\":\"ducts\",\"row\":2,\"column\":\"Length\",\"stay\":false", sent.Last());
        }

        [Fact]
        public void Page_stroke_weights_follow_the_products_palette()
        {
            const string role = "drawing.pipe";
            var print = new PrintPalette("P-", new[] { role });
            var pipe = new Polyline(new EntityRef("row", "1"), new[] { new Point2(0, 0), new Point2(1, 1) }, false,
                new StrokeStyle(role, LineKind.Solid, 1, SizeUnit.Device));
            var scene = new Scene(default, new[] { new Layer("pipes", role, new[] { pipe }, 0) }, 1, "v");
            DrawingBody Body(PrintPalette palette) => new(new[] { DrawingView.Of("v", "View", scene, palette) }, "v");
            Open(Body(PrintPalette.Default));
            Assert.Contains("stroke-width=\\\"0.25\\\"", sent.Last());
            drawing = Body(print);
            BodyChanged("drawing");
            Flush();
            Assert.Contains("stroke=\\\"var(--drawing-pipe,var(--drawing-ink))\\\" stroke-width=\\\"0.5\\\"", sent.Last());
            // A print at its own paper takes them too.
            var paper = new Viewport("paper", scene, new PaperTransform(new Bounds(0, 0, 178, 114), 2, 1, new Point2(0, -22)));
            DrawingBody Print(PrintPalette palette) => new(new[] { DrawingView.Of("v", "View", new[] { new DrawingPart("Print", paper, palette) }) }, "v");
            foreach (var (palette, width) in new[] { (PrintPalette.Default, "0.25"), (print, "0.5") })
            {
                drawing = Print(palette);
                BodyChanged("drawing");
                Flush();
                Assert.Contains("stroke-width=\\\"" + width + "\\\"", sent.Last());
            }
        }

        [Fact]
        public void The_named_part_takes_the_height_and_the_print_keeps_its_paper()
        {
            room = 222 + 36; // The groups' buttons stand over it.
            var source = Elevation("Tall");
            var paper = new Viewport("paper", source.Scene, new PaperTransform(new Bounds(0, 0, 178, 114), 2, 1, new Point2(0, -22)));
            var print = new DrawingPart("Print", paper, PrintPalette.Default, "a", "Paper");
            var main = new DrawingPart("Tall", source.Scene, 300, PrintPalette.Default, layout: source.Layout, group: "b", groupTitle: "Elevation");
            var words = new DrawingPart("End", "No detail", "c", "Detail", secondColumn: true);
            var view = DrawingView.Of("v", "View", new[] { print, main, words });
            Open(new DrawingBody(new[] { view }, "v", firstGroup: "b", mainPart: main));
            Assert.Contains("\"firstGroup\":\"b\"", sent[0]);
            Assert.Contains("\"groupTitle\":\"Paper\"", sent[1]);
            Assert.Contains("\"ratio\":\"178 / 114\"", sent[1]);
            Assert.Contains("\"height\":222,", sent[1]);
            Assert.Contains("\"main\":true", sent[1]);
            Assert.Contains("\"words\":\"No detail\"", sent[1]);
            Assert.Contains("\"secondColumn\":true", sent[1]);
            // Written with its own transform, and not fitted to the pane.
            var parts = sent[1].Split(new[] { "\"caption\":" }, StringSplitOptions.None).Skip(1).ToArray();
            string svg = SceneSvg.Write(paper.Scene, paper.Transform, Font, PrintPalette.Default);
            Assert.Contains("viewBox=\"0 0 178 114\"", svg);
            Assert.Contains(new JsonText().Add("svg", svg).ToString().Trim('{', '}'), parts[0]);
            Assert.Equal(new[] { false, true, false }, parts.Select(p => p.Contains("\"height\":222,")));
            Assert.Equal(new[] { false, true, false }, parts.Select(p => p.Contains("\"main\":true")));
            Assert.Equal(new[] { false, false, true }, parts.Select(p => p.Contains("\"height\":120,") && p.Contains("\"secondColumn\":true")));
            sent.Clear();
            drawing = new DrawingBody(new[] { view }, "v", firstGroup: "b", mainPart: main, range: new Bounds(0, -1, 1, 0));
            BodyChanged?.Invoke("drawing");
            Flush();
            string band = Assert.Single(sent);
            Assert.Contains("\"band\":", band);
            // The range is measured on the main part, wherever it stands.
            sent.Clear();
            view = DrawingView.Of("v", "View", new[] { main, words });
            drawing = new DrawingBody(new[] { view }, "v", mainPart: main, range: new Bounds(0, -1, 1, 0));
            BodyChanged?.Invoke("drawing");
            Flush();
            Assert.Equal(band, sent.Last());
        }

        private static DrawingPart Elevation(string name)
        {
            var entity = new EntityRef("row", "1");
            const string role = "drawing.structure";
            Label Words(string text, double y) => new Label(entity, new Point2(0, y), text,
                11 * Label.CapHeightPerEm, SizeUnit.Device, LabelAlignment.Centre, 0, role);
            var shapes = new Primitive[]
            {
                new Polyline(entity, new[] { new Point2(-1, 0), new Point2(1, -40) }, false,
                    new StrokeStyle(role, LineKind.Solid, 1, SizeUnit.Device)),
                Words("A", -0.5).WithAnnotation(AnnotationKind.Mark, new Point2(-1, -0.5)),
                Words("0.00", 0), Words("1.00", -1),
                Words("Proportions", -44).WithAnnotation(AnnotationKind.Note), Words(name, -42).WithAnnotation(AnnotationKind.Title)
            };
            var scene = new Scene(default, new[] { new Layer("words", role, shapes, 1) }, 1, "v");
            return new DrawingPart(name, scene, 300, PrintPalette.Default, layout: AnnotationFit.ForLayer("words"));
        }

        /// <summary>The browser fixture is the drawing message sent for the narrow pane.</summary>
        [Fact]
        public void Narrow_elevation_wraps_and_clears_the_level()
        {
            string name = new string('W', 50);
            var part = Elevation(name);
            Open(new DrawingBody(new[] { DrawingView.Of("v", "View", new[] { part }) }, "v"));
            Drag("done", 345);
            Assert.Equal(345, regions.SidePaneWidth);
            string message = "export const elevation = " + sent.Last() + ";";
            int start = message.IndexOf("<svg ", StringComparison.Ordinal);
            int end = message.IndexOf("</svg>", StringComparison.Ordinal);
            var svg = XElement.Parse(message.Substring(start, end + 6 - start).Replace("\\\"", "\""));
            var lines = svg.Descendants(svg.Name.Namespace + "text").ToArray();
            var title = lines.Where(t => t.Value.StartsWith("W", StringComparison.Ordinal)).ToArray();
            Assert.Equal(name, string.Concat(title.Select(t => t.Value)));
            Assert.All(title, t => Assert.InRange((double)t.Attribute("textLength") * 96 / 25.4, 1, 345));

            // All words have the same size. Their baselines must be at least one line pitch apart.
            double Baseline(string text) => (double)lines.Single(t => t.Value == text).Attribute("y") * 96 / 25.4;
            double pitch = FontMeasure.Of(Font)(part.Scene.Layers.Single().Primitives.OfType<Label>().Single(l => l.Text == "A"), 11).Height;
            foreach (string level in new[] { "0.00", "1.00" })
                Assert.True(Math.Abs(Baseline("A") - Baseline(level)) >= pitch);
            Assert.Equal(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "../../../../Web.Tests/js/elevation.data.js")).Trim(), message);
        }

        /// <summary>
        /// An enlarged pane shares its width between several drawings from 700 px, as pane.css does. The name of 50 letters fits
        /// on one line of the whole width of each pane here, and of half of 1280, but not of half of 700 or 800.
        /// </summary>
        [Theory]
        [InlineData(699, true, 2, true)]
        [InlineData(700, true, 2, false)]
        [InlineData(800, true, 2, false)]
        [InlineData(1280, true, 2, true)]
        [InlineData(800, true, 1, true)]
        [InlineData(800, false, 2, true)]
        public void A_drawing_is_laid_out_for_the_width_it_gets(int width, bool enlarged, int drawings, bool oneLine)
        {
            var part = Elevation(new string('W', 50));
            Open(new DrawingBody(new[] { DrawingView.Of("v", "View", Enumerable.Repeat(part, drawings)) }, "v"));
            if (enlarged)
            {
                regions.Change(share => share.ToggleExpand());
                regions.Resize(320 + width);   // The sidebar keeps its 320.
            }
            else Drag("done", width);
            Assert.Equal(width, regions.SidePaneWidth);
            Assert.Equal(oneLine, sent.Last().Contains(">" + part.Caption + "<"));
        }

        [Theory]
        [InlineData(600, 1)]
        [InlineData(793, 27)] // Like 222 to 415. The first pixel after a probe is clear.
        [InlineData(856, 40)] // Last full interval, including all seven intermediate pixels.
        [InlineData(858, 35)] // No smaller height works.
        public void A_short_stack_limits_arrangements_and_keeps_every_label(int clearAt, int limit)
        {
            var label = Elevation("Name").Scene.Layers.Single().Primitives.OfType<Label>().First();
            var whole = new Scene(default, new[] { new Layer("words", "drawing.structure", new[] { label }, 1) }, 1, "v");
            var empty = new Scene(default, Array.Empty<Layer>(), 1, "v");
            int calls = 0;
            AnnotationLayout arrange = (scene, size, dpi, most, measure, zoom) =>
            {
                calls++;
                return (size.Height < clearAt ? empty : scene, LabelledFit.Of(scene, size, dpi, most, measure));
            };
            var parts = new[] { new DrawingPart("First", whole, 858, PrintPalette.Default, layout: arrange), new DrawingPart("Next", empty, 240, PrintPalette.Default) };
            Open(new DrawingBody(new[] { DrawingView.Of("v", "View", parts) }, "v"));
            Assert.InRange(calls, 1, limit);
            Assert.Contains("\"height\":" + clearAt, sent.Last());
            Assert.Contains(">A<", sent.Last());
        }

        [Theory]
        [InlineData(600)]
        [InlineData(780)]
        public void Expanded_elevation_fits_once_per_size(int width)
        {
            int calls = 0;
            var scene = new Scene(default, Array.Empty<Layer>(), 1, "v");
            AnnotationLayout arrange = (all, size, dpi, most, measure, zoom) =>
            {
                calls++;
                return (all, LabelledFit.Of(all, size, dpi, most, measure));
            };
            var parts = new[] { new DrawingPart("First", scene, 480, PrintPalette.Default, layout: arrange), new DrawingPart("Next", scene, 240, PrintPalette.Default) };
            Open(new DrawingBody(new[] { DrawingView.Of("v", "View", parts) }, "v"));
            regions.Change(s => s.ToggleExpand());
            regions.Resize(320 + width);
            calls = 0;
            room = 222;
            pane.Changed();
            pane.Changed();
            Assert.Equal(1, calls);
            Assert.Contains("\"height\":222,", sent.Last());
        }

        /// <summary>Beside the page, the first of several drawings takes the height there is, less the choice row and the notes.</summary>
        [Theory]
        [InlineData(false, false, 300)]
        [InlineData(true, false, 256)]
        [InlineData(false, true, 240)]
        [InlineData(true, true, 196)]
        public void The_first_drawing_of_a_stack_follows_the_height_there_is(bool choice, bool notes, int height)
        {
            var scene = new Scene(default, Array.Empty<Layer>(), 1, "v");
            AnnotationLayout stays = (all, size, dpi, most, measure, zoom) => (all, LabelledFit.Of(all, size, dpi, most, measure));
            var parts = new[] { new DrawingPart("First", scene, 480, PrintPalette.Default, layout: stays), new DrawingPart("Next", scene, 90, PrintPalette.Default) };
            room = 300;
            Open(new DrawingBody(new[] { DrawingView.Of("v", "View", parts) }, "v",
                choice: choice ? new RowChoice("Type", new[] { new ChoiceRowItem("A") }, "A", _ => { }) : null,
                notes: notes ? new[] { new BodyNote("Not drawn: B") } : null));
            Assert.Contains("\"height\":" + height + ",", sent.Last());
            Assert.Contains("\"height\":90,", sent.Last());

            sent.Clear();
            room = 400;
            pane.Changed();
            Assert.Contains("\"height\":" + (height + 100) + ",", Assert.Single(sent));
        }

        /// <summary>The page gets a drawing again when only its layout, its scene or its size is another.</summary>
        [Fact]
        public void A_drawing_laid_out_anew_replaces_the_old_one()
        {
            // Writes what it was made from, so the page's words tell which layout, scene and size it shows.
            AnnotationLayout Says(string text) => (scene, size, dpi, most, measure, zoom) =>
                (Elevation(text + scene.Version + size.Width).Scene, LabelledFit.Of(scene, size, dpi, most, measure));
            Scene first = Elevation("Name").Scene, next = new Scene(first.LocalOrigin, first.Layers, 1, " next ");
            AnnotationLayout one = Says("one"), two = Says("two");
            DrawingBody Body(Scene scene, AnnotationLayout layout) =>
                new(new[] { DrawingView.Of("v", "View", new[] { new DrawingPart("Name", scene, 300, PrintPalette.Default, layout: layout) }) }, "v");
            void Show(DrawingBody body) { drawing = body; BodyChanged("drawing"); Flush(); }

            Open(Body(first, one));
            Assert.Contains(">onev332<", sent.Last());
            Show(Body(first, two));
            Assert.Contains(">twov332<", sent.Last());
            Show(Body(next, two));
            Assert.Contains(">two next 332<", sent.Last());
            Drag("done", 500);
            Assert.Contains(">two next 500<", sent.Last());
        }

        private void Open(DrawingBody body = null)
        {
            drawing = body;
            frame.Add(new FrameProject(project, body == null ? ducts : this, Array.Empty<string>()));
            frame.ShowTab("drawing");
            Flush();
            Assert.Equal(body == null ? 3 : 2, sent.Count);
            Assert.StartsWith("{\"t\":\"pane\"", sent[0]);
            Assert.StartsWith("{\"t\":\"drawing\"", sent[1]);
            if (body == null) Assert.Equal(FirstMark, sent[2]);
        }

        private const string FirstMark = """{"t":"marked","v":1,"room":"side","entities":["row:ducts/D-01"]}""";

        private string Redrawn()
        {
            Assert.Equal(2, sent.Count);
            Assert.StartsWith("{\"t\":\"drawing\"", sent[0]);
            Assert.Equal(FirstMark, sent[1]);
            string drawing = sent[0];
            sent.Clear();
            return drawing;
        }

        private FrameAnswer Choose(string what, string value, string tab = "drawing", string key = null) =>
            pane.Receive(PageMessage.Read(new JsonText().Add("t", "choose").Add("v", 1).Add("project", key ?? project.Key)
                .Add("tab", tab).Add("what", what).Add("value", value).ToString()));

        private void Drag(string state, int width)
        {
            regions.Changed -= pane.Changed;
            regions.Drag(PageMessage.Read(new JsonText().Add("t", "drag").Add("v", 1)
                .Add("edge", "pane").Add("state", state).Add("width", width).ToString()));
            regions.Changed += pane.Changed;
            if (state != "moving") pane.Changed();
        }

        [Fact]
        public void An_edit_replaces_only_the_drawing_and_ready_repeats_both()
        {
            Open();
            sent.Clear();
            var row = project.Edits.Current.Tables["ducts"].Rows.Single(r => r.Key == "D-01");
            var batch = new EditBatch("Length").Set("ducts", new RowRef(row.Key, row.SheetRow), "Length", CellValue.FromNumber(5600));
            Assert.Equal(EditStatus.Written, project.Edits.Submit(batch).Status);
            Flush();
            string edited = Redrawn();
            pane.Ready();
            frame.Ready();
            Flush();
            Assert.Equal(3, sent.Count);
            Assert.StartsWith("{\"t\":\"pane\"", sent[0]);
            Assert.Equal(edited, sent[1]);
            Assert.Equal(FirstMark, sent[2]);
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
            Assert.Contains("viewBox=\\\"0 0 123.825 ", Redrawn());
            Drag("restored", 0);
            Assert.Equal(first, Redrawn());
            regions.Change(s => s.ToggleExpand());
            Redrawn();
            regions.Change(s => s.ToggleExpand());
            Assert.Equal(first, Redrawn());
            Assert.Equal(FrameAnswer.Done, Choose("view", "sheet"));
            Flush();
            Assert.Equal(3, sent.Count);
            Assert.StartsWith("{\"t\":\"pane\"", sent[0]);
            Assert.DoesNotContain("data-at", sent[1]);
            Assert.Contains("viewBox=\\\"0 0 297 210", sent[1]);
            Assert.Equal(FirstMark, sent[2]);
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
            var view = DrawingView.Of("v", "View", new[] { new DrawingPart("One", scene, 480, PrintPalette.Default, "{shown}/{all}"), new DrawingPart("Two", scene, 240, PrintPalette.Default), new DrawingPart("Rest", scene, 0, PrintPalette.Default) });
            var picks = new List<EntityRef>();
            Open(new DrawingBody(new[] { view }, "v", picked: e => { picks.Add(e); return PagePlace.Of("settings"); }));
            Assert.Contains(" 118.533\\\"", sent[1]);
            Assert.Contains(" 55.033\\\"", sent[1]);
            Assert.Contains(" 150.283\\\"", sent[1]);   // All the 600 px there are.
            Assert.Contains("\"height\":480,\"hidden\":\"{shown}/{all}\"", sent[1]);
            Assert.Contains("\"height\":240,\"hidden\":\"\"", sent[1]);
            FrameAnswer Pick(string key) => pane.Receive(PageMessage.Read(new JsonText().Add("t", "picked").Add("v", 1).Add("room", "side").Add("project", project.Key).Add("tab", "drawing").Add("entity", key).ToString()));
            Assert.Equal(FrameAnswer.Done, Pick("row:t/a:b/c"));
            Flush();
            Assert.Contains("\"page\":\"settings\"", framed.Last());
            Assert.Equal(FrameAnswer.Dropped, Pick("row:missing"));
            Pick("");
            Assert.Equal(entity, Assert.Single(picks));
            sent.Clear();
            drawing = new DrawingBody(new[] { view }, "v", notes: new[] { new BodyNote("New") }, picked: drawing.Picked);
            BodyChanged("drawing");
            Flush();
            Assert.Contains("New", Assert.Single(sent));

            // The same scene under another caption, or with other words for what it hides, is another drawing.
            foreach (var part in new[] { new DrawingPart("Other", scene, 480, PrintPalette.Default, "{shown}/{all}"), new DrawingPart("Other", scene, 480, PrintPalette.Default, "{all}"), new DrawingPart("Third", scene, 480, PrintPalette.Default, "{all}") })
            {
                sent.Clear();
                drawing = new DrawingBody(new[] { DrawingView.Of("v", "View", new[] { part }) }, "v", notes: drawing.Notes, picked: drawing.Picked);
                BodyChanged("drawing");
                Flush();
                Assert.StartsWith("{\"t\":\"drawing\"", Assert.Single(sent));
            }

            sent.Clear();
            frame.ShowPane(false);
            Flush();
            Assert.Empty(sent);
            Assert.Equal(FrameAnswer.Dropped, Pick("row:t/a:b/c"));
        }

        [Fact]
        public void A_drawing_hears_nothing_once_it_could_not_be_read_again()
        {
            var heard = new List<string>();
            var body = new DrawingBody(new[] { DrawingView.None("v", "View", "No data") }, "v",
                choice: new RowChoice("Type", new[] { new ChoiceRowItem("A") }, "A", heard.Add));
            Open(body);
            Assert.Equal(FrameAnswer.Done, Choose("choice", "A"));
            drawing = null;
            BodyChanged("drawing");
            Assert.Equal(FrameAnswer.Dropped, Choose("choice", "A"));
            Assert.Throws<InvalidOperationException>(Flush);

            drawing = body;
            BodyChanged("drawing");
            Assert.Equal(FrameAnswer.Done, Choose("choice", "A"));
            reading = () => frame.Remove(project.Key);
            BodyChanged("drawing");
            Assert.Equal(FrameAnswer.Dropped, Choose("choice", "A"));
            Assert.Equal(2, heard.Count);
        }

        [Fact]
        public void A_shape_of_a_sheet_can_be_picked()
        {
            var entity = new EntityRef("row", "D-01");
            var line = new Polyline(entity, new[] { new Point2(0, 0), new Point2(1, 8) }, false,
                new StrokeStyle("drawing.structure", LineKind.Solid, 1, SizeUnit.Paper));
            var scene = new Scene(default, new[] { new Layer("a", "drawing.structure", new[] { line }, 0) }, 1, "v");
            var sheet = new Sheet(SheetSize.A4, new[] { new Viewport("one", scene, PaperTransform.AtRatio(new Bounds(20, 20, 120, 120), 100, 1, default)) }, PrintPalette.Default);
            var picks = new List<EntityRef>();
            Open(new DrawingBody(new[] { DrawingView.Of("v", "Sheet", sheet) }, "v", picked: e => { picks.Add(e); return null; }));
            Assert.Equal(FrameAnswer.Done, pane.Receive(PageMessage.Read(new JsonText().Add("t", "picked").Add("v", 1).Add("room", "side").Add("project", project.Key).Add("tab", "drawing").Add("entity", "row:D-01").ToString())));
            Assert.Equal(entity, Assert.Single(picks));
        }

        [Fact]
        public void A_project_that_was_left_hears_nothing_when_the_next_one_cannot_draw()
        {
            Open();
            using var next = DuctX.Sample(this);
            frame.Add(new FrameProject(next, this, Array.Empty<string>()));
            Assert.True(frame.Open(next.Key, "ducts"));
            Assert.Throws<InvalidOperationException>(Flush);
            Assert.Equal(FrameAnswer.Dropped, Choose("view", "sheet"));
            Assert.Equal(3, sent.Count);
        }

        [Fact]
        public void Only_the_current_body_hears_a_choice()
        {
            var heard = new List<string>();
            DrawingBody BodyFor(string name) => new(new[] { DrawingView.None("v", "View", "No data"), DrawingView.NotMade("w", "Other") },
                "v", heard.Add, new RowChoice("Type", new[] { new ChoiceRowItem("A") }, "A", _ => heard.Add(name)),
                new[] { new BodyNote(name, () => { heard.Add("note"); return PagePlace.Of("settings"); }) });
            Open(BodyFor("old"));
            Assert.Contains("\"none\":\"No data\"", sent[0]);
            Assert.Equal("""{"t":"drawing","v":1,"room":"side","parts":[]}""", sent[1]);
            drawing = BodyFor("new");
            BodyChanged("drawing");
            Assert.Equal(FrameAnswer.Done, Choose("choice", "A"));
            Assert.Contains("new", sent.Last());
            Assert.Equal(FrameAnswer.Done, Choose("view", "w"));
            Assert.Equal(FrameAnswer.Done, Choose("note", "new"));
            Flush();
            Assert.Contains("\"page\":\"settings\"", framed.Last());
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
