using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using mbi.platform;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.rebarx.core;
using mbi.rebarx.ui.drawing;
using Oxygen.Tokens;

// #1258's decision page: RebarX's real section and elevation, each option of how the section draws its concrete, in the
// light, dark and contrast palettes through the real SceneRenderer (to a bitmap: no window opens, #879), and on paper
// through the real SheetPdf. Only the section's concrete layer differs between the options; it is patched in memory.
//
//   C (today): new Marker(pile, Axis, Dot, diameter, World, "drawing.concrete")   (SectionScene.cs:53)
//   A        : a filled Polygon circle in "drawing.concrete", the elevation's own role and wash (ElevationScene's Box)
//   B        : the opaque Dot in a role of its own, "drawing.concrete.disc": light #938E81, dark #A8A398, contrast the
//              window colour, print a fixed grey #A6A6A6 (what a 35 % wash of black leaves on white). Print needs
//              option-b-print.patch applied to PrintPalette, since SheetPdf reads PrintPalette.Colours() itself.
//
// Usage: Harness <out folder>
internal static class Program
{
    private const string DiscRole = "drawing.concrete.disc";
    private static readonly string[] Options = { "A", "B", "C" };
    private static readonly string[] Modes = { "light", "dark", "contrast" };

    private const double Dpi = 192;                       // 2x of 96, shown at half size on the page
    private static readonly Size SectionPx = new Size(640, 640);
    private static readonly Size ElevationPx = new Size(800, 1400);

    private static int Main(string[] args)
    {
        string outDir = args.Length > 0 ? args[0] : ".";
        Directory.CreateDirectory(outDir);
        var facts = new StringBuilder("{\n");

        // The repository's sample pile: tests/RebarX.UI.Tests/Fixtures.cs, Example.InCode(), P1 (1200 mm, 18 m, 24 piles).
        var project = new PileProject(
            new PilePreferences(12000, 60, 60, 60, 100, cover: 75),
            new[] { new PileTypeRow(0, "P1", 1200, 75, 18000, 24) },
            new[] { new LongitudinalZoneRow(0, "P1", 0, 10000, 20, 25), new LongitudinalZoneRow(1, "P1", 10000, 18000, 10, 25) },
            new[] { new SpiralZoneRow(0, "P1", 0, 3000, 12, 100), new SpiralZoneRow(1, "P1", 3000, 18000, 12, 150) },
            new[] { new RingZoneRow(0, "P1", 0, 18000, 20, 2000) },
            Enumerable.Range(0, 24).Select(i => new PileRow(i, "P" + (i + 1), "P1", 1000 + 3.6 * (i % 6), 2000 + 3.6 * (i / 6), -2.5, -20.5, cap: "PC1")),
            new[] { new PileCapRow(0, "PC1", 1500) });
        PileSchedule schedule = PileSchedule.Build(project);
        PileDrawings drawings = PileDrawings.Draw(schedule, "page-1258");
        PileTypeDrawing drawing = drawings.Types[0];
        PileTypeSchedule type = schedule.Types[0];
        PileSectionDrawing first = drawing.Sections[0];
        Scene elevation = drawing.Elevation;

        Layer concrete = first.Scene.Layers.First(l => l.Id == "concrete");
        var dot = (Marker)concrete.Primitives[0];
        int barsAtCut = first.Scene.Layers.Where(l => l.Id.StartsWith("bar.", StringComparison.Ordinal)).Sum(l => l.Primitives.Count);
        var bar0 = (Marker)first.Scene.Layers.First(l => l.Id == "bar.1").Primitives[0];

        Num(facts, "diameter_mm", type.Row.Diameter);
        Num(facts, "cover_mm", type.Row.Cover ?? project.Preferences.Cover);
        Num(facts, "cage_mm", type.Row.CageLength);
        Str(facts, "cut_letter", first.Cut.Letter);
        Num(facts, "cut_at_mm", first.Cut.At);
        Num(facts, "sections", drawing.Sections.Count);
        Num(facts, "bars_at_cut", barsAtCut);
        Num(facts, "bar_mm", bar0.Size * 1000);
        Num(facts, "spiral_mm", first.Cut.Spiral.Bar);
        Num(facts, "spiral_pitch_mm", first.Cut.Spiral.Pitch);
        Num(facts, "dot_size_m", dot.Size);
        Str(facts, "dot_role_today", dot.Role);
        Num(facts, "fill_opacity", Polygon.FillOpacity);
        Num(facts, "elevation_exaggeration", elevation.VerticalExaggeration);
        Num(facts, "dark_disc_b", 0xA8A398);

        // The palettes, each with option B's own disc role added in memory.
        DrawingPalette light = DrawingPalettes.From(PackRegistry.ClayLight), dark = DrawingPalettes.From(PackRegistry.ClayDark), contrast = DrawingPalettes.Contrast();
        var palettes = new Dictionary<string, DrawingPalette>
        {
            ["light"] = WithDisc(light, Color.FromArgb(255, 0x93, 0x8E, 0x81)),
            ["dark"] = WithDisc(dark, Color.FromArgb(255, 0xA8, 0xA3, 0x98)),
            ["contrast"] = WithDisc(contrast, contrast.Of(DrawingPalettes.ConcreteArea)),
        };
        foreach (string mode in Modes)
        {
            DrawingPalette p = palettes[mode];
            Str(facts, mode + ".paper", Hex(p.Background));
            Str(facts, mode + ".concrete", Hex(p.Of(PileRoles.Concrete)));
            Str(facts, mode + ".disc", Hex(p.Of(DiscRole)));
            Str(facts, mode + ".bar1", Hex(p.Of("drawing.bar.1")));
        }
        DrawingPalette print = PrintPalette.Colours();
        bool printPatched = print.Names(DiscRole);
        Str(facts, "print.concrete", Hex(print.Of(PileRoles.Concrete)));
        Str(facts, "print.disc", Hex(print.Of(DiscRole)));
        Str(facts, "print.concrete_area", Hex(print.Of(DrawingPalettes.ConcreteArea)));
        Str(facts, "print.patched", printPatched ? "yes" : "no");

        // Where the page samples each picture: the section's centre, the elevation's cover between the spiral and the face
        // (x = 0.565 m, 4.3 m down, between two rings), and the section's first bar.
        var sectionConcrete = new Point2(0, 0);
        var sectionBar = bar0.Point;
        var elevationConcrete = new Point2(0.565, -4.3);

        // Screen: every option, every mode, the section and the elevation, measured where the page says.
        foreach (string mode in Modes)
        {
            using (var r = new SceneRenderer(palettes[mode]))
            {
                ViewTransform ev = ViewTransform.Fit(elevation.Extents, ElevationPx, Dpi, 48, elevation.VerticalExaggeration);
                Color ec = Render(r, elevation, ev, ElevationPx, Path.Combine(outDir, $"elevation-{mode}.png"), elevationConcrete);
                Str(facts, $"screen.{mode}.elevation_concrete", Hex(ec));
                foreach (string option in Options)
                {
                    Scene s = Variant(first.Scene, option);
                    ViewTransform sv = ViewTransform.Fit(s.Extents, SectionPx, Dpi, 12, 1);
                    Color sc = Render(r, s, sv, SectionPx, Path.Combine(outDir, $"section-{option}-{mode}.png"), sectionConcrete, out Color sb, sectionBar);
                    Str(facts, $"screen.{mode}.{option}.concrete", Hex(sc));
                    Str(facts, $"screen.{mode}.{option}.bar", Hex(sb));
                }
            }
        }

        // Paper: one small sheet per option, the elevation fitted on the left, the section at 1:25 on the right, written
        // by SheetPdf. The page's builder rasterises it and samples the same points, from the paper positions below.
        var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
        var size = new SheetSize("page-1258", 280, 280);
        var elevationPaper = new Bounds(5, 5, 105, 275);
        var sectionPaper = new Bounds(130, 110, 275, 170);
        PaperTransform ep = PaperTransform.Fit(elevationPaper, elevation.Extents, 2, elevation.VerticalExaggeration);
        PaperTransform spt = PaperTransform.AtRatio(sectionPaper, 25, 1, new Point2(0, 0));
        Num(facts, "print.sheet_w_mm", size.Width);
        Num(facts, "print.sheet_h_mm", size.Height);
        Num(facts, "print.section_ratio", spt.Ratio);
        Pt(facts, "print.section_concrete_mm", spt.ToPaper(sectionConcrete));
        Pt(facts, "print.section_bar_mm", spt.ToPaper(sectionBar));
        Pt(facts, "print.elevation_concrete_mm", ep.ToPaper(elevationConcrete));
        Num(facts, "print.section_disc_mm", spt.PaperLength(dot.Size, dot.Unit));
        foreach (string option in Options)
        {
            if (option == "B" && !printPatched)
            {
                Console.Error.WriteLine("Option B's print needs option-b-print.patch applied: PrintPalette does not name " + DiscRole + ".");
                continue;
            }
            Scene s = Variant(first.Scene, option);
            var sheet = new Sheet(size, new[] { new Viewport("elevation", elevation, ep), new Viewport("section", s, spt) });
            File.WriteAllBytes(Path.Combine(outDir, $"print-{option}.pdf"), SheetPdf.Write(sheet, font));
        }

        facts.Append("  \"end\": 0\n}\n");
        File.WriteAllText(Path.Combine(outDir, "facts.json"), facts.ToString());
        Console.WriteLine("ok");
        return 0;
    }

    /// <summary>The section with its concrete layer as the option draws it; every other layer as SectionScene drew it.</summary>
    private static Scene Variant(Scene section, string option)
    {
        if (option == "C") return section;
        var layers = section.Layers.Select(layer =>
        {
            if (layer.Id != "concrete") return layer;
            var dot = (Marker)layer.Primitives[0];
            Primitive disc = option == "A"
                ? (Primitive)new Polygon(dot.Entity, CirclePoints(dot.Point, dot.Size / 2, 720), null, PileRoles.Concrete, null)
                : new Marker(dot.Entity, dot.Point, MarkerKind.Dot, dot.Size, dot.Unit, DiscRole);
            return new Layer(layer.Id, layer.Role, new[] { disc }.Concat(layer.Primitives.Skip(1)).ToList(), layer.HitPriority);
        }).ToList();
        return new Scene(section.LocalOrigin, layers, section.VerticalExaggeration, section.Version);
    }

    private static IReadOnlyList<Point2> CirclePoints(Point2 c, double r, int n)
        => Enumerable.Range(0, n).Select(i => new Point2(c.X + r * Math.Cos(2 * Math.PI * i / n), c.Y + r * Math.Sin(2 * Math.PI * i / n))).ToList();

    private static DrawingPalette WithDisc(DrawingPalette p, Color disc)
    {
        var roles = DrawingPalettes.Roles.ToDictionary(role => role, p.Of);
        roles[DiscRole] = disc;
        return new DrawingPalette(p.Background, p.Ink, p.Selection, p.Ring, roles);
    }

    private static Color Render(SceneRenderer r, Scene scene, ViewTransform view, Size px, string file, Point2 sample)
        => Render(r, scene, view, px, file, sample, out _, sample);

    private static Color Render(SceneRenderer r, Scene scene, ViewTransform view, Size px, string file, Point2 sample, out Color other, Point2 otherAt)
    {
        using (var bmp = new Bitmap(px.Width, px.Height, PixelFormat.Format32bppArgb))
        {
            using (Graphics g = Graphics.FromImage(bmp)) r.Draw(g, scene, view);
            bmp.Save(file, ImageFormat.Png);
            other = At(bmp, view, otherAt);
            return At(bmp, view, sample);
        }
    }

    private static Color At(Bitmap bmp, ViewTransform view, Point2 world)
    {
        PointF d = view.ToDevice(world);
        return bmp.GetPixel((int)Math.Round(d.X), (int)Math.Round(d.Y));
    }

    private static string Hex(Color c) => "#" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2");
    private static string G(double v) => v.ToString("R", CultureInfo.InvariantCulture);
    private static void Num(StringBuilder b, string k, double v) => b.Append($"  \"{k}\": {G(v)},\n");
    private static void Str(StringBuilder b, string k, string v) => b.Append($"  \"{k}\": \"{v}\",\n");
    private static void Pt(StringBuilder b, string k, Point2 p) => b.Append($"  \"{k}\": [{G(p.X)}, {G(p.Y)}],\n");
}
