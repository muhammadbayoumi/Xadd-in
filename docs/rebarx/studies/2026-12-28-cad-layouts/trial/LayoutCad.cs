using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using ACadSharp;
using ACadSharp.Blocks;
using ACadSharp.Entities;
using ACadSharp.Header;
using ACadSharp.IO;
using ACadSharp.Objects;
using ACadSharp.Tables;
using ACadSharp.XData;
using CSMath;
using mbi.cad;
using mbi.platform.drawing;
using CadArc = ACadSharp.Entities.Arc;
using CadDimension = ACadSharp.Entities.Dimension;
using CadLayer = ACadSharp.Tables.Layer;
using CadViewport = ACadSharp.Entities.Viewport;
using Sheet = mbi.platform.drawing.Sheet;
using Viewport = mbi.platform.drawing.Viewport;

// How a set of sheets becomes CAD layouts, tried on the product's own writer: SheetCad.Build draws every viewport in paper
// millimetres, as today, and this moves what it drew. A paper space viewport's entities go to the sheet's layout; a drawing's
// entities stay in model space, 1:n times as large, so that a millimetre there is a millimetre of the pile, and the layout
// looks at them through a CAD viewport at 1:n. It knows no product: it is given sheets, a frame and names.
internal static class LayoutCad
{
    public const string ViewportLayer = "RX-VIEWPORT";

    // One sheet as a layout: the layout's name, its paper space without the frame, and its drawings.
    public sealed class Page
    {
        public string Name;
        public Sheet Sheet;
        public ISet<string> PaperIds;      // the ids of the viewports that are paper space
    }

    // What the trial wrote for one drawing, for Program to check against what is read back.
    public sealed class Written
    {
        public string Layout, Id;
        public double Ratio, Exaggeration;
        public Bounds Paper;
        public int Entities;
    }

    // `framePath` attaches the frame as an xref by that path, `frame` writes it whole in each layout; one of them is given.
    public static CadDocument Build(IReadOnlyList<Page> pages, SheetSize size, string framePath, Scene frame, string blockName, List<Written> written)
    {
        // Every viewport of every sheet through the product's writer in one go, so that they share its layers and styles.
        var parts = new List<(int Page, Viewport View, bool Paper)>();
        for (int i = 0; i < pages.Count; i++)
        {
            if (frame != null) parts.Add((i, Viewport.PaperSpace(i + ":frame", frame, size), true));
            foreach (Viewport v in pages[i].Sheet.Viewports)
                parts.Add((i, new Viewport(i + ":" + v.Id, v.Scene, v.Transform), pages[i].PaperIds.Contains(v.Id)));
        }
        CadDocument document = SheetCad.Build(new Sheet(size, parts.Select(p => p.View).ToList()));
        List<Entity> all = document.Entities.ToList();
        // A layout's dashes are measured on paper whatever its viewport's scale, so the product's dash lengths hold as they are.
        // That is PSLTSCALE 1, which the library calls Normal: its Viewport writes 0, as AutoCAD's own prompt showed.
        document.Header.PaperSpaceLineTypeScaling = SpaceLineTypeScaling.Normal;

        var hidden = new CadLayer(ViewportLayer) { PlotFlag = false };
        document.Layers.Add(hidden);
        BlockRecord xref = null;
        if (framePath != null)
        {
            xref = new BlockRecord(blockName, framePath);
            document.BlockRecords.Add(xref);
        }

        // The model's drawings stand as they do on their sheet, moved apart by the largest scale among them, so that no two meet;
        // each sheet's stand right of the one before.
        double spread = parts.Where(p => !p.Paper).Select(p => p.View.Transform.Ratio).DefaultIfEmpty(1).Max();
        var layouts = new List<Layout>();
        for (int i = 0; i < pages.Count; i++) layouts.Add(LayoutOf(document, pages[i].Name, i, size));

        int next = 0;
        var styles = new Dictionary<(DimensionStyle, double, double), DimensionStyle>();
        foreach ((int page, Viewport view, bool paper) in parts)
        {
            int count = SheetCad.Build(new Sheet(size, new[] { view })).Entities.Count;
            List<Entity> mine = all.GetRange(next, count);
            next += count;
            Layout layout = layouts[page];
            if (paper)
            {
                foreach (Entity e in mine)
                {
                    document.Entities.Remove(e);
                    layout.AssociatedBlock.Entities.Add(e);
                }
                continue;
            }

            double n = view.Transform.Ratio, ve = view.Transform.VerticalExaggeration;
            Point2 on = view.Paper.Centre;
            var centre = new XY((on.X + page * (size.Width + 50)) * spread, on.Y * spread);
            XYZ To(XYZ p) => new XYZ(centre.X + (p.X - on.X) * n, centre.Y + (p.Y - on.Y) * n, 0);
            foreach (Entity e in mine) Enlarge(document, e, To, n, ve, styles);
            layout.AddViewport(new CadViewport
            {
                Center = new XYZ(on.X, on.Y, 0), Width = view.Paper.Width, Height = view.Paper.Height,
                ViewCenter = centre, ViewHeight = view.Paper.Height * n, ViewDirection = XYZ.AxisZ,
                Status = ViewportStatusFlags.CurrentlyAlwaysEnabled | ViewportStatusFlags.ViewportZoomLocking | ViewportStatusFlags.FastZoom,
                Layer = hidden,
            });
            written?.Add(new Written { Layout = pages[page].Name, Id = view.Id, Ratio = n, Exaggeration = ve, Paper = view.Paper, Entities = count });
        }

        if (xref != null)
            foreach (Layout layout in layouts) layout.AssociatedBlock.Entities.Add(new Insert(xref) { InsertPoint = XYZ.Zero });
        return document;
    }

    private static Layout LayoutOf(CadDocument document, string name, int index, SheetSize size)
    {
        Layout layout;
        if (index == 0)
        {
            layout = document.Layouts.First(l => l.IsPaperSpace);
            layout.Name = name;
        }
        else
        {
            layout = new Layout(name, "*Paper_Space" + (index - 1).ToString(CultureInfo.InvariantCulture));
            layout.ExtendedData.Add("PLOTTRANSPARENCY", new ExtendedData(new ExtendedDataRecord[] { new ExtendedDataInteger32(1) }));
            document.Layouts.Add(layout);
        }
        layout.TabOrder = index + 1;
        layout.SystemPrinterName = "DWG To PDF.pc3";
        layout.PageName = "";
        layout.PaperSize = string.Format(CultureInfo.InvariantCulture, "ISO_full_bleed_{0}_({1:0.00}_x_{2:0.00}_MM)", size.Name, size.Width, size.Height);
        layout.PaperUnits = PlotPaperUnits.Millimeters;
        layout.PaperWidth = size.Width;
        layout.PaperHeight = size.Height;
        layout.UnprintableMargin = new PaperMargin(0, 0, 0, 0);
        layout.PlotType = PlotType.LayoutInformation;
        layout.PaperRotation = PlotRotation.NoRotation;
        layout.NumeratorScale = layout.DenominatorScale = 1;
        layout.ScaledFit = ScaledType._16;
        layout.StandardScale = 1;
        layout.MinLimits = new XY(0, 0);
        layout.MaxLimits = new XY(size.Width, size.Height);
        layout.MinExtents = new XYZ(0, 0, 0);
        layout.MaxExtents = new XYZ(size.Width, size.Height, 0);
        // The sheet itself as a view: AutoCAD keeps it as the layout's first viewport.
        CadViewport sheet = layout.PaperViewport;
        if (sheet == null) layout.AddViewport(sheet = new CadViewport());
        sheet.Center = new XYZ(size.Width / 2, size.Height / 2, 0);
        sheet.Width = size.Width * 1.05;
        sheet.Height = size.Height * 1.05;
        sheet.ViewCenter = new XY(size.Width / 2, size.Height / 2);
        sheet.ViewHeight = size.Height * 1.05;
        return layout;
    }

    // An entity the writer drew in paper millimetres, taken to the model: every place through `to`, every length n times.
    private static void Enlarge(CadDocument document, Entity e, Func<XYZ, XYZ> to, double n, double ve, Dictionary<(DimensionStyle, double, double), DimensionStyle> styles)
    {
        switch (e)
        {
            case LwPolyline line:
                foreach (LwPolyline.Vertex v in line.Vertices)
                {
                    XYZ p = to(new XYZ(v.Location.X, v.Location.Y, 0));
                    v.Location = new XY(p.X, p.Y);
                }
                return;
            case Line line:
                line.StartPoint = to(line.StartPoint);
                line.EndPoint = to(line.EndPoint);
                return;
            case Circle circle:      // an arc is one
                circle.Center = to(circle.Center);
                circle.Radius *= n;
                return;
            case MText text:
                text.InsertPoint = to(text.InsertPoint);
                text.Height *= n;
                return;
            case Hatch hatch:
                foreach (Hatch.BoundaryPath path in hatch.Paths)
                    foreach (Hatch.BoundaryPath.Edge edge in path.Edges)
                        if (edge is Hatch.BoundaryPath.Polyline p)
                            for (int i = 0; i < p.Vertices.Count; i++)
                            {
                                XYZ v = to(new XYZ(p.Vertices[i].X, p.Vertices[i].Y, 0));
                                p.Vertices[i] = new XYZ(v.X, v.Y, p.Vertices[i].Z);     // z is the bulge
                            }
                        else if (edge is Hatch.BoundaryPath.Arc a)
                        {
                            XYZ c = to(new XYZ(a.Center.X, a.Center.Y, 0));
                            a.Center = new XY(c.X, c.Y);
                            a.Radius *= n;
                        }
                        else throw new NotSupportedException(edge.GetType().Name);
                if (!hatch.IsSolid)
                    foreach (HatchPattern.Line l in hatch.Pattern.Lines)
                    {
                        XYZ b = to(new XYZ(l.BasePoint.X, l.BasePoint.Y, 0));
                        l.BasePoint = new XY(b.X, b.Y);
                        l.Offset = new XY(l.Offset.X * n, l.Offset.Y * n);
                    }
                return;
            case CadDimension dimension:
                double factor = 1;
                if (dimension is DimensionAligned d)
                {
                    XYZ way = d.SecondPoint - d.FirstPoint;
                    // A squeezed drawing's lengths down the pile are ve times too short: the style's length factor gives them back.
                    if (ve != 1 && Math.Abs(way.X) < 1e-6 * Math.Abs(way.Y)) factor = 1 / ve;
                    d.FirstPoint = to(d.FirstPoint);
                    d.SecondPoint = to(d.SecondPoint);
                }
                else if (dimension is DimensionArc arc)
                {
                    arc.FirstPoint = to(arc.FirstPoint);
                    arc.SecondPoint = to(arc.SecondPoint);
                    arc.Center = to(arc.Center);
                }
                else throw new NotSupportedException(dimension.GetType().Name);
                dimension.DefinitionPoint = to(dimension.DefinitionPoint);
                dimension.TextMiddlePoint = to(dimension.TextMiddlePoint);
                dimension.Style = StyleOf(document, dimension.Style, n, factor, styles);
                foreach (Entity part in dimension.Block.Entities) Enlarge(document, part, to, n, ve, styles);
                return;
            default:
                throw new NotSupportedException(e.GetType().Name);
        }
    }

    // The writer's dimension style for one scale: DIMSCALE is n, so its text and ticks keep their size on paper.
    private static DimensionStyle StyleOf(CadDocument document, DimensionStyle style, double n, double factor, Dictionary<(DimensionStyle, double, double), DimensionStyle> styles)
    {
        if (styles.TryGetValue((style, n, factor), out DimensionStyle found)) return found;
        var scaled = (DimensionStyle)style.Clone();
        scaled.Name = style.Name + "-1_" + n.ToString("0.###", CultureInfo.InvariantCulture) + (factor == 1 ? "" : "-NTS");
        scaled.ScaleFactor = n;
        scaled.LinearScaleFactor = factor;
        document.DimensionStyles.Add(scaled);
        styles.Add((style, n, factor), scaled);
        return scaled;
    }

    public static void Save(CadDocument document, string path)
    {
        using (FileStream s = File.Create(path))
            if (path.EndsWith(".dxf", StringComparison.OrdinalIgnoreCase)) DxfWriter.Write(s, document, false, null, null);
            else DwgWriter.Write(s, document, null, null);
    }
}
