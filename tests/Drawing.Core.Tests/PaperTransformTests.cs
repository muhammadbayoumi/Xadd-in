using System;
using System.Collections.Generic;
using System.Drawing;
using mbi.platform;
using mbi.platform.drawing;
using Xunit;

namespace Platform.Tests.Drawing
{
    /// <summary>
    /// The paper transform (#1108; SH-11 in the design): where a scene's points fall on a sheet, in millimetres from its
    /// lower left corner, y up, at a scale of 1:n or fitted not to scale. Each expected value is worked out by hand from
    /// a 300 by 200 mm viewport centred at (250, 200), so a wrong scale, a y that runs down, a centre that drifts at grid
    /// coordinates, a DIP that is not 25.4 / 96 mm, or a fit that ignores the margin or the exaggeration, fail.
    /// </summary>
    public class PaperTransformTests
    {
        // The viewport: 300 x 200 mm, centred at (250, 200) on the sheet.
        private static readonly Bounds Viewport = new Bounds(100, 100, 400, 300);

        // A point at a project's grid coordinates, where a float would lose a tenth of a metre.
        private static readonly Point2 Grid = new Point2(2_700_100.125, 1_234_050.25);

        // 4 DIP in millimetres: 4 x 25.4 / 96.
        private const double FourDip = 4 * 25.4 / 96;

        [Fact]
        public void A_ratio_of_1_to_50_draws_a_metre_20_mm_long()
        {
            PaperTransform paper = PaperTransform.AtRatio(Viewport, 50, 1, Grid);

            Near(20, paper.Scale);
            Near(50, paper.Ratio);
            Near(20, paper.ScaleUp);
            Near(new Point2(250, 200), paper.ToPaper(Grid));
            Near(new Point2(270, 210), paper.ToPaper(new Point2(Grid.X + 1, Grid.Y + 0.5)));
            // A millimetre of the scene keeps its place at grid coordinates: within what the point itself holds, an ulp of
            // 2.7 million metres (4.66e-10 m), which is 9.3e-9 mm at 1:50.
            Point2 placed = paper.ToPaper(new Point2(Grid.X + 0.001, Grid.Y));
            Assert.True(Math.Abs(placed.X - 250.02) <= 20 * 4.66e-10, "Expected 250.02, got " + placed.X.ToString("R") + ".");
            Near(200, placed.Y);
        }

        [Fact]
        public void An_exaggeration_stretches_only_the_paper_s_y()
        {
            PaperTransform paper = PaperTransform.AtRatio(Viewport, 50, 2, Grid);

            Near(new Point2(270, 220), paper.ToPaper(new Point2(Grid.X + 1, Grid.Y + 0.5)));
            Near(40, paper.ScaleUp);
        }

        [Fact]
        public void Lengths_come_out_in_paper_millimetres()
        {
            PaperTransform paper = PaperTransform.AtRatio(Viewport, 50, 1, Grid);

            Near(0.25, paper.PaperLength(0.25, SizeUnit.Paper));
            Near(1.0583333333333333, paper.PaperLength(4, SizeUnit.Device));
            Near(10, paper.PaperLength(0.5, SizeUnit.World));
        }

        [Fact]
        public void An_angle_is_steepened_by_the_exaggeration()
        {
            Near(Math.PI / 4, PaperTransform.AtRatio(Viewport, 50, 1, Grid).ToPaperAngle(Math.PI / 4));
            PaperTransform steep = PaperTransform.AtRatio(Viewport, 50, 2, Grid);
            Near(1.1071487177940904, steep.ToPaperAngle(Math.PI / 4));
            Near(-Math.PI / 2, steep.ToPaperAngle(-Math.PI / 2));
        }

        [Fact]
        public void The_visible_world_is_the_viewport_in_metres()
        {
            Near(new Bounds(Grid.X - 7.5, Grid.Y - 5, Grid.X + 7.5, Grid.Y + 5),
                 PaperTransform.AtRatio(Viewport, 50, 1, Grid).VisibleWorld(0));
            PaperTransform steep = PaperTransform.AtRatio(Viewport, 50, 2, Grid);
            Near(new Bounds(Grid.X - 7.5, Grid.Y - 2.5, Grid.X + 7.5, Grid.Y + 2.5), steep.VisibleWorld(0));
            Near(new Bounds(Grid.X - 8, Grid.Y - 2.75, Grid.X + 8, Grid.Y + 2.75), steep.VisibleWorld(10));

            // A viewport of part millimetres shows its own size, not its view's device rounded up (#1228 gate, SHOULD-2):
            // 300.5 x 200.25 mm at 1:50 is 15.025 x 10.0125 m.
            Near(new Bounds(-7.5125, -5.00625, 7.5125, 5.00625),
                 PaperTransform.AtRatio(new Bounds(100, 100, 400.5, 300.25), 50, 1, new Point2(0, 0)).VisibleWorld(0));
        }

        [Fact]
        public void Fit_shows_the_extents_not_to_scale()
        {
            // 280 x 180 mm inside a 10 mm margin.
            PaperTransform wide = PaperTransform.Fit(Viewport, new Bounds(0, 0, 18, 1.2), 10, 1);
            Near(280.0 / 18, wide.Scale);
            Near(new Point2(9, 0.6), wide.WorldCentre);

            Near(10, PaperTransform.Fit(Viewport, new Bounds(0, 0, 1.2, 18), 10, 1).Scale);

            PaperTransform squashed = PaperTransform.Fit(Viewport, new Bounds(0, 0, 1.2, 18), 10, 0.5);
            Near(20, squashed.Scale);
            Near(10, squashed.ScaleUp);

            PaperTransform nothing = PaperTransform.Fit(Viewport, Bounds.Empty, 10, 1);
            Near(180, nothing.Scale);
            Near(new Point2(0, 0), nothing.WorldCentre);

            // Extents a hair wide would ask a scale past the most a view draws: it is held there.
            Near(ViewTransform.MostScale, PaperTransform.Fit(Viewport, new Bounds(0, 0, 1e-20, 0), 10, 1).Scale);
            // Extents far wider than any paper ask a scale under the least: it is held there, across and, with an
            // exaggeration under 1, up (#1228 gate, SHOULD-1).
            Near(ViewTransform.LeastScale, PaperTransform.Fit(Viewport, new Bounds(0, 0, 1e15, 1), 10, 1).Scale);
            PaperTransform low = PaperTransform.Fit(Viewport, new Bounds(-1e9, -1e9, 1e9, 1e9), 10, 1e-6);
            Near(1e-6, low.Scale);
            Near(ViewTransform.LeastScale, low.ScaleUp);

            PaperTransform point = PaperTransform.Fit(Viewport, new Bounds(5, 5, 5, 5), 10, 1);
            Near(180, point.Scale);
            Near(new Point2(5, 5), point.WorldCentre);
        }

        [Fact]
        public void The_view_is_the_same_transform_one_millimetre_to_the_pixel()
        {
            ViewTransform view = PaperTransform.AtRatio(Viewport, 50, 2, Grid).View;

            Near(25.4, view.Dpi);
            Near(20, view.Scale);
            Near(2, view.VerticalExaggeration);
            Assert.Equal(Grid, view.WorldCentre);
            Assert.Equal(new Size(300, 200), view.Device);
            Near(1.0583333333333333, view.DeviceLength(4, SizeUnit.Device));

            // A viewport of part millimetres is rounded up to whole ones.
            Assert.Equal(new Size(301, 201), PaperTransform.AtRatio(new Bounds(100, 100, 400.5, 300.25), 50, 2, Grid).View.Device);
        }

        [Fact]
        public void What_cannot_be_a_viewport_is_refused()
        {
            Assert.Equal("paper", Assert.Throws<ArgumentException>(() => new PaperTransform(Bounds.Empty, 20, 1, Grid)).ParamName);
            Assert.Equal("paper", Assert.Throws<ArgumentException>(() => new PaperTransform(new Bounds(100, 100, 100, 300), 20, 1, Grid)).ParamName);
            Assert.Equal("paper", Assert.Throws<ArgumentException>(() => new PaperTransform(new Bounds(100, 100, 400, 100), 20, 1, Grid)).ParamName);
            Assert.Equal("scale", Assert.Throws<ArgumentOutOfRangeException>(() => new PaperTransform(Viewport, 0, 1, Grid)).ParamName);
            Assert.Equal("scale", Assert.Throws<ArgumentOutOfRangeException>(() => new PaperTransform(Viewport, double.NaN, 1, Grid)).ParamName);
            Assert.Equal("ratio", Assert.Throws<ArgumentOutOfRangeException>(() => PaperTransform.AtRatio(Viewport, 0, 1, Grid)).ParamName);
            Assert.Equal("ratio", Assert.Throws<ArgumentOutOfRangeException>(() => PaperTransform.AtRatio(Viewport, -50, 1, Grid)).ParamName);
            Assert.Equal("verticalExaggeration",
                         Assert.Throws<ArgumentOutOfRangeException>(() => PaperTransform.AtRatio(Viewport, 50, 0, Grid)).ParamName);
            // Fit checks the paper itself, before its margin reads the paper's size (#1228 gate, SHOULD-3).
            Assert.Equal("paper", Assert.Throws<ArgumentException>(() => PaperTransform.Fit(Bounds.Empty, new Bounds(0, 0, 1, 1), 10, 1)).ParamName);
            Assert.Equal("marginMm", Assert.Throws<ArgumentOutOfRangeException>(() => PaperTransform.Fit(Viewport, new Bounds(0, 0, 1, 1), -1, 1)).ParamName);
            // A 100 mm margin leaves none of the viewport's 200 mm height.
            Assert.Equal("marginMm", Assert.Throws<ArgumentOutOfRangeException>(() => PaperTransform.Fit(Viewport, new Bounds(0, 0, 1, 1), 100, 1)).ParamName);
            Assert.Equal("marginMm",
                         Assert.Throws<ArgumentOutOfRangeException>(() => PaperTransform.AtRatio(Viewport, 50, 1, Grid).VisibleWorld(-1)).ParamName);
        }

        [Fact]
        public void A_dimension_laid_out_on_paper_has_ticks_of_its_DIPs_in_millimetres()
        {
            PaperTransform paper = PaperTransform.AtRatio(Viewport, 50, 1, new Point2(0, 0));
            IReadOnlyList<Primitive> parts = DimensionLayout.Parts(new EntityRef("pile", "P1"), new Point2(0, 0), new Point2(2, 0), 0,
                                                                   "2000", 2.5, SizeUnit.Paper, null, DimensionTextSide.Above,
                                                                   "drawing.annotation", paper.View);

            // The tick at from rises to the right on paper, 4 DIP = 1.06 mm along each axis.
            var tick = Assert.IsType<Polyline>(parts[1]);
            Near(new Point2(250 - FourDip, 200 - FourDip), paper.ToPaper(tick.Points[0]));
            Near(new Point2(250 + FourDip, 200 + FourDip), paper.ToPaper(tick.Points[1]));
        }

        private static void Near(double expected, double actual)
            => Assert.True(Math.Abs(expected - actual) <= 1e-9, "Expected " + expected.ToString("R") + ", got " + actual.ToString("R") + ".");

        private static void Near(Point2 expected, Point2 actual)
        {
            Near(expected.X, actual.X);
            Near(expected.Y, actual.Y);
        }

        private static void Near(Bounds expected, Bounds actual)
        {
            Near(expected.MinX, actual.MinX);
            Near(expected.MinY, actual.MinY);
            Near(expected.MaxX, actual.MaxX);
            Near(expected.MaxY, actual.MaxY);
        }
    }
}
