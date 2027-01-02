using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using mbi.platform.drawing;
using mbi.platform.drawing.svg;
using mbi.rebarx.ui.drawing;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.platform.editing;
using Xunit;

namespace RebarX.UI.Tests.Drawing
{
    public class CageSectionsTests
    {
        [Fact]
        public void EveryCageHasItsSectionAndDistinctDetails()
        {
            var failures = new List<string>();
            var stacked = new HashSet<string>();
            for (int n = 1; n <= 27; n++)
            foreach (var type in ZoneChainsTests.Types(n))
            {
                var key = n.ToString("00") + "-" + type.Mark;
                var cuts = PileSections.CutsOf(type);
                foreach (var cage in Enumerable.Range(1, type.Cages.Count))
                    if (!cuts.Any(c => DetailItem.CageAt(type, c.At) == cage))
                        failures.Add($"{key} missing cage {cage}");

                // Two invalid input files still have preview cuts but no printable sheet.
                if (n == 13 || n == 18) continue;
                var sheet = PileBottomTests.Sheet(type);
                var views = sheet.Viewports.ToList();
                if (RebarXSheet3.Needed(SheetSize.A1, type))
                    foreach (var page in RebarXSheet3.Pages(SheetSize.A1, type)) views.AddRange(page.Viewports(type, "test"));
                foreach (var cut in cuts)
                {
                    var section = views.Single(v => v.Id == RebarXSheet2.SectionId(cut));
                    var details = views.SingleOrDefault(v => v.Id == RebarXSheet2.DetailsSlotId(cut));
                    var words = section.Scene.Layers.Single(l => l.Id == "callouts").Primitives.OfType<Label>();
                    var names = new HashSet<string>();
                    string heading = null;
                    foreach (var word in words)
                    {
                        if (word.Text == "MAIN BARS" || word.Text == "SPIRAL" || word.Text == "RING") heading = word.Text;
                        else if (!names.Add(heading + "/" + word.Text)) failures.Add($"{key} repeated {heading} / {word.Text}");
                    }
                    var labels = new[] { section, details }.Where(v => v != null).SelectMany(v =>
                        v.Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>().Select(l => (l.Text, Y: Math.Round(v.Transform.ToPaper(l.Anchor).Y, 5)))).ToArray();
                    foreach (var title in labels.Where(l => l.Text.Contains("CAGE ")))
                        if (!title.Text.Contains("CAGE " + DetailItem.CageAt(type, cut.At).ToString("00"))) failures.Add($"{key} wrong row {title.Text}");
                    // A wide pile has its spiral over its ring in one column: a whole detail higher, it has a line of its own.
                    double line = labels.Single(l => l.Text.StartsWith("SECTION ")).Y;
                    if (labels.Any(l => l.Text.Contains("CAGE ") && l.Y > line + 50)) stacked.Add(key);
                    labels = labels.Where(l => l.Y <= line + 50).ToArray();
                    foreach (var row in labels.Where(l => l.Text.StartsWith("SCALE") || l.Text.Contains("CAGE ") || l.Text.StartsWith("SECTION ")).GroupBy(l => l.Text.StartsWith("SCALE")))
                        if (row.Select(l => l.Y).Distinct().Count() > 1) failures.Add($"{key} baselines {string.Join(",",row)}");
                }
                var layouts = RebarXSheet3.Needed(SheetSize.A1, type) ? RebarXSheet3.Pages(SheetSize.A1, type) : new[] { RebarXSheet2.Layout.Of(SheetSize.A1, type).Sections };
                var seen = new HashSet<(int Cage, DetailKind Kind, double Bar, double? Pitch)>();
                foreach (var item in layouts.SelectMany(p => p.AllDetails))
                {
                    var id = (item.Cage(type), item.Kind, item.Zone.Bar, (item.Zone as SpiralZoneRow)?.Pitch);
                    if (!seen.Add(id)) failures.Add($"{key} duplicate {id}");
                }
                foreach (var cut in cuts)
                {
                    int cage = DetailItem.CageAt(type, cut.At);
                    if (cut.Spiral != null) Assert.Contains((cage, DetailKind.Spiral, cut.Spiral.Bar, (double?)cut.Spiral.Pitch), seen);
                    if (cut.Ring != null) Assert.Contains((cage, DetailKind.Ring, cut.Ring.Bar, (double?)null), seen);
                }
            }
            Assert.True(failures.Count == 0, string.Join("\n", failures));
            Assert.Equal(new[] { "10-P1", "12-P3" }, stacked.OrderBy(k => k));
        }

        [Fact]
        public void Case16Levels()
        {
            var cuts = PileSections.CutsOf(ZoneChainsTests.Types(16).Single());
            Assert.Equal(new double[] { 4450, 14900, 22900 }, cuts.Select(c => c.At));
        }

        [Theory]
        [InlineData(CageSections.EveryCage, 100, 150, 100, 1, 3)]
        [InlineData(CageSections.SameSteelOnce, 100, 150, 100, 1, 2)]
        [InlineData(CageSections.SameSteelOnce, 100, 150, 200, 1, 3)]
        [InlineData(CageSections.EveryCage, 100, 100, 100, 1, 1)]
        [InlineData(CageSections.EveryCage, 100, 100, 100, 2, 2)]    // the same bars, bundled lower down
        public void Steel_that_comes_back_or_is_bundled(CageSections sections, double top, double middle, double low, int bundle, int expected)
        {
            var type = PileSchedule.Build(new PileProject(
                new PilePreferences(12000, 60, 60, 60, 80, cover: 75, projection: 40, embedment: 75, maxLiftedCageLength: Example.AnyCage, cageSections: sections),
                new[] { new PileTypeRow(0, "P1", 1200, 75, 11000, 1) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 5000, 12, 25), new LongitudinalZoneRow(1, "P1", 5000, 11000, 12, 25, bundle) },
                new[] { new SpiralZoneRow(0, "P1", 0, 3000, 12, top), new SpiralZoneRow(1, "P1", 3000, 8000, 12, middle), new SpiralZoneRow(2, "P1", 8000, 11000, 12, low) },
                new[] { new RingZoneRow(0, "P1", 0, 11000, 20, 2000) },
                new[] { new PileRow(0, "P1-1", "P1", 1000, 2000, -2, -13) }, null)).Types.Single();
            Assert.Equal(expected, PileSections.CutsOf(type).Count);
        }

        [Fact]
        public void WholeLapAndShortClearStretches()
        {
            Assert.Equal((450.0, true), PileSections.OrdinaryCut(0, 900, Array.Empty<(double, double)>()));
            Assert.Equal((450.0, false), PileSections.OrdinaryCut(0, 1500,
                new[] { (0.0, 200.0), (300.0, 600.0), (1000.0, 1300.0) }));
            Assert.Equal((500.0, false), PileSections.OrdinaryCut(0, 2000,
                new[] { (0.0, 200.0), (300.0, 700.0), (1000.0, 2000.0) }));
        }

        [Fact]
        public void ShortFirstStretch()
        {
            var type = PileBottomTests.Type(new double?[] { null }, cage: 18000);
            var first = type.Laps.First().From;
            var shortZone = PileBottomTests.Type(new double?[] { null }, cage: 18000, runs: new[]
            {
                new LongitudinalZoneRow(0, "P1", 0, 250, 12, 25),
                new LongitudinalZoneRow(1, "P1", 250, 18000, 12, 25)
            });
            Assert.Equal((first + 250) / 2, PileSections.CutsOf(shortZone).First().At);
        }

        [Theory]
        [InlineData("Every cage", "None", 3)]
        [InlineData("Same steel once", "None", 2)]
        [InlineData("Every cage", "Where needed", 4)]
        [InlineData("Every cage", "Every lap", 5)]
        public async System.Threading.Tasks.Task Case16Pictures(string cages, string laps, int count)
        {
            var book = await SheetTextFitTests.Book(16);
            var row = book.Tables[PileTables.Settings].Rows.Single();
            object Value(string header)
            {
                if (header == "Cage sections") return cages;
                if (header == "Lap sections") return laps;
                var cell = row[header];
                if (cell.Kind == CellKind.Number) return cell.Number;
                if (cell.Kind == CellKind.Boolean) return cell.Boolean;
                return cell.Text;
            }
            var settings = Sheet.Read(RebarXTables.Settings, RebarXTables.Settings.Columns.Select(c => Value(c.Header)).ToArray());
            var copy = Sheet.Workbook(book.Tables.Values.Where(t => t.TableId != PileTables.Settings).Concat(new[] { settings }).ToArray());
            var type = Assert.Single(PileSchedule.Build(PileInput.Read(copy).Project).Types);
            var cuts = PileSections.CutsOf(type);
            var name = (cages == "Same steel once" ? cages : laps == "None" ? "Default" : laps).ToLowerInvariant().Replace(' ', '-');
            var folder = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "../../../bin/round-g")).FullName;
            void Save(mbi.platform.drawing.Sheet sheet, int page)
            {
                string id = "case16-" + name + "-" + page;
                File.WriteAllText(Path.Combine(folder, id + ".svg"), SheetSvg.Write(sheet, SheetFont.Read(out _), id)
                    .Replace("var(--drawing-ink)", "#000").Replace("var(--drawing-paper)", "#fff"));
            }
            Save(PileBottomTests.Sheet(type), 1);
            for (int page = 0; page < RebarXSheet3.Count(SheetSize.A1, type); page++)
                Save(RebarXSheet3.Of(SheetSize.A1, type, new TitleBlock("[Legal owner]", "[Project]", "[Client]", "[AB]", "[CD]", "[EF]", TitleBlock.DefaultStatus, "PRJ-RX", null),
                    new[] { "NOTE" }, Array.Empty<Party>(), Array.Empty<Revision>(), Array.Empty<Reference>(), null, RebarXSheet3.SheetsOf(SheetSize.A1, type), "v1", new List<string>().AddRange, page: page), page + 2);
            Assert.Equal(4450, cuts.First().At);
            Assert.Equal(count, cuts.Count);
        }

        [Fact]
        public void SettingsOfferBothSectionChoices()
        {
            var fields = RebarXTables.CoreColumns(mbi.rebarx.core.PileTables.Settings);
            Assert.Contains("CageSections", fields);
            Assert.Contains("LapSections", fields);
        }
    }
}
