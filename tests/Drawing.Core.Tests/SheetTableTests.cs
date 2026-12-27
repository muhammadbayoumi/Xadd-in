using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;
using Xunit;

namespace Platform.Tests.Drawing
{
    /// <summary>SheetCell, SheetTableRow, SheetTable and SheetRoles (#1118, #1106's T1 part b): a table on paper as lines and labels in millimetres.</summary>
    public class SheetTableTests
    {
        private const int Digits = 9;

        private static SheetCell Cell(double width, string text, LabelAlignment alignment) => new SheetCell(width, text, alignment);

        private static SheetTableRow Row(double height, params SheetCell[] cells) => new SheetTableRow(height, cells);

        private static List<SheetTableRow> Rows(double thirdWidth = 100) => new List<SheetTableRow>
        {
            Row(8, Cell(60, "MARK", LabelAlignment.Centre), Cell(40, "QTY", LabelAlignment.Centre)),
            Row(6, Cell(60, "P1", LabelAlignment.MiddleLeft), Cell(40, "12", LabelAlignment.MiddleRight)),
            Row(6, Cell(thirdWidth, "NOTE", LabelAlignment.MiddleLeft)),
        };

        private static Layer Table(IReadOnlyList<SheetTableRow> rows) => SheetTable.Build("rev", new Point2(500, 200), rows, 2.5);

        private static void AssertPoint(Point2 actual, double x, double y)
        {
            Assert.Equal(x, actual.X, Digits);
            Assert.Equal(y, actual.Y, Digits);
        }

        private static void AssertStroke(StrokeStyle stroke, string role, double width)
        {
            Assert.Equal(role, stroke.Role);
            Assert.Equal(LineKind.Solid, stroke.Kind);
            Assert.Equal(width, stroke.Width, Digits);
            Assert.Equal(SizeUnit.Paper, stroke.Unit);
        }

        private static void AssertRule(Primitive primitive, double x1, double y1, double x2, double y2)
        {
            var line = Assert.IsType<Polyline>(primitive);
            Assert.False(line.Closed);
            Assert.Equal(2, line.Points.Count);
            AssertPoint(line.Points[0], x1, y1);
            AssertPoint(line.Points[1], x2, y2);
            AssertStroke(line.Stroke, SheetRoles.TableRule, 0.25);
            Assert.Equal(default(EntityRef), line.Entity);
        }

        private static void AssertLabel(Primitive primitive, string text, double x, double y, LabelAlignment alignment)
        {
            var label = Assert.IsType<Label>(primitive);
            Assert.Equal(text, label.Text);
            AssertPoint(label.Anchor, x, y);
            Assert.Equal(alignment, label.Alignment);
            Assert.Equal(2.5, label.Size, Digits);
            Assert.Equal(SizeUnit.Paper, label.Unit);
            Assert.Equal(0, label.Angle, Digits);
            Assert.Equal(SheetRoles.Text, label.Role);
            Assert.Equal(default(EntityRef), label.Entity);
        }

        [Fact]
        public void A_table_draws_a_thick_border_and_thin_rules()
        {
            Layer table = Table(Rows());

            Assert.Equal("rev", table.Id);
            Assert.Equal(SheetRoles.TableBorder, table.Role);
            Assert.Equal(10, table.Primitives.Count);

            var border = Assert.IsType<Polyline>(table.Primitives[0]);
            Assert.True(border.Closed);
            Assert.Equal(4, border.Points.Count);
            AssertPoint(border.Points[0], 500, 200);
            AssertPoint(border.Points[1], 600, 200);
            AssertPoint(border.Points[2], 600, 180);
            AssertPoint(border.Points[3], 500, 180);
            AssertStroke(border.Stroke, SheetRoles.TableBorder, 0.5);
            Assert.Equal(default(EntityRef), border.Entity);

            AssertRule(table.Primitives[1], 500, 192, 600, 192);
            AssertRule(table.Primitives[2], 500, 186, 600, 186);
            AssertRule(table.Primitives[3], 560, 200, 560, 192);
            AssertRule(table.Primitives[4], 560, 192, 560, 186);
        }

        [Fact]
        public void Each_cell_s_text_sits_on_its_row_s_middle_line()
        {
            Layer table = Table(Rows());

            AssertLabel(table.Primitives[5], "MARK", 530, 196, LabelAlignment.Centre);
            AssertLabel(table.Primitives[6], "QTY", 580, 196, LabelAlignment.Centre);
            AssertLabel(table.Primitives[7], "P1", 501.5, 189, LabelAlignment.MiddleLeft);
            AssertLabel(table.Primitives[8], "12", 598.5, 189, LabelAlignment.MiddleRight);
            AssertLabel(table.Primitives[9], "NOTE", 501.5, 183, LabelAlignment.MiddleLeft);
        }

        [Fact]
        public void A_cell_without_text_draws_no_label()
        {
            SheetCell[] cells =
            {
                Cell(30, null, LabelAlignment.Centre), Cell(30, "  ", LabelAlignment.Centre),
                Cell(30, "", LabelAlignment.Centre), Cell(30, "X", LabelAlignment.Centre),
            };

            Layer table = Table(new[] { Row(6, cells) });

            Assert.Equal(5, table.Primitives.Count);
            Assert.True(Assert.IsType<Polyline>(table.Primitives[0]).Closed);
            AssertRule(table.Primitives[1], 530, 200, 530, 194);
            AssertRule(table.Primitives[2], 560, 200, 560, 194);
            AssertRule(table.Primitives[3], 590, 200, 590, 194);
            AssertLabel(table.Primitives[4], "X", 605, 197, LabelAlignment.Centre);
            Assert.Equal(new[] { false, false, false, true }, cells.Select(c => c.HasText).ToArray());
        }

        [Fact]
        public void A_table_is_refused_when_its_rows_differ_in_width()
        {
            var error = Assert.Throws<ArgumentException>(() => Table(Rows(99)));
            Assert.Equal("rows", error.ParamName);
            Assert.Contains("Row 3", error.Message);

            Assert.Equal(10, Table(Rows(100 + 1e-10)).Primitives.Count);
        }

        [Fact]
        public void A_padding_of_the_tables_own_moves_only_text_set_to_a_side()
        {
            Layer own = SheetTable.Build("rev", new Point2(500, 200), Rows(), 2.5, 4);
            double[] at = Table(Rows()).Primitives.OfType<Label>().Select(l => l.Anchor.X).ToArray();
            const double more = 4 - SheetTable.CellPaddingMm;
            Assert.Equal(new[] { at[0], at[1], at[2] + more, at[3] - more, at[4] + more },
                         own.Primitives.OfType<Label>().Select(l => l.Anchor.X));
            foreach (double bad in new[] { -0.1, double.NaN, double.PositiveInfinity })
                Assert.Equal("padding", Assert.Throws<ArgumentOutOfRangeException>(
                    () => SheetTable.Build("rev", new Point2(500, 200), Rows(), 2.5, bad)).ParamName);
        }

        [Fact]
        public void A_table_is_refused_without_rows_or_text_size()
        {
            Assert.Equal("rows", Assert.Throws<ArgumentNullException>(() => Table(null)).ParamName);
            Assert.Equal("rows", Assert.Throws<ArgumentException>(() => Table(new SheetTableRow[0])).ParamName);
            Assert.Equal("rows", Assert.Throws<ArgumentException>(() => Table(new[] { Rows()[0], null })).ParamName);
            Assert.Equal("textSize", Assert.Throws<ArgumentOutOfRangeException>(() => SheetTable.Build("rev", new Point2(500, 200), Rows(), 0)).ParamName);
            Assert.Equal("id", Assert.Throws<ArgumentException>(() => SheetTable.Build("", new Point2(500, 200), Rows(), 2.5)).ParamName);
            Assert.Equal("topLeft", Assert.Throws<ArgumentOutOfRangeException>(() => SheetTable.Build("rev", new Point2(2e9, 0), Rows(), 2.5)).ParamName);
        }

        [Fact]
        public void A_row_and_a_cell_are_refused_when_they_cannot_be_drawn()
        {
            SheetCell sixty = Cell(60, "A", LabelAlignment.Centre);
            SheetCell forty = Cell(40, "B", LabelAlignment.Centre);

            Assert.Equal("height", Assert.Throws<ArgumentOutOfRangeException>(() => new SheetTableRow(0, new[] { sixty })).ParamName);
            Assert.Equal("cells", Assert.Throws<ArgumentNullException>(() => new SheetTableRow(6, null)).ParamName);
            Assert.Equal("cells", Assert.Throws<ArgumentException>(() => new SheetTableRow(6, new SheetCell[0])).ParamName);
            Assert.Equal("cells", Assert.Throws<ArgumentException>(() => new SheetTableRow(6, new[] { sixty, null })).ParamName);
            Assert.Equal(100, new SheetTableRow(6, new[] { sixty, forty }).Width, Digits);

            Assert.Equal("width", Assert.Throws<ArgumentOutOfRangeException>(() => Cell(0, "A", LabelAlignment.Centre)).ParamName);
            Assert.Equal("width", Assert.Throws<ArgumentOutOfRangeException>(() => Cell(-1, "A", LabelAlignment.Centre)).ParamName);
            foreach (LabelAlignment refused in new[]
            {
                LabelAlignment.TopLeft, LabelAlignment.TopCentre, LabelAlignment.TopRight,
                LabelAlignment.BottomLeft, LabelAlignment.BottomCentre, LabelAlignment.BottomRight, (LabelAlignment)99,
            })
                Assert.Equal("alignment", Assert.Throws<ArgumentOutOfRangeException>(() => Cell(10, "A", refused)).ParamName);
            foreach (LabelAlignment taken in new[] { LabelAlignment.MiddleLeft, LabelAlignment.Centre, LabelAlignment.MiddleRight })
                Assert.Equal(taken, Cell(10, "A", taken).Alignment);
        }

        [Fact]
        public void The_paper_roles_are_named_for_the_print_palette()
        {
            Assert.Equal("drawing.sheet.frame", SheetRoles.Frame);
            Assert.Equal("drawing.sheet.table", SheetRoles.TableBorder);
            Assert.Equal("drawing.sheet.rule", SheetRoles.TableRule);
            Assert.Equal("drawing.sheet.text", SheetRoles.Text);
            Assert.Equal("drawing.sheet.grid", SheetRoles.Grid);

            var roles = new[] { SheetRoles.Frame, SheetRoles.TableBorder, SheetRoles.TableRule, SheetRoles.Text, SheetRoles.Grid };
            Assert.Equal(5, roles.Distinct().Count());
        }

        [Fact]
        public void A_table_s_labels_take_its_text_size()
        {
            Layer table = SheetTable.Build("rev", new Point2(500, 200), Rows(), 3.5);

            Label[] labels = table.Primitives.OfType<Label>().ToArray();
            Assert.Equal(5, labels.Length);
            Assert.All(labels, label => Assert.Equal(3.5, label.Size, Digits));
        }
    }
}
