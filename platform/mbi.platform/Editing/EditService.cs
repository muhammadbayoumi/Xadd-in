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

        // Excel keeps 100 undo levels by default (facts-excel 3.1); the steps live in memory only (#764).
        private const int UndoDepth = 100;
        private readonly List<Step> _undo = new List<Step>();
        private readonly List<Step> _redo = new List<Step>();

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
                return Send(new Work(batch, StepKind.Edit, null));
            }
            finally
            {
                Flush();
            }
        }

        /// <summary>Checks, plans and runs a batch whose names are known; a refusal before any write ends the work at once.</summary>
        private EditTicket Send(Work work)
        {
            EditBatch batch = work.Batch;
            List<TableProblem> problems = ValueProblems(batch);
            EditTicket refused = problems.Count > 0
                ? EditTicket.Refused(batch, EditRefusal.InvalidValue, problems[0].Message, false, problems)
                : Plan(work);
            if (refused != null)
            {
                Drop(work);
                return refused;
            }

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

        /// <summary>Tries each waiting batch once now, in order; returns how many still wait.</summary>
        public int RetryPending()
        {
            try
            {
                if (ReadOnly)
                {
                    foreach (Work work in _queue)
                    {
                        _notes.Ended.Add(EditTicket.Refused(work.Batch, EditRefusal.ReadOnly, "The workbook is read-only.", work.PartlyWritten));
                        Drop(work);
                    }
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
        public void DiscardPending()
        {
            foreach (Work work in _queue) Drop(work);
            _queue.Clear();
        }

        /// <summary>Whether a written batch can be undone (design 3.6.7). Steps are kept in memory, never in the workbook.</summary>
        public bool CanUndo => _undo.Count > 0;

        /// <summary>Whether an undone batch can be written again.</summary>
        public bool CanRedo => _redo.Count > 0;

        /// <summary>The description of the batch <see cref="Undo"/> would undo; null when there is none.</summary>
        public string UndoDescription => CanUndo ? _undo[_undo.Count - 1].Description : null;

        /// <summary>The description of the batch <see cref="Redo"/> would write again; null when there is none.</summary>
        public string RedoDescription => CanRedo ? _redo[_redo.Count - 1].Description : null;

        /// <summary>
        /// Undoes the last written batch, as a batch of its own that passes every check <see cref="Submit"/> makes. It is refused,
        /// and the step kept, when a cell or row it wrote has been changed since, when the table has another number of rows, or
        /// while an edit waits. Calling it when <see cref="CanUndo"/> is false is the caller's mistake and throws.
        /// </summary>
        public EditTicket Undo() => Replay(_undo, StepKind.Undo);

        /// <summary>Writes again the batch undone last, by the same rules as <see cref="Undo"/>.</summary>
        public EditTicket Redo() => Replay(_redo, StepKind.Redo);

        /// <summary>
        /// Sends the inverse of the step on top of this stack (#764). It is refused while any batch waits, so a waiting
        /// undo never has its sets replaced by a newer edit's and at most one undo or redo is ever queued.
        /// </summary>
        private EditTicket Replay(List<Step> stack, StepKind kind)
        {
            if (stack.Count == 0) throw new InvalidOperationException(kind == StepKind.Undo ? "There is nothing to undo." : "There is nothing to redo.");
            Step step = stack[stack.Count - 1];
            EditBatch batch = Inverse(step);
            if (ReadOnly) return EditTicket.Refused(batch, EditRefusal.ReadOnly, "The workbook is read-only, so the window only shows it.");
            if (_queue.Count > 0) return EditTicket.Refused(batch, EditRefusal.Conflict, Queued);
            try
            {
                ReadStale();
                string changed = ChangedSince(step);
                if (changed != null) return EditTicket.Refused(batch, EditRefusal.Conflict, changed);
                stack.RemoveAt(stack.Count - 1);
                return Send(new Work(batch, kind, step));
            }
            finally
            {
                Flush();
            }
        }

        /// <summary>
        /// The batch that takes a step back: its sets back to what they were on the rows where they ended, its inserted rows
        /// deleted, and its deleted rows inserted again where they were, with every column the table had (#764).
        /// </summary>
        private EditBatch Inverse(Step step)
        {
            var batch = new EditBatch(step.Description);
            foreach (TableStep table in step.Tables)
            {
                TableSchema schema = _schemaOf[table.TableId];
                foreach (SetStep set in table.Sets.Where(s => !s.Row.Gone))
                    batch.Set(table.TableId, set.Row.Row, set.Header, set.Before);
                foreach ((string Key, int SheetRow) row in InsertedRows(schema, table))
                    batch.DeleteRow(table.TableId, new RowRef(row.Key, row.SheetRow));
                // A deleted row k (by position) goes back to r = p - k in the table without the batch's rows; counted on the
                // table with them, its position is r plus the inserted rows at or above r, which Plan takes off again.
                List<DeletedRow> deleted = table.Deletes.OrderBy(d => d.Position).ToList();
                for (int k = 0; k < deleted.Count; k++)
                {
                    int r = deleted[k].Position - k;
                    batch.InsertRow(table.TableId, r + table.Groups.Where(g => g.Position <= r).Sum(g => g.Rows.Count), deleted[k].Values);
                }
            }
            return batch;
        }

        /// <summary>Each row a step inserted, with its key and where it sits once the whole step is written.</summary>
        private static IEnumerable<(string Key, int SheetRow)> InsertedRows(TableSchema schema, TableStep table)
        {
            int above = 0;
            foreach (InsertedGroup group in table.Groups.OrderBy(g => g.Position))
            {
                for (int i = 0; i < group.Rows.Count; i++)
                    yield return (TableReading.KeyOf(schema, group.Rows[i]), table.HeaderRow + 1 + group.Position + above + i);
                above += group.Rows.Count;
            }
        }

        /// <summary>Why a step can no longer be taken back safely: a cell or row it wrote changed since, or the row count did.</summary>
        private string ChangedSince(Step step)
        {
            foreach (TableStep record in step.Tables)
            {
                TableSnapshot table;
                if (!_tables.TryGetValue(record.TableId, out table))
                    return "The table '" + _schemaOf[record.TableId].DefaultName + "' has not been read.";
                string changed = "The table '" + table.ExcelName + "' was changed by hand since, so the window will not overwrite it.";
                if (table.BodyRowCount != record.BodyCount) return changed;
                foreach (SetStep set in record.Sets.Where(s => !s.Row.Gone))
                {
                    RowSnapshot row = Find(table, set.Row.Row);
                    if (row == null || row[set.Header] != set.After) return changed;
                }
                List<IReadOnlyDictionary<string, CellValue>> values = record.Groups.OrderBy(g => g.Position).SelectMany(g => g.Rows).ToList();
                int n = 0;
                foreach ((string Key, int SheetRow) inserted in InsertedRows(_schemaOf[record.TableId], record))
                {
                    RowSnapshot row = Find(table, new RowRef(inserted.Key, inserted.SheetRow));
                    if (row == null || !Holds(table, row, values[n++])) return changed;
                }
            }
            return null;
        }

        /// <summary>Whether a row holds these values in every column the table has.</summary>
        private static bool Holds(TableSnapshot table, RowSnapshot row, IReadOnlyDictionary<string, CellValue> values) =>
            values.Where(v => table.Headers.Contains(v.Key, TableHeaders.Comparer)).All(v => row[v.Key] == v.Value);

        /// <summary>A batch that ended written becomes a step: an edit's on undo (and redo is cleared), an undo's on redo, a redo's on undo.</summary>
        private void Keep(Work work)
        {
            if (work.Record.IsEmpty) return;
            if (work.Kind == StepKind.Undo)
            {
                _redo.Add(work.Record);
                return;
            }
            _undo.Add(work.Record);
            if (_undo.Count > UndoDepth) _undo.RemoveAt(0);
            if (work.Kind == StepKind.Edit) _redo.Clear();
        }

        /// <summary>
        /// A batch that ended unwritten. An undo or redo with nothing written puts its step back; one partly written leaves
        /// the tables matching neither stack, so both are cleared; an edit partly written still clears redo.
        /// </summary>
        private void Drop(Work work)
        {
            if (work.PartlyWritten)
            {
                _redo.Clear();
                if (work.Kind != StepKind.Edit) _undo.Clear();
                return;
            }
            if (work.Kind == StepKind.Undo) _undo.Add(work.Source);
            else if (work.Kind == StepKind.Redo) _redo.Add(work.Source);
        }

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
        private EditTicket Plan(Work work)
        {
            EditBatch batch = work.Batch;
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
            foreach (Work emptied in _queue.Where(work => work.IsEmpty)) Drop(emptied);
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
                    Drop(work);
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
                if (work.Last.Status == EditStatus.Written) Keep(work);
                else Drop(work);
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
            int bodyCount = 0;
            // What this run writes, kept so the batch can be undone (#764).
            TableStep record = work.Record.For(tableId, table.HeaderRow);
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
                    expected = Expected(expected, ref basis, ref bodyCount, tableId);
                    foreach (RowSnapshot row in _tables[tableId].Rows.Where(r => setsByRow.Contains(r.SheetRow)))
                    {
                        string key = KeyAfter(schema, row, setsByRow[row.SheetRow]);
                        var now = new PlannedRow(tableId, new RowRef(key, row.SheetRow));
                        record.Sets.AddRange(setsByRow[row.SheetRow].Select(set => new SetStep(now, set.Header, set.Expected, set.Value)));
                        if (TableReading.KeyComparer.Equals(key, row.Key)) continue;
                        rekeyed.Add((row.Key, now));
                        Remap(tableId, Ref(row), now.Row);
                        int at = expected.FindIndex(e => e.SheetRow == row.SheetRow);
                        if (at >= 0) expected[at] = (key, row.SheetRow);
                    }
                }
            }

            // Every row the batch set here, in this run or an earlier one, follows the deletes and inserts, so the step ends
            // with where each one is.
            List<PlannedRow> tracked = record.Sets.Select(set => set.Row).Distinct().ToList();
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
                    TableSnapshot read = _tables[tableId];
                    foreach (int sheetRow in sheetRows)
                        record.Deletes.Add(new DeletedRow(sheetRow - table.HeaderRow - 1, AllValues(read, read.Rows.FirstOrDefault(r => r.SheetRow == sheetRow))));
                    expected = Expected(expected, ref basis, ref bodyCount, tableId).Where(e => Array.BinarySearch(sheetRows, e.SheetRow) < 0)
                                                          .Select(e => (e.Key, e.SheetRow - ~Array.BinarySearch(sheetRows, e.SheetRow)))
                                                          .ToList();
                    bodyCount -= sheetRows.Length;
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
                    expected = Expected(expected, ref basis, ref bodyCount, tableId).Select(e => (e.Key, e.SheetRow >= first ? e.SheetRow + count : e.SheetRow))
                                                          .Concat(group.Select((i, n) => (TableReading.KeyOf(schema, i.Source.Values), first + n)))
                                                          .OrderBy(e => e.Item2).ToList();
                    bodyCount += count;
                    record.Groups.Add(new InsertedGroup(group.Key, group.Select(i => i.Source.Values).ToList()));
                    Inserted(work, tableId, table.HeaderRow, group.Key, count, tracked);
                }
            }

            // Read the table again when anything was written, or when a refusal says it is not what the window saw.
            if (wrote)
            {
                record.BodyCount = bodyCount;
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
        private List<(string Key, int SheetRow)> Expected(List<(string Key, int SheetRow)> expected, ref TableSnapshot basis,
                                                          ref int bodyCount, string tableId)
        {
            TableSnapshot read = _tables[tableId];
            if (expected != null && ReferenceEquals(basis, read)) return expected;
            basis = read;
            bodyCount = read.BodyRowCount;
            return read.Rows.Select(r => (r.Key, r.SheetRow)).ToList();
        }

        /// <summary>A row's value in every column the table has, the user's own included; none for a blank row.</summary>
        private static IReadOnlyDictionary<string, CellValue> AllValues(TableSnapshot table, RowSnapshot row)
        {
            var values = new Dictionary<string, CellValue>(TableHeaders.Comparer);
            if (row == null) return values;
            foreach (string header in table.Headers)
            {
                if (!values.ContainsKey(header)) values.Add(header, row[header]);
            }
            return values;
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

        private enum StepKind
        {
            Edit,
            Undo,
            Redo,
        }

        /// <summary>One written batch, as it was written, so its inverse can be built (#764).</summary>
        private sealed class Step
        {
            public Step(string description)
            {
                Description = description;
            }

            public string Description { get; }
            public List<TableStep> Tables { get; } = new List<TableStep>();
            public bool IsEmpty => Tables.All(t => t.Sets.Count == 0 && t.Deletes.Count == 0 && t.Groups.Count == 0);

            public TableStep For(string tableId, int headerRow)
            {
                TableStep table = Tables.FirstOrDefault(t => t.TableId == tableId);
                if (table == null) Tables.Add(table = new TableStep(tableId, headerRow));
                return table;
            }
        }

        /// <summary>What a step wrote to one table, in the coordinates of the moment each part was written.</summary>
        private sealed class TableStep
        {
            public TableStep(string tableId, int headerRow)
            {
                TableId = tableId;
                HeaderRow = headerRow;
            }

            public string TableId { get; }
            public int HeaderRow { get; }
            public List<SetStep> Sets { get; } = new List<SetStep>();

            /// <summary>Each deleted row's body position in the table after the sets and before the deletes, with its values.</summary>
            public List<DeletedRow> Deletes { get; } = new List<DeletedRow>();

            /// <summary>Each insert group's body position in the table after the deletes, with its rows in order.</summary>
            public List<InsertedGroup> Groups { get; } = new List<InsertedGroup>();

            /// <summary>The body's row count once the step is written.</summary>
            public int BodyCount { get; set; }
        }

        private sealed class SetStep
        {
            public SetStep(PlannedRow row, string header, CellValue before, CellValue after)
            {
                Row = row;
                Header = header;
                Before = before;
                After = after;
            }

            /// <summary>The row, followed to where it ends.</summary>
            public PlannedRow Row { get; }
            public string Header { get; }
            public CellValue Before { get; }
            public CellValue After { get; }
        }

        private sealed class DeletedRow
        {
            public DeletedRow(int position, IReadOnlyDictionary<string, CellValue> values)
            {
                Position = position;
                Values = values;
            }

            public int Position { get; }
            public IReadOnlyDictionary<string, CellValue> Values { get; }
        }

        private sealed class InsertedGroup
        {
            public InsertedGroup(int position, List<IReadOnlyDictionary<string, CellValue>> rows)
            {
                Position = position;
                Rows = rows;
            }

            public int Position { get; }
            public List<IReadOnlyDictionary<string, CellValue>> Rows { get; }
        }

        /// <summary>What is left of one batch to write.</summary>
        private sealed class Work
        {
            public Work(EditBatch batch, StepKind kind, Step source)
            {
                Batch = batch;
                Kind = kind;
                Source = source;
                Record = new Step(source?.Description ?? batch.Description);
            }

            public EditBatch Batch { get; }

            /// <summary>Whether the batch is the module's edit, an undo or a redo.</summary>
            public StepKind Kind { get; }

            /// <summary>The step an undo or redo takes back, put back on its stack if nothing of it is written.</summary>
            public Step Source { get; }

            /// <summary>What the batch has written so far, the step it becomes once all of it is written.</summary>
            public Step Record { get; }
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
