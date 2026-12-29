using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;
using mbi.rebarx.core;
using mbi.rebarx.pages;
using mbi.rebarx.ui;
using mbi.rebarx.ui.drawing;
using Xunit;
using Label = mbi.platform.drawing.Label;

namespace RebarX.UI.Tests.Drawing
{
    /// <summary>
    /// The site plan (#1969, 2.34b): v26's Plan tab as a scene, read from the piles' Easting and Northing as they are typed.
    /// Every number here was measured for the issue (#2096) apart from the class.
    /// </summary>
    public class SitePlanTests
    {
        private const double Near = 1e-6;       // a place, in metres

        // v26's own five piles.
        private static readonly object[][] Five =
        {
            Pile("A-01", "P1", 512340.2, 2731118.45), Pile("A-02", "P1", 512343.8, 2731118.45), Pile("A-03", "P2", 512347.4, 2731118.45),
            Pile("B-01", "P2", 512340.2, 2731122.05), Pile("B-02", "P3", 512343.8, 2731122.05),
        };

        private static object[] Pile(object name, object type, object easting, object northing) => Sheet.Row(name, type, easting, northing);

        // Rows of six, 3.6 m apart, all of type P1, as a site's piles often stand.
        private static object[][] Grid(int count, int across = 6)
            => Enumerable.Range(0, count).Select(i => Pile("P" + (i + 1).ToString(CultureInfo.InvariantCulture), "P1", 512340.2 + 3.6 * (i % across), 2731118.45 + 3.6 * (i / across))).ToArray();

        private static object[][] SixAtOnePlace() => Enumerable.Range(1, 6).Select(i => Pile("P" + i, "P1", 512340.2, 2731118.45)).ToArray();

        private static PileInput Read(params object[][] piles) => PileInput.Read(Example.Workbook(Sheet.Read(RebarXTables.Piles, piles)));

        private static SitePlan Plan(params object[][] piles) => SitePlan.Draw(Read(piles), "v1");

        private static EntityRef Row(string key) => TableEntities.Row(PileTables.Piles, key);

        private static List<Marker> Rings(SitePlan plan) => Of<Marker>(plan).Where(m => m.Kind == MarkerKind.Ring).ToList();

        private static List<T> Of<T>(SitePlan plan) where T : Primitive => plan.Scene.Layers.SelectMany(l => l.Primitives).OfType<T>().ToList();

        // The names, without the two axes' letters.
        private static List<Label> Names(SitePlan plan) => Of<Label>(plan).Where(l => l.Text != "E" && l.Text != "N").ToList();

        private static SizeF Box(Label label, double em) => new SizeF((float)(0.5 * em * label.Text.Length), (float)(1.25 * em));

        private static ViewTransform Fit(SitePlan plan, int width, int height) => LabelledFit.Of(plan.Scene, new Size(width, height), 96, 20000, Box);

        // What a press finds this many pixels right of and under a place.
        private static EntityRef Press(SitePlan plan, ViewTransform view, Point2 at, double right, double down = 0)
        {
            PointF device = view.ToDevice(at);
            Primitive hit = HitTesting.Pick(plan.Scene, view, view.ToWorld(new PointF((float)(device.X + right), (float)(device.Y + down))), 4, Box);
            return hit == null ? default(EntityRef) : hit.Entity;
        }

        private static void Scale(double expected, double actual) => Assert.InRange(actual / expected, 1 - 1e-5, 1 + 1e-5);

        private static void At(double x, double y, Point2 actual)
        {
            Assert.InRange(actual.X, x - Near, x + Near);
            Assert.InRange(actual.Y, y - Near, y + Near);
        }

        private static void Extents(SitePlan plan, double minX, double minY, double maxX, double maxY)
        {
            At(minX, minY, new Point2(plan.Scene.Extents.MinX, plan.Scene.Extents.MinY));
            At(maxX, maxY, new Point2(plan.Scene.Extents.MaxX, plan.Scene.Extents.MaxY));
        }

        [Fact]
        public void Only_names_can_be_shortened()
        {
            Assert.Equal(new[] { "A-01", "A-02", "A-03", "B-01", "B-02" }, Names(Plan(Five)).Select(l => l.Short));
            Assert.Equal(new[] { "A", "\u00B7 P1" }, Names(Plan(Pile("A", null, 0, 0), Pile(null, "P1", 1, 0))).Select(l => l.Short));
            Assert.Equal(new[] { "E", "N", "+ 3" }, Of<Label>(Plan(SixAtOnePlace())).Where(l => l.Short == null).Select(l => l.Text));
            Assert.Equal("{shown} of {all} names shown. Zoom in for the rest.", SitePlan.Hidden);
        }

        [Fact]
        public void The_plan_body_picks_the_five_rows_and_accounts_for_a_missing_northing()
        {
            var bodies = new PileDrawingBodies();
            var body = RebarXTabs.Drawing(PileDrawingBodiesTests.Sheets(Sheet.Read(RebarXTables.Piles, Five)), null, _ => { }, bodies: bodies);
            var part = Assert.Single(body.Views).Parts[0];
            Assert.Equal(320, part.Height);
            Assert.Equal(SitePlan.Hidden, part.Hidden);
            Assert.Empty(body.Notes);
            var rows = new SceneEntities(part.Scene).Order;
            Assert.Equal(5, rows.Count);
            Assert.All(rows, entity =>
            {
                Assert.Equal("piles", body.Picked(entity).PageOrTabId);
                Assert.Equal(entity, body.Picked(entity).Entity);
            });

            var changed = Five.ToArray();
            changed[1] = Pile("A-02", "P1", 512343.8, null);
            body = RebarXTabs.Drawing(PileDrawingBodiesTests.Sheets(Sheet.Read(RebarXTables.Piles, changed)), null, _ => { }, bodies: bodies);
            Assert.Equal("Not on the plan: A-02 (no Easting or Northing)", Assert.Single(body.Notes).Text);
            Assert.Equal(4, new SceneEntities(body.Shown.Parts[0].Scene).Order.Count);
        }

        // ---------- the places ----------

        [Fact]
        public void The_piles_stand_at_their_places_from_the_least_of_them()
        {
            SitePlan plan = Plan(Five);

            At(512340.2, 2731118.45, plan.Scene.LocalOrigin);
            Assert.Equal(1, plan.Scene.VerticalExaggeration);
            Extents(plan, -0.48, -0.48, 7.68, 4.08);
            At(7.2, 0, Rings(plan)[2].Point);
            At(3.6, 3.6, Rings(plan)[4].Point);
            Scale(36.3933, Fit(plan, 380, 260).Scale);
            Scale(25.9766, Fit(plan, 300, 300).Scale);
            Assert.Empty(plan.LeftOut);
            Assert.Equal(new[] { "A-01 \u00B7 P1", "A-02 \u00B7 P1", "A-03 \u00B7 P2", "B-01 \u00B7 P2", "B-02 \u00B7 P3" }, Names(plan).Select(l => l.Text));
        }

        [Fact]
        public void Two_piles_far_apart_keep_the_size_of_their_marks()
        {
            SitePlan plan = Plan(Pile("A-01", "P1", 1000, 2000), Pile("A-02", "P1", 1100, 2000));

            ViewTransform fit = Fit(plan, 300, 300);
            Scale(1.87032, fit.Scale);
            Assert.Equal(187.03, fit.ToDevice(Rings(plan)[1].Point).X - fit.ToDevice(Rings(plan)[0].Point).X, 2);
            Assert.All(Rings(plan), ring => Assert.Equal((18.0, SizeUnit.Device), (ring.Size, ring.Unit)));
        }

        [Fact]
        public void One_pile_has_its_two_lines_too()
        {
            SitePlan plan = Plan(Pile("A", "P1", 1000, 2000));

            Extents(plan, -1.0 / 9, -1.0 / 9, 1.0 / 9, 1.0 / 9);
            Scale(1137.94, Fit(plan, 300, 300).Scale);
        }

        [Fact]
        public void The_two_lines_stand_off_by_a_ninth_of_the_height_or_a_fifteenth_of_the_width()
        {
            Extents(Plan(Pile("A", "P1", 0, 0), Pile("B", "P1", 0, 100)), -11.111111, -11.111111, 11.111111, 111.111111);
        }

        [Fact]
        public void A_wrong_but_possible_place_is_drawn_where_it_was_typed()
        {
            SitePlan plan = Plan(Pile("A", "P1", 512340.2, 2731118.45), Pile("B", "P1", 51234.38, 2731118.45));

            Assert.Equal(2, Rings(plan).Count);
            At(461105.82, 0, Rings(plan)[0].Point);
            Assert.Empty(plan.LeftOut);
        }

        [Theory]
        [InlineData(380, 260)]
        [InlineData(300, 300)]
        public void The_picture_gives_the_typed_places_back_within_half_a_pixel(int width, int height)
        {
            SitePlan plan = Plan(Five);
            ViewTransform fit = Fit(plan, width, height);

            for (int i = 0; i < Five.Length; i++)
            {
                Point2 ground = fit.ToWorld(Point.Round(fit.ToDevice(Rings(plan)[i].Point)));
                Assert.True(Math.Abs(ground.X + plan.Scene.LocalOrigin.X - (double)Five[i][2]) <= 0.5001 / fit.Scale, Five[i][0] + " across");
                Assert.True(Math.Abs(ground.Y + plan.Scene.LocalOrigin.Y - (double)Five[i][3]) <= 0.5001 / fit.Scale, Five[i][0] + " up");
            }
        }

        // ---------- the names ----------

        [Fact]
        public void A_name_stands_right_of_its_pile_with_its_baseline_over_the_centre()
        {
            Label name = Names(Plan(Five))[0];

            Assert.Equal((LabelAlignment.BottomLeft, SizeUnit.Device, false), (name.Alignment, name.Unit, name.Halo));
            Assert.Equal(10.5, name.Em, 9);
            Assert.Equal(12, name.OffsetAcross, 9);
            Assert.Equal(1.365, name.OffsetUp, 3);
            Assert.Equal(Row("A-01"), name.Entity);
        }

        [Fact]
        public void Two_piles_at_one_place_have_their_names_under_each_other_and_a_press_finds_the_last()
        {
            SitePlan plan = Plan(Pile("A", "P1", 1000, 2000), Pile("B", "P1", 1000, 2000), Pile(null, "P1", 1010, 2000));

            List<Label> names = Names(plan);
            Assert.Equal(new[] { "A \u00B7 P1", "B \u00B7 P1", "\u00B7 P1" }, names.Select(l => l.Text));
            Assert.Equal(1.365, names[0].OffsetUp, 3);
            Assert.Equal(-12.601, names[1].OffsetUp, 3);
            Assert.True(names[2].Entity.IsEmpty);
            Assert.Equal(6, Of<Marker>(plan).Count);
            Assert.Equal(Row("B"), Press(plan, Fit(plan, 300, 300), Rings(plan)[0].Point, 0));
        }

        [Fact]
        public void Over_four_names_at_one_place_the_last_line_says_how_many_more()
        {
            SitePlan plan = Plan(SixAtOnePlace());

            Assert.Equal(12, Of<Marker>(plan).Count);
            Assert.Equal(new[] { "P1 \u00B7 P1", "P2 \u00B7 P1", "P3 \u00B7 P1", "+ 3" }, Names(plan).Select(l => l.Text));
            Assert.True(Names(plan)[3].Entity.IsEmpty);
            Assert.Equal(4, Names(Plan(SixAtOnePlace().Take(4).ToArray())).Count(l => l.Text.StartsWith("P", StringComparison.Ordinal)));
        }

        [Fact]
        public void One_place_is_one_to_the_millimetre()
        {
            SitePlan plan = Plan(Pile("A", "P1", 512340.2, 5), Pile("B", "P1", 512340.2004, 5), Pile("C", "P1", 512340.201, 5));

            Assert.Equal(new[] { 1.365, -12.601, 1.365 }, Names(plan).Select(l => Math.Round(l.OffsetUp, 3)));
        }

        [Fact]
        public void A_name_is_what_is_typed_on_one_line()
        {
            SitePlan plan = Plan(Pile(" A\n1 ", " P1 ", 0, 0), Pile("B", null, 5, 0), Pile(null, null, 10, 0));

            Assert.Equal(new[] { "A 1 \u00B7 P1", "B" }, Names(plan).Select(l => l.Text));
            Assert.Equal(3, Rings(plan).Count);
        }

        // ---------- what is left out ----------

        [Fact]
        public void A_pile_with_no_place_is_named_with_its_reason_and_an_empty_row_is_no_pile()
        {
            SitePlan plan = Plan(Pile("A", "P1", 1000, null), Pile("B", "P1", null, null), Pile("C", "P1", "abc", null), Pile("D", "P1", 2e8, 5),
                                 Sheet.Row(null, null, null, null, -2.5));

            Assert.Equal(new[] { PlanLeftOutReason.NoPlace, PlanLeftOutReason.NoPlace, PlanLeftOutReason.NotANumber, PlanLeftOutReason.TooFar }, plan.LeftOut.Select(l => l.Reason));
            Assert.Equal(new[] { "A", "B", "C", "D" }, plan.LeftOut.Select(l => l.Pile.Mark));
            Assert.Equal(new[] { Row("A"), Row("B"), Row("C"), Row("D") }, plan.LeftOut.Select(l => l.Entity));
            Assert.Empty(plan.Scene.Layers);
        }

        [Fact]
        public void A_place_at_the_limit_is_drawn()
        {
            Assert.Equal(2, Rings(Plan(Pile("A", "P1", 1e8, -1e8), Pile("B", "P1", -1e8, 1e8))).Count);
        }

        [Fact]
        public void No_pile_is_no_layer_and_nothing_left_out()
        {
            SitePlan plan = Plan();

            Assert.Empty(plan.Scene.Layers);
            Assert.Empty(plan.LeftOut);
        }

        // ---------- what it is of ----------

        [Fact]
        public void Two_piles_of_one_name_are_one_row_and_both_are_marked()
        {
            SitePlan plan = Plan(Pile("A-01", "P1", 0, 0), Pile("a-01", "P1", 5, 0));

            var entities = new SceneEntities(plan.Scene);
            Assert.Equal(Row("A-01"), Assert.Single(entities.Order));
            Assert.Equal(4, entities.ShapesOf(Row("A-01")).OfType<Marker>().Count());
        }

        [Fact]
        public void A_shape_names_its_row_by_the_rows_key_and_not_by_the_text_typed()
        {
            // The row's key, which the findings use too, has no spaces round it.
            SitePlan plan = Plan(Pile("  A-01 ", "P1", 0, 0), Pile(" B-01", "P1", 5, null));

            Assert.All(Of<Marker>(plan), mark => Assert.Equal(Row("A-01"), mark.Entity));
            Assert.Equal(Row("B-01"), Assert.Single(plan.LeftOut).Entity);
        }

        [Fact]
        public void The_keys_go_through_the_piles_in_the_tables_order()
        {
            SitePlan plan = Plan(Grid(500, 25));

            Assert.Equal(Enumerable.Range(1, 500).Select(i => Row("P" + i.ToString(CultureInfo.InvariantCulture))), new SceneEntities(plan.Scene).Order);
        }

        [Fact]
        public void One_colour_whatever_the_type()
        {
            SitePlan plan = Plan(Five);

            Assert.All(plan.Scene.Layers, layer => Assert.Equal(PileRoles.Annotation, layer.Role));
            Assert.All(Of<Marker>(plan), mark => Assert.Equal(PileRoles.Annotation, mark.Role));
            Assert.All(Of<Label>(plan), label => Assert.Equal(PileRoles.Annotation, label.Role));
            Assert.All(Of<Polyline>(plan), line => Assert.Equal((PileRoles.Annotation, LineKind.Dashed), (line.Stroke.Role, line.Stroke.Kind)));
        }

        // ---------- a press ----------

        [Fact]
        public void Every_place_in_a_mark_finds_its_pile()
        {
            SitePlan plan = Plan(Five);
            ViewTransform fit = Fit(plan, 380, 260);

            for (int left = 0; left <= 13; left++) Assert.Equal(Row("B-01"), Press(plan, fit, Rings(plan)[3].Point, -left));
            Assert.True(Press(plan, fit, Rings(plan)[3].Point, -14).IsEmpty);
        }

        [Fact]
        public void On_a_crowded_site_a_press_beside_a_piles_centre_finds_that_pile_and_not_the_name_over_it()
        {
            SitePlan plan = Plan(Grid(24));
            ViewTransform fit = Fit(plan, 300, 300);

            Assert.Equal(Enumerable.Range(1, 24).Select(i => Row("P" + i)), Rings(plan).Select(ring => Press(plan, fit, ring.Point, -5)));
        }

        // ---------- nothing is cut ----------

        [Theory]
        [InlineData(380, 260)]
        [InlineData(300, 300)]
        [InlineData(332, 240)]
        public void No_mark_and_no_name_is_cut_at_the_edge(int width, int height)
        {
            object[][][] sites = { Five, new[] { Pile("A", "P1", 0, 0), Pile("B", "P1", 100, 0) }, new[] { Pile("A", "P1", 0, 0) }, SixAtOnePlace(), Grid(24) };
            var pane = new RectangleF(0, 0, width, height);
            foreach (object[][] site in sites)
            {
                SitePlan plan = Plan(site);
                ViewTransform fit = Fit(plan, width, height);

                Assert.All(Rings(plan), ring =>
                {
                    PointF at = fit.ToDevice(ring.Point);
                    Assert.True(pane.Contains(new RectangleF(at.X - 10.5f, at.Y - 10.5f, 21, 21)), site.Length + " piles: a mark at " + at);
                });
                RectangleF drawn = LabelledFit.Drawn(plan.Scene, fit, Box);
                Assert.True(pane.Contains(drawn), site.Length + " piles: " + drawn);
            }
        }

        [Fact]
        public void A_long_name_on_the_right_is_not_cut_either()
        {
            SitePlan plan = Plan(Pile("A", "P1", 0, 0), Pile(new string('W', 22), "P1", 7.2, 0));
            ViewTransform fit = Fit(plan, 300, 300);

            Assert.Equal(27, Names(plan)[1].Text.Length);
            Assert.True(new RectangleF(0, 0, 300, 300).Contains(LabelledFit.Drawn(plan.Scene, fit, Box)));
        }

        // ---------- what it is given ----------

        [Fact]
        public void What_it_is_given_is_checked()
        {
            PileInput input = Read(Five);

            Assert.Equal("input", Assert.Throws<ArgumentNullException>(() => SitePlan.Draw(null, "v1")).ParamName);
            Assert.Equal("version", Assert.Throws<ArgumentException>(() => SitePlan.Draw(input, " ")).ParamName);
            Assert.Equal("v7", SitePlan.Draw(input, "v7").Scene.Version);
        }
    }
}
