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
            var shapes = scene.Layers.SelectMany(l => l.Primitives).ToArray();
            var lines = shapes.OfType<Polyline>().ToArray();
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
            Assert.Equal(4, shapes.OfType<Marker>().Count());
            Assert.Contains(shapes.OfType<Label>(), label => label.Text.Contains("1210.000"));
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
            var arc = SceneOf(second).Layers.SelectMany(l => l.Primitives).OfType<Polyline>().ElementAt(1);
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
            var line = Assert.Single(SceneOf(body).Layers.SelectMany(l => l.Primitives).OfType<Polyline>());
            Assert.InRange(line.Points.Count, 100, 257);
            Assert.Equal(2000, line.Points[line.Points.Count / 2].Y, 6);
            Assert.Equal(line.Entity, Assert.Single(body.Marked));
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
            Assert.Equal(4, svg.Descendants().Attributes("data-short").Count());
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
