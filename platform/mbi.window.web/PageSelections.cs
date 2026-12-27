using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform;
using mbi.window.core;
using mbi.window.pages;

namespace mbi.window.web
{
    // The cursor belongs to the open page, even when the side pane is closed.
    internal sealed class PageSelections : IDisposable
    {
        private readonly WindowFrame frame;
        private readonly Action<string> send;
        private readonly Dictionary<string, TableSession> rows = new Dictionary<string, TableSession>();
        private FrameProject owner;
        private string page, table, column;
        private int row;

        internal PageSelections(WindowFrame frame, Action<string> send)
        {
            this.frame = frame;
            this.send = send;
            frame.Settled += Settled;
            frame.BodyShown += Shown;
        }

        private void Settled()
        {
            if (owner != null && (frame.ProjectKey != owner.Project.Key || frame.PageId != page || !(frame.PageBody is TablesBody)))
                Clear();
        }

        private void Shown(FrameProject project, string id, PageData data)
        {
            if (id != frame.PageId || !(data is TablesBody body)) return;
            owner = project;
            page = id;
            foreach (var part in body.Tables)
            {
                string name = part.Schema.TableId;
                if (rows.TryGetValue(name, out var session)) session.Take(part);
                else rows.Add(name, new TableSession(project.Project.Edits, part, new EditNumbers(), NumberFormatInfo.InvariantInfo));
            }
            if (table != null) Publish();
        }

        internal void Select(PageMessage message)
        {
            if (owner == null || message.Text("page") != WindowFrame.PlaceOf(owner.Project.Key, page)) return;
            table = message.Text("table");
            row = message.Number("row");
            column = message.Text("column");
            Publish();
        }

        private void Publish()
        {
            PageSelection selected = null;
            if (row != 0 && !string.IsNullOrWhiteSpace(column) && rows.TryGetValue(table, out var session)
                && session.Headers.Contains(column) && session.Rows.Contains(row)
                && owner.Project.Edits.Current.Tables.TryGetValue(table, out var snapshot))
            {
                int sheet = session.SheetRowOf(row);
                var current = snapshot.Rows.FirstOrDefault(r => r.SheetRow == sheet);
                if (current != null) selected = new PageSelection(table, current.Key, sheet, column);
            }
            owner.Pages.Content.Page(page)?.Selection.Select(selected, SelectionSource.Page);
        }

        internal void Go(FrameProject project, PagePlace place)
        {
            if (place == null) return;
            frame.Go(project, place);
            if (place.Entity.IsEmpty || !frame.BringUpToDate() || project != owner || page != place.PageOrTabId) return;
            if (!TableEntities.TryRead(place.Entity, out string name, out string key, out string header) ||
                !rows.TryGetValue(name, out var session) || !owner.Project.Edits.Current.Tables.TryGetValue(name, out var snapshot)) return;
            var target = snapshot.Rows.FirstOrDefault(r => r.Key != null && TableEntities.Row(name, r.Key).Equals(TableEntities.Row(name, key)));
            if (target == null) return;
            int line = session.Rows.FirstOrDefault(i => session.SheetRowOf(i) == target.SheetRow);
            if (line == 0) return;
            string to = header ?? (table == name ? column : null);
            send(WebMessages.Message(WebMessages.Go).Add("table", name).Add("row", line)
                .Add("column", session.Headers.Contains(to) ? to : session.Headers.First()).ToString());
        }

        private void Clear()
        {
            foreach (var session in rows.Values) session.Dispose();
            rows.Clear();
            owner = null;
            table = column = page = null;
        }

        public void Dispose()
        {
            frame.Settled -= Settled;
            frame.BodyShown -= Shown;
            Clear();
        }
    }
}
