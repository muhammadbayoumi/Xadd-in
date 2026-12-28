using System;
using System.Globalization;
using System.IO;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.projects;
using mbi.platform.window;
using mbi.project.file;
using mbi.rebarx.pages;
using mbi.rebarx.project;
using mbi.rebarx.ui;
using mbi.window.core;
using mbi.window.pages;
using RebarX.Tests;
using RebarX.UI.Tests;
using Xunit;
using static mbi.rebarx.ui.RebarXTables;

namespace RebarX.Pages.Tests
{
    public class RebarXDetailsTests
    {
        private static readonly NumberFormatInfo Numbers = NumberFormatInfo.InvariantInfo;

        private static RebarXReads Case(int number, Action<RebarXReads, EditService> check = null)
        {
            string name = typeof(RebarXDetailsTests).Assembly.GetManifestResourceNames().Single(n => n.StartsWith($"Cases/{number:00}-"));
            string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".xlsx");
            var host = new NoHost();
            try
            {
                using (var from = typeof(RebarXDetailsTests).Assembly.GetManifestResourceStream(name))
                using (var to = File.Create(path)) from.CopyTo(to);
                var product = new RebarXProduct(() => DateTimeOffset.Now, SheetFontOfWindows.Read);
                using var projects = new Projects(new[] { product }, new ProjectFiles(), TextHasher.Instance, host, host, () => DateTimeOffset.Now, TimeSpan.Zero);
                var edits = projects.OpenAsync(path).Result.Project.Edits;
                var tables = edits.Current.Tables;
                var reads = All.ToDictionary(s => s, s => ReadResult.Of(tables[s.TableId]));
                var core = new RebarXReads(TextHasher.Instance, host, () => reads);
                check?.Invoke(core, edits);
                return core;
            }
            finally { File.Delete(path); }
        }

        private static FactsBody Show(RebarXRead read, TableSchema schema, int index = 0, NumberFormatInfo numbers = null)
        {
            var row = read.Reads[schema].Snapshot.Rows[index];
            var body = RebarXDetails.Of(read, schema == Piles ? "piles" : "cage",
                new PageSelection(schema.TableId, null, row.SheetRow), numbers ?? Numbers);
            Assert.Equal(FactsLook.Values, body.Look);
            Assert.Single(body.Sections);
            return body;
        }

        private static string Values(FactsBody body) => string.Join("|", body.Sections.Single().Facts.Select(f => f.Value));

        [Fact]
        public void Simple_pile_and_its_three_zones()
        {
            var read = Case(1).Current;
            var spiral = Show(read, SpiralZones);
            Assert.Equal("Spiral zone 1 · P1", spiral.Title);
            Assert.Equal("From–to|Shape code|A, outer diameter|B, pitch|Bar on one turn|Turns|Spiral length|Lap|Bars|C of a full bar|Bar marks",
                string.Join("|", spiral.Sections.Single().Facts.Select(f => f.Name)));
            Assert.Equal("0–9000 mm|77, helix|1000 mm|150 mm|3107.5 mm|62.5|194220 mm|576 mm (48d)|16 × 12000 + 1 × 11450 mm|3.862 turns|P1-02, P1-03", Values(spiral));
            Assert.Equal("One turn is measured along the helix: √((π(A − d))² + B²).", spiral.Sections.Single().Note);
            Assert.Contains("3107,5 mm", Values(Show(read, SpiralZones, numbers: CultureInfo.GetCultureInfo("de-DE").NumberFormat)));
            var bars = Show(read, LongitudinalZones);
            Assert.Equal("Longitudinal zone 1 · P1", bars.Title);
            Assert.Equal("0–9000 mm|12 H25|951 mm|221 mm|5890 mm²", Values(bars));
            var rings = Show(read, RingZones);
            Assert.Equal("Ring zone 1 · P1", rings.Title);
            Assert.Equal("0–9000 mm|905 mm|6|3850 mm|960 mm (48d)|P1-04", Values(rings));
            Assert.Equal("Cover is to the spiral; the bars sit inside it and the rings inside the bars.", rings.Sections.Single().Note);
            Assert.Equal(rings.Sections.Single().Note, bars.Sections.Single().Note);
            var pile = Show(read, Piles);
            Assert.Equal("Pile P-01", pile.Title);
            Assert.Equal("P1|1200 mm|9000 mm|1000.000 m|2000.000 m|-2.00 m|-11.10 m|-11.00 m|100 mm|PC1, 1500 mm thick|700.0 kg", Values(pile));
        }

        [Fact]
        public void Laps_belong_to_the_zone_where_they_start()
        {
            var read = Case(2).Current;
            Assert.EndsWith("|1500 mm (60d)", Values(Show(read, LongitudinalZones)));
            var spiral = Values(Show(read, SpiralZones));
            Assert.Contains("|122.7|", spiral);
            Assert.Contains("|20 × 12000 + 1 × 3100 + 13 × 12000 + 1 × 1175 mm|", spiral);
            read = Case(4).Current;
            Assert.DoesNotContain(Show(read, LongitudinalZones).Sections.Single().Facts, f => f.Name == "Lap");
            Assert.EndsWith("|12 H20|956 mm|227 mm|3770 mm²|1500 mm (60d)", Values(Show(read, LongitudinalZones, 1)));
            Assert.Contains("|905, 915 mm|", Values(Show(read, RingZones)));
            Assert.Contains("|3850, 3875 mm|", Values(Show(read, RingZones)));
            read = Case(16).Current;
            Assert.EndsWith("|26 H32 in bundles of 2|736 mm|113 mm|20910 mm²|1400 mm (43.75d)", Values(Show(read, LongitudinalZones)));
            var lower = Values(Show(read, LongitudinalZones, 1));
            Assert.Contains("|13 H32|", lower);
            Assert.EndsWith("|10455 mm²", lower);
        }

        [Fact]
        public void Missing_and_invalid_inputs()
        {
            Assert.Equal("0–9 mm|–|–|–|–|–|–|–|–", Values(Show(Case(18).Current, SpiralZones)));
            Assert.DoesNotContain(Show(Case(8).Current, Piles).Sections.Single().Facts, f => f.Name == "Pile cap");
            Assert.Contains("|-2.01 m|9091 mm|", Values(Show(Case(13).Current, Piles)));
            var reads = Case(1).Current.Reads.ToDictionary(p => p.Key, p => p.Value);
            reads[Piles] = ReadResult.Of(Sheet.Read(Piles, Sheet.Row("A", "P1", 10, 20, -2), Sheet.Row("B", "P9", 10, 20, -2, -11)));
            var read = RebarXRead.Of(reads, TextHasher.Instance);
            Assert.DoesNotContain(Show(read, Piles).Sections.Single().Facts, f => new[] { "Toe", "Cage bottom", "Below the cage" }.Contains(f.Name));
            Assert.Equal("P9|10.000 m|20.000 m|-2.00 m|-11.00 m", Values(Show(read, Piles, 1)));
        }

        [Fact]
        public void Empty_selection_uses_the_open_pages_words()
        {
            var read = Case(1).Current;
            var gone = new PageSelection(Piles.TableId, null, 999);
            var empty = RebarXDetails.Of(read, "cage", null, Numbers);
            Assert.Equal("Details", empty.Title);
            Assert.Equal("Select a zone to see its numbers here.", empty.None);
            Assert.Equal("Select a pile to see its numbers here.", RebarXDetails.Of(read, "piles", gone, Numbers).None);
            Assert.Equal("Select a pile to see its numbers here.", RebarXDetails.Of(read, "piles", new PageSelection(Piles.TableId, "new"), Numbers).None);
            Assert.Equal("Select a zone in Cage or a pile in Piles to see its numbers here.", RebarXDetails.Of(null, "settings", gone, Numbers).None);
        }

        [Fact]
        public void Every_zone_matches_its_table_cells()
        {
            foreach (int number in Enumerable.Range(1, 21))
                Case(number, CheckCells);
        }

        private static void CheckCells(RebarXReads core, EditService edits)
        {
            var results = new RebarXResults(core);
            foreach (var schema in new[] { LongitudinalZones, SpiralZones, RingZones })
            {
                var part = new TablePart(schema).WithDerived(RebarXDerived.ZoneSpans(schema, () => Numbers).Concat(results.ZoneColumns(schema)));
                using var session = new TableSession(edits, part, new EditNumbers(), Numbers);
                Assert.Equal(core.Current.Reads[schema].Snapshot.Rows.Count, session.Rows.Count);
                for (int i = 0; i < session.Rows.Count; i++)
                {
                    var details = Show(core.Current, schema, i).Sections.Single().Facts.ToDictionary(f => f.Name, f => f.Value);
                    var cells = session.CellsOf(session.Rows[i]).ToDictionary(c => c.Header, c => c.Text);
                    foreach (var column in part.Derived.Where(c => c.Header != "Bars"))
                    {
                        var value = cells[column.Header];
                        Assert.Equal(value == "–" || column.Unit == null ? value : value + " " + column.Unit, details[column.Header]);
                    }
                }
            }
        }
    }
}
