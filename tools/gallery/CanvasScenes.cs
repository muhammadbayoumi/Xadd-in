using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.rebarx.ui.drawing;

namespace mbi.gallery
{
    /// <summary>
    /// The scenes the canvas's scenarios and SP-S7's budgets draw (#149, C4). RebarX's are made by the module itself,
    /// through <see cref="PileDrawings.Draw"/>, from a sample project; the fakes are made here, so the canvas is
    /// pictured and measured with scenes no module has yet: grid coordinates far from the origin, and a dense scene.
    /// </summary>
    public static class CanvasScenes
    {
        // The gallery is a host: it gives RebarX's drawings their font before the first is asked for (#2486).
        static CanvasScenes() => SheetFont.From(SheetFontFile.Read);

        /// <summary>How many shapes <see cref="Dense"/> holds: #799's mixed case, measured at about 85 ms a full draw at full HD.</summary>
        public const int DenseShapes = 2000;

        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        /// <summary>
        /// RebarX's drawings of one pile type: an 18 m cage of 16T20 in a 1000 mm pile, cut from 12 m stock, the spiral
        /// T10@150 to 4.80 m then T10@100, rings T16@2500; the sample of tests/RebarX.UI.Tests (ElevationSceneTests.StockLap).
        /// </summary>
        /// <param name="version">The version the scenes carry, as the module's caller gives it.</param>
        /// <exception cref="InvalidOperationException">The sample draws no type: the module changed under it.</exception>
        public static PileTypeDrawing RebarX(string version)
        {
            var type = new PileTypeRow(0, "P1", 1000, 75, 18000, 2);
            var project = new PileProject(new PilePreferences(12000, 40, 60, 40, 100), new[] { type },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 18000, 16, 20) },
                new[] { new SpiralZoneRow(0, "P1", 0, 4800, 10, 150), new SpiralZoneRow(1, "P1", 4800, 18000, 10, 100) },
                new[] { new RingZoneRow(0, "P1", 0, 18000, 16, 2500) },
                new[] { new PileRow(0, "A1", "P1", 1000.0, 2000.0, -2.5, -20.5), new PileRow(1, "A2", "P1", 1003.6, 2000.0, -2.5, -20.5) });
            PileDrawings drawings = PileDrawings.Draw(PileSchedule.Build(project), version);
            if (drawings.Types.Count != 1 || drawings.Types[0].Sections.Count == 0)
                throw new InvalidOperationException("RebarX's sample no longer draws one type with its sections.");
            return drawings.Types[0];
        }

        /// <summary>RebarX's elevation of the sample type.</summary>
        public static Scene Elevation(string version) => RebarX(version).Elevation;

        /// <summary>RebarX's section through the sample type's lap: its second cut, or its only one.</summary>
        public static Scene Section(string version)
        {
            IReadOnlyList<PileSectionDrawing> sections = RebarX(version).Sections;
            return sections[Math.Min(1, sections.Count - 1)].Scene;
        }

        /// <summary>A scene with no layers: the canvas says <see cref="DrawingCanvas.EmptyText"/>.</summary>
        public static Scene Empty() => new Scene(new Point2(0, 0), new Layer[0], 1, "empty");

        /// <summary>
        /// Four piles on two grid axes, near 2.7 million metres east, with the origin taken off as design 3.7 asks: each pile
        /// a tinted disc, its outline and its mark; each axis a dash-dot line and its name. A fake: no module draws a plan yet.
        /// </summary>
        public static Scene PilesOnGrid(string version)
        {
            var origin = new Point2(2700000, 1234000);
            var outline = new StrokeStyle("drawing.structure", LineKind.Solid, 1, SizeUnit.Device);
            var axisLine = new StrokeStyle("drawing.alignment", LineKind.DashDot, 1, SizeUnit.Device);
            var piles = new List<Primitive>();
            for (int i = 0; i < 4; i++)
            {
                string mark = "P" + (i + 1).ToString(Invariant);
                var pile = new EntityRef("pile", mark);
                Point2 centre = new Point2(2700100.125 + 3 * (i % 2), 1234050.250 + 3 * (i / 2)).RelativeTo(origin);
                piles.Add(new Polygon(pile, Disc(centre, 0.5, 96), null, DrawingPalettes.ConcreteArea, null));
                piles.Add(new Arc(pile, centre, 0.5, 0, 2 * Math.PI, outline));
                piles.Add(new Label(pile, new Point2(centre.X + 0.2, centre.Y + 0.2), mark, 0.26 * Label.CapHeightPerEm, SizeUnit.World, LabelAlignment.Centre, 0, "drawing.annotation"));
            }

            var axes = new List<Primitive>();
            for (int k = 0; k < 2; k++)
            {
                string row = ((char)('A' + k)).ToString(), column = (k + 1).ToString(Invariant);
                double y = 50.250 + 3 * k, x = 100.125 + 3 * k;
                axes.Add(new Polyline(new EntityRef("axis", row), new[] { new Point2(98.75, y), new Point2(104.875, y) }, false, axisLine));
                axes.Add(new Polyline(new EntityRef("axis", column), new[] { new Point2(x, 48.875), new Point2(x, 55.0) }, false, axisLine));
                axes.Add(Note(new Point2(98.55, y), row, LabelAlignment.MiddleRight));
                axes.Add(Note(new Point2(x, 48.675), column, LabelAlignment.TopCentre));
            }

            return new Scene(origin, new[]
            {
                new Layer("piles", "drawing.concrete", piles, 1),
                new Layer("axes", "drawing.alignment", axes, 0),
            }, 1, version);
        }

        /// <summary>
        /// <see cref="DenseShapes"/> shapes of every kind on a 1 km square: discs, their outlines, bars, dashed lines, areas
        /// and labels, each its own entity. The heaviest scene the canvas is measured with (design 3.7: a few thousand
        /// primitives, an estimate); no module draws one this large in phase 1.
        /// </summary>
        public static Scene Dense(string version)
        {
            var bar = new StrokeStyle("drawing.bar.1", LineKind.Solid, 2, SizeUnit.Device);
            var dashed = new StrokeStyle("drawing.alignment", LineKind.Dashed, 1, SizeUnit.Device);
            var outline = new StrokeStyle("drawing.structure", LineKind.Solid, 1, SizeUnit.Device);
            var shapes = new List<Primitive>(DenseShapes);
            var random = new Random(149);
            for (int i = 0; shapes.Count < DenseShapes; i++)
            {
                var entity = new EntityRef("shape", i.ToString(Invariant));
                var at = new Point2(random.NextDouble() * 1000, random.NextDouble() * 1000);
                switch (i % 5)
                {
                    case 0: shapes.Add(new Polygon(entity, Disc(at, 4, 48), null, DrawingPalettes.ConcreteArea, outline)); break;
                    case 1: shapes.Add(new Arc(entity, at, 6, 0, 1.5 * Math.PI, outline)); break;
                    case 2: shapes.Add(new Polyline(entity, new[] { at, new Point2(at.X + 30, at.Y + 12), new Point2(at.X + 40, at.Y - 8) }, false, bar)); break;
                    case 3: shapes.Add(new Polyline(entity, new[] { at, new Point2(at.X + 60, at.Y) }, false, dashed)); break;
                    default: shapes.Add(new Label(entity, at, "S" + i.ToString(Invariant), 11 * Label.CapHeightPerEm, SizeUnit.Device, LabelAlignment.Centre, 0, "drawing.annotation")); break;
                }
            }

            return new Scene(new Point2(0, 0), new[] { new Layer("shapes", "drawing.structure", shapes, 0) }, 1, version);
        }

        private static Label Note(Point2 anchor, string text, LabelAlignment alignment) =>
            new Label(default(EntityRef), anchor, text, 12 * Label.CapHeightPerEm, SizeUnit.Device, alignment, 0, "drawing.annotation");

        private static IReadOnlyList<Point2> Disc(Point2 centre, double radius, int points)
        {
            var disc = new Point2[points];
            for (int i = 0; i < points; i++)
                disc[i] = new Point2(centre.X + radius * Math.Cos(2 * Math.PI * i / points), centre.Y + radius * Math.Sin(2 * Math.PI * i / points));
            return disc;
        }
    }
}
