using System;

namespace mbi.window.core
{
    /// <summary>
    /// What is selected on a page (W-S6 part 4, #900; the contract #306 -7749705805 with SH-4's amendments -7749950693):
    /// a table by its schema id, a row by its key, and a column or none. Two selections are equal when every part is,
    /// compared ordinally: the caller puts the key in its canonical form first, since the core knows no key comparer and
    /// stays BCL-only. A row with a blank key, or with a key another row repeats, is told apart by its sheet row.
    /// </summary>
    public sealed class PageSelection : IEquatable<PageSelection>
    {
        /// <summary>Makes a selection.</summary>
        /// <param name="tableId">The table's schema id (<c>TableId</c>), not its name in Excel, which R1b may rename.</param>
        /// <param name="key">
        /// The row's key, in the platform's canonical form (for a zone, its type and number), or null or blank where the
        /// row has none: the selection then falls back to <paramref name="sheetRow"/>.
        /// </param>
        /// <param name="sheetRow">
        /// The row's sheet row, added where the key is blank or repeated, or null where the key alone points at the row.
        /// </param>
        /// <param name="column">The selected column's header, or null where the whole row is selected.</param>
        /// <exception cref="ArgumentNullException"><paramref name="tableId"/> is null.</exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="tableId"/> or <paramref name="column"/> is empty or only white space, or the key is blank and
        /// no sheet row is given.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="sheetRow"/> is not over 0.</exception>
        public PageSelection(string tableId, string key, int? sheetRow = null, string column = null)
        {
            CoreText.Require(tableId, nameof(tableId), "A selection needs a table id that is not empty.");
            if (column != null && string.IsNullOrWhiteSpace(column))
                throw new ArgumentException("A selected column has a header that is not empty.", nameof(column));
            if (sheetRow.HasValue && sheetRow.Value <= 0)
                throw new ArgumentOutOfRangeException(nameof(sheetRow), sheetRow, "A sheet row is over 0.");
            bool blank = string.IsNullOrWhiteSpace(key);
            if (blank && !sheetRow.HasValue)
                throw new ArgumentException("A row with a blank key needs its sheet row.", nameof(key));
            TableId = tableId;
            Key = blank ? null : key;
            SheetRow = sheetRow;
            Column = column;
        }

        /// <summary>The table's schema id.</summary>
        public string TableId { get; }

        /// <summary>The row's canonical key, or null where it is blank and the sheet row points at the row.</summary>
        public string Key { get; }

        /// <summary>The row's sheet row, where the key is blank or repeated; otherwise null.</summary>
        public int? SheetRow { get; }

        /// <summary>The selected column's header, or null where the whole row is selected.</summary>
        public string Column { get; }

        /// <summary>
        /// The same table, sheet row and column under the row's new key, as SH-2's <c>Rekeyed</c> list re-points a
        /// selection after a renumbering.
        /// </summary>
        /// <param name="key">The row's new key, canonical, or blank where the sheet row points at the row.</param>
        /// <exception cref="ArgumentException">The key is blank and the selection has no sheet row.</exception>
        public PageSelection Rekeyed(string key) => new PageSelection(TableId, key, SheetRow, Column);

        /// <inheritdoc />
        public bool Equals(PageSelection other) =>
            other != null
            && string.Equals(TableId, other.TableId, StringComparison.Ordinal)
            && string.Equals(Key, other.Key, StringComparison.Ordinal)
            && SheetRow == other.SheetRow
            && string.Equals(Column, other.Column, StringComparison.Ordinal);

        /// <inheritdoc />
        public override bool Equals(object obj) => Equals(obj as PageSelection);

        /// <inheritdoc />
        public override int GetHashCode()
        {
            unchecked
            {
                int hash = StringComparer.Ordinal.GetHashCode(TableId);
                hash = hash * 31 + (Key == null ? 0 : StringComparer.Ordinal.GetHashCode(Key));
                hash = hash * 31 + (SheetRow ?? 0);
                hash = hash * 31 + (Column == null ? 0 : StringComparer.Ordinal.GetHashCode(Column));
                return hash;
            }
        }

        /// <inheritdoc />
        public override string ToString() =>
            TableId + " / " + (Key ?? "row " + SheetRow) + (Key != null && SheetRow.HasValue ? " (row " + SheetRow + ")" : "")
            + (Column == null ? "" : " / " + Column);
    }

    /// <summary>Where a selection came from: the page, the side pane, or Excel (SH-4 maps Excel's own).</summary>
    public enum SelectionSource
    {
        /// <summary>The page's own table or drawing.</summary>
        Page,

        /// <summary>The side pane's tab.</summary>
        Pane,

        /// <summary>Excel's selection, mapped through the snapshot by SH-4.</summary>
        Excel,

        /// <summary>The first visible project cell when a page opens without a usable selection.</summary>
        Opened,
    }

    /// <summary>A change of a page's selection: the new selection, or null where it was cleared, and where it came from.</summary>
    public sealed class SelectionChangedEventArgs : EventArgs
    {
        /// <summary>Makes the change's data.</summary>
        public SelectionChangedEventArgs(PageSelection selection, SelectionSource source)
        {
            Selection = selection;
            Source = source;
        }

        /// <summary>The new selection, or null where it was cleared.</summary>
        public PageSelection Selection { get; }

        /// <summary>Where it came from: a listener skips its own.</summary>
        public SelectionSource Source { get; }
    }

    /// <summary>
    /// A page's one selection, shared by the page, the side pane and Excel (W-S6 part 4, #900). Each sends what its user
    /// selected; each listens to <see cref="Changed"/> and shows what the others sent. Except for the first choice of the opening cell, a repeat of
    /// <see cref="Current"/> is dropped, so a selection shown elsewhere and sent back is no change, and nothing loops. A
    /// selection sent from inside <see cref="Changed"/> (Excel's SelectionChange answering at once) is raised after the
    /// change being raised, so every listener's last change is <see cref="Current"/>. Set and read on the window's UI
    /// thread.
    /// </summary>
    public sealed class SelectionChannel
    {
        private bool _raising;
        private bool _pending;

        /// <summary>What is selected now, or null where nothing is.</summary>
        public PageSelection Current { get; private set; }

        /// <summary>Where <see cref="Current"/> came from, or null before the first change.</summary>
        public SelectionSource? Source { get; private set; }

        /// <summary>Raised after the selection changed, including the first choice of the opening cell.</summary>
        public event EventHandler<SelectionChangedEventArgs> Changed;

        /// <summary>Selects <paramref name="selection"/>, or clears the selection where it is null.</summary>
        /// <returns>True where the selection changed, including a choice of the opening cell.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="from"/> is not a source.</exception>
        public bool Select(PageSelection selection, SelectionSource from)
        {
            if (from != SelectionSource.Page && from != SelectionSource.Pane && from != SelectionSource.Excel && from != SelectionSource.Opened)
                throw new ArgumentOutOfRangeException(nameof(from), from, "Unknown selection source.");
            if (Equals(selection, Current) && (selection == null || Source != SelectionSource.Opened || from == SelectionSource.Opened))
                return false;
            Current = selection;
            Source = from;
            if (_raising)
            {
                // The change being raised still reaches the listeners after this one; this one is raised after it.
                _pending = true;
                return true;
            }
            _raising = true;
            try
            {
                PageSelection raised;
                do
                {
                    _pending = false;
                    raised = Current;
                    Changed?.Invoke(this, new SelectionChangedEventArgs(raised, Source.Value));
                }
                // Raised again even where the selection came back to the one just raised: a listener that answered in
                // between shows its own answer until it hears the newest (#985 gate round 2).
                while (_pending);
            }
            finally
            {
                _raising = false;
                _pending = false;
            }
            return true;
        }
    }
}
