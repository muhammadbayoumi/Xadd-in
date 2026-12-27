using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.drawing;
using mbi.rebarx.core;
using mbi.rebarx.ui.results;
using static mbi.platform.drawing.LabelAlignment;

namespace mbi.rebarx.ui.drawing
{
    /// <summary>Option A of #788 in paper millimetres. Layout distances below are before enlargement.</summary>
    internal static class ScheduleScene
    {
        private const double Width = 211, Row = 12, Title = 9, Heading = 15, Note = 5, MassRow = 6.5;
        private static readonly int[] Columns = { 16, 14, 15, 18, 15, 62, 19, 22, 30 };
        private static readonly StrokeStyle Ink = new StrokeStyle(SheetRoles.Text, LineKind.Solid, 0.5, SizeUnit.Paper);
        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        private static double NotesTop(PileTypeSchedule type) => Title + Heading + Row * type.Bars.Count + 2;
        private static double NotesEnd(PileTypeSchedule type) => NotesTop(type) + Note * (type.Blocked.Count == 0 ? 2 : 3);

        internal static double Factor(PileTypeSchedule type, Bounds room)
        {
            double height = NotesEnd(type) + (type.Bars.Count == 0 ? 0 : 4 + Title + 3 * MassRow);
            return Math.Min((room.Width - 28) / Width, (room.Height - 28) / height);
        }

        private static string Kg(double? value) => value?.ToString("0.0", Invariant) ?? "-";
        private static string Piles(int count) => count.ToString(Invariant) + (count == 1 ? " PILE" : " PILES");

        internal static IReadOnlyList<Layer> Layers(PileTypeSchedule type, Bounds room)
        {
            double f = Factor(type, room), left = room.Centre.X - Width * f / 2, top = room.MaxY - 14;
            double size = 3.5 * f * Label.CapHeightPerEm;
            Point2 At(double x, double down) => new Point2(left + x * f, top - down * f);
            var ink = new List<Primitive>();
            void Write(string text, double down, bool title = false) =>
                ink.Add(new Label(default, At(0, down), text, title ? 5 * f * Label.CapHeightPerEm : size,
                                  SizeUnit.Paper, MiddleLeft, 0, SheetRoles.Text));

            Write("BAR SCHEDULE \u00B7 PILE TYPE " + type.Mark + (type.PilesKnown() ? " \u00B7 " + Piles(type.Piles) : ""), Title / 2, true);
            SheetTableRow Line(double height, params string[] cells) => new SheetTableRow(height * f,
                cells.Select((text, i) => new SheetCell(Columns[i] * f, text, Centre)).ToArray());
            var rows = new List<SheetTableRow>
            {
                Line(Heading, "BAR\nMARK", "TYPE\nAND\nSIZE", "NO. IN\nEACH", "LENGTH\nmm", "SHAPE\nCODE",
                     "SHAPE AND ITS\nDIMENSIONS", "MASS OF\nONE BAR\nkg", "BARS' MASS\nIN EACH\nkg", "REMARK")
            };
            double middle = Title + Heading + Row / 2;
            int sketchLeft = Columns.Take(5).Sum();
            foreach (var bar in type.Bars)
            {
                rows.Add(Line(Row, bar.Mark, BbsSchedule.Size(bar.Bar, bar.ShapeReference), bar.PerPile.ToString(Invariant),
                    bar.Length.ToString(Invariant), bar.ShapeCode, "", BbsMasses.BarKg(bar).ToString("0.00", Invariant),
                    Kg(BbsMasses.BarsKgPerPile(bar)), ""));
                Sketch(ink, bar, At(sketchLeft, middle), f, size);
                middle += Row;
            }

            double notes = NotesTop(type) + Note / 2;
            Write("LENGTHS AND DIMENSIONS IN mm; MASSES IN kg.", notes);
            Write("\u00D8 OUTSIDE DIAMETER, @ PITCH (SHAPE 77), T TURNS (SHAPE 77), LAP (SHAPE 75).", notes + Note);
            if (type.Blocked.Count != 0)
            {
                var roles = type.Blocked.Select(r => r == BarRole.Ring ? "RINGS" : r.ToString().ToUpperInvariant());
                Write("NOT IN THIS SCHEDULE: " + string.Join(", ", roles) + ". SEE THE WARNINGS.", notes + 2 * Note);
            }

            var layers = new List<Layer> { SheetTable.Build("schedule.bars", At(0, Title), rows, size) };
            if (type.Bars.Count != 0)
            {
                double start = NotesEnd(type) + 4;
                Write("SUMMARY", start + Title / 2, true);
                layers.Add(Summary(type, At(0, start + Title), f, size));
            }
            layers.Add(new Layer("schedule.ink", SheetRoles.Text, ink, 0));
            return layers;
        }

        private static Layer Summary(PileTypeSchedule type, Point2 start, double f, double size)
        {
            var summary = BbsMasses.SummaryOf(type);
            double width = Width * f / (summary.Sizes.Count + 3);
            var columns = summary.Sizes.Concat(new[] { summary.Total });
            SheetTableRow Line(string name, Func<BbsSummaryMass, string> value, LabelAlignment alignment)
            {
                var cells = new List<SheetCell> { new SheetCell(2 * width, name, MiddleLeft) };
                cells.AddRange(columns.Select(m => new SheetCell(width, value(m), alignment)));
                return new SheetTableRow(MassRow * f, cells);
            }
            string total = type.Blocked.Count == 0 ? "TOTAL" : "TOTAL WRITTEN";
            bool counted = type.Piles > 0;
            var table = SheetTable.Build("schedule.summary", start, new[]
            {
                Line("TYPE AND SIZE", m => m.Size ?? total, Centre),
                Line("PER PILE, kg", m => Kg(m.KgPerPile), MiddleRight),
                Line((counted ? Piles(type.Piles) : "ALL PILES") + ", kg", m => counted ? Kg(m.Kg) : "-", MiddleRight)
            }, size);

            // Undo SheetTable's fixed padding for flush names and rev 4's 2 mm inset for masses.
            var parts = new List<Primitive>();
            foreach (var part in table.Primitives)
            {
                if (part is Label label && label.Alignment != Centre)
                {
                    double x = label.Alignment == MiddleLeft ? start.X : label.Anchor.X + SheetTable.CellPaddingMm - 2 * f;
                    parts.Add(new Label(default, new Point2(x, label.Anchor.Y), label.Text, size, SizeUnit.Paper, label.Alignment, 0, SheetRoles.Text));
                }
                else parts.Add(part);
            }
            return new Layer(table.Id, table.Role, parts, table.HitPriority);
        }

        private static void Sketch(List<Primitive> ink, ScheduleBar bar, Point2 origin, double f, double size)
        {
            Point2 At(double x, double up) => new Point2(origin.X + x * f, origin.Y + up * f);
            void Mark(double x, double up, string text, LabelAlignment align) =>
                ink.Add(new Label(default, At(x, up), text, size, SizeUnit.Paper, align, 0, SheetRoles.Text));
            string a = bar.A?.ToString("0", Invariant), b = bar.B?.ToString("0", Invariant);
            switch (bar.ShapeCode)
            {
                case "00":
                    ink.Add(new Polyline(default, new[] { At(5, -2.2), At(57, -2.2) }, false, Ink));
                    Mark(31, 1.7, a, Centre);
                    break;
                case "77":
                    var turns = Enumerable.Range(0, 9).Select(i => At(19 + i * 2.25, i % 2 == 0 ? -3.6 : 3.6));
                    ink.Add(new Polyline(default, turns.ToArray(), false, Ink));
                    Mark(17.5, 0, "\u00D8" + a, MiddleRight);
                    Mark(38.5, 2.4, "@" + b, MiddleLeft);
                    Mark(38.5, -2.4, bar.C.Value.ToString("0.00", Invariant) + " T", MiddleLeft);
                    break;
                case "75":
                    ink.Add(new Arc(default, At(27, -0.4), 3.6 * f, 0, 2 * Math.PI, Ink));
                    ink.Add(new Polyline(default, new[] { At(26.5, 4.1), At(30.5, 4.1) }, false, Ink));
                    Mark(21.9, -0.3, "\u00D8" + a, MiddleRight);
                    Mark(32.1, -0.3, "LAP " + b, MiddleLeft);
                    break;
                default: throw new InvalidOperationException("Unknown bar shape " + bar.ShapeCode);
            }
        }
    }
}
