using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;

namespace mbi.platform.projects
{
    /// <summary>
    /// The names the window gave rows since a remembered version of the tables, so that a change another program made to that version
    /// finds its row under the name it has here now (#1956, section 4.1).
    /// <para>
    /// Only the window's own write of a key counts, never a rename that a read guessed. Where the record is not certain it is
    /// forgotten: a join then keeps both rows and says so, and a wrong name would move one row's change to another. So a row that
    /// goes takes its record with it, and gets it back only as the same row comes back, cell for cell, as an Undo brings it. A row
    /// replaced in one step by another of its name is the same row: a name is what a row is known by, here as in the join.
    /// </para>
    /// </summary>
    internal sealed class WindowNames
    {
        private readonly Dictionary<string, Names> _tables;

        /// <summary>Begins at a version: every row has the name it has there.</summary>
        internal WindowNames(WorkbookSnapshot version)
        {
            _tables = version.Tables.ToDictionary(t => t.Key, t => new Names(t.Value), StringComparer.Ordinal);
        }

        /// <summary>Begins at a version that is known already: with what its rows are called in the tables as they are.</summary>
        /// <param name="now">The tables.</param>
        /// <param name="names">For each table, the rows of the version that are in it: the version's name, and today's (<see cref="SaveJoin.NamesSince"/>).</param>
        /// <param name="older">The record of the version until now, or null. It knows the rows that went, which an Undo can bring back.</param>
        /// <param name="isThere">Whether the version has a row of a name: the table, and the name. Null where it has all that the older record knows.</param>
        internal WindowNames(WorkbookSnapshot now, IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> names, WindowNames older = null, Func<string, string, bool> isThere = null)
        {
            _tables = now.Tables.ToDictionary(t => t.Key, t => new Names(t.Value, names[t.Key]), StringComparer.Ordinal);
            if (older == null) return;
            foreach (KeyValuePair<string, Names> table in _tables)
            {
                Names was;
                if (older._tables.TryGetValue(table.Key, out was)) table.Value.Remember(was, name => isThere == null || isThere(table.Key, name));
            }
        }

        /// <summary>The rows of a table that the window renamed and that are still there: the version's name, and today's.</summary>
        internal IReadOnlyDictionary<string, string> Of(string tableId) =>
            All(tableId).Where(n => !TableReading.KeyComparer.Equals(n.Key, n.Value)).ToDictionary(n => n.Key, n => n.Value, TableReading.KeyComparer);

        /// <summary>Every row of a table that the version had and that is still there: its name there, and today's, also where the two are one.</summary>
        internal IReadOnlyDictionary<string, string> All(string tableId)
        {
            Names names;
            return !_tables.TryGetValue(tableId, out names) ? new Dictionary<string, string>() : names.Then.ToDictionary(n => n.Value, n => n.Key, TableReading.KeyComparer);
        }

        /// <summary>Takes in a change of the tables.</summary>
        internal void Follow(ModelChange change, WorkbookSnapshot now)
        {
            // The renames of one write happen together, so that two rows can take each other's names.
            foreach (IGrouping<int, KeyChange> together in change.Rekeyed.Where(r => r.IsWritten).GroupBy(r => r.Comparison))
            {
                var moved = new List<(Names Table, string Name, string Then)>();
                foreach (KeyChange rename in together)
                {
                    Names table;
                    if (!_tables.TryGetValue(rename.TableId, out table)) continue;

                    // Null for a row the version does not have. It takes its new name all the same.
                    string then;
                    table.Then.TryGetValue(rename.OldKey, out then);
                    table.Then.Remove(rename.OldKey);
                    moved.Add((table, rename.NewKey, then));
                }
                foreach ((Names table, string name, string then) in moved)
                {
                    // A row that had this name, and took no other, went in the same step or shares it now.
                    table.Lose(name);
                    table.Given.Add(name);
                    if (then != null) table.Then.Add(name, then);
                }
            }
            foreach (string tableId in change.Tables)
            {
                Names table;
                if (!_tables.TryGetValue(tableId, out table)) continue;
                TableSnapshot rows;
                now.Tables.TryGetValue(tableId, out rows);
                table.Meet(rows);
            }
        }

        private sealed class Names
        {
            // The rows that went, each under the name it had last; of one name, the last to go is last.
            private readonly Dictionary<string, List<Gone>> _gone = new Dictionary<string, List<Gone>>(TableReading.KeyComparer);
            private Dictionary<string, RowSnapshot> _rows;
            private IReadOnlyList<string> _headers;

            internal Names(TableSnapshot table)
            {
                _rows = Rows(table);
                _headers = table.Headers;
                foreach (string name in _rows.Keys) Then.Add(name, name);
            }

            internal Names(TableSnapshot table, IReadOnlyDictionary<string, string> names)
            {
                _rows = Rows(table);
                _headers = table.Headers;
                foreach (KeyValuePair<string, string> name in names.Where(n => _rows.ContainsKey(n.Value))) Then.Add(name.Value, name.Key);
            }

            /// <summary>Today's name of each row the version had, and its name there.</summary>
            internal Dictionary<string, string> Then { get; } = new Dictionary<string, string>(TableReading.KeyComparer);

            /// <summary>The names given in the change that is taken in.</summary>
            internal HashSet<string> Given { get; } = new HashSet<string>(TableReading.KeyComparer);

            // The rows that went by an older record, but those that are in the tables again or that the version has no more.
            internal void Remember(Names older, Func<string, bool> isThere)
            {
                var known = new HashSet<string>(Then.Values, TableReading.KeyComparer);
                foreach (KeyValuePair<string, List<Gone>> gone in older._gone)
                {
                    List<Gone> still = gone.Value.Where(g => !known.Contains(g.Then) && isThere(g.Then)).ToList();
                    if (still.Count > 0) _gone.Add(gone.Key, still);
                }
            }

            internal void Lose(string name)
            {
                string then;
                RowSnapshot row;
                if (!Then.TryGetValue(name, out then)) return;
                Then.Remove(name);

                // The table of before the change shows the row of this name only where the change did not give the name.
                if (Given.Contains(name) || !_rows.TryGetValue(name, out row)) return;
                List<Gone> same;
                if (!_gone.TryGetValue(name, out same)) _gone.Add(name, same = new List<Gone>());
                same.Add(new Gone(then, row, _headers));
            }

            /// <summary>The table as it stands after a change: rows went, and rows came. Null where it is gone itself.</summary>
            internal void Meet(TableSnapshot table)
            {
                Dictionary<string, RowSnapshot> here = Rows(table);
                IReadOnlyList<string> headers = table == null ? new string[0] : table.Headers;
                foreach (string name in Then.Keys.Where(n => !here.ContainsKey(n)).ToList()) Lose(name);
                Given.Clear();
                foreach (KeyValuePair<string, RowSnapshot> row in here.Where(r => !Then.ContainsKey(r.Key)))
                {
                    List<Gone> same;
                    int at = _gone.TryGetValue(row.Key, out same) ? same.FindLastIndex(g => g.Is(row.Value, headers)) : -1;
                    if (at < 0) continue;
                    Then.Add(row.Key, same[at].Then);
                    same.RemoveAt(at);
                }
                _rows = here;
                _headers = headers;
            }

            // The rows that have a name of their own. A blank or a repeated one names no row.
            private static Dictionary<string, RowSnapshot> Rows(TableSnapshot table) =>
                (table == null ? new RowSnapshot[0] : table.Rows).Where(r => r.Key.Length > 0).GroupBy(r => r.Key, TableReading.KeyComparer)
                    .Where(g => g.Count() == 1).ToDictionary(g => g.Key, g => g.Single(), TableReading.KeyComparer);
        }

        // A row of the version that is not there now, as it was last.
        private sealed class Gone
        {
            private readonly RowSnapshot _row;
            private readonly IReadOnlyList<string> _headers;

            internal Gone(string then, RowSnapshot row, IReadOnlyList<string> headers)
            {
                Then = then;
                _row = row;
                _headers = headers;
            }

            internal string Then { get; }

            // A column that came since, with the first value of another row (#2643), stands behind the others, and holds nothing in this one.
            internal bool Is(RowSnapshot row, IReadOnlyList<string> headers) =>
                headers.Take(_headers.Count).SequenceEqual(_headers, StringComparer.Ordinal) &&
                Enumerable.Range(0, headers.Count).All(c => c < _headers.Count ? row.At(c).Equals(_row.At(c)) : row.At(c).IsBlank);
        }
    }
}
