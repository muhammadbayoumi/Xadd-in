using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.stationx.core;

namespace mbi.stationx.ui
{
    /// <summary>The north-up alignment plan shared by the PDF, DWG and DXF writers.</summary>
    public static class StationSheet
    {
        private const string Axis = "drawing.alignment";
        private static readonly SheetSize Size = SheetSize.A3;
        private static readonly Bounds Plot = new Bounds(34, 45, 297, 246);

        /// <summary>Fits the calculated axis and its control points on A3 using the print font supplied by the host.</summary>
        public static Sheet Build(ProjectRead read, byte[] font)
        {
            if (read == null) throw new ArgumentNullException(nameof(read));
            if (font == null) throw new ArgumentNullException(nameof(font));
            if (read.Alignment == null || !read.CanCalculate)
                throw new ArgumentException("Check the horizontal alignment before exporting a plan.", nameof(read));

            var axis = read.Alignment;
            var start = axis.ElementEnds[0].Point;
            var origin = new Point2(start.E, start.N);
            var shapes = Enumerable.Range(0, read.ElementRows.Count).Select(i => Shape(axis, i, origin)).ToArray();
            var line = new Layer("elements", Axis, shapes, 0);
            var plan = PaperTransform.Fit(Plot, line.Bounds, 13, 1);
            if (!plan.VisibleWorld(0).Contains(line.Bounds))
                throw new ArgumentException("The alignment is too large to fit on the sheet.", nameof(read));
            var paper = new Layout(new TrueTypeFont(font));
            paper.Blocks(read);
            paper.Stations(axis, origin, shapes, plan);
            paper.Grid(origin, plan);
            return new Sheet(Size, new[] {
                Viewport.PaperSpace("paper", paper.Scene(), Size),
                new Viewport("plan", new Scene(origin, new[] { line }, 1, "plan"), plan)
            });
        }

        private static Point2 Local(PlanPoint p, Point2 origin) => new Point2(p.E - origin.X, p.N - origin.Y);

        private static Primitive Shape(HorizontalAlignment axis, int index, Point2 origin)
        {
            var pen = new StrokeStyle(Axis, LineKind.Solid, .5, SizeUnit.Paper);
            var d = axis.Details(index);
            var start = Local(d.Start.Point, origin);
            // Keep true circular entities for CAD. For a radius beyond the drawing range, sample the core instead.
            if (d.Kind == ElementKind.Arc && d.Centre.HasValue && d.StartRadius <= Scene.MostSize && d.Deflection != 0)
            {
                var centre = Local(d.Centre.Value, origin);
                if (Scene.Takes(centre))
                    return new Arc(default, centre, d.StartRadius.Value, Math.Atan2(start.Y - centre.Y, start.X - centre.X),
                        -d.Deflection * Math.PI / 180, pen);
            }
            // A clothoid's curvature varies linearly. Sample at most half a degree apart at its sharper end.
            int count = d.Kind == ElementKind.Straight ? 1 : Math.Max(16, (int)Math.Ceiling(Math.Abs(d.Deflection) * 4));
            var points = new Point2[count + 1];
            points[0] = start;
            points[count] = Local(d.End.Point, origin);
            for (int i = 1; i < count; i++)
            {
                var sample = axis.At(d.Start.Station + (d.End.Station - d.Start.Station) * ((double)i / count));
                if (!sample.IsOk) throw new ArgumentException("The alignment could not be sampled for printing.");
                points[i] = Local(sample.Value.Point, origin);
            }
            return new Polyline(default, points, false, pen);
        }

        // All lettering and rules are in paper millimetres. Only the alignment viewport uses local metres.
        private sealed class Layout
        {
            private readonly TrueTypeFont _font;
            private readonly PaperTransform _paper = new PaperTransform(Size.Paper, 1, 1, Size.Paper.Centre);
            private readonly List<Primitive> _rules = new List<Primitive>();
            private readonly List<Primitive> _text = new List<Primitive>();
            private readonly List<Primitive> _stations = new List<Primitive>();
            private readonly List<Bounds> _occupied = new List<Bounds>();

            internal Layout(TrueTypeFont font) => _font = font;

            internal Scene Scene() => new Scene(default, new[] {
                SheetFrame.Build(Size, SheetFrame.DefaultMarginMm),
                SheetFrame.BuildGrid(Size, SheetFrame.DefaultMarginMm),
                new Layer("rules", SheetRoles.TableRule, _rules, 0),
                new Layer("titles", SheetRoles.Text, _text, 0),
                new Layer("stations", "drawing.annotation", _stations, 0)
            }, 1, "paper");

            private void Rule(double x, double y, double toX, double toY, string role = SheetRoles.TableRule) =>
                _rules.Add(new Polyline(default, new[] { new Point2(x, y), new Point2(toX, toY) }, false,
                    new StrokeStyle(role, LineKind.Solid, PrintPalette.WeightMm(role), SizeUnit.Paper)));

            private static string Number(double value) => value.ToString("0.000", CultureInfo.InvariantCulture);

            private void Words(double x, double y, string text, double height, double room, bool right = false, bool grey = false)
            {
                Label Make(string title) => new Label(default, new Point2(x, y), title, height, SizeUnit.Paper,
                    right ? LabelAlignment.MiddleRight : LabelAlignment.MiddleLeft, 0, grey ? SheetRoles.BlockLabel : SheetRoles.Text);
                var label = Make(text);
                double width = FontMeasure.OnPaper(label, _paper, _font).Width;
                if (width > room)
                    throw new ArgumentException("The value " + text + " is too wide for the alignment sheet.");
                _text.Add(label);
            }

            private void Name(double y, string heading, string value)
            {
                Words(316, y, heading, 2.5, 86, grey: true);
                string text = string.IsNullOrWhiteSpace(value) ? "—" : value.Trim().Replace('\n', ' ').Replace('\r', ' ').Replace('\t', ' ');
                // Truncate descriptive names only, never a coordinate or a chainage.
                var names = new StringInfo(text);
                int n = Math.Min(names.LengthInTextElements, 100);
                for (; ; n--)
                {
                    string shown = n == names.LengthInTextElements ? text : names.SubstringByTextElements(0, n) + "…";
                    var label = new Label(default, new Point2(316, y - 8), shown, 3.5, SizeUnit.Paper,
                        LabelAlignment.MiddleLeft, 0, SheetRoles.Text);
                    if (FontMeasure.OnPaper(label, _paper, _font).Width > 88) continue;
                    _text.Add(label);
                    return;
                }
            }

            internal void Blocks(ProjectRead read)
            {
                var axis = read.Alignment;
                var ends = axis.ElementEnds;
                var first = ends[0];
                var last = ends[ends.Count - 1];
                Rule(310, 10, 310, 287, SheetRoles.TableBorder);
                Words(22, 270, "HORIZONTAL ALIGNMENT", 5.5, 160);
                Words(22, 259, StationDisplay.FormatStation(first.Station) + "  –  " +
                    StationDisplay.FormatStation(last.Station), 3.5, 240);
                _text.Add(new Symbol(default, SymbolKind.NorthArrow, new Point2(286, 266), 48));
                Rule(22, 252, 297, 252);
                Words(22, 23, "Plan view   /   Distances and coordinates in metres   /   Azimuths clockwise from north", 2.5, 270);

                void Row(int y, string title, string a, string b, bool header = false)
                {
                    Words(316, y, title, 2.5, 22, grey: header);
                    Words(366, y, a, 2.5, 27, true, header);
                    Words(404, y, b, 2.5, 35, true, header);
                }
                Words(316, 277, "CONTROL POINTS", 3.5, 85);
                Row(267, "FIELD", "START", "END", true);
                Rule(310, 263, 410, 263);
                Row(258, "Station", StationDisplay.FormatStation(first.Station), StationDisplay.FormatStation(last.Station));
                Row(249, "E", Number(first.Point.E), Number(last.Point.E));
                Row(240, "N", Number(first.Point.N), Number(last.Point.N));
                Row(231, "Azimuth", Number(axis.Details(0).StartAzimuth) + "°", Number(axis.Details(ends.Count - 2).EndAzimuth) + "°");
                Rule(310, 224, 410, 224, SheetRoles.TableBorder);

                Words(316, 215, "ELEMENT SEQUENCE", 3.5, 85);
                Row(205, "TYPE", "LENGTH", "END STATION", true);
                Rule(310, 201, 410, 201);
                int count = read.ElementRows.Count;
                for (int i = 0; i < Math.Min(count, 6); i++)
                {
                    var detail = axis.Details(i);
                    Row(196 - 9 * i, detail.Kind.ToString(), Number(detail.Length), StationDisplay.FormatStation(detail.End.Station));
                }
                if (count > 6) Words(316, 142, "See Report for the full sequence.", 2.5, 82);
                Rule(310, 136, 410, 136, SheetRoles.TableBorder);
                void Total(int y, string title, string value)
                {
                    Words(316, y, title, 2.5, 40, grey: true);
                    Words(404, y, value, 3, 46, true);
                }
                Total(128, "LENGTH", Number(last.Station - first.Station) + " m");
                Total(118, "ELEMENTS", count.ToString(CultureInfo.InvariantCulture));
                int warnings = read.Issues.Count(i => i.Severity == IssueSeverity.Warning);
                Total(108, "WARNINGS", warnings == 0 ? "0" : warnings + "  /  See Issues");
                Rule(310, 100, 410, 100, SheetRoles.TableBorder);
                Name(93, "PROJECT", read.ProjectName);
                Name(74, "ALIGNMENT", read.AlignmentName);
                Name(55, "COORDINATE SYSTEM", read.CoordinateSystem);
                Rule(310, 38, 410, 38, SheetRoles.TableBorder);
                Rule(373, 10, 373, 38);
                Words(316, 28, "StationX", 5, 53);
                Words(316, 17, "PLAN   /   01", 2.5, 53);
                Words(379, 29, "A3", 3, 25);
                Words(379, 19, "NTS", 3.5, 25);
            }

            internal void Stations(HorizontalAlignment axis, Point2 origin, Primitive[] shapes, PaperTransform plan)
            {
                var ends = axis.ElementEnds;
                var path = new List<Point2>();
                foreach (var shape in shapes)
                {
                    if (shape is Arc a)
                        path.AddRange(Flattening.Arc(a.Centre, a.Radius, a.StartAngle, a.SweepAngle, plan.View,
                            plan.VisibleWorld(0), .1).Select(plan.ToPaper));
                    else path.AddRange(((Polyline)shape).Points.Select(plan.ToPaper));
                }
                // Endpoints take precedence, even when they coincide on a full circle.
                void Place(int i)
                {
                    var state = ends[i];
                    var point = plan.ToPaper(Local(state.Point, origin));
                    string prefix = i == 0 ? "Start" : i == ends.Count - 1 ? "End" :
                        PlanGuide.Transition(axis.Details(i - 1).Kind, axis.Details(i).Kind);
                    var sides = new[] { LabelAlignment.MiddleLeft, LabelAlignment.MiddleRight,
                        LabelAlignment.BottomCentre, LabelAlignment.TopCentre };
                    int start = Math.Abs(Math.Sin(state.Heading)) > .7 ? 0 : 2;
                    for (int j = 0; j < sides.Length; j++)
                    {
                        int side = (start + j) % sides.Length;
                        var at = new Point2(point.X + (side == 0 ? 4 : side == 1 ? -4 : 0),
                            point.Y + (side == 2 ? 5.5 : side == 3 ? -5.5 : 0));
                        var label = new Label(default, at, prefix + " " + StationDisplay.FormatStation(state.Station),
                            2.5, SizeUnit.Paper, sides[side], 0, SheetRoles.Text);
                        var box = FontMeasure.OnPaper(label, _paper, _font).Inflate(1, 1);
                        if (!Plot.Contains(box) || _occupied.Any(b => b.Intersects(box)) || Clipping.Polyline(path, false, box).Count != 0) continue;
                        _stations.Add(label);
                        _occupied.Add(box);
                        break;
                    }
                }
                foreach (var end in ends)
                    _stations.Add(new Marker(default, plan.ToPaper(Local(end.Point, origin)), MarkerKind.Dot, 2.2, SizeUnit.Paper, Axis));
                Place(0);
                Place(ends.Count - 1);
                for (int i = 1; i < ends.Count - 1; i += (ends.Count + 39) / 40) Place(i);
                // Keep survey crosses away from joint markers as well as printed station text.
                foreach (var end in ends) _occupied.Add(Bounds.Of(plan.ToPaper(Local(end.Point, origin))));
            }

            internal void Grid(Point2 origin, PaperTransform plan)
            {
                // The crosses are in project coordinates. Their spacing is 1, 2 or 5 times a power of ten.
                double aim = 36 / plan.Scale;
                double unit = Math.Pow(10, Math.Floor(Math.Log10(aim)));
                double step = unit * new[] { 1, 2, 5, 10 }.First(n => n * unit >= aim);
                var world = plan.VisibleWorld(0);
                var xs = new List<double>();
                for (int i = 0; i < 10; i++)
                {
                    double east = (Math.Ceiling((origin.X + world.MinX) / step) + i) * step;
                    double x = plan.ToPaper(new Point2(east - origin.X, 0)).X;
                    if (x > Plot.MaxX) break;
                    xs.Add(x);
                    GridName(x, 36, "E ", east, 0);
                }
                for (int i = 0; i < 10; i++)
                {
                    double north = (Math.Ceiling((origin.Y + world.MinY) / step) + i) * step;
                    double y = plan.ToPaper(new Point2(0, north - origin.Y)).Y;
                    if (y > Plot.MaxY) break;
                    GridName(23, y, "N ", north, Math.PI / 2);
                    foreach (double x in xs)
                    {
                        if (_occupied.Any(b => b.Inflate(2, 2).Contains(new Point2(x, y)))) continue;
                        Rule(x - 1.5, y, x + 1.5, y, SheetRoles.BlockLabel);
                        Rule(x, y - 1.5, x, y + 1.5, SheetRoles.BlockLabel);
                    }
                }
                void GridName(double x, double y, string prefix, double value, double angle)
                {
                    var label = new Label(default, new Point2(x, y), prefix + value.ToString("0.######", CultureInfo.InvariantCulture),
                        2.5, SizeUnit.Paper, LabelAlignment.Centre, angle, SheetRoles.BlockLabel);
                    var box = FontMeasure.OnPaper(label, _paper, _font);
                    if (new Bounds(16, 30, 305, 249).Contains(box) && Math.Max(box.Width, box.Height) < 35) _text.Add(label);
                }
            }
        }
    }
}
