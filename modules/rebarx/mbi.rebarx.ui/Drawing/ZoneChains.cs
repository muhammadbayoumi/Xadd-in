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
            void Level(string name, double at) => _levels.Add((name, ElevationScene.Level(type, at), at / down));
            if (type.Cap != null) Level("CAP TOP", type.Cap.Embedment - type.Cap.Thickness);
            Level("CUT-OFF", 0);
            double cage = type.Row.CageLength;
            if (PileBottom.Broken(type) || type.Toe == null) Level("CAGE BOTTOM", cage);
            if (type.Toe != null)
            {
                double high = type.Toe.Most, low = type.Toe.Least;
                if (!type.CutOff.HasValue && type.BelowCage != null)
                {
                    high = (cage + type.BelowCage.Least) / 1000;
                    low = (cage + type.BelowCage.Most) / 1000;
                }
                _levels.Add(("TOE", ElevationScene.ThreeDecimals(high), toe / down));
                if (high != low) _levels.Add(("TO", ElevationScene.ThreeDecimals(low), toe / down));
            }
            // The cap's break line, its zigzag included, stands past the texts, which are written on the cap.
            _past = type.Cap == null ? 0 : ElevationScene.ZigzagMm(type, ratio);
            // Leave the same end allowance as the other sheet words, even when the font is unavailable.
            double full = _levels.Max(l => Math.Max(Width(l.Name + " " + l.Value), _width(l.Name + " " + l.Value)));
            _compact = _face + 34.9 + 1.8 + full + PileBottom.CapitalsMm + 2 * _past > reach / ratio;
            _mark = _compact ? 31.2 : 34.9;
            _room = reach / ratio - _face - _mark - 1.8 - (type.Cap == null ? 0 : PileBottom.CapitalsMm + 2 * _past);
        }

        internal double LeftMm => _face + _mark + 1.8 + Rows().Max(r => r.Lines.Max(l => Math.Min(_room, _width(l)))) + PileBottom.CapitalsMm + 2 * _past;

        private IEnumerable<(double Depth, string[] Lines)> Rows()
        {
            foreach (var group in _levels.GroupBy(l => l.Depth))
            {
                var level = group.First();
                yield return (group.Key, _compact && group.Count() == 1 ? new[] { level.Name, level.Value }
                    : group.Select(l => l.Name + " " + l.Value).ToArray());
            }
        }

        private Point2 P(double x, double at) => new Point2(-(_face + x) * _ratio / 1000, -at * _down / 1000);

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
                Line(_mark - 1.5, right + Math.Min(_room, row.Lines.Max(_width)), row.Depth);
                Point2 point = P(_mark, row.Depth);
                notes.Add(Mark(pile, point.X, point.Y, _ratio / 1000, _down / 1000));
                for (int i = 0; i < row.Lines.Length; i++)
                {
                    double at = row.Depth + (below ? -0.7 + i * Pitch : -(row.Lines.Length - 1 - i) * Pitch);
                    // On the widest shafts even CAGE BOTTOM alone can exceed the remaining paper.
                    double size = Height * Math.Min(1, _room / _width(row.Lines[i]));
                    notes.Add(new Label(pile, P(right, at), row.Lines[i], size, SizeUnit.Paper,
                        below ? LabelAlignment.TopRight : LabelAlignment.BottomRight, 0, PileRoles.Annotation));
                }
                previous = row.Depth;
            }

            var ends = new Dictionary<double, double>();
            var ink = new List<(double Near, double Top, double Bottom)>();
            var figures = new List<(double Top, double Bottom)>();
            double x = 11.8;
            void Chain<T>(IEnumerable<T> zones, string kind, Func<T, string> bar) where T : PileZoneRow
            {
                var current = new List<(double Top, double Bottom)>();
                double lastLevel = double.NegativeInfinity;
                foreach (T zone in zones)
                {
                    double from = zone.From / _down, to = zone.To / _down, mid = (from + to) / 2;
                    ends[from] = ends[to] = x;
                    string figure = Length(zone.To - zone.From);
                    double wide = _width(figure);
                    bool level = wide > to - from - 2;
                    // Consecutive short zones can put the centres less than one capital apart.
                    double size = level ? Math.Min(Height, (mid - lastLevel) / 1.2) : Height;
                    Point2? text = level ? P(x + 1 + wide * size / Height / 2, mid) : (Point2?)null;
                    if (level) lastLevel = mid;
                    notes.Add(new Dimension(pile, P(x, from), P(x, to), 0, figure, size, SizeUnit.Paper, text, PileRoles.Annotation));
                    ink.Add(level ? (x, mid - Pitch, mid) : (x, mid - wide / 2, mid + wide / 2));

                    current.Add((ink.Last().Top, ink.Last().Bottom));
                    string steel = bar(zone);
                    foreach (string words in new[] { kind + " " + steel, steel })
                    {
                        double half = _width(words) / 2;
                        if (2 * half > to - from - 2) continue;
                        var places = new[] { mid }.Concat(figures.Select(b => b.Top - 1 - half).OrderByDescending(y => y).Where(y => y < mid))
                            .Concat(figures.Select(b => b.Bottom + 1 + half).OrderBy(y => y).Where(y => y > mid));
                        const double gap = 1 - 1e-9;
                        double? at = places.Where(y => y - half >= from + gap && y + half <= to - gap &&
                            figures.All(b => y + half <= b.Top - gap || y - half >= b.Bottom + gap)).Select(y => (double?)y).FirstOrDefault();
                        // With the wider spacing the two columns of ink are already apart.
                        // Keep the whole description if it cannot move (a 4 m zone in case 16).
                        if (!at.HasValue && !_compact) at = mid;
                        if (!at.HasValue) continue;
                        notes.Add(new Label(pile, P(x - 2.6, at.Value), words, Height, SizeUnit.Paper, LabelAlignment.Centre,
                            Math.PI / 2, PileRoles.Annotation));
                        ink.Add((x - 4.5, at.Value - half, at.Value + half));
                        break;
                    }
                }
                if (current.Count == 0) return;
                figures = current;
                x += _compact ? 8.5 : 10.3;
            }

            string Bar(PileZoneRow z) => BarLabels.Bar(z.Bar, type.ShapeReference);
            Chain(PileScenes.SpiralZones(type).Where(z => !PileSections.Empty(type, PileTables.Spiral, z)),
                "SPIRAL", z => Bar(z) + " @" + Length(z.Pitch));
            Chain(PileScenes.LongitudinalZones(type), "LONGITUDINAL", z => z.BarsPerBundle > 1
                ? BarLabels.Zone(z, type.ShapeReference) : Length(z.Count) + " " + Bar(z));
            Chain(PileScenes.RingZones(type).Where(z => !PileSections.Empty(type, PileTables.Rings, z)),
                "RING", z => Bar(z) + " @" + Length(z.Spacing));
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
