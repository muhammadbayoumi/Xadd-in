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
            var tables = new Dictionary<string, TableContent>(StringComparer.Ordinal);
            foreach (TableSchema schema in Product.Format.Tables)
            {
                ReadResult read = cells.Read(schema);
                if (read.Found) tables.Add(schema.TableId, ContentOf(read.Snapshot));
                else if (read.Outcome == WriteOutcome.Missing) lacks.Add(schema.TableId);
                else return new BookAnswer(read.Outcome, schema.DefaultName, read.Detail);
            }
            if (tables.Count == 0) return new BookAnswer(WriteOutcome.Missing, null, "The workbook has none of the project's tables.");

            // A table that went is remembered as it was, since nothing there says otherwise, and is told of once: one that was not there before is not gone.
            var held = new SaveSide(Product.Format.Tables.Select(s => tables.TryGetValue(s.TableId, out TableContent table) ? table : known.Tables[s.TableId]).ToList(), questions);
            var there = new SaveSide(held.Tables.Where(t => !lacks.Contains(t.TableId) || lackedThen.Contains(t.TableId)).ToList(), questions);
            IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> names = NamesOf(known);
            SaveJoin join = SaveJoin.Of(Product.Format, Hasher, known.Side, here, there, tableId => names[tableId]);
            Joined joined = join.Joined;
            var byThere = Product.Format.Tables.ToDictionary(s => s.TableId, s => (IReadOnlyDictionary<string, string>)NamesOn(joined.By(s.TableId, r => r.There), joined.By(s.TableId, r => r.Now)), StringComparer.Ordinal);
            _bookLacks = lacks;

            // Where nothing came, the records of the names go on as they are: they know rows that went, and that an Undo brings back.
            if (joined.Notes.Count + joined.Arrivals.Count == 0 && join.Side.Questions == here.Questions && join.Side.Tables.All(t => t.HoldsWhat(_now[t.TableId], ProjectJoin.Alike)))
            {
                bool isAsItWas = _book != null && held.Tables.All(t => t.HoldsWhat(_book.Tables[t.TableId]));
                lock (_gate) _book = new Kept(held.Tables.ToDictionary(t => t.TableId, StringComparer.Ordinal), questions, isAsItWas ? _book.Names : new WindowNames(Edits.Current, byThere));
                return new BookAnswer(null);
            }
            PutIn(new Incoming(join.Side, Through(_kept, joined), new[] { joined }) { Book = held, BookNames = byThere });
            return new BookAnswer(joined.Notes.Count + joined.Arrivals.Count == 0 ? null : new ProjectNews(joined.Notes, joined.Arrivals));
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
        /// right after <see cref="Meet"/>, on the project's thread. What is remembered of the workbook moves forward with every call that it took, so
        /// what a refusal leaves out is written the next time, and what was written is not taken for the user's own work there.
        /// </summary>
        /// <param name="cells">The workbook's tables.</param>
        /// <returns>
        /// Where it stopped, or that all is written; Missing with the name of a table that the workbook lacks and the project has rows for. The
        /// questions are the caller's to write then: <see cref="QuestionsForBook"/>.
        /// </returns>
        /// <exception cref="InvalidOperationException">No workbook was met.</exception>
        internal BookAnswer WriteTo(ITableStore cells)
        {
            if (cells == null) throw new ArgumentNullException(nameof(cells));
            if (_book == null) throw new InvalidOperationException("No workbook of the project was read.");
            var filled = new List<TableContent>();
            BookAnswer answer = null;
            foreach (TableSchema schema in Product.Format.Tables.Where(s => !_bookLacks.Contains(s.TableId)))
            {
                TableContent to = _now[schema.TableId];
                var writing = new BookWriting(schema, _book.Tables[schema.TableId], to, _book.Names.All(schema.TableId));
                WriteResult result = writing.Run(cells);
                TableContent holds = writing.Holds;
                lock (_gate)
                {
                    var tables = _book.Tables.ToDictionary(t => t.Key, t => t.Key == schema.TableId ? holds : t.Value, StringComparer.Ordinal);
                    Dictionary<string, IReadOnlyDictionary<string, string>> names = NamesOf(_book).ToDictionary(n => n.Key, n => n.Value, StringComparer.Ordinal);
                    names[schema.TableId] = writing.Names;
                    _book = new Kept(tables, _book.Questions, new WindowNames(Edits.Current, names));
                }
                TableContent own = WithOwnColumns(schema, to, holds, writing.RowsHere);
                if (own != null) filled.Add(own);
                if (result.Outcome == WriteOutcome.Written) continue;
                answer = new BookAnswer(result.Outcome, schema.DefaultName, result.Detail);
                break;
            }

            // What the program filled in the user's own columns, such as with a formula of theirs, is theirs: it comes in with no word.
            if (filled.Count > 0)
            {
                _tables.Put(filled.ToArray());
                foreach (TableContent table in filled) Edits.MarkChanged(ChangeOrigin.Manual, table.TableId);
                Edits.ReadChanged();
            }
            if (answer != null) return answer;
            TableSchema lost = Product.Format.Tables.FirstOrDefault(s => _bookLacks.Contains(s.TableId) && !_now[s.TableId].HoldsWhat(Product.Format.Starting(s)));
            return lost == null ? new BookAnswer(null) : new BookAnswer(WriteOutcome.Missing, lost.DefaultName, "The workbook has no table '" + lost.DefaultName + "' any more.");
        }

        // The project's table with what the workbook holds in the columns that are no product's, or null where it holds the same.
        private static TableContent WithOwnColumns(TableSchema schema, TableContent table, TableContent holds, IReadOnlyList<int> rowsHere)
        {
            if (!table.Headers.SequenceEqual(holds.Headers, StringComparer.Ordinal)) return null;
            int[] own = Enumerable.Range(0, table.Headers.Count).Where(c => schema.FindColumn(TableHeaders.Normalize(table.Headers[c])) == null).ToArray();
            CellValue[][] rows = table.Rows.Select(r => r.ToArray()).ToArray();
            bool isOther = false;
            for (int r = 0; r < rowsHere.Count; r++)
            {
                if (rowsHere[r] < 0) continue;
                foreach (int c in own)
                {
                    if (ProjectJoin.Alike(rows[rowsHere[r]][c], holds.Rows[r][c])) continue;
                    rows[rowsHere[r]][c] = holds.Rows[r][c];
                    isOther = true;
                }
            }
            return isOther ? new TableContent(table.TableId, table.ExcelName, table.HeaderRow, table.Headers, rows) : null;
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
        /// The spreadsheet program saved the workbook to the project's own file, whoever asked it to: the file holds what the cells do. So they are read
        /// first, as <see cref="Meet"/> does, and that is what the file is compared with from here on. A row that was deleted there and saved stays
        /// deleted. What is only here, or in a table that the workbook lacks, is not saved.
        /// </summary>
        /// <param name="cells">The workbook's tables.</param>
        /// <param name="questions">The questions the workbook holds, or null.</param>
        /// <returns>As of <see cref="Meet"/>. Where the workbook could not be read, the file is compared with what it held before: nothing is lost by that.</returns>
        /// <exception cref="InvalidOperationException">A save is on its way.</exception>
        internal BookAnswer BookSaved(ITableReader cells, string questions)
        {
            BookAnswer met = Meet(cells, questions);
            if (met.Outcome != WriteOutcome.Written) return met;
            Dictionary<string, TableContent> tables = Product.Format.Tables.ToDictionary(s => s.TableId, s => _bookLacks.Contains(s.TableId) ? Product.Format.Starting(s) : _book.Tables[s.TableId], StringComparer.Ordinal);
            FileVersion version = _files.Remembered(ProjectFileRead.Of(Product.Format.Tables.Select(s => tables[s.TableId]).ToList(), _bookLacks.ToList(), new UnreadCell[0], null, questions, _date1904));
            lock (_gate)
            {
                _kept = new Kept(tables, questions, new WindowNames(Edits.Current, NamesOf(_book))) { Version = version };
                _savedAt = _clock();
                CountDifferences();
            }
            _recovery?.Changed();
            _changed();
            return met;
        }

        /// <summary>The workbook was closed there, saved or not. The project keeps what it holds.</summary>
        internal void BookClosed()
        {
            lock (_gate) _book = null;
            _bookLacks.Clear();
        }
    }
}
