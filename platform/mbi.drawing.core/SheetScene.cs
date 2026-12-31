using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using mbi.platform.drawing.pdf;

namespace mbi.platform.drawing
{
    /// <summary>
    /// A <see cref="Sheet"/> flattened into one <see cref="Scene"/> in paper millimetres (#1168), which the canvas draws
    /// unchanged, showing what <see cref="SheetPdf"/> prints: the same viewports, clipping, culling and print weights. One
    /// difference stays until #1271/#1257: a north arrow's head is a Solid polygon, which the canvas washes at 35 %, where the
    /// PDF fills it in full ink.
    /// <list type="bullet">
    /// <item>The scene's world unit is the paper millimetre, x right and y up from the sheet's lower left corner, at an
    /// exaggeration of 1. Every size in it is <see cref="SizeUnit.World"/>, so it grows with the canvas' zoom as paper does.</item>
    /// <item>The first layer is the paper's edge (<see cref="SheetRoles.Paper"/>). Then each viewport's scene layers, in the
    /// sheet's order, each with the id "&lt;viewport index&gt;:&lt;layer id&gt;", its role and its hit priority; a layer
    /// left with no shape is left out.</item>
    /// <item>Every point goes through the viewport's <see cref="PaperTransform.ToPaper"/>; a line, an arc and a fill are
    /// cut to the viewport's rectangle (<see cref="PaperTransform.VisibleWorld"/>) as the PDF page cuts them. A line, an arc
    /// and a fill's outline take <see cref="PrintPalette.PrintedMm"/>, so a designated stroke sized on paper or at scale keeps its
    /// own width (#1518). A hatch's, a dimension's and a symbol's lines take <see cref="PrintPalette.ThinMm"/>.</item>
    /// <item>A label, a dimension, a marker, an image and a symbol are kept whole when any of it may show in the viewport, as
    /// <see cref="Culling"/> culls it, and left out when none can. Unlike the PDF page, a scene has no clip: one that
    /// crosses the viewport's edge reaches past it on screen.</item>
    /// <item>Every shape made from a shape of the sheet keeps its <see cref="EntityRef"/>, so selection and "go to row"
    /// still work; the paper's edge and a hatch's lines carry none.</item>
    /// </list>
    /// </summary>
    public static class SheetScene
    {
        // The paper edge's layer id.
        private const string PaperLayerId = "sheet.paper";

        /// <summary>The scene of a sheet, in paper millimetres. The same sheet gives the same <see cref="Scene.Version"/>.</summary>
        /// <param name="sheet">The sheet.</param>
        /// <exception cref="ArgumentNullException"><paramref name="sheet"/> is null.</exception>
        /// <exception cref="InvalidOperationException">The sheet holds a shape the flatten has no drawing for.</exception>
        public static Scene Of(Sheet sheet)
        {
            if (sheet == null) throw new ArgumentNullException(nameof(sheet));

            Bounds edge = sheet.Size.Paper;
            var layers = new List<Layer>
            {
                new Layer(PaperLayerId, SheetRoles.Paper, new Primitive[]
                {
                    new Polyline(default(EntityRef), new[]
                    {
                        new Point2(edge.MinX, edge.MinY), new Point2(edge.MaxX, edge.MinY),
                        new Point2(edge.MaxX, edge.MaxY), new Point2(edge.MinX, edge.MaxY),
                    }, true, Thin(SheetRoles.Paper)),
                }, 0),
            };

            var version = new StringBuilder("sheet ").Append(R(sheet.Size.Width)).Append('x').Append(R(sheet.Size.Height));
            for (int index = 0; index < sheet.Viewports.Count; index++)
            {
                Viewport viewport = sheet.Viewports[index];
                PaperTransform paper = viewport.Transform;
                Bounds window = paper.VisibleWorld(0), rectangle = viewport.Paper;
                foreach (Layer layer in viewport.Scene.Layers)
                {
                    var drawn = new List<Primitive>();
                    foreach (Primitive primitive in layer.Primitives) Shape(primitive, paper, window, drawn, sheet.Print);
                    if (drawn.Count > 0)
                        layers.Add(new Layer(index.ToString(CultureInfo.InvariantCulture) + ":" + layer.Id, layer.Role, drawn, layer.HitPriority));
                }

                version.Append(';').Append(viewport.Id).Append('=').Append(viewport.Scene.Version)
                       .Append('@').Append(R(rectangle.MinX)).Append(',').Append(R(rectangle.MinY))
                       .Append(',').Append(R(rectangle.MaxX)).Append(',').Append(R(rectangle.MaxY))
                       .Append('/').Append(R(paper.Scale)).Append('/').Append(R(paper.VerticalExaggeration))
                       .Append('/').Append(R(paper.WorldCentre.X)).Append(',').Append(R(paper.WorldCentre.Y));
            }

            return new Scene(new Point2(0, 0), layers, 1, version.ToString());
        }

        private static string R(double value) => value.ToString("R", CultureInfo.InvariantCulture);

        private static StrokeStyle Thin(string role) => new StrokeStyle(role, LineKind.Solid, PrintPalette.ThinMm, SizeUnit.World);

        // A stroke as it prints in `paper`'s viewport: its kind, at its printed width (PrintPalette.PrintedMm) in the sheet's
        // paper millimetres.
        private static StrokeStyle Printed(StrokeStyle stroke, PaperTransform paper, PrintPalette print)
            => new StrokeStyle(stroke.Role, stroke.Kind, print.PrintedMm(stroke, paper), SizeUnit.World);

        private static void Shape(Primitive primitive, PaperTransform paper, Bounds window, List<Primitive> drawn, PrintPalette print)
        {
            switch (primitive)
            {
                case SceneImage image:
                    if (image.Box.Intersects(window)) drawn.Add(new SceneImage(image.Mapped(paper.ToPaper), image.Data));
                    return;
                case Polyline line:
                    Lines(line.Entity, line.Points, line.Closed, Printed(line.Stroke, paper, print), paper, window, drawn);
                    return;
                case Arc arc:
                    Curve(arc, Printed(arc.Stroke, paper, print), paper, window, drawn);
                    return;
                case Polygon area:
                    Area(area, paper, window, drawn, print);
                    return;
                case Label label:
                    if (Shows(label, paper, window)) drawn.Add(Text(label, paper));
                    return;
                case Dimension dimension:
                    if (Shows(dimension, paper, window))
                        Measure(dimension.Parts(paper.View), dimension.Entity, dimension.Role, paper, drawn);
                    return;
                case ArcDimension arcDimension:
                    if (Shows(arcDimension, paper, window))
                        Measure(arcDimension.Parts(paper.View), arcDimension.Entity, arcDimension.Role, paper, drawn);
                    return;
                case Marker marker:
                    if (Shows(marker, paper, window)) drawn.Add(Mark(marker, paper));
                    return;
                case Symbol symbol:
                    if (Shows(symbol, paper, window)) Sign(symbol, paper, drawn);
                    return;
                default:
                    throw new InvalidOperationException("The sheet's scene has no drawing for " + primitive.GetType().Name + ".");
            }
        }

        // Whether any of a label, a dimension, a marker or a symbol may show in the viewport, as SheetPdf.Shows asks.
        private static bool Shows(Primitive primitive, PaperTransform paper, Bounds window)
            => Culling.Grown(primitive, paper.View).Intersects(window);

        // A polyline cut to the viewport, a polyline a piece, kept as SheetPdf.Lines keeps it: closed where the viewport
        // holds a closed one whole, a vertex met twice at the edge kept once, a piece of fewer than two points left out.
        private static void Lines(EntityRef entity, IReadOnlyList<Point2> points, bool closed, StrokeStyle stroke,
                                  PaperTransform paper, Bounds window, List<Primitive> drawn)
        {
            foreach (IReadOnlyList<Point2> piece in Clipping.Polyline(points, closed, window))
            {
                bool whole = closed && piece.Count > 2 && piece[0] == piece[piece.Count - 1];
                IEnumerable<Point2> vertices = whole ? piece.Take(piece.Count - 1) : piece;
                List<Point2> distinct = vertices.Where((p, i) => i == 0 || p != piece[i - 1]).ToList();
                if (distinct.Count >= 2) drawn.Add(new Polyline(entity, distinct.Select(paper.ToPaper).ToList(), whole, stroke));
            }
        }

        // An arc: still an arc where the viewport holds it whole and draws it round; else its chords, cut to the viewport.
        private static void Curve(Arc arc, StrokeStyle stroke, PaperTransform paper, Bounds window, List<Primitive> drawn)
        {
            if (paper.VerticalExaggeration == 1 && window.Contains(arc.Bounds))
            {
                drawn.Add(new Arc(arc.Entity, paper.ToPaper(arc.Centre), paper.PaperLength(arc.Radius, SizeUnit.World),
                                  arc.StartAngle, arc.SweepAngle, stroke));
                return;
            }

            bool full = Math.Abs(arc.SweepAngle) >= 2 * Math.PI;
            IReadOnlyList<Point2> chords = Flattening.Arc(arc.Centre, arc.Radius, arc.StartAngle, arc.SweepAngle, paper.View, window, SheetPdf.ChordToleranceMm);
            // A whole circle's chords end back on its first point: drawn closed without that last point, as SheetPdf.Curve.
            if (full && chords.Count > 3) chords = chords.Take(chords.Count - 1).ToList();
            Lines(arc.Entity, chords, full, stroke, paper, window, drawn);
        }

        // An area: a hatch's thin lines, or a solid fill of its loops cut to the viewport, then each loop's stroke.
        private static void Area(Polygon area, PaperTransform paper, Bounds window, List<Primitive> drawn, PrintPalette print)
        {
            var loops = new List<IReadOnlyList<Point2>> { area.Outer };
            loops.AddRange(area.Holes);
            if (area.FillRole != null && area.Pattern == FillPattern.Hatch45)
            {
                StrokeStyle thin = Thin(area.FillRole);
                foreach ((Point2 From, Point2 To) line in Hatching.Lines(area, paper.View, window))
                    drawn.Add(new Polyline(default(EntityRef), new[] { paper.ToPaper(line.From), paper.ToPaper(line.To) }, false, thin));
            }
            else if (area.FillRole != null)
            {
                List<IReadOnlyList<Point2>> inside = window.Contains(area.Bounds)
                    ? loops
                    : loops.Select(loop => Clipping.Loop(loop, window)).Where(loop => loop.Count >= 3).ToList();
                if (inside.Count > 0)
                {
                    List<IReadOnlyList<Point2>> onPaper = inside.Select(loop => (IReadOnlyList<Point2>)loop.Select(paper.ToPaper).ToList()).ToList();
                    drawn.Add(new Polygon(area.Entity, onPaper[0], onPaper.Skip(1).ToList(), area.FillRole, null, area.Pattern));
                }
            }

            if (area.Stroke.HasValue)
            {
                StrokeStyle stroke = Printed(area.Stroke.Value, paper, print);
                foreach (IReadOnlyList<Point2> loop in loops) Lines(area.Entity, loop, true, stroke, paper, window, drawn);
            }
        }

        // A dimension, straight or an arc's: the parts the screen draws, laid out on the viewport's paper view, its lines
        // thin and unclipped. An arc among them is drawn as any arc is, with the dimension's thin stroke (#1328 part a2),
        // and whole as its lines are: its own rectangle is the window it is drawn in, which holds it always. So it stays
        // an arc at no exaggeration and its chords are not cut under one, and never stops at the viewport's frame with
        // its tick and its extension line reaching past it (#1338 gate, round 1).
        private static void Measure(IReadOnlyList<Primitive> parts, EntityRef entity, string role, PaperTransform paper,
                                    List<Primitive> drawn)
        {
            StrokeStyle thin = Thin(role);
            foreach (Primitive part in parts)
            {
                if (part is Label label)
                    drawn.Add(Text(label, paper));
                else if (part is Polyline line)
                    drawn.Add(new Polyline(entity, line.Points.Select(paper.ToPaper).ToList(), line.Closed, thin));
                else if (part is Arc arc)
                    Curve(arc, thin, paper, arc.Bounds, drawn);
            }
        }

        // A label at its anchor on paper, its size and its offset in millimetres and its direction steepened by the
        // exaggeration. An offset can be under 0, which PaperLength refuses: it is taken by the length of one unit.
        private static Label Text(Label label, PaperTransform paper)
        {
            double unit = paper.PaperLength(1, label.Unit);
            return new Label(label.Entity, paper.ToPaper(label.Anchor), label.Text, paper.PaperLength(label.Size, label.Unit), SizeUnit.World,
                             label.Alignment, paper.ToPaperAngle(label.Angle), label.Role, label.Halo, label.OffsetAcross * unit, label.OffsetUp * unit).WithBold(label.Bold);
        }

        private static Marker Mark(Marker marker, PaperTransform paper)
            => new Marker(marker.Entity, paper.ToPaper(marker.Point), marker.Kind, paper.PaperLength(marker.Size, marker.Unit), SizeUnit.World, marker.Role);

        // A symbol from the proportions SheetPdf.Sign draws it with, y up: a north arrow's filled head and its N, or a scale
        // bar's line, end ticks and length in metres. Both writers and this flatten move to one shared layout in #1257.
        private static void Sign(Symbol symbol, PaperTransform paper, List<Primitive> drawn)
        {
            Point2 at = paper.ToPaper(symbol.Anchor);
            double s = paper.PaperLength(symbol.Size, SizeUnit.Device), x = at.X, y = at.Y;
            EntityRef entity = symbol.Entity;
            if (symbol.Kind == SymbolKind.NorthArrow)
            {
                drawn.Add(new Polygon(entity, new[]
                {
                    new Point2(x, y + s / 2), new Point2(x + s / 4, y - s / 2), new Point2(x, y - s / 4), new Point2(x - s / 4, y - s / 2),
                }, null, SheetRoles.Symbol, null, FillPattern.Solid));
                drawn.Add(new Label(entity, new Point2(x, y + s / 2), "N", s * 0.4 * Label.CapHeightPerEm, SizeUnit.World, LabelAlignment.BottomCentre, 0, SheetRoles.Symbol));
                return;
            }

            if (symbol.Kind != SymbolKind.ScaleBar)
                throw new InvalidOperationException("The sheet's scene has no drawing for the symbol " + symbol.Kind + ".");
            double tick = s / 6;
            StrokeStyle thin = Thin(SheetRoles.Symbol);
            drawn.Add(new Polyline(entity, new[] { new Point2(x, y), new Point2(x + s, y) }, false, thin));
            drawn.Add(new Polyline(entity, new[] { new Point2(x, y - tick), new Point2(x, y + tick) }, false, thin));
            drawn.Add(new Polyline(entity, new[] { new Point2(x + s, y - tick), new Point2(x + s, y + tick) }, false, thin));
            drawn.Add(new Label(entity, new Point2(x + s / 2, y + s / 6), SymbolLayout.ScaleBarText(paper.View, s), s / 3 * Label.CapHeightPerEm, SizeUnit.World,
                                LabelAlignment.BottomCentre, 0, SheetRoles.Symbol));
        }
    }
}
