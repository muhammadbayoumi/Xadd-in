using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using mbi.platform.drawing;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.platform.validation;
using mbi.platform.window;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.rebarx.ui.drawing;
using mbi.rebarx.ui.results;
using Xunit;

namespace RebarX.UI.Tests
{
    /// <summary>
    /// The results beside the inputs on RebarX's input pages (#1378 part 2; the study -7944721620, the owner's answers
    /// -7945365417): each is the core's own number, the dash where the core gives none, and the dash in every result cell
    /// of a row Excel has not read back.
    /// </summary>
    public class ResultColumnsTests
    {
        /// <summary>Only affected lists appear, with agreement for one missing item.</summary>
        [Theory]
        [InlineData(16, 0, "16 of 38 documents don't fit there. The whole list is on Sheet 5.")]
        [InlineData(0, 3, "3 of 8 project notes don't fit there. The whole list is on Sheet 5.")]
        [InlineData(16, 3, "16 of 38 documents and 3 of 8 project notes don't fit there. Both lists are whole on Sheet 5.")]
        [InlineData(1, 0, "1 of 38 documents doesn't fit there. The whole list is on Sheet 5.")]
        [InlineData(0, 1, "1 of 8 project notes doesn't fit there. The whole list is on Sheet 5.")]
        [InlineData(1, 1, "1 of 38 documents and 1 of 8 project notes don't fit there. Both lists are whole on Sheet 5.")]
        public void ListWarningWords(int documents, int notes, string expected)
        {
            Assert.Equal(expected, ProjectWarnings.ListDetail(documents, 38, notes, 8, 5, 0, 0));
        }

        /// <summary>The warning names both kinds of missing item when the last sheet fills.</summary>
        [Fact]
        public void ListsOnNoSheet()
        {
            Assert.EndsWith("1 document and 2 project notes are on no sheet. Shorten the References table and Project notes in Settings.",
                ProjectWarnings.ListDetail(38, 38, 8, 8, 5, 1, 2));
        }

        /// <summary>The results and drawing of each zone use that zone's count in cases 06 and 11.</summary>
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Shared_marks_keep_zone_counts(bool rings)
        {
            var columns = RebarXTables.CoreColumns(PileTables.Settings).ToList();
            var settings = new object[columns.Count];
            Array.Copy(Example.SettingsRow(), settings, Example.SettingsRow().Length);
            settings[columns.IndexOf(PileTables.BarShapeReference)] = "BS 8666:2020";
            settings[columns.IndexOf(PileTables.Projection)] = 40;
            settings[columns.IndexOf(PileTables.BottomCover)] = 100;
            settings[columns.IndexOf(PileTables.LapSpiral)] = 48;
            settings[columns.IndexOf(PileTables.LapRing)] = 48;
            var reads = Reads(Example.Settings(settings), Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1200, 100, 9000, 4)),
                rings ? Sheet.Read(RebarXTables.LongitudinalZones, Sheet.Row("P1", 1, 9000, 12, 25))
                      : Sheet.Read(RebarXTables.LongitudinalZones, Sheet.Row("P1", 1, 4500, 12, 25), Sheet.Row("P1", 2, 4500, 6, 25)),
                rings ? Sheet.Read(RebarXTables.SpiralZones, Sheet.Row("P1", 1, 9000, 12, 150))
                      : Sheet.Read(RebarXTables.SpiralZones, Sheet.Row("P1", 1, 3000, 12, 100), Sheet.Row("P1", 2, 3000, 12, 150), Sheet.Row("P1", 3, 3000, 12, 100)),
                rings ? Sheet.Read(RebarXTables.RingZones, Sheet.Row("P1", 1, 3000, 20, 1000), Sheet.Row("P1", 2, 6000, 20, 2000))
                      : Sheet.Read(RebarXTables.RingZones, Sheet.Row("P1", 1, 9000, 20, 2000)));
            var type = Assert.Single(Schedule(reads).Types);
            if (rings)
            {
                Assert.Equal(new[] { CellValue.FromNumber(4), CellValue.FromNumber(3) }, Values(Results(reads), PileTables.Rings, RebarXResults.Rings, reads));
                var row = Assert.Single(type.Bars, b => b.Role == BarRole.Ring);
                Assert.Equal(("P1-04", 3850, 7), (row.Mark, row.Length, row.PerPile));
                Assert.Equal(new[] { 4, 3 }, type.Placements.Where(p => p.Bar == row).Select(p => p.PerPile));
                var scene = ElevationScene.Draw(type, "v1", RebarXSheet2.ElevationExaggeration(SheetSize.A1, type), null, 100);
                var texts = scene.Layers.SelectMany(l => l.Primitives).OfType<Label>().Select(l => l.Text);
                Assert.Contains("(04) 4 H20 @1000,", texts);
                Assert.Contains("LAST 925", texts);
                Assert.Contains("(04) 3 H20 @2000", texts);
                return;
            }
            Assert.Equal(new[] { CellValue.FromText("9 (last 4,125)"), CellValue.FromText("6 (last 5,625)"), CellValue.FromText("9 (last 7,025)") },
                         Values(Results(reads), PileTables.Spiral, RebarXResults.Bars, reads));
            Assert.Equal(16, Assert.Single(type.Bars, b => b.Mark == "P1-03").PerPile);
            for (int i = 0; i < 3; i++)
            {
                var zone = type.SpiralZones[i];
                var scene = DetailsScene.Draw(type, new[] { new DetailItem(DetailKind.Spiral, zone, zone.From) }, 10, "v1");
                var texts = scene.Layers.SelectMany(l => l.Primitives).OfType<Label>().Select(l => l.Text);
                Assert.Contains((i == 1 ? "(05) 5" : "(03) 16") + " H12 \u00B7 L = 12000", texts);
            }
        }

        /// <summary>A spiral zone that ends above the first turn, 75 mm below the head, makes no bar: its Bars cell says 0 (#1811).</summary>
        [Fact]
        public void A_spiral_zone_above_the_first_turn_shows_0_bars()
        {
            var reads = Reads(Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1200, 75, 9000, 4)),
                              Sheet.Read(RebarXTables.LongitudinalZones, Sheet.Row("P1", 1, 9000, 12, 25)),
                              Sheet.Read(RebarXTables.SpiralZones, Sheet.Row("P1", 1, 60, 12, 100), Sheet.Row("P1", 2, 8940, 12, 150)),
                              Sheet.Read(RebarXTables.RingZones, Sheet.Row("P1", 1, 9000, 20, 2000)));

            IReadOnlyList<CellValue> bars = Values(Results(reads), PileTables.Spiral, RebarXResults.Bars, reads);

            Assert.Equal(CellValue.FromText("0"), bars[0]);
            Assert.Contains("(last ", bars[1].Text);
        }

        private static readonly CellValue Dash = CellValue.FromText("–");

        [Fact]
        public void Pile_types_shows_its_masses_and_Checks_after_Pile_count()
        {
            IReadOnlyList<DerivedColumn> columns = Results(Reads()).TypeColumns(RebarXTables.PileTypes);

            Assert.Equal(new[] { "Mass per pile", "Mass", "Checks" }, columns.Select(c => c.Header));
            // The sheet's own formats for its masses (BbsMasses.ByTypeColumns), found by their words.
            Assert.Equal(new[] { "#,##0.0", "#,##0.0", null }, columns.Select(c => c.NumberFormat));
            // Masses in kg, as the owner answered (#1378 -7945365417) and the sheet's own line says (RebarXBbs.Units); the
            // window's header shows it after the words (#1377 Q2 A). Checks is words, with no unit.
            Assert.Equal(new[] { "kg", "kg", null }, columns.Select(c => c.Unit));
            Assert.Contains("masses in " + columns[0].Unit, RebarXBbs.Units);
            // Right after Pile count, as the study's map placed them (row 11, -7943814720) and concept v26 draws them.
            Assert.All(columns, c => Assert.Equal(RebarXTables.HeaderOf(PileTables.Types, PileTables.PileCount), c.After));
        }

        [Theory]
        [InlineData(PileTables.Longitudinal, new[] { "Clear spacing" }, new[] { TableEditor.WholeNumberFormat }, new[] { "mm" })]
        [InlineData(PileTables.Spiral, new[] { "Turns", "Spiral length", "Bars" }, new[] { "#,##0.0", TableEditor.WholeNumberFormat, null },
                    new[] { null, "mm", null })]
        [InlineData(PileTables.Rings, new[] { "Rings", "Cut length" }, new[] { TableEditor.WholeNumberFormat, TableEditor.WholeNumberFormat },
                    new[] { null, "mm" })]
        public void A_zone_table_shows_its_zones_results_after_its_last_column(string table, string[] headers, string[] formats, string[] units)
        {
            TableSchema schema = RebarXTables.Find(table);
            IReadOnlyList<DerivedColumn> columns = Results(Reads()).ZoneColumns(schema);

            Assert.Equal(headers, columns.Select(c => c.Header));
            Assert.Equal(formats, columns.Select(c => c.NumberFormat));
            Assert.All(columns, c => Assert.Equal(schema.Columns.Last().Header, c.After));
            // A zone's lengths in mm (#1378 -7945365417), the unit of its table's lengths and of the sheet's (RebarXBbs.Units);
            // a count, such as Turns or Rings, has none.
            Assert.Equal(units, columns.Select(c => c.Unit));
            Assert.Equal("mm", schema.FindColumn(RebarXTables.HeaderOf(table, RebarXTables.Length)).Unit);
            Assert.Contains("Lengths and dimensions in mm", RebarXBbs.Units);
        }

        [Fact]
        public void Only_Pile_types_and_the_zone_tables_show_results()
        {
            RebarXResults results = Results(Reads());
            Assert.Throws<ArgumentException>(() => results.TypeColumns(RebarXTables.Find(PileTables.Longitudinal)));
            Assert.Throws<ArgumentException>(() => results.ZoneColumns(RebarXTables.PileTypes));
            Assert.Throws<ArgumentException>(() => results.ZoneColumns(RebarXTables.Piles));
            Assert.Throws<ArgumentNullException>(() => results.TypeColumns(null));
            Assert.Throws<ArgumentNullException>(() => results.ZoneColumns(null));
            Assert.Throws<ArgumentNullException>(() => new RebarXResults(new RebarXReads(TextHasher.Instance, null, null)));
        }

        // The example's P1 (Fixtures.Example), whose numbers the study's page shows from the core (#1378 stage 3,
        // -7944721620): clear spacing 132 and 284 mm, turns 31.5 and 101.5, spiral lengths 102,769 and 331,339 mm, bars
        // "10 (last 1,250)" and "30 (last 4,225)", and 10 rings cut to 4,225 mm. Since #1561 the first turn
        // sits 75 mm below the head: 30.75 turns, 100,322 mm and "9 (last 10,100)" in the first zone.
        // Since #1214 the second zone's spiral runs its 720 mm lap up past the change: 0.2206 turn more of 3,264.4 mm, 332,059 mm
        // and a last bar of 4,950.
        [Fact]
        public void A_zones_results_are_the_cores_own_numbers()
        {
            IReadOnlyDictionary<TableSchema, ReadResult> reads = Reads();
            RebarXResults results = Results(reads);
            PileTypeSchedule p1 = Schedule(reads).Types.Single();

            IReadOnlyList<CellValue> clear = Values(results, PileTables.Longitudinal, RebarXResults.ClearSpacing, reads);
            Assert.Equal(p1.Zones.Where(z => z.Table == PileTables.Longitudinal).Select(z => CellValue.FromNumber(z.ClearSpacing.Value)), clear);
            Assert.Equal(new[] { 132.0, 284 }, clear.Select(v => Math.Round(v.Number)));

            IReadOnlyList<CellValue> turns = Values(results, PileTables.Spiral, RebarXResults.Turns, reads);
            IReadOnlyList<CellValue> length = Values(results, PileTables.Spiral, RebarXResults.SpiralLength, reads);
            IReadOnlyList<CellValue> bars = Values(results, PileTables.Spiral, RebarXResults.Bars, reads);
            Assert.Equal(new[] { 30.75, 101.94111954104861 }, turns.Select(v => v.Number));
            Assert.Equal(p1.Zones.Where(z => z.Table == PileTables.Spiral).Select(z => CellValue.FromNumber(z.SpiralLength.Value)), length);
            Assert.Equal(new[] { 100322.0, 332779 }, length.Select(v => Math.Round(v.Number)));
            Assert.Equal(new[] { CellValue.FromText("9 (last 10,100)"), CellValue.FromText("30 (last 5,550, 11,400)") }, bars);

            Assert.Equal(new[] { CellValue.FromNumber(10) }, Values(results, PileTables.Rings, RebarXResults.Rings, reads));
            Assert.Equal(new[] { CellValue.FromNumber(4225) }, Values(results, PileTables.Rings, RebarXResults.CutLength, reads));
        }

        // The example's P1 against the sheet's own by-type row (BbsMasses.Of): the window shows what the sheet prints, a
        // type's Mass per pile its Mass over its 24 piles (#1449, -7957299383).
        [Fact]
        public void A_types_masses_are_what_the_sheet_prints()
        {
            IReadOnlyDictionary<TableSchema, ReadResult> reads = Reads();
            PileSchedule schedule = Schedule(reads);
            ResultTable byType = BbsMasses.Of(BbsSchedule.Of(schedule)).ByType;
            IReadOnlyList<CellValue> sheet = byType.Rows.Single(r => r[0] == CellValue.FromText("P1"));
            int column(string header) => byType.Columns.ToList().FindIndex(c => c.Header == header);
            RebarXResults results = Results(reads);

            IReadOnlyList<CellValue> perPile = Values(results, PileTables.Types, RebarXResults.MassPerPile, reads);
            IReadOnlyList<CellValue> mass = Values(results, PileTables.Types, RebarXResults.Mass, reads);
            Assert.Equal(new[] { sheet[column("Mass per pile")] }, perPile);
            Assert.Equal(new[] { sheet[column("Mass")] }, mass);
            PileTypeSchedule p1 = schedule.Types.Single();
            Assert.Equal(BbsSchedule.Kg(mass[0].Number / 24), perPile[0].Number);
            // A mass, not two empty cells that agree (some 40 t for P1's 24 piles; #1500 shortened its main bars).
            Assert.True(mass[0].Number > 0, "P1's 24 piles: " + mass[0].Number);
            Assert.Equal(BbsMasses.TypeKg(p1), mass[0].Number);
        }

        // P2 has P1's zones and no pile: the sheet prints its Mass, 0, and leaves its Mass per pile empty (#1449).
        [Fact]
        public void A_type_of_no_pile_shows_the_dash_in_Mass_per_pile()
        {
            IReadOnlyDictionary<TableSchema, ReadResult> reads = Reads(WithP2(23, 0));

            Assert.Equal(Dash, Values(Results(reads), PileTables.Types, RebarXResults.MassPerPile, reads)[1]);
            Assert.Equal(CellValue.FromNumber(0), Values(Results(reads), PileTables.Types, RebarXResults.Mass, reads)[1]);
        }

        // A spiral zone with a pitch of 0 stops P1's spiral, so the sheet leaves P1 out (BbsSchedule.Of): no mass is shown
        // for it, as no Mass is printed for it (the study's row 15), and its Checks say why.
        [Fact]
        public void A_type_the_sheet_leaves_out_shows_the_dash_in_its_masses()
        {
            TableSnapshot types = Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 0, 75, 18000, 24));
            IReadOnlyDictionary<TableSchema, ReadResult> reads = Reads(types);
            Assert.Equal("P1", Assert.Single(BbsSchedule.Of(Schedule(reads)).LeftOut).Mark);
            RebarXResults results = Results(reads);

            Assert.Equal(new[] { Dash }, Values(results, PileTables.Types, RebarXResults.MassPerPile, reads));
            Assert.Equal(new[] { Dash }, Values(results, PileTables.Types, RebarXResults.Mass, reads));
            Assert.Equal(new[] { CellValue.FromText("1 warning") }, Values(results, PileTables.Types, RebarXResults.Checks, reads));
        }

        [Theory]
        [InlineData(0, 0, "OK")]
        [InlineData(1, 0, "1 error")]
        [InlineData(2, 0, "2 errors")]
        [InlineData(0, 1, "1 warning")]
        [InlineData(0, 3, "3 warnings")]
        [InlineData(0, 1003, "1,003 warnings")]
        [InlineData(1, 2, "1 error · 2 warnings")]
        [InlineData(12, 1, "12 errors · 1 warning")]
        public void Checks_counts_a_types_errors_and_warnings_in_words(int errors, int warnings, string words)
        {
            Assert.Equal(words, RebarXResults.ChecksWords(errors, warnings));
        }

        // P1 is typed 23 piles where Piles has 24 rows (P-06, a Warning naming P1). P2 has the same zones and no piles, a
        // Warning (P-03). With P2's diameter 0, a Warning (V-01) leaves out P2's
        // bars and is counted on P2 alone.
        [Fact]
        public void A_types_Checks_are_the_issues_that_name_it_or_leave_its_bars_out()
        {
            TableSnapshot[] p2 = WithP2(23, 0);
            IReadOnlyDictionary<TableSchema, ReadResult> reads = Reads(p2);
            Assert.Contains(Schedule(reads).Issues, i => i.RuleId == PileRules.TypeWithoutPiles && i.Severity == IssueSeverity.Warning);

            Assert.Equal(new[] { CellValue.FromText("1 warning"), CellValue.FromText("2 warnings") },
                         Values(Results(reads), PileTables.Types, RebarXResults.Checks, reads));

            p2[p2.Length - 1] = Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1200, 75, 18000, 23), Sheet.Row("P2", 0, 75, 18000, 0));
            IReadOnlyDictionary<TableSchema, ReadResult> stopped = Reads(p2);
            Assert.Single(Schedule(stopped).Issues, i => i.RuleId == PileRules.ValueImpossible && i.Severity == IssueSeverity.Warning);
            Assert.Equal(new[] { CellValue.FromText("1 warning"), CellValue.FromText("2 warnings") },
                         Values(Results(stopped), PileTables.Types, RebarXResults.Checks, stopped));
        }

        // #1886: with one type, Checks says what the Issues tab, the status bar and an export's warnings page count.
        [Fact]
        public void A_type_with_no_zones_yet_is_told_in_words_and_counted_nowhere()
        {
            IReadOnlyDictionary<TableSchema, ReadResult> reads = Reads(OneType(Sheet.Row("P1", 1200, 75, 30000), longitudinal: false));

            Assert.Equal(new[] { CellValue.FromText("Cage not entered yet") }, Values(Results(reads), PileTables.Types, RebarXResults.Checks, reads));
            Assert.Equal((0, 0), Counted(reads));
            // The warnings page still says why the type has no bars.
            IReadOnlyList<Finding> told = Assert.Single(Warnings(reads).Types).Findings;
            Assert.Equal(new[] { Severity.Info, Severity.Info }, told.Select(f => f.Severity));
            Finding why = Assert.Single(told, f => f.RuleId == PileRules.NoZones);
            Assert.Equal(("P1's cage isn't entered yet, so it has no bars and no sheet.", "Type its zones in Cage."), (why.Title, why.Detail));
            // The BBS sheet says it once too, though the core tells it for the main bars and for the spiral.
            string line = Assert.Single(BbsSummary.Lines(BbsSchedule.Of(PileInput.Read(Book(reads)))), l => l.Contains("cage isn't entered yet"));
            Assert.Equal(1, System.Text.RegularExpressions.Regex.Matches(line, "entered yet").Count);
        }

        // #1915: with no pile in Piles the user has not come to it yet, zones or not; the export says it always.
        [Fact]
        public void A_blank_pile_count_is_information_until_Piles_has_a_pile_and_an_export_always_says_it()
        {
            TableSnapshot type = Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1200, 75, 18000));
            IReadOnlyDictionary<TableSchema, ReadResult> before = Reads(type, Sheet.Read(RebarXTables.Piles)),
                other = Reads(type, Sheet.Read(RebarXTables.Piles, Sheet.Row("A1", "P9")));

            Assert.Equal((0, 1), Counted(before));
            ProjectWarnings page = Warnings(before);
            var findings = Assert.Single(page.Types).Findings;
            Assert.Equal(2, findings.Count);
            Assert.Single(findings, f => f.RuleId == PileRules.TransverseAboveToe && f.Severity == Severity.Warning);
            Finding told = Assert.Single(findings, f => f.Severity == Severity.Info);
            Assert.Equal((Severity.Info, "P1's number of piles isn't known, so it has no totals.", "Add its piles in Piles, or type its Pile count in Pile types."),
                         (told.Severity, told.Title, told.Detail));
            Assert.StartsWith("1 pile type with no totals", page.Count);

            Assert.Contains(Warnings(other).Types.SelectMany(t => t.Findings), f => f.Severity == Severity.Warning && f.Title == told.Title);
            Assert.Equal(0, Warnings(other).NoTotals);
        }

        // Text in the count of a type that Piles names loses no total, so nothing says that it did (#1915).
        [Fact]
        public void Text_in_a_pile_count_does_not_say_a_total_is_lost_where_Piles_names_the_type()
        {
            IReadOnlyDictionary<TableSchema, ReadResult> reads = Reads(Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1200, 75, 18000, "24 nos")),
                                                                       Sheet.Read(RebarXTables.Piles, Sheet.Row("A1", "P1")));
            Assert.Equal(1, Schedule(reads).Types.Single().Piles);

            Finding told = Assert.Single(Warnings(reads).Types.SelectMany(t => t.Findings), f => f.Title.StartsWith("Pile count", StringComparison.Ordinal));
            Assert.Equal(("Pile count needs a number, not the text '24 nos'.",
                          "P1 takes its number of piles from Piles; if no pile names it, it has no totals. Correct Pile count in Pile types."), (told.Title, told.Detail));
        }

        [Fact]
        public void A_type_with_longitudinal_zones_only_has_one_warning_everywhere()
        {
            IReadOnlyDictionary<TableSchema, ReadResult> reads = Reads(OneType(Sheet.Row("P1", 1200, 75, 18000, 24), longitudinal: true));

            Assert.Equal(new[] { CellValue.FromText("1 warning") }, Values(Results(reads), PileTables.Types, RebarXResults.Checks, reads));
            Assert.Equal((0, 1), Counted(reads));
            Assert.Equal(1, Warnings(reads).Warnings);
        }

        /// <summary>A rounded pitch and an omitted zone count once each and travel with the exported drawings.</summary>
        [Fact]
        public void Spiral_changes_are_counted_and_exported()
        {
            var reads = Reads(Sheet.Read(RebarXTables.SpiralZones, Sheet.Row("P1", 1, 60, 12, 148), Sheet.Row("P1", 2, 17940, 12, 148)));
            Assert.Equal((0, 2), Counted(reads));
            var findings = Assert.Single(Warnings(reads).Types).Findings;
            Assert.Equal(2, findings.Count);
            Assert.Single(findings, f => f.RuleId == PileRules.EmptySpiralZone && f.Severity == Severity.Warning);
            Assert.Single(findings, f => f.RuleId == PileRules.SpiralPitchRounded && f.Severity == Severity.Warning);
        }

        // Two issues of one rule on one cell, no turn and no ring in a cage of 50 mm, are one finding.
        [Fact]
        public void Issues_made_one_finding_count_once_everywhere()
        {
            IReadOnlyDictionary<TableSchema, ReadResult> reads = Reads(
                Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1200, 75, 50, 24)),
                Sheet.Read(RebarXTables.SpiralZones, Sheet.Row("P1", 1, 50, 12, 150)),
                Sheet.Read(RebarXTables.RingZones, Sheet.Row("P1", 1, 50, 20, 2000)));
            Assert.Equal(2, Schedule(reads).Issues.Count(i => i.RuleId == PileRules.NoZones));

            (int errors, int warnings) = Counted(reads);
            Assert.Single(RebarXFindings.Of(Book(reads), CancellationToken.None).Findings, f => f.RuleId == PileRules.NoZones);
            Assert.Equal(new[] { CellValue.FromText(RebarXResults.ChecksWords(errors, warnings)) },
                         Values(Results(reads), PileTables.Types, RebarXResults.Checks, reads));
            Assert.Equal((errors, warnings), (Warnings(reads).Errors, Warnings(reads).Warnings));
        }

        // A name on two rows is one Error, the table's in the core's words, where the core alone gives a Warning.
        [Fact]
        public void A_type_name_on_two_rows_is_one_error_everywhere()
        {
            IReadOnlyDictionary<TableSchema, ReadResult> reads =
                Reads(Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1200, 75, 18000, 24), Sheet.Row("P1", 1200, 75, 18000, 24)));

            Assert.Equal((1, 0), Counted(reads));
            Assert.Equal(CellValue.FromText("1 error"), Values(Results(reads), PileTables.Types, RebarXResults.Checks, reads)[0]);
        }

        // Text in a pile's Easting is an Error of the table's own, which the module's findings do not hold.
        // One of the two warnings is the layout's: the only pile has no usable place, so the project has no layout sheet (#3188).
        [Fact]
        public void A_cell_only_the_table_calls_an_error_is_counted_everywhere()
        {
            IReadOnlyDictionary<TableSchema, ReadResult> reads = Reads(OneType(Sheet.Row("P1", 1200, 75, 18000, 1), longitudinal: true)
                .Where(t => t.TableId != PileTables.Piles).Concat(new[] { Sheet.Read(RebarXTables.Piles, Sheet.Row("Q1", "P1", "abc", 0, -2.5, -23.0)) }).ToArray());

            Assert.Equal((1, 2), Counted(reads));
            Assert.Equal(new[] { CellValue.FromText("1 error · 2 warnings") }, Values(Results(reads), PileTables.Types, RebarXResults.Checks, reads));
            Assert.Equal((1, 2), (Warnings(reads).Errors, Warnings(reads).Warnings));
        }

        // Two piles with no name, one of each type, are one finding, and each type has it.
        [Fact]
        public void A_finding_on_piles_of_two_types_counts_on_both()
        {
            IReadOnlyDictionary<TableSchema, ReadResult> reads = Reads(WithP2(1, 1).Where(t => t.TableId != PileTables.Piles).Concat(new[]
            {
                Sheet.Read(RebarXTables.Piles, Sheet.Row(null, "P1", 0, 0, -2.5, -23.0), Sheet.Row(null, "P2", 3, 0, -2.5, -23.0)),
            }).ToArray());

            Assert.Equal((1, 0), Counted(reads));
            Assert.Equal(new[] { CellValue.FromText("1 error"), CellValue.FromText("1 error") },
                         Values(Results(reads), PileTables.Types, RebarXResults.Checks, reads));
            // The page has it once, as the project's.
            Assert.Single(Warnings(reads).Types, t => t.Mark == null);
        }

        // One type, with the example's longitudinal zones or with none in any table, and no pile.
        private static TableSnapshot[] OneType(object[] type, bool longitudinal) =>
            new[] { PileTables.Longitudinal, PileTables.Spiral, PileTables.Rings, PileTables.Piles }
                .Where(t => !longitudinal || t != PileTables.Longitudinal).Select(t => Sheet.Read(RebarXTables.Find(t)))
                .Concat(new[] { Sheet.Read(RebarXTables.PileTypes, type) }).ToArray();

        private static WorkbookSnapshot Book(IReadOnlyDictionary<TableSchema, ReadResult> reads) =>
            RebarXInputs.SnapshotOf(reads, 0, TextHasher.Instance);

        private static ProjectWarnings Warnings(IReadOnlyDictionary<TableSchema, ReadResult> reads) =>
            ProjectWarnings.Of(SheetSize.A1, RebarXRead.Of(reads, TextHasher.Instance), PileDrawings.LeftOutOf(Schedule(reads)));

        // The Errors and Warnings the Issues tab lists and the status bar counts: the tables' own and the module's, one for
        // each key, as the validator joins them.
        private static (int Errors, int Warnings) Counted(IReadOnlyDictionary<TableSchema, ReadResult> reads)
        {
            var byKey = new Dictionary<string, Finding>(StringComparer.Ordinal);
            foreach (Finding finding in TableFindings.Of(Book(reads), null).Concat(RebarXFindings.Of(Book(reads), CancellationToken.None).Findings))
                byKey[finding.Key] = finding;
            return (byKey.Values.Count(f => f.Severity == Severity.Error), byKey.Values.Count(f => f.Severity == Severity.Warning));
        }

        [Fact]
        public void A_type_row_with_no_mark_shows_the_dash_in_its_masses_and_Checks()
        {
            TableSnapshot types = Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1200, 75, 18000, 24), Sheet.Row(null, 900, 75, 12000, 1));
            IReadOnlyDictionary<TableSchema, ReadResult> reads = Reads(types);

            Assert.Equal(new[] { CellValue.FromText("OK"), Dash }, Values(Results(reads), PileTables.Types, RebarXResults.Checks, reads));
            // The core schedules no type from the row (#1607's gate, tests SHOULD-2).
            Assert.Equal(Dash, Values(Results(reads), PileTables.Types, RebarXResults.MassPerPile, reads)[1]);
            Assert.Equal(Dash, Values(Results(reads), PileTables.Types, RebarXResults.Mass, reads)[1]);
        }

        // A zone naming a type that is not there is left out (V-04): the core makes no zone of it.
        [Fact]
        public void A_zone_the_core_leaves_out_shows_the_dash()
        {
            TableSnapshot longitudinal = Sheet.Read(RebarXTables.Find(PileTables.Longitudinal),
                Sheet.Row("P1", 1, 10000, 20, 25), Sheet.Row("P1", 2, 8000, 10, 25), Sheet.Row("P9", 1, 5000, 8, 20));
            IReadOnlyDictionary<TableSchema, ReadResult> reads = Reads(longitudinal);

            IReadOnlyList<CellValue> clear = Values(Results(reads), PileTables.Longitudinal, RebarXResults.ClearSpacing, reads);
            Assert.Equal(new[] { 132.0, 284 }, clear.Take(2).Select(v => Math.Round(v.Number)));
            Assert.Equal(Dash, clear[2]);
        }

        // A spiral zone with a pitch of 0 is refused (V-01), which stops the type's spiral: no turns, no length, no bars.
        [Fact]
        public void A_stopped_bar_type_shows_the_dash_in_its_zones_results()
        {
            TableSnapshot spiral = Sheet.Read(RebarXTables.Find(PileTables.Spiral), Sheet.Row("P1", 1, 3000, 12, 0), Sheet.Row("P1", 2, 15000, 12, 150));
            IReadOnlyDictionary<TableSchema, ReadResult> reads = Reads(spiral);
            Assert.True(Schedule(reads).Types.Single().IsBlocked(BarRole.Spiral));
            RebarXResults results = Results(reads);

            foreach (string header in new[] { RebarXResults.Turns, RebarXResults.SpiralLength, RebarXResults.Bars })
                Assert.Equal(new[] { Dash, Dash }, Values(results, PileTables.Spiral, header, reads));
            // The rings are not stopped, and keep their numbers.
            Assert.Equal(new[] { CellValue.FromNumber(10) }, Values(results, PileTables.Rings, RebarXResults.Rings, reads));
        }

        // P1's main bars are 32 mm down to where their lap ends, 11,920 mm (Settings' «Bar past size change», Larger), and
        // 25 mm below it. Its one ring zone's rings sit inside either size: two marks, of two cut lengths.
        [Fact]
        public void A_ring_zone_across_a_change_of_bar_size_shows_each_cut_length()
        {
            IReadOnlyDictionary<TableSchema, ReadResult> reads = Reads(SizeChange());
            Assert.Equal(new[] { (6, 4175), (4, 4225) },
                         Schedule(reads).Types.Single().Bars.Where(b => b.Role == BarRole.Ring).Select(b => (b.PerPile, b.Length)));
            RebarXResults results = Results(reads);

            Assert.Equal(new[] { CellValue.FromNumber(10) }, Values(results, PileTables.Rings, RebarXResults.Rings, reads));
            Assert.Equal(new[] { CellValue.FromText("4,175, 4,225") }, Values(results, PileTables.Rings, RebarXResults.CutLength, reads));
        }

        // Main bars of 25 mm, then 22: two ring marks, which the code's 25 mm rounding gives one cut length (the box beside the code,
        // ticked, #1556). The zone shows that length once, as a number, not twice in words (#1607's gate, tests SHOULD-1).
        [Fact]
        public void A_ring_zone_of_two_marks_of_one_cut_length_shows_one_number()
        {
            IReadOnlyDictionary<TableSchema, ReadResult> reads = Reads(Sheet.Read(RebarXTables.Find(PileTables.Longitudinal),
                Sheet.Row("P1", 1, 10000, 20, 25), Sheet.Row("P1", 2, 8000, 10, 22)));
            Assert.Equal(new[] { (6, 4225), (4, 4225) },
                         Schedule(reads).Types.Single().Bars.Where(b => b.Role == BarRole.Ring).Select(b => (b.PerPile, b.Length)));

            Assert.Equal(new[] { CellValue.FromNumber(4225) }, Values(Results(reads), PileTables.Rings, RebarXResults.CutLength, reads));
        }

        // Two ring zones meet at 10,000 mm: the lower zone's first ring there is left out, since the upper zone's last ring
        // is there (PileScheduleBuilder.RingPositions), so each zone's rings are its own. The ring inside the 25 mm bars is
        // 976 mm across, which the code's rounding takes down to 975 (#1556, the owner's own example): it is cut 3975 long,
        // where 976 gave 4000.
        [Fact]
        public void Two_ring_zones_each_show_their_own_rings()
        {
            TableSnapshot rings = Sheet.Read(RebarXTables.Find(PileTables.Rings), Sheet.Row("P1", 1, 10000, 16, 2000), Sheet.Row("P1", 2, 8000, 16, 2000));
            IReadOnlyDictionary<TableSchema, ReadResult> reads = Reads(SizeChange(), rings);
            RebarXResults results = Results(reads);

            Assert.Equal(new[] { CellValue.FromNumber(6), CellValue.FromNumber(4) }, Values(results, PileTables.Rings, RebarXResults.Rings, reads));
            Assert.Equal(new[] { CellValue.FromNumber(3950), CellValue.FromNumber(3975) },
                         Values(results, PileTables.Rings, RebarXResults.CutLength, reads));
        }

        // With Settings' «From top», the upper zone's rings stop at 10,000 mm, so the lower zone's first ring is at its top,
        // 11,920 mm, where the main bars change size. It sits inside the 32 mm bars: a piece of the lower zone, one ring at
        // 11,920 mm, that lies inside the upper zone as well. The core lists it in the zone that placed it (CageZone.Marks,
        // #1532), so each zone shows its own rings; counted by where the bars lie, the upper zone would show 7 where the core
        // made 6.
        [Fact]
        public void A_ring_on_the_line_between_two_zones_counts_in_the_zone_that_placed_it()
        {
            IReadOnlyDictionary<TableSchema, ReadResult> reads = BoundaryRings();
            PileTypeSchedule p1 = Schedule(reads).Types.Single();
            Assert.Equal(new[] { (6, 0.0, 11920.0), (1, 11920.0, 11920.0), (3, 11920.0, 18000.0) },
                         p1.Placements.Where(b => b.Role == BarRole.Ring).Select(b => (b.PerPile, b.From, b.To)));
            RebarXResults results = Results(reads);

            Assert.Equal(new[] { CellValue.FromNumber(6), CellValue.FromNumber(4) }, Values(results, PileTables.Rings, RebarXResults.Rings, reads));
            Assert.Equal(new[] { CellValue.FromNumber(3950), CellValue.FromText("3,950, 3,975") },
                         Values(results, PileTables.Rings, RebarXResults.CutLength, reads));
        }

        // A whole number in a cell of words reads as the grid writes one in a whole-number column beside it, under any culture:
        // in TableEditor.WholeNumberFormat, in the separators the grid takes by default, as a zone's span does (#1395). A fix
        // of #1395 that groups whole numbers changes that one constant, and the words follow the cells (#1607's gate).
        [Fact]
        public void A_result_in_words_writes_its_numbers_as_the_grid_writes_a_whole_number()
        {
            CultureInfo original = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
                using (var editor = new TableEditor(RebarXTables.Find(PileTables.Rings), TableEditorColours.For(WindowTheme.Contrast())))
                {
                    string Cell(double value) => editor.Shown(CellValue.FromNumber(value), TableEditor.WholeNumberFormat);

                    IReadOnlyDictionary<TableSchema, ReadResult> reads = Reads();
                    Assert.Equal(CellValue.FromText(Cell(9) + " (last " + Cell(10100) + ")"),
                                 Values(Results(reads), PileTables.Spiral, RebarXResults.Bars, reads)[0]);
                    reads = BoundaryRings();
                    Assert.Equal(CellValue.FromText(Cell(3950) + ", " + Cell(3975)),
                                 Values(Results(reads), PileTables.Rings, RebarXResults.CutLength, reads)[1]);
                }
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = original;
            }
        }

        // Rings 1,985 mm apart from 75 mm reach 10,000. Below them, a 1,000 mm zone at 2,000 mm has one ring, at its top, where the zone above has its bottom ring: the zone places none
        // (#1532's core test of the same case). It shows the core's 0 rings, and no cut length.
        [Fact]
        public void A_ring_zone_that_placed_no_ring_shows_0_rings_and_the_dash()
        {
            TableSnapshot rings = Sheet.Read(RebarXTables.Find(PileTables.Rings),
                Sheet.Row("P1", 1, 10000, 16, 1985), Sheet.Row("P1", 2, 1000, 16, 2000), Sheet.Row("P1", 3, 7000, 16, 2000));
            object[] fromTop = Example.SettingsRow();
            fromTop[9] = "From top";
            IReadOnlyDictionary<TableSchema, ReadResult> reads = Reads(SizeChange(), rings, Example.Settings(fromTop));
            Assert.Empty(Schedule(reads).Types.Single().Zones.Single(z => z.Table == PileTables.Rings && z.Row == 1).Marks);
            RebarXResults results = Results(reads);

            Assert.Equal(CellValue.FromNumber(0), Values(results, PileTables.Rings, RebarXResults.Rings, reads)[1]);
            Assert.Equal(Dash, Values(results, PileTables.Rings, RebarXResults.CutLength, reads)[1]);
            Assert.All(new[] { 0, 2 }, row => Assert.NotEqual(Dash, Values(results, PileTables.Rings, RebarXResults.CutLength, reads)[row]));
        }

        // The window holds P1 with 24 piles; Excel's read holds 23: an edit not read back yet. Every result of the row shows
        // the dash until the read holds the window's values.
        [Fact]
        public void A_row_whose_values_Excel_has_not_read_back_shows_the_dash()
        {
            TableSnapshot shown = Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1200, 75, 18000, 24));
            TableSnapshot read = Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1200, 75, 18000, 23));
            IReadOnlyDictionary<TableSchema, ReadResult> reads = Reads(read);
            IReadOnlyList<DerivedColumn> columns = Results(reads).TypeColumns(RebarXTables.PileTypes);

            Assert.All(columns, column => Assert.Equal(new[] { Dash }, column.Values(Rows(RebarXTables.PileTypes, shown))));
            Assert.All(columns, column => Assert.NotEqual(Dash, column.Values(Rows(RebarXTables.PileTypes, read)).Single()));
            Assert.Equal(new[] { CellValue.FromText("1 warning") },
                         columns.Single(c => c.Header == RebarXResults.Checks).Values(Rows(RebarXTables.PileTypes, read)));

            TableSchema spiral = RebarXTables.Find(PileTables.Spiral);
            TableSnapshot pitch = Sheet.Read(spiral, Sheet.Row("P1", 1, 3000, 12, 100), Sheet.Row("P1", 2, 15000, 12, 125));
            foreach (DerivedColumn column in Results(reads).ZoneColumns(spiral))
            {
                IReadOnlyList<CellValue> values = column.Values(Rows(spiral, pitch));
                Assert.NotEqual(Dash, values[0]);
                Assert.Equal(Dash, values[1]);
            }
        }

        [Fact]
        public void A_row_added_in_the_window_shows_the_dash()
        {
            IReadOnlyDictionary<TableSchema, ReadResult> reads = Reads();
            TableSchema rings = RebarXTables.Find(PileTables.Rings);
            var editor = new TableEditor(rings, TableEditorColours.For(WindowTheme.Contrast()));
            editor.Bind(reads[rings].Snapshot);
            editor.InsertRow(new Dictionary<string, CellValue>
            {
                [RebarXTables.HeaderOf(PileTables.Rings, PileTables.Type)] = CellValue.FromText("P1"),
            });

            foreach (DerivedColumn column in Results(reads).ZoneColumns(rings))
            {
                IReadOnlyList<CellValue> values = column.Values(editor.EditorRows);
                Assert.Equal(2, values.Count);
                Assert.Equal(Dash, values[editor.EditorRows.ToList().FindIndex(r => r.IsNew)]);
                Assert.NotEqual(Dash, values[editor.EditorRows.ToList().FindIndex(r => !r.IsNew)]);
            }
        }

        // Calculate reads the seven pile tables alone (RebarXCalculate.CanRun), so a sheet's block table that Excel refused
        // leaves it printing every mass (#1598). The results go by the same rule: they stand as with the table read, and only
        // the read's Complete, which the Drawing tab waits for, is false.
        [Fact]
        public void A_refused_block_table_leaves_the_results_as_Calculate_prints_them()
        {
            IReadOnlyDictionary<TableSchema, ReadResult> reads = Reads();
            RebarXResults read = Results(reads);
            Assert.True(read.Core.Current.Complete);
            List<TableSchema> blocks = RebarXTables.All.Except(RebarXTables.BbsTables).ToList();
            Assert.Equal(new[] { RebarXTables.Parties, RebarXTables.Revisions, RebarXTables.References }, blocks);

            foreach (TableSchema block in blocks)
            {
                Dictionary<TableSchema, ReadResult> refused = reads.ToDictionary(p => p.Key, p => p.Value);
                refused[block] = ReadResult.Fail(WriteOutcome.Busy, null);
                Assert.True(RebarXInputs.Usable(RebarXInputs.BbsReads(refused)), "Calculate runs without " + block.TableId);
                RebarXResults results = Results(refused);

                Assert.False(results.Core.Current.Complete);
                foreach (string header in new[] { RebarXResults.MassPerPile, RebarXResults.Mass, RebarXResults.Checks })
                    Assert.Equal(Values(read, PileTables.Types, header, reads), Values(results, PileTables.Types, header, refused));
                Assert.Equal(Values(read, PileTables.Spiral, RebarXResults.Bars, reads), Values(results, PileTables.Spiral, RebarXResults.Bars, refused));
            }
            Assert.NotEqual(Dash, Values(read, PileTables.Types, RebarXResults.Mass, reads)[0]);
        }

        // #1377 Q1 A: a number, or numbers, is set on the right; Checks is words.
        [Fact]
        public void Every_result_but_Checks_is_set_on_the_right()
        {
            RebarXResults results = Results(Reads());
            List<DerivedColumn> all = results.TypeColumns(RebarXTables.PileTypes)
                .Concat(new[] { PileTables.Longitudinal, PileTables.Spiral, PileTables.Rings }.SelectMany(t => results.ZoneColumns(RebarXTables.Find(t))))
                .ToList();
            Assert.Equal(9, all.Count);
            Assert.All(all, column => Assert.Equal(column.Header != RebarXResults.Checks, column.Numeric));
        }

        [Fact]
        public void With_no_read_every_result_shows_the_dash()
        {
            TableSchema spiral = RebarXTables.Find(PileTables.Spiral);
            IReadOnlyList<TableEditorRow> rows = Rows(spiral, Example.Table(PileTables.Spiral));
            IReadOnlyDictionary<TableSchema, ReadResult> reads = Reads();
            Dictionary<TableSchema, ReadResult> refused = reads.ToDictionary(p => p.Key, p => p.Value);
            refused[RebarXTables.Piles] = ReadResult.Fail(WriteOutcome.Busy, null);

            var none = new[]
            {
                new RebarXResults(new RebarXReads(TextHasher.Instance, null, () => null)),
                new RebarXResults(new RebarXReads(null, null, () => reads)),
                new RebarXResults(new RebarXReads(TextHasher.Instance, null, () => refused)),
            };
            foreach (RebarXResults results in none)
            {
                Assert.Null(results.Core.Current);
                foreach (DerivedColumn column in results.ZoneColumns(spiral))
                    Assert.Equal(new[] { Dash, Dash }, column.Values(rows));
            }
        }

        [Fact]
        public void The_core_runs_once_for_each_read()
        {
            IReadOnlyDictionary<TableSchema, ReadResult> reads = Reads();
            int made = 0;
            var results = new RebarXResults(new RebarXReads(TextHasher.Instance, null, () => reads)
            {
                Make = (r, h) =>
                {
                    made++;
                    return RebarXRead.Of(r, h);
                },
            });
            foreach (string table in new[] { PileTables.Longitudinal, PileTables.Spiral, PileTables.Rings })
            {
                TableSchema schema = RebarXTables.Find(table);
                foreach (DerivedColumn column in results.ZoneColumns(schema))
                    column.Values(Rows(schema, reads[schema].Snapshot));
            }
            Assert.Equal(1, made);
            // The Drawing tab asks for the same reads (ReadOf) and is given the same read (#1377 task 5, -7961871097).
            Assert.Same(results.Core.Current, results.Core.ReadOf(reads));
            Assert.Equal(1, made);

            reads = Reads();
            Assert.NotNull(results.Core.Current);
            Assert.Equal(2, made);
            Assert.Null(results.Core.ReadOf(null));
            Assert.Equal(2, made);
        }

        // The type alone is written: a message may hold a cell's text or a path.
        [Fact]
        public void A_failure_of_the_core_is_logged_once_and_shows_the_dash()
        {
            IReadOnlyDictionary<TableSchema, ReadResult> reads = Reads();
            var log = new Log();
            var results = new RebarXResults(new RebarXReads(TextHasher.Instance, log, () => reads)
            {
                Make = (r, h) => throw new InvalidOperationException(@"C:\Users\someone\secret.xlsx"),
            });
            TableSchema spiral = RebarXTables.Find(PileTables.Spiral);
            IReadOnlyList<TableEditorRow> rows = Rows(spiral, reads[spiral].Snapshot);

            foreach (DerivedColumn column in results.ZoneColumns(spiral))
                Assert.Equal(new[] { Dash, Dash }, column.Values(rows));
            Assert.Equal(new[] { "RebarX could not work out the results (InvalidOperationException)." }, log.Warnings);
        }

        // A failure after a good read leaves no read, so the cells show the dash and not the reads before; the Drawing tab, which
        // draws from the same read, draws nothing (#1607's gate, tests SHOULD-3).
        [Fact]
        public void A_failure_after_a_good_read_leaves_no_read_and_shows_the_dash()
        {
            IReadOnlyDictionary<TableSchema, ReadResult> reads = Reads();
            bool fail = false;
            var results = new RebarXResults(new RebarXReads(TextHasher.Instance, new Log(), () => reads)
            {
                Make = (r, h) => fail ? throw new InvalidOperationException("core") : RebarXRead.Of(r, h),
            });
            Assert.NotNull(results.Core.Current);

            reads = Reads();
            fail = true;

            Assert.Null(results.Core.Current);
            TableSchema spiral = RebarXTables.Find(PileTables.Spiral);
            IReadOnlyList<TableEditorRow> rows = Rows(spiral, reads[spiral].Snapshot);
            foreach (DerivedColumn column in results.ZoneColumns(spiral))
                Assert.Equal(new[] { Dash, Dash }, column.Values(rows));
        }

        // ---- helpers ------------------------------------------------------------------------------------------------

        // The example's ten tables as the window reads them; a table given replaces the example's of its id.
        private static IReadOnlyDictionary<TableSchema, ReadResult> Reads(params TableSnapshot[] instead)
        {
            WorkbookSnapshot book = Example.Workbook(instead);
            return RebarXTables.All.ToDictionary(schema => schema, schema => ReadResult.Of(book.Tables[schema.TableId]));
        }

        // Pile types with P1 typed as P1Count piles and P2 typed as P2Count, and the three zone tables with P2's zones a copy
        // of P1's. Piles names P1 alone, 24 times.
        private static TableSnapshot[] WithP2(int p1Count, int p2Count)
        {
            TableSnapshot types = Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1200, 75, 18000, p1Count), Sheet.Row("P2", 1200, 75, 18000, p2Count));
            Dictionary<string, object[][]> rows = Example.Rows();
            return new[] { PileTables.Longitudinal, PileTables.Spiral, PileTables.Rings }
                .Select(t => Sheet.Read(RebarXTables.Find(t), rows[t].Concat(rows[t].Select(r => new object[] { "P2" }.Concat(r.Skip(1)).ToArray())).ToArray()))
                .Concat(new[] { types })
                .ToArray();
        }

        // P1's main bars: 20 of 32 mm in the upper zone, 10 of 25 mm in the lower.
        private static TableSnapshot SizeChange() => Sheet.Read(RebarXTables.Find(PileTables.Longitudinal),
            Sheet.Row("P1", 1, 10000, 20, 32), Sheet.Row("P1", 2, 8000, 10, 25));

        // P1's rings in two zones across its change of bar size (SizeChange), placed from the top: a ring falls on the line
        // between the zones.
        private static IReadOnlyDictionary<TableSchema, ReadResult> BoundaryRings()
        {
            TableSnapshot rings = Sheet.Read(RebarXTables.Find(PileTables.Rings), Sheet.Row("P1", 1, 11920, 16, 2000), Sheet.Row("P1", 2, 6080, 16, 2000));
            object[] fromTop = Example.SettingsRow();
            fromTop[9] = "From top";
            return Reads(SizeChange(), rings, Example.Settings(fromTop));
        }

        private static RebarXResults Results(IReadOnlyDictionary<TableSchema, ReadResult> reads) =>
            new RebarXResults(new RebarXReads(TextHasher.Instance, null, () => reads));

        // The core's own schedule of the reads, as Calculate makes it.
        private static PileSchedule Schedule(IReadOnlyDictionary<TableSchema, ReadResult> reads) =>
            PileSchedule.Build(PileInput.Read(RebarXInputs.SnapshotOf(reads, 0, TextHasher.Instance)).Project);

        // A result column's values for the rows of its table's read, as the window's grid holds them.
        private static IReadOnlyList<CellValue> Values(RebarXResults results, string table, string header,
                                                       IReadOnlyDictionary<TableSchema, ReadResult> reads)
        {
            TableSchema schema = RebarXTables.Find(table);
            IReadOnlyList<DerivedColumn> columns = table == PileTables.Types ? results.TypeColumns(schema) : results.ZoneColumns(schema);
            return columns.Single(c => c.Header == header).Values(Rows(schema, reads[schema].Snapshot));
        }

        // The rows as a window's grid holds them, bound to the read.
        private static IReadOnlyList<TableEditorRow> Rows(TableSchema schema, TableSnapshot read)
        {
            var editor = new TableEditor(schema, TableEditorColours.For(WindowTheme.Contrast()));
            editor.Bind(read);
            return editor.EditorRows;
        }

        private sealed class Log : IModuleLog
        {
            public List<string> Warnings { get; } = new List<string>();

            public void Info(string message) { }

            public void Warning(string message) => Warnings.Add(message);

            public void Error(string message, Exception exception) { }
        }
    }
}
