using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using mbi.platform;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.platform.drawing.svg;
using mbi.window.pages;

namespace mbi.window.web
{
    internal sealed class PaneView : IDisposable
    {
        private readonly TabSource frame;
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
        private readonly Func<bool> colouredBars;
        private PaperTransform mainPaper;
        private int mainIndex, fittedHeight;
        private Bounds? markedRange;
        private string[] marks = Array.Empty<string>();
        private int width, high;
        private Dictionary<string, EntityRef> entities;

        internal PaneView(TabSource frame, WindowRegions regions, TrueTypeFont font, Action<string> send,
                          PageSelections selections, bool page, Func<int> availableHeight, Func<bool> colouredBars = null)
        {
            this.colouredBars = colouredBars;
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
            markedRange = null;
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
            int index = view.Parts.TakeWhile(p => p != body.MainPart).Count();
            var mainPart = !page && view.Parts.Count > 1 ? body.MainPart : null;
            int target = 0;
            if (mainPart?.Layout != null && mainPart.Height > 0)
            {
                // The choice row adds its own padding and control above the tools. Reserve the
                // scrollable notes' full allowance, since their wrapping depends on the browser.
                int room = availableHeight() - (body.Choice == null ? 0 : 44) - (body.Notes.Count == 0 ? 0 : 60)
                    - (view.Parts.Any(p => p.Group != null) ? 36 : 0); // The groups' buttons: 28, and 8 under them.
                target = Math.Min(mainPart.Height, Math.Max(1, room));
            }
            int left = view.Parts.Any(part => part.Scene != null && part.Height == 0) ? availableHeight() : target;
            if (written != null && writtenFor == (project, tab) && width == across && high == left && written.Sheet == view.Sheet &&
                mainIndex == index && fittedHeight == target && written.Parts.Count == view.Parts.Count &&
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
            mainPaper = null;
            mainIndex = index;
            fittedHeight = target;
            foreach (var part in view.Parts)
            {
                bool main = parts.Count == index;
                int height = main && target > 0 ? target : part.Height;
                string svg = "";
                if (part.Words == null)
                {
                    var (scene, paper) = part.Viewport != null ? (part.Viewport.Scene, part.Viewport.Transform)
                        : height < part.Height ? ShortFit.Of(part.Scene, across, ref height, part.Height, measure, font, part.Layout)
                        : SceneSvg.Fit(part.Scene, across, height == 0 ? left : height, measure, part.Layout);
                    if (main) mainPaper = paper;
                    svg = SceneSvg.Write(scene, paper, font, part.Print);
                    Remember(scene, next);
                }
                var item = WebMessages.Part(part.Caption, svg, height, part.Hidden);
                if (part.Group != null) item.Add("groupId", part.Group).Add("groupTitle", part.GroupTitle);
                if (part.Words != null) item.Add("words", part.Words);
                if (part.SecondColumn) item.Add("secondColumn", true);
                if (main && index != 0) item.Add("main", true);
                if (part.Viewport != null)
                    item.Add("ratio", FormattableString.Invariant($"{part.Viewport.Paper.Width:R} / {part.Viewport.Paper.Height:R}"));
                parts.Add(item);
            }
            send(WebMessages.DrawingText(Room, parts));
            entities = next;
            written = view;
            writtenFor = (project, tab);
            width = across;
            high = left;
            Mark(true);
        }

        private void Mark(bool redrawn)
        {
            var next = body.Marked.Select(entity => entity.ToString()).ToArray();
            var range = mainPaper != null && colouredBars?.Invoke() != true ? body.Range : null;
            if (markedRange == range && marks.SequenceEqual(next) && (!redrawn || (next.Length == 0 && !range.HasValue))) return;
            var message = WebMessages.Message(WebMessages.Marked).Add("room", Room).Add("entities", next);
            if (range.HasValue)
            {
                var area = range.Value;
                var corner = mainPaper.ToPaper(new Point2(area.MinX, area.MaxY));
                string Number(double value) => value.ToString("R", CultureInfo.InvariantCulture);
                message.Add("band", new JsonText().Add("x", Number(corner.X)).Add("y", Number(mainPaper.Paper.MaxY - corner.Y))
                    .Add("width", Number(area.Width * mainPaper.Scale)).Add("height", Number(area.Height * mainPaper.ScaleUp)));
            }
            send(message.ToString());
            markedRange = range;
            marks = next;
        }

        private static bool Same(DrawingPart a, DrawingPart b)
            => a.Scene == b.Scene && a.Print == b.Print && a.Layout == b.Layout && a.Caption == b.Caption && a.Height == b.Height && a.Hidden == b.Hidden
                && a.Viewport == b.Viewport && a.Words == b.Words && a.Group == b.Group && a.GroupTitle == b.GroupTitle && a.SecondColumn == b.SecondColumn;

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
                markedRange = null;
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
                if (place != null) selections.Go(project, place, stay: !page, detached: frame.Detached);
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
                    selections.Go(project, note.GoTo(), detached: frame.Detached);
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
