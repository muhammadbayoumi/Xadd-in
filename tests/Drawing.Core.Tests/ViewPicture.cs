using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text;
using mbi.platform.drawing;

namespace Platform.Tests.Drawing
{
    /// <summary>
    /// Draws a scene through a view as the canvas will (design-shell.md 8.2): each layer culled, arcs flattened, lines and
    /// areas clipped in the scene to the view grown by a margin, and only then converted to device pixels. A stand-in
    /// renderer for the tests only, so the pictures in the pull request show part 2's pieces at work. The device is the
    /// white rectangle framed in black; the dashed one around it is the margin the shapes are cut at, so every cut end
    /// lies in the grey band, where the canvas never draws.
    /// </summary>
    internal static class ViewPicture
    {
        private const double Pad = 40;              // picture pixels around the device, wider than any margin drawn here
        private const double Tolerance = 0.25;      // device pixels a chord may stray from its arc
        private const double CaptionLine = 16;
        private const double CaptionCharacter = 7.2;
        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        public static string Draw(Scene scene, ViewTransform view, double marginPixels, string caption)
        {
            Bounds window = view.VisibleWorld(marginPixels);
            var body = new StringBuilder();
            int drawn = 0, skipped = 0, chords = 0;
            foreach (Layer layer in scene.Layers)
            {
                IReadOnlyList<Primitive> visible = Culling.Visible(layer, view, marginPixels);
                drawn += visible.Count;
                skipped += layer.Primitives.Count - visible.Count;
                body.Append("<g data-layer=\"").Append(SvgPicture.Escape(layer.Id)).Append("\">\n");
                foreach (Primitive primitive in visible)
                {
                    chords += Shape(body, view, window, primitive);
                }

                body.Append("</g>\n");
            }

            double width = view.Device.Width + 2 * Pad;
            int perLine = (int)((width - 16) / CaptionCharacter);
            string facts = "scale " + SvgPicture.N(view.Scale) + " px/m, exaggeration " + SvgPicture.M(view.VerticalExaggeration)
                           + ", centre (" + SvgPicture.M(view.WorldCentre.X) + ", " + SvgPicture.M(view.WorldCentre.Y) + ") m from the origin ("
                           + SvgPicture.M(scene.LocalOrigin.X) + ", " + SvgPicture.M(scene.LocalOrigin.Y) + "); margin "
                           + SvgPicture.N(marginPixels) + " px; " + drawn + " shapes drawn, " + skipped + " culled; arcs as "
                           + chords + " chords";
            List<string> captionLines = SvgPicture.Wrap(caption, perLine), factLines = SvgPicture.Wrap(facts, perLine);
            double height = Math.Ceiling(view.Device.Height + 2 * Pad + 6 + (captionLines.Count + factLines.Count) * CaptionLine);

            var svg = new StringBuilder();
            svg.Append("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"").Append(SvgPicture.N(width)).Append("\" height=\"")
               .Append(SvgPicture.N(height)).Append("\" viewBox=\"0 0 ").Append(SvgPicture.N(width)).Append(' ').Append(SvgPicture.N(height))
               .Append("\" font-family=\"monospace\">\n");
            svg.Append("<title>").Append(SvgPicture.Escape(caption)).Append("</title>\n");
            svg.Append("<rect width=\"100%\" height=\"100%\" fill=\"#ececec\"/>\n");
            svg.Append("<rect x=\"").Append(SvgPicture.N(Pad)).Append("\" y=\"").Append(SvgPicture.N(Pad)).Append("\" width=\"")
               .Append(view.Device.Width.ToString(Invariant)).Append("\" height=\"").Append(view.Device.Height.ToString(Invariant))
               .Append("\" fill=\"#ffffff\"/>\n");
            svg.Append("<g transform=\"translate(").Append(SvgPicture.N(Pad)).Append(' ').Append(SvgPicture.N(Pad)).Append(")\">\n")
               .Append(body).Append("</g>\n");
            svg.Append("<rect x=\"").Append(SvgPicture.N(Pad)).Append("\" y=\"").Append(SvgPicture.N(Pad)).Append("\" width=\"")
               .Append(view.Device.Width.ToString(Invariant)).Append("\" height=\"").Append(view.Device.Height.ToString(Invariant))
               .Append("\" fill=\"none\" stroke=\"#2b2b2b\" stroke-width=\"1\"/>\n");
            svg.Append("<rect x=\"").Append(SvgPicture.N(Pad - marginPixels)).Append("\" y=\"").Append(SvgPicture.N(Pad - marginPixels))
               .Append("\" width=\"").Append(SvgPicture.N(view.Device.Width + 2 * marginPixels)).Append("\" height=\"")
               .Append(SvgPicture.N(view.Device.Height + 2 * marginPixels))
               .Append("\" fill=\"none\" stroke=\"#9a9a9a\" stroke-width=\"0.75\" stroke-dasharray=\"3 2\"/>\n");
            double baseline = view.Device.Height + 2 * Pad + 6;
            foreach (string line in captionLines)
            {
                svg.Append("<text x=\"8\" y=\"").Append(SvgPicture.N(baseline)).Append("\" font-size=\"12\" fill=\"#2b2b2b\">")
                   .Append(SvgPicture.Escape(line)).Append("</text>\n");
                baseline += CaptionLine;
            }

            foreach (string line in factLines)
            {
                svg.Append("<text x=\"8\" y=\"").Append(SvgPicture.N(baseline)).Append("\" font-size=\"11\" fill=\"#6b6b6b\">")
                   .Append(SvgPicture.Escape(line)).Append("</text>\n");
                baseline += CaptionLine;
            }

            svg.Append("</svg>\n");
            return svg.ToString();
        }

        /// <summary>Draws one shape; the count of points its arcs were flattened to.</summary>
        private static int Shape(StringBuilder svg, ViewTransform view, Bounds window, Primitive primitive)
        {
            switch (primitive)
            {
                case Polyline line:
                    foreach (IReadOnlyList<Point2> piece in Clipping.Polyline(line.Points, line.Closed, window))
                    {
                        Piece(svg, view, piece, line.Stroke, primitive);
                    }

                    return 0;
                case Polygon area:
                    List<IReadOnlyList<Point2>> loops = new[] { area.Outer }.Concat(area.Holes)
                        .Select(loop => Clipping.Loop(loop, window)).Where(loop => loop.Count > 0).ToList();
                    if (loops.Count == 0)
                    {
                        return 0;
                    }

                    // A hatch's pattern is defined before the path that fills with it (#141 phase 2), in device pixels here.
                    string hatch = area.Pattern == FillPattern.Hatch45
                        ? SvgPicture.HatchFill(svg, area.FillRole, view.DeviceLength(Polygon.HatchSpacingDip, SizeUnit.Device),
                                               view.DeviceLength(Polygon.HatchWidthDip, SizeUnit.Device))
                        : null;
                    svg.Append("<path d=\"");
                    foreach (IReadOnlyList<Point2> loop in loops)
                    {
                        svg.Append('M').Append(Points(view, loop)).Append('Z');
                    }

                    svg.Append("\" fill-rule=\"evenodd\"").Append(hatch ?? (area.FillRole == null
                        ? " fill=\"none\""
                        : " fill=\"" + SvgPicture.Colour(area.FillRole) + "\" fill-opacity=\"" + SvgPicture.N(area.Opacity) + "\""));
                    if (area.Stroke.HasValue)
                    {
                        SvgPicture.StrokeOf(svg, view.DeviceLength(area.Stroke.Value.Width, area.Stroke.Value.Unit), area.Stroke.Value);
                    }

                    SvgPicture.Tail(svg, primitive);
                    return 0;
                case Arc arc:
                    IReadOnlyList<Point2> points = Flattening.Arc(arc.Centre, arc.Radius, arc.StartAngle, arc.SweepAngle, view, window, Tolerance);
                    foreach (IReadOnlyList<Point2> piece in Clipping.Polyline(points, false, window))
                    {
                        Piece(svg, view, piece, arc.Stroke, primitive);
                    }

                    return points.Count - 1;
                case Marker marker when marker.Unit == SizeUnit.World:
                    return WorldMarker(svg, view, window, marker);
                case SceneImage image:
                    PointF corner = view.ToDevice(new Point2(image.Box.MinX, image.Box.MaxY));
                    SvgPicture.ImageAt(svg, image, corner.X, corner.Y, image.Box.Width * view.Scale, image.Box.Height * view.ScaleUp);
                    SvgPicture.Tail(svg, image);
                    return 0;
                case Marker marker:
                    PointF at = view.ToDevice(marker.Point);
                    SvgPicture.MarkerAt(svg, at.X, at.Y, view.DeviceLength(marker.Size, marker.Unit) / 2,
                        view.DeviceLength(Marker.OutlineWidth, SizeUnit.Device), marker);
                    SvgPicture.Tail(svg, primitive);
                    return 0;
                case Label label:
                    PointF anchor = view.ToDevice(label.Anchor);
                    SvgPicture.TextAt(svg, anchor.X, anchor.Y, view.DeviceLength(label.Em, label.Unit),
                        view.ToDeviceAngle(label.Angle) * 180 / Math.PI, label, view.DeviceLength(2 * Label.HaloDip, SizeUnit.Device));
                    return 0;
                case Symbol symbol:
                    PointF place = view.ToDevice(symbol.Anchor);
                    double size = view.DeviceLength(symbol.Size, SizeUnit.Device);
                    SvgPicture.SymbolAt(svg, place.X, place.Y, size, view.DeviceToWorldLength(size), symbol);
                    return 0;
                case Dimension dimension: return dimension.Parts(view).Sum(part => Shape(svg, view, window, part));
                case ArcDimension arcDimension: return arcDimension.Parts(view).Sum(part => Shape(svg, view, window, part));
                default:
                    throw new InvalidOperationException("No picture for " + primitive.GetType().Name + ".");
            }
        }

        /// <summary>
        /// A marker sized in metres, which keeps its shape under the vertical exaggeration (#141 part 2, decision 2), and
        /// which a deep zoom can make far larger than the device: its circle flattened and its lines clipped like any other,
        /// so no device number grows with the zoom.
        /// </summary>
        private static int WorldMarker(StringBuilder svg, ViewTransform view, Bounds window, Marker marker)
        {
            double r = marker.Size / 2, ve = view.VerticalExaggeration;
            var outline = new StrokeStyle(marker.Role, LineKind.Solid, Marker.OutlineWidth, SizeUnit.Device);
            if (marker.Kind == MarkerKind.Cross)
            {
                // Sized in metres, the cross is as tall on the device as it is wide: its upright arm is r / ve each way.
                foreach (Point2[] line in new[]
                {
                    new[] { new Point2(marker.Point.X - r, marker.Point.Y), new Point2(marker.Point.X + r, marker.Point.Y) },
                    new[] { new Point2(marker.Point.X, marker.Point.Y - r / ve), new Point2(marker.Point.X, marker.Point.Y + r / ve) },
                })
                {
                    foreach (IReadOnlyList<Point2> piece in Clipping.Polyline(line, false, window))
                    {
                        Piece(svg, view, piece, outline, marker);
                    }
                }

                return 0;
            }

            IReadOnlyList<Point2> circle = Flattening.Round(marker.Point, r, view, window, Tolerance);
            if (marker.Kind == MarkerKind.Ring)
            {
                foreach (IReadOnlyList<Point2> piece in Clipping.Polyline(circle, false, window))
                {
                    Piece(svg, view, piece, outline, marker);
                }

                return circle.Count - 1;
            }

            IReadOnlyList<Point2> disc = Clipping.Loop(circle.Take(circle.Count - 1).ToList(), window);
            if (disc.Count > 0)
            {
                svg.Append("<path d=\"M").Append(Points(view, disc)).Append("Z\" fill=\"").Append(SvgPicture.Colour(marker.Role))
                   .Append("\" data-role=\"").Append(SvgPicture.Escape(marker.Role)).Append('"');
                SvgPicture.Tail(svg, marker);
            }

            return circle.Count - 1;
        }

        /// <summary>A clipped piece: closed when it ends where it began (Clipping.Polyline), open otherwise.</summary>
        private static void Piece(StringBuilder svg, ViewTransform view, IReadOnlyList<Point2> piece, StrokeStyle stroke, Primitive primitive)
        {
            bool closed = piece.Count > 2 && piece[0] == piece[piece.Count - 1];
            IReadOnlyList<Point2> drawn = closed ? piece.Take(piece.Count - 1).ToList() : piece;
            svg.Append(closed ? "<polygon" : "<polyline").Append(" points=\"").Append(Points(view, drawn)).Append("\" fill=\"none\"");
            SvgPicture.StrokeOf(svg, view.DeviceLength(stroke.Width, stroke.Unit), stroke);
            SvgPicture.Tail(svg, primitive);
        }

        private static string Points(ViewTransform view, IReadOnlyList<Point2> points) =>
            string.Join(" ", points.Select(p =>
            {
                PointF d = view.ToDevice(p);
                return SvgPicture.N(d.X) + "," + SvgPicture.N(d.Y);
            }));
    }
}
