using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.window.pages;

namespace mbi.window.web
{
    /// <summary>
    /// The tables of the window's open page (#2216): each has its session, what the user types reaches the right one, and what a
    /// session tells goes to the page. A page that was left takes what was still on its way to it, and a session that holds something
    /// typed stays until that has ended. The caller runs it on the window's thread, where the projects' signals and their findings'
    /// must come too.
    /// </summary>
    internal sealed class TablesView : IDisposable
    {
        private sealed class Table
        {
            public TableSession Session;
            public TableMessages Messages;
            // Whether the page's body has it, and whether the page has yet to get it whole.
            public bool InBody, Due;
            // The message of it that went last.
            public string Last;
        }

        /// <summary>One page of one project, and its tables by their ids.</summary>
        private sealed class Place
        {
            public string Project, Name;
            public string[] Ids = new string[0];
            public readonly Dictionary<string, Table> Tables = new Dictionary<string, Table>();
        }

        private readonly WindowFrame frame;
        private readonly Action<string> send;
        private readonly Action<Action> later;
        private readonly NumberFormatInfo separators;
        private readonly EditNumbers numbers = new EditNumbers();
        private readonly List<Place> places = new List<Place>();
        // The page that is open, and the one before it while messages that name it can still come.
        private Place open, left;
        private bool sweeping;
        // Whether the page has tables, which it keeps until it gets others or is told to take them away.
        private bool drawn;
        // The table that takes what the page sent, and what the others tell meanwhile: that goes after its answer.
        private Table taking;
        private readonly List<string> after = new List<string>();

        /// <param name="frame">Tells which page is open, and gives its body.</param>
        /// <param name="send">Sends a message to the page.</param>
        /// <param name="later">Runs something on the window's thread after what runs now.</param>
        /// <param name="separators">The user's separators.</param>
        internal TablesView(WindowFrame frame, Action<string> send, Action<Action> later, NumberFormatInfo separators)
        {
            this.frame = frame ?? throw new ArgumentNullException(nameof(frame));
            this.send = send ?? throw new ArgumentNullException(nameof(send));
            this.later = later ?? throw new ArgumentNullException(nameof(later));
            this.separators = separators;
            frame.Settled += Settled;
            frame.BodyShown += Shown;
        }

        /// <summary>How many tables have a session.</summary>
        internal int Sessions => places.Sum(place => place.Tables.Count);

        private void Settled()
        {
            string project = frame.ProjectKey;
            string name = project == null || frame.PageId == null ? null : WindowFrame.PlaceOf(project, frame.PageId);
            if (open?.Name != name) Turn(project, name);
            // A row that is not shown can go and take the last typed text with it, and no session tells of it.
            LetGoOfKept();
            if (frame.PageBody is TablesBody) return;
            if (drawn) send(WebMessages.WordsText(string.Empty));
            drawn = false;
            if (open == null) return;
            // The page shows no table now: none of them speaks until a body has them again, and then they go whole.
            open.Ids = new string[0];
            foreach (Table table in open.Tables.Values) table.InBody = false;
        }

        private void Turn(string project, string name)
        {
            Place before = left;
            left = open;
            open = name == null ? null : places.Find(place => place.Name == name);
            if (name != null && open == null) places.Add(open = new Place { Project = project, Name = name });
            if (before != open) LetGo(before);
            foreach (Table table in open?.Tables.Values ?? Enumerable.Empty<Table>()) Anew(open, table);
        }

        private void Shown(FrameProject project, string id, PageData data)
        {
            if (!(data is TablesBody body) || open?.Name != WindowFrame.PlaceOf(project.Project.Key, id)) return;

            Place place = open;
            string[] ids = body.Tables.Select(part => part.Schema.TableId).ToArray();
            bool other = !ids.SequenceEqual(place.Ids);
            place.Ids = ids;
            foreach (KeyValuePair<string, Table> pair in place.Tables)
            {
                pair.Value.InBody = ids.Contains(pair.Key);
                // Each message names all the page's tables.
                if (other) Anew(place, pair.Value);
            }
            foreach (TablePart part in body.Tables)
            {
                if (place.Tables.TryGetValue(part.Schema.TableId, out Table table)) table.Session.Take(part);
                else table = Create(project, place, part);
                if (table.Due) Send(table, table.Messages.Whole());
            }
        }

        private Table Create(FrameProject project, Place place, TablePart part)
        {
            var table = new Table { InBody = true, Session = new TableSession(project.Project.Edits, part, numbers, separators, project.Project.Findings, later, () => project.Project.ReadOnlyReason) };
            Anew(place, table);
            table.Session.Answered += (sender, answer) =>
            {
                if (place == open && table.InBody)
                    foreach (string text in table.Messages.Texts(answer)) Send(table, text);
                else if (place != open && place != left) Sweep();
            };
            place.Tables.Add(part.Schema.TableId, table);
            return table;
        }

        private static void Anew(Place place, Table table)
        {
            table.Messages = new TableMessages(place.Name, place.Ids, table.Session);
            table.Due = true;
            table.Last = null;
        }

        private void Send(Table table, string text)
        {
            table.Due = false;
            // A product makes a new part at each reading, which may say nothing new.
            if (text == table.Last) return;
            table.Last = text;
            drawn = true;
            if (taking == null || taking == table) send(text);
            else after.Add(text);
        }

        // Lets go of a page's sessions but those that hold something typed. Never inside their own event.
        private void LetGo(Place place)
        {
            if (place == null) return;
            foreach (KeyValuePair<string, Table> pair in place.Tables.Where(pair => !pair.Value.Session.HoldsTyped).ToList())
            {
                pair.Value.Session.Dispose();
                place.Tables.Remove(pair.Key);
            }
            if (place.Tables.Count == 0) places.Remove(place);
        }

        // Something changed in a page that is not open: what it was kept for may have ended.
        private void Sweep()
        {
            if (sweeping) return;
            sweeping = true;
            later(() =>
            {
                sweeping = false;
                LetGoOfKept();
            });
        }

        private void LetGoOfKept()
        {
            foreach (Place place in places.Where(place => place != open && place != left).ToList()) LetGo(place);
        }

        /// <summary>Takes what the page sends of its tables.</summary>
        /// <exception cref="PageMessageException">A field is missing or invalid, or the table has no such column.</exception>
        internal FrameAnswer Receive(PageMessage message)
        {
            bool cursor = message.Name == WebMessages.Select;
            if (!cursor && message.Name != WebMessages.Typed && message.Name != WebMessages.Draft) return FrameAnswer.NotMine;

            string name = message.Text("page");
            if (open?.Name == name && left != null)
            {
                // The page has moved on, and its messages come in order: nothing that names the page before comes any more.
                Place before = left;
                left = null;
                LetGo(before);
            }
            Place place = open?.Name == name ? open : left?.Name == name ? left : null;
            // A value is taken also while a job runs, unlike a press: it would be lost.
            bool taken = place != null && (cursor ? place.Tables.Count > 0 : place.Tables.Values.Any(table => Take(table, message)));
            return taken ? FrameAnswer.Done : FrameAnswer.Dropped;
        }

        // The service tells the other tables of an edit before the edit is answered, and the page gets the answer first.
        private bool Take(Table table, PageMessage message)
        {
            taking = table;
            try
            {
                return table.Messages.Take(message);
            }
            finally
            {
                taking = null;
                string[] texts = after.ToArray();
                after.Clear();
                foreach (string text in texts) send(text);
            }
        }

        /// <summary>The page was loaded again and has no table: each goes whole at its next body, or before it with an answer.</summary>
        internal void Ready()
        {
            drawn = false;
            foreach (Table table in open?.Tables.Values ?? Enumerable.Empty<Table>()) Anew(open, table);
        }

        /// <summary>Lets go of all sessions of a project. Whoever closes it calls this before <see cref="WindowFrame.Remove"/>.</summary>
        internal void Remove(string project)
        {
            foreach (Place place in places.Where(place => place.Project == project).ToList()) Close(place);
            if (open?.Project == project) open = null;
            if (left?.Project == project) left = null;
        }

        private void Close(Place place)
        {
            foreach (Table table in place.Tables.Values) table.Session.Dispose();
            places.Remove(place);
        }

        /// <summary>Lets go of every session. An edit that waits is still written, and nothing is told of it.</summary>
        public void Dispose()
        {
            frame.Settled -= Settled;
            frame.BodyShown -= Shown;
            foreach (Place place in places.ToList()) Close(place);
            open = left = null;
        }
    }
}
