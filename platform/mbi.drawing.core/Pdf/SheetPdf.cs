using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;

namespace mbi.platform.drawing.pdf
{
    // Keep existing IPaperPage implementations source compatible.
    /// <summary>Additional drawing support for a paper page that accepts images.</summary>
    public interface IImagePage
    {
        /// <summary>Draw the full raster in paper millimetres under the current clip.</summary>
        void Picture(ImageData data, Bounds bounds);
    }

    internal interface IBoldPage
    {
        void ShowBold(double x, double y, double sizeMm, double angle, double width, string line, string typed, FontSubset subset);
    }

    /// <summary>
    /// Writes a <see cref="Sheet"/> as one PDF page of its paper's size (#1106 T3c, #1199): the frame and tables of paper
    /// space, and each viewport's scene at its scale, black on white.
    /// <list type="bullet">
    /// <item>The viewports are drawn in the sheet's order, each scene's layers and shapes in theirs. Every point goes through
    /// the viewport's <see cref="PaperTransform.ToPaper"/>, and a line, an arc and a fill are cut to the viewport's
    /// rectangle (<see cref="PaperTransform.VisibleWorld"/>) first. A label, a dimension, a marker and a symbol are
    /// written whole when any of it may show in the viewport, as the screen culls it (<see cref="Culling"/>), and left
    /// out when none can; the page clips each viewport to its rectangle, so nothing reaches past it.</item>
    /// <item>A line, an arc and a fill's outline print at <see cref="PrintPalette.PrintedMm"/>. That is
    /// <see cref="PrintPalette.WeightMm"/> of the stroke's role, or for a designated stroke sized on paper or at scale, its own
    /// width (#1518). A hatch's, a dimension's, a leader's and a symbol's lines print at <see cref="PrintPalette.ThinMm"/>.
    /// No other stroke's own width is used on paper. A dashed kind is <see cref="LinePattern.Dip"/> in millimetres, its
    /// dashes ending square at any width.</item>
    /// <item>Colours are <see cref="PrintPalette.Colours"/> as gray levels. A solid fill is its colour washed at
    /// <see cref="Polygon.FillOpacity"/>, as on screen, so what is under it shows; a white fill is not written. A hatch
    /// is <see cref="Hatching.Lines"/> in the viewport's <see cref="PaperTransform.View"/>.</item>
    /// <item>Text is written through <see cref="IPaperPage.ShowText"/> in the sheet's font subset, a line at a time, its box
    /// laid out from the font's ascent, descent and advances. A halo is a white box round its letters: what is behind the
    /// text never shows between two of them, and a dimension's line beside the text prints whole (#1344). Each line is first
    /// put in display order with its Arabic letters shaped (<see cref="VisualText.Of"/>, #1265).</item>
    /// </list>
    /// </summary>
    public static class SheetPdf
    {
        /// <summary>The font's name in the file, after its subset tag: Segoe UI, the font the screen and the CAD file use.</summary>
        public const string FontName = "SegoeUI";

        /// <summary>
        /// How far an arc's chords may stray from it on paper, in millimetres, where it is cut by its viewport or drawn under
        /// a vertical exaggeration and so is not written as curves: <see cref="Flattening.SmallestTolerance"/>, as the CAD
        /// writer's.
        /// </summary>
        public const double ChordToleranceMm = Flattening.SmallestTolerance;

        // A device-independent pixel on paper: 1/96 inch.
        private const double MmPerDip = PaperTransform.MillimetresPerInch / 96;

        /// <summary>
        /// Every text the sheet writes, in the order it is written and without line feeds: what the sheet's font subset is
        /// made of (<see cref="FontSubset.Of"/>). Text left out of the page is left out here too. Each line is as it is
        /// written, in display order with its Arabic letters shaped (<see cref="VisualText.Of"/>).
        /// </summary>
        /// <param name="sheet">The sheet.</param>
        /// <param name="bold">Gather only this weight, or both when omitted.</param>
        /// <exception cref="ArgumentNullException"><paramref name="sheet"/> is null.</exception>
        public static string TextOf(Sheet sheet, bool? bold = null)
        {
            if (sheet == null) throw new ArgumentNullException(nameof(sheet));
            var writer = new Writer(new PdfContent(), null, null, sheet.Print) { Weight = bold };
            writer.Draw(sheet);
            return writer.Texts.ToString();
        }

        /// <summary>The page's operators for a sheet, its text in <paramref name="subset"/>, which the page's file embeds as /F1.</summary>
        /// <param name="sheet">The sheet.</param>
        /// <param name="bold">Optional bold face. For joined PDF pages include the file's bold subset.</param>
        /// <param name="font">The font the subset was cut from: its ascent and descent lay the text's lines out.</param>
        /// <param name="subset">The subset of <see cref="TextOf"/> the sheet.</param>
        /// <exception cref="ArgumentNullException"><paramref name="sheet"/>, <paramref name="font"/> or <paramref name="subset"/> is null.</exception>
        /// <exception cref="ArgumentException">The subset was made without a code point the sheet writes.</exception>
        /// <exception cref="InvalidOperationException">The sheet holds a shape the writer has no drawing for.</exception>
        public static PdfContent Content(Sheet sheet, TrueTypeFont font, FontSubset subset, BoldFace bold = null)
        {
            if (sheet == null) throw new ArgumentNullException(nameof(sheet));
            if (font == null) throw new ArgumentNullException(nameof(font));
            if (subset == null) throw new ArgumentNullException(nameof(subset));
            var content = new PdfContent(subset);
            Draw(sheet, font, subset, content, bold);
            return content;
        }

        /// <summary>
        /// Draws a sheet on <paramref name="page"/>, the one walk of a sheet that every page takes: <see cref="Content"/>
        /// gives it a <see cref="PdfContent"/>. An area whose role prints white (<see cref="PrintPalette.Colours"/>) is
        /// left out for every page.
        /// </summary>
        /// <param name="sheet">The sheet.</param>
        /// <param name="bold">Optional bold face. For joined PDF pages include the file's bold subset.</param>
        /// <param name="font">The font the subset was cut from: its ascent and descent lay the text's lines out.</param>
        /// <param name="subset">The subset of <see cref="TextOf"/> the sheet: its widths lay the text out.</param>
        /// <param name="page">The page drawn on.</param>
        /// <exception cref="ArgumentNullException"><paramref name="sheet"/>, <paramref name="font"/>, <paramref name="subset"/> or <paramref name="page"/> is null.</exception>
        /// <exception cref="InvalidOperationException">The sheet holds a shape the writer has no drawing for.</exception>
        public static void Draw(Sheet sheet, TrueTypeFont font, FontSubset subset, IPaperPage page, BoldFace bold = null)
        {
            if (sheet == null) throw new ArgumentNullException(nameof(sheet));
            if (font == null) throw new ArgumentNullException(nameof(font));
            if (subset == null) throw new ArgumentNullException(nameof(subset));
            if (page == null) throw new ArgumentNullException(nameof(page));
            new Writer(page, font, subset, sheet.Print, bold).Draw(sheet);
        }

        /// <summary>
        /// The PDF file of a sheet: one page of the sheet's paper, its text in the subset of <paramref name="font"/> that
        /// <see cref="TextOf"/> the sheet uses, embedded as <see cref="FontName"/>. The same sheet gives the same bytes.
        /// </summary>
        /// <param name="sheet">The sheet.</param>
        /// <param name="bold">Optional bold face. For joined PDF pages include the file's bold subset.</param>
        /// <param name="font">The font the text is written in: Segoe UI.</param>
        /// <exception cref="ArgumentNullException"><paramref name="sheet"/> or <paramref name="font"/> is null.</exception>
        /// <exception cref="InvalidOperationException">The font's licence forbids a subset, or the sheet holds a shape the writer has no drawing for.</exception>
        public static byte[] Write(Sheet sheet, TrueTypeFont font, BoldFace bold = null)
            => PdfPages.Write(new[] { PageOf(sheet, font) }, font, bold);

        /// <summary>Describes a sheet for a PDF whose pages share the same font.</summary>
        public static PdfPage PageOf(Sheet sheet, TrueTypeFont font)
        {
            if (sheet == null) throw new ArgumentNullException(nameof(sheet));
            if (font == null) throw new ArgumentNullException(nameof(font));
            return new PdfPage(sheet.Size.Width, sheet.Size.Height, weight => TextOf(sheet, weight),
                (subset, bold) => Content(sheet, font, subset, bold));
        }

        /// <summary>
        /// Draws one scene on <paramref name="page"/> by the walk that draws a sheet's viewport (<see cref="Draw"/>), for a
        /// pane that is panned and zoomed. It differs from a viewport in four things only: the scene is drawn whole, not
        /// clipped to the transform's rectangle; an area whose role prints white is washed too, since a screen's palette has
        /// a colour for it; and a label sized on the screen or on paper, and a marker sized on the screen, are marked
        /// (<see cref="IPaperPage.StartFixedSize"/>); and each layer says its priority for a press.
        /// </summary>
        /// <param name="scene">The scene.</param>
        /// <param name="paper">Where the scene falls, in millimetres; it draws y as many times x as the scene.</param>
        /// <param name="bold">Optional bold face. For joined PDF pages include the file's bold subset.</param>
        /// <param name="font">The screen font. FontMeasure reads the same rounded advances directly
        /// without walking the scene twice and building an embedded font for each SVG.</param>
        /// <param name="page">The page drawn on.</param>
        /// <param name="print">The scene's print weights.</param>
        internal static void DrawScene(Scene scene, PaperTransform paper, TrueTypeFont font, IPaperPage page, PrintPalette print, BoldFace bold)
            => new Writer(page, font, null, print, bold).DrawScene(scene, paper);

        // One sheet's writing, or one scene's: the content it writes to and the graphics state written so far, so that a
        // width, a dash or a gray level is written only when it changes. Without a font it only gathers the text.
        private sealed class Writer
        {
            private readonly IPaperPage content;
            private readonly TrueTypeFont font;
            private readonly FontSubset subset;
            private readonly BoldFace bold;
            internal bool? Weight { get; set; }
            private readonly PrintPalette print;
            private readonly DrawingPalette colours = PrintPalette.Colours();

            // NaN and null are "not written yet", so the first line writes its width, its dash and its gray.
            private double width = double.NaN, strokeGray = double.NaN, fillGray = double.NaN;
            private LineKind? dash;

            // Whether the lines stroked now end square (butt caps), as a dashed line does; the page starts with round caps.
            private bool butt;

            // Whether a scene is drawn on its own, for a screen, and not in a sheet's viewport.
            private bool alone;

            public Writer(IPaperPage content, TrueTypeFont font, FontSubset subset, PrintPalette print, BoldFace bold = null)
            {
                this.print = print;
                this.content = content;
                this.font = font;
                this.subset = subset;
                this.bold = bold;
            }

            public StringBuilder Texts { get; } = new StringBuilder();

            public void Draw(Sheet sheet)
            {
                foreach (Viewport viewport in sheet.Viewports)
                {
                    PaperTransform paper = viewport.Transform;
                    Bounds window = paper.VisibleWorld(0), rectangle = viewport.Paper;
                    // What the viewport draws is clipped to its rectangle (Viewport.Paper): a label, a dimension, a marker
                    // or a symbol written whole is cut there too, and its halo never covers the sheet round it.
                    content.Save();
                    content.Rectangle(rectangle.MinX, rectangle.MinY, rectangle.Width, rectangle.Height);
                    content.ClipEvenOdd();
                    Shapes(viewport.Scene, paper, window);
                    content.Restore();
                    // The restore brings back the state before the save, which the writer no longer knows: written again.
                    width = strokeGray = fillGray = double.NaN;
                    dash = null;
                    // The caps change only inside a viewport's save, so the restore brings back the page's round caps.
                    butt = false;
                }
            }

            // The window is all the scene holds, grown by a millimetre, so that rounding cuts no circle at its own edge.
            public void DrawScene(Scene scene, PaperTransform paper)
            {
                alone = true;
                Shapes(scene, paper, scene.Extents.Inflate(1 / paper.Scale, 1 / paper.ScaleUp));
            }

            // A scene's shapes, in its layers' order and theirs, as far as the window shows them.
            private void Shapes(Scene scene, PaperTransform paper, Bounds window)
            {
                foreach (Layer layer in scene.Layers)
                {
                    if (alone) content.HitPriority(layer.HitPriority);
                    foreach (Primitive primitive in layer.Primitives)
                    {
                        // Once for each shape, before it is drawn: the parts of a dimension belong to the dimension.
                        content.Entity(primitive.Entity);
                        Shape(primitive, paper, window);
                    }
                }
            }

            private void Shape(Primitive primitive, PaperTransform paper, Bounds window)
            {
                switch (primitive)
                {
                    case SceneImage image:
                        if (font == null) return;
                        SceneImage placed = image.OnPaper(paper);
                        if (placed == null) return;
                        if (!(content is IImagePage page))
                            throw new NotSupportedException("A page drawing pictures must implement IImagePage.");
                        page.Picture(image.Data, placed.FullBounds);
                        return;
                    case Polyline line:
                        Lines(line.Points, line.Closed, line.Stroke, paper, window);
                        return;
                    case Arc arc:
                        Curve(arc, paper, window);
                        return;
                    case Polygon area:
                        Area(area, paper, window);
                        return;
                    case Label label:
                        if (Shows(label, paper, window)) Text(label, paper);
                        return;
                    case Dimension dimension:
                        if (Shows(dimension, paper, window))
                            Measure(dimension.Parts(paper.View), dimension.TextAt.HasValue, dimension.Role, paper);
                        return;
                    case ArcDimension arcDimension:
                        if (Shows(arcDimension, paper, window))
                            Measure(arcDimension.Parts(paper.View), false, arcDimension.Role, paper);
                        return;
                    case Marker marker:
                        if (Shows(marker, paper, window)) Mark(marker, paper);
                        return;
                    case Symbol symbol:
                        if (Shows(symbol, paper, window)) Sign(symbol, paper);
                        return;
                    default:
                        throw new InvalidOperationException("The PDF writer has no drawing for " + primitive.GetType().Name + ".");
                }
            }

            // Whether any of a label, a dimension, a marker or a symbol may show in the viewport, as the screen culls it
            // (Culling.Grown): it is then written whole, and the viewport's clip cuts what reaches past.
            private static bool Shows(Primitive primitive, PaperTransform paper, Bounds window)
                => Culling.Grown(primitive, paper.View).Intersects(window);

            // A polyline cut to the viewport, stroked as one path at its stroke's printed width and colour.
            private void Lines(IReadOnlyList<Point2> points, bool closed, StrokeStyle stroke, PaperTransform paper, Bounds window)
                => Lines(points, closed, print.PrintedMm(stroke, paper), stroke.Kind, stroke.Role, paper, window, stroke.FlatEnds);

            // A polyline cut to the viewport, stroked as one path: a subpath a piece, closed where the viewport holds a
            // closed one whole.
            private void Lines(IReadOnlyList<Point2> points, bool closed, double mm, LineKind kind, string role,
                               PaperTransform paper, Bounds window, bool flatEnds = false)
            {
                // A whole segment needs neither clipping nor a list of pieces.
                if (!closed && points.Count == 2 && window.Contains(points[0]) && window.Contains(points[1]))
                {
                    if (points[0] == points[1]) return;
                    Pen(mm, kind, role, flatEnds);
                    Point2 a = paper.ToPaper(points[0]), b = paper.ToPaper(points[1]);
                    content.MoveTo(a.X, a.Y);
                    content.LineTo(b.X, b.Y);
                    content.Stroke();
                    return;
                }
                var pieces = new List<(List<Point2> Points, bool Closed)>();
                foreach (IReadOnlyList<Point2> piece in Clipping.Polyline(points, closed, window))
                {
                    bool whole = closed && piece.Count > 2 && piece[0] == piece[piece.Count - 1];
                    IEnumerable<Point2> vertices = whole ? piece.Take(piece.Count - 1) : piece;
                    // A piece that meets the viewport's edge at a vertex starts or ends on that vertex twice: kept once.
                    List<Point2> distinct = vertices.Where((p, i) => i == 0 || p != piece[i - 1]).ToList();
                    if (distinct.Count >= 2) pieces.Add((distinct, whole));
                }

                if (pieces.Count == 0) return;
                Pen(mm, kind, role, flatEnds);
                foreach ((List<Point2> Points, bool Closed) piece in pieces) Trace(piece.Points.Select(paper.ToPaper).ToList(), piece.Closed);
                content.Stroke();
            }

            // An arc: as curves where the viewport holds it whole and draws it round; else its chords, cut to the viewport.
            private void Curve(Arc arc, PaperTransform paper, Bounds window)
                => Curve(arc, print.PrintedMm(arc.Stroke, paper), arc.Stroke.Role, paper, window);

            // An arc printed `mm` wide in `role`: as curves where the viewport holds it whole and draws it round; else its
            // chords, cut to the viewport.
            private void Curve(Arc arc, double mm, string role, PaperTransform paper, Bounds window)
            {
                bool full = Math.Abs(arc.SweepAngle) >= 2 * Math.PI;
                if (paper.VerticalExaggeration == 1 && window.Contains(arc.Bounds))
                {
                    Pen(mm, arc.Stroke.Kind, role);
                    Bezier(paper.ToPaper(arc.Centre), paper.PaperLength(arc.Radius, SizeUnit.World), arc.StartAngle, arc.SweepAngle, full);
                    content.Stroke();
                    return;
                }

                IReadOnlyList<Point2> chords = Flattening.Arc(arc.Centre, arc.Radius, arc.StartAngle, arc.SweepAngle, paper.View, window, ChordToleranceMm);
                // A whole circle's chords end back on its first point: drawn closed without that last point.
                if (full && chords.Count > 3) chords = chords.Take(chords.Count - 1).ToList();
                Lines(chords, full, mm, arc.Stroke.Kind, role, paper, window);
            }

            // An area: its fill, a hatch's lines or a solid tint of its loops cut to the viewport, then each loop's stroke.
            private void Area(Polygon area, PaperTransform paper, Bounds window)
            {
                var loops = new List<IReadOnlyList<Point2>> { area.Outer };
                loops.AddRange(area.Holes);
                if (area.FillRole != null && area.Pattern == FillPattern.Hatch45)
                {
                    IReadOnlyList<(Point2 From, Point2 To)> lines = Hatching.Lines(area, paper.View, window);
                    if (lines.Count > 0)
                    {
                        Pen(PrintPalette.ThinMm, LineKind.Solid, area.FillRole);
                        foreach ((Point2 From, Point2 To) line in lines)
                            Trace(new[] { paper.ToPaper(line.From), paper.ToPaper(line.To) }, false);
                        content.Stroke();
                    }
                }
                else if (area.FillRole != null)
                {
                    // The role's colour at the fill's opacity, as the screen washes it, so what earlier layers drew
                    // under it still shows; white leaves the paper as it is, so only a screen, whose palette has a colour
                    // for the role, is given it. Its own saved state keeps the opacity to it.
                    double gray = Gray(area.FillRole);
                    List<IReadOnlyList<Point2>> inside = window.Contains(area.Bounds)
                        ? loops
                        : loops.Select(loop => Clipping.Loop(loop, window)).Where(loop => loop.Count >= 3).ToList();
                    if ((gray < 1 || alone || area.FillRole == DrawingRoles.Paper) && inside.Count > 0)
                    {
                        content.Save();
                        content.FillAlpha(area.Opacity);
                        content.FillGray(gray);
                        content.FillRole(area.FillRole);
                        foreach (IReadOnlyList<Point2> loop in inside) Trace(loop.Select(paper.ToPaper).ToList(), true);
                        content.FillEvenOdd();
                        content.Restore();
                    }
                }

                if (area.Stroke.HasValue)
                    foreach (IReadOnlyList<Point2> loop in loops) Lines(loop, true, area.Stroke.Value, paper, window);
            }

            // A dimension, straight or an arc's: the parts the screen draws, laid out on the viewport's paper view, its
            // lines and its arc thin, the arc as any arc is written and whole as its lines are, in its own rectangle as
            // its window, which holds it always. No part is cut at the viewport's frame before the page's own clip, which
            // cuts them all alike (#1338 gate, round 1). They keep their order, the text last, so its halo hides behind the
            // letters what a short dimension's extension lines or a leader bring there. Its margin stops at `clear`, so that
            // the dimension's own lines print whole (#1335, #1344): a text placed away stands on the end of its leader, half
            // the pen thick, and any other stands Label.HaloDip off the line or the arc, whose ticks reach past that by the rest
            // of DimensionLayout.TickDip and half the pen.
            private void Measure(IReadOnlyList<Primitive> parts, bool placedAway, string role, PaperTransform paper)
            {
                double clear = PrintPalette.ThinMm / 2 + (placedAway ? 0 : (DimensionLayout.TickDip - Label.HaloDip) * MmPerDip);
                foreach (Primitive part in parts)
                {
                    if (part is Label label)
                    {
                        Text(label, paper, clear);
                    }
                    else if (part is Polyline line)
                    {
                        Pen(PrintPalette.ThinMm, LineKind.Solid, role);
                        Trace(line.Points.Select(paper.ToPaper).ToList(), line.Closed);
                        content.Stroke();
                    }
                    else if (part is Arc arc)
                    {
                        Curve(arc, PrintPalette.ThinMm, role, paper, arc.Bounds);
                    }
                }
            }

            // A marker, and for a scene on its own the mark of one sized on the screen, which keeps its size at every zoom
            // (Marker's own promise): so two that lie over each other part as the user zooms in.
            private void Mark(Marker marker, PaperTransform paper)
            {
                Point2 at = paper.ToPaper(marker.Point);
                bool keepsItsSize = alone && marker.Unit == SizeUnit.Device;
                if (keepsItsSize) content.StartFixedSize(at.X, at.Y);
                Mark(marker, at, paper);
                if (keepsItsSize) content.EndFixedSize();
            }

            // A marker on paper: a dot filled round, a ring stroked round, a cross two strokes.
            private void Mark(Marker marker, Point2 at, PaperTransform paper)
            {
                double r = paper.PaperLength(marker.Size, marker.Unit) / 2;
                switch (marker.Kind)
                {
                    case MarkerKind.Dot:
                        Ink(marker.Role);
                        Bezier(at, r, 0, 2 * Math.PI, true);
                        content.Fill();
                        return;
                    case MarkerKind.Ring:
                        Pen(print.WeightMm(marker.Role), LineKind.Solid, marker.Role);
                        Bezier(at, r, 0, 2 * Math.PI, true);
                        content.Stroke();
                        return;
                    case MarkerKind.Cross:
                        Pen(print.WeightMm(marker.Role), LineKind.Solid, marker.Role);
                        Trace(new[] { new Point2(at.X - r, at.Y), new Point2(at.X + r, at.Y) }, false);
                        Trace(new[] { new Point2(at.X, at.Y - r), new Point2(at.X, at.Y + r) }, false);
                        content.Stroke();
                        return;
                    default:
                        throw new InvalidOperationException("The PDF writer has no drawing for the marker " + marker.Kind + ".");
                }
            }

            // A symbol on paper in the ink, from the proportions the screen and the CAD writer draw it with (SymbolLayout,
            // y up): a north arrow's filled head and its N, or a scale bar's line, end ticks and length in metres.
            private void Sign(Symbol symbol, PaperTransform paper)
            {
                Point2 at = paper.ToPaper(symbol.Anchor);
                double s = paper.PaperLength(symbol.Size, SizeUnit.Device), x = at.X, y = at.Y;
                // A symbol is the sheet's own. The print palette does not name its role, so it prints in the ink, as before.
                string role = SheetRoles.Symbol;
                if (symbol.Kind == SymbolKind.NorthArrow)
                {
                    Ink(role);
                    Trace(SymbolLayout.NorthArrowHead.Select(p => new Point2(x + p.Across * s, y + p.Up * s)).ToArray(), true);
                    content.Fill();
                    Words("N", new Point2(x, y + SymbolLayout.NorthArrowHead[0].Up * s), s * SymbolLayout.NorthEm, 0, LabelAlignment.BottomCentre, 0, 0, false, role);
                    return;
                }

                if (symbol.Kind != SymbolKind.ScaleBar)
                    throw new InvalidOperationException("The PDF writer has no drawing for the symbol " + symbol.Kind + ".");
                double tick = s * SymbolLayout.ScaleBarTick;
                Pen(PrintPalette.ThinMm, LineKind.Solid, role);
                Trace(new[] { new Point2(x, y), new Point2(x + s, y) }, false);
                Trace(new[] { new Point2(x, y - tick), new Point2(x, y + tick) }, false);
                Trace(new[] { new Point2(x + s, y - tick), new Point2(x + s, y + tick) }, false);
                content.Stroke();
                string metres = SymbolLayout.ScaleBarText(paper.View, s);
                Words(metres, new Point2(x + s / 2, y + s * SymbolLayout.ScaleBarTextLift), s * SymbolLayout.ScaleBarEm, 0, LabelAlignment.BottomCentre, 0, 0, false, role);
            }

            // A label at its anchor on paper, its em in millimetres (Label.Em) and its direction steepened by the exaggeration.
            // On a screen a label sized in metres alone grows with the zoom (ViewTransform.DeviceLength): any other is marked.
            private void Text(Label label, PaperTransform paper, double? clear = null)
            {
                Point2 at = paper.ToPaper(label.Anchor);
                bool keepsItsSize = alone && label.Unit != SizeUnit.World;
                if (keepsItsSize && content is IScenePage scene) scene.StartFixedSize(at.X, at.Y, label.Short);
                else if (keepsItsSize) content.StartFixedSize(at.X, at.Y);
                double unit = paper.PaperLength(1, label.Unit);   // the offset can be under 0, which PaperLength refuses
                Words(label.Text, at, paper.PaperLength(label.Em, label.Unit), paper.ToPaperAngle(label.Angle), label.Alignment,
                      label.OffsetAcross * unit, label.OffsetUp * unit, label.Halo, label.Role, clear, label.Bold);
                if (keepsItsSize) content.EndFixedSize();
            }

            // Text in a box whose `alignment` point sits on `at`, moved `offsetAcross` and `offsetUp` millimetres as the text
            // reads, turned `angle` radians: each line the font's ascent plus descent tall, as wide as its glyphs' advances,
            // aligned in the box as the screen aligns it. A halo is filled in the paper's colour under the text: as wide as
            // the lines that have letters, and as tall as those letters, from the highest point of any to the lowest, grown by
            // Label.HaloDip on every side. It is one box, so nothing behind the text shows between two letters or two lines
            // (#1344). A dimension's lines reach `clear` millimetres into the font's box, from the edge the text stands on: there
            // the halo gives up its margin and stops short of them. It still covers every letter whole, since hiding what is
            // behind the letters comes first.
            private void Words(string text, Point2 at, double em, double angle, LabelAlignment alignment, double offsetAcross, double offsetUp,
                               bool halo, string role, double? clear = null, bool heavy = false)
            {
                // A carriage return alone breaks the line too: ShowText refuses one inside a line. Each line is written in
                // display order, its Arabic letters shaped, as ShowText lays its glyphs left to right (#1265).
                // Each line as it was typed is kept too, beside the one written, for a page that orders and shapes text itself.
                string[] lines = FontMeasure.Lines(text, out string[] typed);
                if (font == null)
                {
                    if (Weight.HasValue && Weight.Value != heavy) return;
                    foreach (string line in lines.Where(line => !string.IsNullOrWhiteSpace(line))) Texts.Append(line);
                    return;
                }

                if (alone)
                    foreach (string line in lines)
                        for (int i = 0; i < line.Length; i++)
                            if (char.IsSurrogatePair(line, i)) i++;
                            else if (char.IsSurrogate(line[i])) throw new ArgumentException("The text has a lone surrogate.", nameof(text));
                var face = heavy && content is IBoldPage ? bold?.Resolve() : null;
                em *= BoldFace.Scale(face);
                var box = new FontMeasure.Layout(lines, face ?? font, face == null ? subset : bold.Subset, em, alignment, offsetAcross, offsetUp);
                double up = box.Up, pitch = box.Pitch, boxHeight = box.Height, top = box.Top;
                double[] widths = box.Widths, starts = box.Starts;
                var local = FontMeasure.At(at, angle);
                Bounds letters = halo ? Letters(face ?? font, lines, starts, widths, top - up, em, pitch) : Bounds.Empty;
                if (!letters.IsEmpty)
                {
                    double h = Label.HaloDip * MmPerDip, low = letters.MinY - h, high = letters.MaxY + h;
                    if (clear.HasValue && alignment == LabelAlignment.TopCentre) high = Math.Max(letters.MaxY, Math.Min(high, top - clear.Value));
                    else if (clear.HasValue) low = Math.Min(letters.MinY, Math.Max(low, top - boxHeight + clear.Value));
                    Ink(null);
                    Trace(new[]
                    {
                        local(letters.MinX - h, high), local(letters.MaxX + h, high),
                        local(letters.MaxX + h, low), local(letters.MinX - h, low),
                    }, true);
                    content.Fill();
                }

                Ink(role);
                for (int i = 0; i < lines.Length; i++)
                {
                    if (string.IsNullOrWhiteSpace(lines[i])) continue;
                    Point2 start = local(starts[i], top - up - i * pitch);
                    if (face != null && content is IBoldPage page)
                        page.ShowBold(start.X, start.Y, em, angle, widths[i], lines[i], typed[i], bold.Subset);
                    else content.ShowText(start.X, start.Y, em, angle, widths[i], lines[i], typed[i]);
                }
            }

            // The box of the lines that have letters, in millimetres: each from its start by its advance across, and from its
            // lowest letter's foot to its highest one's head, on its baseline, the first at `baseline` and each other `pitch`
            // below the one before. A line of spaces adds nothing; empty where no letter has an outline.
            private static Bounds Letters(TrueTypeFont font, IReadOnlyList<string> lines, IReadOnlyList<double> starts, IReadOnlyList<double> widths, double baseline, double em, double pitch)
            {
                Bounds letters = Bounds.Empty;
                for (int i = 0; i < lines.Count; i++, baseline -= pitch)
                {
                    foreach (int codePoint in CodePoints(lines[i]))
                    {
                        (int Lowest, int Highest)? letter = font.VerticalExtent(font.GlyphOf(codePoint));
                        if (letter.HasValue)
                            letters = letters.Union(new Bounds(starts[i], baseline + letter.Value.Lowest * em / font.UnitsPerEm,
                                                               starts[i] + widths[i], baseline + letter.Value.Highest * em / font.UnitsPerEm));
                    }
                }

                return letters;
            }

            // A line's code points, a surrogate pair as the one it is.
            private static IEnumerable<int> CodePoints(string line)
            {
                for (int i = 0; i < line.Length; i++)
                    yield return char.IsHighSurrogate(line[i]) && i + 1 < line.Length && char.IsLowSurrogate(line[i + 1])
                        ? char.ConvertToUtf32(line[i], line[++i])
                        : line[i];
            }

            // An arc of `radius` round `centre` on paper as cubic Béziers of at most a quarter turn each, from its start.
            private void Bezier(Point2 centre, double radius, double start, double sweep, bool closed)
            {
                int count = Math.Max(1, (int)Math.Ceiling(Math.Abs(sweep) / (Math.PI / 2) - 1e-9));
                double step = sweep / count, k = 4.0 / 3 * Math.Tan(step / 4) * radius;
                Point2 At(double a) => new Point2(centre.X + radius * Math.Cos(a), centre.Y + radius * Math.Sin(a));
                Point2 first = At(start);
                content.MoveTo(first.X, first.Y);
                for (int i = 0; i < count; i++)
                {
                    double a0 = start + i * step, a1 = a0 + step;
                    Point2 p0 = At(a0), p3 = At(a1);
                    content.CurveTo(p0.X - k * Math.Sin(a0), p0.Y + k * Math.Cos(a0), p3.X + k * Math.Sin(a1), p3.Y - k * Math.Cos(a1), p3.X, p3.Y);
                }

                if (closed) content.ClosePath();
            }

            // A subpath through points on paper.
            private void Trace(IReadOnlyList<Point2> points, bool closed)
            {
                content.MoveTo(points[0].X, points[0].Y);
                for (int i = 1; i < points.Count; i++) content.LineTo(points[i].X, points[i].Y);
                if (closed) content.ClosePath();
            }

            // The stroke's width, dash, caps and gray, each written when it changes, and its role, every time.
            private void Pen(double mm, LineKind kind, string role, bool flatEnds = false)
            {
                if (!(mm == width))
                {
                    content.LineWidth(mm);
                    width = mm;
                }

                if (dash != kind)
                {
                    if (kind == LineKind.Solid) content.SolidLine();
                    else content.Dash(LinePattern.Dip(kind).Select(dip => dip * MmPerDip).ToList(), 0);
                    dash = kind;
                }

                // A dashed line's dashes end square, so they are LinePattern's lengths at any width. Round caps would
                // lengthen each dash by the line's width and close its gaps: a spiral's back half in a detail, at the
                // bar's width, would print solid from 1.06 mm wide (#1518). A solid line keeps its round ends.
                bool square = flatEnds || kind != LineKind.Solid;
                if (square != butt)
                {
                    if (square) content.ButtCaps();
                    else content.RoundCaps();
                    butt = square;
                }

                double gray = Gray(role);
                if (!(gray == strokeGray))
                {
                    content.StrokeGray(gray);
                    strokeGray = gray;
                }

                content.StrokeRole(role);
            }

            // The fill's gray, written when it changes, and its role, every time; text is filled in them too. A null role is the paper's own colour, a halo's.
            private void Ink(string role)
            {
                // The palette gives the ink for a null role, so a halo names the paper's own colour itself.
                double gray = Gray(role == null ? colours.Background : colours.Of(role));
                if (!(gray == fillGray))
                {
                    content.FillGray(gray);
                    fillGray = gray;
                }

                content.FillRole(role);
            }

            private double Gray(string role) => Gray(colours.Of(role));

            // A print colour as a gray level: its luma (ITU-R BT.601), to four places; black is 0 and white 1.
            private static double Gray(Color colour)
                => Math.Round((0.299 * colour.R + 0.587 * colour.G + 0.114 * colour.B) / 255, 4, MidpointRounding.AwayFromZero);
        }
    }
}
