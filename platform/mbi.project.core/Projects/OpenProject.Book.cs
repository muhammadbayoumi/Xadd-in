using System;
using System.Collections.Generic;
using System.Linq;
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

        internal BookAnswer(WriteOutcome outcome, string table, string detail)
        {
            Outcome = outcome;
            Table = table;
            Detail = detail;
        }

        /// <summary>Written where it went well; else what the program answered, such as Busy while a cell is being edited there.</summary>
        internal WriteOutcome Outcome { get; } = WriteOutcome.Written;

        /// <summary>The name of the table it stopped at, or null.</summary>
        internal string Table { get; }

        /// <summary>A sentence for the log, or null.</summary>
        internal string Detail { get; }

        /// <summary>What came from the workbook, or null where nothing did.</summary>
        internal ProjectNews News { get; }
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

        // The tables with a formula somewhere in them. Which cell holds it is not known.
        private HashSet<string> _bookFormulas = new HashSet<string>(StringComparer.Ordinal);

        // What was written since the last read and is not known to be there as it was meant: a call was refused, or rows came, whose cells the program can
        // have filled.
        private readonly Dictionary<string, BookWriting> _unsure = new Dictionary<string, BookWriting>(StringComparer.Ordinal);

        // What the project held as it wrote that, and the names given since; null where nothing is unsure.
        private Kept _wrote;

        // The file as the spreadsheet program saved it, where its workbook could not be read since.
        private FileVersion _savedThere;

        /// <summary>Whether it knows a workbook of it that is open.</summary>
        internal bool HasBook => _book != null;

        /// <summary>
        /// Reads the cells of the open workbook and joins them with the project: what changed there since it was last read or written comes into the
        /// tables, by the rules of a save onto a changed file. The first time it is compared with what the file held. The project's own changes stay
        /// its own until <see cref="WriteTo"/>, and are not saved still. Called on the project's thread, while no save runs.
        /// </summary>
        /// <param name="cells">The workbook's tables.</param>
        /// <param name="questions">The questions the workbook holds, or null.</param>
        /// <returns>What came; or why the workbook could not be read, and then nothing is changed.</returns>
        /// <exception cref="InvalidOperationException">A save is on its way.</exception>
        internal BookAnswer Meet(ITableReader cells, string questions)
        {
            if (cells == null) throw new ArgumentNullException(nameof(cells));
            TakeWhatCame();
            Kept known;
            SaveSide here;
            IEnumerable<string> lacked;
            lock (_gate)
            {
                if (_saves.Count > 0) throw new InvalidOperationException("A save is on its way.");
                known = _book ?? _kept;
                lacked = _book != null ? _bookLacks : (IEnumerable<string>)_kept.Version?.Content.Missing ?? new string[0];
                here = new SaveSide(_now.Values.ToList(), _questions);
            }
            var lackedThen = new HashSet<string>(lacked, StringComparer.Ordinal);
            var lacks = new HashSet<string>(StringComparer.Ordinal);
            var formulas = new HashSet<string>(StringComparer.Ordinal);
            var tables = new Dictionary<string, TableContent>(StringComparer.Ordinal);
            foreach (TableSchema schema in Product.Format.Tables)
            {
                ReadResult read = cells.Read(schema);
                if (read.Found) tables.Add(schema.TableId, ContentOf(read.Snapshot));
                else if (read.Outcome == WriteOutcome.Missing) lacks.Add(schema.TableId);
                else return new BookAnswer(read.Outcome, schema.DefaultName, read.Detail);
                if (read.Found && read.Snapshot.HasFormulas) formulas.Add(schema.TableId);
            }
            if (tables.Count == 0) return new BookAnswer(WriteOutcome.Missing, null, "The workbook has none of the project's tables.");

            // What it held is known only now, where the last writing left that open.
            Dictionary<string, TableContent> held = known.Tables.ToDictionary(t => t.Key, t => t.Value, StringComparer.Ordinal);
            Dictionary<string, IReadOnlyDictionary<string, string>> names = NamesOf(known).ToDictionary(n => n.Key, n => n.Value, StringComparer.Ordinal);
            Dictionary<string, TableContent> mine = here.Tables.ToDictionary(t => t.TableId, StringComparer.Ordinal);
            var filled = new List<JoinArrival>();
            foreach (string tableId in _unsure.Keys.Where(tables.ContainsKey).ToList())
            {
                BookWriting.Found found = _unsure[tableId].After(tables[tableId]);
                IReadOnlyDictionary<string, string> since = _wrote.Names.All(tableId);
                held[tableId] = found.Known;
                names[tableId] = found.Names.Where(n => since.ContainsKey(n.Value)).ToDictionary(n => n.Key, n => since[n.Value], TableReading.KeyComparer);
                int told;
                mine[tableId] = Filled(tableId, mine[tableId], found, since, out told);
                if (told > 0) filled.Add(new JoinArrival(tableId, 0, 0, told));
            }

            // A table that went is remembered as it was, since nothing there says otherwise, and is told of once: one that was not there before is not gone.
            var there = new SaveSide(Product.Format.Tables.Where(s => tables.ContainsKey(s.TableId) || lackedThen.Contains(s.TableId))
                .Select(s => tables.TryGetValue(s.TableId, out TableContent table) ? table : held[s.TableId]).ToList(), questions);
            SaveJoin join = SaveJoin.Of(Product.Format, Hasher, new SaveSide(held.Values.ToList(), known.Questions), new SaveSide(mine.Values.ToList(), here.Questions), there, tableId => names[tableId]);
            Joined joined = join.Joined;
            var byThere = Product.Format.Tables.ToDictionary(s => s.TableId, s => (IReadOnlyDictionary<string, string>)NamesOn(joined.By(s.TableId, r => r.There), joined.By(s.TableId, r => r.Now)), StringComparer.Ordinal);
            var book = new SaveSide(Product.Format.Tables.Select(s => tables.TryGetValue(s.TableId, out TableContent table) ? table : held[s.TableId]).ToList(), questions);
            _bookLacks = lacks;
            _bookFormulas = formulas;
            bool wasUnsure = _unsure.Count > 0;
            _unsure.Clear();
            lock (_gate) _wrote = null;
            bool isNews = joined.Notes.Count + joined.Arrivals.Count + filled.Count > 0;
            if (!isNews && join.Side.Questions == here.Questions && join.Side.Tables.All(t => HoldsTheSame(t, _now[t.TableId])))
            {
                // Nothing came, so the records of the names go on as they are: they know rows that went, and that an Undo brings back.
                bool isAsItWas = !wasUnsure && book.Tables.All(t => HoldsTheSame(t, known.Tables[t.TableId]));
                lock (_gate) _book = new Kept(book.Tables.ToDictionary(t => t.TableId, StringComparer.Ordinal), questions, isAsItWas ? known.Names : new WindowNames(Edits.Current, byThere));
            }
            else PutIn(new Incoming(join.Side, Through(_kept, joined), new[] { joined }) { Book = book, BookNames = byThere });
            FileVersion saved;
            lock (_gate) saved = _savedThere;
            if (saved != null) FileIs(saved);
            return new BookAnswer(!isNews ? null : new ProjectNews(joined.Notes, joined.Arrivals.Concat(filled).ToList()));
        }

        // The window's table with what the program filled in rows that came from here, where the window has a blank there still. Cells of the user's own
        // columns come with no word; told: those of the product's.
        private TableContent Filled(string tableId, TableContent table, BookWriting.Found found, IReadOnlyDictionary<string, string> since, out int told)
        {
            told = 0;
            if (found.Filled.Count == 0) return table;
            TableSchema schema = Product.Format.Tables.First(t => t.TableId == tableId);
            string[] keys = new QuestionTables(Product.Format, Hasher, new[] { table }).KeysOf(tableId).ToArray();
            CellValue[][] rows = table.Rows.Select(r => r.ToArray()).ToArray();

            // Nothing was changed here since, so a row with no name is found too.
            bool isAsWritten = ReferenceEquals(table, _wrote.Tables[tableId]);
            foreach ((int written, string name, int column, CellValue value) in found.Filled)
            {
                string now;
                int[] same = isAsWritten ? new[] { written } : since.TryGetValue(name, out now) ? Enumerable.Range(0, keys.Length).Where(r => TableReading.KeyComparer.Equals(keys[r], now)).Take(2).ToArray() : new int[0];
                if (same.Length != 1 || column >= table.Headers.Count || !rows[same[0]][column].IsBlank) continue;
                rows[same[0]][column] = value;
                if (schema.FindColumn(TableHeaders.Normalize(table.Headers[column])) != null) told++;
            }
            return new TableContent(table.TableId, table.ExcelName, table.HeaderRow, table.Headers, rows);
        }

        /// <summary>
        /// Whether two tables hold the same data, as the join and the writing see it: blank rows are none, and a number one bit off, as a formula gives it,
        /// is the same.
        /// </summary>
        private static bool HoldsTheSame(TableContent a, TableContent b)
        {
            if (ReferenceEquals(a, b)) return true;
            if (!a.Headers.SequenceEqual(b.Headers, StringComparer.Ordinal)) return false;
            List<IReadOnlyList<CellValue>> mine = a.Rows.Where(r => !BookWriting.IsBlank(r)).ToList(), theirs = b.Rows.Where(r => !BookWriting.IsBlank(r)).ToList();
            return mine.Count == theirs.Count && Enumerable.Range(0, mine.Count).All(r => Enumerable.Range(0, a.Headers.Count).All(c => ProjectJoin.Alike(mine[r][c], theirs[r][c])));
        }

        // The rows of a side that are one row of the joined project, by their name there: their name now.
        private static Dictionary<string, string> NamesOn(IReadOnlyDictionary<string, JoinedRow> bySide, IReadOnlyDictionary<string, JoinedRow> byNow) =>
            bySide.Where(r => !string.IsNullOrEmpty(r.Value.Now) && byNow.ContainsKey(r.Value.Now)).ToDictionary(r => r.Key, r => r.Value.Now, TableReading.KeyComparer);

        // The names of a version's rows after a join. A row of that version that was deleted here, and that the other program changed, is there again under
        // its name there. One that only came there is no row of the version, though it may meet one of its name another time.
        private IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Through(Kept version, Joined joined)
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
                    if (byHere.TryGetValue(name.Value, out row) && IsOne(row) && used.Add(row)) now.Add(name.Key, row.Now);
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
        /// right after <see cref="Meet"/>, on the project's thread, once for each. Where a call is refused, or throws, what it left there is found by
        /// the next <see cref="Meet"/>, and the rest is written after that.
        /// </summary>
        /// <param name="cells">The workbook's tables.</param>
        /// <returns>
        /// Where it stopped, or that all is written; Missing with the name of a table that the workbook lacks and the project has rows for. The
        /// questions are the caller's to write then: <see cref="QuestionsForBook"/>.
        /// </returns>
        /// <exception cref="InvalidOperationException">No workbook was read, or none since the last writing.</exception>
        internal BookAnswer WriteTo(ITableStore cells)
        {
            if (cells == null) throw new ArgumentNullException(nameof(cells));
            if (_book == null || _unsure.Count > 0) throw new InvalidOperationException("The workbook is to be read first.");
            lock (_gate) _wrote = new Kept(Copy(), _questions, new WindowNames(Edits.Current));
            foreach (TableSchema schema in Product.Format.Tables.Where(s => !_bookLacks.Contains(s.TableId)))
            {
                var writing = new BookWriting(schema, _book.Tables[schema.TableId], _now[schema.TableId], _book.Names.All(schema.TableId), !_bookFormulas.Contains(schema.TableId));
                _unsure.Add(schema.TableId, writing);
                WriteResult result = writing.Run(cells);
                if (result.Outcome != WriteOutcome.Written) return new BookAnswer(result.Outcome, schema.DefaultName, result.Detail);
                if (writing.HasNewRows) continue;
                _unsure.Remove(schema.TableId);
                lock (_gate)
                {
                    Dictionary<string, TableContent> tables = _book.Tables.ToDictionary(t => t.Key, t => t.Key == schema.TableId ? writing.Meant : t.Value, StringComparer.Ordinal);
                    Dictionary<string, IReadOnlyDictionary<string, string>> names = NamesOf(_book).ToDictionary(n => n.Key, n => n.Value, StringComparer.Ordinal);
                    names[schema.TableId] = writing.MeantNames;
                    _book = new Kept(tables, _book.Questions, new WindowNames(Edits.Current, names));
                }
            }
            lock (_gate) if (_unsure.Count == 0) _wrote = null;
            TableSchema lost = Product.Format.Tables.FirstOrDefault(s => _bookLacks.Contains(s.TableId) && !_now[s.TableId].HoldsWhat(Product.Format.Starting(s)));
            return lost == null ? new BookAnswer(null) : new BookAnswer(WriteOutcome.Missing, lost.DefaultName, "The workbook has no table '" + lost.DefaultName + "' any more.");
        }

        /// <summary>The questions as the workbook is to hold them, or null for none, once every table is written.</summary>
        internal string QuestionsForBook
        {
            get { lock (_gate) return _questions; }
        }

        /// <summary>The questions were written into the workbook too.</summary>
        internal void WroteQuestions()
        {
            lock (_gate) if (_book != null) _book = new Kept(_book.Tables, _questions, _book.Names);
        }

        /// <summary>
        /// The spreadsheet program saved the workbook to the project's own file, whoever asked it to, and the file was read since. The workbook was read
        /// after that save too (<see cref="Meet"/>), or this waits until it is: then the file is what the project is compared with. A row that was deleted
        /// there and saved stays deleted. Until then the file counts as one that another program changed.
        /// </summary>
        /// <param name="file">What the file holds, as <see cref="IProjectFiles.OpenAsync"/> read it after the save.</param>
        /// <param name="isRead">Whether the workbook could be read after the save.</param>
        /// <exception cref="InvalidOperationException">A save is on its way.</exception>
        internal void BookSaved(FileVersion file, bool isRead)
        {
            if (file == null) throw new ArgumentNullException(nameof(file));
            lock (_gate)
            {
                if (_saves.Count > 0) throw new InvalidOperationException("A save is on its way.");
                if (_book == null) return;
                if (!isRead || _unsure.Count > 0)
                {
                    _savedThere = file;
                    return;
                }
            }
            FileIs(file);
        }

        // The file comes of the workbook, so its rows are the workbook's of the same names.
        private void FileIs(FileVersion file)
        {
            TakeWhatCame();
            lock (_gate)
            {
                _savedThere = null;
                _kept = new Kept(file.Content.Tables.ToDictionary(t => t.TableId, StringComparer.Ordinal), file.Content.OpenQuestions, new WindowNames(Edits.Current, NamesOf(_book))) { Version = file };
                _savedAt = _clock();
                CountDifferences();
            }
            _recovery?.Changed();
            _changed();
        }

        /// <summary>The workbook was closed there, saved or not. The project keeps what it holds.</summary>
        internal void BookClosed()
        {
            lock (_gate)
            {
                _book = null;
                _wrote = null;
                _savedThere = null;
            }
            _bookLacks.Clear();
            _bookFormulas.Clear();
            _unsure.Clear();
        }
    }
}
