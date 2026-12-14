using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Xml;
using mbi.platform;
using mbi.platform.drawing;
using Xunit;

namespace Platform.Tests.Drawing
{
    /// <summary>
    /// The scene pictures shown in the pull request (Drawing/Pictures), kept as fixtures. Each test scene is drawn
    /// again by <see cref="SvgPicture"/> and must match its committed picture, so a change to a primitive's bounds, or to
    /// what a scene holds, changes a picture that a reviewer sees. To draw them afresh after a deliberate change, set
    /// MBI_WRITE_PICTURES to the Drawing/Pictures folder and run these tests once: they write instead of compare.
    /// </summary>
    public class ScenePictureTests
    {
        internal const string WriteVariable = "MBI_WRITE_PICTURES";
        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
        private static readonly StrokeStyle Thin = new StrokeStyle("drawing.structure", LineKind.Solid, 1.5, SizeUnit.Device);
        private static readonly StrokeStyle Hair = new StrokeStyle("drawing.structure", LineKind.Solid, 1, SizeUnit.Device);

        public static TheoryData<string> Names => new TheoryData<string>
        {
            "arcs", "polygons", "markers-labels-symbols", "piles-on-grid", "pile-elevation",
        };

        [Theory]
        [MemberData(nameof(Names))]
        public void Each_test_scene_draws_as_its_committed_picture(string name)
        {
            (Scene scene, double pixelsPerMetre, string caption) = Picture(name);
            string drawn = SvgPicture.Draw(scene, pixelsPerMetre, caption);
            new XmlDocument().LoadXml(drawn);   // well formed, so a browser draws it

            WriteOrCompare(name, drawn);
        }

        /// <summary>Writes the picture with <see cref="WriteVariable"/> set; compares it with the committed one otherwise.</summary>
        internal static void WriteOrCompare(string name, string drawn)
        {
            string folder = Environment.GetEnvironmentVariable(WriteVariable);
            if (!string.IsNullOrEmpty(folder))
            {
                File.WriteAllText(Path.Combine(folder, name + ".svg"), drawn, new UTF8Encoding(false));
                return;
            }

            Assert.Equal(Lines(Committed(name)), Lines(drawn));
        }

        private static (Scene, double, string) Picture(string name)
        {
            switch (name)
            {
                case "arcs":
                    return (Arcs(), 24, "Arcs: the nine cases of the arc-bounds test, each in the rectangle of its ends and quadrant points");
                case "polygons":
                    return (Polygons(), 28, "Polygons: holes by the even-odd rule; a loop outside the outer one, which that rule fills; a fill alone; a stroke alone");
                case "markers-labels-symbols":
                    return (MarkersLabelsSymbols(), 40, "Markers, labels and symbols: sized in the world they have bounds; sized on screen, a point");
                case "piles-on-grid":
                    return (PilesOnGrid(), 40, "Piles on grid coordinates: the module takes the local origin off in double, so the scene holds small numbers");
                case "pile-elevation":
                    return (PileElevation(), 90, "Pile P1's elevation, 12 m drawn at vertical exaggeration 0.3; the lap filled translucent, as 8.1 allows; the lap's label, sized in metres, keeps its shape");
                default:
                    throw new ArgumentOutOfRangeException(nameof(name), name, "No such picture.");
            }
        }

        private static Scene Arcs()
        {
            var arcs = new List<Primitive>();
            var notes = new List<Primitive>();
            int i = 0;
            foreach (object[] arcCase in PrimitiveTests.ArcCases)
            {
                double start = (double)arcCase[0], sweep = (double)arcCase[1];
                var centre = new Point2(i % 3 * 7, -(i / 3) * 7);
                arcs.Add(new Arc(new EntityRef("case", (i + 1).ToString(Invariant)), centre, 2,
                    PrimitiveTests.Radians(start), PrimitiveTests.Radians(sweep), Thin));
                notes.Add(new Marker(default(EntityRef), centre, MarkerKind.Cross, 6, SizeUnit.Device, "drawing.annotation"));
                notes.Add(Note(new Point2(centre.X, centre.Y - 2.6), Degrees(start) + " " + (sweep > 0 ? "+" : "") + Degrees(sweep),
                    LabelAlignment.TopCentre));
                i++;
            }

            return new Scene(new Point2(0, 0), new[]
            {
                new Layer("arcs", "drawing.structure", arcs, 1),
                new Layer("notes", "drawing.annotation", notes, 0),
            }, 1, "picture:arcs");
        }

        private static Scene Polygons()
        {
            IReadOnlyList<Point2> outer = new[] { P(0, 0), P(10, 0), P(10, 6), P(0, 6) };
            IReadOnlyList<Point2> hole = new[] { P(2, 2), P(4, 2), P(4, 4) };
            IReadOnlyList<Point2> straying = new[] { P(12, 1), P(13, 1), P(13, 2) };
            var areas = new Primitive[]
            {
                new Polygon(new EntityRef("area", "with-holes"), outer, new[] { hole, straying }, "drawing.concrete", Thin),
                new Polygon(new EntityRef("area", "fill-only"), Square(15, 0, 3), null, "drawing.concrete", null),
                new Polygon(new EntityRef("area", "stroke-only"), Square(20, 0, 3), null, null, Thin),
            };
            var notes = new Primitive[]
            {
                Note(P(0, -0.5), "an outer loop, a hole, and a loop outside it", LabelAlignment.TopLeft),
                Note(P(15, -0.5), "a fill alone", LabelAlignment.TopLeft),
                Note(P(20, -0.5), "a stroke alone", LabelAlignment.TopLeft),
            };

            return new Scene(new Point2(0, 0), new[]
            {
                new Layer("areas", "drawing.concrete", areas, 1),
                new Layer("notes", "drawing.annotation", notes, 0),
            }, 1, "picture:polygons");
        }

        private static Scene MarkersLabelsSymbols()
        {
            var marks = new List<Primitive>();
            MarkerKind[] kinds = { MarkerKind.Dot, MarkerKind.Ring, MarkerKind.Cross };
            for (int i = 0; i < kinds.Length; i++)
            {
                string key = kinds[i].ToString().ToLowerInvariant();
                marks.Add(new Marker(new EntityRef("marker", key + "-world"), P(1 + 2 * i, 1), kinds[i], 1, SizeUnit.World, "drawing.bar"));
                marks.Add(new Marker(new EntityRef("marker", key + "-screen"), P(1 + 2 * i, 3.4), kinds[i], 8, SizeUnit.Device, "drawing.bar"));
            }

            var labels = new Primitive[]
            {
                new Label(new EntityRef("label", "one-line"), P(9, 1), "20T25", 0.25, SizeUnit.World, LabelAlignment.Centre, 0, "drawing.annotation"),
                new Label(new EntityRef("label", "two-lines"), P(9, 5.5), "+10T25\nP1-02", 0.25, SizeUnit.World, LabelAlignment.Centre,
                    Math.PI / 6, "drawing.annotation"),
            };
            var symbols = new Primitive[]
            {
                new Symbol(default(EntityRef), SymbolKind.NorthArrow, P(14, 5.5), 24),
                new Symbol(default(EntityRef), SymbolKind.ScaleBar, P(12, 1), 80),
            };
            var notes = new Primitive[]
            {
                Note(P(0.4, -0.2), "dot, ring and cross, 1 m in the world", LabelAlignment.TopLeft),
                Note(P(0.4, 2.8), "the same, 8 DIPs on screen", LabelAlignment.TopLeft),
                Note(P(9, 8.2), "world labels: a box no glyph leaves", LabelAlignment.BottomCentre),
            };

            return new Scene(new Point2(0, 0), new[]
            {
                new Layer("markers", "drawing.bar", marks, 2),
                new Layer("labels", "drawing.annotation", labels, 1),
                new Layer("symbols", "drawing.annotation", symbols, 0),
                new Layer("notes", "drawing.annotation", notes, 0),
            }, 1, "picture:markers-labels-symbols");
        }

        internal static Scene PilesOnGrid()
        {
            // As a module builds it (design-shell.md 8.1): the origin is taken off in double before any primitive exists.
            var origin = new Point2(2_700_000, 1_234_000);
            Point2 Grid(double x, double y) => new Point2(x, y).RelativeTo(origin);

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
                    piles.Add(new Marker(pile, centre, MarkerKind.Dot, 1, SizeUnit.World, "drawing.concrete"));
                    piles.Add(new Arc(pile, centre, 0.5, 0, 2 * Math.PI, outline));
                    piles.Add(new Label(pile, centre, mark, 0.3, SizeUnit.World, LabelAlignment.Centre, 0, "drawing.annotation"));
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

            return new Scene(origin, new[]
            {
                new Layer("piles", "drawing.concrete", piles, 1),
                new Layer("axes", "drawing.alignment", axes, 0),
            }, 1, "picture:piles-on-grid");
        }

        internal static Scene PileElevation()
        {
            // Pile P1 of RebarX's pages: 12 m, 20T25 from 0.00 to 7.00 and 20T20 from 6.00 to 12.00, lapped 1 m. The bars
            // are drawn apart, as the pages draw them, so the lap shows; the elevation's depths run down, y up.
            var pile = new EntityRef("pile", "P1");
            var t25 = new StrokeStyle("drawing.bar", LineKind.Solid, 3, SizeUnit.Device);
            var t20 = new StrokeStyle("drawing.bar", LineKind.Solid, 2.4, SizeUnit.Device);
            var cut = new StrokeStyle("drawing.structure", LineKind.Dashed, 1.2, SizeUnit.Device);
            var body = new Primitive[]
            {
                new Polygon(pile, Rectangle(-0.5, -12, 0.5, 0), null, "drawing.concrete", Hair),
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
                // Sized in metres, it is drawn at the scale across and keeps its shape at 0.3 (#141 part 2, decision 2).
                new Label(new EntityRef("lap", "P1-1"), P(0.62, -6.5), "lap 1.00 m", 0.12, SizeUnit.World, LabelAlignment.MiddleLeft, 0, "drawing.annotation"),
            };
            foreach (double depth in new[] { 0.0, 6, 7, 12 })
            {
                notes.Add(new Polyline(default(EntityRef), new[] { P(-0.83, -depth), P(-0.52, -depth) }, false, Hair));
                notes.Add(Note(P(-1.3, -depth), depth.ToString("0.00", Invariant), LabelAlignment.MiddleLeft));
            }

            return new Scene(new Point2(0, 0), new[]
            {
                new Layer("body", "drawing.concrete", body, 0),
                new Layer("bars", "drawing.bar", bars, 2),
                new Layer("notes", "drawing.annotation", notes, 1),
            }, 0.3, "picture:pile-elevation");
        }

        private static Label Note(Point2 anchor, string text, LabelAlignment alignment) =>
            new Label(default(EntityRef), anchor, text, 11, SizeUnit.Device, alignment, 0, "drawing.annotation");

        private static Point2 P(double x, double y) => new Point2(x, y);

        private static IReadOnlyList<Point2> Square(double x, double y, double side) => Rectangle(x, y, x + side, y + side);

        private static IReadOnlyList<Point2> Rectangle(double minX, double minY, double maxX, double maxY) =>
            new[] { P(minX, minY), P(maxX, minY), P(maxX, maxY), P(minX, maxY) };

        private static string Degrees(double degrees) => degrees.ToString("0", Invariant) + "°";

        private static string Committed(string name)
        {
            using (Stream stream = typeof(ScenePictureTests).Assembly.GetManifestResourceStream("Pictures." + name + ".svg"))
            {
                Assert.True(stream != null, "No committed picture " + name + ".svg. Draw it with " + WriteVariable + " set.");
                using (var reader = new StreamReader(stream, Encoding.UTF8))
                {
                    return reader.ReadToEnd();
                }
            }
        }

        // Git may check the pictures out with CRLF; the drawing writes LF.
        private static string Lines(string text) => text.Replace("\r\n", "\n");
    }
}
