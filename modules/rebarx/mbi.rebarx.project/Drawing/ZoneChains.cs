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
        private readonly List<(string Name, string Value, double Depth)> _levels = new List<(string, string, double)>();
        private readonly double _face, _ratio, _down, _mark, _room, _past;
        private readonly bool _compact;
        private readonly Func<string, double> _width;

        internal ZoneChains(PileTypeSchedule type, double ratio, double down, double toe, double reach)
        {
            _ratio = ratio;
            _down = down;
            _face = type.Row.Diameter / 2 / ratio;
            var font = SheetFont.Read(out _);
            var measure = font == null ? null : SheetFont.Width(font);
            _width = s => measure == null ? Width(s) : measure(s) * Height / Label.CapHeightPerEm;
            void Level(string name, double at)
            {
                string[] lines = ElevationScene.LevelLines(type, at);
                _levels.Add((name, lines[0], at / down));
                // The second line, "TO −2.000" or "ABOVE CUT-OFF", as its first word and the rest.
                if (lines.Length > 1) _levels.Add((lines[1].Split(' ')[0], lines[1].Substring(lines[1].IndexOf(' ') + 1), at / down));
            }
            if (type.Cap != null) Level("CAP TOP", type.Cap.Embedment - type.Cap.Thickness);
            Level("CUT-OFF", 0);
            double cage = type.Row.CageLength;
            bool above = type.Toe != null && type.CutOff.HasValue && type.Toe.Least > type.CutOff.Value - cage / 1000 + 1e-9;
            if (PileBottom.Broken(type) || type.Toe == null || above) Level("CAGE BOTTOM", cage);
            if (type.Toe != null && !above)
            {
                var (high, low) = ElevationScene.ToeLevels(type).Value;
                _levels.Add(("TOE", high, toe / down));
                if (high != low) _levels.Add(("TO", low, toe / down));
            }
            // The cap's break line, its zigzag included, stands past the texts, which are written on the cap.
            _past = type.Cap == null ? 0 : ElevationScene.ZigzagMm(type, ratio);
            // Leave the same end allowance as the other sheet words, even when the font is unavailable.
            double full = _levels.Max(l => Math.Max(Width(l.Name + " " + l.Value), _width(l.Name + " " + l.Value)));
            _compact = _face + 34.9 + 1.8 + full + PileBottom.CapitalsMm + _past > reach / ratio;
            _mark = _compact ? 31.2 : 34.9;
            _room = reach / ratio - _face - _mark - 1.8 - (type.Cap == null ? 0 : PileBottom.CapitalsMm + _past);
        }

        internal double LeftMm(bool planning) => _face + _mark + 1.8 + Rows(planning).Max(r => r.Lines.Max(_width)) + PileBottom.CapitalsMm + _past;

        private IEnumerable<(double Depth, string[] Lines)> Rows(bool planning = false)
        {
            foreach (var group in _levels.GroupBy(l => l.Depth))
            {
                var level = group.First();
                if (!planning && _compact && level.Name == "CAGE BOTTOM" && _width(level.Name) > _room)
                {
                    var lines = new List<string> { "CAGE", "BOTTOM", level.Value };
                    // Its second line, "TO −12.000", or "BELOW CUT-OFF" a word to a line (#1739).
                    foreach (var next in group.Skip(1))
                        lines.AddRange(next.Name == "TO" ? new[] { "TO " + next.Value } : new[] { next.Name, next.Value });
                    yield return (group.Key, lines.ToArray());
                }
                else if (_compact && group.Count() > 1 && level.Name != "TOE")
                {
                    var next = group.ElementAt(1);
                    yield return (group.Key, next.Name == "TO" ? new[] { level.Name, level.Value, "TO " + next.Value }
                                                               : new[] { level.Name, level.Value + " " + next.Name, next.Value });
                }
                else yield return (group.Key, _compact && group.Count() == 1 ? new[] { level.Name, level.Value }
                    : group.Select(l => l.Name + " " + l.Value).ToArray());
            }
        }

        private Point2 P(double x, double at) => new Point2(-(_face + x) * _ratio / 1000, -at * _down / 1000);

        /// <summary>From a level's text to the far edge of its mark, mm of paper: 1.8 to the mark's point and half the mark.</summary>
        internal const double MarkMm = 1.8 + 1.1;

        internal static Polyline Mark(EntityRef pile, double x, double y, double across, double up)
            => new Polyline(pile, new[] { new Point2(x, y), new Point2(x - 1.1 * across, y + 2 * up),
                                         new Point2(x + 1.1 * across, y + 2 * up) }, true, Leader);

        internal void Draw(EntityRef pile, PileTypeSchedule type, List<Primitive> notes)
        {
            void Line(double start, double end, double at) =>
                notes.Add(new Polyline(pile, new[] { P(start, at), P(end, at) }, false, Leader));
            double previous = double.NegativeInfinity;
            foreach (var row in Rows())
            {
                double right = _mark + 1.8;
                bool below = row.Depth - previous < row.Lines.Length * Pitch;
                double hang = -0.7;
                if (below && type.Cap != null)
                {
                    double soffit = type.Cap.Embedment / _down - row.Depth;
                    if (soffit >= 0 && soffit < row.Lines.Length * Pitch) hang += soffit;
                }
                Line(_mark - 1.5, right + row.Lines.Max(_width), row.Depth);
                Point2 point = P(_mark, row.Depth);
                notes.Add(Mark(pile, point.X, point.Y, _ratio / 1000, _down / 1000));
                for (int i = 0; i < row.Lines.Length; i++)
                {
                    double at = row.Depth + (below ? hang + i * Pitch : -(row.Lines.Length - 1 - i) * Pitch);
                    notes.Add(new Label(pile, P(right, at), row.Lines[i], Height, SizeUnit.Paper,
                        below ? LabelAlignment.TopRight : LabelAlignment.BottomRight, 0, PileRoles.Annotation));
                }
                previous = row.Depth;
            }

            var ends = new Dictionary<double, double>();
            var ink = new List<(double Near, double Top, double Bottom)>();
            var figures = new List<(double Top, double Bottom, bool Level)>();
            double cage = type.Row.CageLength;
            double foot = (cage + Math.Max(PileBottom.Depth(type, cage / _down), PileBottom.SteelBelowCage(type))) / _down;
            double x = 11.8;
            double soffitAt = type.Cap != null ? type.Cap.Embedment / _down : double.NegativeInfinity;
            const double levelRise = 2.5 * (1 + Label.DescentPerEm / Label.CapHeightPerEm);
            void Chain<T>(IEnumerable<T> zones, string kind, Func<T, string> bar) where T : PileZoneRow
            {
                var current = new List<(double Top, double Bottom, bool Level)>();
                double lastLevel = double.NegativeInfinity, upright = double.NegativeInfinity;   // the feet of the last level words and the last upright ones
                foreach (T zone in zones)
                {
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
                    bool Fits(string s) => Free(mid, _width(s) / 2) && mid - _width(s) / 2 >= lastLevel + gap;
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
                    double size = level ? RebarXSheet2.UnderDimensionMm : Height;
                    if (level)
                    {
                        lastLevel = Math.Max(Math.Max(mid, lastLevel + 3.2), upright + 1 + levelRise);
                        // Under the soffit's line where it would cross the figure.
                        if (lastLevel > soffitAt - 1 && lastLevel - levelRise < soffitAt + 1) lastLevel = soffitAt + 1 + levelRise;
                    }
                    Point2? text = level ? P(x + 1 + wide * size / Height / 2, lastLevel) : (Point2?)null;
                    notes.Add(new Dimension(pile, P(x, from), P(x, to), 0, figure, size, SizeUnit.Paper, text, PileRoles.Annotation));
                    ink.Add(level ? (x, lastLevel - levelRise, lastLevel) : (x, mid - wide / 2, mid + wide / 2));

                    current.Add((ink.Last().Top, ink.Last().Bottom, level));
                    if (!level) upright = mid + wide / 2;
                    foreach (string words in new[] { kind + " " + steel, steel })
                    {
                        const double note = RebarXSheet2.UnderDimensionMm;
                        double half = _width(words) * note / Height / 2;
                        if (2 * half > to - from - 2) continue;
                        var own = new[] { mid, soffitAt + 1 + half, soffitAt - 1 - half };
                        var places = own.Concat(figures.Select(b => b.Top - 1 - half).OrderByDescending(y => y).Where(y => y < mid))
                            .Concat(figures.Select(b => b.Bottom + 1 + half).OrderBy(y => y).Where(y => y > mid));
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
                if (current.Count == 0) return;
                figures = current;
                x += _compact ? 8.5 : 10.3;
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
