using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace mbi.platform.drawing
{
    /// <summary>The frame round a sheet's drawing area, in paper millimetres (#1106).</summary>
    public static class SheetFrame
    {
        /// <summary>The margin from the paper's edge to the frame: 10 mm on every side, as RebarX's sheet settled it (#610 step 1).</summary>
        public const double DefaultMarginMm = 10;

        /// <summary>A grid reference field's length, counted from the centring marks (ISO 5457).</summary>
        public const double GridFieldMm = 50;

        /// <summary>The height of a grid reference's letters and numbers (ISO 5457).</summary>
        public const double GridTextMm = 3.5;

        /// <summary>How far a centring mark reaches past the frame into the drawing area (ISO 5457).</summary>
        public const double CentringMarkReachMm = 10;

        /// <summary>The letters that name a grid reference's rows, from the top down: "ABCDEFGHJKLMNPQRSTUVWXYZ", 24 letters without I and O (ISO 5457).</summary>
        public static string GridLetters { get; } = "ABCDEFGHJKLMNPQRSTUVWXYZ";

        /// <summary>The drawing area inside the frame, from the sheet's lower left corner, x right and y up.</summary>
        /// <param name="size">The sheet.</param>
        /// <param name="marginMm">The margin from the paper's edge to the frame, in millimetres.</param>
        /// <exception cref="ArgumentNullException"><paramref name="size"/> is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">The margin is negative, not finite, too large, or leaves no room inside the sheet.</exception>
        public static Bounds Inside(SheetSize size, double marginMm)
        {
            if (size == null) throw new ArgumentNullException(nameof(size));
            Require.Length(marginMm, nameof(marginMm));
            if (2 * marginMm >= size.Height)
                throw new ArgumentOutOfRangeException(nameof(marginMm), marginMm, "The margin leaves room inside the sheet.");
            return new Bounds(marginMm, marginMm, size.Width - marginMm, size.Height - marginMm);
        }

        /// <summary>Builds the frame's layer, "sheet.frame": one thick closed polyline round <see cref="Inside"/>.</summary>
        /// <param name="size">The sheet.</param>
        /// <param name="marginMm">The margin from the paper's edge to the frame, in millimetres.</param>
        /// <exception cref="ArgumentNullException"><paramref name="size"/> is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">The margin is refused as <see cref="Inside"/> refuses it.</exception>
        public static Layer Build(SheetSize size, double marginMm)
        {
            Bounds inside = Inside(size, marginMm);
            var frame = new Polyline(default(EntityRef), new[]
            {
                new Point2(inside.MinX, inside.MinY), new Point2(inside.MaxX, inside.MinY),
                new Point2(inside.MaxX, inside.MaxY), new Point2(inside.MinX, inside.MaxY),
            }, true, new StrokeStyle(SheetRoles.Frame, LineKind.Solid, 0.5, SizeUnit.Paper));
            return new Layer("sheet.frame", SheetRoles.Frame, new Primitive[] { frame }, 0);
        }

        /// <summary>
        /// Builds the grid reference's layer, "sheet.grid" (ISO 5457): the ticks between fields across the margin, the four
        /// centring marks, then the fields' numbers along the bottom and top and their letters down the left and right.
        /// </summary>
        /// <param name="size">The sheet.</param>
        /// <param name="marginMm">The margin from the paper's edge to the frame, in millimetres; at least <see cref="GridTextMm"/>.</param>
        /// <exception cref="ArgumentNullException"><paramref name="size"/> is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">The margin is refused as <see cref="Inside"/> refuses it or is narrower than the text, or the sheet has more grid rows than <see cref="GridLetters"/>.</exception>
        public static Layer BuildGrid(SheetSize size, double marginMm)
        {
            Grid grid = GridOf(size, marginMm);
            double w = size.Width, h = size.Height, m = marginMm, cx = w / 2, cy = h / 2;
            double[] xs = grid.Xs, ys = grid.Ys;
            var primitives = new List<Primitive>();

            var thin = new StrokeStyle(SheetRoles.Grid, LineKind.Solid, 0.25, SizeUnit.Paper);
            double[] tickXs = Ticks(xs, cx);
            double[] tickYs = Ticks(ys, cy).Reverse().ToArray();
            foreach (double x in tickXs) primitives.Add(Segment(x, 0, x, m, thin));
            foreach (double x in tickXs) primitives.Add(Segment(x, h - m, x, h, thin));
            foreach (double y in tickYs) primitives.Add(Segment(0, y, m, y, thin));
            foreach (double y in tickYs) primitives.Add(Segment(w - m, y, w, y, thin));

            var thick = new StrokeStyle(SheetRoles.Frame, LineKind.Solid, 0.5, SizeUnit.Paper);
            double reach = m + CentringMarkReachMm;
            primitives.Add(Segment(cx, 0, cx, reach, thick));
            primitives.Add(Segment(cx, h, cx, h - reach, thick));
            primitives.Add(Segment(0, cy, reach, cy, thick));
            primitives.Add(Segment(w, cy, w - reach, cy, thick));

            int columns = xs.Length - 1, rows = ys.Length - 1;
            foreach (double y in new[] { m / 2, h - m / 2 })
                for (int i = 0; i < columns; i++)
                    primitives.Add(GridLabel((i + 1).ToString(CultureInfo.InvariantCulture), (xs[i] + xs[i + 1]) / 2, y));
            foreach (double x in new[] { m / 2, w - m / 2 })
                for (int j = 0; j < rows; j++)
                    primitives.Add(GridLabel(GridLetters[j].ToString(), x, (ys[rows - j] + ys[rows - j - 1]) / 2));

            return new Layer("sheet.grid", SheetRoles.Grid, primitives, 0);
        }

        /// <summary>
        /// Names the grid reference field a paper point lies in, letter first, as "F8". A point on a boundary between two
        /// fields belongs to the field to its right and the field below it; a point on the frame's right or bottom side to the last field.
        /// </summary>
        /// <param name="size">The sheet.</param>
        /// <param name="marginMm">The margin from the paper's edge to the frame, in millimetres.</param>
        /// <param name="point">The point on paper, in millimetres from the sheet's lower left corner.</param>
        /// <returns>The field's name, or null when the point lies outside <see cref="Inside"/>.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="size"/> is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">The margin or the sheet is refused as <see cref="BuildGrid"/> refuses it, or a coordinate of the point passes <see cref="Scene.MostCoordinate"/>.</exception>
        public static string GridReference(SheetSize size, double marginMm, Point2 point)
        {
            Grid grid = GridOf(size, marginMm);
            Require.Point(point, nameof(point));
            if (!Inside(size, marginMm).Contains(point)) return null;

            double[] xs = grid.Xs, ys = grid.Ys;
            int columns = xs.Length - 1, rows = ys.Length - 1;
            int column = 0;
            while (column + 1 < columns && xs[column + 1] <= point.X) column++;
            // ys runs bottom up; the row counts from the top, and a point on a boundary goes to the row below it.
            int row = 0;
            while (row + 1 < rows && ys[rows - row - 1] >= point.Y) row++;
            return GridLetters[row] + (column + 1).ToString(CultureInfo.InvariantCulture);
        }

        private sealed class Grid
        {
            public double[] Xs, Ys;
        }

        private static Grid GridOf(SheetSize size, double marginMm)
        {
            Inside(size, marginMm);
            if (marginMm < GridTextMm)
                throw new ArgumentOutOfRangeException(nameof(marginMm), marginMm, "The margin is too narrow for the grid reference's 3.5 mm text.");
            double[] ys = Boundaries(size.Height, marginMm);
            if (ys.Length - 1 > GridLetters.Length)
                throw new ArgumentOutOfRangeException(nameof(size), size.Name, "The sheet has more grid rows than letters.");
            return new Grid { Xs = Boundaries(size.Width, marginMm), Ys = ys };
        }

        // The field count along a side is 2 * round((side - 2m) / 100), ISO 5457's table for every ISO 216 size at a 10 mm margin.
        // The boundaries run from the frame, through the centre and every 50 mm from it, to the frame's far side, in ascending order.
        private static double[] Boundaries(double side, double margin)
        {
            int n = 2 * (int)Math.Round((side - 2 * margin) / (2 * GridFieldMm), MidpointRounding.AwayFromZero);
            double centre = side / 2;
            var inner = new List<double> { centre };
            for (int k = 1; k < n / 2.0; k++)
            {
                inner.Add(centre - GridFieldMm * k);
                inner.Add(centre + GridFieldMm * k);
            }
            var result = new List<double> { margin };
            result.AddRange(inner.Where(b => b > margin && b < side - margin).OrderBy(b => b));
            result.Add(side - margin);
            return result.ToArray();
        }

        private static double[] Ticks(double[] boundaries, double centre)
            => boundaries.Skip(1).Take(boundaries.Length - 2).Where(b => b != centre).ToArray();

        private static Polyline Segment(double x1, double y1, double x2, double y2, StrokeStyle stroke)
            => new Polyline(default(EntityRef), new[] { new Point2(x1, y1), new Point2(x2, y2) }, false, stroke);

        private static Label GridLabel(string text, double x, double y)
            => new Label(default(EntityRef), new Point2(x, y), text, GridTextMm, SizeUnit.Paper, LabelAlignment.Centre, 0, SheetRoles.Text);
    }
}
