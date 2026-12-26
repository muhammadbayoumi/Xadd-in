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
    /// goes takes its record with it, and gets it back only as the same row comes back, cell for cell, as an Undo brings it.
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

        /// <summary>The rows of a table that the window renamed and that are still there: the version's name, and today's.</summary>
        internal IReadOnlyDictionary<string, string> Of(string tableId)
        {
            Names names;
            return !_tables.TryGetValue(tableId, out names) ? new Dictionary<string, string>()
                : names.Then.Where(n => !TableReading.KeyComparer.Equals(n.Key, n.Value)).ToDictionary(n => n.Value, n => n.Key, TableReading.KeyComparer);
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
                    string then;
                    if (!_tables.TryGetValue(rename.TableId, out table) || !table.Then.TryGetValue(rename.OldKey, out then)) continue;
                    table.Then.Remove(rename.OldKey);
                    moved.Add((table, rename.NewKey, then));
                }
                foreach ((Names table, string name, string then) in moved)
                {
                    // A row that had this name went in the same step.
                    table.Lose(name);
                    table.Then.Add(name, then);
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
            private readonly List<Gone> _gone = new List<Gone>();
            private TableSnapshot _rows;

            internal Names(TableSnapshot rows)
            {
                _rows = rows;
                foreach (string name in Rows(rows).Keys) Then.Add(name, name);
            }

            /// <summary>Today's name of each row the version had, and its name there.</summary>
            internal Dictionary<string, string> Then { get; } = new Dictionary<string, string>(TableReading.KeyComparer);

            internal void Lose(string name)
            {
                string then;
                if (!Then.TryGetValue(name, out then)) return;
                Then.Remove(name);
                RowSnapshot row;
                if (Rows(_rows).TryGetValue(name, out row)) _gone.Add(new Gone(name, then, row, _rows));
            }

            /// <summary>The table as it stands after a change: rows went, and rows came.</summary>
            internal void Meet(TableSnapshot rows)
            {
                Dictionary<string, RowSnapshot> here = Rows(rows);
                foreach (string name in Then.Keys.Where(n => !here.ContainsKey(n)).ToList()) Lose(name);
                foreach (KeyValuePair<string, RowSnapshot> row in here.Where(r => !Then.ContainsKey(r.Key)))
                {
                    int at = _gone.FindLastIndex(g => g.Is(row.Key, row.Value, rows));
                    if (at < 0) continue;
                    Then.Add(row.Key, _gone[at].Then);
                    _gone.RemoveAt(at);
                }
                _rows = rows;
            }

            // The rows that have a name of their own. A blank or a repeated one names no row.
            private static Dictionary<string, RowSnapshot> Rows(TableSnapshot table) =>
                (table == null ? new RowSnapshot[0] : table.Rows).Where(r => r.Key.Length > 0).GroupBy(r => r.Key, TableReading.KeyComparer)
                    .Where(g => g.Count() == 1).ToDictionary(g => g.Key, g => g.Single(), TableReading.KeyComparer);
        }

        // A row of the version that is not there now, as it was last.
        private sealed class Gone
        {
            private readonly string _name;
            private readonly RowSnapshot _row;
            private readonly IReadOnlyList<string> _headers;

            internal Gone(string name, string then, RowSnapshot row, TableSnapshot table)
            {
                _name = name;
                Then = then;
                _row = row;
                _headers = table.Headers;
            }

            internal string Then { get; }

            internal bool Is(string name, RowSnapshot row, TableSnapshot table) =>
                TableReading.KeyComparer.Equals(name, _name) && table.Headers.SequenceEqual(_headers, StringComparer.Ordinal) &&
                Enumerable.Range(0, _headers.Count).All(c => row.At(c).Equals(_row.At(c)));
        }
    }
}
