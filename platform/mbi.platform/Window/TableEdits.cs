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

        private readonly TableView _view;
        private readonly TableEditor _editor;
        private readonly EditService _edits;
        private readonly string _tableId;
        // Sends the steps, and finds the cells an answer is about.
        private readonly TableSteps _steps;

        private Action _onHandleCreatedLater;
        private bool _rebindPosted;
        private bool _setReadOnly;
        private bool _detached;

        private TableEdits(TableView view, EditService edits, string tableId, Func<NewRowRead, NewRowFill> fill,
                           Func<RowsDeleted, IReadOnlyList<RowSet>> afterDelete, Func<EditTicket, TableSnapshot, string> refusalWords,
                           Func<RowCopied, IReadOnlyList<RowBeside>> rowsBeside, RelatedEdits related)
        {
            _view = view;
            _editor = view.Editor;
            _edits = edits;
            _tableId = tableId;
            _steps = new TableSteps(edits, _editor.Schema, this, refusalWords, SendSoon, fill, afterDelete, rowsBeside, related);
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
        /// <param name="rowsBeside">Other rows inserted with a copy's first name.</param>
        /// <param name="related">Other cells written with the user's edit.</param>
        /// <param name="refusalWords">
        /// Gives the words a refused edit shows, from its ticket and the table as the service last read it, so a page can say
        /// it in its own terms (#1897). <c>null</c>, or a <c>null</c> it gives, shows the service's words.
        /// </param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="ArgumentException">The view shows another table.</exception>
        public static IDisposable Attach(TableView view, EditService edits, string tableId, Func<NewRowRead, NewRowFill> fill = null,
                                         Func<RowsDeleted, IReadOnlyList<RowSet>> afterDelete = null,
                                         Func<EditTicket, TableSnapshot, string> refusalWords = null,
                                         Func<RowCopied, IReadOnlyList<RowBeside>> rowsBeside = null, RelatedEdits related = null)
        {
            if (view == null) throw new ArgumentNullException(nameof(view));
            if (edits == null) throw new ArgumentNullException(nameof(edits));
            if (tableId == null) throw new ArgumentNullException(nameof(tableId));
            if (!string.Equals(view.Editor.Schema.TableId, tableId, StringComparison.Ordinal))
                throw new ArgumentException("The view shows '" + view.Editor.Schema.TableId + "', not '" + tableId + "'.", nameof(tableId));
            return new TableEdits(view, edits, tableId, fill, afterDelete, refusalWords, rowsBeside, related);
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
            _onHandleCreatedLater = null;
        }

        private void OnViewDisposed(object sender, EventArgs e) => Dispose();

        // ---------------------------------------------------------------------------------------------------------------
        // Gestures to batches

        private void OnCellEdited(object sender, CellEditedEventArgs e)
        {
            var step = new TableStep("Edit " + e.Header);
            _steps.Add(step, e);
            _steps.Send(step);
        }

        private void OnEditsCommitted(object sender, EditsCommittedEventArgs e)
        {
            var step = new TableStep(e.Name) { IsBlockEdit = true };
            foreach (CellEditedEventArgs edit in e.Edits) _steps.Add(step, edit);
            foreach (TableEditorRow row in e.Inserted) _steps.Insert(step, row);
            _steps.Send(step);
        }

        private void OnDeleteRequested(object sender, RowDeleteEventArgs e)
        {
            foreach (var row in e.Rows) _steps.WithdrawCopy(row);
            _steps.Delete(e.Rows);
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

        void ITableStepsOwner.StepDropped(TableStep step) { }

        void ITableStepsOwner.StepAnswered(EditTicket ticket, TableStep step, string words)
        {
            if (ticket.PartlyWritten) _editor.ShowPartlyWritten();
        }

        bool ITableStepsOwner.Has(TableEditorRow row) => _editor.Has(row);

        void ITableStepsOwner.FillRow(TableEditorRow row, IReadOnlyDictionary<string, CellValue> values) => _editor.FillRow(row, values);

        void ITableStepsOwner.RowWaits(TableEditorRow row, RowPending pending) => _editor.SetRowPending(row, pending);

        bool ITableStepsOwner.RowAdded(TableEditorRow row, RowRef at) => _editor.EndRowAdded(row, at);

        void ITableStepsOwner.RowLeft(TableEditorRow row) => _editor.EndRowDeleted(row);

        void ITableStepsOwner.DeleteRefused(TableEditorRow row, string words) => _editor.ShowRefusedDelete(row, words);

        void ITableStepsOwner.InsertRefused(TableEditorRow row, string words)
        {
            if (row.ImmediateCopy && _editor.RefuseCopy(row, words)) return;
            _editor.SetRowPending(row, RowPending.None);
            string header = row.Values.Where(v => !v.Value.IsBlank).Select(v => v.Key).FirstOrDefault();
            if (header != null) _editor.ShowConflict(row, header, row[header], words);
        }

        /// <summary>Sends what a written insert left, from the next turn of the message loop (#979), as RebindSoon binds.</summary>
        private void SendSoon(Action send)
        {
            if (_detached || _view.IsDisposed) return;
            if (_view.IsHandleCreated) _view.BeginInvoke(send);
            else
            {
                _onHandleCreatedLater = send;
                _view.HandleCreated += OnHandleCreatedLater;
            }
        }

        private void OnHandleCreatedLater(object sender, EventArgs e)
        {
            _view.HandleCreated -= OnHandleCreatedLater;
            _view.BeginInvoke(_onHandleCreatedLater);
            _onHandleCreatedLater = null;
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
            _steps.BeforeBind();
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
    }
}
