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

        internal static RebarXReads Case(int number, Action<RebarXReads, EditService> check = null)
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
                new PageSelection(schema.TableId, row.Key, row.SheetRow), numbers ?? Numbers);
            Assert.Equal(FactsLook.Values, body.Look);
            if (schema == Piles) Assert.Equal(3, body.Sections.Count);
            else Assert.Empty(Assert.Single(body.Sections).Sketches);
            return body;
        }

        private static System.Collections.Generic.IReadOnlyList<Fact> NumbersOf(FactsBody body) => body.Sections[body.Sections.Count == 1 ? 0 : 1].Facts;

        private static string Values(FactsBody body) => string.Join("|", NumbersOf(body).Select(f => f.Value));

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
            Assert.DoesNotContain(NumbersOf(Show(Case(8).Current, Piles)), f => f.Name == "Pile cap");
            Assert.Contains("|-2.01 m|9091 mm|", Values(Show(Case(13).Current, Piles)));
            var reads = Case(1).Current.Reads.ToDictionary(p => p.Key, p => p.Value);
            reads[Piles] = ReadResult.Of(Sheet.Read(Piles, Sheet.Row("A", "P1", 10, 20, -2), Sheet.Row("B", "P9", 10, 20, -2, -11)));
            var read = RebarXRead.Of(reads, TextHasher.Instance);
            Assert.DoesNotContain(NumbersOf(Show(read, Piles)), f => new[] { "Toe", "Cage bottom", "Below the cage" }.Contains(f.Name));
            Assert.Equal("P9|10.000 m|20.000 m|-2.00 m|-11.00 m", Values(Show(read, Piles, 1)));
        }

        // The simple pile with some tables typed anew, and one of its settings.
        internal static RebarXRead Typed(string setting, object choice, params (TableSchema Table, object[][] Rows)[] tables)
        {
            var reads = Case(1).Current.Reads.ToDictionary(p => p.Key, p => p.Value);
            var row = reads[Settings].Snapshot.Rows[0];
            object Cell(string header) => header == setting ? choice : row[header].Kind switch
            {
                CellKind.Number => row[header].Number,
                CellKind.Boolean => row[header].Boolean,
                CellKind.Empty => null,
                _ => row[header].Text
            };
            reads[Settings] = ReadResult.Of(Sheet.Read(Settings, Settings.Columns.Select(c => Cell(c.Header)).ToArray()));
            foreach (var (table, rows) in tables) reads[table] = ReadResult.Of(Sheet.Read(table, rows));
            return RebarXRead.Of(reads, TextHasher.Instance);
        }

        private static string Of(FactsBody body, string name) => NumbersOf(body).SingleOrDefault(f => f.Name == name)?.Value;

        [Fact]
        public void A_full_bar_is_one_with_another_after_it_in_its_cage()
        {
            var read = Typed(null, null, (PileTypes, new[] { Sheet.Row("P1", 600, 75, 20000, 1) }),
                (LongitudinalZones, new[] { Sheet.Row("P1", 1, 20000, 8, 20) }),
                (SpiralZones, new[] { Sheet.Row("P1", 1, 10300, 10, 200), Sheet.Row("P1", 2, 2000, 10, 200), Sheet.Row("P1", 3, 7700, 10, 200) }),
                (RingZones, new[] { Sheet.Row("P1", 1, 20000, 16, 2000) }));
            var crossing = Show(read, SpiralZones, 1);
            Assert.Equal("1 × 7250 + 1 × 7700 mm", Of(crossing, "Bars"));
            Assert.Null(Of(crossing, "C of a full bar"));
            Assert.Equal("8.592 turns", Of(Show(read, SpiralZones), "C of a full bar"));
        }

        [Fact]
        public void A_lap_above_the_pile_head_is_the_top_zones()
        {
            var tables = new[] { (PileTypes, new[] { Sheet.Row("P1", 1200, 75, 11500, 1) }), (LongitudinalZones, new[] { Sheet.Row("P1", 1, 11500, 12, 25) }),
                (SpiralZones, new[] { Sheet.Row("P1", 1, 11500, 12, 150) }), (RingZones, new[] { Sheet.Row("P1", 1, 11500, 20, 2000) }) };
            var read = Typed("Full stock bars", "From bottom", tables);
            Assert.Contains(read.Schedule.Types[0].Lines.SelectMany(line => line.Laps), l => l.From < 0);
            Assert.Equal("1500 mm (60d)", Of(Show(read, LongitudinalZones), "Lap"));
        }

        [Fact]
        public void Marks_are_written_and_matched_as_the_core_does()
        {
            var read = Typed(null, null, (PileTypes, new[] { Sheet.Row(null, 999, 75, 5000, 1), Sheet.Row(1.1, 1200, 75, 9000, 1), Sheet.Row(1.1, 900, 75, 8000, 1) }),
                (SpiralZones, new[] { Sheet.Row(1.1, null, 9000, 12, 150), Sheet.Row(null, 2, 9000, 12, 150) }),
                (PileCaps, new[] { Sheet.Row(null, 777), Sheet.Row(3.3, 1500), Sheet.Row(3.3, 900), Sheet.Row("PC9", "thick") }),
                (Piles, new[]
                {
                    Sheet.Row(2.2, 1.1, null, null, null, null, null, null, 3.3), Sheet.Row("A", Sheet.Error(2042), null, null, -2, -20, null, null, Sheet.Error(2042)),
                    Sheet.Row("B", null, null, null, null, null, null, null, "PC9"), Sheet.Row("C"), Sheet.Row(null, "P9")
                }));
            Assert.Equal("Spiral zone · 1.1", Show(read, SpiralZones).Title);
            Assert.Equal("Spiral zone 2", Show(read, SpiralZones, 1).Title);
            var pile = Show(read, Piles);
            Assert.Equal("Pile 2.2", pile.Title);
            Assert.StartsWith("1.1|1200 mm|9000 mm|3.3, 1500 mm thick|", Values(pile));
            Assert.Equal("#N/A|-2.00 m|-20.00 m|#N/A", Values(Show(read, Piles, 1)));
            Assert.Equal("PC9", Values(Show(read, Piles, 2)));
            Assert.Equal("Pile", Show(read, Piles, 4).Title);
            var bare = RebarXDetails.Of(read, "piles", new PageSelection(Piles.TableId, "C", read.Reads[Piles].Snapshot.Rows[3].SheetRow), Numbers);
            Assert.Equal(("Pile C", "This pile has no numbers yet."), (bare.Title, bare.Sections[1].Note));
        }

        [Fact]
        public void Levels_stand_only_with_a_cage_and_have_no_minus_zero()
        {
            RebarXRead With(double cage, double cut, double toe) =>
                Typed(null, null, (PileTypes, new[] { Sheet.Row("P1", 1200, 75, cage, 1) }), (Piles, new[] { Sheet.Row("A", "p1", null, null, cut, toe) }));
            Assert.Null(Of(Show(With(0, -2, -11), Piles), "Cage bottom"));
            Assert.Equal("0 mm", Of(Show(With(9000, -2.12, -11.12), Piles), "Below the cage"));
        }

        [Fact]
        public void Empty_selection_uses_the_open_pages_words()
        {
            var read = Case(1).Current;
            var gone = new PageSelection(Piles.TableId, null, 999);
            var empty = RebarXDetails.Of(read, "cage", null, Numbers);
            Assert.Equal("Details", empty.Title);
            Assert.Equal("Select a zone to see its numbers here.", empty.None);
            Assert.Equal("Select a pile to see its numbers here.", RebarXDetails.Of(read, "piles", gone, Numbers).Sections[0].Note);
            Assert.Equal("Select a pile to see its numbers here.", RebarXDetails.Of(read, "piles", new PageSelection(Piles.TableId, "new"), Numbers).Sections[0].Note);
            Assert.Equal("Select a zone in Cage or a pile in Piles to see its numbers here.", RebarXDetails.Of(null, "settings", gone, Numbers).None);
        }

        [Fact]
        public void Every_zone_matches_its_table_cells()
        {
            foreach (int number in Enumerable.Range(1, 21))
                Case(number, CheckCells);
        }

        private static string Total(string bars) => !bars.Contains(" × ") ? bars : bars.Replace(" mm", "").Split(new[] { " + " }, StringSplitOptions.None)
            .Sum(b => int.Parse(b.Split(' ')[0], Numbers)).ToString(Numbers);

        [Fact]
        public void A_spiral_zone_that_makes_no_turn_has_no_bars_as_in_its_table()
        {
            var read = Typed(null, null, (SpiralZones, new[] { new object[] { "P1", 1, 50, 12, 150 }, new object[] { "P1", 2, 8950, 12, 150 } }));
            Assert.True(read.TryZone(SpiralZones.TableId, 0, out _, out var zone));
            Assert.Empty(zone.Placements);
            Assert.Equal("0", Of(Show(read, SpiralZones), "Bars"));
        }

        [Theory]
        [InlineData(false, "COVER TO THE SPIRAL: 100 mm.", "Cover is to the spiral; the bars sit inside it and the rings inside the bars.")]
        [InlineData(true, "COVER TO THE MAIN BARS: 100 mm.", "Cover is to the main bars; the rings sit inside them.")]
        public void What_the_cover_is_to_is_said_as_on_the_sheet(bool leftOut, string sheet, string note)
        {
            var read = Typed(null, null, leftOut ? new[] { (SpiralZones, Array.Empty<object[]>()) } : Array.Empty<(TableSchema, object[][])>());
            Assert.Contains(sheet, mbi.rebarx.core.SheetNotes.Lines(read.TypeAt(0), read.Schedule.Preferences, Array.Empty<string>()));
            foreach (var schema in new[] { LongitudinalZones, RingZones }) Assert.Equal(note, Show(read, schema).Sections.Single().Note);
        }

        [Fact]
        public void The_chosen_row_is_found_by_its_key_where_another_stands_at_its_place()
        {
            var read = Case(12).Current;
            var rows = read.Reads[Piles].Snapshot.Rows;
            string At(string key, int place) => RebarXDetails.Of(read, "piles", new PageSelection(Piles.TableId, key, rows[place].SheetRow), Numbers).Title;
            Assert.Equal("Pile " + rows[0].Key, At(rows[0].Key, 0));
            Assert.Equal("Pile " + rows[0].Key, At(rows[0].Key, 1)); // A row was added above it.
            Assert.Equal("Details", At("gone", 1));
            Assert.Equal("Details", At(null, 1));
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
                    foreach (var column in part.Derived)
                    {
                        var value = cells[column.Header];
                        // The table gives the number and the last length, Details each length: the number is one.
                        if (column.Header == "Bars")
                        {
                            Assert.Equal(value.Split(' ')[0], Total(details["Bars"]));
                            continue;
                        }
                        Assert.Equal(value == "–" || column.Unit == null ? value : value + " " + column.Unit, details[column.Header]);
                    }
                }
            }
        }
    }
}
