using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.rebarx.core;
using mbi.rebarx.ui.results;

namespace mbi.rebarx.ui
{
    /// <summary>
    /// The core's results beside the inputs they come from, on RebarX's input pages (#1378 part 2; the study -7944721620,
    /// the owner's answers -7945365417: «All six», «BBS words, kg», «Counts in words»). Pile types shows each type's Mass
    /// per pile, Mass and Checks; each zone table shows its zones' own results: a longitudinal zone's Clear spacing, a spiral
    /// zone's Turns, Spiral length and Bars, and a ring zone's Rings and Cut length. Every value is the core's own, or the
    /// sheet's where the sheet prints it, from one read of the tables (<see cref="RebarXReads.Current"/>); none is worked out again
    /// here. Where there is no value, and in every result cell of a row whose values Excel has not read back yet, the cell
    /// shows the dash (the study's rows 15 and 18).
    /// </summary>
    internal sealed class RebarXResults
    {
        /// <summary>What a result cell shows where there is no value to show (the study's rows 15 and 18).</summary>
        internal const string DashText = "–";

        // The headers (Q2 A, -7945365417): the sheet's words where the sheet prints the number, a type's masses in kg; v26's
        // words for a zone's results, with lengths in mm as on the sheet. A type's masses take the sheet's own columns, found
        // by these words (BbsMasses.ByTypeColumns; #1377 task 5: by the column's role, never by its place).
        internal const string MassPerPile = "Mass per pile";
        internal const string Mass = "Mass";
        internal const string Checks = "Checks";
        internal const string ClearSpacing = "Clear spacing";
        internal const string Turns = "Turns";
        internal const string SpiralLength = "Spiral length";
        internal const string Bars = "Bars";
        internal const string Rings = "Rings";
        internal const string CutLength = "Cut length";

        // The units the window shows after a result's words (#1377 task 3; Q2 A, -7945365417): a type's masses in kg, as the
        // sheet's own line says them (RebarXBbs.Units); a zone's lengths in mm, as the core works them out and the input
        // tables hold them. A count, and Checks, has none.
        private const string Kilograms = "kg";
        private const string Millimetres = RebarXTables.Millimetres;

        private static readonly CellValue Dash = CellValue.FromText(DashText);

        /// <summary>The reads the columns are of.</summary>
        internal RebarXReads Core { get; }

        /// <summary>The columns of what <paramref name="core"/> reads, asked each time they are shown.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="core"/> is null.</exception>
        internal RebarXResults(RebarXReads core)
        {
            Core = core ?? throw new ArgumentNullException(nameof(core));
        }

        /// <summary>
        /// Pile types' results, right after Pile count (the study's row 11, -7943814720, as concept v26 draws them): each
        /// type's Mass per pile and Mass as the sheet prints them
        /// (#1449), and its Checks (Q3 A, -7945365417).
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="types"/> is null.</exception>
        /// <exception cref="ArgumentException"><paramref name="types"/> is not Pile types.</exception>
        internal IReadOnlyList<DerivedColumn> TypeColumns(TableSchema types)
        {
            if (types == null) throw new ArgumentNullException(nameof(types));
            if (types.TableId != PileTables.Types) throw new ArgumentException("Only Pile types shows a type's results.", nameof(types));
            string type = RebarXTables.HeaderOf(PileTables.Types, PileTables.Type);
            return new[]
            {
                MassColumn(types, MassPerPile, RebarXColumnWords.MassPerPile, BbsMasses.KgPerPile),
                MassColumn(types, Mass, RebarXColumnWords.Mass, t => BbsMasses.TypeKg(t)),
                Column(types, Checks, RebarXColumnWords.Checks, null, null,
                       (read, index, row) => ChecksOf(read, PileInput.MarkOf(row[type]))),
            };
        }

        /// <summary>
        /// A zone table's results, after its last column, in the order v26 shows them (Q1 A, -7945365417): a longitudinal
        /// zone's Clear spacing; a spiral zone's Turns, Spiral length and Bars; a ring zone's Rings and Cut length.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="zones"/> is null.</exception>
        /// <exception cref="ArgumentException"><paramref name="zones"/> is not one of the three zone tables.</exception>
        internal IReadOnlyList<DerivedColumn> ZoneColumns(TableSchema zones)
        {
            if (zones == null) throw new ArgumentNullException(nameof(zones));
            string table = zones.TableId;
            if (table == PileTables.Longitudinal)
            {
                return new[]
                {
                    Column(zones, ClearSpacing, RebarXColumnWords.ClearSpacing, Millimetres, TableEditor.WholeNumberFormat,
                           (read, index, row) => Number(ZoneOf(read, table, index)?.ClearSpacing)),
                };
            }
            if (table == PileTables.Spiral)
            {
                return new[]
                {
                    Column(zones, Turns, RebarXColumnWords.Turns, null, "0.0",
                           (read, index, row) => Number(ZoneOf(read, table, index)?.Turns)),
                    Column(zones, SpiralLength, RebarXColumnWords.SpiralLength, Millimetres, TableEditor.WholeNumberFormat,
                           (read, index, row) => Number(ZoneOf(read, table, index)?.SpiralLength)),
                    Column(zones, Bars, RebarXColumnWords.Bars, null, null,
                           (read, index, row) => SpiralBars(BarsOf(read, PileTables.Spiral, index))),
                };
            }
            if (table == PileTables.Rings)
            {
                return new[]
                {
                    Column(zones, Rings, RebarXColumnWords.Rings, null, TableEditor.WholeNumberFormat,
                           (read, index, row) => RingCount(BarsOf(read, PileTables.Rings, index))),
                    Column(zones, CutLength, RebarXColumnWords.CutLength, Millimetres, TableEditor.WholeNumberFormat,
                           (read, index, row) => CutLengths(BarsOf(read, PileTables.Rings, index))),
                };
            }
            throw new ArgumentException("Only a zone table shows a zone's results.", nameof(zones));
        }

        /// <summary>What Checks says of a type with no zone in any table and nothing wrong (#1886).</summary>
        internal const string NoCageYet = "Cage not entered yet";

        /// <summary>
        /// What a type's Checks cell says (Q3 A, -7945365417): its Errors and its Warnings counted, "1 error", "2 warnings",
        /// the two joined by " · " as the Issues tab joins them (#1438); empty where the core found neither. An Info is not
        /// counted: the grid marks errors and warnings only (TableEditor.Answers.cs, Severity.Info).
        /// </summary>
        internal static string ChecksWords(int errors, int warnings)
        {
            var parts = new List<string>(2);
            if (errors > 0) parts.Add(Plural(errors, "error"));
            if (warnings > 0) parts.Add(Plural(warnings, "warning"));
            return string.Join(" · ", parts);
        }

        // A result column in its table's place, with its unit (null where it has none), its value for each row the window
        // holds: the dash for a row the read does not hold with the values the window holds (RebarXRead.TryRead), and for every
        // row with no read.
        private DerivedColumn Column(TableSchema schema, string header, string description, string unit, string numberFormat,
                                     Func<RebarXRead, int, RowSnapshot, CellValue> value)
        {
            // Pile types' results sit right after Pile count, as the study's map placed them (row 11, -7943814720) and concept
            // v26 draws them, ahead of the typed columns after it; a zone table's sit after its last column.
            string after = schema.TableId == PileTables.Types
                ? RebarXTables.HeaderOf(PileTables.Types, PileTables.PileCount)
                : schema.Columns[schema.Columns.Count - 1].Header;
            // Every result is a number or numbers, set on the right as #1377 decided for them (Q1 A), but Checks, which is words.
            return new DerivedColumn(header, after, rows => Values(schema, rows, value), numberFormat, description: description,
                                     numeric: header != Checks, unit: unit);
        }

        private IReadOnlyList<CellValue> Values(TableSchema schema, IReadOnlyList<TableEditorRow> rows,
                                                Func<RebarXRead, int, RowSnapshot, CellValue> value)
        {
            RebarXRead read = Core.Current;
            var values = new CellValue[rows.Count];
            for (int i = 0; i < rows.Count; i++)
            {
                int index;
                RowSnapshot row;
                TableEditorRow shown = rows[i];
                values[i] = read != null && shown != null && !shown.IsNew && read.TryRead(schema, shown.SheetRow, header => shown[header], out index, out row)
                    ? value(read, index, row) : Dash;
            }
            return values;
        }

        // A type's mass in the sheet's own column, its words and its format, as the sheet prints it (#1449): the dash for a type
        // the sheet leaves out or the core did not schedule (the study's row 15), and for a Mass per pile of no pile.
        private DerivedColumn MassColumn(TableSchema types, string header, string description, Func<PileTypeSchedule, double?> kg)
        {
            ResultColumn sheet = BbsMasses.ByTypeColumns.Single(column => column.Header == header);
            return Column(types, sheet.Header, description, Kilograms, sheet.NumberFormat, (read, index, row) =>
            {
                PileTypeSchedule type = read.TypeAt(index);
                return type != null && read.IsWritten(type) ? Number(kg(type)) : Dash;
            });
        }

        private static CellValue ChecksOf(RebarXRead read, string mark)
        {
            // A row with no mark is no type the core can name.
            if (mark.Length == 0) return Dash;
            int errors, warnings;
            bool noZones;
            read.Findings(mark, out errors, out warnings, out noZones);
            string words = ChecksWords(errors, warnings);
            // A type just typed is not finished, not wrong (#1886).
            if (words.Length == 0 && noZones) words = NoCageYet;
            return words.Length == 0 ? CellValue.Empty : CellValue.FromText(words);
        }

        private static CageZone ZoneOf(RebarXRead read, string table, int index)
        {
            PileTypeSchedule type;
            CageZone zone;
            return read.TryZone(table, index, out type, out zone) ? zone : null;
        }

        // The bars a spiral or ring zone made, as the core lists them (CageZone.Placements, #1532, #1459): the count lives in the core
        // alone (#328 -7962977044). Null where the core lists none, for a zone whose bar type is stopped, and for a row the core made
        // no zone of.
        private static IReadOnlyList<BarPlacement> BarsOf(RebarXRead read, string table, int index)
            => read.TryZone(table, index, out PileTypeSchedule _, out CageZone zone) ? zone.Placements : null;

        // A spiral zone's bars, "10 (last 1250)": how many one pile takes, and the last one's cut length, mm (the study's Bars
        // cell). The core lists the zone's full bars first and its last after them; "0" where the zone made none. A zone in two
        // cages has a last bar in each, "35 (last 3100, 1175)" (#1222).
        private static CellValue SpiralBars(IReadOnlyList<BarPlacement> bars)
        {
            if (bars == null) return Dash;
            string count = Whole(bars.Sum(b => b.PerPile));
            return CellValue.FromText(bars.Count == 0 ? count
                : count + " (last " + string.Join(", ", bars.GroupBy(b => b.From).Select(cage => Whole(cage.Last().Bar.Length))) + ")");
        }

        private static CellValue RingCount(IReadOnlyList<BarPlacement> bars) => bars == null ? Dash : CellValue.FromNumber(bars.Sum(b => b.PerPile));

        // A ring zone's cut length, mm: the one length of its rings, or each of them in mark order where they differ.
        private static CellValue CutLengths(IReadOnlyList<BarPlacement> bars)
        {
            if (bars == null || bars.Count == 0) return Dash;
            List<int> lengths = bars.Select(b => b.Bar.Length).Distinct().ToList();
            return lengths.Count == 1 ? CellValue.FromNumber(lengths[0]) : CellValue.FromText(string.Join(", ", lengths.Select(Whole)));
        }

        private static CellValue Number(double? value) =>
            value == null || double.IsNaN(value.Value) || double.IsInfinity(value.Value) ? Dash : CellValue.FromNumber(value.Value);

        // A whole number in a cell of words, as the grid writes one in a whole-number column beside it: in its format and in
        // the separators it takes by default, as a zone's span does (RebarXDerived.Span, #1395).
        private static string Whole(int value) => value.ToString(TableEditor.WholeNumberFormat, CultureInfo.CurrentCulture);

        private static string Plural(int count, string word) =>
            count.ToString(CultureInfo.InvariantCulture) + " " + (count == 1 ? word : word + "s");
    }
}
