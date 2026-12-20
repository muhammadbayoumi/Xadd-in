using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.window;
using mbi.rebarx.core;

namespace mbi.rebarx.ui
{
    /// <summary>
    /// The values RebarX's read views show in italics, which no cell holds (R4 step 1b, #986; the concept, #508
    /// -7748761179): each zone's From and To on Cage's three zone tables, and on Pile types a blank Cover's and a blank Pile
    /// count's value. Each is worked out by the code the reading uses (<see cref="PileInput"/>), so the window shows what the
    /// core is given (the twin rule). The window and the gallery's samples both set their tables up here.
    /// </summary>
    internal static class PileDerivations
    {
        /// <summary>
        /// The From and To columns of a zone table, after its Length, worked out from the rows as the window holds them
        /// (<see cref="PileInput.SpansOf"/>). A From or To that is not a number, after a Length that is not one, shows nothing.
        /// </summary>
        /// <exception cref="ArgumentException"><paramref name="table"/> is not one of the three zone tables.</exception>
        internal static IReadOnlyList<DerivedColumn> FromTo(string table)
        {
            if (table != PileTables.Longitudinal && table != PileTables.Spiral && table != PileTables.Rings)
                throw new ArgumentException("Only a zone table has a From and a To.", nameof(table));
            string length = RebarXTables.HeaderOf(table, RebarXTables.Length);
            // The headers are the core's names of the two values: RebarXTables names no header for them, as no table holds them.
            return new[]
            {
                new DerivedColumn(PileTables.From, length, rows => Each(table, rows, s => s.From),
                                  tip: new ColumnTip(PileTables.From, TableEditorWords.Pending), description: TableEditorWords.Pending),
                new DerivedColumn(PileTables.To, length, rows => Each(table, rows, s => s.To),
                                  tip: new ColumnTip(PileTables.To, TableEditorWords.Pending), description: TableEditorWords.Pending),
            };
        }

        /// <summary>
        /// Pile types' italic values: a blank Cover shows <paramref name="settingsCover"/>, the Cover the Settings table
        /// holds, as the core takes it; a blank Pile count shows the type's rows in <paramref name="piles"/>, as the core counts
        /// them. A cover that is not a number, and a type with no piles, show nothing: the core refuses them.
        /// </summary>
        /// <param name="settingsCover">Settings' Cover cell, or an empty value when the workbook holds no Settings row.</param>
        /// <param name="piles">The rows of Piles, each by its cells under the core's names.</param>
        internal static IReadOnlyList<BlankFallback> TypeFallbacks(CellValue settingsCover, IReadOnlyList<Func<string, CellValue>> piles)
        {
            if (piles == null) throw new ArgumentNullException(nameof(piles));
            double cover = PileInput.NumberOf(settingsCover);
            CellValue shown = double.IsNaN(cover) ? CellValue.Empty : CellValue.FromNumber(cover);
            string type = RebarXTables.HeaderOf(PileTables.Types, PileTables.Type);
            return new[]
            {
                new BlankFallback(RebarXTables.HeaderOf(PileTables.Types, PileTables.Cover), row => shown, TableEditorWords.Pending),
                new BlankFallback(RebarXTables.HeaderOf(PileTables.Types, PileTables.PileCount), row =>
                {
                    string mark = PileMarks.Normalize(PileInput.MarkOf(row[type]));
                    int count = mark.Length == 0 ? 0 : PileInput.PilesOfType(mark, piles);
                    return count == 0 ? CellValue.Empty : CellValue.FromNumber(count);
                }, TableEditorWords.Pending),
            };
        }

        /// <summary>The cells of a read's rows under the core's names, as <see cref="TypeFallbacks"/> takes them.</summary>
        internal static IReadOnlyList<Func<string, CellValue>> Cells(string table, IEnumerable<RowSnapshot> rows)
            => rows.Select(row => (Func<string, CellValue>)(column => row[RebarXTables.HeaderOf(table, column)])).ToList();

        private static IReadOnlyList<CellValue> Each(string table, IReadOnlyList<TableEditorRow> rows, Func<ZoneSpans, double[]> pick)
        {
            var cells = rows.Select(row => (Func<string, CellValue>)(column => row[RebarXTables.HeaderOf(table, column)])).ToList();
            double[] values = pick(PileInput.SpansOf(table, cells));
            return values.Select(v => double.IsNaN(v) ? CellValue.Empty : CellValue.FromNumber(v)).ToList();
        }
    }
}
