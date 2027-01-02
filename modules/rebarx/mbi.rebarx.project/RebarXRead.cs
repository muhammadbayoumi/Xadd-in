using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.drawing;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.validation;
using mbi.rebarx.core;
using mbi.rebarx.ui.results;

namespace mbi.rebarx.ui
{
    /// <summary>
    /// What RebarX's core makes of one read of the tables (#1378 part 2): the tables as one snapshot, read as Calculate reads
    /// them (<see cref="PileInput.Read"/>), and the core's schedule of the project. A row of a table is found in it by the
    /// place the read gives it, as the core names a row.
    /// </summary>
    internal sealed class RebarXRead
    {
        private readonly object _gate = new object();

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

        // Font checks need the layout without fitting the types. Share it with numbering on this read.
        private readonly ConcurrentDictionary<SheetSize, drawing.PileLayout> _layouts = new ConcurrentDictionary<SheetSize, drawing.PileLayout>();
        internal drawing.PileLayout Layout(SheetSize size) => _layouts.GetOrAdd(size, paper =>
            drawing.PileLayout.Fit(Input, paper, Snapshot.Fingerprint, schedule: Schedule));

        private readonly ConcurrentDictionary<SheetSize, drawing.ProjectSheets> _numbers = new ConcurrentDictionary<SheetSize, drawing.ProjectSheets>();
        internal drawing.ProjectSheets Numbers(SheetSize size) => NumberSheets(size, drawing.RebarXListsSheet.ForProject);

        internal drawing.ProjectSheets CachedNumbers(SheetSize size) => _numbers.TryGetValue(size, out var numbers) ? numbers : null;

        internal drawing.ProjectSheets NumberSheets(SheetSize size, drawing.ProjectSheets.FitType fit, System.Threading.CancellationToken stop = default) =>
            _numbers.GetOrAdd(size, paper => new drawing.ProjectSheets(paper, Schedule, Input, fit, Layout(paper), stop));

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
        /// (<see cref="RebarXInputs.Usable"/> of <see cref="RebarXInputs.BbsReads"/>, #1598), so a result stands
        /// wherever Calculate prints it; or when there is no hasher to make the snapshot with. A sheet's block table that
        /// was refused leaves the read <see cref="Complete"/> false.
        /// </summary>
        internal static RebarXRead Of(IReadOnlyDictionary<TableSchema, ReadResult> reads, IContentHasher hasher)
        {
            if (reads == null || hasher == null) return null;
            if (!RebarXInputs.Usable(RebarXInputs.BbsReads(reads))) return null;
            WorkbookSnapshot snapshot = RebarXInputs.SnapshotOf(reads, 0, hasher);
            PileInput input = PileInput.Read(snapshot);
            return new RebarXRead(reads, snapshot, input, PileSchedule.Build(input.Project), RebarXInputs.Usable(reads));
        }

        /// <summary>
        /// Whether every table was read or is missing from the workbook (<see cref="RebarXInputs.Usable"/> of every
        /// read), the Drawing tab's rule: a sheet's blocks print Parties, Revisions and References, which Calculate never
        /// reads. False where one of them was refused, while the schedule, which reads none of them, stands (#1598).
        /// </summary>
        internal bool Complete { get; }

        private readonly ConcurrentDictionary<SheetSize, IReadOnlyList<Finding>> _letters =
            new ConcurrentDictionary<SheetSize, IReadOnlyList<Finding>>();

        /// <summary>The characters the sheets of this size cannot print. Nothing is kept while the font cannot be read, so the next call asks again.</summary>
        internal IReadOnlyList<Finding> Letters(SheetSize size) => !Complete || drawing.SheetFont.Read(out _) == null
            ? Array.Empty<Finding>() : _letters.GetOrAdd(size, paper => SheetFontWarnings.Of(Input, Schedule, paper, getLayout: () => Layout(paper)));

        internal int TurnedOffFor(SheetSize size) => Input.Warnings.TurnedOff(Schedule.Issues) +
            (!Input.Warnings.IsOn(WarningChoices.MissingLetters) && Letters(size).Count != 0 ? 1 : 0);

        /// <summary>Distinct rules that would have shown a Warning in this schedule.</summary>
        internal int TurnedOff => TurnedOffFor(RebarXSheets.DefaultSize);

        /// <summary>The tables as read.</summary>
        internal IReadOnlyDictionary<TableSchema, ReadResult> Reads { get; }

        /// <summary>The found tables as one snapshot; its fingerprint is the inputs'.</summary>
        internal WorkbookSnapshot Snapshot { get; }

        /// <summary>The new row the user is typing, whose blank cells no count holds; null for none. Set, it counts again.</summary>
        internal TypedRow Typed
        {
            get { lock (_gate) return _typed; }
            set
            {
                lock (_gate)
                {
                    if (Equals(_typed, value)) return;
                    _typed = value;
                    _told = null;
                    _findings.Clear();
                }
            }
        }

        private TypedRow _typed;

        // Capture typing before the dialog. Only immutable data and concurrent caches cross the two reads.
        internal RebarXRead ForExport() => new RebarXRead(this);

        private RebarXRead(RebarXRead page)
        {
            _typed = page.Typed;
            Reads = page.Reads.ToDictionary(pair => pair.Key, pair => pair.Value);
            Complete = page.Complete;
            Snapshot = page.Snapshot;
            Input = page.Input;
            Schedule = page.Schedule;
            _types = page._types;
            _zones = page._zones;
            _numbers = page._numbers;
            _letters = page._letters;
        }

        /// <summary>The snapshot as the core's input.</summary>
        internal PileInput Input { get; }

        /// <summary>The core's schedule of <see cref="Input"/>.</summary>
        internal PileSchedule Schedule { get; }

        /// <summary>
        /// The read row a row of the window shows: its place in the table's read, which is the row the core names, and the
        /// row. False for a row added in the window, for one the read does not hold at its sheet row, and for one whose
        /// values in the table's columns are not the read's, an edit Excel has not read back yet (the study's row 18).
        /// </summary>
        internal bool TryRead(TableSchema schema, int sheetRow, Func<string, CellValue> shown, out int index, out RowSnapshot row)
        {
            index = -1;
            row = null;
            ReadResult read;
            if (!Reads.TryGetValue(schema, out read) || !read.Found) return false;
            Dictionary<int, int> bySheetRow;
            lock (_gate)
            {
                if (!_indexOf.TryGetValue(schema.TableId, out bySheetRow))
                {
                    bySheetRow = new Dictionary<int, int>();
                    IReadOnlyList<RowSnapshot> rows = read.Snapshot.Rows;
                    for (int i = 0; i < rows.Count; i++)
                        bySheetRow[rows[i].SheetRow] = i;
                    _indexOf.Add(schema.TableId, bySheetRow);
                }
            }
            int at;
            if (!bySheetRow.TryGetValue(sheetRow, out at)) return false;
            RowSnapshot found = read.Snapshot.Rows[at];
            foreach (ColumnSpec column in schema.Columns)
            {
                if (shown(column.Header) != found[column.Header]) return false;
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
            lock (_gate)
            {
                if (_leftOut == null) _leftOut = new HashSet<string>(BbsSchedule.Of(Schedule).LeftOut.Select(l => l.Mark), PileMarks.Comparer);
                return !_leftOut.Contains(type.Mark);
            }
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

        internal static IEnumerable<string> ZoneMarks(PileTypeSchedule type, CageZone zone)
        {
            if (zone.Table != PileTables.Longitudinal) return zone.Marks ?? Array.Empty<string>();
            // A lap counts, but touching a zone boundary does not.
            return type.Placements.Where(p => p.Role == BarRole.Longitudinal &&
                Math.Max(p.From, zone.From) < Math.Min(p.To, zone.To)).Select(p => p.Mark).Distinct();
        }

        internal RowSnapshot FirstZoneOf(string bar, out string typeMark, out string table)
        {
            // A bar's mark begins with its type's mark, so it names just one type.
            var type = Schedule.Types.FirstOrDefault(t => t.Bars.Any(b => b.Mark == bar));
            typeMark = type?.Mark;
            var zone = type?.Zones.OrderBy(z => z.From).FirstOrDefault(z => z.Row >= 0 && ZoneMarks(type, z).Contains(bar));
            table = zone?.Table;
            return zone == null ? null : Snapshot.Tables[table].Rows[zone.Row];
        }

        /// <summary>A table's rows with a key, from an index made as the table is first asked for: many findings each name one row.</summary>
        internal IEnumerable<RowSnapshot> RowsOf(TableSnapshot table, string key)
        {
            lock (_gate)
            {
                ILookup<string, RowSnapshot> rows;
                if (!_byKey.TryGetValue(table, out rows)) _byKey.Add(table, rows = table.Rows.ToLookup(r => r.Key, TableReading.KeyComparer));
                return rows[key];
            }
        }

        /// <summary>
        /// A type's Errors and Warnings, of the findings the Issues tab, the status bar and an export's warnings page count
        /// (<see cref="ProjectWarnings.FindingsOf"/>, #1886): each that is on the type, with others or alone, or that stops its outputs, its own or
        /// every type's, by the sheet's own test of what it leaves out (<see cref="BbsSchedule.Stops"/>). An Info is not
        /// counted; the one of a type with no zones in any table is told apart.
        /// </summary>
        internal void Findings(string mark, out int errors, out int warnings, out bool noZones)
        {
            lock (_gate)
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
}
