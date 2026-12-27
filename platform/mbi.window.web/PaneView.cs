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
        private FrameProject project;
        private string tab, last;
        private DrawingBody body;
        private DrawingView written;
        private string[] marks = Array.Empty<string>();
        private int width, high;
        private bool dragging;
        private Dictionary<string, EntityRef> entities;

        // The owner supplies the height left below the tabs and choices, and gives every drag to Drag.
        // sessionOf: the session of a table of the open page, from whoever keeps them, who hears the frame first.
        internal PaneView(WindowFrame frame, WindowRegions regions, TrueTypeFont font, Action<string> send,
                          Func<int> availableHeight, Func<string, TableSession> sessionOf)
        {
            this.frame = frame;
            selections = new PageSelections(frame, sessionOf, send);
            this.regions = regions;
            this.font = font;
            measure = FontMeasure.Of(font);
            this.send = send;
            this.availableHeight = availableHeight;
            frame.BodyShown += Shown;
            regions.Changed += Changed;
        }

        private void Shown(FrameProject owner, string id, PageData data)
        {
            if (owner.Pages.Content.Tab(id) == null)
            {
                if (owner != project) body = null;
                return;
            }
            project = owner;
            tab = id;
            body = data as DrawingBody;
            if (body != null) Write();
        }

        // The page has lost what it was sent. The frame's own Ready shows the tab's body again, and it goes whole then.
        internal void Ready()
        {
            written = null;
            marks = Array.Empty<string>();
            last = null;
            body = null;
        }

        // A final drag can repeat the last moving width, in which case Changed does not fire.
        internal void Drag(PageMessage message)
        {
            dragging = true;
            try { regions.Drag(message); }
            finally { dragging = false; }
            if (message.Text("state") != "moving") Changed();
        }

        /// <summary>
        /// The window has another size. While its edge is <paramref name="moving"/> nothing is drawn, as for the pane's own edge: a
        /// drawing of 500 rows takes 60 ms. Told with false at the end, it draws what then differs.
        /// </summary>
        internal void Resize(int width, bool moving)
        {
            dragging = moving;
            try { regions.Resize(width); }
            finally { dragging = false; }
            if (!moving) Changed();
        }

        private void Changed()
        {
            if (!regions.SidePaneOpen) body = null;
            if (!dragging && body != null && body.Shown.Parts.Count > 0) Write();
        }

        private void Write()
        {
            string pane = PaneText.Write(tab, body);
            if (pane != last)
            {
                send(pane);
                last = pane;
            }

            var view = body.Shown;
            int across = view.Parts.Count == 0 ? 0 : regions.SidePaneWidth;
            // pane.css divides an expanded drawing between its first part and the remaining column.
            if (regions.Expanded && across >= 700 && view.Parts.Count > 1 && view.Parts.Any(p => p.Layout != null))
                across /= 2;
            int left = view.Parts.Any(part => part.Height == 0) ? availableHeight() : 0;
            if (written != null && width == across && high == left && written.Sheet == view.Sheet &&
                (view.Sheet == null || written.Title == view.Title) && written.Parts.Count == view.Parts.Count &&
                written.Parts.Zip(view.Parts, Same).All(same => same))
            {
                Mark(false);
                return;
            }

            var next = new Dictionary<string, EntityRef>();
            var parts = new List<JsonText>();
            if (view.Sheet != null)
            {
                parts.Add(WebMessages.Part(view.Title, SheetSvg.Write(view.Sheet, font, "pane"), 0, null));
                foreach (var viewport in view.Sheet.Viewports) Remember(viewport.Scene, next);
            }
            foreach (var part in view.Parts)
            {
                int height = part.Height == 0 ? left : part.Height;
                var (scene, paper) = SceneSvg.Fit(part.Scene, across, height, measure, part.Layout);
                parts.Add(WebMessages.Part(part.Caption, SceneSvg.Write(scene, paper, font), part.Height, part.Hidden));
                Remember(scene, next);
            }
            send(WebMessages.DrawingText(parts));
            entities = next;
            written = view;
            width = across;
            high = left;
            Mark(true);
        }

        private void Mark(bool redrawn)
        {
            var next = body.Marked.Select(entity => entity.ToString()).ToArray();
            if (marks.SequenceEqual(next) && (!redrawn || next.Length == 0)) return;
            send(WebMessages.Message(WebMessages.Marked).Add("entities", next).ToString());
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
            // TablesView also hears select to retire the previous page.
            if (message.Name == WebMessages.Select && frame.BringUpToDate()) selections.Select(message);
            if (message.Name != WebMessages.Choose && message.Name != WebMessages.Picked) return FrameAnswer.NotMine;
            bool choose = message.Name == WebMessages.Choose;
            if (choose && message.Text("tab").Length == 0) return FrameAnswer.NotMine;
            if (!frame.BringUpToDate() || body == null || !frame.Shows(tab)) return FrameAnswer.Dropped;
            if (!choose)
            {
                string key = message.Text("entity");
                if (key.Length == 0) return FrameAnswer.Done;
                if (body.Picked == null || !entities.TryGetValue(key, out var entity)) return FrameAnswer.Dropped;
                selections.Go(project, body.Picked(entity), stay: true);
                return FrameAnswer.Done;
            }

            if (message.Text("tab") != tab || message.Text("project") != project.Project.Key) return FrameAnswer.Dropped;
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
            selections.Dispose();
            frame.BodyShown -= Shown;
            regions.Changed -= Changed;
            body = null;
        }
    }
}
