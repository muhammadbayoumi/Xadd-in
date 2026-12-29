using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;
using Xunit;

namespace Platform.Tests.Drawing
{
    /// <summary>
    /// What the tests of a set share (#2889): a paper scene, a drawing's scene, a page and a set. No product is named.
    /// </summary>
    internal static class SheetSetSamples
    {
        public const string Role = "drawing.structure";

        /// <summary>A paper scene with no shape, at an exaggeration of 1.</summary>
        public static Scene Paper() => new Scene(new Point2(0, 0), new Layer[0], 1, "paper");

        /// <summary>A drawing's scene at an exaggeration, of one layer holding the primitives.</summary>
        public static Scene SceneOf(double exaggeration, params Primitive[] primitives)
            => new Scene(new Point2(0, 0), new[] { new Layer("shape", Role, primitives, 0) }, exaggeration, "v1");

        /// <summary>A filled square with no stroke, so its ink is exactly its outline.</summary>
        public static Polygon Square(double minX, double minY, double maxX, double maxY)
            => new Polygon(default(EntityRef),
                           new[] { new Point2(minX, minY), new Point2(maxX, minY), new Point2(maxX, maxY), new Point2(minX, maxY) },
                           null, Role, null);

        /// <summary>A drawing at a scale, placed by the plan unless told otherwise, its scene at an exaggeration of 1.</summary>
        public static ModelDrawing DrawingOf(string id, double ratio, params Primitive[] primitives)
            => new ModelDrawing(id, SceneOf(1, primitives), ratio, DrawingPlacement.Placed);

        /// <summary>A view of a drawing: a rectangle on paper and the scene's point at its centre; not turned.</summary>
        public static SheetView View(ModelDrawing drawing, Bounds paper, Point2 centre) => new SheetView(drawing, paper, centre);

        /// <summary>A page with a paper scene of no shape and the views, in drawing order.</summary>
        public static SheetPage Page(string id, string tabName, SheetSize size, params SheetView[] views)
            => new SheetPage(id, tabName, size, Paper(), views);

        /// <summary>A frame, a scene of no shape, for each paper size's name.</summary>
        public static Dictionary<string, Scene> Frames(params string[] sizes)
        {
            var frames = new Dictionary<string, Scene>();
            foreach (string size in sizes) frames[size] = Paper();
            return frames;
        }

        /// <summary>The weights a set is given unless a test gives its own: one role's.</summary>
        public static readonly IReadOnlyDictionary<string, double> Weights = new Dictionary<string, double> { [Role] = 0.35 };

        /// <summary>A set of the pages in the given unit, with a frame for each size named and one role's weight.</summary>
        public static SheetSet Set(ModelUnit unit, IReadOnlyDictionary<string, Scene> frames, params SheetPage[] pages)
            => Set(unit, frames, Weights, pages);

        /// <summary>A set of the pages in the given unit, with a frame for each size named and the given weights.</summary>
        public static SheetSet Set(ModelUnit unit, IReadOnlyDictionary<string, Scene> frames, IReadOnlyDictionary<string, double> weights,
                                   params SheetPage[] pages)
            => new SheetSet(pages, frames, "T-", weights, unit);
    }

    /// <summary>
    /// ModelDrawing, SheetView, SheetPage and SheetSet (#2889, the first part of #2769): a set of sheets as data, and
    /// each bad one refused with a reason.
    /// </summary>
    public class SheetSetTests
    {
        private static readonly Bounds Window = new Bounds(20, 80, 420, 560);

        private static readonly Point2 Middle = new Point2(0, 9);

        [Fact]
        public void A_drawing_keeps_its_id_its_scene_its_scale_and_where_it_stands()
        {
            Scene scene = SheetSetSamples.SceneOf(1, SheetSetSamples.Square(0, 0, 1, 1));

            var placed = new ModelDrawing("plan", scene, 50, DrawingPlacement.Placed);
            var own = new ModelDrawing("plan", scene, 20.94, DrawingPlacement.OwnCoordinates);

            Assert.Equal("plan", placed.Id);
            Assert.Same(scene, placed.Scene);
            Assert.Equal(50, placed.Ratio);
            Assert.Equal(DrawingPlacement.Placed, placed.Placement);
            Assert.Equal(20.94, own.Ratio);
            Assert.Equal(DrawingPlacement.OwnCoordinates, own.Placement);
        }

        [Fact]
        public void A_drawing_is_refused_without_an_id_a_scene_or_a_scale()
        {
            Scene scene = SheetSetSamples.Paper();

            Assert.Equal("id", Assert.Throws<ArgumentException>(() => new ModelDrawing(null, scene, 50, DrawingPlacement.Placed)).ParamName);
            Assert.Equal("id", Assert.Throws<ArgumentException>(() => new ModelDrawing(" ", scene, 50, DrawingPlacement.Placed)).ParamName);
            Assert.Equal("scene", Assert.Throws<ArgumentNullException>(() => new ModelDrawing("d", null, 50, DrawingPlacement.Placed)).ParamName);
            Assert.Equal("ratio", Assert.Throws<ArgumentOutOfRangeException>(() => new ModelDrawing("d", scene, 0, DrawingPlacement.Placed)).ParamName);
            Assert.Equal("ratio", Assert.Throws<ArgumentOutOfRangeException>(() => new ModelDrawing("d", scene, -50, DrawingPlacement.Placed)).ParamName);
            Assert.Equal("ratio", Assert.Throws<ArgumentOutOfRangeException>(() => new ModelDrawing("d", scene, double.NaN, DrawingPlacement.Placed)).ParamName);
            Assert.Equal("ratio", Assert.Throws<ArgumentOutOfRangeException>(() => new ModelDrawing("d", scene, 1e10, DrawingPlacement.Placed)).ParamName);
            Assert.Equal("placement", Assert.Throws<ArgumentOutOfRangeException>(
                () => new ModelDrawing("d", scene, 50, (DrawingPlacement)5)).ParamName);
        }

        [Fact]
        public void A_drawing_is_refused_at_a_scale_no_view_draws_at()
        {
            // 1:1e-13 would draw a metre a million kilometres long on paper: past what a view takes.
            Assert.Throws<ArgumentOutOfRangeException>(() => new ModelDrawing("d", SheetSetSamples.Paper(), 1e-13, DrawingPlacement.Placed));

            // The largest and the smallest scale a view draws at are taken, and so is one larger than life.
            Assert.Equal(1e9, new ModelDrawing("d", SheetSetSamples.Paper(), 1e9, DrawingPlacement.Placed).Ratio);
            Assert.Equal(1e-8, new ModelDrawing("d", SheetSetSamples.Paper(), 1e-8, DrawingPlacement.Placed).Ratio);
            Assert.Equal(0.5, new ModelDrawing("d", SheetSetSamples.Paper(), 0.5, DrawingPlacement.Placed).Ratio);
        }

        [Fact]
        public void A_view_keeps_its_drawing_its_rectangle_and_the_point_it_centres_on_and_is_not_turned()
        {
            var drawing = new ModelDrawing("plan", SheetSetSamples.Paper(), 50, DrawingPlacement.Placed);

            SheetView view = new SheetView(drawing, Window, Middle);

            Assert.Same(drawing, view.Drawing);
            Assert.Equal(Window, view.Paper);
            Assert.Equal(Middle, view.Centre);
            Assert.Equal(0, view.Turn);
        }

        [Fact]
        public void A_view_is_refused_without_a_drawing_a_rectangle_or_a_point()
        {
            var drawing = new ModelDrawing("plan", SheetSetSamples.Paper(), 50, DrawingPlacement.Placed);

            Assert.Equal("drawing", Assert.Throws<ArgumentNullException>(() => new SheetView(null, Window, Middle)).ParamName);
            Assert.Equal("paper", Assert.Throws<ArgumentException>(() => new SheetView(drawing, Bounds.Empty, Middle)).ParamName);
            Assert.Equal("paper", Assert.Throws<ArgumentException>(() => new SheetView(drawing, new Bounds(20, 80, 20, 560), Middle)).ParamName);
            Assert.Equal("paper", Assert.Throws<ArgumentException>(() => new SheetView(drawing, new Bounds(20, 80, 420, 80), Middle)).ParamName);
            Assert.Equal("centre", Assert.Throws<ArgumentOutOfRangeException>(() => new SheetView(drawing, Window, new Point2(2e9, 0))).ParamName);
            Assert.Equal("centre", Assert.Throws<ArgumentOutOfRangeException>(() => new SheetView(drawing, Window, new Point2(0, -2e9))).ParamName);
        }

        [Theory]
        [InlineData(0.5235987755982988)]     // a twelfth of a turn: 30 degrees
        [InlineData(-1.5707963267948966)]    // a quarter of a turn, the other way
        [InlineData(6.2831853071795862)]     // a whole turn, which draws as none
        [InlineData(1e-9)]
        public void A_turn_other_than_zero_is_refused_with_a_reason_until_a_writer_draws_it(double turn)
        {
            var drawing = new ModelDrawing("plan", SheetSetSamples.Paper(), 50, DrawingPlacement.Placed);

            ArgumentOutOfRangeException error = Assert.Throws<ArgumentOutOfRangeException>(() => new SheetView(drawing, Window, Middle, turn));

            Assert.Equal("turn", error.ParamName);
            Assert.StartsWith("No writer draws a view turned " + turn + " radians.", error.Message);
        }

        [Fact]
        public void A_turn_that_is_no_angle_is_refused()
        {
            var drawing = new ModelDrawing("plan", SheetSetSamples.Paper(), 50, DrawingPlacement.Placed);

            Assert.Equal("turn", Assert.Throws<ArgumentOutOfRangeException>(() => new SheetView(drawing, Window, Middle, double.NaN)).ParamName);
            Assert.Equal("turn", Assert.Throws<ArgumentOutOfRangeException>(() => new SheetView(drawing, Window, Middle, 1e7)).ParamName);
        }

        [Fact]
        public void The_characters_a_tab_name_cannot_hold_are_the_ones_CAD_refuses()
            => Assert.Equal("<>/\\\":;?*|,=`", SheetPage.RefusedInTabNames);

        [Theory]
        [InlineData("a<b", "<")]
        [InlineData("a>b", ">")]
        [InlineData("a/b", "/")]
        [InlineData("a\\b", "\\")]
        [InlineData("a\"b", "\"")]
        [InlineData("a:b", ":")]
        [InlineData("a;b", ";")]
        [InlineData("a?b", "?")]
        [InlineData("a*b", "*")]
        [InlineData("a|b", "|")]
        [InlineData("a,b", ",")]
        [InlineData("a=b", "=")]
        [InlineData("a`b", "`")]
        public void A_tab_name_is_refused_for_each_character_a_CAD_program_refuses(string tabName, string refused)
        {
            ArgumentException error = Assert.Throws<ArgumentException>(() => SheetSetSamples.Page("p1", tabName, SheetSize.A1));

            Assert.Equal("tabName", error.ParamName);
            Assert.Contains("The tab name \"" + tabName + "\" holds \"" + refused + "\", which a CAD program refuses", error.Message);
        }

        [Fact]
        public void A_tab_name_takes_255_characters_and_no_more()
        {
            Assert.Equal(255, SheetSetSamples.Page("p1", new string('s', SheetPage.MostTabNameLength), SheetSize.A1).TabName.Length);

            ArgumentException error = Assert.Throws<ArgumentException>(() => SheetSetSamples.Page("p1", new string('s', 256), SheetSize.A1));

            Assert.Equal("tabName", error.ParamName);
            Assert.StartsWith("The tab name is 256 characters long, and a CAD program takes at most 255.", error.Message);
        }

        [Theory]
        [InlineData("P1 - Sheet 2")]
        [InlineData("Road plan - turned to run level")]
        [InlineData("Frame A1 (rev. 3)")]
        [InlineData("Model 2")]
        public void A_tab_name_may_hold_spaces_brackets_and_dots(string tabName)
            => Assert.Equal(tabName, SheetSetSamples.Page("p1", tabName, SheetSize.A1).TabName);

        [Fact]
        public void A_tab_name_is_refused_when_it_is_null_empty_or_white_space()
        {
            Assert.Equal("tabName", Assert.Throws<ArgumentException>(() => SheetSetSamples.Page("p1", null, SheetSize.A1)).ParamName);
            Assert.Equal("tabName", Assert.Throws<ArgumentException>(() => SheetSetSamples.Page("p1", "", SheetSize.A1)).ParamName);
            Assert.Equal("tabName", Assert.Throws<ArgumentException>(() => SheetSetSamples.Page("p1", " \t", SheetSize.A1)).ParamName);
        }

        [Theory]
        [InlineData("Model")]
        [InlineData("MODEL")]
        public void A_tab_name_is_refused_when_it_is_the_model_s_own(string tabName)
        {
            ArgumentException error = Assert.Throws<ArgumentException>(() => SheetSetSamples.Page("p1", tabName, SheetSize.A1));

            Assert.Equal("tabName", error.ParamName);
            Assert.StartsWith("The tab name \"" + tabName + "\" is the one a CAD program gives the model.", error.Message);
        }

        [Theory]
        [InlineData(" P1")]
        [InlineData("P1 ")]
        public void A_tab_name_is_refused_with_a_space_at_an_end_since_two_names_could_become_one(string tabName)
        {
            ArgumentException error = Assert.Throws<ArgumentException>(() => SheetSetSamples.Page("p1", tabName, SheetSize.A1));

            Assert.Equal("tabName", error.ParamName);
            Assert.StartsWith("The tab name \"" + tabName + "\" starts or ends with a space", error.Message);
        }

        [Fact]
        public void A_page_keeps_its_id_its_tab_name_its_paper_its_own_scene_and_its_views_in_order()
        {
            var drawing = new ModelDrawing("plan", SheetSetSamples.Paper(), 50, DrawingPlacement.Placed);
            SheetView first = SheetSetSamples.View(drawing, Window, Middle), second = SheetSetSamples.View(drawing, new Bounds(460, 200, 800, 520), new Point2(1, 1));
            Scene paper = SheetSetSamples.SceneOf(1, SheetSetSamples.Square(10, 10, 20, 20));
            var views = new List<SheetView> { first, second };

            SheetPage page = new SheetPage("s2", "P1 - Sheet 2", SheetSize.A1, paper, views);
            views.Clear();

            Assert.Equal("s2", page.Id);
            Assert.Equal("P1 - Sheet 2", page.TabName);
            Assert.Same(SheetSize.A1, page.Size);
            Assert.Same(paper, page.Paper);
            Assert.Equal(new[] { first, second }, page.Views);
        }

        [Fact]
        public void A_page_may_have_no_scene_of_its_own_and_no_view()
        {
            SheetPage page = new SheetPage("s3", "Sheet 3", SheetSize.A3, null, new SheetView[0]);

            Assert.Null(page.Paper);
            Assert.Empty(page.Views);
        }

        [Fact]
        public void A_page_is_refused_without_an_id_a_size_or_its_views()
        {
            Assert.Equal("id", Assert.Throws<ArgumentException>(() => SheetSetSamples.Page(null, "Sheet 2", SheetSize.A1)).ParamName);
            Assert.Equal("id", Assert.Throws<ArgumentException>(() => SheetSetSamples.Page(" ", "Sheet 2", SheetSize.A1)).ParamName);
            Assert.Equal("size", Assert.Throws<ArgumentNullException>(() => SheetSetSamples.Page("s2", "Sheet 2", null)).ParamName);
            Assert.Equal("views", Assert.Throws<ArgumentNullException>(
                () => new SheetPage("s2", "Sheet 2", SheetSize.A1, null, null)).ParamName);
            Assert.Equal("views", Assert.Throws<ArgumentException>(
                () => new SheetPage("s2", "Sheet 2", SheetSize.A1, null, new SheetView[] { null })).ParamName);
        }

        [Fact]
        public void A_page_is_refused_when_its_own_scene_is_drawn_at_an_exaggeration()
        {
            ArgumentException error = Assert.Throws<ArgumentException>(
                () => new SheetPage("s2", "Sheet 2", SheetSize.A1, SheetSetSamples.SceneOf(2), null));

            Assert.Equal("paper", error.ParamName);
            Assert.StartsWith("The page's own scene draws y 2 times x, and paper is drawn as it is.", error.Message);
        }

        [Theory]
        [InlineData(421, 80, 842, 560)]     // past the right edge
        [InlineData(20, 80, 420, 595)]     // past the top edge
        [InlineData(-1, 80, 200, 560)]     // past the left edge
        [InlineData(20, -0.5, 420, 200)]   // past the bottom edge
        public void A_page_is_refused_when_a_view_passes_the_edge_of_its_paper(double minX, double minY, double maxX, double maxY)
        {
            var drawing = new ModelDrawing("plan", SheetSetSamples.Paper(), 50, DrawingPlacement.Placed);

            ArgumentException error = Assert.Throws<ArgumentException>(
                () => SheetSetSamples.Page("s2", "Sheet 2", SheetSize.A1, new SheetView(drawing, new Bounds(minX, minY, maxX, maxY), Middle)));

            Assert.Equal("views", error.ParamName);
            Assert.StartsWith("The view of the drawing \"plan\" passes the edge of the paper.", error.Message);
        }

        [Fact]
        public void A_view_that_ends_on_the_edge_of_the_paper_is_taken()
            => Assert.Single(SheetSetSamples.Page("s2", "Sheet 2", SheetSize.A1,
                new SheetView(new ModelDrawing("plan", SheetSetSamples.Paper(), 50, DrawingPlacement.Placed), SheetSize.A1.Paper, Middle)).Views);

        [Fact]
        public void A_set_keeps_its_pages_its_frames_its_prefix_its_weights_and_its_unit()
        {
            Scene frameA1 = SheetSetSamples.SceneOf(1, SheetSetSamples.Square(10, 10, 20, 20)), frameA3 = SheetSetSamples.Paper();
            SheetPage first = SheetSetSamples.Page("s1", "P1 - Sheet 1", SheetSize.A1), second = SheetSetSamples.Page("s2", "P1 - Sheet 2", SheetSize.A3);
            var frames = new Dictionary<string, Scene> { ["A1"] = frameA1, ["A3"] = frameA3 };
            var weights = new Dictionary<string, double> { [SheetSetSamples.Role] = 0.5, ["drawing.wall"] = 0.7 };
            var pages = new List<SheetPage> { first, second };

            SheetSet set = new SheetSet(pages, frames, "T-", weights, ModelUnit.Millimetres);
            pages.Clear();
            frames["A1"] = null;
            weights["drawing.wall"] = 99;

            Assert.Equal(new[] { first, second }, set.Pages);
            Assert.Same(frameA1, set.Frames["A1"]);
            Assert.Same(frameA3, set.Frames["A3"]);
            Assert.Equal(2, set.Frames.Count);
            Assert.Equal("T-", set.LayerPrefix);
            Assert.Equal(0.5, set.RoleWeights[SheetSetSamples.Role]);
            Assert.Equal(0.7, set.RoleWeights["drawing.wall"]);
            Assert.Equal(2, set.RoleWeights.Count);
            Assert.Equal(ModelUnit.Millimetres, set.Unit);
            Assert.Equal(1000, set.UnitsPerMetre);
            Assert.Equal(1, SheetSetSamples.Set(ModelUnit.Metres, SheetSetSamples.Frames("A1"), first).UnitsPerMetre);
        }

        [Fact]
        public void A_set_with_no_page_is_refused_with_a_reason()
        {
            ArgumentException error = Assert.Throws<ArgumentException>(
                () => SheetSetSamples.Set(ModelUnit.Millimetres, SheetSetSamples.Frames("A1")));

            Assert.Equal("pages", error.ParamName);
            Assert.StartsWith("A set has at least one page.", error.Message);
        }

        [Fact]
        public void A_set_is_refused_without_its_pages_its_frames_or_its_weights_or_with_a_page_missing()
        {
            SheetPage page = SheetSetSamples.Page("s1", "Sheet 1", SheetSize.A1);

            Assert.Equal("pages", Assert.Throws<ArgumentNullException>(
                () => new SheetSet(null, SheetSetSamples.Frames("A1"), "T-", new Dictionary<string, double>(), ModelUnit.Millimetres)).ParamName);
            Assert.Equal("pages", Assert.Throws<ArgumentException>(
                () => new SheetSet(new SheetPage[] { page, null }, SheetSetSamples.Frames("A1"), "T-", new Dictionary<string, double>(), ModelUnit.Millimetres)).ParamName);
            Assert.Equal("frames", Assert.Throws<ArgumentNullException>(
                () => new SheetSet(new[] { page }, null, "T-", new Dictionary<string, double>(), ModelUnit.Millimetres)).ParamName);
            Assert.Equal("roleWeights", Assert.Throws<ArgumentNullException>(
                () => new SheetSet(new[] { page }, SheetSetSamples.Frames("A1"), "T-", null, ModelUnit.Millimetres)).ParamName);
            Assert.Equal("layerPrefix", Assert.Throws<ArgumentException>(
                () => new SheetSet(new[] { page }, SheetSetSamples.Frames("A1"), null, new Dictionary<string, double>(), ModelUnit.Millimetres)).ParamName);
            Assert.Equal("layerPrefix", Assert.Throws<ArgumentException>(
                () => new SheetSet(new[] { page }, SheetSetSamples.Frames("A1"), " ", new Dictionary<string, double>(), ModelUnit.Millimetres)).ParamName);
            Assert.Equal("unit", Assert.Throws<ArgumentOutOfRangeException>(
                () => new SheetSet(new[] { page }, SheetSetSamples.Frames("A1"), "T-", new Dictionary<string, double>(), (ModelUnit)7)).ParamName);
        }

        [Fact]
        public void Two_pages_with_one_tab_name_are_refused_with_a_reason()
        {
            SheetPage first = SheetSetSamples.Page("s2", "P1 - Sheet 2", SheetSize.A1), sameTab = SheetSetSamples.Page("s3", "P1 - Sheet 2", SheetSize.A1);

            ArgumentException error = Assert.Throws<ArgumentException>(
                () => SheetSetSamples.Set(ModelUnit.Millimetres, SheetSetSamples.Frames("A1"), first, sameTab));

            Assert.Equal("pages", error.ParamName);
            Assert.StartsWith("Two pages have the tab name \"P1 - Sheet 2\".", error.Message);
        }

        [Fact]
        public void Two_pages_with_one_id_are_refused_with_a_reason()
        {
            SheetPage first = SheetSetSamples.Page("s2", "P1 - Sheet 2", SheetSize.A1), sameId = SheetSetSamples.Page("s2", "P1 - Sheet 3", SheetSize.A1);

            ArgumentException error = Assert.Throws<ArgumentException>(
                () => SheetSetSamples.Set(ModelUnit.Millimetres, SheetSetSamples.Frames("A1"), first, sameId));

            Assert.Equal("pages", error.ParamName);
            Assert.StartsWith("Two pages have the id \"s2\".", error.Message);
        }

        [Fact]
        public void Two_tab_names_that_differ_in_case_only_are_one_to_a_CAD_program_and_are_refused()
        {
            SheetPage lower = SheetSetSamples.Page("s2", "p1 - Sheet 2", SheetSize.A1), upper = SheetSetSamples.Page("s3", "P1 - Sheet 2", SheetSize.A1);

            ArgumentException error = Assert.Throws<ArgumentException>(
                () => SheetSetSamples.Set(ModelUnit.Millimetres, SheetSetSamples.Frames("A1"), lower, upper));

            Assert.Equal("pages", error.ParamName);
            Assert.StartsWith("Two pages have the tab name \"p1 - Sheet 2\".", error.Message);
        }

        [Fact]
        public void Two_ids_that_differ_in_case_only_are_two()
        {
            SheetPage lower = SheetSetSamples.Page("s2", "Sheet 2", SheetSize.A1), upper = SheetSetSamples.Page("S2", "Sheet 3", SheetSize.A1);

            Assert.Equal(new[] { lower, upper }, SheetSetSamples.Set(ModelUnit.Millimetres, SheetSetSamples.Frames("A1"), lower, upper).Pages);
        }

        [Fact]
        public void Two_drawings_with_one_id_are_refused_with_a_reason_and_one_seen_twice_is_taken()
        {
            ModelDrawing plan = SheetSetSamples.DrawingOf("plan", 50), other = SheetSetSamples.DrawingOf("plan", 20);
            SheetPage first = SheetSetSamples.Page("s1", "Sheet 1", SheetSize.A1, SheetSetSamples.View(plan, Window, Middle));

            ArgumentException error = Assert.Throws<ArgumentException>(() => SheetSetSamples.Set(ModelUnit.Millimetres, SheetSetSamples.Frames("A1"),
                first, SheetSetSamples.Page("s2", "Sheet 2", SheetSize.A1, SheetSetSamples.View(other, Window, Middle))));

            Assert.Equal("pages", error.ParamName);
            Assert.StartsWith("Two drawings have the id \"plan\".", error.Message);
            Assert.Equal(2, SheetSetSamples.Set(ModelUnit.Millimetres, SheetSetSamples.Frames("A1"),
                first, SheetSetSamples.Page("s2", "Sheet 2", SheetSize.A1, SheetSetSamples.View(plan, Window, Middle))).Pages.Count);
        }

        [Theory]
        [InlineData(900, 594)]
        [InlineData(841, 500)]
        public void Two_papers_with_one_size_name_are_refused_with_a_reason(double width, double height)
        {
            SheetPage a1 = SheetSetSamples.Page("s1", "Sheet 1", SheetSize.A1), other = SheetSetSamples.Page("s2", "Sheet 2", new SheetSize("A1", width, height));

            ArgumentException error = Assert.Throws<ArgumentException>(
                () => SheetSetSamples.Set(ModelUnit.Millimetres, SheetSetSamples.Frames("A1"), a1, other));

            Assert.Equal("pages", error.ParamName);
            Assert.StartsWith("Two paper sizes have the name \"A1\".", error.Message);
            Assert.Equal(2, SheetSetSamples.Set(ModelUnit.Millimetres, SheetSetSamples.Frames("A1"), a1,
                SheetSetSamples.Page("s2", "Sheet 2", new SheetSize("A1", 841, 594))).Pages.Count);
        }

        [Fact]
        public void A_set_is_refused_with_a_reason_when_a_page_is_on_a_paper_size_with_no_frame()
        {
            SheetPage a1 = SheetSetSamples.Page("s1", "P1 - Sheet 1", SheetSize.A1), a3 = SheetSetSamples.Page("s2", "P1 - Sheet 2", SheetSize.A3);

            ArgumentException error = Assert.Throws<ArgumentException>(
                () => SheetSetSamples.Set(ModelUnit.Millimetres, SheetSetSamples.Frames("A1"), a1, a3));

            Assert.Equal("frames", error.ParamName);
            Assert.StartsWith("There is no frame for the paper size \"A3\", which the page \"P1 - Sheet 2\" is on.", error.Message);
        }

        [Fact]
        public void Pages_of_different_sizes_each_take_the_frame_of_their_own_size_and_a_frame_no_page_uses_is_taken()
        {
            SheetPage a1 = SheetSetSamples.Page("s1", "P1 - Sheet 1", SheetSize.A1), a3 = SheetSetSamples.Page("s2", "P1 - Sheet 2", SheetSize.A3);

            SheetSet set = SheetSetSamples.Set(ModelUnit.Millimetres, SheetSetSamples.Frames("A1", "A3", "A0"), a1, a3);

            Assert.Equal(2, set.Pages.Count);
            Assert.Equal(new[] { "A0", "A1", "A3" }, set.Frames.Keys.OrderBy(name => name, StringComparer.Ordinal));
        }

        [Fact]
        public void A_frame_is_refused_when_it_is_unnamed_missing_or_drawn_at_an_exaggeration()
        {
            SheetPage page = SheetSetSamples.Page("s1", "Sheet 1", SheetSize.A1);
            var unnamed = new Dictionary<string, Scene> { [" "] = SheetSetSamples.Paper() };
            var missing = new Dictionary<string, Scene> { ["A1"] = null };
            var exaggerated = new Dictionary<string, Scene> { ["A1"] = SheetSetSamples.SceneOf(0.4) };

            ArgumentException noName = Assert.Throws<ArgumentException>(() => SheetSetSamples.Set(ModelUnit.Millimetres, unnamed, page));
            Assert.Equal("frames", noName.ParamName);
            Assert.StartsWith("A frame is named by its paper size's name.", noName.Message);
            ArgumentException noScene = Assert.Throws<ArgumentException>(() => SheetSetSamples.Set(ModelUnit.Millimetres, missing, page));
            Assert.Equal("frames", noScene.ParamName);
            Assert.StartsWith("The frame of the paper size \"A1\" is null.", noScene.Message);
            ArgumentException squeezed = Assert.Throws<ArgumentException>(() => SheetSetSamples.Set(ModelUnit.Millimetres, exaggerated, page));
            Assert.Equal("frames", squeezed.ParamName);
            Assert.StartsWith("The frame of the paper size \"A1\" draws y 0.4 times x, and paper is drawn as it is.", squeezed.Message);
        }

        [Fact]
        public void A_weight_is_refused_when_it_is_no_width_or_is_given_for_no_role()
        {
            SheetPage page = SheetSetSamples.Page("s1", "Sheet 1", SheetSize.A1);

            Assert.Equal("roleWeights", Assert.Throws<ArgumentOutOfRangeException>(() => new SheetSet(
                new[] { page }, SheetSetSamples.Frames("A1"), "T-", new Dictionary<string, double> { ["r"] = 0 }, ModelUnit.Millimetres)).ParamName);
            Assert.Equal("roleWeights", Assert.Throws<ArgumentOutOfRangeException>(() => new SheetSet(
                new[] { page }, SheetSetSamples.Frames("A1"), "T-", new Dictionary<string, double> { ["r"] = -0.25 }, ModelUnit.Millimetres)).ParamName);
            Assert.Equal("roleWeights", Assert.Throws<ArgumentOutOfRangeException>(() => new SheetSet(
                new[] { page }, SheetSetSamples.Frames("A1"), "T-", new Dictionary<string, double> { ["r"] = double.NaN }, ModelUnit.Millimetres)).ParamName);
            Assert.Equal("roleWeights", Assert.Throws<ArgumentOutOfRangeException>(() => new SheetSet(
                new[] { page }, SheetSetSamples.Frames("A1"), "T-", new Dictionary<string, double> { ["r"] = 1e10 }, ModelUnit.Millimetres)).ParamName);
            Assert.Equal("roleWeights", Assert.Throws<ArgumentException>(() => new SheetSet(
                new[] { page }, SheetSetSamples.Frames("A1"), "T-", new Dictionary<string, double> { [" "] = 0.25 }, ModelUnit.Millimetres)).ParamName);
        }

        [Fact]
        public void A_set_with_no_weight_for_a_role_is_taken()
            => Assert.Empty(SheetSetSamples.Set(ModelUnit.Millimetres, SheetSetSamples.Frames("A1"), new Dictionary<string, double>(),
                                                SheetSetSamples.Page("s1", "Sheet 1", SheetSize.A1)).RoleWeights);
    }
}
