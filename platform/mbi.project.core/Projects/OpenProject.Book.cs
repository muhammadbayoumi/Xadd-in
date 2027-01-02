using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using mbi.platform.editing;

namespace mbi.platform.projects
{
    /// <summary>How the project met a workbook of it that is open in a spreadsheet program, or wrote to it.</summary>
    internal sealed class BookAnswer
    {
        internal BookAnswer(ProjectNews news)
        {
            News = news;
        }

        internal BookAnswer(WriteOutcome outcome, string tableId, string detail, ProjectNews news = null)
        {
            Outcome = outcome;
            TableId = tableId;
            Detail = detail;
            News = news;
        }

        /// <summary>Written where it went well; else what the program answered, such as Busy while a cell is being edited there.</summary>
        internal WriteOutcome Outcome { get; } = WriteOutcome.Written;

        /// <summary>The id of the table it stopped at, or null.</summary>
        internal string TableId { get; }

        /// <summary>A sentence for the log, or null.</summary>
        internal string Detail { get; }

        /// <summary>What came from the workbook, or null where nothing did.</summary>
        internal ProjectNews News { get; }

        /// <summary>Whether everything else went into the workbook, though it lacks the table of <see cref="TableId"/>.</summary>
        internal bool IsRestThere { get; set; }

        /// <summary>Whether it stopped before it wrote, since nobody can see whether the project's file is read-only: its place does not answer.</summary>
        internal bool IsFileUnseen { get; set; }
    }

    /// <summary>What became of a file that the spreadsheet program saved.</summary>
    internal sealed class BookTaken
    {
        /// <summary>Whether the project is compared with it now. Else it counts as unsaved.</summary>
        internal bool IsTaken { get; set; }

        /// <summary>What came from it, or null.</summary>
        internal ProjectNews News { get; set; }

        /// <summary>Ends once the copy of unsaved work goes by it: a program that ended before would bring back what is saved.</summary>
        internal Task Copied { get; set; }
    }

    // A workbook of the project that a spreadsheet program has open, saved there or not (#1956, section 4.1). Two versions are remembered, and not one:
    // what the file held, and what the open workbook held as it was last read or written here. A file is compared with the first only, and a workbook
    // with the second only. So a workbook that is closed unsaved takes nothing from the project.
    public sealed partial class OpenProject
    {
        // What the open workbook held, table by table, and the names the window gave since. Null while none is open. Used on the project's thread alone.
        private Kept _book;

        // The tables it lacks. What _book has for one is what was there before it went.
        private HashSet<string> _bookLacks = new HashSet<string>(StringComparer.Ordinal);

        // Which cells of its tables hold a formula.
        private Dictionary<string, FormulaCells> _bookFormulas = new Dictionary<string, FormulaCells>(StringComparer.Ordinal);

        // What was written since the last read. Each writing is looked at right after it, so something is here only where that look was refused.
        private readonly Dictionary<string, BookWriting> _unsure = new Dictionary<string, BookWriting>(StringComparer.Ordinal);

        // What the project held as it wrote that, and the names given since; null where there is none.
        private Kept _wrote;

        // The questions that the workbook had, and those that it refused. Null where it refused none since the last look.
        private (string Old, string Tried)? _asked;

        /// <summary>Whether the last save that <see cref="SaveIn"/> asked for ended with no word of the program's on whether it took place.</summary>
        internal bool IsSaveUnseen { get; private set; }

        /// <summary>Whether it knows a workbook of it that is open.</summary>
        internal bool HasBook => _book != null;

        /// <summary>
        /// Reads the cells of the open workbook and joins them with the project: what changed there since it was last read or written comes into the
        /// tables, by the rules of a save onto a changed file. The first time it is compared with what the file held. The project's own changes stay
        /// its own until <see cref="WriteTo"/>, and are not saved still. Called on the project's thread, while no save runs.
        /// </summary>
        /// <param name="cells">The workbook's tables.</param>
        /// <param name="data">The workbook product document.</param>
        /// <param name="questions">The questions the workbook holds, or null.</param>
        /// <returns>What came; or why the workbook could not be read, and then nothing is changed.</returns>
        /// <exception cref="InvalidOperationException">A save is on its way.</exception>
        internal BookAnswer Meet(ITableReader cells, string questions, string data = null)
        {
            if (cells == null) throw new ArgumentNullException(nameof(cells));
            return Look(cells, questions, false, data);
        }

        // isWritten: whether all that the project has was written just now. A formula that gives something else than the project holds has the last word then.
        private BookAnswer Look(ITableReader cells, string questions, bool isWritten, string data)
        {
            NoSave();
            var lacks = new HashSet<string>(StringComparer.Ordinal);
            var formulas = new Dictionary<string, FormulaCells>(StringComparer.Ordinal);
            var tables = new Dictionary<string, TableContent>(StringComparer.Ordinal);
            foreach (TableSchema schema in Product.Format.Tables)
            {
                ReadResult read = cells.Read(schema);
                if (read.Found) tables.Add(schema.TableId, ContentOf(read.Snapshot));
                else if (read.Outcome == WriteOutcome.Missing) lacks.Add(schema.TableId);
                else return new BookAnswer(read.Outcome, schema.TableId, read.Detail);
                if (read.Found) formulas.Add(schema.TableId, new FormulaCells(read.Snapshot, schema));
            }
            return tables.Count == 0 ? new BookAnswer(WriteOutcome.Missing, null, "The workbook has none of the project's tables.") : new BookAnswer(TakeIn(tables, lacks, formulas, questions, isWritten, data));
        }

        private string _bookText, _equalText;

        private bool SameDocument(string text, string known)
        {
            if (text == known || (text == _bookText && known == _equalText)) return true;
            if (!ProjectDocument.Same(text, known)) return false;
            _bookText = text;
            _equalText = known;
            return true;
        }

        private void NoSave()
        {
            lock (_gate) if (_saves.Count > 0) throw new InvalidOperationException("A save is on its way.");
        }

        // tables: what the workbook holds by now. lacks: the tables it has not. file: the project's file, where that says so.
        private ProjectNews TakeIn(IReadOnlyDictionary<string, TableContent> tables, HashSet<string> lacks, Dictionary<string, FormulaCells> formulas, string questions, bool isWritten, string data, FileVersion file = null)
        {
            TakeWhatCame();
            Kept known;
            SaveSide here;
            IEnumerable<string> lacked;
            lock (_gate)
            {
                known = _book ?? _kept;
                lacked = _book != null ? _bookLacks : (IEnumerable<string>)_kept.Version?.Content.Missing ?? new string[0];
                here = new SaveSide(_now.Values.ToList(), _questions, ProjectData);
            }
            if (SameDocument(data, known.Data)) data = known.Data;
            else if (SameDocument(data, here.Data)) data = here.Data;
            var lackedThen = new HashSet<string>(lacked, StringComparer.Ordinal);

            // What it held is known only now, where the last writing left that open.
            Dictionary<string, TableContent> held = known.Tables.ToDictionary(t => t.Key, t => t.Value, StringComparer.Ordinal);
            Dictionary<string, IReadOnlyDictionary<string, string>> names = NamesOf(known).ToDictionary(n => n.Key, n => n.Value, StringComparer.Ordinal);
            Dictionary<string, TableContent> mine = here.Tables.ToDictionary(t => t.TableId, StringComparer.Ordinal);
            var worked = new Dictionary<string, WorkedOut>(StringComparer.Ordinal);

            // A write of the questions that was refused can have been done in part. What it left is no answer of the user's, and no new question.
            string knownQuestions = _asked != null && (questions == null || questions == _asked.Value.Old || questions == _asked.Value.Tried) ? questions : known.Questions;
            foreach (string tableId in tables.Keys)
            {
                IReadOnlyList<BookWriting.Tie> ties = new BookWriting.Tie[0];
                BookWriting writing;
                if (_unsure.TryGetValue(tableId, out writing))
                {
                    IReadOnlyDictionary<string, string> since = _wrote.Names.All(tableId), then;
                    held[tableId] = writing.After(tables[tableId], formulas[tableId], out then, out ties);
                    Dictionary<string, string> now = then.Where(n => since.ContainsKey(n.Value)).ToDictionary(n => n.Key, n => since[n.Value], TableReading.KeyComparer);

                    // A row that was to go and is there still can have come back here since, by an Undo.
                    Func<string, string, bool> isIn = IsIn(held.Values);
                    var used = new HashSet<string>(now.Values, TableReading.KeyComparer);
                    foreach (KeyValuePair<string, string> name in names[tableId].Where(n => !now.ContainsKey(n.Key) && isIn(tableId, n.Key) && !used.Contains(n.Value))) now.Add(name.Key, name.Value);
                    names[tableId] = now;

                    // The project can have been changed since.
                    if (!ReferenceEquals(mine[tableId], _wrote.Tables[tableId])) ties = BookWriting.Since(Product.Format.Tables.First(t => t.TableId == tableId), ties, _wrote.Tables[tableId], mine[tableId], since);
                }
                TableSchema schema = Product.Format.Tables.First(t => t.TableId == tableId);
                WorkedOut one = WorkedOut.Of(schema, t => KeysOf(tableId, t), formulas[tableId], held[tableId], mine[tableId], tables[tableId], names[tableId], ties, isWritten);
                worked.Add(tableId, one);

                // What was known stands in that order too, or the window would seem to have changed it.
                held[tableId] = BookWriting.InOrderOf(schema, tables[tableId], one.Known, KeysOf(tableId, one.Known).Where(k => k.Length > 0).Distinct(TableReading.KeyComparer).ToDictionary(k => k, TableReading.KeyComparer));
                mine[tableId] = BookWriting.InOrderOf(schema, tables[tableId], one.Here, one.Names);
                names[tableId] = one.Names;
            }

            // A table that went is remembered as it was, since nothing there says otherwise, and is told of once: one that was not there before is not gone.
            var there = new SaveSide(Product.Format.Tables.Where(s => tables.ContainsKey(s.TableId) || lackedThen.Contains(s.TableId))
                .Select(s => worked.TryGetValue(s.TableId, out WorkedOut table) ? table.There : held[s.TableId]).ToList(), questions, data);
            SaveJoin join = SaveJoin.Of(Product.Format, Hasher, new SaveSide(held.Values.ToList(), knownQuestions, known.Data), new SaveSide(mine.Values.ToList(), here.Questions, here.Data), there, tableId => names[tableId]);
            Joined joined = join.Joined;

            // What was in a table that is gone there now keeps its names: the table can come back.
            IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> through = Through(known, joined);
            var byThere = Product.Format.Tables.ToDictionary(s => s.TableId, s => there.Tables.Any(t => t.TableId == s.TableId) ? NamesOn(joined.By(s.TableId, r => r.There), joined.By(s.TableId, r => r.Now)) : through[s.TableId], StringComparer.Ordinal);
            var book = new SaveSide(Product.Format.Tables.Select(s => tables.TryGetValue(s.TableId, out TableContent table) ? table : held[s.TableId]).ToList(), questions, data);
            _bookLacks = lacks;
            _bookFormulas = formulas;
            _unsure.Clear();
            _asked = null;
            lock (_gate) _wrote = null;
            List<JoinNote> notes = joined.Notes.Concat(worked.Values.SelectMany(w => w.Notes)).ToList();
            List<JoinArrival> arrivals = joined.Arrivals.Concat(worked.Where(w => w.Value.Came > 0).Select(w => new JoinArrival(w.Key, 0, 0, w.Value.Came)))
                .GroupBy(a => a.TableId).Select(g => new JoinArrival(g.Key, g.Sum(a => a.Added), g.Sum(a => a.Deleted), g.Sum(a => a.Changed))).ToList();
            bool isNews = notes.Count + arrivals.Count > 0;
            if (isNews || join.Side.Data != here.Data || join.Side.Questions != here.Questions || !join.Side.Tables.All(t => HoldsTheSame(t, _now[t.TableId])))
                PutIn(new Incoming(join, Through(_kept, joined, worked), new[] { joined }) { Book = book, BookNames = byThere, File = file, Worked = worked });
            else
            {
                lock (_gate)
                {
                    BookIs(book, byThere, null, file);
                    if (file != null) CountDifferences();
                }
            }
            return isNews ? new ProjectNews(notes, arrivals) : null;
        }

        // Under the lock: what the open workbook holds, and what the window calls its rows. fileNames: what it calls those of the file, where that changed.
        // file: the project's file, where the workbook was saved to it.
        private void BookIs(SaveSide book, IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> names, IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> fileNames, FileVersion file)
        {
            _book = new Kept(book.Tables.ToDictionary(t => t.TableId, StringComparer.Ordinal), book.Questions, book.Data, new WindowNames(Edits.Current, names, (_book ?? _kept).Names, IsIn(book.Tables)));
            if (file != null) FileIs(file);
            else if (fileNames != null) _kept = new Kept(_kept.Tables, _kept.Questions, _kept.Data, new WindowNames(Edits.Current, fileNames, _kept.Names)) { Version = _kept.Version, IsOther = _kept.IsOther };
        }

        // Under the lock. The file comes of the workbook, so its rows are the workbook's of the same names. One that came to the workbook after that save is
        // none of its.
        private void FileIs(FileVersion file)
        {
            Func<string, string, bool> isIn = IsIn(file.Content.Tables);
            Dictionary<string, IReadOnlyDictionary<string, string>> names = NamesOf(_book).ToDictionary(t => t.Key, t => (IReadOnlyDictionary<string, string>)t.Value.Where(n => isIn(t.Key, n.Key)).ToDictionary(n => n.Key, n => n.Value, TableReading.KeyComparer), StringComparer.Ordinal);
            _kept = new Kept(file.Content.Tables.ToDictionary(t => t.TableId, StringComparer.Ordinal), file.Content.OpenQuestions,
                SameDocument(file.Content.ProjectData, _book.Data) ? _book.Data : file.Content.ProjectData, new WindowNames(Edits.Current, names, _book.Names, isIn)) { Version = file };
            _savedAt = _clock();
        }

        // Whether tables have a row of a name: the table, and the name.
        private Func<string, string, bool> IsIn(IEnumerable<TableContent> tables)
        {
            var had = new QuestionTables(Product.Format, Hasher, tables);
            Dictionary<string, HashSet<string>> keys = Product.Format.Tables.ToDictionary(t => t.TableId, t => new HashSet<string>(had.KeysOf(t.TableId), TableReading.KeyComparer), StringComparer.Ordinal);
            return (table, name) => keys[table].Contains(name);
        }

        // Tells of the project once its copy is right: after a save, whoever reads "Saved" finds no unsaved work of before it at the next start.
        private async Task TellOnceCopied()
        {
            await KeepUnsaved().ConfigureAwait(false);
            _changed();
        }

        private IReadOnlyList<string> KeysOf(string tableId, TableContent table) => new QuestionTables(Product.Format, Hasher, new[] { table }).KeysOf(tableId).ToList();

        /// <summary>
        /// Whether two tables hold the same data, as the join and the writing see it: blank rows are none, and a number one bit off, as a formula gives it,
        /// is the same. So is a column of the product that one of them lacks and the other has with nothing in it, as an Undo leaves one that came with its first
        /// value.
        /// </summary>
        private bool HoldsTheSame(TableContent a, TableContent b)
        {
            if (ReferenceEquals(a, b)) return true;
            TableSchema schema = Product.Format.Tables.First(t => t.TableId == a.TableId);
            TableContent whole = a;
            a = a.WithoutBlankOnes(schema, b);
            b = b.WithoutBlankOnes(schema, whole);
            if (!a.Headers.SequenceEqual(b.Headers, StringComparer.Ordinal)) return false;
            List<IReadOnlyList<CellValue>> mine = a.Rows.Where(r => !BookWriting.IsBlank(r)).ToList(), theirs = b.Rows.Where(r => !BookWriting.IsBlank(r)).ToList();
            return mine.Count == theirs.Count && Enumerable.Range(0, mine.Count).All(r => Enumerable.Range(0, a.Headers.Count).All(c => ProjectJoin.Alike(mine[r][c], theirs[r][c])));
        }

        // The rows of a side that are one row of the joined project, by their name there: their name now.
        private static Dictionary<string, string> NamesOn(IReadOnlyDictionary<string, JoinedRow> bySide, IReadOnlyDictionary<string, JoinedRow> byNow) =>
            bySide.Where(r => !string.IsNullOrEmpty(r.Value.Now) && byNow.ContainsKey(r.Value.Now)).ToDictionary(r => r.Key, r => r.Value.Now, TableReading.KeyComparer);

        // The names of a version's rows after a join. A row of that version that was deleted here, and that the other program changed, is there again under
        // its name there. One that only came there is no row of the version, though it may meet one of its name another time. worked: what formulas made of
        // the project before the join, by table.
        private IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Through(Kept version, Joined joined, IReadOnlyDictionary<string, WorkedOut> worked = null)
        {
            var had = new QuestionTables(Product.Format, Hasher, version.Tables.Values);
            return NamesOf(version).ToDictionary(t => t.Key, t =>
            {
                IReadOnlyDictionary<string, JoinedRow> byHere = joined.By(t.Key, r => r.Here), back = joined.By(t.Key, r => r.Here == null ? r.There : null), byNow = joined.By(t.Key, r => r.Now);
                var keys = new HashSet<string>(had.KeysOf(t.Key), TableReading.KeyComparer);
                var now = new Dictionary<string, string>(TableReading.KeyComparer);
                var used = new HashSet<JoinedRow>();
                bool IsOne(JoinedRow row) => !string.IsNullOrEmpty(row.Now) && byNow.ContainsKey(row.Now);
                foreach (KeyValuePair<string, string> name in t.Value)
                {
                    JoinedRow row;
                    WorkedOut formulas = null;
                    worked?.TryGetValue(t.Key, out formulas);
                    if (byHere.TryGetValue(formulas != null && formulas.Renamed.TryGetValue(name.Value, out string given) ? given : name.Value, out row) && IsOne(row) && used.Add(row)) now.Add(name.Key, row.Now);
                }
                foreach (KeyValuePair<string, JoinedRow> row in back.Where(b => keys.Contains(b.Key) && !now.ContainsKey(b.Key) && IsOne(b.Value))) now.Add(row.Key, row.Value.Now);
                return (IReadOnlyDictionary<string, string>)now;
            }, StringComparer.Ordinal);
        }

        /// <summary>A table as it was read, with the blank rows that a snapshot leaves out.</summary>
        internal static TableContent ContentOf(TableSnapshot table)
        {
            CellValue[] blank = Enumerable.Repeat(CellValue.Empty, table.Headers.Count).ToArray();
            Dictionary<int, RowSnapshot> rows = table.Rows.ToDictionary(r => r.SheetRow);
            return new TableContent(table.TableId, table.ExcelName, table.HeaderRow, table.Headers, Enumerable.Range(table.HeaderRow + 1, table.BodyRowCount).Select(sheetRow =>
            {
                RowSnapshot row;
                return rows.TryGetValue(sheetRow, out row) ? Enumerable.Range(0, table.Headers.Count).Select(row.At).ToArray() : blank;
            }));
        }

        /// <summary>
        /// Writes what the project has and the open workbook lacks into its cells, and nothing else: its other cells, sheets and formats stay. Asked
        /// after <see cref="Meet"/>, on the project's thread. The workbook is looked at again before this ends, since the program can have worked out
        /// some cells, or stopped inside a call that it refused: what is there then is known, and the rest is written the next time. Where that look is
        /// refused, that is the answer, and the next <see cref="Meet"/> finds it, as where something throws.
        /// </summary>
        /// <param name="cells">The workbook's tables.</param>
        /// <returns>
        /// Where it stopped, or that all is written, and what came with it; Missing with the name of a table that the workbook lacks and the project has
        /// rows for. The questions are the caller's to write then: <see cref="QuestionsForBook"/>.
        /// </returns>
        /// <exception cref="InvalidOperationException">No workbook was read, or none since the last writing; or a save is on its way.</exception>
        internal BookAnswer WriteTo(ITableStore cells)
        {
            if (cells == null) throw new ArgumentNullException(nameof(cells));
            if (_book == null || _unsure.Count > 0) throw new InvalidOperationException("The workbook is to be read first.");
            NoSave();
            lock (_gate)
            {
                _wrote = new Kept(Copy(), _questions, ProjectData, new WindowNames(Edits.Current));
            }
            BookAnswer stopped = null;
            bool hasLeft = false;
            foreach (TableSchema schema in Product.Format.Tables.Where(s => !_bookLacks.Contains(s.TableId)))
            {
                var writing = new BookWriting(schema, _book.Tables[schema.TableId], _wrote.Tables[schema.TableId], _book.Names.All(schema.TableId), _bookFormulas[schema.TableId]);
                _unsure.Add(schema.TableId, writing);
                WriteResult result = writing.Run(cells);
                if (!writing.HasCalled) _unsure.Remove(schema.TableId);
                hasLeft |= writing.HasLeft;
                if (result.Outcome == WriteOutcome.Written) continue;
                stopped = new BookAnswer(result.Outcome, schema.TableId, result.Detail);
                break;
            }

            // A table that is gone there and holds something here is not written, and a formula can go by it.
            TableSchema lost = Product.Format.Tables.FirstOrDefault(s => _bookLacks.Contains(s.TableId) && !_now[s.TableId].HoldsWhat(Product.Format.Starting(s)));
            BookAnswer look = new BookAnswer(null);
            if (_unsure.Count > 0 || hasLeft) look = Look(cells, _book.Questions, stopped == null && lost == null, _book.Data);
            else lock (_gate) _wrote = null;
            ProjectNews news = look.News;
            if (stopped != null) return new BookAnswer(stopped.Outcome, stopped.TableId, stopped.Detail, news);

            // It is all written, and what it made of that is not known.
            if (look.Outcome != WriteOutcome.Written) return look;
            return lost == null ? new BookAnswer(news) : new BookAnswer(WriteOutcome.Missing, lost.TableId, "The workbook has no table '" + lost.DefaultName + "' any more.", news) { IsRestThere = true };
        }

        /// <summary>The questions as the workbook is to hold them, or null for none, once every table is written.</summary>
        internal string QuestionsForBook
        {
            get { lock (_gate) return _questions; }
        }

        /// <summary>The questions were written into the workbook too.</summary>
        internal void WroteQuestions()
        {
            lock (_gate) if (_book != null) _book = new Kept(_book.Tables, _questions, _book.Data, _book.Names);
        }

        /// <summary>
        /// Brings an open workbook and the project together: what changed there comes in, and what the project has and the workbook lacks goes into its
        /// cells, with the questions that wait. The workbook is not saved, and the project counts as unsaved still. One that cannot be saved is
        /// left as it is, and refused where it lacks something: what is written into it could not be saved there. Called on the project's thread, while no save runs.
        /// </summary>
        /// <returns>What came, and where it stopped: then nothing after that is written.</returns>
        internal BookAnswer GiveTo(IOpenBook book) => Give(book, false);

        private BookAnswer Give(IOpenBook book, bool isSaving)
        {
            if (book == null) throw new ArgumentNullException(nameof(book));
            if (ReadOnlyReason != null) throw new InvalidOperationException("The project is read-only, and so is its workbook to it.");
            if (ProjectData == string.Empty) return new BookAnswer(WriteOutcome.Failed, null, ProjectDocument.Damaged(Product.Format.DataName));
            BookAnswer met = LookAt(book);
            if (ProjectData == string.Empty) return new BookAnswer(WriteOutcome.Failed, null, ProjectDocument.Damaged(Product.Format.DataName));
            if (met.Outcome != WriteOutcome.Written) return met;

            // Before anything is written, and not only where a value differs (#2816): a row can be replaced by one with its values. One that cannot be saved, or of which
            // that is not known, is never written into. Where it has all that the project has, it can still be shown as it is.
            WriteResult can = book.CanSave();
            if (can.Outcome != WriteOutcome.Written) return isSaving || IsAheadOfBook
                ? Heard(new BookAnswer(can.Outcome, null, can.Detail, met.News) { IsFileUnseen = can.Outcome == WriteOutcome.Failed }) : met;
            BookAnswer given = Heard(WriteTo(book.Cells));
            ProjectNews news = ProjectNews.Of(met.News, given.News);

            // The questions go with the rows they are about, also where a table is gone there.
            if (given.Outcome == WriteOutcome.Written || given.IsRestThere)
            {
                WriteResult asked = _book.Questions == QuestionsForBook ? WriteResult.Written : book.WriteQuestions(QuestionsForBook);
                if (asked.Outcome != WriteOutcome.Written)
                {
                    // It can have the old ones still, none, or the new ones: the next look tells which (TakeIn).
                    _asked = (_book.Questions, QuestionsForBook);
                    return Heard(new BookAnswer(asked.Outcome, null, asked.Detail, news));
                }
                WroteQuestions();
                if (_book.Data != ProjectData)
                {
                    WriteResult result = book is IBookData target ? target.WriteData(ProjectData, Product.Format.DataName)
                        : WriteResult.Fail(WriteOutcome.Failed, "This workbook cannot store project data.");
                    if (result.Outcome != WriteOutcome.Written) return Heard(new BookAnswer(result.Outcome, null, result.Detail, news));
                    lock (_gate) _book = new Kept(_book.Tables, _book.Questions, ProjectData, _book.Names);
                }
            }
            return new BookAnswer(given.Outcome, given.TableId, given.Detail, news) { IsRestThere = given.IsRestThere };
        }

        /// <summary>
        /// Saves the project through its open workbook: <see cref="GiveTo"/>, the results worked out now, and then the program saves it, with whatever else
        /// was changed in it. The file is to be read then, for <see cref="BookSaved"/>. A workbook that cannot be saved is left as it is.
        /// </summary>
        /// <param name="book">The workbook of the project's own file.</param>
        /// <param name="noResults">Why the results are not in it, or null.</param>
        /// <returns>What came, and where it stopped: then it is not saved.</returns>
        internal BookAnswer SaveIn(IOpenBook book, out string noResults)
        {
            noResults = null;
            BookAnswer given = Give(book, true);
            if (given.Outcome != WriteOutcome.Written) return given;
            ProjectFileResults results = ResultsAs(Name, out noResults);
            if (results != null) noResults = book.WriteResults(results);
            WriteResult saved = book.Save();
            IsSaveUnseen = saved.Outcome == WriteOutcome.Written && saved.Detail != null;
            return Heard(new BookAnswer(saved.Outcome, null, saved.Detail, given.News));
        }

        /// <summary>
        /// Whether the save that <see cref="SaveIn"/> asked for did not take place: the program did not say that it did, and the file holds something else than the
        /// workbook. Asked before <see cref="BookSaved"/>.
        /// </summary>
        /// <param name="file">What the file holds, read after the save.</param>
        internal bool IsNotSaved(FileVersion file) => IsSaveUnseen && _book != null && (!SameDocument(file.Content.ProjectData, _book.Data) || file.Content.OpenQuestions != _book.Questions
            || Product.Format.Tables.Any(t => !_bookLacks.Contains(t.TableId) && !HoldsTheSame(_book.Tables[t.TableId], file.Content.Tables.First(f => f.TableId == t.TableId))));

        /// <summary>What changed in an open workbook comes in (<see cref="Meet"/>).</summary>
        internal BookAnswer LookAt(IOpenBook book)
        {
            string questions;
            WriteResult asked = book.ReadQuestions(out questions);
            string data = _book == null ? _kept.Data : _book.Data;
            if (asked.Outcome == WriteOutcome.Written && book is IBookData source) asked = source.ReadData(out data);
            if ((_book ?? _kept).Data == string.Empty && data == null) data = string.Empty;
            return Heard(asked.Outcome == WriteOutcome.Written ? Meet(book.Cells, questions, data) : new BookAnswer(asked.Outcome, null, asked.Detail));
        }

        /// <summary>
        /// Whether its open workbook lacks something that the project holds. That can be so where nothing is unsaved: a value from there that was changed
        /// back to what the file has.
        /// </summary>
        internal bool IsAheadOfBook
        {
            get
            {
                lock (_gate)
                {
                    if (_book == null) return false;
                    string mark = Mark;
                    if (_ahead.Book != _book || _ahead.Mark != mark) _ahead = (_book, mark, _book.Data != ProjectData || _book.Questions != _questions || _now.Any(t => !HoldsTheSame(t.Value, _book.Tables[t.Key])));
                    return _ahead.IsAhead;
                }
            }
        }

        // The last answer: a window asks each time it draws its buttons.
        private (Kept Book, string Mark, bool IsAhead) _ahead;

        // What the program refused for no reason that a sentence tells is in the log.
        private BookAnswer Heard(BookAnswer answer)
        {
            if (answer.Outcome == WriteOutcome.Failed) _log.Warning("The open workbook of '" + Name + "' refused a call. " + answer.Detail);
            return answer;
        }

        /// <summary>
        /// The spreadsheet program saved the workbook to the project's own file, whoever asked it to, and the file was read since: from now on it is what the
        /// project is compared with. A row that was deleted there and saved stays deleted. Where the workbook could not be read after that save
        /// (<see cref="Meet"/>), the file says what it held, and that comes into the project. Asked before <see cref="BookClosed"/>. A file that cannot be
        /// read whole, or whose dates mean other days, is not taken: the project is unsaved then, and its next save says why it stops.
        /// </summary>
        /// <param name="file">What the file holds, as <see cref="IProjectFiles.OpenAsync"/> read it after the save.</param>
        /// <param name="isRead">Whether the workbook was read since that save.</param>
        /// <exception cref="InvalidOperationException">A save is on its way.</exception>
        internal BookTaken BookSaved(FileVersion file, bool isRead)
        {
            if (file == null) throw new ArgumentNullException(nameof(file));
            NoSave();
            TakeWhatCame();
            ProjectFileRead content = file.Content;
            if (content.Unread.Count > 0 || content.Date1904 != _date1904) return new BookTaken { Copied = FileIsOther() };
            bool hasBook = _book != null;
            var taken = new BookTaken { IsTaken = true };
            try
            {
                if (!isRead || !hasBook)
                {
                    taken.News = TakeIn(content.Tables.Where(t => !content.Missing.Contains(t.TableId)).ToDictionary(t => t.TableId, StringComparer.Ordinal), new HashSet<string>(content.Missing, StringComparer.Ordinal),
                        Product.Format.Tables.ToDictionary(t => t.TableId, t => new FormulaCells(content.Tables.First(f => f.TableId == t.TableId), content.Formulas, t), StringComparer.Ordinal), content.OpenQuestions, false, content.ProjectData, file);
                }
                else
                {
                    lock (_gate)
                    {
                        FileIs(file);
                        CountDifferences();
                    }
                }
            }
            finally
            {
                if (!hasBook) BookClosed();
                taken.Copied = TellOnceCopied();
            }
            return taken;
        }

        /// <summary>
        /// The project's file is another one by now, and what it holds is not known: the spreadsheet program saved it, and it could not be read. The project
        /// counts as unsaved until a save, and that looks at the file.
        /// </summary>
        /// <returns>Ends once the copy of unsaved work says so too.</returns>
        internal Task FileIsOther()
        {
            lock (_gate) _kept.IsOther = true;
            return TellOnceCopied();
        }

        /// <summary>The workbook was closed there, saved or not. The project keeps what it holds.</summary>
        internal void BookClosed()
        {
            lock (_gate)
            {
                _book = null;
                _bookText = _equalText = null;
                _wrote = null;
            }
            _bookLacks.Clear();
            _bookFormulas.Clear();
            _asked = null;
            IsSaveUnseen = false;
            _unsure.Clear();
        }
    }
}
