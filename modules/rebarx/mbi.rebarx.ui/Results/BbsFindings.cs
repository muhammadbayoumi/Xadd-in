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
    /// cell, #335 issuecomment-7671650049).
    /// </summary>
    public sealed class CellFindings
    {
        internal CellFindings(InputCell cell, IList<TableProblem> problems, IList<Issue> issues)
        {
            Cell = cell;
            Problems = new ReadOnlyCollection<TableProblem>(problems);
            Issues = new ReadOnlyCollection<Issue>(issues);
        }

        /// <summary>
        /// Where the findings are (<see cref="InputCell"/>), or <c>null</c> for the project's findings, which cite no cell.
        /// </summary>
        public InputCell Cell { get; }

        /// <summary>The platform's findings on the cell, in the order its read gave them.</summary>
        public IReadOnlyList<TableProblem> Problems { get; }

        /// <summary>The core's issues whose first cell this is, in the order the core gave them.</summary>
        public IReadOnlyList<Issue> Issues { get; }
    }

    /// <summary>
    /// How many findings a press has at each severity, each finding counted once at its highest severity (#587
    /// issuecomment-7767009542, the owner's answer).
    /// </summary>
    public sealed class FindingCounts
    {
        internal FindingCounts(int errors, int warnings, int info)
        {
            Errors = errors;
            Warnings = warnings;
            Info = info;
        }

        /// <summary>The findings whose highest severity is an Error.</summary>
        public int Errors { get; }

        /// <summary>The findings whose highest severity is a Warning.</summary>
        public int Warnings { get; }

        /// <summary>The findings that hold Info alone.</summary>
        public int Info { get; }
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
        ///   project's group;
        /// - a core issue on a required column the table lacks is under the platform's one finding of the missing column,
        ///   whatever row it cites: the core finds the column blank on every row (#334). A missing optional column folds
        ///   nothing, since the core's issue on it is that row's own, such as a type with no piles to count.
        /// A table the core cites that RebarX does not hold is the core's mistake, and throws, as <see cref="PileInput.Find"/> does.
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

            var places = new Places(input);
            foreach (KeyValuePair<Place, TableProblem> found in places.Problems) at(found.Key).Problems.Add(found.Value);
            foreach (Issue issue in issues)
            {
                InputCell cell = issue.Cells.Select(input.Find).FirstOrDefault(c => c != null);
                at(cell == null ? Place.Project : places.Of(cell)).Issues.Add(issue);
            }

            return order.OrderBy(p => p.TableId == null ? 1 : 0)
                        .ThenBy(p => TableIndex(p.TableId))
                        .ThenBy(p => p.SheetRow)
                        .ThenBy(p => ColumnIndex(p.TableId, p.Header))
                        .ThenBy(p => p.Header, StringComparer.Ordinal)
                        .ThenBy(p => p.Key, StringComparer.Ordinal)
                        .Select(p => new CellFindings(p.TableId == null ? null : new InputCell(p.TableId, p.ExcelName, p.SheetRow, p.Key, p.Header),
                                                      groups[p].Problems, groups[p].Issues))
                        .ToList();
        }

        /// <summary>
        /// The press's findings counted as the owner chose (#587 issuecomment-7767009542): each counted once, at its highest
        /// severity, a platform finding at its own (<see cref="PileInput.IsWarning"/>). A finding is the findings on one cell
        /// (<see cref="Group"/>), joined with the findings on every other cell that one core issue cites, and with the
        /// platform's other findings of the same key repeated in the same table: a pile mark typed on two rows is one
        /// finding, though the platform finds its key on each row and the core cites both. An issue that
        /// names no table is a finding of its own. Linear in the findings and the cells they cite.
        /// </summary>
        public static FindingCounts Count(PileInput input, IEnumerable<Issue> issues)
        {
            if (input == null) throw new ArgumentNullException(nameof(input));
            if (issues == null) throw new ArgumentNullException(nameof(issues));

            // Each place with a finding, joined by the issues that cite it, and the highest severity found on it.
            var places = new Places(input);
            var parent = new Dictionary<Place, Place>();
            var worst = new Dictionary<Place, int>();
            Func<Place, Place> root = null;
            root = p =>
            {
                Place up;
                if (!parent.TryGetValue(p, out up)) parent.Add(p, up = p);
                return up.Equals(p) ? p : parent[p] = root(up);
            };
            Action<Place, IssueSeverity> mark = (p, severity) =>
            {
                int held;
                worst[p] = worst.TryGetValue(p, out held) ? Math.Max(held, Rank(severity)) : Rank(severity);
                root(p);
            };

            Action<Place, Place> join = (x, y) =>
            {
                Place a = root(x), b = root(y);
                if (!a.Equals(b)) parent[b] = a;
            };

            // A key typed on several rows is one finding, though the platform finds it on each row: keys compare as the
            // platform compares them (TableReading.KeyComparer), within each table.
            var firstOfKey = new Dictionary<string, Dictionary<string, Place>>(StringComparer.Ordinal);
            foreach (KeyValuePair<Place, TableProblem> found in places.Problems)
            {
                mark(found.Key, PileInput.IsWarning(found.Value) ? IssueSeverity.Warning : IssueSeverity.Error);
                if (found.Value.Kind != TableProblemKind.DuplicateKey || found.Value.Key == null) continue;
                Dictionary<string, Place> ofTable;
                if (!firstOfKey.TryGetValue(found.Key.TableId, out ofTable))
                    firstOfKey.Add(found.Key.TableId, ofTable = new Dictionary<string, Place>(TableReading.KeyComparer));
                Place first;
                if (ofTable.TryGetValue(found.Value.Key, out first)) join(first, found.Key);
                else ofTable.Add(found.Value.Key, found.Key);
            }

            int projectErrors = 0, projectWarnings = 0, projectInfo = 0;
            foreach (Issue issue in issues)
            {
                List<Place> cited = issue.Cells.Select(input.Find).Where(c => c != null).Select(places.Of).ToList();
                if (cited.Count == 0)
                {
                    if (issue.Severity == IssueSeverity.Error) projectErrors++;
                    else if (issue.Severity == IssueSeverity.Warning) projectWarnings++;
                    else projectInfo++;
                    continue;
                }
                mark(cited[0], issue.Severity);
                foreach (Place other in cited.Skip(1)) join(cited[0], other);
            }

            // The highest severity of each finding, gathered at its root.
            var byRoot = new Dictionary<Place, int>();
            foreach (KeyValuePair<Place, int> held in worst)
            {
                Place r = root(held.Key);
                int seen;
                byRoot[r] = byRoot.TryGetValue(r, out seen) ? Math.Max(seen, held.Value) : held.Value;
            }
            return new FindingCounts(projectErrors + byRoot.Values.Count(r => r == ErrorRank),
                                     projectWarnings + byRoot.Values.Count(r => r == WarningRank),
                                     projectInfo + byRoot.Values.Count(r => r == InfoRank));
        }

        private const int ErrorRank = 2, WarningRank = 1, InfoRank = 0;

        private static int Rank(IssueSeverity severity) =>
            severity == IssueSeverity.Error ? ErrorRank : severity == IssueSeverity.Warning ? WarningRank : InfoRank;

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

        /// <summary>
        /// Where a read's findings are: each platform finding's place, and the place of a core issue's cell, which on a required
        /// column the table lacks is the platform's one finding of the missing column, whatever row it cites (#334).
        /// </summary>
        private sealed class Places
        {
            // Each column a table lacks, by table id and header: the place of the platform's finding.
            private readonly Dictionary<Place, Place> missing = new Dictionary<Place, Place>();

            internal Places(PileInput input)
            {
                foreach (TableSnapshot table in input.Tables.Values)
                {
                    foreach (TableProblem problem in table.Problems)
                    {
                        var place = new Place(table.TableId, table.ExcelName, problem.SheetRow, problem.Key, HeaderOf(table.TableId, problem));
                        Problems.Add(new KeyValuePair<Place, TableProblem>(place, problem));
                        if (problem.Kind == TableProblemKind.MissingHeader && problem.Header != null)
                            missing[Place.Column(table.TableId, problem.Header)] = place;
                    }
                }
            }

            /// <summary>Each platform finding with its place, in the order the tables and their reads gave them.</summary>
            internal List<KeyValuePair<Place, TableProblem>> Problems { get; } = new List<KeyValuePair<Place, TableProblem>>();

            /// <summary>The place of a cell a core issue cites.</summary>
            internal Place Of(InputCell cell)
            {
                Place lacking;
                if (cell.Header != null && missing.TryGetValue(Place.Column(cell.TableId, cell.Header), out lacking)) return lacking;
                return new Place(cell.TableId, cell.ExcelName, cell.SheetRow, cell.Key, cell.Header);
            }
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

            /// <summary>A whole column of a table, by its id and header: no row, so it matches no finding's place.</summary>
            internal static Place Column(string tableId, string header) => new Place(tableId, null, -1, null, header);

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
