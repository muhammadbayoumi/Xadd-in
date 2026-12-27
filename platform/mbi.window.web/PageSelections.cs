using System;
using System.Globalization;
using System.Linq;
using mbi.platform;
using mbi.platform.window;
using mbi.window.core;
using mbi.window.pages;

namespace mbi.window.web
{
    // The cursor belongs to the open page, even when the side pane is closed. Its rows are those of the page's own sessions: a row that began on the
    // page has a number there that no other session would give it.
    internal sealed class PageSelections : IDisposable
    {
        private readonly WindowFrame frame;
        private readonly Action<string> send;
        private readonly Func<string, TableSession> sessionOf;
        private FrameProject owner;
        // The session of the cursor's table: a new row gets its place on the sheet only when it is written.
        private TableSession followed;
        private string page, table, column;
        private int row;

        /// <param name="frame">Tells which page is open.</param>
        /// <param name="sessionOf">The session of a table of the open page, or null. It is asked after whoever keeps them has heard the frame.</param>
        /// <param name="send">Sends a message to the page.</param>
        internal PageSelections(WindowFrame frame, Func<string, TableSession> sessionOf, Action<string> send)
        {
            this.frame = frame;
            this.sessionOf = sessionOf;
            this.send = send;
            frame.Settled += Settled;
            frame.BodyShown += Shown;
            frame.Going += Going;
        }

        private void Settled()
        {
            if (owner != null && (frame.ProjectKey != owner.Project.Key || frame.PageId != page || !(frame.PageBody is TablesBody)))
                Clear();
        }

        private void Shown(FrameProject project, string id, PageData data)
        {
            if (id != frame.PageId || !(data is TablesBody)) return;
            owner = project;
            page = id;
            if (table == null) return;
            Follow(sessionOf(table));
            Publish();
        }

        internal void Select(PageMessage message)
        {
            if (owner == null || message.Text("page") != WindowFrame.PlaceOf(owner.Project.Key, page)) return;
            table = message.Text("table");
            row = message.Number("row");
            column = message.Text("column");
            Follow(sessionOf(table));
            Publish();
        }

        private void Follow(TableSession session)
        {
            if (session == followed) return;
            if (followed != null)
            {
                followed.Moved -= Moved;
                followed.Answered -= Answered;
            }
            followed = session;
            if (followed == null) return;
            followed.Moved += Moved;
            followed.Answered += Answered;
        }

        private void Moved(object sender, EventArgs args) => Publish();

        private void Answered(object sender, TableAnswer answer) => Publish();

        private void Publish()
        {
            PageSelection selected = null;
            if (row != 0 && !string.IsNullOrWhiteSpace(column) && followed != null
                && followed.Headers.Contains(column) && followed.Rows.Contains(row)
                && owner.Project.Edits.Current.Tables.TryGetValue(table, out var snapshot))
            {
                int sheet = followed.SheetRowOf(row);
                var current = snapshot.Rows.FirstOrDefault(r => r.SheetRow == sheet);
                if (current != null) selected = new PageSelection(table, current.Key, sheet, column);
            }
            owner.Pages.Content.Page(page)?.Selection.Select(selected, SelectionSource.Page);
        }

        private void Going(FrameProject project, PagePlace place) => Go(project, place);

        internal void Go(FrameProject project, PagePlace place, bool stay = false)
        {
            if (place == null || frame.ProjectKey != project.Project.Key) return;
            if (!frame.Open(project.Project.Key, place.PageOrTabId))
            {
                frame.ShowTab(place.PageOrTabId);
                return;
            }
            if (!frame.BringUpToDate() || project != owner || page != place.PageOrTabId) return;
            if (place.NewRowOf != null)
            {
                var add = sessionOf(place.NewRowOf);
                if (add == null || add.AddReason != null) return;
                var cells = new TableCells(add.Part, NumberFormatInfo.InvariantInfo);
                var first = add.Headers.FirstOrDefault(h => !cells.WorkedOut(h));
                if (first != null) Send(place.NewRowOf, 0, first, false);
                return;
            }
            if (place.Entity.IsEmpty) return;
            if (!TableEntities.TryRead(place.Entity, out string name, out string key, out string header) ||
                !(sessionOf(name) is TableSession session) || !owner.Project.Edits.Current.Tables.TryGetValue(name, out var snapshot)) return;
            var target = snapshot.Rows.FirstOrDefault(r => r.Key != null && TableEntities.Row(name, r.Key).Equals(TableEntities.Row(name, key)));
            if (target == null) return;
            int line = session.Rows.FirstOrDefault(i => session.SheetRowOf(i) == target.SheetRow);
            if (line == 0) return;
            string to = header ?? (table == name ? column : null);
            Send(name, line, session.Headers.Contains(to) ? to : session.Headers.First(), stay);
        }

        private void Send(string name, int line, string header, bool stay) =>
            send(WebMessages.Message(WebMessages.Go).Add("page", WindowFrame.PlaceOf(owner.Project.Key, page)).Add("table", name).Add("row", line)
                .Add("column", header).Add("stay", stay).ToString());

        private void Clear()
        {
            Follow(null);
            owner = null;
            table = column = page = null;
        }

        public void Dispose()
        {
            frame.Settled -= Settled;
            frame.BodyShown -= Shown;
            frame.Going -= Going;
            Clear();
        }
    }
}
