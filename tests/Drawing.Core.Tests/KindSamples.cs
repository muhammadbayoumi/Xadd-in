using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using mbi.platform;
using mbi.platform.drawing;

namespace Platform.Tests.Drawing
{
    /// <summary>
    /// One shape of each kind of primitive, so every consumer is tested with every kind (#338 item 2), and how far each is
    /// drawn past its geometry by the drawing rules: half a stroke's width (round joins, flat caps), a marker's half size
    /// and half its one-DIP outline, a label's glyphs and its halo's band, a symbol's drawing, measured from
    /// <see cref="SvgPicture.SymbolAt"/>. A size in metres keeps its shape under a vertical exaggeration. These distances
    /// come from the rules, not from <c>DeviceReach</c>, so the culling tests can hold the reach to them.
    /// </summary>
    internal static class KindSamples
    {
        // PNG with one uncompressed deflate block, independent of the writer.
        internal static byte[] Png(int w, int h, int type = 6, int depth = 8, int interlace = 0, int filter = 0,
                                  int block = 1, bool key = false, byte[][] filteredRows = null)
        {
            var bytes = new List<byte> { 137, 80, 78, 71, 13, 10, 26, 10 };
            byte[] Big(uint n) => new[] { (byte)(n >> 24), (byte)(n >> 16), (byte)(n >> 8), (byte)n };
            void Chunk(string name, params byte[] data)
            {
                bytes.AddRange(Big((uint)data.Length));
                uint crc = uint.MaxValue;
                foreach (byte b in Encoding.ASCII.GetBytes(name).Concat(data))
                {
                    bytes.Add(b);
                    crc ^= b;
                    for (int k = 0; k < 8; k++) crc = (crc >> 1) ^ ((crc & 1) == 0 ? 0 : 0xedb88320u);
                }
                bytes.AddRange(Big(~crc));
            }
            Chunk("IHDR", Big((uint)w).Concat(Big((uint)h)).Concat(new byte[] { (byte)depth, (byte)type, 0, 0, (byte)interlace }).ToArray());
            if (type == 3)
            {
                Chunk("PLTE", 12, 100, 130, 247, 133, 36);
                Chunk("tRNS", 0, 180);
            }
            if (key) Chunk("tRNS", 0, 247, 0, 133, 0, 36);
            var raw = new List<byte>();
            for (int y = 0; y < h; y++)
            {
                raw.Add((byte)filter);
                if (filteredRows != null)
                {
                    raw.AddRange(filteredRows[y]);
                    continue;
                }
                for (int x = 0; x < w; x++)
                {
                    bool stripe = (x + y) % 14 < 5;
                    byte[] pixel = type == 3 ? new byte[] { (byte)(x % 2) }
                        : stripe ? new byte[] { 247, 133, 36, 255 } : new byte[] { 12, 100, 130, 180 };
                    foreach (byte sample in pixel.Take(new[] { 1, 0, 3, 1, 2, 0, 4 }[type]))
                        for (int i = 0; i < depth / 8; i++) raw.Add(sample);
                }
            }
            int n = raw.Count;
            uint a = 1, b = 0;
            foreach (byte v in raw) { a = (a + v) % 65521; b = (b + a) % 65521; }
            Chunk("IDAT", new byte[] { 120, 1, (byte)block, (byte)n, (byte)(n >> 8), (byte)~n, (byte)(~n >> 8) }
                .Concat(raw).Concat(Big((b << 16) | a)).ToArray());
            Chunk("IEND");
            return bytes.ToArray();
        }

        /// <summary>One shape of each kind, sized in <paramref name="unit"/> where the kind takes a unit, near <paramref name="at"/>.</summary>
        public static IReadOnlyList<Primitive> All(SizeUnit unit, Point2 at)
        {
            var stroke = new StrokeStyle("drawing.structure", LineKind.Solid, Pick(unit, 6, 1.5, 0.2), unit);
            Point2 P(double dx, double dy) => new Point2(at.X + dx, at.Y + dy);
            return new Primitive[]
            {
                new SceneImage(new Bounds(at.X, at.Y, at.X + 2, at.Y + 1), new ImageData(Png(2, 1))),
                new Polyline(Entity("polyline"), new[] { P(0, 0), P(3, 1), P(1, 4) }, false, stroke),
                new Polygon(Entity("polygon"), new[] { P(0, 0), P(2, 0), P(2, 2) }, null, "drawing.concrete", stroke),
                // The same kind with its fill hatched (#141 phase 2): it is drawn inside the area, so it reaches no further.
                new Polygon(Entity("hatch"), new[] { P(0, 0), P(2, 0), P(2, 2) }, null, "drawing.lap", stroke, FillPattern.Hatch45),
                new Arc(Entity("arc"), P(0, 0), 1.5, 0.3, 4, stroke),
                new Marker(Entity("marker"), P(0, 0), MarkerKind.Ring, Pick(unit, 16, 4, 0.6), unit, "drawing.bar"),
                new Marker(Entity("dot"), P(0, 0), MarkerKind.Dot, Pick(unit, 16, 4, 0.6), unit, "drawing.bar"),
                new Marker(Entity("cross"), P(0, 0), MarkerKind.Cross, Pick(unit, 16, 4, 0.6), unit, "drawing.bar"),
                new Label(Entity("label"), P(0, 0), "P1\n20T25", Pick(unit, 14, 3.5, 0.4) * Label.CapHeightPerEm, unit, LabelAlignment.BottomLeft, 0.5, "drawing.annotation"),
                // Its box lies above its anchor: PickTests probes each label straight down from its anchor, and from the
                // middle of a centred label's box that probe never leaves the box.
                new Label(Entity("halo-label"), P(0, 0), "A", Pick(unit, 14, 3.5, 0.4) * Label.CapHeightPerEm, unit, LabelAlignment.BottomCentre, 0, "drawing.annotation", true),
                new Symbol(Entity("symbol"), SymbolKind.NorthArrow, P(0, 0), 24),
                new Symbol(Entity("scale-bar"), SymbolKind.ScaleBar, P(0, 0), 24),
                // A dimension (#141 phase 2): the distance from (0, 0) to (2, 0) on a line half a metre below it, its
                // text on the line; and one a tenth of a metre long, whose text hangs half a metre up over a leader.
                new Dimension(Entity("dimension"), P(0, 0), P(2, 0), -0.5, "2000", Pick(unit, 12, 3, 0.4), unit, null, "drawing.annotation"),
                new Dimension(Entity("dimension-away"), P(0, 0), P(0.1, 0), 0, "75", Pick(unit, 12, 3, 0.4), unit, P(0.05, 0.5), "drawing.annotation"),
                // An arc dimension (#1328 part a2): the length of an arc of a metre's radius turning π/3, its dimension
                // arc 0.4 m outside it and its text outside that, at the arc's middle.
                new ArcDimension(Entity("arc-dimension"), P(0, 0), 1, -Math.PI / 6, Math.PI / 3, 0.4, "LAP = 600", Pick(unit, 12, 3, 0.4), unit, "drawing.annotation"),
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
                case SceneImage _: return 0; // The sample fills its box at 1 and stays inside it at any exaggeration.
                case Polyline line:
                    return Pixels(line.Stroke.Width, line.Stroke.Unit, view) / 2;
                case Polygon area:
                    return area.Stroke.HasValue ? Pixels(area.Stroke.Value.Width, area.Stroke.Value.Unit, view) / 2 : 0;
                case Arc arc:
                    return Pixels(arc.Stroke.Width, arc.Stroke.Unit, view) / 2;
                case Marker marker:
                    return Pixels(marker.Size, marker.Unit, view) / 2 + view.Dpi / 96 / 2;
                case Label label:
                    // Glyphs a little wider than common text (1.36 em at most, #331 issuecomment-7671385060), lines 1.33 em
                    // apart, and a halo's band, 2 DIP, round them (#141 phase 2).
                    string[] lines = label.Text.Split('\n');
                    double em = Pixels(label.Em, label.Unit, view);
                    double width = lines.Max(line => line.Length) * 1.36 * em, height = lines.Length * 1.33 * em;
                    return Math.Sqrt(width * width + height * height) + (label.Halo ? Pixels(Label.HaloDip, SizeUnit.Device, view) : 0);
                case Symbol symbol:
                    // Measured from the drawing itself, as no rule bounds it, so a letter, tick or label drawn past the
                    // size is seen here.
                    return SymbolDrawn(symbol, view);
                case Dimension dimension:
                    // Its lines and ticks reach 6.5 DIP past its points: an extension line's 6 past the dimension line
                    // and half its 1 DIP; a tick 4 x sqrt(2) and half its 1.6, which is 6.46. Its text follows the
                    // label's rule, and its halo's band is always there (#141 phase 2), from an anchor among those points.
                    string[] text = dimension.Text.Split('\n');
                    double size = Pixels(dimension.Size / Label.CapHeightPerEm, dimension.Unit, view);
                    double across = text.Max(line => line.Length) * 1.36 * size, up = text.Length * 1.33 * size;
                    return Math.Max(Pixels(6.5, SizeUnit.Device, view),
                                    Math.Sqrt(across * across + up * up) + Pixels(Label.HaloDip, SizeUnit.Device, view));
                case ArcDimension arcDimension:
                    // The dimension's rule (#141 phase 2), its text's term with the anchor's lift too: it stands
                    // Label.HaloDip off the dimension arc's middle, which lies in the bounds (#1328 part a2).
                    string[] words = arcDimension.Text.Split('\n');
                    double font = Pixels(arcDimension.Size / Label.CapHeightPerEm, arcDimension.Unit, view);
                    double wide = words.Max(line => line.Length) * 1.36 * font, tall = words.Length * 1.33 * font;
                    return Math.Max(Pixels(6.5, SizeUnit.Device, view),
                                    Math.Sqrt(wide * wide + tall * tall) + 2 * Pixels(Label.HaloDip, SizeUnit.Device, view));
                default:
                    throw new InvalidOperationException("No drawing rule for " + primitive.GetType().Name + ".");
            }
        }

        /// <summary>
        /// How far the symbol draws from its anchor along either axis, in device pixels: the largest of what
        /// <see cref="SvgPicture.SymbolAt"/> writes for it at (0, 0). A path counts every pair of its <c>d</c>, each
        /// coordinate's absolute value grown by half the stroke's width when it has one. A text counts |x - w / 2|,
        /// |x + w / 2|, |y - f| and |y + 0.3 f|, with x and y its anchor, f its font size and w its textLength.
        /// </summary>
        private static double SymbolDrawn(Symbol symbol, ViewTransform view)
        {
            var svg = new StringBuilder();
            SvgPicture.SymbolAt(svg, 0, 0, symbol.Size * view.Dpi / 96, 1, symbol);

            double reach = 0;
            foreach (Match element in Regex.Matches(svg.ToString(), @"<(path|text)\b[^>]*>"))
            {
                Dictionary<string, string> attributes = Attributes(element.Value);
                if (element.Groups[1].Value == "path")
                {
                    double[] d = Numbers(attributes["d"]);
                    if (d.Length == 0 || d.Length % 2 != 0)
                        throw new InvalidOperationException("Expected coordinate pairs in path d: " + attributes["d"]);
                    double half = attributes.ContainsKey("stroke-width") ? Numbers(attributes["stroke-width"])[0] / 2 : 0;
                    for (int i = 0; i < d.Length; i += 2)
                        reach = Math.Max(reach, Math.Max(Math.Abs(d[i]), Math.Abs(d[i + 1])) + half);
                }
                else
                {
                    double x = Numbers(attributes["x"])[0], y = Numbers(attributes["y"])[0];
                    double f = Numbers(attributes["font-size"])[0], w = Numbers(attributes["textLength"])[0];
                    reach = Math.Max(reach, Math.Max(Math.Abs(x - w / 2), Math.Abs(x + w / 2)));
                    reach = Math.Max(reach, Math.Max(Math.Abs(y - f), Math.Abs(y + 0.3 * f)));
                }
            }

            if (reach == 0)
                throw new InvalidOperationException("SymbolAt drew nothing for " + symbol.Kind + ".");
            return reach;
        }

        private static Dictionary<string, string> Attributes(string element)
        {
            var attributes = new Dictionary<string, string>();
            foreach (Match attribute in Regex.Matches(element, @"([\w-]+)=""([^""]*)"""))
                attributes[attribute.Groups[1].Value] = attribute.Groups[2].Value;
            return attributes;
        }

        private static double[] Numbers(string value) => Regex.Matches(value, @"-?\d+(\.\d+)?")
            .Cast<Match>().Select(m => double.Parse(m.Value, CultureInfo.InvariantCulture)).ToArray();

        /// <summary>The geometry the drawn distance is measured from: the points' rectangle, or the anchor.</summary>
        public static Bounds Geometry(Primitive primitive)
        {
            switch (primitive)
            {
                case SceneImage _:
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
                case Dimension dimension:
                    // Its two ends by hand: from and to moved by the offset along the unit normal to the left of
                    // from -> to. Not through DimensionLayout, which is what the dimension is held to.
                    double dx = dimension.To.X - dimension.From.X, dy = dimension.To.Y - dimension.From.Y;
                    double leftX = -dy / Math.Sqrt(dx * dx + dy * dy), leftUp = dx / Math.Sqrt(dx * dx + dy * dy);
                    var points = new List<Point2>
                    {
                        dimension.From, dimension.To,
                        new Point2(dimension.From.X + dimension.Offset * leftX, dimension.From.Y + dimension.Offset * leftUp),
                        new Point2(dimension.To.X + dimension.Offset * leftX, dimension.To.Y + dimension.Offset * leftUp),
                    };
                    if (dimension.TextAt.HasValue) points.Add(dimension.TextAt.Value);
                    return Bounds.Of(points);
                case ArcDimension arcDimension:
                    // Its two arcs by hand, not through ArcDimension or Arc.BoundsOf: the rectangle of points along each,
                    // its ends and the quadrant point it passes among them. Sized in metres, its text's box joins it, as
                    // a world-sized label's bounds hold its own: about the dimension arc's middle, by Label's own rule.
                    var arcs = new List<Point2>();
                    foreach (double radius in new[] { arcDimension.Radius, arcDimension.Radius + arcDimension.Offset })
                        for (int i = 0; i <= 64; i++)
                            arcs.Add(new Point2(arcDimension.Centre.X + radius * Math.Cos(arcDimension.StartAngle + arcDimension.SweepAngle * i / 64),
                                                arcDimension.Centre.Y + radius * Math.Sin(arcDimension.StartAngle + arcDimension.SweepAngle * i / 64)));
                    Bounds geometry = Bounds.Of(arcs);
                    if (arcDimension.Unit != SizeUnit.World) return geometry;
                    double box = Math.Sqrt(Math.Pow(arcDimension.Text.Length * 1.5, 2) + Math.Pow(1.5, 2)) * arcDimension.Size / Label.CapHeightPerEm;
                    double outer = arcDimension.Radius + arcDimension.Offset, half = arcDimension.StartAngle + arcDimension.SweepAngle / 2;
                    Point2 middle = new Point2(arcDimension.Centre.X + outer * Math.Cos(half), arcDimension.Centre.Y + outer * Math.Sin(half));
                    return geometry.Union(Bounds.Of(middle).Inflate(box, box));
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
