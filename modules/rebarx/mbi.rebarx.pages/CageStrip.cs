using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.rebarx.ui.drawing;
using mbi.window.core;
using mbi.window.pages;
using static mbi.rebarx.pages.GuideLines;

namespace mbi.rebarx.pages
{
    internal static class CageStrip
    {
        // v26's 96 pixel heading column and 6 pixel gaps. The viewBox shrinks as a whole.
        private const int Left = 96, Right = 474, Height = 112;
        private const string Gap = "color.destructive-600";

        internal static TableSketch Of(RebarXRead read, string mark, NumberFormatInfo numbers)
        {
            if (read == null || mark == null) return null;
            var project = read.Input.Project;
            bool Chosen(string type) => PileMarks.Comparer.Equals(PileMarks.Normalize(type), mark);
            double length = project.Types.FirstOrDefault(t => Chosen(t.Mark))?.CageLength ?? 0;
            if (!(length > 0) || double.IsInfinity(length)) return null;

            // Input holds the same spans as From–to, including valid rows of a stopped schedule.
            PileZoneRow[] Rows(IEnumerable<PileZoneRow> rows) => rows.Where(z =>
                Chosen(z.Type) && z.To > z.From && !double.IsInfinity(z.To)).OrderBy(z => z.From).ToArray();
            var tracks = new[]
            {
                (Table: PileTables.Longitudinal, Role: "color.tertiary-foreground", Rows: Rows(project.Longitudinal)),
                (Table: PileTables.Spiral, Role: "color.primary", Rows: Rows(project.Spiral)),
                (Table: PileTables.Rings, Role: "color.info", Rows: Rows(project.Rings))
            };
            var zones = tracks.SelectMany(t => t.Rows).ToList();
            if (zones.Count == 0) return null;
            double end = Math.Max(length, zones.Max(z => z.To));
            double X(double mm) => Left + (Right - Left) * (mm / end);
            string Mm(double mm) => mm.ToString("#,##0.###", numbers);
            string Metres(double mm) => (mm / 1000).ToString("0.00#", numbers);
            var font = SheetFont.Read(out _);
            Func<string, double> width = font == null ? text => text.Length : SheetFont.Width(font);
            var shapes = new List<Primitive>();
            var links = new Dictionary<EntityRef, PageSelection>();
            var says = new List<string> { mark + ", cage length " + Mm(length) + " mm. The same rows are in the tables below" };

            shapes.Add(Text(0, 102, "Depth (m)"));
            shapes.Add(Text(Left, 102, "0"));
            double previous = 0;
            double lastStart = Right - 12 * width(Metres(end));
            foreach (double tick in zones.Select(z => z.To).Concat(new[] { length }).Distinct().OrderBy(t => t))
            {
                if (tick == end || tick - previous < end * .15 || end - tick < end * .15) continue;
                if (X(tick) + 6 * width(Metres(tick)) + 6 > lastStart) continue;
                shapes.Add(Words(X(tick), 102, Metres(tick), LabelAlignment.Centre));
                previous = tick;
            }
            shapes.Add(Words(Right, 102, Metres(end), LabelAlignment.MiddleRight));
            shapes.Add(Line(Left, 90, Right, 90, Light));

            var reference = project.Preferences.BarShapeReference;
            bool canLabel = Enum.IsDefined(typeof(BarShapeReference), reference);
            int y = 62;
            foreach (var track in tracks)
            {
                string caption = RebarXPages.CaptionOf(track.Table);
                shapes.Add(new Polygon(default, Corners(0, 10, y + 7, 10), null, track.Role, null, FillPattern.Opaque));
                shapes.Add(Text(16, y + 12, caption));
                says.Add(caption);
                var stroke = new StrokeStyle("color.background", LineKind.Solid, 1, SizeUnit.Device);
                foreach (var zone in track.Rows)
                {
                    double x = X(zone.From), right = X(zone.To);
                    // A composite row key contains a separator that XML cannot represent.
                    var row = read.Input.Tables[track.Table].Rows[zone.Row];
                    var entity = new EntityRef("part", links.Count.ToString(CultureInfo.InvariantCulture));
                    links.Add(entity, new PageSelection(track.Table, row.Key, row.SheetRow,
                        RebarXTables.HeaderOf(track.Table, RebarXTables.Length)));
                    shapes.Add(new Polygon(entity, Corners(x, right, y), null, track.Role, stroke));
                    string label = canLabel ? LabelOf(zone, reference) : "";
                    if (label.Length > 0 && 12 * width(label) + 12 <= right - x)
                        shapes.Add(Words((x + right) / 2, y + 12, label, LabelAlignment.Centre));
                    says.Add((Mm(zone.From) + "–" + Mm(zone.To) + " mm " + label).TrimEnd());
                }
                double covered = track.Rows.Select(z => z.To).DefaultIfEmpty().Max();
                if (covered < length)
                {
                    shapes.Add(new Polygon(default, Corners(X(covered), X(length), y), null, Gap,
                        new StrokeStyle(Gap, LineKind.Solid, 1, SizeUnit.Device), FillPattern.Hatch45));
                    says.Add(Mm(length - covered) + " mm uncovered");
                }
                y -= 30;
            }
            var scene = new Scene(default, new[] { new Layer("depth", Light.Role, shapes, 0) }, 1, mark);
            return new TableSketch(RebarXTabs.DrawingId, "Zones by depth", string.Join(", ", says),
                scene, 480, Height, RebarXPrint.Palette, links);
        }

        private static Point2[] Corners(double x, double right, int y, int height = 24) => new[]
        {
            new Point2(x, y), new Point2(right, y), new Point2(right, y + height), new Point2(x, y + height)
        };

        private static Label Words(double x, double y, string text, LabelAlignment alignment) =>
            new Label(default, new Point2(x, y), text, 12 * Label.CapHeightPerEm, SizeUnit.Device, alignment, 0, Light.Role);

        private static string LabelOf(PileZoneRow zone, BarShapeReference reference)
        {
            if (!(zone.Bar > 0)) return "";
            if (zone is LongitudinalZoneRow bars) return bars.Count > 0 ? BarLabels.Zone(bars, reference) : "";
            double step = zone is SpiralZoneRow spiral ? spiral.Pitch : ((RingZoneRow)zone).Spacing;
            return step > 0 ? BarLabels.Bar(zone.Bar, reference) + " @" + step.ToString(CultureInfo.InvariantCulture) : "";
        }
    }
}
