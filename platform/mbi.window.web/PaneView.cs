using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.platform.drawing.svg;
using mbi.window.pages;

namespace mbi.window.web
{
    internal sealed class PaneView : IDisposable
    {
        private readonly WindowFrame frame;
        private readonly PageSelections selections;
        private readonly WindowRegions regions;
        private readonly TrueTypeFont font;
        private readonly TextMeasure measure;
        private readonly Action<string> send;
        private readonly Func<int> availableHeight;
        private readonly bool page;
        private string Room => page ? "page" : "side";
        private FrameProject project;
        private string tab, shown, last;
        private DrawingBody body;
        private DrawingView written;
        // The project and the tab it was written for: the page sends them back with a pick.
        private (FrameProject Project, string Tab) writtenFor;
        private string[] marks = Array.Empty<string>();
        private int width, high;
        private Dictionary<string, EntityRef> entities;

        internal PaneView(WindowFrame frame, WindowRegions regions, TrueTypeFont font, Action<string> send,
                          PageSelections selections, bool page, Func<int> availableHeight)
        {
            this.frame = frame;
            this.selections = selections;
            this.page = page;
            this.regions = regions;
            this.font = font;
            measure = FontMeasure.Of(font);
            this.send = send;
            this.availableHeight = availableHeight;
            frame.BodyShown += Shown;
            if (page) frame.Settled += Settled;
        }

        private void Settled()
        {
            // Settled precedes the next page's body and also covers a page with none. A drawing of another page or project does not
            // take the place of this one: the page would keep this one's zoom and place where the two have the same names.
            if (body == null || (frame.PageBody is DrawingBody && frame.ProjectKey == project.Project.Key && frame.PageId == shown)) return;
            if (last != null) send(PaneText.Write("", null));
            Ready();
        }

        private void Shown(FrameProject owner, string id, PageData data)
        {
            if (id != (page ? frame.PageId : frame.TabId))
            {
                if (owner != project) body = null;
                return;
            }
            project = owner;
            shown = id;
            tab = page ? "" : id;
            body = data as DrawingBody;
            if (body != null) Write();
        }

        // The page has lost what it was sent. The frame's own Ready shows the body again, and it goes whole then.
        internal void Ready()
        {
            entities = null;
            written = null;
            marks = Array.Empty<string>();
            last = null;
            body = null;
        }

        internal void Changed()
        {
            if (!page && !regions.SidePaneOpen) body = null;
            // A page that opens can change the widths first. The page it replaces is not drawn again for them.
            if (body != null && !(page && frame.PageDue)) Write();
        }

        private void Write()
        {
            int available = page ? regions.PageWidth : regions.SidePaneWidth;
            if (available <= 0) return;
            string pane = PaneText.Write(tab, body);
            if (pane != last)
            {
                send(pane);
                last = pane;
            }

            var view = body.Shown;
            int across = view.Parts.Count == 0 ? 0 : available;
            // pane.css divides an expanded drawing between its first part and the remaining column.
            if (!page && regions.Expanded && across >= 700 && view.Parts.Count > 1 && view.Parts.Any(p => p.Layout != null))
                across /= 2;
            // Only the first annotated drawing above a stack uses the remaining height.
            var first = !page && !regions.Expanded && view.Parts.Count > 1 ? view.Parts[0] : null;
            int target = 0;
            if (first?.Layout != null && first.Height > 0)
            {
                // The choice row adds its own padding and control above the tools. Reserve the
                // scrollable notes' full allowance, since their wrapping depends on the browser.
                int room = availableHeight() - (body.Choice == null ? 0 : 44) - (body.Notes.Count == 0 ? 0 : 60);
                target = Math.Min(first.Height, Math.Max(1, room));
            }
            int left = view.Parts.Any(part => part.Height == 0) ? availableHeight() : target;
            if (written != null && writtenFor == (project, tab) && width == across && high == left && written.Sheet == view.Sheet &&
                written.Parts.Count == view.Parts.Count &&
                written.Parts.Zip(view.Parts, Same).All(same => same))
            {
                Mark(false);
                return;
            }

            var next = new Dictionary<string, EntityRef>();
            var parts = new List<JsonText>();
            if (view.Sheet != null)
            {
                parts.Add(WebMessages.Part(view.Title, SheetSvg.Write(view.Sheet, font, page ? "page" : "pane"), 0, null));
                foreach (var viewport in view.Sheet.Viewports) Remember(viewport.Scene, next);
            }
            foreach (var part in view.Parts)
            {
                int height = parts.Count == 0 && target > 0 ? target : part.Height;
                var (scene, paper) = height < part.Height ? FitStack(part, across, ref height)
                    : SceneSvg.Fit(part.Scene, across, height == 0 ? left : height, measure, part.Layout);
                parts.Add(WebMessages.Part(part.Caption, SceneSvg.Write(scene, paper, font), height, part.Hidden));
                Remember(scene, next);
            }
            send(WebMessages.DrawingText(Room, parts));
            entities = next;
            written = view;
            writtenFor = (project, tab);
            width = across;
            high = left;
            Mark(true);
        }

        private (Scene, PaperTransform) FitStack(DrawingPart part, int across, ref int height)
        {
            // Moving a label changes neither its text nor its device size. Share measurements
            // across the layout and browser fits, only for this search.
            var sizes = new Dictionary<(string, double), System.Drawing.SizeF>();
            System.Drawing.SizeF Measure(Label label, double em)
            {
                var key = (label.Text, em);
                if (!sizes.TryGetValue(key, out var size)) sizes.Add(key, size = measure(label, em));
                return size;
            }

            int labels = part.Scene.Layers.Sum(layer => layer.Primitives.OfType<Label>().Count());
            var fit = SceneSvg.Fit(part.Scene, across, height, Measure, part.Layout);
            // Placement can change order. Sample upwards, then check every pixel of the
            // last interval in order. Keep the original full height as the fallback.
            if (Clear(fit.Drawing, labels, across, height, Measure)) return fit;
            while (height < part.Height)
            {
                int start = height;
                height = Math.Min(height + 8, part.Height);
                fit = SceneSvg.Fit(part.Scene, across, height, Measure, part.Layout);
                if (height < part.Height && !Clear(fit.Drawing, labels, across, height, Measure)) continue;
                for (int h = start + 1; h < height; h++)
                {
                    var candidate = SceneSvg.Fit(part.Scene, across, h, Measure, part.Layout);
                    if (!Clear(candidate.Drawing, labels, across, h, Measure)) continue;
                    height = h;
                    return candidate;
                }
                break;
            }
            return fit;
        }

        // The browser fits the arranged scene again. Check its final scale, including upright
        // strokes that would run through words as the drawing narrows.
        private bool Clear(Scene scene, int count, int across, int height, TextMeasure measure)
        {
            var shapes = scene.Layers.SelectMany(layer => layer.Primitives);
            var labels = shapes.OfType<Label>().ToArray();
            if (labels.Length != count) return false;
            var paper = SceneSvg.PaperOf(scene, across, height, measure);
            var words = new List<Bounds>();
            var ink = new List<Bounds>();
            foreach (var label in labels)
            {
                var box = FontMeasure.OnPaper(label, paper, font);
                if (words.Any(box.Intersects)) return false;
                words.Add(box);
                // Capitals and figures have no descenders. Their line spacing can overlap a stroke.
                if (label.Angle == 0 && !label.Text.Any(char.IsLower))
                {
                    double em = paper.PaperLength(label.Em, label.Unit);
                    box = new Bounds(box.MinX, box.MinY + Label.DescentPerEm * em, box.MaxX,
                                     box.MaxY - (Label.AscentPerEm - Label.CapHeightPerEm) * em);
                }
                ink.Add(box);
            }
            foreach (var line in shapes.OfType<Polyline>())
            {
                if (line.Bounds.Width != 0) continue;
                double half = paper.PaperLength(line.Stroke.Width, line.Stroke.Unit) / 2;
                // The selected stroke grows one pixel on either side, with a two-pixel halo.
                double reach = half + paper.PaperLength(1 + Label.HaloDip, SizeUnit.Device);
                var stroke = Bounds.Of(line.Points.Select(paper.ToPaper)).Inflate(reach, half);
                if (ink.Any(stroke.Intersects)) return false;
            }
            return true;
        }

        private void Mark(bool redrawn)
        {
            var next = body.Marked.Select(entity => entity.ToString()).ToArray();
            if (marks.SequenceEqual(next) && (!redrawn || next.Length == 0)) return;
            send(WebMessages.Message(WebMessages.Marked).Add("room", Room).Add("entities", next).ToString());
            marks = next;
        }

        private static bool Same(DrawingPart a, DrawingPart b)
            => a.Scene == b.Scene && a.Layout == b.Layout && a.Caption == b.Caption && a.Height == b.Height && a.Hidden == b.Hidden;

        private static void Remember(Scene scene, Dictionary<string, EntityRef> next)
        {
            foreach (var shape in scene.Layers.SelectMany(layer => layer.Primitives))
                if (!shape.Entity.IsEmpty) next[shape.Entity.ToString()] = shape.Entity;
        }

        internal FrameAnswer Receive(PageMessage message)
        {
            bool choose = message.Name == WebMessages.Choose;
            if (!choose && message.Name != WebMessages.Picked) return FrameAnswer.NotMine;
            if (choose)
            {
                bool onPage = message.Text("tab").Length == 0;
                if (onPage != page) return FrameAnswer.NotMine;
            }
            else if (message.Text("room") != Room) return FrameAnswer.NotMine;
            if (!frame.BringUpToDate() || body == null || frame.ProjectKey != project.Project.Key ||
                (page ? frame.PageBody != body || regions.PageWidth == 0 : !frame.Shows(tab))) return FrameAnswer.Dropped;
            // The press can be on the drawing or the choices of another place, which were still on the screen.
            if (page && message.Text("page") != frame.PageId) return FrameAnswer.Dropped;
            if (message.Text("tab") != tab || message.Text("project") != project.Project.Key) return FrameAnswer.Dropped;
            if (!choose)
            {
                string key = message.Text("entity");
                // The page cleared its marks on the press. A move will publish the destination's marks.
                marks = Array.Empty<string>();
                if (key.Length == 0 || body.Picked == null || entities == null || !entities.TryGetValue(key, out var entity))
                {
                    Mark(false);
                    return key.Length == 0 || body.Picked == null ? FrameAnswer.Done : FrameAnswer.Dropped;
                }
                // The side pane's drawing keeps the keyboard. The page's own is gone when the tables open.
                var place = body.Picked(entity);
                // Where the cursor stands there already it does not move, and nothing else would send them.
                if (place == null || selections.IsAt(project, place)) Mark(false);
                if (place != null) selections.Go(project, place, stay: !page);
                return FrameAnswer.Done;
            }

            string value = message.Text("value");
            switch (message.Text("what"))
            {
                case "choice" when body.Choice?.Items.Any(i => i.Text == value) == true:
                    body.Choice.Choose(value);
                    break;
                case "view" when body.Show != null && body.Views.Any(v => v.Id == value):
                    body.Show(value);
                    break;
                case "note":
                    var note = body.Notes.FirstOrDefault(n => n.Text == value);
                    if (note?.GoTo == null) return FrameAnswer.Dropped;
                    selections.Go(project, note.GoTo());
                    break;
                default:
                    return FrameAnswer.Dropped;
            }
            return FrameAnswer.Done;
        }

        public void Dispose()
        {
            if (page) frame.Settled -= Settled;
            frame.BodyShown -= Shown;
            body = null;
        }
    }
}
