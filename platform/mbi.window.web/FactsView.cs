using System;
using System.Linq;
using mbi.window.pages;

namespace mbi.window.web
{
    internal sealed class FactsView : IDisposable
    {
        private readonly WindowFrame frame;
        private readonly Action<string> send;
        private string project, tab, last;

        internal FactsView(WindowFrame frame, Action<string> send)
        {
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
            string content = message.Add("words", body.Look == FactsLook.Words).Add("sections", body.Sections.Select(Section)).ToString();
            if (last == content) return;
            last = content;
            send(content);
        }

        private static JsonText Section(FactSection section)
        {
            var item = new JsonText();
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
