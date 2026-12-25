using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.editing;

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
    public sealed class TableEdits : IDisposable
    {
        /// <summary>The service's own words for a read-only workbook (<see cref="EditService.Submit"/>).</summary>
        private const string ReadOnlyWords = "The workbook is read-only, so the window only shows it.";

        private readonly TableView _view;
        private readonly TableEditor _editor;
        private readonly EditService _edits;
        private readonly string _tableId;
        // What a page gives a row the window adds (Attach): its values and its place; null for none.
        private readonly Func<NewRowRead, NewRowFill> _fill;
        // What a page sets on the rows left as rows are deleted (Attach); null for nothing.
        private readonly Func<RowsDeleted, IReadOnlyList<RowSet>> _afterDelete;
        // A page's own words for a refusal (Attach); null for the service's.
        private readonly Func<EditTicket, TableSnapshot, string> _refusalWords;

        // The batches Excel has not taken yet, with what each changed in the grid.
        private readonly Dictionary<EditBatch, Gesture> _waiting = new Dictionary<EditBatch, Gesture>();
        // The batch being submitted, with its gesture: the service may end older batches' tickets before it answers this one.
        private KeyValuePair<EditBatch, Gesture> _sending;
        // The rows the window added whose InsertRow is sent and not yet ended, with the values it sent.
        private readonly Dictionary<TableEditorRow, Dictionary<string, CellValue>> _sent = new Dictionary<TableEditorRow, Dictionary<string, CellValue>>();
        // The rows sent as InsertRow and not yet written, in the order sent: what a page's fill is given beside the read.
        private readonly List<Sent> _placed = new List<Sent>();
        // The added rows the user deleted while their InsertRow waited: each is deleted once Excel holds it.
        private readonly HashSet<TableEditorRow> _deleteOnEnd = new HashSet<TableEditorRow>();
        // What a written insert leaves to send, sent from the next turn of the message loop, never inside the service's event.
        private readonly List<Gesture> _later = new List<Gesture>();
        private bool _laterPosted;
        private bool _rebindPosted;
        private bool _setReadOnly;
        private bool _detached;

        private TableEdits(TableView view, EditService edits, string tableId, Func<NewRowRead, NewRowFill> fill,
                           Func<RowsDeleted, IReadOnlyList<RowSet>> afterDelete, Func<EditTicket, TableSnapshot, string> refusalWords)
        {
            _afterDelete = afterDelete;
            _refusalWords = refusalWords;
            _view = view;
            _editor = view.Editor;
            _edits = edits;
            _tableId = tableId;
            _fill = fill;
            _editor.CellEdited += OnCellEdited;
            _editor.EditsCommitted += OnEditsCommitted;
            _editor.DeleteRequested += OnDeleteRequested;
            _edits.ModelChanged += OnModelChanged;
            _edits.PendingEnded += OnPendingEnded;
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
            _edits.PendingEnded -= OnPendingEnded;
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
            var batch = new EditBatch("Edit " + e.Header);
            var gesture = new Gesture();
            Add(batch, gesture, e);
            Send(batch, gesture);
        }

        private void OnEditsCommitted(object sender, EditsCommittedEventArgs e)
        {
            var batch = new EditBatch(e.Inserted.Count == 0 && e.Edits.All(x => x.After.IsBlank) ? "Clear" : "Paste");
            var gesture = new Gesture();
            foreach (CellEditedEventArgs edit in e.Edits) Add(batch, gesture, edit);
            foreach (TableEditorRow row in e.Inserted) Insert(batch, gesture, row);
            Send(batch, gesture);
        }

        private void OnDeleteRequested(object sender, RowDeleteEventArgs e)
        {
            var batch = new EditBatch(e.Rows.Count == 1 ? "Delete row" : "Delete rows");
            var gesture = new Gesture();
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
                batch.DeleteRow(_tableId, RefOf(row));
                gesture.Deletes.Add(row);
            }
            SetAfterDelete(batch, gesture);
            Send(batch, gesture);
        }

        /// <summary>
        /// Adds what the page sets on the rows left once this batch's rows are gone. The cells are no part of the gesture: the read
        /// after the write shows them, and a refusal shows on the deleted row. While another batch of the table waits for Excel
        /// the delete goes alone: the service checks a batch's keys against the sheet without the waiting ones, so a number that
        /// batch frees would refuse the delete.
        /// </summary>
        private void SetAfterDelete(EditBatch batch, Gesture gesture)
        {
            TableSnapshot table;
            if (_afterDelete == null || gesture.Deletes.Count == 0 || !_edits.Current.Tables.TryGetValue(_tableId, out table)) return;
            if (_edits.Pending.Any(waiting => waiting.Batch.Sets.Any(s => s.TableId == _tableId) || waiting.Batch.Inserts.Any(i => i.TableId == _tableId)
                                              || waiting.Batch.Deletes.Any(d => d.TableId == _tableId))) return;
            var deleted = new HashSet<int>(gesture.Deletes.Select(row => RefOf(row).SheetRow));
            IReadOnlyList<RowSet> sets = _afterDelete(new RowsDeleted(table, table.Rows.Where(r => deleted.Contains(r.SheetRow)).ToList(),
                                                                      table.Rows.Where(r => !deleted.Contains(r.SheetRow)).ToList()));
            if (sets == null) return;
            batch.DeletesFirst = true;
            foreach (RowSet set in sets)
            {
                if (set.Row[set.Header] != set.Value) batch.Set(_tableId, new RowRef(set.Row.Key, set.Row.SheetRow), set.Header, set.Value);
            }
        }

        /// <summary>One cell's edit into the batch: a <c>Set</c> on a row Excel holds, else the added row's <c>InsertRow</c>.</summary>
        private void Add(EditBatch batch, Gesture gesture, CellEditedEventArgs edit)
        {
            TableEditorRow row = edit.Row;
            if (row.IsNew)
            {
                if (!gesture.Inserts.Contains(row)) Insert(batch, gesture, row);
                return;
            }
            Set(batch, gesture, new CellEdit(row, edit.Header, edit.Before, edit.After));
        }

        /// <summary>A cell's <c>Set</c> on its row as the grid knows it now, kept with the batch's set of it to read its outcome by (#1310).</summary>
        private void Set(EditBatch batch, Gesture gesture, CellEdit cell)
        {
            cell.Part = batch.SetCell(_tableId, RefOf(cell.Row), cell.Header, cell.After);
            gesture.Cells.Add(cell);
        }

        /// <summary>
        /// A row the window added: its first values go as <c>InsertRow</c> at the end; a row with no value yet sends nothing,
        /// and one whose insert waits sends nothing more until it ends, when what changed meanwhile is set (<see cref="Ended"/>).
        /// Where the page gives a fill (<see cref="Attach"/>), the row takes its values and goes where it says: the fill is
        /// asked with the read and the rows sent before that the read does not hold yet (<see cref="ReadForFill"/>).
        /// </summary>
        private void Insert(EditBatch batch, Gesture gesture, TableEditorRow row)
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
                    // The row takes the filled values too, so it holds what was sent and Ended sets nothing more on it.
                    _editor.FillRow(row, filled.Values);
                    foreach (KeyValuePair<string, CellValue> value in filled.Values) values[TableHeaders.Normalize(value.Key)] = value.Value;
                    // A place the table has no row for, below 0 or past its end, is its end.
                    position = filled.Position >= 0 && filled.Position <= EndOfTable() ? filled.Position : EndOfTable();
                }
            }
            batch.InsertRow(_tableId, position, values);
            gesture.Inserts.Add(row);
            _sent[row] = values;
            _placed.Add(new Sent { Row = row, Values = values, Position = position });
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

        /// <summary>A row whose insert will not be written, or is gone from Excel: no longer sent, nor placed.</summary>
        private void Forget(TableEditorRow row)
        {
            _sent.Remove(row);
            _placed.RemoveAll(sent => sent.Row == row);
        }

        private void Send(EditBatch batch, Gesture gesture)
        {
            if (batch.IsEmpty) return;
            EditTicket ticket;
            _sending = new KeyValuePair<EditBatch, Gesture>(batch, gesture);
            try
            {
                ticket = _edits.Submit(batch);
            }
            catch
            {
                // The store failed and the batch is dropped: its added rows are the window's again, to be sent once more, and a
                // cell it took over from an older gesture waits no more, unless a gesture the service holds sets it (#1310).
                foreach (TableEditorRow row in gesture.Inserts) Forget(row);
                ILookup<TableEditorRow, string> takenOver = TakenOver();
                foreach (CellEdit cell in gesture.Cells)
                {
                    if (!takenOver[cell.Row].Contains(cell.Header, TableHeaders.Comparer)) _editor.EndPending(cell.Row, cell.Header);
                }
                throw;
            }
            finally
            {
                _sending = default(KeyValuePair<EditBatch, Gesture>);
            }
            Answer(ticket, gesture);
        }

        // ---------------------------------------------------------------------------------------------------------------
        // Answers to the grid

        private void Answer(EditTicket ticket, Gesture gesture)
        {
            switch (ticket.Status)
            {
                case EditStatus.Written:
                    Ended(ticket, gesture);
                    break;
                case EditStatus.Waiting:
                    _waiting[ticket.Batch] = gesture;
                    foreach (CellEdit cell in gesture.Cells) _editor.SetPending(cell.Row, cell.Header, true);
                    foreach (TableEditorRow row in gesture.Inserts) _editor.SetRowPending(row, RowPending.Added);
                    foreach (TableEditorRow row in gesture.Deletes) _editor.SetRowPending(row, RowPending.Deleted);
                    break;
                default:
                    Refused(ticket, gesture);
                    break;
            }
        }

        private void OnPendingEnded(object sender, EditTicket ticket)
        {
            Gesture gesture;
            if (!_waiting.TryGetValue(ticket.Batch, out gesture)) return;
            _waiting.Remove(ticket.Batch);
            if (ticket.Status == EditStatus.Written) Ended(ticket, gesture);
            else Refused(ticket, gesture);
        }

        /// <summary>
        /// Excel wrote the gesture: its waits end; each added row is the table's, on the row the service says it landed on and
        /// under the key Excel holds it by, and what was typed into it while its insert waited is set from the next turn of the
        /// message loop (or the row deleted, when the user deleted it meanwhile); each deleted row leaves the grid. A cell a
        /// newer gesture set again while this one waited still waits for that gesture, while the service holds it (#1310).
        /// </summary>
        private void Ended(EditTicket ticket, Gesture gesture) => AnswerParts(ticket, gesture, null);

        /// <summary>
        /// Shows the ticket on the gesture part by part (<see cref="EditTicket.OutcomeOf(CellSet)"/>, #1310): what Excel wrote
        /// ends as <see cref="Ended"/> says; what it refused shows <paramref name="words"/>, a refusal's (<see cref="Refused"/>);
        /// a cell a newer gesture set again while this one waited is left to that gesture's answer, while the service holds
        /// that gesture (<see cref="TakenOver"/>), and else waits no more.
        /// </summary>
        private void AnswerParts(EditTicket ticket, Gesture gesture, string words)
        {
            ILookup<TableEditorRow, string> takenOver = null;
            foreach (CellEdit cell in gesture.Cells)
            {
                PartOutcome outcome = ticket.OutcomeOf(cell.Part);
                if (outcome == PartOutcome.Written) _editor.EndPending(cell.Row, cell.Header);
                else if (outcome != PartOutcome.Replaced) _editor.ShowConflict(cell.Row, cell.Header, ExcelValue(cell), words);
                else
                {
                    takenOver = takenOver ?? TakenOver();
                    if (!takenOver[cell.Row].Contains(cell.Header, TableHeaders.Comparer)) _editor.EndPending(cell.Row, cell.Header);
                }
            }
            var later = new Gesture { Description = "Edit" };
            var deletes = new Gesture { Description = "Delete row" };
            // The gesture's inserts and deletes are the batch's, one for one and in order (Insert, OnDeleteRequested, SendLater).
            for (int i = 0; i < gesture.Inserts.Count; i++)
            {
                TableEditorRow row = gesture.Inserts[i];
                if (ticket.OutcomeOf(ticket.Batch.Inserts[i]) == PartOutcome.Written) EndAdded(row, i < ticket.Inserted.Count ? ticket.Inserted[i] : null, later, deletes);
                else RefuseAdded(row, words);
            }
            for (int i = 0; i < gesture.Deletes.Count; i++)
            {
                TableEditorRow row = gesture.Deletes[i];
                if (ticket.OutcomeOf(ticket.Batch.Deletes[i]) == PartOutcome.Written)
                {
                    // A written insert the user deleted meanwhile is gone from Excel, so it is no longer placed.
                    _editor.EndRowDeleted(row);
                    Forget(row);
                }
                else _editor.ShowRefusedDelete(row, words);
            }
            if (later.Cells.Count > 0) SendSoon(later);
            if (deletes.Deletes.Count > 0)
            {
                if (deletes.Deletes.Count > 1) deletes.Description = "Delete rows";
                SendSoon(deletes);
            }
        }

        /// <summary>
        /// The cells, by row, that a gesture the service still holds sets: a waiting one, or the one being submitted, answered
        /// after the tickets the service ends meanwhile. A gesture the service dropped holds none: the store threw on it, or a
        /// newer gesture took all its cells (#1443). So a cell taken over from an older gesture waits only while one holds it.
        /// </summary>
        private ILookup<TableEditorRow, string> TakenOver()
        {
            var held = new HashSet<EditBatch>(_edits.Pending.Select(pending => pending.Batch));
            return _waiting.Append(_sending).Where(sent => sent.Key != null && held.Contains(sent.Key))
                           .SelectMany(sent => sent.Value.Cells).ToLookup(cell => cell.Row, cell => cell.Header);
        }

        /// <summary>
        /// A row the window added that Excel inserted: the table's, on <paramref name="at"/>, where the service says it landed
        /// (<c>null</c> when a later batch of the same call deleted it); what was typed into it while its insert waited goes to
        /// <paramref name="later"/>, or the row to <paramref name="deletes"/> when the user deleted it meanwhile. A row a read
        /// bound while the rest of its batch waited is the table's already (#1310).
        /// </summary>
        private void EndAdded(TableEditorRow row, RowRef at, Gesture later, Gesture deletes)
        {
            Dictionary<string, CellValue> sent;
            _sent.TryGetValue(row, out sent);
            _sent.Remove(row);
            bool delete = _deleteOnEnd.Remove(row);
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
            // table's where Excel held it (TableEditor's MatchRead): it is not ended again, and what was typed into it since
            // went to Excel as its own edit.
            bool bound = !row.IsNew;
            // Excel holds the row under the key the values it was sent make, not one typed since; a row the user
            // deleted meanwhile stays struck through until its delete is written.
            if (!bound && !_editor.EndRowAdded(row, at)) return;
            if (delete)
            {
                deletes.Deletes.Add(row);
                return;
            }
            if (sent == null || bound) return;
            foreach (KeyValuePair<string, CellValue> value in row.Values)
            {
                CellValue was;
                if (!sent.TryGetValue(value.Key, out was)) was = CellValue.Empty;
                if (value.Value == was) continue;
                // Waiting from now, so a read bound before the Set goes keeps what the user typed.
                _editor.SetPending(row, value.Key, true);
                later.Cells.Add(new CellEdit(row, value.Key, was, value.Value));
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
        private void SendSoon(Gesture gesture)
        {
            if (_detached || _view.IsDisposed) return;
            _later.Add(gesture);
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
        /// The later gestures, each one batch, each row named as the grid knows it now. A cell the user changed again since
        /// was sent by that edit, so it is left out here.
        /// </summary>
        private void SendLater()
        {
            _laterPosted = false;
            if (_detached || _view.IsDisposed) return;
            List<Gesture> gestures = _later.ToList();
            _later.Clear();
            foreach (Gesture gesture in gestures)
            {
                var batch = new EditBatch(gesture.Description);
                var sent = new Gesture();
                foreach (CellEdit cell in gesture.Cells)
                {
                    if (cell.Row[cell.Header] != cell.After)
                    {
                        _editor.EndPending(cell.Row, cell.Header);
                        continue;
                    }
                    Set(batch, sent, cell);
                }
                foreach (TableEditorRow row in gesture.Deletes)
                {
                    batch.DeleteRow(_tableId, RefOf(row));
                    sent.Deletes.Add(row);
                }
                SetAfterDelete(batch, sent);
                Send(batch, sent);
            }
        }

        /// <summary>
        /// Excel refused the gesture. What it had written before the refusal ends as <see cref="Ended"/> ends it, so only what it
        /// refused shows refused (#1310): such a cell shows Excel's value again with the service's words; a delete shows its
        /// words on the row; an added row is the window's again, its values kept, its words on its cells. A batch written in
        /// part then says so, last. A read-only workbook makes the table read-only.
        /// </summary>
        private void Refused(EditTicket ticket, Gesture gesture)
        {
            string words = WordsOf(ticket);
            if (ticket.Refusal == EditRefusal.ReadOnly)
            {
                SetReadOnly(ticket.Detail ?? ReadOnlyWords);
                RebindSoon();
            }
            AnswerParts(ticket, gesture, words);
            if (ticket.PartlyWritten) _editor.ShowPartlyWritten();
        }

        /// <summary>The words for a refusal: the page's, else the service's detail, else its first problem's.</summary>
        private string WordsOf(EditTicket ticket)
        {
            TableSnapshot table;
            string own = _refusalWords != null && _edits.Current.Tables.TryGetValue(_tableId, out table) ? _refusalWords(ticket, table) : null;
            if (!string.IsNullOrWhiteSpace(own)) return own;
            if (!string.IsNullOrWhiteSpace(ticket.Detail)) return ticket.Detail;
            TableProblem problem = ticket.Problems.FirstOrDefault(p => !string.IsNullOrWhiteSpace(p.Message));
            return problem != null ? problem.Message : TableEditorWords.Pending;
        }

        /// <summary>What Excel holds in a refused cell, as the service read it after the refusal; the value before the edit when the row is gone.</summary>
        private CellValue ExcelValue(CellEdit cell)
        {
            TableSnapshot table;
            if (!_edits.Current.Tables.TryGetValue(_tableId, out table)) return cell.Before;
            RowSnapshot row = table.Rows.FirstOrDefault(r => r.SheetRow == cell.Row.SheetRow && TableReading.KeyComparer.Equals(r.Key, cell.Row.Key))
                              ?? (cell.Row.Key.Length > 0 ? table.Rows.FirstOrDefault(r => TableReading.KeyComparer.Equals(r.Key, cell.Row.Key)) : null);
            return row != null ? row[cell.Header] : cell.Before;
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
            if (_edits.Current.Tables.TryGetValue(_tableId, out table)) _view.Bind(table);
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

        private static RowRef RefOf(TableEditorRow row) => new RowRef(row.Key, row.SheetRow);

        /// <summary>A cell a gesture sets, with the value it held before.</summary>
        private sealed class CellEdit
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

        /// <summary>A row sent as <c>InsertRow</c> that no read has held yet: the row, with what it was sent and where.</summary>
        private sealed class Sent
        {
            public TableEditorRow Row;

            public Dictionary<string, CellValue> Values;

            public int Position;
        }

        /// <summary>What one gesture changed in the grid, to show Excel's answer on.</summary>
        private sealed class Gesture
        {
            /// <summary>The batch's name, for a gesture sent later.</summary>
            public string Description;

            public readonly List<CellEdit> Cells = new List<CellEdit>();
            public readonly List<TableEditorRow> Inserts = new List<TableEditorRow>();
            public readonly List<TableEditorRow> Deletes = new List<TableEditorRow>();
        }
    }

    /// <summary>
    /// What a page's fill is asked with (<see cref="TableEdits.Attach"/>): the table as the service last read it, and the rows
    /// the window sent as <c>InsertRow</c> that the read does not hold yet.
    /// </summary>
    public sealed class NewRowRead
    {
        /// <summary>Creates what one fill is asked with.</summary>
        internal NewRowRead(TableSnapshot table, IReadOnlyList<NewRowPlaced> placed)
        {
            Table = table;
            Placed = placed;
        }

        /// <summary>The table as the service last read it, or <c>null</c> when it holds none.</summary>
        public TableSnapshot Table { get; }

        /// <summary>
        /// The rows this table sent as <c>InsertRow</c> that <see cref="Table"/> does not hold yet, in the order sent: those
        /// still waiting for Excel, and those sent before this row in the same gesture, a paste's. None where the read holds
        /// them all. Each keeps the place it was sent to; a new row's place is counted in the read's rows, where a placed row
        /// at or above it goes first (<see cref="NewRowFill.Position"/>).
        /// </summary>
        public IReadOnlyList<NewRowPlaced> Placed { get; }
    }

    /// <summary>A row the window sent as <c>InsertRow</c> that the read does not hold yet (<see cref="NewRowRead.Placed"/>).</summary>
    public sealed class NewRowPlaced
    {
        /// <summary>Creates one placed row.</summary>
        internal NewRowPlaced(IReadOnlyDictionary<string, CellValue> values, int position)
        {
            Values = values;
            Position = position;
        }

        /// <summary>Every value the row was sent with, the page's filled ones included, by the schema's headers.</summary>
        public IReadOnlyDictionary<string, CellValue> Values { get; }

        /// <summary>
        /// The body position the row was sent to, as <see cref="NewRowFill.Position"/> counts it: in the rows of the read the
        /// row was sent against.
        /// </summary>
        public int Position { get; }
    }

    /// <summary>What a page is asked with as the user deletes rows (<see cref="TableEdits.Attach"/>).</summary>
    public sealed class RowsDeleted
    {
        internal RowsDeleted(TableSnapshot table, IReadOnlyList<RowSnapshot> deleted, IReadOnlyList<RowSnapshot> left)
        {
            Table = table;
            Deleted = deleted;
            Left = left;
        }

        /// <summary>The table as the service last read it, the deleted rows included.</summary>
        public TableSnapshot Table { get; }

        /// <summary>The rows this gesture deletes.</summary>
        public IReadOnlyList<RowSnapshot> Deleted { get; }

        /// <summary>The rows left, in sheet order.</summary>
        public IReadOnlyList<RowSnapshot> Left { get; }
    }

    /// <summary>One cell a page sets on a row left by a delete (<see cref="TableEdits.Attach"/>).</summary>
    public sealed class RowSet
    {
        /// <summary>Creates the set of <paramref name="header"/> on <paramref name="row"/>.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="row"/> or <paramref name="header"/> is null.</exception>
        public RowSet(RowSnapshot row, string header, CellValue value)
        {
            Row = row ?? throw new ArgumentNullException(nameof(row));
            Header = header ?? throw new ArgumentNullException(nameof(header));
            Value = value;
        }

        /// <summary>The row, one of <see cref="RowsDeleted.Left"/>.</summary>
        public RowSnapshot Row { get; }

        /// <summary>The column's header.</summary>
        public string Header { get; }

        /// <summary>The value the cell takes.</summary>
        public CellValue Value { get; }
    }

    /// <summary>
    /// What a page gives a row the window adds (<see cref="TableEdits.Attach"/>): the values of the columns it fills itself,
    /// sent with the row's insert, and the row's place in the table. The row sends nothing until the user types a value.
    /// </summary>
    public sealed class NewRowFill
    {
        /// <summary>Creates the fill of one row.</summary>
        /// <param name="values">
        /// The values by header, matched trimmed and ignoring case. Each is sent as it is given, over a value typed under the
        /// same header.
        /// </param>
        /// <param name="position">
        /// The body position the row goes to, counted from 0 in the rows of the read (<see cref="NewRowRead.Table"/>), as a
        /// batch's places are (<see cref="RowInsert.Position"/>); the read's row count appends. A row the window sent earlier,
        /// to this place or above it, that Excel did not write yet is written first and goes above this row; rows of one
        /// gesture sent to one place go in the order sent. Below 0 or past the table's end, the row goes to its end.
        /// </param>
        /// <exception cref="ArgumentNullException"><paramref name="values"/> is null.</exception>
        public NewRowFill(IReadOnlyDictionary<string, CellValue> values, int position)
        {
            Values = values ?? throw new ArgumentNullException(nameof(values));
            Position = position;
        }

        /// <summary>The values by header, as the page gives them.</summary>
        public IReadOnlyDictionary<string, CellValue> Values { get; }

        /// <summary>
        /// The body position the row goes to, counted from 0 in the rows of the read (<see cref="NewRowRead.Table"/>); below 0
        /// or past the table's end, the row goes to its end.
        /// </summary>
        public int Position { get; }
    }
}
