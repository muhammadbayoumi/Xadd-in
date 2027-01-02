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
            return Build(sheets.Schedule.Types.SelectMany(type => Pages(sheets, type.Mark, missing)).ToArray());
        }

        /// <summary>A type's printable sheets in number order. Add each refused one and its reason to <paramref name="missing"/>.</summary>
        internal static IReadOnlyList<Page> Pages(RebarXSheets sheets, string mark, IDictionary<int, string> missing = null)
        {
            var pages = new List<Page>();
            var fit = sheets.Numbers[mark];
            if (fit == null) return pages;
            void Add(int number, Sheet sheet, string reason)
            {
                if (sheet == null) missing?.Add(number, reason);
                else pages.Add(new Page(mark, number, sheet, sheets.Columns[number]));
            }

            Add(fit.First, sheets.SheetOf(mark, out string why), why);
            for (int i = 0; i < sheets.SectionPages(mark); i++)
                Add(fit.Sections + i, sheets.SectionsSheetOf(mark, out why, i), why);
            Add(fit.Schedule, sheets.ScheduleSheetOf(mark, out why), why);
            if (sheets.NeedsListsSheet(mark)) Add(fit.Sheets, sheets.ListsSheetOf(mark, out why), why);
            return pages;
        }

        internal static SheetSet Build(IReadOnlyList<Page> pages)
        {
            var frame = new Frame();
            foreach (var page in pages) frame.Add(page);
            return frame.Set(pages);
        }

        /// <summary>
        /// The items that are equal on every page added. It keeps the first page only, so a project's pages can be added one
        /// type at a time. Add all of them before asking for a set: each drawing of the project then reads the same frame.
        /// </summary>
        internal sealed class Frame
        {
            private readonly HashSet<string> _common = new HashSet<string>(StringComparer.Ordinal)
            {
                "project", "owner", "contractor", "contractor-designer", "owner-consultant", "owner-designer", "pmo"
            };
            private Page _first;
            // The right centring mark can stop at the border to clear a line of text.
            private bool _sharedMark = true;

            internal void Add(Page page)
            {
                if (_first == null)
                {
                    _first = page;
                    _common.IntersectWith(page.BoxIds);
                    return;
                }
                _common.RemoveWhere(id => !_first.SameBox(page, id));
                _sharedMark &= SameLine(_first.Mark, page.Mark);
            }

            internal SheetSet Set(IReadOnlyList<Page> pages)
            {
                if (pages.Count == 0) throw new InvalidOperationException("The project has no printable sheets.");
                var frames = new Dictionary<string, Scene> { [_first.Sheet.Size.Name] = _first.Part(_common, _sharedMark, true) };
                return new SheetSet(pages.Select(p => p.Layout(_common, _sharedMark)).ToArray(), frames, _first.Sheet.Print, ModelUnit.Millimetres);
            }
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

        /// <summary>The room a CAD viewport keeps round what it shows, in millimetres of paper. This session's own choice.</summary>
        internal const double ViewportRoomMm = 2;

        /// <summary>
        /// A view's box in a layout. The sheet's own can end at its last letter, and a CAD program, which cuts at the viewport,
        /// may draw the font a hair wider. So the box grows to keep <see cref="ViewportRoomMm"/> round what it shows, no
        /// further than the sheet's drawing area and half the way to the next view. The drawing does not move.
        /// </summary>
        internal static Bounds Roomy(Viewport view, IReadOnlyList<Viewport> all, SheetSize size)
        {
            Bounds own = view.Paper, room = RebarXSheet3.Room(size).Union(own);
            Bounds box = own.Union(NarrowSections.Ink(view).Inflate(ViewportRoomMm, ViewportRoomMm));
            double left = Math.Max(box.MinX, room.MinX), right = Math.Min(box.MaxX, room.MaxX);
            double bottom = Math.Max(box.MinY, room.MinY), top = Math.Min(box.MaxY, room.MaxY);
            foreach (var other in all.Where(v => v != view).Select(v => v.Paper))
            {
                // Both views of a pair take the wider gap between them, so they never meet.
                double across = Math.Max(other.MinX - own.MaxX, own.MinX - other.MaxX);
                double up = Math.Max(other.MinY - own.MaxY, own.MinY - other.MaxY);
                if (across >= up)
                {
                    if (other.Centre.X > own.Centre.X) right = Math.Min(right, Math.Max(own.MaxX, (own.MaxX + other.MinX) / 2));
                    else left = Math.Max(left, Math.Min(own.MinX, (own.MinX + other.MaxX) / 2));
                }
                else if (other.Centre.Y > own.Centre.Y) top = Math.Min(top, Math.Max(own.MaxY, (own.MaxY + other.MinY) / 2));
                else bottom = Math.Max(bottom, Math.Min(own.MinY, (own.MinY + other.MaxY) / 2));
            }
            return new Bounds(left, bottom, right, top);
        }

        internal sealed class Page
        {
            internal readonly Sheet Sheet;
            private readonly string _id;
            internal readonly string Tab;
            private readonly Scene _paper;
            internal readonly Polyline Mark;
            private readonly Dictionary<string, (Polyline Line, Label Heading, Layer Content)> _boxes =
                new Dictionary<string, (Polyline, Label, Layer)>();
            internal IEnumerable<string> BoxIds => _boxes.Keys;

            internal Page(string mark, int number, Sheet sheet, SheetColumnLayout column)
            {
                Sheet = sheet;
                _id = number.ToString(CultureInfo.InvariantCulture);
                Tab = TabName(mark, number);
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
                var drawn = Sheet.Viewports.Where(v => v.Id != RebarXSheet2.PaperId).ToArray();
                var views = drawn.Select(v =>
                {
                    var box = Roomy(v, drawn, Sheet.Size);
                    return new SheetView(new ModelDrawing(_id + "/" + v.Id, v.Scene, v.Transform.Ratio, DrawingPlacement.Placed),
                        box, RebarXSheet2.Placed(box, v.Transform.Ratio, v.Transform.VerticalExaggeration, v.Transform.ToPaper(default)).WorldCentre);
                }).ToArray();
                return new SheetPage(_id, Tab, Sheet.Size, Part(common, sharedMark, false), views);
            }
        }
    }
}
