using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using Xunit;

namespace RebarX.UI.Tests
{
    public class ColumnWordsTests
    {
        internal static IEnumerable<(string Table, string Header, string Words)> Columns()
        {
            var results = new RebarXResults(new RebarXReads(null, null, () => null));
            foreach (var column in RebarXDerived.TypeFallbacks(null, null))
                yield return (PileTables.Types, column.Header, column.Description);
            foreach (var column in results.TypeColumns(RebarXTables.PileTypes))
                yield return (PileTables.Types, column.Header, column.Description);
            foreach (TableSchema zones in new[] { RebarXTables.LongitudinalZones, RebarXTables.SpiralZones, RebarXTables.RingZones })
                foreach (var column in RebarXDerived.ZoneSpans(zones, () => System.Globalization.CultureInfo.InvariantCulture.NumberFormat).Concat(results.ZoneColumns(zones)))
                    yield return (zones.TableId, column.Header, column.Description);
            foreach (var column in RebarXDerived.SettingsFallbacks())
                yield return (PileTables.Settings, column.Header, column.Description);
        }

        [Fact]
        public void Each_column_says_the_words_the_owner_approved()
        {
            const string span = "Where the zone starts and ends, measured down from the top of the cage.";
            var expected = new List<(string, string, string)>
            {
                (PileTables.Types, "Cover", "The Cover in Settings, as this pile type gives none of its own."),
                (PileTables.Types, "Bottom cover", "The Bottom cover in Settings, or 75 mm where that is blank too."),
                (PileTables.Types, "Pile count", "Counted from Piles: one for each pile of this type."),
                (PileTables.Types, "CSL tube count", "One tube for each 300 mm of the Diameter or part of it, at least 4 and at most 8."),
                (PileTables.Types, "Mass per pile", "The mass of one pile's bars, as the bar schedule lists them, laps included."),
                (PileTables.Types, "Mass", "The mass of the bars in all the piles of this type, as the bar schedule lists them."),
                (PileTables.Types, "Checks", "How many errors and warnings this pile type has. The Issues tab lists them."),
                (PileTables.Longitudinal, "From–to", span),
                (PileTables.Longitudinal, "Clear spacing", "The smallest clear distance between neighbouring bars or bundles in this zone, laps not counted."),
                (PileTables.Spiral, "From–to", span),
                (PileTables.Spiral, "Turns", "The spiral's turns in this zone, with any end turns and any lap with the zone or cage above or below."),
                (PileTables.Spiral, "Spiral length", "The length of these turns along the bar, without the laps that join one stock bar to the next."),
                (PileTables.Spiral, "Bars", "The spiral bars this zone takes in one pile. In brackets, the last bar's length in each cage, in mm."),
                (PileTables.Rings, "From–to", span),
                (PileTables.Rings, "Rings", "The rings this zone takes in one pile. A ring where two zones meet is counted in the upper one."),
                (PileTables.Rings, "Cut length", "The length of the bar for one ring, lap included. More than one where the longitudinal bars change size."),
            };
            string[] choices =
            {
                "Bar past size change", "Added bars start", "Lap clear spacing", "Ring distribution", "Spiral end turns",
                "Round as the code says", "Bar shape reference", "Key plan piles", "Bars past zone change",
                "Stagger of the laps in a bundle", "Test pile title", "Setting-out piles", "Coordinate grid",
                "Bar projection unit", "Show lap sections", "Spiral at a cage joint", "Full stock bars", "Detailing reference",
                "Spiral into the pile cap", "Start the spiral and rings 75 mm below the pile head",
            };
            expected.AddRange(choices.Select(header => (PileTables.Settings, header, "Left blank, so RebarX takes this choice.")));
            Assert.Equal(expected, Columns());
        }

        [Fact]
        public void Every_sentence_is_short_and_plain()
        {
            foreach (string words in Columns().Select(c => c.Words).Distinct())
            {
                Assert.InRange(words.Length, 1, 109);
                Assert.DoesNotMatch(@"#\d|\b[A-Z]{1,2}(-[A-Z]{1,2})?-?\d{1,2}\b", words);
            }
        }

        [Fact]
        public void The_default_bottom_cover_is_the_one_the_words_name() =>
            Assert.Contains(PilePreferences.DefaultBottomCover + " mm", Columns().Single(c => c.Header == "Bottom cover").Words);
    }
}
