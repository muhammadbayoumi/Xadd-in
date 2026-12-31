using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.rebarx.ui.drawing;
using Xunit;
using PlatformSheet = mbi.platform.drawing.Sheet;

namespace RebarX.UI.Tests
{
    /// <summary>
    /// A pile with a bar type left out is drawn with the bars it has (#1839): the whole of sheet 2, and of sheet 3 where the
    /// type has one, the screen's elevation and its sections, for each way a bar type goes missing.
    /// </summary>
    public class MissingBarsTests
    {
        private static readonly TitleBlock Title = new TitleBlock("[Legal owner]", "[Project]", "[Client]", "[AB]", "[CD]", "[EF]",
                                                                  TitleBlock.DefaultStatus, "", null);

        private static readonly string[] Notes = { "ALL DIMENSIONS ARE IN mm AND LEVELS IN m. DO NOT SCALE." };

        // The input, whether the type has four sections (sheet 3), and the bars it is drawn with: m main, s spiral, r rings.
        public static IEnumerable<object[]> Missing()
        {
            foreach (bool four in new[] { false, true })
            {
                yield return new object[] { "whole", four, "msr" };
                yield return new object[] { "no spiral", four, "mr" };
                yield return new object[] { "no rings", four, "ms" };
                yield return new object[] { "no main bars", four, "s" };
                yield return new object[] { "blank spiral bar", four, "mr" };
                yield return new object[] { "blank ring bar", four, "ms" };
                yield return new object[] { "blank main bar", four, "s" };
                yield return new object[] { "no bars", four, "" };
            }
        }

        [Theory]
        [MemberData(nameof(Missing))]
        public void Every_drawing_shows_the_bars_there_are(string missing, bool four, string bars)
        {
            PileTypeSchedule type = Type(missing, four);
            Assert.False(type.DrawingStops);
            Assert.Equal(bars, Letters(type.Bars.Select(b => b.Role)));

            PileDrawings drawings = PileDrawings.Draw(PileSchedule.Build(Project(missing, four)), "v1");
            Assert.Empty(drawings.LeftOut);
            PileTypeDrawing drawing = Assert.Single(drawings.Types);
            Shows(bars, new[] { drawing.Elevation });
            foreach (Scene scene in drawing.Sections.Select(s => s.Scene).Concat(new[] { drawing.Elevation })) Finite(scene);

            bool three = RebarXSheet3.Needed(SheetSize.A1, type);
            if (missing == "whole") Assert.True(three);
            int sheets = RebarXSheet3.SheetsOf(SheetSize.A1, type);
            PlatformSheet sheet2 = RebarXSheet2.Of(SheetSize.A1, type, Title, Notes, [], [], [], null, sheets, "v1", new List<string>().AddRange);
            Whole(sheet2);
            var elevation = sheet2.Find("elevation");
            var chains = elevation.Scene.Layers.Single(l => l.Id == "annotation").Primitives.OfType<Dimension>()
                .Where(d => d.From.X == d.To.X && d.From.X < 0).Select(d => d.From.X).Distinct().ToArray();
            Assert.Equal(bars.Length, chains.Length);
            if (chains.Length > 0)
                Assert.Equal(11.8, (-chains[0] * 1000 - type.Row.Diameter / 2) / elevation.Transform.Ratio, 6);
            Shows(bars, sheet2.Viewports.Skip(1).Select(v => v.Scene));     // The first is the paper: its frame and blocks.
            if (!three) return;
            PlatformSheet sheet3 = RebarXSheet3.Of(SheetSize.A1, type, Title, Notes, Array.Empty<Party>(), Array.Empty<Revision>(), Array.Empty<Reference>(), null,
                                                   sheets, "v1", new List<string>().AddRange);
            Whole(sheet3);
        }

        // Each bar type is drawn where it is there, and nowhere where it is not: by the pens of the lines drawn.
        private static void Shows(string bars, IEnumerable<Scene> scenes)
        {
            var roles = new HashSet<string>(scenes.SelectMany(s => s.Layers).SelectMany(l => l.Primitives).OfType<Polyline>().Select(p => p.Stroke.Role));
            Assert.Equal(bars.Contains("s"), roles.Contains(PileRoles.Spiral));
            Assert.Equal(bars.Contains("r"), roles.Contains(PileRoles.Ring));
            Assert.Equal(bars.Contains("m"), roles.Any(r => r.StartsWith("drawing.bar.", StringComparison.Ordinal)));
        }

        // The sheet as printed: every number is one, every drawing is inside the sheet, and the PDF is written.
        private static void Whole(PlatformSheet sheet)
        {
            foreach (Viewport view in sheet.Viewports) Finite(view.Scene);
            var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
            byte[] pdf = SheetPdf.Write(sheet, font);
            Assert.NotEmpty(pdf);
            string words = string.Join(" ", sheet.Viewports.Select(v => v.Scene).SelectMany(s => s.Layers)
                                                                 .SelectMany(l => l.Primitives).OfType<Label>().Select(l => l.Text));
            Assert.DoesNotContain("NaN", words);
            Assert.DoesNotContain("Infinity", words);
        }

        private static void Finite(Scene scene)
        {
            foreach (Primitive primitive in scene.Layers.SelectMany(l => l.Primitives))
            {
                IEnumerable<Point2> points = primitive is Polyline line ? line.Points : primitive is Label label ? new[] { label.Anchor } : new Point2[0];
                Assert.All(points, p => Assert.False(double.IsNaN(p.X + p.Y) || double.IsInfinity(p.X + p.Y), primitive.GetType().Name + " of " + primitive.Entity.Key));
            }
        }

        private static string Letters(IEnumerable<BarRole> roles)
        {
            var there = new HashSet<BarRole>(roles);
            return (there.Contains(BarRole.Longitudinal) ? "m" : "") + (there.Contains(BarRole.Spiral) ? "s" : "") + (there.Contains(BarRole.Ring) ? "r" : "");
        }

        internal static PileTypeSchedule Type(string missing, bool four) => Assert.Single(PileSchedule.Build(Project(missing, four)).Types);

        // The example's P1, with a third spiral zone from 15 m where it has four sections, and its bars missing as named.
        internal static PileProject Project(string missing, bool four)
        {
            double Bar(string of, double size) => missing == "blank " + of + " bar" ? double.NaN : size;
            bool Has(string of) => missing != "no " + of && missing != "no bars";
            PileProject whole = Example.InCode();
            double spiral = Bar("spiral", 12), main = Bar("main", 25);
            SpiralZoneRow[] spirals = four
                ? new[] { new SpiralZoneRow(0, "P1", 0, 3000, spiral, 100), new SpiralZoneRow(1, "P1", 3000, 15000, spiral, 150), new SpiralZoneRow(2, "P1", 15000, 18000, spiral, 100) }
                : new[] { new SpiralZoneRow(0, "P1", 0, 3000, spiral, 100), new SpiralZoneRow(1, "P1", 3000, 18000, spiral, 150) };
            return new PileProject(whole.Preferences, whole.Types,
                Has("main bars") ? new[] { new LongitudinalZoneRow(0, "P1", 0, 10000, 20, main), new LongitudinalZoneRow(1, "P1", 10000, 18000, 10, main) } : new LongitudinalZoneRow[0],
                Has("spiral") ? spirals : new SpiralZoneRow[0],
                Has("rings") ? new[] { new RingZoneRow(0, "P1", 0, 18000, Bar("ring", 20), 2000) } : new RingZoneRow[0],
                whole.Piles, whole.Caps);
        }
    }
}
