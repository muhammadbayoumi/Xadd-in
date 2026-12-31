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

        internal static void Circle(List<Primitive> parts, EntityRef entity, Point2 at, double radius, int pattern)
        {
            parts.Add(new Arc(entity, at, radius, 0, 2 * Math.PI, Outline));
            if (pattern == 0) return;
            double sign = pattern == 1 ? 1 : -1;
            for (int i = -1; i <= 1; i++)
            {
                double offset = radius * i / 3, span = Math.Sqrt(radius * radius / 2 - offset * offset);
                parts.Add(Line(new Point2(at.X + offset - span, at.Y - sign * (offset + span)),
                    new Point2(at.X + offset + span, at.Y - sign * (offset - span))));
            }
        }

        internal static Viewport Draw(List<(PileRow Row, EntityRef Entity)> piles, List<Point2> places, Point2 origin,
            Func<string, double?> diameter, Func<string, int> pattern, Func<string, double> width, Bounds room, string version, bool spacing, out int hidden)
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
            double mm = ratio / 1000.0;
            var focus = new Point2(bounds.Centre.X, bounds.Centre.Y + (horizontal.Length > 0 ? 5 * mm : 0));
            var transform = PaperTransform.AtRatio(room, ratio, 1, focus);
            var parts = new List<Primitive>();
            var leaders = new List<Primitive>();
            var taken = new List<Bounds>();
            hidden = 0;
            for (int i = 0; i < places.Count; i++)
            {
                double radius = radii[i];
                if (radius > 0) Circle(parts, piles[i].Entity, places[i], radius, pattern(piles[i].Row.Type));
                double arm = radius + 1.2 * mm;
                var centre = places[i];
                parts.Add(Line(new Point2(centre.X - arm, centre.Y), new Point2(centre.X + arm, centre.Y)));
                parts.Add(Line(new Point2(centre.X, centre.Y - arm), new Point2(centre.X, centre.Y + arm)));
                taken.Add(Bounds.Of(centre).Inflate(arm + 0.5 * mm, arm + 0.5 * mm));
            }

            for (int i = 0; i < places.Count; i++)
            {
                string name = piles[i].Row.Mark;
                if (string.IsNullOrWhiteSpace(name)) continue;
                var p = places[i];
                double half = (width(name) / 2 + 0.7) * mm, h = 3.25 * mm;
                hidden++;
                var directions = radii[i] < 8 * mm
                    ? new[] { (0, 1), (0, -1), (1, 0), (-1, 0) }
                    : new[] { (1, 0), (0, 1), (-1, 0), (0, -1) };
                foreach (var direction in directions)
                {
                    var at = new Point2(p.X + direction.Item1 * (radii[i] + half + 3 * mm),
                        p.Y + direction.Item2 * (radii[i] + h + 3 * mm));
                    var box = Bounds.Of(at).Inflate(half, h);
                    if (taken.Any(box.Intersects)) continue;
                    if (direction != directions[0])
                    {
                        Point2 Along(double gap) => new Point2(p.X + direction.Item1 * (radii[i] + gap * mm),
                            p.Y + direction.Item2 * (radii[i] + gap * mm));
                        var leader = Line(Along(1.9), Along(3));
                        if (taken.Any(leader.Bounds.Intersects)) continue;
                        taken.Add(leader.Bounds);
                        leaders.Add(leader);
                    }
                    hidden--;
                    taken.Add(box);
                    parts.Add(new Label(piles[i].Entity, at, name, RebarXSheet2.TextMm, SizeUnit.Paper,
                        LabelAlignment.Centre, 0, SheetRoles.Text));
                    break;
                }
            }

            // Coordinate ticks below and left, overall centre distances above and right.
            void Axis(bool east)
            {
                double length = east ? bounds.Width : bounds.Height;
                double other = east ? bounds.Height : bounds.Width;
                double zero = east ? origin.X : origin.Y;
                Point2 At(double along, double across) => east ? new Point2(along, across) : new Point2(across, along);
                void Segment(double x, double y, double end, double top) => parts.Add(Line(At(x, y), At(end, top)));
                void Figure(double x, double y, string value) => parts.Add(new Label(default, At(x, y), value,
                    RebarXSheet2.TextMm, SizeUnit.Paper, LabelAlignment.Centre, east ? 0 : Math.PI / 2, SheetRoles.Text));
                double edge = -r - 16 * mm;
                foreach (double x in Ticks(zero, length, mm))
                {
                    Segment(x, edge, x, edge + 4 * mm);
                    Figure(x, edge - 5 * mm, (east ? "E " : "N ") + (zero + x).ToString("0", CultureInfo.InvariantCulture));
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
                Figure(length / 2, dim + (east ? 5 : -5) * mm, Distance(length));
            }
            Axis(true);
            Axis(false);
            var crosses = new List<Primitive>();
            bool clear = true;
            foreach (double x in Ticks(origin.X, bounds.Width, mm))
            foreach (double y in Ticks(origin.Y, bounds.Height, mm))
            {
                double arm = 1.6 * mm;
                var box = Bounds.Of(new Point2(x, y)).Inflate(arm, arm);
                if (taken.Any(box.Intersects)) clear = false;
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
