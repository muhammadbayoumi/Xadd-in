using System;
using System.Globalization;
using System.Linq;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.validation;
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
        private SelectionSource source;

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
            if (owner != null && (frame.ProjectKey != owner.Project.Key || frame.PageId != page || TablesView.PartsOf(frame.PageBody) == null))
                Clear();
        }

        private void Shown(FrameProject project, string id, PageData data)
        {
            var parts = TablesView.PartsOf(data);
            if (id != frame.PageId || parts == null) return;
            owner = project;
            page = id;
            // Keep following the session across edits, even between deletion and the table's next report.
            if (table != null && sessionOf(table) == followed && followed != null)
            {
                Publish();
                return;
            }

            var channel = owner.Pages.Content.Page(page)?.Selection;
            var saved = channel?.Current;
            var session = saved == null ? null : sessionOf(saved.TableId);
            row = TableMessages.VisibleRow(session, saved);
            if (row != 0)
            {
                table = saved.TableId;
                column = saved.Column;
                source = channel.Source.Value;
            }
            else
            {
                table = column = null;
                source = SelectionSource.Opened;
                session = null;
                foreach (var part in parts)
                {
                    var candidate = sessionOf(part.Schema.TableId);
                    if (candidate == null || part.WhyNoRows != null || candidate.Headers.Count == 0) continue;
                    row = candidate.Rows.FirstOrDefault(r => candidate.SheetRowOf(r) > 0);
                    if (row == 0) continue;
                    session = candidate;
                    table = part.Schema.TableId;
                    column = session.Headers.First();
                    break;
                }
            }
            Follow(session);
            Publish();
        }

        // A draft row can have a table before it has a saved row or a PageSelection.
        // Only use a table that still belongs to the page on screen.
        internal string CurrentTableName
        {
            get
            {
                if (frame.PageDue) return null;
                if (frame.PageBody is ResultsBody results)
                    return results.Copy ?? results.Blocks.First(block => block.Table != null).Table.Name;
                var parts = TablesView.PartsOf(frame.PageBody);
                if (parts == null) return null;
                var selected = parts.FirstOrDefault(part => part.Schema.TableId == table);
                return (selected ?? parts[0]).Schema.DefaultName;
            }
        }

        // A new row has a session id even before it has a place in the project.
        internal bool RowBlocked => followed != null && followed.CellsOf(row).Any(cell =>
            cell.State == CellState.Refused || cell.State == CellState.Waiting);

        internal void Select(PageMessage message)
        {
            if (owner == null || message.Text("page") != WindowFrame.PlaceOf(owner.Project.Key, page)) return;
            string name = message.Text("table");
            bool chosen = (message.Has("here") && message.Flag("here")) || (message.Has("went") && message.Flag("went"));
            if (!chosen && name != table) return;
            var session = sessionOf(name);
            if (session == null) return;
            int line = message.Number("row");
            string header = message.Text("column");
            if (chosen || line != row || header != column) source = SelectionSource.Page;
            table = name;
            row = line;
            column = header;
            Follow(session);
            Publish();
            if (message.Has("fault") && message.Flag("fault") && frame.PageBody is RecordBody record &&
                record.FaultsTab != null && owner.Pages.Content.Page(page)?.Selection.Current?.Column == column)
            {
                bool Matches(EntityRef subject) => TableEntities.TryRead(subject, out var id, out _, out var field)
                    && id == table && field != null && record.Table.Schema.FindColumn(field)?.Header == column;
                // Prefer a card that leads here, keeping the list's order within each group.
                var findings = FindingRows.Ordered(owner.Project.Findings.Current).Where(f => f.Severity != Severity.Info);
                var match = findings.FirstOrDefault(f => Matches(f.Subjects.FirstOrDefault()))
                    ?? findings.FirstOrDefault(f => f.Subjects.Any(Matches));
                if (match != null) AtFinding?.Invoke(owner, match);
            }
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
                && (followed.Headers.Contains(column) || IsFixedSetting()) && followed.Rows.Contains(row)
                && owner.Project.Edits.Current.Tables.TryGetValue(table, out var snapshot))
            {
                int sheet = followed.SheetRowOf(row);
                var current = snapshot.Rows.FirstOrDefault(r => r.SheetRow == sheet);
                if (current != null) selected = new PageSelection(table, current.Key, sheet, column);
                else if (followed.Part.KeepsRow && snapshot.Rows.Count == 0)
                    selected = new PageSelection(table, null, snapshot.HeaderRow + 1, column);
            }
            owner.Pages.Content.Page(page)?.Selection.Select(selected, source);
        }

        // A fixed record row has no table column. Only an id offered on this record can stand in for one in Help.
        private bool IsFixedSetting() => frame.PageBody is RecordBody record && record.Table.Schema.TableId == table &&
            record.Topics.Any(t => t.Settings.Any(s => s.Row.IsFixed && s.Id == column));

        private void Going(FrameProject project, PagePlace place) => Go(project, place);

        internal event Action<FrameProject, Finding> AtFinding;

        // Whether the cursor of the open page stands in the row of this place.
        internal bool IsAt(FrameProject project, PagePlace place) =>
            project == owner && page == place.PageOrTabId && owner.Pages.Content.Page(page)?.Selection.Current is PageSelection cell &&
            cell.Key != null && TableEntities.Row(cell.TableId, cell.Key).Equals(place.Entity);

        // Detached: the press came from a tab in a window of its own, so the main window shows its project first.
        internal TableGoTo Go(FrameProject project, PagePlace place, bool stay = false, bool detached = false, Finding finding = null)
        {
            if (place == null) return TableGoTo.NotThisTable;
            if (frame.ProjectKey != project.Project.Key && !(detached && frame.Show(project.Project.Key))) return TableGoTo.NotThisTable;
            if (!frame.Open(project.Project.Key, place.PageOrTabId))
            {
                if (!frame.ShowTab(place.PageOrTabId)) return TableGoTo.NotThisTable;
                if (place.Finding != null) AtFinding?.Invoke(project, place.Finding);
                return TableGoTo.Shown;
            }
            if (!frame.BringUpToDate() || frame.ProjectKey != project.Project.Key || frame.PageId != place.PageOrTabId)
                return TableGoTo.NotThisTable;
            if (place.NewRowOf == null && place.Entity.IsEmpty) return TableGoTo.Shown;
            if (project != owner || page != place.PageOrTabId) return TableGoTo.NotThisTable;
            if (place.NewRowOf != null)
            {
                var add = sessionOf(place.NewRowOf);
                if (add == null || add.AddReason != null) return TableGoTo.Shown;
                var cells = new TableCells(add.Part, NumberFormatInfo.InvariantInfo);
                var first = add.Headers.FirstOrDefault(h => !cells.WorkedOut(h));
                if (first != null) Send(place.NewRowOf, 0, first, false);
                return TableGoTo.Shown;
            }
            if (!TableEntities.TryRead(place.Entity, out string name, out string key, out string header) ||
                !(sessionOf(name) is TableSession session) || !owner.Project.Edits.Current.Tables.TryGetValue(name, out var snapshot)) return TableGoTo.NotThisTable;
            int line;
            if (key == null)
            {
                line = session.Rows.FirstOrDefault();
                if (line == 0) return TableGoTo.Shown;
            }
            else
            {
                var requested = TableEntities.Row(name, key);
                var target = snapshot.Rows.FirstOrDefault(r => r.Key != null && TableEntities.Row(name, r.Key).Equals(requested));
                if (target == null) return TableGoTo.Gone;
                // A finding groups matching problems. Their sheet rows distinguish cells with the same key.
                if (finding != null && header != null)
                {
                    var problem = snapshot.Problems.FirstOrDefault(p => p.RuleId == finding.RuleId
                        && TableReading.KeyComparer.Equals(p.Key, key) && StringComparer.OrdinalIgnoreCase.Equals(p.Header, header));
                    if (problem != null && problem.SheetRow != target.SheetRow)
                        target = snapshot.Rows.FirstOrDefault(r => r.SheetRow == problem.SheetRow
                            && TableReading.KeyComparer.Equals(r.Key, key)) ?? target;
                }
                line = session.Rows.FirstOrDefault(i => session.SheetRowOf(i) == target.SheetRow);
                if (line == 0) return TableGoTo.Hidden;
            }
            string to = header ?? (table == name ? column : null);
            Send(name, line, session.Headers.Contains(to) ? to : session.Headers.First(), stay);
            return TableGoTo.Shown;
        }

        private void Send(string name, int line, string header, bool stay) =>
            send(frame.AnswerWithGo(GoMessage(WindowFrame.PlaceOf(owner.Project.Key, page), name, line, header, stay)));

        internal static JsonText GoMessage(string place, string name, int line, string header, bool stay) =>
            WebMessages.Message(WebMessages.Go).Add("page", place).Add("table", name).Add("row", line).Add("column", header).Add("stay", stay);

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
