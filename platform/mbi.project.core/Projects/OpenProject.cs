using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.platform.validation;

namespace mbi.platform.projects
{
    /// <summary>What a project's file is to it, as the window says it: "Not saved yet", "Unsaved changes", "Saved 09:15".</summary>
    public enum ProjectState
    {
        /// <summary>It has no file.</summary>
        NotSavedYet,

        /// <summary>It holds something its file does not.</summary>
        UnsavedChanges,

        /// <summary>Its file holds what it holds.</summary>
        Saved,
    }

    /// <summary>
    /// One open project of one product (#1956, sections 4.1 and 4.4): its tables in memory, their checks and results, its name, its
    /// file and what of it is not saved. <see cref="Projects"/> makes it, and opens, saves and closes it.
    /// <para>
    /// Its tables are used on one thread, the window's, as <see cref="EditService"/> says. A save writes what the project held as it was
    /// asked, on another thread, and ends there; one lock keeps what the two share, and is never held while a signal is raised. So
    /// every other member may be used on any thread.
    /// </para>
    /// </summary>
    public sealed partial class OpenProject : IProject, IProjectData
    {
        private readonly ProjectTables _tables;
        private readonly IProductProject _work;
        private readonly Validator _checks;
        private readonly IProjectFiles _files;
        private readonly IModuleLog _log;
        private readonly Func<DateTimeOffset> _clock;
        private readonly Action _changed;
        private readonly bool _date1904;
        private readonly ProjectHost _host;

        // Null where the host keeps no copies of unsaved work, and for tables that only a calculation uses.
        private readonly RecoveryKeeper _recovery;

        // How often a save joins a file that another program goes on saving, before it says so.
        private const int MostJoins = 3;

        // Held for every use of the fields below it, and only for work in memory.
        private readonly object _gate = new object();
        private readonly Dictionary<string, TableContent> _now = new Dictionary<string, TableContent>(StringComparer.Ordinal);
        private readonly List<Saving> _saves = new List<Saving>();
        private Kept _kept;
        private string _name;

        // The name of the file a save is for, while its results are worked out: they say whose they are.
        private string _savingAs;
        private string _path;
        private DateTimeOffset? _savedAt;
        private ProjectFileResults _results;
        private ProjectFileResults _fresh;

        // How often results were worked out and saves taken, so that the results can say which of those they are from (_from): a save that ends late, and has
        // joined another program's change by then, brings some of its own (#2801).
        private int _turn, _from;

        // The questions that wait, as a file would hold them.
        private string _questions;

        /// <inheritdoc/>
        public string ProjectData
        {
            get => _data;
            private set
            {
                if (_data == value) return;
                _dataMark = value == null ? null : Hasher.Sha256Hex(value);
                _data = value;
            }
        }

        private string _data, _dataMark;
        private int _incomingDataVersion;

        /// <inheritdoc/>
        public event Action DataChanged;

        /// <inheritdoc/>
        public EditTicket ReplaceData(string description, string data)
        {
            string before = ProjectData;
            int version = _incomingDataVersion;
            return Edits.Mark(description, forward =>
            {
                // An incoming replacement supersedes every older step on this document.
                if (version != _incomingDataVersion) return;
                lock (_gate) ProjectData = forward ? data : before;
                TellChange();
                DataChanged?.Invoke();
            });
        }

        // What joins told since the window last asked.
        private readonly List<Joined> _news = new List<Joined>();

        // Used on the project's own thread alone.
        private Task _lastSave = Task.CompletedTask;
        private OpenQuestions _open;

        // What a save brought from the file, joined with the tables, while it is put into them.
        private Incoming _incoming;

        /// <summary>Makes a project of tables, those a product starts with or those of a file, and reads them. Its checks wait for <see cref="Check"/>.</summary>
        /// <param name="product">Its product, which has a <see cref="IProduct.Format"/>.</param>
        /// <param name="name">Its name until it has a file.</param>
        /// <param name="path">Its file, or null for none.</param>
        /// <param name="version">What its file holds, or null for a new project.</param>
        /// <param name="host">What it takes from its list.</param>
        internal OpenProject(IProduct product, string name, string path, FileVersion version, ProjectHost host) : this(product, name, path, version, null, null, host)
        {
        }

        /// <summary>Makes a project again of its unsaved work, as it was when that was kept, and not saved still. Undo begins anew.</summary>
        /// <param name="product">Its product.</param>
        /// <param name="id">The copy's id, which stays the project's.</param>
        /// <param name="copy">The copy.</param>
        /// <param name="host">What it takes from its list.</param>
        internal OpenProject(IProduct product, string id, RecoveryCopy copy, ProjectHost host) : this(product, copy.Name, copy.Path, copy.Version, id, copy, host)
        {
        }

        private OpenProject(IProduct product, string name, string path, FileVersion version, string id, RecoveryCopy copy, ProjectHost host)
        {
            Product = product;
            Hasher = host.Hasher;
            _files = host.Files;
            _log = host.Log;
            _clock = host.Clock;
            _changed = host.Changed;
            _host = host;
            _name = path == null ? name : FilePaths.NameOf(path);
            _path = path;
            _date1904 = copy != null ? copy.Content.Date1904 : version != null && version.Content.Date1904;
            FileAsOpened = version?.Content;
            ProjectData = copy == null ? version?.Content.ProjectData : copy.Content.ProjectData;

            _tables = new ProjectTables(Hasher);
            if (copy != null) Complete(version, product.Format);
            TableContent[] saved = version == null ? product.Format.Tables.Select(product.Format.Starting).ToArray() : version.Content.Tables.ToArray();
            _tables.Put(copy == null ? saved : saved.Select(t => copy.Content.Tables.FirstOrDefault(c => c.TableId == t.TableId) ?? t).ToArray());
            foreach (string tableId in _tables.TableIds) _now.Add(tableId, _tables.ContentOf(tableId));
            Edits = new EditService(product.Format.Tables, _tables, Hasher) { ReadOnly = version?.Content.ReadOnlyReason != null };
            Edits.Reload();
            bool isWhole;
            QuestionTables tables = Now();
            _open = new OpenQuestions(Product.Format, QuestionText.Read(copy == null ? version?.Content.OpenQuestions : copy.Content.OpenQuestions, tables, out isWhole), Edits.Current);
            if (!isWhole) _log.Warning("A question in a project's file could not be read, so it is not asked.");
            _questions = QuestionText.Of(_open.Waiting(), tables);
            _kept = copy == null ? new Kept(Copy(), _questions, ProjectData, new WindowNames(Edits.Current)) { Version = version }
                : new Kept(saved.ToDictionary(t => t.TableId, StringComparer.Ordinal), version?.Content.OpenQuestions, version?.Content.ProjectData, new WindowNames(Edits.Current, NamesOf(copy, saved))) { Version = version };
            CountDifferences();
            _kept.IsOther = copy != null && copy.IsFileOther;
            CameBackFrom = copy?.KeptAt;
            if (host.Copies != null) _recovery = new RecoveryKeeper(id ?? Key, copy != null, Unsaved, host.Copies, host.Wait, host.Scheduler, _log);

            // First, so that whoever hears of a change after this finds the project's state after it.
            Edits.ModelChanged += OnModelChanged;
            _checks = new Validator(Edits, (snapshot, cancellation) => _work.ValidateAsync(snapshot, cancellation), product.SectionOf, host.Scheduler, _log, host.Debounce);
            _work = product.Open(this, _log);
        }

        // A copy can be older than the product: a table that is new since is as it starts, as in a file that lacks it.
        private static void Complete(FileVersion version, ProjectFormat format)
        {
            ProjectFileRead was = version?.Content;
            if (was == null || format.Tables.All(t => was.Tables.Any(w => w.TableId == t.TableId))) return;
            version.ReadAgain(ProjectFileRead.Of(format.Tables.Select(t => was.Tables.FirstOrDefault(w => w.TableId == t.TableId) ?? format.Starting(t)).ToList(),
                was.Missing.Concat(format.Tables.Select(t => t.TableId).Where(id => was.Tables.All(w => w.TableId != id))).ToList(), was.Unread, was.ReadOnlyReason, was.OpenQuestions, was.Date1904, projectData: was.ProjectData));
        }

        // The names a copy kept. A table it does not know, such as a newer version's, has the names it has.
        private static IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> NamesOf(RecoveryCopy copy, IEnumerable<TableContent> saved) => saved.ToDictionary(t => t.TableId, t =>
        {
            IReadOnlyDictionary<string, string> names;
            return copy.Names.TryGetValue(t.TableId, out names) ? names : new Dictionary<string, string>();
        }, StringComparer.Ordinal);

        // Under the lock, or before anyone else has the project: which tables hold something else than its file.
        private void CountDifferences()
        {
            foreach (KeyValuePair<string, TableContent> table in _now) if (!HoldsTheSame(table.Value, _kept.Tables[table.Key])) _kept.Different.Add(table.Key);
        }

        /// <summary>
        /// The project's unsaved work and what a save needs of the time before it, or null where nothing is unsaved. Asked on any thread. While a
        /// save is on its way it goes by the file from before: that save may never end. What a save brought of another program, and is not in the
        /// tables yet, is in it: the file has it, and the project would take it in.
        /// </summary>
        internal RecoveryCopy Unsaved()
        {
            Kept kept;
            SaveSide here;
            Dictionary<Kept, IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>> since;
            string name, path;
            DateTimeOffset now = _clock();
            lock (_gate)
            {
                if (!Differs) return null;
                kept = _kept;
                here = new SaveSide(_now.Values.ToList(), _questions, ProjectData);
                since = Named.ToDictionary(v => v, v => NamesOf(v));
                name = _name;
                path = _path;
            }
            IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> names = since[kept];
            if (kept.HasCome)
            {
                here = Again(kept, here, v => since[v], null, out names).Side;

                // With what came it can be what the file holds.
                ProjectFileRead file = kept.Version.Content;
                if (here.Data == file.ProjectData && here.Questions == file.OpenQuestions && here.Tables.All(t => t.HoldsWhat(file.Tables.First(f => f.TableId == t.TableId)))) return null;
            }
            return new RecoveryCopy(Product.Format.Product, name, path, now, new ProjectFileContent(here.Tables, null, here.Questions, _date1904, here.Data), kept.Version, names, kept.IsOther);
        }

        /// <summary>What a save would write by now, as one text: another one once a cell or a question changed.</summary>
        internal string Mark
        {
            get { lock (_gate) return Edits.Current.Fingerprint + _questions + _dataMark; }
        }

        /// <summary>The time now, by the clock its saves and copies go by.</summary>
        internal DateTimeOffset Clock => _clock();

        /// <summary>When the unsaved work it came back from was kept, or null for a project that did not come back.</summary>
        public DateTimeOffset? CameBackFrom { get; }

        /// <summary>Its product. A project belongs to one, for good.</summary>
        public IProduct Product { get; }

        /// <summary>What the product made of it.</summary>
        public IProductProject Work => _work;

        /// <inheritdoc/>
        public string Key { get; } = Guid.NewGuid().ToString("N");

        /// <inheritdoc/>
        public string Name
        {
            get { lock (_gate) return _savingAs ?? _name; }
        }

        /// <summary>Its file, with its whole path, or null while it has none.</summary>
        public string Path
        {
            get { lock (_gate) return _path; }
        }

        /// <summary>What its file is to it.</summary>
        public ProjectState State
        {
            get { lock (_gate) return _path == null ? ProjectState.NotSavedYet : Differs ? ProjectState.UnsavedChanges : ProjectState.Saved; }
        }

        /// <summary>
        /// Whether closing it loses something: it differs from its file, or a new project from how it started. What it holds counts, not
        /// what was done to it, so an Undo back to what is saved leaves nothing unsaved. What a save on its way writes counts as well:
        /// the file will hold that.
        /// </summary>
        public bool HasUnsavedWork
        {
            get { lock (_gate) return Differs; }
        }

        // Under the lock. A question asked, answered or changed is as much of the project as a row.
        private bool Differs => Versions.Any(kept => kept.IsOther || kept.Different.Count > 0 || kept.Data != ProjectData || kept.Questions != _questions);

        // Under the lock: what its file holds, and what each save on its way will leave in it.
        private IEnumerable<Kept> Versions => _saves.Select(s => s.Kept).Concat(new[] { _kept });

        // Under the lock: those, and each that a join not taken in yet began from. Every one has a record of the window's names since.
        private IEnumerable<Kept> Named => Versions.Concat(_kept.Steps.Select(s => s.From)).Concat(new[] { _book, _wrote }.Where(b => b != null)).Distinct();

        /// <summary>Whether a save of it is on its way.</summary>
        public bool IsSaving
        {
            get { lock (_gate) return _saves.Count > 0; }
        }

        /// <summary>When it was last saved here, or null when it was not.</summary>
        public DateTimeOffset? SavedAt
        {
            get { lock (_gate) return _savedAt; }
        }

        /// <summary>What its file held as it was opened, such as the tables it lacked and the cells that could not be read; null for a project that began here.</summary>
        public ProjectFileRead FileAsOpened { get; }

        /// <inheritdoc/>
        public EditService Edits { get; }

        /// <inheritdoc/>
        public IContentHasher Hasher { get; }

        /// <inheritdoc/>
        public IFindingsView Findings => _checks;

        /// <inheritdoc/>
        public string ReadOnlyReason
        {
            get { lock (_gate) return _kept.Version?.Content.ReadOnlyReason; }
        }

        /// <summary>What a failed calculation tells the user when the log holds the reason.</summary>
        public const string NotWorkedOut = "The results could not be worked out. The reason is in the Log Viewer.";

        /// <inheritdoc/>
        public void Check() => _checks.Start();

        /// <inheritdoc/>
        public ProjectFileResults Results
        {
            get { lock (_gate) return _results; }
        }

        /// <inheritdoc/>
        public ReadResult ReadResults(TableSchema schema)
        {
            if (schema == null) throw new ArgumentNullException(nameof(schema));
            ProjectFileResults results = Results;
            ResultTable table = results?.Sheets.Sheets.SelectMany(s => s.Tables).FirstOrDefault(t => string.Equals(t.Name, schema.DefaultName, StringComparison.OrdinalIgnoreCase));
            if (table == null) return ReadResult.Fail(WriteOutcome.Missing, "The project has no results in the table '" + schema.DefaultName + "'.");
            var store = new ProjectTables(Hasher);
            store.Put(new TableContent(schema.TableId, table.Name, 1, table.Columns.Select(c => c.Header).ToList(), table.Rows));
            return store.Read(schema);
        }

        /// <inheritdoc/>
        public ResultSheetsWrite WriteResults(ResultSheetSet results, string inputFingerprint)
        {
            var given = new ProjectFileResults(results, inputFingerprint, Hasher);
            var written = ResultSheetsWrite.Written(results.Sheets.Select(sheet => new WrittenResultSheet(sheet.Name, true, false, FingerprintOf(sheet), null, null, sheet.PageSetup != null)));
            lock (_gate)
            {
                _results = _fresh = given;
                _from = ++_turn;
            }
            return written;
        }

        // Of a sheet's tables as a workbook would give them back: the headers, the rows, and the total row.
        private string FingerprintOf(ResultSheet sheet) => ResultFingerprints.Of(sheet.Tables.Select(table =>
        {
            var rows = new List<IReadOnlyList<CellValue>> { table.Columns.Select(c => CellValue.FromText(c.Header)).ToList() };
            rows.AddRange(table.Rows);
            if (table.TotalRow != null) rows.Add(table.TotalRow);
            var cells = (object[,])Array.CreateInstance(typeof(object), new[] { rows.Count, table.Columns.Count }, new[] { 1, 1 });
            for (int r = 0; r < rows.Count; r++)
                for (int c = 0; c < table.Columns.Count; c++) cells[r + 1, c + 1] = ExcelValues.ToValue2(rows[r][c]);
            return new ResultTableCells(table.Name, rows.Count, table.Columns.Count, rows.Count * table.Columns.Count == 1 ? cells[1, 1] : cells);
        }).ToList(), Hasher);

        /// <summary>
        /// The questions that wait for the user, in the order they were asked: rows that another program took out of the file while this
        /// window had changed them. They are asked one at a time, and come back with the file until they are answered. Used on the
        /// project's own thread, as its answers are.
        /// </summary>
        public IReadOnlyList<ProjectQuestion> Questions => _open.Waiting();

        /// <summary>
        /// Answers a question: both rows are what they are. No value changes. One step of Undo, which asks it again.
        /// </summary>
        /// <param name="question">One of <see cref="Questions"/>.</param>
        /// <returns>The step's ticket; null where the question does not wait any more as it was shown, so the window shows what waits now.</returns>
        public EditTicket Keep(ProjectQuestion question)
        {
            if (!IsWaiting(question)) return null;
            return Edits.Mark("Keep " + question.Key, isAnswered =>
            {
                _open.Answer(question, isAnswered);
                lock (_gate) _questions = QuestionText.Of(_open.Waiting(), Now());
                _recovery?.Changed();
                _changed();
            });
        }

        /// <summary>
        /// Answers a question: the one new row is the kept one, renamed. The two become one row under the new name, with what this window had
        /// changed in the kept one, in one step of Undo.
        /// </summary>
        /// <param name="question">One of <see cref="Questions"/>, whose <see cref="ProjectQuestion.CanRename"/> holds.</param>
        /// <param name="notes">What both sides had changed: the new row's own value stands, and the user is told both.</param>
        /// <returns>The step's ticket, or null as for <see cref="Keep"/>.</returns>
        public EditTicket Rename(ProjectQuestion question, out IReadOnlyList<JoinNote> notes)
        {
            var told = new List<JoinNote>();
            notes = told;
            if (!IsWaiting(question) || !question.CanRename) return null;
            EditTicket ticket = Edits.Submit(OpenQuestions.Renamed(Now(), question, told));
            if (ticket.Status != EditStatus.Written) told.Clear();
            return ticket;
        }

        // As it was shown: a name can have changed since, or a row gone.
        private bool IsWaiting(ProjectQuestion question)
        {
            if (question == null) throw new ArgumentNullException(nameof(question));
            ProjectQuestion now = _open.Waiting().FirstOrDefault(q => q.Asked == question.Asked);
            return now != null && now.Key == question.Key && now.CanRename == question.CanRename && now.News.SequenceEqual(question.News, StringComparer.Ordinal);
        }

        private QuestionTables Now() => new QuestionTables(Product.Format, Hasher, _tables.TableIds.Select(_tables.ContentOf));

        /// <summary>
        /// Its tables, for what puts them in whole, such as the join. It marks what it put and has it read at once
        /// (<see cref="EditService.ReadChanged"/>), before any edit: an edit between the two would mix the two changes.
        /// </summary>
        internal ProjectTables Tables => _tables;

        /// <summary>The renames the window made since its file was last read or written; for the join and the recovery copy.</summary>
        internal IReadOnlyDictionary<string, string> RenamedSinceFile(string tableId)
        {
            lock (_gate) return _kept.Names.Of(tableId);
        }

        /// <summary>Every row its file has and this window knows still, by its name there: its name now. For the join.</summary>
        internal IReadOnlyDictionary<string, string> NamesSinceFile(string tableId)
        {
            lock (_gate) return _kept.Names.All(tableId);
        }

        /// <summary>Works out the results now. Null, or why there are none: what a product throws is such a reason too.</summary>
        internal string Calculate()
        {
            try
            {
                return _work.Calculate();
            }
            catch (Exception exception) when (!(exception is OutOfMemoryException))
            {
                _log.Error("A project's results could not be worked out.", exception);
                return NotWorkedOut;
            }
        }

        /// <summary>
        /// Takes what a save is to write, on the project's own thread: the results worked out now, and the tables as they are. What is
        /// changed after this is not in the file, and stays unsaved.
        /// </summary>
        /// <param name="path">Where to.</param>
        /// <param name="over">Whether a file that is there may go.</param>
        internal Saving Take(string path, bool over)
        {
            TakeWhatCame();
            string noResults;
            ProjectFileResults results = ResultsAs(FilePaths.NameOf(path), out noResults);
            lock (_gate)
            {
                var kept = new Kept(Copy(), _questions, ProjectData, new WindowNames(Edits.Current));
                var content = new ProjectFileContent(kept.Tables.Values.ToList(), results, kept.Questions, _date1904, kept.Data);
                var saving = new Saving(path, over, content, kept, noResults, Named.ToDictionary(v => v, v => NamesOf(v))) { Turn = ++_turn, Tables = Edits.Current.Fingerprint };
                _saves.Add(saving);
                return saving;
            }
        }

        // The results of now for a file, which has its name in them. Null where there are none; noResults says why, where that is a fault.
        private ProjectFileResults ResultsAs(string name, out string noResults)
        {
            lock (_gate)
            {
                _fresh = null;
                _savingAs = name;
            }
            noResults = Calculate();
            lock (_gate)
            {
                _savingAs = null;
                if (_fresh != null) noResults = null;
                return _fresh;
            }
        }

        /// <summary>Hands a save to a background thread, behind the one before it.</summary>
        /// <param name="saving">What <see cref="Take"/> gave.</param>
        /// <param name="scheduler">Whose thread it is.</param>
        /// <param name="ended">Called there once it ended, before anyone hears of it.</param>
        internal Task<ProjectFileSaved> Start(Saving saving, IValidationScheduler scheduler, Action ended)
        {
            Task before = _lastSave;
            Task<ProjectFileSaved> task = scheduler.Background(() => Write(saving, before, ended));
            _lastSave = task;
            return task;
        }

        private async Task<ProjectFileSaved> Write(Saving saving, Task before, Action ended)
        {
            // However that one ended.
            await Task.WhenAny(before).ConfigureAwait(false);

            // What the file holds is known only now: the save before this one may have written it.
            Kept last;
            FileVersion version;
            lock (_gate)
            {
                last = _kept;
                version = FilePaths.AreSame(saving.Path, _path) ? last.Version : null;
            }
            var steps = new List<JoinStep>(last.Steps);
            ProjectFileContent content = saving.Content;
            string noResults = saving.NoResults;
            SaveJoin join = null;
            ProjectFileSaved saved;
            try
            {
                // The save before this one brought something from the file, and this one was taken without it: written as it is, under this name or
                // another, it would be lost.
                SaveSide here = saving.Kept.Side;
                IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> names = saving.Names[last];
                SaveJoin first = null;
                if (last.HasCome)
                {
                    join = first = Again(last, here, v => saving.Names[v], null, out names);
                    here = join.Side;
                    content = Calculated(here, saving.Path, out noResults);
                }
                ProjectFileRead known = version?.Content;
                for (int i = 0; ; i++)
                {
                    saved = await _files.SaveAsync(Product.Format, saving.Path, content, version, saving.Over).ConfigureAwait(false);
                    if (saved.Problem != FileProblem.Changed || saved.Left != null || version == null || i == MostJoins) break;
                    ProjectFileOpened file = await _files.OpenAsync(Product.Format, saving.Path).ConfigureAwait(false);

                    // Nothing goes over a file that cannot be read whole, or whose dates mean other days.
                    if (file.Problem != FileProblem.None || file.Version.Content.Unread.Count > 0 || file.Version.Content.Date1904 != known.Date1904) break;

                    // Joined from what both knew, however often it was saved there since: nothing of ours has been written in between.
                    var step = new JoinStep(last, SaveSide.Of(known), SaveSide.Of(file.Version.Content, known));
                    steps.RemoveRange(last.Steps.Count, steps.Count - last.Steps.Count);
                    steps.Add(step);
                    join = SaveJoin.Of(Product.Format, Hasher, step.Before, here, step.There, tableId => names[tableId]).After(first);
                    content = Calculated(join.Side, saving.Path, out noResults);
                    version = file.Version;
                }
            }
            catch (OutOfMemoryException)
            {
                // It ended all the same: nobody waits for it any more, the program's end included.
                lock (_gate) _saves.Remove(saving);
                ended();
                _changed();
                throw;
            }
            catch (Exception exception)
            {
                _log.Error("A project was not saved.", exception);
                saved = new ProjectFileSaved(FileProblem.Other, "'" + FilePaths.FileOf(saving.Path) + "' could not be saved. The reason is in the Log Viewer.", null, null, null);
            }
            lock (_gate)
            {
                _saves.Remove(saving);
                if (saved.Problem == FileProblem.None)
                {
                    _kept = saving.Kept;
                    _kept.Version = saved.Version;
                    _kept.Steps = steps;
                    _kept.Wrote = join?.Joined;

                    // A joined project's results are the right ones while the window's tables are those that this was taken with. Any that were worked out since of
                    // other tables are newer; and none are no better than those that stand.
                    if (content.Results != null && (saving.Turn > _from || Edits.Current.Fingerprint == saving.Tables)) _results = content.Results;
                    _path = saving.Path;
                    _name = FilePaths.NameOf(_path);
                    _savedAt = _clock();
                    // A file of a newer version that was saved under another name is this version's own now.
                    if (saved.Version.Content.ReadOnlyReason == null) Edits.ReadOnly = false;
                }
            }
            ended();

            // Before anyone hears that it is saved: a program that ended right after would bring back the copy from before the save.
            await KeepUnsaved().ConfigureAwait(false);
            _changed();
            return noResults == null || saved.Problem != FileProblem.None ? saved
                : new ProjectFileSaved(saved.Problem, saved.Reason, saved.Version, saved.ResultsReason ?? noResults, saved.Left);
        }

        // Tables of the window joined with all that the joins of a save brought, by the same steps, each from what both knew then. To join them with
        // what was written would not do: that has the names the joins left, and one the window gave can be another row's there.
        // names: what the window calls each row of the file that was written, in the end. Gives the last join, which holds the tables.
        private SaveJoin Again(Kept kept, SaveSide here, Func<Kept, IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>> since, ICollection<Joined> told,
            out IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> names)
        {
            names = since(kept.Steps[0].From);
            SaveJoin join = null;
            for (int i = 0; i < kept.Steps.Count; i++)
            {
                JoinStep step = kept.Steps[i], next = i + 1 < kept.Steps.Count ? kept.Steps[i + 1] : null;
                Kept writer = next == null ? kept : next.From;
                IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> known = names;
                SaveJoin one = SaveJoin.Of(Product.Format, Hasher, step.Before, here, step.There, tableId => known[tableId]);
                told?.Add(one.Joined);
                join = one.After(join);
                here = join.Side;
                names = join.NamesSince(writer.Wrote, since(writer));
            }
            return join;
        }

        // What a save is to write of a joined project, its results included: worked out on tables of their own, since the window's go on changing.
        private ProjectFileContent Calculated(SaveSide side, string path, out string noResults)
        {
            var quiet = new ProjectHost { Files = _files, Hasher = Hasher, Scheduler = _host.Scheduler, Log = _log, Clock = _clock, Debounce = _host.Debounce, Changed = () => { } };
            var project = new OpenProject(Product, null, path, new Unwritten(ProjectFileRead.Of(side.Tables, new string[0], new UnreadCell[0], null, side.Questions, _date1904, projectData: side.Data)), quiet);
            try
            {
                string reason = project.Calculate();
                noResults = project._fresh == null ? reason : null;
                return new ProjectFileContent(side.Tables, project._fresh, side.Questions, _date1904, projectData: side.Data);
            }
            finally
            {
                project.Close();
            }
        }

        private sealed class Unwritten : FileVersion
        {
            internal Unwritten(ProjectFileRead content) : base(content)
            {
            }
        }

        /// <summary>
        /// Takes in what a save brought from a file that another program had changed: the save joined the two and wrote them, and here it
        /// comes into the tables, together with what was typed since. The window calls it on the project's own thread whenever the list tells
        /// of a change (<see cref="Projects.Changed"/>). Undo knows its own steps still, and refuses one whose cells changed.
        /// </summary>
        /// <returns>What the user is to be told of what came into the tables since the last call; null where nothing did. While a save is on its way, nothing comes in.</returns>
        public ProjectNews TakeIn()
        {
            TakeWhatCame();
            lock (_gate)
            {
                if (_news.Count == 0) return null;
                var news = new ProjectNews(_news.SelectMany(j => j.Notes).ToList(), _news.SelectMany(j => j.Arrivals).ToList());
                _news.Clear();
                return news;
            }
        }

        private void TakeWhatCame()
        {
            Kept kept;
            lock (_gate)
            {
                // What a save on its way writes is joined with what came before it (Write), so it comes after that.
                if (_saves.Count > 0 || !_kept.HasCome) return;
                kept = _kept;
            }
            var told = new List<Joined>();
            IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> names;
            SaveJoin join = Again(kept, new SaveSide(_now.Values.ToList(), _questions, ProjectData), NamesOf, told, out names);
            PutIn(new Incoming(join, names, told) { BookNames = _book == null ? null : Through(_book, join.Joined), WroteNames = _wrote == null ? null : Through(_wrote, join.Joined) });
        }

        private void TellChange()
        {
            _recovery?.Changed();
            _changed();
        }

        // Tables joined with another program's come into the window's.
        private void PutIn(Incoming incoming)
        {
            _incoming = incoming;
            SaveSide side = incoming.Side;
            TableContent[] others = side.Tables.Where(t => !ReferenceEquals(t, _now[t.TableId])).ToArray();
            foreach (TableContent table in side.Tables)
            {
                TableContent was = _now[table.TableId];
                bool isSame = HoldsTheSame(table, was);
                Edits.NamesAnother(table.TableId, incoming.Join.Joined.Others(table.TableId, KeysOf(table.TableId, was), isSame, incoming.RenamedOf(table.TableId)), isSame);
            }
            _tables.Put(others);
            foreach (TableContent table in others) Edits.MarkChanged(ChangeOrigin.Manual, table.TableId);
            try
            {
                Edits.ReadChanged();
            }
            finally
            {
                // Where every table reads as it did, nobody was told. And where somebody who was told throws, the tables hold it all the same.
                if (_incoming != null) Settle();

                // What came is the project's work too, also where nothing is typed after it. A file that was saved is told of once its copy is gone (BookSaved).
                if (incoming.File == null) TellChange();
            }
        }

        // The project's own state after what came is in its tables: from here on it is counted from what the file holds.
        private void Settle()
        {
            string previousData = ProjectData;
            Incoming incoming = _incoming;
            _incoming = null;
            QuestionTables tables = Now();
            bool _;
            _open = new OpenQuestions(Product.Format, QuestionText.Read(incoming.Side.Questions, tables, out _), Edits.Current, _open, incoming.Told);
            string questions = QuestionText.Of(_open.Waiting(), tables);
            lock (_gate)
            {
                foreach (string tableId in _tables.TableIds) _now[tableId] = _tables.ContentOf(tableId);
                _questions = questions;
                ProjectData = incoming.Side.Data;
                if (previousData != ProjectData) _incomingDataVersion++;
                if (incoming.Book == null)
                {
                    ProjectFileRead file = _kept.Version.Content;
                    _kept = new Kept(file.Tables.ToDictionary(t => t.TableId, StringComparer.Ordinal), file.OpenQuestions, file.ProjectData, new WindowNames(Edits.Current, incoming.Names)) { Version = _kept.Version };
                    if (_book != null) _book = new Kept(_book.Tables, _book.Questions, _book.Data, new WindowNames(Edits.Current, incoming.BookNames, _book.Names));
                    if (_wrote != null) _wrote = new Kept(_wrote.Tables, _wrote.Questions, _wrote.Data, new WindowNames(Edits.Current, incoming.WroteNames, _wrote.Names));
                    _news.AddRange(incoming.Told);
                }
                else BookIs(incoming.Book, incoming.BookNames, incoming.Names, incoming.File);
                CountDifferences();
            }
            if (previousData != ProjectData) DataChanged?.Invoke();
        }

        // What the window calls each row of a version now, table by table.
        private IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> NamesOf(Kept kept) => Product.Format.Tables.ToDictionary(t => t.TableId, t => kept.Names.All(t.TableId), StringComparer.Ordinal);

        /// <summary>Brings the copy of its unsaved work up to date, as the program ends.</summary>
        internal Task KeepUnsaved() => _recovery?.KeepNow() ?? Task.CompletedTask;

        /// <summary>Closes it, and its unsaved work goes too, since the user said so.</summary>
        /// <returns>Ends once its copy is gone.</returns>
        internal Task LetGo()
        {
            Task gone = _recovery?.Forget();
            Close();
            return gone ?? Task.CompletedTask;
        }

        /// <summary>Stops its checks and lets its product go. A save on its way goes on to its end, and a copy of what is unsaved stays for the next time.</summary>
        internal void Close()
        {
            _recovery?.Stop();
            Edits.ModelChanged -= OnModelChanged;
            _checks.Dispose();
            try
            {
                _work.Dispose();
            }
            catch (Exception exception) when (!(exception is OutOfMemoryException))
            {
                _log.Error("A product did not let its project go.", exception);
            }
        }

        private void OnModelChanged(object sender, ModelChange change)
        {
            if (_incoming != null)
            {
                Settle();
                return;
            }
            _open.Follow(change, Edits.Current);
            IReadOnlyList<ProjectQuestion> waiting = _open.Waiting();
            string questions = waiting.Count == 0 ? null : QuestionText.Of(waiting, Now());
            bool was, isNow;
            lock (_gate)
            {
                was = Differs;
                _questions = questions;
                foreach (string tableId in change.Tables) _now[tableId] = _tables.ContentOf(tableId);

                foreach (Kept kept in Named) kept.Names.Follow(change, Edits.Current);
                foreach (Kept kept in Versions)
                {
                    foreach (string tableId in change.Tables)
                    {
                        if (HoldsTheSame(_now[tableId], kept.Tables[tableId])) kept.Different.Remove(tableId);
                        else kept.Different.Add(tableId);
                    }
                }
                isNow = Differs;
            }
            _recovery?.Changed();
            if (was != isNow) _changed();
        }

        private Dictionary<string, TableContent> Copy() => new Dictionary<string, TableContent>(_now, StringComparer.Ordinal);

        /// <summary>What the project held as a version of it was read or written, and the names given since.</summary>
        internal sealed class Kept
        {
            internal Kept(IReadOnlyDictionary<string, TableContent> tables, string questions, string data, WindowNames names)
            {
                Tables = tables;
                Questions = questions;
                Data = data;
                Names = names;
            }

            internal IReadOnlyDictionary<string, TableContent> Tables { get; }

            /// <summary>The questions that waited then, as the file holds them, or null.</summary>
            internal string Questions { get; }

            internal string Data { get; }

            internal WindowNames Names { get; }

            /// <summary>The tables that hold something else now.</summary>
            internal HashSet<string> Different { get; } = new HashSet<string>(StringComparer.Ordinal);

            /// <summary>What the file is then; null while it is not written, and for a project that has none.</summary>
            internal FileVersion Version { get; set; }

            /// <summary>Whether the file is another by now, which could not be taken in. The next save looks at it, and says why where it stops.</summary>
            internal bool IsOther { get; set; }

            /// <summary>The joins the file came of, where it holds what another program had put in it and the window has not taken in yet.</summary>
            internal IReadOnlyList<JoinStep> Steps { get; set; } = new JoinStep[0];

            internal bool HasCome => Steps.Count > 0;

            /// <summary>The last of these joins as it was written; null where there is none.</summary>
            internal Joined Wrote { get; set; }

            internal SaveSide Side => new SaveSide(Tables.Values.ToList(), Questions, Data);
        }

        /// <summary>One join of a save: the version both knew, what the file held then, and what the other program had made of it.</summary>
        internal sealed class JoinStep
        {
            internal JoinStep(Kept from, SaveSide before, SaveSide there)
            {
                From = from;
                Before = before;
                There = there;
            }

            internal Kept From { get; }

            internal SaveSide Before { get; }

            internal SaveSide There { get; }
        }

        // The window's tables joined with what came, on their way into them.
        private sealed class Incoming
        {
            internal Incoming(SaveJoin join, IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> names, IReadOnlyList<Joined> told)
            {
                Join = join;
                Names = names;
                Told = told;
            }

            // What comes in, its rows by the names they had here before it.
            internal SaveJoin Join { get; }

            internal SaveSide Side => Join.Side;

            /// <summary>What the workbook's formulas made of the tables before the join; null for a save.</summary>
            internal IReadOnlyDictionary<string, WorkedOut> Worked { get; set; }

            internal IReadOnlyDictionary<string, string> RenamedOf(string tableId) => Worked != null && Worked.TryGetValue(tableId, out WorkedOut table) && table.HasRenamed ? table.Renamed : null;

            // What the rows of the file are called now.
            internal IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Names { get; }

            internal IReadOnlyList<Joined> Told { get; }

            /// <summary>What a workbook held, where the tables came from its cells; null where a save brought them from the file.</summary>
            internal SaveSide Book { get; set; }

            /// <summary>The file, where the workbook was saved to it since.</summary>
            internal FileVersion File { get; set; }

            // What the rows of the workbook's version are called now; for a project that has one.
            internal IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> BookNames { get; set; }

            // The same of what was written to it and not read since.
            internal IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> WroteNames { get; set; }
        }

        /// <summary>A save asked for, and what it is to write.</summary>
        internal sealed class Saving
        {
            internal Saving(string path, bool over, ProjectFileContent content, Kept kept, string noResults,
                            IReadOnlyDictionary<Kept, IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>> names)
            {
                Names = names;
                Path = path;
                Over = over;
                Content = content;
                Kept = kept;
                NoResults = noResults;
            }

            internal string Path { get; }

            internal bool Over { get; }

            internal ProjectFileContent Content { get; }

            internal Kept Kept { get; }

            internal string NoResults { get; }

            /// <summary>When it was taken, among the times that results were worked out.</summary>
            internal int Turn { get; set; }

            /// <summary>The fingerprint of the window's tables as it was taken.</summary>
            internal string Tables { get; set; }

            /// <summary>For each version it may be written over, what the window called its rows as this was taken.</summary>
            internal IReadOnlyDictionary<Kept, IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>> Names { get; }
        }
    }

    /// <summary>What a list gives each of its projects.</summary>
    internal sealed class ProjectHost
    {
        internal IProjectFiles Files { get; set; }

        /// <summary>What keeps the copies of unsaved work, or null for none.</summary>
        internal IRecoveryCopies Copies { get; set; }

        internal IContentHasher Hasher { get; set; }

        internal IValidationScheduler Scheduler { get; set; }

        internal IModuleLog Log { get; set; }

        internal Func<DateTimeOffset> Clock { get; set; }

        internal TimeSpan Debounce { get; set; }

        /// <summary>
        /// Does something once after a while, on a thread of its own; disposing the answer before then means never. The copies of unsaved work wait with
        /// it, and not with <see cref="Scheduler"/>, whose waits end on the window's thread: a copy is needed most when that one hangs, and one
        /// that failed is tried again from a thread where no window's timer ticks.
        /// </summary>
        internal Func<TimeSpan, Action, IDisposable> Wait { get; set; } = (delay, action) => new Later(delay, action);

        /// <summary>Called as a project's name, state or save changed, on the thread that changed it and under no lock.</summary>
        internal Action Changed { get; set; }

        // No timer of its own (guard G13): what an action threw on a timer's thread would end Excel. Here it stays in the task.
        private sealed class Later : IDisposable
        {
            private readonly CancellationTokenSource _ended = new CancellationTokenSource();

            internal Later(TimeSpan delay, Action action) => _ = Do(delay, action);

            private async Task Do(TimeSpan delay, Action action)
            {
                await Task.Delay(delay, _ended.Token).ConfigureAwait(false);
                action();
            }

            public void Dispose() => _ended.Cancel();
        }
    }
}
