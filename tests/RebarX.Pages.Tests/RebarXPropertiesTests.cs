using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using mbi.platform.drawing;
using mbi.platform.editing;
using mbi.platform.projects;
using mbi.platform.window;
using mbi.project.file;
using mbi.rebarx.pages;
using mbi.rebarx.project;
using mbi.rebarx.ui;
using mbi.rebarx.ui.drawing;
using mbi.window.core;
using mbi.window.pages;
using RebarX.Tests;
using RebarX.UI.Tests;
using Xunit;
using static mbi.rebarx.ui.RebarXTables;
using Sheet = RebarX.UI.Tests.Sheet;

namespace RebarX.Pages.Tests
{
    public class RebarXPropertiesTests
    {
        private static readonly NumberFormatInfo Numbers = NumberFormatInfo.InvariantInfo;

        internal static RebarXReads Case(int number, Action<RebarXReads, EditService> check = null)
        {
            string name = typeof(RebarXPropertiesTests).Assembly.GetManifestResourceNames().Single(n => n.StartsWith($"Cases/{number:00}-"));
            string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".xlsx");
            var host = new NoHost();
            try
            {
                using (var from = typeof(RebarXPropertiesTests).Assembly.GetManifestResourceStream(name))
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

        private static string Page(TableSchema schema) =>
            schema == Piles ? "piles" : schema == PileTypes ? "pile-types" : schema == PileCaps ? "pile-caps" : "cage";

        // Values and their note always come first. Only the selected spiral can add a drawing section.
        private static FactsBody Show(RebarXRead read, TableSchema schema, int index = 0, NumberFormatInfo numbers = null)
        {
            var row = read.Reads[schema].Snapshot.Rows[index];
            var body = RebarXProperties.Of(read, Page(schema), new PageSelection(schema.TableId, row.Key, row.SheetRow), numbers ?? Numbers);
            Assert.Equal(FactsLook.Values, body.Look);
            Assert.Empty(body.Sections[0].Sketches);
            if (schema == SpiralZones && body.Sections.Count == 2)
            {
                Assert.NotEmpty(body.Sections[1].Sketches);
                Assert.Empty(body.Sections[1].Facts);
            }
            else Assert.Single(body.Sections);
            return body;
        }

        private static IReadOnlyList<Fact> NumbersOf(FactsBody body) => body.Sections[0].Facts;

        private static string Values(FactsBody body) => string.Join("|", NumbersOf(body).Select(f => f.Value));

        [Theory]
        [InlineData(0, "H16", "03", 800, 116.71, "Head", "01", 75, 99)]
        [InlineData(1, "H12", "06", 600, 87.65, "Toe", "03", 24882, 24900)]
        public void TP1_properties_draw_the_scheduled_bar_its_lap_and_only_the_closed_end(int index, string size,
            string mark, int lap, double degrees, string end, string cage, int from, int to)
        {
            var sketches = Show(Case(16).Current, SpiralZones, index).Sections[1].Sketches;
            Assert.Equal(new[] { $"Elevation · {size} · Bar {mark}", $"Internal lap in plan · Bar {mark}",
                $"{end} · Closing turns · Cage {cage}" }, sketches.Select(s => s.Caption));
            var steel = sketches[0].Scene.Layers.Single().Primitives.OfType<Polyline>().ToArray();
            Assert.Contains(steel, p => p.Stroke.Kind == LineKind.Dashed && p.Stroke.Role == PileRoles.Spiral);
            Assert.Contains(steel, p => p.Stroke.Kind == LineKind.Solid && p.Stroke.Role == PileRoles.Spiral);
            Assert.Contains(steel, p => p.Stroke.Role == PileRoles.Lap);
            var arc = sketches[1].Scene.Layers.Single().Primitives.OfType<Arc>().Single(a => a.Stroke.Role == PileRoles.Lap);
            Assert.Equal(degrees, arc.SweepAngle * 180 / Math.PI, 2);
            Assert.Contains(lap + " mm lap", sketches[1].Says);
            var closing = sketches[2];
            Assert.Contains("+1.5 turns", closing.Says);
            Assert.Contains($"{to - from} mm axial", closing.Says);
            Assert.Contains($"{from}–{to} mm", closing.Says);
            var turns = closing.Scene.Layers.Single().Primitives.OfType<Polyline>().ToList();
            Assert.Equal(5, turns.Count); // Three closing halves and one adjacent pitched turn.
            for (int i = 1; i < turns.Count; i++)
            {
                Assert.Equal(turns[i - 1].Points.Last().X, turns[i].Points[0].X, 6);
                Assert.Equal(turns[i - 1].Points.Last().Y, turns[i].Points[0].Y, 6);
            }
        }

        [Fact]
        public void The_two_ends_of_a_single_cage_are_drawn_and_use_the_windows_number_format()
        {
            var sketches = Show(Case(1).Current, SpiralZones, numbers: CultureInfo.GetCultureInfo("de-DE").NumberFormat)
                .Sections[1].Sketches;
            Assert.Contains(sketches, s => s.Caption.StartsWith("Head") && s.Says.Contains("+1,5 turns"));
            Assert.Contains(sketches, s => s.Caption.StartsWith("Toe") && s.Says.Contains("+1,5 turns"));
        }

        [Fact]
        public void Turning_off_the_end_turns_keeps_the_stock_piece_and_lap_only()
        {
            var sketches = Show(Typed("Spiral end turns", "None"), SpiralZones).Sections[1].Sketches;
            Assert.Equal(2, sketches.Count);
            Assert.StartsWith("Elevation", sketches[0].Caption);
            Assert.StartsWith("Internal lap", sketches[1].Caption);
        }

        [Fact]
        public void Joint_turns_are_distinct_from_head_and_toe()
        {
            var read = Typed("Spiral at a cage joint", "Closing turns",
                (PileTypes, new[] { Sheet.Row("P1", 1200, 75, 18000, 1) }),
                (LongitudinalZones, new[] { Sheet.Row("P1", 1, 18000, 12, 25) }),
                (SpiralZones, new[] { Sheet.Row("P1", 1, 18000, 12, 150) }),
                (RingZones, new[] { Sheet.Row("P1", 1, 18000, 20, 2000) }));
            var sketches = Show(read, SpiralZones).Sections[1].Sketches;
            Assert.Equal(new[] { "Head · Closing turns · Cage 01", "Lower joint · Closing turns · Cage 01",
                "Upper joint · Closing turns · Cage 02", "Toe · Closing turns · Cage 02" },
                sketches.Where(s => s.Caption.Contains("Closing turns")).Select(s => s.Caption));
        }

        [Fact]
        public void Simple_pile_and_its_three_zones()
        {
            var read = Case(1).Current;
            var spiral = Show(read, SpiralZones);
            Assert.Equal("Spiral zone 1 · P1", spiral.Title);
            Assert.Equal("From–to|Shape code|A, outer diameter|B, pitch|Bar on one turn|Turns|Spiral length|Lap|Bars|C of a full bar|Bar marks",
                string.Join("|", NumbersOf(spiral).Select(f => f.Name)));
            Assert.Equal("0–9000 mm|77, helix|1000 mm|150 mm|3107.5 mm|62.5|194220 mm|576 mm (48d)|16 × 12000 + 1 × 11450 mm|3.862 turns|P1-02, P1-03", Values(spiral));
            Assert.Equal("One turn is measured along the helix: √((π(A − d))² + B²).", spiral.Sections[0].Note);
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
            // Today's values, in one section that holds them alone: no sketch above them, no words under them, and no empty line.
            Assert.Equal("Type|Diameter|Cage length|Easting|Northing|Cut-off|Toe|Cage bottom|Below the cage|Pile cap|Mass per pile",
                string.Join("|", NumbersOf(pile).Select(f => f.Name)));
            Assert.Null(pile.None);
            Assert.Equal((null, null), (pile.Sections.Single().Title, pile.Sections.Single().Note));
            Assert.Empty(pile.Sections.Single().Sketches);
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
            Assert.DoesNotContain(crossing.Sections[1].Sketches, s => s.Caption.Contains("Internal lap"));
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
            var bare = RebarXProperties.Of(read, "piles", new PageSelection(Piles.TableId, "C", read.Reads[Piles].Snapshot.Rows[3].SheetRow), Numbers);
            // A row with a mark alone has no values yet.
            Assert.Equal(("Pile C", "This row has no values yet."), (bare.Title, bare.Sections[0].Note));
            Assert.Empty(bare.Sections[0].Facts);
        }

        [Fact]
        public void Marks_are_typed_as_the_core_reads_them_in_the_titles_of_types_and_caps()
        {
            var read = Typed(null, null, (PileTypes, new[] { Sheet.Row(1.1, 1200, 75, 9000, 1), Sheet.Row(null, 999, 75, 5000, 1) }),
                (PileCaps, new[] { Sheet.Row(3.3, 1500), Sheet.Row(null, 777) }));
            Assert.Equal("Pile type 1.1", Show(read, PileTypes).Title);
            Assert.Equal("Pile type", Show(read, PileTypes, 1).Title);
            Assert.Equal("1200 mm", Values(Show(read, PileTypes)).Split('|').First());
            Assert.Equal("Pile cap 3.3", Show(read, PileCaps).Title);
            Assert.Equal("Pile cap", Show(read, PileCaps, 1).Title);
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
        public void No_row_says_so_in_the_words_of_the_page_in_front()
        {
            var read = Case(1).Current;
            var gone = new PageSelection(Piles.TableId, null, 999);
            string elsewhere = "Select a row in Pile types, Cage, Piles, or Pile caps to see its properties.";
            foreach (var (page, words) in new[]
            {
                ("pile-types", "Select a pile type to see its properties."), ("cage", "Select a zone to see its properties."),
                ("piles", "Select a pile to see its properties."), ("pile-caps", "Select a pile cap to see its properties."),
                ("schedule", elsewhere), ("drawing", elsewhere), ("settings", elsewhere), (null, elsewhere)
            })
            {
                // A row that was just removed, and no read at all.
                foreach (var body in new[] { RebarXProperties.Of(read, page, gone, Numbers), RebarXProperties.Of(null, page, null, Numbers) })
                {
                    Assert.Equal(("Properties", words), (body.Title, body.None));
                    Assert.Equal(FactsLook.Values, body.Look);
                    Assert.Empty(body.Sections);
                }
            }
            // The New line, and a row of a table that is not the page in front's.
            Assert.Equal("Select a pile to see its properties.", RebarXProperties.Of(read, "piles", new PageSelection(Piles.TableId, "new"), Numbers).None);
            Assert.Equal("Select a pile to see its properties.", RebarXProperties.Of(read, "piles", null, Numbers).None);
            Assert.Equal("Select a pile type to see its properties.",
                RebarXProperties.Of(read, "pile-types", new PageSelection(Piles.TableId, "P-01", 5), Numbers).None);
        }

        [Fact]
        public void Every_zone_matches_its_table_cells()
        {
            foreach (int number in Enumerable.Range(1, 21))
                Case(number, CheckCells);
        }

        [Fact]
        public void Every_type_matches_its_table_cells()
        {
            foreach (int number in Enumerable.Range(1, 21))
                Case(number, (core, edits) => CheckTypeCells(core, edits, Numbers));
            // With a decimal comma too, as the table shows them.
            Case(12, (core, edits) => CheckTypeCells(core, edits, CultureInfo.GetCultureInfo("de-DE").NumberFormat));
        }

        private static string Total(string bars) => !bars.Contains(" × ") ? bars : bars.Replace(" mm", "").Split(new[] { " + " }, StringSplitOptions.None)
            .Sum(b => int.Parse(b.Split(' ')[0], Numbers)).ToString(Numbers);

        [Fact]
        public void A_spiral_zone_that_makes_no_turn_has_no_bars_as_in_its_table()
        {
            var read = Typed(null, null, (SpiralZones, new[] { new object[] { "P1", 1, 50, 12, 150 }, new object[] { "P1", 2, 8950, 12, 150 } }));
            Assert.True(read.TryZone(SpiralZones.TableId, 0, out _, out var zone));
            Assert.Empty(zone.Placements);
            Assert.Single(Show(read, SpiralZones).Sections);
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
            string At(string key, int place) => RebarXProperties.Of(read, "piles", new PageSelection(Piles.TableId, key, rows[place].SheetRow), Numbers).Title;
            Assert.Equal("Pile " + rows[0].Key, At(rows[0].Key, 0));
            Assert.Equal("Pile " + rows[0].Key, At(rows[0].Key, 1)); // A row was added above it.
            Assert.Equal("Properties", At("gone", 1));
            Assert.Equal("Properties", At(null, 1));
        }

        [Fact]
        public void Two_rows_with_one_name_show_the_one_the_user_is_on()
        {
            var read = Typed(null, null, (PileTypes, new[] { Sheet.Row("P1", 1200, 75, 9000, 1), Sheet.Row("P1", 900, 50, 8000, 2) }),
                (PileCaps, new[] { Sheet.Row("PC1", 1500), Sheet.Row("PC1", 1800) }), (Piles, Array.Empty<object[]>()));
            // The selection carries a name and a sheet row: of two rows with one name, the one at that place
            // is the user's.
            string At(TableSchema schema, int index)
            {
                var rows = read.Reads[schema].Snapshot.Rows;
                var body = RebarXProperties.Of(read, Page(schema), new PageSelection(schema.TableId, rows[1].Key, rows[index].SheetRow), Numbers);
                return NumbersOf(body).First().Value;
            }
            Assert.Equal(new[] { "1200 mm", "900 mm" }, new[] { At(PileTypes, 0), At(PileTypes, 1) });
            Assert.Equal(new[] { "1500 mm", "1800 mm" }, new[] { At(PileCaps, 0), At(PileCaps, 1) });
        }

        [Fact]
        public void A_pile_cap_shows_its_thickness_and_how_many_piles_name_it()
        {
            var read = Typed(null, null,
                (PileCaps, new[] { Sheet.Row("PC1", 1500), Sheet.Row("pc2", 900), Sheet.Row(3.3, 800), Sheet.Row("PC4"), Sheet.Row("PC5", 700) }),
                (Piles, new[]
                {
                    Sheet.Row("A", "P1", null, null, -2, -11, null, null, "pc1"), Sheet.Row("B", "P1", null, null, -2, -11, null, null, " PC1 "),
                    Sheet.Row("C", "P1", null, null, -2, -11, null, null, "PC2"), Sheet.Row("D", "P1", null, null, -2, -11, null, null, 3.3),
                    Sheet.Row("E", "P1", null, null, -2, -11, null, null, null), Sheet.Row("F", "P1", null, null, -2, -11, null, null, "PC1 ")
                }));
            var body = Show(read, PileCaps);
            Assert.Equal("Pile cap PC1", body.Title);
            Assert.Equal("Thickness|Piles", string.Join("|", NumbersOf(body).Select(f => f.Name)));
            Assert.Equal("1500 mm|3", Values(body));
            Assert.Equal((null, null), (body.None, body.Sections.Single().Note));
            // One cap, as the core reads names: letter case and the spaces around one are nothing.
            Assert.Equal("Pile cap pc2", Show(read, PileCaps, 1).Title);
            Assert.Equal("900 mm|1", Values(Show(read, PileCaps, 1)));
            Assert.Equal("Pile cap 3.3", Show(read, PileCaps, 2).Title);
            Assert.Equal("800 mm|1", Values(Show(read, PileCaps, 2)));
            // A row with its name alone has no values yet.
            Assert.Equal(("Pile cap PC4", "This row has no values yet."),
                (Show(read, PileCaps, 3).Title, Show(read, PileCaps, 3).Sections.Single().Note));
            // A cap that no pile names.
            Assert.Equal("700 mm|0", Values(Show(read, PileCaps, 4)));
        }

        [Fact]
        public void A_pile_type_shows_its_own_values_then_what_comes_of_them()
        {
            // Case 1's P1: its Cover, Bottom cover and Pile count are blank, and each shows what is used, as the
            // table's cells do.
            var body = Show(Case(1).Current, PileTypes);
            var names = new List<string> { "Diameter", "Cover", "Cage length", "Bottom cover" };
            var values = new List<string> { "1200 mm", "100 mm", "9000 mm", "100 mm" };
            // A blank CSL tube count follows the Diameter, where the build shows the column.
            if (RebarXTables.ShowsUnreadInputs)
            {
                names.Add("CSL tube count");
                values.Add("4");
            }
            names.AddRange(new[] { "Pile count", "Mass per pile", "Mass", "Checks" });
            values.AddRange(new[] { "4", "700.0 kg", "2800.0 kg", "OK" });
            Assert.Equal("Pile type P1", body.Title);
            Assert.Equal(names, NumbersOf(body).Select(f => f.Name));
            Assert.Equal(values, NumbersOf(body).Select(f => f.Value));
            Assert.Equal((null, null), (body.None, body.Sections.Single().Note));
        }

        [Fact]
        public void A_blank_cover_shows_what_is_used_as_the_table_does()
        {
            // What Properties says of a type's two covers; a Cover it shows nothing of is null.
            (string Cover, string Bottom) Covers(RebarXRead read)
            {
                var facts = NumbersOf(Show(read, PileTypes));
                return (facts.FirstOrDefault(f => f.Name == "Cover")?.Value, facts.Single(f => f.Name == "Bottom cover").Value);
            }
            RebarXRead Type(string setting, object ofSettings, object own) =>
                Typed(setting, ofSettings, (PileTypes, new[] { Sheet.Row("P1", 1200, own, 9000, 1) }));
            // Case 1's Settings give 100 mm for each: a type that says none of its own shows them, as the table's
            // italics do.
            Assert.Equal(("100 mm", "100 mm"), Covers(Type(null, null, null)));
            // A Cover of the type's own stands.
            Assert.Equal(("75 mm", "100 mm"), Covers(Type(null, null, 75)));
            Assert.Equal(("60 mm", "100 mm"), Covers(Type("Cover", 60, null)));
            // A Settings Cover that is no number shows nothing, and a blank Settings Bottom cover is the core's 75 mm.
            Assert.Equal((null, "100 mm"), Covers(Type("Cover", null, null)));
            Assert.Equal(("100 mm", "75 mm"), Covers(Type("Bottom cover", null, null)));
        }

        [Fact]
        public void A_row_with_its_name_alone_has_no_values_yet()
        {
            var read = Typed(null, null, (PileTypes, new[] { Sheet.Row("P4"), Sheet.Row("P5", 800, null, 4000, null) }),
                (PileCaps, new[] { Sheet.Row("PC9") }),
                (Piles, new[]
                {
                    Sheet.Row("A", "p4", null, null, -2, -11, null, null, "pc9"), Sheet.Row("B", " P4 ", null, null, -2, -11, null, null, null),
                    Sheet.Row("C", "P5", null, null, -2, -11, null, null, null)
                }));
            // Though two piles name the type and one the cap, and Settings gives covers that a blank cell shows.
            Assert.Equal(("Pile type P4", "This row has no values yet."),
                (Show(read, PileTypes).Title, Show(read, PileTypes).Sections.Single().Note));
            Assert.Equal(("Pile cap PC9", "This row has no values yet."),
                (Show(read, PileCaps).Title, Show(read, PileCaps).Sections.Single().Note));
            Assert.Empty(NumbersOf(Show(read, PileTypes)));
            Assert.Empty(NumbersOf(Show(read, PileCaps)));
            // A value of its own ends it: the covers a blank cell shows, and a blank Pile count counting the piles
            // that name it.
            var typed = Show(read, PileTypes, 1);
            Assert.Equal(("Pile type P5", (string)null), (typed.Title, typed.Sections.Single().Note));
            Assert.Equal(("800 mm", "4000 mm", "100 mm", "1"),
                (Of(typed, "Diameter"), Of(typed, "Cage length"), Of(typed, "Cover"), Of(typed, "Pile count")));
        }

        // Each value Properties shows of a type is its cell's text, with the column's unit after it as every value
        // here has its own: what was typed, what a blank cell shows in its place, and each of the type's results.
        private static void CheckTypeCells(RebarXReads core, EditService edits, NumberFormatInfo numbers)
        {
            var read = core.Current;
            var schema = RebarXTables.PileTypes;
            var part = PileTypesBody.Of(s => read.Reads[s], new RebarXResults(core)).Tables[0];
            var columns = part.Schema.Columns.Skip(1).Select(c => c.Header).Concat(part.Derived.Select(d => d.Header));
            using (var session = new TableSession(edits, part, new EditNumbers(), numbers))
            {
                var rows = read.Reads[schema].Snapshot.Rows;
                Assert.Equal(rows.Count, session.Rows.Count);
                for (int i = 0; i < rows.Count; i++)
                {
                    var body = Show(read, schema, i, numbers);
                    var facts = NumbersOf(body).ToDictionary(f => f.Name, f => f.Value);
                    var cells = session.CellsOf(session.Rows[i]).ToDictionary(c => c.Header, c => c.Text);
                    // A row with its name alone says so, whatever the table shows its blank cells take.
                    if (facts.Count == 0)
                    {
                        Assert.Equal("This row has no values yet.", body.Sections.Single().Note);
                        Assert.All(part.Schema.Columns.Skip(1), c => Assert.True(rows[i][c.Header].IsBlank, c.Header));
                        continue;
                    }
                    var expected = columns.Where(c => cells[c].Length > 0).ToDictionary(c => c, c => cells[c] + Unit(part, c, cells[c]));
                    Assert.Equal(expected.OrderBy(p => p.Key), facts.OrderBy(p => p.Key));
                }
            }
        }

        // A cell's unit as Properties writes it after the value: none after a dash.
        private static string Unit(TablePart part, string column, string text)
        {
            string unit = part.Derived.FirstOrDefault(d => d.Header == column)?.Unit ?? part.Schema.FindColumn(column)?.Unit;
            return text == "–" || unit == null ? "" : " " + unit;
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
                    var details = NumbersOf(Show(core.Current, schema, i)).ToDictionary(f => f.Name, f => f.Value);
                    var cells = session.CellsOf(session.Rows[i]).ToDictionary(c => c.Header, c => c.Text);
                    foreach (var column in part.Derived)
                    {
                        var value = cells[column.Header];
                        // The table gives the number and the last length, Properties each length: the number is one.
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
