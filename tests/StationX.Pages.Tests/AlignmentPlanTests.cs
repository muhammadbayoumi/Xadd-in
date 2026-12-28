using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using mbi.platform;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.platform.drawing.svg;
using mbi.stationx.core;
using mbi.stationx.ui;
using mbi.window.pages;
using Xunit;

namespace StationX.Pages.Tests
{
    public class AlignmentPlanTests
    {
        private static HorizontalAlignment Alignment(double east = 500000)
        {
            var start = new AlignmentStart(1000, new PlanPoint(east, 2500000), Math.PI / 2, SourceRef.None);
            const double right = -1.0 / 300;
            return HorizontalAlignment.Build(start, new[]
            {
                new HorizontalElement(ElementKind.Straight, 100, 0, 0, SourceRef.None),
                new HorizontalElement(ElementKind.Arc, 50, right, right, SourceRef.None),
                new HorizontalElement(ElementKind.Clothoid, 60, right, 0, SourceRef.None),
            }).Value;
        }

        private static Scene SceneOf(DrawingBody body) => Assert.Single(body.Shown.Parts).Scene;

        private static Layer LayerOf(Scene scene, string id) => Assert.Single(scene.Layers, layer => layer.Id == id);

        [Fact]
        public void A_missing_alignment_has_help_instead_of_a_stale_plan()
        {
            DrawingBody body = AlignmentPlan.Build(null, 0);
            Assert.Contains("Alignment", body.Shown.WhyNone);
            Assert.Empty(body.Shown.Parts);
            Assert.Empty(body.Marked);
            Assert.Null(body.Picked);
        }

        [Fact]
        public void The_plan_runs_north_up_in_local_metres_and_samples_both_curves_on_the_alignment()
        {
            HorizontalAlignment alignment = Alignment();
            Scene scene = SceneOf(AlignmentPlan.Build(alignment, -1, "snapshot"));
            Assert.Equal("snapshot", scene.Version);
            Assert.Equal(new Point2(500000, 2500000), scene.LocalOrigin);
            Assert.Equal(1, scene.VerticalExaggeration);
            var lines = LayerOf(scene, "elements").Primitives.Cast<Polyline>().ToArray();
            Assert.Equal(3, lines.Length);
            Assert.Equal(2, lines[0].Points.Count);
            Assert.Equal(new Point2(0, 0), lines[0].Points.First());
            Assert.Equal(new Point2(0, 100), lines[0].Points.Last());
            for (int i = 1; i < lines.Length; i++)
            {
                var points = lines[i].Points;
                Assert.InRange(points.Count, 3, 257);
                Assert.Equal(lines[i - 1].Points.Last(), points.First());
                PlanPoint middle = alignment.At(i == 1 ? 1125 : 1180).Value.Point;
                Assert.Equal(new Point2(middle.E, middle.N).RelativeTo(scene.LocalOrigin), points[points.Count / 2]);
            }
            Assert.Equal(18.024, lines.Last().Points.Last().X, 3);
            Assert.Equal(208.117, lines.Last().Points.Last().Y, 3);
            Assert.Equal(4, LayerOf(scene, "joints").Primitives.Count);
            Assert.Equal(new[] { "Start 1+000.000", "PC 1+100.000", "CS 1+150.000", "End 1+210.000" },
                         LayerOf(scene, "stations").Primitives.Cast<Label>().Select(l => l.Text));
        }

        [Fact]
        public void A_press_and_a_mark_use_the_same_row_key_and_moving_the_mark_keeps_the_scene()
        {
            HorizontalAlignment alignment = Alignment();
            var rows = new[] { "3", "6.5", "12" }.Select(k => TableEntities.Row("elements", k)).ToArray();
            DrawingBody Draw(int index) => AlignmentPlan.Build(alignment, index, "v1", rows, "alignment");
            var first = Draw(0);
            var second = Draw(1);
            Assert.Same(SceneOf(first), SceneOf(second));
            Assert.Equal(rows[0], Assert.Single(first.Marked));
            Assert.Equal(rows[1], Assert.Single(second.Marked));
            var arc = LayerOf(SceneOf(second), "elements").Primitives[1];
            PagePlace pressed = second.Picked(arc.Entity);
            Assert.Equal("alignment", pressed.PageOrTabId);
            Assert.Equal(rows[1], pressed.Entity);
            Assert.Null(second.Picked(TableEntities.Row("other", "6.5")));
            Assert.Empty(Draw(-1).Marked);
            Assert.Empty(Draw(rows.Length).Marked);
            rows[1] = TableEntities.Row("elements", "7");
            var renamed = Draw(1);
            Assert.NotSame(SceneOf(second), SceneOf(renamed));
            Assert.Equal(rows[1], Assert.Single(renamed.Marked));
            Assert.Null(renamed.Picked(arc.Entity));
        }

        [Fact]
        public void A_full_circle_keeps_its_shape_with_a_bounded_number_of_samples()
        {
            var start = new AlignmentStart(0, new PlanPoint(0, 0), 0, SourceRef.None);
            var alignment = HorizontalAlignment.Build(start, new[]
            {
                new HorizontalElement(ElementKind.Arc, 2 * Math.PI * 1000, .001, .001, SourceRef.None)
            }).Value;
            var body = AlignmentPlan.Build(alignment, 0);
            var line = Assert.IsType<Polyline>(Assert.Single(LayerOf(SceneOf(body), "elements").Primitives));
            Assert.InRange(line.Points.Count, 100, 257);
            Assert.Equal(2000, line.Points[line.Points.Count / 2].Y, 6);
            Assert.Equal(line.Entity, Assert.Single(body.Marked));
            var names = LayerOf(SceneOf(body), "stations").Primitives.Cast<Label>().ToArray();
            Assert.NotEqual(names[0].Alignment, names[1].Alignment);
        }

        [Fact]
        public void The_web_pane_receives_a_pickable_path_per_element_and_labels_that_can_yield_to_crowding()
        {
            var rows = new[] { "4", "9", "12" }.Select(k => TableEntities.Row("elements", k)).ToArray();
            var scene = SceneOf(AlignmentPlan.Build(Alignment(), 1, "v1", rows, "alignment"));
            var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
            var fit = SceneSvg.Fit(scene, 320, 460, FontMeasure.Of(font), null);
            var svg = XElement.Parse(SceneSvg.Write(fit.Drawing, fit.Paper, font));
            var paths = svg.Descendants().Where(node => ((string)node.Attribute("stroke") ?? "").Contains("--drawing-alignment"));
            Assert.Equal(rows.Select(row => row.ToString()), paths.Select(path => (string)path.Attribute("data-entity")));
            Assert.Contains("N", svg.Descendants().Select(n => n.Value));
            Assert.Contains("50 m", svg.Descendants().Select(n => n.Value));
            var stationLabels = svg.Descendants().Attributes("data-short").Select(a => a.Value).ToArray();
            Assert.Contains("1+050", stationLabels);
            Assert.Contains("1+210", stationLabels);
        }

        [Fact]
        public void Grid_lines_follow_the_survey_datum_and_the_key_gives_a_measured_distance()
        {
            var body = AlignmentPlan.Build(Alignment(500003.625), -1);
            var scene = SceneOf(body);
            Assert.Equal("Grid 10 m · Station ticks 10 m", Assert.Single(body.Notes).Text);
            var grid = LayerOf(scene, "grid").Primitives;
            Assert.InRange(grid.Count, 20, 64);
            Assert.All(grid, p =>
            {
                Assert.True(p.Entity.IsEmpty);
                var box = p.Bounds;
                var absolute = box.Height > box.Width
                    ? box.Centre.X + scene.LocalOrigin.X
                    : box.Centre.Y + scene.LocalOrigin.Y;
                Assert.Equal(Math.Round(absolute / 10), absolute / 10, 8);
            });
            var key = LayerOf(scene, "key").Primitives;
            Assert.All(key, p => Assert.True(p.Entity.IsEmpty));
            Assert.Equal(SymbolKind.NorthArrow, Assert.Single(key.OfType<Symbol>()).Kind);
            Assert.Equal("50 m", Assert.Single(key.OfType<Label>()).Text);
            var bar = Assert.Single(key.OfType<Polyline>(), l => l.Bounds.Height == 0);
            Assert.Equal(50, bar.Bounds.Width, 8);
            Assert.InRange(bar.Bounds.MaxY, scene.Extents.MinY, -.01);
        }

        [Fact]
        public void Each_tick_is_normal_to_the_actual_tangent_and_skips_shared_joints()
        {
            var axis = Alignment();
            var scene = SceneOf(AlignmentPlan.Build(axis, -1));
            var ticks = LayerOf(scene, "ticks").Primitives.OfType<Polyline>().ToArray();
            var stations = Enumerable.Range(1, 20).Select(i => 1000 + i * 10).Except(new[] { 1100, 1150 }).ToArray();
            Assert.Equal(stations.Length, ticks.Length);
            for (int i = 0; i < stations.Length; i++)
            {
                var line = ticks[i];
                var state = axis.At(stations[i]).Value;
                Assert.Equal(state.Point.E, line.Bounds.Centre.X + scene.LocalOrigin.X, 7);
                Assert.Equal(state.Point.N, line.Bounds.Centre.Y + scene.LocalOrigin.Y, 7);
                var d = line.Points[1].RelativeTo(line.Points[0]);
                Assert.Equal(0, d.X * Math.Cos(state.Heading) + d.Y * Math.Sin(state.Heading), 8);
            }
        }

        [Fact]
        public void Example_has_tangent_spiral_and_circle_transitions_without_changing_the_pick_identity()
        {
            var start = new AlignmentStart(1000, new PlanPoint(500000, 2500000), Math.PI / 2, SourceRef.None);
            const double k = -1.0 / 120;
            var axis = HorizontalAlignment.Build(start, new[]
            {
                new HorizontalElement(ElementKind.Straight, 80, 0, 0, SourceRef.None),
                new HorizontalElement(ElementKind.Clothoid, 80, 0, k, SourceRef.None),
                new HorizontalElement(ElementKind.Arc, 120, k, k, SourceRef.None),
                new HorizontalElement(ElementKind.Clothoid, 80, k, 0, SourceRef.None)
            }).Value;
            var rows = new[] { "1", "2", "3", "4" }.Select(k0 => TableEntities.Row("elements", k0)).ToArray();
            var body = AlignmentPlan.Build(axis, 2, "curve", rows, "alignment", "No. 3 · Arc");
            var scene = SceneOf(body);
            var labels = LayerOf(scene, "stations").Primitives.Cast<Label>().ToArray();
            Assert.Equal(new[] { "Start 1+000.000", "TS 1+080.000", "SC 1+160.000", "CS 1+280.000", "End 1+360.000" },
                         labels.Select(label => label.Text));
            Assert.Equal(rows[2], body.Picked(labels[2].Entity).Entity);
            Assert.Equal("No. 3 · Arc · Sta 1+160.000 – 1+280.000", body.Notes.Last().Text);
            Assert.Equal(rows[2], body.Notes.Last().GoTo().Entity);
        }

        [Theory]
        [InlineData(-25, 100)]
        [InlineData(-1300, .12)]
        [InlineData(5e13, 1000)]
        [InlineData(0, 1e9)]
        public void Decorations_stay_bounded_even_at_the_model_limit(double station, double length)
        {
            var start = new AlignmentStart(station, new PlanPoint(0, 0), 0, SourceRef.None);
            var axis = HorizontalAlignment.Build(start, new[]
            {
                new HorizontalElement(ElementKind.Straight, length, 0, 0, SourceRef.None)
            }).Value;
            var scene = SceneOf(AlignmentPlan.Build(axis, 0));
            Assert.InRange(LayerOf(scene, "grid").Primitives.Count, 1, 64);
            Assert.InRange(LayerOf(scene, "ticks").Primitives.Count, 1, 50);
            var labels = LayerOf(scene, "stations").Primitives.Cast<Label>().ToArray();
            Assert.Equal("Start " + StationDisplay.FormatStation(station), labels.First().Text);
            Assert.Equal("End " + StationDisplay.FormatStation(station + length), labels.Last().Text);
        }

        [Fact]
        public void A_grid_origin_outside_the_drawing_limit_explains_why_there_is_no_plan()
        {
            var body = AlignmentPlan.Build(Alignment(Scene.MostCoordinate + 1), 0);
            Assert.NotEmpty(body.Shown.WhyNone);
            Assert.Empty(body.Shown.Parts);
            Assert.Empty(body.Marked);
        }
    }
}
