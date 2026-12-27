using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.projects;
using mbi.window.core;

namespace mbi.window.pages
{
    /// <summary>
    /// The banners of an open project about what another program did to its file (#1956, section 4.1): what came, which typed values it
    /// replaced, with the button that puts them back, and the questions that only the user can answer, one at a time.
    /// </summary>
    internal sealed class ProjectNotices
    {
        internal const string NewsId = "project.news", TakenId = "project.taken", QuestionId = "project.question", NoteId = "project.note.";

        private readonly OpenProject _project;
        private readonly Action<Action> _edit;
        private readonly Action _changed;
        private readonly JoinWords _words;
        private readonly List<JoinArrival> _arrivals = new List<JoinArrival>();
        private readonly List<JoinNote> _notes = new List<JoinNote>();
        private readonly List<Replaced> _replaced = new List<Replaced>();
        private ProjectQuestion _question;
        private bool _isHidden, _isReading;
        private IReadOnlyList<PageBanner> _banners = new PageBanner[0];

        // A typed value that another one replaced. Its row is followed by the window's own record of names, as the join follows it: another row can have
        // the name by now.
        private sealed class Replaced
        {
            internal string TableId, Then, Header;
            internal CellValue Here, There;

            // Null where no one row had the name: nothing can be written then, and only the user can say when it is seen to. The one row of a table with
            // no key needs none.
            internal WindowNames Names;
            internal bool IsOnlyRow;

            // Another value stands in its cell.
            internal bool IsSeenTo;
        }

        /// <summary>Follows a project.</summary>
        /// <param name="project">The project.</param>
        /// <param name="edit">Runs an answer of the user's, which changes the tables, once what is being typed is finished.</param>
        /// <param name="changed">Tells that the banners may be other ones.</param>
        internal ProjectNotices(OpenProject project, Action<Action> edit, Action changed)
        {
            _project = project;
            _edit = edit;
            _changed = changed;
            _words = new JoinWords(project.Product, "the file");
            project.Edits.ModelChanged += OnModelChanged;
        }

        /// <summary>The banners, as the last <see cref="Read"/> found them.</summary>
        internal IReadOnlyList<PageBanner> Banners => _banners;

        /// <summary>Whether something came since <see cref="Begin"/> that the user has to see: a typed value that is another one now, or a row to check.</summary>
        internal bool HasCome { get; private set; }

        /// <summary>A save begins. A question that was closed comes back with it, since the save writes it again.</summary>
        internal void Begin()
        {
            HasCome = false;
            _isHidden = false;
        }

        /// <summary>Takes in what a save brought, and says again what there is to say.</summary>
        internal void Read()
        {
            if (_isReading) return;
            _isReading = true;
            ProjectNews news = _project.TakeIn();
            _isReading = false;
            if (news != null)
            {
                foreach (JoinArrival arrival in news.Arrivals)
                {
                    // What came before it and is not closed yet is counted with it. A value that replaced a typed one has a banner of its own.
                    int told = news.Notes.Where(n => n.Kind == JoinNoteKind.CellsTaken).SelectMany(n => n.Cells).Count(c => c.TableId == arrival.TableId);
                    JoinArrival old = _arrivals.FirstOrDefault(a => a.TableId == arrival.TableId) ?? new JoinArrival(arrival.TableId, 0, 0, 0);
                    _arrivals.Remove(old);
                    var all = new JoinArrival(arrival.TableId, old.Added + arrival.Added, old.Deleted + arrival.Deleted, old.Changed + Math.Max(0, arrival.Changed - told));
                    if (all.Added + all.Deleted + all.Changed > 0) _arrivals.Add(all);
                }
                Tell(news.Notes);
            }
            _question = _project.Questions.FirstOrDefault();

            // The user has seen to one whose cell holds another value by now. A row that went can come back.
            List<(Replaced Value, RowSnapshot Row)> standing = Standing(_replaced);
            _replaced.RemoveAll(r => r.IsSeenTo);

            var banners = new List<PageBanner>();
            void Add(PageBanner banner)
            {
                // The one that is shown stays while it says the same: a press on it may be on its way.
                PageBanner shown = _banners.FirstOrDefault(b => b.Id == banner.Id && b.Text == banner.Text && b.Actions.Select(a => a.Label).SequenceEqual(banner.Actions.Select(a => a.Label)));
                banners.Add(shown ?? banner);
            }
            if (_question != null && !_isHidden) Add(Ask(_question));
            if (standing.Count > 0)
            {
                List<TakenValue> values = standing.Select(s => new TakenValue(s.Value.TableId, s.Row?.Key ?? s.Value.Then, s.Value.Header, s.Value.Here, s.Value.There)).ToList();
                Add(new PageBanner(TakenId, _words.Taken(values), BannerKind.Warning, !standing.Any(CanWrite) ? null : new[] { Button("project.use-typed", _words.Use(values), () =>
                {
                    // Those of now: another save can bring more until the typing is finished.
                    List<Replaced> shown = Standing(_replaced).Select(s => s.Value).ToList();
                    _edit(() => UseTyped(shown));
                }) }));
            }
            foreach (IGrouping<JoinNoteKind, JoinNote> kind in _notes.GroupBy(n => n.Kind)) Add(new PageBanner(NoteId + kind.Key, _words.Note(kind.ToList()), BannerKind.Warning));
            if (_arrivals.Count > 0) Add(new PageBanner(NewsId, _words.News(_arrivals)));
            _banners = banners;
        }

        /// <summary>The user closed a banner. A question is not answered by that.</summary>
        internal void Dismiss(string id)
        {
            if (id == NewsId) _arrivals.Clear();
            else if (id == TakenId) _replaced.Clear();
            else if (id == QuestionId) _isHidden = true;
            else _notes.RemoveAll(n => NoteId + n.Kind == id);
            Read();
        }

        private void OnModelChanged(object sender, ModelChange change)
        {
            if (_replaced.Count == 0) return;
            foreach (WindowNames names in _replaced.Select(r => r.Names).Where(n => n != null).Distinct()) names.Follow(change, _project.Edits.Current);
            if (_isReading) return;
            Read();
            _changed();
        }

        private void Tell(IEnumerable<JoinNote> notes)
        {
            var names = new WindowNames(_project.Edits.Current);
            Func<string, string, RowSnapshot> rowOf = Rows();
            foreach (JoinNote note in notes)
            {
                // The question says it.
                if (note.Kind == JoinNoteKind.KeptGoneThere && _project.Questions.Any(q => q.TableId == note.TableId && TableReading.KeyComparer.Equals(q.Key, note.Key))) continue;
                HasCome = true;
                if (note.Kind != JoinNoteKind.CellsTaken)
                {
                    _notes.Add(note);
                    continue;
                }
                foreach (JoinCell cell in note.Cells)
                {
                    RowSnapshot row = rowOf(cell.TableId, note.Key);
                    bool isOnly = row != null && KeysOf(cell.TableId) == 0;
                    _replaced.Add(new Replaced { TableId = cell.TableId, Then = note.Key, Header = cell.Header, Here = cell.Here, There = row == null ? cell.There : row[cell.Header], Names = row == null || isOnly ? null : names, IsOnlyRow = isOnly });
                }
            }
        }

        private PageAction Button(string id, string label, Action job) =>
            new PageAction(id, label, null, new ButtonAction(job, () => _project.ReadOnlyReason == null, () => _project.ReadOnlyReason));

        // An answer is for the question that was shown as it was pressed. It may have ended by the time the typing is finished, and then it does nothing.
        private PageBanner Ask(ProjectQuestion question)
        {
            PageAction Answer(string id, string label, Action<ProjectQuestion> answer) => Button(id, label, () =>
            {
                ProjectQuestion asked = _question;
                _edit(() => answer(asked));
            });
            var answers = new List<PageAction> { Answer("project.keep", JoinWords.Keep(question), asked => _project.Keep(asked)) };
            if (question.CanRename) answers.Add(Answer("project.renamed", JoinWords.Renamed(question), Rename));
            return new PageBanner(QuestionId, _words.Question(question), BannerKind.Warning, answers);
        }

        private void Rename(ProjectQuestion question)
        {
            IReadOnlyList<JoinNote> notes;
            _project.Rename(question, out notes);
            Tell(notes);
        }

        private int KeysOf(string tableId) => _project.Product.Format.Tables.First(t => t.TableId == tableId).KeyHeaders.Count;

        // The one row of a name in the tables of now, or that of a table with no key; or null. Each table is looked through once, however many values are asked for.
        private Func<string, string, RowSnapshot> Rows()
        {
            IReadOnlyDictionary<string, TableSnapshot> tables = _project.Edits.Current.Tables;
            var known = new Dictionary<string, ILookup<string, RowSnapshot>>(StringComparer.Ordinal);
            return (tableId, name) =>
            {
                ILookup<string, RowSnapshot> rows;
                TableSnapshot table;
                if (!tables.TryGetValue(tableId, out table)) return null;
                if (KeysOf(tableId) == 0) return table.Rows.Count == 1 ? table.Rows[0] : null;
                if (string.IsNullOrEmpty(name)) return null;
                if (!known.TryGetValue(tableId, out rows)) known.Add(tableId, rows = table.Rows.ToLookup(r => r.Key, TableReading.KeyComparer));
                return rows[name].Count() == 1 ? rows[name].Single() : null;
            };
        }

        // The values that stand still where they came, each with its row, whatever that is called now. Not one whose row is gone, or that is another one by now.
        private List<(Replaced Value, RowSnapshot Row)> Standing(IEnumerable<Replaced> all)
        {
            var known = new Dictionary<(WindowNames, string), IReadOnlyDictionary<string, string>>();
            var standing = new List<(Replaced, RowSnapshot)>();
            Func<string, string, RowSnapshot> rowOf = Rows();
            foreach (Replaced value in all)
            {
                RowSnapshot row = null;
                if (value.Names != null || value.IsOnlyRow)
                {
                    string now = null;
                    if (value.Names != null)
                    {
                        IReadOnlyDictionary<string, string> names;
                        if (!known.TryGetValue((value.Names, value.TableId), out names)) known.Add((value.Names, value.TableId), names = value.Names.All(value.TableId));
                        if (!names.TryGetValue(value.Then, out now)) continue;
                    }
                    row = rowOf(value.TableId, now);
                    if (row == null) continue;
                    value.IsSeenTo |= row[value.Header] != value.There;
                    if (value.IsSeenTo) continue;
                }
                standing.Add((value, row));
            }
            return standing;
        }

        // Not in a column of the user's own.
        private bool CanWrite((Replaced Value, RowSnapshot Row) one) =>
            one.Row != null && _project.Product.Format.Tables.First(t => t.TableId == one.Value.TableId).FindColumn(one.Value.Header) != null;

        private void UseTyped(IEnumerable<Replaced> shown)
        {
            var batch = new EditBatch("Use the typed values");
            foreach ((Replaced value, RowSnapshot row) in Standing(shown).Where(CanWrite)) batch.Set(value.TableId, new RowRef(row.Key, row.SheetRow), value.Header, value.Here);
            if (!batch.IsEmpty) _project.Edits.Submit(batch);
        }
    }
}
