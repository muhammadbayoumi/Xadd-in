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
    public sealed partial class EditService
    {
        private readonly ITableStore _store;
        private readonly IContentHasher _hasher;
        private readonly List<TableSchema> _schemas;
        private readonly Dictionary<string, TableSchema> _schemaOf = new Dictionary<string, TableSchema>(StringComparer.Ordinal);
        private readonly Dictionary<string, TableSnapshot> _tables = new Dictionary<string, TableSnapshot>(StringComparer.Ordinal);
        private readonly HashSet<string> _stale = new HashSet<string>(StringComparer.Ordinal);

        // Tables the window wrote that Excel would not let it read back yet, with the re-keys to name once it does.
        private readonly Dictionary<string, Unread> _unread = new Dictionary<string, Unread>(StringComparer.Ordinal);
        // Numbers each comparison that finds rekeys (KeyChange.Comparison), so a reader tells together from one after another.
        private int _comparisons;
        private readonly List<Work> _queue = new List<Work>();

        // Related cells written for an edit that was then not taken, which Excel has not let back yet. They go before anything else is
        // read or written, whatever has become of their edit since.
        private readonly List<(string TableId, Func<WriteOutcome> Write)> _putBack = new List<(string, Func<WriteOutcome>)>();

        // The written batches whose tickets are not given yet, with rows they inserted: later batches of the same call move
        // those rows, and each ticket names where its rows sit once the call ends (Flush).
        private readonly List<(EditTicket Ticket, Work Work)> _insertedUntilFlush = new List<(EditTicket Ticket, Work Work)>();
        private Notes _notes = new Notes();

        // What the reads of marked tables found in this call, published before _notes by the call's last Flush.
        private readonly List<Notes> _signalled = new List<Notes>();
        private long _reads;

        // The batches that ended in the calls now being told: what they wrote is still asked for (Shows).
        private readonly List<Work> _ended = new List<Work>();
        private int _telling;

        // The window's own steps (design 3.6.7): the last one at the end. Not persisted.
        private readonly List<Step> _undo = new List<Step>();
        private readonly List<Step> _redo = new List<Step>();

        /// <summary>How many steps the window keeps to undo: Excel's own default (facts-excel 3.1).</summary>
        public const int UndoDepth = 100;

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

        /// <summary>
        /// Raised when a waiting batch ends: written, refused, or left with nothing to write as newer ones replaced its cells
        /// (<see cref="PartOutcome.Replaced"/>); not for one discarded.
        /// </summary>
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
        public EditTicket Submit(EditBatch batch) => SubmitWithRelated(batch, null, null);

        internal EditTicket SubmitWithRelated(EditBatch batch, string primary, Func<EditBatch, Func<string, TableSnapshot>, string> related)
        {
            if (batch == null) throw new ArgumentNullException(nameof(batch));
            CheckNames(batch);
            if (ReadOnly) return EditTicket.Refused(batch, EditRefusal.ReadOnly, "The workbook is read-only, so the window only shows it.");
            if (batch.IsEmpty) return EditTicket.Written(batch);

            try
            {
                // The rows the batch names are those of the tables as the window shows them, before a read that finds them moved.
                var shown = new Dictionary<string, TableSnapshot>(_tables);
                // A table the window wrote and could not read back is shown as it was before that write.
                Dictionary<string, Unread> unread = _unread.ToDictionary(u => u.Key, u => u.Value);
                ReadStale();
                if (related != null)
                {
                    int count = batch.Sets.Count;
                    string reason = related(batch, id => !_stale.Contains(id) && _tables.TryGetValue(id, out var table) ? table : null);
                    if (reason != null) return EditTicket.Refused(batch, EditRefusal.Conflict, reason);
                    if (batch.Sets.Count > count)
                    {
                        batch.PrimaryTable = primary;
                        CheckNames(batch);
                    }
                }
                List<TableProblem> problems = ValueProblems(batch);
                if (problems.Count > 0) return EditTicket.Refused(batch, EditRefusal.InvalidValue, problems[0].Message, false, problems);

                Work work;
                EditTicket refused = Plan(batch, StepKind.Edit, null, out work, shown, unread);
                if (refused != null) return refused;
                return Enqueue(work);
            }
            finally
            {
                Flush();
            }
        }

        /// <summary>Queues a planned batch behind the waiting ones and runs the queue; the batch's ticket.</summary>
        private EditTicket Enqueue(Work work)
        {
            Replace(work);
            _queue.Add(work);
            try
            {
                RetryQueue(work);
            }
            catch
            {
                // The caller gets the exception, not a ticket, so the batch is not kept to be written later.
                if (_queue.Remove(work)) Finish(work, false);
                throw;
            }
            if (_queue.Contains(work)) return work.Last ?? Told(work, EditTicket.Waiting(work.Batch, WaitReason.Queued, Queued));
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
                        _notes.Ended.Add(Told(work, EditTicket.Refused(work.Batch, EditRefusal.ReadOnly, "The workbook is read-only.", work.PartlyWritten)));
                        Finish(work, false);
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

        /// <summary>
        /// Drops every waiting batch; what was already written stays. A waiting undo or redo goes back to its stack; a
        /// batch that had written part of itself clears both stacks, as the tables no longer match them.
        /// </summary>
        public void DiscardPending()
        {
            foreach (Work work in _queue) Finish(work, false);
            _queue.Clear();
            PutBack();
            // Nothing is told of this call, so nobody asks.
            if (_telling == 0) _ended.Clear();
        }

        // Like DiscardPending, but only for the submitting editor's own gesture before any part was written.
        internal bool TryDiscardPending(EditBatch batch)
        {
            Work work = _queue.FirstOrDefault(w => w.Batch == batch && w.Kind == StepKind.Edit);
            if (work == null || work.PartlyWritten) return false;
            _queue.Remove(work);
            Finish(work, false);
            if (_telling == 0) _ended.Clear();
            return true;
        }

        /// <summary>Whether a step of the window's own can be undone (design 3.6.7).</summary>
        public bool CanUndo => _undo.Count > 0;

        /// <summary>Whether an undone step can be redone.</summary>
        public bool CanRedo => _redo.Count > 0;

        /// <summary>The gesture <see cref="Undo"/> would undo, as its batch named it; <c>null</c> when none.</summary>
        public string UndoDescription => _undo.Count > 0 ? _undo[_undo.Count - 1].Description : null;

        /// <summary>The gesture <see cref="Redo"/> would redo, as its batch named it; <c>null</c> when none.</summary>
        public string RedoDescription => _redo.Count > 0 ? _redo[_redo.Count - 1].Description : null;

        /// <summary>
        /// Does something that changes no cell, such as an answer to a question, as one step: <see cref="Undo"/> takes it back and
        /// <see cref="Redo"/> does it again. No table changes, so <see cref="ModelChanged"/> is not raised.
        /// </summary>
        /// <param name="description">The gesture, as the undo list names it.</param>
        /// <param name="mark">Does it, given true, and takes it back, given false.</param>
        internal EditTicket Mark(string description, Action<bool> mark)
        {
            var batch = new EditBatch(description);
            if (ReadOnly) return EditTicket.Refused(batch, EditRefusal.ReadOnly, "The workbook is read-only, so the window only shows it.");
            if (_queue.Count > 0) return EditTicket.Refused(batch, EditRefusal.Waiting, "An edit is still waiting for Excel.");
            Keep(new Step(description, new List<TableStep>(), mark));
            _redo.Clear();

            // Last, so that whoever hears of it finds the step.
            mark(true);
            return EditTicket.Written(batch);
        }

        private void Keep(Step step)
        {
            _undo.Add(step);
            if (_undo.Count > UndoDepth) _undo.RemoveAt(0);
        }

        /// <summary>
        /// Undoes the window's last step (design 3.6.7): the step's inverse, written through the same path as any batch, at
        /// once, waiting when Excel is busy. Refused, with the step kept, while an edit waits, when the workbook is
        /// read-only, and when a cell the step wrote, a row it inserted or the table's row count changed by hand since.
        /// Calling it when <see cref="CanUndo"/> is false is the caller's mistake.
        /// </summary>
        public EditTicket Undo() => Apply(_undo, StepKind.Undo);

        /// <summary>Redoes the last step undone, as <see cref="Undo"/> undoes one. A new edit written clears what can be redone.</summary>
        public EditTicket Redo() => Apply(_redo, StepKind.Redo);

        /// <summary>
        /// <see cref="Undo"/>, or <see cref="Redo"/>, written at once or not at all: the ticket of one that Excel refuses for now still
        /// says Waiting, but nothing waits, and the step is back in its list. Both lists are empty where a part was written.
        /// </summary>
        internal EditTicket StepAtOnce(bool undo) => undo ? Apply(_undo, StepKind.Undo, false) : Apply(_redo, StepKind.Redo, false);

        private EditTicket Apply(List<Step> stack, StepKind kind, bool waits = true)
        {
            if (stack.Count == 0)
                throw new InvalidOperationException(kind == StepKind.Undo ? "There is nothing to undo." : "There is nothing to redo.");
            Step step = stack[stack.Count - 1];
            EditBatch inverse = step.Inverse();
            if (ReadOnly) return EditTicket.Refused(inverse, EditRefusal.ReadOnly, "The workbook is read-only, so the window only shows it.");
            // #137 lane call (t5): a newer waiting edit of the same cell would otherwise be cancelled by the step's own write.
            if (_queue.Count > 0)
            {
                return EditTicket.Refused(inverse, EditRefusal.Waiting, "An edit is still waiting for Excel; " +
                                                                        (kind == StepKind.Undo ? "undo" : "redo") + " waits until it is written or discarded.");
            }
            if (step.Mark != null)
            {
                stack.RemoveAt(stack.Count - 1);
                if (kind == StepKind.Undo) _redo.Add(step);
                else Keep(step);
                step.Mark(kind == StepKind.Redo);
                return EditTicket.Written(inverse);
            }

            try
            {
                ReadStale();
                // A change by hand the window has read refuses at once; each table is read and checked again before its write.
                var unwritten = new Work(inverse, kind) { Step = step };
                foreach (TableStep part in step.Tables)
                {
                    TableSnapshot table;
                    EditTicket unknown = Known(inverse, part.TableId, out table);
                    if (unknown != null) return unknown;
                    string changed = ChangedPart(unwritten, part, table);
                    if (changed != null) return EditTicket.Refused(inverse, EditRefusal.Conflict, changed);
                }
                // No value rules: the step writes back what the tables held, a value a fix replaced included; the read's
                // findings show it again (#137 lane call 3).
                Work work;
                EditTicket refused = Plan(inverse, kind, step, out work);
                if (refused != null) return refused;
                work.AtOnce = !waits;
                stack.RemoveAt(stack.Count - 1);
                EditTicket ticket = Enqueue(work);
                // Before anyone hears of the call: a listener can submit an edit of the user's, and that one goes on waiting.
                if (!waits && _queue.Remove(work)) Finish(work, false);
                return ticket;
            }
            finally
            {
                Flush();
            }
        }

        /// <summary>
        /// The check an undo or redo makes before it writes in a table (design 3.6.7: never over a manual change), on the
        /// table read just now, every time it runs, a waiting one included: what is left of the step there still holds what
        /// the step left. The cells it set hold what it wrote (unless the undo already set them back); the rows it inserted
        /// are found holding, in every column, what was read back after they were written (unless the undo already deleted
        /// them); and the table has the rows the step left (#770 gate rounds 1 and 2).
        /// </summary>
        private string ChangedPart(Work work, TableStep part, TableSnapshot table)
        {
            TableStep done = work.Written(part.TableId);
            bool setsDone = done != null && done.Sets.Count > 0;
            bool moved = done != null && (done.Deleted.Count > 0 || done.Inserted.Count > 0);
            bool same = !part.IsOfAnother && (moved || (table.BodyRowCount == part.BodyCount &&
                                   part.InsertedRows().All(r => Holds(table, r.Row, r.Group.Values[r.Index], true)))) &&
                        (setsDone || part.Sets.All(s => Holds(table, s.Row.Row, new[] { new KeyValuePair<string, CellValue>(s.Header, s.After) }, false)));
            if (same) return null;
            return "The table '" + table.ExcelName + "' changed by hand since '" + work.Step.Description + "', so the window does not " +
                   (work.Kind == StepKind.Undo ? "undo" : "redo") + " it over that change.";
        }

        /// <summary>
        /// Whether the row is still found and holds these values; blank matches blank. With <paramref name="whole"/>, every
        /// other column of the table must be blank too, so a cell the user filled in by hand is never deleted with the row
        /// (#770 gate, architecture MUST-1).
        /// </summary>
        private bool Holds(TableSnapshot table, RowRef where, IReadOnlyCollection<KeyValuePair<string, CellValue>> values, bool whole)
        {
            RowSnapshot row = Find(table, where, true);
            if (row == null) return false;
            if (whole)
            {
                var named = new HashSet<string>(values.Select(v => v.Key), TableHeaders.Comparer);
                foreach (string header in table.Headers.Select(TableHeaders.Normalize).Where(h => h.Length > 0 && !named.Contains(h)))
                {
                    CellValue now;
                    try
                    {
                        now = row[header];
                    }
                    catch (KeyNotFoundException)
                    {
                        // A row the read skipped as fully blank has no user's own columns: they are blank.
                        continue;
                    }
                    if (!now.IsBlank) return false;
                }
                IEnumerable<(int, CellValue)> left = RowCells.NamelessOf(values as RowCells, table.Headers).OrderBy(c => c.Column);
                if (!RowCells.NamelessOf(ValuesOf(table, row), table.Headers).OrderBy(c => c.Column).SequenceEqual(left)) return false;
            }
            foreach (KeyValuePair<string, CellValue> value in values)
            {
                CellValue now;
                try
                {
                    now = row[value.Key];
                }
                catch (KeyNotFoundException)
                {
                    // A user's own column the user took out since.
                    return false;
                }
                if (now != value.Value && !(now.IsBlank && value.Value.IsBlank)) return false;
            }
            return true;
        }

        /// <summary>
        /// A batch that left the queue: written, it becomes a step (a new edit clears redo; an undo's inverse goes on redo;
        /// a redo's back on undo). Not written, an undo or redo goes back to its stack; a batch that wrote part of itself
        /// clears both stacks, since their rows no longer match the tables (#137 lane call, t5).
        /// </summary>
        private void Finish(Work work, bool written)
        {
            _ended.Add(work);
            if (written)
            {
                // A newer edit that replaced cells of this undo or redo counts each as holding the value it would have written.
                foreach (var handoff in work.Handoffs) handoff.Key.Before = handoff.Value;
                Step step = work.ToStep();
                if (step == null) return;
                if (work.Kind == StepKind.Undo)
                {
                    _redo.Add(step);
                    return;
                }
                Keep(step);
                if (work.Kind == StepKind.Edit) _redo.Clear();
            }
            else if (work.PartlyWritten)
            {
                _undo.Clear();
                _redo.Clear();
            }
            else if (work.Kind == StepKind.Undo) _undo.Add(work.Step);
            else if (work.Kind == StepKind.Redo) _redo.Add(work.Step);
        }

        /// <summary>
        /// Keeps each row this run inserted as the table read it back right after the write, in every column, so a column
        /// Excel fills in itself (a calculated column) is part of what the row held, and a later hand change is not. A table
        /// not read back keeps the values the batch gave, its other cells held blank (#770 gate round 2, architecture MUST-2).
        /// </summary>
        private void ReadBackInserted(TableStep step, TableSnapshot table, ICollection<StepGroup> groups)
        {
            foreach ((RowRef where, StepGroup group, int index) in step.InsertedRows().Where(r => groups.Contains(r.Group)))
            {
                RowSnapshot row = Find(table, where, true);
                if (row != null) group.Values[index] = ValuesOf(table, row);
            }
        }

        /// <summary>
        /// The key rules of a batch. An undo or redo may bring back a key the table held repeated before the step (the user's
        /// own duplicate, which the read shows as a finding); never one a row took by hand since (#770 gate round 2).
        /// </summary>
        private List<TableProblem> KeyProblemsOf(Work work, string tableId, TableSnapshot table)
        {
            List<TableProblem> problems = KeyProblems(work, tableId, table);
            TableStep part = work.Step?.Tables.FirstOrDefault(t => t.TableId == tableId);
            return part == null ? problems : problems.Where(p => !part.SharedKeys.Contains(p.Key)).ToList();
        }

        /// <summary>Whether another row of the table held this key too, or had none as well where this is blank.</summary>
        private static bool Shared(TableSnapshot table, string key)
        {
            List<RowSnapshot> same;
            return RowIndex.Of(table).ByKey.TryGetValue(key, out same) && same.Count > 1;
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

        /// <summary>The name of a table's sheet, for words about a table that no open page shows.</summary>
        /// <exception cref="ArgumentException">The project has no such table.</exception>
        public string SheetNameOf(string tableId) => SchemaOf(tableId).Layout.SheetName;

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
        private EditTicket Plan(EditBatch batch, StepKind kind, Step step, out Work work,
                                IReadOnlyDictionary<string, TableSnapshot> shown = null, IReadOnlyDictionary<string, Unread> unread = null)
        {
            work = new Work(batch, kind) { Step = step };
            bool blank = kind != StepKind.Edit, lost = false;
            TableSnapshot table;
            EditTicket unknown;
            foreach (CellSet set in batch.Sets)
            {
                if ((unknown = Known(batch, set.TableId, out table)) != null) return unknown;
                RowSnapshot row = Planned(set.TableId, table, set.Row);
                if (row == null) return Missed(set.Row);
                work.Sets.Add(new PlannedSet(set, Ref(row), row[set.Header]));
            }
            foreach (RowDelete delete in batch.Deletes)
            {
                if ((unknown = Known(batch, delete.TableId, out table)) != null) return unknown;
                RowSnapshot row = Planned(delete.TableId, table, delete.Row);
                if (row == null) return Missed(delete.Row);
                work.Deletes.Add(new PlannedDelete(delete, Ref(row)));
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
                List<TableProblem> problems = KeyProblemsOf(work, tableId, _tables[tableId]);
                if (problems.Count > 0) return EditTicket.Refused(batch, EditRefusal.DuplicateKey, problems[0].Message, false, problems);
            }
            return null;

            RowSnapshot Planned(string tableId, TableSnapshot now, RowRef named)
            {
                RowRef at = named;
                if (unread != null && unread.TryGetValue(tableId, out Unread written)) at = AfterUnread(shown.TryGetValue(tableId, out TableSnapshot then) ? then : null, now, named, written);
                else if (shown != null && shown.TryGetValue(tableId, out TableSnapshot was) && was != now) at = MovedTo(was, now, named);
                lost = at == null;
                return lost ? null : Find(now, at, blank);
            }

            EditTicket Missed(RowRef named) =>
                lost ? EditTicket.Refused(batch, EditRefusal.Conflict, LostText(named)) : Gone(batch, named, false);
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
            // Undo and redo can only start with an empty queue. Keep the handoff on that work until it succeeds.
            Work pending = _queue.FirstOrDefault(work => work.Kind != StepKind.Edit);
            foreach (Work older in _queue)
            {
                foreach (PlannedSet old in older.Sets.ToList())
                {
                    if (old.Gone) continue;
                    PlannedSet set = newer.Sets.FirstOrDefault(s => s.TableId == old.TableId && EditBatch.SameRow(s.Row, old.Row) &&
                                                                    TableHeaders.Comparer.Equals(s.Header, old.Header));
                    if (set == null) continue;
                    older.Sets.Remove(old);
                    // The older batch's ticket names the cell replaced, so its answer leaves the cell to the newer one's (#1310).
                    older.Replaced.Add(old.Source);
                    if (older.Kind != StepKind.Edit) older.Handoffs.Add(set, old.Value);
                    else if (pending != null && pending.Handoffs.TryGetValue(old, out CellValue value))
                    {
                        // The user typed over the same cell again. Only the last edit will be written.
                        pending.Handoffs.Remove(old);
                        pending.Handoffs.Add(set, value);
                    }
                }
            }
            foreach (Work emptied in _queue.Where(work => work.IsEmpty).ToList())
            {
                // What it wrote before stays written, so that part is its step; an undo or redo that wrote nothing goes back.
                _queue.Remove(emptied);
                // It ends as any waiting batch does: nothing of it is left to write, and its ticket names each cell replaced, so
                // that no cell is left waiting for it (#1443).
                _notes.Ended.Add(Told(emptied, EditTicket.Written(emptied.Batch)));
                Finish(emptied, emptied.PartlyWritten);
            }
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
                    work.Last = PutBack() ? Run(work) : Told(work, WaitingToPutBack(work));
                }
                catch
                {
                    // A store that throws leaves the tables unknown: the batch is dropped and every table read before the next edit.
                    _queue.Remove(work);
                    Finish(work, false);
                    _stale.UnionWith(_schemaOf.Keys);
                    if (work != submitted)
                    {
                        _notes.Ended.Add(Told(work, EditTicket.Refused(work.Batch, EditRefusal.Failed,
                                                                       "Excel failed while the window wrote this edit.", work.PartlyWritten)));
                    }
                    throw;
                }
                if (work.Last.Status == EditStatus.Waiting) break;
                _queue.RemoveAt(0);
                _notes.Ended.Add(work.Last);
                Finish(work, work.Last.Status == EditStatus.Written);
            }
            for (int i = 1; i < _queue.Count; i++)
            {
                _queue[i].WaitingFor = WaitReason.Queued;
                _queue[i].Last = Told(_queue[i], EditTicket.Waiting(_queue[i].Batch, WaitReason.Queued, Queued));
            }
        }

        /// <summary>Writes what is left of a batch, table by table; a part written is taken off it.</summary>
        private EditTicket Run(Work work)
        {
            if (work.Batch.PrimaryTable != null) return RunTogether(work);
            foreach (string tableId in work.Tables)
            {
                EditTicket end = RunTable(work, tableId);
                if (end != null) return Told(work, end);
            }
            return Told(work, EditTicket.Written(work.Batch, NoticeOf(work)));
        }

        // Write the related cells first. Until the user's own table accepts the edit, keep their
        // original addresses in the queue and publish no key changes. A locked cell can then wait
        // with the entire edit still pending, including on undo and redo.
        private EditTicket RunTogether(Work work)
        {
            var staged = new List<(string TableId, Action Accept, Func<WriteOutcome> Restore)>();
            EditTicket end = null;
            bool ran = false;
            try
            {
                foreach (string id in work.Tables.OrderBy(t => t == work.Batch.PrimaryTable))
                {
                    end = RunTable(work, id, id == work.Batch.PrimaryTable ? null : staged);
                    if (end != null) break;
                }
                ran = true;
            }
            finally
            {
                if (!ran || end != null)
                {
                    staged.Reverse();
                    _putBack.AddRange(staged.Select(part => (part.TableId, part.Restore)));
                    // A store that throws is asked again before the next edit. Its own fault is the one to tell.
                    if (!ran)
                    {
                        try { PutBack(); }
                        catch { }
                    }
                }
            }
            if (end != null)
            {
                bool lost = false;
                // The edit stays in the queue until its related cells are back, so that somebody asks again. Refused, it is refused then.
                if (!PutBack(() => lost = true)) return Told(work, WaitingToPutBack(work));
                if (lost) work.PartlyWritten = true;
                return Told(work, end);
            }
            foreach (var part in staged) part.Accept();
            return Told(work, EditTicket.Written(work.Batch, NoticeOf(work)));
        }

        private static EditTicket WaitingToPutBack(Work work)
        {
            work.WaitingFor = WaitReason.Busy;
            return EditTicket.Waiting(work.Batch, WaitReason.Busy, null);
        }

        /// <summary>Puts back what a refused or waiting edit wrote in other tables. False while Excel does not let it.</summary>
        /// <param name="lost">Told of cells that somebody has changed since, which stay as they are.</param>
        private bool PutBack(Action lost = null)
        {
            while (_putBack.Count > 0)
            {
                var (tableId, write) = _putBack[0];
                WriteOutcome outcome = write();
                if (outcome == WriteOutcome.Busy || outcome == WriteOutcome.Locked) return false;
                _putBack.RemoveAt(0);
                // Put back later, the table can have been read in between, with the names of the edit in it.
                if (outcome != WriteOutcome.Written || lost == null) _stale.Add(tableId);
                if (outcome != WriteOutcome.Written) lost?.Invoke();
            }
            return true;
        }

        /// <summary>
        /// A ticket of a batch that ran, naming what of it was written and the cells a newer batch replaced
        /// (<see cref="EditTicket.OutcomeOf(CellSet)"/>, #1310). One that ended, written or refused, names where the rows the
        /// batch inserted sit (<see cref="EditTicket.Inserted"/>), followed until the call ends (<see cref="Flush"/>).
        /// </summary>
        private EditTicket Told(Work work, EditTicket ticket)
        {
            ticket.SetParts(work.WrittenParts, work.Replaced);
            if (ticket.Status != EditStatus.Waiting && work.InsertedAt.Count > 0)
            {
                ticket.SetInserted(InsertedRows(work));
                _insertedUntilFlush.Add((ticket, work));
            }
            return ticket;
        }

        /// <summary>Where each row the batch inserted sits now, in the batch's order; <c>null</c> for one a later batch deleted.</summary>
        private static List<RowRef> InsertedRows(Work work) =>
            work.Batch.Inserts.Select(i => work.InsertedAt.TryGetValue(i, out PlannedRow at) && !at.Gone ? at.Row : null).ToList();

        /// <summary>
        /// An undo or redo that brought back rows deleted from a table that had formulas: the rows hold their values only
        /// (the owner's answer on #793, option 1).
        /// </summary>
        private static EditNotice NoticeOf(Work work) =>
            work.Step != null && work.Step.Tables.Any(t => t.HadFormulas)
                ? EditNotice.RowsBackWithoutFormulas
                : EditNotice.None;

        private EditTicket RunTable(Work work, string tableId, List<(string TableId, Action Accept, Func<WriteOutcome> Restore)> staged = null)
        {
            TableSchema schema = _schemaOf[tableId];
            // An undo or redo reads the table now, every run, and checks it before it writes here.
            TableStep undone = work.Step?.Tables.FirstOrDefault(t => t.TableId == tableId);
            bool hadFormulasBeforeDelete = false;
            if (_stale.Contains(tableId) || undone != null)
            {
                // An earlier write here was not read back: the rows are found only on what the table holds now.
                ReadResult read = ReadAgain(schema, ChangeOrigin.Reload);
                if (!read.Found) return Stop(work, WriteResult.Fail(read.Outcome, read.Detail));
            }
            else
            {
                // A row known by place may have moved, or another row may have taken a waiting edit's key.
                bool checkRows = work.Last != null || KnownByPlace(work, tableId);
                if (checkRows || work.Deletes.Any(d => d.TableId == tableId))
                {
                    // The extra read for a keyed delete captures hand edits without losing the existing formula notice.
                    hadFormulasBeforeDelete = !checkRows && _tables.TryGetValue(tableId, out TableSnapshot previous) && previous.HasFormulas;
                    ReadResult read = ReadAgain(schema, ChangeOrigin.Reload, quiet: true);
                    if (!read.Found) return Stop(work, WriteResult.Fail(read.Outcome, read.Detail));
                }
            }
            TableSnapshot table;
            if (!_tables.TryGetValue(tableId, out table)) return NotRead(work, tableId);
            string changed = undone == null ? null : ChangedPart(work, undone, table);
            if (changed != null) return EditTicket.Refused(work.Batch, EditRefusal.Conflict, changed, work.PartlyWritten);
            string gone = Resolve(work, tableId, table);
            if (gone != null) return Refuse(work, schema, EditRefusal.Conflict, gone);
            List<TableProblem> problems = KeyProblemsOf(work, tableId, table);
            if (problems.Count > 0)
                return EditTicket.Refused(work.Batch, EditRefusal.DuplicateKey, problems[0].Message, work.PartlyWritten, problems);

            // What the batch wrote here, kept to undo it (design 3.6.7), in the coordinates of the table as it wrote it.
            TableStep step = work.StepOf(tableId, table.HeaderRow);
            // The body's row count after this run's deletes and inserts, once one is written.
            int? body = null;
            // The rows whose key the sets change, followed through the deletes and inserts so the change names where they end.
            var rekeyed = new List<(string OldKey, PlannedRow Row)>();
            // The table the window expects once its writes here are in, by key and sheet row (#555 re-review 2, R1 S1).
            List<(string Key, int SheetRow)> expected = null;
            TableSnapshot basis = null;
            bool wrote = false;
            EditTicket end = null;
            var groups = new List<StepGroup>();

            List<PlannedSet> sets = work.Sets.Where(s => s.TableId == tableId).ToList();
            List<PlannedDelete> deletes = work.Deletes.Where(d => d.TableId == tableId).ToList();
            // Each set's row as the window saw it: once the deletes have moved the rows up, its sheet row names another there.
            Dictionary<PlannedSet, RowSnapshot> was = sets.ToDictionary(s => s, s => RowAt(table, s.Row.SheetRow));
            // Asked before the first write: a table that takes no row now, as one that is filtered in Excel, is not left with the other half of the edit (#2697).
            List<PlannedInsert> inserts = work.Inserts.Where(i => i.Source.TableId == tableId).ToList();
            // An edit of one call needs no question: the store refuses that call whole.
            int calls = (sets.Count > 0 ? 1 : 0) + (deletes.Count > 0 ? 1 : 0) + inserts.Select(i => i.Position - i.OwnDeletesAbove).Distinct().Count();
            if (calls > 1 && (deletes.Count > 0 || inserts.Count > 0) && _store is IRowGate gate)
            {
                // A redo puts its rows in first, and takes them out again where the cells are refused: so it needs a table that lets a row out too.
                bool mayComeOut = work.AtOnce && inserts.Count > 0 && sets.Count > 0;
                WriteResult rows = gate.CanChangeRows(schema, deletes.Count == 0 && !mayComeOut && inserts.All(i => i.Position >= table.BodyRowCount));
                if (rows.Outcome != WriteOutcome.Written) end = Stop(work, rows);
            }
            if (end == null && deletes.Count > 0 && work.Batch.DeletesFirst) WriteDeletes();
            // Written at once, in this one table, with nothing of it written before: what it writes here can be taken back.
            bool canTakeBack = work.AtOnce && work.Tables.Count == 1 && !work.PartlyWritten;
            // Restore the deleted rows before changing the numbers below them. An immediate undo never queues a remainder.
            bool restoreFirst = canTakeBack && deletes.Count == 0 && work.Inserts.Count > 0;
            if (end == null && sets.Count > 0 && !restoreFirst) WriteSets();
            if (end == null && deletes.Count > 0 && !work.Batch.DeletesFirst) WriteDeletes();
            List<PlannedRow> tracked = Tracked();
            if (restoreFirst) tracked.AddRange(sets);

            IGrouping<int, PlannedInsert> refused = null;
            // Lowest rows first, so a position above is not moved by an insert below it.
            foreach (IGrouping<int, PlannedInsert> group in work.Inserts.Where(i => i.Source.TableId == tableId)
                                                                       .GroupBy(i => i.Position - i.OwnDeletesAbove)
                                                                       .OrderByDescending(g => g.Key).ToList())
            {
                if (end != null) break;
                WriteResult result = _store.InsertRows(schema, group.Key, group.Select(i => i.Source.Values).ToList());
                if (result.Outcome != WriteOutcome.Written)
                {
                    end = Stop(work, result);
                    refused = group;
                }
                else
                {
                    work.Inserts.RemoveAll(group.Contains);
                    work.WrittenParts.AddRange(group.Select(i => i.Source));
                    wrote = work.PartlyWritten = true;
                    int first = table.HeaderRow + 1 + group.Key, count = group.Count();
                    List<IReadOnlyDictionary<string, CellValue>> values = group.Select(i => i.Source.Values).ToList();
                    List<string> keys = result.Inserted.Count == count
                        ? result.Inserted.Select(r => r.Key).ToList()
                        : values.Select(v => TableReading.KeyOf(schema, v)).ToList();
                    var made = new StepGroup(group.Key, keys, values);
                    step.Inserted.Add(made);
                    groups.Add(made);
                    body = (body ?? _tables[tableId].BodyRowCount) + count;
                    expected = Expected(expected, ref basis, tableId).Select(e => (e.Key, e.SheetRow >= first ? e.SheetRow + count : e.SheetRow))
                                                          .Concat(group.Select((i, n) => (TableReading.KeyOf(schema, i.Source.Values), first + n)))
                                                          .OrderBy(e => e.Item2).ToList();
                    Inserted(work, tableId, table.HeaderRow, group.Key, count, tracked);
                    List<PlannedInsert> written = group.ToList();
                    for (int n = 0; n < count; n++)
                    {
                        var at = new PlannedRow(tableId, new RowRef(keys[n], first + n));
                        work.InsertedAt[written[n].Source] = at;
                        tracked.Add(at);
                    }
                }
            }

            if (restoreFirst && end == null && sets.Count > 0) WriteSets();
            // Only claim that nothing changed if every row this run put back is out again, and nothing but them was written.
            if (restoreFirst && end != null && step.Inserted.Count > 0 && RowsOut()) return AsBefore();
            // A redo of a deletion writes the numbers, then deletes: refused the delete, the numbers go back. An undo that sets cells
            // before it deletes, as one of a paste that added a row, keeps its way (#2467 rows 1 and 2).
            if (work.Kind == StepKind.Redo && canTakeBack && end != null && deletes.Count > 0 && step.Deleted.Count == 0 && step.Sets.Count > 0 && NumbersBack())
                return AsBefore();
            // Nor claim it where Excel took some of the call that it refused: it takes rows one by one, and numbers block by block (#2467 row 3).
            bool took = canTakeBack && end != null && !wrote && Took();
            if (took && end.Status == EditStatus.Refused) end = EditTicket.Refused(work.Batch, end.Refusal, end.Detail, true);

            // Read the table again when anything was written, or when a refusal says it is not what the window saw.
            if (wrote) ReadWritten();
            else if (end != null && (took || end.Status == EditStatus.Refused))
            {
                ReadAgain(schema, ChangeOrigin.Reload);
            }
            return end;

            void ReadWritten()
            {
                step.BodyCount = body ?? _tables[tableId].BodyRowCount;
                int comparison = ++_comparisons;
                List<KeyChange> changes = rekeyed.Select(r => new KeyChange(tableId, r.OldKey, r.Row.Row.Key, r.Row.Row.SheetRow, comparison, true)).ToList();
                if (ReadAgain(schema, ChangeOrigin.Window).Found)
                {
                    _notes.Rekeyed.AddRange(changes);
                    ReadBackInserted(step, _tables[tableId], groups);
                }
                else if (_stale.Contains(tableId))
                {
                    _unread[tableId] = new Unread(changes, expected, step, table.BodyRowCount, sets.Select(s => s.Source));
                }
            }
            // The rows the batch inserted here in an earlier run are followed too, so its ticket names where they end.
            List<PlannedRow> Tracked() => step.Sets.Select(s => s.Row).Distinct()
                                              .Concat(work.InsertedAt.Values.Where(r => r.TableId == tableId)).ToList();

            // The ticket of a refusal once nothing this run wrote here is left in the table: the step goes back to its list.
            EditTicket AsBefore()
            {
                work.InsertedAt.Clear();
                work.WrittenParts.Clear();
                work.PartlyWritten = false;
                // The sheet can have changed while the rows, or the numbers, stood in it.
                ReadAgain(schema, ChangeOrigin.Reload, quiet: true);
                return end.Status == EditStatus.Waiting ? end : EditTicket.Refused(work.Batch, end.Refusal, end.Detail);
            }

            // The store proves a row by its key alone, which another row can have, or none. So the table is read first: each row this run
            // put back stands where it was put, with all it was given, no other row came or went, and no number was written before
            // Excel refused the rest. The rows go out by one call. Excel can refuse that one too, with some of them out: what is left is told as written then.
            bool RowsOut()
            {
                // Where each was put: a read since then can have followed it to another row of the same key.
                List<(RowRef Row, StepGroup Group, int Index)> back = step.InsertedRows().ToList();
                TableSnapshot now = _store.Read(schema).Snapshot;
                return now != null && now.HeaderRow == table.HeaderRow && now.BodyRowCount == body && now.Headers.SequenceEqual(table.Headers, StringComparer.Ordinal)
                       && back.All(r => Holds(now, r.Row, r.Group.Values[r.Index], true))
                       && !sets.Any(s => s.Value != s.Expected && RowAt(now, s.Row.SheetRow)[s.Header] == s.Value)
                       && _store.DeleteRows(schema, back.Select(r => r.Row).ToList()).Outcome == WriteOutcome.Written;
            }

            // What Excel took of a refused call, kept as written: numbers that stand in the sheet now; rows where the call put its own, with every other row where that
            // leaves it; or rows gone that the call deletes.
            bool Took()
            {
                TableSnapshot now = _store.Read(schema).Snapshot;
                if (now == null || now.HeaderRow != table.HeaderRow) return false;
                int more = now.BodyRowCount - table.BodyRowCount;
                if (more < 0) work.WrittenParts.AddRange(deletes.Where(d => Find(now, d.Row, true) == null).Select(d => d.Source));
                else if (more == 0) work.WrittenParts.AddRange(sets.Where(s => s.Value != s.Expected && RowAt(now, s.Row.SheetRow)[s.Header] == s.Value).Select(s => s.Source));
                else if (more > 0 && refused != null && more <= refused.Count())
                {
                    int first = table.HeaderRow + 1 + refused.Key;
                    if (table.Rows.All(r => TableReading.KeyComparer.Equals(RowAt(now, r.SheetRow < first ? r.SheetRow : r.SheetRow + more).Key, r.Key)))
                        work.WrittenParts.AddRange(refused.Take(more).Select(i => i.Source));
                }
                return work.PartlyWritten = work.WrittenParts.Count > 0;
            }

            // The numbers were written before Excel refused the delete. They go back by one write, each cell proved to hold what this
            // run wrote in it, and only where the table still holds the rows the write left: a value typed since stays, with the numbers.
            // A row is named as its write left it, by the key that write may have given it (the step's own record of the set).
            bool NumbersBack()
            {
                TableSnapshot now = _store.Read(schema).Snapshot;
                return now != null && now.HeaderRow == basis.HeaderRow && now.BodyRowCount == basis.BodyRowCount && now.Headers.SequenceEqual(basis.Headers, StringComparer.Ordinal)
                       && now.Rows.Select(r => (r.Key, r.SheetRow)).SequenceEqual(expected)
                       && step.Sets.All(s => RowAt(now, s.Row.Row.SheetRow)[s.Header] == s.After)
                       && _store.Write(schema, step.Sets.Select(s => new CellWrite(s.Row.Row, s.Header, s.After, s.Before)).ToList()).Outcome == WriteOutcome.Written;
            }

            void WriteSets()
            {
                WriteResult result = WithRetry(work, schema, () =>
                    _store.Write(schema, sets.Select(s => new CellWrite(s.Row, s.Header, s.Expected, s.Value, isHeld: staged != null)).ToList()));
                if (result.Outcome != WriteOutcome.Written) end = Stop(work, result);
                else if (staged == null) RecordSets();
                else
                {
                    var back = sets.GroupBy(s => s.Row.SheetRow).SelectMany(group =>
                    {
                        var after = new RowRef(KeyAfter(schema, was[group.First()], group), group.Key);
                        return group.Select(s => new CellWrite(after, s.Header, s.Value, s.Expected, isHeld: true));
                    }).ToList();
                    staged.Add((tableId, () => { RecordSets(); ReadWritten(); }, () => _store.Write(schema, back).Outcome));
                }

                void RecordSets()
                {
                    work.Sets.RemoveAll(s => s.TableId == tableId);
                    work.WrittenParts.AddRange(sets.Select(s => s.Source));
                    wrote = work.PartlyWritten = true;
                    ILookup<int, PlannedSet> setsByRow = sets.ToLookup(s => s.Row.SheetRow);
                    expected = Expected(expected, ref basis, tableId);
                    foreach (int sheetRow in setsByRow.Select(g => g.Key).OrderBy(r => r))
                    {
                        RowSnapshot row = was[setsByRow[sheetRow].First()];
                        string key = KeyAfter(schema, row, setsByRow[sheetRow]);
                        // Every set row is followed, not only the re-keyed ones, so the step names where each ends.
                        var now = new PlannedRow(tableId, new RowRef(key, sheetRow));
                        foreach (PlannedSet set in setsByRow[sheetRow]) step.Sets.Add(new StepSet(now, set.Header, set.Before, set.Value));
                        if (TableReading.KeyComparer.Equals(key, row.Key)) continue;
                        if (Shared(_tables[tableId], row.Key)) step.SharedKeys.Add(row.Key);
                        rekeyed.Add((row.Key, now));
                        Remap(tableId, new RowRef(row.Key, sheetRow), now.Row);
                        int at = expected.FindIndex(e => e.SheetRow == sheetRow);
                        if (at >= 0) expected[at] = (key, sheetRow);
                    }
                }
            }

            void WriteDeletes()
            {
                WriteResult result = WithRetry(work, schema, () => _store.DeleteRows(schema, deletes.Select(d => d.Row).ToList()));
                if (result.Outcome != WriteOutcome.Written) end = Stop(work, result);
                else
                {
                    work.Deletes.RemoveAll(d => d.TableId == tableId);
                    work.WrittenParts.AddRange(deletes.Select(d => d.Source));
                    wrote = work.PartlyWritten = true;
                    int[] sheetRows = deletes.Select(d => d.Row.SheetRow).OrderBy(r => r).ToArray();
                    TableSnapshot held = _tables[tableId];
                    foreach (int sheetRow in sheetRows)
                    {
                        RowSnapshot deleted = RowAt(held, sheetRow);
                        step.Deleted.Add(new StepRow(sheetRow - held.HeaderRow - 1, ValuesOf(held, deleted)));
                        if (held.HasFormulas || hadFormulasBeforeDelete) step.HadFormulas = true;
                        if (Shared(held, deleted.Key)) step.SharedKeys.Add(deleted.Key);
                    }
                    body = held.BodyRowCount - sheetRows.Length;
                    expected = Expected(expected, ref basis, tableId).Where(e => Array.BinarySearch(sheetRows, e.SheetRow) < 0)
                                                          .Select(e => (e.Key, e.SheetRow - ~Array.BinarySearch(sheetRows, e.SheetRow)))
                                                          .ToList();
                    // Sets still to write here follow too, where the deletes go first.
                    Deleted(work, tableId, table.HeaderRow, sheetRows, Tracked().Concat(work.Sets).ToList());
                }
            }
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
                case WriteOutcome.NoColumn:
                case WriteOutcome.RowsHidden:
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
        private string Resolve(Work work, string tableId, TableSnapshot table)
        {
            foreach (PlannedRow planned in work.Rows.Where(r => r.TableId == tableId))
            {
                RowSnapshot row = planned.Gone ? null : Find(table, planned.Row, work.Kind != StepKind.Edit);
                if (row == null) return planned.Lost ? LostText(planned.Row) : GoneText(planned.Row);
                planned.Row = Ref(row);
            }
            return null;
        }

        /// <summary>
        /// The rows of the other batches in this table, still there, with those they have inserted while the rest of them waits, the
        /// rows written batches inserted whose tickets are not given yet, and those the caller follows too.
        /// </summary>
        private IEnumerable<PlannedRow> Following(Work running, string tableId, IEnumerable<PlannedRow> also) =>
            _queue.Where(w => w != running).SelectMany(w => w.Rows.Concat(w.InsertedAt.Values))
                  .Concat(_insertedUntilFlush.SelectMany(e => e.Work.InsertedAt.Values))
                  .Concat(also).Where(r => r.TableId == tableId && !r.Gone);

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

        /// <summary>A key the window wrote is carried into every row still followed (<see cref="Following"/>), which was named by its old key.</summary>
        private void Remap(string tableId, RowRef old, RowRef now)
        {
            foreach (PlannedRow row in Following(null, tableId, Enumerable.Empty<PlannedRow>()).Where(r => EditBatch.SameRow(r.Row, old)).ToList())
                row.Row = now;
        }

        /// <summary>
        /// The row with this key at this sheet row; failing that, the one row with this key when the key is not blank, as a
        /// sort or an insert above leaves it. The store still proves every value, so a wrong guess is a conflict, never a write.
        /// </summary>
        /// With <paramref name="blank"/>, a blank key at a body row the read skipped as fully blank names that blank row:
        /// an undo or redo of a new row the user never filled in (a read leaves fully blank rows out, design 4.2.3).
        private RowSnapshot Find(TableSnapshot table, RowRef row, bool blank = false)
        {
            RowIndex index = RowIndex.Of(table);
            RowSnapshot at;
            bool taken = index.BySheetRow.TryGetValue(row.SheetRow, out at);
            if (taken && TableReading.KeyComparer.Equals(at.Key, row.Key)) return at;
            if (row.Key.Length > 0)
            {
                List<RowSnapshot> same;
                return index.ByKey.TryGetValue(row.Key, out same) && same.Count == 1 ? same[0] : null;
            }
            int position = row.SheetRow - table.HeaderRow - 1;
            return blank && !taken && position >= 0 && position < table.BodyRowCount ? Blank(table, row.SheetRow) : null;
        }

        /// <summary>The row read at this sheet row; a fully blank one when the read skipped it.</summary>
        private RowSnapshot RowAt(TableSnapshot table, int sheetRow)
        {
            RowSnapshot row;
            return RowIndex.Of(table).BySheetRow.TryGetValue(sheetRow, out row) ? row : Blank(table, sheetRow);
        }

        /// <summary>
        /// A read table's rows by sheet row and by key, built once per snapshot, so finding the rows of a paste of many
        /// cells stays linear (#770 gate, performance SHOULD-1, SHOULD-2).
        /// </summary>
        private sealed class RowIndex
        {
            private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<TableSnapshot, RowIndex> Built =
                new System.Runtime.CompilerServices.ConditionalWeakTable<TableSnapshot, RowIndex>();

            private RowIndex(TableSnapshot table)
            {
                foreach (RowSnapshot row in table.Rows)
                {
                    BySheetRow[row.SheetRow] = row;
                    List<RowSnapshot> same;
                    if (!ByKey.TryGetValue(row.Key, out same)) ByKey.Add(row.Key, same = new List<RowSnapshot>());
                    same.Add(row);
                }
            }

            public Dictionary<int, RowSnapshot> BySheetRow { get; } = new Dictionary<int, RowSnapshot>();

            public Dictionary<string, List<RowSnapshot>> ByKey { get; } = new Dictionary<string, List<RowSnapshot>>(TableReading.KeyComparer);

            public static RowIndex Of(TableSnapshot table) => Built.GetValue(table, t => new RowIndex(t));
        }

        private RowSnapshot Blank(TableSnapshot table, int sheetRow) =>
            new RowSnapshot(string.Empty, sheetRow, new CellValue[0], new Dictionary<string, int>(), _schemaOf[table.TableId]);

        /// <summary>
        /// A whole row: its values under every header of its table, a user's own columns included, and the cells no header leads
        /// to (<see cref="RowCells"/>, #2010); a blank row has none.
        /// </summary>
        private static IReadOnlyDictionary<string, CellValue> ValuesOf(TableSnapshot table, RowSnapshot row)
        {
            var values = new Dictionary<string, CellValue>(TableHeaders.Comparer);
            foreach (string header in table.Headers)
            {
                string name = TableHeaders.Normalize(header);
                if (name.Length == 0 || values.ContainsKey(name)) continue;
                CellValue value;
                try
                {
                    value = row[name];
                }
                catch (KeyNotFoundException)
                {
                    continue;
                }
                values.Add(name, value);
            }
            return new RowCells(values, Nameless(table, row));
        }

        /// <summary>The filled cells of a row no header leads to: under a blank header, or one an earlier column already has.</summary>
        private static List<NamelessCell> Nameless(TableSnapshot table, RowSnapshot row)
        {
            var found = new List<NamelessCell>();
            var seen = new Dictionary<string, int>(TableHeaders.Comparer);
            for (int column = 0; column < table.Headers.Count; column++)
            {
                string name = TableHeaders.Normalize(table.Headers[column]);
                int nth;
                seen.TryGetValue(name, out nth);
                seen[name] = nth + 1;
                if ((name.Length == 0 || nth > 0) && !row.At(column).IsBlank) found.Add(new NamelessCell(name, nth, row.At(column)));
            }
            return found;
        }

        /// <summary>Before an edit, an undo or a retry: reads the tables a signal marked, then those a read could not reach.</summary>
        /// <remarks>
        /// What the marked reads find is kept apart and published first, as its own <see cref="ModelChanged"/> with the
        /// signal's origin, so the window's write that follows never names it (#805 gate, architecture SHOULD-1). It is
        /// published by the call's last <see cref="Flush"/>, never in the middle of the call, so no handler runs between an
        /// undo's checks and its write (#805 gate round 2, architecture MUST-1). A marked table Excel
        /// refused just now is not tried again in this call, so it keeps its mark and its origin.
        /// </remarks>
        private void ReadStale()
        {
            PutBack();
            ReadMarked();
            if (_notes.Tables.Count > 0)
            {
                _signalled.Add(_notes);
                _notes = new Notes();
            }
            foreach (string tableId in _stale.Where(id => !_marked.ContainsKey(id)).ToList()) ReadAgain(_schemaOf[tableId], ChangeOrigin.Reload);
        }

        /// <summary>
        /// Reads one table again and notes the change. A read after the window's own write names no re-keys here (the batch
        /// names them); any other names those <see cref="TableDiff"/> finds. The first read of a table the window wrote and
        /// could not read back is the window's change, with the re-keys that write kept, then those the user made by hand
        /// meanwhile: the read compared with the table the window expected after its write, so the rows the window moved are
        /// matched where it put them, and a hand re-key of a key the window wrote follows the window's.
        /// </summary>
        private ReadResult ReadAgain(TableSchema schema, ChangeOrigin origin, bool quiet = false)
        {
            string tableId = schema.TableId;
            if (origin == ChangeOrigin.Window) _notes.Wrote = true;
            ReadResult read = _store.Read(schema);
            TableSnapshot before;
            _tables.TryGetValue(tableId, out before);
            Unread unread;
            if (read.Found)
            {
                _stale.Remove(tableId);
                _marked.Remove(tableId);
                if (quiet && before != null && !_unread.ContainsKey(tableId) && Same(before, read.Snapshot)) return read;
                _tables[tableId] = read.Snapshot;
                bool windows = _unread.TryGetValue(tableId, out unread);
                // The window's own writes move the rows that wait as they are made (Inserted, Deleted).
                if (windows) FollowUnread(tableId, before, read.Snapshot, unread);
                else if (origin != ChangeOrigin.Window && before != null) FollowMoves(tableId, before, read.Snapshot);
                if (windows || origin != ChangeOrigin.Window)
                {
                    // The move checks leave unique keys for Find. Replace needs their current sheet row before retry.
                    foreach (PlannedRow planned in Following(null, tableId, Enumerable.Empty<PlannedRow>()))
                    {
                        if (planned.Row.Key.Length == 0) continue;
                        RowSnapshot row = Find(read.Snapshot, planned.Row);
                        // A deleted row's key can reappear elsewhere before this read. A waiting value or delete follows a move only when the
                        // rest of the row still matches. Keep the old place for GoneText. A new row typed in the deleted one's very place
                        // cannot be told from the row itself with other cells changed in Excel, so it is taken for the row (#2430).
                        if (row == null || (!windows && before != null && (planned is PlannedSet || planned is PlannedDelete) &&
                            row.SheetRow != planned.Row.SheetRow && !SameOtherCells(before, read.Snapshot, planned, row)))
                            planned.Gone = true;
                        else planned.Row = Ref(row);
                    }
                }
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
                int comparison = ++_comparisons;
                foreach (Rekey rekey in byHand) _notes.Rekeyed.Add(new KeyChange(tableId, rekey.OldKey, rekey.NewKey, rekey.SheetRow, comparison));
                _notes.Changed(origin, tableId);
                return read;
            }

            if (read.Outcome == WriteOutcome.Missing)
            {
                _stale.Remove(tableId);
                _marked.Remove(tableId);
                _unread.Remove(tableId);
                if (_tables.Remove(tableId)) _notes.Changed(origin, tableId);
            }
            else
            {
                _stale.Add(tableId);
            }
            return read;
        }

        private static bool SameOtherCells(TableSnapshot before, TableSnapshot now, PlannedRow planned, RowSnapshot row)
        {
            if (!At(before, planned.Row, out RowSnapshot old) || !HasColumnsOf(before, now))
                return false;
            // The store proves the edited cell itself.
            string edited = (planned as PlannedSet)?.Header;
            for (int c = 0; c < now.Headers.Count; c++)
                if (old.At(c) != row.At(c) && (edited == null || !TableHeaders.Comparer.Equals(TableHeaders.Normalize(now.Headers[c]), edited)) &&
                    !IsWorkedOut(before, now, c, old, row))
                    return false;
            return true;
        }

        // Whether a cell that changed is taken for one that Excel worked out, so that it proves nothing of the row. A table says only that it has formulas,
        // not where. A running number, such as =ROW()-4, changes by as many as its row moved; a running total changes in the other rows that moved too.
        private static bool IsWorkedOut(TableSnapshot before, TableSnapshot now, int column, RowSnapshot old, RowSnapshot row)
        {
            if (!now.HasFormulas) return false;
            CellValue was = old.At(column), then = row.At(column);
            if (was.Kind == CellKind.Number && then.Kind == CellKind.Number && then.Number - was.Number == row.SheetRow - old.SheetRow) return true;
            RowIndex index = RowIndex.Of(now);
            return before.Rows.Any(other => other.Key.Length > 0 && !TableReading.KeyComparer.Equals(other.Key, old.Key) &&
                                            index.ByKey.TryGetValue(other.Key, out List<RowSnapshot> same) && same.Count == 1 && same[0].At(column) != other.At(column));
        }

        /// <summary>Publishes what changed: a new <see cref="Current"/>, then the events, once the state has settled.</summary>
        private void Flush()
        {
            _telling++;
            try
            {
                Tell();
            }
            finally
            {
                // A handler can submit an edit, which is told within this telling: the outer one still asks.
                if (--_telling == 0) _ended.Clear();
            }
        }

        private void Tell()
        {
            foreach ((EditTicket ticket, Work work) in _insertedUntilFlush) ticket.SetInserted(InsertedRows(work));
            _insertedUntilFlush.Clear();
            List<Notes> all = new List<Notes>(_signalled) { _notes };
            _signalled.Clear();
            _notes = new Notes();
            if (all.Any(notes => notes.Tables.Count > 0))
            {
                _reads++;
                Current = new WorkbookSnapshot(_schemas.Where(s => _tables.ContainsKey(s.TableId)).Select(s => _tables[s.TableId]), _reads, _hasher);
            }
            List<Notes> changes = all.Where(notes => notes.Tables.Count > 0).ToList();
            foreach (Notes notes in changes)
                ModelChanged?.Invoke(this, new ModelChange(notes.Origin ?? ChangeOrigin.Reload, notes.Tables, notes.Rekeyed, notes == changes[changes.Count - 1], notes.Wrote));
            foreach (EditTicket ticket in all.SelectMany(notes => notes.Ended)) PendingEnded?.Invoke(this, ticket);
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
            public bool Wrote;

            /// <summary>The window's own write names the change; otherwise the first origin noted does.</summary>
            public void Changed(ChangeOrigin origin, string tableId)
            {
                if (!Tables.Contains(tableId)) Tables.Add(tableId);
                if (Origin == null || origin == ChangeOrigin.Window) Origin = origin;
            }
        }

        /// <summary>Whether the window wrote to the table and could not read it back yet: <see cref="Current"/> holds it as it was before that write.</summary>
        internal bool IsUnread(string tableId) => _unread.ContainsKey(tableId);

        // An insert can make two nameless rows identical. For a cell still open in the window, follow the old row
        // through that insert only if the next read confirms its position and every value.
        internal Func<RowSnapshot, TableSnapshot, RowSnapshot> AfterInsert(string tableId)
        {
            if (!_unread.TryGetValue(tableId, out Unread written) || !written.From.Contains(-1)) return null;
            TableSnapshot before = _tables[tableId];
            return (row, now) =>
            {
                if (row == null || now.BodyRowCount != written.From.Count || !before.Rows.Contains(row)) return null;
                int place = written.From.IndexOf(row.SheetRow - before.HeaderRow - 1);
                int sheetRow = now.HeaderRow + 1 + place;
                return place >= 0 && AsLeft(before, now, sheetRow, written) ? RowIndex.Of(now).BySheetRow[sheetRow] : null;
            };
        }

        /// <summary>
        /// Whether <see cref="Current"/> holds what a batch's set of a cell gives: for a batch that waits, and, while the service tells
        /// of a call, for one that ended in it. A batch that ended is no proof by itself: it can have been refused (#2308), or
        /// Excel would not let the table be read back after it.
        /// </summary>
        internal bool Shows(CellSet set) => _queue.Concat(_ended).Any(work => work.WrittenParts.Contains(set)) && !_unread.Values.Any(unread => unread.Sets.Contains(set));

        /// <summary>What the window wrote to a table it could not read back yet.</summary>
        private sealed class Unread
        {
            public Unread(List<KeyChange> rekeyed, List<(string Key, int SheetRow)> expected, TableStep step, int rows, IEnumerable<CellSet> sets)
            {
                Sets = new HashSet<CellSet>(sets);
                Rekeyed = rekeyed;
                Expected = expected;
                From = Enumerable.Range(0, rows).ToList();
                foreach (int deleted in step.Deleted.Select(d => d.Position).OrderByDescending(d => d).Where(d => d < From.Count)) From.RemoveAt(deleted);
                Came = new List<(string Key, IReadOnlyDictionary<string, CellValue> Values)?>(From.Select(_ => ((string, IReadOnlyDictionary<string, CellValue>)?)null));
                foreach (StepGroup made in step.Inserted)
                {
                    int at = Math.Min(made.Position, From.Count);
                    From.InsertRange(at, Enumerable.Repeat(-1, made.Keys.Count));
                    Came.InsertRange(at, made.Keys.Select((key, i) => ((string, IReadOnlyDictionary<string, CellValue>)?)(key, made.Values[i])));
                }
                foreach (StepSet set in step.Sets) Cells[Cell(set.Row.Row.SheetRow, set.Header)] = set.After;
            }

            /// <summary>For each body place after the batch's write, the place its row had before it; -1 for a row it inserted.</summary>
            public List<int> From { get; }

            /// <summary>For each of those places, the row that the batch inserted there, with what it gave it; null for a row that was there before.</summary>
            public List<(string Key, IReadOnlyDictionary<string, CellValue> Values)?> Came { get; }

            /// <summary>How <see cref="Cells"/> names a cell.</summary>
            public static (int SheetRow, string Header) Cell(int sheetRow, string header) => (sheetRow, TableHeaders.Normalize(header).ToUpperInvariant());

            /// <summary>The cells the batch wrote, with what it wrote, where they stand after it.</summary>
            public Dictionary<(int SheetRow, string Header), CellValue> Cells { get; } = new Dictionary<(int SheetRow, string Header), CellValue>();

            /// <summary>The batch's own sets of the run that is not read back.</summary>
            public HashSet<CellSet> Sets { get; }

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

            /// <summary>Whether an earlier batch deleted the row, or it was lost.</summary>
            public bool Gone { get; set; }

            /// <summary>Whether the row has no key of its own and was not found again as the sheet changed (<see cref="FollowMoves"/>).</summary>
            public bool Lost { get; set; }
        }

        private sealed class PlannedSet : PlannedRow
        {
            public PlannedSet(CellSet source, RowRef row, CellValue expected) : base(source.TableId, row)
            {
                Source = source;
                Header = TableHeaders.Normalize(source.Header);
                Expected = expected;
                Before = expected;
                Value = source.Value;
            }

            /// <summary>The batch's own set, which its ticket names the outcome of (<see cref="EditTicket.OutcomeOf(CellSet)"/>).</summary>
            public CellSet Source { get; }

            public string Header { get; }

            /// <summary>The value the store proves the cell still holds before writing.</summary>
            public CellValue Expected { get; }

            /// <summary>The value the step records as the cell's before: <see cref="Expected"/>, or a waiting undo's value it replaced.</summary>
            public CellValue Before { get; set; }

            public CellValue Value { get; }
        }

        /// <summary>A row a batch deletes.</summary>
        private sealed class PlannedDelete : PlannedRow
        {
            public PlannedDelete(RowDelete source, RowRef row) : base(source.TableId, row)
            {
                Source = source;
            }

            /// <summary>The batch's own delete, which its ticket names the outcome of (<see cref="EditTicket.OutcomeOf(RowDelete)"/>).</summary>
            public RowDelete Source { get; }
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
            private readonly List<TableStep> _steps = new List<TableStep>();

            public Work(EditBatch batch, StepKind kind)
            {
                Batch = batch;
                Kind = kind;
            }

            public EditBatch Batch { get; }

            /// <summary>An edit of the user's, or an undo or redo of <see cref="Step"/>.</summary>
            public StepKind Kind { get; }

            /// <summary>The step an undo or redo writes, put back on its stack when nothing of it is written.</summary>
            public Step Step { get; set; }

            /// <summary>Cells of this undo or redo that a newer edit replaced, with the value this one would have written.</summary>
            public Dictionary<PlannedSet, CellValue> Handoffs { get; } = new Dictionary<PlannedSet, CellValue>();

            /// <summary>What the batch has written in the table so far; <c>null</c> when nothing.</summary>
            public TableStep Written(string tableId) => _steps.FirstOrDefault(s => s.TableId == tableId && !s.IsEmpty);

            /// <summary>What the batch wrote in a table, created when it first writes there.</summary>
            public TableStep StepOf(string tableId, int headerRow)
            {
                TableStep step = _steps.FirstOrDefault(s => s.TableId == tableId);
                if (step == null) _steps.Add(step = new TableStep(tableId, headerRow));
                return step;
            }

            /// <summary>The step this batch makes once fully written; <c>null</c> when it wrote nothing.</summary>
            public Step ToStep()
            {
                List<TableStep> parts = _steps.Where(s => !s.IsEmpty).ToList();
                return parts.Count == 0 ? null : new Step(Batch.Description, parts) { PrimaryTable = Batch.PrimaryTable };
            }
            public List<PlannedSet> Sets { get; } = new List<PlannedSet>();
            public List<PlannedDelete> Deletes { get; } = new List<PlannedDelete>();
            public List<PlannedInsert> Inserts { get; } = new List<PlannedInsert>();

            /// <summary>The batch's own sets, inserts and deletes written so far, as its ticket names them (#1310).</summary>
            public List<object> WrittenParts { get; } = new List<object>();

            /// <summary>The batch's own sets a newer batch replaced before this one wrote them (<see cref="Replace"/>).</summary>
            public List<CellSet> Replaced { get; } = new List<CellSet>();

            /// <summary>Each row the batch inserted, where it sits now, by the insert that made it.</summary>
            public Dictionary<RowInsert, PlannedRow> InsertedAt { get; } = new Dictionary<RowInsert, PlannedRow>();
            public WaitReason WaitingFor { get; set; }
            public bool PartlyWritten { get; set; }
            public bool AtOnce { get; set; }

            /// <summary>How the batch's last run ended.</summary>
            public EditTicket Last { get; set; }

            public bool IsEmpty => Sets.Count == 0 && Deletes.Count == 0 && Inserts.Count == 0;

            /// <summary>Every row the batch still names.</summary>
            public IEnumerable<PlannedRow> Rows => Sets.Concat<PlannedRow>(Deletes);

            /// <summary>The tables the batch still touches: those it sets cells in, then deletes from, then inserts into.</summary>
            public IReadOnlyList<string> Tables =>
                Sets.Select(s => s.TableId).Concat(Deletes.Select(d => d.TableId)).Concat(Inserts.Select(i => i.Source.TableId))
                    .Distinct(StringComparer.Ordinal).ToList();

            public PendingEdit ToPending() => new PendingEdit(Batch, WaitingFor,
                new ReadOnlyCollection<CellSet>(Sets.Select(s => new CellSet(s.TableId, s.Row, s.Header, s.Value)).ToList()),
                new ReadOnlyCollection<RowInsert>(Inserts.Select(i => i.Source).ToList()),
                new ReadOnlyCollection<RowDelete>(Deletes.Select(d => new RowDelete(d.TableId, d.Row)).ToList()),
                InsertedAt.Where(i => !i.Value.Gone).ToDictionary(i => i.Key, i => i.Value.Row));
        }
    }
}
