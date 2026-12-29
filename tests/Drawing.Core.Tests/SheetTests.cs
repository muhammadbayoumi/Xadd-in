using System;
using System.Collections.Generic;
using mbi.platform;
using mbi.platform.drawing;
using Xunit;

namespace Platform.Tests.Drawing
{
    /// <summary>SheetSize, Viewport and Sheet (#1116, #1106's T1 part a): a sheet of paper and the scenes placed on it.</summary>
    public class SheetTests
    {
        private const int Digits = 9;

        private static Scene MakeScene(double exaggeration = 1)
            => new Scene(new Point2(0, 0), new[]
            {
                new Layer("concrete", "drawing.concrete", new Primitive[]
                {
                    new Polyline(default(EntityRef), new[] { new Point2(0, 0), new Point2(1, 0), new Point2(1, 18) }, true,
                                 new StrokeStyle("drawing.concrete", LineKind.Solid, 1, SizeUnit.Device)),
                }, 0),
            }, exaggeration, "v1");

        private static Viewport Elevation(Scene scene)
            => new Viewport("elevation", scene, PaperTransform.AtRatio(new Bounds(20, 20, 300, 574), 50, 1, new Point2(0.5, 9)));

        private static void AssertBounds(Bounds actual, double minX, double minY, double maxX, double maxY)
        {
            Assert.Equal(minX, actual.MinX, Digits);
            Assert.Equal(minY, actual.MinY, Digits);
            Assert.Equal(maxX, actual.MaxX, Digits);
            Assert.Equal(maxY, actual.MaxY, Digits);
        }

        private static void AssertPoint(Point2 actual, double x, double y)
        {
            Assert.Equal(x, actual.X, Digits);
            Assert.Equal(y, actual.Y, Digits);
        }

        private static void AssertSize(SheetSize size, string name, double width, double height)
        {
            Assert.Equal(name, size.Name);
            Assert.Equal(width, size.Width, Digits);
            Assert.Equal(height, size.Height, Digits);
        }

        [Fact]
        public void The_ISO_216_sizes_are_landscape_millimetres()
        {
            AssertSize(SheetSize.A0, "A0", 1189, 841);
            AssertSize(SheetSize.A1, "A1", 841, 594);
            AssertSize(SheetSize.A2, "A2", 594, 420);
            AssertSize(SheetSize.A3, "A3", 420, 297);
            AssertSize(SheetSize.A4, "A4", 297, 210);
            AssertBounds(SheetSize.A1.Paper, 0, 0, 841, 594);
        }

        [Fact]
        public void A_sheet_size_is_refused_when_it_is_not_a_landscape_rectangle()
        {
            Assert.Equal("name", Assert.Throws<ArgumentException>(() => new SheetSize(null, 10, 5)).ParamName);
            Assert.Equal("name", Assert.Throws<ArgumentException>(() => new SheetSize("  ", 10, 5)).ParamName);
            Assert.Equal("width", Assert.Throws<ArgumentOutOfRangeException>(() => new SheetSize("S", 0, 5)).ParamName);
            Assert.Equal("width", Assert.Throws<ArgumentOutOfRangeException>(() => new SheetSize("S", -1, 5)).ParamName);
            Assert.Equal("width", Assert.Throws<ArgumentOutOfRangeException>(() => new SheetSize("S", double.NaN, 5)).ParamName);
            Assert.Equal("height", Assert.Throws<ArgumentOutOfRangeException>(() => new SheetSize("S", 10, 0)).ParamName);
            Assert.Equal("height", Assert.Throws<ArgumentException>(() => new SheetSize("P", 210, 297)).ParamName);

            var square = new SheetSize("Square", 500, 500);
            AssertSize(square, "Square", 500, 500);
        }

        [Fact]
        public void A_viewport_keeps_its_scene_and_its_rectangle()
        {
            Scene scene = MakeScene();

            Viewport viewport = Elevation(scene);

            Assert.Equal("elevation", viewport.Id);
            Assert.Same(scene, viewport.Scene);
            AssertBounds(viewport.Paper, 20, 20, 300, 574);
        }

        [Fact]
        public void A_viewport_draws_its_scene_at_the_scene_s_exaggeration()
        {
            var paper = new Bounds(20, 20, 300, 574);
            var centre = new Point2(0.5, 9);

            var taken = new Viewport("v", MakeScene(0.25), PaperTransform.AtRatio(paper, 50, 0.25, centre));
            Assert.Equal(0.25, taken.Transform.VerticalExaggeration, Digits);

            var steeper = Assert.Throws<ArgumentException>(
                () => new Viewport("v", MakeScene(1), PaperTransform.AtRatio(paper, 50, 2, centre)));
            Assert.Equal("transform", steeper.ParamName);
            Assert.StartsWith("The viewport draws y 2 times x, and the scene 1 times.", steeper.Message);
            Assert.Equal("transform", Assert.Throws<ArgumentException>(
                () => new Viewport("v", MakeScene(0.25), PaperTransform.AtRatio(paper, 50, 1, centre))).ParamName);
        }

        [Fact]
        public void A_viewport_is_refused_without_an_id_a_scene_or_a_transform()
        {
            Scene scene = MakeScene();
            PaperTransform transform = PaperTransform.AtRatio(new Bounds(20, 20, 300, 574), 50, 1, new Point2(0.5, 9));

            Assert.Equal("id", Assert.Throws<ArgumentException>(() => new Viewport(null, scene, transform)).ParamName);
            Assert.Equal("id", Assert.Throws<ArgumentException>(() => new Viewport("", scene, transform)).ParamName);
            Assert.Equal("scene", Assert.Throws<ArgumentNullException>(() => new Viewport("v", null, transform)).ParamName);
            Assert.Equal("transform", Assert.Throws<ArgumentNullException>(() => new Viewport("v", scene, null)).ParamName);
        }

        [Fact]
        public void Paper_space_draws_millimetres_at_their_own_size()
        {
            Viewport paper = Viewport.PaperSpace("paper", MakeScene(), SheetSize.A1);

            AssertBounds(paper.Paper, 0, 0, 841, 594);
            Assert.Equal(1, paper.Transform.Scale, Digits);
            AssertPoint(paper.Transform.ToPaper(new Point2(10, 10)), 10, 10);
            AssertPoint(paper.Transform.ToPaper(new Point2(831, 584)), 831, 584);
            Assert.Equal(3.5, paper.Transform.PaperLength(3.5, SizeUnit.Paper), Digits);
            Assert.Equal(3.5, paper.Transform.PaperLength(3.5, SizeUnit.World), Digits);
        }

        [Fact]
        public void Paper_space_is_refused_for_an_exaggerated_scene_or_no_size()
        {
            Assert.Equal("transform", Assert.Throws<ArgumentException>(
                () => Viewport.PaperSpace("paper", MakeScene(2), SheetSize.A1)).ParamName);
            Assert.Equal("size", Assert.Throws<ArgumentNullException>(
                () => Viewport.PaperSpace("paper", MakeScene(), null)).ParamName);
        }

        [Fact]
        public void A_sheet_keeps_its_viewports_in_drawing_order()
        {
            Scene scene = MakeScene();
            Viewport elevation = Elevation(scene);
            Viewport paper = Viewport.PaperSpace("paper", scene, SheetSize.A1);
            var viewports = new List<Viewport> { elevation, paper };

            var sheet = new Sheet(SheetSize.A1, viewports, PrintPalette.Default);
            viewports.Clear();

            Assert.Same(SheetSize.A1, sheet.Size);
            Assert.Equal(2, sheet.Viewports.Count);
            Assert.Same(elevation, sheet.Viewports[0]);
            Assert.Same(paper, sheet.Viewports[1]);
            Assert.Same(paper, sheet.Find("paper"));
            Assert.Null(sheet.Find("plan"));
        }

        [Fact]
        public void A_sheet_is_refused_when_a_viewport_repeats_an_id_or_leaves_the_paper()
        {
            Scene scene = MakeScene();
            Viewport elevation = Elevation(scene);

            Assert.Equal("print", Assert.Throws<ArgumentNullException>(() => new Sheet(SheetSize.A1, new[] { elevation }, null)).ParamName);
            Assert.Equal("size", Assert.Throws<ArgumentNullException>(() => new Sheet(null, new[] { elevation }, PrintPalette.Default)).ParamName);
            Assert.Equal("viewports", Assert.Throws<ArgumentNullException>(() => new Sheet(SheetSize.A1, null, PrintPalette.Default)).ParamName);
            Assert.Equal("viewports", Assert.Throws<ArgumentException>(
                () => new Sheet(SheetSize.A1, new[] { elevation, null }, PrintPalette.Default)).ParamName);

            var twice = Assert.Throws<ArgumentException>(() => new Sheet(SheetSize.A1, new[]
            {
                Viewport.PaperSpace("a", scene, SheetSize.A1),
                Viewport.PaperSpace("a", scene, SheetSize.A1),
            }, PrintPalette.Default));
            Assert.Equal("viewports", twice.ParamName);
            Assert.Contains("\"a\"", twice.Message);

            var outside = Assert.Throws<ArgumentException>(() => new Sheet(SheetSize.A3, new[] { elevation }, PrintPalette.Default));
            Assert.Equal("viewports", outside.ParamName);
            Assert.Contains("\"elevation\"", outside.Message);

            var outsideSecond = Assert.Throws<ArgumentException>(
                () => new Sheet(SheetSize.A3, new[] { Viewport.PaperSpace("paper", scene, SheetSize.A3), elevation }, PrintPalette.Default));
            Assert.Equal("viewports", outsideSecond.ParamName);
            Assert.Contains("\"elevation\"", outsideSecond.Message);

            var whole = new Sheet(SheetSize.A3, new[] { Viewport.PaperSpace("paper", scene, SheetSize.A3) }, PrintPalette.Default);
            Assert.Single(whole.Viewports);
            Assert.Same(SheetSize.A3, whole.Size);

            Assert.Equal("id", Assert.Throws<ArgumentNullException>(() => whole.Find(null)).ParamName);
        }

        [Fact]
        public void A_sheet_compares_viewport_ids_ordinal()
        {
            Scene scene = MakeScene();
            Viewport lower = Viewport.PaperSpace("a", scene, SheetSize.A2);
            Viewport upper = Viewport.PaperSpace("A", scene, SheetSize.A2);

            var sheet = new Sheet(SheetSize.A2, new[] { lower, upper }, PrintPalette.Default);

            Assert.Equal(2, sheet.Viewports.Count);
            Assert.Same(lower, sheet.Find("a"));
            Assert.Same(upper, sheet.Find("A"));
        }
    }
}
