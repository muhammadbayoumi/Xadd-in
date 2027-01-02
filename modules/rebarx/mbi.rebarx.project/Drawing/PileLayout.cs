using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;
using mbi.rebarx.core;

namespace mbi.rebarx.ui.drawing
{
    /// <summary>The project's plan and its setting-out table, read down each band then across.</summary>
    internal sealed partial class PileLayout
    {
        internal const string PlanId = "layout";
        private const double Row = 6.5, Gap = 8, Figure = RebarXSheet2.TextMm;
        // The plan's title and the line which sends the reader to its table take this much under the plan.
        private const double TitleStripMm = 18;
        private readonly PileInput input;
        private readonly SheetSize size;
        private readonly string version;
        private readonly Bounds room;
        private readonly string[][] cells;
        private readonly double[] widths;
        private readonly int bands, firstRows, nextRows;
        private readonly List<(PileRow Row, EntityRef Entity)> piles;
        private readonly List<Point2> places;
        private readonly Point2 origin;
        private readonly string[] types;
        private readonly Func<string, double> width;
        private readonly Viewport plan;

        internal int Count { get; }
        internal static PileLayout Fit(PileInput input, SheetSize size, string version, bool spacing = true, PileSchedule schedule = null) =>
            new PileLayout(input, size, version, spacing, schedule);

        private PileLayout(PileInput input, SheetSize size, string version, bool spacing, PileSchedule schedule)
        {
            this.input = input;
            this.size = size;
            this.version = version;
            // Keep every viewport, heading and table clear of the frame marks, including stroke widths.
            const double inset = SheetFrame.CentringMarkReachMm + 5 + 1;
            var area = RebarXSheet3.Room(size);
            room = new Bounds(area.MinX + inset, area.MinY + inset, area.MaxX - inset, area.MaxY - inset);
            piles = SitePlan.Locate(input, out var omitted, out origin, out places);
            if (piles.Count == 0) return;
            var font = SheetFont.Read(out _);
            width = font == null ? (Func<string, double>)(s => s.Length) : SheetFont.Width(font);
            var rows = piles.Select(p => p.Row).Concat(omitted.Select(p => p.Pile)).OrderBy(p => p.Row).ToArray();
            types = rows.Select(p => p.Type).Distinct(PileMarks.Comparer).OrderBy(t => t, PileMarks.Comparer).ToArray();
            string Value(double? value) => value.HasValue && !double.IsNaN(value.Value) && !double.IsInfinity(value.Value) ? ElevationScene.ThreeDecimals(value.Value) : null;
            string[] headings = { "PILE", "TYPE", "EASTING (m)", "NORTHING (m)", "CUT-OFF (m)", "TOE (m)", "DIA. (mm)" };
            var data = rows.Select(p => new[] { p.Mark, p.Type, Value(p.X), Value(p.Y), Value(p.CutOff), Value(p.Toe),
                Diameter(p.Type)?.ToString("0.###", CultureInfo.InvariantCulture) }).ToArray();
            var columns = Enumerable.Range(0, headings.Length).Where(i => i == 0 || data.Any(r => !string.IsNullOrWhiteSpace(r[i]))).ToArray();
            cells = new[] { headings }.Concat(data).Select(r => columns.Select(i => r[i] ?? "\u2014").ToArray()).ToArray();
            widths = columns.Select((c, i) => Math.Ceiling(cells.Max(r => Mm(r[i])) + 2 * SheetTable.CellPaddingMm)).ToArray();
            bands = Math.Max(1, Math.Min(rows.Length, (int)((room.Width + Gap) / (widths.Sum() + Gap))));
            int lines = (rows.Length + bands - 1) / bands;
            nextRows = (int)((room.Height - 26) / Row) - 1;
            firstRows = Math.Min(lines, Math.Max(1, (int)((room.Height * 0.30 - 12) / Row) - 1));
            Viewport FitPlan(int rowsOnFirst, double cap, out List<PileRow> lost)
            {
                double bottom = TitleStripMm + (rowsOnFirst == 0 ? 0 : (rowsOnFirst + 1) * Row + 24);
                return PileLayoutPlan.Draw(piles, places, origin, Diameter, Pattern, types.Length, Mm,
                    new Bounds(room.MinX, room.MinY + bottom, room.MaxX, room.MaxY), version, spacing, cap, out lost);
            }
            plan = FitPlan(firstRows, Figure, out var hidden);
            // A larger scale alone cannot win if the shared page already labels every pile.
            if (hidden.Count > 0)
            {
                var full = FitPlan(0, Figure, out var lost);
                if (lost.Count < hidden.Count || (lost.Count == hidden.Count && full.Transform.Scale > plan.Transform.Scale))
                {
                    firstRows = 0;
                    plan = full;
                    hidden = lost;
                }
                if (hidden.Count > 0) plan = FitPlan(firstRows, 2.5, out hidden);
            }
            Count = 1 + (lines - firstRows + nextRows - 1) / nextRows;
            Check(omitted, hidden, schedule);
        }

        private double Mm(string text) => width(text) * Figure / Label.CapHeightPerEm;
        private double? Diameter(string type)
        {
            double? value = input.Project.Types.FirstOrDefault(t => PileMarks.Comparer.Equals(t.Mark, type))?.Diameter;
            return value > 0 && value < Scene.MostCoordinate ? value : null;
        }
        private int Pattern(string type) => Array.FindIndex(types, t => PileMarks.Comparer.Equals(type, t));
        private static string N(int n) => n.ToString(CultureInfo.InvariantCulture);
        private string Scale => "1:" + plan.Transform.Ratio.ToString(CultureInfo.InvariantCulture);

        internal List<string> Notes()
        {
            var notes = new List<string> { "ALL DIMENSIONS ARE IN mm AND LEVELS IN m. DO NOT SCALE.",
                "EASTINGS AND NORTHINGS ARE IN m AT PILE CENTRES." };
            string grid = input.SettingText(PileTables.CoordinateGrid);
            if (!string.IsNullOrWhiteSpace(grid)) notes.Add("COORDINATE SYSTEM: " + grid);
            return notes;
        }

        internal Sheet Draw(int number, int total, Action<SheetColumnLayout> column = null, Action<IReadOnlyList<string>> leftOut = null)
        {
            bool first = number == 1;
            var title = new RebarXSheet2.SheetTitle(first ? "PILE LAYOUT PLAN" : "PILE COORDINATES", number, this);
            var notes = Notes();
            var paper = RebarXSheet2.Paper(null, title, RebarXSheets.TitleOf(input), notes, input.Parties, input.Revisions,
                input.References, null, total, version, size, width, Array.Empty<Scene>(), leftOut ?? (_ => { }), column);
            var layers = paper.Layers.ToList();
            var views = new List<Viewport>();
            if (first) views.Add(plan);
            int start = first ? 0 : (firstRows + (number - 2) * nextRows) * bands;
            int length = Math.Min(cells.Length - 1 - start, bands * (first ? firstRows : nextRows));
            int height = (length + bands - 1) / bands;
            double top = first ? room.MinY + (height + 1) * Row : room.Centre.Y + (height + 1) * Row / 2;
            string range = N(start + 1) + " TO " + N(start + length) + " OF " + N(cells.Length - 1);
            var words = new List<Primitive>();
            if (length > 0) words.Add(Text(room.Centre.X, top + 9, "PILE COORDINATES   /   " + range +
                (number < Count ? "   /   CONTINUED ON SHEET " + N(number + 1) : "")));
            if (first)
            {
                // Under the drawing, as on every other sheet: below its lowest figure, wherever the scale leaves that.
                double under = plan.Transform.ToPaper(new Point2(plan.Scene.Extents.MinX, plan.Scene.Extents.MinY)).Y - 12;
                words.Add(Text(room.Centre.X, under, title.Shows + "   SCALE " + Scale, RebarXSheet2.TitleMm));
                if (length == 0) words.Add(Text(room.Centre.X, under - 9, "PILE COORDINATES: SEE SHEET" +
                    (Count == 2 ? " 2" : "S 2\u2013" + N(Count))));
            }
            layers.Add(new Layer("layout.title", SheetRoles.Text, words, 0));
            double stride = widths.Sum() + Gap;
            double left = room.Centre.X - (bands * stride - Gap) / 2;
            for (int b = 0; b * height < length; b++)
            {
                var rows = new[] { cells[0] }.Concat(cells.Skip(1 + start + b * height).Take(Math.Min(height, length - b * height)));
                layers.Add(SheetTable.Build("layout.table." + N(b), new Point2(left + b * stride, top),
                    rows.Select(r => new SheetTableRow(Row, r.Select((s, i) => new SheetCell(widths[i], s, LabelAlignment.Centre)).ToArray())).ToArray(), Figure));
            }
            views.Add(Viewport.PaperSpace(RebarXSheet2.PaperId, new Scene(default, layers, 1, version), size));
            return RebarXPrint.Sheet(size, views);
        }

        private static Label Text(double x, double y, string text, double cap = Figure) =>
            new Label(default, new Point2(x, y), text, cap, SizeUnit.Paper, LabelAlignment.Centre, 0, SheetRoles.Text);

        private double KeyHeight => 20 + types.Length * 13;
        private double CompactHeight => 15 + types.Length * 10;

        // Keep north in the column on smaller paper, ahead of optional lists if space is tight.
        internal void PlaceKey(List<SheetColumnBox> boxes, double height)
        {
            boxes.RemoveAll(b => b.Id == "keyplan");
            var key = new SheetColumnBox("keyplan", "PILE TYPES", KeyHeight);
            if (boxes.Sum(b => b.Height) + KeyHeight > height)
                key = new SheetColumnBox("keyplan", "PILE TYPES", CompactHeight);
            int index = boxes.Count;
            while (index > 1 && boxes.Take(index).Sum(b => b.Height) + key.Height > height) index--;
            if (boxes[0].Height + key.Height > height)
                key = new SheetColumnBox("keyplan", "NORTH", 24);
            boxes.Insert(index, key);
        }

        internal IReadOnlyList<Primitive> Key(Bounds box)
        {
            var parts = new List<Primitive> { new Symbol(default, SymbolKind.NorthArrow,
                new Point2(box.MaxX - 18, box.Centre.Y), 9 * 96 / 25.4) };
            if (box.Height < CompactHeight - 1e-6) return parts;
            bool compact = box.Height < KeyHeight - 1e-6;
            void Cell(double x, double y, string text) => parts.Add(new Label(default, new Point2(box.MinX + x, y),
                text, Figure, SizeUnit.Paper, LabelAlignment.MiddleLeft, 0, SheetRoles.Text));
            for (int i = 0; i < types.Length; i++)
            {
                double y = box.MaxY - (compact ? 10 + i * 10 : 14 + i * 13);
                PileLayoutPlan.Circle(parts, default, new Point2(box.MinX + 14, y), compact ? 4 : 5, Pattern(types[i]) % PileLayoutPlan.Patterns);
                Cell(26, y, string.IsNullOrWhiteSpace(types[i]) ? "\u2014" : types[i]);
                Cell(55, y, Diameter(types[i])?.ToString(CultureInfo.InvariantCulture) is string dia ? dia + " mm" : "\u2014");
                Cell(92, y, N(piles.Count(p => PileMarks.Comparer.Equals(p.Row.Type, types[i]))) + " PILES");
            }
            double total = box.MinY + (compact ? 5 : 7);
            Cell(26, total, "TOTAL");
            Cell(92, total, N(piles.Count) + " PILES");
            return parts;
        }

        internal IReadOnlyList<Primitive> Title(Bounds box, RebarXSheet2.SheetTitle heading, int total, Func<string, double> measure)
        {
            var title = RebarXSheets.TitleOf(input);
            var latest = input.Revisions.LastOrDefault();
            return SheetBlockContent.IsoTitleBlock(box, title.PrintedOwner(s => SheetFont.Fits(s, measure, 2)), title.DocumentType,
                heading.Shows, N(cells.Length - 1) + " PILES", title.DrawnBy, title.CheckedBy, title.ApprovedBy,
                heading.Number == 1 ? Scale : "NTS", size.Name, "mm / m", N(heading.Number) + " OF " + N(total),
                title.DrawingNumber("LAYOUT", heading.Number, latest?.Rev), latest?.Rev, latest?.Date, measure);
        }
    }
}
