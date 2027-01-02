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
        private readonly IReadOnlyDictionary<string, int> counts;
        private readonly List<PileRow> shortened = new List<PileRow>();
        private static string PileCount(int count) => N(count) + (count == 1 ? " PILE" : " PILES");
        private string DiameterText(string type) => Diameter(type)?.ToString("0.###", CultureInfo.InvariantCulture);
        internal static bool Typed(PileRow row) => row.X.HasValue || row.Y.HasValue;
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
            if (piles.Count == 0)
            {
                if (omitted.Any(p => Typed(p.Pile))) Check(omitted, null, schedule);
                return;
            }
            var font = SheetFont.Read(out _);
            width = font == null ? (Func<string, double>)(s => s.Length) : SheetFont.Width(font);
            var rows = piles.Select(p => p.Row).Concat(omitted.Select(p => p.Pile)).OrderBy(p => p.Row).ToArray();
            counts = PileMarks.CountByType(rows.Select(p => p.Type));
            types = counts.Keys.OrderBy(t => t, PileMarks.Comparer).ToArray();
            string Value(double? value) => value.HasValue && !double.IsNaN(value.Value) && !double.IsInfinity(value.Value) ? ElevationScene.ThreeDecimals(value.Value) : null;
            string[] headings = { "PILE", "TYPE", "EASTING (m)", "NORTHING (m)", "CUT-OFF (m)", "TOE (m)", "DIA. (mm)" };
            var data = rows.Select(p => new[] { p.Mark, PileMarks.Normalize(p.Type), Value(p.X), Value(p.Y), Value(p.CutOff), Value(p.Toe),
                DiameterText(p.Type) }).ToArray();
            var columns = Enumerable.Range(0, headings.Length).Where(i => data.Any(r => !string.IsNullOrWhiteSpace(r[i]))).ToArray();
            cells = new[] { headings }.Concat(data).Select(r => columns.Select(i => string.IsNullOrWhiteSpace(r[i]) ? "\u2014" : r[i]).ToArray()).ToArray();
            widths = columns.Select((c, i) => Math.Ceiling(cells.Max(r => Mm(r[i])) + 2 * SheetTable.CellPaddingMm)).ToArray();
            FitNames(columns, rows);
            bands = Math.Max(1, Math.Min(rows.Length, (int)((room.Width + Gap) / (widths.Sum() + Gap))));
            int lines = (rows.Length + bands - 1) / bands;
            nextRows = (int)((room.Height - 26) / Row) - 1;
            // Keep the page budget of the shared sheet. Reserve only the rows that cannot
            // go on its continuations, then give unused height at the chosen scale back to the table.
            int shared = Math.Min(lines, Math.Max(1, (int)((room.Height * 0.30 - 12) / Row) - 1));
            int continuations = (lines - shared + nextRows - 1) / nextRows;
            int minimum = Math.Max(0, lines - continuations * nextRows);
            int selected = minimum;
            double Table(int n) => n == 0 ? 0 : (n + 1) * Row + 24;
            Bounds View(int n) => new Bounds(room.MinX, room.MinY + TitleStripMm + Table(n), room.MaxX, room.MaxY);
            Viewport FitPlan(int least, int most, double cap, out List<PileRow> lost)
            {
                return PileLayoutPlan.Draw(piles, places, origin, Diameter, Pattern, types.Length, Mm,
                    View(least), version, spacing, cap, spare =>
                    {
                        selected = Math.Max(least, Math.Min(most, (int)((Table(least) + spare - 24 + 1e-7) / Row) - 1));
                        return View(selected);
                    }, out lost);
            }
            plan = FitPlan(minimum, lines, Figure, out var hidden);
            firstRows = selected;
            if ((plan == null || hidden.Count > 0) && firstRows > 0)
            {
                var full = FitPlan(0, 0, Figure, out var lost);
                if (full != null && (plan == null || lost.Count < hidden.Count ||
                    (lost.Count == hidden.Count && full.Transform.Scale > plan.Transform.Scale)))
                {
                    firstRows = 0;
                    plan = full;
                    hidden = lost;
                }
            }
            if (plan == null)
            {
                Check(omitted, null, schedule);
                return;
            }
            if (hidden.Count > 0) plan = FitPlan(firstRows, firstRows, 2.5, out hidden);
            Count = 1 + (lines - firstRows + nextRows - 1) / nextRows;
            Check(omitted, hidden, schedule);
        }

        // Only name cells may give up width. Keep a suffix so that e.g. 01 and 02 remain distinct.
        private readonly Dictionary<string[], double[]> caps = new Dictionary<string[], double[]>();
        private string FitName(string text, double available, out double cap)
        {
            const double minimum = 2.5;
            cap = Figure;
            double measured = Mm(text);
            if (measured <= available) return text;
            cap = Math.Max(minimum, Figure * available / measured);
            if (measured * minimum <= available * Figure) return text;
            var offsets = StringInfo.ParseCombiningCharacters(text);
            int low = 0, high = offsets.Length;
            string Short(int keep)
            {
                int tail = (keep + 1) / 2;
                return text.Substring(0, offsets[keep - tail]) + "\u2026" +
                    (tail == 0 ? "" : text.Substring(offsets[offsets.Length - tail]));
            }
            while (low + 1 < high)
            {
                int mid = (low + high) / 2;
                if (Mm(Short(mid)) * minimum <= available * Figure) low = mid;
                else high = mid;
            }
            return Short(low);
        }

        private void FitNames(int[] columns, PileRow[] rows)
        {
            double excess = widths.Sum() - room.Width;
            if (excess <= 0) return;
            var names = Enumerable.Range(0, columns.Length).Where(i => columns[i] < 2).OrderBy(i => widths[i]).ToList();
            const double padding = 2 * SheetTable.CellPaddingMm;
            double available = names.Sum(i => widths[i]) - excess;
            for (int n = 0; n < names.Count; n++)
            {
                int i = names[n];
                widths[i] = Math.Min(widths[i], Math.Max(Mm(cells[0][i]) + padding, available / (names.Count - n)));
                available -= widths[i];
                for (int r = 1; r < cells.Length; r++)
                {
                    var row = cells[r];
                    string original = row[i];
                    row[i] = FitName(original, widths[i] - padding, out double cap);
                    if (cap == Figure) continue;
                    if (!caps.TryGetValue(row, out var sizes)) caps[row] = sizes = Enumerable.Repeat(Figure, columns.Length).ToArray();
                    sizes[i] = cap;
                    if (row[i] != original) shortened.Add(rows[r - 1]);
                }
            }
        }

        private double Mm(string text) => width(text) * Figure / Label.CapHeightPerEm;
        private double? Diameter(string type)
        {
            double? value = input.Project.Types.FirstOrDefault(t => PileMarks.Comparer.Equals(PileMarks.Normalize(t.Mark), PileMarks.Normalize(type)))?.Diameter;
            return value > 0 && value < Scene.MostCoordinate ? value : null;
        }
        private int Pattern(string type) => Array.FindIndex(types, t => PileMarks.Comparer.Equals(PileMarks.Normalize(type), t));
        private static string N(int n) => n.ToString(CultureInfo.InvariantCulture);
        private string Scale => "1:" + plan.Transform.Ratio.ToString(CultureInfo.InvariantCulture);

        internal List<string> Notes()
        {
            var notes = new List<string>();
            if (input.NoteChoices.IsOn(SheetNotes.Units)) notes.Add(SheetNotes.UnitsText);
            notes.Add("EASTINGS AND NORTHINGS ARE IN m AT PILE CENTRES.");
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
                var rows = new[] { cells[0] }.Concat(cells.Skip(1 + start + b * height).Take(Math.Min(height, length - b * height))).ToArray();
                var table = SheetTable.Build("layout.table." + N(b), new Point2(left + b * stride, top),
                    rows.Select(r => new SheetTableRow(Row, r.Select((s, i) => new SheetCell(widths[i], s, LabelAlignment.Centre)).ToArray())).ToArray(), Figure);
                if (caps.Count == 0) layers.Add(table);
                else
                {
                    // SheetTable emits the nonempty cells in row order. Empty values here are dashes.
                    int index = 0;
                    Primitive Resize(Primitive part)
                    {
                        if (!(part is Label label)) return part;
                        int row = index / widths.Length, columnIndex = index++ % widths.Length;
                        return caps.TryGetValue(rows[row], out var sizes)
                            ? Text(label.Anchor.X, label.Anchor.Y, label.Text, sizes[columnIndex]) : label;
                    }
                    layers.Add(new Layer(table.Id, SheetRoles.TableBorder, table.Primitives.Select(Resize).ToArray(), 0));
                }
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

        private string KeyDiameter(string type) => DiameterText(type) is string dia ? dia + " mm" : "\u2014";

        // Retain the approved stops where they fit. Narrow boxes spend the spare
        // space on names only after reserving figures and the north arrow.
        private (double Circle, double Name, double Diameter, double Count) Stops(double span)
        {
            double end = span - 25;
            double count = Math.Min(span * 92 / 150, end - Mm(PileCount(cells.Length - 1)));
            double circle = Math.Max(7, span * 14 / 150);
            double name = Math.Min(circle + 12, span * 26 / 150);
            double limit = count - 2 - types.Max(t => Mm(KeyDiameter(t)));
            double diameter = Math.Min(limit, Math.Max(span * 55 / 150, name + 2 + types.Max(t => Mm(t))));
            return (circle, name, diameter, count);
        }

        internal IReadOnlyList<Primitive> Key(Bounds box)
        {
            var parts = new List<Primitive> { new Symbol(default, SymbolKind.NorthArrow,
                new Point2(box.MaxX - 18, box.Centre.Y), 9 * 96 / 25.4) };
            if (box.Height < CompactHeight - 1e-6) return parts;
            bool compact = box.Height < KeyHeight - 1e-6;
            var stops = Stops(box.Width);
            void Cell(double x, double y, string text, double cap = Figure) => parts.Add(new Label(default, new Point2(box.MinX + x, y),
                text, cap, SizeUnit.Paper, LabelAlignment.MiddleLeft, 0, SheetRoles.Text));
            for (int i = 0; i < types.Length; i++)
            {
                double y = box.MaxY - (compact ? 10 + i * 10 : 14 + i * 13);
                PileLayoutPlan.Circle(parts, default, new Point2(box.MinX + stops.Circle, y), compact ? 4 : 5, Pattern(types[i]) % PileLayoutPlan.Patterns);
                string type = types[i];
                string name = FitName(type.Length == 0 ? "\u2014" : type, stops.Diameter - stops.Name - 2, out double cap);
                Cell(stops.Name, y, name, cap);
                Cell(stops.Diameter, y, KeyDiameter(type));
                Cell(stops.Count, y, PileCount(counts[type]));
            }
            double total = box.MinY + (compact ? 5 : 7);
            Cell(stops.Name, total, "TOTAL");
            Cell(stops.Count, total, PileCount(cells.Length - 1));
            return parts;
        }

        internal IReadOnlyList<Primitive> Title(Bounds box, RebarXSheet2.SheetTitle heading, int total, Func<string, double> measure)
        {
            var title = RebarXSheets.TitleOf(input);
            var latest = input.Revisions.LastOrDefault();
            return SheetBlockContent.IsoTitleBlock(box, title.PrintedOwner(s => SheetFont.Fits(s, measure, 2)), title.DocumentType,
                heading.Shows, PileCount(cells.Length - 1), title.DrawnBy, title.CheckedBy, title.ApprovedBy,
                heading.Number == 1 ? Scale : "NTS", size.Name, "mm / m", N(heading.Number) + " OF " + N(total),
                title.DrawingNumber("LAYOUT", heading.Number, latest?.Rev), latest?.Rev, latest?.Date, measure);
        }
    }
}
