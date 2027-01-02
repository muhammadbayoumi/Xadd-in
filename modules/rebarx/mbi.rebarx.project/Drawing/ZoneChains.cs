using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;
using mbi.rebarx.core;
using static mbi.rebarx.ui.drawing.DetailParts;

namespace mbi.rebarx.ui.drawing
{
    /// <summary>Sheet 2's left margin. Work outwards from the face and down from cut-off in paper mm.</summary>
    internal sealed class ZoneChains
    {
        private const double Height = RebarXSheet2.TextMm, Pitch = 1.45 * Height;
        private readonly double _face, _ratio, _down;
        private readonly bool _compact;
        internal bool FullFigures;
        internal List<string> Omitted;
        private readonly Func<string, double> _width;

        internal ZoneChains(PileTypeSchedule type, double ratio, double down, double toe, double reach)
        {
            _ratio = ratio;
            _down = down;
            _face = type.Row.Diameter / 2 / ratio;
            var font = SheetFont.Read(out _);
            var measure = font == null ? null : SheetFont.Width(font);
            _width = s => measure == null ? Width(s) : measure(s) * Height / Label.CapHeightPerEm;
            // Three columns of chains, 10.3 mm apart, or 8.5 where the box has no room for that.
            _compact = _face + WideMm > reach / ratio;
        }

        private const double WideMm = 34.9, CompactMm = 31.2;

        /// <summary>How far left of the axis the chains reach, mm of paper. The levels stand on the cap and right of the pile (#3126).</summary>
        internal double LeftMm => _face + (_compact ? CompactMm : WideMm);

        private Point2 P(double x, double at) => new Point2(-(_face + x) * _ratio / 1000, -at * _down / 1000);

        /// <summary>From a level's text to the far edge of its mark, mm of paper: 1.8 to the mark's point and half the mark.</summary>
        internal const double MarkMm = 1.8 + 1.1;

        internal static Polyline Mark(EntityRef pile, double x, double y, double across, double up)
            => new Polyline(pile, new[] { new Point2(x, y), new Point2(x - 1.1 * across, y + 2 * up),
                                         new Point2(x + 1.1 * across, y + 2 * up) }, true, Leader);

        /// <summary>From the middle of a section mark's letter to a zone's line or the end of a chain's words, mm of paper.</summary>
        internal const double LetterMm = 3;

        private const double RunGap = 2.5;

        // Short zones share a column. Work in paper mm, positive down.
        // Try both directions and two runs spreading out from the middle.
        // A NaN marks a blocked slot. A run keeps the option with the most labels.
        internal IEnumerable<(int Start, double[][] Options)> Runs(PileZoneRow[] rows, double foot, double soffit)
        {
            double spacing = FullFigures ? Pitch : 3.2;
            double rise = LevelRise;
            double Mid(int i) => (rows[i].From / _down + Math.Min(foot, rows[i].To / _down)) / 2;
            for (int first = 0; first < rows.Length;)
            {
                int start = first++;
                while (first < rows.Length && Mid(first) - Mid(first - 1) < spacing) first++;
                int count = first - start;
                if (count == 1) continue;
                double top = start == 0 ? -1 : Mid(start - 1) + spacing;
                double end = first == rows.Length ? foot : Mid(first) - spacing;
                double[] Try(int split, bool centred = false)
                {
                    var places = Enumerable.Repeat(double.NaN, count).ToArray();
                    void Fill(int i, int step, double bound)
                    {
                        for (; i >= 0 && i < count; i += step)
                        {
                            int index = start + i;
                            double mid = Mid(index);
                            double at = step < 0 ? Math.Min(mid, bound) : Math.Max(mid, bound);
                            if (centred && at != mid) continue;
                            // DimensionLayout ends a descending leader above the halo.
                            // Leave a visible segment between the line and that edge.
                            // A short final shift can keep the leader's start in its interval.
                            bool inZone = i == count - 1 && at <= rows[index].To / _down - 0.1;
                            if (at > mid && !inZone) at = Math.Max(at, mid + rise + Label.HaloDip * 25.4 / 96 + 1.5);
                            // Where the diagonal enters the column of capitals. Beyond
                            // this point it must not run through the neighbouring word.
                            double half = _width(Length(rows[index].To - rows[index].From)) / 2;
                            double fraction = RunGap / (RunGap + half);
                            if (at < mid)
                                at = Math.Min(at, mid + (bound + spacing - rise - mid) / fraction);
                            if (at > mid && !inZone)
                                at = Math.Max(at, mid + (bound - spacing - mid) / fraction);
                            if (at < top || at > end || at > soffit - 1 && at - rise < soffit + 1) continue;
                            places[i] = at;
                            bound = at + step * spacing;
                        }
                    }
                    Fill(split - 1, -1, end);
                    double last = places.Where(p => !double.IsNaN(p)).DefaultIfEmpty(double.NegativeInfinity).Max();
                    Fill(split, 1, last + spacing);
                    return places;
                }
                yield return (start, new[] { Try(0, centred: true), Try(0), Try(count), Try(count / 2) });
            }
        }

        private double LevelRise => (FullFigures ? Height : RebarXSheet2.UnderDimensionMm) * (1 + Label.DescentPerEm / Label.CapHeightPerEm);

        // The letters are the section marks', mm down the pile. The words of the column beside them keep clear of them.
        internal void Draw(EntityRef pile, PileTypeSchedule type, List<Primitive> notes, IReadOnlyList<double> letters)
        {
            void Line(double start, double end, double at) =>
                notes.Add(new Polyline(pile, new[] { P(start, at), P(end, at) }, false, Leader));
            var ends = new Dictionary<double, double>();
            var ink = new List<(double Near, double Top, double Bottom)>();
            var figures = new List<(double Top, double Bottom, bool Level)>();
            double cage = type.Row.CageLength;
            double foot = (cage + Math.Max(PileBottom.Depth(type, cage / _down), PileBottom.SteelBelowCage(type))) / _down;
            const double beside = 11.8;     // the column next to the section marks' letters
            double x = beside;
            double soffitAt = type.Cap != null ? type.Cap.Embedment / _down : double.NegativeInfinity;
            double levelRise = LevelRise;
            void Chain<T>(IEnumerable<T> zones, string kind, Func<T, string> bar) where T : PileZoneRow
            {
                var current = new List<(double Top, double Bottom, bool Level)>();
                double lastLevel = double.NegativeInfinity, upright = double.NegativeInfinity;   // the feet of the last level words and the last upright ones
                var rows = zones.ToArray();
                double spacing = FullFigures ? Pitch : 3.2;
                bool crowded = Omitted != null && rows.Length * spacing > foot;
                // Reserve a pitch per remaining figure from the toe upwards.
                // The ordinary forward pass only moves when its run would spill.
                var limits = new double[rows.Length];
                double limit = foot;
                for (int i = rows.Length - 1; i >= 0; i--)
                {
                    if (limit > soffitAt - 1 && limit - levelRise < soffitAt + 1) limit = soffitAt - 1;
                    limits[i] = limit;
                    limit -= spacing;
                }
                var runs = new double?[rows.Length];
                if (Omitted != null)
                    foreach (var run in Runs(rows, foot, soffitAt))
                    {
                        var best = run.Options.OrderBy(a => a.Count(double.IsNaN)).First();
                        for (int i = 0; i < best.Length; i++) runs[run.Start + i] = best[i];
                    }
                var descending = new List<Dimension>();
                for (int index = 0; index < rows.Length; index++)
                {
                    T zone = rows[index];
                    double latest = Omitted == null || crowded ? double.PositiveInfinity : limits[index];
                    double from = zone.From / _down, to = Math.Min(foot, zone.To / _down);
                    if (from >= to) continue;
                    double mid = (from + to) / 2;
                    ends[from] = ends[to] = x;
                    string figure = Length(zone.To - zone.From), steel = bar(zone);
                    // Whether words this half long stand 1 mm in from the zone's ends and 1 mm clear of the cap's soffit, over it or under it.
                    const double gap = 1 - 1e-9;
                    bool Free(double y, double halfLong) => y - halfLong >= from + gap && y + halfLong <= to - gap &&
                        (y + halfLong <= soffitAt - gap || y - halfLong >= soffitAt + gap);
                    // Those on the figures' side of the line stand under the last level figure too.
                    double next = latest + spacing;
                    if (Omitted != null && index + 1 < rows.Length)
                    {
                        var following = rows[index + 1];
                        if ((following.To - following.From) / _down < _width(Length(following.To - following.From)) + 2)
                        {
                            int j = index + 1;
                            while (j < runs.Length && runs[j].HasValue && double.IsNaN(runs[j].Value)) j++;
                            if (j < runs.Length) next = runs[j] ?? (rows[j].From + rows[j].To) / (2 * _down);
                        }
                    }
                    bool Fits(string s) => (index == rows.Length - 1 || mid + _width(s) / 2 + 1 + levelRise <= next) &&
                        Free(mid, _width(s) / 2) && mid - _width(s) / 2 >= lastLevel + gap;
                    // The steel and its length in one line (#2520), centred.
                    string joined = new[] { kind + " " + steel, steel }.Select(s => s + " \u00B7 " + figure)
                        .FirstOrDefault(Fits);
                    if (joined != null)
                    {
                        double half = _width(joined) / 2;
                        bool inside = type.ZoneLengths == ZoneLengths.InTheLine;
                        notes.Add(new Dimension(pile, P(x, from), P(x, to), 0, joined, Height, SizeUnit.Paper, null, PileRoles.Annotation,
                            halo: false, lineBreak: inside ? 2 * half + 2 : 0));
                        ink.Add((inside ? x - Height * (Label.AscentPerEm + Label.DescentPerEm) / Label.CapHeightPerEm / 2 : x, mid - half, mid + half));
                        current.Add((mid - half, mid + half, false));
                        upright = mid + half;
                        continue;
                    }
                    double wide = _width(figure);
                    bool level = !Fits(figure);
                    // Consecutive short zones can put the centres less than one capital apart.
                    double size = level && !FullFigures ? RebarXSheet2.UnderDimensionMm : Height;
                    // A short run has already reserved its positions and leader clearances.
                    if (level)
                    {
                        double at = Math.Max(Math.Max(mid, lastLevel + spacing), upright + 1 + levelRise);
                        // Under the soffit's line where it would cross the figure.
                        if (at > soffitAt - 1 && at - levelRise < soffitAt + 1) at = soffitAt + 1 + levelRise;
                        at = runs[index] ?? Math.Min(at, latest);
                        if (Omitted != null && (at > foot || double.IsNaN(at)))
                        {
                            notes.Add(new Polyline(pile, new[] { P(x, from), P(x, to) }, false, Leader));
                            string table = zone is SpiralZoneRow ? PileTables.Spiral : zone is RingZoneRow ? PileTables.Rings : PileTables.Longitudinal;
                            var marks = type.Zones.FirstOrDefault(z => z.Table == table && z.Row == zone.Row)?.Marks
                                ?? type.Lines.SelectMany(l => l.Bars).Where(b => b.From < zone.To && b.To > zone.From)
                                    .Select(b => b.Mark).Distinct().ToArray();
                            Omitted.Add(kind + " " + Length(zone.From) + "-" + Length(zone.To) + " mm (" + figure + " mm)"
                                + " (" + BarLabels.Numbers(marks) + ")");
                            continue;
                        }
                        lastLevel = at;
                    }
                    Point2? text = null;
                    if (level)
                    {
                        double left = x + (runs[index].HasValue ? RunGap : crowded || Math.Abs(lastLevel - mid) > 1e-8 ? 1.6 : 1) + wide * size / Height / 2;
                        // Use the dimension's exact model midpoint. Rounding the two
                        // ends independently can otherwise suppress a level leader.
                        text = lastLevel == mid
                            ? new Point2(P(left, mid).X, (P(x, from).Y + P(x, to).Y) / 2)
                            : P(left, lastLevel);
                    }
                    double shift = level && runs[index].HasValue && lastLevel > mid && lastLevel <= to - 0.1
                        ? (lastLevel - mid + 0.01) * _down / 1000 : 0;
                    var dimension = new Dimension(pile, P(x, from), P(x, to), 0, figure, size, SizeUnit.Paper, text, PileRoles.Annotation, textShift: shift);
                    if (level && lastLevel > mid + spacing) descending.Add(dimension);
                    else notes.Add(dimension);
                    ink.Add(level ? (x, lastLevel - levelRise, lastLevel) : (x, mid - wide / 2, mid + wide / 2));

                    current.Add((ink.Last().Top, ink.Last().Bottom, level));
                    if (!level) upright = mid + wide / 2;
                    foreach (string words in new[] { kind + " " + steel, steel })
                    {
                        const double note = RebarXSheet2.UnderDimensionMm;
                        double half = _width(words) * note / Height / 2;
                        if (2 * half > to - from - 2) continue;
                        var marks = x == beside ? letters.Select(l => l / _down).ToArray() : Array.Empty<double>();
                        double clear = half + LetterMm;
                        var own = new[] { mid, soffitAt + 1 + half, soffitAt - 1 - half }
                            .Concat(marks.SelectMany(l => new[] { l - clear, l + clear }).OrderBy(y => Math.Abs(y - mid)))
                            .Where(y => marks.All(l => Math.Abs(y - l) >= clear - 1e-9)).ToArray();
                        var places = own.Concat(figures.Select(b => b.Top - 1 - half).OrderByDescending(y => y).Where(y => y < mid))
                            .Concat(figures.Select(b => b.Bottom + 1 + half).OrderBy(y => y).Where(y => y > mid))
                            .Where(y => marks.All(l => Math.Abs(y - l) >= clear - 1e-9));
                        double? at = places.Where(y => Free(y, half) &&
                            figures.All(b => y + half <= b.Top - gap || y - half >= b.Bottom + gap)).Select(y => (double?)y).FirstOrDefault();
                        // With the wider spacing the two columns of ink are already apart.
                        // Keep the whole description if it cannot move (a 4 m zone in case 16).
                        if (!at.HasValue && !_compact) at = own.Where(y => Free(y, half) && figures.All(b => !b.Level ||
                            y + half <= b.Top - gap || y - half >= b.Bottom + gap)).Select(y => (double?)y).FirstOrDefault();
                        if (!at.HasValue) continue;
                        notes.Add(new Label(pile, P(x - 2.6, at.Value), words, note, SizeUnit.Paper, LabelAlignment.Centre,
                            Math.PI / 2, PileRoles.Annotation));
                        ink.Add((x - 2.6 - note * (Label.AscentPerEm + Label.DescentPerEm) / Label.CapHeightPerEm / 2, at.Value - half, at.Value + half));
                        break;
                    }
                }
                // Paint leaders that run down the column before the figures above them.
                for (int i = descending.Count - 1; i >= 0; i--) notes.Add(descending[i]);
                if (current.Count == 0) return;
                figures = current;
                x += FullFigures && current.Any(f => f.Level) ? 15 : _compact ? 8.5 : 10.3;
            }

            string Bar(PileZoneRow z) => BarLabels.Bar(z.Bar, type.ShapeReference);
            Chain(PileScenes.SpiralZones(type).Where(z => !PileSections.Empty(type, PileTables.Spiral, z)),
                "SPIRAL", z => Bar(z) + " @" + Length(PileSections.SpiralBars(type, z).First().Bar.B.Value));
            Chain(PileScenes.LongitudinalZones(type), "LONGITUDINAL", z => z.BarsPerBundle > 1
                ? BarLabels.Zone(z, type.ShapeReference) : Length(z.Count) + " " + Bar(z));
            Chain(PileScenes.RingZones(type).Where(z => !PileSections.Empty(type, PileTables.Rings, z)),
                "RING", z => Bar(z) + " @" + DetailParts.RingZone(type, z).First);
            foreach (var end in ends)
            {
                double stop = end.Value - 1.5;
                foreach (var b in ink)
                    if (end.Key >= b.Top - 0.2 && end.Key <= b.Bottom + 0.2) stop = Math.Min(stop, b.Near - 1);
                if (stop > 1.5) Line(1.5, stop, end.Key);
            }
        }
    }
}
