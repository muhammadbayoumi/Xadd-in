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
        // What the open workbook held, table by table, and the names the window gave since. Null while none is open.
        private Kept _book;

        /// <summary>Whether it knows a workbook of it that is open.</summary>
        internal bool HasBook => _book != null;

        /// <summary>
        /// Reads the cells of the open workbook and joins them with the project: what changed there since it was last read or written comes into the
        /// tables, by the rules of a save onto a changed file. The first time it is compared with what the file held. The project's own changes stay
        /// its own until <see cref="WriteTo"/>, and are not saved still. Called on the project's thread, while no save runs.
        /// </summary>
        /// <param name="cells">The workbook's tables.</param>
        /// <param name="questions">The questions the workbook holds, or null.</param>
        /// <exception cref="InvalidOperationException">A save is on its way.</exception>
        internal BookAnswer Meet(ITableReader cells, string questions)
        {
            if (cells == null) throw new ArgumentNullException(nameof(cells));
            TakeWhatCame();
            var tables = new List<TableContent>();
            int gone = 0;
            foreach (TableSchema schema in Product.Format.Tables)
            {
                ReadResult read = cells.Read(schema);
                if (read.Found) tables.Add(ContentOf(read.Snapshot));
                else if (read.Outcome != WriteOutcome.Missing) return new BookAnswer(read.Outcome, schema.DefaultName, read.Detail);
                else
                {
                    gone++;

                    // One the file never had is not gone there: it is as it starts.
                    if (_book == null && FileAsOpened != null && FileAsOpened.Missing.Contains(schema.TableId)) tables.Add(Product.Format.Starting(schema));
                }
            }
            if (gone == Product.Format.Tables.Count) return new BookAnswer(WriteOutcome.Missing, null, "The workbook has none of the project's tables.");

            Kept known;
            SaveSide here;
            lock (_gate)
            {
                if (_saves.Count > 0) throw new InvalidOperationException("A save is on its way.");
                known = _book ?? _kept;
                here = new SaveSide(_now.Values.ToList(), _questions);
            }
            IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> names = NamesOf(known);
            var there = new SaveSide(tables, questions);
            Joined joined = null;
            SaveJoin join = SaveJoin.Of(Product.Format, Hasher, known.Side, here, there, tableId => names[tableId]);
            joined = join.Joined;

            // A table that is gone there is remembered as it was: nothing there says otherwise.
            var held = new SaveSide(Product.Format.Tables.Select(s => tables.FirstOrDefault(t => t.TableId == s.TableId) ?? known.Tables[s.TableId]).ToList(), questions);
            var byThere = Product.Format.Tables.ToDictionary(s => s.TableId, s => (IReadOnlyDictionary<string, string>)NamesOn(joined.By(s.TableId, r => r.There), joined.By(s.TableId, r => r.Now)), StringComparer.Ordinal);
            PutIn(new Incoming(join.Side, Through(NamesOf(_kept), joined), new[] { joined }) { Book = held, BookNames = byThere });
            return new BookAnswer(joined.Notes.Count + joined.Arrivals.Count == 0 ? null : new ProjectNews(joined.Notes, joined.Arrivals));
        }

        // The rows of a side that are one row of the joined project, by their name there: their name now.
        private static Dictionary<string, string> NamesOn(IReadOnlyDictionary<string, JoinedRow> bySide, IReadOnlyDictionary<string, JoinedRow> byNow) =>
            bySide.Where(r => !string.IsNullOrEmpty(r.Value.Now) && byNow.ContainsKey(r.Value.Now)).ToDictionary(r => r.Key, r => r.Value.Now, TableReading.KeyComparer);

        // The names of a version's rows after a join. One that was deleted here and that the other program changed is there again, under its name there.
        private static IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Through(IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> names, Joined joined) =>
            names.ToDictionary(t => t.Key, t =>
            {
                IReadOnlyDictionary<string, JoinedRow> byHere = joined.By(t.Key, r => r.Here), byThere = joined.By(t.Key, r => r.Here == null ? r.There : null), byNow = joined.By(t.Key, r => r.Now);
                var now = new Dictionary<string, string>(TableReading.KeyComparer);
                var used = new HashSet<JoinedRow>();
                foreach (KeyValuePair<string, string> name in t.Value)
                {
                    JoinedRow row;
                    if (byHere.TryGetValue(name.Value, out row) && !string.IsNullOrEmpty(row.Now) && byNow.ContainsKey(row.Now) && used.Add(row)) now.Add(name.Key, row.Now);
                }
                foreach (KeyValuePair<string, JoinedRow> back in byThere.Where(b => !now.ContainsKey(b.Key) && !string.IsNullOrEmpty(b.Value.Now) && byNow.ContainsKey(b.Value.Now))) now.Add(back.Key, back.Value.Now);
                return (IReadOnlyDictionary<string, string>)now;
            }, StringComparer.Ordinal);

        // A table as it was read, with the blank rows that a snapshot leaves out.
        private static TableContent ContentOf(TableSnapshot table)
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
        /// right after <see cref="Meet"/>, on the project's thread. The workbook's version moves forward table by table, so what a refusal leaves out
        /// is written the next time.
        /// </summary>
        /// <param name="cells">The workbook's tables.</param>
        /// <returns>Where it stopped, or that all is written. The questions are the caller's to write then: <see cref="QuestionsForBook"/>.</returns>
        /// <exception cref="InvalidOperationException">No workbook was met.</exception>
        internal BookAnswer WriteTo(ITableStore cells)
        {
            if (cells == null) throw new ArgumentNullException(nameof(cells));
            if (_book == null) throw new InvalidOperationException("No workbook of the project was read.");
            foreach (TableSchema schema in Product.Format.Tables)
            {
                TableContent from = _book.Tables[schema.TableId], to = _now[schema.TableId];
                if (to.HoldsWhat(from)) continue;
                WriteResult result = new BookWriting(schema, from, to, _book.Names.All(schema.TableId)).Run(cells);
                if (result.Outcome != WriteOutcome.Written) return new BookAnswer(result.Outcome, schema.DefaultName, result.Detail);
                lock (_gate)
                {
                    var tables = _book.Tables.ToDictionary(t => t.Key, t => t.Key == schema.TableId ? to : t.Value, StringComparer.Ordinal);
                    Dictionary<string, IReadOnlyDictionary<string, string>> names = NamesOf(_book).ToDictionary(n => n.Key, n => n.Value, StringComparer.Ordinal);
                    names[schema.TableId] = Edits.Current.Tables[schema.TableId].Rows.Where(r => r.Key.Length > 0).GroupBy(r => r.Key, TableReading.KeyComparer).Where(g => g.Count() == 1)
                        .ToDictionary(g => g.Key, g => g.Key, TableReading.KeyComparer);
                    _book = new Kept(tables, _book.Questions, new WindowNames(Edits.Current, names));
                }
            }
            return new BookAnswer(null);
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
        /// The spreadsheet program saved the workbook to the project's own file: the file comes of what the workbook held, so that is what the file is
        /// compared with from here on. A row that was deleted there and saved stays deleted.
        /// </summary>
        internal void BookSaved()
        {
            if (_book == null) return;
            FileVersion version = _files.Remembered(ProjectFileRead.Of(Product.Format.Tables.Select(t => _book.Tables[t.TableId]).ToList(), new string[0], new UnreadCell[0], null, _book.Questions, _date1904));
            lock (_gate)
            {
                _kept = new Kept(_book.Tables, _book.Questions, new WindowNames(Edits.Current, NamesOf(_book))) { Version = version };
                _savedAt = _clock();
                CountDifferences();
            }
            _recovery?.Changed();
            _changed();
        }

        /// <summary>The workbook was closed there, saved or not. The project keeps what it holds.</summary>
        internal void BookClosed()
        {
            lock (_gate) _book = null;
        }
    }
}
