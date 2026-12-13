using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;

namespace Platform.Tests.Drawing
{
    /// <summary>
    /// One shape of each kind of primitive, so every consumer is tested with every kind (#338 item 2), and how far each is
    /// drawn past its geometry by the drawing rules: half a stroke's width (round joins, flat caps), a marker's half size
    /// and half its one-DIP outline, a label's glyphs, a symbol's size. A size in metres keeps its shape under a vertical
    /// exaggeration. These distances come from the rules, not from <c>DeviceReach</c>, so the culling tests can hold the
    /// reach to them.
    /// </summary>
    internal static class KindSamples
    {
        /// <summary>One shape of each kind, sized in <paramref name="unit"/> where the kind takes a unit, near <paramref name="at"/>.</summary>
        public static IReadOnlyList<Primitive> All(SizeUnit unit, Point2 at)
        {
            var stroke = new StrokeStyle("drawing.structure", LineKind.Solid, Pick(unit, 6, 1.5, 0.2), unit);
            Point2 P(double dx, double dy) => new Point2(at.X + dx, at.Y + dy);
            return new Primitive[]
            {
                new Polyline(Entity("polyline"), new[] { P(0, 0), P(3, 1), P(1, 4) }, false, stroke),
                new Polygon(Entity("polygon"), new[] { P(0, 0), P(2, 0), P(2, 2) }, null, "drawing.concrete", stroke),
                new Arc(Entity("arc"), P(0, 0), 1.5, 0.3, 4, stroke),
                new Marker(Entity("marker"), P(0, 0), MarkerKind.Ring, Pick(unit, 16, 4, 0.6), unit, "drawing.bar"),
                new Label(Entity("label"), P(0, 0), "P1\n20T25", Pick(unit, 14, 3.5, 0.4), unit, LabelAlignment.BottomLeft, 0.5, "drawing.annotation"),
                new Symbol(Entity("symbol"), SymbolKind.NorthArrow, P(0, 0), 24),
            };
        }

        /// <summary>
        /// How far, in device pixels, the shape is drawn past its geometry: past its points for a line, an area or an arc,
        /// past its anchor for the rest.
        /// </summary>
        public static double Drawn(Primitive primitive, ViewTransform view)
        {
            switch (primitive)
            {
                case Polyline line:
                    return Pixels(line.Stroke.Width, line.Stroke.Unit, view) / 2;
                case Polygon area:
                    return area.Stroke.HasValue ? Pixels(area.Stroke.Value.Width, area.Stroke.Value.Unit, view) / 2 : 0;
                case Arc arc:
                    return Pixels(arc.Stroke.Width, arc.Stroke.Unit, view) / 2;
                case Marker marker:
                    return Pixels(marker.Size, marker.Unit, view) / 2 + view.Dpi / 96 / 2;
                case Label label:
                    // Glyphs a little wider than common text (1.36 em at most, #331 issuecomment-7671385060), lines 1.33 em apart.
                    string[] lines = label.Text.Split('\n');
                    double em = Pixels(label.Size, label.Unit, view);
                    double width = lines.Max(line => line.Length) * 1.36 * em, height = lines.Length * 1.33 * em;
                    return Math.Sqrt(width * width + height * height);
                case Symbol symbol:
                    return symbol.Size * view.Dpi / 96;
                default:
                    throw new InvalidOperationException("No drawing rule for " + primitive.GetType().Name + ".");
            }
        }

        /// <summary>The geometry the drawn distance is measured from: the points' rectangle, or the anchor.</summary>
        public static Bounds Geometry(Primitive primitive)
        {
            switch (primitive)
            {
                case Polyline _:
                case Polygon _:
                case Arc _:
                    return primitive.Bounds;
                case Marker marker:
                    return Bounds.Of(marker.Point);
                case Label label:
                    return Bounds.Of(label.Anchor);
                case Symbol symbol:
                    return Bounds.Of(symbol.Anchor);
                default:
                    throw new InvalidOperationException("No geometry for " + primitive.GetType().Name + ".");
            }
        }

        /// <summary>A size on the device, from design-shell.md 8.2's three rules; metres at the scale across, keeping shape.</summary>
        public static double Pixels(double size, SizeUnit unit, ViewTransform view) =>
            unit == SizeUnit.Device ? size * view.Dpi / 96 : unit == SizeUnit.Paper ? size * view.Dpi / 25.4 : size * view.Scale;

        private static double Pick(SizeUnit unit, double device, double paper, double world) =>
            unit == SizeUnit.Device ? device : unit == SizeUnit.Paper ? paper : world;

        private static EntityRef Entity(string key) => new EntityRef("sample", key);
    }
}
