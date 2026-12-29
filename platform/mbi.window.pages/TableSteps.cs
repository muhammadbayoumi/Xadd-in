using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.window;

namespace mbi.window.pages
{
    /// <summary>A cell that a step sets, with the value it held before.</summary>
    internal sealed class CellEdit
    {
        public CellEdit(TableEditorRow row, string header, CellValue before, CellValue after)
        {
            Row = row;
            Header = header;
            Before = before;
            After = after;
        }

        public TableEditorRow Row { get; }

        public string Header { get; }

        public CellValue Before { get; }

        public CellValue After { get; }

        /// <summary>The batch's set of the cell, once sent: what the ticket names the outcome of (<see cref="EditTicket.OutcomeOf(CellSet)"/>).</summary>
        public CellSet Part { get; set; }
    }

    /// <summary>One gesture of the user, which is one undo step: its batch, and the cells and rows of the table that the answer is about.</summary>
    internal sealed class TableStep
    {
        public TableStep(string description) => Batch = new EditBatch(description);

        public EditBatch Batch { get; }
        public bool IsBlockEdit;
        public TableEditorRow NamingCopy;
        public Action Written;

        public readonly List<CellEdit> Cells = new List<CellEdit>();
        /// <summary>This table's inserts, in order, before any other tables' rows.</summary>
        public readonly List<TableEditorRow> Inserts = new List<TableEditorRow>();
        /// <summary>The deleted rows, the batch's deletes one for one and in order.</summary>
        public readonly List<TableEditorRow> Deletes = new List<TableEditorRow>();
    }

    /// <summary>What <see cref="TableSteps"/> tells the one that holds the table: today's window, or the web window's session.</summary>
    internal interface ITableStepsOwner
    {
        /// <summary>The cell waits for the project's store.</summary>
        void CellWaits(TableEditorRow row, string header);

        /// <summary>The cell waits no more: it is written, or nothing holds it.</summary>
        void CellEnded(TableEditorRow row, string header);

        /// <summary>The cell was refused: what the project holds in it, and why.</summary>
        void CellRefused(TableEditorRow row, string header, CellValue held, string words);

        /// <summary>Whether the row still belongs to the table.</summary>
        bool Has(TableEditorRow row);

        /// <summary>Apply the page’s fill to the added row.</summary>
        void FillRow(TableEditorRow row, IReadOnlyDictionary<string, CellValue> values);

        /// <summary>The row waits for its insert or delete.</summary>
        void RowWaits(TableEditorRow row, RowPending pending);

        /// <summary>The project holds the row at this place. Returns false if the row has left.</summary>
        bool RowAdded(TableEditorRow row, RowRef at);

        /// <summary>The row leaves the table.</summary>
        void RowLeft(TableEditorRow row);

        /// <summary>The insert was refused.</summary>
        void InsertRefused(TableEditorRow row, string words);

        /// <summary>The delete was refused.</summary>
        void DeleteRefused(TableEditorRow row, string words);

        /// <summary>The step was refused, told before its cells.</summary>
        void StepRefused(EditTicket ticket);

        /// <summary>The step's cells and rows have been answered. <paramref name="words"/> is null where the step was not refused.</summary>
        void StepAnswered(EditTicket ticket, TableStep step, string words);

        /// <summary>The store threw and the step is dropped, told before its cells; the exception goes on after them.</summary>
        void StepDropped(TableStep step);
    }

    /// <summary>
    /// Sends one table's steps to its <see cref="EditService"/>, and finds the cells and rows that each answer is about (#2100). Today's
    /// window and the web window's session send by the same code. The caller calls it on the service's thread.
    /// </summary>
    internal sealed class TableSteps : IDisposable
    {
        private readonly EditService _edits;
        private readonly string _tableId;
        private readonly ITableStepsOwner _owner;
        // A page's own words for a refusal; null for the service's.
        private readonly Func<EditTicket, TableSnapshot, string> _refusalWords;
        // The batches the store has not taken yet.
        private readonly Dictionary<EditBatch, TableStep> _waiting = new Dictionary<EditBatch, TableStep>();
        // The step being submitted: the service may end older batches' tickets before it answers this one.
        private TableStep _sending;

        /// <summary>Why a value kept for a pasted row is not sent: Excel's user changed or replaced that row meanwhile.</summary>
        private const string RowChangedWords = "This row changed in Excel before your value reached it, so the value was not saved. Look at the row and type it again.";

        // What a page gives a row the window adds (Attach): its values and its place; null for none.
        private readonly Func<NewRowRead, NewRowFill> _fill;
        private readonly Func<RowCopied, IReadOnlyList<RowBeside>> _rowsBeside;
        private readonly RelatedEdits _related;
        // What a page sets on the rows left as rows are deleted (Attach); null for nothing.
        private readonly Func<RowsDeleted, IReadOnlyList<RowSet>> _afterDelete;
        // The added rows sent at least once, also where Excel refused them: any change of one sends it again.
        private readonly HashSet<TableEditorRow> _begun = new HashSet<TableEditorRow>();
        // The rows the window added whose InsertRow is sent and not yet ended, with what it sent.
        private readonly Dictionary<TableEditorRow, Sent> _sent = new Dictionary<TableEditorRow, Sent>();
        // The columns typed in since, by row: no read may put the sent value back, and they are set once the insert ends (#1441).
        private readonly Dictionary<TableEditorRow, HashSet<string>> _typed = new Dictionary<TableEditorRow, HashSet<string>>();
        // The rows sent as InsertRow and not yet written, in the order sent: what a page's fill is given beside the read.
        private readonly List<Sent> _placed = new List<Sent>();
        // The added rows the user deleted while their InsertRow waited: each is deleted once Excel holds it.
        private readonly HashSet<TableEditorRow> _deleteOnEnd = new HashSet<TableEditorRow>();
        // What a written insert leaves to send, sent from the next turn of the message loop, never inside the service's event.
        private readonly List<TableStep> _later = new List<TableStep>();
        private bool _laterPosted;

        /// <summary>Whether a follow-up step has yet to reach the service.</summary>
        public bool HasLater => _later.Count != 0;
        private readonly TableSchema _schema;
        private readonly Action<Action> _post;
        private bool _disposed;

        /// <summary>Connect one table to the service. The owner posts follow-up steps on a later turn.</summary>
        public TableSteps(EditService edits, TableSchema schema, ITableStepsOwner owner, Func<EditTicket, TableSnapshot, string> refusalWords,
                          Action<Action> post, Func<NewRowRead, NewRowFill> fill = null, Func<RowsDeleted, IReadOnlyList<RowSet>> afterDelete = null,
                          Func<RowCopied, IReadOnlyList<RowBeside>> rowsBeside = null, RelatedEdits related = null)
        {
            _edits = edits ?? throw new ArgumentNullException(nameof(edits));
            _schema = schema ?? throw new ArgumentNullException(nameof(schema));
            _tableId = schema.TableId;
            _post = post ?? throw new ArgumentNullException(nameof(post));
            _fill = fill;
            _afterDelete = afterDelete;
            _rowsBeside = rowsBeside;
            _related = related;
            _owner = owner ?? throw new ArgumentNullException(nameof(owner));
            _refusalWords = refusalWords;
            _edits.PendingEnded += OnPendingEnded;
        }

        /// <summary>Nothing more is told.</summary>
        public void Dispose()
        {
            _disposed = true;
            _later.Clear();
            _edits.PendingEnded -= OnPendingEnded;
        }

        public static RowRef RefOf(TableEditorRow row) => new RowRef(row.Key, row.SheetRow);

        /// <summary>A cell's <c>Set</c> on its row as the table knows it now, kept with the batch's set of it to read its outcome by (#1310).</summary>
        public void Set(TableStep step, CellEdit cell)
        {
            cell.Part = step.Batch.SetCell(_tableId, RefOf(cell.Row), cell.Header, cell.After);
            step.Cells.Add(cell);
        }

        /// <summary>Sends the step and tells its answer. A step that changes nothing is not sent. What the store throws goes on.</summary>
        public void Send(TableStep step)
        {
            if (_disposed || step.Batch.IsEmpty) return;
            EditTicket ticket;
            _sending = step;
            try
            {
                AddRowsBeside(step);
                ticket = _related == null ? _edits.Submit(step.Batch) : _edits.SubmitWithRelated(step.Batch, _tableId, _related.Invoke);
            }
            catch
            {
                // A cell it took over from an older step waits no more, unless a step the service holds sets it (#1310).
                foreach (TableEditorRow row in step.Inserts) Forget(row);
                _owner.StepDropped(step);
                ILookup<TableEditorRow, string> takenOver = TakenOver();
                foreach (CellEdit cell in step.Cells)
                {
                    if (!takenOver[cell.Row].Contains(cell.Header, TableHeaders.Comparer)) _owner.CellEnded(cell.Row, cell.Header);
                }
                throw;
            }
            finally
            {
                _sending = null;
            }
            if (ticket.Status != EditStatus.Waiting)
            {
                Answer(ticket, step);
                return;
            }
            _waiting[ticket.Batch] = step;
            foreach (CellEdit cell in step.Cells) _owner.CellWaits(cell.Row, cell.Header);
            foreach (TableEditorRow row in step.Inserts) _owner.RowWaits(row, RowPending.Added);
            foreach (TableEditorRow row in step.Deletes) _owner.RowWaits(row, RowPending.Deleted);
            _owner.StepAnswered(ticket, step, null);
        }

        // A second Add can take its values from a draft, even one since deleted. A row that had its name was the source itself: once it is
        // deleted there is none, and the rows of an older one would not go with its values.
        private RowSnapshot NamedSource(TableEditorRow from, string name)
        {
            if (!_edits.Current.Tables.TryGetValue(_tableId, out TableSnapshot table)) return null;
            for (; from != null; from = from.CopiedFrom)
            {
                if (!_owner.Has(from) && from.Key.Length != 0) return null;
                if (from.IsNew || !_owner.Has(from)) continue;
                var held = TableRows.Find(table, RefOf(from));
                if (held != null && !held[name].IsBlank) return held;
            }
            return null;
        }

        // Append only after all of this table's inserts so that AnswerRows still finds them by position.
        // A refused name keeps its source for the corrected name. A paste consumes the name without copying.
        private void AddRowsBeside(TableStep step)
        {
            if (_rowsBeside == null || _schema.KeyHeaders.Count != 1) return;
            string name = _schema.KeyHeaders[0];
            foreach (var row in step.Inserts.Concat(step.Cells.Where(c => TableHeaders.Comparer.Equals(c.Header, name))
                                                               .Select(c => c.Row)).Distinct())
            {
                var from = row.CopiedFrom;
                // The stored key distinguishes a rename from the first name, including after undo.
                if (from == null || row.Key.Length != 0 || row[name].IsBlank || step.IsBlockEdit) continue;
                var copy = new RowCopied(NamedSource(from, name), row.Values);
                if (step.Inserts.Count + step.Cells.Count == 1 && step.Deletes.Count == 0) step.NamingCopy = row;
                var others = _rowsBeside(copy);
                if (others == null) continue;
                foreach (var other in others) step.Batch.InsertRow(other.TableId, other.Position, other.Values);
                step.Written += copy.TellWritten;
            }
        }

        // The grid still holds every typed value. Replace the whole first-name gesture, including
        // its other tables, before the grid resends the row under another name or drops it.
        internal void WithdrawCopy(TableEditorRow row)
        {
            var step = _waiting.Values.FirstOrDefault(s => s.NamingCopy == row);
            if (step == null || !_edits.TryDiscardPending(step.Batch)) return;
            _waiting.Remove(step.Batch);
            if (step.Inserts.Count != 0)
            {
                Forget(row);
                _owner.RowWaits(row, RowPending.None);
            }
            else _owner.CellEnded(row, step.Cells[0].Header);
        }

        private void OnPendingEnded(object sender, EditTicket ticket)
        {
            TableStep step;
            if (!_waiting.TryGetValue(ticket.Batch, out step)) return;
            _waiting.Remove(ticket.Batch);
            Answer(ticket, step);
        }

        /// <summary>
        /// Tells the ticket part by part (<see cref="EditTicket.OutcomeOf(CellSet)"/>, #1310): what was written ends, also in a step
        /// refused after it; what was refused goes back with its words; a cell that a newer step set again is left to that step's
        /// answer while the service holds it (<see cref="TakenOver"/>), and else waits no more.
        /// </summary>
        private void Answer(EditTicket ticket, TableStep step)
        {
            string words = null;
            if (ticket.Status != EditStatus.Written)
            {
                words = WordsOf(ticket);
                _owner.StepRefused(ticket);
            }
            ILookup<TableEditorRow, string> takenOver = null;
            foreach (CellEdit cell in step.Cells)
            {
                PartOutcome outcome = ticket.OutcomeOf(cell.Part);
                if (outcome == PartOutcome.Written) _owner.CellEnded(cell.Row, cell.Header);
                else if (outcome != PartOutcome.Replaced) _owner.CellRefused(cell.Row, cell.Header, HeldValue(cell), words);
                else
                {
                    takenOver = takenOver ?? TakenOver();
                    if (!takenOver[cell.Row].Contains(cell.Header, TableHeaders.Comparer)) _owner.CellEnded(cell.Row, cell.Header);
                }
            }
            AnswerRows(ticket, step, words);
            if (ticket.Status == EditStatus.Written) step.Written?.Invoke();
            _owner.StepAnswered(ticket, step, words);
        }

        /// <summary>Whether a step that the service still holds sets the cell.</summary>
        public bool Holds(TableEditorRow row, string header) => TakenOver()[row].Contains(header, TableHeaders.Comparer);

        /// <summary>
        /// The cells, by row, that a step the service still holds sets: a waiting one, or the one being submitted, answered after
        /// the tickets the service ends meanwhile. A step the service dropped holds none: the store threw on it, or a newer step
        /// took all its cells (#1443). So a cell taken over from an older step waits only while one holds it.
        /// </summary>
        private ILookup<TableEditorRow, string> TakenOver()
        {
            var held = new HashSet<EditBatch>(_edits.Pending.Select(pending => pending.Batch));
            return _waiting.Values.Append(_sending).Where(step => step != null && held.Contains(step.Batch))
                           .SelectMany(step => step.Cells).ToLookup(cell => cell.Row, cell => cell.Header);
        }

        /// <summary>The words for a refusal: the page's, else the service's detail, else its first problem's.</summary>
        private string WordsOf(EditTicket ticket)
        {
            TableSnapshot table;
            string own = _refusalWords != null && _edits.Current.Tables.TryGetValue(_tableId, out table) ? _refusalWords(ticket, table) : null;
            if (!string.IsNullOrWhiteSpace(own)) return own;
            if (!string.IsNullOrWhiteSpace(ticket.Detail)) return ticket.Detail;
            TableProblem problem = ticket.Problems.FirstOrDefault(p => !string.IsNullOrWhiteSpace(p.Message));
            return problem != null ? problem.Message : "The change was not saved.";
        }

        /// <summary>What the project holds in a refused cell, as the service read it after the refusal; the value before the edit when the row is gone.</summary>
        public CellValue HeldValue(CellEdit cell)
        {
            TableSnapshot table;
            if (!_edits.Current.Tables.TryGetValue(_tableId, out table)) return cell.Before;
            RowSnapshot row = table.Rows.FirstOrDefault(r => r.SheetRow == cell.Row.SheetRow && TableReading.KeyComparer.Equals(r.Key, cell.Row.Key))
                              ?? (cell.Row.Key.Length > 0 ? table.Rows.FirstOrDefault(r => TableReading.KeyComparer.Equals(r.Key, cell.Row.Key)) : null);
            return row != null ? row[cell.Header] : cell.Before;
        }

        internal void Delete(IReadOnlyList<TableEditorRow> rows)
        {
            var step = new TableStep(rows.Count == 1 ? "Delete row" : "Delete rows");
            foreach (TableEditorRow row in rows)
            {
                if (row.IsNew && _sent.ContainsKey(row))
                {
                    // Its InsertRow waits: the row is deleted once Excel holds it (or leaves the grid if Excel refuses it).
                    _deleteOnEnd.Add(row);
                    _owner.RowWaits(row, RowPending.Deleted);
                    continue;
                }
                if (row.IsNew)
                {
                    // Excel never held it: it leaves the grid, and nothing is sent.
                    _owner.RowLeft(row);
                    continue;
                }
                step.Batch.DeleteRow(_tableId, RefOf(row));
                step.Deletes.Add(row);
            }
            SetAfterDelete(step);
            Send(step);
        }

        /// <summary>
        /// Adds what the page sets on the rows left once this batch's rows are gone. The cells are no part of the step: the read
        /// after the write shows them, and a refusal shows on the deleted row. While another batch of the table waits for Excel
        /// the delete goes alone: the service checks a batch's keys against the sheet without the waiting ones, so a number that
        /// batch frees would refuse the delete.
        /// </summary>
        private void SetAfterDelete(TableStep step)
        {
            TableSnapshot table;
            if (_afterDelete == null || step.Deletes.Count == 0 || !_edits.Current.Tables.TryGetValue(_tableId, out table)) return;
            if (_edits.Pending.Any(waiting => waiting.Batch.Sets.Any(s => s.TableId == _tableId) || waiting.Batch.Inserts.Any(i => i.TableId == _tableId)
                                              || waiting.Batch.Deletes.Any(d => d.TableId == _tableId))) return;
            var deleted = new HashSet<int>(step.Deletes.Select(row => row.SheetRow));
            IReadOnlyList<RowSet> sets = _afterDelete(new RowsDeleted(table, table.Rows.Where(r => deleted.Contains(r.SheetRow)).ToList(),
                                                                      table.Rows.Where(r => !deleted.Contains(r.SheetRow)).ToList()));
            if (sets == null) return;
            step.Batch.DeletesFirst = true;
            foreach (RowSet set in sets)
            {
                if (set.Row[set.Header] != set.Value) step.Batch.Set(_tableId, new RowRef(set.Row.Key, set.Row.SheetRow), set.Header, set.Value);
            }
        }

        /// <summary>One cell's edit into the batch: a <c>Set</c> on a row Excel holds, else the added row's <c>InsertRow</c>.</summary>
        internal void Add(TableStep step, CellEditedEventArgs edit)
        {
            TableEditorRow row = edit.Row;
            if (row.CopiedFrom != null && _schema.KeyHeaders.Contains(edit.Header, TableHeaders.Comparer)) WithdrawCopy(row);
            if (row.IsNew)
            {
                // A value cleared in a row that starts with others (TableView.AddedRow) is no value typed: the row waits for one.
                if (edit.After.IsBlank && !_begun.Contains(row)) return;
                if (_sent.ContainsKey(row) && !step.Inserts.Contains(row))
                {
                    if (!_typed.TryGetValue(row, out HashSet<string> typed)) _typed[row] = typed = new HashSet<string>(TableHeaders.Comparer);
                    typed.Add(TableHeaders.Normalize(edit.Header));
                    if (_schema.KeyHeaders.Contains(edit.Header, TableHeaders.Comparer)) _sent[row].NamePasted = step.IsBlockEdit;
                }
                else if (!step.Inserts.Contains(row)) Insert(step, row);
                return;
            }
            // Typed again after a read made the row the table's: this edit sends it.
            if (_typed.TryGetValue(row, out HashSet<string> since)) since.Remove(TableHeaders.Normalize(edit.Header));
            Set(step, new CellEdit(row, edit.Header, edit.Before, edit.After));
        }

        /// <summary>
        /// A row the window added: its first values go as <c>InsertRow</c> at the end; a row with no value yet sends nothing,
        /// and one whose insert waits sends nothing more until it ends, when what changed meanwhile is set (<see cref="EndAdded"/>).
        /// Where the page gives a fill, the row takes its values and goes where it says: the fill is
        /// asked with the read and the rows sent before that the read does not hold yet (<see cref="ReadForFill"/>).
        /// </summary>
        internal void Insert(TableStep step, TableEditorRow row)
        {
            if (_sent.ContainsKey(row)) return;
            if (_rowsBeside == null) row.CopiedFrom = null;
            var values = new Dictionary<string, CellValue>(TableHeaders.Comparer);
            foreach (KeyValuePair<string, CellValue> value in row.Values)
            {
                if (!value.Value.IsBlank) values[value.Key] = value.Value;
            }
            if (values.Count == 0) return;
            int position = EndOfTable();
            if (_fill != null)
            {
                NewRowFill filled = _fill(ReadForFill());
                if (filled != null)
                {
                    // The row takes the filled values too, so it holds what was sent and its end sets nothing more on it.
                    _owner.FillRow(row, filled.Values);
                    foreach (KeyValuePair<string, CellValue> value in filled.Values) values[TableHeaders.Normalize(value.Key)] = value.Value;
                    // A place the table has no row for, below 0 or past its end, is its end.
                    position = filled.Position >= 0 && filled.Position <= EndOfTable() ? filled.Position : EndOfTable();
                }
            }
            step.Batch.InsertRow(_tableId, position, values);
            step.Inserts.Add(row);
            _begun.Add(row);
            _sent[row] = new Sent { Row = row, Values = values, Position = position, Part = step.Batch.Inserts[step.Batch.Inserts.Count - 1] };
            _placed.Add(_sent[row]);
        }

        /// <summary>
        /// What a page's fill is asked with (<see cref="NewRowRead"/>): the table as the service last read it, or <c>null</c>
        /// when it holds none, and the rows this table sent as <c>InsertRow</c> that the read does not hold yet, in the order
        /// sent. A row the read has come to hold is no longer placed.
        /// </summary>
        private NewRowRead ReadForFill()
        {
            TableSnapshot table;
            if (_edits.Current.Tables.TryGetValue(_tableId, out table) && _placed.Count > 0)
            {
                // Asked for each row of a paste: the table is gone through once each time, and not once for each row sent before.
                var rows = new HashSet<int>(table.Rows.Select(r => r.SheetRow));
                var keys = new HashSet<string>(table.Rows.Select(r => r.Key), TableReading.KeyComparer);
                _placed.RemoveAll(sent => Held(rows, keys, sent));
            }
            return new NewRowRead(table, _placed.Select(sent => new NewRowPlaced(sent.Values, sent.Position)).ToList());
        }

        /// <summary>Whether the read holds a row an insert sent: by its sheet row once Excel gave it one, else by the key the values sent make.</summary>
        private bool Held(HashSet<int> rows, HashSet<string> keys, Sent sent)
        {
            if (sent.Row.SheetRow > 0) return rows.Contains(sent.Row.SheetRow);
            string key = TableReading.KeyOf(_schema, sent.Values);
            return key.Length > 0 && keys.Contains(key);
        }

        /// <summary>A row whose insert will not be written, or is gone from Excel: no longer sent, nor placed, and nothing typed in it waits.</summary>
        private void Forget(TableEditorRow row)
        {
            if (_typed.TryGetValue(row, out HashSet<string> typed))
            {
                foreach (string header in typed) _owner.CellEnded(row, header);
            }
            _typed.Remove(row);
            foreach (TableStep later in _later) later.Cells.RemoveAll(cell => cell.Row == row);
            row.Placed = null;
            _sent.Remove(row);
            _placed.RemoveAll(sent => sent.Row == row);
        }

        private void AnswerRows(EditTicket ticket, TableStep step, string words)
        {
            var later = new TableStep("Edit");
            var deletes = new List<TableEditorRow>();
            for (int i = 0; i < step.Inserts.Count; i++)
            {
                TableEditorRow row = step.Inserts[i];
                if (ticket.OutcomeOf(ticket.Batch.Inserts[i]) == PartOutcome.Written) EndAdded(row, i < ticket.Inserted.Count ? ticket.Inserted[i] : null, later, deletes);
                else RefuseAdded(row, words);
            }
            for (int i = 0; i < step.Deletes.Count; i++)
            {
                TableEditorRow row = step.Deletes[i];
                if (ticket.OutcomeOf(ticket.Batch.Deletes[i]) == PartOutcome.Written)
                {
                    // A written insert the user deleted meanwhile is gone from Excel, so it is no longer placed.
                    _owner.RowLeft(row);
                    Forget(row);
                }
                else _owner.DeleteRefused(row, words);
            }
            if (later.Cells.Count > 0) SendSoon(later);
            if (deletes.Count > 0)
            {
                var gone = new TableStep(deletes.Count > 1 ? "Delete rows" : "Delete row");
                gone.Deletes.AddRange(deletes);
                SendSoon(gone);
            }
        }

        /// <summary>
        /// A row the window added that Excel inserted: the table's, on <paramref name="at"/>, where the service says it landed
        /// (<c>null</c> when a later batch of the same call deleted it); what was typed into it while its insert waited goes to
        /// <paramref name="later"/>, or the row to <paramref name="deletes"/> when the user deleted it meanwhile. A row a read
        /// bound while the rest of its batch waited is the table's already (#1310), and what was typed into it before that read
        /// still goes (#1441).
        /// </summary>
        private void EndAdded(TableEditorRow row, RowRef at, TableStep later, List<TableEditorRow> deletes)
        {
            Sent sent;
            _sent.TryGetValue(row, out sent);
            _sent.Remove(row);
            HashSet<string> typed;
            _typed.TryGetValue(row, out typed);
            _typed.Remove(row);
            row.Placed = null;
            bool delete = _deleteOnEnd.Remove(row);
            RowSnapshot held = at != null && _edits.Current.Tables.TryGetValue(_tableId, out TableSnapshot table) ? TableRows.Find(table, at) : null;
            if (held == null && !row.IsNew)
            {
                // A read gave it to the table, and it was changed in Excel since: another row may stand in its place. A row that the
                // user deleted leaves with that delete's own answer.
                Forget(row);
                if (!_owner.Has(row)) return;
                if (delete) _owner.DeleteRefused(row, RowChangedWords);
                else if (row.Pending != RowPending.Deleted && typed != null && sent != null)
                {
                    foreach (string header in typed.Where(h => row[h] != sent.ValueOf(h)))
                        _owner.CellRefused(row, header, HeldValue(new CellEdit(row, header, sent.ValueOf(header), row[header])), RowChangedWords);
                }
                foreach (string header in typed ?? Enumerable.Empty<string>()) _owner.CellEnded(row, header);
                return;
            }
            if (at == null)
            {
                // A later batch of the same call deleted it in Excel.
                _owner.RowLeft(row);
                Forget(row);
                return;
            }
            // Written: the service read the table back before it ended the ticket, so its Current holds the row. Where
            // that read failed, the table waits to be read, and the next batch reads it first (EditService's stale
            // reads; a fill asked before that sees the old read, #1363). Either way the row is no longer placed, and an
            // Excel delete before the next fill cannot leave it there (#1346 gate, architecture SHOULD-1).
            _placed.RemoveAll(placed => placed.Row == row);
            // Written in an earlier run of a batch that then waited, the row may be in a read bound since, which made it the
            // table's where Excel held it (TableRows.Match): it is not ended again, and what was typed into it after
            // that read went to Excel as its own edit.
            bool bound = !row.IsNew;
            // Excel may have moved it since that read.
            if (bound)
            {
                row.SheetRow = held.SheetRow;
                row.Key = held.Key;
            }
            // Excel holds the row under the key the values it was sent make, not one typed since; a row the user
            // deleted meanwhile stays struck through until its delete is written.
            if (!bound && !_owner.RowAdded(row, at)) return;
            // What the sheet holds in it, its own columns' formulas too, finds it in the next read when it has no key.
            if (held != null) row.ReadFrom(held, _edits.Current.Tables[_tableId].Headers);
            if (delete)
            {
                // What was typed in it goes with it: should Excel refuse the delete, the row shows what Excel holds.
                foreach (string header in typed ?? Enumerable.Empty<string>()) _owner.CellEnded(row, header);
                deletes.Add(row);
                return;
            }
            if (sent == null || typed == null) return;
            foreach (string header in typed)
            {
                CellValue was = sent.ValueOf(header);
                if (row[header] == was)
                {
                    _owner.CellEnded(row, header);
                    continue;
                }
                // Waiting from now, so a read bound before the Set goes keeps what the user typed.
                _owner.CellWaits(row, header);
                if (sent.NamePasted && _schema.KeyHeaders.Contains(header, TableHeaders.Comparer)) later.IsBlockEdit = true;
                later.Cells.Add(new CellEdit(row, header, was, row[header]));
            }
        }

        /// <summary>
        /// A row the window added that Excel did not insert: the window's again, its values kept, <paramref name="words"/> on
        /// its first value's cell; one the user deleted meanwhile leaves the grid.
        /// </summary>
        private void RefuseAdded(TableEditorRow row, string words)
        {
            // An insert Excel never took leaves the row the window's again: not placed.
            Forget(row);
            if (_deleteOnEnd.Remove(row))
            {
                // The user deleted it meanwhile, and Excel never took it: it leaves the grid.
                _owner.RowLeft(row);
                return;
            }
            _owner.InsertRefused(row, words);
        }

        private void SendSoon(TableStep step)
        {
            if (_disposed) return;
            _later.Add(step);
            PostLater();
        }

        private void PostLater()
        {
            if (_laterPosted) return;
            _laterPosted = true;
            _post(SendLater);
        }

        private void SendLater()
        {
            _laterPosted = false;
            if (_disposed) return;
            try
            {
                for (int left = _later.Count; left > 0 && !_disposed; left--)
                {
                    TableStep kept = _later[0];
                    _later.RemoveAt(0);
                    SendKept(kept);
                }
            }
            finally
            {
                // The store threw on one: the others still go.
                if (_later.Count > 0) PostLater();
            }
        }

        private void SendKept(TableStep kept)
        {
            var step = new TableStep(kept.Batch.Description) { IsBlockEdit = kept.IsBlockEdit };
            // A row that left the table names no row of Excel's any more.
            foreach (CellEdit cell in kept.Cells.Where(c => _owner.Has(c.Row)))
            {
                if (cell.Row[cell.Header] != cell.After)
                {
                    // Not where that edit still waits: the wait is its own.
                    if (!Holds(cell.Row, cell.Header)) _owner.CellEnded(cell.Row, cell.Header);
                    continue;
                }
                Set(step, cell);
            }
            foreach (TableEditorRow row in kept.Deletes.Where(_owner.Has))
            {
                step.Batch.DeleteRow(_tableId, RefOf(row));
                step.Deletes.Add(row);
            }
            SetAfterDelete(step);
            Send(step);
        }

        /// <summary>Locate written inserts and mark later edits before the owner binds the read.</summary>
        internal void BeforeBind()
        {
            // A pasted row that is written while the rest waits: the service knows where it stands.
            Dictionary<RowInsert, RowRef> placed = _edits.Pending.SelectMany(pending => pending.InsertedAt).ToDictionary(i => i.Key, i => i.Value);
            foreach (Sent sent in _sent.Values) sent.Row.Placed = placed.TryGetValue(sent.Part, out RowRef at) ? at : null;
            // The read may hold an added row as it was sent: what was typed in it since waits, so the read leaves it (#1441).
            foreach (KeyValuePair<TableEditorRow, HashSet<string>> row in _typed)
            {
                foreach (string header in row.Value.Where(h => row.Key[h] != _sent[row.Key].ValueOf(h)))
                    _owner.CellWaits(row.Key, header);
            }
        }

        /// <summary>The body position after the table's last row, as the service last read it: where an added row goes.</summary>
        private int EndOfTable()
        {
            TableSnapshot table;
            return _edits.Current.Tables.TryGetValue(_tableId, out table) ? table.BodyRowCount : 0;
        }

        /// <summary>A row sent as <c>InsertRow</c> that no read has held yet: the row, with what it was sent and where.</summary>
        private sealed class Sent
        {
            internal TableEditorRow Row;

            internal Dictionary<string, CellValue> Values;

            internal int Position;
            internal bool NamePasted;

            /// <summary>The batch's insert of it.</summary>
            internal RowInsert Part;

            /// <summary>What was sent in a column, blank for none.</summary>
            internal CellValue ValueOf(string header) => Values.TryGetValue(header, out CellValue value) ? value : CellValue.Empty;
        }
    }
}
