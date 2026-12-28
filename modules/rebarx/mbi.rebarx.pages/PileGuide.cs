using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.drawing;
using mbi.platform.editing;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.rebarx.ui.drawing;
using mbi.window.pages;
using static mbi.rebarx.pages.GuideLines;

namespace mbi.rebarx.pages
{
    internal static class PileGuide
    {
        internal static GuideSketch[] Of(RowSnapshot row, NumberFormatInfo numbers, IReadOnlyList<TableProblem> problems)
        {
            var font = SheetFont.Read(out _);
            Func<string, double> width = font == null ? text => text.Length : SheetFont.Width(font);
            ColumnSpec Column(string id) => RebarXTables.Spec(PileTables.Piles, id);
            CellValue Cell(string id) => row == null ? CellValue.Empty : row[Column(id).Header];
            double? Number(string id)
            {
                var cell = Cell(id);
                return cell.Kind == CellKind.Number && !double.IsNaN(cell.Number) && !double.IsInfinity(cell.Number)
                    ? cell.Number : (double?)null;
            }

            string Value(string id)
            {
                var cell = Cell(id);
                var column = Column(id);
                // The reader replaces a non-finite number with an empty cell and records why.
                if (cell.IsBlank) return problems != null && problems.Any(p => p.Kind == TableProblemKind.UnsupportedValue
                    && p.SheetRow == row.SheetRow && StringComparer.OrdinalIgnoreCase.Equals(p.Header, column.Header))
                    ? RebarXResults.DashText : "";
                if (column.Type == ColumnType.Number)
                    return RebarXDetails.Format(Number(id), numbers, column.NumberFormat, " " + column.Unit);
                return cell.Kind == CellKind.Text || Number(id).HasValue ? PileInput.Mark(cell) : RebarXResults.DashText;
            }

            string Name(string id, int room)
            {
                string value = Value(id);
                return Fit(Column(id).Header + (value.Length == 0 ? "" : " " + value), room, width);
            }

            string mark = Value(PileTables.Pile);
            GuideSketch Sketch(string title, List<Primitive> shapes)
            {
                string caption = Fit(title + (mark.Length == 0 ? "" : " · " + mark), 220, width);
                string says = string.Join(", ", shapes.OfType<Label>().Select(l => l.Text));
                var layer = new Layer(title, Light.Role, shapes, 0);
                return new GuideSketch(caption, says, new Scene(default, new[] { layer }, 1, title), 248, 170);
            }

            var plan = new List<Primitive>();
            Axis(plan, 10, 24, 10, 158);
            Axis(plan, 10, 24, 237, 24);
            plan.Add(Text(21, 155, "N"));
            plan.Add(Text(225, 10, "E"));
            plan.Add(Line(10, 96, 144, 96, Dash));
            plan.Add(Line(144, 24, 144, 96, Dash));
            plan.Add(new Arc(default, new Point2(144, 96), 16, 0, 2 * Math.PI, Strong));
            // The name and the value stand apart: a grid coordinate of seven digits has no room beside its name.
            plan.Add(Text(17, 107, Column(PileTables.Y).Header));
            string north = Fit(Value(PileTables.Y), 108, width);
            if (north.Length > 0) plan.Add(Text(17, 84, north));
            plan.Add(Text(80, 10, Name(PileTables.X, 138)));
            plan.Add(Text(167, 106, Name(PileTables.Pile, 77)));
            plan.Add(Text(167, 86, Name(PileTables.Type, 77)));

            // Null is the datum. OrderByDescending is stable, including when a level is zero.
            var levels = new List<string> { null, PileTables.CutOff, PileTables.Toe };
            if (!RebarXTables.IsLeftOut(PileTables.Piles, PileTables.Platform)) levels.Insert(0, PileTables.Platform);
            // A pile has seldom a platform: where it is blank, its line stays at the top.
            if (Number(PileTables.Toe) < Number(PileTables.CutOff))
                levels = levels.OrderByDescending(id => id == null ? 0 : Number(id) ?? double.MaxValue).ToList();

            // The toe takes the room that is left, so that the shaft reads as a pile.
            const double top = 138, foot = 18, step = 30;
            double Y(string id)
            {
                int at = levels.IndexOf(id), toe = levels.IndexOf(PileTables.Toe);
                return at < toe ? top - at * step : foot + (levels.Count - 1 - at) * step;
            }

            var section = new List<Primitive>();
            foreach (var id in levels)
            {
                bool datum = id == null;
                Level(section, 5, Y(id), datum ? 238 : 160, datum ? "±0.00 datum" : Name(id, 118), datum ? Dash : Light);
            }
            double head = Y(PileTables.CutOff);
            section.Add(Block(160, Y(PileTables.Toe), 182, head, Strong));
            section.Add(Block(128, head, 214, head + 24, Dash));
            section.Add(Text(136, head + 12, Name(PileTables.Cap, 71)));
            return new[] { Sketch("Plan", plan), Sketch("Section", section) };
        }

        private static string Fit(string text, int room, Func<string, double> width)
        {
            if (12 * width(text) <= room) return text;
            var elements = StringInfo.GetTextElementEnumerator(text);
            string prefix = "";
            while (elements.MoveNext())
            {
                string next = prefix + elements.GetTextElement();
                if (12 * width(next + "…") > room) break;
                prefix = next;
            }
            return prefix + "…";
        }
    }

    internal static class GuideLines
    {
        internal static readonly StrokeStyle Light = new StrokeStyle("drawing.structure", LineKind.Solid, 1, SizeUnit.Device);
        internal static readonly StrokeStyle Dash = new StrokeStyle(Light.Role, LineKind.Dashed, 1, SizeUnit.Device);
        internal static readonly StrokeStyle Strong = new StrokeStyle("drawing.section-cut", LineKind.Solid, 1, SizeUnit.Device);

        internal static Label Text(double x, double y, string text) =>
            new Label(default, new Point2(x, y), text, 12 * Label.CapHeightPerEm, SizeUnit.Device, LabelAlignment.MiddleLeft, 0, Light.Role);

        internal static Polyline Line(double x, double y, double endX, double endY, StrokeStyle stroke) =>
            new Polyline(default, new[] { new Point2(x, y), new Point2(endX, endY) }, false, stroke);

        internal static void Axis(List<Primitive> shapes, double x, double y, double endX, double endY)
        {
            shapes.Add(Line(x, y, endX, endY, Light));
            foreach (int side in new[] { -4, 4 })
                shapes.Add(Line(endX, endY, endX + (x == endX ? side : -10), endY + (y == endY ? side : -10), Light));
        }

        internal static void Level(List<Primitive> shapes, double x, double y, double end, string label, StrokeStyle stroke)
        {
            shapes.Add(Line(x, y, end, y, stroke));
            shapes.Add(Text(x, y + 12, label));
        }

        internal static Polyline Block(double x, double y, double right, double top, StrokeStyle stroke) =>
            new Polyline(default, new[] { new Point2(x, y), new Point2(right, y), new Point2(right, top), new Point2(x, top) }, true, stroke);
    }
}
