using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using mbi.platform;
using mbi.platform.drawing;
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
                int count = 1 + RebarXSheet3.Count(size, type);
                var cuts = new List<string>();
                int pairs = 0;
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
                            ? RebarXSheet2.Of(size, type, title, Array.Empty<string>(), parties, revisions, refs, key, count + 1, "v", _ => { })
                            : RebarXSheet3.Of(size, type, title, Array.Empty<string>(), parties, revisions, refs, key, count + 1, "v", _ => { }, page: page - 2);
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
                    if (page > 1 && sheet.Find(RebarXSheet2.HeadDetailSlot) != null) id = id.Replace("sections", "details");
                    log.WriteLine(row + "drawn,," + string.Join(" ", views.Select(v => FormattableString.Invariant($"{v.Id}={v.Transform.Ratio:R}"))));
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
                            var details = views.Where(v => v.Id.StartsWith("cage-" + cut.Id.Last() + "-"))
                                .OrderBy(v => v.Id).ToArray();
                            Label Caption(Viewport v) => v.Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>()
                                .Single(l => l.Size == RebarXSheet2.TitleMm);
                            string Kind(Viewport v) => Caption(v).Text.Split(' ')[0];
                            double TitleY(Viewport v) => v.Transform.ToPaper(Caption(v).Anchor).Y;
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
                    Assert.Equal(1, pairs);
                    Assert.Equal(PileSections.CutsOf(type).Select(RebarXSheet2.SectionId), cuts);
                }
            }
            // SHA-256 of the ordered, hex-encoded hashes of every pre-change A1 SVG.
            Assert.Equal(28, originals.Count);
            Assert.Equal("9FBFFB58BBA0CF1349F06A77B4F89EAAF4551A971EA81376B4CF580E879E7472",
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

            var pages = NarrowSections.Plan(SheetSize.A3, type);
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

    }
}
