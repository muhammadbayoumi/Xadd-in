using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using mbi.platform.editing;
using mbi.rebarx.core;

namespace mbi.rebarx.ui.results
{
    /// <summary>
    /// The findings on one cell: the platform's, with the core's folded under them (#334, the owner's one finding per
    /// cell, #335 issuecomment-7671650049). The cell is a table's column on one row, a whole row (no header), a whole
    /// table (sheet row 0), or none at all for the project's findings, which cite no cell.
    /// </summary>
    public sealed class CellFindings
    {
        internal CellFindings(string tableId, string excelName, int sheetRow, string key, string header,
                              IList<TableProblem> problems, IList<Issue> issues)
        {
            TableId = tableId;
            ExcelName = excelName;
            SheetRow = sheetRow;
            Key = key;
            Header = header;
            Problems = new ReadOnlyCollection<TableProblem>(problems);
            Issues = new ReadOnlyCollection<Issue>(issues);
        }

        /// <summary>The table's id, such as "PileTypes"; <c>null</c> for the project's findings.</summary>
        public string TableId { get; }

        /// <summary>The Excel table's name as the read found it; <c>null</c> for the project's findings.</summary>
        public string ExcelName { get; }

        /// <summary>The row on the sheet, counted from 1; 0 for a whole table, or for the project's findings.</summary>
        public int SheetRow { get; }

        /// <summary>The row's key, "" for a row without one; <c>null</c> when the cell is in no row.</summary>
        public string Key { get; }

        /// <summary>The column's header; <c>null</c> when the cell is a whole row or table.</summary>
        public string Header { get; }

        /// <summary>The platform's findings on the cell, in the order its read gave them.</summary>
        public IReadOnlyList<TableProblem> Problems { get; }

        /// <summary>The core's issues whose first cell this is, in the order the core gave them.</summary>
        public IReadOnlyList<Issue> Issues { get; }
    }

    /// <summary>
    /// Groups a press's findings by cell, for the summary of the BBS sheet and the window (plan #310, part R3; #334). Both
    /// voices stay, since the core's finding is the one that blocks and the platform's names the cell in its own words;
    /// how they read together is the messages plan's (#296).
    /// </summary>
    public static class BbsFindings
    {
        /// <summary>
        /// One group for each cell that holds a finding:
        /// - a platform finding is on the cell its table, sheet row, key and header name, a repeated key on its key's column
        ///   when the table has one;
        /// - a core issue is on the first of its cells that names a table (<see cref="PileInput.Find"/>), so an issue that
        ///   cites several cells, such as a repeated pile mark, is listed once; an issue that names no table is in the
        ///   project's group.
        /// The groups follow the tables' order (<see cref="RebarXTables.All"/>), then the sheet row, then the column, a whole
        /// row before its cells and a column the schema does not hold after them. The project's group is last.
        /// </summary>
        public static IReadOnlyList<CellFindings> Group(PileInput input, IEnumerable<Issue> issues)
        {
            if (input == null) throw new ArgumentNullException(nameof(input));
            if (issues == null) throw new ArgumentNullException(nameof(issues));

            var groups = new Dictionary<Place, Builder>();
            var order = new List<Place>();
            Func<Place, Builder> at = place =>
            {
                Builder found;
                if (!groups.TryGetValue(place, out found))
                {
                    found = new Builder();
                    groups.Add(place, found);
                    order.Add(place);
                }
                return found;
            };

            foreach (TableSnapshot table in input.Tables.Values)
            {
                foreach (TableProblem problem in table.Problems)
                    at(new Place(table.TableId, table.ExcelName, problem.SheetRow, problem.Key, HeaderOf(table.TableId, problem))).Problems.Add(problem);
            }

            foreach (Issue issue in issues)
            {
                InputCell cell = issue.Cells.Select(input.Find).FirstOrDefault(c => c != null);
                Place place = cell == null ? Place.Project
                                           : new Place(cell.TableId, cell.ExcelName, cell.SheetRow, cell.Key, cell.Header);
                at(place).Issues.Add(issue);
            }

            return order.OrderBy(p => p.TableId == null ? 1 : 0)
                        .ThenBy(p => TableIndex(p.TableId))
                        .ThenBy(p => p.SheetRow)
                        .ThenBy(p => ColumnIndex(p.TableId, p.Header))
                        .ThenBy(p => p.Header, StringComparer.Ordinal)
                        .ThenBy(p => p.Key, StringComparer.Ordinal)
                        .Select(p => new CellFindings(p.TableId, p.ExcelName, p.SheetRow, p.Key, p.Header,
                                                      groups[p].Problems, groups[p].Issues))
                        .ToList();
        }

        /// <summary>
        /// The column a platform finding is on. The platform finds a repeated key on the whole row, and the core cites the
        /// key's column (V-03, P-01), so in a table of one key column the finding is on that column (#334). A key of
        /// several columns names no one cell, and stays on the row.
        /// </summary>
        private static string HeaderOf(string tableId, TableProblem problem)
        {
            if (problem.Kind != TableProblemKind.DuplicateKey || problem.Header != null) return problem.Header;
            TableSchema schema = RebarXTables.Find(tableId);
            return schema != null && schema.KeyHeaders.Count == 1 ? schema.KeyHeaders[0] : null;
        }

        /// <summary>A table's place in <see cref="RebarXTables.All"/>; one RebarX does not hold goes after them.</summary>
        private static int TableIndex(string tableId)
        {
            for (int i = 0; i < RebarXTables.All.Count; i++)
            {
                if (RebarXTables.All[i].TableId == tableId) return i;
            }
            return int.MaxValue;
        }

        /// <summary>A column's place in its schema: -1 for a whole row or table, and after the schema's for one it does not hold.</summary>
        private static int ColumnIndex(string tableId, string header)
        {
            if (header == null) return -1;
            TableSchema schema = tableId == null ? null : RebarXTables.Find(tableId);
            if (schema == null) return int.MaxValue;
            for (int i = 0; i < schema.Columns.Count; i++)
            {
                if (string.Equals(schema.Columns[i].Header, header, StringComparison.OrdinalIgnoreCase)) return i;
            }
            return int.MaxValue;
        }

        private sealed class Builder
        {
            internal readonly List<TableProblem> Problems = new List<TableProblem>();
            internal readonly List<Issue> Issues = new List<Issue>();
        }

        /// <summary>Where a finding is. The Excel name rides along: one table id has one name in a read.</summary>
        private struct Place : IEquatable<Place>
        {
            internal static readonly Place Project = new Place(null, null, 0, null, null);

            internal Place(string tableId, string excelName, int sheetRow, string key, string header)
            {
                TableId = tableId;
                ExcelName = excelName;
                SheetRow = sheetRow;
                Key = key;
                Header = header;
            }

            internal string TableId { get; }
            internal string ExcelName { get; }
            internal int SheetRow { get; }
            internal string Key { get; }
            internal string Header { get; }

            public bool Equals(Place other)
            {
                return TableId == other.TableId && SheetRow == other.SheetRow && Key == other.Key
                       && string.Equals(Header, other.Header, StringComparison.OrdinalIgnoreCase);
            }

            public override bool Equals(object obj) => obj is Place other && Equals(other);

            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = TableId == null ? 0 : StringComparer.Ordinal.GetHashCode(TableId);
                    hash = hash * 31 + SheetRow;
                    hash = hash * 31 + (Key == null ? 0 : StringComparer.Ordinal.GetHashCode(Key));
                    return hash * 31 + (Header == null ? 0 : StringComparer.OrdinalIgnoreCase.GetHashCode(Header));
                }
            }
        }
    }
}
