using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace mbi.platform.editing
{
    /// <summary>
    /// A whole row, as a deleted one comes back (#2010): its values by header, and beside them the cells no header leads to: those
    /// under a blank header, or under one an earlier column already has. A store given such a row to insert puts both back.
    /// </summary>
    public sealed class RowCells : IReadOnlyDictionary<string, CellValue>
    {
        private readonly IReadOnlyDictionary<string, CellValue> _values;

        /// <summary>Joins a row's values with its nameless cells.</summary>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <param name="values">The values by header.</param>
        /// <param name="nameless">The cells no header leads to.</param>
        /// <param name="formulas">The formulas of a row that moves, by header and relative to the row (R1C1), or null for a row that does not. A cell with one takes no value.</param>
        /// <param name="leavesFilled">Whether a cell that the program fills with a formula as it adds the row keeps that.</param>
        public RowCells(IReadOnlyDictionary<string, CellValue> values, IReadOnlyList<NamelessCell> nameless, IReadOnlyDictionary<string, string> formulas = null, bool leavesFilled = false)
        {
            Formulas = formulas;
            LeavesFilled = leavesFilled;
            _values = values ?? throw new ArgumentNullException(nameof(values));
            Nameless = nameless ?? throw new ArgumentNullException(nameof(nameless));
        }

        /// <summary>Whether a cell that the program fills with a formula as it adds the row keeps that.</summary>
        public bool LeavesFilled { get; }

        /// <summary>
        /// The formulas of a row that moves, by header and relative to the row (R1C1); null for a row that does not. Such a row is to stand as it stood: its
        /// blank cells are given as blank ones, since the program can fill them.
        /// </summary>
        public IReadOnlyDictionary<string, string> Formulas { get; }

        /// <summary>The cells no header leads to, left to right.</summary>
        public IReadOnlyList<NamelessCell> Nameless { get; }

        /// <summary>
        /// Where the nameless cells of a row given to a store go now, each in the same one of its header's columns as it was, so it
        /// follows its column when others move. A cell whose column is gone is left out, as a value under a header the table lacks
        /// is. None for a row that carries none.
        /// </summary>
        public static IEnumerable<(int Column, CellValue Value)> NamelessOf(IReadOnlyDictionary<string, CellValue> row, IReadOnlyList<string> headers)
            => ((row as RowCells)?.Nameless ?? new NamelessCell[0]).Select(c => (Column: ColumnOf(c, headers), c.Value)).Where(c => c.Column >= 0);

        private static int ColumnOf(NamelessCell cell, IReadOnlyList<string> headers)
        {
            int before = 0;
            for (int column = 0; column < headers.Count; column++)
                if (TableHeaders.Comparer.Equals(TableHeaders.Normalize(headers[column]), cell.Header) && before++ == cell.Nth) return column;
            return -1;
        }

        /// <inheritdoc/>
        public CellValue this[string header] => _values[header];

        /// <inheritdoc/>
        public IEnumerable<string> Keys => _values.Keys;

        /// <inheritdoc/>
        public IEnumerable<CellValue> Values => _values.Values;

        /// <inheritdoc/>
        public int Count => _values.Count;

        /// <inheritdoc/>
        public bool ContainsKey(string header) => _values.ContainsKey(header);

        /// <inheritdoc/>
        public bool TryGetValue(string header, out CellValue value) => _values.TryGetValue(header, out value);

        /// <inheritdoc/>
        public IEnumerator<KeyValuePair<string, CellValue>> GetEnumerator() => _values.GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    /// <summary>
    /// A cell no header leads to: the header over it, which of that header's columns it is in, and its value. The first column of a
    /// header that says something is the one the header leads to, so it is never one of these.
    /// </summary>
    public sealed class NamelessCell
    {
        /// <summary>Names a cell by its header and which of the header's columns it is in, counted from 0.</summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="nth"/> is negative, or names the column the header leads to.</exception>
        public NamelessCell(string header, int nth, CellValue value)
        {
            Header = TableHeaders.Normalize(header) ?? string.Empty;
            if (nth < (Header.Length == 0 ? 0 : 1)) throw new ArgumentOutOfRangeException(nameof(nth));
            Nth = nth;
            Value = value;
        }

        /// <summary>The header over it, trimmed; empty for a blank one.</summary>
        public string Header { get; }

        /// <summary>Which of the header's columns it is in, left to right, counted from 0.</summary>
        public int Nth { get; }

        /// <summary>The value.</summary>
        public CellValue Value { get; }
    }
}
