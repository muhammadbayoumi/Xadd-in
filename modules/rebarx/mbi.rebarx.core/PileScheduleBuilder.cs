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
        private const double Tol = BarCutting.Tolerance;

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
            var everyType = new HashSet<BarRole>();
            bool stockOk = CheckSetting(PileTables.StockLength, _settings.StockLength, MinStock, MaxStock, AllRoles);
            if (!stockOk) everyType.UnionWith(AllRoles);
            foreach (BarRole role in AllRoles)
            {
                Lap lap = _laps[role];
                lap.Ok = CheckSetting(lap.Column, lap.InBars, 0, MaxLap, role);
                if (!lap.Ok) everyType.Add(role);
            }
            bool minimumOk = CheckSetting(PileTables.MinClearSpacing, _settings.MinClearSpacing, 0, MaxMinSpacing);

            var repeated = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<TypeState> types = ReadTypes(repeated);
            var byMark = types.ToDictionary(t => t.Mark, StringComparer.OrdinalIgnoreCase);
            ReadZones(_project.Longitudinal, byMark, repeated);
            ReadZones(_project.Spiral, byMark, repeated);
            ReadZones(_project.Rings, byMark, repeated);
            List<SchedulePile> piles = ReadPiles(byMark, repeated);

            var schedules = new List<PileTypeSchedule>();
            foreach (TypeState type in types)
            {
                type.Blocked.UnionWith(everyType);
                schedules.Add(Schedule(type, stockOk, minimumOk));
            }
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
                type.SectionOk = diameterOk && coverOk;
                type.CageOk = cageOk;
                if (!(type.SectionOk && type.CageOk)) type.Blocked.UnionWith(AllRoles);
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
                OutputKey[] own = { new OutputKey(Kind(role), type.Mark) };
                OutputKey[] withRings = role == BarRole.Ring
                    ? own
                    : new[] { own[0], new OutputKey(OutputKind.RingBars, type.Mark) };

                bool fromOk = Check(Cell(zone.Table, zone.Row, PileTables.From), type.Mark, zone.From,
                                    0, false, MaxCage, false, own);
                bool toOk = Check(Cell(zone.Table, zone.Row, PileTables.To), type.Mark, zone.To,
                                  fromOk ? zone.From : 0, true, MaxCage, false, own);
                bool barOk = Check(Cell(zone.Table, zone.Row, PileTables.Bar), type.Mark, zone.Bar,
                                   MinBar, false, MaxBar, false, withRings);
                bool ownOk;
                var longitudinal = zone as LongitudinalZoneRow;
                var spiral = zone as SpiralZoneRow;
                var ring = zone as RingZoneRow;
                if (longitudinal != null)
                {
                    ownOk = Check(Cell(zone.Table, zone.Row, PileTables.Count), type.Mark, longitudinal.Count,
                                  1, false, MaxCount, true, own);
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
                if (longitudinal != null && !ownOk) type.RefusedCounts.Add(zone);
                if (!(fromOk && toOk && barOk && ownOk))
                {
                    type.InvalidZones.Add(zone);
                    type.Blocked.Add(role);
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
        /// Counts each pile in its type, and says per pile whether it is counted: only its type decides it. P-01 and P-02
        /// look at every row, its mark alone.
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
                bool counted = byMark.TryGetValue(typeMark, out type);
                piles.Add(new SchedulePile(pile, counted));
                if (counted)
                {
                    type.Piles++;
                }
                else if (!repeated.Contains(typeMark))
                {
                    Add(PileRules.UnknownType, IssueSeverity.Error, Cells(Cell(PileTables.Piles, pile.Row, PileTables.Type)),
                        null,
                        new[] { IssueText.Pair("pile", mark), IssueText.Pair("type", typeMark) });
                }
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

        // ---- One pile type -------------------------------------------------------------------------------------

        /// <summary>
        /// One type's checks, then the bars of every bar type no Error stopped. Each check is made whenever the values it
        /// reads are valid, whatever else is stopped (owner ruling R4: an Error stops only what it feeds).
        /// </summary>
        private PileTypeSchedule Schedule(TypeState type, bool stockOk, bool minimumOk)
        {
            PileTypeRow row = type.Row;
            if (type.Piles == 0)
            {
                Add(PileRules.TypeWithoutPiles, IssueSeverity.Info, Cells(Cell(PileTables.Types, row.Row, PileTables.Type)),
                    null, new[] { IssueText.Pair("type", type.Mark) });
            }

            // Each bar type's zones, sorted. Z-01 reads only where each zone starts and ends, so it is checked unless a From or
            // a To was refused.
            var sorted = new Dictionary<BarRole, List<PileZoneRow>>();
            bool longZonesMeet = false;
            foreach (BarRole role in AllRoles)
            {
                List<PileZoneRow> zones = type.Zones(role).OrderBy(z => z.From).ThenBy(z => z.To).ThenBy(z => z.Row).ToList();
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
                    }
                    continue;
                }
                if (type.HasUnplacedZone(role)) continue;
                bool meet;
                if (!Covers(type, role, zones, out meet)) type.Blocked.Add(role);
                if (role == BarRole.Longitudinal) longZonesMeet = meet;
            }

            List<PileZoneRow> longZones = sorted[BarRole.Longitudinal];
            List<PileZoneRow> spiralZones = sorted[BarRole.Spiral];
            List<PileZoneRow> ringZones = sorted[BarRole.Ring];

            // What v0.1 details: one longitudinal bar size, and a count that stays or falls going down.
            bool oneSize = true;
            if (longZones.Count > 0 && type.LongitudinalBarsOk)
            {
                double size = longZones[0].Bar;
                List<PileZoneRow> other = longZones.Where(z => z.Bar != size).ToList();
                if (other.Count > 0)
                {
                    oneSize = false;
                    Add(PileRules.BarSizeChanges, IssueSeverity.Error,
                        longZones.Select(z => Cell(PileTables.Longitudinal, z.Row, PileTables.Bar)),
                        Keys(type.Mark, BarRole.Longitudinal, BarRole.Ring),
                        new[] { IssueText.Pair("type", type.Mark), IssueText.Pair("bar", size),
                                IssueText.Pair("otherBar", other[0].Bar) });
                    type.Blocked.Add(BarRole.Longitudinal);
                    type.Blocked.Add(BarRole.Ring);
                }
            }
            // L-01 reads the counts of zones that meet one another, and nothing of the cage: a gap or an overlap between two
            // zones, or a position or a count refused, leaves a rising count undefined.
            if (longZonesMeet && !longZones.Any(type.RefusedCounts.Contains))
            {
                for (int i = 1; i < longZones.Count; i++)
                {
                    double above = ((LongitudinalZoneRow)longZones[i - 1]).Count;
                    double below = ((LongitudinalZoneRow)longZones[i]).Count;
                    if (below <= above) continue;
                    Add(PileRules.CountRises, IssueSeverity.Error,
                        Cells(Cell(PileTables.Longitudinal, longZones[i - 1].Row, PileTables.Count),
                              Cell(PileTables.Longitudinal, longZones[i].Row, PileTables.Count)),
                        Keys(type.Mark, BarRole.Longitudinal),
                        new[] { IssueText.Pair("type", type.Mark), IssueText.Pair("at", longZones[i].From),
                                IssueText.Pair("countAbove", (long)above), IssueText.Pair("countBelow", (long)below) });
                    type.Blocked.Add(BarRole.Longitudinal);
                }
            }

            // The section: the spiral's inside diameter needs the pile's diameter and cover and the largest spiral bar; the
            // circle through the longitudinal bars needs their bar too, and a cage that fits.
            bool spiralKnown = type.SectionOk && spiralZones.Count > 0 && type.SpiralBarsOk;
            bool longKnown = longZones.Count > 0 && type.LongitudinalBarsOk && oneSize;
            double dsMax = spiralKnown ? spiralZones.Max(z => z.Bar) : double.NaN;
            double dl = longKnown ? longZones[0].Bar : double.NaN;
            double inner = row.Diameter - 2 * row.Cover - 2 * dsMax;     // the spiral's inside diameter
            bool cageFits = false;
            var ringsThatFit = new List<PileZoneRow>();

            // Room inside the pile.
            if (spiralKnown)
            {
                double room = longKnown ? inner - 2 * dl : inner;
                if (room <= 0)
                {
                    Add(PileRules.NoRoom, IssueSeverity.Error,
                        Cells(Cell(PileTables.Types, row.Row, PileTables.Diameter), Cell(PileTables.Types, row.Row, PileTables.Cover)),
                        Keys(type.Mark, AllRoles),
                        new[] { IssueText.Pair("type", type.Mark), IssueText.Pair("part", "cage"), IssueText.Pair("room", room) });
                    type.Blocked.UnionWith(AllRoles);
                }
                else if (longKnown)
                {
                    cageFits = true;
                    foreach (PileZoneRow zone in ringZones.Where(z => IsValidBar(z.Bar)))
                    {
                        double ringRoom = inner - 2 * dl - zone.Bar;
                        if (ringRoom > 0)
                        {
                            ringsThatFit.Add(zone);
                            continue;
                        }
                        Add(PileRules.NoRoom, IssueSeverity.Error, Cells(Cell(PileTables.Rings, zone.Row, PileTables.Bar)),
                            Keys(type.Mark, BarRole.Ring),
                            new[] { IssueText.Pair("type", type.Mark), IssueText.Pair("part", "ring"),
                                    IssueText.Pair("room", ringRoom) });
                        type.Blocked.Add(BarRole.Ring);
                    }
                }
            }

            double? circle = cageFits ? inner - dl : (double?)null;

            // Laps a run cannot be cut with, and rings no stock bar can make.
            if (stockOk)
            {
                double half = _settings.StockLength / 2;
                LapCheck(type, BarRole.Longitudinal, longZones, half);
                LapCheck(type, BarRole.Spiral, spiralZones, half);
                if (_laps[BarRole.Ring].Ok)
                {
                    foreach (PileZoneRow zone in ringsThatFit)
                    {
                        int length = RingLength(inner, dl, zone.Bar);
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
            if (circle.HasValue && minimumOk)
                SpacingCheck(type, longZones.Where(z => !type.InvalidZones.Contains(z)), circle.Value, dl);

            // The bars of every bar type no Error stopped, in mark order.
            var bars = new List<Pending>();
            if (!type.IsBlocked(BarRole.Longitudinal))
                bars.AddRange(LongitudinalBars(longZones, row.CageLength, dl));
            if (!type.IsBlocked(BarRole.Spiral))
                bars.AddRange(SpiralBars(spiralZones, inner));
            if (!type.IsBlocked(BarRole.Ring))
                bars.AddRange(RingBars(ringZones, inner, dl));

            var schedule = new List<ScheduleBar>();
            for (int i = 0; i < bars.Count; i++)
            {
                Pending p = bars[i];
                string mark = string.Format(CultureInfo.InvariantCulture, "{0}-{1:00}", type.Mark, i + 1);
                schedule.Add(new ScheduleBar(mark, type.Mark, p.Role, p.Shape, p.Bar, p.Length, p.PerPile, type.Piles,
                                             p.A, p.B, p.C, p.From, p.To));
            }
            return new PileTypeSchedule(row, type.Mark, type.Piles, schedule, type.Blocked, circle);
        }

        /// <summary>
        /// Z-01: sorted, the zones must run from the top to the cage bottom with no gap and no overlap; with the cage length
        /// refused, they are checked for gaps and overlaps alone. Returns true when they pass; <paramref name="meet"/> says
        /// whether each zone starts where the zones above it end, whatever the cage (L-01 reads it).
        /// </summary>
        private bool Covers(TypeState type, BarRole role, List<PileZoneRow> zones, out bool meet)
        {
            int before = _issues.Count;
            bool cageKnown = type.CageOk;
            double cage = type.Row.CageLength;
            double cursor = 0;
            PileZoneRow reacher = null;     // the zone that brought the cover down to the cursor
            meet = true;
            foreach (PileZoneRow zone in zones)
            {
                if (zone.From > cursor + Tol)
                {
                    if (reacher != null) meet = false;      // a gap between two zones, not under the cage top
                    var cells = new List<SourceRef>();
                    if (reacher != null) cells.Add(Cell(reacher.Table, reacher.Row, PileTables.To));
                    cells.Add(Cell(zone.Table, zone.Row, PileTables.From));
                    Coverage(type, role, "uncovered", cursor, zone.From, cells);
                }
                else if (zone.From < cursor - Tol)
                {
                    meet = false;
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
            Add(PileRules.ZonesDoNotCover, IssueSeverity.Error, cells, Keys(type.Mark, role),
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

        /// <summary>S-01: the clear distance between neighbouring longitudinal bars, along the chord, in each zone.</summary>
        private void SpacingCheck(TypeState type, IEnumerable<PileZoneRow> zones, double circle, double dl)
        {
            double minimum = _settings.MinClearSpacing;
            foreach (PileZoneRow zone in zones)
            {
                int count = (int)((LongitudinalZoneRow)zone).Count;
                if (count < 2) continue;
                double clear = circle * Math.Sin(Math.PI / count) - dl;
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
        /// Bar line k runs from the top to the end of the last zone with more than k bars; one that stops above the
        /// cage bottom runs one lap further, down to the bottom at most. Lines of one run are one group.
        /// </summary>
        private IEnumerable<Pending> LongitudinalBars(List<PileZoneRow> zones, double cage, double dl)
        {
            double stock = _settings.StockLength;
            double lap = LapLength(BarRole.Longitudinal, dl);
            var counts = zones.Select(z => (int)((LongitudinalZoneRow)z).Count).Concat(new[] { 0 }).ToList();
            var groups = new List<Group>();
            for (int j = zones.Count - 1; j >= 0; j--)
            {
                int lines = counts[j] - counts[j + 1];
                if (lines <= 0) continue;
                double end = zones[j].To;
                double run = end >= cage - Tol ? end : Math.Min(cage, end + lap);
                Group same = groups.FirstOrDefault(g => Math.Abs(g.Run - run) < Tol);
                if (same != null) same.Lines += lines;
                else groups.Add(new Group(run, lines));
            }

            var bars = new List<Pending>();
            foreach (Group group in groups.OrderByDescending(g => g.Run))
            {
                BarRun cut = BarCutting.Cut(group.Run, stock, lap);
                if (cut.FullBars > 0)
                {
                    int full = BarCutting.RoundUp(stock);
                    bars.Add(new Pending(BarRole.Longitudinal, BarShape.Straight, dl, full, group.Lines * cut.FullBars,
                                         full, null, null, 0, group.Run));
                }
                bars.Add(new Pending(BarRole.Longitudinal, BarShape.Straight, dl, cut.LastLength, group.Lines,
                                     cut.LastLength, null, null, 0, group.Run));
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

        /// <summary>Rings at each zone's start and every spacing after it; a ring on a zone boundary is counted once.</summary>
        private IEnumerable<Pending> RingBars(List<PileZoneRow> zones, double inner, double dl)
        {
            var bars = new List<Pending>();
            double? lastPosition = null;
            foreach (PileZoneRow zone in zones)
            {
                double spacing = ((RingZoneRow)zone).Spacing;
                int count = (int)Math.Floor((zone.To - zone.From + Tol) / spacing) + 1;
                bool shared = lastPosition.HasValue && Math.Abs(zone.From - lastPosition.Value) < Tol;
                lastPosition = zone.From + (count - 1) * spacing;
                if (shared) count--;
                if (count > 0)
                {
                    bars.Add(new Pending(BarRole.Ring, BarShape.Ring, zone.Bar, RingLength(inner, dl, zone.Bar), count,
                                         null, null, null, zone.From, zone.To));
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

        private bool CheckSetting(string column, double value, double min, double max, params BarRole[] blocks)
        {
            return Check(Cell(PileTables.Settings, 0, column), null, value, min, false, max, false,
                         blocks.Select(r => new OutputKey(Kind(r), null)).ToArray());
        }

        /// <summary>V-01: the value is finite and in its range, and whole when asked; otherwise an Error.</summary>
        private bool Check(SourceRef cell, string type, double value, double min, bool minExcluded, double max, bool whole,
                           OutputKey[] blocks)
        {
            bool ok = !double.IsNaN(value) && !double.IsInfinity(value)
                      && (minExcluded ? value > min : value >= min) && value <= max
                      && (!whole || Math.Floor(value) == value);
            if (ok) return true;

            var data = new List<KeyValuePair<string, string>>();
            if (type != null) data.Add(IssueText.Pair("type", type));
            data.Add(IssueText.Pair("field", cell.Column));
            data.Add(IssueText.Pair("value", value));
            data.Add(IssueText.Pair("min", min));
            data.Add(IssueText.Pair("max", max));
            if (minExcluded) data.Add(IssueText.Pair("above", "true"));
            if (whole) data.Add(IssueText.Pair("whole", "true"));
            Add(PileRules.ValueImpossible, IssueSeverity.Error, Cells(cell), blocks, data);
            return false;
        }

        private static bool IsValidBar(double bar)
        {
            return !double.IsNaN(bar) && bar >= MinBar && bar <= MaxBar;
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

            internal int Piles { get; set; }

            internal HashSet<BarRole> Blocked { get; } = new HashSet<BarRole>();

            /// <summary>The zones with a value V-01 refused.</summary>
            internal HashSet<PileZoneRow> InvalidZones { get; } = new HashSet<PileZoneRow>();

            /// <summary>The zones whose From or To V-01 refused: no check can place them on the cage.</summary>
            internal HashSet<PileZoneRow> UnplacedZones { get; } = new HashSet<PileZoneRow>();

            /// <summary>The longitudinal zones whose bar count V-01 refused.</summary>
            internal HashSet<PileZoneRow> RefusedCounts { get; } = new HashSet<PileZoneRow>();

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

        private sealed class Group
        {
            internal Group(double run, int lines)
            {
                Run = run;
                Lines = lines;
            }

            internal double Run { get; }

            internal int Lines { get; set; }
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
