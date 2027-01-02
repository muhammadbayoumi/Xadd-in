using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using mbi.platform;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.platform.drawing.svg;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.rebarx.ui.drawing;
using Xunit;

namespace RebarX.UI.Tests.Drawing
{
    /// <summary>All drawing pages of the worked cases on each project paper.</summary>
    public class SmallPaperTests
    {
        /// <summary>Keep the original drawings intact and fit the smaller papers.</summary>
        [Fact]
        public void Cases()
        {
            string folder = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../s3"));
            const string phase = "after3";
            Directory.CreateDirectory(Path.Combine(folder, phase));
            Directory.CreateDirectory(Path.Combine(folder, "pictures3"));
            TitleBlock Title(string project) => new TitleBlock("Example", project, "Example", "AB", "CD", "EF", TitleBlock.DefaultStatus, "RX", null);
            var parties = new[] { new Party(0, PartyRole.Owner, "Example Owner", "", ""), new Party(1, PartyRole.Contractor, "Example Works", "", "") };
            var revisions = Enumerable.Range(1, 2).Select(i => new Revision(i, "" + i, "2026-01-0" + i, "FOR REVIEW", "AB", "CD", "EF")).ToArray();
            var refs = Enumerable.Range(1, 3).Select(i => new Reference(i, "PILE PLAN", "PL-" + i)).ToArray();
            PileSchedule Piles(int columns) => RebarXSheet2Tests.Schedule(Enumerable.Range(0, 6).Select(i =>
                new PileRow(i, "B" + i, "P1", 1000 + i % columns * 5, 2000 + i / columns * 5, -2, -20)).ToArray());
            var piles = Piles(3);
            var singleRow = Piles(6);
            var failures = new List<string>();
            var originals = new SortedDictionary<string, string>(StringComparer.Ordinal);
            using var hash = SHA256.Create();
            string Digest(byte[] data) => BitConverter.ToString(hash.ComputeHash(data)).Replace("-", "");
            using var log = new StreamWriter(Path.Combine(folder, phase + ".csv")) { AutoFlush = true };
            using var sizes = new StreamWriter(Path.Combine(folder, "footprints.txt"));
            log.WriteLine("case,type,paper,page,pages,status,reason,ratios");
            for (int n = 1; n <= 27; n++)
            foreach (var type in ZoneChainsTests.Types(n))
            foreach (var size in new[] { SheetSize.A1, SheetSize.A2, SheetSize.A3 })
            {
                // Keep space for all six pile marks in the joined column on the shortest paper.
                var title = Title(size == SheetSize.A3 ? "" : "Test site");
                var plan = size == SheetSize.A3 ? singleRow : piles;
                var key = plan.KeyPlan(plan.Types.Single());
                var width = SheetFont.Width(ZoneChainsTests.Font);
                int count = 1 + RebarXSheet3.Count(size, type);
                var cuts = new List<string>();
                int pairs = 0;
                var inventory = new List<string>();
                var expected = Inventory(type).ToList();
                double? commonScale = null;
                var placements = new Dictionary<string, string>();
                for (int page = 1; page <= count; page++)
                {
                    string id = $"{n:00}-{size.Name}-{page}-" + (page == 1 ? "elevation" : "sections") + (n == 12 ? "-" + type.Mark : "");
                    string row = $"{n},{type.Mark},{size.Name},{page},{count},";
                    mbi.platform.drawing.Sheet sheet;
                    try
                    {
                        sheet = page == 1
                            ? RebarXSheet2.Of(size, type, title, Array.Empty<string>(), parties, revisions, refs, key, count + 1, "v", _ => { }, width)
                            : RebarXSheet3.Of(size, type, title, Array.Empty<string>(), parties, revisions, refs, key, count + 1, "v", _ => { }, width, page: page - 2);
                    }
                    catch (InvalidOperationException ex)
                    {
                        log.WriteLine(row + "refused,\"" + ex.Message.Replace("\"", "\"\"") + "\",");
                        Assert.True(n == 13 || n == 18, id + " " + ex.Message);
                        Assert.Contains("The cage, 9 mm", ex.Message);
                        Assert.Contains("too short for its texts", ex.Message);
                        continue;
                    }
                    Assert.False(n == 13 || n == 18, id);
                    var views = sheet.Viewports.Skip(1).ToList();
                    foreach (var view in views)
                    {
                        var drawn = NarrowSections.Ink(view, printed: true);
                        if (!view.Paper.Inflate(1e-6, 1e-6).Contains(drawn))
                            failures.Add(id + " " + view.Id + " clips " + drawn + " at " + view.Paper);
                    }
                    if (page > 1 && sheet.Find(RebarXSheet2.HeadDetailSlot) != null) id = id.Replace("sections", "details");
                    log.WriteLine(row + "drawn,," + string.Join(" ", views.Select(v => FormattableString.Invariant($"{v.Id}={v.Transform.Ratio:R}"))));
                    if (page == 1) CheckZoneLeaders(id, sheet.Find(RebarXSheet2.ElevationId), failures);
                    // The line that sends to the sections stands on the paper itself, so no view's own check sees it.
                    // It keeps 2 mm from every word, as a title does from the line under it.
                    var see = sheet.Viewports[0].Scene.Layers.SingleOrDefault(l => l.Id == RebarXSheet2.SeeSectionsId)?.Primitives.Cast<Label>().Single();
                    if (see != null)
                    {
                        var line = FontMeasure.OnPaper(see, sheet.Viewports[0].Transform, ZoneChainsTests.Font, fromCapitals: true).Inflate(0, 2);
                        failures.AddRange(views.SelectMany(CentringMarks.Words).Where(line.Intersects).Select(word => id + " sections' line too near " + word));
                        // Its height leaves the line over the elevation in every case but one, whose head detail is named beside it.
                        bool moved = Math.Abs(see.Anchor.X - RebarXSheet2.Layout.Of(size, type).SeeSections.Anchor.X) > 1e-6;
                        if (moved != (n == 14 && size == SheetSize.A2)) failures.Add(id + " sections' line moved: " + moved);
                    }
                    bool picture = size != SheetSize.A1 && (n == 1 || n == 2 || n == 11 || n == 12 || n == 16);
                    if (size == SheetSize.A1 || picture)
                    {
                        string svg = SheetSvg.Write(sheet, ZoneChainsTests.Font, "s" + id);
                        if (size == SheetSize.A1)
                        {
                            File.WriteAllText(Path.Combine(folder, phase, id + ".svg"), svg);
                            originals.Add(id, Digest(Encoding.UTF8.GetBytes(svg)));
                        }
                        if (picture)
                        {
                            File.WriteAllText(Path.Combine(folder, "pictures3", id + ".svg"),
                                svg.Replace("var(--drawing-ink)", "#000").Replace("var(--drawing-paper)", "#fff"));
                            foreach (var pile in key)
                                if (!svg.Contains(">" + pile.Pile.Row.Mark + "<")) failures.Add(id + " missing " + pile.Pile.Row.Mark);
                        }
                    }
                    if (size != SheetSize.A1)
                    {
                        var ordered = views.Where(v => v.Id.StartsWith("section-")).ToArray();
                        for (int i = 1; i < ordered.Length; i++)
                        {
                            var previous = ordered[i - 1].Paper;
                            var current = ordered[i].Paper;
                            if (current.MinX < previous.MaxX && current.MaxY > previous.MinY)
                                failures.Add(id + " reading order " + ordered[i].Id);
                        }
                        cuts.AddRange(views.Where(v => v.Id.StartsWith("section-")).Select(v => v.Id));
                        if (page == 1) Assert.Null(RebarXSheet2.ScaleWarning(type, sheet));
                        RebarXSheet2Tests.AssertClear(type, sheet);
                        SheetTextFitTests.Check(id, sheet, failures, size);
                        SheetWordsTests.Clear(id, sheet.Viewports[0], failures, size);
                        var room = RebarXSheet3.Room(size);
                        var sections = views.Where(v => v.Id.StartsWith("section-") || v.Id.StartsWith("details-") || v.Id.StartsWith("cage-")).ToList();
                        if (sections.Count != 0) Assert.Single(sections.Select(v => v.Transform.Ratio).Distinct());
                        foreach (var cut in ordered)
                        {
                            double ratio = cut.Transform.Ratio;
                            commonScale ??= ratio;
                            if (commonScale != ratio) failures.Add(id + " mixed scales");
                            var details = views.Where(v => v.Id.StartsWith(DetailPrefix(cut.Id)))
                                .OrderBy(v => v.Id).ToArray();
                            Label Caption(Viewport v) => v.Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>()
                                .Single(l => l.Size == RebarXSheet2.TitleMm);
                            string Kind(Viewport v) => Caption(v).Text.Split(' ')[0];
                            double TitleY(Viewport v) => v.Transform.ToPaper(Caption(v).Anchor).Y;
                            foreach (var detail in details)
                            {
                                var marks = detail.Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>()
                                    .Where(l => l.Alignment == LabelAlignment.BottomLeft && l.Entity.Key != type.Mark
                                        && l.Text.Contains("(" + BarLabels.Number(l.Entity.Key) + ")"))
                                    .Select(l => l.Entity.Key).Distinct().OrderBy(m => m);
                                inventory.Add(cut.Id.Substring("section-".Length) + " " + Kind(detail) + " " + string.Join(",", marks));
                            }
                            string prefix = cut.Id.Substring("section-".Length) + " ";
                            Assert.Equal(expected.Where(entry => entry.StartsWith(prefix)),
                                inventory.Where(entry => entry.StartsWith(prefix)));
                            string kinds = string.Join("/", details.Select(Kind));
                            string Position(Viewport v) => (v.Paper.MinX >= cut.Paper.MaxX ? "right" : "under")
                                + (TitleY(v) < TitleY(cut) - 1e-6 ? " lower" : "");
                            string arrangement = string.Join("/", details.Select(Position));
                            if (placements.TryGetValue(kinds, out var other) && other != arrangement)
                                failures.Add(id + " inconsistent placement " + kinds);
                            placements[kinds] = arrangement;
                            if (details.Any(v => TitleY(v) > TitleY(cut) + 1e-6 || v.Paper.MaxX < cut.Paper.MinX))
                                failures.Add(id + " section not first " + cut.Id);
                            var singleRowBox = NarrowSections.Footprints(type, cuts.IndexOf(cut.Id), Math.Round(ratio)).First();
                            if (singleRowBox.Width <= NarrowSections.Room(size).Width && singleRowBox.Height <= NarrowSections.Room(size).Height
                                && details.Any(v => Position(v) != "right"))
                                failures.Add(id + " row fits " + cut.Id);
                        }
                        foreach (var v in sections)
                        {
                            var labels = v.Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>().ToArray();
                            Assert.Contains(labels, l => l.Text == "SCALE " + SectionUnits.Scale(Math.Round(v.Transform.Ratio)));
                            if (!v.Id.StartsWith("cage-")) continue;
                            var titleLine = labels.Single(l => l.Size == RebarXSheet2.TitleMm);
                            double Baseline(Label l) => v.Transform.ToPaper(l.Anchor).Y + Label.DescentPerEm * l.Em;
                            double last = labels.Where(l => l.Alignment == LabelAlignment.BottomLeft).Min(Baseline);
                            double gap = last - Baseline(titleLine) - titleLine.Size;
                            if (Math.Abs(gap - 3) > 1e-6) failures.Add(id + " " + v.Id + " list gap " + gap);
                            Assert.DoesNotContain(labels, l => l.Text == "CENTRELINE DIAMETER" || l.Text.StartsWith("PER "));
                        }
                        var safe = new Bounds(room.MinX + 5, room.MinY + 5, room.MaxX - 5, room.MaxY - 5);
                        if (page > 1)
                        {
                            var group = views.Select(NarrowSections.Ink).Aggregate((a, b) => a.Union(b));
                            Assert.Equal(room.Centre.X, group.Centre.X, 6);
                            Assert.Equal(room.Centre.Y, group.Centre.Y, 6);
                        }
                        var captions = new List<(Bounds Box, double Y)>();
                        foreach (var v in views)
                        {
                            var ink = RebarXSheet2Tests.OnPaper(v, v.Scene.Layers.SelectMany(l => l.Primitives));
                            foreach (var word in CentringMarks.Words(v)) ink = ink.Union(word);
                            ink = ink.Union(NarrowSections.Ink(v));
                            if (!safe.Contains(ink)) failures.Add(id + " " + v.Id + " margin " + ink);
                            if (CentringMarks.Move(size, new[] { v }, size.Width, size.Width) != 0) failures.Add(id + " mark " + v.Id);
                            var titleLine = v.Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>().LastOrDefault(l => l.Size == 5);
                            if (titleLine == null || v.Id == "main-bars" || v.Id == "elevation") continue;
                            double y = v.Transform.ToPaper(titleLine.Anchor).Y;
                            foreach (var prior in captions)
                                if (Math.Abs(prior.Box.MinY - ink.MinY) < 18 && Math.Abs(prior.Y - y) > 1e-6)
                                    failures.Add(id + " title " + v.Id);
                            captions.Add((ink, y));
                        }
                        foreach (var cut in ordered.Where(v => v.Transform.Ratio > 10.000001))
                        {
                            var available = NarrowSections.Room(size);
                            foreach (double finer in SectionUnits.Ratios.Where(r => r < cut.Transform.Ratio - 1e-6))
                            {
                                var options = NarrowSections.Footprints(type, cuts.IndexOf(cut.Id), finer).ToList();
                                sizes.WriteLine($"{id} {cut.Id} 1:{finer} in {available.Width}x{available.Height} " +
                                    string.Join(" ", options.Select(b => $"{b.Width:F1}x{b.Height:F1}")));
                                if (finer >= 20)
                                    Assert.Contains(Enumerable.Range(0, PileSections.CutsOf(type).Count), i =>
                                        !NarrowSections.Footprints(type, i, finer).Any(b => b.Width <= available.Width && b.Height <= available.Height));
                            }
                        }
                        var head = sheet.Find(RebarXSheet2.HeadDetailSlot);
                        if (head != null)
                        {
                            pairs++;
                            Assert.Equal(head.Transform.Ratio, sheet.Find(RebarXSheet2.ToeDetailSlot).Transform.Ratio);
                            Assert.True(head.Transform.Ratio < RebarXSheet2.ElevationRatioOf(size, type), id + " small ends");
                        }
                        foreach (var view in views)
                        {
                            SheetWordsTests.Clear(id, view, failures, size);
                            foreach (var item in view.Scene.Layers.SelectMany(l => l.Primitives))
                            {
                                if (item is Dimension d) Assert.Equal(3.5, d.Size);
                                if (item is Label label && label.Size < 3.5)
                                {
                                    Assert.Equal(2.5, label.Size);
                                    Assert.False(double.TryParse(label.Text, out _), id + " small figure " + label.Text);
                                }
                            }
                            Assert.True(room.Contains(RebarXSheet2Tests.OnPaper(view, view.Scene.Layers.SelectMany(l => l.Primitives))), id + " " + view.Id);
                            if (view.Id == RebarXSheet2.ElevationId)
                                Assert.Contains(view.Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>(), w => w.Text.Contains("NTS"));
                        }
                    }
                }
                if (size != SheetSize.A1 && n != 13 && n != 18)
                {
                    Assert.Equal(expected, inventory);
                    if (commonScale > 10.000001)
                    {
                        var finer = NarrowSections.Plan(size, type, 10);
                        Assert.True(finer == null || finer.Count > RebarXSheet3.Pages(size, type).Count,
                            $"{n} {size.Name} could use 1:10 without adding a page");
                    }
                    Assert.Equal(1, pairs);
                    Assert.Equal(PileSections.CutsOf(type).Select(RebarXSheet2.SectionId), cuts);
                }
            }
            // Ordered A1 SVG hashes with the default 170 mm title column (#3179).
            Assert.Equal(28, originals.Count);
            Assert.Equal("F24C33C7B51A790DABB6C1192318BF05433B9665C3EE03E78452D9AC81BE306C",
                Digest(Encoding.ASCII.GetBytes(string.Concat(originals.Values))));
            File.WriteAllLines(Path.Combine(folder, "errors.txt"), failures);
            Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
        }
        /// <summary>Different pitches favour opposite stacks when each cut chooses independently.</summary>
        [Fact]
        public void SameDetailsKeepTheirNeighboursAcrossPages()
        {
            var type = PileSchedule.Build(new PileProject(
                new PilePreferences(12000, 60, 48, 48, 100, projection: 40, bottomCover: 75),
                new[] { new PileTypeRow(0, "P1", 1000, 100, 10000, 1) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 10000, 12, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, 5000, 12, 150), new SpiralZoneRow(1, "P1", 5000, 10000, 12, 100) },
                new[] { new RingZoneRow(0, "P1", 0, 5000, 20, 2000), new RingZoneRow(1, "P1", 5000, 10000, 16, 1500) },
                Array.Empty<PileRow>())).Types.Single();

            // At the default 100 mm one page holds both sections.
            var pages = NarrowSections.Plan(SheetSize.A3.WithTitleColumnWidth(150), type);
            Assert.Equal(2, pages.Count);
            string BelowSection(SectionsLayout page)
            {
                var views = page.Viewports(type, "test").ToArray();
                var section = Assert.Single(views, v => v.Id.StartsWith("section-"));
                var below = Assert.Single(views, v => v.Paper.MaxY < section.Paper.MinY
                    && v.Paper.MinX < section.Paper.Centre.X && v.Paper.MaxX > section.Paper.Centre.X);
                return below.Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>()
                    .Single(l => l.Size == RebarXSheet2.TitleMm).Text.Split(' ')[0];
            }
            Assert.Equal(BelowSection(pages[0]), BelowSection(pages[1]));
        }

        private static string DetailPrefix(string sectionId) => "cage-" + sectionId.Substring("section-".Length) + "-";

        private static IEnumerable<string> Inventory(PileTypeSchedule type)
        {
            var seen = new HashSet<(int, string, double, double)>();
            foreach (var cut in PileSections.CutsOf(type))
            {
                int cage = DetailItem.CageAt(type, cut.At);
                if (cut.Spiral != null && seen.Add((cage, "SPIRAL", cut.Spiral.Bar, cut.Spiral.Pitch)))
                {
                    var marks = type.SpiralZones.Where(z => z.Bar == cut.Spiral.Bar && z.Pitch == cut.Spiral.Pitch)
                        .SelectMany(z => PileSections.SpiralBars(type, z))
                        .Where(p => p.InCap ? cage == 1 && p.Row == cut.Spiral.Row : DetailItem.CageAt(type, p.To) == cage)
                        .Select(p => p.Mark).Distinct().OrderBy(m => m);
                    yield return cut.Letter + " SPIRAL " + string.Join(",", marks);
                }
                if (cut.Ring != null && seen.Add((cage, "RING", cut.Ring.Bar, 0)))
                {
                    var marks = type.Rings.Where(r => r.Placement.InCap ? cage == 1 :
                            r.Placement.Bar.Bar == cut.Ring.Bar && DetailItem.CageAt(type, r.At) == cage)
                        .Select(r => r.Mark).Distinct().OrderBy(m => m);
                    yield return cut.Letter + " RING " + string.Join(",", marks);
                }
            }
        }

        /// <summary>A cut after Z keeps every letter in its viewport prefix.</summary>
        [Fact]
        public void DetailPrefixKeepsTheWholeSectionLetter()
        {
            Assert.Equal("cage-AA-", DetailPrefix("section-AA"));
        }

        /// <summary>Exercise a short run at either end, between longer zones or filling the cage.</summary>
        [Theory]
        [InlineData("SPIRAL", 24, 500, 0)]
        [InlineData("SPIRAL", 3, 150, 11550)]
        [InlineData("SPIRAL", 4, 200, 11200)]
        [InlineData("SPIRAL", 2, 100, 11800)]
        [InlineData("SPIRAL", 8, 150, 5000)]
        [InlineData("SPIRAL", 2, 500, 11000)]
        [InlineData("SPIRAL", 25, 100, 0)]
        [InlineData("RING", 10, 100, 5500)]
        [InlineData("RING", 39, 100, 8100)]
        [InlineData("LONGITUDINAL", 119, 100, 50)]
        [InlineData("LONGITUDINAL", 2, 100, 11800)]
        [InlineData("RING", 4, 200, 11200)]
        [InlineData("LONGITUDINAL", 4, 200, 11200)]
        public async System.Threading.Tasks.Task ZoneSweep(string kind, int count, int length, int start)
        {
            var sample = await SheetTextFitTests.Book(11);
            foreach (bool alternate in new[] { true, false })
                foreach (var size in new[] { SheetSize.A3, SheetSize.A2, SheetSize.A1 })
                    CheckChain(sample, kind, count, length, start, alternate, size);
        }

        internal static void CheckZoneLeaders(string id, Viewport view, List<string> errors)
        {
            var transform = view.Transform;
            var dimensions = view.Scene.Layers.SelectMany(l => l.Primitives).OfType<Dimension>()
                .Where(d => d.Offset == 0 && d.From.X == d.To.X && d.From.X < 0);
            foreach (var d in dimensions)
            {
                var parts = d.Parts(transform.View);
                var label = parts.OfType<Label>().Single();
                var box = RebarXSheet2Tests.OnPaper(view, label, ZoneChainsTests.Font);
                double bottom = box.MinY + (label.Angle == 0 ? Label.DescentPerEm * label.Em : 0);
                var from = transform.ToPaper(d.From);
                var to = transform.ToPaper(d.To);
                if (bottom >= to.Y && box.MaxY <= from.Y) continue;
                double anchor = transform.ToPaper(label.Anchor).Y;
                bool linked = parts.OfType<Polyline>().Any(line =>
                {
                    var start = transform.ToPaper(line.Points.First());
                    var end = transform.ToPaper(line.Points.Last());
                    return Math.Abs(start.X - from.X) < 1e-6 && start.Y > to.Y && start.Y < from.Y &&
                        end.X < start.X && (Math.Abs(end.Y - anchor) < 1e-6 ||
                            Math.Abs(end.Y - box.MaxY - Label.HaloDip * 25.4 / 96) < 1e-6);
                });
                if (!linked) errors.Add($"{id} {d.Text} at {-1000*d.From.Y:0.##} to {-1000*d.To.Y:0.##} mm has no leader");
            }
        }

        private static void CheckChain(mbi.platform.editing.WorkbookSnapshot sample, string kind, int count, int length, int start, bool alternate, SheetSize size)
        {
            var ends = Enumerable.Range(0, count + 1).Select(i => start + i * length)
                .Concat(new[] { 0, 12000 }).Distinct().OrderBy(i => i).ToArray();
            var rows = Enumerable.Range(0, ends.Length - 1);
            var missing = new HashSet<double>();
            var type = ProjectPaperTests.ChainType(sample, kind, ends, alternate);
            string warning = "";
            var sheet = Elevation(size, type, message => warning = message);
            var view = sheet.Find(RebarXSheet2.ElevationId);
            var errors = new List<string>();
            CheckZoneLeaders(size.Name, view, errors);
            foreach (var part in sheet.Viewports.Skip(1))
            {
                var ink = NarrowSections.Ink(part, printed: true);
                if (!part.Paper.Inflate(1e-6, 1e-6).Contains(ink)) errors.Add(part.Id + " " + part.Paper + " ink " + ink);
                SheetWordsTests.Clear(size.Name, part, errors, size);
                if (!SheetFrame.Inside(size, SheetFrame.DefaultMarginMm).Contains(NarrowSections.Ink(part)))
                    errors.Add(part.Id + " outside frame");
            }
            Assert.True(errors.Count == 0, string.Join(" / ",errors));
            Assert.True(RebarXSheet3.Room(size).Contains(NarrowSections.Ink(view)), "Outside " + size.Name);
            var figures = view.Scene.Layers.SelectMany(l => l.Primitives).OfType<Dimension>().ToArray();
            foreach (int i in rows)
            {
                // A sliver above the first turn or ring has no steel and no dimension.
                string table = kind == "SPIRAL" ? PileTables.Spiral : kind == "RING" ? PileTables.Rings : PileTables.Longitudinal;
                if (type.Zones.Any(z => z.Table == table && z.From == ends[i] && z.To == ends[i + 1] && z.Marks?.Count == 0)) continue;
                string number = (ends[i + 1] - ends[i]).ToString();
                string name = $"{kind} {ends[i]}-{ends[i + 1]} mm ({number} mm)";
                bool drawn = figures.Any(d => Math.Abs(d.From.Y * 1000 + ends[i]) < .001 &&
                    Math.Abs(d.To.Y * 1000 + ends[i + 1]) < .001 && (d.Text == number || d.Text.EndsWith(" " + number)));
                Assert.True(drawn != warning.Contains(name), size.Name + " " + name + " " + warning);
                if (!drawn)
                {
                    Assert.Contains(name + " (", warning);
                    missing.Add(ends[i]);
                }
                if (size == SheetSize.A1 && count == 119) Assert.True(drawn, warning);
            }
            // Even a chain shorter than the paper can have leaders that cross a neighbour.
            // Compare the actual missing intervals against all four placements of each run.
            double ratio = RebarXSheet2.ElevationRatioOf(size, type);
            double down = ratio / RebarXSheet2.ElevationExaggeration(size, type);
            double foot = (12000 + Math.Max(PileBottom.Depth(type, 12000 / down), PileBottom.SteelBelowCage(type))) / down;
            var chain = new ZoneChains(type, ratio, down, 12100, 100 * ratio) { FullFigures = size != SheetSize.A1 };
            IEnumerable<PileZoneRow> zones = kind == "SPIRAL" ? PileScenes.SpiralZones(type).Where(z => !PileSections.Empty(type, PileTables.Spiral, z))
                : kind == "RING" ? PileScenes.RingZones(type).Where(z => !PileSections.Empty(type, PileTables.Rings, z))
                : PileScenes.LongitudinalZones(type);
            var active = zones.ToArray();
            foreach (var run in chain.Runs(active, foot, type.Cap == null ? double.NegativeInfinity : type.Cap.Embedment / down))
            {
                Assert.Equal(4, run.Options.Length);
                var intervals = active.Skip(run.Start).Take(run.Options[0].Length).ToArray();
                var omitted = intervals.Select(z => missing.Remove(z.From)).ToArray();
                Assert.Contains(run.Options, places => places.Select(double.IsNaN).SequenceEqual(omitted));
                int lost = omitted.Count(b => b);
                Assert.All(run.Options, places => Assert.True(lost <= places.Count(double.IsNaN), warning));
            }
            Assert.Empty(missing);
        }

        /// <summary>Use every place for a mark, retaining both ends and the original section letters.</summary>
        [Fact]
        public async System.Threading.Tasks.Task ZoneSweepMarkLimit()
        {
            var sample = await SheetTextFitTests.Book(11);
            var size = SheetSize.A3;
            bool full = false, over = false;
            foreach (int count in Enumerable.Range(35, 15).Concat(new[] { 120 }))
            {
                var ends = Enumerable.Range(0, count + 1).Select(i => i * 12000 / count).ToArray();
                var type = ProjectPaperTests.ChainType(sample, "SPIRAL", ends, true);
                var cuts = PileSections.CutsOf(type);
                string warning = "";
                var sheet = Elevation(size, type, message => warning = message);
                var words = sheet.Find(RebarXSheet2.ElevationId).Scene.Layers.SelectMany(l => l.Primitives)
                    .OfType<Label>().Select(l => l.Text).ToList();
                var missing = cuts.Where(c => !words.Contains(c.Letter)).ToList();
                if (missing.Count == 0) { full = true; continue; }
                Assert.Contains(cuts.Last().Letter, words);
                Assert.Contains(cuts.First().Letter, words);
                if (!over) Assert.Single(missing);
                over = true;
                Assert.Contains($"({missing.Count} of {cuts.Count})", warning);
                foreach (var cut in missing)
                    Assert.Contains(cut.Letter + " at " + ElevationScene.Level(type, cut.At), warning);
                Assert.Equal(cuts.Select(c => c.Letter), NarrowSections.Plan(size, type).SelectMany(p => p.Units).Select(u => u.Cut.Letter));
            }
            Assert.True(full && over);
        }

        /// <summary>Even a small shift can put a length over the next interval.</summary>
        [Fact]
        public void DisplacedZoneHasLeader()
        {
            int[] ends = { 0, 5000, 5200, 5360, 5460, 12000 };
            var type = Sample(1000, 12000, 5, ends: ends);
            foreach (var size in new[] { SheetSize.A3, SheetSize.A2, SheetSize.A1 })
            {
                var view = Elevation(size, type).Find(RebarXSheet2.ElevationId);
                Assert.Contains(view.Scene.Layers.SelectMany(l => l.Primitives).OfType<Dimension>(),
                    d => d.Text == "100" && Math.Abs(d.From.Y + 5.36) < 1e-6);
                var errors = new List<string>();
                CheckZoneLeaders(size.Name, view, errors);
                SheetWordsTests.Clear(size.Name, view, errors, size);
                Assert.Empty(errors);
            }
        }

        /// <summary>Refusal should reuse the options already measured for every cut.</summary>
        [Fact]
        public void OversizedAlternatingSections()
        {
            var type = Sample(10000, 32000, 320, alternate: true);
            var error = Assert.Throws<InvalidOperationException>(() => NarrowSections.Plan(SheetSize.A3, type));
            Assert.Contains("1:40", error.Message);
            Assert.Contains("mm more", error.Message);
        }

        private static PileTypeSchedule Sample(int diameter, int length, int zones, int pitch = 100, int stock = 12000, int bar = 12, int[] ends = null, bool alternate = false)
            => PileSchedule.Build(new PileProject(
                new PilePreferences(stock, 60, 48, 48, 100, projection: 40, bottomCover: 75),
                new[] { new PileTypeRow(0, "P1", diameter, 100, length, 1) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, length, 8, 16) },
                Enumerable.Range(0, zones).Select(i => new SpiralZoneRow(i, "P1", ends?[i] ?? i * length / zones,
                    ends?[i + 1] ?? (i + 1) * length / zones, bar, alternate && i % 2 != 0 ? 150 : pitch)).ToArray(),
                Array.Empty<RingZoneRow>(), Array.Empty<PileRow>())).Types.Single();

        private static mbi.platform.drawing.Sheet Elevation(SheetSize size, PileTypeSchedule type, Action<string> warning = null)
            => RebarXSheet2.Of(size, type, new TitleBlock("", "", "", "", "", "", "", "RX", null), Array.Empty<string>(),
                Array.Empty<Party>(), Array.Empty<Revision>(), Array.Empty<Reference>(), null,
                ProjectSheets.ScheduleOf(size, type), "v", _ => { }, zoneWarning: message => warning?.Invoke(message.Detail));

        /// <summary>A clipped word can claim spare paper but cannot take a neighbouring viewport.</summary>
        [Fact]
        public void HoldInkRespectsNeighbour()
        {
            SheetFont.From(SheetFontFile.Read);
            var origin = new Point2(0, 0);
            var word = new Label(default, origin, "RISE", 3.5, SizeUnit.Paper, LabelAlignment.MiddleLeft, 0, SheetRoles.Text);
            var scene = new Scene(origin, new[] { new Layer("text", SheetRoles.Text, new Primitive[] { word }, 0) }, 1, "v");
            var left = new Viewport("left", scene, RebarXSheet2.Placed(new Bounds(30, 30, 60, 60), 10, 1, new Point2(59, 45)));
            var right = new Viewport("right", scene, RebarXSheet2.Placed(new Bounds(62, 30, 92, 60), 10, 1, new Point2(65, 45)));
            var alone = new List<Viewport> { left };
            RebarXSheet2.HoldInk(SheetSize.A1, alone);
            Assert.True(alone[0].Paper.Intersects(right.Paper));

            var together = new List<Viewport> { left, right };
            RebarXSheet2.HoldInk(SheetSize.A1, together);
            Assert.Equal(left.Paper, together[0].Paper);
            Assert.Equal(right.Paper, together[1].Paper);
        }

        /// <summary>The short spiral at D needs more room for its rise on the separate sections sheet.</summary>
        [Fact]
        public async System.Threading.Tasks.Task SectionsPageHoldsShortRise()
        {
            var sample = await SheetTextFitTests.Book(11);
            var type = ProjectPaperTests.ChainType(sample, "SPIRAL", new[] { 0, 10000, 10500, 11000, 11500, 12000 }, true);
            var size = SheetSize.A1;
            int total = ProjectSheets.ScheduleOf(size, type);
            var pages = Enumerable.Range(0, RebarXSheet3.Count(size, type)).Select(page =>
                RebarXSheet3.Of(size, type, new TitleBlock("", "", "", "", "", "", "", "RX", null), Array.Empty<string>(),
                    Array.Empty<Party>(), Array.Empty<Revision>(), Array.Empty<Reference>(), null, total, "v", _ => { }, page: page));
            var detail = Assert.Single(pages.SelectMany(p => p.Viewports), v => v.Id == "details-D");
            Assert.True(detail.Paper.Contains(NarrowSections.Ink(detail, printed: true)));
        }

        /// <summary>A short rise uses main's diameter alignment on a shared details view.</summary>
        [Fact]
        public void ShortSpiralKeepsMainDiameterPosition()
        {
            var type = Sample(500, 10000, 1, pitch: 25, stock: 6000, bar: 10);
            var items = RebarXSheet2.Assign(PileSections.CutsOf(type), type)[0];
            var labels = DetailsScene.Draw(type, items, 10, "v").Layers.SelectMany(l => l.Primitives).OfType<Label>();
            // Coordinates from main's 1:10 spiral, measured in scene metres.
            Assert.Equal(0.36144774031149196, labels.Single(l => l.Text == "CENTRELINE DIAMETER").Anchor.X, 12);
        }

        /// <summary>A refused view has no reference on the elevation.</summary>
        [Fact]
        public void RefusedSectionsNeverPointToTheSchedule()
        {
            var size = SheetSize.A3;
            var type = Sample(10000, 20000, 0);
            var sheet = Elevation(size, type);
            var words = sheet.Viewports.SelectMany(v => v.Scene.Layers).SelectMany(l => l.Primitives).OfType<Label>();
            Assert.DoesNotContain(words, l => l.Text.StartsWith("SECTION") && l.Text.Contains("SEE SHEET"));
            Assert.Equal(2, RebarXSheet3.Count(size, type));
            Assert.Equal(4, ProjectSheets.ScheduleOf(size, type));
            var reason = Assert.Throws<InvalidOperationException>(() => RebarXSheet3.Pages(size, type));
            Assert.Contains("mm more", reason.Message);
        }

        /// <summary>Every short interval has either a readable figure or a warning.</summary>
        [Theory]
        [InlineData(60)]
        [InlineData(100)]
        [InlineData(160)]
        public void ShortZonesKeepReadableFigures(int count)
        {
            var size = count == 60 ? SheetSize.A3 : count == 100 ? SheetSize.A2 : SheetSize.A1;
            var type = Sample(1000, 200 * count, count);
            string warning = null;
            var sheet = Elevation(size, type, message => warning = message);
            Assert.Contains("Sheet 1", warning);
            if (count == 60)
            {
                Assert.Contains("55 repeated tie callouts", warning);
                Assert.Contains("for (04) from 0.40 m to 11.80 m below cut-off", warning);
            }
            var view = sheet.Find(RebarXSheet2.ElevationId);
            var errors = new List<string>();
            CheckZoneLeaders(size.Name, view, errors);
            SheetWordsTests.Clear(size.Name, view, errors, size);
            Assert.Empty(errors);
            Assert.True(RebarXSheet3.Room(size).Contains(NarrowSections.Ink(view)));
            var figures = view.Scene.Layers.SelectMany(l => l.Primitives).OfType<Dimension>().Where(d => d.Text == "200").ToList();
            Assert.NotEmpty(figures);
            Assert.Equal(count, figures.Count + warning.Split(new[] { "SPIRAL " }, StringSplitOptions.None).Length - 1);
            for (int i = 1; i < count; i += 2)
                Assert.Contains($"SPIRAL {i * 200}-{(i + 1) * 200} mm (200 mm)", warning);
            Assert.True(figures.Count < count);
            Assert.All(figures, d => Assert.Equal(size == SheetSize.A1 ? 2.5 : 3.5, d.Size));
        }

        /// <summary>The finer scale wins only when it needs no extra sheet.</summary>
        [Fact]
        public void OnePageAtTwentyBeatsTwoAtTen()
        {
            var type = Sample(1500, 20000, 0);
            Assert.Equal(2, NarrowSections.Plan(SheetSize.A3, type, 10).Count);
            var page = Assert.Single(NarrowSections.Plan(SheetSize.A3, type));
            Assert.Equal(2, page.Units.Count);
            Assert.Equal(20, page.Ratio);
        }
    }
}
