using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using mbi.rebarx.core;

namespace mbi.rebarx.ui
{
    internal static class PileTypeRenames
    {
        // References.Type describes a document. Only these four tables refer to PileTypes.Type.
        private static readonly string[] References =
            { PileTables.Longitudinal, PileTables.Spiral, PileTables.Rings, PileTables.Piles };

        internal static bool AddTo(EditBatch batch, Func<string, TableSnapshot> read)
        {
            string header = RebarXTables.HeaderOf(PileTables.Types, PileTables.Type);
            var changes = batch.Sets.Where(s => s.TableId == PileTables.Types && s.Header == header && s.Row.Key.Length > 0).ToList();
            if (changes.Count == 0) return true;

            // A repeated name has no unique owner. The user can still correct the duplicate.
            var types = read(PileTables.Types);
            if (types == null) return false;
            var byKey = types.Rows.ToLookup(r => r.Key, TableReading.KeyComparer);
            var owners = PileMarks.CountByType(types.Rows.Select(r => PileInput.MarkOf(r[header])));
            var moves = new Dictionary<string, CellValue>(PileMarks.Comparer);
            foreach (var set in changes)
            {
                var source = byKey[set.Row.Key].FirstOrDefault();
                if (source == null) return false;
                string from = PileInput.MarkOf(source[header]);
                string to = PileInput.MarkOf(set.Value);
                if (from.Length != 0 && owners[from] == 1 && to.Length != 0 && from != to)
                    moves[from] = set.Value;
            }
            if (moves.Count == 0) return true;

            // An orphan cage under an unused name can have entirely different zone numbers.
            // A name another type still owns is for the usual duplicate-key check.
            var unused = new HashSet<string>(moves.Values.Select(PileInput.MarkOf).Where(t => !owners.ContainsKey(t)), PileMarks.Comparer);
            // Look up each original mark exactly once, even when two names trade places.
            foreach (string id in References)
            {
                var table = read(id);
                if (table == null) return false;
                string type = RebarXTables.HeaderOf(id, PileTables.Type);
                int column = table.Headers.ToList().FindIndex(h => string.Equals(h.Trim(), type, StringComparison.OrdinalIgnoreCase));
                if (column < 0) return false;
                foreach (var row in table.Rows)
                {
                    string mark = PileInput.MarkOf(row[type]);
                    if (id != PileTables.Piles && unused.Contains(mark)) return false;
                    if (!moves.TryGetValue(mark, out CellValue value)) continue;
                    if (table.HoldsFormula(row.SheetRow, column)) return false;
                    batch.Set(id, new RowRef(row.Key, row.SheetRow), type, value);
                }
            }
            return true;
        }
    }
}
