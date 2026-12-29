using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ACadSharp;
using ACadSharp.Entities;
using ACadSharp.IO;
using ACadSharp.Objects;
using ACadSharp.Tables;
using CSMath;
using mbi.cad;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using Arc = mbi.platform.drawing.Arc;
using CadViewport = ACadSharp.Entities.Viewport;
using Dimension = mbi.platform.drawing.Dimension;
using Layer = mbi.platform.drawing.Layer;
using Polyline = mbi.platform.drawing.Polyline;
using Viewport = mbi.platform.drawing.Viewport;

// Other <out folder>: the drawings of two products that do not exist, through the same writer as RebarX's. A tank has a plan at
// 1:50 and a detail at 1:10 on one sheet. A road has its plan drawn once and seen by two layouts, the second turned, and a
// profile whose heights are drawn 10 times its lengths. It prints what each file holds when read back, and what was loaded.
internal static class Program
{
    private const string FrameFile = "Frame A1.dwg";
    private static readonly SheetSize Size = SheetSize.A1;

    private static int Main(string[] args)
    {
        if (args.Length != 1) { Console.Error.WriteLine("Other <out folder>"); return 2; }
        string Out(string name) => Path.Combine(args[0], name);
        Directory.CreateDirectory(args[0]);
        var frame = Scene(1, new Layer("frame", "drawing.sheet.frame", SheetFrame.Build(Size, 10).Primitives, 0),
                          new Layer("grid", "drawing.sheet.table", SheetFrame.BuildGrid(Size, 10).Primitives, 0));
        LayoutCad.Save(SheetCad.Build(new Sheet(Size, new[] { Viewport.PaperSpace("frame", frame, Size) })), Out(FrameFile));

        LayoutCad.Page tank = Page("Tank 1", "TANK WALL AND BASE", new Viewport("plan", Tank(), PaperTransform.AtRatio(new Bounds(30, 80, 430, 560), 50, 1, new Point2(0, 0))),
                                   new Viewport("detail", Joint(), PaperTransform.AtRatio(new Bounds(460, 200, 800, 520), 10, 1, new Point2(0.8, 0.8))));
        Write(Out("Tank.dwg"), LayoutCad.Build(new[] { tank }, Size, ".\\" + FrameFile, null, "Frame A1", null));

        // The road's plan is one drawing in the model. The second layout has no drawing of its own: it looks at the first's.
        var first = new Viewport("plan", RoadPlan(), PaperTransform.AtRatio(new Bounds(20, 80, 820, 560), 500, 1, new Point2(130, 60)));
        LayoutCad.Page[] road =
        {
            Page("Road plan 1", "ROAD PLAN, NORTH UP", first),
            Page("Road plan 2", "ROAD PLAN, TURNED TO RUN LEVEL"),
            Page("Road profile", "ROAD PROFILE, 1:500 ACROSS, 1:50 UP",
                 new Viewport("profile", RoadProfile(), PaperTransform.AtRatio(new Bounds(20, 80, 820, 560), 500, 10, new Point2(150, 106)))),
        };
        CadDocument roads = LayoutCad.Build(road, Size, ".\\" + FrameFile, null, "Frame A1", null);
        Layout second = roads.Layouts.First(l => l.Name == "Road plan 2");
        CadViewport one = roads.Layouts.First(l => l.Name == "Road plan 1").Viewports.Skip(1).Single();
        // The middle of the second straight, from the plan's metres to the model's millimetres: 500 x the paper's.
        Point2 middle = first.Transform.ToPaper(Along(225));
        double spread = one.ViewCenter.X / first.Paper.Centre.X;      // how far LayoutCad moved the drawing, for its place
        var target = new XYZ(one.ViewCenter.X + (middle.X - first.Paper.Centre.X) * 500, one.ViewCenter.Y + (middle.Y - first.Paper.Centre.Y) * 500, 0);
        if (Math.Abs(spread - 500) > 1e-6) throw new InvalidOperationException("The drawing is not where it was expected.");
        second.AddViewport(new CadViewport
        {
            Center = new XYZ(420, 320, 0), Width = 400, Height = 200, ViewHeight = 200 * 500, ViewDirection = XYZ.AxisZ,
            ViewTarget = target, ViewCenter = XY.Zero, TwistAngle = -Turn,       // about the target, so the centre needs no turning
            Status = ViewportStatusFlags.CurrentlyAlwaysEnabled | ViewportStatusFlags.ViewportZoomLocking | ViewportStatusFlags.FastZoom,
            Layer = roads.Layers[LayoutCad.ViewportLayer],
        });
        // No typed text, so that AutoCAD prints what it measures: 100 m along and 4 m up, on axes that differ 10 times.
        foreach (ACadSharp.Entities.Dimension d in roads.Entities.OfType<ACadSharp.Entities.Dimension>()) d.Text = "";
        Write(Out("Road.dwg"), roads);

        byte[] segoe = File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf"));
        foreach (LayoutCad.Page p in new[] { tank, road[0], road[2] })
            File.WriteAllBytes(Out(p.Name + ".pdf"), SheetPdf.Write(new Sheet(Size, new[] { Viewport.PaperSpace("frame", frame, Size) }.Concat(p.Sheet.Viewports).ToList()), new TrueTypeFont(segoe)));

        List<string> loaded = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetName().Name).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
        Console.WriteLine("loaded: " + string.Join(", ", loaded));
        string bad = loaded.FirstOrDefault(n => n.IndexOf("rebarx", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("stationx", StringComparison.OrdinalIgnoreCase) >= 0
                                                || n == "System.Windows.Forms" || n.StartsWith("Microsoft.Office", StringComparison.Ordinal));
        if (bad != null) { Console.WriteLine("NOT INDEPENDENT: " + bad); return 1; }
        Console.WriteLine("independent: no product, no window, no Excel");
        return 0;
    }

    private static void Write(string path, CadDocument document)
    {
        LayoutCad.Save(document, path);
        var notes = new List<string>();
        CadDocument d = DwgReader.Read(path, (s, e) => { if (e.NotificationType != NotificationType.NotImplemented) notes.Add(e.Message); });
        Console.WriteLine(Path.GetFileName(path) + ": model " + d.Entities.Count + ", notes " + notes.Count);
        foreach (Layout l in d.Layouts.Where(l => l.IsPaperSpace).OrderBy(l => l.TabOrder))
            Console.WriteLine("  " + l.Name + " " + l.PaperWidth + "x" + l.PaperHeight + ", xref " + string.Join(",", l.AssociatedBlock.Entities.OfType<Insert>().Select(i => i.Block.BlockEntity.XRefPath))
                + string.Concat(l.Viewports.Skip(1).Select(v => " | 1:" + Math.Round(1 / v.ScaleFactor, 3) + " turned " + Math.Round(v.TwistAngle * 180 / Math.PI, 2))));
        Console.WriteLine("  layers: " + string.Join(", ", d.Layers.Select(l => l.Name)));
    }

    // ---- the drawings, in metres ----

    private static Scene Scene(double ve, params Layer[] layers) => new Scene(new Point2(0, 0), layers, ve, "trial");
    private static StrokeStyle Pen(string role, LineKind kind = LineKind.Solid) => new StrokeStyle(role, kind, 1, SizeUnit.Device);
    private static Polyline Path_(string role, bool closed, params Point2[] points) => new Polyline(default, points, closed, Pen(role));
    private static Label Text(Point2 at, string text, double mm = 3.5, double angle = 0) => new Label(default, at, text, mm, SizeUnit.Paper, LabelAlignment.Centre, angle, "tank.text");
    private static Dimension Dim(Point2 a, Point2 b, double offset, string text) => new Dimension(default, a, b, offset, text, 2.5, SizeUnit.Paper, null, "tank.dimension");

    private static LayoutCad.Page Page(string name, string title, params Viewport[] drawings)
    {
        Scene own = Scene(1, new Layer("title", "tank.title", new Primitive[] { Text(new Point2(420, 45), title, 7), Text(new Point2(420, 28), name) }, 0));
        return new LayoutCad.Page { Name = name, Sheet = new Sheet(Size, drawings.Concat(new[] { Viewport.PaperSpace("paper", own, Size) }).ToList()), PaperIds = new HashSet<string> { "paper" } };
    }

    private static Scene Tank()
    {
        Arc Ring(double r, LineKind kind) => new Arc(default, new Point2(0, 0), r, 0, 2 * Math.PI, Pen("tank.wall", kind));
        return Scene(1, new Layer("wall", "tank.wall", new Primitive[] { Ring(8, LineKind.Solid), Ring(8.4, LineKind.Solid), Ring(9, LineKind.Dashed) }, 0),
                     new Layer("sizes", "tank.dimension", new Primitive[] { Dim(new Point2(-8, 0), new Point2(8, 0), 0, "16000") }, 0));
    }

    private static Scene Joint()
    {
        Point2 P(double x, double y) => new Point2(x, y);
        return Scene(1, new Layer("concrete", "drawing.concrete", new Primitive[] {
                         new Polygon(default, new[] { P(0, 0), P(1.6, 0), P(1.6, 0.4), P(1, 0.4), P(1, 1.5), P(0.6, 1.5), P(0.6, 0.4), P(0, 0.4) }, null, "tank.wall", Pen("tank.wall"), FillPattern.Hatch45) }, 0),
                     new Layer("sizes", "tank.dimension", new Primitive[] { Dim(P(0.6, 1.5), P(1, 1.5), 0.1, "400"), Text(P(0.3, 0.9), "WALL AND BASE") }, 0));
    }

    // The road: 150 m straight, a corner, 150 m more, turned by `Turn` from the first.
    private static readonly double Turn = 40 * Math.PI / 180;
    private static Point2 Along(double m) => m <= 150 ? new Point2(m, 0) : new Point2(150 + (m - 150) * Math.Cos(Turn), (m - 150) * Math.Sin(Turn));

    private static Scene RoadPlan()
    {
        Point2 Side(double m, double off) { double t = m <= 150 ? 0 : Turn; Point2 p = Along(m); return new Point2(p.X - off * Math.Sin(t), p.Y + off * Math.Cos(t)); }
        double half = 5, corner = half * Math.Tan(Turn / 2);
        Polyline Edge(double off) => Path_("road.edge", false, Side(0, off), new Point2(150 - off / half * corner, off), Side(300, off));
        var marks = new List<Primitive>();
        for (int m = 0; m <= 300; m += 25) marks.Add(Text(Side(m == 150 ? 151 : m, 12), "0+" + m.ToString("000"), 3.5, m <= 150 ? 0 : Turn));
        return Scene(1, new Layer("edge", "road.edge", new Primitive[] { Edge(half), Edge(-half) }, 0),
                     new Layer("axis", "road.axis", new Primitive[] { new Polyline(default, new[] { Along(0), Along(150), Along(300) }, false, Pen("road.axis", LineKind.DashDot)) }, 0),
                     new Layer("stations", "tank.text", marks, 0));
    }

    private static Scene RoadProfile()
    {
        Point2 P(double x, double y) => new Point2(x, y);
        var grid = Enumerable.Range(0, 7).Select(i => (Primitive)Path_("road.grid", false, P(i * 50, 100), P(i * 50, 111))).ToList();
        return Scene(10, new Layer("grid", "road.grid", grid, 0),
                     new Layer("level", "road.edge", new Primitive[] { Path_("road.edge", false, P(0, 102), P(100, 106), P(200, 106), P(300, 103)) }, 0),
                     new Layer("sizes", "tank.dimension", new Primitive[] { Dim(P(100, 106), P(200, 106), 2, "100000"), Dim(P(100, 102), P(100, 106), 10, "4000") }, 0));
    }
}
