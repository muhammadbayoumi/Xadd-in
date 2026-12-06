using System;
using System.Collections.Generic;

namespace mbi.stationx.ui
{
    /// <summary>
    /// What the Alignment page reads and writes through: StationX's settings table (T1) and elements table (T2), as
    /// plain grids (STATIONX-DESIGN.md 4.3). An element's row is found by its No. and its place in the read, never by
    /// its place alone, and a write proves the row is still the one the page read (3.6.3, 3.6.4). Held in memory for
    /// now (<see cref="InMemoryAlignmentTables"/>); the Alignment project model (piece SX-3) replaces it with the
    /// workbook's tables.
    /// </summary>
    public interface IAlignmentTables
    {
        /// <summary>The settings table as it is now: Setting, Value, Unit.</summary>
        TableGrid ReadSettings();

        /// <summary>The elements table as it is now.</summary>
        TableGrid ReadElements();

        /// <summary>
        /// Writes a setting's value, adding the setting's row, with its unit, when the table has none. A setting the
        /// table holds twice is not guessed at: nothing is written.
        /// </summary>
        TableWriteResult WriteSetting(string setting, object value);

        /// <summary>Writes one cell of an element's row.</summary>
        TableWriteResult WriteElement(ElementRow row, string header, object value);

        /// <summary>
        /// Adds an element's row at the end, numbered one more than the whole part of the highest No., or 1 when no
        /// row has a number in No.; its other cells are blank.
        /// </summary>
        ElementRow AddElement();

        /// <summary>Deletes elements' rows: all of them, or none when one is not where the page read it.</summary>
        TableWriteResult DeleteElements(IReadOnlyList<ElementRow> rows);

        /// <summary>Raised once after every change, whoever made it; the page reads the tables again.</summary>
        event EventHandler Changed;
    }

    /// <summary>An element's row as the page read it: its place in that read, and its No. then.</summary>
    public readonly struct ElementRow
    {
        /// <summary>Points at a row of a read.</summary>
        /// <param name="index">The row's 0-based place in the read.</param>
        /// <param name="no">Its No. cell as read: a double, text, or null when blank.</param>
        public ElementRow(int index, object no)
        {
            Index = index;
            No = no;
        }

        /// <summary>The row's 0-based place in the read.</summary>
        public int Index { get; }

        /// <summary>Its No. cell as read: a double, text, or null when blank.</summary>
        public object No { get; }
    }

    /// <summary>What became of a write.</summary>
    public enum TableWriteResult
    {
        /// <summary>Written; <see cref="IAlignmentTables.Changed"/> was raised.</summary>
        Written = 0,

        /// <summary>The row is not where the page read it, or holds another No.: nothing was written.</summary>
        RowChanged = 1,

        /// <summary>The setting is in two or more rows, and which to write is not guessed: nothing was written.</summary>
        SettingRepeated = 2,
    }
}
