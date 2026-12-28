using System;
using System.Collections.Generic;
using System.Globalization;
using mbi.platform;
using mbi.platform.drawing;
using mbi.stationx.core;

namespace mbi.stationx.ui
{
    /// <summary>Survey coordinates set the grid. Distance along the alignment sets the ticks.</summary>
    internal sealed class PlanGuide
    {
        private const string Ink = "drawing.annotation";
        private const string Faint = "drawing.concrete";
        private static readonly StrokeStyle Pen = new StrokeStyle(Ink, LineKind.Solid, 1, SizeUnit.Device);
        private readonly HorizontalAlignment _alignment;
        private readonly Point2 _origin;
        private readonly Bounds _plot;
        private readonly double _span, _grid, _interval;

        internal PlanGuide(HorizontalAlignment alignment, Point2 origin, Bounds bounds)
        {
            _alignment = alignment;
            _origin = origin;
            // Use the bounds of the sampled curves, not just their ends. Leave a margin for the key,
            // and enough graph paper on either side of a straight axis to read the grid.
            _span = Math.Max(.01, Math.Max(bounds.Width, bounds.Height));
            double dx = Math.Max(.11 * _span, (.66 * _span - bounds.Width) / 2);
            double dy = Math.Max(.11 * _span, (.46 * _span - bounds.Height) / 2);
            _plot = new Bounds(Math.Max(-Scene.MostCoordinate, bounds.MinX - dx),
                               Math.Max(-Scene.MostCoordinate, bounds.MinY - dy),
                               Math.Min(Scene.MostCoordinate, bounds.MaxX + dx),
                               Math.Min(Scene.MostCoordinate, bounds.MaxY + dy));
            _grid = Step(_span / 24);
            _interval = Step((alignment.EndStation - alignment.StartStation) / 40);
        }

        internal string Legend => "Grid " + Metres(_grid) + " · Station ticks " + Metres(_interval);

        private static string Metres(double d) => d.ToString("0.###", CultureInfo.InvariantCulture) + " m";

        // Round upwards to 1, 2 or 5 times a power of ten. The smallest printed division is a millimetre.
        private static double Step(double target)
        {
            target = Math.Max(.001, target);
            double unit = Math.Pow(10, Math.Floor(Math.Log10(target)));
            return target <= unit ? unit : target <= 2 * unit ? 2 * unit : target <= 5 * unit ? 5 * unit : 10 * unit;
        }

        internal Layer Grid()
        {
            var grid = new List<Primitive>();
            // A thin translucent strip uses the theme's background line colour without giving the
            // entire grid the solid, fixed print weight the SVG writer assigns to strokes.
            void Lines(double low, double high, double origin, bool vertical)
            {
                double first = Math.Ceiling((low + origin) / _grid);
                for (int i = 0; i < 32; i++)
                {
                    double at = (first + i) * _grid - origin;
                    if (at > high) break;
                    double width = _span * ((first + i) % 5 == 0 ? .0013 : .00065);
                    if (at - width < low || at + width > high) continue;
                    double x1 = vertical ? at - width : _plot.MinX, x2 = vertical ? at + width : _plot.MaxX;
                    double y1 = vertical ? _plot.MinY : at - width, y2 = vertical ? _plot.MaxY : at + width;
                    grid.Add(new Polygon(default, new[] { new Point2(x1, y1), new Point2(x2, y1),
                                                         new Point2(x2, y2), new Point2(x1, y2) }, null, Faint, null));
                }
            }
            Lines(_plot.MinX, _plot.MaxX, _origin.X, true);
            Lines(_plot.MinY, _plot.MaxY, _origin.Y, false);
            return new Layer("grid", Faint, grid, -1);
        }

        internal Layer Ticks()
        {
            var ticks = new List<Primitive>();
            var ends = _alignment.ElementEnds;
            double first = Math.Ceiling(_alignment.StartStation / _interval);
            // Count divisions instead of adding to a large station, where an increment may round away.
            double previous = _alignment.StartStation;
            for (int i = 0; i <= 40; i++)
            {
                double station = (first + i) * _interval;
                if (station >= _alignment.EndStation) break;
                if (station <= previous) continue;
                previous = station;
                var at = _alignment.At(station);
                if (!at.IsOk) continue;
                AxisState state = at.Value;
                int index = state.ElementIndex;
                if (station - ends[index].Station < .01 * _span ||
                    ends[index + 1].Station - station < .01 * _span) continue;
                bool major = (first + i) % 5 == 0;
                double arm = _span * (major ? .014 : .008);
                double x = state.Point.E - _origin.X, y = state.Point.N - _origin.Y;
                double dx = -Math.Sin(state.Heading) * arm, dy = Math.Cos(state.Heading) * arm;
                var a = new Point2(x - dx, y - dy);
                var b = new Point2(x + dx, y + dy);
                if (!Scene.Takes(a) || !Scene.Takes(b)) continue;
                ticks.Add(Line(a, b));
                if (major)
                {
                    string text = Short(StationDisplay.FormatStation(station));
                    ticks.Add(Words(default, state, text, text, true));
                }
            }
            return new Layer("ticks", Ink, ticks, -1);
        }

        internal Layer Stations(EntityRef[] rows)
        {
            var names = new List<Primitive>();
            var ends = _alignment.ElementEnds;
            for (int i = 0; i < ends.Count; i++)
            {
                bool last = i == rows.Length;
                string prefix = i == 0 ? "Start" : last ? "End" :
                    Transition(_alignment.Details(i - 1).Kind, _alignment.Details(i).Kind);
                string number = StationDisplay.FormatStation(ends[i].Station);
                // The selected element's two labels are always visible. A short last element or
                // a complete circle can put both on the very same joint.
                bool opposite = last && Math.Abs(ends[i].Point.E - ends[i - 1].Point.E) < _span * .25 &&
                                       Math.Abs(ends[i].Point.N - ends[i - 1].Point.N) < _span * .06;
                names.Add(Words(rows[last ? i - 1 : i], ends[i], prefix + " " + number, Short(number), opposite));
            }
            return new Layer("stations", Ink, names, 0);
        }

        private static string Short(string text) => text.EndsWith(".000", StringComparison.Ordinal)
            ? text.Substring(0, text.Length - 4) : text;

        private Label Words(EntityRef row, AxisState state, string text, string compact, bool opposite)
        {
            bool upright = Math.Abs(Math.Sin(state.Heading)) > .72;
            var align = upright ? (opposite ? LabelAlignment.MiddleRight : LabelAlignment.MiddleLeft) :
                                  (opposite ? LabelAlignment.TopCentre : LabelAlignment.BottomCentre);
            int gap = opposite ? -10 : 9;
            var anchor = new Point2(state.Point.E - _origin.X, state.Point.N - _origin.Y);
            return new Label(row, anchor, text, (row.IsEmpty ? 10 : 12) * Label.CapHeightPerEm, SizeUnit.Device,
                             align, 0, Ink, false, upright ? gap : 0, upright ? 0 : gap).WithShort(compact);
        }

        internal static string Transition(ElementKind before, ElementKind after)
        {
            if (before == after) return "Sta";
            if (before == ElementKind.Straight) return after == ElementKind.Arc ? "PC" : "TS";
            if (after == ElementKind.Straight) return before == ElementKind.Arc ? "PT" : "ST";
            return before == ElementKind.Arc ? "CS" : "SC";
        }

        internal Layer Key()
        {
            // Draw the bar in model metres. Its length scales with the path under web pan and zoom,
            // while the device-sized caption continues to say the same round distance.
            double length = Step(_span / 8);
            double x = _plot.MinX + .04 * _span, y = _plot.MinY + .017 * _span, tick = .009 * _span;
            var key = new Primitive[]
            {
                new Symbol(default, SymbolKind.NorthArrow, new Point2(x, _plot.MaxY - .062 * _span), 26),
                Line(new Point2(x, y), new Point2(x + length, y)),
                Line(new Point2(x, y - tick), new Point2(x, y + tick)),
                Line(new Point2(x + length, y - tick), new Point2(x + length, y + tick)),
                new Label(default, new Point2(x + length / 2, y + tick), Metres(length),
                          11 * Label.CapHeightPerEm, SizeUnit.Device, LabelAlignment.BottomCentre, 0, Ink)
            };
            return new Layer("key", Ink, key, -1);
        }

        private static Polyline Line(Point2 a, Point2 b) => new Polyline(default, new[] { a, b }, false, Pen);
    }
}
