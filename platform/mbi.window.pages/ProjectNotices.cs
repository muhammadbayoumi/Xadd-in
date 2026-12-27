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
        private readonly JoinWords _words;
        private readonly List<JoinArrival> _arrivals = new List<JoinArrival>();
        private readonly List<JoinNote> _notes = new List<JoinNote>();

        // Values of the other side that stand where the user had typed others, each with the name its row has.
        private readonly List<KeyValuePair<string, JoinCell>> _taken = new List<KeyValuePair<string, JoinCell>>();
        private ProjectQuestion _question;
        private bool _isHidden;
        private IReadOnlyList<PageBanner> _banners = new PageBanner[0];

        /// <summary>Follows a project.</summary>
        /// <param name="project">The project.</param>
        /// <param name="edit">Runs an answer of the user's, which changes the tables, once what is being typed is finished.</param>
        internal ProjectNotices(OpenProject project, Action<Action> edit)
        {
            _project = project;
            _edit = edit;
            _words = new JoinWords(project.Product, "the file");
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
            ProjectNews news = _project.TakeIn();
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
            IReadOnlyList<ProjectQuestion> questions = _project.Questions;
            _question = questions.FirstOrDefault();
            _taken.RemoveAll(cell => !Stands(cell));

            var banners = new List<PageBanner>();
            void Add(PageBanner banner)
            {
                // The one that is shown stays while it says the same: a press on it may be on its way.
                PageBanner shown = _banners.FirstOrDefault(b => b.Id == banner.Id && b.Text == banner.Text && b.Actions.Select(a => a.Label).SequenceEqual(banner.Actions.Select(a => a.Label)));
                banners.Add(shown ?? banner);
            }
            if (_question != null && !_isHidden) Add(Ask(_question));
            if (_taken.Count > 0)
                Add(new PageBanner(TakenId, _words.Taken(_taken), BannerKind.Warning, _taken.All(c => RowOf(c) == null) ? null : new[] { Button("project.use-typed", _words.Use(_taken), () => _edit(UseTyped)) }));
            foreach (IGrouping<JoinNoteKind, JoinNote> kind in _notes.GroupBy(n => n.Kind)) Add(new PageBanner(NoteId + kind.Key, _words.Note(kind.ToList()), BannerKind.Warning));
            if (_arrivals.Count > 0) Add(new PageBanner(NewsId, _words.News(_arrivals)));
            _banners = banners;
        }

        /// <summary>The user closed a banner. A question is not answered by that.</summary>
        internal void Dismiss(string id)
        {
            if (id == NewsId) _arrivals.Clear();
            else if (id == TakenId) _taken.Clear();
            else if (id == QuestionId) _isHidden = true;
            else _notes.RemoveAll(n => NoteId + n.Kind == id);
            Read();
        }

        private void Tell(IEnumerable<JoinNote> notes)
        {
            foreach (JoinNote note in notes)
            {
                // The question says it.
                if (note.Kind == JoinNoteKind.KeptGoneThere && _project.Questions.Any(q => q.TableId == note.TableId && TableReading.KeyComparer.Equals(q.Key, note.Key))) continue;
                HasCome = true;
                if (note.Kind == JoinNoteKind.CellsTaken) _taken.AddRange(note.Cells.Select(c => new KeyValuePair<string, JoinCell>(note.Key, c)));
                else _notes.Add(note);
            }
        }

        private static PageAction Button(string id, string label, Action job, Func<bool> can = null) => new PageAction(id, label, null, new ButtonAction(job, can));

        private PageBanner Ask(ProjectQuestion question)
        {
            var answers = new List<PageAction> { Button("project.keep", JoinWords.Keep(question), () => _edit(() => _project.Keep(_question))) };
            if (question.CanRename) answers.Add(Button("project.renamed", JoinWords.Renamed(question), () => _edit(Rename)));
            return new PageBanner(QuestionId, _words.Question(question), BannerKind.Warning, answers);
        }

        private void Rename()
        {
            if (_question == null || !_question.CanRename) return;
            IReadOnlyList<JoinNote> notes;
            _project.Rename(_question, out notes);
            Tell(notes);
        }

        // Its row, where the window can write the cell: not in a column of the user's own, nor where two rows have the name.
        private RowSnapshot RowOf(KeyValuePair<string, JoinCell> cell)
        {
            TableSnapshot table;
            if (!_project.Edits.Current.Tables.TryGetValue(cell.Value.TableId, out table)) return null;
            if (_project.Product.Format.Tables.First(t => t.TableId == cell.Value.TableId).FindColumn(cell.Value.Header) == null) return null;
            List<RowSnapshot> rows = table.Rows.Where(r => TableReading.KeyComparer.Equals(r.Key, cell.Key)).Take(2).ToList();
            return rows.Count == 1 ? rows[0] : null;
        }

        // Whether the value of the other side is there still, as far as that can be told.
        private bool Stands(KeyValuePair<string, JoinCell> cell)
        {
            RowSnapshot row = RowOf(cell);
            return row == null || row[cell.Value.Header] == cell.Value.There;
        }

        private void UseTyped()
        {
            var batch = new EditBatch(_words.Use(_taken));
            foreach (KeyValuePair<string, JoinCell> cell in _taken.Where(Stands))
            {
                RowSnapshot row = RowOf(cell);
                if (row != null) batch.Set(cell.Value.TableId, new RowRef(row.Key, row.SheetRow), cell.Value.Header, cell.Value.Here);
            }
            if (!batch.IsEmpty) _project.Edits.Submit(batch);
        }
    }
}
