using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;
using mbi.rebarx.core;
using mbi.rebarx.ui.drawing;

namespace mbi.gallery
{
    /// <summary>
    /// MOCK (#149 stage 4): the scenes the canvas surface draws. RebarX's are built by the module's own builders from the
    /// sample inputs of tests/RebarX.UI.Tests (ElevationSceneTests.StockLap, SectionSceneTests.StockLap); the fakes are
    /// copied from tests/Platform.Tests/Drawing/ScenePictureTests.cs.
    /// </summary>
    internal static class CanvasScenes
    {
        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        /// <summary>An 18 m cage of 16T20 in a 1000 mm pile, cut from 12 m stock, the spiral T10@150 to 4.80 m then T10@100.</summary>
        public static PileTypeSchedule StockLap()
        {
            var type = new PileTypeRow(0, "P1", 1000, 75, 18000, 2);
            var project = new PileProject(new PilePreferences(12000, 40, 60, 40, 100), new[] { type },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 18000, 16, 20) },
                new[] { new SpiralZoneRow(0, "P1", 0, 4800, 10, 150), new SpiralZoneRow(1, "P1", 4800, 18000, 10, 100) },
                new[] { new RingZoneRow(0, "P1", 0, 18000, 16, 2500) },
                new[] { new PileRow(0, "A1", "P1", 1000.0, 2000.0, -2.5, -20.5), new PileRow(1, "A2", "P1", 1003.6, 2000.0, -2.5, -20.5) });
            PileSchedule schedule = PileSchedule.Build(project);
            if (schedule.Issues.Count > 0) throw new InvalidOperationException("The sample holds an issue.");
            return schedule.Types.Single();
        }

        /// <summary>RebarX's elevation of the stock-lap type, as the module draws it.</summary>
        public static Scene Elevation() => ElevationScene.Draw(StockLap(), "elevation:v1");

        /// <summary>RebarX's section B (11.40 m, through the lap) of the stock-lap type.</summary>
        public static Scene Section()
        {
            PileTypeSchedule type = StockLap();
            IReadOnlyList<SectionCut> cuts = PileSections.Cuts(type.Row.CageLength, type.LongitudinalZones, type.SpiralZones, type.RingZones);
            return SectionScene.Draw(type, cuts[1], "section:v1");
        }

        /// <summary>The pile toe of <see cref="Elevation"/>, in the scene: the bottom of the concrete on the axis.</summary>
        public static Point2 Toe(Scene elevation)
        {
            Layer concrete = elevation.Layers.First(layer => layer.Id == "concrete");
            return new Point2(0, concrete.Bounds.MinY);
        }

        /// <summary>A point on the first bar of layer bar.1, between the first two rings.</summary>
        public static Point2 OnABar(Scene elevation)
        {
            var bar = (Polyline)elevation.Layers.First(layer => layer.Id == "bar.1").Primitives.First();
            return new Point2(bar.Points[0].X, -3.75);
        }

        /// <summary>The scene's longest label.</summary>
        public static Label LongestLabel(Scene scene)
            => scene.Layers.SelectMany(layer => layer.Primitives).OfType<Label>().OrderByDescending(label => label.Text.Length).First();

        /// <summary>No layers: the canvas draws only its background.</summary>
        public static Scene Empty() => new Scene(new Point2(0, 0), new Layer[0], 1, "empty:v1");

        /// <summary>
        /// The test pictures' piles on grid coordinates near 2.7 million metres. With <paramref name="raw"/>, the points are
        /// kept in grid coordinates (local origin 0, 0), as a module that forgot to take the origin off would; the renderer
        /// must still draw them right, since it works in double.
        /// </summary>
        private static IReadOnlyList<Point2> Disc(Point2 centre, double radius)
        {
            var points = new Point2[96];
            for (int i = 0; i < points.Length; i++)
                points[i] = new Point2(centre.X + radius * Math.Cos(2 * Math.PI * i / points.Length), centre.Y + radius * Math.Sin(2 * Math.PI * i / points.Length));
            return points;
        }

        public static Scene PilesOnGrid(bool raw)
        {
            var origin = new Point2(2_700_000, 1_234_000);
            Point2 Grid(double x, double y) => raw ? new Point2(x, y) : new Point2(x, y).RelativeTo(origin);

            var outline = new StrokeStyle("drawing.structure", LineKind.Solid, 1, SizeUnit.Device);
            var axisLine = new StrokeStyle("drawing.alignment", LineKind.DashDot, 1, SizeUnit.Device);
            var piles = new List<Primitive>();
            for (int j = 0; j < 2; j++)
            {
                for (int i = 0; i < 2; i++)
                {
                    string mark = "P" + (1 + i + 2 * j).ToString(Invariant);
                    var pile = new EntityRef("pile", mark);
                    Point2 centre = Grid(2_700_100.125 + 3 * i, 1_234_050.250 + 3 * j);
                    piles.Add(new Polygon(pile, Disc(centre, 0.5), null, "drawing.concrete.area", null));   // stage 5 fix: an area, tinted (#674)
                    piles.Add(new Arc(pile, centre, 0.5, 0, 2 * Math.PI, outline));
                    // round 2, should 4: the name sits in the pile's upper-right quarter, off the grid lines that cross its centre
                    piles.Add(new Label(pile, new Point2(centre.X + 0.2, centre.Y + 0.2), mark, 0.26, SizeUnit.World, LabelAlignment.Centre, 0, "drawing.annotation"));
                }
            }

            var axes = new List<Primitive>();
            for (int k = 0; k < 2; k++)
            {
                string row = ((char)('A' + k)).ToString(), column = (k + 1).ToString(Invariant);
                double y = 1_234_050.250 + 3 * k, x = 2_700_100.125 + 3 * k;
                axes.Add(new Polyline(new EntityRef("axis", row), new[] { Grid(2_700_098.75, y), Grid(2_700_104.875, y) }, false, axisLine));
                axes.Add(new Polyline(new EntityRef("axis", column), new[] { Grid(x, 1_234_048.875), Grid(x, 1_234_055.000) }, false, axisLine));
                axes.Add(Note(Grid(2_700_098.55, y), row, LabelAlignment.MiddleRight));
                axes.Add(Note(Grid(x, 1_234_048.675), column, LabelAlignment.TopCentre));
            }

            return new Scene(raw ? new Point2(0, 0) : origin, new[]
            {
                new Layer("piles", "drawing.concrete", piles, 1),
                new Layer("axes", "drawing.alignment", axes, 0),
            }, 1, raw ? "picture:piles-on-grid-raw" : "picture:piles-on-grid");
        }

        /// <summary>Pile P1's centre on the grid, in the scene's coordinates.</summary>
        public static Point2 FirstPileEdge(bool raw)
        {
            var centre = new Point2(2_700_100.125 + 0.5, 1_234_050.250);
            return raw ? centre : centre.RelativeTo(new Point2(2_700_000, 1_234_000));
        }

        /// <summary>
        /// The test pictures' pile elevation, "partly blocked": the part below 6.00 m drawn dashed (its outline and its T20
        /// bars), as a module draws what it cannot yet confirm. A fake scene; it carries no product sentence.
        /// </summary>
        public static Scene PartlyBlocked() => PartlyBlocked(LineKind.Phantom);

        /// <summary>The same scene with blocked drawn in <paramref name="blocked"/>: the stage-6 choice's alternative is DashDot.</summary>
        public static Scene PartlyBlocked(LineKind blocked)
        {
            var pile = new EntityRef("pile", "P1");
            var t25 = new StrokeStyle("drawing.bar", LineKind.Solid, 3, SizeUnit.Device);
            var t20 = new StrokeStyle("drawing.bar", blocked, 2.4, SizeUnit.Device);
            var hair = new StrokeStyle("drawing.structure", LineKind.Solid, 1, SizeUnit.Device);
            var hairDashed = new StrokeStyle("drawing.structure", blocked, 1, SizeUnit.Device);   // round 2 must 2: blocked = phantom (ISO 128-2 type 05), apart from back turns and alignments
            var cut = new StrokeStyle("drawing.structure", LineKind.Dashed, 1.2, SizeUnit.Device);
            var body = new Primitive[]
            {
                new Polygon(pile, Rectangle(-0.5, -6, 0.5, 0), null, "drawing.concrete.area", hair),
                new Polyline(pile, new[] { P(-0.5, -6), P(-0.5, -12), P(0.5, -12), P(0.5, -6) }, false, hairDashed),
                new Polygon(new EntityRef("lap", "P1-1"), Rectangle(-0.48, -7, 0.48, -6), null, "drawing.lap", null),
            };
            var bars = new List<Primitive>();
            foreach (double side in new[] { -1.0, 1.0 })
            {
                bars.Add(new Polyline(new EntityRef("bar", "P1-T25"), new[] { P(side * 0.367, 0), P(side * 0.367, -7) }, false, t25));
                bars.Add(new Polyline(new EntityRef("bar", "P1-T20"), new[] { P(side * 0.3, -6), P(side * 0.3, -12) }, false, t20));
            }

            var notes = new List<Primitive>
            {
                new Polyline(new EntityRef("section", "A"), new[] { P(-0.69, -3), P(0.69, -3) }, false, cut),
                new Label(new EntityRef("section", "A"), P(-0.72, -3), "A", 15, SizeUnit.Device, LabelAlignment.MiddleRight, 0, "drawing.annotation"),
                Note(P(0, -1.5), "20T25", LabelAlignment.Centre),
                Note(P(0, -6.5), "20T20", LabelAlignment.Centre),
                Note(P(0.62, -9), "Below 6.00:\npartly blocked,\ndrawn as an outline", LabelAlignment.MiddleLeft),   // round 2 must 2: three short lines fit a 280 DIP pane   // stage 5 item 4: say why
            };
            foreach (double depth in new[] { 0.0, 6, 7, 12 })
            {
                notes.Add(new Polyline(default(EntityRef), new[] { P(-0.83, -depth), P(-0.52, -depth) }, false, hair));
                notes.Add(Note(P(-1.3, -depth), depth.ToString("0.00", Invariant), LabelAlignment.MiddleLeft));
            }

            return new Scene(new Point2(0, 0), new[]
            {
                new Layer("body", "drawing.concrete", body, 0),
                new Layer("bars", "drawing.bar", bars, 2),
                new Layer("notes", "drawing.annotation", notes, 1),
            }, 0.3, "picture:partly-blocked:" + blocked);
        }

        private static Label Note(Point2 anchor, string text, LabelAlignment alignment) =>
            new Label(default(EntityRef), anchor, text, 12, SizeUnit.Device, alignment, 0, "drawing.annotation");   // stage 5 item 13: Fluent Caption 1, 12

        private static Point2 P(double x, double y) => new Point2(x, y);

        private static IReadOnlyList<Point2> Rectangle(double minX, double minY, double maxX, double maxY) =>
            new[] { P(minX, minY), P(maxX, minY), P(maxX, maxY), P(minX, maxY) };
    }
}
