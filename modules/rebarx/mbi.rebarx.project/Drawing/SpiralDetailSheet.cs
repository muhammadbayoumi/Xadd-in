using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;
using mbi.rebarx.core;

namespace mbi.rebarx.ui.drawing
{
    /// <summary>
    /// A project-wide key to the scheduled spiral zones and their lettered views.
    /// Coordinates on this landscape sheet are paper mm from the upper left.
    /// </summary>
    internal sealed class SpiralDetailSheet
    {
        private static readonly SheetSize Size = SheetSize.A2;
        private const double Margin = SheetFrame.DefaultMarginMm, Clear = SheetFrame.CentringMarkReachMm + 1, Left = Margin + Clear;
        private static readonly double Column = Size.Width - Margin - RebarXSheet2.ColumnWidthMm;
        private static readonly double Right = Column - Clear;
        private const double Text = RebarXSheet2.TextMm, Heading = RebarXSheet2.TitleMm;
        private const double Header = Left + 12, Foot = Header + 268;
        private const double Turn = 2 * Math.PI;

        // A3 would leave just 57 mm per lower view, too little for the 78 mm splice and its leaders.
        // A2 gives each 100.5 mm and fits the ten-column schedule at section text height.
        // The sheet has no scale. Use the same pitch/radius and limits P and Q
        // in every projection, including the unrolled length.
        private const double Pitch = 0.4, HalfLap = 1.0 / 6, Outer = 4.5 + HalfLap;
        private const double Offset = 0.052;

        private readonly List<Layer> _layers = new List<Layer>();
        private readonly List<Primitive> _dims = new List<Primitive>();
        private readonly List<Primitive> _labels = new List<Primitive>();

        private const double RowHeight = 10, TableHeader = 23;
        private static readonly int FirstRows = Capacity(Foot), OtherRows = Capacity(Header);
        private static int Capacity(double top) => (int)((Size.Height - Left - TableHeader - top) / RowHeight);
        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
        private readonly Func<string, double> _width;

        private SpiralDetailSheet(Func<string, double> width) => _width = width;

        /// <summary>Plan once, before composing any type's title block. Only the first page carries the views.</summary>
        internal sealed class Schedule
        {
            private readonly List<(string Mark, CageZone Zone, int Number, string Reason)> _rows =
                new List<(string, CageZone, int, string)>();
            private readonly List<CageZone> _zones = new List<CageZone>();

            internal Schedule(PileSchedule schedule, ProjectSheets numbers, IReadOnlyDictionary<string, string> refused = null)
            {
                bool mixed = false;
                foreach (var type in schedule.Types)
                {
                    if (numbers[type.Mark] == null)
                    {
                        string reason;
                        switch (PileScenes.Refusal(type))
                        {
                            case PileLeftOutReason.Proportion: reason = PileScenes.ShortCage(type) == null
                                ? "CAGE TOO LONG TO DRAW" : "CAGE TOO SHORT TO DRAW"; break;
                            case PileLeftOutReason.BarsCollide: reason = "BARS COLLIDE"; break;
                            case PileLeftOutReason.SizeMissing: reason = "INVALID PILE DIMENSIONS"; break;
                            case PileLeftOutReason.Error: reason = "INPUT ERROR STOPS DRAWING"; break;
                            default: reason = type.Zones.Count == 0 ? "NO CAGE" : "DRAWING DOES NOT FIT"; break;
                        }
                        _rows.Add((type.Mark, null, 0, reason));
                        continue;
                    }
                    if (RebarXSheet2.CageTooShort(type) || refused?.ContainsKey(type.Mark) == true)
                    {
                        _rows.Add((type.Mark, null, 0, PileScenes.ShortCage(type) != null
                            ? "CAGE TOO SHORT TO DRAW" : "DRAWING DOES NOT FIT"));
                        continue;
                    }
                    int number = 0, before = _zones.Count;
                    foreach (var zone in type.Zones.Where(z => z.Table == PileTables.Spiral))
                    {
                        number++;
                        if (zone.Placements == null || !zone.Placements.Any(p => !p.InCap))
                        {
                            _rows.Add((type.Mark, null, number, "NO SCHEDULED SPIRAL"));
                            continue;
                        }
                        _zones.Add(zone);
                        _rows.Add((type.Mark, zone, number, null));
                    }
                    if (before == _zones.Count) mixed = true;
                }
                if (_zones.Count > 0)
                    Pages = 1 + (Math.Max(0, _rows.Count - FirstRows) + OtherRows - 1) / OtherRows;
                // A late refusal can remove a continuation, or the last drawable spiral in a mixed project.
                CheckCount = Pages > 1 || (Pages > 0 && mixed);
            }

            internal int Pages { get; }
            internal bool CheckCount { get; }

            internal IEnumerable<Sheet> Draw(RebarXSheets project, Func<string, double> width)
            {
                int start = 0;
                for (int i = 0; i < Pages; i++)
                {
                    var page = new SpiralDetailSheet(width);
                    int number = project.Read.Numbers.TypeSheets + i + 1;
                    page.Frame(project, number);
                    int count = Math.Min(_rows.Count - start, i == 0 ? FirstRows : OtherRows);
                    double top = Header;
                    if (i == 0)
                    {
                        double spare = Size.Height - Left - Foot - TableHeader - count * RowHeight;
                        top = page.Views(_zones, spare);
                    }
                    page.Table(top, _rows.GetRange(start, count));
                    start += count;
                    yield return page.Finish(project.Version);
                }
            }
        }

        private void Frame(RebarXSheets project, int number)
        {
            _layers.Add(SheetFrame.Build(Size, Margin));
            var title = project.Title;
            var latest = project.Revisions.LastOrDefault();
            const int rows = RebarXSheet2.RevisionRows;
            var revisions = RebarXSheet2.Shown(project.Revisions)
                .Select(r => new SheetRevision(r.Rev, r.Date, r.Description, r.By, r.Checked, r.Approved)).ToArray();
            var blocks = new[]
            {
                new SheetBlock("title", null, SheetBlockContent.IsoTitleBlockHeightMm()),
                new SheetBlock("project", "PROJECT", SheetBlockContent.ProjectHeightMm()),
                new SheetBlock("revisions", "REVISIONS", SheetBlockContent.RevisionsHeightMm(rows, revisions.Length))
            };
            var boxes = SheetBlocks.Stack(new Bounds(Column, Margin, Size.Width - Margin, Size.Height - Margin), blocks, SheetBlocks.GapMm);
            _layers.Add(SheetBlocks.Frames("sheet.blocks", boxes));
            _layers.Add(new Layer("block.title", SheetRoles.Text, SheetBlockContent.IsoTitleBlock(boxes[0].Box,
                title.LegalOwner, "REINFORCEMENT SHOP DRAWING", "SPIRAL DETAIL", "ALL PILE TYPES",
                title.DrawnBy, title.CheckedBy, title.ApprovedBy, "NTS", Size.Name, "mm",
                number.ToString(Invariant) + " OF " + project.Read.Numbers.Total.ToString(Invariant),
                title.DrawingNumber("SPIRAL DETAIL", number, latest?.Rev), latest?.Rev, latest?.Date, _width), 0));
            _layers.Add(new Layer("block.project", SheetRoles.Text,
                SheetBlockContent.Project(boxes[1].Box, title.Project, null, null, _width), 0));
            _layers.Add(new Layer("block.revisions", SheetRoles.Text,
                SheetBlockContent.Revisions(boxes[2].Box, revisions, RevisionColumns.All, rows, _width), 0));
        }

        private void Table(double top, List<(string Mark, CageZone Zone, int Number, string Reason)> rows)
        {
            Word((Left + Right) / 2, top - 7, "SPIRAL SCHEDULE", Heading);
            double[] widths = { 62, 26, 36, 28, 28, 54, 42, 30, 32, 64 };
            string[] columns = { "PILE TYPE", "ZONE", "BAR", "A\n(mm)", "B\n(mm)", "CENTRELINE\nDIAMETER\n(mm)",
                "TURNS\nPER BAR", "LAP\n(mm)", "θ", "RISE OVER LAP\n(mm)" };
            var grid = new List<Primitive>();
            void Line(double x, double y, double u, double v, bool border = false)
                => grid.Add(new Polyline(default, new[] { P(x, y), P(u, v) }, false,
                    new StrokeStyle(border ? SheetRoles.TableBorder : SheetRoles.TableRule, LineKind.Solid,
                                    border ? RebarXPrint.BorderMm : RebarXPrint.RuleMm, SizeUnit.Paper)));
            void Cells(double y, string[] values)
            {
                double x = Left;
                for (int i = 0; i < values.Length; i++)
                {
                    string value = values[i];
                    double em = value.Split('\n').Max(line => _width?.Invoke(line) ?? line.Length * 0.7);
                    double size = Math.Min(Text, (widths[i] - 2) * Label.CapHeightPerEm / em);
                    Word(x + widths[i] / 2, y, value, size);
                    x += widths[i];
                }
            }
            Line(Left, top, Right, top, true);
            Cells(top + TableHeader / 2, columns);
            double bottom = top + TableHeader;
            double last = bottom + rows.Count * RowHeight;
            void Grid(double y)
            {
                double x = Left;
                foreach (double width in widths.Take(widths.Length - 1))
                {
                    x += width;
                    Line(x, y, x, bottom);
                }
                Line(Left, bottom, Right, bottom, bottom == top + TableHeader || bottom == last);
            }
            Grid(top);
            foreach (var row in rows)
            {
                double y = bottom + RowHeight / 2;
                bottom += RowHeight;
                string zone = row.Number.ToString(Invariant);
                string mark = WarningsPdf.Whole(WarningsPdf.OneLine(row.Mark));
                if (row.Zone == null)
                {
                    string note = mark + (row.Number == 0 ? "" : " ZONE " + zone) + " OMITTED - " + row.Reason;
                    double em = _width?.Invoke(note) ?? note.Length * 0.7;
                    Word(Left + 3, y, note, Math.Min(Text, (Right - Left - 6) * Label.CapHeightPerEm / em), LabelAlignment.MiddleLeft);
                    Line(Left, bottom, Right, bottom, bottom == last);
                    continue;
                }
                var bar = DetailsScene.StockBar(row.Zone.Placements);
                var helix = new StockHelix(bar, row.Zone.SpiralLap.GetValueOrDefault());
                Cells(y, new[] { mark, zone, BarLabels.Bar(bar.Bar, bar.ShapeReference),
                    DetailParts.Length(bar.A.Value), DetailParts.Length(bar.B.Value),
                    DetailParts.Length(StockHelix.CentrelineDiameter(bar)), bar.C.Value.ToString("0.0000", Invariant),
                    DetailParts.Length(helix.Lap), helix.LapAngle.ToString("0.00", Invariant) + "\u00B0",
                    helix.LapRise.ToString("0.00", Invariant) });
                Grid(bottom - RowHeight);
            }
            Line(Left, top, Left, bottom, true);
            Line(Right, top, Right, bottom, true);
            _layers.Add(new Layer("spiral.grid", SheetRoles.TableRule, grid, 1));
        }

        private double Views(List<CageZone> zones, double spare)
        {
            bool lap = zones.Any(z => z.SpiralLap > 0);
            // The same closing detail serves all cages. Joint-only closures must
            // not be labelled as closures at the head or toe of the pile.
            var head = zones.FirstOrDefault(z => z.TopTurns != null)?.TopTurns;
            var toe = zones.FirstOrDefault(z => z.ToeTurns != null)?.ToeTurns;
            var stretches = zones.SelectMany(z => z.SpiralStretches);
            var upper = head ?? stretches.FirstOrDefault(s => s.UpperTurns != null)?.UpperTurns;
            var lower = toe ?? stretches.FirstOrDefault(s => s.LowerTurns != null)?.LowerTurns;

            var second = new List<(string Title, Action<double, double> Draw)>();
            if (lap)
            {
                second.Add(("SPLICE IN CONTACT", Contact));
                second.Add(("DEVELOPED LAP", Developed));
            }
            if (upper != null) second.Add((head != null ? "HEAD TURNS" : "UPPER JOINT",
                (x, y) => Closing(x, y, upper.Turns, true)));
            if (lower != null) second.Add((toe != null ? "TOE TURNS" : "LOWER JOINT",
                (x, y) => Closing(x, y, lower.Turns, false)));

            // Distribute unused schedule depth between rows and the two margins.
            double gap = second.Count == 0 ? (spare + 100) / 3 : spare / 4;
            double middle = Left + 71 + gap;
            void Row(double y, double baseline, params (string Title, Action<double, double> Draw)[] views)
            {
                double step = (Right - Left) / views.Length;
                for (int i = 0; i < views.Length; i++)
                {
                    double x = Left + (i + 0.5) * step;
                    views[i].Draw(x, y);
                    _labels.AddRange(SectionUnits.Caption(default, P(x, baseline), views[i].Title, "NTS"));
                }
            }
            var first = new List<(string Title, Action<double, double> Draw)>
            {
                ("SPIRAL BAR", (x, y) => Stock(x, y, true, lap)),
                ("ELEVATION", (x, y) => Stock(x, y, false, lap))
            };
            if (lap) first.Add(("LAP IN PLAN", (x, y) => Plan(x, y, 43)));
            Row(middle, middle + 79, first.ToArray());
            if (second.Count == 0) return Foot - 100 + 2 * gap;
            double next = middle + 132 + gap;
            Row(next, next + 46, second.ToArray());
            return Foot + 3 * gap;
        }

        private Sheet Finish(string version)
        {
            _layers.Add(new Layer("spiral.dims", PileRoles.Annotation, _dims, 1));
            _layers.Add(new Layer("spiral.texts", PileRoles.Annotation, _labels, 1));
            var scene = new Scene(default, _layers, 1, version);
            return RebarXPrint.Sheet(Size, new[] { Viewport.PaperSpace(RebarXSheet2.PaperId, scene, Size) });
        }

        private static Point2 P(double x, double y) => new Point2(x, Size.Height - y);

        private void Word(double x, double y, string text, double size = Text, LabelAlignment align = LabelAlignment.Centre)
            => _labels.Add(new Label(default, P(x, y), text, size, SizeUnit.Paper, align, 0, PileRoles.Annotation));

        private void Rule(double x, double y, double u, double v)
            => _dims.Add(new Polyline(default, new[] { P(x, y), P(u, v) }, false, DetailParts.Leader));

        private void Ink(string view, List<Primitive> strokes)
            => _layers.Add(new Layer("spiral." + view, PileRoles.Spiral, strokes, 2));

        private static StrokeStyle Pen(double width, LineKind kind = LineKind.Solid)
            => new StrokeStyle(PileRoles.Spiral, kind, width, SizeUnit.Paper);

        private static readonly StrokeStyle Bar = Pen(0.9), Back = Pen(Bar.Width * Helix.BackShare, LineKind.Dashed);
        private static readonly StrokeStyle Axis = new StrokeStyle(PileRoles.Annotation, LineKind.DashDot, DetailParts.Leader.Width, SizeUnit.Paper);

        private void Dot(Point2 point)
            => _dims.Add(new Marker(default, point, MarkerKind.Dot, 1, SizeUnit.Paper, PileRoles.Annotation));

        private void Leader(Point2 point, double x, double y)
        {
            Dot(point);
            _dims.Add(new Polyline(default, new[] { point, P(x, y) }, false, DetailParts.Leader));
        }

        // Split at tangencies so each return is one native dashed polyline in elevation.
        // A half turn uses equal angle increments, with exact ends for fractional cuts.
        private void Wind(List<Primitive> bars, double from, double to, Func<double, Point2> project,
                          Func<double, Point2, bool> hidden = null)
        {
            double at = from;
            double next = (Math.Floor(2 * at + 0.5) + 0.5) / 2;
            while (at < to - 1e-10)
            {
                double stop = Math.Min(next, to);
                bool front = Math.Cos(Math.PI * (at + stop)) > 0;
                var pen = front ? Bar : Back;
                int count = (int)Math.Ceiling((stop - at) * 192);
                var points = new List<Point2>(count + 1);
                for (int i = 0; i <= count; i++)
                {
                    double t = at + (stop - at) * i / count;
                    var point = project(t);
                    if (front || hidden == null || !hidden(t, point)) points.Add(point);
                    else
                    {
                        if (points.Count > 1) bars.Add(new Polyline(default, points, false, pen));
                        points.Clear();
                    }
                }
                if (points.Count > 1) bars.Add(new Polyline(default, points, false, pen));
                at = stop;
                next += 0.5;
            }
        }

        // t is the number of turns from the middle of the shared arc. The axis
        // recedes in the oblique view and lies in the paper in elevation.
        private static Point2 Project(double x, double y, double radius, double tilt, double t, double depth)
            => P(x + radius * Math.Sin(Turn * t),
                 y + radius * (Math.Cos(Turn * t) * Math.Sin(tilt) + depth * Math.Cos(tilt)));

        private void Stock(double x, double y, bool oblique, bool lap)
        {
            var bars = new List<Primitive>();
            const double r = 29;
            double tilt = oblique ? Math.Atan(Pitch) : 0;
            double depthInTurns = 2 * Math.Tan(tilt) / Pitch;
            double shift = lap ? Offset / 2 : 0;
            // Fit the oblique projection between the same two levels as the elevation.
            double extent = Outer * Pitch + shift;
            double Depth(double t, int side) => Math.Cos(Turn * t) * Math.Sin(tilt) + (t * Pitch + side * shift) * Math.Cos(tilt);
            double low = Depth(-Outer, -1), high = Depth(Outer, 1);
            if (oblique)
            {
                double peak = Math.Asin(Pitch / (Turn * Math.Tan(tilt))) / Turn;
                low = Math.Min(low, Depth(-4.5 - peak, -1));
                high = Math.Max(high, Depth(4 + peak, 1));
            }
            Point2 At(double t, int side) => P(x + r * Math.Sin(Turn * t),
                y + r * extent * (2 * (Depth(t, side) - low) / (high - low) - 1));
            _dims.Add(new Polyline(default, new[] { P(x, y - r * extent - 3), P(x, y + r * extent + 3) }, false, Axis));
            // Leave a paper gap in the rear turn at a crossing. At the same
            // projected x, front and rear angles sum to a half turn modulo one.
            bool Hidden(double t, Point2 back)
            {
                double opposite = 0.5 - t;
                const double clearance = 0.92; // paper mm to the foreground centreline
                double nearest = t + Math.Cos(Turn * t) * depthInTurns;
                double f = opposite + Math.Round(nearest - opposite);
                if (f < -Outer || f > Outer || Math.Abs(f - t) < 0.1) return false;
                return ((!lap || f <= HalfLap) && Math.Abs(At(f, -1).Y - back.Y) < clearance)
                    || (lap && f >= -HalfLap && Math.Abs(At(f, 1).Y - back.Y) < clearance);
            }
            Func<double, Point2, bool> gap = oblique ? (Func<double, Point2, bool>)Hidden : null;
            Wind(bars, -Outer, lap ? HalfLap : Outer, t => At(t, -1), gap);
            if (lap)
            {
                Wind(bars, -HalfLap, Outer, t => At(t, 1), gap);
                foreach (int side in new[] { -1, 1 })
                {
                    var edge = At(side * HalfLap, -side);
                    double reach = r + 6 - Math.Abs(edge.X - x);
                    double level = Size.Height - edge.Y - side * reach;
                    Leader(edge, x + side * (r + 6), level);
                    Word(x + side * (r + 10), level, side < 0 ? "P" : "Q");
                }
            }
            if (!oblique)
            {
                double a = r + Bar.Width / 2, top = y - r * (Outer * Pitch + shift);
                _dims.Add(new Dimension(default, P(x - a, top), P(x + a, top), 8,
                          "A", Text, SizeUnit.Paper, null, PileRoles.Annotation));
                _dims.Add(new Dimension(default, At(-3.75, -1), At(-2.75, -1), 7,
                          "B", Text, SizeUnit.Paper, null, PileRoles.Annotation, DimensionTextSide.Below));
                double end = y + r * ((lap ? HalfLap : Outer) * Pitch - shift);
                _dims.Add(new Dimension(default, P(x - r - 3, top), P(x - r - 3, end), -6,
                          "TURNS PER BAR", Text, SizeUnit.Paper, null, PileRoles.Annotation));
                if (!lap)
                    _dims.Add(new Dimension(default, P(x - r, end), P(x + r, end), -8, "CENTRELINE DIAMETER",
                              Text, SizeUnit.Paper, null, PileRoles.Annotation, DimensionTextSide.Below));
            }
            Ink(oblique ? "oblique" : "elevation", bars);
        }

        private void Plan(double x, double y, double radius)
        {
            double half = Turn * HalfLap, start = -Math.PI / 2 - half;
            var centre = P(x, y);
            var curves = new List<Primitive>
            {
                new Arc(default, centre, radius, 0, Turn, Bar),
                new Arc(default, centre, radius - 1.35, start, 2 * half, Bar),
            };
            double reach = radius + 3;
            _dims.Add(new Polyline(default, new[] { P(x - reach, y), P(x + reach, y) }, false, Axis));
            _dims.Add(new Polyline(default, new[] { P(x, y - reach), P(x, y + reach) }, false, Axis));
            foreach (int side in new[] { -1, 1 })
            {
                double u = side * Math.Sin(half), v = Math.Cos(half);
                Rule(x, y, x + radius * u, y + radius * v);
                Dot(P(x + radius * u, y + radius * v));
                Word(x + (radius - 10) * u, y + (radius - 10) * v + 6, side < 0 ? "P" : "Q");
            }
            _dims.Add(new Arc(default, centre, 16, start, 2 * half, DetailParts.Leader));
            _dims.Add(new ArcDimension(default, centre, radius, start, 2 * half, 5.5, "LAP", Text,
                                       SizeUnit.Paper, PileRoles.Annotation));
            _dims.Add(new Dimension(default, P(x - radius, y), P(x + radius, y), radius + 7,
                      "CENTRELINE DIAMETER", Text, SizeUnit.Paper, null, PileRoles.Annotation));
            Word(x + 5, y + 10, "θ");
            Ink("plan", curves);
        }

        // A fractional winding need not extend equally above and below its axis.
        // Centre the visible outline, including both ends, on the row's middle line.
        private static Bounds Outline(double from, double to, Func<double, Point2> at)
        {
            int count = (int)Math.Ceiling((to - from) * 192);
            return Bounds.Of(Enumerable.Range(0, count + 1).Select(i => at(from + (to - from) * i / count)));
        }

        private void Contact(double x, double y)
        {
            const double radius = 39;
            Point2 At(double t, int side) => Project(x, y, radius, Math.PI / 9, t, Pitch * t + side * Offset / 2);
            var bars = new List<Primitive>();
            var outline = Outline(-0.23, HalfLap, t => At(t, -1)).Union(Outline(-HalfLap, 0.23, t => At(t, 1)));
            y += outline.Centre.Y - P(x, y).Y;
            Wind(bars, -0.23, HalfLap, t => At(t, -1));
            Wind(bars, -HalfLap, 0.23, t => At(t, 1));
            var p = At(-HalfLap, 1);
            var q = At(HalfLap, -1);
            Leader(p, p.X + 12, Size.Height - p.Y + 12);
            Leader(q, q.X - 12, Size.Height - q.Y - 12);
            Word(x, Size.Height - p.Y + 17, "P  ·  START OF LOWER BAR");
            Word(x, Size.Height - q.Y - 17, "Q  ·  END OF UPPER BAR");
            Ink("contact", bars);
        }

        private void Developed(double x, double y)
        {
            const double span = 66, rise = span * Pitch / Turn;
            double a = x - 40, b = a + span;
            var p = P(a, y - rise / 2);
            var q = P(b, y + rise / 2);
            var edge = P(b, y - rise / 2);
            var dash = new StrokeStyle(PileRoles.Annotation, LineKind.Dashed, DetailParts.Leader.Width, SizeUnit.Paper);
            _dims.Add(new Polyline(default, new[] { p, edge, q }, false, dash));
            Ink("developed", new List<Primitive> { new Polyline(default, new[] { p, q }, false, Bar) });
            Dot(p);
            Dot(q);
            Word(a - 4, y - rise / 2, "P");
            Word(b - 5, y + rise / 2 + 5, "Q");
            _dims.Add(new Dimension(default, p, q, -10, "LAP", Text, SizeUnit.Paper, null,
                                    PileRoles.Annotation, DimensionTextSide.Below));
            _dims.Add(new Dimension(default, edge, q, 9, "RISE OVER LAP", Text, SizeUnit.Paper, null,
                                    PileRoles.Annotation, DimensionTextSide.Below));
        }

        private void Closing(double x, double y, double turns, bool head)
        {
            const double r = 34, tilt = Math.PI / 6, run = 1.35;
            double flat = Bar.Width * SpiralWinding.ApartInBars / r;
            Point2 At(double t)
            {
                double u = t + 0.25;
                double closed = Math.Max(0, Math.Min(turns, u));
                double depth = closed * flat + (u - closed) * Pitch;
                return Project(x, y, r, tilt, t, depth);
            }
            var lines = new List<Primitive>();
            double start = -0.25, finish = start + turns;
            double from = head ? start : start - run, to = head ? finish + run : finish;
            var outline = Outline(from, to, At);
            double reach = outline.Height / 2 + 3;
            _dims.Add(new Polyline(default, new[] { P(x, y - reach), P(x, y + reach) }, false, Axis));
            y += outline.Centre.Y - P(x, y).Y;
            Wind(lines, from, to, At);
            Dot(At(head ? start : finish));
            Ink(head ? "head" : "toe", lines);
        }
    }
}
