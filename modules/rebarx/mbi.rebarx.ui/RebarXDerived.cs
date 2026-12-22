using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.window;
using mbi.rebarx.core;

namespace mbi.rebarx.ui
{
    /// <summary>
    /// The values RebarX's read views show in italics, which no table holds (#986; the concept, #508 -7748761179): each
    /// zone's From and To, and a pile type's blank Cover and Pile count. Each is worked out as the reading works it out
    /// (<see cref="PileInput"/>), by the same code, never a copy of it. The window and the gallery's samples both use these.
    /// </summary>
    internal static class RebarXDerived
    {
        /// <summary>
        /// A zone table's From and To, after its Length, as <see cref="PileInput.ZoneSpans"/> works them out from the rows
        /// the window holds now. A zone the reading cannot place (a blank or wrong Length) shows no To.
        /// </summary>
        /// <exception cref="ArgumentException"><paramref name="zones"/> is not one of the three zone tables.</exception>
        internal static IReadOnlyList<DerivedColumn> ZoneSpans(TableSchema zones)
        {
            if (zones == null) throw new ArgumentNullException(nameof(zones));
            string table = zones.TableId;
            if (table != PileTables.Longitudinal && table != PileTables.Spiral && table != PileTables.Rings)
                throw new ArgumentException("Only a zone table has a From and a To.", nameof(zones));

            Func<IReadOnlyList<TableEditorRow>, PileInput.ZoneSpan[]> spans = rows => PileInput.ZoneSpans(
                table, rows.Select(row => (Func<string, CellValue>)(column => row[RebarXTables.HeaderOf(table, column)])).ToList());
            string length = RebarXTables.HeaderOf(table, RebarXTables.Length);
            // The headers are the core's names of the two values; no table holds them, so RebarXTables names no header.
            return new[]
            {
                new DerivedColumn(PileTables.From, length, rows => spans(rows).Select(s => Number(s.From)).ToList(),
                                  description: TableEditorWords.Pending),
                new DerivedColumn(PileTables.To, length, rows => spans(rows).Select(s => Number(s.To)).ToList(),
                                  description: TableEditorWords.Pending),
            };
        }

        /// <summary>
        /// Pile types' italic values: a blank Cover shows the Cover of Settings' row, as a type takes it; a blank Bottom cover
        /// shows Settings' Bottom cover, or 75 mm where that row's is blank too, as the core takes it (#1304); a blank Pile count
        /// shows how many rows of Piles name the type, matched as the core matches marks (<see cref="PileMarks"/>).
        /// </summary>
        /// <param name="settings">Settings as read, or null where it was not read.</param>
        /// <param name="piles">Piles as read, or null where it was not read.</param>
        internal static IReadOnlyList<BlankFallback> TypeFallbacks(TableSnapshot settings, TableSnapshot piles)
        {
            CellValue cover = SettingsCover(settings);
            CellValue bottomCover = settings != null && settings.Rows.Count > 0
                ? settings.Rows[0][RebarXTables.HeaderOf(PileTables.Settings, PileTables.BottomCover)]
                : CellValue.Empty;
            // A read row's blank Bottom cover is the core's 75 mm; with no row read, nothing shows, as for Cover.
            if (settings != null && settings.Rows.Count > 0 && bottomCover.Kind == CellKind.Empty)
                bottomCover = CellValue.FromNumber(PilePreferences.DefaultBottomCover);
            else if (bottomCover.Kind != CellKind.Number) bottomCover = CellValue.Empty;
            Func<CellValue, CellValue> count = TypeCount(piles);
            string typeColumn = RebarXTables.HeaderOf(PileTables.Types, PileTables.Type);
            return new[]
            {
                new BlankFallback(RebarXTables.HeaderOf(PileTables.Types, PileTables.Cover), row => cover, TableEditorWords.Pending),
                new BlankFallback(RebarXTables.HeaderOf(PileTables.Types, PileTables.BottomCover), row => bottomCover,
                                  TableEditorWords.Pending),
                // Piles' piles hold the count only where Piles names the type; a type it does not name shows nothing.
                new BlankFallback(RebarXTables.HeaderOf(PileTables.Types, PileTables.PileCount), row => count(row[typeColumn]),
                                  TableEditorWords.Pending),
            };
        }

        /// <summary>
        /// The Cover a type with a blank Cover takes: Settings' Cover where it holds a number, else none (an empty value). The
        /// table's italics and Cage's type line both show it (#1299 part c).
        /// </summary>
        /// <param name="settings">Settings as read, or null where it was not read.</param>
        internal static CellValue SettingsCover(TableSnapshot settings)
        {
            CellValue cover = settings != null && settings.Rows.Count > 0
                ? settings.Rows[0][RebarXTables.HeaderOf(PileTables.Settings, PileTables.Cover)]
                : CellValue.Empty;
            return cover.Kind == CellKind.Number ? cover : CellValue.Empty;
        }

        /// <summary>
        /// The Pile count a type with a blank Pile count shows, from its Type cell: how many rows of Piles name the type, by the
        /// core's own count (<see cref="PileMarks.CountByType"/>) over each pile's Type as the reading gives it the core. A
        /// type Piles does not name shows none (an empty value). The table's italics and Cage's type line both show it.
        /// </summary>
        /// <param name="piles">Piles as read, or null where it was not read.</param>
        internal static Func<CellValue, CellValue> TypeCount(TableSnapshot piles)
        {
            string typeHeader = RebarXTables.HeaderOf(PileTables.Piles, PileTables.Type);
            IReadOnlyDictionary<string, int> counts = PileMarks.CountByType(
                piles == null ? Enumerable.Empty<string>() : piles.Rows.Select(pile => PileInput.MarkOf(pile[typeHeader])));
            return type =>
            {
                int count;
                string mark = PileMarks.Normalize(PileInput.MarkOf(type));
                return mark.Length > 0 && counts.TryGetValue(mark, out count) ? CellValue.FromNumber(count) : CellValue.Empty;
            };
        }

        /// <summary>
        /// Settings' italic values (#1022): a blank option shows the choice the reading takes for it, the one numbered 0
        /// (<see cref="RebarXTables.BlankChoices"/>), so the record never shows a blank where RebarX works with a choice.
        /// </summary>
        internal static IReadOnlyList<BlankFallback> SettingsFallbacks() =>
            RebarXTables.BlankChoices(PileTables.Settings)
                        .Select(choice => new BlankFallback(choice.Key, row => choice.Value, TableEditorWords.Pending))
                        .ToList();

        private static CellValue Number(double value) => double.IsNaN(value) ? CellValue.Empty : CellValue.FromNumber(value);
    }
}
