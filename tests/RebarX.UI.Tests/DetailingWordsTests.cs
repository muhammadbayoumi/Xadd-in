using System.Collections.Generic;
using System.Linq;
using System.Threading;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.rebarx.ui.results;
using Xunit;
using static RebarX.UI.Tests.FindingWordsTests;

namespace RebarX.UI.Tests
{
    /// <summary>
    /// The words of the detailing checks (#1522), on the example's Ø1200 pile: each says what is wrong, that the bars are made
    /// as typed, the clause, and the cell to correct.
    /// </summary>
    public class DetailingWordsTests
    {
        private static string Of(string rule, params KeyValuePair<string, object[][]>[] tables)
            => Assert.Single(RebarXFindings.Of(Workbook(tables), CancellationToken.None).Findings.Where(f => f.RuleId == rule).Select(f => f.Title + " | " + f.Detail));

        [Fact]
        public void The_example_has_none()
            => Assert.DoesNotContain(RebarXFindings.Of(Workbook(), CancellationToken.None).Findings, f => f.RuleId != null && f.RuleId.StartsWith("D-"));

        [Fact]
        public void Main_bars()
        {
            Assert.Equal("P1 has 3 main bars, under the least, 4. | They are made as typed. ACI 318-25, 13.4.4.1.1(a) and 10.7.3.1(b) ask for this many. Correct Count in Longitudinal zones.",
                         Of(PileRules.DetailingBarCount, Put(PileTables.Longitudinal, 0, PileTables.Count, 3)));
            // 7 x 25² / 1200² is 0.3038 %; 5 bars are 0.2170 %.
            Assert.Equal("P1's main bars are 0.21 % of the pile's area, under the least, 0.25 %. | They are made as typed. ACI 318-25, 13.4.4.1.1(b) asks for this much, unless the design shows that less is enough. Correct Count in Longitudinal zones, or Bar in Longitudinal zones.",
                         Of(PileRules.DetailingLeastSteel, Put(PileTables.Longitudinal, 0, PileTables.Count, 5)));
        }

        [Fact]
        public void A_cage_that_stops_too_high()
            => Assert.Equal("P1's main bars go down 3,000 mm, short of 3,600 mm. | They are made as typed. ACI 318-25, 13.4.4.1.1(c) asks for them over the top 3 m or 3 pile diameters; RebarX takes the larger. Correct Cage length in Pile types and Length in Longitudinal zones.",
                            Of(PileRules.DetailingTopLength, Put(PileTables.Types, 0, PileTables.CageLength, 3000),
                               new KeyValuePair<string, object[][]>(PileTables.Longitudinal, new[] { new object[] { "P1", 1, 3000, 20, 25 } })));

        [Fact]
        public void The_spiral()
        {
            Assert.Equal("P1's spiral is an 8 mm bar, under the smallest, 10 mm. | It is made as typed. ACI 318-25, 13.4.4.1.1(e) asks for this size. Correct Bar in Spiral zones.",
                         Of(PileRules.DetailingTieSize, Put(PileTables.Spiral, 0, PileTables.Bar, 8)));
            Assert.Equal("P1's spiral has no extra turns at its ends. | It is made so, as Settings says. ACI 318-25, 13.4.4.1.1(e) asks for 1 extra turn at each end. Correct Spiral end turns in Settings.",
                         Of(PileRules.DetailingEndTurns, Put(PileTables.Settings, 0, PileTables.SpiralEndTurns, "None")));
            Assert.Equal("P1's spiral lap is 480 mm on 12 mm bars, under the least, 570 mm. | It is made as typed. ACI 318-25, 13.4.4.1.1(e) and 25.5.2 ask for this lap with steel of 420 MPa and concrete of 30 MPa. Correct Spiral lap in Settings, or leave it blank for RebarX to work out.",
                         Of(PileRules.DetailingTieLap, Put(PileTables.Settings, 0, PileTables.LapSpiral, 40)));
            // 30 x 25² / 1200² is 1.3021 %, rounded up; 16 x 25 is 400.
            KeyValuePair<string, object[][]> wide = Put(PileTables.Spiral, 0, PileTables.Pitch, 450);
            Assert.Equal("P1's spiral pitch is 450 mm, over the most, 400 mm. | It is made as typed. The main bars there are 1.31 % of the pile's area. Over 1 %, ACI 318-25, 13.4.4.1.1(f) and 25.7.2.1(b) ask for this pitch where the design needs the main bars in compression. Correct Pitch in Spiral zones.",
                         Of(PileRules.DetailingPitch, wide, Put(PileTables.Longitudinal, 0, PileTables.Count, 30)));
        }

        [Theory]
        [InlineData(PileTables.Types, "Pile types")]
        [InlineData(PileTables.Settings, "Settings")]
        public void The_cover_names_the_cell_it_was_typed_in(string table, string words)
        {
            var given = table == PileTables.Types ? new[] { Put(PileTables.Types, 0, PileTables.Cover, 60) }
                                                  : new[] { Put(PileTables.Types, 0, PileTables.Cover, null), Put(PileTables.Settings, 0, PileTables.Cover, 60) };
            Assert.Equal("P1's cover is 60 mm, under the least, 75 mm. | The cage is made to the cover typed. ACI 318-25, Table 20.5.1.3.4 asks for this much where the concrete is cast against the ground. Correct Cover in "
                         + words + ".", Of(PileRules.DetailingCover, given));
        }
    }
}
