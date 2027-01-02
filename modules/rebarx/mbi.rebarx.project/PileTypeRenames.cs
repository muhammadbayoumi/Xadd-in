using System;
using System.Collections.Generic;
using System.Globalization;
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

        /// <summary>Null, or why the rename is refused and what to do about it.</summary>
        internal static string AddTo(EditBatch batch, Func<string, TableSnapshot> read)
        {
            string header = RebarXTables.HeaderOf(PileTables.Types, PileTables.Type);
            var changes = batch.Sets.Where(s => s.TableId == PileTables.Types && s.Header == header && s.Row.Key.Length > 0).ToList();
            if (changes.Count == 0) return null;

            // A repeated name has no unique owner. The user can still correct the duplicate.
            var types = read(PileTables.Types);
            if (types == null) return Unread(PileTables.Types);
            var byKey = types.Rows.ToLookup(r => r.Key, TableReading.KeyComparer);
            var owners = PileMarks.CountByType(types.Rows.Select(r => PileInput.MarkOf(r[header])));
            var moves = new Dictionary<string, CellValue>(PileMarks.Comparer);
            foreach (var set in changes)
            {
                var source = byKey[set.Row.Key].FirstOrDefault();
                // The service says that the row is gone.
                if (source == null) return null;
                string from = PileInput.MarkOf(source[header]);
                string to = PileInput.MarkOf(set.Value);
                if (from.Length != 0 && owners[from] == 1 && to.Length != 0 && from != to)
                    moves[from] = set.Value;
            }
            if (moves.Count == 0) return null;

            // An orphan cage under an unused name can have entirely different zone numbers.
            // A name another type still owns is for the usual duplicate-key check.
            var unused = new HashSet<string>(moves.Values.Select(PileInput.MarkOf).Where(t => !owners.ContainsKey(t)), PileMarks.Comparer);
            // Look up each original mark exactly once, even when two names trade places.
            foreach (string id in References)
            {
                var table = read(id);
                if (table == null) return Unread(id);
                string type = RebarXTables.HeaderOf(id, PileTables.Type);
                int column = table.Headers.ToList().FindIndex(h => string.Equals(h.Trim(), type, StringComparison.OrdinalIgnoreCase));
                if (column < 0) return Unread(id);
                foreach (var row in table.Rows)
                {
                    string mark = PileInput.MarkOf(row[type]);
                    if (id != PileTables.Piles && unused.Contains(mark))
                        return "There are still zones named " + mark + " in " + RebarXTables.Words(id) + ", from an earlier type. Type another name.";
                    if (!moves.TryGetValue(mark, out CellValue value)) continue;
                    if (table.HoldsFormula(row.SheetRow, column))
                        return RebarXTables.Words(id) + " has a formula in Type on row " + row.SheetRow.ToString(CultureInfo.InvariantCulture) +
                               ", which cannot take the new name. Type the name there in place of the formula, then rename the type.";
                    batch.Set(id, new RowRef(row.Key, row.SheetRow), type, value);
                }
            }
            return null;
        }

        private static string Unread(string id) =>
            RebarXTables.Words(id) + " could not be read, so the new name cannot be written there. Close the project and open it again, then rename the type.";
    }
}
