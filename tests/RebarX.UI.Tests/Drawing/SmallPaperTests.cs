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
            const string phase = "after";
            Directory.CreateDirectory(Path.Combine(folder, phase));
            Directory.CreateDirectory(Path.Combine(folder, "pictures"));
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
                for (int page = 1; page <= count; page++)
                {
                    string id = $"{n:00}-{size.Name}-{page}-" + (page == 1 ? "elevation" : "sections") + (n == 12 ? "-" + type.Mark : "");
                    string row = $"{n},{type.Mark},{size.Name},{page},{count},";
                    mbi.platform.drawing.Sheet sheet;
                    try
                    {
                        sheet = page == 1
                            ? RebarXSheet2.Of(size, type, title, Array.Empty<string>(), parties, revisions, refs, key, count + 1, "v")
                            : RebarXSheet3.Of(size, type, title, Array.Empty<string>(), parties, revisions, refs, key, count + 1, "v", page: page - 2);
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
                    if (size == SheetSize.A1 || n == 1 || n == 11 || n == 16)
                    {
                        string svg = SheetSvg.Write(sheet, ZoneChainsTests.Font, "s" + id);
                        if (size == SheetSize.A1)
                        {
                            File.WriteAllText(Path.Combine(folder, phase, id + ".svg"), svg);
                            originals.Add(id, Digest(Encoding.UTF8.GetBytes(svg)));
                        }
                        if (n == 1 || n == 11 || n == 16)
                        {
                            File.WriteAllText(Path.Combine(folder, "pictures", id + ".svg"),
                                svg.Replace("var(--drawing-ink)", "#000").Replace("var(--drawing-paper)", "#fff"));
                            foreach (var pile in key)
                                if (!svg.Contains(">" + pile.Pile.Row.Mark + "<")) failures.Add(id + " missing " + pile.Pile.Row.Mark);
                        }
                    }
                    if (size != SheetSize.A1)
                    {
                        cuts.AddRange(views.Where(v => v.Id.StartsWith("section-")).Select(v => v.Id));
                        if (page == 1) Assert.Null(RebarXSheet2.ScaleWarning(type, sheet));
                        RebarXSheet2Tests.AssertClear(type, sheet);
                        SheetTextFitTests.Check(id, sheet, failures, size);
                        SheetWordsTests.Clear(id, sheet.Viewports[0], failures);
                        var room = RebarXSheet3.Room(size);
                        var sections = views.Where(v => v.Id.StartsWith("section-") || v.Id.StartsWith("details-") || v.Id.StartsWith("cage-")).ToList();
                        if (sections.Count != 0) Assert.Single(sections.Select(v => v.Transform.Ratio).Distinct());
                        var head = sheet.Find(RebarXSheet2.HeadDetailSlot);
                        if (head != null)
                        {
                            pairs++;
                            Assert.Equal(head.Transform.Ratio, sheet.Find(RebarXSheet2.ToeDetailSlot).Transform.Ratio);
                            Assert.True(head.Transform.Ratio < RebarXSheet2.ElevationRatioOf(size, type), id + " small ends");
                        }
                        foreach (var view in views)
                        {
                            SheetWordsTests.Clear(id, view, failures);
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
            Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
        }
    }
}
