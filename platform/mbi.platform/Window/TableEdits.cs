using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.editing;
using mbi.window.pages;

namespace mbi.platform.window
{
    /// <summary>
    /// Connects a window table to an <see cref="EditService"/> (#1277 part 2, #1280): what the user types in the table
    /// becomes <see cref="EditBatch"/>es, and what the service answers shows in the table. One gesture is one batch (#550),
    /// so one written gesture is one undo step (#770): a typed cell is one <c>Set</c>; a paste, or a clear of several cells,
    /// one batch; a row the window added (<see cref="TableView.AddRow"/>) sends nothing until it has a value, and then
    /// <c>InsertRow</c> at the end, as a read leaves fully blank rows out, or where a page's fill (<see cref="Attach"/>)
    /// puts it and with the values it gives (<see cref="NewRowFill"/>); its later values are <c>Set</c> on the row Excel
    /// holds; and the × is <c>DeleteRow</c>. A batch Excel takes later shows as waiting until <see cref="EditService.PendingEnded"/>;
    /// one it refuses shows the service's own words on the cell or the row. Every change the service reads, the window's own
    /// write and a change made in Excel alike, is bound into the table from the next turn of the message loop (#979), so a
    /// change in Excel the host reports (<see cref="EditService.MarkChanged(ChangeOrigin, string)"/>,
    /// <see cref="EditService.ReadChanged"/>) shows with no Recognize. A read-only workbook makes the table read-only.
    /// It lives here because the grid (<see cref="TableView.Editor"/>) is the window's own. UI thread only.
    /// </summary>
    public sealed class TableEdits : IDisposable, ITableStepsOwner
    {
        /// <summary>The service's own words for a read-only workbook (<see cref="EditService.Submit"/>).</summary>
        private const string ReadOnlyWords = "The workbook is read-only, so the window only shows it.";

        /// <summary>Why a value kept for a pasted row is not sent: Excel's user changed or replaced that row meanwhile.</summary>
        private const string RowChangedWords = "This row changed in Excel before your value reached it, so the value was not saved. Look at the row and type it again.";

        private readonly TableView _view;
        private readonly TableEditor _editor;
        private readonly EditService _edits;
        private readonly string _tableId;
        // What a page gives a row the window adds (Attach): its values and its place; null for none.
        private readonly Func<NewRowRead, NewRowFill> _fill;
        // What a page sets on the rows left as rows are deleted (Attach); null for nothing.
        private readonly Func<RowsDeleted, IReadOnlyList<RowSet>> _afterDelete;
        // Sends the steps, and finds the cells an answer is about.
        private readonly TableSteps _steps;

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
        private bool _rebindPosted;
        private bool _setReadOnly;
        private bool _detached;

        private TableEdits(TableView view, EditService edits, string tableId, Func<NewRowRead, NewRowFill> fill,
                           Func<RowsDeleted, IReadOnlyList<RowSet>> afterDelete, Func<EditTicket, TableSnapshot, string> refusalWords)
        {
            _afterDelete = afterDelete;
            _view = view;
            _editor = view.Editor;
            _edits = edits;
            _tableId = tableId;
            _fill = fill;
            _steps = new TableSteps(edits, tableId, this, refusalWords);
            _editor.CellEdited += OnCellEdited;
            _editor.EditsCommitted += OnEditsCommitted;
            _editor.DeleteRequested += OnDeleteRequested;
            _edits.ModelChanged += OnModelChanged;
            // A view disposed detaches, so the service never holds a disposed grid through its events.
            _view.Disposed += OnViewDisposed;
            FollowReadOnly();
            _view.Record?.RefreshUnitAccess();
        }

        /// <summary>
        /// Connects <paramref name="view"/>, the window's table of <paramref name="tableId"/>, to <paramref name="edits"/>.
        /// The module still binds the first read; from then on every read the service makes of the table is bound here.
        /// Dispose the result to detach: the table then sends nothing, and binds nothing more.
        /// <para>
        /// The service's events change the grid when they are raised (design 3.3 rule 2, "One dispatcher"), so the host calls
        /// the service only from the window's own message handling: from Excel's events (<see cref="EditService.MarkChanged(ChangeOrigin, string)"/>,
        /// <see cref="EditService.ReadChanged"/>, <see cref="EditService.RetryPending"/>) through <c>IShellDispatcher.Post</c>.
        /// The answers are not posted here, because a written insert's row (<see cref="EditTicket.Inserted"/>) is true only when
        /// the ticket is given: a gesture run in between could move it. What a written insert leaves to send is posted, so
        /// the service is never called inside its own event.
        /// </para>
        /// </summary>
        /// <param name="view">The window's table.</param>
        /// <param name="edits">The service that writes the module's tables.</param>
        /// <param name="tableId">The table's id in the schema.</param>
        /// <param name="fill">
        /// Gives a row the window adds the values of the columns the page fills and its place in the table
        /// (<see cref="NewRowFill"/>): asked when the row's first value is typed, with the table as the service last read it
        /// and the rows already sent as <c>InsertRow</c> that the read does not hold yet (<see cref="NewRowRead"/>), so the
        /// second row of a paste, and a row added while an earlier insert waits, see the ones before them.
        /// <c>null</c>, or a <c>null</c> it gives, adds nothing: the row goes to the end with its typed values.
        /// </param>
        /// <param name="afterDelete">
        /// Gives the cells the page sets on the rows left as the user deletes rows (<see cref="RowsDeleted"/>), such as a zone's
        /// number: sent with the delete as one step, so one undo brings both back (#1769). <c>null</c> sets nothing.
        /// </param>
        /// <param name="refusalWords">
        /// Gives the words a refused edit shows, from its ticket and the table as the service last read it, so a page can say
        /// it in its own terms (#1897). <c>null</c>, or a <c>null</c> it gives, shows the service's words.
        /// </param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="ArgumentException">The view shows another table.</exception>
        public static IDisposable Attach(TableView view, EditService edits, string tableId, Func<NewRowRead, NewRowFill> fill = null,
                                         Func<RowsDeleted, IReadOnlyList<RowSet>> afterDelete = null,
                                         Func<EditTicket, TableSnapshot, string> refusalWords = null)
        {
            if (view == null) throw new ArgumentNullException(nameof(view));
            if (edits == null) throw new ArgumentNullException(nameof(edits));
            if (tableId == null) throw new ArgumentNullException(nameof(tableId));
            if (!string.Equals(view.Editor.Schema.TableId, tableId, StringComparison.Ordinal))
                throw new ArgumentException("The view shows '" + view.Editor.Schema.TableId + "', not '" + tableId + "'.", nameof(tableId));
            return new TableEdits(view, edits, tableId, fill, afterDelete, refusalWords);
        }

        /// <summary>Detaches: the table sends nothing more, and a rebind already posted binds nothing.</summary>
        public void Dispose()
        {
            if (_detached) return;
            _detached = true;
            _editor.CellEdited -= OnCellEdited;
            _editor.EditsCommitted -= OnEditsCommitted;
            _editor.DeleteRequested -= OnDeleteRequested;
            _edits.ModelChanged -= OnModelChanged;
            _steps.Dispose();
            _view.HandleCreated -= OnHandleCreated;
            _view.HandleCreated -= OnHandleCreatedLater;
            _view.Disposed -= OnViewDisposed;
            if (!_view.IsDisposed) _view.Record?.RefreshUnitAccess();
            _later.Clear();
        }

        private void OnViewDisposed(object sender, EventArgs e) => Dispose();

        // ---------------------------------------------------------------------------------------------------------------
        // Gestures to batches

        private void OnCellEdited(object sender, CellEditedEventArgs e)
        {
            var step = new TableStep("Edit " + e.Header);
            Add(step, e);
            _steps.Send(step);
        }

        private void OnEditsCommitted(object sender, EditsCommittedEventArgs e)
        {
            var step = new TableStep(e.Inserted.Count == 0 && e.Edits.All(x => x.After.IsBlank) ? "Clear" : "Paste");
            foreach (CellEditedEventArgs edit in e.Edits) Add(step, edit);
            foreach (TableEditorRow row in e.Inserted) Insert(step, row);
            _steps.Send(step);
        }

        private void OnDeleteRequested(object sender, RowDeleteEventArgs e)
        {
            var step = new TableStep(e.Rows.Count == 1 ? "Delete row" : "Delete rows");
            foreach (TableEditorRow row in e.Rows)
            {
                if (row.IsNew && _sent.ContainsKey(row))
                {
                    // Its InsertRow waits: the row is deleted once Excel holds it (or leaves the grid if Excel refuses it).
                    _deleteOnEnd.Add(row);
                    _editor.SetRowPending(row, RowPending.Deleted);
                    continue;
                }
                if (row.IsNew)
                {
                    // Excel never held it: it leaves the grid, and nothing is sent.
                    _editor.EndRowDeleted(row);
                    continue;
                }
                step.Batch.DeleteRow(_tableId, TableSteps.RefOf(row));
                step.Deletes.Add(row);
            }
            SetAfterDelete(step);
            _steps.Send(step);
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
        private void Add(TableStep step, CellEditedEventArgs edit)
        {
            TableEditorRow row = edit.Row;
            if (row.IsNew)
            {
                // A value cleared in a row that starts with others (TableView.AddedRow) is no value typed: the row waits for one.
                if (edit.After.IsBlank && !_begun.Contains(row)) return;
                if (_sent.ContainsKey(row) && !step.Inserts.Contains(row))
                {
                    if (!_typed.TryGetValue(row, out HashSet<string> typed)) _typed[row] = typed = new HashSet<string>(TableHeaders.Comparer);
                    typed.Add(TableHeaders.Normalize(edit.Header));
                }
                else if (!step.Inserts.Contains(row)) Insert(step, row);
                return;
            }
            // Typed again after a read made the row the table's: this edit sends it.
            if (_typed.TryGetValue(row, out HashSet<string> since)) since.Remove(TableHeaders.Normalize(edit.Header));
            _steps.Set(step, new CellEdit(row, edit.Header, edit.Before, edit.After));
        }

        /// <summary>
        /// A row the window added: its first values go as <c>InsertRow</c> at the end; a row with no value yet sends nothing,
        /// and one whose insert waits sends nothing more until it ends, when what changed meanwhile is set (<see cref="EndAdded"/>).
        /// Where the page gives a fill (<see cref="Attach"/>), the row takes its values and goes where it says: the fill is
        /// asked with the read and the rows sent before that the read does not hold yet (<see cref="ReadForFill"/>).
        /// </summary>
        private void Insert(TableStep step, TableEditorRow row)
        {
            if (_sent.ContainsKey(row)) return;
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
                    _editor.FillRow(row, filled.Values);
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
            if (_edits.Current.Tables.TryGetValue(_tableId, out table)) _placed.RemoveAll(sent => Held(table, sent));
            return new NewRowRead(table, _placed.Select(sent => new NewRowPlaced(sent.Values, sent.Position)).ToList());
        }

        /// <summary>Whether the read holds a row an insert sent: by its sheet row once Excel gave it one, else by the key the values sent make.</summary>
        private bool Held(TableSnapshot table, Sent sent)
        {
            if (sent.Row.SheetRow > 0) return table.Rows.Any(r => r.SheetRow == sent.Row.SheetRow);
            string key = TableReading.KeyOf(_editor.Schema, sent.Values);
            return key.Length > 0 && table.Rows.Any(r => TableReading.KeyComparer.Equals(r.Key, key));
        }

        /// <summary>A row whose insert will not be written, or is gone from Excel: no longer sent, nor placed, and nothing typed in it waits.</summary>
        private void Forget(TableEditorRow row)
        {
            if (_typed.TryGetValue(row, out HashSet<string> typed))
            {
                foreach (string header in typed) _editor.EndPending(row, header);
            }
            _typed.Remove(row);
            foreach (TableStep later in _later) later.Cells.RemoveAll(cell => cell.Row == row);
            row.Placed = null;
            _sent.Remove(row);
            _placed.RemoveAll(sent => sent.Row == row);
        }

        // ---------------------------------------------------------------------------------------------------------------
        // Answers to the grid

        void ITableStepsOwner.CellWaits(TableEditorRow row, string header) => _editor.SetPending(row, header, true);

        void ITableStepsOwner.CellEnded(TableEditorRow row, string header) => _editor.EndPending(row, header);

        void ITableStepsOwner.CellRefused(TableEditorRow row, string header, CellValue held, string words) => _editor.ShowConflict(row, header, held, words);

        /// <summary>A read-only workbook makes the table read-only, before the cells are answered.</summary>
        void ITableStepsOwner.StepRefused(EditTicket ticket)
        {
            if (ticket.Refusal != EditRefusal.ReadOnly) return;
            SetReadOnly(ticket.Detail ?? ReadOnlyWords);
            RebindSoon();
        }

        /// <summary>The step is dropped: its added rows are the window's again, to be sent once more.</summary>
        void ITableStepsOwner.StepDropped(TableStep step)
        {
            foreach (TableEditorRow row in step.Inserts) Forget(row);
        }

        /// <summary>
        /// The step's rows. One that waits says so. Of those written, an added row is the table's, on the row the service says it
        /// landed on and under the key Excel holds it by, and what was typed into it while its insert waited is set from the next
        /// turn of the message loop (or the row deleted, when the user deleted it meanwhile); a deleted row leaves the grid. One
        /// that was refused shows <paramref name="words"/>, and a step written in part then says so, last.
        /// </summary>
        void ITableStepsOwner.StepAnswered(EditTicket ticket, TableStep step, string words)
        {
            if (ticket.Status == EditStatus.Waiting)
            {
                foreach (TableEditorRow row in step.Inserts) _editor.SetRowPending(row, RowPending.Added);
                foreach (TableEditorRow row in step.Deletes) _editor.SetRowPending(row, RowPending.Deleted);
                return;
            }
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
                    _editor.EndRowDeleted(row);
                    Forget(row);
                }
                else _editor.ShowRefusedDelete(row, words);
            }
            if (later.Cells.Count > 0) SendSoon(later);
            if (deletes.Count > 0)
            {
                var gone = new TableStep(deletes.Count > 1 ? "Delete rows" : "Delete row");
                gone.Deletes.AddRange(deletes);
                SendSoon(gone);
            }
            if (ticket.PartlyWritten) _editor.ShowPartlyWritten();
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
                if (!_editor.Has(row)) return;
                if (delete) _editor.ShowRefusedDelete(row, RowChangedWords);
                else if (row.Pending != RowPending.Deleted && typed != null && sent != null)
                {
                    foreach (string header in typed.Where(h => row[h] != sent.ValueOf(h)))
                        _editor.ShowConflict(row, header, _steps.HeldValue(new CellEdit(row, header, sent.ValueOf(header), row[header])), RowChangedWords);
                }
                foreach (string header in typed ?? Enumerable.Empty<string>()) _editor.EndPending(row, header);
                return;
            }
            if (at == null)
            {
                // A later batch of the same call deleted it in Excel.
                _editor.EndRowDeleted(row);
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
            if (!bound && !_editor.EndRowAdded(row, at)) return;
            // What the sheet holds in it, its own columns' formulas too, finds it in the next read when it has no key.
            if (held != null) row.ReadFrom(held, _edits.Current.Tables[_tableId].Headers);
            if (delete)
            {
                // What was typed in it goes with it: should Excel refuse the delete, the row shows what Excel holds.
                foreach (string header in typed ?? Enumerable.Empty<string>()) _editor.EndPending(row, header);
                deletes.Add(row);
                return;
            }
            if (sent == null || typed == null) return;
            foreach (string header in typed)
            {
                CellValue was = sent.ValueOf(header);
                if (row[header] == was)
                {
                    _editor.EndPending(row, header);
                    continue;
                }
                // Waiting from now, so a read bound before the Set goes keeps what the user typed.
                _editor.SetPending(row, header, true);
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
                _editor.EndRowDeleted(row);
                return;
            }
            _editor.SetRowPending(row, RowPending.None);
            string header = row.Values.Where(v => !v.Value.IsBlank).Select(v => v.Key).FirstOrDefault();
            if (header != null) _editor.ShowConflict(row, header, row[header], words);
        }

        /// <summary>Sends what a written insert left, from the next turn of the message loop (#979), as RebindSoon binds.</summary>
        private void SendSoon(TableStep step)
        {
            if (_detached || _view.IsDisposed) return;
            _later.Add(step);
            PostLater();
        }

        private void PostLater()
        {
            if (_laterPosted) return;
            _laterPosted = true;
            if (_view.IsHandleCreated) _view.BeginInvoke((MethodInvoker)SendLater);
            else _view.HandleCreated += OnHandleCreatedLater;
        }

        private void OnHandleCreatedLater(object sender, EventArgs e)
        {
            _view.HandleCreated -= OnHandleCreatedLater;
            _view.BeginInvoke((MethodInvoker)SendLater);
        }

        /// <summary>
        /// The later steps, each one batch, each row named as the grid knows it now. A cell the user changed again since
        /// was sent by that edit, so it is left out here.
        /// </summary>
        private void SendLater()
        {
            _laterPosted = false;
            if (_detached || _view.IsDisposed) return;
            try
            {
                for (int left = _later.Count; left > 0; left--)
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
            var step = new TableStep(kept.Batch.Description);
            // A row that left the table names no row of Excel's any more.
            foreach (CellEdit cell in kept.Cells.Where(c => _editor.Has(c.Row)))
            {
                if (cell.Row[cell.Header] != cell.After)
                {
                    // Not where that edit still waits: the wait is its own.
                    if (!_steps.Holds(cell.Row, cell.Header)) _editor.EndPending(cell.Row, cell.Header);
                    continue;
                }
                _steps.Set(step, cell);
            }
            foreach (TableEditorRow row in kept.Deletes.Where(_editor.Has))
            {
                step.Batch.DeleteRow(_tableId, TableSteps.RefOf(row));
                step.Deletes.Add(row);
            }
            SetAfterDelete(step);
            _steps.Send(step);
        }

        // ---------------------------------------------------------------------------------------------------------------
        // Reads to the grid

        /// <summary>
        /// The service read the table: the keys it changed are followed now, so the next edit names its row by the key
        /// Excel holds; the read is bound from the next turn of the message loop, never inside the event (#979).
        /// </summary>
        private void OnModelChanged(object sender, ModelChange change)
        {
            if (!change.Tables.Contains(_tableId, StringComparer.Ordinal)) return;
            if (change.Rekeyed.Count > 0) _editor.Rekey(change.Rekeyed);
            RebindSoon();
        }

        private void RebindSoon()
        {
            if (_rebindPosted || _detached || _view.IsDisposed) return;
            _rebindPosted = true;
            if (_view.IsHandleCreated) _view.BeginInvoke((MethodInvoker)Rebind);
            // A view not made yet is bound once its handle is: no gesture can run in it before then.
            else _view.HandleCreated += OnHandleCreated;
        }

        private void OnHandleCreated(object sender, EventArgs e)
        {
            _view.HandleCreated -= OnHandleCreated;
            _view.BeginInvoke((MethodInvoker)Rebind);
        }

        private void Rebind()
        {
            _rebindPosted = false;
            if (_detached || _view.IsDisposed) return;
            FollowReadOnly();
            TableSnapshot table;
            if (!_edits.Current.Tables.TryGetValue(_tableId, out table)) return;
            // A pasted row that is written while the rest waits: the service knows where it stands.
            Dictionary<RowInsert, RowRef> placed = _edits.Pending.SelectMany(pending => pending.InsertedAt).ToDictionary(i => i.Key, i => i.Value);
            foreach (Sent sent in _sent.Values) sent.Row.Placed = placed.TryGetValue(sent.Part, out RowRef at) ? at : null;
            // The read may hold an added row as it was sent: what was typed in it since waits, so the read leaves it (#1441).
            foreach (KeyValuePair<TableEditorRow, HashSet<string>> row in _typed)
            {
                foreach (string header in row.Value.Where(h => row.Key[h] != _sent[row.Key].ValueOf(h)))
                    _editor.SetPending(row.Key, header, true);
            }
            _view.Bind(table);
        }

        /// <summary>A read-only workbook makes the table read-only; a workbook that no longer is lifts what this set.</summary>
        private void FollowReadOnly()
        {
            if (_edits.ReadOnly)
            {
                if (_editor.ReadOnlyReason == null) SetReadOnly(ReadOnlyWords);
            }
            else if (_setReadOnly)
            {
                _setReadOnly = false;
                _editor.SetReadOnly(null);
            }
        }

        private void SetReadOnly(string reason)
        {
            if (_editor.ReadOnlyReason != null) return;
            _setReadOnly = true;
            _editor.SetReadOnly(reason);
        }

        // ---------------------------------------------------------------------------------------------------------------
        // The inside

        /// <summary>The body position after the table's last row, as the service last read it: where an added row goes.</summary>
        private int EndOfTable()
        {
            TableSnapshot table;
            return _edits.Current.Tables.TryGetValue(_tableId, out table) ? table.BodyRowCount : 0;
        }

        /// <summary>A row sent as <c>InsertRow</c> that no read has held yet: the row, with what it was sent and where.</summary>
        private sealed class Sent
        {
            public TableEditorRow Row;

            public Dictionary<string, CellValue> Values;

            public int Position;

            /// <summary>The batch's insert of it.</summary>
            public RowInsert Part;

            /// <summary>What was sent in a column, blank for none.</summary>
            public CellValue ValueOf(string header) => Values.TryGetValue(header, out CellValue value) ? value : CellValue.Empty;
        }
    }
}
