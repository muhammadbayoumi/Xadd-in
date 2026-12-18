using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using mbi.platform.hosting;

namespace mbi.platform.editing
{
    /// <summary>
    /// The edit model of one module's tables in one workbook (design 3.6.4, 3.6.5). The tables stay the only copy:
    /// <see cref="Current"/> is what the store last read, and a batch is checked, proved and written through the store at
    /// once. A batch Excel refuses for now waits, with no timer (D-S3, CR-S3), and is tried again on
    /// <see cref="RetryPending"/> and at the next <see cref="Submit"/>, in the order submitted. Every member runs on the
    /// host's thread; events are raised after the state has settled, so a handler may call back in.
    /// </summary>
    public sealed class EditService
    {
        private readonly ITableStore _store;
        private readonly IContentHasher _hasher;
        private readonly List<TableSchema> _schemas;
        private readonly Dictionary<string, TableSchema> _schemaOf = new Dictionary<string, TableSchema>(StringComparer.Ordinal);
        private readonly Dictionary<string, TableSnapshot> _tables = new Dictionary<string, TableSnapshot>(StringComparer.Ordinal);
        private readonly HashSet<string> _stale = new HashSet<string>(StringComparer.Ordinal);

        // Tables the window wrote that Excel would not let it read back yet, with the re-keys to name once it does.
        private readonly Dictionary<string, Unread> _unread = new Dictionary<string, Unread>(StringComparer.Ordinal);
        private readonly List<Work> _queue = new List<Work>();
        private Notes _notes = new Notes();
        private long _reads;

        /// <summary>Creates the service over a module's schemas; nothing is read until <see cref="Reload"/>.</summary>
        public EditService(IEnumerable<TableSchema> schemas, ITableStore store, IContentHasher hasher)
        {
            if (schemas == null) throw new ArgumentNullException(nameof(schemas));
            _store = store ?? throw new ArgumentNullException(nameof(store));
            _hasher = hasher ?? throw new ArgumentNullException(nameof(hasher));
            _schemas = schemas.ToList();
            foreach (TableSchema schema in _schemas)
            {
                if (schema == null) throw new ArgumentException("A schema is missing.", nameof(schemas));
                if (_schemaOf.ContainsKey(schema.TableId))
                    throw new ArgumentException("Two schemas have the id '" + schema.TableId + "'.", nameof(schemas));
                _schemaOf.Add(schema.TableId, schema);
            }
            Current = new WorkbookSnapshot(new TableSnapshot[0], 0, _hasher);
        }

        /// <summary>The tables as the store last read them; waiting edits are not in it (see <see cref="Pending"/>).</summary>
        public WorkbookSnapshot Current { get; private set; }

        /// <summary>
        /// Whether the workbook is read-only. A read-only workbook is view-only: every batch is refused with
        /// <see cref="EditRefusal.ReadOnly"/> and nothing is kept (D-S4 #171, option B).
        /// </summary>
        public bool ReadOnly { get; set; }

        /// <summary>The batches Excel has not accepted yet, oldest first.</summary>
        public IReadOnlyList<PendingEdit> Pending =>
            new ReadOnlyCollection<PendingEdit>(_queue.Select(work => work.ToPending()).ToList());

        /// <summary>Raised after the tables changed, with what changed.</summary>
        public event EventHandler<ModelChange> ModelChanged;

        /// <summary>Raised when a waiting batch ends, written or refused; not for one discarded or replaced.</summary>
        public event EventHandler<EditTicket> PendingEnded;

        /// <summary>
        /// Reads every table again. A table that is gone leaves <see cref="Current"/>; one Excel would not read now keeps
        /// its last snapshot and is read again before the next edit.
        /// </summary>
        public void Reload()
        {
            foreach (TableSchema schema in _schemas) ReadAgain(schema, ChangeOrigin.Reload);
            Flush();
        }

        /// <summary>
        /// Submits one gesture and returns at once: Written, Waiting or Refused (design 3.6.4). Value rules come first, then
        /// keys on the state after the whole batch, then the store's proof. A table id or a header the schemas do not
        /// know is the module's mistake and throws.
        /// </summary>
        public EditTicket Submit(EditBatch batch)
        {
            if (batch == null) throw new ArgumentNullException(nameof(batch));
            CheckNames(batch);
            if (ReadOnly) return EditTicket.Refused(batch, EditRefusal.ReadOnly, "The workbook is read-only, so the window only shows it.");
            if (batch.IsEmpty) return EditTicket.Written(batch);

            try
            {
                ReadStale();
                List<TableProblem> problems = ValueProblems(batch);
                if (problems.Count > 0) return EditTicket.Refused(batch, EditRefusal.InvalidValue, problems[0].Message, false, problems);

                Work work;
                EditTicket refused = Plan(batch, out work);
                if (refused != null) return refused;

                Replace(work);
                _queue.Add(work);
                try
                {
                    RetryQueue(work);
                }
                catch
                {
                    // The caller gets the exception, not a ticket, so the batch is not kept to be written later.
                    _queue.Remove(work);
                    throw;
                }
                if (_queue.Contains(work)) return work.Last ?? EditTicket.Waiting(batch, WaitReason.Queued, Queued);
                _notes.Ended.Remove(work.Last);
                return work.Last;
            }
            finally
            {
                Flush();
            }
        }

        /// <summary>Tries each waiting batch once now, in order; returns how many still wait.</summary>
        public int RetryPending()
        {
            try
            {
                if (ReadOnly)
                {
                    foreach (Work work in _queue)
                        _notes.Ended.Add(EditTicket.Refused(work.Batch, EditRefusal.ReadOnly, "The workbook is read-only.", work.PartlyWritten));
                    _queue.Clear();
                    return 0;
                }
                ReadStale();
                RetryQueue(null);
                return _queue.Count;
            }
            finally
            {
                Flush();
            }
        }

        /// <summary>Drops every waiting batch; what was already written stays.</summary>
        public void DiscardPending() => _queue.Clear();

        /// <summary>Whether a written batch can be undone (design 3.6.7). Steps are kept in memory, never in the workbook.</summary>
        public bool CanUndo => throw new NotImplementedException();

        /// <summary>Whether an undone batch can be written again.</summary>
        public bool CanRedo => throw new NotImplementedException();

        /// <summary>The description of the batch <see cref="Undo"/> would undo; null when there is none.</summary>
        public string UndoDescription => throw new NotImplementedException();

        /// <summary>The description of the batch <see cref="Redo"/> would write again; null when there is none.</summary>
        public string RedoDescription => throw new NotImplementedException();

        /// <summary>
        /// Undoes the last written batch, as a batch of its own that passes every check <see cref="Submit"/> makes. It is refused,
        /// and the step kept, when a cell or row it wrote has been changed since, when the table has another number of rows, or
        /// while an edit waits. Calling it when <see cref="CanUndo"/> is false is the caller's mistake and throws.
        /// </summary>
        public EditTicket Undo() => throw new NotImplementedException();

        /// <summary>Writes again the batch undone last, by the same rules as <see cref="Undo"/>.</summary>
        public EditTicket Redo() => throw new NotImplementedException();

        private void CheckNames(EditBatch batch)
        {
            foreach (CellSet set in batch.Sets)
            {
                if (SchemaOf(set.TableId).FindColumn(set.Header) == null)
                    throw new ArgumentException("The table '" + set.TableId + "' has no column '" + set.Header + "'.", nameof(batch));
            }
            foreach (RowInsert insert in batch.Inserts)
            {
                TableSchema schema = SchemaOf(insert.TableId);
                foreach (string header in insert.Values.Keys)
                {
                    if (schema.FindColumn(header) == null)
                        throw new ArgumentException("The table '" + insert.TableId + "' has no column '" + header + "'.", nameof(batch));
                }
            }
            foreach (RowDelete delete in batch.Deletes) SchemaOf(delete.TableId);
        }

        private TableSchema SchemaOf(string tableId)
        {
            TableSchema schema;
            if (!_schemaOf.TryGetValue(tableId, out schema)) throw new ArgumentException("No schema has the id '" + tableId + "'.");
            return schema;
        }

        /// <summary>Stage 1 (design 3.6.4 step 1): the read path's own check of each value. An inserted row's blanks pass.</summary>
        private List<TableProblem> ValueProblems(EditBatch batch)
        {
            var problems = new List<TableProblem>();
            foreach (CellSet set in batch.Sets)
            {
                TableProblem problem = TableReading.CheckCell(SchemaOf(set.TableId), set.Header, set.Value, set.Row.Key, set.Row.SheetRow);
                if (problem != null) problems.Add(problem);
            }
            foreach (RowInsert insert in batch.Inserts)
            {
                TableSchema schema = SchemaOf(insert.TableId);
                string key = TableReading.KeyOf(schema, insert.Values);
                foreach (KeyValuePair<string, CellValue> value in insert.Values.Where(v => !v.Value.IsBlank))
                {
                    TableProblem problem = TableReading.CheckCell(schema, value.Key, value.Value, key, 0);
                    if (problem != null) problems.Add(problem);
                }
            }
            return problems;
        }

        /// <summary>Finds every row in <see cref="Current"/>, keeps each cell's value as the proof, and checks the keys.</summary>
        private EditTicket Plan(EditBatch batch, out Work work)
        {
            work = new Work(batch);
            TableSnapshot table;
            EditTicket unknown;
            foreach (CellSet set in batch.Sets)
            {
                if ((unknown = Known(batch, set.TableId, out table)) != null) return unknown;
                RowSnapshot row = Find(table, set.Row);
                if (row == null) return Gone(batch, set.Row, false);
                work.Sets.Add(new PlannedSet(set.TableId, Ref(row), set.Header, row[set.Header], set.Value));
            }
            foreach (RowDelete delete in batch.Deletes)
            {
                if ((unknown = Known(batch, delete.TableId, out table)) != null) return unknown;
                RowSnapshot row = Find(table, delete.Row);
                if (row == null) return Gone(batch, delete.Row, false);
                work.Deletes.Add(new PlannedRow(delete.TableId, Ref(row)));
            }
            foreach (RowInsert insert in batch.Inserts)
            {
                if ((unknown = Known(batch, insert.TableId, out table)) != null) return unknown;
                if (insert.Position > table.BodyRowCount)
                {
                    return EditTicket.Refused(batch, EditRefusal.Conflict, "The table '" + table.ExcelName + "' has no body position " +
                                                                           Number(insert.Position) + " now.");
                }
                // Positions count the rows before the batch; the batch's deletes run first, so the rows above them go. The count
                // is taken here, where the batch saw its rows (a sort later keeps the slot), and the position stays in the
                // table's own rows, so earlier batches' deletes and inserts move it as they move every row.
                int above = work.Deletes.Count(d => d.TableId == insert.TableId && d.Row.SheetRow - table.HeaderRow - 1 < insert.Position);
                work.Inserts.Add(new PlannedInsert(insert, insert.Position, above));
            }

            foreach (string tableId in work.Tables)
            {
                List<TableProblem> problems = KeyProblems(work, tableId, _tables[tableId]);
                if (problems.Count > 0) return EditTicket.Refused(batch, EditRefusal.DuplicateKey, problems[0].Message, false, problems);
            }
            return null;
        }

        /// <summary>
        /// Keys judged on the state after the whole batch (#137 lane call 1): a key the batch sets or inserts that another
        /// row would hold, by the read's own rule. Rows that already shared a key and that the batch leaves alone are the
        /// read's finding, not this.
        /// </summary>
        private List<TableProblem> KeyProblems(Work work, string tableId, TableSnapshot table)
        {
            TableSchema schema = _schemaOf[tableId];
            ILookup<int, PlannedSet> setsByRow = work.Sets.Where(s => s.TableId == tableId).ToLookup(s => s.Row.SheetRow);
            var deleted = new HashSet<int>(work.Deletes.Where(d => d.TableId == tableId).Select(d => d.Row.SheetRow));
            var after = new List<(string Key, int SheetRow)>();
            var changed = new List<bool>();
            foreach (RowSnapshot row in table.Rows)
            {
                if (deleted.Contains(row.SheetRow)) continue;
                string key = KeyAfter(schema, row, setsByRow[row.SheetRow]);
                after.Add((key, row.SheetRow));
                changed.Add(!TableReading.KeyComparer.Equals(key, row.Key));
            }
            foreach (PlannedInsert insert in work.Inserts.Where(i => i.Source.TableId == tableId))
            {
                after.Add((TableReading.KeyOf(schema, insert.Source.Values), 0));
                changed.Add(true);
            }
            return TableReading.RepeatedKeys(after).Where((problem, i) => problem != null && changed[i]).ToList();
        }

        /// <summary>The key a row has once these sets on it are written.</summary>
        private static string KeyAfter(TableSchema schema, RowSnapshot row, IEnumerable<PlannedSet> sets)
        {
            List<PlannedSet> keySets = sets.Where(s => schema.KeyHeaders.Contains(s.Header, TableHeaders.Comparer)).ToList();
            if (keySets.Count == 0) return row.Key;
            var values = new Dictionary<string, CellValue>(TableHeaders.Comparer);
            foreach (string header in schema.KeyHeaders) values[header] = row[header];
            foreach (PlannedSet set in keySets) values[set.Header] = set.Value;
            return TableReading.KeyOf(schema, values);
        }

        /// <summary>A newer set of a cell an older batch still waits to set replaces it (design 3.6.4 step 6).</summary>
        private void Replace(Work newer)
        {
            foreach (Work older in _queue)
            {
                older.Sets.RemoveAll(old => newer.Sets.Any(set => set.TableId == old.TableId && EditBatch.SameRow(set.Row, old.Row) &&
                                                                  TableHeaders.Comparer.Equals(set.Header, old.Header)));
            }
            _queue.RemoveAll(work => work.IsEmpty);
        }

        /// <summary>
        /// Runs the waiting batches in order until one still waits; the ones after it wait behind it. A batch other than the
        /// one being submitted ends with a ticket even when the store throws, since no caller holds it.
        /// </summary>
        private void RetryQueue(Work submitted)
        {
            while (_queue.Count > 0)
            {
                Work work = _queue[0];
                try
                {
                    work.Last = Run(work);
                }
                catch
                {
                    // A store that throws leaves the tables unknown: the batch is dropped and every table read before the next edit.
                    _queue.Remove(work);
                    _stale.UnionWith(_schemaOf.Keys);
                    if (work != submitted)
                    {
                        _notes.Ended.Add(EditTicket.Refused(work.Batch, EditRefusal.Failed,
                                                            "Excel failed while the window wrote this edit.", work.PartlyWritten));
                    }
                    throw;
                }
                if (work.Last.Status == EditStatus.Waiting) break;
                _queue.RemoveAt(0);
                _notes.Ended.Add(work.Last);
            }
            for (int i = 1; i < _queue.Count; i++)
            {
                _queue[i].WaitingFor = WaitReason.Queued;
                _queue[i].Last = EditTicket.Waiting(_queue[i].Batch, WaitReason.Queued, Queued);
            }
        }

        /// <summary>Writes what is left of a batch, table by table; a part written is taken off it.</summary>
        private EditTicket Run(Work work)
        {
            foreach (string tableId in work.Tables)
            {
                EditTicket end = RunTable(work, tableId);
                if (end != null) return end;
            }
            return EditTicket.Written(work.Batch);
        }

        private EditTicket RunTable(Work work, string tableId)
        {
            TableSchema schema = _schemaOf[tableId];
            if (_stale.Contains(tableId))
            {
                // An earlier write here was not read back: the rows are found only on what the table holds now.
                ReadResult read = ReadAgain(schema, ChangeOrigin.Reload);
                if (!read.Found) return Stop(work, WriteResult.Fail(read.Outcome, read.Detail));
            }
            TableSnapshot table;
            if (!_tables.TryGetValue(tableId, out table)) return NotRead(work, tableId);
            string gone = Resolve(work, tableId, table);
            if (gone != null) return Refuse(work, schema, EditRefusal.Conflict, gone);
            List<TableProblem> problems = KeyProblems(work, tableId, table);
            if (problems.Count > 0)
                return EditTicket.Refused(work.Batch, EditRefusal.DuplicateKey, problems[0].Message, work.PartlyWritten, problems);

            // The rows whose key the sets change, followed through the deletes and inserts so the change names where they end.
            var rekeyed = new List<(string OldKey, PlannedRow Row)>();
            // The table the window expects once its writes here are in, by key and sheet row (#555 re-review 2, R1 S1).
            List<(string Key, int SheetRow)> expected = null;
            TableSnapshot basis = null;
            bool wrote = false;
            EditTicket end = null;

            List<PlannedSet> sets = work.Sets.Where(s => s.TableId == tableId).ToList();
            if (sets.Count > 0)
            {
                WriteResult result = WithRetry(work, schema, () =>
                    _store.Write(schema, sets.Select(s => new CellWrite(s.Row, s.Header, s.Expected, s.Value)).ToList()));
                if (result.Outcome != WriteOutcome.Written) end = Stop(work, result);
                else
                {
                    work.Sets.RemoveAll(s => s.TableId == tableId);
                    wrote = work.PartlyWritten = true;
                    ILookup<int, PlannedSet> setsByRow = sets.ToLookup(s => s.Row.SheetRow);
                    expected = Expected(expected, ref basis, tableId);
                    foreach (RowSnapshot row in _tables[tableId].Rows.Where(r => setsByRow.Contains(r.SheetRow)))
                    {
                        string key = KeyAfter(schema, row, setsByRow[row.SheetRow]);
                        if (TableReading.KeyComparer.Equals(key, row.Key)) continue;
                        var now = new PlannedRow(tableId, new RowRef(key, row.SheetRow));
                        rekeyed.Add((row.Key, now));
                        Remap(tableId, Ref(row), now.Row);
                        int at = expected.FindIndex(e => e.SheetRow == row.SheetRow);
                        if (at >= 0) expected[at] = (key, row.SheetRow);
                    }
                }
            }

            List<PlannedRow> tracked = rekeyed.Select(r => r.Row).ToList();
            List<PlannedRow> deletes = work.Deletes.Where(d => d.TableId == tableId).ToList();
            if (end == null && deletes.Count > 0)
            {
                WriteResult result = WithRetry(work, schema, () => _store.DeleteRows(schema, deletes.Select(d => d.Row).ToList()));
                if (result.Outcome != WriteOutcome.Written) end = Stop(work, result);
                else
                {
                    work.Deletes.RemoveAll(d => d.TableId == tableId);
                    wrote = work.PartlyWritten = true;
                    int[] sheetRows = deletes.Select(d => d.Row.SheetRow).OrderBy(r => r).ToArray();
                    expected = Expected(expected, ref basis, tableId).Where(e => Array.BinarySearch(sheetRows, e.SheetRow) < 0)
                                                          .Select(e => (e.Key, e.SheetRow - ~Array.BinarySearch(sheetRows, e.SheetRow)))
                                                          .ToList();
                    Deleted(work, tableId, table.HeaderRow, sheetRows, tracked);
                }
            }

            // Lowest rows first, so a position above is not moved by an insert below it.
            foreach (IGrouping<int, PlannedInsert> group in work.Inserts.Where(i => i.Source.TableId == tableId)
                                                                       .GroupBy(i => i.Position - i.OwnDeletesAbove)
                                                                       .OrderByDescending(g => g.Key).ToList())
            {
                if (end != null) break;
                WriteResult result = _store.InsertRows(schema, group.Key, group.Select(i => i.Source.Values).ToList());
                if (result.Outcome != WriteOutcome.Written) end = Stop(work, result);
                else
                {
                    work.Inserts.RemoveAll(group.Contains);
                    wrote = work.PartlyWritten = true;
                    int first = table.HeaderRow + 1 + group.Key, count = group.Count();
                    expected = Expected(expected, ref basis, tableId).Select(e => (e.Key, e.SheetRow >= first ? e.SheetRow + count : e.SheetRow))
                                                          .Concat(group.Select((i, n) => (TableReading.KeyOf(schema, i.Source.Values), first + n)))
                                                          .OrderBy(e => e.Item2).ToList();
                    Inserted(work, tableId, table.HeaderRow, group.Key, count, tracked);
                }
            }

            // Read the table again when anything was written, or when a refusal says it is not what the window saw.
            if (wrote)
            {
                List<KeyChange> changes = rekeyed.Select(r => new KeyChange(tableId, r.OldKey, r.Row.Row.Key, r.Row.Row.SheetRow)).ToList();
                if (ReadAgain(schema, ChangeOrigin.Window).Found) _notes.Rekeyed.AddRange(changes);
                else if (_stale.Contains(tableId))
                {
                    _unread[tableId] = new Unread(changes, expected);
                }
            }
            else if (end != null && end.Status == EditStatus.Refused)
            {
                ReadAgain(schema, ChangeOrigin.Reload);
            }
            return end;
        }

        /// <summary>
        /// The table the window expects, by key and sheet row: the one kept, while the table read last is the one it was
        /// built on; otherwise the last read, which holds every step written before it, as a sort's read again does
        /// (#555 re-review 3).
        /// </summary>
        private List<(string Key, int SheetRow)> Expected(List<(string Key, int SheetRow)> expected, ref TableSnapshot basis, string tableId)
        {
            TableSnapshot read = _tables[tableId];
            if (expected != null && ReferenceEquals(basis, read)) return expected;
            basis = read;
            return read.Rows.Select(r => (r.Key, r.SheetRow)).ToList();
        }

        /// <summary>A row a sort moved: read the table again once, find each row by its key, and try once more (3.6.4 step 3).</summary>
        private WriteResult WithRetry(Work work, TableSchema schema, Func<WriteResult> call)
        {
            WriteResult result = call();
            if (result.Outcome != WriteOutcome.Moved) return result;
            ReadResult read = ReadAgain(schema, ChangeOrigin.Reload);
            if (!read.Found) return WriteResult.Fail(read.Outcome, read.Detail);
            string gone = Resolve(work, schema.TableId, read.Snapshot);
            if (gone != null) return WriteResult.Fail(WriteOutcome.Conflict, gone);
            result = call();
            return result.Outcome == WriteOutcome.Moved ? WriteResult.Fail(WriteOutcome.Conflict, result.Detail) : result;
        }

        /// <summary>A store refusal: the batch waits when Excel is busy or the cell is locked, and is refused otherwise.</summary>
        private static EditTicket Stop(Work work, WriteResult result)
        {
            switch (result.Outcome)
            {
                case WriteOutcome.Busy:
                case WriteOutcome.Locked:
                    work.WaitingFor = result.Outcome == WriteOutcome.Busy ? WaitReason.Busy : WaitReason.Locked;
                    return EditTicket.Waiting(work.Batch, work.WaitingFor, result.Detail);
                case WriteOutcome.Conflict:
                case WriteOutcome.Moved:
                    return EditTicket.Refused(work.Batch, EditRefusal.Conflict, result.Detail, work.PartlyWritten);
                case WriteOutcome.Missing:
                    return EditTicket.Refused(work.Batch, EditRefusal.Missing, result.Detail, work.PartlyWritten);
                default:
                    return EditTicket.Refused(work.Batch, EditRefusal.Failed, result.Detail, work.PartlyWritten);
            }
        }

        /// <summary>Refuses what is left of a batch after reading its table again, so the window shows what is there now.</summary>
        private EditTicket Refuse(Work work, TableSchema schema, EditRefusal refusal, string detail)
        {
            ReadAgain(schema, work.PartlyWritten ? ChangeOrigin.Window : ChangeOrigin.Reload);
            return EditTicket.Refused(work.Batch, refusal, detail, work.PartlyWritten);
        }

        /// <summary>Points a batch's rows at where they are now; the reason when one is gone.</summary>
        private static string Resolve(Work work, string tableId, TableSnapshot table)
        {
            foreach (PlannedRow planned in work.Rows.Where(r => r.TableId == tableId))
            {
                RowSnapshot row = planned.Gone ? null : Find(table, planned.Row);
                if (row == null) return GoneText(planned.Row);
                planned.Row = Ref(row);
            }
            return null;
        }

        /// <summary>The rows of the other batches in this table, still there, and those the caller follows too.</summary>
        private IEnumerable<PlannedRow> Following(Work running, string tableId, IEnumerable<PlannedRow> also) =>
            _queue.Where(w => w != running).SelectMany(w => w.Rows).Concat(also).Where(r => r.TableId == tableId && !r.Gone);

        /// <summary>
        /// The window deleted these sheet rows (sorted): the rows below move up, and the batches still waiting follow, so a
        /// row named by a blank or repeated key is never taken for the one that moved into its place (#555 gate). A batch's
        /// own inserts keep their position in the table's rows and take off their own deletes when they run.
        /// </summary>
        private void Deleted(Work running, string tableId, int headerRow, int[] sheetRows, IEnumerable<PlannedRow> also)
        {
            foreach (PlannedRow row in Following(running, tableId, also).ToList())
            {
                int at = Array.BinarySearch(sheetRows, row.Row.SheetRow);
                if (at >= 0) row.Gone = true;
                else row.Row = new RowRef(row.Row.Key, row.Row.SheetRow - ~at);
            }
            int[] positions = sheetRows.Select(r => r - headerRow - 1).ToArray();
            foreach (PlannedInsert insert in _queue.Where(w => w != running).SelectMany(w => w.Inserts).Where(i => i.Source.TableId == tableId))
            {
                int at = Array.BinarySearch(positions, insert.Position);
                insert.Position -= at >= 0 ? at : ~at;
            }
        }

        /// <summary>The window inserted rows at this body position: the rows from it down move down, and waiting batches follow.</summary>
        private void Inserted(Work running, string tableId, int headerRow, int position, int count, IEnumerable<PlannedRow> also)
        {
            foreach (PlannedRow row in Following(running, tableId, also).Where(r => r.Row.SheetRow - headerRow - 1 >= position).ToList())
                row.Row = new RowRef(row.Row.Key, row.Row.SheetRow + count);
            // A later insert at the same position goes below these rows, as appends keep their order.
            foreach (PlannedInsert insert in _queue.Where(w => w != running).SelectMany(w => w.Inserts)
                                                   .Where(i => i.Source.TableId == tableId && i.Position >= position))
                insert.Position += count;
        }

        /// <summary>A key the window wrote is carried into the batches still waiting, which named the row by its old key.</summary>
        private void Remap(string tableId, RowRef old, RowRef now)
        {
            foreach (PlannedRow row in _queue.SelectMany(w => w.Rows).Where(r => r.TableId == tableId && !r.Gone && EditBatch.SameRow(r.Row, old)))
                row.Row = now;
        }

        /// <summary>
        /// The row with this key at this sheet row; failing that, the one row with this key when the key is not blank, as a
        /// sort or an insert above leaves it. The store still proves every value, so a wrong guess is a conflict, never a write.
        /// </summary>
        private static RowSnapshot Find(TableSnapshot table, RowRef row)
        {
            RowSnapshot byKey = null;
            int count = 0;
            foreach (RowSnapshot candidate in table.Rows)
            {
                if (!TableReading.KeyComparer.Equals(candidate.Key, row.Key)) continue;
                if (candidate.SheetRow == row.SheetRow) return candidate;
                byKey = candidate;
                count++;
            }
            return row.Key.Length > 0 && count == 1 ? byKey : null;
        }

        private void ReadStale()
        {
            foreach (string tableId in _stale.ToList()) ReadAgain(_schemaOf[tableId], ChangeOrigin.Reload);
        }

        /// <summary>
        /// Reads one table again and notes the change. A read after the window's own write names no re-keys here (the batch
        /// names them); any other names those <see cref="TableDiff"/> finds. The first read of a table the window wrote and
        /// could not read back is the window's change, with the re-keys that write kept, then those the user made by hand
        /// meanwhile: the read compared with the table the window expected after its write, so the rows the window moved are
        /// matched where it put them, and a hand re-key of a key the window wrote follows the window's.
        /// </summary>
        private ReadResult ReadAgain(TableSchema schema, ChangeOrigin origin)
        {
            string tableId = schema.TableId;
            ReadResult read = _store.Read(schema);
            TableSnapshot before;
            _tables.TryGetValue(tableId, out before);
            Unread unread;
            if (read.Found)
            {
                _stale.Remove(tableId);
                _tables[tableId] = read.Snapshot;
                bool windows = _unread.TryGetValue(tableId, out unread);
                if (windows)
                {
                    _unread.Remove(tableId);
                    origin = ChangeOrigin.Window;
                    _notes.Rekeyed.AddRange(unread.Rekeyed);
                }
                IEnumerable<Rekey> byHand = windows
                    ? TableDiff.Rekeys(unread.Expected, read.Snapshot.Rows.Select(r => (r.Key, r.SheetRow)).ToList())
                    : origin != ChangeOrigin.Window && before != null
                        ? TableDiff.Compare(schema, before, read.Snapshot).Rekeyed
                        : Enumerable.Empty<Rekey>();
                foreach (Rekey rekey in byHand) _notes.Rekeyed.Add(new KeyChange(tableId, rekey.OldKey, rekey.NewKey, rekey.SheetRow));
                _notes.Changed(origin, tableId);
                return read;
            }

            if (read.Outcome == WriteOutcome.Missing)
            {
                _stale.Remove(tableId);
                _unread.Remove(tableId);
                if (_tables.Remove(tableId)) _notes.Changed(origin, tableId);
            }
            else
            {
                _stale.Add(tableId);
            }
            return read;
        }

        /// <summary>Publishes what changed: a new <see cref="Current"/>, then the events, once the state has settled.</summary>
        private void Flush()
        {
            Notes notes = _notes;
            _notes = new Notes();
            if (notes.Tables.Count > 0)
            {
                _reads++;
                Current = new WorkbookSnapshot(_schemas.Where(s => _tables.ContainsKey(s.TableId)).Select(s => _tables[s.TableId]), _reads, _hasher);
                ChangeOrigin origin = notes.Origin ?? ChangeOrigin.Reload;
                ModelChanged?.Invoke(this, new ModelChange(origin, notes.Tables, notes.Rekeyed));
            }
            foreach (EditTicket ticket in notes.Ended) PendingEnded?.Invoke(this, ticket);
        }

        /// <summary>The table to plan a batch on; a refusal when it was never read, or when a write of the window's is not read back.</summary>
        private EditTicket Known(EditBatch batch, string tableId, out TableSnapshot table)
        {
            if (!_tables.TryGetValue(tableId, out table))
                return EditTicket.Refused(batch, EditRefusal.Missing, "The table '" + _schemaOf[tableId].DefaultName + "' has not been read.");
            if (!_unread.ContainsKey(tableId)) return null;
            return EditTicket.Refused(batch, EditRefusal.Conflict, "Excel has not let the window read the table '" + table.ExcelName +
                                                                   "' again since its last edit, so the rows it shows may have moved.");
        }

        private EditTicket NotRead(Work work, string tableId) =>
            EditTicket.Refused(work.Batch, EditRefusal.Missing, "The table '" + _schemaOf[tableId].DefaultName + "' has not been read.",
                               work.PartlyWritten);

        private static EditTicket Gone(EditBatch batch, RowRef row, bool partlyWritten) =>
            EditTicket.Refused(batch, EditRefusal.Conflict, GoneText(row), partlyWritten);

        private static string GoneText(RowRef row) =>
            "Row " + Number(row.SheetRow) + " no longer holds the key '" + TableReading.DisplayKey(row.Key) + "'.";

        private static RowRef Ref(RowSnapshot row) => new RowRef(row.Key, row.SheetRow);

        private const string Queued = "An earlier edit is still waiting for Excel.";

        private static string Number(int number) => number.ToString(CultureInfo.InvariantCulture);

        /// <summary>What a public call changed, published by <see cref="Flush"/>.</summary>
        private sealed class Notes
        {
            public readonly List<string> Tables = new List<string>();
            public readonly List<KeyChange> Rekeyed = new List<KeyChange>();
            public readonly List<EditTicket> Ended = new List<EditTicket>();
            public ChangeOrigin? Origin;

            /// <summary>The window's own write names the change; otherwise the first origin noted does.</summary>
            public void Changed(ChangeOrigin origin, string tableId)
            {
                if (!Tables.Contains(tableId)) Tables.Add(tableId);
                if (Origin == null || origin == ChangeOrigin.Window) Origin = origin;
            }
        }

        /// <summary>What the window wrote to a table it could not read back yet.</summary>
        private sealed class Unread
        {
            public Unread(List<KeyChange> rekeyed, List<(string Key, int SheetRow)> expected)
            {
                Rekeyed = rekeyed;
                Expected = expected;
            }

            /// <summary>The re-keys the window's sets made, named once the table is read.</summary>
            public List<KeyChange> Rekeyed { get; }

            /// <summary>The rows the window expects the table to hold after its write, by key and sheet row.</summary>
            public List<(string Key, int SheetRow)> Expected { get; }
        }

        /// <summary>A row a batch names: a row it deletes, or the row of a cell it sets.</summary>
        private class PlannedRow
        {
            public PlannedRow(string tableId, RowRef row)
            {
                TableId = tableId;
                Row = row;
            }

            public string TableId { get; }

            /// <summary>Where the row is now, as the window's own writes and the reads since moved it.</summary>
            public RowRef Row { get; set; }

            /// <summary>Whether an earlier batch deleted the row.</summary>
            public bool Gone { get; set; }
        }

        private sealed class PlannedSet : PlannedRow
        {
            public PlannedSet(string tableId, RowRef row, string header, CellValue expected, CellValue value) : base(tableId, row)
            {
                Header = TableHeaders.Normalize(header);
                Expected = expected;
                Value = value;
            }

            public string Header { get; }
            public CellValue Expected { get; }
            public CellValue Value { get; }
        }

        private sealed class PlannedInsert
        {
            public PlannedInsert(RowInsert source, int position, int ownDeletesAbove)
            {
                Source = source;
                Position = position;
                OwnDeletesAbove = ownDeletesAbove;
            }

            public RowInsert Source { get; }

            /// <summary>The body position before the batch's own deletes, moved by earlier batches' deletes and inserts.</summary>
            public int Position { get; set; }

            /// <summary>The batch's own deletes above the position, counted where the batch saw them; taken off when it runs.</summary>
            public int OwnDeletesAbove { get; }
        }

        /// <summary>What is left of one batch to write.</summary>
        private sealed class Work
        {
            public Work(EditBatch batch)
            {
                Batch = batch;
            }

            public EditBatch Batch { get; }
            public List<PlannedSet> Sets { get; } = new List<PlannedSet>();
            public List<PlannedRow> Deletes { get; } = new List<PlannedRow>();
            public List<PlannedInsert> Inserts { get; } = new List<PlannedInsert>();
            public WaitReason WaitingFor { get; set; }
            public bool PartlyWritten { get; set; }

            /// <summary>How the batch's last run ended.</summary>
            public EditTicket Last { get; set; }

            public bool IsEmpty => Sets.Count == 0 && Deletes.Count == 0 && Inserts.Count == 0;

            /// <summary>Every row the batch still names.</summary>
            public IEnumerable<PlannedRow> Rows => Sets.Concat(Deletes);

            /// <summary>The tables the batch still touches: those it sets cells in, then deletes from, then inserts into.</summary>
            public IReadOnlyList<string> Tables =>
                Sets.Select(s => s.TableId).Concat(Deletes.Select(d => d.TableId)).Concat(Inserts.Select(i => i.Source.TableId))
                    .Distinct(StringComparer.Ordinal).ToList();

            public PendingEdit ToPending() => new PendingEdit(Batch, WaitingFor,
                new ReadOnlyCollection<CellSet>(Sets.Select(s => new CellSet(s.TableId, s.Row, s.Header, s.Value)).ToList()),
                new ReadOnlyCollection<RowInsert>(Inserts.Select(i => i.Source).ToList()),
                new ReadOnlyCollection<RowDelete>(Deletes.Select(d => new RowDelete(d.TableId, d.Row)).ToList()));
        }
    }
}
