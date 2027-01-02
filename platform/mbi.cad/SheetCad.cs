using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using ACadSharp;
using ACadSharp.Entities;
using ACadSharp.IO;
using ACadSharp.Objects;
using ACadSharp.Tables;
using ACadSharp.Types.Units;
using ACadSharp.XData;
using CSMath;
using mbi.platform.drawing;
using Arc = mbi.platform.drawing.Arc;
using Layer = ACadSharp.Tables.Layer;
using SceneLayer = mbi.platform.drawing.Layer;
using Label = mbi.platform.drawing.Label;
using Dimension = mbi.platform.drawing.Dimension;
using Viewport = mbi.platform.drawing.Viewport;
using MeasurementUnits = ACadSharp.Header.MeasurementUnits;
using CadArc = ACadSharp.Entities.Arc;
using CadDimension = ACadSharp.Entities.Dimension;
using CadLine = ACadSharp.Entities.Line;
using Polyline = mbi.platform.drawing.Polyline;

namespace mbi.cad
{
    /// <summary>
    /// Writes a <see cref="Sheet"/> as one DWG or DXF document at <see cref="CadFormat.Version"/> (AC1032), through
    /// ACadSharp (#1106 T4, #1200).
    /// <list type="bullet">
    /// <item>The sheet is drawn in model space, one drawing unit to one millimetre of paper, from the sheet's lower left
    /// corner: <c>$INSUNITS</c> is 4 (millimetres) and <c>$MEASUREMENT</c> metric. Each viewport's scene is taken through its
    /// <see cref="PaperTransform"/> and cut to its rectangle, as the screen draws it. A label, a dimension, a marker and a
    /// symbol are not cut: each is written whole when its anchor (a dimension's two points) lies in the viewport, and left
    /// out when it does not.</item>
    /// <item>Each scene layer becomes the CAD layer <see cref="LayerName"/>: <see cref="PrintPalette.LayerPrefix"/>, its role, a hyphen
    /// and its id. A layer's lineweight is <see cref="PrintPalette.WeightMm"/> of its role. A line, an arc and a fill's
    /// outline carry <see cref="PrintPalette.PrintedMm"/> as the nearest standard lineweight wherever that is not the
    /// layer's. So a shape whose own role prints at another weight carries that weight, and a designated stroke sized on paper or at
    /// scale carries its own width (#1518). A hatch, a dimension and a leader print thin whatever their role
    /// (<see cref="PrintPalette"/>). No other stroke's own width is used on paper (#1106, the note "For T3 and T4" from
    /// #1133's gate).</item>
    /// <item>Text is MTEXT in the text style <see cref="TextStyleName"/>, Segoe UI's <see cref="FontFile"/>. A bold label's style is
    /// <see cref="BoldTextStyleName"/>, added with the first one (#2912).</item>
    /// <item>A <see cref="Dimension"/> is a native aligned DIMENSION from its From, To, Offset and Text, its text's side
    /// (<see cref="Dimension.TextSide"/>) in its dimension style and its text set where the screen stands it; a
    /// <see cref="Polygon"/>'s fill is a native HATCH from its <see cref="FillPattern"/>.</item>
    /// <item>An <see cref="ArcDimension"/> is a native ARC_DIMENSION, its block filled from its own parts, where the viewport
    /// draws it round and holds it whole; elsewhere its parts are written as plain entities, cut as the others are (#1371).</item>
    /// <item>Each layout's page setup has "Plot transparency" on, so a plot shows the bars through the concrete as the PDF
    /// does (#1779).</item>
    /// <item>An optional coordinate-system name (#1206) is kept in the XRECORD <see cref="CoordinateSystemKey"/> of the
    /// drawing's named-object dictionary, the place DWG and DXF both give an application's own data.</item>
    /// </list>
    /// The drawing file carries no notice: ACadSharp's MIT licence covers copies of the library, not the files it writes.
    /// Its notice is ACadSharp-LICENSE.txt beside this file, and shipping it with the add-in is #625's.
    /// </summary>
    public static class SheetCad
    {
        /// <summary>
        /// Files to save beside this DWG or DXF, keyed by relative filename. The name comes from the picture, so the drawings given one
        /// <paramref name="pictures"/> share each file, and a file never changes under another drawing.
        /// </summary>
        /// <param name="sheet">The sheet.</param>
        /// <param name="pictures">What the files' names start with, as the writer is given it, or null for "image".</param>
        /// <param name="shared">The bytes of the pictures met so far, kept once for many sheets.</param>
        public static IReadOnlyDictionary<string, byte[]> ImageFiles(Sheet sheet, string pictures = null, IDictionary<string, byte[]> shared = null)
        {
            if (sheet == null) throw new ArgumentNullException(nameof(sheet));
            return ImageFiles(sheet.Viewports.SelectMany(VisibleImages), pictures, shared);
        }

        internal static IEnumerable<SceneImage> Images(Scene scene)
            => scene.Layers.SelectMany(l => l.Primitives).OfType<SceneImage>();

        internal static IEnumerable<SceneImage> VisibleImages(Viewport viewport)
            => Images(viewport.Scene).Where(i => i.OnPaper(viewport.Transform) != null);

        internal static IReadOnlyDictionary<string, byte[]> ImageFiles(IEnumerable<SceneImage> images, string pictures = null, IDictionary<string, byte[]> shared = null)
        {
            var files = new Dictionary<string, byte[]>();
            foreach (ImageData data in images.GroupBy(i => i.Data.Key).Select(g => g.First().Data))
            {
                if (shared == null || !shared.TryGetValue(data.Key, out byte[] bytes))
                {
                    bytes = data.Bytes;
                    shared?.Add(data.Key, bytes);
                }
                files.Add(FileName(data, pictures), bytes);
            }
            return files;
        }

        private static string FileName(ImageData data, string pictures) =>
            (pictures == null ? "image-" + data.Key : pictures + " " + data.Key.Substring(0, 8)) + (data.IsJpeg ? ".jpg" : ".png");

        /// <summary>The text style name before adding the sheet's prefix.</summary>
        public const string TextStyleName = "Segoe UI";

        /// <summary>The text style's font file: Segoe UI, the font the screen and the PDF draw with.</summary>
        public const string FontFile = "segoeui.ttf";

        /// <summary>The bold labels' text style name before adding the sheet's prefix.</summary>
        public const string BoldTextStyleName = "Segoe UI Bold";

        /// <summary>The bold text style's font file.</summary>
        public const string BoldFontFile = "segoeuib.ttf";

        /// <summary>The key, in the drawing's named-object dictionary, of the XRECORD that holds the coordinate-system name (#1206).</summary>
        public const string CoordinateSystemKey = "MBI_COORDINATE_SYSTEM";

        /// <summary>The group code the coordinate-system name is kept under in its XRECORD: 1, a string.</summary>
        public const int CoordinateSystemCode = 1;

        /// <summary>The pattern name for <see cref="FillPattern.Hatch45"/> before adding the sheet's prefix.</summary>
        public const string Hatch45PatternName = "HATCH45";

        /// <summary>
        /// How far a curve's chords may stray from it on paper, in millimetres, where a curve is cut by its viewport or
        /// drawn under a vertical exaggeration and so cannot be a native ARC: <see cref="Flattening.SmallestTolerance"/>, a
        /// hundredth of a millimetre, far under any pen.
        /// </summary>
        public const double ChordToleranceMm = Flattening.SmallestTolerance;

        // The application name AutoCAD keeps a page setup's "Plot transparency" under, as extended data on the layout: 1 is on.
        // Without it a CAD program plots the concrete, a hatch 65 % transparent, solid black over the bars (#1779).
        internal const string PlotTransparencyKey = "PLOTTRANSPARENCY";

        // A device-independent pixel on paper: 1/96 inch.
        private const double MmPerDip = PaperTransform.MillimetresPerInch / 96;

        /// <summary>Builds the CAD document of a sheet.</summary>
        /// <param name="sheet">The sheet.</param>
        /// <param name="coordinateSystem">The name of the coordinate system the drawing's coordinates are in (#1206), kept as given; null, empty or white space for none.</param>
        /// <exception cref="ArgumentNullException"><paramref name="sheet"/> is null.</exception>
        public static CadDocument Build(Sheet sheet, string coordinateSystem = null)
        {
            if (sheet == null) throw new ArgumentNullException(nameof(sheet));
            return new Writer(coordinateSystem, sheet.Print).Draw(sheet);
        }

        /// <summary>Writes a sheet to a stream as a DWG file at <see cref="CadFormat.Version"/>.</summary>
        /// <param name="stream">The stream written to; the writer may close it.</param>
        /// <param name="sheet">The sheet.</param>
        /// <param name="coordinateSystem">The coordinate system's name, as <see cref="Build"/> takes it; null for none.</param>
        /// <exception cref="ArgumentNullException"><paramref name="stream"/> or <paramref name="sheet"/> is null.</exception>
        public static void WriteDwg(Stream stream, Sheet sheet, string coordinateSystem = null)
        {
            if (stream == null) throw new ArgumentNullException(nameof(stream));
            DwgWriter.Write(stream, Build(sheet, coordinateSystem), null, null);
        }

        /// <summary>
        /// Writes the DWG and returns a writer for its companion ASCII DXF. Both use the same document.
        /// Invoke the writer once, on the same thread. Each writer may close its own stream.
        /// </summary>
        public static Action<Stream> WriteDwgWithDxf(Stream stream, Sheet sheet, string pictures = null)
        {
            if (stream == null) throw new ArgumentNullException(nameof(stream));
            if (sheet == null) throw new ArgumentNullException(nameof(sheet));
            CadDocument document = new Writer(null, sheet.Print, pictures).Draw(sheet);
            DwgWriter.Write(stream, document, null, null);
            return dxf => DxfWriter.Write(dxf, document, false, null, null);
        }

        /// <summary>Writes a sheet to a stream as an ASCII DXF file at <see cref="CadFormat.Version"/>.</summary>
        /// <param name="stream">The stream written to; the writer may close it.</param>
        /// <param name="sheet">The sheet.</param>
        /// <param name="coordinateSystem">The coordinate system's name, as <see cref="Build"/> takes it; null for none.</param>
        /// <exception cref="ArgumentNullException"><paramref name="stream"/> or <paramref name="sheet"/> is null.</exception>
        public static void WriteDxf(Stream stream, Sheet sheet, string coordinateSystem = null)
        {
            if (stream == null) throw new ArgumentNullException(nameof(stream));
            DxfWriter.Write(stream, Build(sheet, coordinateSystem), false, null, null);
        }

        /// <summary>
        /// The CAD layer a scene layer is drawn on: <see cref="PrintPalette.LayerPrefix"/>, the role, a hyphen and the id, each
        /// character a CAD layer name refuses (&lt; &gt; / \ " : ; ? * | , = `) and each control character turned to "_".
        /// </summary>
        /// <param name="print">The sheet's print palette.</param>
        /// <param name="role">The scene layer's role.</param>
        /// <param name="layerId">The scene layer's id.</param>
        /// <exception cref="ArgumentNullException"><paramref name="role"/> or <paramref name="layerId"/> is null.</exception>
        public static string LayerName(PrintPalette print, string role, string layerId)
        {
            if (role == null) throw new ArgumentNullException(nameof(role));
            if (layerId == null) throw new ArgumentNullException(nameof(layerId));
            var name = new StringBuilder(print.LayerPrefix);
            foreach (char c in role + "-" + layerId) name.Append(c < ' ' || "<>/\\\":;?*|,=`".IndexOf(c) >= 0 ? '_' : c);
            return name.ToString();
        }

        /// <summary>The CAD lineweight <paramref name="role"/> prints at: <see cref="PrintPalette.WeightMm"/>, as the nearest standard lineweight.</summary>
        /// <param name="print">The sheet's print palette.</param>
        /// <param name="role">The role; null or unknown prints thin.</param>
        public static LineWeightType LineWeight(PrintPalette print, string role) => Nearest(print.WeightMm(role));

        /// <summary>The standard CAD lineweight nearest a width in millimetres; the narrower of two as near.</summary>
        private static LineWeightType Nearest(double mm)
        {
            double hundredths = mm * 100;
            return Enum.GetValues(typeof(LineWeightType)).Cast<LineWeightType>().Where(w => (short)w >= 0)
                       .OrderBy(w => Math.Abs((short)w - hundredths)).ThenBy(w => (short)w).First();
        }

        /// <summary>
        /// A fill's transparency in percent, as a CAD entity keeps it: 100 less the opacity's percent, rounded, at most 90,
        /// the most DWG and DXF hold.
        /// </summary>
        /// <param name="opacity">The opacity, 0 to 1.</param>
        public static short TransparencyPercent(double opacity)
            => (short)Math.Min(90, Math.Max(0, Math.Round((1 - opacity) * 100, MidpointRounding.AwayFromZero)));

        /// <summary>The text of an MTEXT, or of a dimension's text, as it reads: a backslash and braces escaped, a line feed a paragraph.</summary>
        internal static string MTextValue(string text)
            => text.Replace("\\", "\\\\").Replace("{", "\\{").Replace("}", "\\}").Replace("\r\n", "\n").Replace("\n", "\\P");

        // One sheet's writing: the document and the tables it fills as it goes.
        internal sealed class Writer
        {
            private readonly CadDocument document = CadFormat.NewDocument();
            private readonly Dictionary<string, Layer> layers = new Dictionary<string, Layer>(StringComparer.OrdinalIgnoreCase);
            private readonly Dictionary<LineKind, LineType> lineTypes = new Dictionary<LineKind, LineType>();
            private readonly Dictionary<(double Height, DimensionTextSide Side, bool Inside, double Scale, double Factor), DimensionStyle> dimensionStyles
                = new Dictionary<(double Height, DimensionTextSide Side, bool Inside, double Scale, double Factor), DimensionStyle>();
            private readonly DrawingPalette colours = PrintPalette.Colours();
            private readonly TextStyle textStyle;
            private TextStyle boldStyle;
            private DrawingPlace place;
            private BlockRecord target;
            private double Scale => place?.TextFactor ?? 1;
            internal CadDocument Document => document;
            private readonly PrintPalette print;

            private readonly string pictures;

            public Writer(string coordinateSystem, PrintPalette print, string pictures = null)
            {
                this.pictures = pictures;
                this.print = print;
                textStyle = new TextStyle(print.LayerPrefix + TextStyleName) { Filename = FontFile };
                document.TextStyles.Add(textStyle);

                // ACadSharp emits a default table style even on sheets without native tables.
                // Supply the defaults AutoCAD AUDIT otherwise restores in all three row types.
                var table = document.TableStyles.Single();
                foreach (var cell in new[] { table.TitleCellStyle, table.HeaderCellStyle, table.DataCellStyle })
                {
                    cell.TextStyle = document.TextStyles[TextStyle.DefaultName];
                    cell.TextHeight = 0.18;
                    cell.CellAlignment = TableStyle.CellAlignmentType.MiddleCenter; // DXF
                    cell.Alignment = (int)cell.CellAlignment;                       // DWG
                }

                document.Header.InsUnits = UnitsType.Millimeters;
                document.Header.MeasurementUnits = MeasurementUnits.Metric;
                document.Header.CurrentTextStyleName = textStyle.Name;
                foreach (Layout layout in document.Layouts)
                    layout.ExtendedData.Add(PlotTransparencyKey, new ExtendedData(new ExtendedDataRecord[] { new ExtendedDataInteger32(1) }));
                if (!string.IsNullOrWhiteSpace(coordinateSystem))
                {
                    var record = new XRecord(CoordinateSystemKey);
                    record.CreateEntry(CoordinateSystemCode, coordinateSystem);
                    document.RootDictionary.Add(record);
                }
            }

            public CadDocument Draw(Sheet sheet)
            {
                foreach (Viewport viewport in sheet.Viewports) DrawPaper(viewport, document.ModelSpace);
                if (definitions.Count > 0) document.UpdateImageReactors();
                return document;
            }

            internal void DrawPaper(Viewport viewport, BlockRecord block)
            {
                target = block;
                place = null;
                PaperTransform paper = viewport.Transform;
                // Test anchors in paper mm. Near a distant world origin, rounding a grown world bound
                // can move it a whole millimetre on paper (#1928). Keep the exact window for geometry.
                const double anchorToleranceMm = 1e-7;
                DrawScene(viewport.Scene, paper, paper.VisibleWorld(0), paper.Paper.Inflate(anchorToleranceMm, anchorToleranceMm));
            }

            internal void DrawModel(DrawingPlace drawing, PaperTransform paper)
            {
                target = document.ModelSpace;
                place = drawing;
                // Only the CAD viewports clip the model. Keep even ink outside every view.
                DrawScene(drawing.Drawing.Scene, paper, Bounds.Empty, Bounds.Empty);
            }

            private void DrawScene(Scene scene, PaperTransform paper, Bounds window, Bounds anchors)
            {
                foreach (SceneLayer layer in scene.Layers)
                {
                    Layer cad = LayerOf(layer);
                    foreach (Primitive primitive in layer.Primitives) Shape(primitive, cad, paper, window, anchors);
                }
            }

            private readonly Dictionary<string, ImageDefinition> definitions = new Dictionary<string, ImageDefinition>();

            private void Picture(ImageData data, Bounds box, Bounds visible, Layer layer)
            {
                if (!definitions.TryGetValue(data.Key, out ImageDefinition definition))
                {
                    definition = new ImageDefinition("image-" + data.Key)
                    {
                        FileName = @".\" + FileName(data, pictures),
                        Size = new XY(data.Width, data.Height),
                        DefaultSize = new XY(1, 1),
                        IsLoaded = true,
                    };
                    definitions.Add(data.Key, definition);
                }
                var image = new RasterImage(definition)
                {
                    InsertPoint = new XYZ(box.MinX, box.MinY, 0),
                    Size = definition.Size,
                    UVector = new XYZ(box.Width / data.Width, 0, 0),
                    VVector = new XYZ(0, box.Height / data.Height, 0),
                    Flags = ImageDisplayFlags.ShowImage | ImageDisplayFlags.ShowNotAlignedImage | ImageDisplayFlags.TransparencyIsOn,
                };
                // IMAGE boundary coordinates count pixels from the centre of the top left one, and down: its place and
                // vectors start at the bottom left. A boundary that counts up shows the wrong part of a cut picture.
                if (visible != box)
                {
                    image.ClippingState = true;
                    image.ClipMode = ClipMode.Outside;
                    image.Flags |= ImageDisplayFlags.UseClippingBoundary;
                }
                XY Pixel(double x, double y) => new XY((x - box.MinX) / image.UVector.X - 0.5,
                    (box.MaxY - y) / image.VVector.Y - 0.5);
                image.ClipBoundaryVertices.Add(Pixel(visible.MinX, visible.MaxY));
                image.ClipBoundaryVertices.Add(Pixel(visible.MaxX, visible.MinY));
                Add(image, layer, null, LineKind.Solid);
            }

            private Point2 Position(PaperTransform paper, Point2 point)
                => place == null ? paper.ToPaper(point) : place.ToModel(point);

            private double Length(PaperTransform paper, double size, SizeUnit unit)
                => paper.PaperLength(size, unit) * Scale;

            private Layer LayerOf(SceneLayer layer)
            {
                string name = LayerName(print, layer.Role, layer.Id);
                if (!layers.TryGetValue(name, out Layer cad))
                {
                    cad = new Layer(name) { Color = new Color(7), LineWeight = LineWeight(print, layer.Role) };
                    document.Layers.Add(cad);
                    layers.Add(name, cad);
                }

                return cad;
            }

            private void Shape(Primitive primitive, Layer layer, PaperTransform paper, Bounds window, Bounds anchors)
            {
                bool OnPaper(Point2 anchor) => place != null || anchors.Contains(paper.ToPaper(anchor));

                // Generated parts (for example an arc dimension's ticks) may reach past the scene's extents.
                if (place != null) window = primitive.Bounds;

                switch (primitive)
                {
                    case SceneImage image:
                        if (place != null)
                        {
                            Bounds full = SceneImage.Fit(image.Mapped(place.ToModel), image.Data);
                            Picture(image.Data, full, full, layer);
                        }
                        else
                        {
                            SceneImage placed = image.OnPaper(paper);
                            if (placed != null) Picture(image.Data, placed.FullBounds, placed.Bounds, layer);
                        }
                        return;
                    case Polyline line:
                        Lines(line.Points, line.Closed, line.Stroke, layer, paper, window);
                        return;
                    case Arc arc:
                        Curve(arc, layer, paper, window);
                        return;
                    case Polygon area:
                        Area(area, layer, paper, window);
                        return;
                    case Label label:
                        if (OnPaper(label.Anchor)) Text(label, layer, paper);
                        return;
                    case Dimension dimension:
                        if (OnPaper(dimension.From) && OnPaper(dimension.To)) Measure(dimension, layer, paper);
                        return;
                    case ArcDimension arcDimension:
                        if (paper.VerticalExaggeration == 1 && window.Contains(arcDimension.Bounds))
                            ArcMeasure(arcDimension, layer, paper);
                        else
                            foreach (Primitive part in arcDimension.Parts(paper.View)) Shape(part, layer, paper, window, anchors);
                        return;
                    case Marker marker:
                        if (OnPaper(marker.Point)) Mark(marker, layer, paper);
                        return;
                    case Symbol symbol:
                        if (OnPaper(symbol.Anchor)) Sign(symbol, layer, paper);
                        return;
                    default:
                        throw new InvalidOperationException("The CAD writer has no drawing for " + primitive.GetType().Name + ".");
                }
            }

            // A polyline cut to the viewport: one LWPOLYLINE a piece, closed where the viewport holds a closed one whole.
            private void Lines(IReadOnlyList<Point2> points, bool closed, StrokeStyle stroke, Layer layer, PaperTransform paper, Bounds window)
            {
                foreach (IReadOnlyList<Point2> piece in Clipping.Polyline(points, closed, window))
                {
                    bool whole = closed && piece.Count > 2 && piece[0] == piece[piece.Count - 1];
                    IEnumerable<Point2> vertices = whole ? piece.Take(piece.Count - 1) : piece;
                    // A piece that meets the viewport's edge at a vertex starts or ends on that vertex twice: kept once.
                    List<Point2> distinct = vertices.Where((p, i) => i == 0 || p != piece[i - 1]).ToList();
                    if (distinct.Count < 2) continue;
                    var polyline = new LwPolyline(distinct.Select(p => new LwPolyline.Vertex(XY(Position(paper, p))))) { IsClosed = whole };
                    // A geometric width keeps square ends and does not quantise the bar to a CAD pen weight.
                    if (stroke.FlatEnds) polyline.ConstantWidth = Length(paper, stroke.Width, stroke.Unit);
                    Stroked(polyline, layer, stroke, paper);
                }
            }

            // An arc: a native ARC or CIRCLE where the viewport holds it whole and draws it round; else its chords.
            private void Curve(Arc arc, Layer layer, PaperTransform paper, Bounds window)
            {
                bool full = Math.Abs(arc.SweepAngle) >= 2 * Math.PI;
                if (paper.VerticalExaggeration == 1 && window.Contains(arc.Bounds))
                {
                    XYZ centre = XYZ(Position(paper, arc.Centre));
                    double radius = Length(paper, arc.Radius, SizeUnit.World);
                    if (full)
                    {
                        Stroked(new Circle(centre, radius), layer, arc.Stroke, paper);
                    }
                    else
                    {
                        (double start, double end) = Counterclockwise(arc.StartAngle, arc.SweepAngle);
                        Stroked(new CadArc(centre, radius, Turn(start), Turn(end)), layer, arc.Stroke, paper);
                    }

                    return;
                }

                IReadOnlyList<Point2> chords = Flattening.Arc(arc.Centre, arc.Radius, arc.StartAngle, arc.SweepAngle, paper.View, window, ChordToleranceMm);
                // A whole circle's chords end back on its first point: drawn closed without that last point, so no vertex
                // repeats, whole or cut.
                if (full && chords.Count > 3) chords = chords.Take(chords.Count - 1).ToList();
                Lines(chords, full, arc.Stroke, layer, paper, window);
            }

            // A stroke's line: its printed width, its role's colour in print and its line type. A dashed polyline carries its
            // dashes on round its corners (DXF code 70, 128), as the PDF does: without the flag a CAD program starts them
            // again at every vertex, and a curve drawn as short pieces comes out in uneven dashes (#1781).
            private void Stroked(Entity entity, Layer layer, StrokeStyle stroke, PaperTransform paper)
            {
                entity.Color = ColourOf(stroke.Role);
                if (stroke.Kind != LineKind.Solid && entity is LwPolyline polyline) polyline.Flags |= LwPolylineFlags.Plinegen;
                Add(entity, layer, Nearest(print.PrintedMm(stroke, paper)), stroke.Kind);
            }

            // An area: its fill as a HATCH of its loops cut to the viewport, then each loop's stroke.
            private void Area(Polygon area, Layer layer, PaperTransform paper, Bounds window)
            {
                var loops = new List<IReadOnlyList<Point2>> { area.Outer };
                loops.AddRange(area.Holes);
                if (area.FillRole != null)
                {
                    List<IReadOnlyList<Point2>> inside = window.Contains(area.Bounds)
                        ? loops
                        : loops.Select(loop => Clipping.Loop(loop, window)).Where(loop => loop.Count >= 3).ToList();
                    if (inside.Count > 0)
                        Fill(inside.Select(loop => (IReadOnlyList<XYZ>)loop.Select(p => XYZ(Position(paper, p))).ToList()).ToList(),
                             area.Pattern, area.FillRole, layer, Position(paper, new Point2(0, 0)),
                             area.Opacity);
                }

                if (area.Stroke.HasValue)
                    foreach (IReadOnlyList<Point2> loop in loops) Lines(loop, true, area.Stroke.Value, layer, paper, window);
            }

            // A HATCH of closed loops on paper, filled by the even-odd rule: SOLID, or HATCH45's lines in phase with `origin`.
            // An `opacity` under 1 is written as the hatch's transparency: a Polygon's solid fill is its role's colour at
            // Polygon.FillOpacity (0.35), so 65 % transparent, as the screen and the PDF draw it.
            private void Fill(IReadOnlyList<IReadOnlyList<XYZ>> loops, FillPattern pattern, string role, Layer layer, Point2 origin, double opacity)
            {
                var hatch = new Hatch { Style = HatchStyleType.Normal };
                for (int i = 0; i < loops.Count; i++)
                {
                    var path = new Hatch.BoundaryPath { Flags = (i == 0 ? BoundaryPathFlags.External : BoundaryPathFlags.Default) | BoundaryPathFlags.Polyline };
                    path.Edges.Add(new Hatch.BoundaryPath.Polyline(loops[i], true));
                    hatch.Paths.Add(path);
                }

                if (pattern == FillPattern.Hatch45)
                {
                    // Lines rising at 45° on paper, Polygon.HatchSpacingDip apart square to them, as Hatching.Lines lays them
                    // out; a user-defined pattern (DXF code 76 = 0), its offset given in the drawing's axes as DXF keeps it.
                    double spacing = Polygon.HatchSpacingDip * MmPerDip * Scale, angle = Math.PI / 4;
                    var line = new HatchPattern.Line
                    {
                        Angle = angle,
                        BasePoint = new XY(origin.X, origin.Y),
                        Offset = new XY(-spacing * Math.Sin(angle), spacing * Math.Cos(angle)),
                    };
                    var hatchPattern = new HatchPattern(print.LayerPrefix + Hatch45PatternName);
                    hatchPattern.Lines.Add(line);
                    hatch.IsSolid = false;
                    hatch.PatternType = HatchPatternType.PatternFill;
                    hatch.Pattern = hatchPattern;
                    hatch.PatternAngle = 0;
                    hatch.PatternScale = 1;
                }
                else
                {
                    hatch.IsSolid = true;
                    hatch.PatternType = HatchPatternType.SolidFill;
                    hatch.Pattern = HatchPattern.Solid;
                }

                hatch.Color = ColourOf(role);
                if (opacity < 1) hatch.Transparency = new Transparency(TransparencyPercent(opacity));
                Add(hatch, layer, null, LineKind.Solid);
            }

            // ACadSharp's default (None) makes AutoCAD repair DWG text on AUDIT, including text inside dimension blocks.
            private const LineSpacingStyleType TextSpacingStyle = LineSpacingStyleType.AtLeast;

            // A label: an MTEXT whose attachment point is the label's alignment, over a background mask for a halo.
            private void Text(Label label, Layer layer, PaperTransform paper) => Add(TextOf(label, paper), layer, label.Role, LineKind.Solid);

            private MText TextOf(Label label, PaperTransform paper)
            {
                double height = Length(paper, label.Size, label.Unit), angle = paper.ToPaperAngle(label.Angle);
                // The offset can be under 0, which PaperLength refuses: it is taken by the length of one unit.
                double unit = Length(paper, 1, label.Unit), across = label.OffsetAcross * unit;
                Point2 at = Position(paper, label.Anchor), beside = new Point2(at.X + across * Math.Cos(angle), at.Y + across * Math.Sin(angle));
                var text = new MText
                {
                    InsertPoint = XYZ(Up(beside, LettersUp(label.Alignment) * height / Label.CapHeightPerEm + label.OffsetUp * unit, angle)),
                    Height = height,
                    LineSpacingStyle = TextSpacingStyle,
                    LineSpacing = LineSpacing,
                    // MTEXT keeps its direction as the x axis's direction vector (DXF code 11).
                    AlignmentPoint = new XYZ(Math.Cos(angle), Math.Sin(angle), 0),
                    AttachmentPoint = Attachment(label.Alignment),
                    Value = MTextValue(label.Text),
                    Style = label.Bold ? Bold() : textStyle,
                };
                if (label.Halo)
                {
                    // The halo's band on every side, as a share of the text's height: a mask the background's colour.
                    text.BackgroundFillFlags = BackgroundFillFlags.UseBackgroundFillColor | BackgroundFillFlags.UseDrawingWindowColor;
                    text.BackgroundScale = Math.Min(5, Math.Max(1, 1 + 2 * Label.HaloDip * MmPerDip * Scale / height));
                }

                return text;
            }

            // The bold text style, added when the first bold label asks for it: a drawing without one stays as it was.
            private TextStyle Bold()
            {
                if (boldStyle == null)
                {
                    boldStyle = new TextStyle(print.LayerPrefix + BoldTextStyleName) { Filename = BoldFontFile };
                    document.TextStyles.Add(boldStyle);
                }
                return boldStyle;
            }

            // How far up an MTEXT stands from its label's anchor, in ems, so that its letters print where the PDF's do (#1780).
            // The label's alignment places the font's box; an MTEXT's places its letters, from the last line's baseline to the
            // first line's capitals.
            private static double LettersUp(LabelAlignment alignment)
            {
                const double top = Label.CapHeightPerEm - Label.AscentPerEm, bottom = Label.DescentPerEm;
                switch (alignment)
                {
                    case LabelAlignment.TopLeft:
                    case LabelAlignment.TopCentre:
                    case LabelAlignment.TopRight:
                        return top;
                    case LabelAlignment.BottomLeft:
                    case LabelAlignment.BottomCentre:
                    case LabelAlignment.BottomRight:
                        return bottom;
                    default:
                        return (top + bottom) / 2;
                }
            }

            // An MTEXT's lines stand 5/3 of its height apart at a spacing of 1 (the DXF reference, code 44): this many times
            // that is the font's own line, as the PDF's and the screen's.
            private const double LineSpacing = (Label.AscentPerEm + Label.DescentPerEm) / Label.CapHeightPerEm * 3 / 5;

            // A place on paper moved up as a text at an angle reads.
            private static Point2 Up(Point2 place, double by, double angle)
                => new Point2(place.X - by * Math.Sin(angle), place.Y + by * Math.Cos(angle));

            // An arc dimension (#1328 part a3, #1371): a native ARC_DIMENSION of the measured arc on paper, its arc through
            // the dimension arc's middle, the module's text and #1335's style, its text where the screen stands it, and
            // its picture the drawing core's own (Picture).
            private void ArcMeasure(ArcDimension arcDimension, Layer layer, PaperTransform paper)
            {
                (double start, double end) = Counterclockwise(arcDimension.StartAngle, arcDimension.SweepAngle);
                Point2 centre = arcDimension.Centre;
                double radius = arcDimension.Radius, reach = radius + arcDimension.Offset;
                double height = paper.PaperLength(arcDimension.Size, arcDimension.Unit);
                var cad = new DimensionArc
                {
                    Center = XYZ(Position(paper, centre)),
                    StartAngle = Turn(start),
                    EndAngle = Turn(end),
                    FirstPoint = XYZ(Position(paper, Arc.PointAt(centre, radius, start))),
                    SecondPoint = XYZ(Position(paper, Arc.PointAt(centre, radius, end))),
                    DefinitionPoint = XYZ(Position(paper, Arc.PointAt(centre, reach, (start + end) / 2))),
                    Text = MTextValue(arcDimension.Text),
                    Style = DimensionStyleOf(height, DimensionTextSide.Above),
                    IsPartial = false,
                    HasLeader = false,
                };

                IReadOnlyList<Primitive> parts = arcDimension.Parts(paper.View);
                Label text = parts.OfType<Label>().LastOrDefault();
                if (text != null)
                {
                    // The text's box stands on its anchor (bottom centre) or hangs from it (top centre), as ArcParts puts it.
                    cad.IsTextUserDefinedLocation = true;
                    cad.TextMiddlePoint = XYZ(LettersMiddle(text, text.Alignment != LabelAlignment.TopCentre, paper));
                }

                Add(cad, layer, null, LineKind.Solid);
                Picture(cad, parts, layer, paper);
            }

            // A dimension's picture: its anonymous *D block, which a CAD program shows until it works the dimension out again
            // from its style, filled with the drawing core's own parts, taken to paper. ACadSharp's own picture
            // of a straight dimension has no ticks and lays its text level, over the line (#1780), and it draws none for an arc
            // dimension; so that a file looks as the PDF does, neither is kept. The text goes in first: its background mask is a
            // box, not the letters' outline as the PDF's halo, and would hide the dimension's own line beside it.
            private void Picture(CadDimension cad, IReadOnlyList<Primitive> parts, Layer layer, PaperTransform paper, bool placed = false)
            {
                cad.UpdateBlock();
                cad.Block.Entities.Clear();
                // A text placed away keeps the parts' order, as in SheetPdf: its leader runs up through it, under its mask.
                foreach (Primitive part in parts.OrderBy(p => p is Label && !placed ? 0 : 1))
                {
                    Entity entity;
                    switch (part)
                    {
                        case Polyline line:
                            entity = new LwPolyline(line.Points.Select(p => new LwPolyline.Vertex(XY(Position(paper, p))))) { IsClosed = line.Closed };
                            break;
                        case Arc arc:
                            (double from, double to) = Counterclockwise(arc.StartAngle, arc.SweepAngle);
                            entity = new CadArc(XYZ(Position(paper, arc.Centre)), Length(paper, arc.Radius, SizeUnit.World),
                                                Turn(from), Turn(to));
                            break;
                        case Label label:
                            entity = TextOf(label, paper);
                            break;
                        default:
                            throw new InvalidOperationException("The CAD writer has no drawing for a dimension's " + part.GetType().Name + ".");
                    }

                    // Each part prints as the dimension does: thin, in the colour of the block's insert.
                    entity.Layer = layer;
                    entity.LineWeight = Nearest(PrintPalette.ThinMm);
                    entity.Color = Color.ByBlock;
                    cad.Block.Entities.Add(entity);
                }
            }

            // A dimension: a native aligned DIMENSION between From and To on paper, its line through the paper point of the
            // scene's offset line, and the module's text where the screen stands it. Under an exaggeration that line stays
            // parallel to From → To. A line on the right of its first point → second point is written with the two points the
            // other way round, so it is always on their left: the text is the module's, and the distance is the same either
            // way. Its picture is the drawing core's own (Picture).
            private void Measure(Dimension dimension, Layer layer, PaperTransform paper)
            {
                Point2 from = Position(paper, dimension.From), to = Position(paper, dimension.To);
                // The scene's dimension line, by the drawing core's own rule (DimensionLayout.Ends), taken to paper.
                Point2 end = Position(paper, DimensionLayout.Ends(dimension.From, dimension.To, dimension.Offset).B);
                double ux = to.X - from.X, uy = to.Y - from.Y, along = Math.Sqrt(ux * ux + uy * uy);
                double offset = (end.X - to.X) * -uy / along + (end.Y - to.Y) * ux / along;
                if (offset < 0)
                {
                    Point2 first = from;
                    from = to;
                    to = first;
                    ux = -ux;
                    uy = -uy;
                    offset = -offset;
                }

                double nx = -uy / along, ny = ux / along;
                double height = paper.PaperLength(dimension.Size, dimension.Unit);
                var cad = new DimensionAligned(XYZ(from), XYZ(to))
                {
                    DefinitionPoint = new XYZ(to.X + nx * offset, to.Y + ny * offset, 0),
                    Text = MTextValue(dimension.Text),
                    Style = DimensionStyleOf(height, dimension.TextSide, dimension.LineBreak > 0,
                                             place?.DimensionFactor(dimension.From, dimension.To) ?? 1),
                };
                Add(cad, layer, null, LineKind.Solid);
                IReadOnlyList<Primitive> parts = dimension.Parts(paper.View);
                // Too small for its paper view to draw: no parts, and no place for its text. The picture is ACadSharp's.
                if (parts.Count == 0)
                {
                    cad.UpdateBlock();
                    foreach (MText text in cad.Block.Entities.OfType<MText>()) text.LineSpacingStyle = TextSpacingStyle;
                    return;
                }

                // The text's place is made the dimension's own, so that it keeps it when a CAD program works the dimension out
                // again: CAD reads the side from the two points' order, which may be the other way round here.
                cad.IsTextUserDefinedLocation = true;
                cad.TextMiddlePoint = XYZ(dimension.TextAt.HasValue
                    ? Position(paper, dimension.TextAt.Value)
                    : dimension.LineBreak > 0 ? LettersCentre((Label)parts[parts.Count - 1], paper)
                    : LettersMiddle((Label)parts[parts.Count - 1], dimension.TextSide != DimensionTextSide.Below, paper));
                Picture(cad, parts, layer, paper, dimension.TextAt.HasValue);
            }

            // The middle of a text's letters on paper, from an anchor on its box's bottom edge (`up`) or its top edge.
            private Point2 LettersMiddle(Label text, bool up, PaperTransform paper)
            {
                double height = Length(paper, text.Size, text.Unit);
                double letters = LettersUp(up ? LabelAlignment.BottomCentre : LabelAlignment.TopCentre) * height / Label.CapHeightPerEm;
                return Up(Position(paper, text.Anchor), letters + (up ? height : -height) / 2, paper.ToPaperAngle(text.Angle));
            }

            // The same for a text centred on its anchor, as it stands in a break of its line.
            private Point2 LettersCentre(Label text, PaperTransform paper)
                => Up(Position(paper, text.Anchor), LettersUp(LabelAlignment.Centre) * Length(paper, text.Size, text.Unit) / Label.CapHeightPerEm,
                      paper.ToPaperAngle(text.Angle));

            // An arc's two ends as a CAD arc takes them, counter-clockwise from the smaller: a negative sweep starts
            // where it ends.
            private static (double Start, double End) Counterclockwise(double startAngle, double sweepAngle)
            {
                double start = sweepAngle > 0 ? startAngle : startAngle + sweepAngle;
                return (start, start + Math.Abs(sweepAngle));
            }

            // A marker on paper: a dot is a SOLID hatch round, a ring a CIRCLE, a cross two LINEs.
            private void Mark(Marker marker, Layer layer, PaperTransform paper)
            {
                Point2 at = Position(paper, marker.Point);
                double r = Length(paper, marker.Size, marker.Unit) / 2;
                switch (marker.Kind)
                {
                    case MarkerKind.Dot:
                        var hatch = new Hatch { IsSolid = true, PatternType = HatchPatternType.SolidFill, Pattern = HatchPattern.Solid, Color = ColourOf(marker.Role) };
                        var path = new Hatch.BoundaryPath { Flags = BoundaryPathFlags.External };
                        path.Edges.Add(new Hatch.BoundaryPath.Arc { Center = new XY(at.X, at.Y), Radius = r, StartAngle = 0, EndAngle = 2 * Math.PI, CounterClockWise = true });
                        hatch.Paths.Add(path);
                        Add(hatch, layer, marker.Role, LineKind.Solid);
                        return;
                    case MarkerKind.Ring:
                        Add(new Circle(XYZ(at), r), layer, marker.Role, LineKind.Solid);
                        return;
                    case MarkerKind.Cross:
                        Add(new CadLine(new XYZ(at.X - r, at.Y, 0), new XYZ(at.X + r, at.Y, 0)), layer, marker.Role, LineKind.Solid);
                        Add(new CadLine(new XYZ(at.X, at.Y - r, 0), new XYZ(at.X, at.Y + r, 0)), layer, marker.Role, LineKind.Solid);
                        return;
                    default:
                        throw new InvalidOperationException("The CAD writer has no drawing for the marker " + marker.Kind + ".");
                }
            }

            // A symbol on paper, from the proportions the screen draws it with (SymbolLayout, y up): a north arrow's filled
            // head and its N, or a scale bar's line, end ticks and length in metres.
            private void Sign(Symbol symbol, Layer layer, PaperTransform paper)
            {
                Point2 at = Position(paper, symbol.Anchor);
                double s = Length(paper, symbol.Size, SizeUnit.Device), x = at.X, y = at.Y;
                if (symbol.Kind == SymbolKind.NorthArrow)
                {
                    Fill(new[]
                    {
                        (IReadOnlyList<XYZ>)SymbolLayout.NorthArrowHead.Select(p => new XYZ(x + p.Across * s, y + p.Up * s, 0)).ToList(),
                    }, FillPattern.Solid, null, layer, at, 1);
                    Caption("N", x, y + SymbolLayout.NorthArrowHead[0].Up * s, s * SymbolLayout.NorthEm, layer);
                    return;
                }

                if (symbol.Kind != SymbolKind.ScaleBar)
                    throw new InvalidOperationException("The CAD writer has no drawing for the symbol " + symbol.Kind + ".");
                double tick = s * SymbolLayout.ScaleBarTick;
                Add(new CadLine(new XYZ(x, y, 0), new XYZ(x + s, y, 0)), layer, null, LineKind.Solid);
                Add(new CadLine(new XYZ(x, y - tick, 0), new XYZ(x, y + tick, 0)), layer, null, LineKind.Solid);
                Add(new CadLine(new XYZ(x + s, y - tick, 0), new XYZ(x + s, y + tick, 0)), layer, null, LineKind.Solid);
                Caption(SymbolLayout.ScaleBarText(s / Scale / paper.Scale), x + s / 2, y + s * SymbolLayout.ScaleBarTextLift, s * SymbolLayout.ScaleBarEm, layer);
            }

            // A symbol's text, its bottom centre at (x, y).
            private void Caption(string value, double x, double y, double em, Layer layer)
            {
                Add(new MText
                {
                    InsertPoint = new XYZ(x, y + LettersUp(LabelAlignment.BottomCentre) * em, 0),
                    Height = em * Label.CapHeightPerEm,
                    LineSpacingStyle = TextSpacingStyle,
                    AttachmentPoint = AttachmentPointType.BottomCenter,
                    Value = MTextValue(value),
                    Style = textStyle,
                }, layer, null, LineKind.Solid);
            }

            // Puts an entity on its layer, in the line type of `kind`, at `role`'s weight where that is not the layer's.
            // A role with a colour of its own in print, as a sheet block's gray captions, takes it here too (#1796).
            // A null role is a hatch's, a dimension's or a leader's line, which prints thin.
            private void Add(Entity entity, Layer layer, string role, LineKind kind)
            {
                if (role != null) entity.Color = ColourOf(role);
                Add(entity, layer, role == null ? Nearest(PrintPalette.ThinMm) : LineWeight(print, role), kind);
            }

            // Puts an entity on its layer, in the line type of `kind`, at `weight` where that is not the layer's: a stroke's
            // printed width (PrintPalette.PrintedMm) as the nearest standard lineweight.
            private void Add(Entity entity, Layer layer, LineWeightType weight, LineKind kind)
            {
                entity.Layer = layer;
                entity.LineWeight = weight == layer.LineWeight ? LineWeightType.ByLayer : weight;
                if (kind != LineKind.Solid) entity.LineType = LineTypeOf(kind);
                target.Entities.Add(entity);
            }

            private Color ColourOf(string role)
            {
                System.Drawing.Color colour = colours.Of(role);
                return colour.R == 0 && colour.G == 0 && colour.B == 0 ? Color.ByLayer : new Color(colour.R, colour.G, colour.B);
            }

            // A dashed line type in paper millimetres, from LinePattern's DIP: the prefix and the kind's name in capitals.
            private LineType LineTypeOf(LineKind kind)
            {
                if (lineTypes.TryGetValue(kind, out LineType type)) return type;
                type = new LineType(print.LayerPrefix + kind.ToString().ToUpperInvariant()) { Description = kind + ", ISO 128-2 on paper" };
                IReadOnlyList<double> dip = LinePattern.Dip(kind);
                for (int i = 0; i < dip.Count; i++) type.AddSegment(new LineType.Segment { Length = (i % 2 == 0 ? 1 : -1) * dip[i] * MmPerDip });
                document.LineTypes.Add(type);
                lineTypes.Add(kind, type);
                return type;
            }

            // One dimension style a text height and a text side (#1328 part a1), "DIM-" and the height in millimetres, and
            // "-BELOW" for text that stands below its line, "-INSIDE" for text in a break of it (#2520): the text above or below the line as it reads, ticks, not arrows,
            // and DimensionLayout's gap and overshoot, in the Segoe UI text style. CAD's above and below are in the text's
            // reading frame, as DimensionTextSide's are, so the style keeps the side when a CAD program recomputes a dimension
            // whose two points are written the other way round. The stored picture is the drawing core's own parts
            // (Picture), so it keeps that side too.
            private DimensionStyle DimensionStyleOf(double height, DimensionTextSide side, bool inside = false, double factor = 1)
            {
                double key = Math.Round(height, 3);
                if (dimensionStyles.TryGetValue((key, side, inside, Scale, factor), out DimensionStyle style)) return style;
                bool below = side == DimensionTextSide.Below;
                string name = print.LayerPrefix + "DIM-" + key.ToString("0.###", CultureInfo.InvariantCulture) + (inside ? "-INSIDE" : below ? "-BELOW" : "");
                if (place != null) name += "-" + dimensionStyles.Count.ToString(CultureInfo.InvariantCulture);
                style = new DimensionStyle(name)
                {
                    TextHeight = key,
                    ScaleFactor = Scale,
                    LinearScaleFactor = factor,
                    Style = textStyle,
                    TextVerticalAlignment = inside ? DimensionTextVerticalAlignment.Centered : below ? DimensionTextVerticalAlignment.Below : DimensionTextVerticalAlignment.Above,
                    TickSize = DimensionLayout.TickDip * MmPerDip,
                    ExtensionLineOffset = DimensionLayout.GapDip * MmPerDip,
                    ExtensionLineExtension = DimensionLayout.OvershootDip * MmPerDip,
                    DimensionLineGap = Label.HaloDip * MmPerDip,
                    DimensionLineWeight = Nearest(PrintPalette.ThinMm),
                    ExtensionLineWeight = Nearest(PrintPalette.ThinMm),
                };
                document.DimensionStyles.Add(style);
                dimensionStyles.Add((key, side, inside, Scale, factor), style);
                return style;
            }

            private static AttachmentPointType Attachment(LabelAlignment alignment)
            {
                switch (alignment)
                {
                    case LabelAlignment.TopLeft: return AttachmentPointType.TopLeft;
                    case LabelAlignment.TopCentre: return AttachmentPointType.TopCenter;
                    case LabelAlignment.TopRight: return AttachmentPointType.TopRight;
                    case LabelAlignment.MiddleLeft: return AttachmentPointType.MiddleLeft;
                    case LabelAlignment.Centre: return AttachmentPointType.MiddleCenter;
                    case LabelAlignment.MiddleRight: return AttachmentPointType.MiddleRight;
                    case LabelAlignment.BottomLeft: return AttachmentPointType.BottomLeft;
                    case LabelAlignment.BottomCentre: return AttachmentPointType.BottomCenter;
                    case LabelAlignment.BottomRight: return AttachmentPointType.BottomRight;
                    default: throw new InvalidOperationException("No attachment for a label aligned " + alignment + ".");
                }
            }

            // An angle in [0, 2π).
            private static double Turn(double angle)
            {
                double turn = angle % (2 * Math.PI);
                return turn < 0 ? turn + 2 * Math.PI : turn;
            }

            private static XY XY(Point2 p) => new XY(p.X, p.Y);

            private static XYZ XYZ(Point2 p) => new XYZ(p.X, p.Y, 0);
        }
    }
}
