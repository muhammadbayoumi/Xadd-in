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
    /// sheet's where the sheet prints it, from one read of the tables (<see cref="Current"/>); none is worked out again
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

        private readonly IContentHasher _hasher;
        private readonly IModuleLog _log;
        private readonly Func<IReadOnlyDictionary<TableSchema, ReadResult>> _reads;
        // The reads the last read was made of, and what the core made of them (Current); both null before the first.
        private IReadOnlyDictionary<TableSchema, ReadResult> _readOf;
        private RebarXRead _read;

        /// <summary>Creates the results of the tables <paramref name="reads"/> gives, read again each time they change.</summary>
        /// <param name="hasher">The hasher the tables' snapshot is made with; with none, there are no results.</param>
        /// <param name="log">Where a failure of the core is written, or null.</param>
        /// <param name="reads">The tables as read now, asked each time results are shown; it gives null before a read.</param>
        /// <exception cref="ArgumentNullException"><paramref name="reads"/> is null.</exception>
        internal RebarXResults(IContentHasher hasher, IModuleLog log, Func<IReadOnlyDictionary<TableSchema, ReadResult>> reads)
        {
            _hasher = hasher;
            _log = log;
            _reads = reads ?? throw new ArgumentNullException(nameof(reads));
        }

        /// <summary>How a read is made of the tables: <see cref="RebarXRead.Of"/>, or, in a test, one that fails.</summary>
        internal Func<IReadOnlyDictionary<TableSchema, ReadResult>, IContentHasher, RebarXRead> Make { get; set; } = RebarXRead.Of;

        /// <summary>What the core makes of the tables as read now (<see cref="ReadOf"/>).</summary>
        internal RebarXRead Current => ReadOf(_reads());

        /// <summary>
        /// What the core makes of <paramref name="reads"/>, made once for each reads and shared: the result columns read it
        /// (<see cref="Current"/>), and so does the Drawing tab, so the core runs once for each change (#1377 task 5's «one
        /// schedule per change», -7961871097). Null for no reads, where a table was refused or there is no hasher
        /// (<see cref="RebarXRead.Of"/>), and where the core failed, which is logged once.
        /// </summary>
        internal RebarXRead ReadOf(IReadOnlyDictionary<TableSchema, ReadResult> reads)
        {
            if (reads == null) return null;
            if (ReferenceEquals(reads, _readOf)) return Told();
            _readOf = reads;
            _read = null;
            try
            {
                _read = Make(reads, _hasher);
            }
            catch (Exception ex)
            {
                // The type alone: a message may hold a cell's text or a path (as RebarXDrawingTab logs its own).
                _log?.Warning("RebarX could not work out the results (" + ex.GetType().Name + ").");
            }
            return Told();
        }

        /// <summary>The new row the user is typing (<see cref="RebarXRead.Typed"/>), asked for each read.</summary>
        internal Func<TypedRow> Typed { get; set; }

        /// <summary>Tells the read already made the row typed now.</summary>
        internal void Refresh() => Told();

        // The read, told the row typed now.
        private RebarXRead Told()
        {
            if (_read != null) _read.Typed = Typed?.Invoke();
            return _read;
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
                MassColumn(types, MassPerPile, BbsMasses.KgPerPile),
                MassColumn(types, Mass, t => BbsMasses.TypeKg(t)),
                Column(types, Checks, null, null, (read, index, row) => ChecksOf(read, PileInput.MarkOf(row[type]))),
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
                    Column(zones, ClearSpacing, Millimetres, TableEditor.WholeNumberFormat,
                           (read, index, row) => Number(ZoneOf(read, table, index)?.ClearSpacing)),
                };
            }
            if (table == PileTables.Spiral)
            {
                return new[]
                {
                    Column(zones, Turns, null, "0.0", (read, index, row) => Number(ZoneOf(read, table, index)?.Turns)),
                    Column(zones, SpiralLength, Millimetres, TableEditor.WholeNumberFormat,
                           (read, index, row) => Number(ZoneOf(read, table, index)?.SpiralLength)),
                    Column(zones, Bars, null, null, (read, index, row) => SpiralBars(BarsOf(read, PileTables.Spiral, index))),
                };
            }
            if (table == PileTables.Rings)
            {
                return new[]
                {
                    Column(zones, Rings, null, TableEditor.WholeNumberFormat, (read, index, row) => RingCount(BarsOf(read, PileTables.Rings, index))),
                    Column(zones, CutLength, Millimetres, TableEditor.WholeNumberFormat,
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
        private DerivedColumn Column(TableSchema schema, string header, string unit, string numberFormat,
                                     Func<RebarXRead, int, RowSnapshot, CellValue> value)
        {
            // Pile types' results sit right after Pile count, as the study's map placed them (row 11, -7943814720) and concept
            // v26 draws them, ahead of the typed columns after it; a zone table's sit after its last column.
            string after = schema.TableId == PileTables.Types
                ? RebarXTables.HeaderOf(PileTables.Types, PileTables.PileCount)
                : schema.Columns[schema.Columns.Count - 1].Header;
            // Every result is a number or numbers, set on the right as #1377 decided for them (Q1 A), but Checks, which is words.
            return new DerivedColumn(header, after, rows => Values(schema, rows, value), numberFormat, description: TableEditorWords.Pending,
                                     numeric: header != Checks, unit: unit);
        }

        private IReadOnlyList<CellValue> Values(TableSchema schema, IReadOnlyList<TableEditorRow> rows,
                                                Func<RebarXRead, int, RowSnapshot, CellValue> value)
        {
            RebarXRead read = Current;
            var values = new CellValue[rows.Count];
            for (int i = 0; i < rows.Count; i++)
            {
                int index;
                RowSnapshot row;
                values[i] = read != null && read.TryRead(schema, rows[i], out index, out row) ? value(read, index, row) : Dash;
            }
            return values;
        }

        // A type's mass in the sheet's own column, its words and its format, as the sheet prints it (#1449): the dash for a type
        // the sheet leaves out or the core did not schedule (the study's row 15), and for a Mass per pile of no pile.
        private DerivedColumn MassColumn(TableSchema types, string header, Func<PileTypeSchedule, double?> kg)
        {
            ResultColumn sheet = BbsMasses.ByTypeColumns.Single(column => column.Header == header);
            return Column(types, sheet.Header, Kilograms, sheet.NumberFormat, (read, index, row) =>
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

        // The bars a spiral or ring zone made, as the core lists them (CageZone.Marks, #1532), each found among its type's bars
        // by its mark: the count lives in the core alone (#328 -7962977044). Null where the core lists none, for a zone whose
        // bar type is stopped, and for a row the core made no zone of.
        private static List<ScheduleBar> BarsOf(RebarXRead read, string table, int index)
        {
            PileTypeSchedule type;
            CageZone zone;
            if (!read.TryZone(table, index, out type, out zone) || zone.Marks == null) return null;
            var bars = new List<ScheduleBar>(zone.Marks.Count);
            foreach (string mark in zone.Marks)
            {
                ScheduleBar bar = type.Bars.FirstOrDefault(b => string.Equals(b.Mark, mark, StringComparison.Ordinal));
                if (bar == null) return null;
                bars.Add(bar);
            }
            return bars;
        }

        // A spiral zone's bars, "10 (last 1250)": how many one pile takes, and the last one's cut length, mm (the study's Bars
        // cell). The core lists the zone's full bars first and its last after them; "0" where the zone made none. A zone in two
        // cages has a last bar in each, "35 (last 3100, 1175)" (#1222).
        private static CellValue SpiralBars(List<ScheduleBar> bars)
        {
            if (bars == null) return Dash;
            string count = Whole(bars.Sum(b => b.PerPile));
            return CellValue.FromText(bars.Count == 0 ? count
                : count + " (last " + string.Join(", ", bars.GroupBy(b => b.From).Select(cage => Whole(cage.Last().Length))) + ")");
        }

        private static CellValue RingCount(List<ScheduleBar> bars) => bars == null ? Dash : CellValue.FromNumber(bars.Sum(b => b.PerPile));

        // A ring zone's cut length, mm: the one length of its rings, or each of them in mark order where they differ.
        private static CellValue CutLengths(List<ScheduleBar> bars)
        {
            if (bars == null || bars.Count == 0) return Dash;
            List<int> lengths = bars.Select(b => b.Length).Distinct().ToList();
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

    /// <summary>
    /// What RebarX's core makes of one read of the tables (#1378 part 2): the tables as one snapshot, read as Calculate reads
    /// them (<see cref="PileInput.Read"/>), and the core's schedule of the project. A row of a table is found in it by the
    /// place the read gives it, as the core names a row.
    /// </summary>
    internal sealed class RebarXRead
    {
        // Each table's read rows by their sheet row, made as a table is first asked for (TryRead).
        private readonly Dictionary<string, Dictionary<int, int>> _indexOf = new Dictionary<string, Dictionary<int, int>>(StringComparer.Ordinal);
        private readonly Dictionary<int, PileTypeSchedule> _types = new Dictionary<int, PileTypeSchedule>();
        private readonly Dictionary<(string Table, int Row), (PileTypeSchedule Type, CageZone Zone)> _zones =
            new Dictionary<(string Table, int Row), (PileTypeSchedule Type, CageZone Zone)>();
        // The marks the sheet leaves out (IsWritten), null until a type's mass is first asked for.
        private HashSet<string> _leftOut;
        // Each type's Errors and Warnings, counted as a type's Checks cell is first asked for (Findings).
        private readonly Dictionary<string, (int Errors, int Warnings, bool NoZones)> _findings =
            new Dictionary<string, (int Errors, int Warnings, bool NoZones)>(PileMarks.Comparer);

        private readonly Dictionary<TableSnapshot, ILookup<string, RowSnapshot>> _byKey = new Dictionary<TableSnapshot, ILookup<string, RowSnapshot>>();

        // The project's findings Checks counts or tells, each with its issues and types; read at the first count.
        private List<(Finding Finding, IReadOnlyList<Issue> Issues, ISet<string> Types)> _told;

        private RebarXRead(IReadOnlyDictionary<TableSchema, ReadResult> reads, WorkbookSnapshot snapshot, PileInput input, PileSchedule schedule,
                           bool complete)
        {
            Reads = reads;
            Complete = complete;
            Snapshot = snapshot;
            Input = input;
            Schedule = schedule;
            foreach (PileTypeSchedule type in schedule.Types)
            {
                if (type.Row.Row >= 0) _types[type.Row.Row] = type;
                foreach (CageZone zone in type.Zones)
                {
                    if (zone.Row >= 0) _zones[(zone.Table, zone.Row)] = (type, zone);
                }
            }
        }

        /// <summary>
        /// What the core makes of <paramref name="reads"/>: the found tables as one snapshot, read as Calculate reads it, and
        /// the core's schedule of it. Null when one of the pile tables was refused, by Calculate's own rule
        /// (<see cref="RebarXCalculate.Usable"/> of <see cref="RebarXCalculate.BbsReads"/>, #1598), so a result stands
        /// wherever Calculate prints it; or when there is no hasher to make the snapshot with. A sheet's block table that
        /// was refused leaves the read <see cref="Complete"/> false.
        /// </summary>
        internal static RebarXRead Of(IReadOnlyDictionary<TableSchema, ReadResult> reads, IContentHasher hasher)
        {
            if (reads == null || hasher == null) return null;
            if (!RebarXCalculate.Usable(RebarXCalculate.BbsReads(reads))) return null;
            WorkbookSnapshot snapshot = RebarXCalculate.SnapshotOf(reads, 0, hasher);
            PileInput input = PileInput.Read(snapshot);
            return new RebarXRead(reads, snapshot, input, PileSchedule.Build(input.Project), RebarXCalculate.Usable(reads));
        }

        /// <summary>
        /// Whether every table was read or is missing from the workbook (<see cref="RebarXCalculate.Usable"/> of every
        /// read), the Drawing tab's rule: a sheet's blocks print Parties, Revisions and References, which Calculate never
        /// reads. False where one of them was refused, while the schedule, which reads none of them, stands (#1598).
        /// </summary>
        internal bool Complete { get; }

        /// <summary>The tables as read.</summary>
        internal IReadOnlyDictionary<TableSchema, ReadResult> Reads { get; }

        /// <summary>The found tables as one snapshot; its fingerprint is the inputs'.</summary>
        internal WorkbookSnapshot Snapshot { get; }

        /// <summary>The new row the user is typing, whose blank cells no count holds; null for none. Set, it counts again.</summary>
        internal TypedRow Typed
        {
            get => _typed;
            set
            {
                if (Equals(_typed, value)) return;
                _typed = value;
                _told = null;
                _findings.Clear();
            }
        }

        private TypedRow _typed;

        /// <summary>The snapshot as the core's input.</summary>
        internal PileInput Input { get; }

        /// <summary>The core's schedule of <see cref="Input"/>.</summary>
        internal PileSchedule Schedule { get; }

        /// <summary>
        /// The read row a row of the window shows: its place in the table's read, which is the row the core names, and the
        /// row. False for a row added in the window, for one the read does not hold at its sheet row, and for one whose
        /// values in the table's columns are not the read's, an edit Excel has not read back yet (the study's row 18).
        /// </summary>
        internal bool TryRead(TableSchema schema, TableEditorRow shown, out int index, out RowSnapshot row)
        {
            index = -1;
            row = null;
            ReadResult read;
            if (shown == null || shown.IsNew || !Reads.TryGetValue(schema, out read) || !read.Found) return false;
            Dictionary<int, int> bySheetRow;
            if (!_indexOf.TryGetValue(schema.TableId, out bySheetRow))
            {
                bySheetRow = new Dictionary<int, int>();
                IReadOnlyList<RowSnapshot> rows = read.Snapshot.Rows;
                for (int i = 0; i < rows.Count; i++)
                    bySheetRow[rows[i].SheetRow] = i;
                _indexOf.Add(schema.TableId, bySheetRow);
            }
            int at;
            if (!bySheetRow.TryGetValue(shown.SheetRow, out at)) return false;
            RowSnapshot found = read.Snapshot.Rows[at];
            foreach (ColumnSpec column in schema.Columns)
            {
                if (shown[column.Header] != found[column.Header]) return false;
            }
            index = at;
            row = found;
            return true;
        }

        /// <summary>The type the core scheduled from Pile types' read row <paramref name="row"/>, or null where it scheduled none.</summary>
        internal PileTypeSchedule TypeAt(int row)
        {
            PileTypeSchedule type;
            return _types.TryGetValue(row, out type) ? type : null;
        }

        /// <summary>
        /// Whether the sheet prints a mass for <paramref name="type"/>: not when its BBS leaves the type's mark out
        /// (<see cref="BbsSchedule.LeftOut"/>), as <see cref="BbsMasses.Of"/> reads it. The split is made once, the first
        /// time a type's mass is asked for.
        /// </summary>
        internal bool IsWritten(PileTypeSchedule type)
        {
            if (_leftOut == null) _leftOut = new HashSet<string>(BbsSchedule.Of(Schedule).LeftOut.Select(l => l.Mark), PileMarks.Comparer);
            return !_leftOut.Contains(type.Mark);
        }

        /// <summary>
        /// The zone the core made of a zone table's read row, and its type; false where it made none, as for a zone that
        /// names no type it scheduled.
        /// </summary>
        internal bool TryZone(string table, int row, out PileTypeSchedule type, out CageZone zone)
        {
            (PileTypeSchedule Type, CageZone Zone) found;
            bool made = _zones.TryGetValue((table, row), out found);
            type = found.Type;
            zone = found.Zone;
            return made;
        }

        /// <summary>A table's rows with a key, from an index made as the table is first asked for: many findings each name one row.</summary>
        internal IEnumerable<RowSnapshot> RowsOf(TableSnapshot table, string key)
        {
            ILookup<string, RowSnapshot> rows;
            if (!_byKey.TryGetValue(table, out rows)) _byKey.Add(table, rows = table.Rows.ToLookup(r => r.Key, TableReading.KeyComparer));
            return rows[key];
        }

        /// <summary>
        /// A type's Errors and Warnings, of the findings the Issues tab, the status bar and an export's warnings page count
        /// (<see cref="ProjectWarnings.FindingsOf"/>, #1886): each that is on the type, with others or alone, or that stops its outputs, its own or
        /// every type's, by the sheet's own test of what it leaves out (<see cref="BbsSchedule.Stops"/>). An Info is not
        /// counted; the one of a type with no zones in any table is told apart.
        /// </summary>
        internal void Findings(string mark, out int errors, out int warnings, out bool noZones)
        {
            (int Errors, int Warnings, bool NoZones) counted;
            if (_told == null)
                _told = ProjectWarnings.FindingsOf(this).Where(f => f.Finding.Severity != Severity.Info || f.Finding.RuleId == PileRules.NoZones)
                                       .Select(f => (f.Finding, f.Issues, ProjectWarnings.TypesOf(f.Finding, f.Issues, this))).ToList();
            if (!_findings.TryGetValue(mark, out counted))
            {
                foreach ((Finding finding, IReadOnlyList<Issue> issues, ISet<string> types) in _told)
                {
                    if (!types.Contains(mark) && !issues.Any(i => BbsSchedule.Stops(i, mark))) continue;
                    if (finding.Severity == Severity.Error) counted.Errors++;
                    else if (finding.Severity == Severity.Warning) counted.Warnings++;
                    else counted.NoZones = true;
                }
                _findings.Add(mark, counted);
            }
            errors = counted.Errors;
            warnings = counted.Warnings;
            noZones = counted.NoZones;
        }
    }
}
