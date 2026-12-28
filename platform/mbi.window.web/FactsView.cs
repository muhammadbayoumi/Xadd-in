using System;
using System.Linq;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.platform.drawing.svg;
using mbi.window.pages;

namespace mbi.window.web
{
    internal sealed class FactsView : IDisposable
    {
        private readonly WindowFrame frame;
        private readonly Action<string> send;
        private string project, tab, last;

        private readonly TrueTypeFont font;

        internal FactsView(WindowFrame frame, Action<string> send, TrueTypeFont font)
        {
            this.font = font;
            this.frame = frame;
            this.send = send;
            frame.BodyShown += Follow;
            frame.Settled += Settled;
        }

        internal void Ready() => last = null;

        private void Settled()
        {
            if (project != frame.ProjectKey || tab != frame.TabId) last = null;
        }

        private void Follow(FrameProject owner, string id, PageData data)
        {
            if (id != frame.TabId) return;
            if (!(data is FactsBody body))
            {
                last = null;
                return;
            }

            project = owner.Project.Key;
            tab = id;
            var message = WebMessages.Message(WebMessages.Facts).Add("project", project).Add("tab", tab).Add("title", body.Title);
            Text(message, "none", body.None);
            string content = message.Add("sections", body.Sections.Select(s => Section(s, body.Look))).ToString();
            if (last == content) return;
            last = content;
            send(content);
        }

        private JsonText Sketch(GuideSketch guide)
        {
            var scene = guide.Scene;
            var paper = new PaperTransform(new Bounds(0, 0, guide.Width, guide.Height), 1, scene.VerticalExaggeration,
                scene.Extents.IsEmpty ? default : scene.Extents.Centre);
            return new JsonText().Add("caption", guide.Caption).Add("says", guide.Says)
                .Add("width", guide.Width).Add("height", guide.Height).Add("svg", SceneSvg.Write(scene, paper, font));
        }

        private JsonText Section(FactSection section, FactsLook look)
        {
            var item = new JsonText().Add("words", (section.Look ?? look) == FactsLook.Words)
                .Add("sketches", section.Sketches.Select(Sketch));
            Text(item, "title", section.Title);
            item.Add("card", section.Card);
            Text(item, "note", section.Note);
            return item.Add("facts", section.Facts.Select(f => new JsonText().Add("name", f.Name).Add("value", f.Value).Add("now", f.Current)));
        }

        private static void Text(JsonText item, string key, string value)
        {
            if (value == null) item.AddNull(key);
            else item.Add(key, value);
        }

        /// <summary>Stops following the open tab.</summary>
        public void Dispose()
        {
            frame.BodyShown -= Follow;
            frame.Settled -= Settled;
        }
    }
}
