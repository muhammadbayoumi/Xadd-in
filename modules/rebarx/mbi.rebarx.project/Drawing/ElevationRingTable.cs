using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;
using mbi.rebarx.core;

namespace mbi.rebarx.ui.drawing
{
    /// <summary>A single ring mark and its schedule, placed together in the elevation leader column.</summary>
    internal sealed class ElevationRingTable
    {
        private const double Height = 2.5;
        private readonly List<string[]> _rows = new List<string[]>();
        private readonly double[] _left = new double[4];

        internal ElevationRingTable(PileTypeSchedule type, ElevationRingGroup[] groups)
        {
            var first = groups[0];
            Title = "RING (" + BarLabels.Number(first.Run.Mark) + ") \u00B7 " + BarLabels.Bar(first.Zone.Bar, type.ShapeReference);
            _rows.Add(new[] { "ZONE", "QTY", "PITCH", "LAST" });
            foreach (var group in groups)
            {
                var run = group.Run;
                _rows.Add(new[] { group.Range, run.Rings.Length.ToString(System.Globalization.CultureInfo.InvariantCulture),
                                  run.First ?? "-", run.Last ?? "-" });
                // If more than one cage or mark occupies the zone, a zone number alone is ambiguous.
                if (group.Split) _rows.Add(new[] { "TOP " + ElevationScene.Level(type, run.Rings[0].At) });
            }

            var font = SheetFont.Read(out _);
            var measure = font == null ? null : SheetFont.Width(font);
            double Width(string s) => measure == null ? DetailParts.Width(s) * Height / RebarXSheet2.TextMm
                                                      : measure(s) * Height / Label.CapHeightPerEm;
            var widths = Enumerable.Range(0, 4).Select(i => _rows.Where(row => row.Length > 1).Max(row => Width(row[i]))).ToArray();
            double gap = (RebarXSheet2.CalloutRoomMm - widths.Sum()) / 3;
            if (gap < 1)
            {
                // A long fractional last gap can need the whole line. Keep each entry readable.
                var rows = _rows.Skip(1).ToArray();
                _rows.Clear();
                foreach (var row in rows)
                {
                    if (row.Length == 1) _rows.Add(row);
                    else
                    {
                        _rows.Add(new[] { "ZONE " + row[0] + "   QTY " + row[1] });
                        _rows.Add(new[] { "PITCH " + row[2] + "   LAST " + row[3] });
                    }
                }
            }
            else
            {
                for (int i = 1; i < 4; i++) _left[i] = _left[i - 1] + widths[i - 1] + gap;
            }

            _rows.Add(new[] { groups.Any(g => g.Split) ? "QTY PER RUN" : "QTY PER ZONE" });
            int total = groups.Sum(g => g.Rings.Length);
            _rows.Add(new[] { total == 1 ? "1 RING" : total + " RINGS" });
        }

        internal string Title { get; }
        internal int RowCount => 1 + _rows.Count;

        internal void Draw(List<Primitive> output, EntityRef entity, double x, double top, double across, double pitch)
        {
            Point2 At(double offset, double row) => new Point2((x + offset * across) / 1000, -(top + row * pitch) / 1000);
            void Rule(double row) => output.Add(new Polyline(entity, new[] { At(0, row), At(RebarXSheet2.CalloutRoomMm, row) }, false,
                new StrokeStyle(PileRoles.Annotation, LineKind.Solid, 0.18, SizeUnit.Paper)));
            output.Add(new Label(entity, At(0, 0), Title, Height, SizeUnit.Paper, LabelAlignment.MiddleLeft, 0, PileRoles.Annotation));
            Rule(0.5);
            for (int row = 0; row < _rows.Count; row++)
            {
                var cells = _rows[row];
                for (int col = 0; col < cells.Length; col++)
                    output.Add(new Label(entity, At(_left[col], row + 1), cells[col], Height, SizeUnit.Paper,
                        LabelAlignment.MiddleLeft, 0, PileRoles.Annotation));
                if ((row == 0 && cells.Length == 4) || row == _rows.Count - 3) Rule(row + 1.5);
            }
        }
    }
}
