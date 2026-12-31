using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Security;
using System.Text;
using mbi.platform.drawing;

namespace Platform.Tests.Drawing
{
    /// <summary>
    /// Draws a scene as an SVG picture: the scene pictures shown in the pull request, kept as fixtures that
    /// <see cref="ScenePictureTests"/> compares. A stand-in renderer for the tests only. World metres become picture
    /// pixels at one fixed scale, y up, with the scene's vertical exaggeration applied to y; every primitive's bounds are
    /// drawn dashed in grey on top, so a picture shows what the tests check. The scene names colour roles, never colours
    /// (design-shell.md 8.1), so the picture takes them from a small table of the roles these scenes use. The real
    /// renderer is the canvas (#149), through part 2's view transform.
    /// </summary>
    internal static class SvgPicture
    {
        private const double Pad = 28;                       // picture pixels around the extents
        private const double MinimumWidth = 440;             // picture pixels, so a caption has room to wrap
        private const double CaptionLine = 16;               // picture pixels per caption line
        private const double CaptionCharacter = 7.2;         // picture pixels per character of 12-pixel monospace
        private const double PixelsPerMillimetre = 96 / 25.4; // a picture pixel is one DIP, at 96 per inch
        private const string BoundsStroke = "#9a9a9a";
        private const string PaperColour = "#ffffff";
        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        private static readonly Dictionary<string, string> Colours = new Dictionary<string, string>
        {
            ["drawing.alignment"] = "#1f5fbf",
            ["drawing.annotation"] = "#2b2b2b",
            ["drawing.bar"] = "#b4441b",
            ["drawing.bar.1"] = "#b4441b",
            ["drawing.bar.2"] = "#1f7a4d",
            ["drawing.bar.3"] = "#6b3fa0",
            ["drawing.bar.4"] = "#8a5a00",
            ["drawing.concrete"] = "#a8a398",
            ["drawing.lap"] = "#1f5fbf",
            ["drawing.ring"] = "#0e7c86",
            ["drawing.section-cut"] = "#111820",
            ["drawing.spiral"] = "#c2185b",
            ["drawing.structure"] = "#2b2b2b",
        };

        public static string Draw(Scene scene, double pixelsPerMetre, string caption)
        {
            var frame = new Frame(scene.Extents.IsEmpty ? Bounds.Of(new Point2(0, 0)) : scene.Extents,
                pixelsPerMetre, scene.VerticalExaggeration);
            double width = Math.Max(MinimumWidth, Math.Ceiling(frame.Extents.Width * frame.K + 2 * Pad));
            int perLine = (int)((width - 2 * Pad) / CaptionCharacter);
            List<string> captionLines = Wrap(caption, perLine), factLines = Wrap(Facts(scene), perLine);
            double drawingHeight = frame.Extents.Height * frame.K * frame.Ve + 2 * Pad;
            double height = Math.Ceiling(drawingHeight + 6 + (captionLines.Count + factLines.Count) * CaptionLine);

            var svg = new StringBuilder();
            svg.Append("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"").Append(N(width)).Append("\" height=\"")
               .Append(N(height)).Append("\" viewBox=\"0 0 ").Append(N(width)).Append(' ').Append(N(height))
               .Append("\" font-family=\"monospace\">\n");
            svg.Append("<title>").Append(Escape(caption)).Append("</title>\n");
            svg.Append("<rect width=\"100%\" height=\"100%\" fill=\"").Append(PaperColour).Append("\"/>\n");
            foreach (Layer layer in scene.Layers)
            {
                svg.Append("<g data-layer=\"").Append(Escape(layer.Id)).Append("\" data-role=\"").Append(Escape(layer.Role))
                   .Append("\" data-hit-priority=\"").Append(layer.HitPriority.ToString(Invariant)).Append("\">\n");
                foreach (Primitive primitive in layer.Primitives)
                {
                    Shape(svg, frame, primitive);
                }

                svg.Append("</g>\n");
            }

            svg.Append("<g data-layer=\"bounds\" fill=\"none\" stroke=\"").Append(BoundsStroke)
               .Append("\" stroke-width=\"0.75\" stroke-dasharray=\"3 2\">\n");
            foreach (Primitive primitive in scene.Layers.SelectMany(l => l.Primitives))
            {
                Bounds b = primitive.Bounds;
                if (b.Width > 0 || b.Height > 0)
                {
                    svg.Append("<rect x=\"").Append(N(frame.X(b.MinX))).Append("\" y=\"").Append(N(frame.Y(b.MaxY)))
                       .Append("\" width=\"").Append(N(b.Width * frame.K)).Append("\" height=\"")
                       .Append(N(b.Height * frame.K * frame.Ve)).Append("\"/>\n");
                }
            }

            svg.Append("</g>\n");
            double baseline = drawingHeight + 6;
            foreach (string line in captionLines)
            {
                svg.Append("<text x=\"").Append(N(Pad)).Append("\" y=\"").Append(N(baseline)).Append("\" font-size=\"12\" fill=\"#2b2b2b\">")
                   .Append(Escape(line)).Append("</text>\n");
                baseline += CaptionLine;
            }

            foreach (string line in factLines)
            {
                svg.Append("<text x=\"").Append(N(Pad)).Append("\" y=\"").Append(N(baseline)).Append("\" font-size=\"11\" fill=\"#6b6b6b\">")
                   .Append(Escape(line)).Append("</text>\n");
                baseline += CaptionLine;
            }

            svg.Append("</svg>\n");
            return svg.ToString();
        }

        internal static List<string> Wrap(string text, int perLine)
        {
            var lines = new List<string>();
            var line = new StringBuilder();
            foreach (string word in text.Split(' '))
            {
                if (line.Length > 0 && line.Length + 1 + word.Length > perLine)
                {
                    lines.Add(line.ToString());
                    line.Clear();
                }

                line.Append(line.Length > 0 ? " " : "").Append(word);
            }

            lines.Add(line.ToString());
            return lines;
        }

        private static string Facts(Scene scene)
        {
            string extents = scene.Extents.IsEmpty
                ? "empty"
                : "[" + M(scene.Extents.MinX) + ", " + M(scene.Extents.MinY) + " .. " + M(scene.Extents.MaxX) + ", "
                  + M(scene.Extents.MaxY) + "]";
            return "extents " + extents + " m; local origin (" + M(scene.LocalOrigin.X) + ", " + M(scene.LocalOrigin.Y)
                   + "); vertical exaggeration " + M(scene.VerticalExaggeration) + "; bounds dashed";
        }

        private static void Shape(StringBuilder svg, Frame f, Primitive primitive)
        {
            switch (primitive)
            {
                case Polyline line:
                    svg.Append(line.Closed ? "<polygon" : "<polyline").Append(" points=\"").Append(Points(f, line.Points))
                       .Append("\" fill=\"none\"");
                    StrokeOf(svg, f.Length(line.Stroke.Width, line.Stroke.Unit), line.Stroke);
                    break;
                case Polygon area:
                    // A hatch's pattern is defined before the path that fills with it (#141 phase 2). A picture pixel is one DIP.
                    string hatch = area.Pattern == FillPattern.Hatch45 ? HatchFill(svg, area.FillRole, Polygon.HatchSpacingDip, Polygon.HatchWidthDip) : null;
                    svg.Append("<path d=\"");
                    foreach (IReadOnlyList<Point2> loop in new[] { area.Outer }.Concat(area.Holes))
                    {
                        svg.Append('M').Append(Points(f, loop)).Append('Z');
                    }

                    svg.Append("\" fill-rule=\"evenodd\"");
                    svg.Append(hatch ?? (area.FillRole == null
                        ? " fill=\"none\""
                        : " fill=\"" + Colour(area.FillRole) + "\" fill-opacity=\"" + N(area.Opacity) + "\" data-fill-role=\"" + Escape(area.FillRole) + "\""));
                    if (area.Stroke.HasValue)
                    {
                        StrokeOf(svg, f.Length(area.Stroke.Value.Width, area.Stroke.Value.Unit), area.Stroke.Value);
                    }

                    break;
                case Arc arc:
                    bool full = Math.Abs(arc.SweepAngle) >= 2 * Math.PI;
                    svg.Append(full ? "<polygon" : "<polyline").Append(" points=\"").Append(Points(f, ArcPoints(arc, full)))
                       .Append("\" fill=\"none\"");
                    StrokeOf(svg, f.Length(arc.Stroke.Width, arc.Stroke.Unit), arc.Stroke);
                    break;
                case SceneImage image:
                    ImageAt(svg, image, f.X(image.Box.MinX), f.Y(image.Box.MaxY), image.Box.Width * f.K, image.Box.Height * f.K * f.Ve);
                    break;
                case Marker marker:
                    // A size in metres keeps its shape under the exaggeration (#141 part 2, decision 2).
                    MarkerAt(svg, f.X(marker.Point.X), f.Y(marker.Point.Y), f.Length(marker.Size, marker.Unit) / 2, Marker.OutlineWidth, marker);
                    break;
                case Label label:
                    // On the picture, y runs down and the exaggeration stretches it: the angle the text is drawn at.
                    TextAt(svg, f.X(label.Anchor.X), f.Y(label.Anchor.Y), f.Length(label.Em, label.Unit),
                        -Math.Atan2(Math.Sin(label.Angle) * f.Ve, Math.Cos(label.Angle)) * 180 / Math.PI, label, 2 * Label.HaloDip);
                    return;
                case Symbol symbol:
                    SymbolAt(svg, f.X(symbol.Anchor.X), f.Y(symbol.Anchor.Y), symbol.Size, symbol.Size / f.K, symbol);
                    return;
                case Dimension dimension:
                    // A picture pixel is one DIP: the parts are laid out for a view of the frame's scale and exaggeration at 96 DPI.
                    foreach (Primitive part in dimension.Parts(new ViewTransform(f.K, f.Ve, new Point2(0, 0), new Size(1, 1), 96)))
                    {
                        Shape(svg, f, part);
                    }

                    return;
                case ArcDimension arcDimension:
                    // Laid out for the same view as a dimension's parts.
                    foreach (Primitive part in arcDimension.Parts(new ViewTransform(f.K, f.Ve, new Point2(0, 0), new Size(1, 1), 96)))
                    {
                        Shape(svg, f, part);
                    }

                    return;
                default:
                    throw new InvalidOperationException("No picture for " + primitive.GetType().Name + ".");
            }

            Tail(svg, primitive);
        }

        private static IReadOnlyList<Point2> ArcPoints(Arc arc, bool full)
        {
            // 64 chords a turn: enough for a picture, and the same on every run.
            int chords = Math.Max(2, (int)Math.Ceiling(Math.Abs(arc.SweepAngle) / (Math.PI / 32)));
            int count = full ? chords : chords + 1;
            var points = new List<Point2>(count);
            for (int i = 0; i < count; i++)
            {
                double a = arc.StartAngle + arc.SweepAngle * i / chords;
                points.Add(new Point2(arc.Centre.X + arc.Radius * Math.Cos(a), arc.Centre.Y + arc.Radius * Math.Sin(a)));
            }

            return points;
        }

        /// <summary>A marker of radius <paramref name="r"/> at (x, y), its cross and ring drawn <paramref name="outline"/> wide; the tail is the caller's.</summary>
        internal static void MarkerAt(StringBuilder svg, double x, double y, double r, double outline, Marker marker)
        {
            string colour = Colour(marker.Role);
            switch (marker.Kind)
            {
                case MarkerKind.Dot:
                    svg.Append("<circle cx=\"").Append(N(x)).Append("\" cy=\"").Append(N(y)).Append("\" r=\"").Append(N(r))
                       .Append("\" fill=\"").Append(colour).Append('"');
                    break;
                case MarkerKind.Ring:
                    svg.Append("<circle cx=\"").Append(N(x)).Append("\" cy=\"").Append(N(y)).Append("\" r=\"").Append(N(r))
                       .Append("\" fill=\"none\" stroke=\"").Append(colour).Append("\" stroke-width=\"").Append(N(outline)).Append('"');
                    break;
                case MarkerKind.Cross:
                    svg.Append("<path d=\"M").Append(N(x - r)).Append(' ').Append(N(y)).Append('H').Append(N(x + r))
                       .Append('M').Append(N(x)).Append(' ').Append(N(y - r)).Append('V').Append(N(y + r))
                       .Append("\" stroke=\"").Append(colour).Append("\" stroke-width=\"").Append(N(outline)).Append('"');
                    break;
                default:
                    throw new InvalidOperationException("No picture for the marker " + marker.Kind + ".");
            }

            svg.Append(" data-role=\"").Append(Escape(marker.Role)).Append('"');
        }

        /// <summary>
        /// A label at (x, y), <paramref name="size"/> pixels to the em, turned <paramref name="degrees"/> clockwise; with
        /// a halo, a stroke of the paper <paramref name="halo"/> pixels wide, painted under its glyphs (#141 phase 2).
        /// </summary>
        internal static void TextAt(StringBuilder svg, double x, double y, double size, double degrees, Label label, double halo)
        {
            string column = label.Alignment.ToString();
            string anchor = column.EndsWith("Left") ? "start" : column.EndsWith("Right") ? "end" : "middle";
            string[] lines = label.Text.Split('\n');
            double firstLine = column.StartsWith("Top") ? 0.8 : column.StartsWith("Bottom") ? -1.2 * (lines.Length - 1) : 0.35 - 0.6 * (lines.Length - 1);

            svg.Append("<text x=\"").Append(N(x)).Append("\" y=\"").Append(N(y)).Append("\" font-size=\"").Append(N(size))
               .Append("\" text-anchor=\"").Append(anchor).Append("\" fill=\"").Append(Colour(label.Role)).Append('"');
            if (label.Halo)
            {
                // The stroke first, then the fill, so the paper covers what is drawn under the letters.
                svg.Append(" stroke=\"").Append(PaperColour).Append("\" stroke-width=\"").Append(N(halo))
                   .Append("\" stroke-linejoin=\"round\" paint-order=\"stroke\"");
            }

            if (degrees != 0)
            {
                svg.Append(" transform=\"rotate(").Append(N(degrees)).Append(' ').Append(N(x)).Append(' ').Append(N(y)).Append(")\"");
            }

            svg.Append(" data-role=\"").Append(Escape(label.Role)).Append('"');
            AppendEntity(svg, label);
            svg.Append('>');
            for (int i = 0; i < lines.Length; i++)
            {
                svg.Append("<tspan x=\"").Append(N(x)).Append("\" dy=\"").Append(N(i == 0 ? firstLine : 1.2)).Append("em\">")
                   .Append(Escape(lines[i])).Append("</tspan>");
            }

            svg.Append("</text>\n");
        }

        /// <summary>
        /// A symbol at (x, y), <paramref name="s"/> pixels in size, drawn within <paramref name="s"/> of (x, y) on each
        /// axis, its letter, ticks and label included; a scale bar is labelled <paramref name="metres"/> long.
        /// </summary>
        internal static void SymbolAt(StringBuilder svg, double x, double y, double s, double metres, Symbol symbol)
        {
            if (symbol.Kind == SymbolKind.NorthArrow)
            {
                svg.Append("<path d=\"M").Append(N(x)).Append(' ').Append(N(y - s / 2)).Append('L').Append(N(x + s / 4)).Append(' ')
                   .Append(N(y + s / 2)).Append('L').Append(N(x)).Append(' ').Append(N(y + s / 4)).Append('L').Append(N(x - s / 4))
                   .Append(' ').Append(N(y + s / 2)).Append("Z\" fill=\"#2b2b2b\"");
                Tail(svg, symbol);
                svg.Append("<text x=\"").Append(N(x)).Append("\" y=\"").Append(N(y - 0.55 * s)).Append("\" font-size=\"")
                   .Append(N(0.4 * s)).Append("\" textLength=\"").Append(N(0.3 * s))
                   .Append("\" lengthAdjust=\"spacingAndGlyphs\" text-anchor=\"middle\" fill=\"#2b2b2b\">N</text>\n");
                return;
            }

            if (symbol.Kind != SymbolKind.ScaleBar)
            {
                throw new InvalidOperationException("No picture for the symbol " + symbol.Kind + ".");
            }

            // A scale bar s pixels long, labelled with the metres those pixels are at the picture's scale.
            double pen = Math.Min(1.5, s / 16), tick = s / 6;
            svg.Append("<path d=\"M").Append(N(x + pen / 2)).Append(' ').Append(N(y))
               .Append('L').Append(N(x + s - pen / 2)).Append(' ').Append(N(y))
               .Append('M').Append(N(x + pen / 2)).Append(' ').Append(N(y - tick))
               .Append('L').Append(N(x + pen / 2)).Append(' ').Append(N(y + tick))
               .Append('M').Append(N(x + s - pen / 2)).Append(' ').Append(N(y - tick))
               .Append('L').Append(N(x + s - pen / 2)).Append(' ').Append(N(y + tick))
               .Append("\" fill=\"none\" stroke=\"#2b2b2b\" stroke-width=\"").Append(N(pen)).Append('"');
            Tail(svg, symbol);
            svg.Append("<text x=\"").Append(N(x + s / 2)).Append("\" y=\"").Append(N(y - s / 4)).Append("\" font-size=\"")
               .Append(N(s / 3)).Append("\" textLength=\"").Append(N(s - pen))
               .Append("\" lengthAdjust=\"spacingAndGlyphs\" text-anchor=\"middle\" fill=\"#2b2b2b\">").Append(M(metres)).Append(" m</text>\n");
        }

        /// <summary>A stroke <paramref name="width"/> pixels wide, joined round with flat ends (#141 part 2, decision 1).</summary>
        internal static void StrokeOf(StringBuilder svg, double width, StrokeStyle stroke)
        {
            svg.Append(" stroke=\"").Append(Colour(stroke.Role)).Append("\" stroke-width=\"").Append(N(width))
               .Append("\" stroke-linejoin=\"round\"");
            IReadOnlyList<double> dashes = LinePattern.Dip(stroke.Kind);
            if (dashes.Count > 0)
            {
                svg.Append(" stroke-dasharray=\"").Append(string.Join(" ", dashes.Select(N))).Append('"');
            }

            svg.Append(" data-role=\"").Append(Escape(stroke.Role)).Append('"');
        }

        /// <summary>Writes a hatch pattern for <paramref name="role"/>, <paramref name="spacing"/> picture pixels apart and <paramref name="width"/> wide, and returns the fill attribute that uses it.</summary>
        internal static string HatchFill(StringBuilder svg, string role, double spacing, double width)
        {
            // The additions page's pattern (docs/platform/pages/2026-12-10-drawing-additions/build.py): a tile `spacing` square,
            // turned 45°, with a line of its own left edge. Two areas of one colour write the same pattern under one id, which
            // is accepted: the definitions are the same.
            string colour = Colour(role), id = "hatch-" + colour.Substring(1);
            svg.Append("<defs><pattern id=\"").Append(id).Append("\" width=\"").Append(N(spacing)).Append("\" height=\"")
               .Append(N(spacing)).Append("\" patternUnits=\"userSpaceOnUse\" patternTransform=\"rotate(45)\">")
               .Append("<line x1=\"0\" y1=\"0\" x2=\"0\" y2=\"").Append(N(spacing)).Append("\" stroke=\"").Append(colour)
               .Append("\" stroke-width=\"").Append(N(width)).Append("\"/></pattern></defs>\n");
            return " fill=\"url(#" + id + ")\" data-fill-role=\"" + Escape(role) + "\" data-fill-pattern=\"Hatch45\"";
        }

        internal static void ImageAt(StringBuilder svg, SceneImage image, double x, double y, double width, double height)
            => svg.Append("<image x=\"").Append(N(x)).Append("\" y=\"").Append(N(y))
                .Append("\" width=\"").Append(N(width)).Append("\" height=\"").Append(N(height))
                .Append("\" href=\"data:image/").Append(image.Data.IsJpeg ? "jpeg" : "png")
                .Append(";base64,").Append(Convert.ToBase64String(image.Data.Bytes)).Append('"');

        internal static void Tail(StringBuilder svg, Primitive primitive)
        {
            AppendEntity(svg, primitive);
            svg.Append("/>\n");
        }

        internal static void AppendEntity(StringBuilder svg, Primitive primitive)
        {
            if (!primitive.Entity.IsEmpty)
            {
                svg.Append(" data-entity=\"").Append(Escape(primitive.Entity.ToString())).Append('"');
            }
        }

        private static string Points(Frame f, IReadOnlyList<Point2> points) =>
            string.Join(" ", points.Select(p => N(f.X(p.X)) + "," + N(f.Y(p.Y))));

        internal static string Colour(string role) => Colours.TryGetValue(role, out string colour) ? colour : "#6b6b6b";

        internal static string Escape(string text) => SecurityElement.Escape(text);

        // Picture pixels to two places, world metres to three (a millimetre). Never "-0".
        internal static string N(double value) => Round(value, 2).ToString("0.##", Invariant);

        internal static string M(double value) => Round(value, 3).ToString("0.###", Invariant);

        private static double Round(double value, int places)
        {
            double r = Math.Round(value, places, MidpointRounding.AwayFromZero);
            return r == 0 ? 0 : r;
        }

        private sealed class Frame
        {
            public Frame(Bounds extents, double k, double ve)
            {
                Extents = extents;
                K = k;
                Ve = ve;
            }

            public Bounds Extents { get; }

            public double K { get; }

            public double Ve { get; }

            public double X(double x) => Pad + (x - Extents.MinX) * K;

            public double Y(double y) => Pad + (Extents.MaxY - y) * K * Ve;

            public double Length(double size, SizeUnit unit) =>
                unit == SizeUnit.World ? size * K : unit == SizeUnit.Paper ? size * PixelsPerMillimetre : size;
        }
    }
}
