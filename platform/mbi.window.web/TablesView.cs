using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.ExceptionServices;
using mbi.platform;
using mbi.platform.drawing.pdf;
using mbi.platform.editing;
using mbi.platform.modules;
using mbi.platform.projects;
using mbi.platform.window;
using mbi.window.pages;

namespace mbi.window.web
{
    /// <summary>The clipboard formats a window can supply for one paste.</summary>
    public interface IWindowClipboard
    {
        /// <summary>The displayed text, or null for a clipboard without text.</summary>
        string ReadText();

        /// <summary>Excel's optional XML for the text, reporting a failed second read separately.</summary>
        string ReadSpreadsheet(string text, out bool failed);
    }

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
            public IProductPages Pages;
            public readonly HashSet<int> Added = new HashSet<int>();
            public TableMessages Messages;
            public RecordMessages Record;
            // Whether the page's body has it, and whether the page has yet to get it whole.
            public bool InBody, Due;
            // The message of it that went last.
            public string Last;
            // Why nothing could be changed when its session was last told: no row has the id 0, so only the project's words change it.
            public string Off;
        }

        /// <summary>One page of one project, and its tables by their ids.</summary>
        private sealed class Place
        {
            public string Project, Name, PageId;
            // How often the user has gone on to another page since it was open. A step moves the window and not the user.
            public int Moves;
            // The choice over its tables that was told last.
            public string Chosen;
            public string[] Ids = new string[0];
            public readonly Dictionary<string, Table> Tables = new Dictionary<string, Table>();
        }

        // Each project's undo and redo, by its key.
        private readonly Dictionary<string, UndoSteps> histories = new Dictionary<string, UndoSteps>();
        private readonly IWindowClipboard clipboard;
        private readonly WindowFrame frame;
        private readonly Action<string> send;
        private readonly Action<Action> later;
        private readonly NumberFormatInfo separators;
        private readonly EditNumbers numbers = new EditNumbers();
        private readonly List<Place> places = new List<Place>();
        // The page that is open, and those before it that the browser may still show and name: it has named no later one yet.
        private Place open;
        private readonly List<Place> left = new List<Place>();
        private readonly Dictionary<int, (string Project, Action<string> Ended)> finishing =
            new Dictionary<int, (string, Action<string>)>();
        private int turn;
        private bool reload, disposed, wasTyping;
        private bool sweeping;
        // Whether the page has tables, which it keeps until it gets others or is told to take them away.
        private bool drawn;
        private Table recordTable;
        private RecordMessages record;
        private string lastRecord;
        // Whether a page that was loaded again has yet to hear the highest edit number, from which it counts on.
        private bool uncounted;
        // The table that takes what the page sent, and what the others tell meanwhile: that goes after its answer.
        private Table taking;
        // A block or typed value whose refusal needs a page answer because its table is gone.
        private bool late;
        private int? answeringStep;
        private readonly HashSet<int> visited = new HashSet<int>();
        private Table typing;
        private int cursor, told;
        private bool appeared;
        private readonly List<string> after = new List<string>();

        /// <param name="frame">Tells which page is open, and gives its body.</param>
        /// <param name="send">Sends a message to the page.</param>
        /// <param name="later">Runs something on the window's thread after what runs now.</param>
        /// <param name="separators">The user's separators.</param>
        /// <param name="clipboard">The window's clipboard, or null for an empty clipboard.</param>
        /// <param name="font">The window font for pages with sketches.</param>
        internal TablesView(WindowFrame frame, Action<string> send, Action<Action> later, NumberFormatInfo separators, IWindowClipboard clipboard = null, TrueTypeFont font = null)
        {
            this.font = font;
            this.clipboard = clipboard;
            this.frame = frame ?? throw new ArgumentNullException(nameof(frame));
            this.send = send ?? throw new ArgumentNullException(nameof(send));
            this.later = later ?? throw new ArgumentNullException(nameof(later));
            this.separators = separators;
            frame.Pressing += EndTyping;
            frame.Settled += Settled;
            frame.BodyShown += Shown;
            frame.PartShown += ShowTopic;
        }

        /// <summary>How many tables have a session.</summary>
        internal int Sessions => places.Sum(place => place.Tables.Count);

        private IEnumerable<TableSession> SessionsOf(string project) => places.Where(p => p.Project == project)
            .SelectMany(p => p.Tables.Values).Select(t => t.Session);

        /// <summary>Whether any page of this project holds user input outside its tables.</summary>
        internal bool IsTyping(string project) => SessionsOf(project).Any(session => session.IsTyping);

        /// <summary>The open project began or stopped holding input outside its tables.</summary>
        internal event Action TypingChanged;

        private void TellTyping()
        {
            if (disposed || taking != null || TypingChanged == null) return;
            bool now = IsTyping(frame.ProjectKey);
            if (wasTyping == now) return;
            wasTyping = now;
            TypingChanged();
        }

        private string Reason(string project)
        {
            foreach (TableSession session in SessionsOf(project))
            {
                string reason = session.WhyNotFinished;
                if (reason != null) return session.Part.Schema.Layout.SheetName + ": " + reason;
            }
            return null;
        }

        internal bool GoToTyping(OpenProject project)
        {
            if (disposed) return false;
            foreach (Place place in places.Where(p => p.Project == project.Key))
                foreach (Table table in place.Tables.Values)
                {
                    var cell = table.Session.Unfinished;
                    if (cell.HasValue) return Reveal(project, place, table, cell.Value.Row, cell.Value.Header);
                }
            return false;
        }

        private bool Reveal(OpenProject project, Place place, Table table, int row, string header)
        {
            TableSession session = table.Session;
            string id = session.Part.Schema.TableId;
            if (!frame.Open(project.Key, place.PageId) || !frame.BringUpToDate() || open != place) return false;
            bool Visible() => SessionOf(id) == session && (session.Rows.Contains(row) || session.Open?.Row == row);
            if (!Visible())
            {
                int sheet = session.SheetRowOf(row);
                if (sheet != 0)
                {
                    if (!project.Edits.Current.Tables.TryGetValue(id, out TableSnapshot snapshot)) return false;
                    var saved = snapshot.Rows.FirstOrDefault(r => r.SheetRow == sheet);
                    if (saved == null) return false;
                    table.Pages.PlaceOf(id, saved);
                }
                else
                {
                    var choice = (frame.PageBody as TablesBody)?.Choice;
                    string began = session.DraftChoiceOf(row);
                    var item = choice?.Items.FirstOrDefault(i => string.Equals(i.Text, began, StringComparison.OrdinalIgnoreCase));
                    if (item == null) return false;
                    choice.Choose(item.Text);
                }
                if (!frame.BringUpToDate() || open != place || !Visible()) return false;
            }
            send(PageSelections.GoMessage(place.Name, id, row, header, false).ToString());
            return true;
        }

        /// <summary>Finish the cell before checking all pages of the project for unfinished input.</summary>
        internal void Finish(string project, Action<string> ended)
        {
            if (disposed) return;
            if (!(open?.Project == project && open.Ids.Length > 0) && !left.Any(p => p.Project == project && p.Ids.Length > 0))
            {
                ended(Reason(project));
                return;
            }
            finishing.Add(++turn, (project, ended));
            if (!reload) Ask(turn);
        }

        private void Ask(int number) => send(WebMessages.Message(WebMessages.Finish).Add("turn", number).ToString());

        private FrameAnswer Finished(int number)
        {
            if (!finishing.TryGetValue(number, out var pending)) return FrameAnswer.Dropped;
            finishing.Remove(number);
            pending.Ended(Reason(pending.Project));
            return FrameAnswer.Done;
        }

        private void ResumeFinishing()
        {
            if (!reload) return;
            reload = false;
            FinishPending(finishing.Keys, true);
        }

        // A callback can remove another turn, close the window or throw. Give every remaining turn its answer.
        private void FinishPending(IEnumerable<int> turns, bool restarting)
        {
            ExceptionDispatchInfo first = null;
            foreach (int number in turns.ToArray())
            {
                if (!finishing.TryGetValue(number, out var pending)) continue;
                try
                {
                    if (restarting && open?.Project == pending.Project && drawn) Ask(number);
                    else Finished(number);
                }
                catch (Exception problem)
                {
                    if (first == null) first = ExceptionDispatchInfo.Capture(problem);
                }
            }
            if (first != null) later(first.Throw);
        }

        /// <summary>The session of a table that the open page shows, or null.</summary>
        internal TableSession SessionOf(string table) =>
            table != null && open != null && open.Tables.TryGetValue(table, out Table shown) && shown.InBody ? shown.Session : null;

        /// <summary>The tables of a page's body, a record's one among them; null for a body with none.</summary>
        internal static IReadOnlyList<TablePart> PartsOf(PageData data)
        {
            if (data is TablesBody tables) return tables.Tables;
            if (data is RecordBody record) return new[] { record.Table.KeepingRow() };
            return null;
        }

        private readonly TrueTypeFont font;
        private TablesBody sketchBody;
        private TableSketch picture;
        private string lastSketch;

        private void ShowSketch(bool changed = false)
        {
            bool visible = picture != null && !frame.InSight(picture.Tab);
            if (!changed && visible == (lastSketch != null)) return;
            JsonText sketch = null;
            if (visible)
            {
                var links = new List<JsonText>();
                foreach (var link in picture.Links)
                {
                    var cell = link.Value;
                    int row = TableMessages.VisibleRow(SessionOf(cell.TableId), cell);
                    if (row == 0) continue;
                    links.Add(new JsonText().Add("entity", link.Key.ToString()).Add("table", cell.TableId)
                        .Add("row", row).Add("column", cell.Column));
                }
                sketch = new JsonText().Add("caption", picture.Caption).Add("says", picture.Says).Add("links", links)
                    .Add("svg", FactsView.Svg(picture.Scene, picture.Width, picture.Height, font, picture.Print));
            }
            string text = sketch?.ToString();
            if (lastSketch == text) return;
            lastSketch = text;
            send(WebMessages.Message(WebMessages.Sketch).Object("sketch", sketch).ToString());
        }

        private void Settled()
        {
            string project = frame.ProjectKey;
            string name = project == null || frame.PageId == null ? null : WindowFrame.PlaceOf(project, frame.PageId);
            if (open?.Name != name)
            {
                Turn(project, name);
                // The picture belongs to the page just left: it never stands over the next one's tables.
                sketchBody = null;
                picture = null;
                ShowSketch();
            }
            // A changed body needs its new sessions first. A tab change alone only changes the picture.
            if (!(frame.PageBody is TablesBody))
            {
                sketchBody = null;
                picture = null;
            }
            if (sketchBody == (frame.PageBody as TablesBody)) ShowSketch();
            // A row that is not shown can go and take the last typed text with it, and no session tells of it.
            LetGoOfKept();
            FollowReadOnly();
            TellTyping();
            bool count = uncounted && numbers.Highest > 0;
            uncounted = false;
            // Its tables tell the number.
            if (PartsOf(frame.PageBody) != null)
            {
                // An answered question is a step of undo that no table tells of.
                if (record != null && !recordTable.Due) SendRecord();
                return;
            }
            ShowRecord(null, null);
            if (count) send(WebMessages.Message(WebMessages.Answer).Add("edit", numbers.Highest).Add("page", string.Empty).ToString());
            EndTyping();
            if (drawn && !(frame.PageBody is ResultsBody)) send(WebMessages.WordsText(string.Empty));
            drawn = false;
            ResumeFinishing();
            if (open == null) return;
            // The page shows no table now: none of them speaks until a body has them again, and then they go whole.
            open.Ids = new string[0];
            foreach (Table table in open.Tables.Values) table.InBody = false;
        }

        /// <summary>Refreshes each session when the project's write access changes.</summary>
        internal void FollowReadOnly()
        {
            foreach (Place place in places)
                foreach (Table table in place.Tables.Values)
                {
                    // Told only of a change: it works out every column again, and one with a fault would keep the next page away.
                    string off = table.Session.DeleteReason(0);
                    if (off == table.Off) continue;
                    table.Off = off;
                    table.Session.FollowReadOnly();
                }
        }

        private void Turn(string project, string name)
        {
            ShowRecord(null, null);
            EndTyping();
            if (open != null)
            {
                foreach (Table table in open.Tables.Values) table.Session.SelectRow(0);
                open.Moves = 0;
                left.Add(open);
            }
            open = name == null ? null : places.Find(place => place.Name == name);
            if (name != null && open == null) places.Add(open = new Place { Project = project, Name = name, PageId = frame.PageId });
            left.Remove(open);
            // A page with no table names none, so one that was left goes once the user has gone on twice.
            if (!answeringStep.HasValue)
            {
                foreach (Place place in left) place.Moves++;
                foreach (Place place in left.Where(place => place.Moves > 1).ToList())
                {
                    left.Remove(place);
                    LetGo(place);
                }
            }
            foreach (Table table in open?.Tables.Values ?? Enumerable.Empty<Table>()) Anew(open, table);
        }

        private void LetGoOfLeft()
        {
            Place[] before = left.ToArray();
            left.Clear();
            foreach (Place place in before) LetGo(place);
        }

        private void Shown(FrameProject project, string id, PageData data)
        {
            if (open?.Name != WindowFrame.PlaceOf(project.Project.Key, id)) return;
            if (data is RecordBody recordBody)
                frame.TakeParts(open.Name, recordBody.Topics.Select(t => t.Id).ToArray(), recordBody.Opening);
            else frame.TakeParts(open.Name, Array.Empty<string>(), null);
            Follow(project);
            var parts = PartsOf(data);
            if (parts == null) return;
            var choice = (data as TablesBody)?.Choice;

            Place place = open;
            string[] ids = parts.Select(part => part.Schema.TableId).ToArray();
            bool other = !ids.SequenceEqual(place.Ids);
            place.Ids = ids;
            // Where the chosen one has another name, the one before is not among the choices any more.
            string was = place.Chosen;
            place.Chosen = choice?.Chosen;
            bool chosen = was != place.Chosen && choice?.Items.Any(item => item.Text == was) == true;
            foreach (KeyValuePair<string, Table> pair in place.Tables)
            {
                pair.Value.InBody = ids.Contains(pair.Key);
                if (!pair.Value.InBody || chosen) pair.Value.Session.SelectRow(0);
                if (!pair.Value.InBody && typing == pair.Value) EndTyping();
                // Each message names all the page's tables.
                if (other && pair.Value.InBody) Anew(place, pair.Value);
            }
            foreach (TablePart part in parts)
            {
                bool known = place.Tables.TryGetValue(part.Schema.TableId, out Table table);
                if (!known) table = Create(project, place, part);
                // Keep the record with its session for edits still coming from a page just left.
                table.Record = data is RecordBody body
                    ? new RecordMessages(place.Name, place.Project, place.PageId, body, table.Session, project.Project.Edits, separators)
                    : null;
                ShowRecord(table.Record == null ? null : table, table.Record);
                if (known) table.Session.Take(part, chosen, !answeringStep.HasValue);
                if (open != place) return;
                if (table.Due) Send(table, table.Messages.Whole());
                else if (table == recordTable) SendRecord();
            }
            sketchBody = data as TablesBody;
            picture = sketchBody?.Sketch?.Invoke();
            ShowSketch(changed: true);
            ResumeFinishing();
        }

        internal void Follow(FrameProject owner)
        {
            IProject project = owner.Project;
            string key = project.Key;
            if (histories.ContainsKey(key)) return;
            var steps = new UndoSteps(project.Edits, numbers, () => project.ReadOnlyReason,
                () => places.Any(p => p.Project == key && p.Tables.Values.Any(t => t.Session.HasLater)), later);
            histories.Add(key, steps);
            steps.Answered += (sender, answer) =>
            {
                if (open?.Project == key) Answer(owner, answer);
            };
        }

        private void Answer(FrameProject owner, UndoAnswer answer)
        {
            EditService edits = owner.Project.Edits;
            string words = answer.Words;
            string go = null;
            if (answer.Place.HasValue && TableEntities.TryRead(answer.Place.Value, out string id, out string key, out string header))
            {
                bool shown = Locate(id, key, header, answer, out go);
                if (!shown && answeringStep == answer.Number)
                {
                    RowSnapshot row = answer.Removed;
                    if (row == null && edits.Current.Tables.TryGetValue(id, out TableSnapshot table))
                        row = answer.Row != null ? table.Rows.FirstOrDefault(r => r.SheetRow == answer.Row.SheetRow)
                            : header != null && table.Rows.Count == 1 ? table.Rows[0] : null;
                    Place before = open;
                    PagePlace target = owner.Pages.PlaceOf(id, row);
                    // Asked, the product can close the project.
                    if (open?.Project != before.Project) return;
                    if (target != null && frame.ProjectKey == before.Project && frame.Open(before.Project, target.PageOrTabId))
                    {
                        if (!frame.BringUpToDate() || open?.Project != before.Project) return;
                        shown = Locate(id, key, header, answer, out go) || open != before;
                    }
                }
                if (!shown)
                {
                    // The list is the project's, so this window may never have shown the table.
                    string elsewhere = string.Format(CultureInfo.CurrentCulture, new TableEditorWords().ChangeElsewhere, edits.SheetNameOf(id));
                    words = words == null ? elsewhere : words + " " + elsewhere;
                }
            }
            Place place = open;
            JsonText message = PageAnswer(answer.Number.Value, answer.Became);
            if (words != null) message.Add("says", words);
            // Its tables could not be read back, so the page shows those rows until they are.
            if (answer.Gone.Count > 0) message.Add("goes", true);
            send(message.ToString());
            // Told of the answer, a listener can close the project.
            if (go != null && open == place) send(go);
        }

        private bool Locate(string id, string key, string header, UndoAnswer answer, out string go)
        {
            go = null;
            if (!open.Tables.TryGetValue(id, out Table table) || !table.InBody) return false;
            TableSession session = table.Session;
            if (answer.Removed != null)
            {
                TablePart part = session.Part;
                if (part.Shows != null && !part.Shows(part.Schema.Columns.ToDictionary(c => c.Header,
                    c => answer.Removed[c.Header], StringComparer.OrdinalIgnoreCase))) return false;
                go = table.Messages.Go(0, string.Empty, answer.Number);
                return true;
            }
            if (key == null && header == null) return true;
            int row = answer.Row != null ? session.RowId(answer.Row) :
                session.Part.Schema.KeyHeaders.Count == 0 ? session.Rows.FirstOrDefault() : 0;
            if (row == 0) return false;
            go = table.Messages.Go(row, header, answer.Number, table.Record?.ChangedLine(row, header, answer.Previous));
            return true;
        }

        // An answer for the page itself, whatever tables it shows.
        private JsonText PageAnswer(int edit, CellState? became)
        {
            JsonText message = WebMessages.Message(WebMessages.Answer).Add("edit", edit).Add("page", open.Name);
            return became == CellState.Refused ? message.Add("state", "refused") : message;
        }

        private Table Create(FrameProject project, Place place, TablePart part)
        {
            var table = new Table { InBody = true, Pages = project.Pages, Session = new TableSession(project.Project.Edits, part, numbers, separators, project.Project.Findings, later, () => project.Project.ReadOnlyReason) };
            table.Off = table.Session.DeleteReason(0);
            Anew(place, table);
            table.Session.Moved += (sender, args) => CheckLater(table);
            table.Session.Answered += (sender, answer) =>
            {
                CheckLater(table);
                if (place == open && table.InBody)
                    foreach (string text in table.Messages.Texts(answer)) Send(table, text);
                else if (late && taking == table && open != null && answer.Number.HasValue && answer.Became == CellState.Refused)
                    // Its cell is not on the page any more, and nothing was done: only the page can say so.
                    send(PageAnswer(answer.Number.Value, answer.Became).Add("says", answer.Reason).ToString());
                else if (place != open && !left.Contains(place)) Sweep();
            };
            place.Tables.Add(part.Schema.TableId, table);
            return table;
        }

        private static void Anew(Place place, Table table)
        {
            table.Messages = new TableMessages(place.Name, place.Ids, table.Session)
            {
                Cursor = () => table.Pages.Content.Page(place.PageId)?.Selection.Current
            };
            table.Due = true;
            table.Last = null;
        }

        private void ShowRecord(Table table, RecordMessages messages)
        {
            if (recordTable != table) lastRecord = null;
            if (record != null) record.Edits.ModelChanged -= HistoryChanged;
            recordTable = table;
            record = messages;
            if (record != null) record.Edits.ModelChanged += HistoryChanged;
        }

        // Another page can change the history without changing this row. Let the session answer first.
        private void HistoryChanged(object sender, ModelChange change)
        {
            var current = record;
            later(() =>
            {
                if (current != null && record == current && !recordTable.Due) SendRecord();
            });
        }

        private void ShowTopic(string page, string topic) =>
            send(WebMessages.Message(WebMessages.Topic).Add("page", page).Add("topic", topic).ToString());

        private void SendRecord()
        {
            // The page knows which topic it opened: that alone is nothing new.
            string text = record.Whole(string.Empty);
            if (text == lastRecord) return;
            lastRecord = text;
            Deliver(recordTable, record.Whole(frame.PartOf(open.Name)));
        }

        private void Send(Table table, string text)
        {
            table.Due = false;
            // A product makes a new part at each reading, which may say nothing new.
            if (text == table.Last) return;
            table.Last = text;
            bool whole = table == recordTable && text.StartsWith("{\"t\":\"table\"", StringComparison.Ordinal);
            if (whole)
            {
                SendRecord();
                if (table != recordTable) return;
            }
            drawn = true;
            Deliver(table, text);
            if (!whole && table == recordTable) SendRecord();
        }

        private void Deliver(Table table, string text)
        {
            if (taking == null || taking == table) send(text);
            else after.Add(text);
        }

        // Lets go of a page's sessions but those that hold something typed. Never inside their own event.
        private void LetGo(Place place)
        {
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
            foreach (Place place in places.Where(place => place != open && !left.Contains(place)).ToList()) LetGo(place);
        }

        /// <summary>Takes what the page sends of its tables.</summary>
        /// <exception cref="PageMessageException">A field is missing or invalid, or the table has no such column.</exception>
        internal FrameAnswer Receive(PageMessage message)
        {
            if (message.Name == WebMessages.Finished) return Finished(message.Number("turn"));
            if (message.Name == WebMessages.Topic)
                return frame.BringUpToDate() && !frame.PageDue && record != null && open.Name == message.Text("page") &&
                    record.TableId == message.Text("table") && frame.OpenPart(message.Text("topic"))
                    ? FrameAnswer.Done : FrameAnswer.Dropped;
            bool cursor = message.Name == WebMessages.Select;
            bool step = message.Name == WebMessages.Undo || message.Name == WebMessages.Redo;
            bool block = TableMessages.IsBlock(message.Name);
            bool typingValue = message.Name == WebMessages.Typed || message.Name == WebMessages.Switch;
            if (!cursor && !step && !block && !typingValue && message.Name != WebMessages.Draft &&
                message.Name != WebMessages.Add && message.Name != WebMessages.Delete) return FrameAnswer.NotMine;

            string name = message.Text("page");
            // A choice takes effect before its tables arrive. Refresh before the session captures the
            // choice for a new row. Rows already begun keep their own part and saved rows keep their id:
            // a block that begins in one belongs to its choice, with the rows that it adds.
            if (open?.Name == name && frame.ProjectKey == open.Project && frame.PageId == open.PageId &&
                (message.Name == WebMessages.Add ||
                 (message.Name == WebMessages.Paste || message.Name == WebMessages.Fill) && message.Has("rows") && message.Text("rows").StartsWith("-", StringComparison.Ordinal) ||
                 (message.Name == WebMessages.Typed || message.Name == WebMessages.Draft) && message.Number("row") < 0))
                frame.BringUpToDate();
            // The page has moved on, and its messages come in order: nothing that names a page before comes any more.
            if (open?.Name == name) LetGoOfLeft();
            if (step)
            {
                // Sent from a page of the project with no table, or from one that has been left and that the browser still showed.
                if (open != null && (name.Length == 0 ? message.Text("project") == open.Project : left.Any(before => before.Project == open.Project && before.Name == name))) name = open.Name;
                if (open?.Name != name || !histories.TryGetValue(open.Project, out UndoSteps steps)) return FrameAnswer.Dropped;
                int edit = message.Number("edit");
                string project = open.Project;
                // A choice or a page that was taken just before and is yet to be shown would come over the place of this step.
                if (frame.ProjectKey != project) return FrameAnswer.Dropped;
                frame.BringUpToDate();
                if (frame.ProjectKey != project || open?.Project != project) return FrameAnswer.Dropped;
                // Told of a sign, a listener can close the project or the window: the lists change then, and the step does nothing.
                foreach (Table each in places.Where(p => p.Project == project).SelectMany(p => p.Tables.Values).ToList())
                    each.Session.ForgetRefusedBlock();
                answeringStep = edit;
                try
                {
                    if (message.Name == WebMessages.Undo) steps.Undo(edit);
                    else steps.Redo(edit);
                }
                finally { answeringStep = null; }
                CheckTyping();
                return FrameAnswer.Done;
            }
            Place place = open?.Name == name ? open : left.Find(before => before.Name == name);
            if (place == null || !place.Tables.TryGetValue(message.Text("table"), out Table table)) return FrameAnswer.Dropped;
            // The page has yet to get this table whole, so it cannot have asked for this. One that left it had the rows and cells it
            // names: what was on its way then is done, as for a typed value.
            if (block && place == open && table.Due) return FrameAnswer.Dropped;
            if (cursor)
            {
                int row = message.Number("row");
                message.Text("column");
                bool here;
                try { here = message.Flag("here"); }
                catch (PageMessageException) { here = false; } // Older pages omit it.
                numbers.ReceiveRow(row);
                if (place == open && table.InBody) Select(table, row, here);
                return FrameAnswer.Done;
            }

            // A value is taken also while a job runs, unlike a press: it would be lost.
            late = block && (place != open || !table.InBody) ||
                typingValue && place == open && !table.InBody;
            if (!Take(table, message, out int added)) return FrameAnswer.Dropped;
            if (added != 0 && place == open && table.InBody)
            {
                table.Added.Add(added);
                string go = table.Messages.Go(added);
                if (go != null) send(go);
            }
            CheckTyping();
            return FrameAnswer.Done;
        }

        private void Select(Table table, int row, bool here)
        {
            // The typing banner only follows a first visit. Clear needs the cursor on every visit.
            if (here)
                foreach (Table other in open.Tables.Values)
                    if (other != table) other.Session.SelectRow(0);
            table.Session.SelectRow(here ? row : 0);
            if (!here)
            {
                if (typing == table) EndTyping();
                return;
            }
            if (typing == table && cursor == row) return;
            EndTyping();
            if (row < 0 ? !visited.Add(row) : !table.Added.Remove(row)) return;
            typing = table;
            cursor = row;
            CheckTyping();
        }

        // During Receive the check follows the answer. A retry or reload has no Receive to return to.
        private void CheckLater(Table table)
        {
            TellTyping();
            if (typing == table && taking == null) later(CheckTyping);
        }

        private void CheckTyping()
        {
            TellTyping();
            if (typing == null) return;
            TableSession session = typing.Session;
            if (!session.States.ContainsKey(cursor))
            {
                // A new-row line is selected before its first edit creates a session row.
                if (appeared || cursor > 0) EndTyping();
                return;
            }
            appeared = true;
            int sheet = session.SheetRowOf(cursor);
            if (sheet == told) return;
            told = sheet;
            typing.Pages.Typing(sheet == 0 ? null : new TypedRow(session.Part.Schema.TableId, sheet));
        }

        private void EndTyping()
        {
            Table previous = typing;
            typing = null;
            appeared = false;
            if (told == 0) return;
            told = 0;
            previous.Pages.Typing(null);
        }

        // The service tells the other tables of an edit before the edit is answered, and the page gets the answer first.
        private bool Take(Table table, PageMessage message, out int added)
        {
            taking = table;
            try
            {
                if (message.Name == WebMessages.Switch)
                {
                    added = 0;
                    if (table.Record?.Switch(message) == true) return true;
                    send(WebMessages.Message(WebMessages.Answer).Add("id", message.Text("table"))
                        .Add("edit", message.Number("edit")).Add("cells", new JsonText[0]).ToString());
                    return false;
                }
                return table.Messages.Take(message, out added, clipboard, late);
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
            picture = null;
            lastSketch = null;
            lastRecord = null;
            reload = true;
            drawn = false;
            uncounted = true;
            // The page before the restart is gone, and all it sent has come by now.
            LetGoOfLeft();
            foreach (Table table in open?.Tables.Values ?? Enumerable.Empty<Table>()) Anew(open, table);
        }

        /// <summary>Lets go of all sessions of a project. Whoever closes it calls this before <see cref="WindowFrame.Remove"/>.</summary>
        internal void Remove(string project)
        {
            if (open?.Project == project) ShowRecord(null, null);
            if (open?.Project == project) EndTyping();
            if (histories.TryGetValue(project, out UndoSteps steps))
            {
                steps.Dispose();
                histories.Remove(project);
            }
            foreach (Place place in places.Where(place => place.Project == project).ToList()) Close(place);
            if (open?.Project == project) open = null;
            left.RemoveAll(place => place.Project == project);
            FinishPending(finishing.Where(pair => pair.Value.Project == project).Select(pair => pair.Key), false);
            TellTyping();
        }

        private void Close(Place place)
        {
            foreach (Table table in place.Tables.Values) table.Session.Dispose();
            places.Remove(place);
        }

        /// <summary>Lets go of every session. An edit that waits is still written, and nothing is told of it.</summary>
        public void Dispose()
        {
            ShowRecord(null, null);
            disposed = true;
            finishing.Clear();
            TypingChanged = null;
            frame.Pressing -= EndTyping;
            EndTyping();
            frame.Settled -= Settled;
            frame.BodyShown -= Shown;
            frame.PartShown -= ShowTopic;
            foreach (UndoSteps steps in histories.Values) steps.Dispose();
            histories.Clear();
            foreach (Place place in places.ToList()) Close(place);
            left.Clear();
            open = null;
        }
    }
}
