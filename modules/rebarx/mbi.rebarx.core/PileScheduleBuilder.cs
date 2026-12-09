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
    internal sealed class PileScheduleBuilder
    {
        // Ranges that catch typing mistakes and keep every count inside an int.
        private const double MinStock = 1000, MaxStock = 30000;
        private const double MaxLap = 200;
        private const double MaxMinSpacing = 1000;
        private const double MaxDiameter = 10000, MaxCover = 500, MaxCage = 200000;
        private const double MinBar = 4, MaxBar = 60;
        private const double MaxPitch = 2000;
        private const double MaxCount = 1000;
        private const double MaxPiles = 100000;
        private const double MinLevel = -1000, MaxLevel = 10000;     // m
        private const double Tol = BarCutting.Tolerance;

        // The two ranges a gate reads apart from V-01: the bar sizes, gathered before the zones are read, and the counts
        // CountRises compares. V-01 reads the same two, so the gates cannot drift from it.
        private static readonly ValueRange BarRange = new ValueRange(MinBar, false, MaxBar, false);
        private static readonly ValueRange CountRange = new ValueRange(1, false, MaxCount, true);

        private static readonly BarRole[] AllRoles = { BarRole.Longitudinal, BarRole.Spiral, BarRole.Ring };

        private readonly PileProject _project;
        private readonly PileSettings _settings;
        private readonly Dictionary<BarRole, Lap> _laps;
        private readonly List<Issue> _issues = new List<Issue>();

        internal PileScheduleBuilder(PileProject project)
        {
            _project = project;
            _settings = project.Settings;
            _laps = new Dictionary<BarRole, Lap>
            {
                { BarRole.Longitudinal, new Lap(PileTables.LapLongitudinal, _settings.LapLongitudinal) },
                { BarRole.Spiral, new Lap(PileTables.LapSpiral, _settings.LapSpiral) },
                { BarRole.Ring, new Lap(PileTables.LapRing, _settings.LapRing) },
            };
        }

        internal PileSchedule Build()
        {
            var repeated = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<TypeState> types = ReadTypes(repeated);
            var byMark = types.ToDictionary(t => t.Mark, StringComparer.OrdinalIgnoreCase);
            // The sizes first: where they vary, a longitudinal zone's V-01 stops the rings too (ArrangementKeys).
            foreach (LongitudinalZoneRow zone in _project.Longitudinal)
            {
                TypeState type;
                if (byMark.TryGetValue(Trim(zone.Type), out type) && IsValidBar(zone.Bar)) type.Sizes.Add(zone.Bar);
            }
            ReadZones(_project.Longitudinal, byMark, repeated);
            ReadZones(_project.Spiral, byMark, repeated);
            ReadZones(_project.Rings, byMark, repeated);

            // The settings, once the zones are read: where a type's longitudinal bar size changes, its rings sit inside
            // the arrangement of those bars, so a setting that stops the arrangement stops those rings too.
            bool stockOk = CheckSetting(PileTables.StockLength, _settings.StockLength, MinStock, MaxStock,
                                        AllRoles.Select(r => new OutputKey(Kind(r), null)));
            if (!stockOk)
            {
                foreach (TypeState type in types)
                    type.Blocked.UnionWith(AllRoles);
            }
            foreach (BarRole role in AllRoles)
            {
                Lap lap = _laps[role];
                bool longitudinal = role == BarRole.Longitudinal;
                IEnumerable<OutputKey> keys = new[] { new OutputKey(Kind(role), null) };
                if (longitudinal)
                    keys = keys.Concat(types.Where(t => t.SizesVary).Select(t => new OutputKey(OutputKind.RingBars, t.Mark)));
                lap.Ok = CheckSetting(lap.Column, lap.InBars, 0, MaxLap, keys);
                if (lap.Ok) continue;
                foreach (TypeState type in types)
                {
                    if (longitudinal) StopArrangement(type);
                    else type.Blocked.Add(role);
                }
            }
            bool minimumOk = CheckSetting(PileTables.MinClearSpacing, _settings.MinClearSpacing, 0, MaxMinSpacing,
                                          Enumerable.Empty<OutputKey>());
            CheckOption(PileTables.SizeChangeLapBar, (int)_settings.SizeChangeLapBar, types.Where(t => t.SizesVary));
            CheckOption(PileTables.SizeChangeLapPosition, (int)_settings.SizeChangeLapPosition, types.Where(t => t.SizesVary));
            CheckOption(PileTables.AddedBarsStart, (int)_settings.AddedBarsStart, types.Where(CountRises));

            List<SchedulePile> piles = ReadPiles(byMark, repeated);
            var schedules = new List<PileTypeSchedule>();
            foreach (TypeState type in types)
                schedules.Add(Schedule(type, stockOk, minimumOk));
            return new PileSchedule(schedules, piles, _issues);
        }

        // ---- Reading -------------------------------------------------------------------------------------------

        private List<TypeState> ReadTypes(HashSet<string> repeated)
        {
            var groups = new Dictionary<string, List<PileTypeRow>>(StringComparer.OrdinalIgnoreCase);
            var order = new List<string>();
            foreach (PileTypeRow row in _project.Types)
            {
                string mark = Trim(row.Mark);
                if (mark.Length == 0)
                {
                    Add(PileRules.TypeWithoutMark, IssueSeverity.Error, Cells(Cell(PileTables.Types, row.Row, PileTables.Type)),
                        null, null);
                    continue;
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
                    repeated.Add(mark);
                    Add(PileRules.TypeMarkRepeated, IssueSeverity.Error,
                        group.Select(r => Cell(PileTables.Types, r.Row, PileTables.Type)),
                        AllRoles.Select(r => new OutputKey(Kind(r), mark)),
                        new[] { IssueText.Pair("type", mark), IssueText.Pair("count", (long)group.Count) });
                    continue;
                }

                var type = new TypeState(group[0], mark);
                PileTypeRow row = group[0];
                OutputKey[] all = AllRoles.Select(r => new OutputKey(Kind(r), mark)).ToArray();
                bool diameterOk = Check(Cell(PileTables.Types, row.Row, PileTables.Diameter), mark, row.Diameter,
                                        0, true, MaxDiameter, false, all);
                bool coverOk = Check(Cell(PileTables.Types, row.Row, PileTables.Cover), mark, row.Cover,
                                     0, false, MaxCover, false, all);
                bool cageOk = Check(Cell(PileTables.Types, row.Row, PileTables.CageLength), mark, row.CageLength,
                                    0, true, MaxCage, false, all);
                // Every bar line carries the type's number of piles, so a number refused stops them all.
                bool countOk = Check(Cell(PileTables.Types, row.Row, PileTables.PileCount), mark, row.Piles,
                                     0, false, MaxPiles, true, all);
                type.SectionOk = diameterOk && coverOk;
                type.CageOk = cageOk;
                type.Piles = countOk ? (int)row.Piles : 0;
                type.CountOk = countOk;
                if (!(type.SectionOk && type.CageOk && countOk)) type.Blocked.UnionWith(AllRoles);
                if (!cageOk) type.ArrangementStopped = true;     // the runs end at the cage bottom
                types.Add(type);
            }
            return types;
        }

        private void ReadZones<T>(IEnumerable<T> rows, Dictionary<string, TypeState> byMark, HashSet<string> repeated)
            where T : PileZoneRow
        {
            foreach (T zone in rows)
            {
                string mark = Trim(zone.Type);
                TypeState type;
                if (!byMark.TryGetValue(mark, out type))
                {
                    if (!repeated.Contains(mark))
                    {
                        Add(PileRules.UnknownType, IssueSeverity.Error, Cells(Cell(zone.Table, zone.Row, PileTables.Type)),
                            null, new[] { IssueText.Pair("type", mark) });
                    }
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
                bool barOk = Check(Cell(zone.Table, zone.Row, PileTables.Bar), type.Mark, zone.Bar, BarRange, withRings);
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
                    ownOk = Check(Cell(zone.Table, zone.Row, PileTables.Pitch), type.Mark, spiral.Pitch,
                                  barOk ? zone.Bar : 0, true, MaxPitch, false, own);
                }
                else
                {
                    ownOk = Check(Cell(zone.Table, zone.Row, PileTables.Spacing), type.Mark, ring.Spacing,
                                  barOk ? zone.Bar : 0, true, MaxCage, false, own);
                }

                type.Zones(role).Add(zone);
                if (!(fromOk && toOk)) type.UnplacedZones.Add(zone);
                if (!(fromOk && toOk && barOk && ownOk))
                {
                    type.InvalidZones.Add(zone);
                    type.Blocked.Add(role);
                    if (longitudinal) StopArrangement(type);
                }
                if (!barOk && role != BarRole.Ring)
                {
                    type.Blocked.Add(BarRole.Ring);
                    if (role == BarRole.Longitudinal) type.LongitudinalBarsOk = false;
                    else type.SpiralBarsOk = false;
                }
            }
        }

        /// <summary>
        /// Gives each pile the type it belongs to, for the shop drawing, and counts per type the piles with coordinates,
        /// for P-04: no pile changes its type's number. P-01 and P-02 look at every row, its mark alone; P-05 at its levels.
        /// </summary>
        private List<SchedulePile> ReadPiles(Dictionary<string, TypeState> byMark, HashSet<string> repeated)
        {
            var piles = new List<SchedulePile>();
            var groups = new Dictionary<string, List<PileRow>>(StringComparer.OrdinalIgnoreCase);
            var order = new List<string>();
            foreach (PileRow pile in _project.Piles)
            {
                string mark = Trim(pile.Mark);
                string typeMark = Trim(pile.Type);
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
                    if (HasCoordinates(pile)) type.Coordinates++;
                }
                else if (!repeated.Contains(typeMark))
                {
                    Add(PileRules.UnknownType, IssueSeverity.Error, Cells(Cell(PileTables.Piles, pile.Row, PileTables.Type)),
                        null,
                        new[] { IssueText.Pair("pile", mark), IssueText.Pair("type", typeMark) });
                }
                Levels(pile, mark, typeMark, known ? type : null);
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

        /// <summary>A pile has coordinates, for P-04, when its X and Y are both given and finite: one alone places no pile.</summary>
        private static bool HasCoordinates(PileRow pile)
        {
            return pile.X.HasValue && pile.Y.HasValue
                   && !double.IsNaN(pile.X.Value) && !double.IsInfinity(pile.X.Value)
                   && !double.IsNaN(pile.Y.Value) && !double.IsInfinity(pile.Y.Value);
        }

        /// <summary>
        /// P-05: a toe above the cut-off reads the two levels alone; a cage longer than the pile reads them and the type's
        /// cage. A level left out leaves the check unmade; one given and refused (V-01) stops nothing but the check.
        /// </summary>
        private void Levels(PileRow pile, string mark, string typeMark, TypeState type)
        {
            bool cutOffOk = pile.CutOff.HasValue
                            && Check(Cell(PileTables.Piles, pile.Row, PileTables.CutOff), typeMark, pile.CutOff.Value,
                                     MinLevel, false, MaxLevel, false, new OutputKey[0]);
            bool toeOk = pile.Toe.HasValue
                         && Check(Cell(PileTables.Piles, pile.Row, PileTables.Toe), typeMark, pile.Toe.Value,
                                  MinLevel, false, MaxLevel, false, new OutputKey[0]);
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
            if (type == null || !type.CageOk) return;
            double length = (cutOff - toe) * 1000;
            if (type.Row.CageLength <= length + Tol) return;
            Add(PileRules.LevelsDoNotHoldCage, IssueSeverity.Warning,
                levels.Concat(new[] { Cell(PileTables.Types, type.Row.Row, PileTables.CageLength) }), null,
                new[] { IssueText.Pair("type", type.Mark), IssueText.Pair("pile", mark), IssueText.Pair("problem", "cage"),
                        IssueText.Pair("cutOff", cutOff), IssueText.Pair("toe", toe),
                        IssueText.Pair("cage", type.Row.CageLength), IssueText.Pair("length", length) });
        }

        // ---- One pile type -------------------------------------------------------------------------------------

        /// <summary>
        /// One type's checks, then the bars of every bar type no Error stopped. Each check is made whenever the values it
        /// reads are valid, whatever else is stopped (owner ruling R4: an Error stops only what it feeds).
        /// </summary>
        private PileTypeSchedule Schedule(TypeState type, bool stockOk, bool minimumOk)
        {
            PileTypeRow row = type.Row;
            if (type.CountOk && type.Piles == 0)
            {
                Add(PileRules.TypeWithoutPiles, IssueSeverity.Info, Cells(Cell(PileTables.Types, row.Row, PileTables.PileCount)),
                    null, new[] { IssueText.Pair("type", type.Mark) });
            }
            if (type.CountOk && type.Coordinates > 0 && type.Coordinates != type.Piles)
            {
                Add(PileRules.PileCountDiffers, IssueSeverity.Warning, Cells(Cell(PileTables.Types, row.Row, PileTables.PileCount)),
                    null, new[] { IssueText.Pair("type", type.Mark), IssueText.Pair("count", (long)type.Piles),
                                  IssueText.Pair("coordinates", (long)type.Coordinates) });
            }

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
                        Add(PileRules.NoZones, IssueSeverity.Error, Cells(Cell(PileTables.Types, row.Row, PileTables.Type)),
                            Keys(type.Mark, role, BarRole.Ring),
                            new[] { IssueText.Pair("type", type.Mark), IssueText.Pair("role", RoleName(role)) });
                        type.Blocked.Add(role);
                        type.Blocked.Add(BarRole.Ring);
                        if (role == BarRole.Longitudinal) type.ArrangementStopped = true;
                    }
                    continue;
                }
                if (type.HasUnplacedZone(role) || Covers(type, role, zones)) continue;
                if (role == BarRole.Longitudinal) StopArrangement(type);
                else type.Blocked.Add(role);
            }

            List<PileZoneRow> longZones = sorted[BarRole.Longitudinal];
            List<PileZoneRow> spiralZones = sorted[BarRole.Spiral];
            List<PileZoneRow> ringZones = sorted[BarRole.Ring];

            // The section: the spiral's inside diameter needs the pile's diameter and cover and the largest spiral bar; the
            // cage fits when the largest longitudinal bar has room inside it.
            bool spiralKnown = type.SectionOk && spiralZones.Count > 0 && type.SpiralBarsOk;
            bool longKnown = longZones.Count > 0 && type.LongitudinalBarsOk;
            double dsMax = spiralKnown ? spiralZones.Max(z => z.Bar) : double.NaN;
            double dlMax = longKnown ? longZones.Max(z => z.Bar) : double.NaN;
            double inner = row.Diameter - 2 * row.Cover - 2 * dsMax;     // the spiral's inside diameter
            bool cageFits = false, noRoom = false;

            // Room inside the pile.
            if (spiralKnown)
            {
                double room = longKnown ? inner - 2 * dlMax : inner;
                if (room <= 0)
                {
                    noRoom = true;
                    Add(PileRules.NoRoom, IssueSeverity.Error,
                        Cells(Cell(PileTables.Types, row.Row, PileTables.Diameter), Cell(PileTables.Types, row.Row, PileTables.Cover)),
                        Keys(type.Mark, AllRoles),
                        new[] { IssueText.Pair("type", type.Mark), IssueText.Pair("part", "cage"), IssueText.Pair("room", room) });
                    type.Blocked.UnionWith(AllRoles);
                }
                else
                {
                    cageFits = longKnown;
                }
            }

            // The longitudinal bar each ring sits inside: the one size, or, where the size changes, the largest bar present
            // where the ring sits, which the bars' arrangement gives (#231 issuecomment-7517656844, decision 4).
            List<Group> runs = null;
            Profile sizes = null;
            if (cageFits)
            {
                if (!type.SizesVary) sizes = Profile.Uniform(dlMax);
                else if (!type.ArrangementStopped) sizes = Profile.Of(runs = LongitudinalRuns(longZones, row.CageLength));
            }
            Dictionary<PileZoneRow, List<double>> rings = RingPositions(ringZones, type);
            var ringsThatFit = new List<KeyValuePair<PileZoneRow, List<double>>>();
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
                    double ringRoom = inner - 2 * under.Max() - zone.Bar;
                    if (ringRoom > 0)
                    {
                        ringsThatFit.Add(new KeyValuePair<PileZoneRow, List<double>>(zone, under));
                        continue;
                    }
                    Add(PileRules.NoRoom, IssueSeverity.Error, Cells(Cell(PileTables.Rings, zone.Row, PileTables.Bar)),
                        Keys(type.Mark, BarRole.Ring),
                        new[] { IssueText.Pair("type", type.Mark), IssueText.Pair("part", "ring"),
                                IssueText.Pair("room", ringRoom) });
                    type.Blocked.Add(BarRole.Ring);
                }
            }

            // Laps a run cannot be cut with, and rings no stock bar can make.
            if (stockOk)
            {
                double half = _settings.StockLength / 2;
                LapCheck(type, BarRole.Longitudinal, longZones, half);
                LapCheck(type, BarRole.Spiral, spiralZones, half);
                if (_laps[BarRole.Ring].Ok)
                {
                    foreach (KeyValuePair<PileZoneRow, List<double>> fit in ringsThatFit)
                    {
                        PileZoneRow zone = fit.Key;
                        int length = fit.Value.Max(dl => RingLength(inner, dl, zone.Bar));     // the ring inside the smallest bar
                        if (length <= _settings.StockLength) continue;
                        Add(PileRules.RingLongerThanStock, IssueSeverity.Error,
                            Cells(Cell(PileTables.Rings, zone.Row, PileTables.Bar), Cell(PileTables.Settings, 0, PileTables.StockLength)),
                            Keys(type.Mark, BarRole.Ring),
                            new[] { IssueText.Pair("type", type.Mark), IssueText.Pair("length", (long)length),
                                    IssueText.Pair("stock", _settings.StockLength) });
                        type.Blocked.Add(BarRole.Ring);
                    }
                }
            }

            // The spacing of the longitudinal bars, in each zone whose values are valid.
            if (cageFits && minimumOk)
                SpacingCheck(type, longZones.Where(z => !type.InvalidZones.Contains(z)), inner);

            // The bars of every bar type no Error stopped, in mark order.
            var bars = new List<Pending>();
            if (!type.IsBlocked(BarRole.Longitudinal))
                bars.AddRange(LongitudinalBars(runs ?? LongitudinalRuns(longZones, row.CageLength)));
            if (!type.IsBlocked(BarRole.Spiral))
                bars.AddRange(SpiralBars(spiralZones, inner));
            if (!type.IsBlocked(BarRole.Ring))
                bars.AddRange(RingBars(ringZones, rings, inner, sizes));

            var schedule = new List<ScheduleBar>();
            for (int i = 0; i < bars.Count; i++)
            {
                Pending p = bars[i];
                string mark = string.Format(CultureInfo.InvariantCulture, "{0}-{1:00}", type.Mark, i + 1);
                schedule.Add(new ScheduleBar(mark, type.Mark, p.Role, p.Shape, p.Bar, p.Length, p.PerPile, type.Piles,
                                             p.A, p.B, p.C, p.From, p.To));
            }
            return new PileTypeSchedule(row, type.Mark, type.Piles, schedule, type.Blocked,
                                        spiralKnown && !noRoom ? inner : (double?)null);
        }

        /// <summary>
        /// Z-01: sorted, the zones must run from the top to the cage bottom with no gap and no overlap; with the cage length
        /// refused, they are checked for gaps and overlaps alone. Returns true when they pass.
        /// </summary>
        private bool Covers(TypeState type, BarRole role, List<PileZoneRow> zones)
        {
            int before = _issues.Count;
            bool cageKnown = type.CageOk;
            double cage = type.Row.CageLength;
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
                if (cageKnown && zone.To > cage + Tol)
                {
                    Coverage(type, role, "beyond", Math.Max(zone.From, cage), zone.To,
                             Cells(Cell(zone.Table, zone.Row, PileTables.To), Cell(PileTables.Types, type.Row.Row, PileTables.CageLength)));
                }
                if (zone.To > cursor)
                {
                    cursor = zone.To;
                    reacher = zone;
                }
            }
            if (cageKnown && cursor < cage - Tol)
            {
                Coverage(type, role, "uncovered", cursor, cage,
                         Cells(Cell(reacher.Table, reacher.Row, PileTables.To), Cell(PileTables.Types, type.Row.Row, PileTables.CageLength)));
            }
            return _issues.Count == before;
        }

        private void Coverage(TypeState type, BarRole role, string problem, double from, double to, IEnumerable<SourceRef> cells)
        {
            Add(PileRules.ZonesDoNotCover, IssueSeverity.Error, cells,
                role == BarRole.Longitudinal ? ArrangementKeys(type) : Keys(type.Mark, role),
                new[] { IssueText.Pair("type", type.Mark), IssueText.Pair("role", RoleName(role)),
                        IssueText.Pair("problem", problem), IssueText.Pair("from", from), IssueText.Pair("to", to) });
        }

        /// <summary>K-01: a lap of half a stock bar or more cannot cut a run; each zone with a valid bar is checked.</summary>
        private void LapCheck(TypeState type, BarRole role, List<PileZoneRow> zones, double half)
        {
            Lap lap = _laps[role];
            if (!lap.Ok) return;
            List<PileZoneRow> over = zones.Where(z => IsValidBar(z.Bar) && LapLength(role, z.Bar) >= half).ToList();
            if (over.Count == 0) return;
            var cells = new List<SourceRef> { Cell(PileTables.Settings, 0, lap.Column), Cell(PileTables.Settings, 0, PileTables.StockLength) };
            cells.AddRange(over.Select(z => Cell(z.Table, z.Row, PileTables.Bar)));
            Add(PileRules.LapTooLong, IssueSeverity.Error, cells, Keys(type.Mark, role),
                new[] { IssueText.Pair("type", type.Mark), IssueText.Pair("role", RoleName(role)),
                        IssueText.Pair("lap", over.Max(z => LapLength(role, z.Bar))), IssueText.Pair("stock", _settings.StockLength) });
            type.Blocked.Add(role);
        }

        /// <summary>
        /// S-01: the clear distance between neighbouring longitudinal bars, along the chord, in each zone, its bars on the
        /// circle <paramref name="inner"/> − their size.
        /// </summary>
        private void SpacingCheck(TypeState type, IEnumerable<PileZoneRow> zones, double inner)
        {
            double minimum = _settings.MinClearSpacing;
            foreach (PileZoneRow zone in zones)
            {
                int count = (int)((LongitudinalZoneRow)zone).Count;
                if (count < 2) continue;
                double clear = (inner - zone.Bar) * Math.Sin(Math.PI / count) - zone.Bar;
                if (clear >= minimum - Tol) continue;
                Add(PileRules.ClearSpacing, IssueSeverity.Warning, Cells(Cell(PileTables.Longitudinal, zone.Row, PileTables.Count)),
                    null,
                    new[] { IssueText.Pair("type", type.Mark), IssueText.Pair("from", zone.From), IssueText.Pair("to", zone.To),
                            IssueText.Pair("count", (long)count), IssueText.Pair("clear", clear),
                            IssueText.Pair("minimum", minimum) });
            }
        }

        // ---- Cutting -------------------------------------------------------------------------------------------

        /// <summary>
        /// The longitudinal bars' runs, top down, bar line by bar line. Where a zone has fewer bars than the one above, the
        /// bars added last stop, each running one lap past its zone. Where it has more, bars are added, starting one lap above
        /// it or at its top (<see cref="mbi.rebarx.core.AddedBarsStart"/>). Where the bar size changes, every bar line ends
        /// and goes on in the new size, lapped by the larger or the smaller bar's lap
        /// (<see cref="mbi.rebarx.core.SizeChangeLapBar"/>), the upper bars running down or the lower bars up
        /// (<see cref="mbi.rebarx.core.SizeChangeLapPosition"/>). No run starts above the top or ends past the bottom; bar
        /// lines of one run and size are one group (#231 issuecomment-7517656844).
        /// </summary>
        private List<Group> LongitudinalRuns(List<PileZoneRow> zones, double cage)
        {
            double k = _laps[BarRole.Longitudinal].InBars;
            bool larger = _settings.SizeChangeLapBar == SizeChangeLapBar.Larger;
            bool upperRunDown = _settings.SizeChangeLapPosition == SizeChangeLapPosition.UpperBarsRunDown;
            bool lapAbove = _settings.AddedBarsStart == AddedBarsStart.OneLapAbove;
            var groups = new List<Group>();
            var lines = new List<Line>();       // the bar lines running, the last added last
            for (int j = 0; j < zones.Count; j++)
            {
                var zone = (LongitudinalZoneRow)zones[j];
                int count = (int)zone.Count;
                double start = 0;
                if (j > 0)
                {
                    PileZoneRow above = zones[j - 1];
                    double end = above.To;      // where the zone above ends, and this one starts, to the tolerance
                    start = zone.From;
                    while (lines.Count > count)
                    {
                        Line stopped = lines[lines.Count - 1];
                        lines.RemoveAt(lines.Count - 1);
                        AddRun(groups, stopped.Start, Math.Min(cage, end + k * stopped.Bar), stopped.Bar);
                    }
                    if (zone.Bar != above.Bar)
                    {
                        double lap = k * (larger ? Math.Max(zone.Bar, above.Bar) : Math.Min(zone.Bar, above.Bar));
                        for (int i = 0; i < lines.Count; i++)
                        {
                            AddRun(groups, lines[i].Start, upperRunDown ? Math.Min(cage, end + lap) : end, lines[i].Bar);
                            lines[i] = new Line(upperRunDown ? start : Math.Max(0, start - lap), zone.Bar);
                        }
                    }
                    if (lapAbove) start = Math.Max(0, start - k * zone.Bar);
                }
                while (lines.Count < count)
                    lines.Add(new Line(start, zone.Bar));
            }
            double bottom = zones[zones.Count - 1].To;
            foreach (Line line in lines)
                AddRun(groups, line.Start, bottom, line.Bar);
            return groups;
        }

        private static void AddRun(List<Group> groups, double start, double end, double bar)
        {
            Group same = groups.FirstOrDefault(g => Math.Abs(g.Start - start) < Tol && Math.Abs(g.End - end) < Tol && g.Bar == bar);
            if (same != null) same.Lines++;
            else groups.Add(new Group(start, end, bar));
        }

        /// <summary>Each run cut from stock bars lapped by its own bar's lap; runs from the top first, the longest first.</summary>
        private IEnumerable<Pending> LongitudinalBars(List<Group> runs)
        {
            double stock = _settings.StockLength;
            var bars = new List<Pending>();
            foreach (Group group in runs.OrderBy(g => g.Start).ThenByDescending(g => g.End).ThenByDescending(g => g.Bar))
            {
                BarRun cut = BarCutting.Cut(group.End - group.Start, stock, LapLength(BarRole.Longitudinal, group.Bar));
                if (cut.FullBars > 0)
                {
                    int full = BarCutting.RoundUp(stock);
                    bars.Add(new Pending(BarRole.Longitudinal, BarShape.Straight, group.Bar, full, group.Lines * cut.FullBars,
                                         full, null, null, group.Start, group.End));
                }
                bars.Add(new Pending(BarRole.Longitudinal, BarShape.Straight, group.Bar, cut.LastLength, group.Lines,
                                     cut.LastLength, null, null, group.Start, group.End));
            }
            return bars;
        }

        /// <summary>Each spiral zone is its own run: the exact helix, wound on the longitudinal bars.</summary>
        private IEnumerable<Pending> SpiralBars(List<PileZoneRow> zones, double inner)
        {
            double stock = _settings.StockLength;
            var bars = new List<Pending>();
            foreach (PileZoneRow zone in zones)
            {
                double ds = zone.Bar;
                double pitch = ((SpiralZoneRow)zone).Pitch;
                double outside = inner + 2 * ds;
                double perTurn = BarCutting.HelixTurn(inner + ds, pitch);
                double turns = (zone.To - zone.From) / pitch;
                double total = turns * perTurn;
                BarRun cut = BarCutting.Cut(total, stock, LapLength(BarRole.Spiral, ds));
                if (cut.FullBars > 0)
                {
                    int full = BarCutting.RoundUp(stock);
                    bars.Add(new Pending(BarRole.Spiral, BarShape.Helix, ds, full, cut.FullBars,
                                         outside, pitch, full / perTurn, zone.From, zone.To));
                }
                bars.Add(new Pending(BarRole.Spiral, BarShape.Helix, ds, cut.LastLength, 1,
                                     outside, pitch, cut.LastLength / perTurn, zone.From, zone.To));
            }
            return bars;
        }

        /// <summary>
        /// Each ring zone whose values are valid, with its rings: at its start and every spacing after it; a ring on a zone
        /// boundary belongs to the zone above.
        /// </summary>
        private static Dictionary<PileZoneRow, List<double>> RingPositions(List<PileZoneRow> zones, TypeState type)
        {
            var positions = new Dictionary<PileZoneRow, List<double>>();
            double? last = null;
            foreach (PileZoneRow zone in zones)
            {
                if (type.InvalidZones.Contains(zone))
                {
                    last = null;
                    continue;
                }
                double spacing = ((RingZoneRow)zone).Spacing;
                int count = (int)Math.Floor((zone.To - zone.From + Tol) / spacing) + 1;
                var at = new List<double>();
                for (int i = 0; i < count; i++)
                    at.Add(zone.From + i * spacing);
                if (last.HasValue && Math.Abs(zone.From - last.Value) < Tol) at.RemoveAt(0);
                last = zone.From + (count - 1) * spacing;
                positions[zone] = at;
            }
            return positions;
        }

        /// <summary>Each ring zone's rings, a bar mark for each longitudinal bar size they sit inside.</summary>
        private IEnumerable<Pending> RingBars(List<PileZoneRow> zones, Dictionary<PileZoneRow, List<double>> positions,
                                              double inner, Profile sizes)
        {
            var bars = new List<Pending>();
            foreach (PileZoneRow zone in zones)
            {
                foreach (Stretch piece in sizes.Pieces(zone, positions[zone]))
                {
                    bars.Add(new Pending(BarRole.Ring, BarShape.Ring, zone.Bar, RingLength(inner, piece.Bar, zone.Bar), piece.Rings,
                                         null, null, null, piece.From, piece.To));
                }
            }
            return bars;
        }

        /// <summary>A ring's cut length: its centre-line circle, inside the longitudinal bars, and one lap.</summary>
        private int RingLength(double inner, double dl, double dr)
        {
            double centre = inner - 2 * dl - dr;
            return BarCutting.RoundUp(Math.PI * centre + LapLength(BarRole.Ring, dr));
        }

        /// <summary>A bar type's lap, mm: its setting, in bar diameters, times the bar. K-01 and the cutters read it here.</summary>
        private double LapLength(BarRole role, double bar)
        {
            return _laps[role].InBars * bar;
        }

        // ---- Helpers -------------------------------------------------------------------------------------------

        private bool CheckSetting(string column, double value, double min, double max, IEnumerable<OutputKey> blocks)
        {
            return Check(Cell(PileTables.Settings, 0, column), null, value, min, false, max, false, blocks.ToArray());
        }

        /// <summary>V-01 on one of the options, 0 or 1: a value outside them stops the arrangement of the types it feeds.</summary>
        private void CheckOption(string column, int value, IEnumerable<TypeState> fed)
        {
            List<TypeState> types = fed.ToList();
            if (Check(Cell(PileTables.Settings, 0, column), null, value, 0, false, 1, true,
                      types.SelectMany(ArrangementKeys).ToArray()))
                return;
            foreach (TypeState type in types)
                StopArrangement(type);
        }

        /// <summary>
        /// What stops the longitudinal bars' arrangement stops the bars, and the rings when the bar size changes: they sit
        /// inside the largest bar present where they sit.
        /// </summary>
        private static OutputKey[] ArrangementKeys(TypeState type)
        {
            return type.SizesVary ? Keys(type.Mark, BarRole.Longitudinal, BarRole.Ring) : Keys(type.Mark, BarRole.Longitudinal);
        }

        private static void StopArrangement(TypeState type)
        {
            type.ArrangementStopped = true;
            type.Blocked.Add(BarRole.Longitudinal);
            if (type.SizesVary) type.Blocked.Add(BarRole.Ring);
        }

        /// <summary>The longitudinal count rises going down between two neighbouring zones whose counts are valid.</summary>
        private static bool CountRises(TypeState type)
        {
            List<PileZoneRow> zones = Sorted(type.Zones(BarRole.Longitudinal));
            for (int i = 1; i < zones.Count; i++)
            {
                double above = ((LongitudinalZoneRow)zones[i - 1]).Count;
                double below = ((LongitudinalZoneRow)zones[i]).Count;
                if (IsValidCount(above) && IsValidCount(below) && below > above) return true;
            }
            return false;
        }

        private static List<PileZoneRow> Sorted(IEnumerable<PileZoneRow> zones)
        {
            return zones.OrderBy(z => z.From).ThenBy(z => z.To).ThenBy(z => z.Row).ToList();
        }

        private bool Check(SourceRef cell, string type, double value, double min, bool minExcluded, double max, bool whole,
                           OutputKey[] blocks)
        {
            return Check(cell, type, value, new ValueRange(min, minExcluded, max, whole), blocks);
        }

        /// <summary>V-01: the value is finite and in its range, and whole when asked; otherwise an Error.</summary>
        private bool Check(SourceRef cell, string type, double value, ValueRange range, OutputKey[] blocks)
        {
            if (range.Contains(value)) return true;

            var data = new List<KeyValuePair<string, string>>();
            if (type != null) data.Add(IssueText.Pair("type", type));
            data.Add(IssueText.Pair("field", cell.Column));
            data.Add(IssueText.Pair("value", value));
            data.Add(IssueText.Pair("min", range.Min));
            data.Add(IssueText.Pair("max", range.Max));
            if (range.MinExcluded) data.Add(IssueText.Pair("above", "true"));
            if (range.Whole) data.Add(IssueText.Pair("whole", "true"));
            Add(PileRules.ValueImpossible, IssueSeverity.Error, Cells(cell), blocks, data);
            return false;
        }

        private static bool IsValidBar(double bar)
        {
            return BarRange.Contains(bar);
        }

        private static bool IsValidCount(double count)
        {
            return CountRange.Contains(count);
        }

        private void Add(string rule, IssueSeverity severity, IEnumerable<SourceRef> cells, IEnumerable<OutputKey> blocks,
                         IEnumerable<KeyValuePair<string, string>> data)
        {
            _issues.Add(new Issue(rule, severity, cells, blocks, data));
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

        private static string Trim(string text)
        {
            return text == null ? string.Empty : text.Trim();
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
                LongitudinalBarsOk = true;
                SpiralBarsOk = true;
            }

            internal PileTypeRow Row { get; }

            internal string Mark { get; }

            /// <summary>The pile's diameter and cover are valid.</summary>
            internal bool SectionOk { get; set; }

            /// <summary>The cage length is valid.</summary>
            internal bool CageOk { get; set; }

            internal bool LongitudinalBarsOk { get; set; }

            internal bool SpiralBarsOk { get; set; }

            /// <summary>The number of piles entered; 0 when refused.</summary>
            internal int Piles { get; set; }

            /// <summary>The number of piles is valid.</summary>
            internal bool CountOk { get; set; }

            /// <summary>The type's piles the piles table gives coordinates for (P-04).</summary>
            internal int Coordinates { get; set; }

            internal HashSet<BarRole> Blocked { get; } = new HashSet<BarRole>();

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

            /// <summary>An Error stopped the longitudinal bars' arrangement: their runs are unknown.</summary>
            internal bool ArrangementStopped { get; set; }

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

        /// <summary>One bar type's lap: the setting it is read from, its value in bar diameters, and whether V-01 passed it.</summary>
        private sealed class Lap
        {
            internal Lap(string column, double inBars)
            {
                Column = column;
                InBars = inBars;
            }

            internal string Column { get; }

            internal double InBars { get; }

            internal bool Ok { get; set; }
        }

        /// <summary>Bar lines that run alike: from <see cref="Start"/> to <see cref="End"/>, in one size.</summary>
        private sealed class Group
        {
            internal Group(double start, double end, double bar)
            {
                Start = start;
                End = end;
                Bar = bar;
                Lines = 1;
            }

            internal double Start { get; }

            internal double End { get; }

            internal double Bar { get; }

            internal int Lines { get; set; }
        }

        /// <summary>One bar line running: where its run started, and its size.</summary>
        private struct Line
        {
            internal Line(double start, double bar)
            {
                Start = start;
                Bar = bar;
            }

            internal double Start { get; }

            internal double Bar { get; }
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
        }
    }
}
