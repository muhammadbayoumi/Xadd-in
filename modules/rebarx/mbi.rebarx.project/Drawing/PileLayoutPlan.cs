using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;
using mbi.rebarx.core;

namespace mbi.rebarx.ui.drawing
{
    /// <summary>North-up geometry in site metres, with annotation clearances measured on paper.</summary>
    internal static class PileLayoutPlan
    {
        private static readonly StrokeStyle Outline = new StrokeStyle(SheetRoles.TableBorder, LineKind.Solid, 0.5, SizeUnit.Paper);
        private static readonly StrokeStyle Thin = new StrokeStyle(SheetRoles.TableRule, LineKind.Solid, 0.25, SizeUnit.Paper);

        private static Polyline Line(Point2 a, Point2 b) => new Polyline(default, new[] { a, b }, false, Thin);

        // Paper-sized cells bound neighbour checks without changing the input order of labels.
        private sealed class Occupied
        {
            private readonly Dictionary<(int, int), List<Bounds>> cells = new Dictionary<(int, int), List<Bounds>>();
            private readonly double size;
            internal Occupied(double size) => this.size = size;
            private int Cell(double value) => (int)Math.Floor(value / size);

            internal bool Hits(Bounds box) => Visit(box, false);
            internal void Add(Bounds box) => Visit(box, true);

            private bool Visit(Bounds box, bool insert)
            {
                int right = Cell(box.MaxX), top = Cell(box.MaxY);
                for (int x = Cell(box.MinX); x <= right; x++)
                for (int y = Cell(box.MinY); y <= top; y++)
                {
                    var key = (x, y);
                    if (!cells.TryGetValue(key, out var list))
                    {
                        if (!insert) continue;
                        cells.Add(key, list = new List<Bounds>());
                    }
                    if (insert) list.Add(box);
                    else foreach (var item in list) if (item.Intersects(box)) return true;
                }
                return false;
            }
        }

        internal const int Patterns = 6;

        internal static void Circle(List<Primitive> parts, EntityRef entity, Point2 at, double radius, int pattern)
        {
            parts.Add(new Arc(entity, at, radius, 0, 2 * Math.PI, Outline));
            if (pattern == 0) return;
            if (pattern >= 4)
            {
                // A solid semicircle or a central disc, also in the paper key.
                double span = pattern == 4 ? Math.PI : 2 * Math.PI;
                double fill = pattern == 4 ? radius : radius * 0.55;
                var points = Enumerable.Range(0, 32).Select(i => span * i / (pattern == 4 ? 31 : 32))
                    .Select(a => new Point2(at.X + fill * Math.Cos(a), at.Y + fill * Math.Sin(a))).ToArray();
                parts.Add(new Polygon(entity, points, Array.Empty<IReadOnlyList<Point2>>(), SheetRoles.Text, null));
                return;
            }
            if (pattern == 3)
            {
                double offset = radius / Math.Sqrt(2);
                foreach (int slope in new[] { -1, 1 })
                    parts.Add(Line(new Point2(at.X - offset, at.Y - slope * offset), new Point2(at.X + offset, at.Y + slope * offset)));
                return;
            }
            double sign = pattern == 1 ? 1 : -1;
            for (int i = -1; i <= 1; i++)
            {
                double offset = radius * i / 3, span = Math.Sqrt(radius * radius / 2 - offset * offset);
                parts.Add(Line(new Point2(at.X + offset - span, at.Y - sign * (offset + span)),
                    new Point2(at.X + offset + span, at.Y - sign * (offset - span))));
            }
        }

        internal static Viewport Draw(List<(PileRow Row, EntityRef Entity)> piles, List<Point2> places, Point2 origin,
            Func<string, double?> diameter, Func<string, int> pattern, int types, Func<string, double> width,
            Bounds room, string version, bool spacing, double cap, Func<double, Bounds> useSpare, out List<PileRow> hidden)
        {
            var radii = piles.Select(p => (diameter(p.Row.Type) ?? 0) / 2000).ToArray();
            double r = radii.Max();
            var bounds = Bounds.Of(places);
            // Extend the same 1, 2, 5 series for a distant outlier beyond the ordinary key plan scales.
            double Ratio(double margins)
            {
                double decade = 1;
                int? scale;
                while (!(scale = KeyPlanScale.Largest((bounds.Width + 2 * r) * 1000 / decade,
                    (bounds.Height + 2 * r) * 1000 / decade, room.Width - 84, room.Height - margins)).HasValue)
                    decade *= 10;
                return scale.Value * decade;
            }
            string Distance(double metres) => (metres * 1000).ToString("0.###", CultureInfo.InvariantCulture);
            // Dimension only a straight outside row spanning the site. Projecting a turned group would
            // invent spacings between piles which are not neighbours in that row.
            double[] Chain(bool east, double scale)
            {
                if (!spacing) return Array.Empty<double>();
                var stations = places.Where(p => east ? p.Y == bounds.MaxY : p.X == bounds.MaxX)
                    .Select(p => east ? p.X : p.Y).Distinct().OrderBy(x => x).ToArray();
                if (stations.Length < 3 || places.Select(p => east ? p.X : p.Y).Except(stations).Any())
                    return Array.Empty<double>();
                for (int i = 1; i < stations.Length; i++)
                {
                    double gap = stations[i] - stations[i - 1];
                    if (gap * 1000 / scale < width(Distance(gap)) + 3) return Array.Empty<double>();
                }
                return stations;
            }
            // The extra chain needs space above the piles only. Leave 28 mm below and 38 mm above.
            double ratio = Ratio(58);
            var horizontal = Chain(true, ratio);
            if (horizontal.Length > 0)
            {
                double chained = Ratio(66);
                horizontal = Chain(true, chained);
                if (horizontal.Length > 0) ratio = chained;
            }
            hidden = new List<PileRow>();
            if (ratio > Scene.MostSize) return null;
            double mm = ratio / 1000.0;
            double needed = (bounds.Height + 2 * r) / mm + (horizontal.Length > 0 ? 66 : 58);
            room = useSpare(room.Height - needed);
            var focus = new Point2(bounds.Centre.X, bounds.Centre.Y + (horizontal.Length > 0 ? 5 * mm : 0));
            var transform = PaperTransform.AtRatio(room, ratio, 1, focus);
            var parts = new List<Primitive>();
            var leaders = new List<Primitive>();
            var taken = new Occupied(10 * mm);
            var visible = transform.VisibleWorld(0);
            var dimensions = new List<Primitive>();
            Axis(true);
            Axis(false);
            // Identical footprints occupy the same paper cells, even on a greatly enlarged detail.
            // Keep each entity for CAD, but index its footprint just once.
            var footprints = new HashSet<(double, double, double)>();
            for (int i = 0; i < places.Count; i++)
            {
                double radius = radii[i];
                if (radius > 0) Circle(parts, piles[i].Entity, places[i], radius,
                    radius < 2 * mm ? 0 : pattern(piles[i].Row.Type) % Patterns);
                double arm = radius + 1.2 * mm;
                var centre = places[i];
                parts.Add(Line(new Point2(centre.X - arm, centre.Y), new Point2(centre.X + arm, centre.Y)));
                parts.Add(Line(new Point2(centre.X, centre.Y - arm), new Point2(centre.X, centre.Y + arm)));
                if (footprints.Add((centre.X, centre.Y, radius)))
                    taken.Add(Bounds.Of(centre).Inflate(arm + 0.5 * mm, arm + 0.5 * mm));
            }

            for (int i = 0; i < places.Count; i++)
            {
                string name = piles[i].Row.Mark;
                if (string.IsNullOrWhiteSpace(name)) continue;
                string type = PileMarks.Normalize(piles[i].Row.Type);
                int index = pattern(type);
                if (types > 1 && type.Length > 0 && (radii[i] < 2 * mm || index >= Patterns || index + Patterns < types))
                    name += " (" + type + ")";
                var p = places[i];
                double factor = cap / RebarXSheet2.TextMm;
                double half = (width(name) * factor / 2 + 0.7) * mm, h = 3.25 * factor * mm;
                bool named = false;
                var directions = radii[i] < 8 * mm
                    ? new[] { (0, 1), (0, -1), (1, 0), (-1, 0) }
                    : new[] { (1, 0), (0, 1), (-1, 0), (0, -1) };
                foreach (var direction in directions)
                {
                    var at = new Point2(p.X + direction.Item1 * (radii[i] + half + 3 * mm),
                        p.Y + direction.Item2 * (radii[i] + h + 3 * mm));
                    var box = Bounds.Of(at).Inflate(half, h);
                    if (!visible.Contains(box) || taken.Hits(box)) continue;
                    if (direction != directions[0])
                    {
                        Point2 Along(double gap) => new Point2(p.X + direction.Item1 * (radii[i] + gap * mm),
                            p.Y + direction.Item2 * (radii[i] + gap * mm));
                        var leader = Line(Along(1.8), Along(2.45));
                        if (!visible.Contains(leader.Bounds) || taken.Hits(leader.Bounds)) continue;
                        taken.Add(leader.Bounds);
                        leaders.Add(leader);
                    }
                    named = true;
                    taken.Add(box);
                    parts.Add(new Label(piles[i].Entity, at, name, cap, SizeUnit.Paper,
                        LabelAlignment.Centre, 0, SheetRoles.Text));
                    break;
                }
                if (!named) hidden.Add(piles[i].Row);
            }

            // Coordinate ticks below and left, overall centre distances above and right.
            void Axis(bool east)
            {
                double length = east ? bounds.Width : bounds.Height;
                double other = east ? bounds.Height : bounds.Width;
                double zero = east ? origin.X : origin.Y;
                Point2 At(double along, double across) => east ? new Point2(along, across) : new Point2(across, along);
                void Segment(double x, double y, double end, double top)
                {
                    var line = Line(At(x, y), At(end, top));
                    dimensions.Add(line);
                    taken.Add(line.Bounds.Inflate(0.35 * mm, 0.35 * mm));
                }
                void Figure(double x, double y, string value)
                {
                    var anchor = At(x, y);
                    dimensions.Add(new Label(default, anchor, value, RebarXSheet2.TextMm, SizeUnit.Paper,
                        LabelAlignment.Centre, east ? 0 : Math.PI / 2, SheetRoles.Text));
                    double half = (width(value) / 2 + 0.7) * mm, h = 3.25 * mm;
                    taken.Add(Bounds.Of(anchor).Inflate(east ? half : h, east ? h : half));
                }
                double edge = -r - 16 * mm;
                foreach (double x in Ticks(zero, length, mm))
                {
                    Segment(x, edge, x, edge + 4 * mm);
                    Figure(x, edge - 5 * mm, (east ? "E " : "N ") + (zero + x).ToString("0", CultureInfo.InvariantCulture).Replace('-', '\u2212'));
                }
                if (length == 0) return;
                double dim = other + r + (east ? 17 : 28) * mm;
                var stations = east ? horizontal : Chain(false, ratio);
                if (stations.Length > 0)
                {
                    Segment(0, dim, length, dim);
                    for (int i = 0; i < stations.Length; i++)
                    {
                        double x = stations[i];
                        Segment(x, other + r + (east ? 10 : 19) * mm, x, dim + 2 * mm);
                        Segment(x - 1.5 * mm, dim - 1.5 * mm, x + 1.5 * mm, dim + 1.5 * mm);
                        if (i == 0) continue;
                        double previous = stations[i - 1];
                        Figure((previous + x) / 2, dim + (east ? 5 : -5) * mm,
                            Distance(x - previous));
                    }
                    dim += 11 * mm;
                }
                Segment(0, dim, length, dim);
                foreach (double x in new[] { 0.0, length })
                {
                    Segment(x, stations.Length > 0 ? dim - 9 * mm : other + r + (east ? 10 : 19) * mm, x, dim + 2 * mm);
                    Segment(x - 1.5 * mm, dim - 1.5 * mm, x + 1.5 * mm, dim + 1.5 * mm);
                }
                double span = width(Distance(length)) + 3;
                double position = length < span * mm ? -(span / 2 + 2) * mm : length / 2;
                Figure(position, dim + (east ? 5 : -5) * mm, Distance(length));
            }
            parts.AddRange(dimensions);
            var crosses = new List<Primitive>();
            bool clear = true;
            foreach (double x in Ticks(origin.X, bounds.Width, mm))
            foreach (double y in Ticks(origin.Y, bounds.Height, mm))
            {
                double arm = 1.6 * mm;
                var box = Bounds.Of(new Point2(x, y)).Inflate(arm, arm);
                if (taken.Hits(box)) clear = false;
                crosses.Add(Line(new Point2(x - arm, y), new Point2(x + arm, y)));
                crosses.Add(Line(new Point2(x, y - arm), new Point2(x, y + arm)));
            }
            if (clear) parts.AddRange(crosses);
            var layers = new List<Layer> { new Layer("layout.piles", SheetRoles.Text, parts, 0) };
            if (leaders.Count > 0) layers.Add(new Layer("layout.leaders", SheetRoles.Text, leaders, 0));
            return new Viewport(PileLayout.PlanId, new Scene(origin, layers, 1, version), transform);
        }

        private static IEnumerable<double> Ticks(double start, double span, double mm)
        {
            double decade = 1;
            while (KeyPlanScale.Series.Last() * decade < 55 * mm) decade *= 10;
            double step = KeyPlanScale.Series.First(n => n * decade >= 55 * mm) * decade;
            for (double tick = Math.Ceiling(start / step) * step; tick <= start + span; tick += step)
                yield return tick - start;
        }
    }
}
