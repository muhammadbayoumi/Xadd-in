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
    /// <c>InsertRow</c> at the end, as a read leaves fully blank rows out; its later values are <c>Set</c> on the row Excel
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

        // The batches Excel has not taken yet, with what each changed in the grid.
        private readonly Dictionary<EditBatch, Gesture> _waiting = new Dictionary<EditBatch, Gesture>();
        // The rows the window added whose InsertRow is sent and not yet ended, with the values it sent.
        private readonly Dictionary<TableEditorRow, Dictionary<string, CellValue>> _sent = new Dictionary<TableEditorRow, Dictionary<string, CellValue>>();
        private bool _rebindPosted;
        private bool _setReadOnly;
        private bool _detached;

        private TableEdits(TableView view, EditService edits, string tableId)
        {
            _view = view;
            _editor = view.Editor;
            _edits = edits;
            _tableId = tableId;
            _editor.CellEdited += OnCellEdited;
            _editor.EditsCommitted += OnEditsCommitted;
            _editor.DeleteRequested += OnDeleteRequested;
            _edits.ModelChanged += OnModelChanged;
            _edits.PendingEnded += OnPendingEnded;
            FollowReadOnly();
        }

        /// <summary>
        /// Connects <paramref name="view"/>, the window's table of <paramref name="tableId"/>, to <paramref name="edits"/>.
        /// The module still binds the first read; from then on every read the service makes of the table is bound here.
        /// Dispose the result to detach: the table then sends nothing, and binds nothing more.
        /// </summary>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="ArgumentException">The view shows another table.</exception>
        public static IDisposable Attach(TableView view, EditService edits, string tableId)
        {
            if (view == null) throw new ArgumentNullException(nameof(view));
            if (edits == null) throw new ArgumentNullException(nameof(edits));
            if (tableId == null) throw new ArgumentNullException(nameof(tableId));
            if (!string.Equals(view.Editor.Schema.TableId, tableId, StringComparison.Ordinal))
                throw new ArgumentException("The view shows '" + view.Editor.Schema.TableId + "', not '" + tableId + "'.", nameof(tableId));
            return new TableEdits(view, edits, tableId);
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
        }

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
                if (row.IsNew)
                {
                    // Excel never held it: it leaves the grid, and nothing is sent.
                    _sent.Remove(row);
                    row.Pending = RowPending.Deleted;
                    _editor.EndRowPending(row, 0);
                    continue;
                }
                batch.DeleteRow(_tableId, RefOf(row));
                gesture.Deletes.Add(row);
            }
            Send(batch, gesture);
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
            batch.Set(_tableId, RefOf(row), edit.Header, edit.After);
            gesture.Cells.Add(new CellEdit(row, edit.Header, edit.Before));
        }

        /// <summary>
        /// A row the window added: its first values go as <c>InsertRow</c> at the end; a row with no value yet sends nothing,
        /// and one whose insert waits sends nothing more until it ends, when what changed meanwhile is set (<see cref="Ended"/>).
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
            batch.InsertRow(_tableId, EndOfTable(), values);
            gesture.Inserts.Add(row);
            _sent[row] = values;
        }

        private void Send(EditBatch batch, Gesture gesture)
        {
            if (batch.IsEmpty) return;
            EditTicket ticket = _edits.Submit(batch);
            Answer(ticket, gesture);
        }

        // ---------------------------------------------------------------------------------------------------------------
        // Answers to the grid

        private void Answer(EditTicket ticket, Gesture gesture)
        {
            switch (ticket.Status)
            {
                case EditStatus.Written:
                    Ended(gesture);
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
            if (ticket.Status == EditStatus.Written) Ended(gesture);
            else Refused(ticket, gesture);
        }

        /// <summary>
        /// Excel wrote the gesture: its waits end; each added row is the table's, on its sheet row at the end of the table,
        /// and what was typed into it while its insert waited is set now; each deleted row leaves the grid.
        /// </summary>
        private void Ended(Gesture gesture)
        {
            foreach (CellEdit cell in gesture.Cells) _editor.EndPending(cell.Row, cell.Header);
            TableSnapshot table;
            _edits.Current.Tables.TryGetValue(_tableId, out table);
            var later = new EditBatch("Edit");
            var laterGesture = new Gesture();
            for (int i = 0; i < gesture.Inserts.Count; i++)
            {
                TableEditorRow row = gesture.Inserts[i];
                Dictionary<string, CellValue> sent;
                _sent.TryGetValue(row, out sent);
                _sent.Remove(row);
                // Not read back yet: the next read finds the row by the key its values make.
                if (table == null) continue;
                int sheetRow = table.HeaderRow + table.BodyRowCount - gesture.Inserts.Count + 1 + i;
                row.Pending = RowPending.Added;
                if (!_editor.EndRowPending(row, sheetRow) || sent == null || row.IsNew) continue;
                foreach (KeyValuePair<string, CellValue> value in row.Values)
                {
                    CellValue was;
                    if (!sent.TryGetValue(value.Key, out was)) was = CellValue.Empty;
                    if (value.Value == was) continue;
                    later.Set(_tableId, RefOf(row), value.Key, value.Value);
                    laterGesture.Cells.Add(new CellEdit(row, value.Key, was));
                }
            }
            foreach (TableEditorRow row in gesture.Deletes)
            {
                row.Pending = RowPending.Deleted;
                _editor.EndRowPending(row, 0);
            }
            Send(later, laterGesture);
        }

        /// <summary>
        /// Excel refused the gesture: each cell shows Excel's value again with the service's words; a delete shows its words
        /// on the row; an added row is the window's again, its values kept, its words on its cells. A read-only workbook makes
        /// the table read-only.
        /// </summary>
        private void Refused(EditTicket ticket, Gesture gesture)
        {
            string words = WordsOf(ticket);
            if (ticket.Refusal == EditRefusal.ReadOnly)
            {
                SetReadOnly(ticket.Detail ?? ReadOnlyWords);
                RebindSoon();
            }
            foreach (CellEdit cell in gesture.Cells) _editor.ShowConflict(cell.Row, cell.Header, ExcelValue(cell), words);
            foreach (TableEditorRow row in gesture.Inserts)
            {
                _sent.Remove(row);
                _editor.SetRowPending(row, RowPending.None);
                string header = row.Values.Where(v => !v.Value.IsBlank).Select(v => v.Key).FirstOrDefault();
                if (header != null) _editor.ShowConflict(row, header, row[header], words);
            }
            foreach (TableEditorRow row in gesture.Deletes) _editor.ShowRefusedDelete(row, words);
            if (ticket.PartlyWritten) _editor.ShowPartlyWritten();
        }

        /// <summary>The service's words for a refusal: its detail, else its first problem's.</summary>
        private static string WordsOf(EditTicket ticket)
        {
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
            public CellEdit(TableEditorRow row, string header, CellValue before)
            {
                Row = row;
                Header = header;
                Before = before;
            }

            public TableEditorRow Row { get; }

            public string Header { get; }

            public CellValue Before { get; }
        }

        /// <summary>What one gesture changed in the grid, to show Excel's answer on.</summary>
        private sealed class Gesture
        {
            public readonly List<CellEdit> Cells = new List<CellEdit>();
            public readonly List<TableEditorRow> Inserts = new List<TableEditorRow>();
            public readonly List<TableEditorRow> Deletes = new List<TableEditorRow>();
        }
    }
}
