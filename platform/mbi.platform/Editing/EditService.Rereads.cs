using System;
using System.Collections.Generic;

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
            throw new NotImplementedException();
        }

        /// <summary>
        /// Marks every table: <c>AfterRemoteChange</c> (<see cref="ChangeOrigin.Remote"/>, it carries no range), a sheet
        /// deleted or copied, and window activation's fingerprint check (<see cref="ChangeOrigin.Manual"/>).
        /// </summary>
        public void MarkChanged(ChangeOrigin origin)
        {
            throw new NotImplementedException();
        }

        /// <summary>
        /// Reads each marked table once and raises <see cref="ModelChanged"/> only for those whose read differs from the
        /// snapshot: its name, header row, headers, body row count, or any row's key, sheet row or value. A
        /// formatting-only change raises nothing, and so does the window's own write, which the snapshot already holds
        /// (the own-write guard, design 3.6.6). A table Excel will not read now stays marked.
        /// </summary>
        public void ReadChanged()
        {
            throw new NotImplementedException();
        }
    }
}
