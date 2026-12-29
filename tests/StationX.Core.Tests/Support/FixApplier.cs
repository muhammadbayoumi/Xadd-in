using System;
using System.Collections.Generic;
using System.Linq;
using mbi.stationx.core;

namespace StationX.Core.Tests.Support
{
    /// <summary>
    /// Does to <see cref="InputTable"/>s what the shell will do to the workbook when the user takes a fix: it applies
    /// the fix to the tables and gives the tables after it, in the same order, so that a second read says whether the
    /// fix cleared its issue. No table given is changed: one the fix writes is copied, and the rest are given back as
    /// they are.
    /// </summary>
    internal static class FixApplier
    {
        /// <summary>
        /// The tables after the fix. "The table" of a fix is the one whose name is the wanted name, without case.
        /// SetCells, Renumber and ConvertToValues write each change in order: the cell takes the value and holds no
        /// formula, and its column is the first header that equals the change's once both are trimmed, without case,
        /// as <see cref="TableLocator"/> finds it. RenameTable gives the table named "from" the name "to". RenameHeader
        /// gives the first header equal to "from" exactly the name "to". RestoreTable puts back, at the end, the
        /// layout's table with its headers and no rows. AddColumn adds a blank column at the right. Every other cell,
        /// value and formula stays.
        /// </summary>
        /// <param name="tables">The project's tables as it was read, StationX's and the user's, in any order.</param>
        /// <param name="fix">A fix an issue of the read offered.</param>
        /// <exception cref="ArgumentException">The fix is GoToCell, UpgradeLayout or FinishCreating.</exception>
        /// <exception cref="InvalidOperationException">
        /// A table, a column or a row the fix names is not there.
        /// </exception>
        internal static IReadOnlyList<InputTable> Apply(IReadOnlyList<InputTable> tables, FixSuggestion fix)
        {
            if (tables == null) throw new ArgumentNullException(nameof(tables));
            if (fix == null) throw new ArgumentNullException(nameof(fix));
            switch (fix.Kind)
            {
                case SuggestionKind.SetCells:
                case SuggestionKind.Renumber:
                case SuggestionKind.ConvertToValues:
                {
                    // Each table written is copied once, whatever number of its cells the fix changes.
                    var sheets = new Dictionary<int, Sheet>();
                    foreach (CellChange change in fix.Changes)
                    {
                        int at = Place(tables, change.Cell.Table);
                        Sheet sheet;
                        if (!sheets.TryGetValue(at, out sheet))
                            sheets.Add(at, sheet = new Sheet(tables[at]));
                        sheet.Write(change.Cell.Row, sheet.Column(change.Cell.Column), change.Value);
                    }
                    IReadOnlyList<InputTable> after = tables;
                    foreach (KeyValuePair<int, Sheet> written in sheets)
                        after = With(after, written.Key, written.Value.Build(tables[written.Key].Name));
                    return after;
                }
                case SuggestionKind.RenameTable:
                {
                    int at = Place(tables, fix.Data["from"]);
                    Sheet sheet = new Sheet(tables[at]);
                    return With(tables, at, sheet.Build(fix.Data["to"]));
                }
                case SuggestionKind.RenameHeader:
                {
                    int at = Place(tables, fix.Data["table"]);
                    Sheet sheet = new Sheet(tables[at]);
                    // Exactly, as the table holds it: a header that differs by a space is another.
                    int column = Array.FindIndex(
                        sheet.Headers,
                        header => string.Equals(header, fix.Data["from"], StringComparison.Ordinal));
                    if (column < 0)
                        throw new InvalidOperationException("The table '" + tables[at].Name
                                                            + "' has no header '" + fix.Data["from"] + "'.");
                    sheet.Headers[column] = fix.Data["to"];
                    return With(tables, at, sheet.Build(tables[at].Name));
                }
                case SuggestionKind.RestoreTable:
                {
                    string name = fix.Data["table"];
                    LayoutTable layout = StationXLayout.Tables(StationXLayout.CurrentVersion).FirstOrDefault(
                        table => string.Equals(table.Name, name, StringComparison.OrdinalIgnoreCase));
                    if (layout == null)
                        throw new InvalidOperationException("The layout has no table named '" + name + "'.");
                    string[] headers = layout.Columns.Select(column => column.Header).ToArray();
                    var restored = new InputTable(name, headers, new object[0, headers.Length], null);
                    var after = new List<InputTable>(tables) { restored };
                    return after;
                }
                case SuggestionKind.AddColumn:
                {
                    int at = Place(tables, fix.Data["table"]);
                    Sheet sheet = new Sheet(tables[at]);
                    sheet.AddColumn(fix.Data["column"]);
                    return With(tables, at, sheet.Build(tables[at].Name));
                }
                default:
                    throw new ArgumentException(fix.Kind + " has nothing the tests can apply.", nameof(fix));
            }
        }

        /// <summary>The tables with the one at this place replaced by another, in the same order.</summary>
        private static IReadOnlyList<InputTable> With(IReadOnlyList<InputTable> tables, int at, InputTable table)
        {
            var after = new List<InputTable>(tables);
            after[at] = table;
            return after;
        }

        /// <summary>The place of the table whose name is this, without case; it throws when there is none.</summary>
        private static int Place(IReadOnlyList<InputTable> tables, string name)
        {
            for (int at = 0; at < tables.Count; at++)
            {
                if (string.Equals(tables[at].Name, name, StringComparison.OrdinalIgnoreCase))
                    return at;
            }
            throw new InvalidOperationException("There is no table named '" + name + "'.");
        }

        /// <summary>
        /// A copy of one table that a fix is written into: its headers, its cells and which of them hold a formula.
        /// A table told of no formula has none here either, and a cell written holds none whatever the table was told.
        /// </summary>
        private sealed class Sheet
        {
            internal Sheet(InputTable table)
            {
                Table = table;
                Headers = table.Headers.ToArray();
                int rows = table.RowCount;
                Body = new object[rows, Headers.Length];
                for (int row = 0; row < rows; row++)
                {
                    for (int column = 0; column < Headers.Length; column++)
                        Body[row, column] = table.Cell(row, column);
                }
                // The formulas are copied only when the table holds one.
                if (!table.HasFormulas) return;
                Formulas = new bool[rows, Headers.Length];
                for (int row = 0; row < rows; row++)
                {
                    for (int column = 0; column < Headers.Length; column++)
                        Formulas[row, column] = table.IsFormula(row, column);
                }
            }

            /// <summary>The table as it was given, for its name in a message.</summary>
            internal InputTable Table { get; }

            /// <summary>The headers, which a fix may change.</summary>
            internal string[] Headers { get; private set; }

            /// <summary>The cells, [row, column].</summary>
            internal object[,] Body { get; private set; }

            /// <summary>Which cells hold a formula, [row, column]; null when the table holds none.</summary>
            internal bool[,] Formulas { get; private set; }

            /// <summary>The first header that equals the wanted one once both are trimmed, without case.</summary>
            /// <exception cref="InvalidOperationException">No header of the table does.</exception>
            internal int Column(string header)
            {
                for (int column = 0; column < Headers.Length; column++)
                {
                    if (string.Equals(Headers[column].Trim(), header.Trim(), StringComparison.OrdinalIgnoreCase))
                        return column;
                }
                throw new InvalidOperationException("The table '" + Table.Name + "' has no column '" + header + "'.");
            }

            /// <summary>Writes the value to the cell, which then holds no formula.</summary>
            /// <exception cref="InvalidOperationException">The table has no such row.</exception>
            internal void Write(int row, int column, object value)
            {
                if (row < 0 || row >= Body.GetLength(0))
                    throw new InvalidOperationException("The table '" + Table.Name + "' has no row " + row + ".");
                Body[row, column] = value;
                if (Formulas != null) Formulas[row, column] = false;
            }

            /// <summary>Adds a column at the right with this header; its cells are blank and hold no formula.</summary>
            internal void AddColumn(string header)
            {
                int rows = Body.GetLength(0);
                int before = Headers.Length;
                var headers = new string[before + 1];
                var body = new object[rows, before + 1];
                bool[,] formulas = Formulas == null ? null : new bool[rows, before + 1];
                Array.Copy(Headers, headers, before);
                headers[before] = header;
                for (int row = 0; row < rows; row++)
                {
                    for (int column = 0; column < before; column++)
                    {
                        body[row, column] = Body[row, column];
                        if (formulas != null) formulas[row, column] = Formulas[row, column];
                    }
                }
                Headers = headers;
                Body = body;
                Formulas = formulas;
            }

            /// <summary>The table as the fix leaves it, named as given.</summary>
            internal InputTable Build(string name)
            {
                return new InputTable(name, Headers, Body, Formulas);
            }
        }
    }
}
