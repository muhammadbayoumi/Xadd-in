namespace mbi.platform.window
{
    /// <summary>What came of <see cref="TableView.GoTo"/>: where the cursor went, or why it did not move (#1438).</summary>
    public enum TableGoTo
    {
        /// <summary>
        /// The cursor is on the cell, or on the row's first shown cell where the grid shows no such column; for an entity with no
        /// row to find (a table, a column, a row with a blank key cell), the table is in view, the cursor on its column where it
        /// can be.
        /// </summary>
        Shown,

        /// <summary>The entity names another table, or names no table at all.</summary>
        NotThisTable,

        /// <summary>The table is still being read: it shows no row yet.</summary>
        Reading,

        /// <summary>An edit in the table could not end, as its value is refused: the cursor stays in it.</summary>
        EditOpen,

        /// <summary>The table holds no row with the entity's key: it was deleted, or its key changed, since the finding.</summary>
        Gone,

        /// <summary>The row is in the table but its view does not show it (<see cref="TableView.ShowOnly"/>).</summary>
        Hidden,
    }
}
