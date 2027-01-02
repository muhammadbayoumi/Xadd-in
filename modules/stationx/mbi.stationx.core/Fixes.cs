using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace mbi.stationx.core
{
    /// <summary>
    /// What a fix does (design 4.4.4). The first three kinds write table cells, and they alone carry changes. The next
    /// five, and AddColumn, offer an action, which the shell runs after its confirmation; GoToCell only selects a cell.
    /// </summary>
    public enum SuggestionKind
    {
        /// <summary>Writes each listed cell to its value; a null value clears it.</summary>
        SetCells = 0,

        /// <summary>Numbers the listed rows again in row order: their "No." cells.</summary>
        Renumber = 1,

        /// <summary>Replaces each listed cell's formula by the value it gives.</summary>
        ConvertToValues = 2,

        /// <summary>Renames a table to the name the layout gives it.</summary>
        RenameTable = 3,

        /// <summary>Renames a header to the layout's.</summary>
        RenameHeader = 4,

        /// <summary>Puts back a missing table: its headers and no rows.</summary>
        RestoreTable = 5,

        /// <summary>Brings an older project's tables to the current layout.</summary>
        UpgradeLayout = 6,

        /// <summary>Finishes a project whose creation was cut off.</summary>
        FinishCreating = 7,

        /// <summary>Selects a cell, where only the user knows the value.</summary>
        GoToCell = 8,

        /// <summary>Adds a missing column to a table, with the layout's header.</summary>
        AddColumn = 9,
    }

    /// <summary>
    /// One cell a fix writes, and what it writes there. The cell is one cell: never a whole table, a whole row or
    /// <see cref="SourceRef.None"/>. A null value clears the cell; any other is a string or a finite number.
    /// </summary>
    public sealed class CellChange
    {
        /// <summary>Creates the change of one cell.</summary>
        /// <param name="cell">The cell written.</param>
        /// <param name="value">What the cell holds afterwards: null to clear it, a string, or a finite number.</param>
        public CellChange(SourceRef cell, object value)
        {
            if (!cell.IsOneCell)
                throw new ArgumentException("A change needs one cell: a table, a row and a column.", nameof(cell));
            if (value != null && !(value is string)
                && (!(value is double) || double.IsNaN((double)value) || double.IsInfinity((double)value)))
            {
                throw new ArgumentException("A cell holds a string or a finite number; null clears it.", nameof(value));
            }
            Cell = cell;
            Value = value;
        }

        /// <summary>The cell written; never a whole table, a whole row or <see cref="SourceRef.None"/>.</summary>
        public SourceRef Cell { get; }

        /// <summary>The cell's new value: a string, a finite number, or null to clear the cell.</summary>
        public object Value { get; }
    }

    /// <summary>
    /// One fix an issue offers, as data (design 4.4.4): the cells to change and to what, or the action to offer. The
    /// window turns it into a button. A kind that writes cells (<see cref="SuggestionKind.SetCells"/>,
    /// <see cref="SuggestionKind.Renumber"/>, <see cref="SuggestionKind.ConvertToValues"/>) carries at least one
    /// change; any other kind carries none.
    /// </summary>
    public sealed class FixSuggestion
    {
        /// <summary>Creates a fix.</summary>
        /// <param name="kind">What the fix does.</param>
        /// <param name="changes">The cells the fix writes, in order; null means none.</param>
        /// <param name="data">
        /// Values for the fix's words, each formatted with the invariant culture; null means none.
        /// </param>
        public FixSuggestion(SuggestionKind kind, IEnumerable<CellChange> changes,
                             IEnumerable<KeyValuePair<string, string>> data)
        {
            Kind = kind;
            var copy = new List<CellChange>();
            if (changes != null)
            {
                foreach (CellChange change in changes)
                {
                    if (change == null)
                        throw new ArgumentException("Change " + copy.Count + " is null.", nameof(changes));
                    copy.Add(change);
                }
            }
            Changes = new ReadOnlyCollection<CellChange>(copy);
            bool writesCells = kind == SuggestionKind.SetCells || kind == SuggestionKind.Renumber
                               || kind == SuggestionKind.ConvertToValues;
            if (writesCells && Changes.Count == 0)
                throw new ArgumentException(kind + " writes cells, so it needs a change.", nameof(changes));
            if (!writesCells && Changes.Count > 0)
                throw new ArgumentException(kind + " writes no cell, so it takes no change.", nameof(changes));
            var pairs = new Dictionary<string, string>(StringComparer.Ordinal);
            if (data != null)
            {
                foreach (var pair in data)
                    pairs.Add(pair.Key, pair.Value);
            }
            Data = new ReadOnlyDictionary<string, string>(pairs);
        }

        /// <summary>What the fix does.</summary>
        public SuggestionKind Kind { get; }

        /// <summary>
        /// The cells the fix writes, in order: at least one for the kinds that write cells, none for the rest.
        /// </summary>
        public IReadOnlyList<CellChange> Changes { get; }

        /// <summary>Values for the fix's words, such as its label; each formatted with the invariant culture.</summary>
        public IReadOnlyDictionary<string, string> Data { get; }
    }
}
