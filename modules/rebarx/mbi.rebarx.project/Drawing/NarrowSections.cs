using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.rebarx.core;

namespace mbi.rebarx.ui.drawing
{
    // On narrow sheets the three drawings can change neighbours. Measure each
    // drawing once at a scale, including its list, before trying the arrangements.
    internal static class NarrowSections
    {
        private const double Gap = 3, Padding = 0.6;

        internal static Bounds Room(SheetSize size)
        {
            var b = RebarXSheet3.Room(size);
            return new Bounds(b.MinX + 6, b.MinY + 6, b.MaxX - 6, b.MaxY - 6);
        }

        internal static Bounds Ink(Viewport v) => Ink(v, printed: false);

        // The unprinted leading above the capitals and the paper ground
        // reserve space between views but cannot be clipped off a glyph.
        internal static Bounds Ink(Viewport v, bool printed)
        {
            var font = SheetFont.Read(out _);
            Bounds ink = Bounds.Empty;
            foreach (var p in v.Scene.Layers.SelectMany(l => l.Primitives))
            foreach (var part in p is Dimension d ? d.Parts(v.Transform.View)
                : p is ArcDimension a ? a.Parts(v.Transform.View) : new[] { p })
            {
                if (part is Label word && font != null)
                {
                    var b = FontMeasure.OnPaper(word, v.Transform, font, fromCapitals: printed);
                    const double halo = Label.HaloDip * 25.4 / 96;
                    ink = ink.Union(!printed && word.Halo ? b.Inflate(halo, halo) : b);
                }
                else if (!part.Bounds.IsEmpty)
                {
                    var b = part.Bounds;
                    ink = ink.Union(Bounds.Of(new[] { v.Transform.ToPaper(new Point2(b.MinX, b.MinY)),
                                                      v.Transform.ToPaper(new Point2(b.MaxX, b.MaxY)) }));
                }
            }
            return ink;
        }

        internal static List<Viewport> CentreEnds(SheetSize size, List<Viewport> views)
        {
            var centre = Room(size).Centre;
            var boxes = views.Select(Ink).ToArray();
            var pair = boxes[0].Union(boxes[1]);
            bool stacked = views[0].Paper.MinY > views[1].Paper.MinY;
            return views.Select((v, i) =>
            {
                var b = boxes[i].Inflate(0.5, 0.5);
                double dx = centre.X - (stacked ? b : pair).Centre.X, dy = centre.Y - pair.Centre.Y;
                var origin = v.Transform.ToPaper(default);
                var moved = new Bounds(b.MinX + dx, b.MinY + dy, b.MaxX + dx, b.MaxY + dy);
                return new Viewport(v.Id, v.Scene, RebarXSheet2.Placed(moved, v.Transform.Ratio, 1, new Point2(origin.X + dx, origin.Y + dy)));
            }).ToList();
        }

        private sealed class Tile
        {
            internal readonly string Id;
            internal readonly Scene Scene;
            internal readonly Bounds Box;
            internal readonly double Baseline;
            internal readonly SectionCut Cut;
            internal readonly DetailItem Item;

            internal Tile(string id, Scene scene, double ratio, SectionCut cut, DetailItem item = null)
            {
                Id = id;
                Scene = scene;
                Cut = cut;
                Item = item;
                var view = new Viewport(id, scene, RebarXSheet2.Placed(new Bounds(-1, -1, 1, 1), ratio, 1, default));
                var title = scene.Layers.SelectMany(l => l.Primitives).OfType<Label>().Last(l => l.Size == RebarXSheet2.TitleMm);
                Box = Ink(view).Inflate(Padding, Padding);
                Baseline = view.Transform.ToPaper(title.Anchor).Y - Box.MinY;
            }
        }

        private sealed class Group
        {
            internal double Width, Height, Baseline;
            internal readonly List<(Tile Tile, double X, double Y)> Cells = new List<(Tile, double, double)>();

            internal Group(Tile tile)
            {
                Width = tile.Box.Width;
                Height = tile.Box.Height;
                Baseline = tile.Baseline;
                Cells.Add((tile, 0, 0));
            }

            private Group() { }

            internal static Group Row(params Group[] parts)
            {
                var group = new Group { Baseline = parts.Max(p => p.Baseline) };
                foreach (var part in parts)
                {
                    double dy = group.Baseline - part.Baseline;
                    group.Add(part, group.Width, dy);
                    group.Width += part.Width + Gap;
                    group.Height = Math.Max(group.Height, dy + part.Height);
                }
                group.Width -= Gap;
                return group;
            }

            internal void Add(Group part, double x, double y)
            {
                foreach (var c in part.Cells) Cells.Add((c.Tile, x + c.X, y + c.Y));
            }

            internal static Group Over(Group upper, Group lower)
            {
                var group = new Group { Width = Math.Max(upper.Width, lower.Width), Height = upper.Height + Gap + lower.Height, Baseline = lower.Baseline };
                group.Add(upper, (group.Width - upper.Width) / 2, lower.Height + Gap);
                group.Add(lower, (group.Width - lower.Width) / 2, 0);
                return group;
            }
        }

        private static IEnumerable<Group> Choices(PileTypeSchedule type, SectionCut cut, IReadOnlyList<DetailItem> items, double ratio, Scene scene = null)
        {
            var section = new Group(new Tile(RebarXSheet2.SectionId(cut), scene ?? SectionScene.OnSheet(type, cut, ratio, "place"), ratio, cut));
            var details = items.Select((item, i) => new Group(new Tile("cage-" + cut.Letter + "-" + i,
                DetailsScene.Draw(type, new[] { item }, ratio, "place", standalone: true), ratio, cut, item))).ToArray();
            if (details.Length == 0) { yield return section; yield break; }
            yield return Group.Row(new[] { section }.Concat(details).ToArray());
            if (details.Length == 1) { yield return Group.Over(section, details[0]); yield break; }

            for (int i = 0; i < details.Length; i++)
                yield return Group.Row(Group.Over(section, details[i]), details.Where((_, j) => j != i).Aggregate(Group.Over));
        }

        internal static IEnumerable<Bounds> Footprints(PileTypeSchedule type, int index, double ratio)
        {
            var cuts = PileSections.CutsOf(type);
            return Choices(type, cuts[index], RebarXSheet2.Assign(cuts, type)[index], ratio)
                .Select(g => new Bounds(0, 0, g.Width, g.Height));
        }

        // A row contains one complete unit, or consecutive bare sections.
        // Keep the measured baselines when centring each row on its page.
        private static List<Group> Pack(Bounds room, Group[] units)
        {
            var pages = new List<Group>();
            for (int i = 0; i < units.Length;)
            {
                var row = units[i++];
                if (row.Cells.Count == 1)
                {
                    while (i < units.Length && units[i].Cells.Count == 1)
                    {
                        var wider = Group.Row(row, units[i]);
                        if (wider.Width > room.Width) break;
                        row = wider;
                        i++;
                    }
                }
                int last = pages.Count - 1;
                if (last >= 0 && pages[last].Height + Gap + row.Height <= room.Height)
                    pages[last] = Group.Over(pages[last], row);
                else pages.Add(row);
            }
            return pages;
        }

        internal static IReadOnlyList<SectionsLayout> Plan(SheetSize size, PileTypeSchedule type, double? onlyScale = null)
        {
            var room = Room(size);
            var cuts = PileSections.CutsOf(type);
            var assigned = RebarXSheet2.Assign(cuts, type);
            var families = Enumerable.Range(0, cuts.Count)
                .GroupBy(i => string.Join("/", assigned[i].Select(item => item.Kind)))
                .Select(g => g.ToArray()).ToArray();
            List<Group> best = null;
            double scale = 0, balance = double.PositiveInfinity;
            // Even a bare cut needs the concrete diameter, padding and a gap.
            // Count the most such cuts a page could hold before drawing any.
            double Capacity(double ratio)
            {
                double step = type.Row.Diameter / ratio + 2 * Padding + Gap;
                return Math.Floor((room.Width + Gap) / step) * Math.Floor((room.Height + Gap) / step);
            }

            double fine = RebarXSheet2.SectionRatio, standard = RebarXSheet2.CoarserSectionRatio;
            bool many = cuts.Count > Capacity(fine);
            var scales = SectionUnits.Ratios.Concat(SectionUnits.SmallerRatios);
            if (many) scales = new[] { standard, fine }.Concat(scales.Where(r => r > standard));
            if (onlyScale.HasValue) scales = new[] { onlyScale.Value };
            Group[][] options = null;
            foreach (double ratio in scales)
            {
                if (best != null && cuts.Count > best.Count * Capacity(ratio)) break;
                var scenes = SectionScene.OnSheets(type, cuts, ratio);
                options = cuts.Select((cut, i) => Choices(type, cut, assigned[i], ratio, scenes[i]).ToArray()).ToArray();
                var chosen = new Group[cuts.Count];

                // The same choice index means the same neighbours throughout a family.
                void TryFamily(int index)
                {
                    if (index == families.Length)
                    {
                        var pages = Pack(room, chosen);
                        double score = pages.Sum(p => Math.Max(p.Width / room.Width, p.Height / room.Height));
                        if (best == null || pages.Count < best.Count
                            || pages.Count == best.Count && (ratio < scale || ratio == scale && score < balance))
                        {
                            best = pages;
                            scale = ratio;
                            balance = score;
                        }
                        return;
                    }
                    var family = families[index];
                    for (int layout = 0; layout < options[family[0]].Length; layout++)
                    {
                        foreach (int i in family) chosen[i] = options[i][layout];
                        if (family.Any(i => chosen[i].Width > room.Width || chosen[i].Height > room.Height)) continue;
                        TryFamily(index + 1);
                        if (layout == 0) break; // The complete row fits every member.
                    }
                }

                TryFamily(0);
                if (best != null && (best.Count <= 1 || (many ? ratio != standard : ratio >= standard))) break;
            }
            if (best == null && onlyScale.HasValue) return null;
            if (best == null)
            {
                double last = SectionUnits.SmallerRatios.Last();
                var shortfall = Enumerable.Range(0, cuts.Count).Select(i => new
                {
                    Cut = cuts[i],
                    Extra = options[i].Min(b => Math.Max(b.Width - room.Width, b.Height - room.Height))
                }).OrderByDescending(x => x.Extra).First();
                var reason = "Section " + shortfall.Cut.Letter + " and its details at " + SectionUnits.Scale(last)
                    + " need " + Math.Ceiling(shortfall.Extra) + " mm more drawing room";
                var refusal = RebarXSheet2.NoFit(reason + ".");
                refusal.Data[nameof(NarrowSections)] = reason;
                throw refusal;
            }
            return best.Select(grid => Page(room, grid, scale)).ToList();
        }

        private static SectionsLayout Page(Bounds room, Group grid, double ratio)
        {
            var page = new SectionsLayout(ratio, RebarXSheet3.Number);
            var views = new List<Viewport>();
            foreach (var cell in grid.Cells)
            {
                var tile = cell.Tile;
                double x = room.Centre.X - grid.Width / 2 + cell.X, y = room.Centre.Y - grid.Height / 2 + cell.Y;
                var box = new Bounds(x, y, x + tile.Box.Width, y + tile.Box.Height);
                if (tile.Item == null) page.Add(tile.Cut, box, Array.Empty<DetailItem>(), null);
                else page.Below.Add((tile.Id, tile.Item, box));
                views.Add(new Viewport(tile.Id, tile.Scene, RebarXSheet2.Placed(box, ratio, 1, new Point2(x - tile.Box.MinX, y - tile.Box.MinY))));
            }
            page.Measured = views;
            return page;
        }
    }
}

