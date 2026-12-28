using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.modules;
using mbi.platform.window;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.rebarx.ui.drawing;
using mbi.rebarx.ui.results;
using mbi.window.pages;

namespace mbi.rebarx.pages
{
    /// <summary>The choices over Cage's zones and the values of the chosen type.</summary>
    internal sealed class CageTypeRow
    {
        internal const string Label = "Pile type";
        private readonly CageZones _zones;
        private readonly Func<TableSchema, ReadResult> _read;
        private readonly RebarXReads _core;
        private readonly IModuleLog _log;
        private NumberFormatInfo _numbers;
        private RebarXRead _leftOutOf;
        private IReadOnlyList<PileLeftOut> _leftOut;

        internal CageTypeRow(CageZones zones, Func<TableSchema, ReadResult> read, RebarXReads core, IModuleLog log)
        {
            _zones = zones;
            _read = read;
            _core = core;
            _log = log;
        }

        internal RowChoice Of(NumberFormatInfo numbers, Action<string> choose)
        {
            var types = _zones.CageTypes();
            if (types.Count == 0) return null;
            _numbers = numbers;
            var leftOut = LeftOut();
            string chosen = _zones.CageType;
            var items = types.Select(t => new ChoiceRowItem(t, leftOut == null ? null : NotDrawn(t, leftOut)));
            string reason = leftOut == null ? RebarXWords.Unread(_read) : NotDrawn(chosen, leftOut);
            return new RowChoice(Label, items, chosen, choose, LineOf(chosen, reason));
        }

        private TableSnapshot SnapshotOf(TableSchema schema) => _read(schema).Snapshot;

        // A choice reuses the last schedule and its omissions without drawing a scene.
        private IReadOnlyList<PileLeftOut> LeftOut()
        {
            RebarXRead read = _core.Current;
            if (read == null || !read.Complete) return null;
            if (ReferenceEquals(read, _leftOutOf)) return _leftOut;
            _leftOutOf = read;
            _leftOut = null;
            try
            {
                _leftOut = PileDrawings.LeftOutOf(read.Schedule);
            }
            catch (Exception ex)
            {
                // None, as the tab then draws nothing. The type alone: a message may hold a cell's text or a path.
                _log?.Warning("RebarX could not draw the pile types (" + ex.GetType().Name + ").");
            }
            return _leftOut;
        }

        // What the row says of a type the drawings leave out. The reason after it is PileLeftOut.Why's (#1464).
        private const string NotDrawnWords = "Not drawn";

        // Why the drawings leave a type out, as the Drawing tab says it without the mark («Not drawn (Error)»); null where they
        // draw it.
        private static string NotDrawn(string type, IReadOnlyList<PileLeftOut> leftOut)
        {
            if (type == null) return null;
            PileLeftOut left = leftOut.FirstOrDefault(l => PileMarks.Comparer.Equals(l.Mark, type));
            return left == null ? null : NotDrawnWords + " (" + left.Why + ")";
        }

        // The chosen type's line (reference map rows 15 to 18): its mark, then Diameter, Cover, Cage length and Pile count from
        // its row in Pile types, in the approved mock's words, «P1 · Ø1200 · cover 75 mm · cage 18000 mm» (#1644 CG-09; #1299 stage 5
        // round 7): the diameter after Ø alone, as a drawing writes one, and the other lengths with their headers' unit, mm,
        // in the separators the cells show numbers in (#1395). Each value takes its kind's look, as the table draws the same
        // value (#1377 Q1 A, -7954919905):
        // - a typed value is upright;
        // - a blank Cover shows the table's fallback for it, Settings' cover taken as it is, inherited;
        // - a blank Pile count shows the piles Piles names the type with, worked out, derived.
        // A typed count stays as typed where Piles counts otherwise: the masses go by the counted piles, and only P-06 says so
        // (Q1 A's own words). A blank value with no fallback is left out, as is a blank Diameter or Cage length. Then the
        // type's Mass per pile (MassPerPile), and why the type is not drawn, where it is not. Each value nobody typed says
        // what its cell says of it, so a screen reader hears where it comes from on the line as in the table (#1299 stage 5
        // round 6, reviewer 2's S1): Cover's and Pile count's words are read where their fallbacks read them
        // (RebarXDerived), and the mass's as RebarXColumnWords.MassPerPile says. A typed one says nothing more, as a typed cell.
        private IReadOnlyList<ChoiceRowRun> LineOf(string type, string notDrawn)
        {
            if (type == null) return null;
            var runs = new List<ChoiceRowRun> { new ChoiceRowRun(type) };
            RowSnapshot row = PileTypeRow(type);
            if (row != null)
            {
                AddLength(runs, "\u00d8", row, PileTables.Diameter, string.Empty);
                AddLength(runs, "cover ", row, PileTables.Cover, Millimetres,
                          RebarXDerived.SettingsCover(SnapshotOf(RebarXTables.Settings)),
                          FallbackKind.Inherited, RebarXColumnWords.Cover);
                AddLength(runs, "cage ", row, PileTables.CageLength, Millimetres);
                CellValue typed = row[TypeHeader(PileTables.PileCount)];
                bool counted = IsBlank(typed);
                CellValue count = counted ? RebarXDerived.TypeCount(SnapshotOf(RebarXTables.Piles))(row[TypeHeader(PileTables.Type)]) : typed;
                if (!IsBlank(count))
                    runs.Add(new ChoiceRowRun(string.Empty, Piles(count), counted ? FallbackKind.Derived : (FallbackKind?)null,
                                              counted ? RebarXColumnWords.PileCount : null));
                runs.Add(MassPerPile(type));
            }
            if (notDrawn != null) runs.Add(new ChoiceRowRun(notDrawn));
            return runs;
        }

        // The words of the sheet's by-type column the line's last value is (BbsMasses.ByTypeColumns), Pile types' column's.
        private const string MassPerPileHeader = RebarXResults.MassPerPile;

        // The type's Mass per pile (#1378 study row 4, moved here by the coordinator, #1378 -7960577236). It is what Calculate
        // prints for the type for the tables as they stand, read where every place that shows it reads it (BbsMasses.KgPerPile,
        // #1449). It is drawn in the column's format, after its words lowercased as the line takes a header, with kg (#1378
        // Q2), and derived (#1377 Q1 A). The dash stands where Calculate prints none (#1449 A; the study's row 15). It is no
        // value, so it is words, in the line's colour (#1299 stage 5 round 5, reviewer 1's O3; round 6, reviewer 1's N1):
        // - a type of no pile, as the pile count before it shows;
        // - a type the sheet leaves out, whose Errors Pile types' Checks column counts;
        // - a type the core builds none of;
        // - and where no schedule could be read, as the line's end says.
        private ChoiceRowRun MassPerPile(string type)
        {
            ResultColumn column = BbsMasses.ByTypeColumns.Single(c => c.Header == MassPerPileHeader);
            string words = column.Header.ToLowerInvariant() + " ";
            double? kg = KgPerPileOf(type);
            return kg.HasValue
                ? new ChoiceRowRun(words, kg.Value.ToString(column.NumberFormat, _numbers) + " kg", FallbackKind.Derived,
                                   RebarXColumnWords.MassPerPile)
                : new ChoiceRowRun(words + "\u2013");
        }

        // The Mass per pile Calculate prints for the type, for the tables as they stand, or null where it prints none: read as
        // Pile types' Mass per pile column reads it (RebarXResults.TypeColumns), from the content's one read of the tables
        // (RebarXReads.Current), which stands wherever Calculate prints, with a block table refused too (#1598), and whose
        // split of the sheet is made once (RebarXRead.IsWritten).
        private double? KgPerPileOf(string type)
        {
            RebarXRead read = _core.Current;
            PileTypeSchedule scheduled = read?.Schedule.Types.FirstOrDefault(t => PileMarks.Comparer.Equals(t.Mark, type));
            return scheduled != null && read.IsWritten(scheduled) ? BbsMasses.KgPerPile(scheduled) : null;
        }

        // One length of the line with no fallback: the typed value, else nothing.
        private void AddLength(List<ChoiceRowRun> runs, string words, RowSnapshot row, string column, string unit) =>
            AddLength(runs, words, row, column, unit, CellValue.Empty, FallbackKind.Inherited, null);

        // The unit after a length on the line, its header's.
        private const string Millimetres = " mm";

        // One length of the line: the typed value, upright; else the fallback, in its kind's look (#1377 Q1 A), saying what its
        // cell says of it; else nothing. A number takes the unit given after it; a value that is not one, none.
        private void AddLength(List<ChoiceRowRun> runs, string words, RowSnapshot row, string column, string unit,
                                      CellValue fallback, FallbackKind fallbackKind, string fallbackDescription)
        {
            CellValue typed = row[TypeHeader(column)];
            bool blank = IsBlank(typed);
            CellValue shown = blank ? fallback : typed;
            if (IsBlank(shown)) return;
            runs.Add(new ChoiceRowRun(words, shown.Kind == CellKind.Number ? Number(shown.Number) + unit : shown.ToString(),
                                      blank ? fallbackKind : (FallbackKind?)null, blank ? fallbackDescription : null));
        }

        // «1 pile», «24 piles»; a value that is not a number as the table shows it.
        private string Piles(CellValue count) =>
            count.Kind != CellKind.Number ? count.ToString() : Number(count.Number) + (count.Number == 1 ? " pile" : " piles");

        private string Number(double value) => value.ToString(TableNumbers.General, _numbers);

        private static bool IsBlank(CellValue value) =>
            value.Kind == CellKind.Empty || (value.Kind == CellKind.Text && string.IsNullOrWhiteSpace(value.Text));

        private static string TypeHeader(string column) => RebarXTables.HeaderOf(PileTables.Types, column);

        // The chosen type's row in Pile types: the first whose Type is the type, as CageTypes keeps the first.
        private RowSnapshot PileTypeRow(string type)
        {
            TableSnapshot types = SnapshotOf(RebarXTables.PileTypes);
            return types?.Rows.FirstOrDefault(r => PileMarks.Comparer.Equals(PileInput.MarkOf(r[TypeHeader(PileTables.Type)]), type));
        }
    }
}
