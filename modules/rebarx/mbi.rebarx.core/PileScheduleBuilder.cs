using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace mbi.rebarx.core
{
    /// <summary>
    /// Builds the bar schedule of RebarX v0.1 for piles (#231): reads the tables, raises the issues, and cuts the bars
    /// of every bar type no Error stopped. The independent model tools/rebarx/pile_model.py states the same rules.
    /// </summary>
    internal sealed partial class PileScheduleBuilder
    {
        // Ranges that catch typing mistakes and keep every count inside an int.
        internal const double MinStock = 1000, MaxStock = 30000;
        internal const double MaxLap = 200;

        // The longest projection into the pile cap, in bar diameters: the laps' range, the session's own (#788).
        internal const double MaxProjection = MaxLap;

        // The longest typed run of a bar that stops past its zone, mm (#1500): the session's own range, to catch typing mistakes.
        // It is longer than the blank lap of the largest bar the core takes (60Ø × PileTables.MaxBar, 60 mm = 3,600 mm).
        internal const double MaxBarsPastZoneChange = 5000;
        internal const double MaxMinSpacing = 1000;
        private const double MaxCover = 500, MaxCage = PileTables.MaxCageLength;
        private const double MaxPitch = 2000;
        private const double LeastPitch = 1;     // the session's own: a pitch or spacing under it is no bar's, and would lay bars without end
        private const double MaxCount = 1000;
        private const double MaxPiles = 100000;
        private const double MinLevel = -1000, MaxLevel = 10000;     // m

        // The pile caps' ranges, mm, the session's own (#788): an embedment up to 1 m, and a cap up to 10 m thick, catch
        // typing mistakes, as the other ranges do.
        internal const double MaxEmbedment = 1000;

        // #1132's inputs (#1488): the session's own ranges, each holding the owner's value (#1132 -7888654155) and catching
        // typing mistakes; the spacers' level spacing has a floor, under which levels crowd the cage.
        private const double MinCslTube = 10, MaxCslTube = 200, MaxCslAbove = 3000;
        private const double MaxSpacerFewest = 12, MinSpacerSpacing = 500, MaxSpacerSpacing = 6000;
        private const double MaxOverCasting = 3000, MaxPositionTolerance = 500, MinVerticality = 10, MaxVerticality = 1000;
        private const double Tol = BarCutting.Tolerance;

        // K-03: the shortest lap, mm (PilePreferences.MinimumLap).
        private const double MinLap = PilePreferences.MinimumLap;

        // The bar sizes are gathered before the zones are read. V-01 reads the same range, so the gate cannot drift from it.
        private static readonly ValueRange BarRange = new ValueRange(0, true, PileTables.MaxBar, false);
        private static readonly ValueRange MadeBarRange = new ValueRange(PileTables.MinBar, false, PileTables.MaxBar, false);
        private static readonly ValueRange CoverRange = new ValueRange(0, false, MaxCover, false);
        private static readonly ValueRange CountRange = new ValueRange(1, false, MaxCount, true);

        // The bars a longitudinal zone may bundle, blank being 1 (#1501): V-01's range, which Z-03 and K-01 read too.
        private static readonly ValueRange BundleRange = new ValueRange(1, false, PileTables.MaxBarsPerBundle, true);

        private static readonly BarRole[] AllRoles = { BarRole.Longitudinal, BarRole.Spiral, BarRole.Ring };

        private readonly PileProject _project;
        private readonly PilePreferences _preferences;
        private readonly Dictionary<BarRole, Lap> _laps;
        private readonly List<Issue> _issues = new List<Issue>();
        private int _step = 1;          // the step cut lengths round up to, mm; the whole mm while the reference is refused
        private int _dimension;         // the step dimensions go to, mm (#1556); 0 leaves them as worked out
        // Where three bars stand together in the type being scheduled, where its blank laps are longer (#1580): MainLaps.
        private List<KeyValuePair<double, double>> _threes = new List<KeyValuePair<double, double>>();
        private bool _marksOk = true;   // every pile's OnKeyPlan passed V-01: a key plan of chosen piles can read them

        // Each pile cap by its name, trimmed and ignoring case: its thickness, mm, or null when V-01 refused it (#788).
        private readonly Dictionary<string, double?> _caps = new Dictionary<string, double?>(PileMarks.Comparer);

        // K-04's suggestion (#1447): the schedule suggests a lap raised where the bar size changes; the build that prices one
        // raises that lap, suggests none, and keeps the runs of its one type for the suggestion to compare.
        private readonly bool _suggest;
        private readonly int _riseAt = -1;      // the zone below whose end the lap rises, by its place in the type's zones
        private readonly double _rise;          // mm the lap rises there, in place of the zone's own
        private double[] _raises = new double[0];       // mm the type's zones, by their place, raise the lap at their end (#1628)
        private Arrangement _priced;
        // The main bar sizes cut without a stagger (K-01). Runs starting at different depths can still have distinct laps.
        private HashSet<double> _level = new HashSet<double>();

        internal PileScheduleBuilder(PileProject project) : this(project, true)
        {
        }

        /// <summary>
        /// The build that prices K-04's suggestion: the lap where the bars of the type's zone <paramref name="riseAt"/>, by
        /// its place, change size raised by <paramref name="rise"/> mm, and no suggestion.
        /// </summary>
        private PileScheduleBuilder(PileProject project, int riseAt, double rise) : this(project, false)
        {
            _riseAt = riseAt;
            _rise = rise;
        }

        private PileScheduleBuilder(PileProject project, bool suggest)
        {
            _suggest = suggest;
            _project = project;
            _preferences = UsablePreferences.Read(project, _issues);
            _laps = new Dictionary<BarRole, Lap>
            {
                { BarRole.Longitudinal, new Lap(PileTables.LapLongitudinal, _preferences.LapLongitudinal) },
                { BarRole.Spiral, new Lap(PileTables.LapSpiral, _preferences.LapSpiral) },
                { BarRole.Ring, new Lap(PileTables.LapRing, _preferences.LapRing) },
            };
        }

        internal PileSchedule Build()
        {
            List<TypeState> types = ReadTypes();
            var byMark = types.ToDictionary(t => t.Mark, PileMarks.Comparer);
            // The sizes first: where they vary, a longitudinal zone's V-01 stops the rings too (ArrangementKeys).
            foreach (LongitudinalZoneRow zone in _project.Longitudinal)
            {
                TypeState type;
                if (byMark.TryGetValue(Trim(zone.Type), out type) && IsValidBar(zone.Bar)) type.Sizes.Add(zone.Bar);
            }
            foreach (TypeState type in types)
                type.MayBeCut = type.CageOk && type.Row.CageLength
                    + _preferences.ProjectionInMm(type.Sizes.DefaultIfEmpty(0).Max(), false, 1) > _preferences.CageLimit + Tol;
            ReadZones(_project.Longitudinal, byMark);
            ReadZones(_project.Spiral, byMark);
            ReadZones(_project.Rings, byMark);

            CheckGrades();
            if (!_project.ProjectNameFits)
                Add(PileRules.ProjectNameTooLong, IssueSeverity.Warning, Cells(Cell(PileTables.Settings, 0, PileTables.ProjectName)), null, null);
            _step = _preferences.CutLengthStep;
            _dimension = _preferences.DimensionStep;
            CheckedInputs inputs = CheckInputs();
            ReadCaps();

            List<SchedulePile> piles = ReadPiles(byMark);
            bool keyPlanOk = _preferences.KeyPlanPiles != KeyPlanPiles.ChosenPiles || _marksOk;
            var schedules = new List<PileTypeSchedule>();
            foreach (TypeState type in types)
                schedules.Add(Schedule(type));
            foreach (var group in _project.TitleOverflows(schedules).GroupBy(o => (o.Cell.Table, o.Cell.Column)))
            {
                var data = new List<KeyValuePair<string, string>>();
                string printed = string.Join(", ", group.Select(o => o.Printed).Where(text => text != null));
                if (printed.Length > 0) data.Add(IssueText.Pair("printed", printed));
                if (group.Any(o => o.Printed == null)) data.Add(IssueText.Pair("outside", "true"));
                Add(PileRules.ProjectNameTooLong, IssueSeverity.Warning, group.Select(o => o.Cell).Distinct(), null, data);
            }
            if (_suggest) types.ForEach(CheckDetailing);
            return new PileSchedule(_preferences, schedules, piles, _issues, keyPlanOk ? _preferences.KeyPlanPiles : (KeyPlanPiles?)null,
                                    inputs);
        }

        /// <summary>
        /// K-07 to K-09: the steel and concrete used for blank laps and automatic development length.
        /// </summary>
        private void CheckGrades()
        {
            if (_laps.Values.All(lap => lap.Typed) && !double.IsNaN(_preferences.Projection)) return;
            LapGrades grades = _preferences.LapGrades;
            if (!grades.SteelKnown)
                Add(PileRules.SteelGradeUnknown, IssueSeverity.Warning, Cells(Cell(PileTables.Settings, 0, PileTables.SteelGrade)), null,
                    new[] { IssueText.Pair(GradeKeys.Grade, _preferences.SteelGrade), IssueText.Pair(GradeKeys.Steel, grades.Steel) });

            SourceRef[] concrete = { Cell(PileTables.Settings, 0, PileTables.ConcreteGrade) };
            KeyValuePair<string, string> grade = IssueText.Pair(GradeKeys.Grade, _preferences.ConcreteGrade);
            KeyValuePair<string, string> strength = IssueText.Pair(GradeKeys.Concrete, grades.Concrete);
            bool cube = grades.ConcreteReading == ConcreteReading.Cube;
            if (grades.ConcreteReading == ConcreteReading.Unread)
                Add(PileRules.ConcreteGradeUnusable, IssueSeverity.Warning, concrete, null,
                    new[] { grade, IssueText.Pair(GradeKeys.Problem, GradeKeys.Unread), strength });
            else if (grades.Concrete < LapGrades.LeastConcrete)
                Add(PileRules.ConcreteGradeUnusable, IssueSeverity.Warning, concrete, null,
                    new[] { grade, IssueText.Pair(GradeKeys.Problem, GradeKeys.Low), strength,
                            IssueText.Pair(GradeKeys.Least, LapGrades.LeastConcrete), IssueText.Pair(GradeKeys.Cube, cube ? "true" : "false") });
            else if (cube)
                Add(PileRules.ConcreteGradeAsCube, IssueSeverity.Warning, concrete, null, new[] { grade, strength });
        }

        // ---- Reading -------------------------------------------------------------------------------------------

        private List<TypeState> ReadTypes()
        {
            // Each type's rows in the piles table, by its mark trimmed and ignoring case, as a pile names its type.
            IReadOnlyDictionary<string, int> rows = PileMarks.CountByType(_project.Piles.Select(p => p.Type));

            var groups = new Dictionary<string, List<PileTypeRow>>(PileMarks.Comparer);
            var order = new List<string>();
            foreach (PileTypeRow row in _project.Types)
            {
                string mark = Trim(row.Mark);
                if (mark.Length == 0)
                {
                    Add(PileRules.TypeWithoutMark, IssueSeverity.Warning, Cells(Cell(PileTables.Types, row.Row, PileTables.Type)),
                        null, null);
                    continue;
                }
                if (mark.Length > PileMarks.MaxLength)
                {
                    Add(PileRules.TypeMarkTooLong, IssueSeverity.Warning, Cells(Cell(PileTables.Types, row.Row, PileTables.Type)),
                        null, new[] { IssueText.Pair("length", (long)mark.Length), IssueText.Pair("max", (long)PileMarks.MaxLength) });
                }
                List<PileTypeRow> group;
                if (!groups.TryGetValue(mark, out group))
                {
                    group = new List<PileTypeRow>();
                    groups.Add(mark, group);
                    order.Add(mark);
                }
                group.Add(row);
            }

            var types = new List<TypeState>();
            foreach (string mark in order)
            {
                List<PileTypeRow> group = groups[mark];
                if (group.Count > 1)
                {
                    // The first row's type is scheduled, and the later rows are left out (#1839).
                    Add(PileRules.TypeMarkRepeated, IssueSeverity.Warning,
                        group.Select(r => Cell(PileTables.Types, r.Row, PileTables.Type)), null,
                        new[] { IssueText.Pair("type", mark), IssueText.Pair("count", (long)group.Count) });
                }

                var type = new TypeState(group[0], mark);
                PileTypeRow row = group[0];
                OutputKey[] all = AllRoles.Select(r => new OutputKey(Kind(r), mark)).ToArray();
                bool diameterOk = Check(Cell(PileTables.Types, row.Row, PileTables.Diameter), mark, row.Diameter,
                                        0, true, PileTables.MaxDiameter, false, all);
                // A type that gives its own cover is checked on its cell; one that takes the preferences' is checked
                // once for all of them, below.
                bool negative = row.Cover.HasValue && (!(row.Cover.Value >= 0) || double.IsInfinity(row.Cover.Value));      // or no number
                if (row.Cover.HasValue)
                {
                    type.CoverCell = Cell(PileTables.Types, row.Row, PileTables.Cover);
                    if (!CoverRange.Contains(row.Cover.Value))
                        Refuse(type.CoverCell, mark, row.Cover.Value, CoverRange, null,
                               !negative ? row.Cover.Value : _preferences.Cover >= 0 ? _preferences.Cover : (double?)null);
                }
                if (row.Cover.HasValue && !negative)
                {
                    type.Cover = row.Cover.Value;
                }
                else
                {
                    type.Cover = _preferences.Cover;
                    if (!negative) type.CoverCell = Cell(PileTables.Settings, 0, PileTables.Cover);
                    type.TakesProjectCover = true;
                }
                bool cageOk = Check(Cell(PileTables.Types, row.Row, PileTables.CageLength), mark, row.CageLength,
                                    0, true, MaxCage, false, all);
                // The bottom cover (#1304) feeds only P-05, so a refused one blocks no output. A type that gives none
                // takes the preferences', checked once for all of them, below; blank there, it is 75 mm.
                if (row.BottomCover.HasValue)
                {
                    type.BottomCover = row.BottomCover.Value;
                    type.BottomCoverCell = Cell(PileTables.Types, row.Row, PileTables.BottomCover);
                    type.BottomCoverOk = Check(type.BottomCoverCell, mark, type.BottomCover, 0, false, MaxCover, false,
                                               new OutputKey[0]);
                }
                else
                {
                    type.BottomCover = double.IsNaN(_preferences.BottomCover)
                        ? PilePreferences.DefaultBottomCover : _preferences.BottomCover;
                    type.BottomCoverCell = Cell(PileTables.Settings, 0, PileTables.BottomCover);
                    type.BottomCoverOk = true;
                }
                // The typed CSL tube count (#1132, #1488): nothing reads it yet, so a refused one blocks nothing.
                if (row.CslTubes.HasValue)
                    Check(Cell(PileTables.Types, row.Row, PileTables.CslTubes), mark, row.CslTubes.Value, 0, false,
                          PileTables.MaxCslTubes, true, new OutputKey[0]);
                // Whether it is a test pile (#1132), refused in the same way.
                CheckChoice(Cell(PileTables.Types, row.Row, PileTables.TestPile), mark, row.TestPile, Enumerable.Empty<OutputKey>());
                // Every bar line carries the type's number of piles, so a number refused gives one pile's bars and no total; a type with
                // rows in the piles table is counted from them, and the number typed for it then feeds only P-06.
                int counted;
                rows.TryGetValue(mark, out counted);
                SourceRef typedCell = Cell(PileTables.Types, row.Row, PileTables.PileCount);
                bool countOk;
                if (counted > 0)
                {
                    countOk = true;
                    type.Piles = counted;
                    if (row.Piles.HasValue && Check(typedCell, mark, row.Piles.Value, 0, false, MaxPiles, true, new OutputKey[0]))
                        type.Typed = (int)row.Piles.Value;
                }
                else
                {
                    var countRange = new ValueRange(0, false, MaxPiles, true);
                    countOk = row.Piles.HasValue && countRange.Contains(row.Piles.Value);
                    // With no pile in Piles at all, the user has not come to it yet: a count left blank is not wrong (#1915). Once
                    // it holds one, of any type or of none, this type was missed.
                    bool piles = _project.Piles.Count > 0;
                    if (!countOk)
                        Refuse(typedCell, mark, row.Piles ?? double.NaN, countRange, new OutputKey[0], null,
                               row.Piles.HasValue || piles ? IssueSeverity.Warning : IssueSeverity.Info);
                    type.Piles = countOk ? (int)row.Piles.Value : 0;
                    type.CountedAsTyped = countOk && piles && type.Piles > 0;
                }
                type.SectionOk = diameterOk;
                type.CageOk = cageOk;
                type.CountOk = countOk;
                if (!(type.SectionOk && type.CageOk)) type.Blocked.UnionWith(AllRoles);
                if (!cageOk) type.ArrangementStopped = true;     // the runs end at the cage bottom
                if (cageOk && diameterOk && row.CageLength < row.Diameter - Tol)
                {
                    Add(PileRules.CageShorterThanDiameter, IssueSeverity.Warning,
                        Cells(Cell(PileTables.Types, row.Row, PileTables.CageLength), Cell(PileTables.Types, row.Row, PileTables.Diameter)), null,
                        new[] { IssueText.Pair("type", mark), IssueText.Pair("cage", row.CageLength), IssueText.Pair("diameter", row.Diameter) });
                }
                types.Add(type);
            }

            // The preferences' bottom cover, checked once when a type takes it and it is not blank: refused, it stops
            // P-05's cage check of those types, and nothing else.
            List<TypeState> bottomInheriting = types.Where(t => !t.Row.BottomCover.HasValue).ToList();
            if (bottomInheriting.Count > 0 && !double.IsNaN(_preferences.BottomCover)
                && !Check(Cell(PileTables.Settings, 0, PileTables.BottomCover), null, _preferences.BottomCover, 0, false,
                          MaxCover, false, new OutputKey[0]))
            {
                foreach (TypeState type in bottomInheriting) type.BottomCoverOk = false;
            }

            // The preferences' cover, checked once for every type that takes it: one over its range is used as typed, and one that
            // is no cover leaves those types out.
            List<TypeState> inheriting = types.Where(t => t.TakesProjectCover).ToList();
            if (inheriting.Count > 0 && !CoverRange.Contains(_preferences.Cover))
            {
                bool usable = _preferences.Cover >= 0 && !double.IsInfinity(_preferences.Cover);
                Refuse(Cell(PileTables.Settings, 0, PileTables.Cover), null, _preferences.Cover, CoverRange,
                       usable ? null : inheriting.SelectMany(t => AllRoles.Select(r => new OutputKey(Kind(r), t.Mark))).ToArray(),
                       usable ? _preferences.Cover : (double?)null);
                foreach (TypeState type in usable ? new List<TypeState>() : inheriting)
                {
                    type.SectionOk = false;
                    type.Blocked.UnionWith(AllRoles);
                }
            }
            return types;
        }

        private void ReadZones<T>(IEnumerable<T> rows, Dictionary<string, TypeState> byMark)
            where T : PileZoneRow
        {
            foreach (T row in rows)
            {
                PileZoneRow zone = row;
                string mark = Trim(zone.Type);
                TypeState type;
                if (!byMark.TryGetValue(mark, out type))
                {
                    Add(PileRules.UnknownType, IssueSeverity.Warning, Cells(Cell(zone.Table, zone.Row, PileTables.Type)),
                        null, new[] { IssueText.Pair("type", mark) });
                    continue;
                }

                BarRole role = zone.Role;
                bool longitudinal = role == BarRole.Longitudinal;
                OutputKey[] own = Keys(type.Mark, role);
                OutputKey[] withRings = Keys(type.Mark, role, BarRole.Ring);
                // A longitudinal zone's place and count are part of the bars' arrangement.
                OutputKey[] placed = longitudinal ? ArrangementKeys(type) : own;

                bool fromOk = Check(Cell(zone.Table, zone.Row, PileTables.From), type.Mark, zone.From,
                                    0, false, MaxCage, false, placed);
                bool toOk = Check(Cell(zone.Table, zone.Row, PileTables.To), type.Mark, zone.To,
                                  fromOk ? zone.From : 0, true, MaxCage, false, placed);
                // Rings sit inside the main bars, so only a cage with no main bar size at all has none (#1839).
                bool barOk = CheckBar(zone, type.Mark, longitudinal && (type.SizesVary || type.Sizes.Count == 0) ? withRings : own);
                if (longitudinal) zone = UsableCount((LongitudinalZoneRow)zone, type.Mark);
                bool ownOk;
                var longitudinalZone = zone as LongitudinalZoneRow;
                var spiral = zone as SpiralZoneRow;
                var ring = zone as RingZoneRow;
                if (longitudinalZone != null)
                {
                    ownOk = Check(Cell(zone.Table, zone.Row, PileTables.Count), type.Mark, longitudinalZone.Count,
                                  CountRange, placed);
                }
                else if (spiral != null)
                {
                    ownOk = CheckSpacing(Cell(zone.Table, zone.Row, PileTables.Pitch), type.Mark, spiral.Pitch,
                                         barOk ? zone.Bar : 0, MaxPitch, own, type);
                }
                else
                {
                    ownOk = CheckSpacing(Cell(zone.Table, zone.Row, PileTables.Spacing), type.Mark, ring.Spacing,
                                         barOk ? zone.Bar : 0, MaxCage, own, type);
                }

                type.Zones(role).Add(zone);
                if (!(fromOk && toOk)) type.UnplacedZones.Add(zone);
                if (!(fromOk && toOk && barOk && ownOk))
                {
                    type.InvalidZones.Add(zone);
                    type.Blocked.Add(role);
                    if (longitudinal) StopArrangement(type);
                }
                if (!barOk && longitudinal && type.Sizes.Count == 0) type.Blocked.Add(BarRole.Ring);
            }
        }

        /// <summary>
        /// A zone's bar: over 0 and up to the largest, it is used, with a Warning where it is under the smallest made (#1839);
        /// any other leaves the zone's bars out.
        /// </summary>
        private bool CheckBar(PileZoneRow zone, string type, OutputKey[] blocks)
        {
            if (MadeBarRange.Contains(zone.Bar)) return true;
            bool usable = IsValidBar(zone.Bar);
            Refuse(Cell(zone.Table, zone.Row, PileTables.Bar), type, zone.Bar, MadeBarRange, usable ? null : blocks,
                   usable ? zone.Bar : (double?)null);
            return usable;
        }

        /// <summary>
        /// A longitudinal zone with a count its bars can be laid by (#1839): a count that is not whole goes up to the next one,
        /// and bars per bundle outside 1 to <see cref="PileTables.MaxBarsPerBundle"/>, or that do not divide the count, are laid
        /// single (data: used, the value taken; and for a count its bundle does not divide, field = Count, bundle; #1501).
        /// </summary>
        private LongitudinalZoneRow UsableCount(LongitudinalZoneRow zone, string type)
        {
            double count = zone.Count, bundle = zone.BarsPerBundle;
            double? raise = zone.RaiseLapBy;
            SourceRef countCell = Cell(zone.Table, zone.Row, PileTables.Count), bundleCell = Cell(zone.Table, zone.Row, PileTables.BarsPerBundle);
            if (count > 0 && count <= MaxCount && Math.Floor(count) != count)
            {
                Refuse(countCell, type, count, CountRange, null, Math.Ceiling(count));
                count = Math.Ceiling(count);
            }
            if (!double.IsNaN(bundle) && !BundleRange.Contains(bundle))
            {
                Refuse(bundleCell, type, bundle, BundleRange, null, 1);
                bundle = 1;
            }
            else if (!double.IsNaN(bundle) && CountRange.Contains(count) && count % bundle != 0)
            {
                Add(PileRules.ValueImpossible, IssueSeverity.Warning, Cells(countCell, bundleCell), null,
                    new[] { IssueText.Pair("type", type), IssueText.Pair("field", PileTables.Count), IssueText.Pair("value", zone.Count),
                            IssueText.Pair("bundle", bundle), IssueText.Pair(UsablePreferences.UsedKey, 1L) });
                bundle = 1;
            }
            if (raise.HasValue && !(raise >= 0 && raise < double.PositiveInfinity))
            {
                Refuse(Cell(zone.Table, zone.Row, PileTables.RaiseLapBy), type, raise.Value, new ValueRange(0, false, MaxCage, false), null, double.NaN);
                raise = null;
            }
            return count == zone.Count && bundle.Equals(zone.BarsPerBundle) && raise == zone.RaiseLapBy
                ? zone : new LongitudinalZoneRow(zone.Row, zone.Type, zone.From, zone.To, count, zone.Bar, bundle, raise);
        }

        /// <summary>
        /// A spiral's pitch or a ring zone's spacing: one that is not more than its bar puts the bars into each other, an Error
        /// that stops the type's drawings and leaves its bars in the schedule (#1839). Any other refused leaves the zone's bars
        /// out, and so does one under <see cref="LeastPitch"/>, whatever its bar (#1902): one over a bar thinner than that is
        /// refused for the least, which its range then gives.
        /// </summary>
        private bool CheckSpacing(SourceRef cell, string mark, double value, double bar, double max, OutputKey[] blocks, TypeState type)
        {
            bool collide = value > 0 && value <= bar, made = collide && value >= LeastPitch;
            ValueRange range = collide || bar >= LeastPitch ? new ValueRange(bar, true, max, false)
                                                            : new ValueRange(LeastPitch, false, max, false);
            if (range.Contains(value)) return true;
            if (collide) type.TurnsCollide = true;
            Refuse(cell, mark, value, range, made ? null : blocks, null, collide ? IssueSeverity.Error : IssueSeverity.Warning);
            return made;
        }

        /// <summary>
        /// Gives each pile the type it belongs to, for the shop drawing; the types were counted from the same rows
        /// (<see cref="ReadTypes"/>). P-01 and P-02 look at every row, its mark alone; P-05 at its levels.
        /// </summary>
        private List<SchedulePile> ReadPiles(Dictionary<string, TypeState> byMark)
        {
            var piles = new List<SchedulePile>();
            var groups = new Dictionary<string, List<PileRow>>(PileMarks.Comparer);
            var order = new List<string>();
            foreach (PileRow pile in _project.Piles)
            {
                string mark = Trim(pile.Mark);
                string typeMark = Trim(pile.Type);
                CheckOnKeyPlan(pile);
                if (mark.Length == 0)
                {
                    Add(PileRules.PileWithoutMark, IssueSeverity.Warning, Cells(Cell(PileTables.Piles, pile.Row, PileTables.Pile)),
                        null, new[] { IssueText.Pair("type", typeMark) });
                }
                else
                {
                    List<PileRow> group;
                    if (!groups.TryGetValue(mark, out group))
                    {
                        group = new List<PileRow>();
                        groups.Add(mark, group);
                        order.Add(mark);
                    }
                    group.Add(pile);
                }

                TypeState type;
                bool known = byMark.TryGetValue(typeMark, out type);
                piles.Add(new SchedulePile(pile, known ? type.Mark : null));
                if (known)
                {
                    if (pile.HasCoordinates) type.Coordinates++;
                }
                else
                {
                    Add(PileRules.UnknownType, IssueSeverity.Warning, Cells(Cell(PileTables.Piles, pile.Row, PileTables.Type)),
                        null,
                        new[] { IssueText.Pair("pile", mark), IssueText.Pair("type", typeMark) });
                }
                Levels(pile, mark, typeMark, known ? type : null);
                CapOf(pile, mark, known ? type : null);
            }

            foreach (string mark in order)
            {
                List<PileRow> group = groups[mark];
                if (group.Count < 2) continue;
                Add(PileRules.PileMarkRepeated, IssueSeverity.Warning,
                    group.Select(p => Cell(PileTables.Piles, p.Row, PileTables.Pile)), null,
                    new[] { IssueText.Pair("pile", mark), IssueText.Pair("count", (long)group.Count) });
            }
            return piles;
        }

        /// <summary>
        /// P-05: a toe above the cut-off reads the two levels alone; a cage whose length and bottom cover (#1304) are more
        /// than the pile reads them, the type's cage, and the cell the bottom cover came from: the type's own, or Settings'
        /// (#1304 part b; a 0 is cited too, so the engineer sees where the cage's room was set). A level left out leaves the check unmade; one given and refused (V-01) stops nothing but the check. A pile
        /// of a known type whose toe is not above its cut-off gives that type its length, for P-07.
        /// </summary>
        private void Levels(PileRow pile, string mark, string typeMark, TypeState type)
        {
            bool cutOffOk = pile.CutOff.HasValue
                            && Check(Cell(PileTables.Piles, pile.Row, PileTables.CutOff), typeMark, pile.CutOff.Value,
                                     MinLevel, false, MaxLevel, false, new OutputKey[0]);
            bool toeOk = pile.Toe.HasValue
                         && Check(Cell(PileTables.Piles, pile.Row, PileTables.Toe), typeMark, pile.Toe.Value,
                                  MinLevel, false, MaxLevel, false, new OutputKey[0]);
            bool shaft = cutOffOk && toeOk && pile.Toe.Value <= pile.CutOff.Value;
            type?.Shafts.Add(shaft ? (pile.CutOff.Value, pile.Toe.Value) : ((double, double)?)null);
            if (type != null)
            {
                type.CutOffs.Add(cutOffOk ? pile.CutOff : null);
                if (pile.CutOff.HasValue || pile.Toe.HasValue) type.HasAnyLevel = true;
                if (!pile.CutOff.HasValue || !pile.Toe.HasValue) type.MissingLevels.Add(pile);
            }
            // The working platform's level (#1132, #1488): a level's range; nothing reads it yet, so it stops nothing.
            if (pile.Platform.HasValue)
                Check(Cell(PileTables.Piles, pile.Row, PileTables.Platform), typeMark, pile.Platform.Value, MinLevel, false,
                      MaxLevel, false, new OutputKey[0]);
            if (!(cutOffOk && toeOk)) return;

            double cutOff = pile.CutOff.Value, toe = pile.Toe.Value;
            SourceRef[] levels = { Cell(PileTables.Piles, pile.Row, PileTables.CutOff), Cell(PileTables.Piles, pile.Row, PileTables.Toe) };
            if (toe > cutOff)
            {
                Add(PileRules.LevelsDoNotHoldCage, IssueSeverity.Warning, levels, null,
                    new[] { IssueText.Pair("type", type != null ? type.Mark : typeMark), IssueText.Pair("pile", mark),
                            IssueText.Pair("problem", "toe"), IssueText.Pair("cutOff", cutOff), IssueText.Pair("toe", toe) });
                return;
            }
            if (type == null) return;
            double length = (cutOff - toe) * 1000;      // mm: the length P-05 holds against the cage, and P-07 compares
            type.Lengths.Add(new PileValue(pile.Row, length));
            if (!(type.CageOk && type.BottomCoverOk)) return;
            if (type.Row.CageLength + type.BottomCover <= length + Tol) return;
            var cells = new List<SourceRef>(levels) { Cell(PileTables.Types, type.Row.Row, PileTables.CageLength) };
            cells.Add(type.BottomCoverCell);
            Add(PileRules.LevelsDoNotHoldCage, IssueSeverity.Warning, cells, null,
                new[] { IssueText.Pair("type", type.Mark), IssueText.Pair("pile", mark), IssueText.Pair("problem", "cage"),
                        IssueText.Pair("cutOff", cutOff), IssueText.Pair("toe", toe),
                        IssueText.Pair("cage", type.Row.CageLength), IssueText.Computed("length", length),
                        IssueText.Pair("bottomCover", type.BottomCover) });
        }

        // ---- Pile caps (#788) -------------------------------------------------------------------------------------

        /// <summary>
        /// V-01 on #1132's inputs in Settings (#1488): a number typed out of its range, or an option outside its choices,
        /// is refused on its cell. Nothing reads them yet, so a refused one stops nothing; a blank number is not checked,
        /// and takes its default. Returned: each value as the schedule hands it on, a refused one as null.
        /// </summary>
        private CheckedInputs CheckInputs()
        {
            PilePreferences p = _preferences;
            Chosen(PileTables.CageSections, p.CageSections);
            Chosen(PileTables.LapSections, p.LapSections);
            return new CheckedInputs(
                cslTubeDiameter: Typed(PileTables.CslTubeDiameter, p.CslTubeDiameter, p.CslTubeDiameterOrDefault, MinCslTube, MaxCslTube),
                cslAboveCutOff: Typed(PileTables.CslAboveCutOff, p.CslAboveCutOff, p.CslAboveCutOffOrDefault, 0, MaxCslAbove),
                spacerFewest: (int?)Typed(PileTables.SpacerFewest, p.SpacerFewest, p.SpacerFewestOrDefault, 1, MaxSpacerFewest, whole: true),
                spacerSpacing: Typed(PileTables.SpacerSpacing, p.SpacerSpacing, p.SpacerSpacingOrDefault, MinSpacerSpacing, MaxSpacerSpacing),
                overCasting: Typed(PileTables.OverCasting, p.OverCasting, p.OverCastingOrDefault, 0, MaxOverCasting),
                positionTolerance: Typed(PileTables.PositionTolerance, p.PositionTolerance, p.PositionToleranceOrDefault, 0, MaxPositionTolerance),
                verticalityTolerance: Typed(PileTables.VerticalityTolerance, p.VerticalityTolerance, p.VerticalityToleranceOrDefault,
                                            MinVerticality, MaxVerticality),
                testPileTitle: Chosen(PileTables.TestPileTitle, p.TestPileTitle),
                settingOutPiles: Chosen(PileTables.SettingOutPiles, p.SettingOutPiles),
                coordinateGrid: Chosen(PileTables.CoordinateGrid, p.CoordinateGrid),
                zoneLengths: Chosen(PileTables.ZoneLengths, p.ZoneLengths),
                varyingLevels: Chosen(PileTables.VaryingLevels, p.VaryingLevels));
        }

        /// <summary>
        /// V-01 on a Settings number that stops nothing: a blank, NaN, is left unchecked and takes its default; a refused one
        /// gives null.
        /// </summary>
        private double? Typed(string column, double value, double valueOrDefault, double min, double max, bool whole = false)
        {
            bool ok = double.IsNaN(value)
                      || Check(Cell(PileTables.Settings, 0, column), null, value, min, false, max, whole, new OutputKey[0]);
            return ok ? valueOrDefault : (double?)null;
        }

        /// <summary>V-01 on a Settings option that stops nothing; a refused one gives null.</summary>
        private T? Chosen<T>(string column, T value) where T : struct, Enum
        {
            return CheckOption(column, value, Enumerable.Empty<OutputKey>()) ? value : (T?)null;
        }

        /// <summary>
        /// The pile caps table: a row with no name is left out (C-01); rows that share a name are warned once (C-02), and
        /// the first counts. Each named row's thickness is checked (V-01), stopping nothing; a refused one gives its cap none.
        /// </summary>
        private void ReadCaps()
        {
            var groups = new Dictionary<string, List<PileCapRow>>(PileMarks.Comparer);
            var order = new List<string>();
            foreach (PileCapRow row in _project.Caps)
            {
                string name = Trim(row.Cap);
                if (name.Length == 0)
                {
                    Add(PileRules.CapWithoutName, IssueSeverity.Warning, Cells(Cell(PileTables.Caps, row.Row, PileTables.Cap)), null, null);
                    continue;
                }
                bool thicknessOk = Check(Cell(PileTables.Caps, row.Row, PileTables.Thickness), null, row.Thickness,
                                         0, true, PileTables.MaxCapThickness, false, new OutputKey[0]);
                List<PileCapRow> group;
                if (!groups.TryGetValue(name, out group))
                {
                    group = new List<PileCapRow>();
                    groups.Add(name, group);
                    order.Add(name);
                    _caps.Add(name, thicknessOk ? row.Thickness : (double?)null);
                }
                group.Add(row);
            }

            foreach (string name in order)
            {
                List<PileCapRow> group = groups[name];
                if (group.Count < 2) continue;
                Add(PileRules.CapNameRepeated, IssueSeverity.Warning, group.Select(r => Cell(PileTables.Caps, r.Row, PileTables.Cap)),
                    null, new[] { IssueText.Pair("cap", name), IssueText.Pair("count", (long)group.Count) });
            }
        }

        /// <summary>
        /// The cap a pile stands under: none when its Cap is blank; a name the table lacks is warned (C-03). A pile of a known
        /// type under a cap with a thickness gives that type the thickness, for C-04 and its cap.
        /// </summary>
        private void CapOf(PileRow pile, string mark, TypeState type)
        {
            string name = Trim(pile.Cap);
            if (name.Length == 0) return;
            double? thickness;
            if (!_caps.TryGetValue(name, out thickness))
            {
                Add(PileRules.UnknownCap, IssueSeverity.Warning, Cells(Cell(PileTables.Piles, pile.Row, PileTables.Cap)), null,
                    new[] { IssueText.Pair("pile", mark), IssueText.Pair("cap", name) });
                return;
            }
            if (type != null && thickness.HasValue) type.Caps.Add(new PileValue(pile.Row, thickness.Value));
        }

        /// <summary>
        /// The type's cap (#788): its piles' thicknesses grouped as P-07 groups lengths, from the thinnest, each kind the
        /// thinnest of it; more than one kind is warned (C-04). The cap drawn is the kind with the most piles, and of two as
        /// common the one whose first pile comes first. None when no pile has a thickness, or the embedment was refused.
        /// </summary>
        private PileTypeCap Cap(TypeState type)
        {
            List<List<PileValue>> kinds = Kinds(type.Caps);
            if (kinds.Count == 0) return null;

            List<PileValue> drawn = kinds.OrderByDescending(k => k.Count).ThenBy(k => k.Min(p => p.Row)).First();
            if (kinds.Count > 1)
            {
                var data = KindsData(type, "thicknesses", "thickness", kinds);
                data.Add(IssueText.Computed("drawn", drawn[0].Value));
                Add(PileRules.CapThicknessesDiffer, IssueSeverity.Warning,
                    kinds.SelectMany(k => k.OrderBy(p => p.Row).Select(p => Cell(PileTables.Piles, p.Row, PileTables.Cap))), null,
                    data);
            }
            return new PileTypeCap(drawn[0].Value, double.IsNaN(_preferences.Embedment) ? 0 : _preferences.Embedment);
        }

        /// <summary>
        /// The cut-off level all of a type's piles share, m: null when it has none, one is blank or refused, or two differ at
        /// all (the owner's «Real levels», #788 issuecomment-7864135860: a type whose piles differ is drawn with depths).
        /// </summary>
        private static double? SharedCutOff(List<double?> cutOffs)
        {
            if (cutOffs.Count == 0 || cutOffs.Any(c => !c.HasValue)) return null;
            return cutOffs.All(c => c.Value == cutOffs[0].Value) ? cutOffs[0] : null;
        }

        /// <summary>
        /// The type's toes, the shaft below its cage and its bottom cover, on its schedule (#1523): no toes and no shaft where it
        /// has no pile, or one without two accepted levels; no shaft where its cage's length is refused.
        /// </summary>
        private PileTypeSchedule WithToes(PileTypeSchedule schedule, TypeState type)
        {
            // Refused by V-01, they are drawn as the default.
            schedule.VaryingLevels = Enum.IsDefined(typeof(VaryingLevels), _preferences.VaryingLevels) ? _preferences.VaryingLevels : VaryingLevels.HighestToLowest;
            schedule.CageSections = _preferences.CageSections == CageSections.SameSteelOnce
                ? CageSections.SameSteelOnce : CageSections.EveryCage;
            schedule.ZoneLengths = Enum.IsDefined(typeof(ZoneLengths), _preferences.ZoneLengths) ? _preferences.ZoneLengths : ZoneLengths.BesideTheLine;
            schedule.BottomCover = type.BottomCoverOk ? type.BottomCover : (double?)null;
            if (type.CutOffs.Count > 0 && type.CutOffs.All(c => c.HasValue)) schedule.CutOffs = Range(type.CutOffs.Select(c => c.Value));
            if (type.Shafts.Count == 0 || type.Shafts.Any(s => !s.HasValue)) return schedule;
            schedule.Toe = Range(type.Shafts.Select(s => s.Value.Toe));
            schedule.ToeDepths = Range(type.Shafts.Select(s => s.Value.CutOff - s.Value.Toe));
            if (type.CageOk)
                schedule.BelowCage = Range(type.Shafts.Select(s => Math.Max(0, (s.Value.CutOff - s.Value.Toe) * 1000 - type.Row.CageLength)));
            return schedule;
        }

        // The least and the most of some levels or lengths: one value where they are within the tolerance, which two equal
        // lengths between different levels can differ by in their last digits.
        private static PileRange Range(IEnumerable<double> values)
        {
            List<double> all = values.ToList();
            double least = all.Min(), most = all.Max();
            return new PileRange(least, most - least <= Tol ? least : most);
        }

        /// <summary>
        /// P-07: the type's pile lengths, from the shortest; a length within the tolerance of the shortest of its kind is
        /// that kind, and each kind's piles are cited in the order of their rows, which lengths a hair apart could
        /// otherwise reorder. Sorting the n lengths costs n log n, and each is then placed once.
        /// </summary>
        private void LengthsDiffer(TypeState type)
        {
            List<List<PileValue>> kinds = Kinds(type.Lengths);
            if (kinds.Count < 2) return;

            Add(PileRules.PileLengthsDiffer, IssueSeverity.Warning,
                kinds.SelectMany(k => k.OrderBy(p => p.Row).SelectMany(p => new[]
                {
                    Cell(PileTables.Piles, p.Row, PileTables.CutOff), Cell(PileTables.Piles, p.Row, PileTables.Toe),
                })), null, KindsData(type, "lengths", "length", kinds));
        }

        /// <summary>
        /// The kinds of a type's per-pile values (P-07's lengths, C-04's cap thicknesses): from the smallest, a value within
        /// the tolerance of the first, smallest, of the current kind is that kind; any other starts the next kind.
        /// </summary>
        private static List<List<PileValue>> Kinds(IEnumerable<PileValue> values)
        {
            var kinds = new List<List<PileValue>>();
            foreach (PileValue pile in values.OrderBy(v => v.Value))
            {
                if (kinds.Count > 0 && pile.Value - kinds[kinds.Count - 1][0].Value <= Tol) kinds[kinds.Count - 1].Add(pile);
                else kinds.Add(new List<PileValue> { pile });
            }
            return kinds;
        }

        /// <summary>
        /// The data of P-07 and C-04: the type, the number of kinds under <paramref name="countKey"/>, then each kind from
        /// the smallest as <paramref name="valueKey"/>N, its first value, and pilesN, its number of piles.
        /// </summary>
        private static List<KeyValuePair<string, string>> KindsData(TypeState type, string countKey, string valueKey,
                                                                    List<List<PileValue>> kinds)
        {
            var data = new List<KeyValuePair<string, string>>
            {
                IssueText.Pair("type", type.Mark), IssueText.Pair(countKey, (long)kinds.Count),
            };
            for (int i = 0; i < kinds.Count; i++)
            {
                data.Add(IssueText.Computed(valueKey + IssueText.Integer(i + 1), kinds[i][0].Value));
                data.Add(IssueText.Pair("piles" + IssueText.Integer(i + 1), (long)kinds[i].Count));
            }
            return data;
        }

        // ---- One pile type -------------------------------------------------------------------------------------

        /// <summary>
        /// One type's checks, then the bars of every bar type no Error stopped. Each check is made whenever the values it
        /// reads are valid, whatever else is stopped (owner ruling R4: an Error stops only what it feeds).
        /// </summary>
        private PileTypeSchedule Schedule(TypeState type)
        {
            PileTypeRow row = type.Row;
            if (type.CountOk && type.Piles == 0)
            {
                Add(PileRules.TypeWithoutPiles, IssueSeverity.Warning, Cells(Cell(PileTables.Types, row.Row, PileTables.PileCount)),
                    null, new[] { IssueText.Pair("type", type.Mark) });
            }
            if (type.CountOk && type.Coordinates > 0 && type.Coordinates != type.Piles)
            {
                Add(PileRules.PileCountDiffers, IssueSeverity.Warning, Cells(Cell(PileTables.Types, row.Row, PileTables.PileCount)),
                    null, new[] { IssueText.Pair("type", type.Mark), IssueText.Pair("count", (long)type.Piles),
                                  IssueText.Pair("coordinates", (long)type.Coordinates) });
            }
            if (type.Typed.HasValue && type.Typed.Value != type.Piles)
            {
                Add(PileRules.TypedCountDiffers, IssueSeverity.Warning, Cells(Cell(PileTables.Types, row.Row, PileTables.PileCount)),
                    null, new[] { IssueText.Pair("type", type.Mark), IssueText.Pair("count", (long)type.Typed.Value),
                                  IssueText.Pair("piles", (long)type.Piles) });
            }
            if (type.CountedAsTyped)
            {
                Add(PileRules.CountedAsTyped, IssueSeverity.Info, Cells(Cell(PileTables.Types, row.Row, PileTables.PileCount)),
                    null, new[] { IssueText.Pair("type", type.Mark), IssueText.Pair("count", (long)type.Piles) });
            }
            // Levels are optional until one is entered for this type.
            if (type.HasAnyLevel && type.MissingLevels.Count > 0)
            {
                var cells = new List<SourceRef>();
                foreach (PileRow pile in type.MissingLevels)
                {
                    if (!pile.CutOff.HasValue) cells.Add(Cell(PileTables.Piles, pile.Row, PileTables.CutOff));
                    if (!pile.Toe.HasValue) cells.Add(Cell(PileTables.Piles, pile.Row, PileTables.Toe));
                }
                Add(PileRules.MissingPileLevels, IssueSeverity.Warning, cells, null,
                    new[] { IssueText.Pair("type", type.Mark), IssueText.Pair("count", (long)type.MissingLevels.Count),
                            IssueText.Pair("piles", (long)type.Shafts.Count),
                            IssueText.Pair("cutOffs", (long)type.MissingLevels.Count(p => !p.CutOff.HasValue)),
                            IssueText.Pair("toes", (long)type.MissingLevels.Count(p => !p.Toe.HasValue)) });
            }
            LengthsDiffer(type);
            PileTypeCap cap = Cap(type);
            PlaceLastTransverse(type, type.Zones(BarRole.Spiral).Concat(type.Zones(BarRole.Ring)));

            // Each bar type's zones, sorted. Z-01 reads only where each zone starts and ends, so it is checked unless a From or
            // a To was refused.
            var sorted = new Dictionary<BarRole, List<PileZoneRow>>();
            foreach (BarRole role in AllRoles)
            {
                List<PileZoneRow> zones = Sorted(type.Zones(role));
                sorted[role] = zones;
                if (zones.Count == 0)
                {
                    if (role != BarRole.Ring)
                    {
                        // With no spiral the main bars stand as if its bar were 0, and the rings with them (#1839).
                        bool main = role == BarRole.Longitudinal;
                        // A type with no zones in any table is not finished yet, not wrong (#1886).
                        bool started = AllRoles.Any(r => type.Zones(r).Count > 0);
                        Add(PileRules.NoZones, started ? IssueSeverity.Warning : IssueSeverity.Info, Cells(Cell(PileTables.Types, row.Row, PileTables.Type)),
                            main ? Keys(type.Mark, role, BarRole.Ring) : Keys(type.Mark, role),
                            new[] { IssueText.Pair("type", type.Mark), IssueText.Pair("role", RoleName(role)) });
                        type.Blocked.Add(role);
                        if (main) type.Blocked.Add(BarRole.Ring);
                        if (main) type.ArrangementStopped = true;
                    }
                    continue;
                }
                if (type.HasUnplacedZone(role)) continue;
                TooShallow(type, role, zones);
                if (Covers(type, role, zones)) continue;
                if (role == BarRole.Longitudinal) StopByError(type);
                else type.Blocked.Add(role);
            }

            List<PileZoneRow> typed = sorted[BarRole.Longitudinal];
            List<PileZoneRow> entered = type.ArrangementStopped ? typed : FilledSizes(typed);
            var through = new HashSet<(int Zone, int Line)>();
            List<PileZoneRow> spiralZones = sorted[BarRole.Spiral];
            List<PileZoneRow> ringZones = sorted[BarRole.Ring];
            double dsMax = spiralZones.Select(z => z.Bar).Where(IsValidBar).DefaultIfEmpty(0).Max();
            double inner = row.Diameter - 2 * type.Cover - 2 * dsMax;
            _threes = BundlesOfThree(entered);
            _raises = new double[0];
            var projections = type.ArrangementStopped ? null : HeadProjections(entered, inner, type.Cover);
            List<PileZoneRow> longZones = entered;
            if (!type.ArrangementStopped)
            {
                longZones = ContinuedZones(entered, through, projections, out bool headLap);
                ReportContinuations(type, typed, longZones);
                if (longZones != entered) _threes = BundlesOfThree(longZones);
                _raises = Raises(type, entered, through);
                bool raisedToHead = Enumerable.Range(0, _raises.Length).Any(i => _raises[i] > 0 && entered[i].To - _raises[i] <= Tol);
                if (double.IsNaN(_preferences.Projection) && (headLap || longZones != entered || raisedToHead))
                    projections = HeadProjections(entered, inner, type.Cover, headLap);
            }
            type.Laid = longZones;
            bool changedPlaces = BundleChanges(type, longZones);

            // Laps shorter than the minimum with a zone's bar (K-03), before the arrangement, which the longitudinal lap shapes.
            LapMinimum(type, BarRole.Longitudinal, longZones);
            LapMinimum(type, BarRole.Spiral, spiralZones);
            BundleLapShort(type, longZones);

            // Laps a run cannot be cut with, and bundles whose laps cannot be staggered, before the bars are laid.
            var replacement = LapCheck(type, BarRole.Longitudinal, longZones);
            LapCheck(type, BarRole.Spiral, spiralZones);
            _level = new HashSet<double>(UnstaggeredZones(longZones).Select(z => z.Bar));

            // The section: the spiral's inside diameter needs the pile's diameter and cover and the largest spiral bar; the
            // cage fits when the largest longitudinal bar has room inside it.
            // A bar size left out counts as none: the others are laid without it (#1839).
            bool spiralKnown = type.SectionOk;
            bool longKnown = longZones.Any(z => IsValidBar(z.Bar));
            double dlMax = longKnown ? longZones.Select(z => z.Bar).Where(IsValidBar).Max() : double.NaN;
            bool cageFits = false, noRoom = false;

            // Room inside the pile.
            if (spiralKnown)
            {
                double room = longKnown ? inner - 2 * dlMax : inner;
                if (room <= 0)
                {
                    noRoom = true;
                    Add(PileRules.NoRoom, IssueSeverity.Error,
                        Cells(Cell(PileTables.Types, row.Row, PileTables.Diameter), type.CoverCell),
                        Keys(type.Mark, AllRoles),
                        new[] { IssueText.Pair("type", type.Mark), IssueText.Pair("part", "cage"), IssueText.Pair("room", room) });
                    type.Blocked.UnionWith(AllRoles);
                }
                else
                {
                    cageFits = longKnown;
                }
            }

            // The longitudinal bars' arrangement, where no Error stopped it: the bars are cut from it, S-01 finds its laps, and
            // where the bar size changes the rings read it.
            var outside = new List<Move>();
            Arrangement arrangement = type.ArrangementStopped ? null : LongitudinalRuns(type, entered, through, projections, outside);
            // Cut from the bottom, the short bar on top can lap at the cut-off itself: the bars there are then closer than single
            // ones, and a blank projection is the longer length (HeadProjections). The laps stand where they are, counted from the foot.
            if (FromBottom && arrangement != null && double.IsNaN(_preferences.Projection) && LapsAtHead(arrangement))
            {
                projections = HeadProjections(entered, inner, type.Cover, true);
                outside.Clear();
                arrangement = LongitudinalRuns(type, entered, through, projections, outside);
            }
            if (!_suggest) _priced = arrangement;
            var layout = new CageLayout();
            var clear = ClearSpacings(type, cageFits ? longZones : Enumerable.Empty<PileZoneRow>(), inner);
            List<LapStretch> lapStretches = arrangement == null ? null
                : LapStretches(arrangement, inner, layout, clear, changedPlaces);
            foreach (LongitudinalZoneRow zone in longZones)
            {
                if (BarsPerBundle(zone) != 1 || !clear.TryGetValue(zone, out var spaced)) continue;
                double gap = layout.MinimumChord(zone.From, (int)zone.Count, inner - zone.Bar) - zone.Bar;
                if (gap <= spaced.Gap + Tol) clear[zone] = (gap, zone.From, zone.To, (int)zone.Count);
            }

            // The longitudinal bar each ring sits inside: the one size, or, where the size changes, the largest bar present
            // where the ring sits, which the bars' arrangement gives (#231 issuecomment-7517656844, decision 4).
            Profile sizes = null;
            if (cageFits)
            {
                if (!type.SizesVary) sizes = Profile.Uniform(dlMax);
                else if (arrangement != null) sizes = Profile.Of(arrangement.Groups);
            }
            Dictionary<PileZoneRow, List<double>> ringsAsTyped = RingPositions(ringZones, type, out _, asTyped: true);
            Dictionary<PileZoneRow, List<double>> rings = RingPositions(ringZones, type, out PileZoneRow endLeftOut);
            var ringsLeftOut = new HashSet<PileZoneRow>();     // the ring zones with no room (F-01): the others are made
            if (sizes != null)
            {
                foreach (PileZoneRow zone in ringZones)
                {
                    List<double> under;
                    if (!type.SizesVary)
                        under = IsValidBar(zone.Bar) ? new List<double> { dlMax } : null;
                    else
                        under = rings.ContainsKey(zone) ? sizes.Pieces(zone, rings[zone]).Select(s => s.Bar).ToList() : null;
                    if (under == null || under.Count == 0) continue;
                    double ringRoom = RingCentre(inner, under.Max(), zone.Bar);
                    if (ringRoom > 0) continue;
                    ringsLeftOut.Add(zone);
                    Add(PileRules.NoRoom, IssueSeverity.Warning, Cells(Cell(PileTables.Rings, zone.Row, PileTables.Bar)), null,
                        new[] { IssueText.Pair("type", type.Mark), IssueText.Pair("part", "ring"),
                                IssueText.Pair("room", ringRoom) });
                }
            }

            bool collide = type.TurnsCollide || clear.Values.Any(c => c.Gap <= Tol) || cageFits && lapStretches != null && lapStretches.Any(l => l.Real <= Tol);
            type.BarsCollide = collide;

            // The spacing of the longitudinal bars: in each zone whose values are valid, and, where the arrangement is known,
            // at each lap, with every bar there.
            if (cageFits)
            {
                SpacingCheck(type, longZones, clear);
                if (lapStretches != null) LapSpacingCheck(type, longZones, lapStretches, LevelJoints(arrangement));
            }

            // The bars of every bar type no Error stopped, in mark order. The spiral's give each spiral zone's turns and length.
            var bars = new List<Pending>();
            var helices = new Dictionary<PileZoneRow, SpiralHelix>();
            if (!type.IsBlocked(BarRole.Longitudinal))
            {
                bars.AddRange(LongitudinalBars(arrangement.Groups));
                OutsideZones(type, outside);
                foreach (ShortLap lap in arrangement.ShortLaps)
                    Add(PileRules.ShortSizeLap, IssueSeverity.Warning, Cells(Cell(lap.Zone.Table, lap.Zone.Row, PileTables.To)), null,
                        new[] { IssueText.Pair("type", type.Mark), IssueText.Pair("to", lap.Change), IssueText.Pair("reason", lap.Reason),
                                IssueText.Pair("count", (long)lap.Count), IssueText.Computed("used", lap.Used), IssueText.Computed("lap", lap.Lap) });
            }
            if (!type.IsBlocked(BarRole.Spiral))
                bars.AddRange(SpiralBars(type, spiralZones, inner, helices, arrangement == null ? new List<Piece>() : arrangement.Cages));
            if (!type.IsBlocked(BarRole.Ring))
            {
                var madeZones = ringZones.Where(z => !ringsLeftOut.Contains(z)).ToList();
                bars.AddRange(RingBars(type, madeZones, rings, inner, sizes));
                RingFindings(type, madeZones.Where(z => rings.ContainsKey(z) && rings[z].Count > 0).ToList(), rings);
                if (endLeftOut != null && madeZones.Contains(endLeftOut)) CageEndFinding(type, (RingZoneRow)endLeftOut, rings[endLeftOut]);
                EmptyRingZones(type, ringZones, rings, ringsAsTyped);
            }
            EndsAboveToe(type, type.IsBlocked(BarRole.Spiral) ? new List<PileZoneRow>() : spiralZones,
                         type.IsBlocked(BarRole.Ring) ? new List<PileZoneRow>() : ringZones.Where(z => !ringsLeftOut.Contains(z)), rings, ringsAsTyped);

            if (_preferences.TransverseBelowHead == false)
            {
                // Only what starts there: with the top zone's rings left out for lack of room (F-01), the next zone's start lower.
                bool AtHead(BarRole role) => bars.Any(b => b.Role == role && b.From < Tol);
                // A ring left out at the cage's end lets the first one down from there (#298).
                bool spiral = AtHead(BarRole.Spiral), ring = AtHead(BarRole.Ring) && rings.Any(r => !ringsLeftOut.Contains(r.Key) && r.Value.Any(at => at < Tol));
                if (spiral || ring)
                    Add(PileRules.TransverseAtHead, IssueSeverity.Warning, Cells(Cell(PileTables.Settings, 0, PileTables.TransverseBelowHead)), null,
                        new[] { IssueText.Pair("type", type.Mark), IssueText.Pair("part", spiral && ring ? "both" : spiral ? "spiral" : "rings"),
                                IssueText.Pair("first", PilePreferences.FirstTransverseBelowHead) });
            }

            if (_preferences.SpiralIntoCap) CapTies(type, bars, helices, inner);

            var schedule = new List<ScheduleBar>();
            var placements = new List<BarPlacement>();      // placements[i] is of bars[i] (#1459)
            var made = new Dictionary<PileZoneRow, List<BarPlacement>>();     // each spiral and ring zone's, in placement order (#1532)
            Dictionary<Group, int> runs = RunsOf(bars);
            var byCut = new Dictionary<Pending, ScheduleBar>();
            foreach (var group in bars.GroupBy(b => (b.Role, b.Shape, b.Bar, b.Length, b.A, b.B, b.InCap)))
            {
                Pending first = group.First();
                var bar = new ScheduleBar(PileMarks.BarMark(type.Mark, schedule.Count + 1), type.Mark, first.Role, first.Shape,
                                          _preferences.BarShapeReference, first.Bar, first.Length, group.Sum(b => b.PerPile),
                                          type.Piles, first.A, first.B, first.C);
                schedule.Add(bar);
                foreach (Pending cut in group) byCut.Add(cut, bar);
            }
            foreach (Pending p in bars)
            {
                ScheduleBar bar = byCut[p];
                var placement = new BarPlacement(bar, p.PerPile, p.From, p.To, p.Group == null ? (int?)null : runs[p.Group], p.Zone, p.InCap);
                placements.Add(placement);
                if (p.Zone == null) continue;
                if (!made.TryGetValue(p.Zone, out List<BarPlacement> own)) made.Add(p.Zone, own = new List<BarPlacement>());
                own.Add(placement);
            }
            List<CageLine> cageLines = new List<CageLine>();
            if (!type.IsBlocked(BarRole.Longitudinal))
            {
                Dictionary<Group, List<BarPlacement>> barsOf = BarsOf(bars, placements);
                cageLines = CageLines(arrangement, barsOf, runs);
                if (replacement.HasValue) ReportReplacedLaps(replacement.Value, cageLines);
                CheckBundleStagger(type, longZones, cageLines, arrangement.Cages);
                if (double.IsNaN(_preferences.Projection)) ProjectionNotice(type, cageLines, cap);
                else BarsPastCap(type, cageLines, cap);
                CuttingNotices(type, arrangement, barsOf, entered, placements.Sum(p => p.Bar.KgEach * p.PerPile));
                CageFindings(type, arrangement.Cages);
                LevelBundles(type, arrangement, longZones);
            }
            List<CageLap> cageLaps = type.IsBlocked(BarRole.Longitudinal)
                ? new List<CageLap>()
                : lapStretches.Select(s => new CageLap(s.From, s.To, s.TightestFrom, s.TightestTo,
                    _preferences.LapSections == LapSections.EveryLap
                        ? arrangement.Cages.Skip(1).Any(c => c.From >= s.From - Tol && c.From < s.To)
                        : _preferences.LapSections == LapSections.WhereNeeded && (s.ChangesPlaces || s.Warns(_preferences.LapMinimumSpacing)))).ToList();
            var cageRings = new List<CageRing>();
            for (int i = 0; i < bars.Count; i++)
            {
                if (bars[i].Levels == null) continue;
                foreach (double at in bars[i].Levels)
                    cageRings.Add(new CageRing(placements[i], at, bars[i].Bar, bars[i].Centre));
            }
            if (_preferences.SpiralIntoCap) cageRings.Sort((a, b) => a.At.CompareTo(b.At));
            CheckZoneTotals(type, sorted, placements, cageRings);

            // Every zone row with its results (#1422) and the bars it made (#1532); a bar type an Error stopped
            // has none: its zones' lists are null, and a zone that made no bar has an empty list.
            bool longitudinalOk = !type.IsBlocked(BarRole.Longitudinal);
            List<BarPlacement> MadeBy(PileZoneRow zone, BarRole role) =>
                type.IsBlocked(role) ? null : made.TryGetValue(zone, out List<BarPlacement> listed) ? listed : new List<BarPlacement>();
            IEnumerable<CageZone> zoneResults =
                longZones.Cast<LongitudinalZoneRow>().Select(z => new CageZone(z,
                    longitudinalOk && clear.ContainsKey(z) ? clear[z].Gap : (double?)null, null, null, null,
                    barCircle: longitudinalOk && cageFits ? inner - z.Bar : (double?)null,
                    steelArea: longitudinalOk ? z.Count * Math.PI * z.Bar * z.Bar / 4 : (double?)null))
                         .Concat(spiralZones.Select(z => helices.TryGetValue(z, out SpiralHelix helix)
                                                             ? new CageZone(z, null, helix.Turns, helix.Length, MadeBy(z, BarRole.Spiral),
                                                                            helix.Top, helix.Toe, helix.Lap, helix.Stretches)
                                                             : new CageZone(z, null, null, null, MadeBy(z, BarRole.Spiral))))
                         .Concat(ringZones.Select(z => new CageZone(z, null, null, null, MadeBy(z, BarRole.Ring))));
            // A ring's lap in bar diameters takes no size (PilePreferences.LapInBars): the typed lap, or the code's.
            var result = new PileTypeSchedule(row, type.Mark, _preferences.BarShapeReference, type.Piles, type.Cover,
                                        _preferences.LapInBars(BarRole.Ring, double.NaN), schedule, placements, type.Blocked,
                                        spiralKnown && !noRoom ? inner : (double?)null, cageLines, cageLaps,
                                        type.IsBlocked(BarRole.Longitudinal) ? new PileCage[0] : arrangement.Cages.Select(c => new PileCage(c.From, c.To)),
                                        cageRings,
                                        longZones.Cast<LongitudinalZoneRow>(), spiralZones.Cast<SpiralZoneRow>(),
                                        ringZones.Cast<RingZoneRow>(), zoneResults, cap, SharedCutOff(type.CutOffs), collide || noRoom,
                                        !type.CageOk || _issues.Any(i => i.Severity == IssueSeverity.Error && i.Blocks.Any(k => IsBarsOf(k, type.Mark))), layout);
            if (!type.IsBlocked(BarRole.Ring))
                result.RingZonesLeftOut = ringsLeftOut.Cast<RingZoneRow>().OrderBy(z => z.From).ToList().AsReadOnly();
            return WithToes(result, type);
        }

        /// <summary>
        /// K-11 where a blank limit, read as the stock length, splits a cage, and K-12 where a cage is longer than the limit
        /// (#1222). K-11 gives the length of the last two cages as one where the last is half lap or more, as K-04 measures.
        /// </summary>
        private void CageFindings(TypeState type, List<Piece> cages)
        {
            double limit = _preferences.CageLimit;
            bool blank = double.IsNaN(_preferences.MaxLiftedCageLength);
            SourceRef cage = Cell(PileTables.Types, type.Row.Row, PileTables.CageLength);
            SourceRef limited = Cell(PileTables.Settings, 0, blank ? PileTables.StockLength : PileTables.MaxLiftedCageLength);
            if (blank && cages.Count > 1)
            {
                var data = new List<KeyValuePair<string, string>>
                {
                    IssueText.Pair(CageKeys.Type, type.Mark), IssueText.Pair(CageKeys.Limit, limit),
                    IssueText.Pair(CageKeys.Cages, (long)cages.Count),
                };
                Piece above = cages[FromBottom ? 0 : cages.Count - 2], last = cages[FromBottom ? 1 : cages.Count - 1];
                // The short one is at the end the full stock bars do not start from.
                Piece small = FromBottom ? above : last;
                if (2 * (above.To - last.From) >= small.To - small.From - Tol)
                {
                    data.Add(IssueText.Pair(CageKeys.Whole, last.To - above.From));
                    if (FromBottom) data.Add(IssueText.Pair(CageKeys.Short, "first"));
                }
                for (int i = 0; i < cages.Count; i++)
                {
                    string n = (i + 1).ToString(CultureInfo.InvariantCulture);
                    data.Add(IssueText.Pair(CageKeys.From + n, cages[i].From));
                    data.Add(IssueText.Pair(CageKeys.To + n, cages[i].To));
                }
                Add(PileRules.CageSplitByStock, IssueSeverity.Info, Cells(cage, limited), null, data);
            }
            foreach (Piece over in cages.Where(c => c.To - c.From > limit + Tol))
                Add(PileRules.CageOverLimit, IssueSeverity.Warning, Cells(cage, limited), null,
                    new[] { IssueText.Pair(CageKeys.Type, type.Mark), IssueText.Pair(CageKeys.Length, over.To - over.From),
                            IssueText.Pair(CageKeys.Limit, limit), IssueText.Pair(CageKeys.From, over.From),
                            IssueText.Pair(CageKeys.To, over.To) });
        }

        /// <summary>
        /// Each cage joint where two or more bars of one place go on past it, and so lap level (#1222), top down: how many at
        /// the most, and where that lap runs.
        /// </summary>
        private List<(int Bars, double From, double To)> LevelJoints(Arrangement arrangement)
        {
            var joints = new List<(int Bars, double From, double To)>();
            List<Piece> cages = arrangement.Cages.Select(Turn).ToList();
            if (FromBottom) cages.Reverse();
            if (cages.Count < 2) return joints;
            List<List<(Piece Bar, int Place)>> lines = arrangement.Lines.Select(line => Enumerable.Range(0, line.Runs.Count)
                .SelectMany(r => PiecesOf(line, r).Select(bar => (Turn(bar), line.Places[r]))).ToList()).ToList();
            foreach (Piece cage in cages.Take(cages.Count - 1))
            {
                double foot = cage.To;
                var places = new Dictionary<int, List<double>>();       // the tops of the bars that go on, at each place
                foreach (List<(Piece Bar, int Place)> cut in lines)
                {
                    List<(Piece Bar, int Place)> ending = cut.Where(x => Math.Abs(x.Bar.To - foot) <= Tol).ToList();
                    List<double> on = cut.Where(x => x.Bar.From < foot - Tol && x.Bar.To > foot + Tol).Select(x => x.Bar.From).ToList();
                    if (ending.Count == 0 || on.Count == 0) continue;
                    if (!places.TryGetValue(ending[0].Place, out List<double> tops)) places.Add(ending[0].Place, tops = new List<double>());
                    tops.Add(on.Min());
                }
                List<List<double>> level = places.Values.Where(tops => tops.Count > 1).ToList();
                if (level.Count > 0) joints.Add((level.Max(tops => tops.Count), level.Min(tops => tops.Min()), foot));
            }
            if (FromBottom) joints = Enumerable.Reverse(joints).Select(j => (j.Bars, 0 - j.To, 0 - j.From)).ToList();
            return joints;
        }

        /// <summary>
        /// K-15 (#1222): the bars of a bundle lap level at a cage joint, where two or more of one place go on past it (the
        /// owner: at one place, with a warning). A bundle whose other bars end at the joint has one lap there, and no K-15.
        /// </summary>
        private void LevelBundles(TypeState type, Arrangement arrangement, List<PileZoneRow> zones)
        {
            List<(int Bars, double From, double To)> joints = LevelJoints(arrangement);
            if (joints.Count == 0) return;
            var data = new List<KeyValuePair<string, string>>
            {
                IssueText.Pair(CageKeys.Type, type.Mark), IssueText.Pair(CageKeys.Bundle, (long)joints.Max(j => j.Bars)),
                IssueText.Pair(CageKeys.Joints, (long)joints.Count),
            };
            for (int i = 0; i < joints.Count; i++)
            {
                string n = (i + 1).ToString(CultureInfo.InvariantCulture);
                data.Add(IssueText.Pair(CageKeys.From + n, joints[i].From));
                data.Add(IssueText.Pair(CageKeys.To + n, joints[i].To));
            }
            Add(PileRules.BundleLapsLevel, IssueSeverity.Warning,
                Cells(zones.Where(z => BarsPerBundle((LongitudinalZoneRow)z) > 1).Select(z => Cell(z.Table, z.Row, PileTables.BarsPerBundle)).ToArray()),
                null, data);
        }

        /// <summary>
        /// Z-03 (#1501): where two neighbouring longitudinal zones whose values are valid meet and either bundles its bars,
        /// a bar that goes on keeps its place, so the two have as many places, or only the first bar of each bundle goes on
        /// (problem = places); and the bar size does not change (problem = size). Warn and keep the arrangement (#1579).
        /// </summary>
        private bool BundleChanges(TypeState type, List<PileZoneRow> zones)
        {
            bool changedPlaces = false;
            for (int i = 1; i < zones.Count; i++)
            {
                var above = (LongitudinalZoneRow)zones[i - 1];
                var below = (LongitudinalZoneRow)zones[i];
                if (type.InvalidZones.Contains(above) || type.InvalidZones.Contains(below)) continue;
                int aboveBundle = BarsPerBundle(above), belowBundle = BarsPerBundle(below);
                if (aboveBundle == 1 && belowBundle == 1) continue;
                int aboveCount = (int)above.Count, belowCount = (int)below.Count;
                int abovePlaces = aboveCount / aboveBundle, belowPlaces = belowCount / belowBundle;
                bool size = above.Bar != below.Bar;
                if (!size && (abovePlaces == belowPlaces || Math.Min(aboveCount, belowCount) <= Math.Min(abovePlaces, belowPlaces)))
                    continue;
                var cells = new List<SourceRef>();
                foreach (LongitudinalZoneRow zone in new[] { above, below })
                {
                    cells.Add(Cell(zone.Table, zone.Row, size ? PileTables.Bar : PileTables.Count));
                    cells.Add(Cell(zone.Table, zone.Row, PileTables.BarsPerBundle));
                }
                changedPlaces |= !size;
                Add(PileRules.BundleChange, IssueSeverity.Warning, cells, null,
                    new[] { IssueText.Pair("type", type.Mark), IssueText.Pair("problem", size ? "size" : "places"),
                            IssueText.Pair("from", below.From), IssueText.Pair("above", (long)aboveCount),
                            IssueText.Pair("aboveBundle", (long)aboveBundle), IssueText.Pair("below", (long)belowCount),
                            IssueText.Pair("belowBundle", (long)belowBundle) });
            }
            return changedPlaces;
        }

        /// <summary>
        /// The workbook stacks zone lengths from the head. A different total from the cage warns once per role,
        /// keeping both lengths. Only an internal discontinuity in explicitly supplied spans fails this check.
        /// </summary>
        private bool Covers(TypeState type, BarRole role, List<PileZoneRow> zones)
        {
            int before = _issues.Count;
            double cursor = 0;
            PileZoneRow reacher = null;     // the zone that brought the cover down to the cursor
            foreach (PileZoneRow zone in zones)
            {
                if (zone.From > cursor + Tol)
                {
                    var cells = new List<SourceRef>();
                    if (reacher != null) cells.Add(Cell(reacher.Table, reacher.Row, PileTables.To));
                    cells.Add(Cell(zone.Table, zone.Row, PileTables.From));
                    Coverage(type, role, "uncovered", cursor, zone.From, cells);
                }
                else if (zone.From < cursor - Tol)
                {
                    Coverage(type, role, "overlap", zone.From, Math.Min(cursor, zone.To),
                             Cells(Cell(reacher.Table, reacher.Row, PileTables.To), Cell(zone.Table, zone.Row, PileTables.From)));
                }
                if (zone.To > cursor)
                {
                    cursor = zone.To;
                    reacher = zone;
                }
            }
            return _issues.Count == before;
        }

        // Zone totals describe the input. A toe warning describes the steel actually placed (#1839).
        private void CheckZoneTotals(TypeState type, Dictionary<BarRole, List<PileZoneRow>> sorted,
                                     List<BarPlacement> bars, List<CageRing> rings)
        {
            if (!type.CageOk) return;
            double cage = type.Row.CageLength;
            foreach (BarRole role in AllRoles)
            {
                var zones = sorted[role];
                if (zones.Count == 0 || type.HasUnplacedZone(role)) continue;
                double cursor = zones.Max(z => z.To);
                if (Math.Abs(cursor - cage) <= Tol) continue;
                var data = new List<KeyValuePair<string, string>>
                {
                    IssueText.Pair("type", type.Mark), IssueText.Pair("role", RoleName(role)),
                    IssueText.Pair("problem", cursor > cage ? "beyond" : "uncovered"),
                    IssueText.Pair("from", Math.Min(cursor, cage)), IssueText.Pair("to", Math.Max(cursor, cage)),
                };
                double shortest = type.Shafts.Where(s => s.HasValue && s.Value.CutOff > s.Value.Toe)
                    .Select(s => (s.Value.CutOff - s.Value.Toe) * 1000).DefaultIfEmpty(double.PositiveInfinity).Min();
                double last = role == BarRole.Ring ? rings.Where(r => !r.Placement.InCap).Select(r => r.At).DefaultIfEmpty().Max()
                    : bars.Where(b => !b.InCap && b.Role == role).Select(b => b.To).DefaultIfEmpty().Max();
                if (last > shortest + Tol) data.Add(IssueText.Computed("pastToe", last - shortest));
                var cells = zones.Where(z => cursor > cage ? z.To > cage + Tol : z.To == cursor)
                    .Select(z => Cell(z.Table, z.Row, PileTables.To)).ToList();
                cells.Add(Cell(PileTables.Types, type.Row.Row, PileTables.CageLength));
                Add(PileRules.ZonesDoNotCover, IssueSeverity.Warning, cells, null, data.ToArray());
            }
        }

        private void Coverage(TypeState type, BarRole role, string problem, double from, double to, IEnumerable<SourceRef> cells)
        {
            Add(PileRules.ZonesDoNotCover, IssueSeverity.Error, cells,
                role == BarRole.Longitudinal ? ErrorKeys(type) : Keys(type.Mark, role),
                new[] { IssueText.Pair("type", type.Mark), IssueText.Pair("role", RoleName(role)),
                        IssueText.Pair("problem", problem), IssueText.Pair("from", from), IssueText.Pair("to", to) });
        }

        /// <summary>
        /// Z-02 where a type has spiral or ring zones and their ends or the toe leave no room at the first level
        /// (<see cref="PilePreferences.FirstTransverseDepth"/>, #1561), as in a cage typed in metres: none is made, so the
        /// Warning says so and names the cage's length (data: cage, first; #1839). A turn needs some depth below that level; a
        /// ring stands on it. Where the zones as typed have that room and the toe takes it, the Warning says so (data: toe, by;
        /// #2490) and names what sets the toe too.
        /// </summary>
        private void TooShallow(TypeState type, BarRole role, List<PileZoneRow> zones)
        {
            double first = _preferences.FirstTransverseDepth;
            if (role == BarRole.Longitudinal || type.IsBlocked(role)) return;
            bool Room(double bottom) => role == BarRole.Spiral ? bottom > first + Tol : bottom >= first - Tol;
            if (Room(zones.Max(LastTransverse))) return;
            var cells = new List<SourceRef> { Cell(PileTables.Types, type.Row.Row, PileTables.CageLength) };
            var data = new List<KeyValuePair<string, string>>
            {
                IssueText.Pair("type", type.Mark), IssueText.Pair("role", RoleName(role)),
                IssueText.Pair("cage", type.Row.CageLength), IssueText.Pair("first", first)
            };
            if (Room(zones.Max(z => z.To)))
            {
                cells.AddRange(ToeCells(type));
                data.Add(IssueText.Computed("toe", _last + PilePreferences.LastTransverseAboveToe));
                data.Add(IssueText.Pair("by", ToeByLevels(type) ? "levels" : "cover"));
            }
            Add(PileRules.NoZones, IssueSeverity.Warning, cells, Keys(type.Mark, role), data);
            type.Blocked.Add(role);
        }

        /// <summary>
        /// K-01: a Warning where a zone's lap takes half a stock bar or more (#1839). If the typed lap leaves less than
        /// <see cref="PilePreferences.LeastLeftOfStock"/> mm, the blank cell's lap is used (data: used).
        /// If that too leaves too little stock, the bars are left out.
        /// </summary>
        private (int index, double bar, double used, Dictionary<double, double> others)? LapCheck(TypeState type, BarRole role, List<PileZoneRow> zones)
        {
            Lap lap = _laps[role];
            Func<PileZoneRow, double> typed = z => _preferences.LapLength(role, z.Bar)
                * (role == BarRole.Longitudinal ? _preferences.BundleLapFactor(((LongitudinalZoneRow)z).BarsPerBundle) : 1);
            List<PileZoneRow> over = zones.Where(z => IsValidBar(z.Bar) && !(typed(z) < _preferences.StockLength / 2)).ToList();
            if (over.Count == 0)
            {
                if (role == BarRole.Longitudinal) BundleLapCheck(type, zones, lap);
                return null;
            }
            var cells = new List<SourceRef> { Cell(PileTables.Settings, 0, lap.Column), Cell(PileTables.Settings, 0, PileTables.StockLength) };
            cells.AddRange(over.Select(z => Cell(z.Table, z.Row, PileTables.Bar)));
            PileZoneRow worst = over.OrderByDescending(typed).First();
            var data = new List<KeyValuePair<string, string>>
            {
                IssueText.Pair("type", type.Mark), IssueText.Pair("role", RoleName(role)), IssueText.Pair("bar", worst.Bar),
                IssueText.Pair("lap", typed(worst)), IssueText.Pair("stock", _preferences.StockLength),
            };
            bool cut = over.All(z => Cuts(ZoneLap(role, z)));
            double used = ZoneLap(role, worst);
            bool replaced = cut && used < typed(worst);
            if (replaced) data.Add(IssueText.Pair(UsablePreferences.UsedKey, used));
            bool main = role == BarRole.Longitudinal;
            // Report the lost stagger on this K-01, even when another zone has the longest lap.
            if (cut && main && UnstaggeredZones(zones).Count > 0) data.Add(IssueText.Pair("level", "true"));
            Add(PileRules.LapTooLong, IssueSeverity.Warning, cells, cut ? null : main ? ArrangementKeys(type) : Keys(type.Mark, role), data);
            if (main && replaced)
            {
                var others = over.Where(z => z.Bar != worst.Bar && ZoneLap(role, z) < typed(z))
                                 .GroupBy(z => z.Bar).ToDictionary(g => g.Key, g => g.Max(typed));
                return (_issues.Count - 1, worst.Bar, used, others);
            }
            if (!cut)
            {
                if (main) StopArrangement(type);
                else type.Blocked.Add(role);
            }
            return null;
        }

        // A lap can lie wholly outside the zone that supplied the title. Read every finished lap of the size.
        private void ReportReplacedLaps((int index, double bar, double used, Dictionary<double, double> others) replacement,
            List<CageLine> lines)
        {
            var laps = lines.SelectMany(line => line.Laps).ToLookup(l => l.Bar);
            var longer = laps[replacement.bar].FirstOrDefault(l => l.Length > replacement.used + Tol && BesideThree(l.From, l.To));
            // Where the named zone is itself in threes, used is the longer lap: the bar's other laps are shorter.
            var shorter = laps[replacement.bar].FirstOrDefault(l => l.Length < replacement.used - Tol);
            var others = new List<string>();
            foreach (var other in replacement.others.OrderByDescending(pair => pair.Key))
            {
                if (!laps.Contains(other.Key)) continue;
                double shortest = laps[other.Key].Min(l => l.Length);
                double longest = laps[other.Key].Max(l => l.Length);
                string row = IssueText.Number(other.Key) + "," + IssueText.Number(other.Value) + "," + IssueText.Number(shortest);
                if (longest > shortest + Tol) row += "," + IssueText.Number(longest);
                others.Add(row);
            }
            if (longer == null && shorter == null && others.Count == 0) return;
            Issue warning = _issues[replacement.index];
            var data = warning.Data.ToList();
            if (longer != null) data.Add(IssueText.Pair("beside", longer.Length));
            if (shorter != null) data.Add(IssueText.Pair("away", shorter.Length));
            if (others.Count > 0) data.Add(IssueText.Pair("others", string.Join(";", others)));
            _issues[replacement.index] = new Issue(warning.RuleId, warning.Severity, warning.Cells, warning.Blocks, data);
        }

        /// <summary>
        /// Whether the lap leaves at least <see cref="PilePreferences.LeastLeftOfStock"/> mm of each stock bar.
        /// </summary>
        private bool Cuts(double lap)
        {
            return _preferences.Cuts(lap);
        }

        /// <summary>
        /// K-01 for a bundle's laps (#1501). Where <see cref="StaggerCuts"/> refuses the selected stagger,
        /// report the bundle and stagger of the zone with the longest lap. K-14 checks the resulting depths.
        /// </summary>
        private void BundleLapCheck(TypeState type, List<PileZoneRow> zones, Lap lap)
        {
            List<LongitudinalZoneRow> tight = UnstaggeredZones(zones);
            if (tight.Count == 0) return;
            LongitudinalZoneRow worst = tight.OrderByDescending(z => ZoneLap(BarRole.Longitudinal, z))
                                             .ThenByDescending(z => z.BarsPerBundle).First();
            var cells = new List<SourceRef>
            {
                Cell(PileTables.Settings, 0, lap.Column), Cell(PileTables.Settings, 0, PileTables.StockLength),
                Cell(PileTables.Settings, 0, PileTables.BundleLapStagger),
            };
            cells.AddRange(tight.SelectMany(z => new[] { Cell(z.Table, z.Row, PileTables.Bar),
                                                         Cell(z.Table, z.Row, PileTables.BarsPerBundle) }));
            Add(PileRules.LapTooLong, IssueSeverity.Warning, cells, null,
                new[] { IssueText.Pair("type", type.Mark), IssueText.Pair("role", RoleName(BarRole.Longitudinal)),
                        IssueText.Pair("lap", ZoneLap(BarRole.Longitudinal, worst)),
                        IssueText.Pair("stock", _preferences.StockLength), IssueText.Pair("bundle", (long)worst.BarsPerBundle),
                        IssueText.Computed("stagger", Stagger(ZoneLap(BarRole.Longitudinal, worst))) });
        }

        /// <summary>
        /// K-01's limit for a bundle's laps (#1501). Each bar after a bundle's first starts its first stock bar one stagger
        /// shorter than the bar before it, rounded down to the step (<see cref="FirstStockBar"/>), so its laps sit a stagger or
        /// more above that bar's. The last bar's first stock bar, less its lap, must still be a stagger long, so that each of
        /// its next laps starts a stagger or more below the lap of the bundle's first bar above it. K-01 reads it for each zone
        /// of <paramref name="bundle"/> bars of <paramref name="bar"/> mm, and S-01 for each run of the bar, as it reads
        /// <see cref="Cuts"/>. Single bars, and a stagger V-01 refused, have no such limit.
        /// </summary>
        private bool StaggerCuts(double bundle, double bar)
        {
            if (!BundleRange.Contains(bundle) || bundle < 2) return true;
            return StaggerFits((int)bundle, LapLength(BarRole.Longitudinal, bar) * BundleFactor(bundle, bar));
        }

        /// <summary>Whether a bundle's laps of <paramref name="lap"/> mm fit a stock bar, staggered (<see cref="StaggerCuts"/>).</summary>
        private bool StaggerFits(int bundle, double lap)
        {
            double room = FirstStockBar(bundle - 1, lap) - lap;
            return !(room < Stagger(lap) - Tol);        // a NaN refuses nothing, as K-01 read it before
        }

        /// <summary>The zones with a valid bar whose bundles <see cref="StaggerCuts"/> refuses (#1501).</summary>
        private List<LongitudinalZoneRow> UnstaggeredZones(List<PileZoneRow> zones)
        {
            return zones.Cast<LongitudinalZoneRow>().Where(z => IsValidBar(z.Bar) && !StaggerCuts(z.BarsPerBundle, z.Bar)).ToList();
        }

        /// <summary>
        /// The length of the first stock bar of a bundle's bar of <paramref name="rank"/>, 0 for its first bar, whose laps are
        /// <paramref name="lap"/> long, counted from
        /// the top of the run of the bundle's first bar (#1501): a whole stock bar for the first, then each one stagger,
        /// rounded down to the step, shorter than the one before, so the laps of the bars of a bundle are a stagger apart or
        /// more.
        /// </summary>
        private double FirstStockBar(int rank, double lap)
        {
            double first = _preferences.StockLength;
            for (int k = 0; k < rank; k++)
                first = BarCutting.RoundDown(first - Stagger(lap), _step);
            return first;
        }

        /// <summary>
        /// How far apart a bundle's laps of <paramref name="lap"/> mm are staggered, start to start, mm
        /// (<see cref="mbi.rebarx.core.BundleLapStagger"/>, #1501).
        /// </summary>
        private double Stagger(double lap)
        {
            return _preferences.BundleLapStagger == BundleLapStagger.OneLap ? lap : 1.3 * lap;
        }

        /// <summary>
        /// From the start of a lap <paramref name="upper"/> long to the start of the one below it in its bundle, mm (#1580): the
        /// upper lap, then the part of the stagger past one lap, of the longer of the two. Equal laps are a
        /// <see cref="Stagger(double)"/> apart.
        /// </summary>
        private double Apart(double upper, double lower)
        {
            return upper >= lower ? Stagger(upper) : upper + (Stagger(lower) - lower);
        }

        /// <summary>
        /// Where three bars stand together, including their starts above the zone and run-on past it.
        /// Even where they keep a typed lap, another bar beside them may take a longer blank lap (#2573).
        /// </summary>
        private List<KeyValuePair<double, double>> BundlesOfThree(List<PileZoneRow> zones)
        {
            var found = new List<KeyValuePair<double, double>>();
            for (int j = 0; j < zones.Count; j++)
            {
                var zone = (LongitudinalZoneRow)zones[j];
                if (zone.BarsPerBundle != 3) continue;
                double top = zone.From, bottom = zone.To;
                if (j > 0 && ((LongitudinalZoneRow)zones[j - 1]).Count < zone.Count && _preferences.AddedBarsStart == AddedBarsStart.OneLapAbove)
                    top -= ZoneLap(BarRole.Longitudinal, zone);
                if (j + 1 < zones.Count && ((LongitudinalZoneRow)zones[j + 1]).Count < zone.Count) bottom += StoppingRunOn(zone);
                found.Add(new KeyValuePair<double, double>(top, bottom));
            }
            return found;
        }

        /// <summary>The lap of a zone's own bars, mm: longer where it bundles three (#1580).</summary>
        private double ZoneLap(BarRole role, PileZoneRow zone)
        {
            double lap = LapLength(role, zone.Bar);
            return role == BarRole.Longitudinal ? lap * BundleFactor(((LongitudinalZoneRow)zone).BarsPerBundle, zone.Bar) : lap;
        }

        /// <summary>
        /// How much longer a bundle's lap is than a single bar's (<see cref="PilePreferences.BundleLapFactor"/>): a typed lap that
        /// cannot be cut takes a blank's place whole, so a bundle of three's is longer too (#1839).
        /// </summary>
        private double BundleFactor(double bundle, double bar)
        {
            return _preferences.LapSource(BarRole.Longitudinal, bar).BundleLapFactor(bundle);
        }

        /// <summary>Whether three bars stand together anywhere between two levels, where the blank lap is longer (#1580).</summary>
        private bool BesideThree(double from, double to)
        {
            return Threes.Any(t => from < t.Value - Tol && t.Key < to - Tol);
        }

        private bool VariableLap(Piece run) => BesideThree(run.From, run.To) && BundleFactor(3, run.Bar) != 1;

        // ---- From which end the full stock bars start (#1222) ---------------------------------------------------

        /// <summary>
        /// Whether the levels at hand are the pile upside down. With <see cref="mbi.rebarx.core.FullStockBars.FromBottom"/> the bars
        /// are cut as from the top of the pile turned over, each level x at −x, and turned back: one way of cutting serves both.
        /// </summary>
        private bool _turned;

        private bool FromBottom => _preferences.FullStockBars == FullStockBars.FromBottom;

        /// <summary>Where three bars stand together, in the levels at hand.</summary>
        private IEnumerable<KeyValuePair<double, double>> Threes =>
            _turned ? _threes.Select(t => new KeyValuePair<double, double>(-t.Value, -t.Key)) : _threes;

        /// <summary>A stretch between the pile's levels and those of the cut, either way.</summary>
        private Piece Turn(Piece piece) => FromBottom ? new Piece(0 - piece.To, 0 - piece.From, piece.Bar) : piece;     // 0 - 0 is 0, and -0 is not

        /// <summary>Works in the levels of the cut; what it gives must be whole, not read later.</summary>
        private T InCutLevels<T>(Func<T> work)
        {
            bool before = _turned;
            _turned = FromBottom;
            try { return work(); }
            finally { _turned = before; }
        }

        /// <summary>The stretches of the cut as the pile's, top down.</summary>
        private List<Piece> TopDown(IEnumerable<Piece> cut) =>
            FromBottom ? cut.Select(Turn).Reverse().ToList() : cut.ToList();

        /// <summary>
        /// The longitudinal lap of a bar of <paramref name="bar"/> mm that ends at <paramref name="end"/>, mm: the longer one
        /// where any part of it would stand beside three bars in a bundle (#1580).
        /// </summary>
        private double LapEnding(double bar, double end)
        {
            double lap = LapLength(BarRole.Longitudinal, bar), longer = lap * BundleFactor(3, bar);
            return BesideThree(end - longer, end) ? longer : lap;
        }

        /// <summary>The longest lap in a longitudinal run, mm: a bundle of three's where it passes one (#1580).</summary>
        private double LongestLap(Piece run)
        {
            return LapLength(BarRole.Longitudinal, run.Bar) * (BesideThree(run.From, run.To) ? BundleFactor(3, run.Bar) : 1);
        }

        // A run's last piece can enter threes after its last lap. Where the longer
        // lap could stop the cut, check only the feet that actually need a next bar.
        private double UncuttableLap(Piece run) => _turned ? UncuttableIn(run) : InCutLevels(() => UncuttableIn(Turn(run)));

        private double UncuttableIn(Piece run)
        {
            double stock = _preferences.StockLength;
            if (run.To - run.From <= stock + Tol || Cuts(LongestLap(run))) return 0;
            for (double foot = run.From + stock; foot < run.To - Tol;)
            {
                double lap = LapEnding(run.Bar, foot);
                if (!Cuts(lap)) return lap;
                foot += stock - lap;
            }
            return 0;
        }

        private bool RunCuts(Piece run) => UncuttableLap(run) == 0;

        /// <summary>
        /// K-10 (#1580): a typed lap shorter than ACI asks of a bundle of three, where the stagger is ACI's one lap. ACI's is the
        /// project's blank lap and 20 % more, which a typed lap can reach. One a type, for its bar that asks most in
        /// diameters, then the largest.
        /// </summary>
        private void BundleLapShort(TypeState type, List<PileZoneRow> zones)
        {
            Lap lap = _laps[BarRole.Longitudinal];
            if (!lap.Typed || _preferences.BundleLapStagger != BundleLapStagger.OneLap) return;
            Func<double, double> asked = bar => PilePreferences.BundleOfThreeLap
                * Math.Max(PilePreferences.MinimumLap, _preferences.LapGrades.LapInBars(BarRole.Longitudinal, bar) * bar);
            List<PileZoneRow> tight = zones.Where(z => ((LongitudinalZoneRow)z).BarsPerBundle == 3 && IsValidBar(z.Bar)
                                                       && ZoneLap(BarRole.Longitudinal, z) < asked(z.Bar) - Tol).ToList();
            if (tight.Count == 0) return;
            double worst = tight.Select(z => z.Bar).OrderByDescending(bar => asked(bar) / bar).ThenByDescending(bar => bar).First();
            var cells = new List<SourceRef> { Cell(PileTables.Settings, 0, lap.Column), Cell(PileTables.Settings, 0, PileTables.BundleLapStagger) };
            cells.AddRange(tight.Select(z => Cell(z.Table, z.Row, PileTables.BarsPerBundle)));
            Add(PileRules.BundleLapShort, IssueSeverity.Warning, cells, null,
                new[] { IssueText.Pair(BundleLapKeys.Type, type.Mark), IssueText.Pair(BundleLapKeys.Bar, worst),
                        IssueText.Pair(BundleLapKeys.Lap, LapLength(BarRole.Longitudinal, worst)),
                        IssueText.Computed(BundleLapKeys.Asked, asked(worst)), IssueText.Pair(BundleLapKeys.Stock, _preferences.StockLength),
                        IssueText.Pair(BundleLapKeys.Fits, !(asked(worst) >= _preferences.StockLength / 2) && StaggerFits(3, asked(worst))
                                                               ? "true" : "false") });
        }

        /// <summary>
        /// K-03: a lap shorter than <see cref="MinLap"/> with a zone's bar; each zone with a valid bar is checked, as K-01
        /// checks them. A longitudinal lap so refused stops the bars' arrangement, which the lap shapes. The lap that closes a
        /// ring has no minimum: a welded ring takes its weld length.
        /// </summary>
        private void LapMinimum(TypeState type, BarRole role, List<PileZoneRow> zones)
        {
            Lap lap = _laps[role];
            List<PileZoneRow> under = zones.Where(z => IsValidBar(z.Bar) && LapLength(role, z.Bar) < MinLap - Tol).ToList();
            if (under.Count == 0) return;
            var cells = new List<SourceRef> { Cell(PileTables.Settings, 0, lap.Column) };
            cells.AddRange(under.Select(z => Cell(z.Table, z.Row, PileTables.Bar)));
            Add(PileRules.LapTooShort, IssueSeverity.Warning, cells, null,
                new[] { IssueText.Pair("type", type.Mark), IssueText.Pair("role", RoleName(role)),
                        IssueText.Pair("lap", under.Min(z => LapLength(role, z.Bar))), IssueText.Pair("minimum", MinLap) });
        }

        /// <summary>
        /// The clear spacing of each longitudinal zone of 2 places or more whose values are valid, mm: the clear distance
        /// between neighbouring bars, along the chord, its bars on the circle <paramref name="inner"/> − their size; where
        /// the zone bundles its bars, between neighbouring bundles, measured between their facing bars. S-01 checks these
        /// values and the schedule gives them (#1422).
        /// </summary>
        private static Dictionary<PileZoneRow, (double Gap, double From, double To, int Count)> ClearSpacings(TypeState type, IEnumerable<PileZoneRow> zones, double inner)
        {
            var clear = new Dictionary<PileZoneRow, (double Gap, double From, double To, int Count)>();
            foreach (PileZoneRow zone in zones.Where(z => !type.InvalidZones.Contains(z)))
            {
                int bundle = BarsPerBundle((LongitudinalZoneRow)zone);
                int places = (int)((LongitudinalZoneRow)zone).Count / bundle;
                if (places >= 2) clear[zone] = (CageLayout.UniformGap(inner, zone.Bar, places, bundle), zone.From, zone.To, places * bundle);
            }
            return clear;
        }

        /// <summary>S-01: each zone whose clear spacing (<see cref="ClearSpacings"/>) is below the minimum.</summary>
        private void SpacingCheck(TypeState type, IEnumerable<PileZoneRow> zones,
                                  Dictionary<PileZoneRow, (double Gap, double From, double To, int Count)> clear)
        {
            double minimum = _preferences.MinClearSpacing;
            foreach (PileZoneRow zone in zones)
            {
                if (!clear.TryGetValue(zone, out var worst)) continue;
                double spacing = worst.Gap;
                if (spacing >= minimum - Tol && spacing > Tol) continue;
                int bundle = BarsPerBundle((LongitudinalZoneRow)zone);
                var data = new List<KeyValuePair<string, string>>
                {
                    IssueText.Pair("type", type.Mark), IssueText.Pair("from", worst.From), IssueText.Pair("to", worst.To),
                    IssueText.Pair("count", (long)worst.Count), IssueText.Pair("clear", spacing),
                    IssueText.Pair("minimum", minimum),
                };
                if (bundle > 1) data.Add(IssueText.Pair("bundle", (long)bundle));      // the spacing is between bundles (#1501)
                Add(PileRules.ClearSpacing, spacing > Tol ? IssueSeverity.Warning : IssueSeverity.Error,
                    Cells(Cell(PileTables.Longitudinal, zone.Row, PileTables.Count)),
                    null, data);
            }
        }

        // Count occupied places on the same intervals as the gap check. A stock splice
        // or a stopped bar overlapped by its return never vacates a place. A line with
        // two runs at the cut still counts once when deciding whether this is a bundle.
        private static void PlanPlaces(CageLayout layout, Arrangement arrangement, List<double> ends)
        {
            var events = arrangement.Lines.SelectMany(line => line.Runs.SelectMany((run, r) => new[]
            {
                (At: run.From, Line: line.Index, Place: line.Places[r], Delta: 1),
                (At: run.To, Line: line.Index, Place: line.Places[r], Delta: -1)
            })).OrderBy(e => e.At).ToArray();
            var lines = new int[arrangement.Lines.Count];
            var places = new int[arrangement.Lines.Count];
            var changes = new List<(double From, HashSet<int> Places, bool Reset)>();
            var occupied = new HashSet<int>();
            int cursor = 0, active = 0;
            for (int i = 1; i < ends.Count; i++)
            {
                if (ends[i] <= Tol) continue;
                double middle = (ends[i - 1] + ends[i]) / 2;
                int before = cursor;
                while (cursor < events.Length && events[cursor].At < middle)
                {
                    var e = events[cursor++];
                    if (e.Delta > 0)
                    {
                        if (++lines[e.Line] == 1) active++;
                        if (++places[e.Place] == 1) occupied.Add(e.Place);
                    }
                    else
                    {
                        if (--lines[e.Line] == 0) active--;
                        if (--places[e.Place] == 0) occupied.Remove(e.Place);
                    }
                }
                if (cursor == before) continue;
                var previous = changes.Count > 0 ? changes[changes.Count - 1].Places : null;
                if (previous != null && previous.SetEquals(occupied)) continue;
                // As before, an increase into bundles starts a new uniform grid.
                bool reset = occupied.Count > (previous?.Count ?? 0) && occupied.Count != active;
                changes.Add((ends[i - 1], new HashSet<int>(occupied), reset));
            }
            layout.Plan(changes);
        }

        /// <summary>
        /// S-01 wherever bars stand side by side (#231 issuecomment-7550283817, issuecomment-7564656022): where a bar line's
        /// bars overlap, at a stock-length lap, at the lap where the bar size changes, or where a bar added stands beside the
        /// one that stopped in its place, every bar there is counted, on the circle <paramref name="inner"/> − the largest bar
        /// there: the bars at each place, a bundle's and those lapping them (#1501), as one group with its bars touching,
        /// or each bar alone (<see cref="mbi.rebarx.core.LapClearSpacing"/>). Each run whose
        /// own bar's lap cuts it (<see cref="Cuts"/>), is cut as its bars are, full stock bars from
        /// its top, a staggered bundle bar's first bar first; any other run is one bar, and its stock-length laps are not
        /// found, as K-01 refuses its cutting. Neighbouring stretches with a lap are one lap, at its smallest clear spacing.
        /// S-01 reports the largest count among stretches within Tol of that minimum, counting pairs as one when selected.
        /// </summary>
        private List<LapStretch> LapStretches(Arrangement arrangement, double inner, CageLayout layout,
                                              Dictionary<PileZoneRow, (double Gap, double From, double To, int Count)> zoneGaps, bool changedPlaces)
        {
            bool pairs = _preferences.LapClearSpacing == LapClearSpacing.PairAsOneBar;
            // Each line's pieces, with the place each stands at: its run's (#1501).
            List<List<KeyValuePair<int, Piece>>> lines = arrangement.Lines
                .Select(line => line.Runs.SelectMany((run, r) => (RunCuts(run)
                                                                     ? StockPieces(run, line.Groups[r].First) : new List<Piece> { run })
                                                                 .Select(p => new KeyValuePair<int, Piece>(line.Places[r], p)))
                                         .ToList())
                .ToList();
            var ends = new List<double>();
            foreach (double at in lines.SelectMany(line => line).SelectMany(p => new[] { p.Value.From, p.Value.To }).OrderBy(x => x))
            {
                if (ends.Count == 0 || at - ends[ends.Count - 1] >= Tol) ends.Add(at);
            }

            PlanPlaces(layout, arrangement, ends);
            var laps = new List<LapStretch>();
            var checkedZones = zoneGaps.Keys.ToArray();
            LapStretch lap = null;      // the lap the stretch above this one belongs to, if any
            for (int i = 1; i < ends.Count; i++)
            {
                double middle = (ends[i - 1] + ends[i]) / 2;
                var pieces = new Dictionary<int, List<double>>();
                int bars = 0;
                double largest = 0;
                bool lapped = false;
                foreach (List<KeyValuePair<int, Piece>> line in lines)
                {
                    int here = 0;
                    foreach (KeyValuePair<int, Piece> placed in line)
                    {
                        Piece piece = placed.Value;
                        if (!(piece.From < middle && middle < piece.To)) continue;
                        here++;
                        largest = Math.Max(largest, piece.Bar);
                        if (!pieces.TryGetValue(placed.Key, out var sizes)) pieces.Add(placed.Key, sizes = new List<double>());
                        sizes.Add(piece.Bar);
                    }
                    bars += here;
                    lapped |= here > 1;
                }
                // Use the bar positions for the actual stretch, including bars added before the
                // design change and bundles that inherit uneven places. A nominal count may never occur.
                double[] turns = layout.TurnsAt(middle, pieces.Count);
                double? measured = null;
                if (pieces.Count >= 2 && (turns != null || lapped || (changedPlaces && pieces.Count < bars)))
                {
                    // As in SectionScene, use place keys wherever the layout assigns the turns.
                    var groups = turns == null ? pieces.Values.ToArray() : pieces.OrderBy(p => p.Key).Select(p => p.Value).ToArray();
                    measured = CageLayout.MinimumGap(turns, inner, groups);
                }
                if (!lapped)
                {
                    if (measured.HasValue)
                    {
                        foreach (PileZoneRow zone in checkedZones)
                        {
                            double from = Math.Max(zone.From, ends[i - 1]), to = Math.Min(zone.To, ends[i]);
                            if (from < to - Tol && measured.Value < zoneGaps[zone].Gap - Tol)
                                zoneGaps[zone] = (measured.Value, from, to, bars);
                        }
                    }
                    lap = null;
                    continue;
                }
                int count = pairs ? pieces.Count : bars;
                double real = measured ?? double.PositiveInfinity;
                double clear = pairs || count < 2 ? real : Math.Min(real, (inner - largest) * Math.Sin(Math.PI / count) - largest);
                if (lap == null)
                {
                    laps.Add(lap = new LapStretch(ends[i - 1], clear, count, pieces.Count));
                }
                else lap.Include(clear, count);
                lap.To = ends[i];
                lap.ChangesPlaces |= lap.FirstPlaces != pieces.Count;
                // A change can occur inside the lap. Its midpoint may miss the narrowest gap.
                if (real < lap.Real)
                {
                    lap.Real = real;
                    lap.TightestFrom = ends[i - 1];
                    lap.TightestTo = ends[i];
                }
            }
            return laps;
        }

        /// <summary>S-01 at the laps <see cref="LapStretches"/> finds: each lap whose smallest clear spacing is below the minimum is warned once.
        /// One at a cage joint where the bars of a bundle lap level (<paramref name="joints"/>) says how many, K-15's: the two are of one joint (#1222).</summary>
        private void LapSpacingCheck(TypeState type, List<PileZoneRow> zones, List<LapStretch> laps,
                                     List<(int Bars, double From, double To)> joints)
        {
            double minimum = _preferences.LapMinimumSpacing;
            bool pairs = _preferences.LapClearSpacing == LapClearSpacing.PairAsOneBar;
            foreach (LapStretch found in laps.Where(l => l.Warns(minimum)))
            {
                var data = new List<KeyValuePair<string, string>>
                {
                    IssueText.Pair("type", type.Mark), IssueText.Pair("from", found.From), IssueText.Pair("to", found.To),
                    IssueText.Pair("count", (long)found.Count), IssueText.Pair("clear", found.Clear),
                    IssueText.Pair("minimum", minimum), IssueText.Pair("lap", pairs ? "pairs" : "bars"),
                };
                data.AddRange(joints.Where(j => found.From < j.To && j.To <= found.To + Tol).OrderByDescending(j => j.Bars).Take(1)
                                    .Select(j => IssueText.Pair("level", (long)j.Bars)));
                Add(PileRules.ClearSpacing, found.Real > Tol ? IssueSeverity.Warning : IssueSeverity.Error,
                    zones.Where(z => z.From <= found.To + Tol && z.To >= found.From - Tol)
                         .Select(z => Cell(PileTables.Longitudinal, z.Row, PileTables.Count)),
                    null, data);
            }
        }

        /// <summary>
        /// How far a longitudinal bar that stops where a zone has fewer bars runs past <paramref name="zone"/>, the zone
        /// above, mm (#1494): none, its own lap, or the typed length. Read only when no Error stopped the arrangement.
        /// </summary>
        private double StoppingRunOn(PileZoneRow zone)
        {
            switch (_preferences.BarsPastZoneChange)
            {
                case BarsPastZoneChange.OneLap: return ZoneLap(BarRole.Longitudinal, zone);
                case BarsPastZoneChange.TypedLength: return _preferences.BarsPastZoneChangeLength;
                default: return 0;
            }
        }

        /// <summary>
        /// A run cut as its bars are, top down: its full stock bars start at the end Settings asks for (<see cref="CutRun"/>), and
        /// <paramref name="first"/> is counted from that end.
        /// </summary>
        private List<Piece> StockPieces(Piece run, double first = double.NaN) =>
            FromBottom ? InCutLevels(() => TopDown(CutRun(Turn(run), first))) : CutRun(run, first).ToList();

        /// <summary><see cref="StockPieces"/> in the order they are cut: the run's shorter bar, its remainder, last.</summary>
        private List<Piece> PiecesAsCut(Piece run, double first)
        {
            List<Piece> pieces = StockPieces(run, first);
            if (FromBottom) pieces.Reverse();
            return pieces;
        }

        /// <summary>The lap of two neighbouring stock bars.</summary>
        private static Piece LapOf(Piece one, Piece other) => new Piece(Math.Max(one.From, other.From), Math.Min(one.To, other.To), one.Bar);

        /// <summary>
        /// A run, in the levels of the cut: full stock bars from its top, each lapped by the next, the last at its bottom. With
        /// <paramref name="first"/>, the run of a bundle's bar whose laps are staggered (#1501), its first bar is that long,
        /// and the rest is cut so from that bar's lap.
        /// </summary>
        private IEnumerable<Piece> CutRun(Piece run, double first)
        {
            double stock = _preferences.StockLength;
            if (VariableLap(run))
            {
                // Each lap is as long as it is where it stands (#1580), so the bars are laid one by one.
                double at = run.From, end = double.IsNaN(first) ? at + stock : at + first;
                bool staggered = !double.IsNaN(first);
                while (staggered || run.To - at > stock + Tol)
                {
                    yield return new Piece(at, end, run.Bar);
                    double next = LapEnding(run.Bar, end);
                    if (!Cuts(next))
                    {
                        _uncut = Math.Max(_uncut, next);        // the rest is one piece, and the bars are left out
                        at = end;
                        break;
                    }
                    at = end - next;
                    end = at + stock;
                    staggered = false;
                }
                yield return new Piece(at, run.To, run.Bar);
                yield break;
            }
            double lap = LapLength(BarRole.Longitudinal, run.Bar);
            if (!double.IsNaN(first))
            {
                yield return new Piece(run.From, run.From + first, run.Bar);
                run = new Piece(run.From + first - lap, run.To, run.Bar);
            }
            int bars = BarCutting.Cut(run.To - run.From, stock, lap, 1).Bars;     // the count alone: no step changes it
            for (int j = 0; j < bars; j++)
            {
                double from = run.From + j * (stock - lap);
                yield return new Piece(from, j == bars - 1 ? run.To : from + stock, run.Bar);
            }
        }

        // Whether two bars of one line lap across the cut-off, in one run or where a cage joint parts it.
        private bool LapsAtHead(Arrangement arrangement) => arrangement.Lines.Any(line =>
        {
            List<Piece> bars = Enumerable.Range(0, line.Runs.Count).SelectMany(r => PiecesOf(line, r)).ToList();
            return bars.Skip(1).Where((bar, i) => bar.From <= Tol && bars[i].To > Tol).Any();
        });

        // A line added one lap above its zone can already be present at cut-off. The head has one
        // layout, including those places and bundle members. A separate run lapping there, or
        // two different diameters at cut-off, cannot claim the spacing of the single run.
        private Dictionary<PileZoneRow, double> HeadProjections(List<PileZoneRow> zones, double inner, double cover, bool overlap = false)
        {
            int places = 0, bundle = 1;
            if (double.IsNaN(_preferences.Projection))
            {
                for (int j = 0; j < zones.Count; j++)
                {
                    var z = (LongitudinalZoneRow)zones[j];
                    if (j > 0)
                    {
                        var above = (LongitudinalZoneRow)zones[j - 1];
                        bool added = z.Count > above.Count && AddedStart(z) <= Tol;
                        bool resized = z.Bar != above.Bar && SizeChangeStart(above, z, j - 1) <= Tol;
                        if (!added && !resized) continue;
                        if (resized || z.Bar != zones[0].Bar) overlap = true;
                    }
                    int size = BarsPerBundle(z);
                    places = Math.Max(places, (int)z.Count / size);
                    bundle = Math.Max(bundle, size);
                }
            }
            var result = new Dictionary<PileZoneRow, double>();
            double chord = places <= 1 ? double.PositiveInfinity : Math.Sin(Math.PI / places);
            foreach (PileZoneRow z in zones)
            {
                double clear = (inner - z.Bar) * chord - bundle * z.Bar;
                double equivalent = z.Bar * Math.Sqrt(bundle);    // §25.6.1.6
                bool spaced = !overlap && cover >= equivalent && clear >= 2 * equivalent;
                result[z] = _preferences.ProjectionInMm(z.Bar, spaced, bundle);
            }
            return result;
        }

        private void ProjectionNotice(TypeState type, List<CageLine> lines, PileTypeCap cap)
        {
            CageBar top = lines.SelectMany(l => l.Bars).OrderBy(b => b.From).FirstOrDefault();
            if (top == null || top.From >= 0) return;
            var data = new List<KeyValuePair<string, string>>
            {
                IssueText.Pair("type", type.Mark), IssueText.Pair("bar", top.Bar), IssueText.Pair("length", -top.From),
                IssueText.Pair(GradeKeys.Steel, _preferences.LapGrades.Steel),
                IssueText.Pair(GradeKeys.Concrete, _preferences.LapGrades.Concrete),
            };
            double available = cap == null ? double.PositiveInfinity : type.Caps.Min(c => c.Value) - cap.Embedment;
            bool reaches = -top.From >= available - Tol;
            if (reaches) data.Add(IssueText.Pair("available", available));
            Add(PileRules.AutomaticProjection, reaches ? IssueSeverity.Warning : IssueSeverity.Info,
                Cells(Cell(PileTables.Settings, 0, PileTables.Projection)), null, data);
        }

        /// <summary>
        /// C-05 (#1747): the projection typed takes the main bars past the room in the type's thinnest cap, its cover kept. Of
        /// bars of more than one size at the cut-off, the one that allows the least is named, and of two alike the larger. The
        /// bars stay as typed. A blank projection has its own notice, K-13.
        /// </summary>
        private void BarsPastCap(TypeState type, List<CageLine> lines, PileTypeCap cap)
        {
            if (cap == null) return;
            double thinnest = type.Caps.Min(c => c.Value);
            bool diameters = _preferences.ProjectionUnit == ProjectionUnit.BarDiameters;
            var worst = lines.SelectMany(l => l.Bars).Where(b => b.From < -Tol).GroupBy(b => b.Bar)
                .Select(size =>
                {
                    double above = -size.Min(b => b.From), cover = PilePreferences.CapTopCover(size.Key);
                    double room = thinnest - cap.Embedment - cover;
                    return (Bar: size.Key, Above: above, Cover: cover, Room: room,
                            Most: (int)Math.Max(0, Math.Floor((room + Tol) / (diameters ? size.Key : 1))));
                })
                .Where(x => x.Above > x.Room + Tol).OrderBy(x => x.Most).ThenByDescending(x => x.Bar).ToList();
            if (worst.Count == 0) return;
            var (bar, up, kept, left, most) = worst[0];
            double least = up + cap.Embedment + kept;
            List<PileValue> under = type.Caps.Where(c => c.Value < least - Tol).OrderBy(c => c.Row).ToList();
            Add(PileRules.BarsPassCap, IssueSeverity.Warning,
                new[] { Cell(PileTables.Settings, 0, PileTables.Projection) }.Concat(under.Select(p => Cell(PileTables.Piles, p.Row, PileTables.Cap))), null,
                new[] { IssueText.Pair("type", type.Mark), IssueText.Pair("bar", bar), IssueText.Pair("projection", _preferences.Projection),
                        IssueText.Pair("unit", diameters ? "d" : "mm"), IssueText.Pair("above", up), IssueText.Pair("thickness", thinnest),
                        IssueText.Pair("embedment", cap.Embedment), IssueText.Pair("cover", kept), IssueText.Pair("room", left),
                        IssueText.Pair("most", (long)most), IssueText.Pair("least", least), IssueText.Pair("piles", (long)under.Count),
                        IssueText.Pair("under", (long)type.Caps.Count), IssueText.Pair("thickest", type.Caps.Max(c => c.Value)) });
        }

        private double AddedStart(PileZoneRow zone)
        {
            return _preferences.AddedBarsStart == AddedBarsStart.OneLapAbove
                ? Math.Max(0, zone.From - ZoneLap(BarRole.Longitudinal, zone)) : zone.From;
        }

        // A smaller bar over less than one lap lies wholly beside the bars running past both changes.
        // Each fill joins at least two blocks. Recheck the joined block against its new neighbours.
        private List<PileZoneRow> FilledSizes(List<PileZoneRow> zones)
        {
            if (_preferences.BarPastSizeChange != BarPastSizeChange.Larger) return zones;
            var result = new List<PileZoneRow>(zones);
            int start = 0;
            while (start < result.Count)
            {
                int end = start + 1;
                while (end < result.Count && result[end].Bar == result[start].Bar) end++;
                if (end == result.Count) break;
                if (start > 0)
                {
                    double size = Math.Min(result[start - 1].Bar, result[end].Bar);
                    if (result[start].Bar < size)
                    {
                        var filled = new List<LongitudinalZoneRow>();
                        for (int i = start; i < end; i++)
                        {
                            var z = (LongitudinalZoneRow)result[i];
                            filled.Add(new LongitudinalZoneRow(z.Row, z.Type, z.From, z.To, z.Count, size, z.BarsPerBundle, z.RaiseLapBy));
                        }
                        if (result[end - 1].To - result[start].From < filled.Min(z => ZoneLap(BarRole.Longitudinal, z)) - Tol)
                        {
                            for (int i = start; i < end; i++) result[i] = filled[i - start];
                            start = 0;
                            continue;
                        }
                    }
                }
                start = end;
            }
            return result;
        }

        private void ReportContinuations(TypeState type, List<PileZoneRow> typed, List<PileZoneRow> laid)
        {
            for (int i = 0; i < laid.Count; i++)
            {
                var zone = (LongitudinalZoneRow)laid[i];
                var original = (LongitudinalZoneRow)typed[i];
                bool resized = original.Bar != zone.Bar;
                if (!resized && original.Count == zone.Count) continue;
                var data = new List<KeyValuePair<string, string>>
                {
                    IssueText.Pair("type", type.Mark), IssueText.Pair("from", zone.From), IssueText.Pair("to", zone.To),
                    IssueText.Pair("typed", (long)original.Count), IssueText.Pair("actual", (long)zone.Count)
                };
                if (resized)
                {
                    data.Add(IssueText.Pair("typedBar", original.Bar));
                    data.Add(IssueText.Pair("bar", zone.Bar));
                }
                Add(PileRules.BarsContinue, IssueSeverity.Warning,
                    Cells(Cell(zone.Table, zone.Row, resized ? PileTables.Bar : PileTables.Count)), null, data);
            }
        }

        /// <summary>
        /// #1618, #1511: pair each stopped line with its next return in the same size. Compare the two ends
        /// before cutting at stock lengths and cage joints. Keep the identities as well as the counts: one
        /// returning line can need a full lap while its neighbour runs through the same zone.
        /// </summary>
        private List<PileZoneRow> ContinuedZones(List<PileZoneRow> zones, HashSet<(int Zone, int Line)> through,
                                                 Dictionary<PileZoneRow, double> projections, out bool headLap)
        {
            headLap = false;
            var stopped = new Dictionary<int, int>();
            int[] changes = new int[zones.Count];
            for (int j = 1; j < zones.Count; j++)
            {
                var above = (LongitudinalZoneRow)zones[j - 1];
                var zone = (LongitudinalZoneRow)zones[j];
                if (zone.Bar != above.Bar)
                {
                    stopped.Clear();
                    continue;
                }
                for (int i = (int)zone.Count; i < above.Count; i++) stopped[i] = j - 1;
                if (zone.Count <= above.Count || stopped.Count == 0) continue;
                double lap = ZoneLap(BarRole.Longitudinal, zone);
                double start = AddedStart(zone);
                if (start <= Tol) start = -projections[zone];
                for (int i = (int)above.Count; i < zone.Count; i++)
                {
                    if (!stopped.TryGetValue(i, out int k)) continue;
                    stopped.Remove(i);
                    double end = Math.Min(zones[zones.Count - 1].To, zones[k].To + StoppingRunOn(zones[k]));
                    if (Math.Abs(start - end) >= lap - Tol)
                    {
                        if (start <= Tol) headLap = true;
                        continue;
                    }
                    // The walk only needs to skip the stop and the restart. Count the intervening
                    // rows by differences so a long series of short zones needs no per-row line list.
                    through.Add((k + 1, i));
                    through.Add((j - 1, i));
                    changes[k + 1]++;
                    changes[j]--;
                }
            }
            if (through.Count == 0) return zones;

            // Only result rows change. Sections, S-01 and the blank lap for a third bar read the steel present.
            var laid = new List<PileZoneRow>(zones);
            int extra = 0;
            for (int j = 1; j < zones.Count; j++)
            {
                extra += changes[j];
                if (extra == 0) continue;
                var zone = (LongitudinalZoneRow)zones[j];
                var above = (LongitudinalZoneRow)laid[j - 1];
                int count = (int)zone.Count + extra;
                int bundle = BarsPerBundle(zone);
                int places = (int)above.Count / BarsPerBundle(above);
                // A returning bundle member keeps its own place. A rise in the number of singles
                // must never create new bundles just because the counts divide evenly.
                if (count <= above.Count && count % places == 0)
                    bundle = count / places;
                else if (count % bundle != 0) bundle = 1;
                laid[j] = new LongitudinalZoneRow(zone.Row, zone.Type, zone.From, zone.To, count, zone.Bar, bundle, zone.RaiseLapBy);
            }
            return laid;
        }

        // ---- Cutting -------------------------------------------------------------------------------------------

        /// <summary>
        /// The longitudinal bars' runs, top down, bar line by bar line. Where a zone has fewer bars than the one above, the
        /// bars added last stop at the end of the zone above, or run past it as far as
        /// <see cref="mbi.rebarx.core.BarsPastZoneChange"/> says (#1494: none by default). Added bars start at their zone's top
        /// or one lap above it. Matching a lower cage can extend them once its joints are known.
        /// Lines marked in <paramref name="through"/>
        /// skip both the stop and the restart. Where the bar size changes, every bar line ends
        /// and goes on in the new size, lapped by the larger bar's lap: the larger or the smaller bar runs on by it, down or up
        /// (<see cref="mbi.rebarx.core.BarPastSizeChange"/>, #1558), and the other stops at the change. No run starts above the
        /// top, save by the projection into the pile cap of the runs that start there (<see cref="PilePreferences.Projection"/>), or ends past the bottom; bar
        /// lines of one run and size are one group (#231 issuecomment-7517656844). Each bar line keeps its runs, for S-01 at
        /// its laps; a bar added where one stopped stands in its place, on its line (#231 issuecomment-7564656022). Where a
        /// zone as laid bundles its bars, bar line i stands in the bundle at place i modulo the zone's places, the bundle's bar of
        /// rank i over them, and a run of a bar of rank 1 or more is cut with its laps a stagger or more from those of the
        /// bars before it in its bundle (#1501, #1624).
        /// </summary>
        private Arrangement LongitudinalRuns(TypeState type, List<PileZoneRow> zones, HashSet<(int Zone, int Line)> through,
                                             Dictionary<PileZoneRow, double> projections,
                                             List<Move> outside)
        {
            // Start again from the zones whenever a returning bar has swallowed a joint. Each retry
            // loses at least one joint and cannot add any, so there are at most as many cuts as cages.
            List<Piece> surviving = null;
            while (true)
            {
                Arrangement cut = CutLongitudinalRuns(type, zones, through, projections, outside, surviving, out List<Piece> retry);
                if (retry == null) return cut;
                surviving = retry;
                outside.Clear();
            }
        }

        private Arrangement CutLongitudinalRuns(TypeState type, List<PileZoneRow> zones, HashSet<(int Zone, int Line)> through,
                                                Dictionary<PileZoneRow, double> projections, List<Move> outside,
                                                List<Piece> surviving, out List<Piece> retry)
        {
            retry = null;
            // The last typed zone sets the limit for a size lap and for bars extended past a change (#1839).
            double bottom = zones[zones.Count - 1].To;
            var ended = new List<PlacedRun>();      // every run, in the order they end
            var changes = new Dictionary<(Line Line, int Zone), int>();     // upper run at each size change
            var additions = new List<(PileZoneRow Zone, PlacedRun Run)>();     // the first run of each line added below the top
            var stops = new List<(PileZoneRow Zone, PlacedRun Run)>();          // the last run of each line that stops above the bottom
            var lines = new List<Line>();       // the bar lines running, the last added last
            var stopped = new Dictionary<int, Line>();      // the bar lines that stopped, by their place among the lines
            for (int j = 0; j < zones.Count; j++)
            {
                var zone = (LongitudinalZoneRow)zones[j];
                int count = (int)zone.Count;
                var laid = (LongitudinalZoneRow)type.Laid[j];
                int places = (int)laid.Count / BarsPerBundle(laid);      // a bar laid single is no bundle's second bar (#3014)
                double start = 0;
                if (j > 0)
                {
                    PileZoneRow above = zones[j - 1];
                    double end = above.To;      // where the zone above ends, and this one starts, to the tolerance
                    start = zone.From;
                    while (lines.Count > count)
                    {
                        int place = lines.Count - 1;
                        Line last = lines[place];
                        lines.RemoveAt(place);
                        if (!through.Contains((j, place)))
                        {
                            EndRun(ended, last, end + StoppingRunOn(above), zones, above, RunEnd.Stop);
                            stops.Add((above, new PlacedRun(last, last.Runs.Count - 1)));
                        }
                        stopped[place] = last;
                    }
                    if (zone.Bar != above.Bar)
                    {
                        bool upperRunDown = UpperRunsOn(above.Bar, zone.Bar);
                        double rise = _raises[j - 1];       // 0 where the lower bars run up
                        double lap = upperRunDown ? SizeChangeLap(above, zone, rise) : 0;
                        double lowerStart = SizeChangeStart(above, zone, j - 1);
                        foreach (Line line in lines)
                        {
                            EndRun(ended, line, upperRunDown ? end + lap - rise : end, zones, above, RunEnd.SizeChange);
                            changes.Add((line, j - 1), line.Runs.Count - 1);
                            line.Start = lowerStart;
                            line.Bar = zone.Bar;
                            line.LapBar = Math.Max(above.Bar, zone.Bar);
                        }
                        foreach (Line line in lines)
                            StartRun(line, lines, places, projections[zone]);
                    }
                    start = AddedStart(zone);
                }
                while (lines.Count < count)
                {
                    if (stopped.TryGetValue(lines.Count, out Line again))
                    {
                        stopped.Remove(lines.Count);
                        if (through.Contains((j - 1, lines.Count)))
                        {
                            lines.Add(again);     // keep the original start, place and stagger (#1716)
                            continue;
                        }
                        again.Start = start;
                        again.Bar = zone.Bar;
                        again.LapBar = double.NaN;      // no lap rule joins it to the bar that stopped (#1583)
                        lines.Add(again);
                    }
                    else
                    {
                        lines.Add(new Line(lines.Count, start, zone.Bar));
                    }
                    StartRun(lines[lines.Count - 1], lines, places, projections[zone]);
                    if (j > 0)
                    {
                        Line added = lines[lines.Count - 1];
                        additions.Add((zone, new PlacedRun(added, added.Runs.Count)));
                    }
                }
            }
            foreach (Line line in lines)
                EndRun(ended, line, bottom, zones, zones[zones.Count - 1], RunEnd.Bottom);
            List<Line> every = stopped.OrderBy(p => p.Key).Select(p => p.Value).ToList();
            every.AddRange(lines);
            // A larger bar may extend out of a pair into threes. The longer blank lap then
            // belongs to that bar, not just to the smaller bars entered in the next zone.
            // Check before the first stock or cage walk, where a full-stock lap cannot advance.
            if (_threes.Count > 0)
            {
                double longest = every.SelectMany(line => line.Runs).Select(UncuttableLap).DefaultIfEmpty(0).Max();
                if (longest > 0) return Uncuttable(type, longest);
            }
            List<Piece> first = lines[0].Runs.Select(Turn).ToList();
            if (FromBottom) first.Reverse();
            List<Piece> cages = surviving ?? InCutLevels(() => Cages(Fellows(every), first));       // in the levels and the order of the cut, till they are given
            if (additions.Count > 0 && cages.Count > 1 && _preferences.AddedBarsStart == AddedBarsStart.AtLowerCageStart)
                AlignAddedBars(additions.Select(a => a.Run).ToList(), TopDown(cages), lines[0]);
            Outside(zones, additions, stops, outside, changes);
            var shortLaps = ShortLaps(zones, changes);
            List<double> feet = cages.Take(Math.Max(0, cages.Count - 1)).Select(c => c.To).ToList();
            if (FromBottom) AnchorAtFeet(every);
            List<PlacedRun> split = InCutLevels(() => SplitAtJoints(ended, every, cages, zones, type.Laid.Any(z => BarsPerBundle((LongitudinalZoneRow)z) > 1)));
            List<Group> groups = GroupRuns(split, feet);
            List<Piece> full = InCutLevels(() => FullLength(cages, every));
            if (full.Count < cages.Count)
            {
                // Keep the original lap tops for splitting. FullLength includes the other lines' extensions.
                var feetLeft = new HashSet<double>(full.Select(c => c.To));
                retry = cages.Where(c => feetLeft.Contains(c.To)).ToList();
            }
            // Only a surviving joint or stagger can make the final cut impossible (#2190).
            if (retry == null && _threes.Count > 0)
            {
                double uncut = every.SelectMany(line => line.Runs.Select((run, r) => UncutLap(run, line.Groups[r].First))).DefaultIfEmpty(0).Max();
                if (uncut > 0) return Uncuttable(type, uncut);
            }
            return new Arrangement(groups, every, TopDown(full), shortLaps);
        }

        /// <summary>K-01 for main bars no stock bar can be cut for, by the lap that stops them, in place of the zones' own; the bars are left out.</summary>
        private Arrangement Uncuttable(TypeState type, double lap)
        {
            _issues.RemoveAll(i => i.RuleId == PileRules.LapTooLong && i.Data["type"] == type.Mark && i.Data["role"] == RoleName(BarRole.Longitudinal));
            var cells = Cells(Cell(PileTables.Settings, 0, _laps[BarRole.Longitudinal].Column), Cell(PileTables.Settings, 0, PileTables.StockLength));
            Add(PileRules.LapTooLong, IssueSeverity.Warning, cells, ArrangementKeys(type), new[]
            {
                IssueText.Pair("type", type.Mark), IssueText.Pair("role", RoleName(BarRole.Longitudinal)),
                IssueText.Pair("lap", lap), IssueText.Pair("stock", _preferences.StockLength),
            });
            StopArrangement(type);
            return null;
        }

        /// <summary>The lap that stops a run's cut with this first bar, mm; 0 where none does. The run in the pile's levels.</summary>
        private double UncutLap(Piece run, double first) => _turned ? UncutLapIn(run, first) : InCutLevels(() => UncutLapIn(Turn(run), first));

        private double UncutLapIn(Piece run, double first)
        {
            _uncut = 0;
            foreach (Piece _ in CutRun(run, first)) { }
            return _uncut;
        }

        /// <summary>Set by <see cref="CutRun"/> where a lap leaves too little of the stock bar for a next one (#2190, #1903).</summary>
        private double _uncut;

        /// <summary>
        /// Cut from the bottom, a bundle's later bar counts its stagger from the foot of its first bar's run beside it, as the cut
        /// has it: that line's run in the zone this one ends in. From the top it is that run's top, which the
        /// walk knows (<see cref="StartRun"/>).
        /// </summary>
        private static void AnchorAtFeet(List<Line> lines)
        {
            var at = lines.ToDictionary(line => line.Index);
            foreach (Line line in lines)
                for (int r = 0; r < line.Runs.Count; r++)
                {
                    if (line.Ranks[r] == 0) continue;
                    Line one = at[line.Places[r]];
                    int beside = one.EndedIn.FindIndex(zone => zone.From >= line.EndedIn[r].From - Tol);
                    line.Anchors[r] = 0 - (beside < 0 ? line : one).Runs[beside < 0 ? r : beside].To;
                }
        }

        /// <summary>
        /// The bars that start above the zone their line was added in, or stop below the one it stops in (Z-10): by the option for
        /// each, or by a size change's lap that is longer than the zones between the change and the line's end (#2470).
        /// </summary>
        private void Outside(List<PileZoneRow> zones, List<(PileZoneRow Zone, PlacedRun Run)> additions,
                             List<(PileZoneRow Zone, PlacedRun Run)> stops, List<Move> outside,
                             Dictionary<(Line Line, int Zone), int> changes)
        {
            void ReportLap(PileZoneRow typed, string problem, double at, double bar, Line line, int upper)
            {
                PileZoneRow above = line.EndedIn[upper];
                int j = zones.IndexOf(above);
                changes.Remove((line, j));     // Z-10 covers this line at this change only.
                outside.Add(new Move(typed, problem, at, bar, above.To, SizeChangeLap(above, zones[j + 1], _raises[j])));
            }

            // Both sorts are stable. On equal reaches Z-10 cites the first change in zone order (#2191).
            foreach (var (zone, run) in additions)
            {
                Line line = run.Line;
                double from = line.Runs[run.Run].From;
                if (from < zone.From - Tol) outside.Add(new Move(zone, "added", from));
                int last = stops.Where(s => s.Run.Line == line && s.Run.Run >= run.Run).Select(s => s.Run.Run)
                    .DefaultIfEmpty(line.Runs.Count - 1).Min();
                int far = Enumerable.Range(run.Run, last - run.Run + 1).OrderBy(r => line.Runs[r].From).First();
                if (line.Runs[far].From < Math.Min(from, zone.From) - Tol)
                    ReportLap(zone, "lapAbove", line.Runs[far].From, line.Runs[far].Bar, line, far - 1);
            }
            foreach (var (zone, run) in stops)
            {
                Line line = run.Line;
                double to = line.Runs[run.Run].To;
                if (to > zone.To + Tol) outside.Add(new Move(zone, "past", to));
                int first = additions.Where(a => a.Run.Line == line && a.Run.Run <= run.Run).Select(a => a.Run.Run).DefaultIfEmpty(0).Max();
                int far = Enumerable.Range(first, run.Run - first + 1).OrderByDescending(r => line.Runs[r].To).First();
                if (line.Runs[far].To > Math.Max(to, zone.To) + Tol)
                    ReportLap(zone, "lapBelow", line.Runs[far].To, line.Runs[far].Bar, line, far);
            }
        }

        // Measure the two unsplit runs after alignment. Z-10 has removed only the lines it reports at this change.
        private List<ShortLap> ShortLaps(List<PileZoneRow> zones, Dictionary<(Line Line, int Zone), int> changes)
        {
            var result = new List<ShortLap>();
            foreach (var group in changes.GroupBy(pair => pair.Key.Zone))
            {
                int j = group.Key;
                PileZoneRow above = zones[j], below = zones[j + 1];
                double lap = SizeChangeLap(above, below, _raises[j]), shortest = lap;
                bool down = UpperRunsOn(above.Bar, below.Bar);
                int count = 0;
                string reason = null;
                foreach (var pair in group)
                {
                    var runs = pair.Key.Line.Runs;
                    Piece upper = runs[pair.Value], lower = runs[pair.Value + 1];
                    double used = Math.Min(upper.To, lower.To) - Math.Max(upper.From, lower.From);
                    if (used >= lap - Tol) continue;
                    count++;
                    if (used >= shortest) continue;
                    shortest = used;
                    reason = !down && lower.From < -Tol ? "head"
                           : !down && lower.From <= Tol ? "cutOff"
                           : down && upper.To >= zones[zones.Count - 1].To - Tol ? "toe"
                           : upper.From > lower.From + Tol ? "upper" : "lower";
                }
                if (count > 0) result.Add(new ShortLap(above, below, reason, count, shortest, lap));
            }
            return result;
        }

        // The through line establishes the joints, including projection and the crane limit.
        // Match a lower cage only when the added line reaches its foot in the same diameter.
        // Never move a design start down, extend into the head, or reopen a previous stop (#1618).
        private void AlignAddedBars(List<PlacedRun> additions, List<Piece> cages, Line first)
        {
            // A crane may lift several pieces together. Only match a single physical bar.
            var references = new HashSet<(double From, double To, double Bar)>(
                first.Runs.SelectMany(r => StockPieces(r)).Select(p => (p.From, p.To, p.Bar)));
            foreach (PlacedRun added in additions)
            {
                var runs = added.Line.Runs;
                Piece run = runs[added.Run];
                for (int c = cages.Count - 1; c > 0; c--)
                {
                    Piece cage = cages[c];
                    if (cage.From > run.From + Tol) continue;
                    if (cage.From <= Tol || cage.From >= run.From - Tol || run.From >= cage.To - Tol
                        || run.To < cage.To - Tol || !references.Contains((cage.From, cage.To, run.Bar))) break;
                    if (added.Run > 0 && cage.From - runs[added.Run - 1].To < LapEnding(run.Bar, cage.From) - Tol) break;
                    runs[added.Run] = new Piece(cage.From, run.To, run.Bar);
                    break;
                }
            }
        }

        /// <summary>
        /// The cages a pile is made in (#1222), top down, in the levels of the cut. The crane's limit alone decides: a cage gathers
        /// the whole stock bars of <paramref name="first"/>, the bar line that stands in every zone, while their feet are within
        /// the limit of its top, the projection counted. So a joint is a lap that is there anyway, from the lower bar's top to the
        /// upper bar's foot, and one bar longer than the limit is still a cage. Where the bar size changes, the next bar can start
        /// above the last piece of the run before it: the two are one cage, from the higher top. A bar of a zone shorter than its
        /// lap can end above the bar before it: it is in that bar's cage, whose foot stays. No cage starts above the one before
        /// it: the two are one.
        /// <para>The bars of a bundle end level at a joint (the owner, #1222) and lap a stagger apart inside a cage. So a cage
        /// that holds a bundle's lap and is closed by a stock bar ends higher (<see cref="Closing"/>): each bar of the bundle
        /// then has its shorter stock bars in another place, and all their feet are at the joint.</para>
        /// </summary>
        private List<Piece> Cages(List<(Piece Run, int Rank)> fellows, List<Piece> first)
        {
            double stock = _preferences.StockLength, limit = _preferences.CageLimit;
            var cages = new List<Piece>();
            foreach (Piece run in first)
            {
                bool variable = VariableLap(run);
                double NextTop(double end) => end - (variable ? LapEnding(run.Bar, end) : LapLength(BarRole.Longitudinal, run.Bar));
                var laps = new List<double>();      // the feet of this run's stock bars in the cage at hand
                double at = run.From;
                // The walk ends (#1903): each whole bar ends a step or more below the one above it, for its lap cuts a stock bar, and a
                // raised cage still ends below its last bar but one (Closing). A raise is one lap or more, so where there is room for
                // it, the run's longest lap cuts a stock bar too, wherever the raise moves the laps.
                while (true)
                {
                    bool last = run.To - at <= stock + Tol;
                    double foot = last ? run.To : at + stock;
                    double higher = last ? 0 : Closing(fellows, laps, foot, run);
                    int c = cages.Count - 1;
                    // Two that start at one level are one: turned over, they end at one level, and the spiral has no stretch between them.
                    if (c >= 0 && (at < cages[c].From || _turned && at <= cages[c].From + Tol || foot <= cages[c].To + Tol || foot - higher - cages[c].From <= limit + Tol))
                    {
                        cages[c] = new Piece(Math.Min(cages[c].From, at), Math.Max(cages[c].To, foot), cages[c].Bar);
                        for (; c > 0 && cages[c].From < cages[c - 1].From; c--) cages.RemoveAt(c - 1);
                    }
                    else
                    {
                        // The bar above closes its cage.
                        double up = laps.Count > 0 ? Closing(fellows, laps.Take(laps.Count - 1).ToList(), laps[laps.Count - 1], run) : 0;
                        if (up > 0)
                        {
                            cages[c] = new Piece(cages[c].From, cages[c].To - up, cages[c].Bar);
                            // Raising the foot can move the lap out of threes and shorten it.
                            at = NextTop(cages[c].To);
                            last = run.To - at <= stock + Tol;
                            foot = last ? run.To : at + stock;
                        }
                        laps.Clear();
                        cages.Add(new Piece(at, foot, run.Bar));
                    }
                    if (last) break;
                    laps.Add(foot);
                    at = NextTop(foot);
                }
            }
            return cages;
        }

        /// <summary>
        /// The runs of the bars after a bundle's first, in the levels of the cut, each with its rank in the bundle. The joints read the bars
        /// themselves: the zones do not tell whether one goes on, as through a short zone (Z-04) or one that names it single (Z-03) (#2083).
        /// </summary>
        private List<(Piece Run, int Rank)> Fellows(List<Line> lines) =>
            lines.SelectMany(line => line.Runs.Select((run, r) => (Run: Turn(run), Rank: line.Ranks[r]))).Where(f => f.Rank > 0).ToList();

        /// <summary>
        /// How much higher than <paramref name="foot"/>, its last stock bar's, a cage ends so that a bundle's bars, their
        /// <paramref name="laps"/> in it a stagger apart, end level there: the stagger of the bundle's last bar, of those that both lap in the
        /// cage and go on past its foot. 0 where no bundle does, or its laps can't be staggered (K-01), as where the cage would end no lower
        /// than the foot of the bar above, and its last bar would be all lap (#1903).
        /// </summary>
        private double Closing(List<(Piece Run, int Rank)> fellows, List<double> laps, double foot, Piece run)
        {
            if (laps.Count == 0 || _level.Contains(run.Bar)) return 0;
            // A bar that reaches the foot in one stock bar has no lap here to stagger.
            int rank = fellows.Where(f => foot - f.Run.From > _preferences.StockLength + Tol && f.Run.To > foot + Tol).Select(f => f.Rank).DefaultIfEmpty(0).Max();
            double up = _preferences.StockLength - FirstStockBar(rank, LongestLap(run));
            return foot - up > laps[laps.Count - 1] + Tol ? up : 0;
        }

        /// <summary>
        /// In the levels of the cut, no bar crosses a joint between two <paramref name="cages"/> (#1222): a run that starts above a joint and ends below it,
        /// and has no stock lap there already, ends at the upper cage's foot, and its line goes on in the next run from one lap
        /// above it. One that starts within that lap is the lower cage's, whole: its part above the foot would be all lap.
        /// In a type laid with bundles (<paramref name="bundled"/>) a run that also laps inside a cage is parted at a stock lap at the joint too: staggering its laps
        /// would move it. The runs in the order they <paramref name="ended"/>, each with its parts in its place.
        /// </summary>
        private List<PlacedRun> SplitAtJoints(List<PlacedRun> ended, List<Line> lines, List<Piece> cages, List<PileZoneRow> zones, bool bundled)
        {
            if (cages.Count < 2) return ended;
            List<double> joints = cages.Take(cages.Count - 1).Select(cage => cage.To).OrderBy(to => to).ToList();
            var walked = new Dictionary<Line, List<int>>();     // for each run of a line, now, the run it was walked as
            foreach (Line line in lines)
            {
                List<int> of = Enumerable.Range(0, line.Runs.Count).ToList();
                // Along the cut: down the runs, or from the lowest up. What is left of a run to cut is its lower part, or its upper.
                for (int r = FromBottom ? line.Runs.Count - 1 : 0; r >= 0 && r < line.Runs.Count; r += FromBottom ? -1 : 1)
                {
                    for (int c = 1; c < cages.Count; c++)
                    {
                        Piece run = Turn(line.Runs[r]);
                        double foot = cages[c - 1].To, next = foot - LapEnding(run.Bar, foot);
                        if (run.To <= foot + Tol || run.From >= Math.Min(cages[c].From, next) - Tol) continue;
                        List<Piece> cut = CutRun(run, double.NaN).ToList();
                        bool inner = bundled && cut.Take(cut.Count - 1).Any(p => !Holds(joints, p.To));
                        if (!inner && cut.Any(p => Math.Abs(p.To - foot) <= Tol)) continue;
                        double end = FromBottom ? 0 - next : foot;      // where the upper part ends, down the pile
                        line.SplitRun(r, end, FromBottom ? 0 - foot : next, zones.First(zone => end <= zone.To + Tol), FromBottom);
                        of.Insert(r + 1, of[r]);
                        if (!FromBottom) r++;
                    }
                }
                walked.Add(line, of);
            }
            return ended.SelectMany(p => Enumerable.Range(0, p.Line.Runs.Count).Where(r => walked[p.Line][r] == p.Run)
                                                   .Select(r => new PlacedRun(p.Line, r))).ToList();
        }

        /// <summary>
        /// The <paramref name="cages"/> with every bar line in them (#1222): a line of a larger bar than the first starts its
        /// lower cage's bar higher, by its own longer lap, and so does a bundle's staggered bar; the crane lifts that length. A bar is in the
        /// cage its foot is in.
        /// </summary>
        private List<Piece> FullLength(List<Piece> cages, List<Line> lines)
        {
            List<Piece> bars = lines.SelectMany(line => line.Runs.SelectMany((run, r) => CutRun(Turn(run), line.Groups[r].First))).ToList();
            if (FromBottom && cages.Count > 0)
            {
                // Still turned over: the last foot is the pile head. Include the longest projection
                // before assigning bars to cages so that its other end counts in the lift too.
                int last = cages.Count - 1;
                Piece head = cages[last];
                cages = new List<Piece>(cages) { [last] = new Piece(head.From, bars.Max(bar => bar.To), head.Bar) };
            }
            List<Piece> full = cages.Select((cage, c) => new Piece(
                bars.Where(bar => bar.To <= cage.To + Tol && (c == 0 || bar.To > cages[c - 1].To + Tol)).Select(bar => bar.From)
                    .DefaultIfEmpty(cage.From).Min(), cage.To, cage.Bar)).ToList();
            // A returning bar can reach above whole cages that the first line left separate.
            // From the bottom these are feet, which may end inside the cage above (#1903).
            if (!FromBottom)
                for (int c = full.Count - 1; c > 0; c--)
                    if (full[c].From < full[c - 1].From) full.RemoveAt(c - 1);
            return full;
        }

        /// <summary>
        /// The lap where the bar size changes from <paramref name="above"/> to <paramref name="below"/>: the larger bar's,
        /// whichever runs on (#1558). The walk and K-04's suggestion both read it. It stands below the change where the upper bar
        /// runs on, else above it, and is longer where it meets a bundle of three there (#1580): where the upper bar runs on,
        /// from <paramref name="raise"/> mm above the change (#1628).
        /// </summary>
        private double SizeChangeLap(PileZoneRow above, PileZoneRow below, double raise)
        {
            double bar = Math.Max(above.Bar, below.Bar);
            if (!UpperRunsOn(above.Bar, below.Bar)) return LapEnding(bar, below.From);
            double lap = LapLength(BarRole.Longitudinal, bar), longer = lap * BundleFactor(3, bar);
            return BesideThree(above.To - raise, above.To - raise + longer) ? longer : lap;
        }

        private double SizeChangeStart(PileZoneRow above, PileZoneRow below, int index)
        {
            if (UpperRunsOn(above.Bar, below.Bar)) return below.From - Raise(index);
            return Math.Max(0, below.From - SizeChangeLap(above, below, 0));
        }

        /// <summary>How far the lap at the end of the zone at this place is raised, mm; 0 before <see cref="Raises"/> has run.</summary>
        private double Raise(int index) => index < _raises.Length ? _raises[index] : 0;

        /// <summary>
        /// How far each of the type's zones raises the lap at its end (#1628), mm, by its Raise lap by, or by the build that
        /// prices K-04's suggestion. Only the upper bars' run down past the change can rise (the owner, #1447 -7965792946): by
        /// the whole lap at most, never above the lowest start of the bars it joins, which would shorten it, and never so far
        /// that the bars end inside the lap above theirs. K-18 where it is not raised as typed. A bar line keeps its start
        /// <paramref name="through"/> a zone it runs on in.
        /// </summary>
        private double[] Raises(TypeState type, List<PileZoneRow> zones, HashSet<(int Zone, int Line)> through)
        {
            var raises = new double[zones.Count];
            var starts = new List<double>();        // where the bar of each line, by its place, starts
            var reach = new List<(double End, double Change)>();    // where the bar above it ends, and the change they lap at
            for (int j = 0; j < zones.Count; j++)
            {
                var zone = (LongitudinalZoneRow)zones[j];
                var above = j == 0 ? null : (LongitudinalZoneRow)zones[j - 1];
                for (int i = 0; i < zone.Count; i++)
                {
                    bool added = above == null || i >= above.Count;
                    if (i == starts.Count)
                    {
                        starts.Add(0);
                        reach.Add(NoReach);
                    }
                    if (added && above != null && !through.Contains((j - 1, i)))
                    {
                        starts[i] = AddedStart(zone);
                        reach[i] = NoReach;
                    }
                    else if (!added && zone.Bar != above.Bar)
                    {
                        bool down = UpperRunsOn(above.Bar, zone.Bar);
                        double raised = raises[j - 1], lapped = SizeChangeLap(above, zone, raised);
                        starts[i] = down ? zone.From - raised : Math.Max(0, zone.From - lapped);
                        reach[i] = down ? (starts[i] + lapped, zone.From) : NoReach;
                    }
                }
                double typed = j == _riseAt ? _rise : zone.RaiseLapBy ?? 0;
                if (typed <= 0) continue;
                var below = j + 1 == zones.Count ? null : (LongitudinalZoneRow)zones[j + 1];
                if (below == null || below.Bar == zone.Bar) RaiseFinding(type, zone, typed, 0, "size");
                else if (!UpperRunsOn(zone.Bar, below.Bar)) RaiseFinding(type, zone, typed, 0, "above");
                else
                {
                    int joined = (int)Math.Min(zone.Count, below.Count);
                    double room = zone.To - starts.Take(joined).Max();
                    var (end, change) = reach.Take(joined).OrderByDescending(r => r.End).First();
                    double larger = Math.Max(zone.Bar, below.Bar);
                    double single = LapLength(BarRole.Longitudinal, larger), lap = single * BundleFactor(3, larger);
                    double raise = Highest(lap);
                    if (SizeChangeLap(zone, below, raise) < lap - Tol) raise = Highest(lap = single);      // clear of a bundle of three
                    raises[j] = raise;
                    if (raise < typed - Tol)
                        RaiseFinding(type, zone, typed, raise, raise > lap - Tol ? "lap" : raise > room - Tol ? "start" : "lapAbove", change);

                    double Highest(double length) => Math.Max(0, Math.Min(Math.Min(typed, room), Math.Min(length, zone.To + length - end)));
                }
            }
            return raises;
        }

        private static readonly (double End, double Change) NoReach = (double.NegativeInfinity, 0);

        private void RaiseFinding(TypeState type, PileZoneRow zone, double typed, double used, string reason, double change = 0)
        {
            var data = new List<KeyValuePair<string, string>>
            {
                IssueText.Pair("type", type.Mark), IssueText.Pair("typed", typed), IssueText.Computed("used", used),
                IssueText.Pair("reason", reason), IssueText.Pair("to", zone.To),
            };
            if (reason == "lapAbove") data.Add(IssueText.Pair("change", change));
            Add(PileRules.LapNotRaised, IssueSeverity.Warning, Cells(Cell(zone.Table, zone.Row, PileTables.RaiseLapBy)), null, data);
        }

        /// <summary>
        /// Whether the upper bar runs on down where the bar size changes, or else the lower bar runs on up: the larger or the
        /// smaller of the two, as <see cref="mbi.rebarx.core.BarPastSizeChange"/> says (#1558).
        /// </summary>
        private bool UpperRunsOn(double above, double below)
        {
            return above > below == (_preferences.BarPastSizeChange == BarPastSizeChange.Larger);
        }

        /// <summary>
        /// A bar line starts a run in a zone of <paramref name="places"/> places (#1501): it stands at its index among the
        /// lines modulo the places, the bundle's bar of rank its index over them, its laps staggered from those of the run of
        /// the line at that place, the bundle's first bar, which is running there. Single bars are each of rank 0.
        /// </summary>
        private static void StartRun(Line line, List<Line> lines, int places, double projection)
        {
            if (line.Start <= Tol) line.Start = -projection;
            line.Place = line.Index % places;
            line.Rank = line.Index / places;
            line.Anchor = line.Rank == 0 ? double.NaN : lines[line.Place].Start;
        }

        /// <summary>
        /// A bar line's run ends at <paramref name="end"/>, past the end of <paramref name="zone"/>, as
        /// <paramref name="how"/> says: the line keeps it, with its place, its rank and its bundle's first bar, how it ended and
        /// its zone. <see cref="GroupRuns"/> cuts it once every run is known. A run that would end at or
        /// past the last zone ends there (#1547, #1839): it ends at the bottom, not
        /// by a lap, so K-04 suggests no lap rise for it.
        /// </summary>
        private void EndRun(List<PlacedRun> ended, Line line, double end, List<PileZoneRow> zones, PileZoneRow zone,
                            RunEnd how)
        {
            double bottom = zones[zones.Count - 1].To;
            line.EndedIn.Add(zone);
            if (end >= bottom - Tol)
            {
                end = Math.Min(bottom, end);
                zone = zones[zones.Count - 1];
                how = RunEnd.Bottom;
            }
            double start = line.Start;
            line.Ranks.Add(line.Rank);
            line.Anchors.Add(line.Anchor);
            ended.Add(new PlacedRun(line, line.Runs.Count));
            line.Runs.Add(new Piece(start, end, line.Bar));
            line.Places.Add(line.Place);
            line.LapBars.Add(line.LapBar);
            line.Ends.Add(how);
            line.Zones.Add(zone);
        }

        /// <summary>
        /// The groups of the runs, in the order they <paramref name="ended"/>: the bar lines that run alike, a staggered first
        /// bar's length included (#1501). Each place is cut stretch by stretch, the bundle's first bar first
        /// (<see cref="CutPlace"/>), so this waits until every run is known: the walk ends a bundle's last bar before its first.
        /// </summary>
        private List<Group> GroupRuns(List<PlacedRun> ended, List<double> joints)
        {
            var groups = new List<Group>();
            var firsts = new Dictionary<PlacedRun, double>();
            List<PlacedRun> previous = null;
            List<double> cut = null;
            foreach (IGrouping<int, PlacedRun> place in ended.GroupBy(p => p.Line.Places[p.Run]))
            {
                List<PlacedRun> runs = place.OrderBy(p => p.Line.Index).ThenBy(p => FromBottom ? -p.Run : p.Run).ToList();
                if (previous == null || !SameCutInputs(previous, runs))
                    cut = InCutLevels(() => CutPlace(runs, joints));
                previous = runs;
                for (int i = 0; i < runs.Count; i++) firsts[runs[i]] = cut[i];
            }
            foreach (PlacedRun placed in ended)
            {
                Piece run = placed.Line.Runs[placed.Run];
                placed.Line.Groups.Add(AddRun(groups, run.From, run.To, run.Bar, firsts[placed], placed.Line.Zones[placed.Run]));
            }
            return groups;
        }

        // Neighbouring places often have identical cuts. Compare the full inputs to CutPlace within this
        // type, including the line boundaries (runs are in line order) and each rank and anchor used by StaggeredFirst.
        private static bool SameCutInputs(List<PlacedRun> left, List<PlacedRun> right)
        {
            if (left.Count != right.Count) return false;
            for (int i = 0; i < left.Count; i++)
            {
                PlacedRun a = left[i], b = right[i];
                Piece x = a.Line.Runs[a.Run], y = b.Line.Runs[b.Run];
                if (x.From != y.From || x.To != y.To || x.Bar != y.Bar ||
                    a.Line.Ranks[a.Run] != b.Line.Ranks[b.Run] || !a.Line.Anchors[a.Run].Equals(b.Line.Anchors[b.Run])) return false;
                if (i > 0 && (a.Line == left[i - 1].Line) != (b.Line == right[i - 1].Line)) return false;
            }
            return true;
        }

        private Piece RunAsCut(PlacedRun placed) => Turn(placed.Line.Runs[placed.Run]);

        /// <summary>
        /// Cut each stretch with all the plain runs in line order. Only that stretch falls back to the grid (#1726).
        /// </summary>
        private List<double> CutPlace(List<PlacedRun> runs, List<double> feet)
        {
            var grids = runs.Select(StaggeredFirst).ToList();
            if (grids.All(double.IsNaN)) return grids;
            // Find joints before filtering: runs adjacent in a stretch may not be neighbours on their line.
            var fixedLaps = new List<(Line Line, LaidLap lap)>();
            for (int i = 1; i < runs.Count; i++)
            {
                if (runs[i - 1].Line != runs[i].Line) continue;
                Piece lower = RunAsCut(runs[i]);
                double length = Math.Min(RunAsCut(runs[i - 1]).To, lower.To) - lower.From;
                if (length > Tol) fixedLaps.Add((runs[i].Line, new LaidLap(lower.From, length)));
            }
            var firsts = new List<double>(grids);
            foreach (var stretch in BundleStretches(runs, grids))
            {
                var indices = Enumerable.Range(0, runs.Count).Where(i => double.IsNaN(grids[i]) || stretch.Contains(i)).ToList();
                var bars = indices.Select(i => runs[i]).ToList();
                var grid = indices.Select(i => grids[i]).ToList();
                var cuts = CutStretch(bars, grid, feet, fixedLaps.ToList());
                if (fixedLaps.Count > 0)
                {
                    var score = Shortfalls(bars, cuts, feet, fixedLaps);
                    if (score.Worst > Tol)
                    {
                        // Retry the old search, but judge both cuts against the actual overlaps. Keep the old cut on ties.
                        var unmeasured = fixedLaps.Select(x => (x.Line, new LaidLap(x.lap.Top, 0))).ToList();
                        var previous = CutStretch(bars, grid, feet, unmeasured);
                        if (Shortfalls(bars, previous, feet, fixedLaps).CompareTo(score) <= 0) cuts = previous;
                    }
                }
                for (int j = 0; j < indices.Count; j++)
                    if (stretch.Contains(indices[j])) firsts[indices[j]] = cuts[j];
            }
            return firsts;
        }

        // In level order the furthest end includes overlaps through a third run. Touching runs stay together.
        private List<HashSet<int>> BundleStretches(List<PlacedRun> runs, List<double> grids)
        {
            var stretches = new List<HashSet<int>>();
            double end = double.NegativeInfinity;
            foreach (int i in Enumerable.Range(0, runs.Count).Where(i => !double.IsNaN(grids[i]))
                                        .OrderBy(i => RunAsCut(runs[i]).From))
            {
                Piece run = RunAsCut(runs[i]);
                if (run.From >= end + Tol) stretches.Add(new HashSet<int>());
                stretches[stretches.Count - 1].Add(i);
                end = Math.Max(end, run.To);
            }
            return stretches;
        }

        // A stock lap ending at a cage joint is deliberately level (#1222).
        private IEnumerable<LaidLap> Inside(Piece run, double first, List<double> feet) =>
            LapsOf(run, first).Where(lap => feet.All(foot => Math.Abs(lap.Top + lap.Length - foot) > Tol));

        // Count each pair once when adding its stock lap. Two fixed joints cannot be moved by either cut.
        private (double Worst, double Total, int Count) Shortfalls(List<PlacedRun> runs, List<double> cuts,
            List<double> feet, List<(Line Line, LaidLap lap)> fixedLaps)
        {
            var laid = fixedLaps.ToList();
            double worst = 0, total = 0;
            for (int i = 0; i < runs.Count; i++)
            {
                Piece run = RunAsCut(runs[i]);
                if (!RunCuts(run)) continue;
                foreach (var lap in Inside(run, cuts[i], feet))
                {
                    foreach (var other in laid)
                    {
                        if (other.Line == runs[i].Line) continue;
                        double shortfall = Shortfall(lap, other.lap);
                        worst = Math.Max(worst, shortfall);
                        total += Math.Max(0, shortfall);
                    }
                    laid.Add((runs[i].Line, lap));
                }
            }
            return (Math.Round(worst, 3), Math.Round(total, 3), laid.Count - fixedLaps.Count);
        }

        /// <summary>
        /// Prefer whole stock (#1624), then the rank's grid, then the longest first piece that clears.
        /// Where lap lengths vary (#1580), retry without the preference for whole stock.
        /// If the third member still cannot fit, revisit the earlier cut (#1846).
        /// </summary>
        private List<double> CutStretch(List<PlacedRun> runs, List<double> grids, List<double> feet,
                                        List<(Line Line, LaidLap lap)> laid)
        {
            var firsts = new List<double>(grids);
            var before = new int[runs.Count];
            int joints = laid.Count;
            if (Fit(0, true) == runs.Count) return firsts;
            if (runs.Any(p => VariableLap(RunAsCut(p))))
            {
                Trim(joints);
                int failed = Fit(0, false);
                if (failed == runs.Count) return firsts;

                // Only change one earlier choice at a time, most recent first. Refit the remaining runs,
                // including the third bar, on the cutting step. No recursive search over chains of zones.
                for (int i = failed - 1; i >= 0; i--)
                {
                    PlacedRun p = runs[i];
                    Trim(before[i]);
                    if (p.Line == runs[failed].Line || double.IsNaN(grids[i])) continue;
                    foreach (double alternative in Choices(i, false).Skip(1))
                    {
                        Trim(before[i]);
                        Lay(i, alternative);
                        if (Fit(i + 1, false) == runs.Count) return firsts;
                    }
                }
            }
            // Keep the bars drawable even when no candidate clears. K-14 checks the actual final laps.
            return grids;

            void Trim(int count) => laid.RemoveRange(count, laid.Count - count);

            void Lay(int i, double first)
            {
                PlacedRun p = runs[i];
                firsts[i] = first;
                Piece run = RunAsCut(p);
                if (RunCuts(run)) laid.AddRange(Inside(run, first, feet).Select(lap => (p.Line, lap)));
            }

            int Fit(int start, bool plain)
            {
                for (int i = start; i < runs.Count; i++)
                {
                    before[i] = laid.Count;
                    using (var choices = Choices(i, plain).GetEnumerator())
                    {
                        if (!choices.MoveNext()) return i;
                        Lay(i, choices.Current);
                    }
                }
                return runs.Count;
            }

            IEnumerable<double> Choices(int i, bool plain)
            {
                PlacedRun p = runs[i];
                double grid = grids[i];
                if (double.IsNaN(grid))
                {
                    yield return double.NaN;
                    yield break;
                }
                Piece run = RunAsCut(p);
                var others = laid.Where(x => x.Line != p.Line).Select(x => x.lap).ToList();
                bool Clears(double first) => Inside(run, first, feet).All(x => others.All(y =>
                    y.Length == 0 ? Math.Abs(x.Top - y.Top) >= Stagger(x.Length) - Tol : Shortfall(x, y) <= Tol));
                if (plain && Clears(double.NaN)) yield return double.NaN;
                if (Clears(grid)) yield return grid;
                foreach (double first in LongestFirst(run, others))
                    if (!SameFirst(grid, first) && Clears(first)) yield return first;
            }
        }

        /// <summary>
        /// The first bars of <paramref name="run"/> that set one of its laps just a stagger above one of
        /// <paramref name="others"/>, rounded down to the step, the longest first: the longest first bar that clears them all
        /// is one of these (#1624).
        /// </summary>
        private IEnumerable<double> LongestFirst(Piece run, List<LaidLap> others)
        {
            double stock = _preferences.StockLength;
            if (VariableLap(run)) return LongestFirstBesideThree(run, others);
            double lap = LapLength(BarRole.Longitudinal, run.Bar);
            double pitch = stock - lap;
            int laps = (int)Math.Ceiling((run.To - run.From) / pitch) + 1;
            return others.SelectMany(y => Enumerable.Range(0, laps)
                                                    .Select(n => (double)BarCutting.RoundDown(y.Top - Apart(lap, y.Length) + lap - run.From - n * pitch, _step)))
                         .Where(first => first > lap + Tol && first < stock).Distinct().OrderByDescending(first => first);
        }

        /// <summary>
        /// <see cref="LongestFirst"/> where the run's laps differ in length (#1580): from each lap that would stand just a
        /// stagger above one of <paramref name="others"/>, back up the run, each lap as long as it is where it stands.
        /// </summary>
        private IEnumerable<double> LongestFirstBesideThree(Piece run, List<LaidLap> others)
        {
            double stock = _preferences.StockLength, single = LapLength(BarRole.Longitudinal, run.Bar);
            double[] lengths = { single, single * BundleFactor(3, run.Bar) };
            var firsts = new HashSet<double>();
            var tried = new Stack<LaidLap>(others.SelectMany(y => lengths.Select(own => new LaidLap(y.Top - Apart(own, y.Length), own))));
            foreach (KeyValuePair<double, double> three in Threes)
            {
                // Where the length jumps, a lap just a stagger off can fall in the gap: the last that touches a bundle of three
                // from below, and the last that ends above one.
                tried.Push(new LaidLap(three.Value - _step, lengths[1]));
                tried.Push(new LaidLap(three.Key - lengths[0], lengths[0]));
            }
            while (tried.Count > 0)
            {
                LaidLap lap = tried.Pop();
                double end = lap.Top + lap.Length;
                if (end <= run.From || LapEnding(run.Bar, end) != lap.Length) continue;
                firsts.Add(BarCutting.RoundDown(end - run.From, _step));
                foreach (double above in lengths) tried.Push(new LaidLap(end - stock, above));
            }
            return firsts.Where(first => first > LapEnding(run.Bar, run.From + first) + Tol && first < stock)
                         .OrderByDescending(first => first);
        }

        /// <summary>The laps of <paramref name="run"/>, cut with <paramref name="first"/> (<see cref="CutRun"/>).</summary>
        private List<LaidLap> LapsOf(Piece run, double first)
        {
            List<Piece> pieces = CutRun(run, first).ToList();
            return pieces.Skip(1).Select((p, i) => new LaidLap(p.From, pieces[i].To - p.From)).ToList();
        }

        // K-14 uses the actual overlaps, including joints between runs. K-01 checks stock before cutting and
        // cannot see a shortfall caused by a change of lap length. Report the worst pair once per pile type.
        private void CheckBundleStagger(TypeState type, List<PileZoneRow> zones, List<CageLine> lines, List<Piece> cages)
        {
            if (!zones.Any(z => ((LongitudinalZoneRow)z).BarsPerBundle > 1)) return;
            CageLineLap upper = null, lower = null;
            double worst = Tol;
            // K-15 covers the deliberately level joints. K-14 only compares laps within cages.
            // A joint's laps end at the upper cage's foot, or, cut from the bottom, start at the lower cage's top.
            var feet = (FromBottom ? cages.Skip(1).Select(c => c.From) : cages.Take(cages.Count - 1).Select(c => c.To)).OrderBy(x => x).ToList();
            var laps = lines.SelectMany(line => line.Laps.Where(lap => !Holds(feet, FromBottom ? lap.From : lap.To)).Select(lap => (line, lap)));
            foreach (var place in laps.GroupBy(x => x.lap.Below.Place).OrderBy(group => group.Key))
            {
                // Coincident starts have no upper bar. Take the longer overlap for the required stagger,
                // then use the mark so that the line ending first cannot change the reported pair.
                // Not OrderBy: on .NET Framework it takes the square of the laps where two sorted lines come one after the other (#1903).
                // Laps alike in all three give the same finding, whichever comes first.
                var ordered = place.ToList();
                ordered.Sort((x, y) =>
                {
                    int by = x.lap.From.CompareTo(y.lap.From);
                    if (by == 0) by = y.lap.Length.CompareTo(x.lap.Length);
                    return by != 0 ? by : string.CompareOrdinal(x.lap.Below.Mark, y.lap.Below.Mark);
                });
                double longest = ordered.Max(x => x.lap.Length);
                for (int i = 0; i < ordered.Count; i++)
                {
                    var a = ordered[i].lap;
                    double limit = Apart(a.Length, longest);
                    for (int j = i + 1; j < ordered.Count; j++)
                    {
                        var b = ordered[j].lap;
                        double distance = b.From - a.From;
                        if (distance >= limit - Tol) break;
                        if (ordered[i].line == ordered[j].line) continue;
                        double shortfall = Apart(a.Length, b.Length) - distance;
                        if (shortfall <= worst) continue;
                        upper = a;
                        lower = b;
                        worst = shortfall;
                    }
                }
            }
            if (upper == null) return;
            var cells = new List<SourceRef> { Cell(PileTables.Settings, 0, PileTables.BundleLapStagger),
                                              Cell(PileTables.Settings, 0, PileTables.StockLength) };
            cells.AddRange(zones.Where(z => ((LongitudinalZoneRow)z).BarsPerBundle > 1)
                                .Select(z => Cell(z.Table, z.Row, PileTables.BarsPerBundle)));
            Add(PileRules.BundleStaggerShort, IssueSeverity.Warning, cells, null,
                new[] { IssueText.Pair("type", type.Mark), IssueText.Pair("upper", upper.Below.Mark),
                        IssueText.Pair("lower", lower.Below.Mark), IssueText.Computed("from", upper.From),
                        IssueText.Computed("to", lower.From), IssueText.Computed("actual", lower.From - upper.From),
                        IssueText.Computed("required", Apart(upper.Length, lower.Length)) });
        }

        /// <summary>Required stagger minus the distance between lap starts, in mm. A negative value means clearance.</summary>
        private double Shortfall(LaidLap one, LaidLap other)
        {
            LaidLap upper = one.Top < other.Top ? one : other, lower = one.Top < other.Top ? other : one;
            return Apart(upper.Length, lower.Length) - (lower.Top - upper.Top);
        }

        /// <summary>
        /// The length of the first stock bar, on its rank's grid, of the run of a bundle's bar of rank 1 or more (#1501); NaN for a bar of rank 0, a run no longer than a stock bar, or a lap of half a stock
        /// bar or more (K-01). The bars of the line's rank end their first stock bar <see cref="FirstStockBar"/> below the
        /// start of the run of their bundle's first bar, then a stock bar less a lap further on each time: the run's first
        /// bar ends at the first such end more than a lap below its start.
        /// </summary>
        private double StaggeredFirst(PlacedRun placed)
        {
            Piece run = RunAsCut(placed);
            int rank = placed.Line.Ranks[placed.Run];
            double start = run.From, end = run.To, anchor = placed.Line.Anchors[placed.Run];
            double stock = _preferences.StockLength;
            if (rank == 0 || _level.Contains(run.Bar) || end - start <= stock + Tol || !RunCuts(run)) return double.NaN;
            double lap = LongestLap(run);
            if (VariableLap(run))
            {
                // The same ends, each as far above an end of the bundle's first bar, whose laps differ (#1580).
                double above = stock - FirstStockBar(rank, lap), at = anchor + stock;
                while (at - above <= start + LapEnding(run.Bar, at - above) + Tol) at += stock - LapEnding(run.Bar, at);
                // The anchor can advance by a short lap's pitch while this bar still needs the longer lap.
                // In that gap the next grid point is out of stock. Let CutPlace try full stock and shorter cuts.
                return Math.Min(stock, at - above - start);
            }
            double pitch = stock - lap;
            double ends = anchor + FirstStockBar(rank, lap);
            double n = Math.Floor((start + lap - ends + Tol) / pitch) + 1;
            return ends + n * pitch - start;
        }

        private static Group AddRun(List<Group> groups, double start, double end, double bar, double first, PileZoneRow zone)
        {
            Group same = groups.FirstOrDefault(g => Math.Abs(g.Start - start) < Tol && Math.Abs(g.End - end) < Tol && g.Bar == bar
                                                    && SameFirst(g.First, first));
            if (same != null) same.Lines++;
            else groups.Add(same = new Group(start, end, bar, first, zone));
            return same;
        }

        /// <summary>Two first bars alike: both whole stock bars (NaN), or both staggered and as long.</summary>
        private static bool SameFirst(double one, double other)
        {
            return double.IsNaN(one) ? double.IsNaN(other) : !double.IsNaN(other) && Math.Abs(one - other) < Tol;
        }

        /// <summary>A longitudinal zone's bars per bundle: 1 when blank, single bars (#1501). Read where V-01 passed it.</summary>
        private static int BarsPerBundle(LongitudinalZoneRow zone)
        {
            return double.IsNaN(zone.BarsPerBundle) ? 1 : (int)zone.BarsPerBundle;
        }

        /// <summary>
        /// Each run cut from stock bars lapped by its own bar's lap; runs from the top first, the longest first, the larger
        /// bar first, the run whose first bar is a whole stock bar first, then the longest first bar (#1501). A run that
        /// projects into the pile cap is ordered as starting at the top, so a projection renumbers no mark. A staggered
        /// bundle bar's run has its first bar, its cut length rounded up to the step, then the rest cut from that bar's lap;
        /// a first bar cut as long as the run's whole stock bars is one of them (<see cref="OwnFirst"/>).
        /// </summary>
        private IEnumerable<Pending> LongitudinalBars(List<Group> runs)
        {
            double stock = _preferences.StockLength;
            var bars = new List<Pending>();
            foreach (Group group in runs.OrderBy(g => Math.Max(0, g.Start)).ThenByDescending(g => g.End).ThenByDescending(g => g.Bar)
                                        .ThenByDescending(g => double.IsNaN(g.First) ? double.PositiveInfinity : g.First).ThenBy(g => g.Start))
            {
                bool staggered = !double.IsNaN(group.First);
                List<Piece> pieces = PiecesAsCut(new Piece(group.Start, group.End, group.Bar), group.First);
                Piece lastBar = pieces[pieces.Count - 1];
                var cut = new BarRun(pieces.Count - (staggered ? 1 : 0), BarCutting.RoundUp(lastBar.To - lastBar.From, _step));
                bool ownFirst = OwnFirst(group, cut);
                if (ownFirst)
                {
                    int first = BarCutting.RoundUp(group.First, _step);
                    bars.Add(new Pending(BarRole.Longitudinal, BarShape.Straight, group.Bar, first, group.Lines, first, null, null,
                                         group.Start, group.End) { Group = group });
                }
                if (cut.FullBars > 0)
                {
                    int full = BarCutting.RoundUp(stock, _step);
                    int perLine = cut.FullBars + (staggered && !ownFirst ? 1 : 0);
                    bars.Add(new Pending(BarRole.Longitudinal, BarShape.Straight, group.Bar, full, group.Lines * perLine,
                                         full, null, null, group.Start, group.End) { Group = group });
                }
                bars.Add(new Pending(BarRole.Longitudinal, BarShape.Straight, group.Bar, cut.LastLength, group.Lines,
                                     cut.LastLength, null, null, group.Start, group.End) { Group = group });
            }
            return bars;
        }

        /// <summary>
        /// A staggered bundle bar's first stock bar has a mark of its own (#1501), but for one whose cut length, rounded up
        /// to the step, is a whole stock bar's where <paramref name="cut"/>, the rest of its run, takes whole stock bars too:
        /// that bar is one of them, under their mark, so no two marks are one bar (#1582's review). Its place on the line,
        /// and its laps, stay where the stagger puts them.
        /// </summary>
        private bool OwnFirst(Group group, BarRun cut)
        {
            return !double.IsNaN(group.First)
                   && !(cut.FullBars > 0 && BarCutting.RoundUp(group.First, _step) == BarCutting.RoundUp(_preferences.StockLength, _step));
        }

        /// <summary>
        /// Every longitudinal bar line, each with its stock bars top down, marked with the longitudinal
        /// <see cref="ScheduleBar"/> each is counted in, and numbered with the run it is cut for (<see cref="CageBar.Run"/>)
        /// and that run's place (<see cref="CageBar.Place"/>). Each line has its laps too (<see cref="LineLaps"/>).
        /// </summary>
        private List<CageLine> CageLines(Arrangement arrangement, Dictionary<Group, List<BarPlacement>> barsOf,
                                         Dictionary<Group, int> runs)
        {
            var lines = new List<CageLine>(arrangement.Lines.Count);
            foreach (Line line in arrangement.Lines)
            {
                List<StockBar> cut = StockBars(line, barsOf).ToList();
                List<CageBar> bars = cut.Select(b => new CageBar(b.Placement.Mark, b.Piece.From, b.Piece.To, b.Piece.Bar, runs[b.Group],
                                                                 line.Places[b.Run])).ToList();
                lines.Add(new CageLine(bars, LineLaps(line, cut, bars)));
            }
            return lines;
        }

        /// <summary>
        /// A bar line's laps, in its bars' order (#1583), from the stock bars <paramref name="cut"/> and the cage's
        /// <paramref name="bars"/> made of them: inside a run, where two of its bars overlap, sized by the run's bar; between two
        /// runs, where the runs overlap, though a run's last bar can start inside that lap, sized by
        /// the larger bar where the bar size changes. An overlap that is not as long as that bar's lap, or
        /// that no lap rule made, is sized by none (NaN).
        /// </summary>
        private IEnumerable<CageLineLap> LineLaps(Line line, List<StockBar> cut, List<CageBar> bars)
        {
            for (int k = 1; k < bars.Count; k++)
            {
                int run = cut[k].Run;
                bool starts = run != cut[k - 1].Run;        // the first bar of the line's next run
                Piece above = starts ? line.Runs[run - 1] : cut[k - 1].Piece, below = starts ? line.Runs[run] : cut[k].Piece;
                double from = Math.Max(above.From, below.From), to = Math.Min(above.To, below.To);
                if (to - from <= Tol) continue;
                double bar = starts ? line.LapBars[run] : bars[k].Bar;
                if (!double.IsNaN(bar) && !IsLap(to - from, bar)) bar = double.NaN;
                yield return new CageLineLap(bars[k - 1], bars[k], from, to, bar);
            }
        }

        /// <summary>Whether a length is the lap of a bar of <paramref name="bar"/> mm, or a bundle of three's (#1580).</summary>
        private bool IsLap(double length, double bar)
        {
            double lap = LapLength(BarRole.Longitudinal, bar);
            return Math.Abs(length - lap) <= Tol
                   || _threes.Count > 0 && Math.Abs(length - lap * BundleFactor(3, bar)) <= Tol;
        }

        /// <summary>
        /// Each longitudinal run's number (<see cref="CageBar.Run"/>), from 1, in the order its first bar comes among
        /// <paramref name="bars"/>.
        /// </summary>
        private static Dictionary<Group, int> RunsOf(List<Pending> bars)
        {
            var runs = new Dictionary<Group, int>();
            foreach (Pending p in bars)
                if (p.Group != null && !runs.ContainsKey(p.Group)) runs.Add(p.Group, runs.Count + 1);
            return runs;
        }

        /// <summary>
        /// Each group's longitudinal bars, in the order it gave them (bars[i] stands at placements[i]): its first stock bar if it has a
        /// mark of its own, its whole ones, its last. Two of them can share a mark (#1459), so a bar is found by its place in this list.
        /// </summary>
        private static Dictionary<Group, List<BarPlacement>> BarsOf(List<Pending> bars, List<BarPlacement> placements)
        {
            var barsOf = new Dictionary<Group, List<BarPlacement>>();
            for (int i = 0; i < bars.Count; i++)
            {
                if (bars[i].Group == null) continue;
                if (!barsOf.TryGetValue(bars[i].Group, out List<BarPlacement> own)) barsOf.Add(bars[i].Group, own = new List<BarPlacement>());
                own.Add(placements[i]);
            }
            return barsOf;
        }

        /// <summary>
        /// A bar line's stock bars, top down, run by run: each with the bars it is one of, its group's last for a
        /// run's last bar and its first for the others, but in a staggered bundle bar's run whose first bar has a mark of its
        /// own (<see cref="OwnFirst"/>), its second for the whole stock bars after that bar (#1501); and its place in its run.
        /// Only such a run gives three.
        /// </summary>
        private IEnumerable<StockBar> StockBars(Line line, Dictionary<Group, List<BarPlacement>> barsOf)
        {
            for (int r = 0; r < line.Runs.Count; r++)
            {
                Group group = line.Groups[r];
                List<BarPlacement> own = barsOf[group];
                List<Piece> pieces = StockPieces(line.Runs[r], group.First);
                for (int k = 0; k < pieces.Count; k++)
                {
                    int i = FromBottom ? pieces.Count - 1 - k : k;      // its place in the order of the cut
                    bool last = i == pieces.Count - 1;
                    BarPlacement placement = last ? own[own.Count - 1] : i > 0 && own.Count == 3 ? own[1] : own[0];
                    yield return new StockBar(pieces[k], placement, group, i, last, r);
                }
            }
        }

        /// <summary>
        /// K-04, K-05 and K-06, the cutting notices the owner approved on #1447 («Build as proposed (Rec.)»,
        /// issuecomment-7950120655): Info on how each longitudinal run is cut, which stops nothing. A run cut from more than
        /// one stock bar gets one notice, K-04 where half or more of its last bar is lap, else K-06 with where each of its laps
        /// runs; then K-05 where its last bar's lap with the bar above has a third bar beside it on some bar line. The runs go
        /// in mark order, and each notice cites the zone its run ends in, by its To, and the stock length. K-04 suggests how
        /// far to raise the lap that ends its run where the bar size changes, so that the run is cut from one stock bar fewer,
        /// where that can be done (<see cref="LapRise"/>); <paramref name="kgPerPile"/> is the type's, which the suggestion's kg are
        /// counted from.
        /// </summary>
        private void CuttingNotices(TypeState type, Arrangement arrangement, Dictionary<Group, List<BarPlacement>> barsOf,
                                    List<PileZoneRow> zones, double kgPerPile)
        {
            // K-05 once a run, of its last bar's lap with a third bar beside it, as #1447's row B has it: the overlap that
            // starts highest, then the shorter, then the third bar first in mark order, so the bar lines' order changes
            // nothing. Every line is read, for one group's lines need not hold the same bars (#1447: on a line that stops,
            // nothing is beside the lap). A full bar's lap is left to S-01, which warns where any lap crowds the bars.
            // Read by run and by the bars' place in it, never by mark, which two bars can share (#1459).
            List<Group> groups = barsOf.Keys.OrderBy(g => barsOf[g][0].Run).ToList();
            List<BarPlacement> order = groups.SelectMany(g => barsOf[g]).ToList();
            var onLap = new Dictionary<Group, LapBeside>();
            foreach (Line line in arrangement.Lines)
            {
                List<StockBar> all = StockBars(line, barsOf).ToList();
                for (int k = 0; k < all.Count; k++)
                {
                    StockBar bar = all[k];
                    if (bar.Place == 0 || !bar.Last) continue;      // row B is a run's last bar; its first laps none
                    int n = FromBottom ? k + 1 : k - 1;     // the bar it laps
                    StockBar above = all[n];
                    Piece lapped = FromBottom ? new Piece(above.Piece.From, bar.Piece.To, bar.Piece.Bar) : new Piece(bar.Piece.From, above.Piece.To, bar.Piece.Bar);
                    for (int c = 0; c < all.Count; c++)
                    {
                        if (c == k || c == n) continue;
                        double from = Math.Max(lapped.From, all[c].Piece.From), to = Math.Min(lapped.To, all[c].Piece.To);
                        if (to - from <= Tol) continue;
                        var found = new LapBeside(above.Placement.Mark, all[c].Placement.Mark, order.IndexOf(all[c].Placement), from, to);
                        if (!onLap.TryGetValue(bar.Group, out LapBeside kept) || found.Before(kept)) onLap[bar.Group] = found;
                    }
                }
            }

            double stock = _preferences.StockLength;
            foreach (Group group in groups)
            {
                List<BarPlacement> own = barsOf[group];
                ScheduleBar last = own[own.Count - 1].Bar;
                SourceRef[] cells = Cells(Cell(group.EndZone.Table, group.EndZone.Row, PileTables.To),
                                          Cell(PileTables.Settings, 0, PileTables.StockLength));
                if (own.Count > 1)
                {
                    // Lap j joins stock bar j - 1 to bar j, where StockPieces cuts them for the drawn cage lines too.
                    List<Piece> pieces = PiecesAsCut(new Piece(group.Start, group.End, group.Bar), group.First);
                    Piece end = LapOf(pieces[pieces.Count - 2], pieces[pieces.Count - 1]);      // the last
                    double lap = !BesideThree(group.Start, group.End) ? LapLength(BarRole.Longitudinal, group.Bar)
                                 : InCutLevels(() => LapEnding(group.Bar, Turn(end).To));
                    double run = group.End - group.Start;
                    if (2 * lap >= last.Length - Tol)
                    {
                        var data = new List<KeyValuePair<string, string>>
                        {
                            IssueText.Pair(CuttingKeys.Type, type.Mark), IssueText.Pair(CuttingKeys.Mark, last.Mark),
                            IssueText.Pair(CuttingKeys.Length, (long)last.Length), IssueText.Pair(CuttingKeys.Lap, lap),
                            IssueText.Pair(CuttingKeys.Excess, last.Length - lap), IssueText.Pair(CuttingKeys.Bar, group.Bar),
                            IssueText.Pair(CuttingKeys.Run, run), IssueText.Pair(CuttingKeys.Stock, stock),
                        };
                        if (_suggest) data.AddRange(LapRise(type, arrangement, group, zones, kgPerPile));
                        Add(PileRules.LastBarHalfLap, IssueSeverity.Info, cells, null, data);
                    }
                    else
                    {
                        int laps = pieces.Count - 1;
                        var data = new List<KeyValuePair<string, string>>
                        {
                            IssueText.Pair(CuttingKeys.Type, type.Mark), IssueText.Pair(CuttingKeys.First, own[0].Mark),
                            IssueText.Pair(CuttingKeys.Last, last.Mark), IssueText.Pair(CuttingKeys.Bar, group.Bar),
                            IssueText.Pair(CuttingKeys.Run, run), IssueText.Pair(CuttingKeys.Stock, stock),
                            IssueText.Pair(CuttingKeys.Laps, (long)laps),
                        };
                        if (!double.IsNaN(group.First) && own.Count == 3)       // a staggered run's whole stock bars (#1501)
                            data.Add(IssueText.Pair(CuttingKeys.Full, own[1].Mark));
                        for (int j = 1; j <= laps; j++)
                        {
                            Piece at = LapOf(pieces[j - 1], pieces[j]);
                            data.Add(IssueText.Pair(CuttingKeys.LapFrom(j), at.From));
                            data.Add(IssueText.Pair(CuttingKeys.LapTo(j), at.To));
                        }
                        Add(PileRules.RunOverStock, IssueSeverity.Info, cells, null, data);
                    }
                }
                if (onLap.TryGetValue(group, out LapBeside crowded))
                    Add(PileRules.LapOnLap, IssueSeverity.Info, cells, null,
                        new[] { IssueText.Pair(CuttingKeys.Type, type.Mark), IssueText.Pair(CuttingKeys.Mark, last.Mark),
                                IssueText.Pair(CuttingKeys.Lapped, crowded.Lapped), IssueText.Pair(CuttingKeys.Beside, crowded.Beside),
                                IssueText.Pair(CuttingKeys.From, crowded.From), IssueText.Pair(CuttingKeys.To, crowded.To) });
            }
        }

        /// <summary>
        /// K-04's suggestion (#1447): the zones' Lengths are the designer's, but the lap where the bar size changes may rise
        /// (the owner, -7965792946) until the run's last bar is gone («لحد ما احل المشكلة»). A run whose every bar line ends
        /// where the size changes, the upper bars running down past it, is cut from one stock bar fewer when that lap rises by
        /// the run's length past where its last bar but one ends, rounded up to the step the bars are cut to: for a run of
        /// two, past one stock bar, so the upper bar is a whole one. Never by more than the whole lap, even where all of it
        /// then lies in the upper zone, nor so far that the lap starts at the cut-off or above it, in the pile cap. The
        /// settings still place the lap: the message suggests the rise (-7965930660). The core builds the type again with
        /// that lap raised: the change in its kg a pile is the suggestion's, and every other run the rise cuts from more stock
        /// bars is named, by its bar lines, how and where they end, the stock bars that held them and those that then do
        /// (question 3, -7958877657; #1595's review). There is none where that build stops a bar type the schedule does not,
        /// cuts a line of the run from other than one stock bar fewer, or cuts another run that ends at that lap from fewer
        /// whole stock bars: the owner wastes no upper bar («مش عاوز اقلل من السيخ العلوى علشان مهدرش حديد»,
        /// -7965792946; their answer, -7979059092).
        /// </summary>
        private List<KeyValuePair<string, string>> LapRise(TypeState type, Arrangement arrangement, Group group,
                                                           List<PileZoneRow> zones, double kgPerPile)
        {
            var none = new List<KeyValuePair<string, string>>();
            if (arrangement.Lines.Any(l => l.Groups.Where((g, r) => g == group && l.Ends[r] != RunEnd.SizeChange).Any()))
                return none;        // a line of the run stops or reaches the bottom: no lap ends it there
            int k = zones.IndexOf(group.EndZone);
            if (k < 0 || k == zones.Count - 1) return none;
            if (!UpperRunsOn(zones[k].Bar, zones[k + 1].Bar)) return none;      // the lap lies wholly in zone k already
            // Two stock bars or more, as K-04 names a run of two marks or more: the run may end where its last bar but one
            // does, and a run of two once a stock bar holds it, its first bar staggered or not (#1501).
            List<Piece> pieces = PiecesAsCut(new Piece(group.Start, group.End, group.Bar), group.First).Select(Turn).ToList();
            Piece run = Turn(new Piece(group.Start, group.End, group.Bar));
            double fits = pieces.Count == 2 ? run.From + _preferences.StockLength : pieces[pieces.Count - 2].To;
            // From where the settings place the lap: the number to type in Raise lap by (#1628). Raised to where three bars stand
            // together, the lap is longer (#1580).
            double typed = _raises[k], placed = SizeChangeLap(zones[k], zones[k + 1], typed);
            double rise = BarCutting.RoundUp(typed + run.To - fits, _step);
            double lap = SizeChangeLap(zones[k], zones[k + 1], rise);
            if (lap > placed + Tol) rise = BarCutting.RoundUp(typed + run.To - fits + lap - placed, _step);
            double to = zones[k].To;
            if (rise > lap + Tol) return none;      // past the whole lap, the owner's limit
            if (to - rise <= Tol) return none;      // the lap would start at the cut-off or above it, in the pile cap

            // The type alone, its zones as typed: its bars and kg do not depend on the other types.
            Func<string, bool> mine = mark => PileMarks.Comparer.Equals(Trim(mark), type.Mark);
            var project = new PileProject(_preferences, new[] { type.Row }, _project.Longitudinal.Where(z => mine(z.Type)),
                _project.Spiral.Where(z => mine(z.Type)), _project.Rings.Where(z => mine(z.Type)),
                _project.Piles.Where(p => mine(p.Type)), _project.Caps);
            var pricing = new PileScheduleBuilder(project, k, rise);
            PileSchedule priced = pricing.Build();
            // Nor above the start of a bar the lap joins, which would shorten it (#1628).
            if (pricing.Raise(k) < rise - Tol) return none;
            Arrangement now = pricing._priced;
            if (priced.Types.Count != 1 || now == null || now.Lines.Count != arrangement.Lines.Count) return none;
            PileTypeSchedule after = priced.Types[0];
            if (!new HashSet<BarRole>(after.Blocked).SetEquals(type.Blocked)) return none;
            // Nor where the raised lap leaves a ring no room, or runs bars into each other, that the schedule does not.
            Func<IEnumerable<Issue>, int> noRoom = found => found.Count(i => i.RuleId == PileRules.NoRoom && i.Data["type"] == type.Mark);
            if (noRoom(priced.Issues) > noRoom(_issues) || after.BarsCollide && !type.BarsCollide) return none;
            // The joint moves with the lap, and no rise takes a cage over the crane's limit (the owner, #1447).
            if (now.Cages.Any(c => c.To - c.From > _preferences.CageLimit + Tol)) return none;

            // The rise moves one lap alone, so each bar line keeps its runs, in the same order: the run's own lines must now
            // take one stock bar fewer; no other run that ends at the raised lap may lose a whole stock bar, cut short (the
            // owner's answer, -7979059092), while one lower down may, where a bundle's staggered first bar moves and evens
            // out its bars (#1501); and each other run that now takes more is named, its lines by how and where they end and
            // how many stock bars held them and then do: the lines of one run can end in different zones (#1595's review).
            var longer = new List<Longer>();
            for (int i = 0; i < arrangement.Lines.Count; i++)
            {
                Line was = arrangement.Lines[i], line = now.Lines[i];
                if (line.Runs.Count != was.Runs.Count) return none;
                for (int r = 0; r < was.Runs.Count; r++)
                {
                    List<Piece> wasCut = PiecesOf(was, r), nowCut = PiecesOf(line, r);
                    int held = wasCut.Count, bars = nowCut.Count;
                    if (was.Groups[r] == group)
                    {
                        if (bars != held - 1) return none;
                        continue;
                    }
                    // By row: the two builds each make their own copy of a zone V-01 repaired (#3014).
                    bool atTheLap = line.Ends[r] == RunEnd.SizeChange && line.Zones[r].Row == zones[k].Row;
                    if (atTheLap && Whole(nowCut) < Whole(wasCut)) return none;
                    if (bars <= held) continue;
                    Longer same = longer.FirstOrDefault(l => l.Alike(line.Runs[r], line.Ends[r], line.Zones[r], held, bars));
                    if (same == null) longer.Add(same = new Longer(line.Runs[r], line.Ends[r], line.Zones[r], held, bars));
                    same.Lines++;
                }
            }
            // A run cut at a cage joint ends there whatever the zones say, so the words can't name its end.
            if (longer.Any(l => l.End == RunEnd.Joint)) return none;
            // In mark order, as LongitudinalBars orders the runs; one run's lines by how, then where they end, then by the
            // stock bars that held them and then do.
            longer = longer.OrderBy(l => Math.Max(0, l.Run.From)).ThenByDescending(l => l.Run.To).ThenByDescending(l => l.Run.Bar)
                           .ThenBy(l => l.End).ThenBy(l => zones.FindIndex(z => z.Row == l.Zone.Row)).ThenBy(l => l.Held).ThenBy(l => l.Bars)
                           .ToList();

            // The lap ran from zone k's To down one lap; it rises, the zones as they are.
            var data = new List<KeyValuePair<string, string>>
            {
                IssueText.Pair(CuttingKeys.NextBar, zones[k + 1].Bar), IssueText.Pair(CuttingKeys.Rise, rise),
                IssueText.Pair(CuttingKeys.RaisedFrom, to - rise), IssueText.Pair(CuttingKeys.RaisedTo, to + lap - rise),
                IssueText.Pair(CuttingKeys.RaisedBars, (long)(pieces.Count - 1)),
                IssueText.Pair(CuttingKeys.Kg, after.KgPerPile - kgPerPile), IssueText.Pair(CuttingKeys.Longer, (long)longer.Count),
            };
            if (typed > 0) data.Add(IssueText.Pair(CuttingKeys.Raised, typed));
            for (int j = 1; j <= longer.Count; j++)
            {
                Longer l = longer[j - 1];
                // The priced build reads the same rows even when V-01 substitutes a usable value (#1839).
                data.Add(IssueText.Pair(CuttingKeys.LongerBar(j), l.Run.Bar));
                data.Add(IssueText.Pair(CuttingKeys.LongerLines(j), (long)l.Lines));
                data.Add(IssueText.Pair(CuttingKeys.LongerRun(j), l.Run.To - l.Run.From));
                data.Add(IssueText.Pair(CuttingKeys.LongerZone(j), (long)(zones.FindIndex(z => z.Row == l.Zone.Row) + 1)));
                data.Add(IssueText.Pair(CuttingKeys.LongerEnd(j),
                    l.End == RunEnd.Stop ? CuttingKeys.Stops : l.End == RunEnd.SizeChange ? CuttingKeys.ChangesSize : CuttingKeys.ReachesBottom));
                data.Add(IssueText.Pair(CuttingKeys.LongerHeld(j), (long)l.Held));
                data.Add(IssueText.Pair(CuttingKeys.LongerBars(j), (long)l.Bars));
            }
            // The joint moves with the lap (#1222).
            if (now.Cages.Count > 1)
            {
                data.Add(IssueText.Pair(CuttingKeys.Cages, (long)now.Cages.Count));
                for (int j = 1; j <= now.Cages.Count; j++) data.Add(IssueText.Pair(CuttingKeys.Cage(j), now.Cages[j - 1].To - now.Cages[j - 1].From));
            }
            return data;
        }

        /// <summary>The stock bars a bar line's run <paramref name="r"/> is cut from, a staggered first bar as cut (#1501).</summary>
        private List<Piece> PiecesOf(Line line, int r)
        {
            return StockPieces(line.Runs[r], line.Groups[r].First).ToList();
        }

        /// <summary>
        /// How many of <paramref name="pieces"/> are whole stock bars: each cut, at the step, to a stock bar's length
        /// (#1595's review).
        /// </summary>
        private int Whole(List<Piece> pieces)
        {
            int full = BarCutting.RoundUp(_preferences.StockLength, _step);
            return pieces.Count(p => BarCutting.RoundUp(p.To - p.From, _step) >= full);
        }

        /// <summary>What a spiral zone's helix comes to, for its <see cref="CageZone"/>: all 0 and null where it makes no turn.</summary>
        private struct SpiralHelix
        {
            public double Turns;
            public double Length;
            public double? Lap;
            public SpiralExtraTurns Top;
            public SpiralExtraTurns Toe;
            public List<SpiralStretch> Stretches;
        }

        /// <summary>
        /// Each spiral zone is its own run: the exact helix, wound on the longitudinal bars. The top zone and the bottom zone
        /// take the extra turns of the spiral's two ends, each as long as the zone's own turn; a change of pitch is no end
        /// (<see cref="mbi.rebarx.core.SpiralEndTurns"/>). Each zone's turns and spiral length go into <paramref name="results"/>
        /// (#1422). Where the schedule rounds as the code says, the helix is the one its dimensions give (#1556): A, the outside
        /// diameter, up to the dimension step, so the spiral still goes round the longitudinal bars; B, the pitch, down to it, so
        /// the turns are never further apart than the zone says; and the turns and lengths from those two. The first turn starts
        /// <see cref="PilePreferences.FirstTransverseDepth"/> below the pile head (#1561): a zone that ends at that level or
        /// above it makes no turn, and the spiral's top end is then the next zone's. Where two zones meet, one of them runs on by
        /// the lap with the other (<see cref="SpiralLaps"/>, #1214), more turns of its own. Each of <paramref name="cages"/> has
        /// its own spiral (#1222): a zone is cut at the foot of the upper cage, whose spiral runs on past it by one lap; the lower
        /// cage's starts there. Neither has closing turns there («تداخل 60Ø فقط») unless Settings asks for them, with the lap or
        /// in its place (<see cref="mbi.rebarx.core.SpiralAtCageJoint"/>).
        /// </summary>
        private IEnumerable<Pending> SpiralBars(TypeState type, List<PileZoneRow> zones, double inner,
                                                Dictionary<PileZoneRow, SpiralHelix> results, List<Piece> cages)
        {
            double stock = _preferences.StockLength;
            double extra = _preferences.SpiralExtraTurns;
            var bars = new List<Pending>();
            // A zone that ends above the first turn's level, or starts below the last one's, makes no turn (#1561).
            bool Wound(PileZoneRow z) => z.To > _preferences.FirstTransverseDepth + Tol && FirstTransverse(z) < LastTransverse(z) - Tol;
            List<PileZoneRow> wound = zones.Where(Wound).ToList();
            List<PileZoneRow> empty = zones.Where(z => !Wound(z)).ToList();
            foreach (PileZoneRow outside in empty) results[outside] = new SpiralHelix();
            if (wound.Count > 0)
            {
                SpiralFinding(type, wound.Where(z => Math.Abs(SpiralPitch(z) - ((SpiralZoneRow)z).Pitch) > Tol).ToList(), null);
                foreach (var end in empty.GroupBy(z => z.To <= _preferences.FirstTransverseDepth + Tol ? "head" : "toe"))
                    SpiralFinding(type, end.ToList(), end.Key);
            }
            List<double> joints = cages.Take(Math.Max(0, cages.Count - 1)).Select(c => c.To).ToList();
            var parts = new List<(PileZoneRow Zone, double From, double To)>();     // each zone's stretch in each cage
            foreach (PileZoneRow zone in wound)
            {
                double from = FirstTransverse(zone);
                double end = LastTransverse(zone);
                foreach (double joint in joints)
                {
                    // Cut from the bottom, a cage's bars can end no lower than those of the cage above it: it adds no spiral (#1903).
                    if (joint <= from + Tol || joint >= end - Tol) continue;
                    parts.Add((zone, from, joint));
                    from = joint;
                }
                parts.Add((zone, from, end));
            }
            double[] laps = SpiralLaps(parts, joints);
            for (int i = 0; i < parts.Count; i++)
            {
                (PileZoneRow zone, double from, double to) = parts[i];
                double ds = zone.Bar;
                if (i > 0) LapPastJoint(type, parts[i - 1], parts[i], joints, inner);
                (double outside, double pitch, double perTurn) = Turn(zone, inner);
                // A change of pitch alone takes no extra turns. Count and locate the same turns on each side of a joint.
                double upper = i == 0 ? extra : AtJoint(joints, from) ? _preferences.SpiralJointTurns : 0;
                double toe = i == parts.Count - 1 ? extra : 0;
                double closing = AtJoint(joints, to) ? _preferences.SpiralJointTurns : 0;
                // A short final zone can end exactly on a joint (Z-01). Keep both allowances in the steel.
                var stretch = new SpiralStretch(from, to, ds, upper, toe + closing);
                double turns = (to - from) / pitch + upper + toe + closing + laps[i] / perTurn;
                double total = turns * perTurn;
                double lap = LapLength(BarRole.Spiral, ds);
                BarRun cut = BarCutting.Cut(total, stock, lap, _step);
                // A zone in two cages has the turns and the length of both its parts, and the lap where either is in pieces.
                if (!results.TryGetValue(zone, out SpiralHelix helix))
                    helix.Stretches = new List<SpiralStretch>();
                helix.Stretches.Add(stretch);
                helix.Turns += turns;
                helix.Length += total;
                if (cut.FullBars > 0) helix.Lap = lap;
                if (i == 0) helix.Top = stretch.UpperTurns;
                if (toe > 0) helix.Toe = closing == 0 ? stretch.LowerTurns : new SpiralExtraTurns(toe, Math.Max(from, to - toe * ds), to);
                results[zone] = helix;
                SpiralCuts(bars, zone, cut, outside, pitch, perTurn, from, to, false);
            }
            return bars;
        }

        private void SpiralCuts(List<Pending> bars, PileZoneRow zone, BarRun cut, double outside, double pitch,
                                double perTurn, double from, double to, bool inCap)
        {
            void AddCut(int length, int count) =>
                bars.Add(new Pending(BarRole.Spiral, BarShape.Helix, zone.Bar, length, count, outside, pitch,
                                     length / perTurn, from, to) { Zone = zone, InCap = inCap });
            if (cut.FullBars > 0) AddCut(BarCutting.RoundUp(_preferences.StockLength, _step), cut.FullBars);
            AddCut(cut.LastLength, 1);
        }

        // Made bars already use top-down levels, even when cut from the foot. Loose cuts follow every cage mark.
        private void CapTies(TypeState type, List<Pending> bars, Dictionary<PileZoneRow, SpiralHelix> helices, double inner)
        {
            const double first = PilePreferences.FirstTransverseBelowHead;
            double above = bars.Where(b => b.Role == BarRole.Longitudinal && b.From < -Tol)
                               .Select(b => -b.From).DefaultIfEmpty().Min();
            double length = _preferences.SpiralIntoCapLength;
            void Warn(string problem, params KeyValuePair<string, string>[] heights) =>
                Add(PileRules.CapTies, IssueSeverity.Warning,
                    Cells(Cell(PileTables.Settings, 0, problem == "past" ? PileTables.SpiralIntoCapLength : PileTables.SpiralIntoCap)), null,
                    new[] { IssueText.Pair("type", type.Mark), IssueText.Pair("problem", problem) }.Concat(heights));
            if (above <= first)
            {
                Warn("room", IssueText.Pair("above", above), IssueText.Pair("first", first));
                return;
            }
            double height = double.IsNaN(length) || length > above ? above - first : length;
            if (length > above)
                Warn("past", IssueText.Pair("above", above), IssueText.Pair("length", length), IssueText.Pair("used", height));

            PileZoneRow zone = bars.FirstOrDefault(b => b.Role == BarRole.Spiral && b.Zone.From <= first)?.Zone;
            if (zone == null)
                Warn("zone", IssueText.Pair("first", first));
            else
            {
                (double outside, double pitch, double perTurn) = Turn(zone, inner);
                double extra = _preferences.SpiralExtraTurns;
                double turns = height / pitch + 2 * extra;
                double total = turns * perTurn;
                double lap = LapLength(BarRole.Spiral, zone.Bar);
                BarRun cut = BarCutting.Cut(total, _preferences.StockLength, lap, _step);
                SpiralCuts(bars, zone, cut, outside, pitch, perTurn, -height, 0, true);
                SpiralHelix helix = helices[zone];
                helix.Stretches.Insert(0, new SpiralStretch(-height, 0, zone.Bar, extra, extra));
                helix.Turns += turns;
                helix.Length += total;
                if (cut.FullBars > 0) helix.Lap = lap;
                helices[zone] = helix;
            }

            Pending ring = bars.FirstOrDefault(b => b.Role == BarRole.Ring && b.Zone.From <= first);
            if (ring == null) return;
            double spacing = ((RingZoneRow)ring.Zone).Spacing;
            var levels = new List<double>();
            for (int i = 0; i * spacing <= height + Tol; i++)
                levels.Add(Math.Min(0, i * spacing - height));
            double last = levels[levels.Count - 1];
            if (last < -Tol && ring.Levels[0] - last > spacing + Tol) levels.Add(0);
            if (ring.Levels[0] < Tol) levels.RemoveAll(at => at > -Tol);      // the cage's own first ring is at the head already
            bars.Add(new Pending(ring.Role, ring.Shape, ring.Bar, ring.Length, levels.Count, ring.A, ring.B, null, -height, 0)
            {
                Zone = ring.Zone, Centre = ring.Centre, Levels = levels, InCap = true,
            });
        }

        /// <summary>A turn of a spiral zone as it is made: its outside diameter, its pitch and its length along the bar, mm (#1556).</summary>
        private (double Outside, double Pitch, double Length) Turn(PileZoneRow zone, double inner)
        {
            double ds = zone.Bar, pitch = SpiralPitch(zone);
            double outside = DimensionUp(inner + 2 * ds);
            return (outside, pitch, BarCutting.HelixTurn(BarCutting.HelixCentreDiameter(outside - 2 * ds, ds), pitch));
        }

        private double SpiralPitch(PileZoneRow zone)
        {
            // The pitch is checked to be more than the bar, and 1 mm at least, so one within a step of the bar would round down
            // onto it, or to nothing: it stays as given there.
            double given = ((SpiralZoneRow)zone).Pitch, pitch = DimensionDown(given);
            return pitch <= zone.Bar ? given : pitch;
        }

        /// <summary>Report whole typed zones before the cage joints divide them. A null end means a rounded pitch.</summary>
        private void SpiralFinding(TypeState type, List<PileZoneRow> zones, string end)
        {
            if (zones.Count == 0) return;
            var data = new List<KeyValuePair<string, string>> { IssueText.Pair("type", type.Mark) };
            if (end == null) data.Add(IssueText.Pair("step", (long)_dimension));
            else
            {
                data.Add(IssueText.Pair("problem", end));
                data.Add(IssueText.Computed("first", end == "head" ? _preferences.FirstTransverseDepth : _last));
            }
            data.Add(IssueText.Pair("zones", (long)zones.Count));
            for (int i = 0; i < zones.Count; i++)
            {
                var zone = (SpiralZoneRow)zones[i];
                string n = IssueText.Integer(i + 1);
                data.Add(IssueText.Pair("from" + n, zone.From));
                data.Add(IssueText.Pair("to" + n, zone.To));
                if (end != null) continue;
                data.Add(IssueText.Pair("pitch" + n, zone.Pitch));
                data.Add(IssueText.Pair("used" + n, SpiralPitch(zone)));
            }
            Add(end == null ? PileRules.SpiralPitchRounded : PileRules.EmptySpiralZone, IssueSeverity.Warning,
                zones.Select(z => Cell(PileTables.Spiral, z.Row, end == null ? PileTables.Pitch : PileTables.To)), null, data);
        }

        /// <summary>
        /// K-16 (#1222): the spiral's bar size changes inside a cage, so near its joint that the lap of the two sizes
        /// (<see cref="SpiralLaps"/>), as deep as its turns stand, reaches past the joint.
        /// </summary>
        private void LapPastJoint(TypeState type, (PileZoneRow Zone, double From, double To) above, (PileZoneRow Zone, double From, double To) below,
                                  List<double> joints, double inner)
        {
            double at = below.From, larger = Math.Max(above.Zone.Bar, below.Zone.Bar);
            if (above.Zone.Bar == below.Zone.Bar || AtJoint(joints, at)) return;
            bool down = UpperRunsOn(above.Zone.Bar, below.Zone.Bar);
            (double _, double pitch, double perTurn) = Turn(down ? above.Zone : below.Zone, inner);
            double deep = LapLength(BarRole.Spiral, larger) / perTurn * pitch, from = down ? at : at - deep;
            foreach (double joint in joints.Where(j => from + Tol < j && j < from + deep - Tol).Take(1))
                Add(PileRules.SpiralLapPastJoint, IssueSeverity.Warning,
                    Cells(Cell(above.Zone.Table, above.Zone.Row, PileTables.To), Cell(below.Zone.Table, below.Zone.Row, PileTables.From)), null,
                    new[] { IssueText.Pair(CageKeys.Type, type.Mark), IssueText.Pair(CageKeys.At, at), IssueText.Pair(CageKeys.Joint, joint) });
        }

        /// <summary>
        /// The lap each of the spiral's <paramref name="zones"/>, top down, runs on by where it meets the zone above or below it,
        /// mm along its bar (#1214, the owner's answers, issuecomment-7890592237). Between zones of one bar the lower zone
        /// starts one lap above the boundary, whether the pitch changes or not. Where the bar size changes, the lap's bar and
        /// side are the longitudinal bars': the larger bar's lap, and the larger or the smaller bar runs on, down or up
        /// (<see cref="mbi.rebarx.core.BarPastSizeChange"/>). At a cage joint the upper spiral always runs on, by the larger
        /// bar's lap, over the main bars' lap, or has no lap where Settings asks for closing turns alone (#1222).
        /// </summary>
        private double[] SpiralLaps(List<(PileZoneRow Zone, double From, double To)> zones, List<double> joints)
        {
            var laps = new double[zones.Count];
            for (int i = 1; i < zones.Count; i++)
            {
                double above = zones[i - 1].Zone.Bar, below = zones[i].Zone.Bar;
                bool joint = AtJoint(joints, zones[i].From);
                if (joint && !_preferences.SpiralLapsAtJoint) continue;
                bool upperRunsDown = joint || above != below && UpperRunsOn(above, below);
                laps[upperRunsDown ? i - 1 : i] += LapLength(BarRole.Spiral, Math.Max(above, below));
            }
            return laps;
        }

        // These joints are in the cages' order, and nothing sorts them: each is looked at, where Holds needs them sorted.
        private static bool AtJoint(List<double> joints, double level) => joints.Any(j => Math.Abs(j - level) <= Tol);

        /// <summary>
        /// Whether one of <paramref name="sorted"/> levels, the smallest first, is <paramref name="level"/>, to the tolerance. Found by
        /// halving: a lap near the stock length makes thousands of laps, each looked for among as many joints (#1903).
        /// </summary>
        private static bool Holds(List<double> sorted, double level)
        {
            int at = sorted.BinarySearch(level);
            if (at >= 0) return true;
            int next = ~at;     // the first level past it
            return next < sorted.Count && sorted[next] - level <= Tol || next > 0 && level - sorted[next - 1] <= Tol;
        }

        /// <summary>
        /// Where a spiral or ring zone's first bar sits, mm down from the pile head: the zone's start, and no less than
        /// <see cref="PilePreferences.FirstTransverseDepth"/> (#1561, issuecomment-7965409129).
        /// </summary>
        private double FirstTransverse(PileZoneRow zone)
        {
            return Math.Max(zone.From, _preferences.FirstTransverseDepth);
        }

        /// <summary>
        /// Where a spiral or ring zone's last bar may sit, mm down: the zone's end, and no lower than <see cref="_last"/>. Where a zone of
        /// its table is typed past the cage, all of them are made as typed, as Z-01 says, so the steel stays one length.
        /// </summary>
        private double LastTransverse(PileZoneRow zone) => _typedPast.Contains(zone.Table) ? zone.To : Math.Min(zone.To, _last);

        /// <summary>The tables of the type at hand whose zones are typed past its cage.</summary>
        private readonly HashSet<string> _typedPast = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>
        /// The lowest level a ring or a spiral turn of the type at hand may stand at, mm down: 75 above the toe (#1561); infinite where the cage ends higher.
        /// </summary>
        private double _last = double.PositiveInfinity;

        /// <summary>
        /// Finds <see cref="_last"/>. The toe is that of the shortest pile that holds the cage, or, with no levels, the bottom cover
        /// below it. A cage that passes its toe keeps its spiral and rings as typed: P-05 tells of it.
        /// </summary>
        private void PlaceLastTransverse(TypeState type, IEnumerable<PileZoneRow> transverse)
        {
            _last = double.PositiveInfinity;
            double cage = type.Row.CageLength;
            _typedPast.Clear();
            _typedPast.UnionWith(transverse.Where(z => z.To > cage + Tol).Select(z => z.Table));
            if (!type.CageOk) return;
            List<double> gaps = type.Shafts.Where(s => s.HasValue && s.Value.CutOff > s.Value.Toe).Select(s => (s.Value.CutOff - s.Value.Toe) * 1000 - cage).ToList();
            if (gaps.Count == 0 && type.BottomCoverOk) gaps.Add(type.BottomCover);
            double gap = gaps.Where(g => g > -Tol).DefaultIfEmpty(double.PositiveInfinity).Min();
            if (gap < PilePreferences.LastTransverseAboveToe - Tol) _last = cage + gap - PilePreferences.LastTransverseAboveToe;
        }

        /// <summary>Whether the piles' levels set the toe: they do where any are given, and the bottom cover only where none is.</summary>
        private static bool ToeByLevels(TypeState type) => type.Shafts.Any(s => s.HasValue && s.Value.CutOff > s.Value.Toe);

        /// <summary>The cells that set the toe <see cref="_last"/> stands above: the shortest piles', or the bottom cover.</summary>
        private List<SourceRef> ToeCells(TypeState type)
        {
            double toe = _last + PilePreferences.LastTransverseAboveToe;
            return ToeByLevels(type) ? type.Lengths.Where(p => Math.Abs(p.Value - toe) <= Tol).OrderBy(p => p.Row).Select(p => Cell(PileTables.Piles, p.Row, PileTables.Toe)).ToList()
                                     : new List<SourceRef> { type.BottomCoverCell };
        }

        /// <summary>Z-06 (#1561): the level moved the spiral's end or a ring. <paramref name="spiral"/> and the rings are those made.</summary>
        private void EndsAboveToe(TypeState type, IEnumerable<PileZoneRow> spiral, IEnumerable<PileZoneRow> ringed,
                                  Dictionary<PileZoneRow, List<double>> rings, Dictionary<PileZoneRow, List<double>> ringsAsTyped)
        {
            bool turn = spiral.Any(z => z.To > LastTransverse(z) + Tol),
                 ring = ringed.Any(z => rings.TryGetValue(z, out List<double> at) && ringsAsTyped.TryGetValue(z, out List<double> typed)
                                            && (at.Count != typed.Count || at.Zip(typed, (x, y) => Math.Abs(x - y)).Any(d => d > Tol)));
            if (!turn && !ring) return;
            double cage = type.Row.CageLength;
            double gap = _last + PilePreferences.LastTransverseAboveToe - cage;
            Add(PileRules.TransverseAboveToe, IssueSeverity.Warning, ToeCells(type).Concat(new[] { Cell(PileTables.Types, type.Row.Row, PileTables.CageLength) }), null,
                new[] { IssueText.Pair("type", type.Mark), IssueText.Computed("gap", Math.Max(0, gap)), IssueText.Computed("last", _last),
                        IssueText.Pair("cage", cage), IssueText.Pair("by", ToeByLevels(type) ? "levels" : "cover"),
                        IssueText.Pair("part", turn && ring ? "both" : turn ? "spiral" : "rings") });
        }

        /// <summary>
        /// Each ring zone whose values are valid, with its rings, spread as <see cref="mbi.rebarx.core.RingDistribution"/>
        /// says; a ring on a zone boundary belongs to the zone above. The first ring is <see cref="FirstTransverse"/>'s, so a
        /// zone that ends above that level has none (#1561). With that option refused, no ring has a place.
        /// <paramref name="endLeftOut"/> is the last zone where it leaves out the ring at the cage's end (#298), or null.
        /// </summary>
        private Dictionary<PileZoneRow, List<double>> RingPositions(List<PileZoneRow> zones, TypeState type, out PileZoneRow endLeftOut, bool asTyped = false)
        {
            endLeftOut = null;
            var positions = new Dictionary<PileZoneRow, List<double>>();
            double? last = null;
            foreach (PileZoneRow zone in zones)
            {
                if (type.InvalidZones.Contains(zone))
                {
                    last = null;
                    continue;
                }
                List<double> at = Spread(zone, zone == zones[zones.Count - 1] ? type.Row.CageLength : (double?)null, asTyped, out bool leftOut);
                if (leftOut) endLeftOut = zone;
                if (at.Count == 0)
                {
                    positions[zone] = at;
                    continue;
                }
                double bottom = at[at.Count - 1];
                if (last.HasValue && Math.Abs(at[0] - last.Value) < Tol) at.RemoveAt(0);
                last = bottom;
                positions[zone] = at;
            }
            return positions;
        }

        /// <summary>Z-10, one line for each cause. A size or stock lap inside the zones its bar line was typed in is no cause.</summary>
        private void OutsideZones(TypeState type, List<Move> outside)
        {
            foreach (var cause in outside.GroupBy(move => move.Problem))
            {
                bool start = cause.Key == "added" || cause.Key == "lapAbove", lap = cause.Key.StartsWith("lap", StringComparison.Ordinal);
                var moves = cause.GroupBy(move => (move.Zone, move.At, move.Bar, move.Change, move.Lap))
                    .OrderBy(g => g.Key.Zone.From).ThenBy(g => g.Key.At).ThenBy(g => g.Key.Bar).ToList();
                var data = new List<KeyValuePair<string, string>>
                {
                    IssueText.Pair("type", type.Mark), IssueText.Pair("problem", cause.Key)
                };
                if (!lap)
                    data.Add(IssueText.Pair("option", start ? _preferences.AddedBarsStart.ToString() : _preferences.BarsPastZoneChange.ToString()));
                data.Add(IssueText.Pair("zones", (long)moves.Count));
                for (int i = 0; i < moves.Count; i++)
                {
                    string n = IssueText.Integer(i + 1);
                    var move = moves[i].Key;
                    data.Add(IssueText.Pair("count" + n, (long)moves[i].Count()));
                    data.Add(IssueText.Pair("typed" + n, start ? move.Zone.From : move.Zone.To));
                    data.Add(IssueText.Computed("used" + n, move.At));
                    if (!lap) continue;
                    data.Add(IssueText.Pair("bar" + n, move.Bar));
                    data.Add(IssueText.Pair("change" + n, move.Change));
                    data.Add(IssueText.Computed("lap" + n, move.Lap));
                }
                Add(PileRules.BarsOutsideZone, IssueSeverity.Warning,
                    moves.Select(g => g.Key.Zone).Distinct().Select(z => Cell(z.Table, z.Row, lap ? PileTables.To : PileTables.Count)), null, data);
            }
        }

        private void RingFindings(TypeState type, List<PileZoneRow> made, Dictionary<PileZoneRow, List<double>> rings)
        {
            // Z-09 reports zones where all gaps differ from the Spacing (#2470).
            // The rings start at the zone's top, so its first gap differs only where all do, and none is wider than the Spacing.
            // Where the ring at the zone's top is the zone above's, the first gap starts at that ring.
            var changed = new List<(RingZoneRow Zone, double Gap)>();
            var rounded = new SortedSet<double>();
            double lap = _preferences.LapRing;
            foreach (RingZoneRow zone in made)
            {
                var at = rings[zone];
                bool shared = at[0] > zone.From + Tol
                              && made.Any(z => z != zone && rings[z].Any(r => Math.Abs(r - zone.From) < Tol));
                if (at.Count > 1 || shared)
                {
                    double gap = shared ? at[0] - zone.From : at[1] - at[0];
                    if (Math.Abs(gap - zone.Spacing) > Tol) changed.Add((zone, gap));
                }
                if (!double.IsNaN(lap) && RingLap(zone.Bar) > lap * zone.Bar + Tol) rounded.Add(zone.Bar);
            }
            ReportGaps(PileRules.RingGapsDiffer, changed);
            if (_preferences.EveryRingGap)
            {
                // A shared boundary ring starts the next zone's gap, whichever zone placed it. A gap that runs on past the
                // zone's end crosses a zone left out (F-01), which is told on its own.
                var levels = made.SelectMany(z => rings[z]).OrderBy(at => at).ToArray();
                var last = new List<(RingZoneRow Zone, double Gap)>();
                int i = 0;
                foreach (RingZoneRow zone in made)
                {
                    double? difference = null;
                    while (i + 1 < levels.Length && levels[i] < zone.To - Tol)
                    {
                        double gap = levels[i + 1] - levels[i];
                        if (levels[i] >= zone.From - Tol && levels[i + 1] <= zone.To + Tol && Math.Abs(gap - zone.Spacing) > Tol)
                            difference = gap;
                        i++;
                    }
                    if (difference.HasValue && !changed.Any(g => g.Zone == zone))
                        last.Add((zone, difference.Value));
                }
                ReportGaps(PileRules.LastRingGapDiffers, last);
            }

            void ReportGaps(string rule, List<(RingZoneRow Zone, double Gap)> gaps)
            {
                if (gaps.Count == 0) return;
                var data = new List<KeyValuePair<string, string>>
                {
                    IssueText.Pair("type", type.Mark), IssueText.Pair("option", _preferences.RingDistribution.ToString()),
                    IssueText.Pair("zones", (long)gaps.Count)
                };
                for (int i = 0; i < gaps.Count; i++)
                {
                    string n = IssueText.Integer(i + 1);
                    var zone = gaps[i].Zone;
                    data.Add(IssueText.Pair("from" + n, zone.From));
                    data.Add(IssueText.Pair("to" + n, zone.To));
                    data.Add(IssueText.Pair("spacing" + n, zone.Spacing));
                    data.Add(IssueText.Computed("used" + n, gaps[i].Gap));
                }
                Add(rule, IssueSeverity.Warning,
                    gaps.Select(g => Cell(g.Zone.Table, g.Zone.Row, PileTables.Spacing)), null, data);
            }
            if (rounded.Count > 0)
            {
                var data = new List<KeyValuePair<string, string>>
                {
                    IssueText.Pair("type", type.Mark), IssueText.Pair("step", (long)_dimension),
                    IssueText.Pair("lap", lap), IssueText.Pair("sizes", (long)rounded.Count)
                };
                int index = 0;
                foreach (double bar in rounded)
                {
                    string n = IssueText.Integer(++index);
                    data.Add(IssueText.Pair("bar" + n, bar));
                    data.Add(IssueText.Pair("typed" + n, lap * bar));
                    data.Add(IssueText.Pair("used" + n, RingLap(bar)));
                }
                Add(PileRules.RingLapRounded, IssueSeverity.Warning, Cells(Cell(PileTables.Settings, 0, PileTables.LapRing)), null, data);
            }
        }

        /// <summary>
        /// Z-05 (#1594): a ring zone that places no ring, though others do. Its first ring is the zone above's and its next one is past its end, or
        /// it ends above the level the first ring of all stands at.
        /// </summary>
        private void EmptyRingZones(TypeState type, List<PileZoneRow> zones, Dictionary<PileZoneRow, List<double>> rings,
                                    Dictionary<PileZoneRow, List<double>> ringsAsTyped)
        {
            foreach (PileZoneRow zone in zones.Where(z => rings.TryGetValue(z, out List<double> at) && at.Count == 0))
            {
                double first = FirstTransverse(zone);
                bool above = first > zone.To + Tol;
                // The level over the toe took its rings, or the zone starts under it (#1561).
                bool toe = !above && (ringsAsTyped[zone].Count > 0 || first > LastTransverse(zone) + Tol);
                Add(PileRules.EmptyRingZone, IssueSeverity.Warning,
                    above ? Cells(Cell(zone.Table, zone.Row, PileTables.To))
                          : Cells(Cell(zone.Table, zone.Row, PileTables.Spacing), Cell(zone.Table, zone.Row, PileTables.To)), null,
                    new[] { IssueText.Pair("type", type.Mark), IssueText.Pair("problem", toe ? "toe" : above ? "head" : "shared"), IssueText.Pair("from", zone.From),
                            IssueText.Pair("to", zone.To), IssueText.Pair("first", toe ? _last : first), IssueText.Pair("spacing", ((RingZoneRow)zone).Spacing) });
            }
        }

        /// <summary>
        /// One ring zone's rings, top down: from its top at its spacing, with a ring at its bottom where the spacing leaves
        /// none; or evenly, as few as keep the spacing at most the zone's, with a ring at each end; or from its top at its
        /// spacing alone (#231 issuecomment-7550283817). <see cref="CageEndRings"/> can leave out the ring at the end of <paramref name="cage"/>,
        /// given for its last ring zone only.
        /// </summary>
        private List<double> Spread(PileZoneRow zone, double? cage, bool asTyped, out bool endLeftOut)
        {
            endLeftOut = false;
            double from = FirstTransverse(zone), to = asTyped ? zone.To : LastTransverse(zone);
            double length = to - from;
            double spacing = ((RingZoneRow)zone).Spacing;
            var at = new List<double>();
            if (length < -Tol) return at;       // the zone ends above the first ring's level, or starts below the last one's
            if (_preferences.RingDistribution == RingDistribution.EvenWithBothEnds)
            {
                int intervals = (int)Math.Ceiling((length - Tol) / spacing);
                if (intervals < 1)
                {
                    at.Add(from);
                    return at;
                }
                for (int i = 0; i <= intervals; i++)
                    at.Add(from + length * i / intervals);
                return at;
            }
            int count = (int)Math.Floor((length + Tol) / spacing) + 1;
            for (int i = 0; i < count; i++)
                at.Add(from + i * spacing);
            if (_preferences.RingDistribution != RingDistribution.FromTopWithBottomRing || at[count - 1] >= zone.To - Tol) return at;
            endLeftOut = cage.HasValue && CageEndRings(zone, at, to, cage.Value);
            if (!endLeftOut && at[count - 1] < to - Tol) at.Add(to);
            return at;
        }

        /// <summary>
        /// Whether the zone that ends the cage leaves out the ring at its bottom, since little is left under the last whole spacing (the owner,
        /// #298): every gap stays the spacing typed. One zone takes a rest under half a spacing, shared by the cage's two ends, its first ring
        /// no higher than it stood, and its rings move down for that. A zone under another takes up to a quarter of one, at the cage's end.
        /// </summary>
        private static bool CageEndRings(PileZoneRow zone, List<double> at, double to, double cage)
        {
            if (at.Count < 2 || Math.Abs(zone.To - cage) > Tol) return false;
            double spacing = ((RingZoneRow)zone).Spacing, deep = at[at.Count - 1] - at[0], rest = cage - deep;
            if (zone.From > Tol) return cage - at[at.Count - 1] <= spacing / 4 + Tol;
            if (rest >= spacing / 2 - Tol) return false;
            double down = Math.Min(Math.Max(at[0], rest / 2), to - deep) - at[0];
            for (int i = 0; i < at.Count; i++) at[i] += down;
            return true;
        }

        /// <summary>Z-13 (#298): the cage's last ring zone leaves out the ring at its end. A first zone's rest is at both ends, so it gives both.</summary>
        private void CageEndFinding(TypeState type, RingZoneRow zone, List<double> at)
        {
            var data = new List<KeyValuePair<string, string>> { IssueText.Pair("type", type.Mark), IssueText.Pair("spacing", zone.Spacing) };
            if (zone.From <= Tol) data.Add(IssueText.Computed("top", at[0]));
            data.Add(IssueText.Computed("bottom", type.Row.CageLength - at[at.Count - 1]));
            Add(PileRules.CageEndRingLeftOut, IssueSeverity.Warning,
                new[] { Cell(zone.Table, zone.Row, PileTables.To), Cell(zone.Table, zone.Row, PileTables.Spacing) }, null, data);
        }

        /// <summary>Each ring zone's rings, a bar mark for each longitudinal bar size they sit inside.</summary>
        private IEnumerable<Pending> RingBars(TypeState type, List<PileZoneRow> zones, Dictionary<PileZoneRow, List<double>> positions,
                                              double inner, Profile sizes)
        {
            var bars = new List<Pending>();
            foreach (PileZoneRow zone in zones)
            {
                int length = 0;
                foreach (Stretch piece in sizes.Pieces(zone, positions[zone]))
                {
                    // BS 8666 shape 75, in either edition: A the outside diameter, the centre line and one bar; B the lap (#669).
                    int cut = RingLength(inner, piece.Bar, zone.Bar);
                    length = Math.Max(length, cut);
                    bars.Add(new Pending(BarRole.Ring, BarShape.Ring, zone.Bar, cut, piece.Rings,
                                         RingOutside(inner, piece.Bar), RingLap(zone.Bar), null,
                                         piece.From, piece.To)
                    {
                        Levels = piece.Levels,
                        Centre = RingCentre(inner, piece.Bar, zone.Bar),
                        Zone = zone,
                    });
                }
                // K-02 uses the longest ring actually made in this zone.
                if (length <= _preferences.StockLength) continue;
                Add(PileRules.RingLongerThanStock, IssueSeverity.Warning,
                    Cells(Cell(PileTables.Rings, zone.Row, PileTables.Bar), Cell(PileTables.Settings, 0, PileTables.StockLength)),
                    null,
                    new[] { IssueText.Pair("type", type.Mark), IssueText.Pair("length", (long)length),
                            IssueText.Pair("stock", _preferences.StockLength) });
            }
            return bars;
        }

        /// <summary>
        /// A ring's cut length: its centre-line circle, inside the longitudinal bars, and one lap, as its dimensions give them,
        /// with the 25 mm BS 8666:2020 adds (<see cref="BarShapes.RingLength"/>, #1555), rounded up to the step. K-02 holds it
        /// to the stock length.
        /// </summary>
        private int RingLength(double inner, double dl, double dr)
        {
            return BarCutting.RoundUp(BarShapes.RingLength(_preferences.BarShapeReference, RingCentre(inner, dl, dr), RingLap(dr)), _step);
        }

        /// <summary>
        /// A ring's outside diameter, mm, BS 8666 dimension A of shape 75: on the spiral's inside diameter, inside the
        /// longitudinal bar it sits inside. Where the schedule rounds as the code says, it goes down to the dimension step, so the
        /// ring stays inside the bars: 976 becomes 975 (#1556, the owner's answer issuecomment-7964274316).
        /// </summary>
        private double RingOutside(double inner, double dl)
        {
            return DimensionDown(inner - 2 * dl);
        }

        /// <summary>A ring's centre-line diameter, mm: its outside diameter less one ring bar.</summary>
        private double RingCentre(double inner, double dl, double dr)
        {
            return RingOutside(inner, dl) - dr;
        }

        /// <summary>
        /// A ring's lap, mm, BS 8666 dimension B of shape 75: the rings' lap (<see cref="LapLength"/>); where the schedule rounds
        /// as the code says, up to the dimension step, so it is never shorter than the lap asked for (#1556).
        /// </summary>
        private double RingLap(double dr)
        {
            return DimensionUp(LapLength(BarRole.Ring, dr));
        }

        /// <summary>
        /// A bending dimension up to the step the reference gives dimensions in, where the schedule rounds as the code says
        /// (<see cref="PilePreferences.DimensionStep"/>, #1556); as worked out where it does not.
        /// </summary>
        private double DimensionUp(double value)
        {
            return _dimension == 0 ? value : BarCutting.RoundUp(value, _dimension);
        }

        /// <summary>
        /// A bending dimension down to the step the reference gives dimensions in, where the schedule rounds as the code says
        /// (<see cref="PilePreferences.DimensionStep"/>, #1556); as worked out where it does not.
        /// </summary>
        private double DimensionDown(double value)
        {
            return _dimension == 0 ? value : BarCutting.RoundDown(value, _dimension);
        }

        /// <summary>
        /// A bar type's lap, mm, by the project's one rule (<see cref="PilePreferences.LapLength"/>, #1368): sheet 2's notes
        /// print the same (#1450). K-01, K-03 and the cutters read it here.
        /// </summary>
        private double LapLength(BarRole role, double bar)
        {
            return _preferences.LapSource(role, bar).LapLength(role, bar);
        }

        // ---- Helpers -------------------------------------------------------------------------------------------

        /// <summary>
        /// V-01 on one of the options: a value outside its choices, 0 to the enum's last, is refused, and stops what
        /// <paramref name="blocks"/> names.
        /// </summary>
        private bool CheckOption<T>(string column, T value, IEnumerable<OutputKey> blocks) where T : struct, Enum
        {
            return CheckChoice(Cell(PileTables.Settings, 0, column), null, value, blocks);
        }

        /// <summary>V-01 on a cell that holds one of an enum's choices, 0 to its last; its type's mark, when the cell is a type's.</summary>
        private bool CheckChoice<T>(SourceRef cell, string type, T value, IEnumerable<OutputKey> blocks) where T : struct, Enum
        {
            int last = Enum.GetValues(typeof(T)).Cast<T>().Max(v => Convert.ToInt32(v, CultureInfo.InvariantCulture));
            return Check(cell, type, Convert.ToInt32(value, CultureInfo.InvariantCulture), 0, false, last, true, blocks.ToArray());
        }

        /// <summary>
        /// V-01 on a pile's OnKeyPlan (#736): neither Yes nor No is refused on its cell. It stops the key plan only when the
        /// plan shows the chosen piles, the one plan that reads the marks.
        /// </summary>
        private void CheckOnKeyPlan(PileRow pile)
        {
            bool read = _preferences.KeyPlanPiles == KeyPlanPiles.ChosenPiles;
            if (!CheckChoice(Cell(PileTables.Piles, pile.Row, PileTables.OnKeyPlan), null, pile.OnKeyPlan,
                             read ? KeyPlanKeys : Enumerable.Empty<OutputKey>()))
                _marksOk = false;
        }

        /// <summary>What a refused key plan setting, or a refused mark it reads, stops: the key plan of every type.</summary>
        private static readonly OutputKey[] KeyPlanKeys = { new OutputKey(OutputKind.KeyPlan, null) };

        /// <summary>
        /// What stops the longitudinal bars' arrangement stops the bars, and the rings when the bar size changes: they sit
        /// inside the largest bar present where they sit.
        /// </summary>
        private static OutputKey[] ArrangementKeys(TypeState type)
        {
            return type.SizesVary ? Keys(type.Mark, BarRole.Longitudinal, BarRole.Ring) : Keys(type.Mark, BarRole.Longitudinal);
        }

        /// <summary>
        /// What an Error on the main bars' zones stops: their arrangement, and the spiral of a pile that may be made in more than
        /// one cage, for each cage has its own and the main bars say where the cages meet (#1222, the owner's «يتوقف الحلزون
        /// أيضاً»). A Warning that leaves the main bars out leaves the spiral there is (#1839).
        /// </summary>
        private static OutputKey[] ErrorKeys(TypeState type)
        {
            return ArrangementKeys(type).Concat(type.MayBeCut ? Keys(type.Mark, BarRole.Spiral) : new OutputKey[0]).ToArray();
        }

        private static void StopByError(TypeState type)
        {
            StopArrangement(type);
            if (type.MayBeCut) type.Blocked.Add(BarRole.Spiral);
        }

        private static void StopArrangement(TypeState type)
        {
            type.ArrangementStopped = true;
            type.Blocked.Add(BarRole.Longitudinal);
            if (type.SizesVary) type.Blocked.Add(BarRole.Ring);
        }

        /// <summary>The longitudinal count rises going down between two neighbouring zones whose counts are valid.</summary>

        /// <summary>The longitudinal count drops going down between two neighbouring zones whose counts are valid (#1500).</summary>

        private static List<PileZoneRow> Sorted(IEnumerable<PileZoneRow> zones)
        {
            return zones.OrderBy(z => z.From).ThenBy(z => z.To).ThenBy(z => z.Row).ToList();
        }

        private bool Check(SourceRef cell, string type, double value, double min, bool minExcluded, double max, bool whole,
                           OutputKey[] blocks)
        {
            return Check(cell, type, value, new ValueRange(min, minExcluded, max, whole), blocks);
        }

        /// <summary>V-01: the value is finite and in its range, and whole when asked; otherwise a Warning.</summary>
        private bool Check(SourceRef cell, string type, double value, ValueRange range, OutputKey[] blocks)
        {
            if (range.Contains(value)) return true;
            Refuse(cell, type, value, range, blocks, null);
            return false;
        }

        /// <summary>
        /// V-01 on a value outside its range (data: used, the value taken in its place, or the one typed where it can still be
        /// worked with; absent where <paramref name="blocks"/> is left out for want of one).
        /// </summary>
        private void Refuse(SourceRef cell, string type, double value, ValueRange range, OutputKey[] blocks, double? used,
                            IssueSeverity severity = IssueSeverity.Warning)
        {
            var data = new List<KeyValuePair<string, string>>();
            if (type != null) data.Add(IssueText.Pair("type", type));
            data.Add(IssueText.Pair("field", cell.Column));
            data.Add(IssueText.Pair("value", value));
            data.Add(IssueText.Pair("min", range.Min));
            data.Add(IssueText.Pair("max", range.Max));
            if (range.MinExcluded) data.Add(IssueText.Pair("above", "true"));
            if (range.Whole) data.Add(IssueText.Pair("whole", "true"));
            if (used.HasValue)
                data.Add(double.IsNaN(used.Value) ? IssueText.Pair(UsablePreferences.UsedKey, UsablePreferences.Blank)
                                                  : IssueText.Pair(UsablePreferences.UsedKey, used.Value));
            Add(PileRules.ValueImpossible, severity, Cells(cell), blocks, data);
        }

        private static bool IsValidBar(double bar)
        {
            return BarRange.Contains(bar);
        }

        private void Add(string rule, IssueSeverity severity, IEnumerable<SourceRef> cells, IEnumerable<OutputKey> blocks,
                         IEnumerable<KeyValuePair<string, string>> data)
        {
            _issues.Add(new Issue(rule, severity, cells, blocks, data));
        }

        /// <summary>Whether an output is a bar type of a pile type, or of every type.</summary>
        private static bool IsBarsOf(OutputKey key, string mark)
        {
            return key.Kind != OutputKind.KeyPlan && (key.Subject == null || PileMarks.Comparer.Equals(key.Subject, mark));
        }

        private static SourceRef Cell(string table, int row, string column)
        {
            return new SourceRef(table, row, column);
        }

        private static SourceRef[] Cells(params SourceRef[] cells)
        {
            return cells;
        }

        private static OutputKey[] Keys(string mark, params BarRole[] roles)
        {
            return roles.Distinct().Select(r => new OutputKey(Kind(r), mark)).ToArray();
        }

        private static OutputKind Kind(BarRole role)
        {
            if (role == BarRole.Longitudinal) return OutputKind.LongitudinalBars;
            if (role == BarRole.Spiral) return OutputKind.SpiralBars;
            return OutputKind.RingBars;
        }

        internal static string RoleName(BarRole role)
        {
            if (role == BarRole.Longitudinal) return "longitudinal";
            if (role == BarRole.Spiral) return "spiral";
            return "ring";
        }

        private static string Trim(string text) => PileMarks.Normalize(text);

        /// <summary>
        /// A pile's row and one value of it, mm: its length, cut-off − toe (P-07), or the thickness of the cap it stands
        /// under (C-04).
        /// </summary>
        private struct PileValue
        {
            internal PileValue(int row, double value)
            {
                Row = row;
                Value = value;
            }

            internal int Row { get; }

            internal double Value { get; }
        }

        private sealed class TypeState
        {
            private readonly Dictionary<BarRole, List<PileZoneRow>> _zones = new Dictionary<BarRole, List<PileZoneRow>>
            {
                { BarRole.Longitudinal, new List<PileZoneRow>() },
                { BarRole.Spiral, new List<PileZoneRow>() },
                { BarRole.Ring, new List<PileZoneRow>() },
            };

            internal TypeState(PileTypeRow row, string mark)
            {
                Row = row;
                Mark = mark;
            }

            internal PileTypeRow Row { get; }

            internal string Mark { get; }

            /// <summary>The lengths of the type's piles, in the order of their rows (P-07).</summary>
            internal List<PileValue> Lengths { get; } = new List<PileValue>();

            /// <summary>The thicknesses of the caps the type's piles stand under, in the order of their rows (C-04).</summary>
            internal List<PileValue> Caps { get; } = new List<PileValue>();

            /// <summary>Each of the type's piles' cut-off level, m, in the order of their rows: null where it is blank or refused.</summary>
            internal List<double?> CutOffs { get; } = new List<double?>();

            /// <summary>
            /// Each of the type's piles' cut-off and toe, m, in the order of their rows: null where either is blank or refused, or
            /// the toe is above the cut-off.
            /// </summary>
            internal List<(double CutOff, double Toe)?> Shafts { get; } = new List<(double CutOff, double Toe)?>();

            /// <summary>At least one pile has a cut-off or toe entered.</summary>
            internal bool HasAnyLevel { get; set; }

            /// <summary>Piles missing either or both levels, in input order.</summary>
            internal List<PileRow> MissingLevels { get; } = new List<PileRow>();

            /// <summary>The pile's diameter and the cover it takes are valid.</summary>
            internal bool SectionOk { get; set; }

            /// <summary>The cage length is valid.</summary>
            internal bool CageOk { get; set; }

            /// <summary>The cover the type takes, mm: its own, or the preferences' when it gives none.</summary>
            internal double Cover { get; set; }

            /// <summary>The cover is the preferences': the type gives none, or one that is no cover (#1839).</summary>
            internal bool TakesProjectCover { get; set; }

            /// <summary>The cell <see cref="Cover"/> comes from: the type's, or the preferences'.</summary>
            internal SourceRef CoverCell { get; set; }

            /// <summary>
            /// The bottom cover the type takes, mm (#1304): its own, or the preferences', which a blank makes 75.
            /// </summary>
            internal double BottomCover { get; set; }

            /// <summary>The cell <see cref="BottomCover"/> comes from: the type's, or the preferences'.</summary>
            internal SourceRef BottomCoverCell { get; set; }

            /// <summary>The bottom cover is valid; refused, P-05 does not hold the type's cage against its piles.</summary>
            internal bool BottomCoverOk { get; set; }

            /// <summary>The number of piles: the type's rows in the piles table, or, with none, the number typed; 0 when refused.</summary>
            internal int Piles { get; set; }

            /// <summary>The number of piles is valid.</summary>
            internal bool CountOk { get; set; }

            /// <summary>The number is the one typed, over 0, though the piles table holds piles: none is of the type (P-08).</summary>
            internal bool CountedAsTyped { get; set; }

            /// <summary>The number typed beside rows in the piles table, when valid, for P-06; null otherwise.</summary>
            internal int? Typed { get; set; }

            /// <summary>The type's piles the piles table gives coordinates for (P-04).</summary>
            internal int Coordinates { get; set; }

            internal HashSet<BarRole> Blocked { get; } = new HashSet<BarRole>();

            /// <summary>The main bars run into each other somewhere, laps included (S-01 at 0 or less).</summary>
            internal bool BarsCollide { get; set; }

            /// <summary>A spiral's turns or a zone's rings run into each other: a pitch or spacing not more than its bar.</summary>
            internal bool TurnsCollide { get; set; }

            /// <summary>The zones with a value V-01 refused.</summary>
            internal HashSet<PileZoneRow> InvalidZones { get; } = new HashSet<PileZoneRow>();

            /// <summary>The zones whose From or To V-01 refused: no check can place them on the cage.</summary>
            internal HashSet<PileZoneRow> UnplacedZones { get; } = new HashSet<PileZoneRow>();

            /// <summary>The longitudinal bar sizes V-01 accepts (<see cref="BarRange"/>), gathered before the zones are read.</summary>
            internal HashSet<double> Sizes { get; } = new HashSet<double>();

            /// <summary>The longitudinal bar size changes between zones: the rings then read the bars' arrangement.</summary>
            internal bool SizesVary
            {
                get { return Sizes.Count > 1; }
            }

            /// <summary>The cage, its bars' projection counted, is longer than the crane lifts, so it may be made in more (#1222).</summary>
            internal bool MayBeCut { get; set; }

            /// <summary>An Error stopped the longitudinal bars' arrangement: their runs are unknown.</summary>
            internal bool ArrangementStopped { get; set; }

            /// <summary>The main bars' zones with the bars laid, not those typed, where a short zone takes others (Z-04).</summary>
            internal List<PileZoneRow> Laid { get; set; }

            internal List<PileZoneRow> Zones(BarRole role)
            {
                return _zones[role];
            }

            internal bool HasUnplacedZone(BarRole role)
            {
                return _zones[role].Any(UnplacedZones.Contains);
            }

            internal bool IsBlocked(BarRole role)
            {
                return Blocked.Contains(role);
            }
        }

        /// <summary>The values V-01 accepts: finite, above or from the minimum, up to the maximum, and whole when asked.</summary>
        private readonly struct ValueRange
        {
            internal ValueRange(double min, bool minExcluded, double max, bool whole)
            {
                Min = min;
                MinExcluded = minExcluded;
                Max = max;
                Whole = whole;
            }

            internal double Min { get; }

            internal bool MinExcluded { get; }

            internal double Max { get; }

            internal bool Whole { get; }

            internal bool Contains(double value)
            {
                return !double.IsNaN(value) && !double.IsInfinity(value)
                       && (MinExcluded ? value > Min : value >= Min) && value <= Max
                       && (!Whole || Math.Floor(value) == value);
            }
        }

        /// <summary>
        /// One bar type's lap: the preference it is read from, its value in bar diameters (NaN when blank), and whether V-01
        /// passed it; a blank one passes, and takes the code's lap (<see cref="LapLength"/>).
        /// </summary>
        private sealed class Lap
        {
            internal Lap(string column, double inBars)
            {
                Column = column;
                InBars = inBars;
            }

            internal string Column { get; }

            internal double InBars { get; }

            /// <summary>The engineer gave a value: a blank (NaN) lap takes the code's (#1368).</summary>
            internal bool Typed => !double.IsNaN(InBars);
        }

        /// <summary>
        /// Bar lines that run alike: from <see cref="Start"/> to <see cref="End"/>, in one size, with the same first bar.
        /// </summary>
        private sealed class Group
        {
            internal Group(double start, double end, double bar, double first, PileZoneRow endZone)
            {
                Start = start;
                End = end;
                Bar = bar;
                First = first;
                EndZone = endZone;
                Lines = 1;
            }

            internal double Start { get; }

            internal double End { get; }

            internal double Bar { get; }

            /// <summary>
            /// The length of its first stock bar, in the run of a bundle's bar whose laps are staggered, a whole stock bar's
            /// at most (#1501); NaN in every other run. A first bar cut as long as a whole one is counted with the run's whole
            /// stock bars, where it has any (<see cref="OwnFirst"/>).
            /// </summary>
            internal double First { get; }

            /// <summary>
            /// The zone its first bar line's run ended in: the zone above where a line stops short of the cage bottom or the
            /// size changes, the zone a cage joint is in where it ends there (#1922), else the last (#1547). Its To moves the run's end, so the cutting notices cite it; K-04's
            /// suggestion raises the lap below it and leaves it as typed (#1447). Each line keeps its own run's zone
            /// (<see cref="Line.Zones"/>), for lines that end in other zones can join the run.
            /// </summary>
            internal PileZoneRow EndZone { get; }

            internal int Lines { get; set; }
        }

        /// <summary>One lap of a bundle's bar: where it starts, and how long it is, 0 for a lap between two runs (#1580).</summary>
        private struct LaidLap
        {
            internal LaidLap(double top, double length)
            {
                Top = top;
                Length = length;
            }

            internal double Top { get; }

            internal double Length { get; }
        }

        /// <summary>A bar of a line that starts above its typed zone, or stops below it (Z-10).</summary>
        private readonly struct Move
        {
            internal Move(PileZoneRow zone, string problem, double at, double bar = 0, double change = 0, double lap = 0)
            {
                Zone = zone;
                Problem = problem;
                At = at;
                Bar = bar;
                Change = change;
                Lap = lap;
            }

            /// <summary>The zone the bar line was added in, or stops in.</summary>
            internal PileZoneRow Zone { get; }

            /// <summary>added or past, by an option of Settings; lapAbove or lapBelow, by a size change's lap.</summary>
            internal string Problem { get; }

            /// <summary>Where the bar starts or stops.</summary>
            internal double At { get; }

            /// <summary>For a lap, the bar that runs on, the level its size changes at and its lap; else 0.</summary>
            internal double Bar { get; }

            internal double Change { get; }

            internal double Lap { get; }
        }

        /// <summary>One run of a bar line: <see cref="Run"/> is its index among the line's (#1624).</summary>
        private struct PlacedRun
        {
            internal PlacedRun(Line line, int run)
            {
                Line = line;
                Run = run;
            }

            internal Line Line { get; }

            internal int Run { get; }
        }

        /// <summary>
        /// One bar line, from where it starts to where it stops: its index among the lines, where its run started, its size,
        /// where its run stands, and its runs.
        /// </summary>
        private sealed class Line
        {
            internal Line(int index, double start, double bar)
            {
                Index = index;
                Start = start;
                Bar = bar;
            }

            /// <summary>Its place among the lines, 0 first: a bar added where one stopped takes the line it stopped on.</summary>
            internal int Index { get; }

            internal double Start { get; set; }

            internal double Bar { get; set; }

            /// <summary>
            /// The place its run stands at around the cage, from 0 to its zone's places less 1: its index for single bars, and
            /// for a bundle's bar, its bundle's (#1501).
            /// </summary>
            internal int Place { get; set; }

            /// <summary>Which bar of its bundle its run is, 0 for the first and for single bars (#1501).</summary>
            internal int Rank { get; set; }

            /// <summary>Where the run of its bundle's first bar starts, for a bar of rank 1 or more; NaN otherwise (#1501).</summary>
            internal double Anchor { get; set; }

            /// <summary>
            /// The bar diameter that sizes the lap of its run with the line's run above: set where the bar size changes, NaN for
            /// a line's first run and for a line added again where it stopped (#1583).
            /// </summary>
            internal double LapBar { get; set; } = double.NaN;

            /// <summary>The runs the line has ended, top down.</summary>
            internal List<Piece> Runs { get; } = new List<Piece>();

            /// <summary>
            /// The <see cref="Anchor"/> of each of <see cref="Runs"/>, beside it (#1501); a part of a run that starts at a cage joint
            /// has its own top, where its bundle's first bar starts too (#1222).
            /// </summary>
            internal List<double> Anchors { get; } = new List<double>();

            /// <summary>The <see cref="Rank"/> each of <see cref="Runs"/> had, beside it (#1501).</summary>
            internal List<int> Ranks { get; } = new List<int>();

            /// <summary>The group each of <see cref="Runs"/> joined, beside it.</summary>
            internal List<Group> Groups { get; } = new List<Group>();

            /// <summary>How each of <see cref="Runs"/> ended, beside it.</summary>
            internal List<RunEnd> Ends { get; } = new List<RunEnd>();

            /// <summary>The place each of <see cref="Runs"/> stood at, beside it (#1501).</summary>
            internal List<int> Places { get; } = new List<int>();

            /// <summary>The <see cref="LapBar"/> each of <see cref="Runs"/> started with, beside it (#1583).</summary>
            internal List<double> LapBars { get; } = new List<double>();

            /// <summary>The zone each of <see cref="Runs"/> ended in, beside it, whose To gives its end (#1595's review).</summary>
            internal List<PileZoneRow> Zones { get; } = new List<PileZoneRow>();

            /// <summary>The zone each of <see cref="Runs"/> stopped in, changed size in or reached the bottom from, beside it: not the last one
            /// where a run-on alone reaches the bottom (the code review of #2078).</summary>
            internal List<PileZoneRow> EndedIn { get; } = new List<PileZoneRow>();

            /// <summary>
            /// Cuts run <paramref name="r"/> at a cage's <paramref name="foot"/> (#1222): it ends there, and the next run, of the
            /// same bar in the same place, starts at <paramref name="start"/> and ends as it did. The upper part ends in
            /// <paramref name="zone"/>, the zone the joint is in, which a notice on it then cites (#1922).
            /// </summary>
            internal void SplitRun(int r, double foot, double start, PileZoneRow zone, bool fromBottom)
            {
                Piece run = Runs[r];
                Runs[r] = new Piece(run.From, foot, run.Bar);
                Runs.Insert(r + 1, new Piece(start, run.To, run.Bar));
                Ranks.Insert(r + 1, Ranks[r]);
                // Its part that is cut from the joint on counts its bundle's stagger from there (AnchorAtFeet turns its levels over).
                Anchors.Insert(r + 1, fromBottom ? Anchors[r] : start);
                if (fromBottom) Anchors[r] = -foot;
                Places.Insert(r + 1, Places[r]);
                LapBars.Insert(r + 1, run.Bar);
                Ends.Insert(r, RunEnd.Joint);
                Zones.Insert(r, zone);
                EndedIn.Insert(r, zone);
            }
        }

        /// <summary>
        /// The bar lines of one run that end alike, in one zone, which K-04's suggestion cuts from <see cref="Bars"/> stock
        /// bars where <see cref="Held"/> held them (#1595's review).
        /// </summary>
        private sealed class Longer
        {
            internal Longer(Piece run, RunEnd end, PileZoneRow zone, int held, int bars)
            {
                Run = run;
                End = end;
                Zone = zone;
                Held = held;
                Bars = bars;
            }

            internal Piece Run { get; }

            internal RunEnd End { get; }

            internal PileZoneRow Zone { get; }

            internal int Held { get; }

            internal int Bars { get; }

            internal int Lines { get; set; }

            internal bool Alike(Piece run, RunEnd end, PileZoneRow zone, int held, int bars)
            {
                return Math.Abs(Run.From - run.From) < Tol && Math.Abs(Run.To - run.To) < Tol && Run.Bar == run.Bar && End == end
                       && Zone == zone && Held == held && Bars == bars;
            }
        }

        /// <summary>
        /// How a bar line's run ends: where its line stops, where its bar size changes, or at the cage bottom, which a run
        /// past a zone end can reach too (#1547).
        /// </summary>
        private enum RunEnd
        {
            Stop,
            SizeChange,
            Bottom,

            /// <summary>At the foot of its cage, where the next cage laps it (#1222).</summary>
            Joint,
        }

        /// <summary>One bar's stretch of the cage: a run, or a stock bar cut from it.</summary>
        private readonly struct Piece
        {
            internal Piece(double from, double to, double bar)
            {
                From = from;
                To = to;
                Bar = bar;
            }

            internal double From { get; }

            internal double To { get; }

            internal double Bar { get; }
        }

        /// <summary>
        /// A stock bar on a bar line: where it runs, the bars it is one of, the group of its run, its place in its run, 0
        /// at the top, and whether it is the run's last bar.
        /// </summary>
        private readonly struct StockBar
        {
            internal StockBar(Piece piece, BarPlacement placement, Group group, int place, bool last, int run)
            {
                Piece = piece;
                Placement = placement;
                Group = group;
                Place = place;
                Last = last;
                Run = run;
            }

            internal Piece Piece { get; }

            internal BarPlacement Placement { get; }

            internal Group Group { get; }

            internal int Place { get; }

            internal bool Last { get; }

            /// <summary>Which of its bar line's runs it is cut for.</summary>
            internal int Run { get; }
        }

        /// <summary>A lap with a third bar beside it, for K-05: the bar lapped, the third bar and its place in mark order, and where.</summary>
        private sealed class LapBeside
        {
            internal LapBeside(string lapped, string beside, int besideOrder, double from, double to)
            {
                Lapped = lapped;
                Beside = beside;
                BesideOrder = besideOrder;
                From = from;
                To = to;
            }

            internal string Lapped { get; }

            internal string Beside { get; }

            internal int BesideOrder { get; }

            internal double From { get; }

            internal double To { get; }

            /// <summary>Whether it comes before <paramref name="other"/>: it starts higher, or as high and ends higher, or its third bar comes first.</summary>
            internal bool Before(LapBeside other)
            {
                if (Math.Abs(From - other.From) >= Tol) return From < other.From;
                if (Math.Abs(To - other.To) >= Tol) return To < other.To;
                return BesideOrder < other.BesideOrder;
            }
        }

        /// <summary>The shortest overlap and number of short lines at one size change.</summary>
        private readonly struct ShortLap
        {
            internal ShortLap(PileZoneRow above, PileZoneRow below, string reason, int count, double used, double lap)
            {
                Zone = reason == "toe" || reason == "lower" ? below : above;
                Change = above.To;
                Reason = reason;
                Count = count;
                Used = used;
                Lap = lap;
            }

            internal PileZoneRow Zone { get; }
            internal double Change { get; }
            internal string Reason { get; }
            internal int Count { get; }
            internal double Used { get; }
            internal double Lap { get; }
        }

        /// <summary>The longitudinal bars' arrangement: the bar lines that run alike, grouped, and every bar line.</summary>
        private sealed class Arrangement
        {
            internal List<ShortLap> ShortLaps { get; }

            internal Arrangement(List<Group> groups, List<Line> lines, List<Piece> cages, List<ShortLap> shortLaps)
            {
                ShortLaps = shortLaps;
                Cages = cages;
                Groups = groups;
                Lines = lines;
            }

            /// <summary>Bar lines of one run and size: the schedule's bars, and the sizes the rings sit inside.</summary>
            internal List<Group> Groups { get; }

            /// <summary>The cages the pile is made in, top down (<see cref="PileScheduleBuilder.Cages"/>).</summary>
            internal List<Piece> Cages { get; }

            /// <summary>Every bar line, from where it starts to where it stops: S-01 finds the laps between its bars.</summary>
            internal List<Line> Lines { get; }
        }

        /// <summary>A lap S-01 found: where it runs, its smallest clear spacing, and how many bars were counted there.</summary>
        private sealed class LapStretch
        {
            internal LapStretch(double from, double clear, int count, int places)
            {
                From = from;
                To = from;
                Include(clear, count);
                FirstPlaces = places;
            }

            internal int FirstPlaces { get; }
            internal bool ChangesPlaces { get; set; }
            internal double TightestFrom { get; set; }
            internal double TightestTo { get; set; }
            internal bool Warns(double minimum) => Clear < minimum - Tol || Real <= Tol;

            internal double From { get; }

            internal double To { get; set; }

            private readonly List<(double Gap, int Count)> _stretches = new List<(double, int)>();

            internal void Include(double clear, int count)
            {
                Clear = Math.Min(Clear, clear);
                _stretches.Add((clear, count));
            }

            internal double Clear { get; private set; } = double.PositiveInfinity;

            internal int Count => _stretches.Where(s => s.Gap <= Clear + Tol).Max(s => s.Count);

            /// <summary>The smallest clear spacing with each place's bars side by side, mm: at 0 or less they collide.</summary>
            internal double Real { get; set; } = double.PositiveInfinity;
        }

        /// <summary>A stretch of the cage and the largest longitudinal bar over it; for a ring mark, how many rings it holds.</summary>
        private sealed class Stretch
        {
            internal Stretch(double from, double to, double bar)
            {
                From = from;
                To = to;
                Bar = bar;
            }

            internal double From { get; }

            internal double To { get; set; }

            internal double Bar { get; }

            internal int Rings { get; set; }

            /// <summary>For a ring mark, the level of each ring it holds, top down.</summary>
            internal List<double> Levels { get; } = new List<double>();
        }

        /// <summary>The largest longitudinal bar along the cage, stretch by stretch.</summary>
        private sealed class Profile
        {
            private readonly List<Stretch> _stretches;

            private Profile(List<Stretch> stretches)
            {
                _stretches = stretches;
            }

            /// <summary>One size from end to end, wherever a ring sits.</summary>
            internal static Profile Uniform(double bar)
            {
                return new Profile(new List<Stretch> { new Stretch(double.NegativeInfinity, double.PositiveInfinity, bar) });
            }

            /// <summary>The runs cut the cage into stretches; over each, the largest bar of the runs across it.</summary>
            internal static Profile Of(List<Group> runs)
            {
                var cuts = new List<double>();
                foreach (double at in runs.SelectMany(r => new[] { r.Start, r.End }).OrderBy(x => x))
                {
                    if (cuts.Count == 0 || at - cuts[cuts.Count - 1] >= Tol) cuts.Add(at);
                }
                var stretches = new List<Stretch>();
                for (int i = 1; i < cuts.Count; i++)
                {
                    double middle = (cuts[i - 1] + cuts[i]) / 2;
                    List<Group> across = runs.Where(r => r.Start < middle && middle < r.End).ToList();
                    if (across.Count == 0) continue;
                    double bar = across.Max(r => r.Bar);
                    Stretch last = stretches.Count > 0 ? stretches[stretches.Count - 1] : null;
                    if (last != null && last.Bar == bar && Math.Abs(last.To - cuts[i - 1]) < Tol) last.To = cuts[i];
                    else stretches.Add(new Stretch(cuts[i - 1], cuts[i], bar));
                }
                // Ring zones are independent of the main bar total. Below the last bar, carry its size
                // for ring sizing only, as Uniform already does for one bar size.
                if (stretches.Count != 0) stretches[stretches.Count - 1].To = double.PositiveInfinity;
                return new Profile(stretches);
            }

            /// <summary>
            /// A ring zone's rings by the stretch each sits in, at the boundary of two the one of the larger bar: each piece
            /// holds its rings and serves the zone's part of its stretch. A ring off every stretch is in no piece.
            /// </summary>
            internal List<Stretch> Pieces(PileZoneRow zone, List<double> rings)
            {
                var pieces = new List<Stretch>();
                Stretch current = null, piece = null;
                foreach (double at in rings)
                {
                    Stretch stretch = _stretches.Where(s => s.From - Tol <= at && at <= s.To + Tol)
                                                .OrderByDescending(s => s.Bar).FirstOrDefault();
                    if (stretch == null) continue;
                    if (stretch != current)
                    {
                        current = stretch;
                        piece = new Stretch(Math.Max(zone.From, stretch.From), Math.Min(zone.To, stretch.To), stretch.Bar);
                        pieces.Add(piece);
                    }
                    piece.Rings++;
                    piece.Levels.Add(at);
                }
                return pieces;
            }
        }

        private sealed class Pending
        {
            internal Pending(BarRole role, BarShape shape, double bar, int length, int perPile, double? a, double? b,
                             double? c, double from, double to)
            {
                Role = role;
                Shape = shape;
                Bar = bar;
                Length = length;
                PerPile = perPile;
                A = a;
                B = b;
                C = c;
                From = from;
                To = to;
            }

            internal BarRole Role { get; }

            internal BarShape Shape { get; }

            internal double Bar { get; }

            internal int Length { get; }

            internal int PerPile { get; }

            internal double? A { get; }

            internal double? B { get; }

            internal double? C { get; }

            internal double From { get; }

            internal double To { get; }

            /// <summary>The longitudinal group the bar is cut for; null for the spiral and the rings.</summary>
            internal Group Group { get; set; }

            /// <summary>The levels of the rings the bar holds, top down; null for the longitudinal bars and the spiral.</summary>
            internal IReadOnlyList<double> Levels { get; set; }

            internal bool InCap { get; set; }

            /// <summary>The rings' centre-line diameter, mm; set when <see cref="Levels"/> is.</summary>
            internal double Centre { get; set; }

            /// <summary>The spiral or ring zone that made the bar (#1532); null for the longitudinal bars.</summary>
            internal PileZoneRow Zone { get; set; }
        }
    }
}
