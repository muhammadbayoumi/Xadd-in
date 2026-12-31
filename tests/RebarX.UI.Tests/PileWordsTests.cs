using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using mbi.platform.editing;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.rebarx.ui.results;
using Xunit;

namespace RebarX.UI.Tests
{
    /// <summary>
    /// The words of the findings on Piles, Pile caps and bundles (#1851), and the one test that every rule RebarX has is shown
    /// in words (the owner, #1839 -7995607848). Each reads the example workbook with the cells its input changes.
    /// </summary>
    public class PileWordsTests
    {
        private static readonly string Minus = ((char)0x2212).ToString();

        [Fact]
        public void A_pile_named_twice_and_one_with_no_name()
        {
            Assert.Equal("Pile A1 is on rows 5, 6 of Piles. | Each row is counted as a pile of its own. Correct Pile in Piles, or delete the extra rows.",
                         Of(TableRuleIds.DuplicateKey, Piles(Pile("A1"), Pile("A1"))));
            Assert.Equal("Row 6 of Piles has no Pile name. | A pile with no name is still counted, but the key plan can't name it. Correct Pile in Piles.",
                         Of(TableRuleIds.MissingKey, Piles(Pile("A1"), Pile(null))));
            Assert.Equal("Row 6 of Piles has no Pile name. | Correct Pile in Piles.",
                         Of(TableRuleIds.MissingKey, Piles(Pile("A1"), Sheet.Row(null, "P9", 1000, 2000, -2.5, -20.575))));
        }

        [Fact]
        public void A_type_with_no_piles()
            => Assert.Equal("P1 has no piles. | Its bars are listed for one pile, and its totals are zero. Correct Pile count in Pile types, or add its piles to Piles.",
                            Of(PileRules.TypeWithoutPiles, Types(0), Piles()));

        [Fact]
        public void Piles_with_no_coordinates()
        {
            const string detail = " is counted, but left off the key plan and the pile layout plan. Correct Easting and Northing in Piles.";
            Assert.Equal("P1 has 3 piles, but only 2 have an Easting and a Northing. | A3" + detail,
                         Of(PileRules.PileCountDiffers, Types(null), Piles(Pile("A1"), Pile("A2"), Sheet.Row("A3", "P1", 1000, null, -2.5, -20.575))));
            Assert.Equal("P1 has 2 piles, but only 1 has an Easting and a Northing. | A2" + detail,
                         Of(PileRules.PileCountDiffers, Types(null), Piles(Pile("A1"), Sheet.Row("A2", "P1", null, null, -2.5, -20.575))));
        }

        [Fact]
        public void A_pile_too_short_for_its_cage()
        {
            Assert.Equal("Pile A1 is 17,500 mm long, too short for P1's cage: it needs 18,000 mm. | The cage is drawn as typed."
                         + " Correct Cut-off or Toe in Piles, or Cage length in Pile types.", Of(PileRules.LevelsDoNotHoldCage, Piles(Pile("A1", -20))));
            Assert.Equal("Pile A1 is 18,000 mm long, too short for P1's cage: it needs 18,075 mm. | That is a cage of 18,000 mm and a bottom cover of 75 mm."
                         + " The cage is drawn as typed. Correct Cut-off or Toe in Piles, or Cage length or Bottom cover in Pile types.",
                         Of(PileRules.LevelsDoNotHoldCage, Table(PileTables.Types, Sheet.Row("P1", 1200, 75, 18000, null, 75)), Piles(Pile("A1"))));
            // The type's own is blank: the 75 mm is Settings'.
            Assert.EndsWith(" Correct Cut-off or Toe in Piles, or Cage length in Pile types, or Bottom cover in Settings.",
                            Of(PileRules.LevelsDoNotHoldCage, Put(PileTables.Settings, 0, PileTables.BottomCover, 75), Piles(Pile("A1"))));
        }

        [Fact]
        public void A_pile_with_its_toe_above_its_cut_off()
        {
            string title = "Pile A1 has its Toe, " + Minus + "2.000 m, above its Cut-off, " + Minus + "2.500 m. | ";
            Assert.Equal(title + "Its cage is drawn as typed, but not checked against the pile, whose length is not known. Correct Cut-off or Toe in Piles.",
                         Of(PileRules.LevelsDoNotHoldCage, Piles(Pile("A1", -2))));
            // A pile of a type there is none of is left out, which its own finding says.
            Assert.Equal(title + "Correct Cut-off or Toe in Piles.", Of(PileRules.LevelsDoNotHoldCage, Piles(Sheet.Row("A1", "P9", 1000, 2000, -2.5, -2))));
        }

        [Fact]
        public void A_typed_count_that_Piles_does_not_match()
            => Assert.Equal("P1's Pile count is 24, but Piles has 1 pile of that type. | The bar schedule counts the ones in Piles."
                            + " Correct Pile count in Pile types or leave it blank, or correct Type in Piles.", Of(PileRules.TypedCountDiffers, Piles(Pile("A1"))));

        [Fact]
        public void A_type_counted_from_its_typed_count_beside_piles_of_other_types()
            => Assert.Equal("P1 is counted from its typed Pile count, 24. | No pile in Piles is of type P1.",
                            Of(PileRules.CountedAsTyped, Piles(Sheet.Row("A1", "P9", 1000, 2000, -2.5, -20.575))));

        /// <summary>One line for a type: it names the piles and the blank column, and what the elevation sheet shows in their place.</summary>
        [Fact]
        public void Missing_levels_explain_the_omitted_toe()
        {
            object[] P(string mark, object cutOff, object toe) => Sheet.Row(mark, "P1", 1003, 2000, cutOff, toe);
            const string Rule = "The elevation sheet writes a toe and draws the shaft below the cage only where every pile of a type has both levels. For P1 it draws no more than"
                                + " the bottom cover there.";
            const string Foot = " Enter ";
            Assert.Equal("1 of P1's 2 piles, A2, has no Toe level. | " + Rule + Foot + "Toe in Piles.",
                         Of(PileRules.MissingPileLevels, Piles(Pile("A1"), P("A2", -2.5, null))));
            Assert.Equal("1 of P1's 2 piles, A2, has no Cut-off level. | " + Rule + " Its other levels are given as depths below cut-off." + Foot + "Cut-off in Piles.",
                         Of(PileRules.MissingPileLevels, Piles(Pile("A1"), P("A2", null, -20.5))));
            Assert.Equal("3 of P1's 4 piles, A2, A3 and 1 with no name, have no Cut-off or Toe level. | " + Rule + " Its other levels are given as depths below cut-off." + Foot
                         + "Cut-off or Toe in Piles.",
                         Of(PileRules.MissingPileLevels, Piles(Pile("A1"), P("A2", null, null), P("A3", -2.5, null), P(null, null, -20.5))));
            Assert.Equal("No pile of P1 has a Toe level. | " + Rule + Foot + "Toe in Piles.",
                         Of(PileRules.MissingPileLevels, Piles(P("A1", -2.5, null), P("A2", -2.5, null))));
        }

        [Fact]
        public void Piles_of_more_than_one_length()
        {
            const string detail = " | They all get the same cage. Correct Cut-off or Toe in Piles, or give each length a pile type of its own.";
            Assert.Equal("P1's piles are not all one length: A2 is 18,000 mm; A1 and A3 are 20,000 mm." + detail,
                         Of(PileRules.PileLengthsDiffer, Piles(Pile("A1", -22.5), Pile("A2"), Pile("A3", -22.5))));
            // More than four are counted, not listed; a hair apart, each is written with the places that tell them apart.
            Assert.Equal("P1's piles are not all one length: A1 is 18,000 mm; A2 is 19,000 mm; A3 is 20,000 mm; 2 more are up to 22,000 mm." + detail,
                         Of(PileRules.PileLengthsDiffer, Piles(Pile("A1"), Pile("A2", -21.5), Pile("A3", -22.5), Pile("A4", -23.5), Pile("A5", -24.5))));
            Assert.Equal("P1's piles are not all one length: A1 is 18,000 mm; A2 is 18,000.01 mm." + detail,
                         Of(PileRules.PileLengthsDiffer, Piles(Pile("A1"), Pile("A2", -20.50001))));
            // More than five of a length are counted, and so are those with no name.
            Assert.Equal("P1's piles are not all one length: A1, A2, A3, A4, A5 and 2 more are 18,000 mm; B and 1 with no name are 20,000 mm." + detail,
                         Of(PileRules.PileLengthsDiffer, Piles(Enumerable.Range(1, 7).Select(i => Pile("A" + i)).Concat(new[] { Pile("B", -22.5), Pile(null, -22.5) }).ToArray())));
        }

        [Fact]
        public void Caps_with_no_name_one_name_twice_or_a_name_not_there()
        {
            Assert.Equal("Row 6 of Pile caps has no Cap name. | A row with no name is left out, as no pile can name it. Correct Cap in Pile caps.",
                         Of(TableRuleIds.MissingKey, Caps(Sheet.Row("PC1", 1500), Sheet.Row(null, 1500))));
            Assert.Equal("Cap PC1 is on rows 5, 6 of Pile caps. | The first row's Thickness is used. Correct Cap in Pile caps, or delete the extra rows.",
                         Of(TableRuleIds.DuplicateKey, Caps(Sheet.Row("PC1", 1500), Sheet.Row("PC1", 1800))));
            Assert.Equal("Pile A1 names cap PC9, which Pile caps does not hold. | It is taken as a pile with no cap."
                         + " Correct Cap in Piles, or add the cap to Pile caps.", Of(PileRules.UnknownCap, Piles(Pile("A1", cap: "PC9"))));
        }

        // None says a pile is counted, a cap used or a cage drawn where it is not (#1882's gate).
        [Fact]
        public void What_is_left_out_is_not_said_to_be_used()
        {
            object[] unknown = Sheet.Row("B", "P9", 1000, 2000, -2.5, -20.575);
            Assert.Equal("Pile B is on rows 6, 7 of Piles. | Correct Pile in Piles, or delete the extra rows.",
                         Of(TableRuleIds.DuplicateKey, Piles(Pile("A1"), unknown, unknown)));
            Assert.EndsWith(" | Correct Cap in Piles, or add the cap to Pile caps.",
                            Of(PileRules.UnknownCap, Piles(Pile("A1"), Sheet.Row("A2", "P9", 1000, 2000, -2.5, -20.575, null, null, "PC9"))));
            Assert.EndsWith(" | Only the first row counts, and its Thickness can't be used. Correct Cap in Pile caps, or delete the extra rows.",
                            Of(TableRuleIds.DuplicateKey, Caps(Sheet.Row("PC1", null), Sheet.Row("PC1", 1800))));
        }

        // Main bars that run into each other, or no Diameter: the type has no drawings.
        [Theory]
        [InlineData(PileTables.Longitudinal, PileTables.Count, 200)]
        [InlineData(PileTables.Types, PileTables.Diameter, null)]
        public void A_type_with_no_drawings_is_not_said_to_be_drawn(string table, string column, object value)
        {
            KeyValuePair<string, object[][]> stops = Put(table, 0, column, value), caps = Caps(Sheet.Row("PC1", 1500), Sheet.Row("PC2", 1800));
            Assert.EndsWith(" mm. | Correct Cut-off or Toe in Piles, or Cage length in Pile types.", Of(PileRules.LevelsDoNotHoldCage, stops, Piles(Pile("A1", -20))));
            Assert.EndsWith(" m. | Correct Cut-off or Toe in Piles.", Of(PileRules.LevelsDoNotHoldCage, stops, Piles(Pile("A1", -2))));
            Assert.EndsWith(" mm. | Correct Cap in Piles, or give each thickness a pile type of its own.",
                            Of(PileRules.CapThicknessesDiffer, stops, caps, Piles(Pile("A1", cap: "PC1"), Pile("A2", cap: "PC2"))));
        }

        [Fact]
        public void Piles_under_caps_of_two_thicknesses()
        {
            KeyValuePair<string, object[][]> caps = Caps(Sheet.Row("PC1", 1500), Sheet.Row("PC2", 1800));
            const string advice = " Correct Cap in Piles, or give each thickness a pile type of its own.";
            Assert.Equal("P1's piles stand under caps of different thickness: A1 is under 1,500 mm; A2 and A3 are under 1,800 mm."
                         + " | The drawings show 1,800 mm, the thickness most of them have." + advice,
                         Of(PileRules.CapThicknessesDiffer, caps, Piles(Pile("A1", cap: "PC1"), Pile("A2", cap: "PC2"), Pile("A3", cap: "PC2"))));
            Assert.Equal("P1's piles stand under caps of different thickness: A2 is under 1,500 mm; A1 is under 1,800 mm."
                         + " | The drawings show 1,800 mm, the thickness that comes first in Piles." + advice,
                         Of(PileRules.CapThicknessesDiffer, caps, Piles(Pile("A1", cap: "PC2"), Pile("A2", cap: "PC1"))));
        }

        [Fact]
        public void The_warning_names_the_cleared_box_and_how_to_restore_the_depth()
        {
            var issue = Assert.Single(PileSchedule.Build(RingZones(3000, 6000, below: false)).Issues, i => i.RuleId == "Z-11");
            Assert.True(IssueWords.TryWord(issue, BarShapeReference.Bs8666Of2020, out string title, out string detail));
            Assert.Equal("P1's spiral and rings start at the pile head, 0 mm.", title);
            Assert.Equal("Spiral and rings 75 mm from head is cleared in Settings. "
                         + "ACI MNL-66 asks for the first one 75 mm or more below the head. Tick the box to start them there.", detail);
        }

        [Theory]
        [InlineData(PileTables.Spiral, "P1's rings start at the pile head, 0 mm.")]
        [InlineData(PileTables.Rings, "P1's spiral starts at the pile head, 0 mm.")]
        public void The_warning_names_only_what_the_type_has(string left, string words)
        {
            PileProject p = RingZones(3000, 6000, below: false);
            var issue = Assert.Single(PileSchedule.Build(new PileProject(p.Preferences, p.Types, p.Longitudinal, left == PileTables.Spiral ? new SpiralZoneRow[0] : p.Spiral,
                                                                         left == PileTables.Rings ? new RingZoneRow[0] : p.Rings, p.Piles)).Issues, i => i.RuleId == "Z-11");
            Assert.True(IssueWords.TryWord(issue, BarShapeReference.Bs8666Of2020, out string title, out _));
            Assert.Equal(words, title);
        }

        private static PileProject SpiralChange(double end) =>
            Caged(20000, new[] { new LongitudinalZoneRow(0, "P1", 0, 20000, 16, 25) },
                  new[] { new SpiralZoneRow(0, "P1", 0, end, 12, 148), new SpiralZoneRow(1, "P1", end, 20000, 12, 154.9) });

        /// <summary>Each changed pitch and each omitted zone is named in the warning.</summary>
        [Fact]
        public void Spiral_warnings_name_the_zones_and_the_correction()
        {
            Issue rounded = PileSchedule.Build(SpiralChange(10000)).Issues.Single(i => i.RuleId == PileRules.SpiralPitchRounded);
            Assert.True(IssueWords.TryWord(rounded, BarShapeReference.Bs8666Of2020, out string title, out string detail));
            Assert.Contains("145 mm from 0 to 10,000 mm", title);
            Assert.Contains("148 mm", title);
            Assert.Contains("150 mm from 10,000 to 20,000 mm", title);
            Assert.Contains("154.9 mm", title);
            Assert.Contains("Round as the code says", detail);
            Assert.Contains("multiple of 5 mm", detail);

            Issue head = PileSchedule.Build(SpiralChange(60)).Issues.Single(i => i.RuleId == PileRules.EmptySpiralZone);
            Assert.True(IssueWords.TryWord(head, BarShapeReference.Bs8666Of2020, out title, out detail));
            Assert.Equal("P1's spiral zone from 0 to 60 mm has no turn of its own.", title);
            Assert.Equal("It ends before the first turn's level, 75 mm down. The other zones' spiral is made. Correct Length in Spiral zones.", detail);

            var project = new PileProject(new PilePreferences(12000, 60, 48, 48, 100, bottomCover: 0),
                new[] { new PileTypeRow(0, "P1", 1200, 100, 20000, 1) }, new[] { new LongitudinalZoneRow(0, "P1", 0, 20000, 16, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, 19950, 12, 150), new SpiralZoneRow(1, "P1", 19950, 20000, 12, 148) },
                new RingZoneRow[0], new PileRow[0]);
            Issue toe = PileSchedule.Build(project).Issues.Single(i => i.RuleId == PileRules.EmptySpiralZone);
            Assert.True(IssueWords.TryWord(toe, BarShapeReference.Bs8666Of2020, out title, out detail));
            Assert.Equal("P1's spiral zone from 19,950 to 20,000 mm has no turn of its own.", title);
            Assert.Equal("No turn fits below 19,925 mm, the lowest a turn may stand, 75 mm above the pile's toe. The other zones' spiral is made. "
                         + "Correct the Length of the zones above it in Spiral zones, so that it starts higher.", detail);
        }

        /// <summary>One zone and several each read right, and a pitch typed to two decimals never reads as the pitch made (#2470).</summary>
        [Fact]
        public void Spiral_warnings_read_right_for_one_zone_and_for_several()
        {
            const string why = "Dimensions go down to a multiple of 5 mm because Round as the code says is ticked in Settings. "
                               + "Enter a Pitch that is a multiple of 5 mm, or untick that box to keep ";
            Assert.Equal("P1's spiral is wound at 145 mm from 0 to 20,000 mm. You entered 145.04 mm. | " + why + "145.04 mm.",
                         SpiralWords(PileRules.SpiralPitchRounded, 0, 20000, 145.04));
            Assert.Equal("P1's spiral is wound at 145 mm from 0 to 10,000 mm instead of 148 mm and 150 mm from 10,000 to 20,000 mm instead of 154.96 mm. | "
                         + why + "the pitches you entered.",
                         SpiralWords(PileRules.SpiralPitchRounded, 0, 10000, 148, 10000, 20000, 154.96));
            Assert.Equal("P1's spiral zones from 0 to 40 mm and from 40 to 60 mm have no turns of their own. | They end before the first turn's level, 75 mm down."
                         + " The other zones' spiral is made. Correct Length in Spiral zones.",
                         SpiralWords(PileRules.EmptySpiralZone, 0, 40, 150, 40, 60, 150, 60, 20000, 150));
            Assert.Equal("P1's spiral zones from 19,950 to 19,970 mm and from 19,970 to 20,000 mm have no turns of their own. | No turn fits below 19,925 mm,"
                         + " the lowest a turn may stand, 75 mm above the pile's toe. The other zones' spiral is made."
                         + " Correct the Length of the zones above them in Spiral zones, so that they start higher.",
                         SpiralWords(PileRules.EmptySpiralZone, 0, 19950, 150, 19950, 19970, 150, 19970, 20000, 150));
        }

        private static PileProject ShortLap(int change)
            => new PileProject(new PilePreferences(12000, 60, 48, 48, 100,
                    change <= 500 ? BarPastSizeChange.Smaller : BarPastSizeChange.Larger, projection: change == 400 ? 0 : 40),
                new[] { new PileTypeRow(0, "P1", 1200, 100, 12000, 1) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, change, 12, 25), new LongitudinalZoneRow(1, "P1", change, 12000, 12, 16) },
                new[] { new SpiralZoneRow(0, "P1", 0, 12000, 12, 150) },
                new[] { new RingZoneRow(0, "P1", 0, 12000, 16, 2000) }, new PileRow[0]);

        /// <summary>Explain both limits on the overlap and point to the zone length.</summary>
        [Theory]
        [InlineData(500, "500", "1,140", "RebarX gave the lower bars their full projection. The upper zone is too short for the full lap.")]
        [InlineData(400, "400", "400", "RebarX started the lower bars at cut-off. The upper zone is too short for the full lap.")]
        [InlineData(11500, "11,500", "500", "RebarX stopped the bars at the bottom of the cage. The lower zone is too short for the full lap.")]
        public void Short_size_lap_words(int change, string at, string used, string why)
        {
            var issue = Assert.Single(PileSchedule.Build(ShortLap(change)).Issues, i => i.RuleId == "Z-14");
            Assert.True(IssueWords.TryWord(issue, BarShapeReference.Bs8666Of2020, out string title, out string detail));
            Assert.Equal($"At {at} mm in P1, 12 bar lines have a short lap. The shortest lap is {used} mm instead of 1,500 mm.", title);
            Assert.Equal(why + " Check Length in Longitudinal zones.", detail);
        }

        private static PileProject ChangedSteel(RingDistribution distribution = RingDistribution.FromTopWithBottomRing)
            => new PileProject(new PilePreferences(12000, 60, 48, 33, 100, addedBarsStart: AddedBarsStart.OneLapAbove,
                                   ringDistribution: distribution, bottomCover: 75, roundAsCode: true),
                new[] { new PileTypeRow(0, "P1", 1500, 100, 20000, 1) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 14000, 12, 25), new LongitudinalZoneRow(1, "P1", 14000, 20000, 20, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, 20000, 12, 150) },
                new[] { new RingZoneRow(0, "P1", 0, 20000, 16, distribution == RingDistribution.EvenWithBothEnds ? 1970 : 2000) },
                new PileRow[0]);

        /// <summary>Show the entered and made dimensions and the option that restores the entry.</summary>
        [Theory]
        [InlineData("Z-09", true, "P1's rings are 1,811 mm apart from 0 to 20,000 mm. You entered 1,970 mm.", "Choose From top")]
        [InlineData("Z-10", false, "P1's 8 added bars start at 12,500 mm. You entered 14,000 mm.", "At zone top")]
        [InlineData("K-17", false, "The ring lap is 530 mm for 16 mm bars. You entered 33 bar diameters, 528 mm.", "such as 35")]
        public void Changed_steel_names_the_values_and_the_remedy(string rule, bool even, string expected, string remedy)
        {
            var project = ChangedSteel(even ? RingDistribution.EvenWithBothEnds : RingDistribution.FromTopWithBottomRing);
            var issue = Assert.Single(PileSchedule.Build(project).Issues, i => i.RuleId == rule);
            Assert.True(IssueWords.TryWord(issue, BarShapeReference.Bs8666Of2020, out string title, out string detail));
            Assert.Equal(expected, title);
            Assert.Contains(remedy, detail);
        }

        private static PileProject LastGap(params RingZoneRow[] rings)
            => new PileProject(new PilePreferences(18000, 40, 60, 40, 100, everyRingGap: true),
                new[] { new PileTypeRow(0, "P1", 1000, 75, 18000, 1) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 18000, 16, 20) },
                new[] { new SpiralZoneRow(0, "P1", 0, 18000, 10, 150) },
                rings.Length > 0 ? rings : new[] { new RingZoneRow(0, "P1", 0, 18000, 16, 2000) },
                new[] { new PileRow(0, "A1", "P1", 1000, 2000, -2.5, -20.575) });

        [Fact]
        public void Last_gap_explains_why_no_ring_is_missing()
        {
            var issue = Assert.Single(PileSchedule.Build(LastGap()).Issues, i => i.RuleId == "Z-12");
            Assert.True(IssueWords.TryWord(issue, BarShapeReference.Bs8666Of2020, out string title, out string detail));
            Assert.Equal("P1's last ring gap is 1,925 mm in the zone from 0 to 18,000 mm. You entered 2,000 mm.", title);
            Assert.Equal("The room left at the end of the zone is less than one spacing, so its last gap is shorter. No ring is missing.", detail);
        }

        [Fact]
        public void A_last_gap_left_off_is_hidden_and_not_counted()
        {
            var issues = PileSchedule.Build(LastGap()).Issues.Where(i => i.RuleId == "Z-12").ToList();
            Assert.Single(issues);
            var choices = WarningChoices.Of(CellValue.Empty);
            Assert.Empty(choices.Shown(issues));
            Assert.Equal(0, choices.TurnedOff(issues));
        }

        [Fact]
        public void Last_gaps_of_two_zones_name_each_zone()
        {
            var project = LastGap(new RingZoneRow(0, "P1", 0, 9000, 16, 2000), new RingZoneRow(1, "P1", 9000, 18000, 16, 2500));
            var issue = Assert.Single(PileSchedule.Build(project).Issues, i => i.RuleId == "Z-12");
            Assert.True(IssueWords.TryWord(issue, BarShapeReference.Bs8666Of2020, out string title, out string detail));
            Assert.Equal("P1's last ring gap is 925 mm instead of 2,000 mm in the zone from 0 to 9,000 mm and "
                         + "1,500 mm instead of 2,500 mm in the zone from 9,000 to 18,000 mm.", title);
            Assert.Equal("The room left at the end of each zone is less than one spacing, so its last gap is shorter. No ring is missing.", detail);
        }

        /// <summary>The ring left out at the cage's end, by the room at each end (#298).</summary>
        [Theory]
        [InlineData(12200, 0, true, "P1's rings leave 100 mm at each end of the cage.", "The cage")]
        [InlineData(12080, 0, true, "P1's rings leave 75 mm at the top of the cage and 5 mm at the bottom.", "The cage")]
        [InlineData(12080, 0, false, "P1's rings leave 40 mm at each end of the cage.", "The cage")]
        [InlineData(12500, 6000, true, "P1's rings leave 500 mm at the bottom of the cage.", "The last ring zone")]
        public void A_ring_left_out_at_the_cage_end_says_the_room_the_reason_and_the_cell(double cage, double joint, bool below, string expected, string what)
        {
            var rings = joint > 0 ? new[] { new RingZoneRow(0, "P1", 0, joint, 16, 1000), new RingZoneRow(1, "P1", joint, cage, 16, 2000) }
                                  : new[] { new RingZoneRow(0, "P1", 0, cage, 16, 2000) };
            var project = new PileProject(new PilePreferences(12000, 60, 48, 48, 100, bottomCover: 75, transverseBelowHead: below),
                new[] { new PileTypeRow(0, "P1", 1200, 100, cage, 1) }, new[] { new LongitudinalZoneRow(0, "P1", 0, cage, 12, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, cage, 12, 150) }, rings, new PileRow[0]);
            Issue issue = Assert.Single(PileSchedule.Build(project).Issues, i => i.RuleId == PileRules.CageEndRingLeftOut);
            Assert.True(IssueWords.TryWord(issue, BarShapeReference.Bs8666Of2020, out string title, out string detail));
            Assert.Equal(expected, title);
            Assert.Equal(what + " is not a whole number of 2,000 mm spacings long, so RebarX uses one ring fewer and keeps the spacing as typed. "
                         + "To have a ring at the end of the cage, correct Length or Spacing in Ring zones.", detail);
        }

        // 20 H25 to 10,000 over 20 H20, laps of 60 diameters: 1,500 at the change.
        private static PileProject Raised(double? raise, double bar = 25, double below = 20, double end = 10000)
            => new PileProject(new PilePreferences(12000, 60, 48, 48, 100, bottomCover: 75), new[] { new PileTypeRow(0, "P1", 1200, 75, 30000, 1) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, end, 20, bar, raiseLapBy: raise), new LongitudinalZoneRow(1, "P1", end, 30000, 20, below) },
                new[] { new SpiralZoneRow(0, "P1", 0, 30000, 12, 150) }, new[] { new RingZoneRow(0, "P1", 0, 30000, 16, 2000) }, new PileRow[0]);

        /// <summary>A Raise lap by that is not used as typed: where, by how much, why, and what to enter (#1628).</summary>
        [Theory]
        [InlineData(25, 20, 10000, "P1's lap at 10,000 mm is raised by 1,500 mm. You entered 2,000 mm.",
                    "A lap can rise by its whole length at most. Enter 1,500 or less in Raise lap by, in Longitudinal zones.")]
        [InlineData(25, 20, 1000, "P1's lap at 1,000 mm is raised by 1,000 mm. You entered 2,000 mm.",
                    "The bars it joins start 1,000 mm above the change of bar size, so the lap cannot start higher. Enter 1,000 or less in Raise lap by, in Longitudinal zones.")]
        [InlineData(20, 25, 10000, "P1's lap at 10,000 mm is not raised. You entered 2,000 mm.",
                    "Settings runs the lower bars up past the change of bar size, so the lap is already above it. Clear Raise lap by.")]
        [InlineData(25, 25, 10000, "P1's lap at 10,000 mm is not raised. You entered 2,000 mm.",
                    "The bars do not change size at the end of this zone. Clear Raise lap by, or enter it on the zone whose bars change size at its end.")]
        public void A_lap_not_raised_as_typed_says_where_why_and_what_to_enter(double bar, double below, double end, string expected, string why)
        {
            Issue issue = Assert.Single(PileSchedule.Build(Raised(2000, bar, below, end)).Issues, i => i.RuleId == PileRules.LapNotRaised);
            Assert.Equal(IssueSeverity.Warning, issue.Severity);
            Assert.Equal(PileTables.RaiseLapBy, Assert.Single(issue.Cells).Column);
            Assert.True(IssueWords.TryWord(issue, BarShapeReference.Bs8666Of2020, out string title, out string detail));
            Assert.Equal(expected, title);
            Assert.Equal(why, detail);
        }

        /// <summary>The bars of a zone must still reach the end of the lap above theirs (#1628).</summary>
        [Theory]
        [InlineData(6000, "P1's lap at 6,000 mm is raised by 700 mm. You entered 1,000 mm.",
                    "A higher lap would shorten the lap above it, at 5,000 mm. Enter 700 or less in Raise lap by, in Longitudinal zones.")]
        [InlineData(5100, "P1's lap at 5,100 mm is not raised. You entered 1,000 mm.",
                    "A higher lap would shorten the lap above it, at 5,000 mm. Clear Raise lap by.")]
        public void A_raise_that_would_shorten_the_lap_above_says_so(double end, string expected, string why)
        {
            var project = new PileProject(new PilePreferences(12000, 60, 48, 48, 100, bottomCover: 75), new[] { new PileTypeRow(0, "P1", 1200, 75, 30000, 1) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 5000, 12, 25), new LongitudinalZoneRow(1, "P1", 5000, end, 12, 20, raiseLapBy: 1000),
                        new LongitudinalZoneRow(2, "P1", end, 30000, 12, 16) },
                new[] { new SpiralZoneRow(0, "P1", 0, 30000, 12, 150) }, new[] { new RingZoneRow(0, "P1", 0, 30000, 16, 2000) }, new PileRow[0]);
            Issue issue = Assert.Single(PileSchedule.Build(project).Issues, i => i.RuleId == PileRules.LapNotRaised);
            Assert.True(IssueWords.TryWord(issue, BarShapeReference.Bs8666Of2020, out string title, out string detail));
            Assert.Equal(expected, title);
            Assert.Equal(why, detail);
        }

        [Theory]
        [InlineData(-100.0, "Raise lap by is −100 mm; Settings is used, as for a blank cell. | It must be 0 to 200,000 mm. Correct Raise lap by in Longitudinal zones.")]
        [InlineData("half", "Raise lap by needs a number, not the text 'half'; Settings is used. | Correct it in Longitudinal zones.")]
        public void A_raise_that_is_no_length_is_not_used(object typed, string expected)
        {
            var one = Assert.Single(RebarXFindings.Of(FindingWordsTests.Workbook(Zones(Sheet.Row("P1", 1, 10000, 20, 25, null, typed),
                                                                                           Sheet.Row("P1", 2, 8000, 20, 20))), CancellationToken.None).Findings,
                                        f => f.Title.StartsWith("Raise lap by", StringComparison.Ordinal));
            Assert.Equal(expected, one.Title + " | " + one.Detail);
        }

        [Fact]
        public void Two_ring_zones_shorter_than_their_spacing_share_one_warning()
        {
            var project = new PileProject(new PilePreferences(12000, 60, 48, 48, 100, bottomCover: 75), new[] { new PileTypeRow(0, "P1", 1200, 100, 9000, 1) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 9000, 12, 25) }, new[] { new SpiralZoneRow(0, "P1", 0, 9000, 12, 150) },
                new[] { new RingZoneRow(0, "P1", 0, 4075, 16, 2000), new RingZoneRow(1, "P1", 4075, 5000, 16, 2000), new RingZoneRow(2, "P1", 5000, 6200, 16, 2000), new RingZoneRow(3, "P1", 6200, 9000, 16, 2000) },
                new PileRow[0]);
            Issue issue = PileSchedule.Build(project).Issues.Single(i => i.RuleId == PileRules.RingGapsDiffer);
            Assert.True(IssueWords.TryWord(issue, BarShapeReference.Bs8666Of2020, out string title, out string detail));
            Assert.Equal("P1's rings are 925 mm apart from 4,075 to 5,000 mm instead of 2,000 mm and 1,200 mm apart from 5,000 to 6,200 mm instead of 2,000 mm.", title);
            Assert.Equal("Each zone has room for one gap only. In Cage, lengthen each zone until its Spacing fits, or enter a Spacing no larger than its gap.", detail);
        }

        /// <summary>A ring zone shorter than its Spacing has one gap, between its two rings (#2470).</summary>
        [Fact]
        public void A_ring_zone_shorter_than_its_spacing_says_its_gap_and_the_remedy()
        {
            var project = new PileProject(new PilePreferences(12000, 60, 48, 48, 100, bottomCover: 75), new[] { new PileTypeRow(0, "P1", 1200, 100, 9000, 1) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 9000, 12, 25) }, new[] { new SpiralZoneRow(0, "P1", 0, 9000, 12, 150) },
                new[] { new RingZoneRow(0, "P1", 0, 4075, 16, 2000), new RingZoneRow(1, "P1", 4075, 5000, 16, 2000), new RingZoneRow(2, "P1", 5000, 9000, 16, 2000) },
                new PileRow[0]);
            Issue issue = PileSchedule.Build(project).Issues.Single(i => i.RuleId == PileRules.RingGapsDiffer);
            Assert.True(IssueWords.TryWord(issue, BarShapeReference.Bs8666Of2020, out string title, out string detail));
            Assert.Equal("P1's rings are 925 mm apart from 4,075 to 5,000 mm. You entered 2,000 mm.", title);
            Assert.Equal("The zone has room for one gap only. In Cage, lengthen the zone until 2,000 mm fits, or enter a Spacing of 925 mm or less.", detail);
        }

        /// <summary>A size change's lap that is longer than its bars' zone there says where they reach, why, and what length holds it (#2470).</summary>
        [Theory]
        [InlineData("P1's 12 bars of 32 mm start at 3,380 mm. You entered 5,000 mm. The lap past the change of bar size at 5,300 mm needs 1,920 mm, "
                    + "but you entered these bars for only 300 mm there. Make that length at least 1,920 mm, or enter a shorter lap.",
                    5000, 12, 20, 5300, 24, 20, 12000, 24, 32)]
        [InlineData("P1's 12 bars of 32 mm stop at 7,920 mm. You entered 6,300 mm. The lap past the change of bar size at 6,000 mm needs 1,920 mm, "
                    + "but you entered these bars for only 300 mm there. Make that length at least 1,920 mm, or enter a shorter lap.",
                    6000, 24, 32, 6300, 24, 20, 12000, 12, 20)]
        [InlineData("P1's 12 bars of 32 mm start 1,280 mm above cut-off. You entered 200 mm. The lap past the change of bar size at 500 mm needs 1,920 mm, "
                    + "but you entered these bars for only 300 mm there. Make that length at least 1,920 mm, or enter a shorter lap.",
                    200, 12, 20, 500, 24, 20, 12000, 24, 32)]
        [InlineData("P1's 4 bars of 32 mm stop at 4,920 mm instead of 3,300 mm and 4 bars of 32 mm stop at 4,920 mm instead of 3,600 mm. "
                    + "Each laps past a change of bar size, further than the length you entered these bars for there. "
                    + "Make those lengths at least one lap, or enter a shorter lap.",
                    3000, 20, 32, 3300, 20, 20, 3600, 16, 20, 12000, 12, 20)]
        public void A_lap_past_the_end_of_its_bars_says_what_holds_it(string expected, params int[] zones)
        {
            var project = new PileProject(new PilePreferences(12000, 60, 48, 48, 100, bottomCover: 75, projection: 40),
                new[] { new PileTypeRow(0, "P1", 1500, 100, 12000, 1) },
                Enumerable.Range(0, zones.Length / 3).Select(i => new LongitudinalZoneRow(i, "P1", i == 0 ? 0 : zones[3 * i - 3], zones[3 * i],
                    zones[3 * i + 1], zones[3 * i + 2])).ToArray(),
                new[] { new SpiralZoneRow(0, "P1", 0, 12000, 12, 150) }, new[] { new RingZoneRow(0, "P1", 0, 12000, 16, 2000) }, new PileRow[0]);
            var issue = Assert.Single(PileSchedule.Build(project).Issues, i => i.RuleId == PileRules.BarsOutsideZone);
            Assert.Equal(IssueSeverity.Warning, issue.Severity);
            Assert.All(issue.Cells, c => Assert.Equal(PileTables.To, c.Column));
            Assert.True(IssueWords.TryWord(issue, BarShapeReference.Bs8666Of2020, out string title, out string detail));
            Assert.Equal(expected, title + " " + detail);
        }

        /// <summary>One bar reads as one, and the ring lap's example is never the one typed nor a shorter one (#2470).</summary>
        [Fact]
        public void One_bar_and_a_typed_multiple_read_right()
        {
            string Words(PilePreferences preferences, string rule, double ring, params int[] zones)
            {
                var project = new PileProject(preferences, new[] { new PileTypeRow(0, "P1", 1500, 100, 12000, 1) },
                    Enumerable.Range(0, zones.Length / 3).Select(i => new LongitudinalZoneRow(i, "P1", i == 0 ? 0 : zones[3 * i - 3], zones[3 * i],
                        zones[3 * i + 1], zones[3 * i + 2])).ToArray(),
                    new[] { new SpiralZoneRow(0, "P1", 0, 12000, 12, 150) }, new[] { new RingZoneRow(0, "P1", 0, 12000, ring, 2000) }, new PileRow[0]);
                var issue = Assert.Single(PileSchedule.Build(project).Issues, i => i.RuleId == rule);
                Assert.True(IssueWords.TryWord(issue, BarShapeReference.Bs8666Of2020, out string title, out string detail));
                return title + " " + detail;
            }
            Assert.Equal("P1's 1 bar of 32 mm starts at 3,380 mm. You entered 5,000 mm. The lap past the change of bar size at 5,300 mm needs 1,920 mm, "
                         + "but you entered this bar for only 300 mm there. Make that length at least 1,920 mm, or enter a shorter lap.",
                         Words(new PilePreferences(12000, 60, 48, 48, 100, bottomCover: 75), "Z-10", 16, 5000, 12, 20, 5300, 13, 20, 12000, 13, 32));
            Assert.EndsWith("Settings extends this bar one lap past its zone. Choose None for Bars past zone change to stop it at the zone's end.",
                         Words(new PilePreferences(12000, 60, 48, 48, 100, bottomCover: 75, barsPastZoneChange: BarsPastZoneChange.OneLap), "Z-10", 16,
                               5000, 13, 20, 12000, 12, 20));
            string Lap(double lap, double bar) => Words(new PilePreferences(12000, 60, 48, lap, 100, bottomCover: 75, roundAsCode: true), "K-17", bar, 12000, 12, 20);
            Assert.EndsWith("Enter a multiple of 5 bar diameters, such as 50, or untick that box.", Lap(48, 16));
            Assert.EndsWith(" is ticked in Settings. Untick that box to keep what you entered.", Lap(35, 12.7));
            Assert.EndsWith(" is ticked in Settings. Untick that box to keep what you entered.", Lap(33, 12.7));
        }

        /// <summary>One warning lists both changed rows, with separate causes for gaps and run-ons.</summary>
        [Fact]
        public void Two_zones_share_one_warning_for_each_cause()
        {
            var project = new PileProject(new PilePreferences(12000, 60, 48, 40, 100, bottomCover: 75, ringDistribution: RingDistribution.EvenWithBothEnds,
                    barsPastZoneChange: BarsPastZoneChange.TypedLength, barsPastZoneChangeLength: 500),
                new[] { new PileTypeRow(0, "P1", 1500, 100, 18000, 1) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 6000, 20, 25), new LongitudinalZoneRow(1, "P1", 6000, 12000, 16, 25),
                        new LongitudinalZoneRow(2, "P1", 12000, 18000, 10, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, 18000, 12, 150) },
                new[] { new RingZoneRow(0, "P1", 0, 9000, 16, 2000), new RingZoneRow(1, "P1", 9000, 18000, 16, 2500) },
                new PileRow[0]);
            var issues = PileSchedule.Build(project).Issues;
            string Words(string rule)
            {
                var issue = Assert.Single(issues, i => i.RuleId == rule);
                Assert.Equal(new[] { 0, 1 }, issue.Cells.Select(c => c.Row));
                Assert.True(IssueWords.TryWord(issue, BarShapeReference.Bs8666Of2020, out string title, out string detail));
                return title + " " + detail;
            }
            string bars = Words(PileRules.BarsOutsideZone);
            Assert.Contains("4 bars stop at 6,500 mm instead of 6,000 mm", bars);
            Assert.Contains("6 bars stop at 12,500 mm instead of 12,000 mm", bars);
            Assert.Contains("Choose None", bars);
            string rings = Words(PileRules.RingGapsDiffer);
            Assert.Contains("1,785 mm apart from 0 to 9,000 mm instead of 2,000 mm", rings);
            Assert.Contains("2,250 mm apart from 9,000 to 18,000 mm instead of 2,500 mm", rings);
        }

        private static string SpiralWords(string rule, params double[] zones)
        {
            var project = new PileProject(new PilePreferences(12000, 60, 48, 48, 100, bottomCover: 0),
                new[] { new PileTypeRow(0, "P1", 1200, 100, 20000, 1) }, new[] { new LongitudinalZoneRow(0, "P1", 0, 20000, 16, 25) },
                Enumerable.Range(0, zones.Length / 3).Select(i => new SpiralZoneRow(i, "P1", zones[3 * i], zones[3 * i + 1], 12, zones[3 * i + 2])).ToArray(),
                new RingZoneRow[0], new PileRow[0]);
            Issue issue = PileSchedule.Build(project).Issues.Single(i => i.RuleId == rule);
            Assert.True(IssueWords.TryWord(issue, BarShapeReference.Bs8666Of2020, out string title, out string detail));
            return title + " | " + detail;
        }

        // A 9 m cage with the bottom cover given and no levels (#1561).
        private static PileProject OnToe(double bottomCover)
            => OnToe(bottomCover, null, new RingZoneRow(0, "P1", 0, 9000, 20, 2000));

        private static PileProject OnToe(double bottomCover, double? toe, params RingZoneRow[] rings)
            => new PileProject(new PilePreferences(12000, 60, 48, 48, 100, bottomCover: bottomCover), new[] { new PileTypeRow(0, "P1", 1200, 100, 9000, 1) },
                               new[] { new LongitudinalZoneRow(0, "P1", 0, 9000, 12, 25) }, new[] { new SpiralZoneRow(0, "P1", 0, 9000, 12, 150) },
                               rings, toe == null ? new PileRow[0] : new[] { new PileRow(0, "A1", "P1", null, null, 0, toe) });

        [Fact]
        public void The_spiral_and_the_rings_end_above_the_toe_and_say_so()
        {
            Issue issue = PileSchedule.Build(OnToe(50)).Issues.Single(i => i.RuleId == PileRules.TransverseAboveToe);
            Assert.True(IssueWords.TryWord(issue, BarShapeReference.Bs8666Of2020, out string title, out string detail));
            Assert.Equal("P1's last ring and spiral turn stand no lower than 8,975 mm, 75 mm above the pile's toe.", title);
            Assert.Equal("The cage ends 50 mm above the toe, and its main bars go on to its end, at 9,000 mm. To keep this from moving the spiral and the rings, leave 75 mm or"
                         + " more below the cage: correct Bottom cover or Cage length in Pile types.", detail);
            // With levels the bottom cover changes nothing: the pile's toe does.
            issue = PileSchedule.Build(OnToe(75, -9.05, new RingZoneRow(0, "P1", 0, 9000, 20, 2000))).Issues.Single(i => i.RuleId == PileRules.TransverseAboveToe);
            Assert.True(IssueWords.TryWord(issue, BarShapeReference.Bs8666Of2020, out title, out detail));
            Assert.EndsWith("leave 75 mm or more below the cage: correct Toe in Piles, or Cage length in Pile types.", detail);
            issue = PileSchedule.Build(OnToe(50, null)).Issues.Single(i => i.RuleId == PileRules.TransverseAboveToe);
            Assert.True(IssueWords.TryWord(issue, BarShapeReference.Bs8666Of2020, out title, out detail));
            Assert.Equal("P1's last spiral turn stands no lower than 8,975 mm, 75 mm above the pile's toe.", title);
            Assert.Contains(" To take the spiral to it, leave", detail);
        }

        /// <summary>Z-02 where the toe, not the zones' ends, leaves no room (#2490): it names the cage's length, and what sets the toe.</summary>
        [Theory]
        [InlineData(140, true, null, "spiral", "P1 has no spiral: no turn fits above the pile's toe.",
            "The spiral runs from 75 mm below the top of the cage to 75 mm above the toe, and the toe is 140 mm down. Check Cage length in Pile types: it is 140 mm. "
            + "To keep it, leave 75 mm or more between the cage and the toe: correct Bottom cover in Pile types.")]
        [InlineData(60, false, -0.07, "ring", "P1 has no rings: none fits above the pile's toe.",
            "The rings stand from the top of the cage to 75 mm above the toe, and the toe is 70 mm down. Check Cage length in Pile types: it is 60 mm. "
            + "To keep it, leave 75 mm or more between the cage and the toe: correct Toe in Piles.")]
        [InlineData(60, true, null, "spiral", "P1 has no spiral: its cage, 60 mm long, ends before the first turn, 75 mm down.", "Correct Cage length in Pile types.")]
        public void A_toe_that_leaves_no_room_is_not_told_as_a_short_zone(int cage, bool below, double? toe, string role, string title, string detail)
        {
            var project = new PileProject(new PilePreferences(12000, 60, 48, 48, 100, bottomCover: 0, transverseBelowHead: below), new[] { new PileTypeRow(0, "P1", 1200, 100, cage, 1) },
                                          new[] { new LongitudinalZoneRow(0, "P1", 0, cage, 12, 25) }, new[] { new SpiralZoneRow(0, "P1", 0, cage, 12, 150) },
                                          new[] { new RingZoneRow(0, "P1", 0, cage, 20, 2000) }, toe == null ? new PileRow[0] : new[] { new PileRow(0, "A1", "P1", null, null, 0, toe) });
            Issue issue = PileSchedule.Build(project).Issues.Single(i => i.RuleId == PileRules.NoZones && i.Data["role"] == role);
            Assert.True(IssueWords.TryWord(issue, BarShapeReference.Bs8666Of2020, out string saidTitle, out string saidDetail));
            Assert.Equal((title, detail), (saidTitle, saidDetail));
        }

        /// <summary>
        /// The section of a last spiral zone the toe shortens (ChatGPT's review of #2156): 8,900 to 9,000 is wound to 8,925, so it is cut at 8,912.5, not
        /// 8,950. A spiral typed short of its cage, to 6,000, moves no section: the stretch below it is cut at its middle, 7,500.
        /// </summary>
        [Theory]
        [InlineData(8900, 9000, 8912.5)]
        [InlineData(3000, 6000, 7500)]
        public void The_lowest_section_stands_where_its_spiral_is(double change, double end, double lowest)
        {
            var project = new PileProject(new PilePreferences(12000, 60, 48, 48, 100, bottomCover: 0), new[] { new PileTypeRow(0, "P1", 1200, 100, 9000, 1) },
                               new[] { new LongitudinalZoneRow(0, "P1", 0, 9000, 12, 25) },
                               new[] { new SpiralZoneRow(0, "P1", 0, change, 12, 150), new SpiralZoneRow(1, "P1", change, end, 12, 100) }, new RingZoneRow[0], new PileRow[0]);
            Assert.Equal(lowest, mbi.rebarx.ui.drawing.PileSections.CutsOf(PileSchedule.Build(project).Types.Single()).Last().At, 6);
        }

        [Fact]
        public void A_ring_zone_with_no_ring_says_why()
        {
            string Says(PileProject project)
            {
                Assert.True(IssueWords.TryWord(PileSchedule.Build(project).Issues.Single(i => i.RuleId == PileRules.EmptyRingZone), BarShapeReference.Bs8666Of2020,
                                               out string title, out string detail));
                return title + " | " + detail;
            }

            Assert.Equal("P1's ring zone from 6,075 to 7,000 mm has no ring of its own. | The zone above already has a ring at 6,075 mm, and the next one, 2,000 mm"
                         + " further, is past this zone's end. The other zones' rings are made. Correct Spacing or Length in Ring zones.", Says(RingZones(6075, 7000)));
            Assert.Equal("P1's ring zone from 0 to 40 mm has no ring of its own. | It ends before the first ring's level, 75 mm down. The other zones' rings are made."
                         + " Correct Length in Ring zones.", Says(RingZones(40, 7000)));
            Assert.Equal("P1's ring zone from 8,950 to 9,000 mm has no ring of its own. | No ring of its own fits above 8,925 mm, the lowest a ring may stand, 75 mm above"
                         + " the pile's toe. The other zones' rings are made. Correct Spacing or the Length of the zones above it in Ring zones, so that it starts higher.",
                         Says(OnToe(0, null, new RingZoneRow(0, "P1", 0, 8950, 20, 2000), new RingZoneRow(1, "P1", 8950, 9000, 20, 2000))));
        }

        [Fact]
        public void Short_zone_reports_the_actual_size_and_how_to_keep_the_smaller_bars()
        {
            var rows = Zones(Sheet.Row("P1", 1, 6000, 12, 25), Sheet.Row("P1", 2, 500, 12, 20), Sheet.Row("P1", 3, 11500, 12, 25));
            Assert.Equal("P1 has 12 main bars of 25 mm from 6,000 to 6,500 mm. You entered 12 of 20 mm."
                         + " | This zone is shorter than one lap, so the larger bars above and below run through it: smaller bars here would only lie beside them. "
                         + "The schedule and drawing use the actual bars. Your entries are unchanged. "
                         + "To keep the smaller bars, make the zone at least one lap long: correct Length in Longitudinal zones.",
                         Of(PileRules.BarsContinue, rows));
        }

        [Fact]
        public void Short_zone_reports_the_actual_count_and_keeps_the_workbook_values()
        {
            var rows = Zones(Sheet.Row("P1", 1, 6000, 20, 25), Sheet.Row("P1", 2, 500, 10, 25), Sheet.Row("P1", 3, 11500, 20, 25));
            Assert.Equal("P1 has 20 main bars from 6,000 to 6,500 mm. You entered 10."
                         + " | The returning bars continue through this zone because their ends would be less than one lap apart. "
                         + "The schedule and drawing use the actual count. Your entries are unchanged.", Of(PileRules.BarsContinue, rows));
            var project = With(rows);
            var type = PileSchedule.Build(project).Types.Single();
            Assert.Equal(10, project.Longitudinal[1].Count);
            Assert.Equal(20, type.LongitudinalZones[1].Count);
        }

        [Theory]
        [InlineData(null, AddedBarsStart.AtZoneTop)]
        [InlineData("At zone top", AddedBarsStart.AtZoneTop)]
        [InlineData("One lap above", AddedBarsStart.OneLapAbove)]
        [InlineData("At lower cage start", AddedBarsStart.AtLowerCageStart)]
        public void Added_bars_start_reads_the_workbook_words(string value, AddedBarsStart expected)
        {
            var settings = Put(PileTables.Settings, 0, PileTables.AddedBarsStart, value);
            var project = With(settings, Zones(Sheet.Row("P1", 1, 7000, 10, 25), Sheet.Row("P1", 2, 11000, 20, 25)));
            Assert.Equal(expected, project.Preferences.AddedBarsStart);
            // At 7 m the lower cage has not started yet. The added bars cannot be shortened to its start.
            double start = expected == AddedBarsStart.OneLapAbove ? 5500 : 7000;
            Assert.Contains(PileSchedule.Build(project).Types.Single().Lines, l => l.Bars[0].From == start);
        }

        [Fact]
        public void Bundles_warn_about_the_change_and_explain_how_bars_continue()
        {
            Assert.Equal("P1's bundles do not line up at 10,000 mm: 10 bundles of 2 above and 12 single bars below."
                         + " | RebarX kept the bar counts and reused the positions of continuing bars. Some positions may have more bars than others. Check Count and Bars per bundle in Longitudinal zones.",
                         Of(PileRules.BundleChange, Zones(Sheet.Row("P1", 1, 10000, 20, 25, 2), Sheet.Row("P1", 2, 8000, 12, 25))));
            Assert.Equal("P1's main bars change size at 10,000 mm, where they are in bundles."
                         + " | RebarX kept both sizes and lapped the bars at the change. The laps can crowd the bundles. Check Bar size and Bars per bundle in Longitudinal zones.",
                         Of(PileRules.BundleChange, Zones(Sheet.Row("P1", 1, 10000, 20, 25, 2), Sheet.Row("P1", 2, 8000, 20, 20, 2))));
        }

        [Theory]
        [InlineData(18000, double.NaN, PileRules.CageSplitByStock, "P1 is made in 2 cages, 12,000 and 8,500 mm long.",
                    "With no usable Maximum lifted cage length in Settings, a cage is taken as no longer than a stock bar, 12,000 mm, and each has"
                    + " its own spiral. If the crane lifts a longer or a shorter one, type its length there.")]
        [InlineData(11500, double.NaN, PileRules.CageSplitByStock, "P1 is made in 2 cages, 12,000 and 2,000 mm long.",
                    "With no usable Maximum lifted cage length in Settings, a cage is taken as no longer than a stock bar, 12,000 mm, and each has"
                    + " its own spiral. The last one is mostly lap: one cage in place of the last two would be 12,500 mm long."
                    + " If the crane lifts a longer or a shorter one, type its length there.")]
        [InlineData(9000, 8000, PileRules.CageOverLimit, "P1's cage from " + "\u2212" + "1,000 to 9,000 mm is 10,000 mm long, longer than the 8,000 mm the crane lifts.",
                    "It is still made and drawn, as no bar is cut short to suit a cage. Correct Maximum lifted cage length in Settings,"
                    + " or for shorter bars Stock length in Settings.")]
        [InlineData(9000, 9999.99, PileRules.CageOverLimit, "P1's cage from " + "\u2212" + "1,000 to 9,000 mm is 10,000 mm long, longer than the 9,999.99 mm the crane lifts.",
                    "It is still made and drawn, as no bar is cut short to suit a cage. Correct Maximum lifted cage length in Settings,"
                    + " or for shorter bars Stock length in Settings.")]
        public void The_cages_a_pile_is_made_in_are_told_in_words(double length, double lifted, string rule, string title, string detail)
        {
            Issue issue = PileSchedule.Build(Cage(length, lifted)).Issues.Single(i => i.RuleId == rule);
            Assert.True(IssueWords.TryWord(issue, BarShapeReference.Bs8666Of2020, out string saysTitle, out string saysDetail));
            Assert.Equal((title, detail), (saysTitle, saysDetail));
        }

        /// <summary>From the bottom the short cage is the first (#1222).</summary>
        [Fact]
        public void The_short_cage_is_told_at_the_end_it_is_at()
        {
            Issue issue = PileSchedule.Build(Cage(11500, double.NaN, FullStockBars.FromBottom)).Issues.Single(i => i.RuleId == PileRules.CageSplitByStock);
            Assert.True(IssueWords.TryWord(issue, BarShapeReference.Bs8666Of2020, out string title, out string detail));
            Assert.Equal("P1 is made in 2 cages, 2,000 and 12,000 mm long.", title);
            Assert.Contains(" The first one is mostly lap: one cage in place of the first two would be 12,500 mm long.", detail);
        }

        /// <summary>C-05 (#1747, the owner's «E والمثني بعدين»): the room, the most that fits if the designer confirms, or a thicker cap.</summary>
        [Fact]
        public void Bars_too_long_for_their_cap_are_told_in_words()
        {
            (string, string) Says(PileProject project)
            {
                Assert.True(IssueWords.TryWord(PileSchedule.Build(project).Issues.Single(i => i.RuleId == PileRules.BarsPassCap), BarShapeReference.Bs8666Of2020,
                                               out string title, out string detail));
                return (title, detail);
            }

            Assert.Equal(("P1's main bars project further than its pile cap has room for.",
                          "They go 1,000 mm above the cut-off (40 bar diameters), and are listed and drawn so. The cap has room for 475 mm: 600 mm thick, less 75"
                          + " embedment and 50 cover. If the designer confirms the anchorage, correct Bar projection in Settings: the most that fits is 19 bar"
                          + " diameters. Or use a cap at least 1,125 mm thick: correct Thickness in Pile caps."), Says(ThinCap(600)));
            Assert.EndsWith("The cap has no room for them: 100 mm thick, less 75 embedment and 50 cover. No projection fits. Use a cap at least 1,125 mm thick:"
                            + " correct Thickness in Pile caps.", Says(ThinCap(100)).Item2);
            Assert.EndsWith(" The thinnest of its caps is reported; 1 pile stands under a cap too thin for them.", Says(ThinCap(1500, 600)).Item2);
            Assert.EndsWith(" The thinnest of its caps is reported; 2 piles stand under a cap too thin for them.", Says(ThinCap(1000, 900)).Item2);
            Assert.Contains("the most that fits is 1 bar diameter. Or", Says(ThinCap(160)).Item2);
            Assert.StartsWith("They go 800 mm above the cut-off, and are listed and drawn so. The cap has room for 550 mm: 600 mm thick, less 50 cover. If the designer"
                              + " confirms the anchorage, correct Bar projection in Settings: the most that fits is 550 mm.",
                              Says(ThinCap(600, projection: 800, unit: ProjectionUnit.Millimetres, embedment: 0)).Item2);
        }

        /// <summary>The two warnings at a cage joint (#1222): what stands there, why, and the cells to correct.</summary>
        [Fact]
        public void The_laps_at_a_cage_joint_are_told_in_words()
        {
            (string, string) Says(PileProject project, string rule)
            {
                Issue issue = PileSchedule.Build(project).Issues.Single(i => i.RuleId == rule);
                Assert.Equal(IssueSeverity.Warning, issue.Severity);
                Assert.True(IssueWords.TryWord(issue, BarShapeReference.Bs8666Of2020, out string title, out string detail));
                return (title, detail);
            }

            Assert.Equal(("P1's bundled bars lap at one place where two cages meet, from 9,500 to 11,000 and 20,000 to 21,500 mm.",
                          "Each cage is made alone, so both bars of a bundle end level at its joint. The codes ask that laps in a bundle do not"
                          + " overlap (ACI 318-25 25.6.1.7), or stand 1.3 laps apart (EN 1992-1-1 8.9.3(3)). Correct Bars per bundle in Longitudinal zones,"
                          + " or for fewer joints Maximum lifted cage length in Settings."), Says(Bundled(), PileRules.BundleLapsLevel));
            var mixed = Caged(30000, new[] { new LongitudinalZoneRow(0, "P1", 0, 13000, 24, 25, 2),
                                               new LongitudinalZoneRow(1, "P1", 13000, 30000, 36, 25, 3) },
                              new[] { new SpiralZoneRow(0, "P1", 0, 30000, 12, 150) });
            var (where, why) = Says(mixed, PileRules.BundleLapsLevel);
            Assert.Contains("9,500 to 11,000 and 20,000 to 21,500", where);
            Assert.Contains("the bars of each bundle that continue across the joint", why);
            Assert.Contains("Bars per bundle in Longitudinal zones", why);
            // The spacing along the same laps names the same joint and reason: the second lap has as many bars, so it warns too.
            PileProject paired = Bundled(800);
            Issue[] close = PileSchedule.Build(paired).Issues.Where(i => i.RuleId == PileRules.ClearSpacing && i.Data.ContainsKey("lap")).ToArray();
            Assert.Equal(new[] { "9500", "20000" }, close.Select(i => i.Data["from"]));
            Assert.True(IssueWords.TryWord(close[0], BarShapeReference.Bs8666Of2020, out _, out string says));
            Assert.Equal("Two cages meet there, so both bars of each bundle lap at one place, which its own warning explains."
                         + " Concrete may not flow between them. Correct Bars per bundle, Count or Bar in Longitudinal zones, or Minimum clear spacing"
                         + " in Settings.", says);
            Assert.Equal(("P1's spiral changes size at 10,980 mm, and its lap there reaches past the joint of two cages at 11,000 mm.",
                          "It is cut with its whole lap, but each cage has its own spiral, so the lap belongs inside one cage. Move the change of size"
                          + " away from the joint: correct Length in Spiral zones."), Says(SpiralSizes(), PileRules.SpiralLapPastJoint));
        }

        /// <summary>One K-01 explains both the long lap and the lost stagger, even at exactly half stock.</summary>
        [Theory]
        [InlineData(32, 100, "3,200")]
        [InlineData(50, double.NaN, "3,000")]
        [InlineData(32, 200, "6,400")]
        public void A_long_bundle_lap_explains_the_lost_stagger(int bar, double lap, string length)
        {
            var project = new PileProject(
                new PilePreferences(6000, lap, 48, 48, 100, maxLiftedCageLength: Example.AnyCage),
                new[] { new PileTypeRow(0, "P1", 1200, 100, 18000, 1) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 18000, 12, bar, 2) },
                new[] { new SpiralZoneRow(0, "P1", 0, 18000, 12, 150) }, new RingZoneRow[0], new PileRow[0]);
            Issue issue = Assert.Single(PileSchedule.Build(project).Issues, i => i.RuleId == PileRules.LapTooLong);
            Assert.Equal(IssueSeverity.Warning, issue.Severity);
            Assert.Empty(issue.Blocks);
            Assert.True(IssueWords.TryWord(issue, BarShapeReference.Bs8666Of2020, out string title, out string detail));
            Assert.Contains(length + " mm", title);
            Assert.Contains(lap == 200 ? "1,920 mm is used" : "half a 6,000 mm stock bar or more", title);
            Assert.Contains("at one level", detail);
            Assert.Contains("selected stagger", detail);
            Assert.Contains("Longitudinal lap in Settings", detail);
        }

        [Fact]
        public void A_short_bundle_stagger_names_both_bars_and_distinguishes_actual_from_required()
        {
            var project = new PileProject(
                new PilePreferences(9000, double.NaN, 60, 40, 100, projection: 40,
                                    addedBarsStart: AddedBarsStart.AtZoneTop, maxLiftedCageLength: Example.AnyCage),
                new[] { new PileTypeRow(0, "P1", 1600, 75, 42500, 1) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 13700, 13, 32, 1),
                        new LongitudinalZoneRow(1, "P1", 13700, 30100, 26, 32, 2),
                        new LongitudinalZoneRow(2, "P1", 30100, 42500, 39, 32, 3) },
                new[] { new SpiralZoneRow(0, "P1", 0, 42500, 12, 150) }, new RingZoneRow[0], new PileRow[0]);
            var issues = PileSchedule.Build(project).Issues;
            Issue stock = issues.Single(i => i.RuleId == PileRules.LapTooLong);
            Assert.True(IssueWords.TryWord(stock, BarShapeReference.Bs8666Of2020, out string stockTitle, out string stockDetail));
            Assert.Contains("selected stagger", stockTitle);
            Assert.Contains("may coincide", stockDetail);
            Assert.DoesNotContain("They lap at one level", stockDetail);
            Issue issue = issues.Single(i => i.RuleId == PileRules.BundleStaggerShort);
            Assert.True(IssueWords.TryWord(issue, BarShapeReference.Bs8666Of2020, out string title, out string detail));
            Assert.Contains("820 mm apart", title);
            Assert.Contains("at least 2,995.2 mm", title);
            Assert.Contains("P1-02 and P1-03 at 33,736 and 34,556 mm", detail);
            Assert.Contains("This warning alone does not prevent scheduling or drawing", detail);
        }

        /// <summary>With #1926's joint at 11,200 the next cage starts at 9,500. Both are exactly one stock bar.</summary>
        [Fact]
        public void The_new_joint_keeps_the_blank_limit_without_an_overlength_warning()
        {
            var pile = new PileProject(new PilePreferences(12000, 60, 48, 48, 100, projection: 40, bottomCover: 75, barPastSizeChange: BarPastSizeChange.Smaller),
                                       new[] { new PileTypeRow(0, "P1", 1200, 100, 25500, 1) },
                                       new[] { new LongitudinalZoneRow(0, "P1", 0, 9500, 8, 20), new LongitudinalZoneRow(1, "P1", 9500, 25500, 16, 32) },
                                       new[] { new SpiralZoneRow(0, "P1", 0, 25500, 12, 150) }, new RingZoneRow[0], new PileRow[0]);
            PileSchedule schedule = PileSchedule.Build(pile);
            Assert.Equal(new[] { (-800d, 11200d), (9500d, 21500d), (19580d, 25500d) }, schedule.Types[0].Cages.Select(c => (c.From, c.To)));
            Assert.DoesNotContain(schedule.Issues, i => i.RuleId == PileRules.CageOverLimit);
            Assert.Contains(schedule.Issues, i => i.RuleId == PileRules.CageSplitByStock);
        }

        /// <summary>With the H32 bar projecting 1,280, the first cage reaches 30 mm past a stock bar. No crane limit was typed.</summary>
        [Fact]
        public void A_cage_past_a_blank_limit_is_told_against_the_stock_bar()
        {
            var pile = new PileProject(new PilePreferences(3000, 60, 48, 48, 100, projection: 40, bottomCover: 75, barPastSizeChange: BarPastSizeChange.Larger),
                                       new[] { new PileTypeRow(0, "P1", 1200, 100, 2600, 1) },
                                       new[] { new LongitudinalZoneRow(0, "P1", 0, 1750, 8, 20), new LongitudinalZoneRow(1, "P1", 1750, 2600, 16, 32) },
                                       new[] { new SpiralZoneRow(0, "P1", 0, 2600, 12, 150) }, new RingZoneRow[0], new PileRow[0]);
            PileSchedule schedule = PileSchedule.Build(pile);
            Assert.False(schedule.Types[0].DrawingStops);
            Issue blank = schedule.Issues.Single(i => i.RuleId == PileRules.CageOverLimit);
            Assert.Equal(IssueSeverity.Warning, blank.Severity);
            Assert.Empty(blank.Blocks);
            Assert.True(IssueWords.TryWord(blank, BarShapeReference.Bs8666Of2020, out string title, out string detail));
            Assert.Equal("P1's cage from \u22121,280 to 1,750 mm is 3,030 mm long, longer than the 3,000 mm stock bar.", title);
            Assert.Equal("It is still made and drawn, as no bar is cut short to suit a cage. If the crane lifts it, type its length:"
                         + " Maximum lifted cage length in Settings. For shorter bars, correct Stock length in Settings.", detail);
        }

        /// <summary>
        /// Every rule of the core, each with a project that raises it. A rule with none here fails, so a new one gets its words
        /// and its place in this list together.
        /// </summary>
        [Theory]
        [MemberData(nameof(Rules))]
        public void Every_rule_is_shown_in_words(string rule)
        {
            Func<PileProject> make;
            Assert.True(Raising.TryGetValue(rule, out make), rule + " has no project here that raises it: add one, and its words.");
            PileProject project = make();
            List<Issue> issues = PileSchedule.Build(project).Issues.Where(i => i.RuleId == rule).ToList();
            Assert.True(issues.Count > 0, rule + " was not raised.");
            foreach (Issue issue in issues)
            {
                Assert.True(IssueWords.TryWord(issue, BarShapeReference.Bs8666Of2020, out string title, out string detail),
                            rule + " has no words for " + string.Join(", ", issue.Data.Select(d => d.Key + " " + d.Value)));
                Assert.EndsWith(".", title);
                Assert.DoesNotMatch(@"\b[A-Z]-\d\d|\d\.\d{4}", title + " " + detail);
            }
        }

        public static IEnumerable<object[]> Rules()
            => typeof(PileRules).GetFields(BindingFlags.Public | BindingFlags.Static).Where(f => f.IsLiteral && f.FieldType == typeof(string))
                                .Select(f => new object[] { (string)f.GetRawConstantValue() });

        private static readonly Dictionary<string, Func<PileProject>> Raising = new Dictionary<string, Func<PileProject>>
        {
            [PileRules.ValueImpossible] = () => With(Put(PileTables.Longitudinal, 0, PileTables.Count, 11.5)),
            [PileRules.TypeWithoutMark] = () => With(Table(PileTables.Types, Sheet.Row(null, 1200, 75, 18000, 1))),
            [PileRules.TypeMarkRepeated] = () => With(Table(PileTables.Types, Sheet.Row("P1", 1200, 75, 18000, 1), Sheet.Row("P1", 1200, 75, 18000, 1))),
            [PileRules.UnknownType] = () => With(Piles(Sheet.Row("A1", "P9", 1000, 2000, -2.5, -20.575))),
            [PileRules.TypeMarkTooLong] = () => With(Table(PileTables.Types, Sheet.Row(new string('P', PileMarks.MaxLength + 1), 1200, 75, 18000, 1))),
            [PileRules.ProjectNameTooLong] = () => With(Put(PileTables.Settings, 0, RebarXTables.ProjectName, new string('W', 100))),
            [PileRules.CageShorterThanDiameter] = () => With(Put(PileTables.Types, 0, PileTables.CageLength, 900)),
            [PileRules.ZonesDoNotCover] = () => With(Put(PileTables.Spiral, 1, RebarXTables.Length, 16000)),
            [PileRules.NoZones] = () => With(Table(PileTables.Spiral)),
            [PileRules.BundleChange] = () => With(Zones(Sheet.Row("P1", 1, 10000, 20, 25, 2), Sheet.Row("P1", 2, 8000, 12, 25))),
            [PileRules.EmptyRingZone] = () => RingZones(6075, 7000),
            [PileRules.SpiralPitchRounded] = () => With(Put(PileTables.Spiral, 0, PileTables.Pitch, 148)),
            [PileRules.TransverseAtHead] = () => RingZones(3000, 6000, below: false),
            [PileRules.LastRingGapDiffers] = () => LastGap(),
            [PileRules.CageEndRingLeftOut] = () => LastGap(new RingZoneRow(0, "P1", 0, 18000, 16, 2200)),
            [PileRules.RingGapsDiffer] = () => ChangedSteel(RingDistribution.EvenWithBothEnds),
            [PileRules.RingLapRounded] = () => ChangedSteel(),
            [PileRules.BarsOutsideZone] = () => ChangedSteel(),
            [PileRules.ShortSizeLap] = () => ShortLap(500),
            [PileRules.LapNotRaised] = () => Raised(2000),
            [PileRules.EmptySpiralZone] = () => SpiralChange(60),
            [PileRules.TransverseAboveToe] = () => OnToe(50),
            [PileRules.BarsContinue] = () => With(Zones(Sheet.Row("P1", 1, 6000, 20, 25), Sheet.Row("P1", 2, 500, 10, 25),
                                                       Sheet.Row("P1", 3, 11500, 20, 25))),
            [PileRules.NoRoom] = () => With(Put(PileTables.Types, 0, PileTables.Cover, 500), Put(PileTables.Types, 0, PileTables.Diameter, 1000)),
            [PileRules.DetailingBarCount] = () => With(Put(PileTables.Longitudinal, 0, PileTables.Count, 3)),
            [PileRules.DetailingLeastSteel] = () => With(Put(PileTables.Longitudinal, 0, PileTables.Count, 5)),
            [PileRules.DetailingTopLength] = () => With(Put(PileTables.Types, 0, PileTables.CageLength, 3000), Zones(Sheet.Row("P1", 1, 3000, 20, 25))),
            [PileRules.DetailingTieSize] = () => With(Put(PileTables.Spiral, 0, PileTables.Bar, 8)),
            [PileRules.DetailingEndTurns] = () => With(Put(PileTables.Settings, 0, PileTables.SpiralEndTurns, "None")),
            [PileRules.DetailingTieLap] = () => With(Put(PileTables.Settings, 0, PileTables.LapSpiral, 30)),
            [PileRules.DetailingCover] = () => With(Put(PileTables.Types, 0, PileTables.Cover, 60)),
            [PileRules.DetailingPitch] = () => With(Put(PileTables.Longitudinal, 0, PileTables.Count, 30), Put(PileTables.Spiral, 0, PileTables.Pitch, 450)),
            [PileRules.LapTooLong] = () => With(Put(PileTables.Settings, 0, PileTables.StockLength, 3000)),
            [PileRules.RingLongerThanStock] = () => With(Put(PileTables.Settings, 0, PileTables.StockLength, 3500)),
            [PileRules.LapTooShort] = () => With(Put(PileTables.Settings, 0, PileTables.LapSpiral, 1)),
            [PileRules.LastBarHalfLap] = () => With(Put(PileTables.Settings, 0, PileTables.StockLength, 17000)),
            [PileRules.LapOnLap] = () => With(Zones(Sheet.Row("P1", 1, 11000, 20, 25), Sheet.Row("P1", 2, 7000, 20, 20))),
            [PileRules.RunOverStock] = () => With(),
            [PileRules.SteelGradeUnknown] = () => Grades("S400", null),
            [PileRules.ConcreteGradeUnusable] = () => Grades(null, "C250"),
            [PileRules.ConcreteGradeAsCube] = () => Grades(null, "C40"),
            [PileRules.BundleStaggerShort] = () => new PileProject(
                new PilePreferences(9000, double.NaN, 60, 40, 100, maxLiftedCageLength: Example.AnyCage),
                new[] { new PileTypeRow(0, "P1", 1200, 75, 30000, 1) }, new[] { new LongitudinalZoneRow(0, "P1", 0, 30000, 24, 32, 3) },
                new[] { new SpiralZoneRow(0, "P1", 0, 30000, 12, 150) }, new RingZoneRow[0], new PileRow[0]),
            [PileRules.BundleLapShort] = () => new PileProject(
                new PilePreferences(12000, 40, 60, 40, 100, bundleLapStagger: BundleLapStagger.OneLap),
                new[] { new PileTypeRow(0, "P1", 1200, null, 20000, 1) }, new[] { new LongitudinalZoneRow(0, "P1", 0, 20000, 24, 32, 3) },
                new[] { new SpiralZoneRow(0, "P1", 0, 20000, 12, 150) }, new RingZoneRow[0], new PileRow[0]),
            [PileRules.ClearSpacing] = () => With(Put(PileTables.Longitudinal, 0, PileTables.Count, 40)),
            [PileRules.CageSplitByStock] = () => Cage(18000, double.NaN),
            [PileRules.CageOverLimit] = () => Cage(9000, 8000),
            [PileRules.BundleLapsLevel] = () => Bundled(),
            [PileRules.SpiralLapPastJoint] = () => SpiralSizes(),
            [PileRules.AutomaticProjection] = () => With(Put(PileTables.Settings, 0, PileTables.Projection, null)),
            [PileRules.PileMarkRepeated] = () => With(Piles(Pile("A1"), Pile("A1"))),
            [PileRules.PileWithoutMark] = () => With(Piles(Pile(null))),
            [PileRules.TypeWithoutPiles] = () => With(Types(0), Piles()),
            [PileRules.PileCountDiffers] = () => With(Types(null), Piles(Pile("A1"), Sheet.Row("A2", "P1", null, null, -2.5, -20.575))),
            [PileRules.LevelsDoNotHoldCage] = () => With(Piles(Pile("A1", -20), Pile("A2", -2))),
            [PileRules.TypedCountDiffers] = () => With(Piles(Pile("A1"))),
            [PileRules.MissingPileLevels] = () => With(Piles(Pile("A1"), Sheet.Row("A2", "P1", 1003, 2000, -2.5, null))),
            [PileRules.CountedAsTyped] = () => With(Piles(Sheet.Row("A1", "P9", 1000, 2000, -2.5, -20.575))),
            [PileRules.PileLengthsDiffer] = () => With(Piles(Pile("A1"), Pile("A2", -22.5))),
            [PileRules.CapWithoutName] = () => With(Caps(Sheet.Row(null, 1500))),
            [PileRules.CapNameRepeated] = () => With(Caps(Sheet.Row("PC1", 1500), Sheet.Row("PC1", 1800))),
            [PileRules.UnknownCap] = () => With(Piles(Pile("A1", cap: "PC9"))),
            [PileRules.CapTies] = () => ThinCap(600, ties: true),
            [PileRules.BarsPassCap] = () => ThinCap(600),
            [PileRules.CapThicknessesDiffer] = () => With(Caps(Sheet.Row("PC1", 1500), Sheet.Row("PC2", 1800)), Piles(Pile("A1", cap: "PC1"), Pile("A2", cap: "PC2"))),
        };

        // Case 14's 12 H25 in a 9 m cage, 40 diameters or mm typed above the cut-off, one pile under each cap (#1747).
        /// <summary>C-06 explains the limit and what was made.</summary>
        [Theory]
        [InlineData(40, 0, "past", "1,200", "925 mm", "Shorten Spiral height in the pile cap in Settings")]
        [InlineData(0, 0, "room", "75 mm", "No spiral or rings", "Correct Bar projection in Settings")]
        [InlineData(60, 500, "zone", "spiral zone", "No spiral", "Correct P1's rows in Spiral zones")]
        public void Cap_tie_words(int projection, int start, string problem, string reason, string action, string correct)
        {
            var issue = PileSchedule.Build(ThinCap(2000, projection: projection, ties: true, start: start))
                                    .Issues.Single(i => i.RuleId == PileRules.CapTies);
            Assert.Equal(problem, issue.Data["problem"]);
            var cell = PileInput.Read(Example.Workbook()).Find(Assert.Single(issue.Cells));
            Assert.Equal(PileTables.Settings, cell.TableId);
            Assert.Equal(problem == "past" ? "Spiral height in the pile cap" : "Spiral into the pile cap", cell.Header);
            Assert.True(IssueWords.TryWord(issue, BarShapeReference.Bs8666Of2020, out string title, out string detail));
            Assert.Contains("P1", title);
            Assert.Contains(reason, title + detail);
            Assert.Contains(action, detail);
            Assert.Contains(correct, detail);
        }

        private static PileProject ThinCap(double thickness, double? second = null, double projection = 40, ProjectionUnit unit = ProjectionUnit.BarDiameters, double embedment = 75,
                                           bool ties = false, double start = 0)
            => new PileProject(new PilePreferences(12000, 60, 48, 48, 100, spiralIntoCap: ties, spiralIntoCapLength: 1200,
                                                    projection: projection, projectionUnit: unit, embedment: embedment, bottomCover: 75),
                               new[] { new PileTypeRow(0, "P1", 1200, 100, 9000, null) }, new[] { new LongitudinalZoneRow(0, "P1", 0, 9000, 12, 25) },
                               new[] { new SpiralZoneRow(0, "P1", start, 9000, 12, 150) }, new RingZoneRow[0],
                               new[] { new PileRow(0, "A1", "P1", null, null, null, null, cap: "PC1"), new PileRow(1, "A2", "P1", null, null, null, null, cap: second == null ? "PC1" : "PC2") },
                               new[] { new PileCapRow(0, "PC1", thickness), new PileCapRow(1, "PC2", second ?? 5000) });

        // An 18 m, 11.5 m or other cage of 12 H25 that project 40 bar diameters, with the crane's limit or blank (#1222).
        private static PileProject Cage(double length, double lifted, FullStockBars full = FullStockBars.FromTop)
            => new PileProject(new PilePreferences(12000, 60, 48, 48, 100, projection: 40, bottomCover: 75, maxLiftedCageLength: lifted, fullStockBars: full),
                               new[] { new PileTypeRow(0, "P1", 1200, 100, length, 1) }, new[] { new LongitudinalZoneRow(0, "P1", 0, length, 12, 25) },
                               new[] { new SpiralZoneRow(0, "P1", 0, length, 12, 150) }, new RingZoneRow[0], new PileRow[0]);

        // 30 m of paired H25: three cages, and both bars of each pair go on past both joints (#1222).
        private static PileProject Bundled(double diameter = 1200) => Caged(30000, new[] { new LongitudinalZoneRow(0, "P1", 0, 30000, 24, 25, 2) },
                                                      new[] { new SpiralZoneRow(0, "P1", 0, 30000, 12, 150) }, diameter);

        // 18 m whose spiral changes from H16 to H12 20 mm above the joint, so the H16's lap runs on past it (#1222).
        private static PileProject SpiralSizes() => Caged(18000, new[] { new LongitudinalZoneRow(0, "P1", 0, 18000, 12, 25) },
            new[] { new SpiralZoneRow(0, "P1", 0, 10980, 16, 150), new SpiralZoneRow(1, "P1", 10980, 18000, 12, 150) });

        private static PileProject Caged(double length, LongitudinalZoneRow[] main, SpiralZoneRow[] spiral, double diameter = 1200)
            => new PileProject(new PilePreferences(12000, 60, 48, 48, 100, projection: 40, bottomCover: 75),
                               new[] { new PileTypeRow(0, "P1", diameter, 100, length, 1) }, main, spiral, new RingZoneRow[0], new PileRow[0]);

        // Rings at 2,000 from the top alone, in three zones: the second from `first` to `second` (#1594).
        private static PileProject RingZones(double first, double second, bool below = true)
            => new PileProject(new PilePreferences(12000, 60, 48, 48, 100, ringDistribution: RingDistribution.FromTop, bottomCover: 75, transverseBelowHead: below),
                               new[] { new PileTypeRow(0, "P1", 1200, 100, 9000, 1) }, new[] { new LongitudinalZoneRow(0, "P1", 0, 9000, 12, 25) },
                               new[] { new SpiralZoneRow(0, "P1", 0, 9000, 12, 150) },
                               new[] { new RingZoneRow(0, "P1", 0, first, 20, 2000), new RingZoneRow(1, "P1", first, second, 20, 2000), new RingZoneRow(2, "P1", second, 9000, 20, 2000) },
                               new PileRow[0]);

        private static PileProject Grades(string steel, string concrete)
            => new PileProject(new PilePreferences(12000, double.NaN, double.NaN, double.NaN, 100, steelGrade: steel, concreteGrade: concrete),
                               new PileTypeRow[0], new LongitudinalZoneRow[0], new SpiralZoneRow[0], new RingZoneRow[0], new PileRow[0]);

        private static PileProject With(params KeyValuePair<string, object[][]>[] tables) => PileInput.Read(FindingWordsTests.Workbook(tables)).Project;

        // The one finding of a rule, "title | line", as the window shows it.
        private static string Of(string rule, params KeyValuePair<string, object[][]>[] tables)
            => Assert.Single(RebarXFindings.Of(FindingWordsTests.Workbook(tables), CancellationToken.None).Findings.Where(f => f.RuleId == rule)
                                           .Select(f => f.Title + " | " + f.Detail));

        private static KeyValuePair<string, object[][]> Put(string table, int row, string column, object value) => FindingWordsTests.Put(table, row, column, value);

        private static KeyValuePair<string, object[][]> Table(string table, params object[][] rows) => new KeyValuePair<string, object[][]>(table, rows);

        private static KeyValuePair<string, object[][]> Types(object count) => Table(PileTables.Types, Sheet.Row("P1", 1200, 75, 18000, count));

        private static KeyValuePair<string, object[][]> Zones(params object[][] rows) => Table(PileTables.Longitudinal, rows);

        private static KeyValuePair<string, object[][]> Caps(params object[][] rows) => Table(PileTables.Caps, rows);

        private static KeyValuePair<string, object[][]> Piles(params object[][] rows) => Table(PileTables.Piles, rows);

        private static object[] Pile(string name, double toe = -20.5, string cap = null) => Sheet.Row(name, "P1", 1000, 2000, -2.5, toe, null, null, cap);
    }
}
