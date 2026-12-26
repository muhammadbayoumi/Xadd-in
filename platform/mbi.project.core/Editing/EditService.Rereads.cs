using System;
using System.Collections.Generic;
using System.Linq;

namespace mbi.platform.editing
{
    // SH-2 t6 (#800): the change signals of design 3.6.6. Excel's handlers (SH-4) only mark tables; the read waits for the
    // host's debounce and is ReadChanged.
    public sealed partial class EditService
    {
        // The tables a signal marked, each with the origin of the first signal that marked it.
        private readonly Dictionary<string, ChangeOrigin> _marked = new Dictionary<string, ChangeOrigin>(StringComparer.Ordinal);

        /// <summary>Whether a signal marked a table that <see cref="ReadChanged"/> has not read yet.</summary>
        public bool HasMarked => _marked.Count > 0;

        /// <summary>
        /// Marks one table to be read by <see cref="ReadChanged"/>: <c>SheetChange</c> on its sheet. The first signal's origin
        /// names the change. The window's own writes are not signalled here: <see cref="Submit"/> names them.
        /// </summary>
        public void MarkChanged(ChangeOrigin origin, string tableId)
        {
            if (tableId == null) throw new ArgumentNullException(nameof(tableId));
            NotWindow(origin);
            if (!_schemaOf.ContainsKey(tableId)) throw new ArgumentException("No schema has the id '" + tableId + "'.", nameof(tableId));
            if (!_marked.ContainsKey(tableId)) _marked.Add(tableId, origin);
        }

        /// <summary>
        /// Marks every table: <c>AfterRemoteChange</c> (<see cref="ChangeOrigin.Remote"/>, it carries no range), a sheet
        /// deleted or copied, and window activation's fingerprint check (<see cref="ChangeOrigin.Manual"/>).
        /// </summary>
        public void MarkChanged(ChangeOrigin origin)
        {
            NotWindow(origin);
            foreach (TableSchema schema in _schemas)
            {
                if (!_marked.ContainsKey(schema.TableId)) _marked.Add(schema.TableId, origin);
            }
        }

        /// <summary>
        /// Reads each marked table once and raises <see cref="ModelChanged"/> only for those whose read differs from the
        /// snapshot: its name, header row, headers, body row count, or any row's key, sheet row or value. A
        /// formatting-only change raises nothing, and so does the window's own write, which the snapshot already holds
        /// (the own-write guard, design 3.6.6). A table Excel will not read now stays marked.
        /// </summary>
        public void ReadChanged()
        {
            try
            {
                ReadMarked();
            }
            finally
            {
                Flush();
            }
        }

        private void ReadMarked()
        {
            if (_marked.Count == 0) return;
            foreach (TableSchema schema in _schemas.Where(s => _marked.ContainsKey(s.TableId)).ToList())
                ReadAgain(schema, _marked[schema.TableId], quiet: true);
        }

        private static void NotWindow(ChangeOrigin origin)
        {
            if (origin == ChangeOrigin.Window)
                throw new ArgumentException("The window's own writes are named by Submit, Undo and Redo, not by a signal.", nameof(origin));
        }

        /// <summary>
        /// Whether a read holds nothing the window shows differently: the name, the header row, the headers, the body
        /// row count, the formula flag, and every row's key, sheet row and values in all columns (a user's own included).
        /// </summary>
        private static bool Same(TableSnapshot before, TableSnapshot after)
        {
            if (!string.Equals(before.ExcelName, after.ExcelName, StringComparison.Ordinal) || before.HeaderRow != after.HeaderRow ||
                before.BodyRowCount != after.BodyRowCount || before.HasFormulas != after.HasFormulas ||
                !string.Equals(before.Fingerprint, after.Fingerprint, StringComparison.Ordinal) ||
                !before.Headers.SequenceEqual(after.Headers, StringComparer.Ordinal) || before.Rows.Count != after.Rows.Count)
                return false;
            for (int i = 0; i < before.Rows.Count; i++)
            {
                RowSnapshot was = before.Rows[i], now = after.Rows[i];
                if (!string.Equals(was.Key, now.Key, StringComparison.Ordinal) || was.SheetRow != now.SheetRow) return false;
                // By place, not by header: a header leads only to its first column, and a blank one to none (#2010).
                for (int column = 0; column < before.Headers.Count; column++)
                {
                    if (!was.At(column).Equals(now.At(column))) return false;
                }
            }
            return true;
        }
    }
}
