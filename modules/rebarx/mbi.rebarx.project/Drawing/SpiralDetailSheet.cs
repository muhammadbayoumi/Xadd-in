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
        private static readonly SheetSize Size = SheetSize.A3;
        private const double Left = SheetFrame.DefaultMarginMm, Right = 420 - Left - RebarXSheet2.ColumnWidthMm;
        private const double Header = 24, Split = 138, Foot = 200;
        private const double Text = 2.8, Heading = RebarXSheet2.TextMm;
        private const double Turn = 2 * Math.PI;

        // The sheet has no scale. Use the same pitch/radius and limits P and Q
        // in every projection, including the unrolled length.
        private const double Pitch = 0.4, HalfLap = 1.0 / 6, Outer = 4.5 + HalfLap;
        private const double Offset = 0.052;

        private readonly List<Layer> _layers = new List<Layer>();
        private readonly List<Primitive> _dims = new List<Primitive>();
        private readonly List<Primitive> _labels = new List<Primitive>();

        private const double RowHeight = 8, TableHeader = 14;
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
                    if (i == 0) page.Views(_zones);
                    int count = Math.Min(_rows.Count - start, i == 0 ? FirstRows : OtherRows);
                    page.Table(i == 0 ? Foot : Header, _rows.GetRange(start, count));
                    start += count;
                    yield return page.Finish(project.Version);
                }
            }
        }

        private void Frame(RebarXSheets project, int number)
        {
            _layers.Add(SheetFrame.Build(Size, Left));
            Word(Left + 5, 17, "SPIRAL DETAIL", RebarXSheet2.TitleMm, LabelAlignment.MiddleLeft);
            Word(Right - 5, 17, "NTS", Text, LabelAlignment.MiddleRight);
            Rule(Left, Header, Right, Header);
            Rule(Right, Left, Right, Size.Height - Left);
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
            var boxes = SheetBlocks.Stack(new Bounds(Right, Left, Size.Width - Left, Size.Height - Left), blocks, SheetBlocks.GapMm);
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
            double[] widths = { 40, 16, 16, 16, 16, 32, 25, 20, 24, 45 };
            string[] columns = { "PILE TYPE", "ZONE", "BAR", "A", "B", "CENTRELINE\nDIAMETER",
                "TURNS\nPER BAR", "LAP", "LAP\nANGLE \u03B8", "RISE OVER LAP" };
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
            Rule(Left, top, Right, top);
            Cells(top + TableHeader / 2, columns);
            double bottom = top + TableHeader;
            void Grid(double y)
            {
                double x = Left;
                foreach (double width in widths.Take(widths.Length - 1))
                {
                    x += width;
                    Rule(x, y, x, bottom);
                }
                Rule(Left, bottom, Right, bottom);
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
                    Rule(Left, bottom, Right, bottom);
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
        }

        private void Views(List<CageZone> zones)
        {
            bool lap = zones.Any(z => z.SpiralLap > 0);
            // The same closing detail serves all cages. Joint-only closures must
            // not be labelled as closures at the head or toe of the pile.
            var head = zones.FirstOrDefault(z => z.TopTurns != null)?.TopTurns;
            var toe = zones.FirstOrDefault(z => z.ToeTurns != null)?.ToeTurns;
            var stretches = zones.SelectMany(z => z.SpiralStretches);
            var upper = head ?? stretches.FirstOrDefault(s => s.UpperTurns != null)?.UpperTurns;
            var lower = toe ?? stretches.FirstOrDefault(s => s.LowerTurns != null)?.LowerTurns;

            double end = Right;
            double width = (end - Left) / (lap ? 3 : 2);
            double bottom = lap ? Split : Foot;
            for (int i = 1; i < (lap ? 3 : 2); i++)
                Rule(Left + width * i, Header, Left + width * i, bottom);
            double middle = (Header + bottom) / 2 + 5;
            Caption(Left, Header, "SPIRAL BAR");
            Caption(Left + width, Header, "ELEVATION");
            Stock(Left + width / 2, middle, true, lap);
            Stock(Left + width * 1.5, lap ? middle + 3 : middle - 1, false, lap);

            if (lap)
            {
                double divider = (Left + end) / 2;
                Rule(Left, Split, end, Split);
                Rule(divider, Split, divider, Foot);
                Caption(Left + 2 * width, Header, "LAP IN PLAN");
                Plan(end - width / 2, middle - 5, Math.Min(31, width / 2 - 10));
                Caption(Left, Split, "SPLICE IN CONTACT");
                Contact(Left, divider);
                Caption(divider, Split, "DEVELOPED LAP");
                Developed(divider, end);
            }
            if (upper != null || lower != null)
            {
                Caption(end, Left, "CLOSING TURNS");
                bool pair = upper != null && lower != null;
                double centre = end + RebarXSheet2.ColumnWidthMm / 2;
                if (upper != null) Closing(centre - (pair ? 36 : 0), 87, upper.Turns, true, head != null ? "HEAD TURNS" : "UPPER JOINT");
                if (lower != null) Closing(centre + (pair ? 36 : 0), 87, lower.Turns, false, toe != null ? "TOE TURNS" : "LOWER JOINT");
            }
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

        private void Caption(double left, double top, string text) => Word(left + 5, top + 7.5, text, Heading, LabelAlignment.MiddleLeft);

        private void Rule(double x, double y, double u, double v)
            => _dims.Add(new Polyline(default, new[] { P(x, y), P(u, v) }, false, DetailParts.Leader));

        private void Ink(string view, List<Primitive> strokes)
            => _layers.Add(new Layer("spiral." + view, PileRoles.Spiral, strokes, 2));

        private static StrokeStyle Pen(double width, LineKind kind = LineKind.Solid)
            => new StrokeStyle(PileRoles.Spiral, kind, width, SizeUnit.Paper);

        private void Dot(Point2 point)
            => _dims.Add(new Marker(default, point, MarkerKind.Dot, 1.38, SizeUnit.Paper, PileRoles.Annotation));

        private void Leader(Point2 point, double x, double y)
        {
            Dot(point);
            _dims.Add(new Polyline(default, new[] { point, P(x, y) }, false, DetailParts.Leader));
        }

        // Split at tangencies so each return is one native dashed polyline in elevation.
        // A half turn uses equal angle increments, with exact ends for fractional cuts.
        private void Wind(List<Primitive> bars, double from, double to, Func<double, Point2> project,
                          double weight, bool elevation, Func<double, Point2, bool> hidden = null)
        {
            double at = from;
            double next = (Math.Floor(2 * at + 0.5) + 0.5) / 2;
            while (at < to - 1e-10)
            {
                double stop = Math.Min(next, to);
                bool front = Math.Cos(Math.PI * (at + stop)) > 0;
                var pen = Pen(front ? weight : weight * Helix.BackShare, front || !elevation ? LineKind.Solid : LineKind.Dashed);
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
            double r = lap ? (oblique ? 22 : 22.6) : 36;
            double tilt = oblique ? Math.Atan(Pitch) : 0;
            double depthInTurns = 2 * Math.Tan(tilt) / Pitch;
            double shift = lap ? Offset / 2 : 0;
            Point2 At(double t, int side) => Project(x, y, r, tilt, t, t * Pitch + side * shift);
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
            Wind(bars, -Outer, lap ? HalfLap : Outer, t => At(t, -1), 0.9, !oblique, gap);
            if (lap)
            {
                Wind(bars, -HalfLap, Outer, t => At(t, 1), 0.64, !oblique, gap);
                foreach (int side in new[] { -1, 1 })
                {
                    var edge = At(side * HalfLap, -side);
                    double level = Size.Height - edge.Y;
                    if (side < 0 && !oblique) level += 5;
                    Leader(edge, x + side * (r + 4.2), level);
                    Word(x + side * (r + 7.1), level, side < 0 ? "P" : "Q");
                }
            }
            if (!oblique)
            {
                double a = r + 0.45, top = y - r * (Outer * Pitch + shift);
                _dims.Add(new Dimension(default, P(x - a, top), P(x + a, top), 5,
                          "A", Text, SizeUnit.Paper, null, PileRoles.Annotation));
                _dims.Add(new Dimension(default, At(-3.75, -1), At(-2.75, -1), 4,
                          "B", Text, SizeUnit.Paper, null, PileRoles.Annotation, DimensionTextSide.Below));
                double end = y + r * ((lap ? HalfLap : Outer) * Pitch - shift);
                _dims.Add(new Dimension(default, P(x - r, top), P(x - r, end), -5,
                          "TURNS PER BAR", Text, SizeUnit.Paper, null, PileRoles.Annotation));
                if (!lap)
                    _dims.Add(new Dimension(default, P(x - r, end), P(x + r, end), -5, "CENTRELINE DIAMETER",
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
                new Arc(default, centre, radius, 0, Turn, Pen(0.72)),
                new Arc(default, centre, radius - 1.35, start, 2 * half, Pen(0.64)),
            };
            double reach = radius + 3;
            var axis = new StrokeStyle(PileRoles.Annotation, LineKind.DashDot, 0.25, SizeUnit.Paper);
            _dims.Add(new Polyline(default, new[] { P(x - reach, y), P(x + reach, y) }, false, axis));
            _dims.Add(new Polyline(default, new[] { P(x, y - reach), P(x, y) }, false, axis));
            foreach (int side in new[] { -1, 1 })
            {
                double u = side * Math.Sin(half), v = Math.Cos(half);
                Rule(x, y, x + radius * u, y + radius * v);
                Dot(P(x + radius * u, y + radius * v));
                Word(x + (radius - 7) * u, y + (radius - 7) * v + 4, side < 0 ? "P" : "Q");
            }
            _dims.Add(new Arc(default, centre, 9, start, 2 * half, DetailParts.Leader));
            _dims.Add(new ArcDimension(default, centre, radius, start, 2 * half, 5.5, "ARC IN PLAN", Text,
                                       SizeUnit.Paper, PileRoles.Annotation));
            _dims.Add(new Dimension(default, P(x - radius, y), P(x + radius, y), radius + 7,
                      "CENTRELINE DIAMETER", Text, SizeUnit.Paper, null, PileRoles.Annotation));
            Word(x, y + 5, "\u03B8", 3.25);
            Word(x, y + 14, "LAP ANGLE");
            Ink("plan", curves);
        }

        private void Contact(double left, double right)
        {
            double x = (left + right) / 2, y = Split + 22, radius = (right - left - 14) / 2;
            Point2 At(double t, int side) => Project(x, y, radius, Math.PI / 9, t, Pitch * t + side * Offset / 2);
            var bars = new List<Primitive>();
            Wind(bars, -0.23, HalfLap, t => At(t, -1), 1.6, false);
            Wind(bars, -HalfLap, 0.23, t => At(t, 1), 1.15, false);
            var p = At(-HalfLap, 1);
            var q = At(HalfLap, -1);
            Leader(p, p.X, Foot - 11);
            Leader(q, q.X, Split + 17);
            Word(left + 6, Foot - 7, "P  \u00B7  START OF LOWER BAR", Text, LabelAlignment.MiddleLeft);
            Word(right - 6, Split + 13, "Q  \u00B7  END OF UPPER BAR", Text, LabelAlignment.MiddleRight);
            Ink("contact", bars);
        }

        private void Developed(double left, double right)
        {
            double a = left + 11, b = right - 38, y = Split + 32;
            // Unroll the cylinder without stretching the steel. The slope is
            // the pitch divided by the centreline circumference.
            double rise = (b - a) * Pitch / Turn;
            var p = P(a, y);
            var q = P(b, y + rise);
            var edge = P(b, y);
            var dash = new StrokeStyle(PileRoles.Annotation, LineKind.Dashed, 0.25, SizeUnit.Paper);
            _dims.Add(new Polyline(default, new[] { p, edge, q }, false, dash));
            _dims.Add(new Polyline(default, new[] { P(b - 1.8, y), P(b - 1.8, y + 1.8), P(b, y + 1.8) }, false, DetailParts.Leader));
            Ink("developed", new List<Primitive> { new Polyline(default, new[] { p, q }, false, Pen(0.9)) });
            Dot(p);
            Dot(q);
            Word(a - 3.5, y, "P");
            Word(b - 1.5, y + rise + 4.5, "Q");
            Word((a + b) / 2, y - 4.5, "ARC IN PLAN");
            Word((a + b) / 2, y + rise / 2 + 5, "LAP");
            _dims.Add(new Dimension(default, edge, q, 21, "VERTICAL RISE OVER LAP", Text, SizeUnit.Paper,
                                    P(right - 42, Foot - 7), PileRoles.Annotation));
        }

        private void Closing(double x, double y, double turns, bool head, string title)
        {
            const double r = 27, tilt = Math.PI / 6, run = 1.35;
            // A single bar changes pitch at the end. Its closing part is heavier,
            // with the same exaggerated separation as the pile-end views.
            double flat = 0.9 * SpiralWinding.ApartInBars / r;
            double centre = (turns * flat + (head ? run : -run) * Pitch) / 2;
            Point2 At(double t)
            {
                double u = t + 0.25;
                double closed = Math.Max(0, Math.Min(turns, u));
                double depth = closed * flat + (u - closed) * Pitch - centre;
                return Project(x, y, r, tilt, t, depth);
            }
            var lines = new List<Primitive>();
            double start = -0.25, finish = start + turns;
            Wind(lines, head ? finish : start - run, head ? finish + run : start, At, 0.55, false);
            Wind(lines, start, finish, At, 1.08, false);
            var free = At(head ? start : finish);
            double level = y + (head ? -29 : 29);
            Leader(free, free.X, level);
            double half = (_width?.Invoke(title) ?? title.Length * 0.6) * Text / (2 * Label.CapHeightPerEm);
            Rule(free.X, level, x + Math.Sign(free.X - x) * (half + 1), level);
            Word(x, level, title);
            Ink(head ? "head" : "toe", lines);
        }
    }
}
