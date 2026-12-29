using System;
using System.Linq;
using mbi.platform.editing;
using System.Collections.Generic;
using mbi.platform.drawing;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.window.pages;
using static mbi.rebarx.pages.GuideLines;

namespace mbi.rebarx.pages
{
    internal static class ZoneGuide
    {
        internal static GuideSketch[] Of(TableSchema schema, GuideRow guide, TableSnapshot table, RowSnapshot row)
        {
            bool bars = schema == RebarXTables.LongitudinalZones;
            bool spiral = schema == RebarXTables.SpiralZones;
            string mark = guide.Value(PileTables.Type);
            string title = bars ? "Longitudinal" : spiral ? "Spiral" : "Ring";
            var stroke = new StrokeStyle(bars ? "drawing.bar" : spiral ? "drawing.spiral" : "drawing.ring",
                LineKind.Solid, 1, SizeUnit.Device);
            var cage = new List<Primitive>();
            var zones = row == null ? new List<RowSnapshot>() : table.Rows.Where(r => CageZones.Matches(r["Type"], mark))
                .OrderBy(r => r["No."].Kind == CellKind.Number ? r["No."].Number : double.MaxValue).ToList();
            int index = zones.IndexOf(row);
            int below = index >= 0 && index + 1 < zones.Count ? 1 : 0;
            int above = index > 0 ? 1 : 0;
            int y = 10 + below * 90;
            for (int offset = -above; offset <= below; offset++)
            {
                int foot = y - offset * 90;
                var pen = offset == 0 ? stroke : Light;
                var zone = offset == 0 ? guide : new GuideRow(schema.TableId, zones[index + offset],
                    System.Globalization.NumberFormatInfo.CurrentInfo, table.Problems);
                cage.Add(Text(3, foot + 45, zone.Name(RebarXTables.Zone, 48)));
                cage.Add(Line(52, foot, 110, foot, Light));
                if (offset == -above) cage.Add(Line(52, foot + 90, 110, foot + 90, Light));
                for (int i = 0; i < 5; i++)
                {
                    int left = 57 + i * 12;
                    int h = foot + i * 18;
                    if (bars) cage.Add(Line(left, foot + 3, left, foot + 87, pen));
                    else if (spiral)
                    {
                        cage.Add(Line(57, h, 105, h + 9, pen));
                        cage.Add(Line(105, h + 9, 57, h + 18, pen));
                    }
                    else cage.Add(Line(57, h + 9, 105, h + 9, pen));
                }
            }
            Dimension(cage, 118, y, y + 90);
            cage.Add(Text(130, y + (bars ? 45 : 74), guide.Name(RebarXTables.Length, 116)));
            if (bars) cage.Add(Text(130, y + 14, guide.Name(PileTables.RaiseLapBy, 116)));      // at the zone's end, where the lap is
            if (!bars)
            {
                Dimension(cage, 47, y + 9, y + 27);
                cage.Add(Text(130, y + 45, guide.Name(PileTables.Bar)));
                cage.Add(Text(130, y + 18, guide.Name(spiral ? PileTables.Pitch : PileTables.Spacing, 116)));
            }
            var elevation = guide.Sketch(title + " zones down the cage", cage, mark, 110 + (above + below) * 90);
            if (!bars) return new[] { elevation };

            var section = new List<Primitive>
            {
                Circle(66, 71, 52, Dash), Text(133, 113, guide.Name(PileTables.Count)),
                Text(133, 71, guide.Name(PileTables.Bar)), Text(133, 29, guide.Name(PileTables.BarsPerBundle, 113))
            };
            double? bundle = guide.Number(PileTables.BarsPerBundle);
            int size = bundle == 3 ? 3 : bundle == 2 ? 2 : 1;
            for (int i = 0; i < 8; i++)
            for (int j = 0; j < size; j++)
            {
                double angle = i * Math.PI / 4 + (j - (size - 1) / 2.0) * 0.16;
                section.Add(Circle(66 + 52 * Math.Cos(angle), 71 + 52 * Math.Sin(angle), 3, stroke));
            }
            return new[] { elevation, guide.Sketch("Section", section, null, 142) };
        }
    }
}
