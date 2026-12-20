using System;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;
using Xunit;

namespace Platform.Tests.Drawing
{
    /// <summary>SheetFrame and SheetRoles (#1118, #1106's T1 part b): the frame round a sheet's drawing area, its ISO 5457 grid reference and centring marks.</summary>
    public class SheetFrameTests
    {
        private const int Digits = 9;

        private static void AssertPoint(Point2 actual, double x, double y)
        {
            Assert.Equal(x, actual.X, Digits);
            Assert.Equal(y, actual.Y, Digits);
        }

        private static void AssertBounds(Bounds actual, double minX, double minY, double maxX, double maxY)
        {
            Assert.Equal(minX, actual.MinX, Digits);
            Assert.Equal(minY, actual.MinY, Digits);
            Assert.Equal(maxX, actual.MaxX, Digits);
            Assert.Equal(maxY, actual.MaxY, Digits);
        }

        private static void AssertStroke(StrokeStyle stroke, string role, double width)
        {
            Assert.Equal(role, stroke.Role);
            Assert.Equal(LineKind.Solid, stroke.Kind);
            Assert.Equal(width, stroke.Width, Digits);
            Assert.Equal(SizeUnit.Paper, stroke.Unit);
        }

        private static void AssertSegment(Primitive primitive, double x1, double y1, double x2, double y2, string role, double width)
        {
            var line = Assert.IsType<Polyline>(primitive);
            Assert.False(line.Closed);
            Assert.Equal(2, line.Points.Count);
            AssertPoint(line.Points[0], x1, y1);
            AssertPoint(line.Points[1], x2, y2);
            AssertStroke(line.Stroke, role, width);
            Assert.Equal(default(EntityRef), line.Entity);
        }

        private static readonly double[] TickXs = { 70.5, 120.5, 170.5, 220.5, 270.5, 320.5, 370.5, 470.5, 520.5, 570.5, 620.5, 670.5, 720.5, 770.5 };
        private static readonly double[] TickYs = { 547, 497, 447, 397, 347, 247, 197, 147, 97, 47 };

        [Fact]
        public void The_frame_is_ten_millimetres_in_from_the_edge()
        {
            Layer layer = SheetFrame.Build(SheetSize.A1, SheetFrame.DefaultMarginMm);

            Assert.Equal("sheet.frame", layer.Id);
            Assert.Equal(SheetRoles.Frame, layer.Role);
            var frame = Assert.IsType<Polyline>(Assert.Single(layer.Primitives));
            Assert.True(frame.Closed);
            Assert.Equal(4, frame.Points.Count);
            AssertPoint(frame.Points[0], 10, 10);
            AssertPoint(frame.Points[1], 831, 10);
            AssertPoint(frame.Points[2], 831, 584);
            AssertPoint(frame.Points[3], 10, 584);
            AssertStroke(frame.Stroke, SheetRoles.Frame, 0.5);
            Assert.Equal(default(EntityRef), frame.Entity);

            AssertBounds(SheetFrame.Inside(SheetSize.A1, 10), 10, 10, 831, 584);
        }

        [Fact]
        public void The_frame_s_margin_leaves_room_inside_the_sheet()
        {
            AssertBounds(SheetFrame.Inside(SheetSize.A1, 0), 0, 0, 841, 594);
            AssertBounds(SheetFrame.Inside(SheetSize.A1, 296.9), 296.9, 296.9, 841 - 296.9, 594 - 296.9);
            Assert.Single(SheetFrame.Build(SheetSize.A1, 296.9).Primitives);

            foreach (double margin in new[] { -1, double.NaN, 297 })
            {
                Assert.Equal("marginMm", Assert.Throws<ArgumentOutOfRangeException>(() => SheetFrame.Inside(SheetSize.A1, margin)).ParamName);
                Assert.Equal("marginMm", Assert.Throws<ArgumentOutOfRangeException>(() => SheetFrame.Build(SheetSize.A1, margin)).ParamName);
            }

            Assert.Equal("size", Assert.Throws<ArgumentNullException>(() => SheetFrame.Inside(null, 10)).ParamName);
            Assert.Equal("size", Assert.Throws<ArgumentNullException>(() => SheetFrame.Build(null, 10)).ParamName);
        }

        [Fact]
        public void The_grid_has_ISO_5457_s_sixteen_by_twelve_fields_on_A1()
        {
            Layer grid = SheetFrame.BuildGrid(SheetSize.A1, 10);

            Assert.Equal("sheet.grid", grid.Id);
            Assert.Equal(SheetRoles.Grid, grid.Role);
            Assert.Equal(108, grid.Primitives.Count);
            Assert.All(grid.Primitives.Take(52), p => Assert.IsType<Polyline>(p));
            Assert.All(grid.Primitives.Skip(52), p => Assert.IsType<Label>(p));

            int i = 0;
            foreach (double x in TickXs) AssertSegment(grid.Primitives[i++], x, 0, x, 10, SheetRoles.Grid, 0.25);
            foreach (double x in TickXs) AssertSegment(grid.Primitives[i++], x, 584, x, 594, SheetRoles.Grid, 0.25);
            foreach (double y in TickYs) AssertSegment(grid.Primitives[i++], 0, y, 10, y, SheetRoles.Grid, 0.25);
            foreach (double y in TickYs) AssertSegment(grid.Primitives[i++], 831, y, 841, y, SheetRoles.Grid, 0.25);
            Assert.Equal(48, i);
        }

        [Fact]
        public void Fields_are_numbered_left_to_right_and_lettered_top_down_without_I_or_O()
        {
            Layer grid = SheetFrame.BuildGrid(SheetSize.A1, 10);
            Label[] labels = grid.Primitives.Skip(52).Cast<Label>().ToArray();

            Assert.Equal(56, labels.Length);
            foreach (Label label in labels)
            {
                Assert.Equal(3.5, label.Size, Digits);
                Assert.Equal(SizeUnit.Paper, label.Unit);
                Assert.Equal(LabelAlignment.Centre, label.Alignment);
                Assert.Equal(0, label.Angle, Digits);
                Assert.Equal(SheetRoles.Text, label.Role);
                Assert.Equal(default(EntityRef), label.Entity);
            }

            Label[] bottom = labels.Take(16).ToArray();
            Label[] top = labels.Skip(16).Take(16).ToArray();
            Label[] left = labels.Skip(32).Take(12).ToArray();
            Label[] right = labels.Skip(44).Take(12).ToArray();

            string[] numbers = Enumerable.Range(1, 16).Select(n => n.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            Assert.Equal(numbers, bottom.Select(l => l.Text).ToArray());
            Assert.Equal(numbers, top.Select(l => l.Text).ToArray());
            AssertPoint(bottom[0].Anchor, 40.25, 5);
            AssertPoint(bottom[7].Anchor, 395.5, 5);
            AssertPoint(bottom[8].Anchor, 445.5, 5);
            AssertPoint(bottom[15].Anchor, 800.75, 5);
            for (int n = 0; n < 16; n++) AssertPoint(top[n].Anchor, bottom[n].Anchor.X, 589);

            string[] letters = { "A", "B", "C", "D", "E", "F", "G", "H", "J", "K", "L", "M" };
            Assert.Equal(letters, left.Select(l => l.Text).ToArray());
            Assert.Equal(letters, right.Select(l => l.Text).ToArray());
            AssertPoint(left[0].Anchor, 5, 565.5);
            AssertPoint(left[5].Anchor, 5, 322);
            AssertPoint(left[6].Anchor, 5, 272);
            AssertPoint(left[11].Anchor, 5, 28.5);
            for (int n = 0; n < 12; n++) AssertPoint(right[n].Anchor, 836, left[n].Anchor.Y);

            Assert.Equal("ABCDEFGHJKLMNPQRSTUVWXYZ", SheetFrame.GridLetters);
        }

        [Fact]
        public void Centring_marks_cross_the_margin_at_the_sheet_s_axes()
        {
            Layer grid = SheetFrame.BuildGrid(SheetSize.A1, 10);

            AssertSegment(grid.Primitives[48], 420.5, 0, 420.5, 20, SheetRoles.Frame, 0.5);
            AssertSegment(grid.Primitives[49], 420.5, 594, 420.5, 574, SheetRoles.Frame, 0.5);
            AssertSegment(grid.Primitives[50], 0, 297, 20, 297, SheetRoles.Frame, 0.5);
            AssertSegment(grid.Primitives[51], 841, 297, 821, 297, SheetRoles.Frame, 0.5);
        }

        [Theory]
        [InlineData("A0", 24, 16)]
        [InlineData("A1", 16, 12)]
        [InlineData("A2", 12, 8)]
        [InlineData("A3", 8, 6)]
        [InlineData("A4", 6, 4)]
        public void The_field_count_follows_ISO_5457_for_every_A_size(string name, int numbers, int letters)
        {
            SheetSize size = new[] { SheetSize.A0, SheetSize.A1, SheetSize.A2, SheetSize.A3, SheetSize.A4 }.Single(s => s.Name == name);

            Label[] labels = SheetFrame.BuildGrid(size, 10).Primitives.OfType<Label>().ToArray();

            Assert.Equal(2 * numbers + 2 * letters, labels.Length);
            int bottomNumbers = labels.Count(l => Math.Abs(l.Anchor.Y - 5) < 1e-9 && char.IsDigit(l.Text[0]));
            int leftLetters = labels.Count(l => Math.Abs(l.Anchor.X - 5) < 1e-9 && char.IsLetter(l.Text[0]));
            Assert.Equal(numbers, bottomNumbers);
            Assert.Equal(letters, leftLetters);
        }

        [Fact]
        public void A_grid_reference_names_the_field_a_point_lies_in()
        {
            Assert.Equal("F8", SheetFrame.GridReference(SheetSize.A1, 10, new Point2(400, 300)));
            Assert.Equal("G9", SheetFrame.GridReference(SheetSize.A1, 10, new Point2(420.5, 297)));
            Assert.Equal("A1", SheetFrame.GridReference(SheetSize.A1, 10, new Point2(10, 584)));
            Assert.Equal("M16", SheetFrame.GridReference(SheetSize.A1, 10, new Point2(831, 10)));

            Assert.Null(SheetFrame.GridReference(SheetSize.A1, 10, new Point2(5, 300)));
            Assert.Null(SheetFrame.GridReference(SheetSize.A1, 10, new Point2(900, 300)));

            Assert.Equal("marginMm", Assert.Throws<ArgumentOutOfRangeException>(() => SheetFrame.BuildGrid(SheetSize.A1, 3)).ParamName);
            Assert.Equal("marginMm", Assert.Throws<ArgumentOutOfRangeException>(() => SheetFrame.GridReference(SheetSize.A1, 3, new Point2(400, 300))).ParamName);
            Assert.Equal("size", Assert.Throws<ArgumentNullException>(() => SheetFrame.BuildGrid(null, 10)).ParamName);
            Assert.Equal("size", Assert.Throws<ArgumentNullException>(() => SheetFrame.GridReference(null, 10, new Point2(400, 300))).ParamName);
            Assert.Equal("point", Assert.Throws<ArgumentOutOfRangeException>(() => SheetFrame.GridReference(SheetSize.A1, 10, new Point2(2e9, 0))).ParamName);
        }

        [Fact]
        public void The_grid_refuses_what_the_frame_refuses_and_a_margin_narrower_than_its_text()
        {
            foreach (double margin in new[] { double.NaN, 297, 3.49 })
            {
                Assert.Equal("marginMm", Assert.Throws<ArgumentOutOfRangeException>(() => SheetFrame.BuildGrid(SheetSize.A1, margin)).ParamName);
                Assert.Equal("marginMm", Assert.Throws<ArgumentOutOfRangeException>(() => SheetFrame.GridReference(SheetSize.A1, margin, new Point2(400, 300))).ParamName);
            }

            Assert.Equal("sheet.grid", SheetFrame.BuildGrid(SheetSize.A1, 3.5).Id);
            Assert.NotNull(SheetFrame.GridReference(SheetSize.A1, 3.5, new Point2(400, 300)));
        }

        [Fact]
        public void A_sheet_with_more_grid_rows_than_letters_is_refused()
        {
            // 1300 mm high at a 10 mm margin: 2 * round(1280 / 100) = 26 rows, two more than the 24 letters.
            var square = new SheetSize("Square", 1300, 1300);

            var error = Assert.Throws<ArgumentOutOfRangeException>(() => SheetFrame.BuildGrid(square, 10));
            Assert.Equal("size", error.ParamName);
            Assert.Contains("The sheet has more grid rows than letters.", error.Message);
            Assert.Equal("size", Assert.Throws<ArgumentOutOfRangeException>(() => SheetFrame.GridReference(square, 10, new Point2(400, 300))).ParamName);
        }
    }
}
