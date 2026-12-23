using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.window;
using mbi.rebarx.core;

namespace mbi.rebarx.ui
{
    /// <summary>
    /// The values RebarX's read views show in italics, which no table holds (#986; the concept, #508 -7748761179): each
    /// zone's From–to, and a pile type's blank Cover, Bottom cover, Pile count and CSL tube count. Each is worked out as the reading works it out
    /// (<see cref="PileInput"/>), by the same code, never a copy of it. The window and the gallery's samples both use these.
    /// </summary>
    internal static class RebarXDerived
    {
        /// <summary>
        /// The header of a zone table's span column (<see cref="ZoneSpans"/>), the window's own: no table holds the column.
        /// Its unit is its Length's, which the window shows after its words as it shows every header's (#1377 Q2 A, task 3).
        /// </summary>
        internal const string SpanHeader = "From\u2013to";

        /// <summary>
        /// A zone table's From–to, after its Length (#1377 Q1 A): each zone's span, «0–10000», from the From and To that
        /// <see cref="PileInput.ZoneSpans"/> works out from the rows the window holds now, set on the right as numbers are.
        /// A zone whose Length is blank or not a number has no To, and shows none.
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
            return new[]
            {
                // In its Length's unit, which the window's header shows after its words (#1377 Q2 A, task 3).
                new DerivedColumn(SpanHeader, length, rows => spans(rows).Select(s => Span(s.From, s.To)).ToList(),
                                  description: TableEditorWords.Pending, numeric: true, unit: zones.FindColumn(length).Unit),
            };
        }

        /// <summary>
        /// Pile types' italic values: a blank Cover shows the Cover of Settings' row, as a type takes it; a blank Bottom cover
        /// shows Settings' Bottom cover, or 75 mm where that row's is blank too, as the core takes it (#1304); a blank Pile count
        /// shows how many rows of Piles name the type, matched as the core matches marks (<see cref="PileMarks"/>); MOCK
        /// (#1132 step 3): a blank CSL tubes shows the core's count for the row's Diameter. The covers are Settings' values
        /// as they are, so they look inherited; the counts are worked out, so they look derived (#1377 Q1 A).
        /// </summary>
        /// <param name="settings">Settings as read, or null where it was not read.</param>
        /// <param name="piles">Piles as read, or null where it was not read.</param>
        internal static IReadOnlyList<BlankFallback> TypeFallbacks(TableSnapshot settings, TableSnapshot piles)
        {
            CellValue cover = settings != null && settings.Rows.Count > 0
                ? settings.Rows[0][RebarXTables.HeaderOf(PileTables.Settings, PileTables.Cover)]
                : CellValue.Empty;
            if (cover.Kind != CellKind.Number) cover = CellValue.Empty;
            CellValue bottomCover = settings != null && settings.Rows.Count > 0
                ? settings.Rows[0][RebarXTables.HeaderOf(PileTables.Settings, PileTables.BottomCover)]
                : CellValue.Empty;
            // A read row's blank Bottom cover is the core's 75 mm; with no row read, nothing shows, as for Cover.
            if (settings != null && settings.Rows.Count > 0 && bottomCover.Kind == CellKind.Empty)
                bottomCover = CellValue.FromNumber(PilePreferences.DefaultBottomCover);
            else if (bottomCover.Kind != CellKind.Number) bottomCover = CellValue.Empty;

            // Counted by the core's own count (PileMarks.CountByType), over each pile's Type as the reading gives it the core.
            string typeHeader = RebarXTables.HeaderOf(PileTables.Piles, PileTables.Type);
            IReadOnlyDictionary<string, int> counts = PileMarks.CountByType(
                piles == null ? Enumerable.Empty<string>() : piles.Rows.Select(pile => PileInput.MarkOf(pile[typeHeader])));

            string typeColumn = RebarXTables.HeaderOf(PileTables.Types, PileTables.Type);
            string diameterColumn = RebarXTables.HeaderOf(PileTables.Types, PileTables.Diameter);
            return new[]
            {
                new BlankFallback(RebarXTables.HeaderOf(PileTables.Types, PileTables.Cover), row => cover, TableEditorWords.Pending),
                new BlankFallback(RebarXTables.HeaderOf(PileTables.Types, PileTables.BottomCover), row => bottomCover,
                                  TableEditorWords.Pending),
                // Piles' piles hold the count only where Piles names the type; a type it does not name shows nothing.
                new BlankFallback(RebarXTables.HeaderOf(PileTables.Types, PileTables.PileCount), row =>
                {
                    int count;
                    string mark = PileMarks.Normalize(PileInput.MarkOf(row[typeColumn]));
                    return mark.Length > 0 && counts.TryGetValue(mark, out count) ? CellValue.FromNumber(count) : CellValue.Empty;
                }, TableEditorWords.Pending, FallbackKind.Derived),
                // MOCK (#1132 step 3), row 18: a blank CSL tubes shows the rule's count for the row's Diameter, by the core's
                // own rule; none where the Diameter is blank, not a number, or outside V-01's range. The count is worked out,
                // so it looks derived, as Pile count does (#1377 Q1 A; #1132 stage 5 round 5, R5-1).
                new BlankFallback(RebarXTables.HeaderOf(PileTables.Types, PileTables.CslTubes), row =>
                {
                    CellValue diameter = row[diameterColumn];
                    return diameter.Kind == CellKind.Number && diameter.Number > 0 && diameter.Number <= PileTables.MaxDiameter
                        ? CellValue.FromNumber(CslTubes.Count(diameter.Number, null))
                        : CellValue.Empty;
                }, TableEditorWords.Pending, FallbackKind.Derived),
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

        // A zone's span, «0–10000»: its From and To in the format the grid gives a number whose column gives none, Length's
        // among them, and in the separators the grid takes by default (TableEditor.NumberFormat), so the span reads as Length
        // does (#1395). Blank where the reading gives no To. A From always has a value: 0, or the To of a zone placed above.
        private static CellValue Span(double from, double to) =>
            double.IsNaN(to) ? CellValue.Empty
            : CellValue.FromText(from.ToString(TableEditor.GeneralNumberFormat, CultureInfo.CurrentCulture) + "\u2013"
                                 + to.ToString(TableEditor.GeneralNumberFormat, CultureInfo.CurrentCulture));
    }
}
