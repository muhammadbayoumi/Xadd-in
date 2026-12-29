using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;
using Xunit;
using static Platform.Tests.Drawing.SheetSetSamples;

namespace Platform.Tests.Drawing
{
    /// <summary>
    /// LayoutPlan (#2889, the first part of #2769): a set worked out for a CAD model, where every drawing stands once, where
    /// each view looks, and the factors text and dimensions take. The numbers are worked out here by the rule the plan holds:
    /// a placed drawing stands as its first view stands on its page, every page right of the one before, all spread by the
    /// set's largest scale.
    /// </summary>
    public class LayoutPlanTests
    {
        private const int Digits = 9;

        private static readonly Bounds ElevationPaper = new Bounds(20, 80, 420, 560), JointPaper = new Bounds(460, 200, 800, 520);

        private static void AssertPoint(Point2 actual, double x, double y, int digits = Digits)
        {
            Assert.Equal(x, actual.X, digits);
            Assert.Equal(y, actual.Y, digits);
        }

        private static void AssertBounds(Bounds actual, double minX, double minY, double maxX, double maxY)
        {
            Assert.False(actual.IsEmpty, "The bounds are empty.");
            Assert.Equal(minX, actual.MinX, Digits);
            Assert.Equal(minY, actual.MinY, Digits);
            Assert.Equal(maxX, actual.MaxX, Digits);
            Assert.Equal(maxY, actual.MaxY, Digits);
        }

        private static DrawingPlace PlaceOf(LayoutPlan plan, string id) => plan.Places.Single(place => place.Drawing.Id == id);

        // What a view shows in the model: its rectangle on paper about its centre, a paper millimetre being TextFactor of the model.
        private static Bounds Window(ViewPlan view)
        {
            double halfWidth = view.View.Paper.Width * view.Place.TextFactor / 2, halfHeight = view.View.Paper.Height * view.Place.TextFactor / 2;
            return new Bounds(view.Centre.X - halfWidth, view.Centre.Y - halfHeight, view.Centre.X + halfWidth, view.Centre.Y + halfHeight);
        }

        // The plan of a page of two drawings: an elevation at 1:20 through the left window, a joint at 1:10 through the right.
        private static LayoutPlan TwoDrawings(ModelUnit unit)
        {
            var elevation = DrawingOf("elevation", 20, Square(-0.3, 8, 0.3, 10));
            var joint = DrawingOf("joint", 10, Square(0.7, 0.7, 0.9, 0.9));
            return LayoutPlan.Of(Set(unit, Frames("A1"),
                Page("s2", "P1 - Sheet 2", SheetSize.A1, View(elevation, ElevationPaper, new Point2(0, 9)), View(joint, JointPaper, new Point2(0.8, 0.8)))));
        }

        [Fact]
        public void A_plan_is_refused_for_no_set()
            => Assert.Equal("set", Assert.Throws<ArgumentNullException>(() => LayoutPlan.Of(null)).ParamName);

        [Fact]
        public void A_plan_holds_its_set_each_drawing_once_in_the_order_the_pages_name_them_and_each_page_s_views_in_order()
        {
            var elevation = DrawingOf("elevation", 20);
            var joint = DrawingOf("joint", 10);
            SheetPage first = Page("s1", "Sheet 1", SheetSize.A1, View(elevation, ElevationPaper, new Point2(0, 9)), View(joint, JointPaper, new Point2(1, 1)));
            SheetPage second = Page("s2", "Sheet 2", SheetSize.A1, View(joint, JointPaper, new Point2(2, 2)), View(elevation, ElevationPaper, new Point2(0, 9)));
            SheetSet set = Set(ModelUnit.Millimetres, Frames("A1"), first, second);

            LayoutPlan plan = LayoutPlan.Of(set);

            Assert.Same(set, plan.Set);
            Assert.Equal(new[] { "elevation", "joint" }, plan.Places.Select(place => place.Drawing.Id));
            Assert.Equal(2, plan.Pages.Count);
            Assert.Same(first, plan.Pages[0].Page);
            Assert.Same(second, plan.Pages[1].Page);
            Assert.Same(first.Views[0], plan.Pages[0].Views[0].View);
            Assert.Same(first.Views[1], plan.Pages[0].Views[1].View);
            Assert.Same(second.Views[0], plan.Pages[1].Views[0].View);
            Assert.Same(second.Views[1], plan.Pages[1].Views[1].View);
            Assert.Same(PlaceOf(plan, "elevation"), plan.Pages[0].Views[0].Place);
            Assert.Same(PlaceOf(plan, "joint"), plan.Pages[0].Views[1].Place);
            Assert.Same(PlaceOf(plan, "joint"), plan.Pages[1].Views[0].Place);
            Assert.Same(PlaceOf(plan, "elevation"), plan.Pages[1].Views[1].Place);
        }

        [Fact]
        public void A_placed_drawing_stands_as_its_view_stands_on_its_page_and_its_view_centres_on_its_point()
        {
            LayoutPlan plan = TwoDrawings(ModelUnit.Millimetres);
            DrawingPlace elevation = PlaceOf(plan, "elevation"), joint = PlaceOf(plan, "joint");

            // (220, 320) mm on paper is (4400, 6400) in the model, 20 times; the elevation's (0, 9) m is there, so its
            // origin is 9 m below. (630, 360) mm is (12600, 7200), the same 20 times: the joint stands by the set's largest
            // scale too, and its own scale only sizes what it shows.
            AssertPoint(elevation.Origin, 4400, -2600);
            AssertPoint(joint.Origin, 11800, 6400);
            AssertPoint(plan.Pages[0].Views[0].Centre, 4400, 6400);
            AssertPoint(plan.Pages[0].Views[1].Centre, 12600, 7200);
            Assert.Same(elevation, plan.Pages[0].Views[0].Place);
            Assert.Same(joint, plan.Pages[0].Views[1].Place);
        }

        [Fact]
        public void The_text_factor_is_the_scale_in_millimetres_and_a_point_goes_to_the_model_at_true_size()
        {
            LayoutPlan plan = TwoDrawings(ModelUnit.Millimetres);
            DrawingPlace elevation = PlaceOf(plan, "elevation"), joint = PlaceOf(plan, "joint");

            Assert.Equal(20, elevation.TextFactor);
            Assert.Equal(10, joint.TextFactor);
            // A metre is a thousand model units, whoever draws it and at whatever scale.
            AssertPoint(elevation.ToModel(new Point2(1, 1)), 5400, -1600);
            AssertPoint(elevation.ToModel(new Point2(-0.3, 8)), 4100, 5400);
            AssertPoint(joint.ToModel(new Point2(1, 1)), 12800, 7400);
        }

        [Fact]
        public void In_a_model_in_metres_a_drawing_takes_a_thousandth_of_what_it_takes_in_millimetres()
        {
            LayoutPlan plan = TwoDrawings(ModelUnit.Metres);
            DrawingPlace elevation = PlaceOf(plan, "elevation"), joint = PlaceOf(plan, "joint");

            Assert.Equal(1, plan.Set.UnitsPerMetre);
            AssertPoint(elevation.Origin, 4.4, -2.6);
            AssertPoint(joint.Origin, 11.8, 6.4);
            AssertPoint(plan.Pages[0].Views[0].Centre, 4.4, 6.4);
            AssertPoint(plan.Pages[0].Views[1].Centre, 12.6, 7.2);
            Assert.Equal(0.02, elevation.TextFactor, Digits);
            Assert.Equal(0.01, joint.TextFactor, Digits);
            AssertPoint(elevation.ToModel(new Point2(1, 1)), 5.4, -1.6);
        }

        [Fact]
        public void Each_page_stands_right_of_the_one_before_it_whatever_the_paper_and_a_drawing_s_own_scale_do_not_move_it()
        {
            // Three pages, each of its own paper. The gap between two is one sheet's room: 50 mm on paper, 1000 in the model.
            var first = DrawingOf("plan", 20, Square(-0.1, -0.1, 0.1, 0.1));
            var second = DrawingOf("section", 20, Square(-0.1, -0.1, 0.1, 0.1));
            var third = DrawingOf("detail", 10, Square(-0.1, -0.1, 0.1, 0.1));
            LayoutPlan plan = LayoutPlan.Of(Set(ModelUnit.Millimetres, Frames("A1", "A3", "A0"),
                Page("s1", "Sheet 1", SheetSize.A1, View(first, new Bounds(20, 80, 420, 560), new Point2(0, 0))),
                Page("s2", "Sheet 2", SheetSize.A3, View(second, new Bounds(20, 20, 400, 280), new Point2(0, 0))),
                Page("s3", "Sheet 3", SheetSize.A0, View(third, new Bounds(20, 20, 1169, 821), new Point2(0, 0)))));

            // (220, 320) × 20; then 891 mm to the right, an A1 and the gap: (210 + 891, 150) × 20; then 1361 mm in all,
            // an A1, an A3 and two gaps: (594.5 + 1361, 420.5) × 20, though the detail is at 1:10.
            AssertPoint(plan.Pages[0].Views[0].Centre, 4400, 6400);
            AssertPoint(plan.Pages[1].Views[0].Centre, 22020, 3000);
            AssertPoint(plan.Pages[2].Views[0].Centre, 39110, 8410);
        }

        [Fact]
        public void A_drawing_seen_by_two_views_is_written_once_and_each_view_centres_on_its_own_point()
        {
            // A road plan 300 m long: the first page shows its start, the second a point 200 m along it.
            var road = DrawingOf("road", 50, Square(0, 0, 300, 10));
            LayoutPlan plan = LayoutPlan.Of(Set(ModelUnit.Millimetres, Frames("A1"),
                Page("s1", "Road plan 1", SheetSize.A1, View(road, new Bounds(20, 80, 820, 560), new Point2(130, 60))),
                Page("s2", "Road plan 2", SheetSize.A1, View(road, new Bounds(220, 220, 620, 420), new Point2(200, 50)))));

            DrawingPlace place = Assert.Single(plan.Places);
            // The first view's (130, 60) m stands at (420, 320) mm × 50, so the plan's origin is 130 m left and 60 m below it.
            AssertPoint(place.Origin, -109000, -44000);
            AssertPoint(plan.Pages[0].Views[0].Centre, 21000, 16000);
            // The second view is 70 m right and 10 m below the first's point, wherever it is on paper.
            AssertPoint(plan.Pages[1].Views[0].Centre, 91000, 6000);
            Assert.Same(place, plan.Pages[0].Views[0].Place);
            Assert.Same(place, plan.Pages[1].Views[0].Place);
            AssertBounds(place.Bounds, -109000, -44000, 191000, -34000);
        }

        [Fact]
        public void A_placed_drawing_whose_room_would_meet_a_drawing_before_it_stands_right_of_all_of_them()
        {
            // The section's ink runs 12 m right of the point its window centres on, past the window and under the joint's.
            var section = DrawingOf("section", 20, Square(-0.3, 8, 12, 10));
            var levels = DrawingOf("levels", 20, Square(-0.1, -0.1, 0.1, 0.1));
            var joint = DrawingOf("joint", 10, Square(0.7, 0.7, 0.9, 0.9));
            LayoutPlan plan = LayoutPlan.Of(Set(ModelUnit.Millimetres, Frames("A1"),
                Page("s2", "P1 - Sheet 2", SheetSize.A1, View(section, ElevationPaper, new Point2(0, 9)),
                     View(levels, new Bounds(20, 20, 400, 60), new Point2(0, 0)), View(joint, JointPaper, new Point2(0.8, 0.8)))));

            DrawingPlace sectionPlace = PlaceOf(plan, "section"), levelsPlace = PlaceOf(plan, "levels"), jointPlace = PlaceOf(plan, "joint");

            // The section and the levels do not meet: each stands where its view stands on paper.
            AssertBounds(sectionPlace.Bounds, 4100, 5400, 16400, 7400);
            AssertPoint(plan.Pages[0].Views[0].Centre, 4400, 6400);
            AssertPoint(plan.Pages[0].Views[1].Centre, 4200, 800);
            AssertBounds(levelsPlace.Bounds, 4100, 700, 4300, 900);
            // The joint's window would stand from 10900 to 14300, under the section's ink. It stands a sheet's gap, 1000,
            // right of all before it: from 17400, so its centre is 19100, at the height it has on paper.
            AssertPoint(plan.Pages[0].Views[2].Centre, 19100, 7200);
            AssertPoint(jointPlace.Origin, 18300, 6400);
            AssertBounds(jointPlace.Bounds, 19000, 7100, 19200, 7300);
        }

        [Fact]
        public void No_two_placed_drawings_share_a_point_and_no_view_shows_another_drawing()
        {
            // Five drawings whose windows lie one over another on paper, as a sheet may lay them: the first two through the
            // same window, the next two through another, the last over the first. Each after the first is moved right.
            var first = DrawingOf("first", 20, Square(-0.3, 8, 0.3, 10));
            var second = DrawingOf("second", 20, Square(4.7, 8, 5.3, 10));
            var third = DrawingOf("third", 20, Square(-0.1, -0.1, 0.1, 0.1));
            var fourth = DrawingOf("fourth", 20, Square(2.9, 2.9, 3.1, 3.1));
            var fifth = DrawingOf("fifth", 20);
            LayoutPlan plan = LayoutPlan.Of(Set(ModelUnit.Millimetres, Frames("A1"),
                Page("s2", "P1 - Sheet 2", SheetSize.A1,
                     View(first, ElevationPaper, new Point2(0, 9)), View(second, ElevationPaper, new Point2(5, 9)),
                     View(third, new Bounds(430, 80, 830, 300), new Point2(0, 0)), View(fourth, new Bounds(430, 80, 830, 300), new Point2(3, 3)),
                     View(fifth, new Bounds(20, 310, 200, 540), new Point2(0, 0)))));

            Assert.Equal(5, plan.Places.Count);
            // The first stands where its view stands. The second's window is the first's: it stands 1000 right of it. The
            // third's would meet the second's new room: 1000 right of that. The fourth's window is the third's own: 1000 right
            // of the third's room. The fifth's lies in the first's, and goes 1000 right of the fourth's room.
            AssertPoint(plan.Pages[0].Views[0].Centre, 4400, 6400);
            AssertPoint(plan.Pages[0].Views[1].Centre, 13400, 6400);
            AssertPoint(plan.Pages[0].Views[2].Centre, 22400, 3800);
            AssertPoint(plan.Pages[0].Views[3].Centre, 31400, 3800);
            AssertPoint(plan.Pages[0].Views[4].Centre, 38200, 8500);

            foreach (DrawingPlace one in plan.Places)
                foreach (DrawingPlace other in plan.Places)
                    if (!ReferenceEquals(one, other))
                        Assert.False(one.Bounds.Intersects(other.Bounds),
                                     "\"" + one.Drawing.Id + "\" at " + one.Bounds + " meets \"" + other.Drawing.Id + "\" at " + other.Bounds + ".");
            foreach (ViewPlan view in plan.Pages.SelectMany(page => page.Views))
                foreach (DrawingPlace other in plan.Places)
                    if (!ReferenceEquals(other, view.Place))
                        Assert.False(Window(view).Intersects(other.Bounds),
                                     "The view of \"" + view.View.Drawing.Id + "\" shows \"" + other.Drawing.Id + "\".");
            Assert.True(PlaceOf(plan, "fifth").Bounds.IsEmpty);
        }

        [Fact]
        public void A_scale_that_is_not_whole_is_taken_as_it_is()
        {
            var drawing = DrawingOf("elevation", 20.94, Square(-0.3, 8, 0.3, 10));
            LayoutPlan plan = LayoutPlan.Of(Set(ModelUnit.Millimetres, Frames("A1"),
                Page("s2", "Sheet 2", SheetSize.A1, View(drawing, ElevationPaper, new Point2(0, 9)))));
            DrawingPlace place = Assert.Single(plan.Places);

            Assert.Equal(20.94, place.TextFactor, 6);
            AssertPoint(plan.Pages[0].Views[0].Centre, 4606.8, 6700.8, 6);
            AssertPoint(place.Origin, 4606.8, -2299.2, 6);
            AssertPoint(place.ToModel(new Point2(0, 9)), 4606.8, 6700.8, 6);
        }

        [Theory]
        [InlineData(0.4, 2.5)]
        [InlineData(2, 0.5)]
        [InlineData(10, 0.1)]
        public void The_dimension_factor_is_one_over_the_exaggeration_upright_and_one_level(double exaggeration, double upright)
        {
            var drawing = new ModelDrawing("section", SceneOf(exaggeration, Square(0, 0, 1, 1)), 20, DrawingPlacement.Placed);
            LayoutPlan plan = LayoutPlan.Of(Set(ModelUnit.Millimetres, Frames("A1"),
                Page("s2", "Sheet 2", SheetSize.A1, View(drawing, ElevationPaper, new Point2(0, 9)))));
            DrawingPlace place = Assert.Single(plan.Places);

            Assert.Equal(upright, place.UprightFactor, Digits);
            Assert.Equal(1, place.LevelFactor);
            Assert.Equal(upright, place.DimensionFactor(new Point2(0, 0), new Point2(0, 5)), Digits);
            Assert.Equal(upright, place.DimensionFactor(new Point2(2.5, 18), new Point2(2.5, 0)), Digits);
            Assert.Equal(1, place.DimensionFactor(new Point2(0, 0), new Point2(5, 0)), Digits);
            Assert.Equal(1, place.DimensionFactor(new Point2(0, 0), new Point2(3, 4)), Digits);
            Assert.Equal(1, place.DimensionFactor(new Point2(0, 0), new Point2(0, 0)), Digits);

            // The view centres where it does on paper whatever the exaggeration; the drawing's origin is the centre's point,
            // drawn y as many times x as the exaggeration.
            AssertPoint(plan.Pages[0].Views[0].Centre, 4400, 6400);
            AssertPoint(place.Origin, 4400, 6400 - 9000 * exaggeration);
            AssertPoint(place.ToModel(new Point2(1, 1)), 5400, 6400 - 9000 * exaggeration + 1000 * exaggeration);
        }

        [Fact]
        public void A_drawing_that_is_neither_squeezed_nor_stretched_measures_every_dimension_true()
        {
            LayoutPlan plan = TwoDrawings(ModelUnit.Millimetres);
            DrawingPlace elevation = PlaceOf(plan, "elevation");

            Assert.Equal(1, elevation.UprightFactor);
            Assert.Equal(1, elevation.DimensionFactor(new Point2(0, 0), new Point2(0, 5)));
            Assert.Equal(1, elevation.DimensionFactor(new Point2(0, 0), new Point2(3, 4)));
        }

        [Fact]
        public void A_drawing_s_ink_bounds_grow_by_what_its_shapes_draw_past_their_bounds_at_its_scale()
        {
            // A line of 2 mm on paper: its ink reaches a millimetre either side, 20 in the model at 1:20.
            StrokeStyle pen = new StrokeStyle(Role, LineKind.Solid, 2, SizeUnit.Paper);
            var line = new Polyline(default(EntityRef), new[] { new Point2(0, 0), new Point2(1, 0) }, false, pen);
            var drawing = new ModelDrawing("axis", SceneOf(1, line), 20, DrawingPlacement.Placed);
            LayoutPlan plan = LayoutPlan.Of(Set(ModelUnit.Millimetres, Frames("A1"),
                Page("s2", "Sheet 2", SheetSize.A1, View(drawing, ElevationPaper, new Point2(0, 0)))));

            Assert.Equal(new Bounds(0, 0, 1, 0), drawing.Scene.Extents);
            AssertBounds(PlaceOf(plan, "axis").Bounds, 4380, 6380, 5420, 6420);
        }

        [Fact]
        public void A_drawing_at_its_own_coordinates_stands_where_its_scene_says_and_is_not_moved()
        {
            // A plan in survey coordinates, 500 km east and 3000 km north of the origin, its heights drawn twice.
            var scene = new Scene(new Point2(500000, 3000000), new[] { new Layer("shape", Role, new Primitive[] { Square(0, 0, 1, 1) }, 0) }, 2, "v1");
            var survey = new ModelDrawing("survey", scene, 500, DrawingPlacement.OwnCoordinates);
            LayoutPlan plan = LayoutPlan.Of(Set(ModelUnit.Metres, Frames("A1"),
                Page("s1", "Road plan", SheetSize.A1, View(survey, new Bounds(20, 80, 820, 560), new Point2(10, 5)))));
            DrawingPlace place = Assert.Single(plan.Places);

            AssertPoint(place.Origin, 500000, 3000000);
            AssertPoint(place.ToModel(new Point2(10, 5)), 500010, 3000010);
            AssertPoint(plan.Pages[0].Views[0].Centre, 500010, 3000010);
            AssertBounds(place.Bounds, 500000, 3000000, 500001, 3000002);
            Assert.Equal(0.5, place.TextFactor, Digits);
            Assert.Equal(0.5, place.UprightFactor, Digits);
        }

        [Fact]
        public void A_placed_drawing_is_moved_off_one_at_its_own_coordinates_in_whatever_order_they_are_named()
        {
            // Both would stand about the origin: the plan's drawing by its view on paper, the other by its scene's origin.
            var ownScene = new Scene(new Point2(0, 0), new[] { new Layer("shape", Role, new Primitive[] { Square(0, 0, 1, 1) }, 0) }, 1, "own");
            var own = new ModelDrawing("own", ownScene, 50, DrawingPlacement.OwnCoordinates);
            var placed = DrawingOf("placed", 50, Square(-0.1, -0.1, 0.1, 0.1));
            SheetView ownView = View(own, new Bounds(20, 80, 420, 560), new Point2(0, 0));
            SheetView placedView = View(placed, new Bounds(20, 80, 620, 560), new Point2(0, 0));
            foreach (SheetPage page in new[] { Page("s1", "Sheet 1", SheetSize.A1, ownView, placedView), Page("s1", "Sheet 1", SheetSize.A1, placedView, ownView) })
            {
                LayoutPlan plan = LayoutPlan.Of(Set(ModelUnit.Metres, Frames("A1"), page));

                // The own drawing's room runs from -10 to 10; the placed one's would run from 1, so it stands from 12.5, a
                // gap of 2.5 to the right: its window 300 mm wide at 1:50 is 15 across, so its centre is 27.5.
                AssertPoint(PlaceOf(plan, "own").Origin, 0, 0);
                AssertPoint(PlaceOf(plan, "placed").Origin, 27.5, 16);
                AssertPoint(plan.Pages[0].Views.Single(view => view.View == placedView).Centre, 27.5, 16);
                Assert.Equal(0.05, PlaceOf(plan, "placed").TextFactor, Digits);
                Assert.False(Window(plan.Pages[0].Views[0]).Intersects(Window(plan.Pages[0].Views[1])));
            }
        }
    }
}
