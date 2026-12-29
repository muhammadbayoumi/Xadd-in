using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;

namespace mbi.platform.projects
{
    /// <summary>
    /// What the formulas in one table of an open workbook make of the project (#1956, section 4.1). A formula's value is worked out there. So it is no change
    /// of the user's, and it comes in where the window holds what it held before. Where the window has something else, that can be what the formula will give
    /// once everything is written. Where it is written, the formula has the last word, and the window says so.
    /// </summary>
    internal sealed class WorkedOut
    {
        private WorkedOut() { }

        /// <summary>What the workbook held, as if each formula had always given what it gives now.</summary>
        internal TableContent Known { get; private set; }

        /// <summary>What the project holds then.</summary>
        internal TableContent Here { get; private set; }

        /// <summary>What the workbook holds for the join: all of it, but values that are waited for.</summary>
        internal TableContent There { get; private set; }

        /// <summary>The rows of <see cref="Known"/> by their names: their names in <see cref="Here"/>.</summary>
        internal IReadOnlyDictionary<string, string> Names { get; private set; }

        /// <summary>The project's rows whose name is a formula's by now: their name before, and now.</summary>
        internal IReadOnlyDictionary<string, string> Renamed { get; private set; } = new Dictionary<string, string>();

        /// <summary>Whether a formula gave any row another name. One that is blank or repeated is not in <see cref="Renamed"/>.</summary>
        internal bool HasRenamed { get; private set; }

        /// <summary>What stands there and not here, by row.</summary>
        internal IReadOnlyList<JoinNote> Notes { get; private set; } = new JoinNote[0];

        /// <summary>The cells of the product's columns that have another value now. The user's own columns come with no word.</summary>
        internal int Came { get; private set; }

        /// <param name="schema">The table.</param>
        /// <param name="keysOf">The names of a table's rows, in their order.</param>
        /// <param name="formulas">Which of the workbook's cells hold a formula.</param>
        /// <param name="known">What is known that the workbook held.</param>
        /// <param name="here">What the project holds.</param>
        /// <param name="there">What the workbook holds.</param>
        /// <param name="names">The rows of <paramref name="known"/> by their names: their names here.</param>
        /// <param name="written">The rows as the last writing tells them, where it was not looked at yet; else none.</param>
        /// <param name="isWritten">Whether all that the project has was written just now.</param>
        internal static WorkedOut Of(TableSchema schema, Func<TableContent, IReadOnlyList<string>> keysOf, FormulaCells formulas, TableContent known, TableContent here, TableContent there,
                                     IReadOnlyDictionary<string, string> names, IReadOnlyList<BookWriting.Tie> written, bool isWritten)
        {
            var worked = new WorkedOut { Known = known, Here = here, There = there, Names = names };
            if (!formulas.HasAny) return worked;
            IReadOnlyList<string> knownKeys = keysOf(known), hereKeys = keysOf(here);
            List<BookWriting.Tie> ties = Ties(Once(knownKeys), Once(hereKeys), Once(keysOf(there)), names, written);
            int[] columns = Enumerable.Range(0, there.Headers.Count).Where(c => ties.Any(t => formulas.Holds(t.There, c))).ToArray();
            if (columns.Length == 0) return worked;

            // A column of formulas that is new there is no change of each row: it is put beside the others as if it had always been there.
            known = WithColumns(known, there, columns);
            here = WithColumns(here, there, columns);
            CellValue[][] knownRows = Cells(known), hereRows = Cells(here), givenRows = Cells(there);
            var stands = new Dictionary<int, List<JoinCell>>();
            foreach (int c in columns)
            {
                int inKnown = BookWriting.ColumnIn(known, there, c), inHere = BookWriting.ColumnIn(here, there, c);
                bool isOwn = schema.FindColumn(TableHeaders.Normalize(there.Headers[c])) == null;
                foreach (BookWriting.Tie tie in ties.Where(t => formulas.Holds(t.There, c)))
                {
                    CellValue value = there.Rows[tie.There][c], was = tie.Known < 0 ? CellValue.Empty : knownRows[tie.Known][inKnown];
                    if (tie.Known >= 0) knownRows[tie.Known][inKnown] = value;
                    if (tie.To < 0) continue;
                    CellValue mine = hereRows[tie.To][inHere];
                    if (ProjectJoin.Alike(mine, value)) continue;
                    if (ProjectJoin.Alike(mine, was))
                    {
                        if (!isOwn) worked.Came++;
                    }
                    else if (!isWritten || !formulas.Tells)
                    {
                        // Of a row that both sides added, the join would take this one now.
                        if (tie.Known < 0 && formulas.Tells) givenRows[tie.There][c] = mine;
                        continue;
                    }
                    else
                    {
                        List<JoinCell> cells;
                        if (!stands.TryGetValue(tie.To, out cells)) stands.Add(tie.To, cells = new List<JoinCell>());
                        cells.Add(new JoinCell(schema.TableId, hereKeys[tie.To], there.Headers[c], mine, value, true, false, tie.To, c));
                    }
                    hereRows[tie.To][inHere] = value;
                }
            }
            worked.Known = Holding(known, knownRows);
            worked.Here = Holding(here, hereRows);
            worked.There = Holding(there, givenRows);
            worked.Notes = stands.OrderBy(s => s.Key).Select(s => new JoinNote(JoinNoteKind.FormulaStands, schema.TableId, hereKeys[s.Key], s.Value)).ToList();
            worked.Name(knownKeys, hereKeys, keysOf(worked.Known), keysOf(worked.Here), ties);
            return worked;
        }

        // The rows that are one row, by a name that each side has once, where the last writing does not tell them. One that is gone here has no place in the
        // project (To), and one that both sides added none in what is known.
        private static List<BookWriting.Tie> Ties(Dictionary<string, int> known, Dictionary<string, int> here, Dictionary<string, int> there, IReadOnlyDictionary<string, string> names, IReadOnlyList<BookWriting.Tie> written)
        {
            List<BookWriting.Tie> ties = written.ToList();
            HashSet<int> tied = new HashSet<int>(ties.Select(t => t.There)), tiedKnown = new HashSet<int>(ties.Select(t => t.Known)), tiedHere = new HashSet<int>(ties.Select(t => t.To));
            var named = new HashSet<string>(names.Values, TableReading.KeyComparer);
            foreach (KeyValuePair<string, int> row in there.Where(r => !tied.Contains(r.Value)))
            {
                string now;
                int inKnown, inHere;
                bool isKnown = known.TryGetValue(row.Key, out inKnown), isHere = isKnown ? names.TryGetValue(row.Key, out now) : !named.Contains(now = row.Key);
                if (isKnown && tiedKnown.Contains(inKnown)) continue;
                if (!isHere || !here.TryGetValue(now, out inHere) || tiedHere.Contains(inHere)) inHere = -1;
                if (isKnown || inHere >= 0) ties.Add(new BookWriting.Tie { There = row.Value, Known = isKnown ? inKnown : -1, To = inHere });
            }
            return ties;
        }

        // Where a formula gives a row its name, the names go with the rows.
        private void Name(IReadOnlyList<string> knownThen, IReadOnlyList<string> hereThen, IReadOnlyList<string> known, IReadOnlyList<string> here, IEnumerable<BookWriting.Tie> ties)
        {
            if (known.SequenceEqual(knownThen, StringComparer.Ordinal) && here.SequenceEqual(hereThen, StringComparer.Ordinal)) return;
            Dictionary<string, int> knownAt = Once(knownThen), hereAt = Once(hereThen), knownNow = Once(known), hereNow = Once(here);
            var names = new Dictionary<string, string>(TableReading.KeyComparer);
            var used = new HashSet<string>(TableReading.KeyComparer);
            void Add(string there, string name)
            {
                if (!names.ContainsKey(there) && used.Add(name)) names.Add(there, name);
            }
            foreach (BookWriting.Tie tie in ties.Where(t => t.Known >= 0 && t.To >= 0 && knownNow.ContainsKey(known[t.Known]) && hereNow.ContainsKey(here[t.To]))) Add(known[tie.Known], here[tie.To]);
            foreach (KeyValuePair<string, string> name in Names)
            {
                int inKnown, inHere;
                string there = knownAt.TryGetValue(name.Key, out inKnown) ? known[inKnown] : name.Key, now = hereAt.TryGetValue(name.Value, out inHere) ? here[inHere] : name.Value;
                if (knownNow.ContainsKey(there) && now.Length > 0) Add(there, now);
            }
            Names = names;
            HasRenamed = true;
            Renamed = hereAt.Where(r => hereNow.ContainsKey(here[r.Value])).ToDictionary(r => r.Key, r => here[r.Value], TableReading.KeyComparer);
        }

        /// <summary>The names that one row alone has, and its place.</summary>
        internal static Dictionary<string, int> Once(IReadOnlyList<string> keys) => Enumerable.Range(0, keys.Count).Where(r => keys[r].Length > 0).GroupBy(r => keys[r], TableReading.KeyComparer)
            .Where(g => g.Count() == 1).ToDictionary(g => g.Key, g => g.Single(), TableReading.KeyComparer);

        private static CellValue[][] Cells(TableContent table) => table.Rows.Select(r => r.ToArray()).ToArray();

        private static TableContent Holding(TableContent table, IEnumerable<CellValue[]> rows) => new TableContent(table.TableId, table.ExcelName, table.HeaderRow, table.Headers, rows);

        // A table with those columns of another that it lacks, blank, behind its own.
        private static TableContent WithColumns(TableContent table, TableContent other, IEnumerable<int> columns)
        {
            string[] more = columns.Where(c => BookWriting.ColumnIn(table, other, c) < 0).Select(c => other.Headers[c]).ToArray();
            return more.Length == 0 ? table : new TableContent(table.TableId, table.ExcelName, table.HeaderRow, table.Headers.Concat(more).ToList(), table.Rows.Select(r => r.Concat(more.Select(_ => CellValue.Empty)).ToArray()).ToList());
        }
    }
}
