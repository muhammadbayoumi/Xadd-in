using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using mbi.cad;
using mbi.platform;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.rebarx.core;
using mbi.rebarx.ui.drawing;
using mbi.rebarx.ui.results;
using Oxygen.Tokens;

// #1290's review page: the RebarX sample pile (tests/RebarX.UI.Tests/Fixtures.cs, Example.InCode(): P1, 1200 mm, 18 m,
// 24 piles under PC1) through main's merged drawing code, off-screen (#879).
//
//  1. The Drawing tab: PileDrawings.Draw's elevation and sections through the real SceneRenderer, to bitmaps (no window).
//  2. One A1 sheet: Sheet + SheetFrame (frame, ISO 5457 grid) + Viewports for the elevation and each section, written by
//     the real SheetPdf (#1256) and SheetCad (#1252). Main has no composer that places a RebarX sheet yet (#1168's
//     SheetScene and #1263's blocks are open PRs), so the harness places the viewports itself, and fills paper space
//     with main's own SheetTable (the BBS from the schedule's bars, a title block from TitleBlock's fields) and
//     Symbol (north arrow, scale bar). Every place and size the harness picks is written to facts.json as "harness".
//
// Usage: Harness <out folder>
internal static class Program
{
    private const double Dpi = 192;
    private static readonly Size ElevationPx = new Size(720, 960);   // the tab's 480 DIP elevation canvas, 360 DIP wide, at 2x
    private static readonly Size SectionPx = new Size(720, 480);     // the tab's 240 DIP section canvas, at 2x
    private static readonly StringBuilder Facts = new StringBuilder("{\n");

    private static int Main(string[] args)
    {
        string outDir = args.Length > 0 ? args[0] : ".";
        Directory.CreateDirectory(outDir);

        var project = new PileProject(
            new PilePreferences(12000, 60, 60, 60, 100, cover: 75),
            new[] { new PileTypeRow(0, "P1", 1200, 75, 18000, 24) },
            new[] { new LongitudinalZoneRow(0, "P1", 0, 10000, 20, 25), new LongitudinalZoneRow(1, "P1", 10000, 18000, 10, 25) },
            new[] { new SpiralZoneRow(0, "P1", 0, 3000, 12, 100), new SpiralZoneRow(1, "P1", 3000, 18000, 12, 150) },
            new[] { new RingZoneRow(0, "P1", 0, 18000, 20, 2000) },
            Enumerable.Range(0, 24).Select(i => new PileRow(i, "P" + (i + 1), "P1", 1000 + 3.6 * (i % 6), 2000 + 3.6 * (i / 6), -2.5, -20.5, cap: "PC1")),
            new[] { new PileCapRow(0, "PC1", 1500) });
        PileSchedule schedule = PileSchedule.Build(project);
        PileDrawings drawings = PileDrawings.Draw(schedule, "page-1290");
        PileTypeDrawing drawing = drawings.Types[0];
        PileTypeSchedule type = schedule.Types[0];
        Scene elevation = drawing.Elevation;

        Num("pile.diameter_mm", type.Row.Diameter);
        Num("pile.cage_mm", type.Row.CageLength);
        Num("pile.piles", type.Piles);
        Num("pile.sections", drawing.Sections.Count);
        Num("pile.laps", type.Laps.Count);
        Num("pile.rings", type.Rings.Count);
        for (int i = 0; i < type.Laps.Count; i++) { Num($"lap{i}.from", type.Laps[i].From); Num($"lap{i}.to", type.Laps[i].To); }
        Num("label_dip_to_mm", 25.4 / 96);
        Num("elevation.exaggeration", elevation.VerticalExaggeration);
        Box("elevation.extents", elevation.Extents);
        Describe("elevation", elevation);
        for (int i = 0; i < drawing.Sections.Count; i++)
        {
            PileSectionDrawing s = drawing.Sections[i];
            Str($"section{i}.letter", s.Cut.Letter);
            Num($"section{i}.at_mm", s.Cut.At);
            Describe($"section{i}", s.Scene);
        }

        // The schedule's bars, as the BBS writes them.
        var bars = new StringBuilder("[");
        foreach (ScheduleBar b in type.Bars)
            bars.Append($"{{\"mark\":\"{b.Mark}\",\"role\":\"{b.Role}\",\"shape\":\"{b.ShapeCode}\",\"bar\":{G(b.Bar)},\"length\":{b.Length},\"perPile\":{b.PerPile},\"piles\":{b.Piles},\"total\":{b.Total},\"kgTotal\":{G(BbsSchedule.Kg(b.KgTotal))}}},");
        if (bars.Length > 1) bars.Length--;
        bars.Append("]");
        Facts.Append($"  \"bars\": {bars},\n");

        // 1. The Drawing tab, Clay light, as the window draws it.
        DrawingPalette light = DrawingPalettes.From(PackRegistry.ClayLight);
        using (var r = new SceneRenderer(light))
        {
            Render(r, elevation, ViewTransform.Fit(elevation.Extents, ElevationPx, Dpi, 12, elevation.VerticalExaggeration), ElevationPx, Path.Combine(outDir, "tab-elevation.png"));
            for (int i = 0; i < drawing.Sections.Count; i++)
            {
                Scene s = drawing.Sections[i].Scene;
                Render(r, s, ViewTransform.Fit(s.Extents, SectionPx, Dpi, 12, 1), SectionPx, Path.Combine(outDir, $"tab-section-{i}.png"));
            }
        }

        // 2. The A1 sheet.
        SheetSize size = SheetSize.A1;
        double m = SheetFrame.DefaultMarginMm;
        Bounds inside = SheetFrame.Inside(size, m);
        const double column = 150;                       // the right column's width (#1106 -7902054322)
        double colX = inside.MaxX - column;
        Num("sheet.w", size.Width); Num("sheet.h", size.Height); Num("sheet.margin", m); Num("sheet.column_x", colX);

        var viewports = new List<Viewport>();
        var paper = new List<Layer> { SheetFrame.Build(size, m), SheetFrame.BuildGrid(size, m) };
        var titles = new List<Primitive>();

        // Elevation: the left band, at the first round ratio that fits.
        var eRect = new Bounds(25, 40, 185, inside.MaxY - 10);
        double fitRatio = PaperTransform.Fit(eRect, elevation.Extents, 3, elevation.VerticalExaggeration).Ratio;
        double eRatio = new double[] { 10, 20, 25, 50, 75, 100, 125, 150, 200, 250, 500 }.First(v => v >= fitRatio - 1e-9);
        var eCentre = new Point2((elevation.Extents.MinX + elevation.Extents.MaxX) / 2, (elevation.Extents.MinY + elevation.Extents.MaxY) / 2);
        PaperTransform ep = PaperTransform.AtRatio(eRect, eRatio, elevation.VerticalExaggeration, eCentre);
        viewports.Add(new Viewport("elevation", elevation, ep));
        Num("sheet.elevation_fit_ratio", fitRatio); Num("sheet.elevation_ratio", eRatio); Box("sheet.elevation_rect", eRect);
        double eBottom = ep.ToPaper(new Point2(0, elevation.Extents.MinY)).Y; Num("sheet.elevation_paper_bottom", eBottom); Num("sheet.elevation_paper_top", ep.ToPaper(new Point2(0, elevation.Extents.MaxY)).Y);
        titles.Add(Text(new Point2((eRect.MinX + eRect.MaxX) / 2, eBottom - 8), "ELEVATION  P1  1:" + G(eRatio) + " ACROSS, 1:" + G(Math.Round(eRatio / elevation.VerticalExaggeration, 2)) + " ALONG", 5, LabelAlignment.Centre));

        // Sections: a row across the top of the middle band, 1:25.
        const double sRatio = 25, sW = 75, sH = 75;
        for (int i = 0; i < drawing.Sections.Count; i++)
        {
            PileSectionDrawing s = drawing.Sections[i];
            double x0 = 205 + i * (sW + 10);
            var rect = new Bounds(x0, inside.MaxY - 15 - sH, x0 + sW, inside.MaxY - 15);
            viewports.Add(new Viewport("section-" + s.Cut.Letter, s.Scene, PaperTransform.AtRatio(rect, sRatio, 1, new Point2(0, 0))));
            Box($"sheet.section{i}_rect", rect);
            titles.Add(Text(new Point2((rect.MinX + rect.MaxX) / 2, rect.MinY - 5), "SECTION " + s.Cut.Letter + "-" + s.Cut.Letter + "  1:" + G(sRatio), 3.5, LabelAlignment.Centre));
        }
        Num("sheet.section_ratio", sRatio);

        // BBS: main's SheetTable from the schedule's bars.
        double[] w = { 18, 24, 16, 12, 22, 18, 16, 22, 22 };
        string[] head = { "MARK", "TYPE", "SHAPE", "DIA", "LENGTH", "NO/PILE", "PILES", "TOTAL NO", "WEIGHT kg" };
        var rows = new List<SheetTableRow> { Row(8, w, head) };
        foreach (ScheduleBar b in type.Bars)
            rows.Add(Row(7, w, new[] { b.Mark, b.Role.ToString(), b.ShapeCode, "T" + G(b.Bar), b.Length.ToString(CultureInfo.InvariantCulture),
                                       b.PerPile.ToString(CultureInfo.InvariantCulture), b.Piles.ToString(CultureInfo.InvariantCulture),
                                       b.Total.ToString(CultureInfo.InvariantCulture), G(BbsSchedule.Kg(b.KgTotal)) }));
        var bbsTopLeft = new Point2(205, 450);
        paper.Add(SheetTable.Build("sheet.bbs", bbsTopLeft, rows, 2.5));
        titles.Add(Text(new Point2(bbsTopLeft.X, bbsTopLeft.Y + 5), "BAR BENDING SCHEDULE  P1", 3.5, LabelAlignment.MiddleLeft));
        Pt("sheet.bbs_top_left", bbsTopLeft); Num("sheet.bbs_rows", rows.Count); Num("sheet.bbs_width", w.Sum());

        // Title block: main's TitleBlock values (placeholders in brackets) in main's SheetTable, the three rows of #1106 -7891703007.
        var tb = new TitleBlock("[Legal owner]", "[Project]", "[Client]", "[Drawn]", "[Checked]", "[Approved]", TitleBlock.DefaultStatus, "RX", null);
        string number = tb.DrawingNumber("P1", 1);
        Str("title.number", number); Str("title.status", tb.Status);
        var tRows = new List<SheetTableRow>
        {
            Row(12, new double[] { 150 }, new[] { "PILE P1 - REINFORCEMENT DETAILS" }),
            Row(8, new double[] { 37.5, 37.5, 37.5, 37.5 }, new[] { "DRAWN " + tb.DrawnBy, "REVIEW " + tb.CheckedBy, "APPROVAL " + tb.ApprovedBy, "DATE [date]" }),
            Row(10, new double[] { 70, 40, 40 }, new[] { number, "SCALE AS SHOWN", "SHEET 1 OF 1" }),
        };
        var tbTopLeft = new Point2(colX, inside.MinY + 30);
        paper.Add(SheetTable.Build("sheet.title", tbTopLeft, tRows, 3.5));
        Pt("sheet.title_top_left", tbTopLeft);

        // North arrow and scale bar: main's Symbol, in paper space.
        var symbols = new List<Primitive>
        {
            new Symbol(default(EntityRef), SymbolKind.NorthArrow, new Point2(colX + 130, inside.MaxY - 25), 40),
        };
        // The scale bar measures world metres, so it goes in a viewport of its own at the sections' 1:25.
        var barRect = new Bounds(460, 494, 560, 520);
        var barScene = new Scene(new Point2(0, 0), new[] { new Layer("scale", SheetRoles.Text, new Primitive[] { new Symbol(default(EntityRef), SymbolKind.ScaleBar, new Point2(0, 0), 80) }, 0) }, 1, "page-1290");
        viewports.Add(new Viewport("scale-bar", barScene, PaperTransform.AtRatio(barRect, sRatio, 1, new Point2(0, 0))));
        paper.Add(new Layer("sheet.symbols", SheetRoles.Text, symbols, 0));
        paper.Add(new Layer("sheet.titles", SheetRoles.Text, titles, 0));

        var paperScene = new Scene(new Point2(0, 0), paper, 1, "page-1290");
        viewports.Insert(0, Viewport.PaperSpace("paper", paperScene, size));
        var sheet = new Sheet(size, viewports);

        var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
        byte[] pdf = SheetPdf.Write(sheet, font);
        File.WriteAllBytes(Path.Combine(outDir, "sheet.pdf"), pdf);
        Num("pdf.bytes", pdf.Length);
        using (var f = File.Create(Path.Combine(outDir, "sheet.dxf"))) SheetCad.WriteDxf(f, sheet, "[coordinate system]");
        using (var f = File.Create(Path.Combine(outDir, "sheet.dwg"))) SheetCad.WriteDwg(f, sheet, "[coordinate system]");
        Num("dxf.bytes", new FileInfo(Path.Combine(outDir, "sheet.dxf")).Length);
        Num("dwg.bytes", new FileInfo(Path.Combine(outDir, "sheet.dwg")).Length);

        // Where each viewport's world points land on paper, for the page's markers.
        foreach (Viewport v in sheet.Viewports) Box("vp." + v.Id, v.Paper);
        Facts.Append("  \"end\": 0\n}\n");
        File.WriteAllText(Path.Combine(outDir, "facts.json"), Facts.ToString());
        Console.WriteLine("ok");
        return 0;
    }

    // Each layer: its id, role and primitives by kind; each label's and dimension's text.
    private static void Describe(string key, Scene scene)
    {
        var b = new StringBuilder("[");
        foreach (Layer l in scene.Layers)
        {
            var kinds = l.Primitives.GroupBy(p => p.GetType().Name).Select(g => $"\"{g.Key}\":{g.Count()}");
            var texts = l.Primitives.Select(p => p is Label lb ? lb.Text : p is Dimension d ? d.Text : null).Where(t => t != null)
                                     .Select(t => "\"" + t.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n") + "\"");
            var sizes = l.Primitives.Select(p => p is Label lb ? lb.Size + lb.Unit.ToString() : p is Dimension d ? d.Size + d.Unit.ToString() : null).Where(t => t != null).Distinct()
                                     .Select(t => "\"" + t + "\"");
            b.Append($"{{\"id\":\"{l.Id}\",\"role\":\"{l.Role}\",\"kinds\":{{{string.Join(",", kinds)}}},\"texts\":[{string.Join(",", texts)}],\"sizes\":[{string.Join(",", sizes)}]}},");
        }
        if (b.Length > 1) b.Length--;
        b.Append("]");
        Facts.Append($"  \"{key}.layers\": {b},\n");
    }

    private static SheetTableRow Row(double h, double[] widths, string[] texts)
        => new SheetTableRow(h, widths.Select((wd, i) => new SheetCell(wd, texts[i], i == 0 && widths.Length > 1 ? LabelAlignment.MiddleLeft : LabelAlignment.Centre)).ToList());

    private static Label Text(Point2 at, string text, double size, LabelAlignment a)
        => new Label(default(EntityRef), at, text, size, SizeUnit.Paper, a, 0, SheetRoles.Text);

    private static void Render(SceneRenderer r, Scene scene, ViewTransform view, Size px, string file)
    {
        using (var bmp = new Bitmap(px.Width, px.Height, PixelFormat.Format32bppArgb))
        {
            using (Graphics g = Graphics.FromImage(bmp)) r.Draw(g, scene, view);
            bmp.Save(file, ImageFormat.Png);
        }
    }

    private static string G(double v) => v.ToString("R", CultureInfo.InvariantCulture);
    private static void Num(string k, double v) => Facts.Append($"  \"{k}\": {G(v)},\n");
    private static void Str(string k, string v) => Facts.Append($"  \"{k}\": \"{v}\",\n");
    private static void Pt(string k, Point2 p) => Facts.Append($"  \"{k}\": [{G(p.X)}, {G(p.Y)}],\n");
    private static void Box(string k, Bounds b) => Facts.Append($"  \"{k}\": [{G(b.MinX)}, {G(b.MinY)}, {G(b.MaxX)}, {G(b.MaxY)}],\n");
}
