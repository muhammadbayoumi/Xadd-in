using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace mbi.stationx.core
{
    /// <summary>
    /// One table as Excel gave it, before it means anything: its name, its headers and the cells under them, all as
    /// <c>Value2</c> gave them. The reader and the migrations take tables in this shape (design 4.4.4). It holds no COM
    /// object and it is a copy, so nothing that changes in the workbook afterwards reaches it.
    /// </summary>
    public sealed class InputTable
    {
        private readonly object[,] _body;

        /// <summary>
        /// Creates the input table. Throws <see cref="ArgumentException"/> when <paramref name="name"/> is null or
        /// empty, when <paramref name="headers"/> or <paramref name="body"/> is null, when the body is not counted
        /// from 0, or when the body has another number of columns than the headers.
        /// </summary>
        /// <param name="name">The Excel table's name.</param>
        /// <param name="headers">The headers, in the sheet's order; a null one is kept as "".</param>
        /// <param name="body">
        /// The cells under the header row, [row, column] with both counted from 0, and as many columns as headers. So
        /// the array is 0-based: <c>Value2</c> gives a 1-based one, and the shell converts it before it builds the
        /// table. Each is as <c>Value2</c> gave it: a <c>double</c>, a <c>string</c>, a <c>bool</c>, an <c>int</c>
        /// (an Excel error code) or null for an empty cell. The array is copied.
        /// </param>
        /// <param name="hasFormulas">Whether a cell of the body holds a formula.</param>
        public InputTable(string name, IReadOnlyList<string> headers, object[,] body, bool hasFormulas)
        {
            if (string.IsNullOrEmpty(name)) throw new ArgumentException("A table name is required.", nameof(name));
            if (headers == null) throw new ArgumentException("The headers are required.", nameof(headers));
            if (body == null) throw new ArgumentException("The body is required.", nameof(body));
            if (body.GetLowerBound(0) != 0 || body.GetLowerBound(1) != 0)
                throw new ArgumentException("The body starts at [" + body.GetLowerBound(0) + ", "
                                            + body.GetLowerBound(1) + "], not at [0, 0].", nameof(body));
            if (body.GetLength(1) != headers.Count)
                throw new ArgumentException("The body has " + body.GetLength(1) + " columns and the headers "
                                            + headers.Count + ".", nameof(body));

            var headerCopy = new string[headers.Count];
            for (int i = 0; i < headerCopy.Length; i++)
                headerCopy[i] = headers[i] ?? "";
            Name = name;
            Headers = new ReadOnlyCollection<string>(headerCopy);
            _body = (object[,])body.Clone();
            HasFormulas = hasFormulas;
        }

        /// <summary>The Excel table's name.</summary>
        public string Name { get; }

        /// <summary>The headers, in the sheet's order; a null header is kept as "".</summary>
        public IReadOnlyList<string> Headers { get; }

        /// <summary>
        /// The number of data rows, the header row not counted. A table with none has a body of
        /// <c>new object[0, headers.Count]</c>.
        /// </summary>
        public int RowCount
        {
            get { return _body.GetLength(0); }
        }

        /// <summary>Whether a cell of the body holds a formula.</summary>
        public bool HasFormulas { get; }

        /// <summary>
        /// The cell of the body at a 0-based row and column, as <c>Value2</c> gave it; null for an empty cell. A row or
        /// a column outside the body throws <see cref="ArgumentOutOfRangeException"/>.
        /// </summary>
        public object Cell(int row, int column)
        {
            if (row < 0 || row >= RowCount)
                throw new ArgumentOutOfRangeException(nameof(row), row, "The row is outside the body.");
            if (column < 0 || column >= Headers.Count)
                throw new ArgumentOutOfRangeException(nameof(column), column, "The column is outside the body.");
            return _body[row, column];
        }
    }
}
