using System;
using System.Collections.Generic;
using System.Globalization;

namespace mbi.platform.drawing
{
    /// <summary>
    /// A table on paper, as one layer of lines and labels in millimetres: a thick border, thin rules between rows and
    /// cells, and each cell's text on its row's middle line (#1106).
    /// </summary>
    public static class SheetTable
    {
        /// <summary>The room between a cell's side and text set to that side, in millimetres; this session's own value, not a standard's.</summary>
        public const double CellPaddingMm = 1.5;

        /// <summary>Builds a table's layer, its role <see cref="SheetRoles.TableBorder"/>. Text that does not fit its cell is not checked.</summary>
        /// <param name="id">The layer's id.</param>
        /// <param name="topLeft">The table's upper left corner on paper, in millimetres.</param>
        /// <param name="rows">The rows, top to bottom; at least one, all of the first row's width.</param>
        /// <param name="textSize">The cells' text size in millimetres: over 0 and at most <see cref="Scene.MostSize"/>.</param>
        /// <param name="padding">
        /// The room between a cell's side and text set to that side, in millimetres, 0 or more: for a table drawn enlarged, whose room
        /// grows with its text.
        /// </param>
        /// <returns>The border, then the rules between rows, then the rules between cells row by row, then a label for each cell with text.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="rows"/> is null.</exception>
        /// <exception cref="ArgumentException">The list of rows is empty, holds a null row or rows of different widths, or the id is null, empty or white space.</exception>
        /// <exception cref="ArgumentOutOfRangeException">A coordinate of <paramref name="topLeft"/> passes <see cref="Scene.MostCoordinate"/>, the text size is out of range, or the padding is negative or not finite.</exception>
        public static Layer Build(string id, Point2 topLeft, IReadOnlyList<SheetTableRow> rows, double textSize,
                                  double padding = CellPaddingMm)
        {
            rows = Require.Items(rows, nameof(rows));
            if (rows.Count == 0) throw new ArgumentException("A table has at least one row.", nameof(rows));
            double width = rows[0].Width;
            for (int r = 1; r < rows.Count; r++)
                if (Math.Abs(rows[r].Width - width) > 1e-9)
                    throw new ArgumentException(string.Format(CultureInfo.InvariantCulture, "Row {0} is {1} mm wide, and the first row {2} mm.",
                                                              r + 1, rows[r].Width, width), nameof(rows));
            Require.Point(topLeft, nameof(topLeft));
            Require.Size(textSize, nameof(textSize));
            if (!(padding >= 0 && padding <= Scene.MostSize))
                throw new ArgumentOutOfRangeException(nameof(padding), padding, "A cell's padding is 0 mm or more, and finite.");

            double left = topLeft.X, top = topLeft.Y, height = 0;
            foreach (SheetTableRow row in rows) height += row.Height;

            var thick = new StrokeStyle(SheetRoles.TableBorder, LineKind.Solid, 0.5, SizeUnit.Paper);
            var thin = new StrokeStyle(SheetRoles.TableRule, LineKind.Solid, 0.25, SizeUnit.Paper);
            var primitives = new List<Primitive>
            {
                new Polyline(default(EntityRef), new[]
                {
                    new Point2(left, top), new Point2(left + width, top),
                    new Point2(left + width, top - height), new Point2(left, top - height),
                }, true, thick),
            };

            double y = top;
            for (int r = 0; r < rows.Count - 1; r++)
            {
                y -= rows[r].Height;
                primitives.Add(Segment(left, y, left + width, y, thin));
            }

            y = top;
            foreach (SheetTableRow row in rows)
            {
                double x = left;
                for (int c = 0; c < row.Cells.Count - 1; c++)
                {
                    x += row.Cells[c].Width;
                    primitives.Add(Segment(x, y, x, y - row.Height, thin));
                }
                y -= row.Height;
            }

            y = top;
            foreach (SheetTableRow row in rows)
            {
                double x = left, middle = y - row.Height / 2;
                foreach (SheetCell cell in row.Cells)
                {
                    if (cell.HasText)
                    {
                        double anchorX = cell.Alignment == LabelAlignment.MiddleLeft ? x + padding
                                       : cell.Alignment == LabelAlignment.MiddleRight ? x + cell.Width - padding
                                       : x + cell.Width / 2;
                        primitives.Add(new Label(default(EntityRef), new Point2(anchorX, middle), cell.Text, textSize, SizeUnit.Paper,
                                                 cell.Alignment, 0, SheetRoles.Text));
                    }
                    x += cell.Width;
                }
                y -= row.Height;
            }

            return new Layer(id, SheetRoles.TableBorder, primitives, 0);
        }

        private static Polyline Segment(double x1, double y1, double x2, double y2, StrokeStyle stroke)
            => new Polyline(default(EntityRef), new[] { new Point2(x1, y1), new Point2(x2, y2) }, false, stroke);
    }
}
