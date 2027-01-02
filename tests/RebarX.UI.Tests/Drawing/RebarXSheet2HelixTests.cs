using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using ACadSharp;
using ACadSharp.Entities;
using ACadSharp.IO;
using mbi.cad;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.rebarx.core;
using mbi.rebarx.ui.drawing;
using Xunit;
using Arc = mbi.platform.drawing.Arc;
using PlatformSheet = mbi.platform.drawing.Sheet;
using Polyline = mbi.platform.drawing.Polyline;
using Viewport = mbi.platform.drawing.Viewport;

namespace RebarX.UI.Tests.Drawing
{
    /// <summary>
    /// Sheet 2's spiral, as the owner chose on #1518 (issuecomment-7963469031, choice D). The elevation's helix prints
    /// light, at <see cref="RebarXSheet2.HelixMm"/> on paper, front and back. The details print the bar's width at their
    /// scale, and the sections' cut prints at the reinforcement's weight. The Drawing tab's elevation keeps the bar's width
    /// at scale. Each is checked in the scenes, then in the PDF page and the CAD files the sheet writes.
    /// </summary>
    public class RebarXSheet2HelixTests
    {
        private static readonly TitleBlock Title = new TitleBlock("[Legal owner]", "[Project]", "[Client]", "[AB]", "[CD]", "[EF]",
                                                                  TitleBlock.DefaultStatus, "PRJ-RX", null);

        private static readonly IReadOnlyList<string> Notes = new[] { "ALL DIMENSIONS ARE IN mm AND LEVELS IN m. DO NOT SCALE." };

        // Independent specification of the two roles drawn at scale.
        private static PlatformSheet Original(PlatformSheet sheet) => new PlatformSheet(sheet.Size, sheet.Viewports,
            new PrintPalette("RX-", new[] { "drawing.bar", "drawing.bar.1", "drawing.bar.2", "drawing.bar.3",
                "drawing.bar.4", "drawing.ring", "drawing.spiral" }, new[] { "drawing.spiral", "drawing.ring" }));

        private static CadDocument Read(string format, PlatformSheet sheet)
        {
            var stream = new MemoryStream();
            if (format == "dwg") SheetCad.WriteDwg(stream, sheet);
            else SheetCad.WriteDxf(stream, sheet);
            byte[] bytes = stream.ToArray();
            return format == "dwg" ? DwgReader.Read(new MemoryStream(bytes), null) : DxfReader.Read(new MemoryStream(bytes), null);
        }

        private static PlatformSheet Sheet2() => RebarXSheet2.Of(SheetSize.A1, RebarXSheet2Tests.P1(), Title, Notes, [], [], [], null, 3, "v1", new List<string>().AddRange);

        // P1's spiral bar, mm: both its zones are H12.
        private static double SpiralBar() => RebarXSheet2Tests.P1().SpiralZones.Select(zone => zone.Bar).Distinct().Single();

        // P1's section cuts, as sheet 2 places them.
        private static IReadOnlyList<SectionCut> Cuts()
        {
            PileTypeSchedule p1 = RebarXSheet2Tests.P1();
            return PileSections.Cuts(p1.Row.CageLength, p1.LongitudinalZones, p1.SpiralZones, p1.RingZones);
        }

        // Every spiral stroke a scene draws, in order.
        private static List<StrokeStyle> SpiralStrokes(Scene scene)
            => scene.Layers.SelectMany(layer => layer.Primitives)
                   .Select(p => p is Polyline line ? line.Stroke : p is Arc arc ? arc.Stroke : default(StrokeStyle))
                   .Where(stroke => stroke.Role == PileRoles.Spiral).ToList();

        private static Scene SceneOf(PlatformSheet sheet, string id) => sheet.Viewports.Single(v => v.Id == id).Scene;

        public static IEnumerable<object[]> Formats => new[] { new object[] { "dwg" }, new object[] { "dxf" } };

        [Fact]
        public void The_elevation_s_helix_prints_light_front_and_back()
        {
            Assert.Equal(0.35, RebarXSheet2.HelixMm);
            Scene elevation = SceneOf(Sheet2(), RebarXSheet2.ElevationId);

            List<StrokeStyle> strokes = SpiralStrokes(elevation);
            Assert.NotEmpty(strokes);
            Assert.All(strokes, stroke => Assert.Equal(new StrokeStyle(PileRoles.Spiral, stroke.Kind, RebarXSheet2.HelixMm, SizeUnit.Paper), stroke));
            Assert.Contains(strokes, stroke => stroke.Kind == LineKind.Solid);
            Assert.Contains(strokes, stroke => stroke.Kind == LineKind.Dashed);
            Assert.Equal("v1|helix 0.35", elevation.Version);
        }

        [Fact]
        public void LightHelix_changes_the_spiral_s_strokes_alone()
        {
            // The Drawing tab's elevation: the helix at the bar's width at the scale across, the back at Helix.BackShare of it.
            Scene drawn = PileDrawings.Draw(RebarXSheet2Tests.Schedule(), "v1").Types.Single().Elevation;
            Scene light = RebarXSheet2.LightHelix(drawn);

            Assert.Equal(drawn.LocalOrigin, light.LocalOrigin);
            Assert.Equal(drawn.VerticalExaggeration, light.VerticalExaggeration);
            Assert.Equal(drawn.Layers.Select(l => (l.Id, l.Role, l.HitPriority, l.Primitives.Count)),
                         light.Layers.Select(l => (l.Id, l.Role, l.HitPriority, l.Primitives.Count)));

            double bar = SpiralBar() / 1000;
            int spirals = 0;
            for (int i = 0; i < drawn.Layers.Count; i++)
                for (int j = 0; j < drawn.Layers[i].Primitives.Count; j++)
                {
                    Primitive before = drawn.Layers[i].Primitives[j], after = light.Layers[i].Primitives[j];
                    if (before is Polyline line && line.Stroke.Role == PileRoles.Spiral)
                    {
                        double width = line.Stroke.Kind == LineKind.Solid ? bar : bar * Helix.BackShare;
                        Assert.Equal(new StrokeStyle(PileRoles.Spiral, line.Stroke.Kind, width, SizeUnit.World), line.Stroke);
                    }

                    if (AssertLight(before, after)) spirals++;
                }

            Assert.True(spirals > 1, "The elevation draws the helix's front and back halves.");
            Assert.Equal(SpiralStrokes(drawn).Count, spirals);
        }

        [Fact]
        public void LightHelix_prints_a_spiral_arc_light_and_leaves_an_arc_of_another_role()
        {
            // ElevationScene draws its helix as lines, but an arc of the spiral prints light the same way, solid or dashed.
            // An arc of another role, a ring's, stays as it is.
            var entity = new mbi.platform.EntityRef(PileEntities.Bar, "P1-05");
            var front = new Arc(entity, new Point2(0, -1), 0.6, 0, Math.PI,
                                new StrokeStyle(PileRoles.Spiral, LineKind.Solid, 0.012, SizeUnit.World));
            var back = new Arc(entity, new Point2(0, -1), 0.6, Math.PI, Math.PI,
                               new StrokeStyle(PileRoles.Spiral, LineKind.Dashed, 0.012 * Helix.BackShare, SizeUnit.World));
            var ring = new Arc(entity, new Point2(0, -3), 0.6, 0, 2 * Math.PI,
                               new StrokeStyle(PileRoles.Ring, LineKind.Solid, 0.012, SizeUnit.World));
            var scene = new Scene(new Point2(0, 0), new[]
            {
                new Layer("spiral", PileRoles.Spiral, new Primitive[] { front, back }, 1),
                new Layer("ring", PileRoles.Ring, new Primitive[] { ring }, 1),
            }, 1, "v1");

            Scene light = RebarXSheet2.LightHelix(scene);

            Assert.True(AssertLight(front, light.Layers[0].Primitives[0]));
            Assert.True(AssertLight(back, light.Layers[0].Primitives[1]));
            Assert.False(AssertLight(ring, light.Layers[1].Primitives[0]));
            Assert.Equal(new[] { LineKind.Solid, LineKind.Dashed },
                         light.Layers[0].Primitives.Cast<Arc>().Select(arc => arc.Stroke.Kind));
        }

        // Checks `after`, LightHelix's copy of `before`. A spiral line or arc comes back as the same shape of the same
        // entity, at HelixMm on paper, its kind kept: true. Any other shape comes back as the very same object: false.
        private static bool AssertLight(Primitive before, Primitive after)
        {
            switch (before)
            {
                case Polyline line when line.Stroke.Role == PileRoles.Spiral:
                    Polyline litLine = Assert.IsType<Polyline>(after);
                    Assert.Equal(line.Entity, litLine.Entity);
                    Assert.Equal(line.Points, litLine.Points);
                    Assert.Equal(line.Closed, litLine.Closed);
                    Assert.Equal(Lit(line.Stroke.Kind), litLine.Stroke);
                    return true;
                case Arc arc when arc.Stroke.Role == PileRoles.Spiral:
                    Arc litArc = Assert.IsType<Arc>(after);
                    Assert.Equal(arc.Entity, litArc.Entity);
                    Assert.Equal(arc.Centre, litArc.Centre);
                    Assert.Equal(arc.Radius, litArc.Radius);
                    Assert.Equal(arc.StartAngle, litArc.StartAngle);
                    Assert.Equal(arc.SweepAngle, litArc.SweepAngle);
                    Assert.Equal(Lit(arc.Stroke.Kind), litArc.Stroke);
                    return true;
                default:
                    Assert.Same(before, after);
                    return false;
            }
        }

        private static StrokeStyle Lit(LineKind kind) => new StrokeStyle(PileRoles.Spiral, kind, RebarXSheet2.HelixMm, SizeUnit.Paper);

        [Fact]
        public void The_details_keep_the_bar_s_width_and_the_sections_the_reinforcement_s_weight()
        {
            PlatformSheet sheet = Sheet2();
            double width = SpiralBar() / RebarXSheet2.SectionRatio;      // 1.2 mm for H12 at 1:10

            List<StrokeStyle> details = Cuts().Select(cut => RebarXSheet2.DetailsSlotId(cut))
                .SelectMany(id => sheet.Viewports.Where(v => v.Id == id)).SelectMany(v => SpiralStrokes(v.Scene)).ToList();
            Assert.Contains(details, stroke => stroke.Kind == LineKind.Solid);
            Assert.Contains(details, stroke => stroke.Kind == LineKind.Dashed);
            Assert.All(details, stroke => Assert.Equal(SizeUnit.Paper, stroke.Unit));
            Assert.Equal(new[] { width * Helix.BackShare, width },
                         details.Select(s => s.Width).Distinct().OrderBy(w => w));

            List<StrokeStyle> sections = Cuts().Select(cut => RebarXSheet2.SectionId(cut))
                .SelectMany(id => sheet.Viewports.Where(v => v.Id == id)).SelectMany(v => SpiralStrokes(v.Scene)).ToList();
            Assert.NotEmpty(sections);
            Assert.All(sections, stroke => Assert.Equal((SizeUnit.Paper, width), (stroke.Unit,stroke.Width)));
        }

        [Fact]
        public void Sheet2_s_page_prints_the_helix_light_and_the_details_at_the_bar_s_width()
        {
            // The widths the page strokes at: #1106 Q1's two, the helix's 0.35, and an H12's 1.2 and 0.84 in the details at 1:10,
            // and in the pile head's detail at 1:20 (#1359) an H12's 0.6 and 0.42; its bars and ring print at the reinforcement's weight.
            PlatformSheet sheet = Sheet2();
            var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
            Assert.Equal(SheetPdf.Write(Original(sheet), font), SheetPdf.Write(sheet, font));
            string content = SheetPdf.Content(sheet, font, FontSubset.Of(font, SheetPdf.TextOf(sheet))).Text;

            double[] widths = content.Split('\n').Where(line => line.EndsWith(" w", StringComparison.Ordinal))
                .Select(line => double.Parse(line.Substring(0, line.Length - 2), CultureInfo.InvariantCulture))
                .Distinct().OrderBy(w => w).ToArray();
            Assert.Equal(new[] { PrintPalette.ThinMm, RebarXSheet2.HelixMm, 0.42, PrintPalette.ThickMm, 0.6, 0.84, 1, 1.2, 2 }, widths);
        }

        [Theory]
        [MemberData(nameof(Formats))]
        public void Sheet2_s_cad_file_carries_the_helix_light_and_the_details_at_the_bar_s_width(string format)
        {
            PlatformSheet sheet = Sheet2();
            CadDocument read = Read(format, sheet);
            var expected = Read(format, Original(sheet));
            Assert.Equal(expected.Entities.Select(Signature), read.Entities.Select(Signature));

            static object Signature(Entity e) => (e.GetType(), e.Layer.Name, e.Layer.LineWeight, e.LineWeight, e.LineType.Name);

            // The elevation's helix and the sections' cut share the spiral's layer, at the role's 0.50: the helix's lines
            // carry 0.35, and the cut's circles the layer's own.
            List<Entity> spiral = read.Entities.Where(e => e.Layer.Name == "RX-drawing.spiral-spiral").ToList();
            Assert.Equal(LineWeightType.W50, spiral[0].Layer.LineWeight);
            List<LwPolyline> helix = spiral.OfType<LwPolyline>().ToList();
            Assert.NotEmpty(helix);
            Assert.All(helix, line => Assert.Equal(LineWeightType.W35, line.LineWeight));
            Assert.NotEmpty(spiral.OfType<Circle>());
            Assert.All(spiral.OfType<Circle>(), circle => Assert.Equal(LineWeightType.W120, circle.LineWeight));

            // The details' helix: an H12 at 1:10, 1.2 mm in front and 0.84 behind, the nearest standard lineweights 1.20 and 0.80.
            List<LwPolyline> details = read.Entities.Where(e => e.Layer.Name == "RX-drawing.spiral-details")
                .OfType<LwPolyline>().ToList();
            Assert.Contains(read.Entities.OfType<LwPolyline>(), line => Math.Abs(line.ConstantWidth - 2) < 1e-6);
            Assert.Equal(new[] { LineWeightType.W80, LineWeightType.W120 }, details.Where(line => line.ConstantWidth == 0).Select(line => line.LineWeight).Distinct().OrderBy(w => (short)w));
        }
    }
}
