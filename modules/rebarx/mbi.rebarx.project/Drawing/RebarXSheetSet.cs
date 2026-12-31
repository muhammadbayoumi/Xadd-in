using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.drawing;

namespace mbi.rebarx.ui.drawing
{
    /// <summary>Layouts of the project's printable sheets, retaining the numbering of refused pages.</summary>
    internal static class RebarXSheetSet
    {
        internal static SheetSet Of(RebarXSheets sheets, out IReadOnlyDictionary<int, string> skipped)
        {
            var missing = new Dictionary<int, string>();
            skipped = missing;
            var pages = new List<Page>();
            foreach (int number in sheets.LayoutPages)
                pages.Add(LayoutPage(sheets, number));
            foreach (var type in sheets.Schedule.Types)
            {
                string mark = type.Mark;
                var fit = sheets.Numbers[mark];
                if (fit == null) continue;
                void Add(int number, Sheet sheet, string reason)
                {
                    if (sheet == null) missing.Add(number, reason);
                    else pages.Add(new Page(mark, number, sheet, sheets.Columns[number]));
                }

                Add(fit.First, sheets.SheetOf(mark, out string why), why);
                for (int i = 0; i < sheets.SectionPages(mark); i++)
                    Add(fit.Sections + i, sheets.SectionsSheetOf(mark, out why, i), why);
                Add(fit.Schedule, sheets.ScheduleSheetOf(mark, out why), why);
                if (sheets.NeedsListsSheet(mark)) Add(fit.Sheets, sheets.ListsSheetOf(mark, out why), why);
            }
            return Build(pages);
        }

        internal static Page LayoutPage(RebarXSheets sheets, int number) =>
            new Page(number == 1 ? "PILE LAYOUT PLAN" : "PILE COORDINATES", number, sheets.LayoutSheet(number), sheets.Columns[number]);

        internal static SheetSet Build(IReadOnlyList<Page> pages)
        {
            if (pages.Count == 0) throw new InvalidOperationException("The project has no printable sheets.");
            var first = pages[0];
            var common = new HashSet<string>(StringComparer.Ordinal)
            {
                "project", "owner", "contractor", "contractor-designer", "owner-consultant", "owner-designer", "pmo"
            };
            common.IntersectWith(first.BoxIds);
            foreach (var page in pages.Skip(1))
                common.RemoveWhere(id => !first.SameBox(page, id));
            // The right centring mark can stop at the border to clear a line of text.
            bool sharedMark = pages.All(page => SameLine(first.Mark, page.Mark));
            var frames = new Dictionary<string, Scene> { [first.Sheet.Size.Name] = first.Part(common, sharedMark, true) };
            return new SheetSet(pages.Select(p => p.Layout(common, sharedMark)).ToArray(), frames, first.Sheet.Print, ModelUnit.Millimetres);
        }

        internal static string TabName(string mark, int number)
        {
            // Put the unique part first so shortening cannot remove it.
            string name = number.ToString(CultureInfo.InvariantCulture) + " - " +
                new string(mark.Select(c => SheetPage.RefusedInTabNames.Contains(c) ? '-' : c).ToArray());
            int length = Math.Min(name.Length, SheetPage.MostTabNameLength);
            if (char.IsHighSurrogate(name[length - 1])) length--;
            return name.Substring(0, length).TrimEnd();
        }

        private static bool SameLine(Polyline a, Polyline b) => a == b || (a != null && b != null &&
            a.Closed == b.Closed && a.Stroke.Equals(b.Stroke) && a.Points.SequenceEqual(b.Points));

        private static bool SameText(Primitive a, Primitive b) => a is Label x && b is Label y &&
            x.Anchor.Equals(y.Anchor) && x.Text == y.Text && x.Short == y.Short && x.Size == y.Size && x.Unit == y.Unit &&
            x.Alignment == y.Alignment && x.Angle == y.Angle && x.Role == y.Role && x.Bold == y.Bold && x.Halo == y.Halo &&
            x.OffsetAcross == y.OffsetAcross && x.OffsetUp == y.OffsetUp && x.Annotation == y.Annotation;

        internal sealed class Page
        {
            internal readonly Sheet Sheet;
            private readonly string _id;
            private readonly string _tab;
            private readonly Scene _paper;
            internal readonly Polyline Mark;
            private readonly Dictionary<string, (Polyline Line, Label Heading, Layer Content)> _boxes =
                new Dictionary<string, (Polyline, Label, Layer)>();
            internal IEnumerable<string> BoxIds => _boxes.Keys;

            internal Page(string mark, int number, Sheet sheet, SheetColumnLayout column)
            {
                Sheet = sheet;
                _id = number.ToString(CultureInfo.InvariantCulture);
                _tab = TabName(mark, number);
                _paper = sheet.Find(RebarXSheet2.PaperId).Scene;
                var layers = _paper.Layers.ToDictionary(l => l.Id);
                Mark = layers["sheet.grid"].Primitives.OfType<Polyline>().Single(p =>
                    p.Bounds.MaxX == sheet.Size.Width && p.Bounds.MinY == sheet.Size.Height / 2);
                // Frames emits the column side, then each box's top rule and then the headings,
                // both bottom up. The title has no heading and the sheet border can supply the last rule.
                var parts = layers["sheet.blocks"].Primitives;
                var lines = parts.OfType<Polyline>().Skip(1).ToDictionary(p => p.Bounds.MaxY);
                var headings = parts.OfType<Label>().ToArray();
                int index = 0;
                foreach (var (block, frame) in column.Placed.Reverse())
                {
                    if (block.Id == "title") continue;
                    lines.TryGetValue(frame.MaxY, out var line);
                    layers.TryGetValue("block." + block.Id, out var content);
                    _boxes.Add(block.Id, (line, headings[index++], content));
                }
            }

            internal bool SameBox(Page other, string id)
            {
                if (!_boxes.TryGetValue(id, out var a) || !other._boxes.TryGetValue(id, out var b)) return false;
                // Each eligible kind has a fixed height in the same column. Its heading fixes its top.
                if (!SameLine(a.Line, b.Line) || !SameText(a.Heading, b.Heading)) return false;
                if (a.Content == null || b.Content == null) return a.Content == b.Content;
                return a.Content.Primitives.Count == b.Content.Primitives.Count &&
                    a.Content.Primitives.Zip(b.Content.Primitives, SameText).All(equal => equal);
            }

            internal Scene Part(HashSet<string> common, bool sharedMark, bool frame)
            {
                var layers = new List<Layer>();
                foreach (var layer in _paper.Layers)
                {
                    void Split(Func<Primitive, bool> shared)
                    {
                        var items = layer.Primitives.Where(p => shared(p) == frame).ToArray();
                        if (items.Length > 0) layers.Add(new Layer(layer.Id, layer.Role, items, layer.HitPriority));
                    }
                    if (layer.Id == "sheet.blocks")
                        Split(p => p == layer.Primitives[0] || common.Any(id => p == _boxes[id].Line || p == _boxes[id].Heading));
                    else if (layer.Id == "sheet.grid")
                        Split(p => sharedMark || p != Mark);
                    else if (frame == (layer.Id == "sheet.frame" || common.Any(id => layer.Id == "block." + id)))
                        layers.Add(layer);
                }
                return new Scene(_paper.LocalOrigin, layers, 1, _paper.Version);
            }

            internal SheetPage Layout(HashSet<string> common, bool sharedMark)
            {
                var views = Sheet.Viewports.Where(v => v.Id != RebarXSheet2.PaperId).Select(v =>
                    new SheetView(new ModelDrawing(_id + "/" + v.Id, v.Scene, v.Transform.Ratio,
                        v.Id == PileLayout.PlanId ? DrawingPlacement.OwnCoordinates : DrawingPlacement.Placed),
                        v.Paper, v.Transform.WorldCentre)).ToArray();
                return new SheetPage(_id, _tab, Sheet.Size, Part(common, sharedMark, false), views);
            }
        }
    }
}
