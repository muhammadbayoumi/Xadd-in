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
        public RowCells(IReadOnlyDictionary<string, CellValue> values, IReadOnlyList<NamelessCell> nameless)
        {
            _values = values ?? throw new ArgumentNullException(nameof(values));
            Nameless = nameless ?? throw new ArgumentNullException(nameof(nameless));
        }

        /// <summary>The cells no header leads to, left to right.</summary>
        public IReadOnlyList<NamelessCell> Nameless { get; }

        /// <summary>
        /// The nameless cells of a row given to a store that still stand where they stood: under the same header, in the same column
        /// of <paramref name="headers"/>. None for a row that carries none.
        /// </summary>
        public static IEnumerable<NamelessCell> NamelessOf(IReadOnlyDictionary<string, CellValue> row, IReadOnlyList<string> headers)
            => (row as RowCells)?.Nameless.Where(c => c.Column < headers.Count &&
                                                      TableHeaders.Comparer.Equals(TableHeaders.Normalize(headers[c.Column]), TableHeaders.Normalize(c.Header)))
               ?? Enumerable.Empty<NamelessCell>();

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

    /// <summary>A cell no header leads to: its column in the table, counted from 0, the header over it as it stands, and its value.</summary>
    public sealed class NamelessCell
    {
        /// <summary>Names a cell by its column.</summary>
        public NamelessCell(int column, string header, CellValue value)
        {
            Column = column;
            Header = header;
            Value = value;
        }

        /// <summary>The column, counted from 0.</summary>
        public int Column { get; }

        /// <summary>The header over it, as it stands.</summary>
        public string Header { get; }

        /// <summary>The value.</summary>
        public CellValue Value { get; }
    }
}
