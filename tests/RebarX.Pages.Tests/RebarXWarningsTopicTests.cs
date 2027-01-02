using System.Linq;
using mbi.platform.editing;
using mbi.rebarx.pages;
using mbi.rebarx.ui.results;
using mbi.window.pages;
using Xunit;

namespace RebarX.Pages.Tests
{
    public class RebarXWarningsTopicTests
    {
        private static RecordTopic Topic => Assert.Single(RebarXSettingsTopics.Of(), t => t.Id == "warnings");
        private static RecordChoices Choices => Topic.Choices;

        [Fact]
        public void Topic_and_column_words()
        {
            var topic = Topic;
            Assert.Equal("Project setup", topic.Group);
            Assert.Equal("Warnings", topic.Title);
            Assert.Equal("path M12 3 1.5 21h21L12 3zm0 6v5m0 3v.5", Assert.Single(topic.Icon));
            var words = topic.Choices.Words;
            Assert.Equal(("Warning", "Show", "Recommended", "rule", "All groups"),
                (words.Name, words.Value, words.Usual, words.One, words.All));
            Assert.Equal("Errors, table checks and export omissions always show. These choices only affect what you see.", words.Note);
        }

        [Fact]
        public void Every_rule_once_with_its_availability()
        {
            var items = Choices.Items;
            Assert.Equal(WarningChoices.AlwaysOn.Concat(WarningChoices.Switchable).OrderBy(id => id),
                items.Select(i => i.Id).OrderBy(id => id));
            foreach (var item in items)
            {
                if (WarningChoices.AlwaysOn.Contains(item.Id))
                {
                    Assert.Equal("Always on", item.AlwaysText);
                    Assert.Empty(item.Options);
                }
                else
                {
                    Assert.Null(item.AlwaysText);
                    Assert.Equal(item.Id == "Z-09" ? new[] { "Only where it matters", "Every difference", "Off" }
                        : new[] { "On", "Off" }, item.Options);
                    Assert.Equal(0, item.Usual);
                }
            }
        }

        [Fact]
        public void Groups_in_display_order()
        {
            var items = Choices.Items;
            Assert.Equal(64, items.Count);
            Assert.Equal(new[] { ("Piles", 15), ("Cage", 10), ("Laps and bars", 12), ("Rings and spiral", 10),
                ("Code checks", 8), ("Pile cap", 7), ("Sheet", 2) }, items.GroupBy(i => i.Group).Select(g => (g.Key, g.Count())));
        }

        [Fact]
        public void Empty_cell_shows_every_rule()
        {
            var choices = Choices;
            Assert.All(WarningChoices.Switchable, id => Assert.Equal(0, choices.Chosen(CellValue.Empty, id)));
            Assert.Equal("0 off · 17 always on", choices.Line(CellValue.Empty));
        }

        [Fact]
        public void Only_the_two_named_rules_are_off()
        {
            var choices = Choices;
            var cell = CellValue.FromText("P-06 off, S-01 off");
            Assert.All(WarningChoices.Switchable, id =>
                Assert.Equal(id == "P-06" || id == "S-01" ? 1 : 0, choices.Chosen(cell, id)));
            Assert.Equal("2 off · 17 always on", choices.Line(cell));
        }

        [Theory]
        [InlineData("", 0)]
        [InlineData("Z-12 on", 1)]
        [InlineData("Z-09 off", 2)]
        [InlineData("Z-09 off, Z-12 on", 2)]
        public void Ring_spacing_writes_each_choice_cleanly(string text, int chosen)
        {
            var choices = Choices;
            var cell = CellValue.FromText(text);
            Assert.Equal(chosen, choices.Chosen(cell, "Z-09"));
            Assert.Equal("", choices.With(cell, "Z-09", 0));
            Assert.Equal("Z-12 on", choices.With(cell, "Z-09", 1));
            Assert.Equal("Z-09 off", choices.With(cell, "Z-09", 2));
        }

        [Fact]
        public void Switching_back_on_clears_the_cell()
        {
            var choices = Choices;
            var text = choices.With(CellValue.Empty, "P-06", 1);
            Assert.Equal("P-06 off", text);
            Assert.Equal("", choices.With(CellValue.FromText(text), "P-06", 0));
        }

        [Fact]
        public void Unknown_entries_survive_without_counting_as_off()
        {
            var choices = Choices;
            var cell = CellValue.FromText("X-99 off, V-01 off");
            Assert.Equal("P-06 off, X-99 off", choices.With(cell, "P-06", 1));
            Assert.Equal("0 off · 17 always on", choices.Line(cell));
        }

        [Fact]
        public void Only_five_rules_have_information_notes()
        {
            var info = new[] { "K-04", "K-05", "K-06", "K-11", "P-08" };
            Assert.All(Choices.Items, i => Assert.Equal(info.Contains(i.Id) ? "Info" : null, i.Note));
        }

        [Fact]
        public void Titles_and_sentences_are_short_and_punctuated()
        {
            Assert.All(Choices.Items, i =>
            {
                Assert.False(i.Title.EndsWith("."));
                Assert.EndsWith(".", i.Words);
                Assert.InRange(i.Words.Length, 1, 90);
            });
        }

        [Fact]
        public void Rule_wording_in_display_order()
        {
            var expected = new[]
            {
                ("V-01", "Unusable value", "A value is missing, outside its range or does not fit the others. A default may be used."),
                ("V-02", "Missing pile type mark", "A pile type has no mark and its row is left out."),
                ("V-03", "Repeated pile type mark", "Several types have the same mark. Only the first row is scheduled."),
                ("V-04", "Unknown pile type", "A zone or pile refers to a type that is missing from Pile types."),
                ("V-05", "Shortened bar marks", "The pile type mark is too long to fit in the bar mark."),
                ("V-06", "Short cage", "The cage is shorter than the pile diameter. Check the units."),
                ("P-01", "Repeated pile mark", "More than one pile has the same mark."),
                ("P-02", "Missing pile mark", "A pile has no mark."),
                ("P-03", "No piles of this type", "The pile count is zero. Bars are listed for one pile with zero totals."),
                ("P-04", "Incomplete coordinates", "Some piles have coordinates, but their number differs from the pile count."),
                ("P-05", "Pile levels and cage length", "The toe is above cut-off or the cage and bottom cover do not fit."),
                ("P-06", "Pile count differs", "The typed count differs from the rows in Piles. The schedule uses the rows."),
                ("P-07", "Different pile lengths", "Piles of the same type have different lengths."),
                ("P-08", "Typed pile count used", "Piles contains other types but has no rows for this one."),
                ("P-09", "Missing pile levels", "Some piles of a type have no cut-off level or no toe level."),
                ("S-01", "Tight bar spacing", "Clear spacing falls below the project minimum. Touching bars still raise an error."),
                ("F-01", "No room for a ring or cage", "A ring does not fit inside the main bars, or the cage inside the pile. It is left out."),
                ("Z-01", "Zone coverage", "Zones leave a gap, overlap, end short of the cage or extend beyond it."),
                ("Z-02", "Missing reinforcement zones", "A required zone is absent or there is no room for its bars."),
                ("Z-03", "Bundle change", "Bundles do not line up at a zone boundary, or their bars change size there."),
                ("Z-04", "Bars through a short zone", "Continuing bars change the count or size in a short zone."),
                ("Z-10", "Bars outside their zone", "Bars start above or stop below the specified zone."),
                ("Z-14", "Short lap at a size change", "The bars overlap by less than the lap for the larger bar."),
                ("K-11", "Cage split at stock length", "The cage is split at the stock length because the project has no usable lift limit."),
                ("K-12", "Cage over the lift limit", "A finished cage exceeds the maximum lifted length."),
                ("K-01", "Long lap or limited stagger", "A lap uses at least half a stock bar or the bar cannot take the stagger."),
                ("K-03", "Short lap", "A main bar or spiral lap falls below the minimum length."),
                ("K-04", "Short last bar", "At least half of the last bar in a run is lap."),
                ("K-05", "Overlapping laps", "The last bar in a run laps two bars at once."),
                ("K-06", "Multiple stock bars", "A run needs several stock bars and less than half the last bar is lap."),
                ("K-18", "Lap not raised as entered", "Raise lap by is more than the lap can rise, or its zone has no lap to raise."),
                ("K-07", "Unknown steel grade", "Automatic lengths use the fallback steel grade."),
                ("K-08", "Concrete grade needs review", "The concrete grade is low, or cannot be read and a fallback strength is used."),
                ("K-09", "Cube strength assumed", "One number for the concrete grade is read as cube strength."),
                ("K-10", "Short lap for three bars", "The typed lap falls short of the reference for a bundle of three."),
                ("K-14", "Insufficient stagger", "Lap starts in a bundle are closer together than specified."),
                ("K-15", "Level laps at a cage joint", "Bars in a bundle lap at the same level between cages."),
                ("Z-05", "Empty ring zone", "One ring zone places no rings while another places some."),
                ("Z-06", "Rings or spiral stop early", "The toe limit puts the last ring or turn above the cage end."),
                ("Z-07", "Rounded spiral pitch", "The pitch used is smaller than the pitch entered."),
                ("Z-08", "Empty spiral zone", "One spiral zone makes no turn while another makes turns."),
                ("Z-09", "Ring spacing", "The rings of a zone are closer together than the spacing entered."),
                ("Z-11", "Ties at the head", "The first ring or spiral turn starts at the pile head."),
                ("Z-13", "Ring left out at the cage end", "One ring fewer keeps the spacing you entered."),
                ("K-02", "Ring longer than stock", "A ring needs more than one stock length."),
                ("K-16", "Spiral lap crosses a joint", "The lap between two spiral sizes extends past a cage joint."),
                ("K-17", "Rounded ring lap", "Rounding changes the typed ring lap."),
                ("D-01", "Main bar count", "The zone has fewer main bars than the detailing reference requires."),
                ("D-02", "Main steel area", "The main steel ratio falls below the reference minimum."),
                ("D-03", "Main bar length", "The main bars stop above the depth required by the reference."),
                ("D-04", "Spiral bar size", "The spiral bar is smaller than the reference requires."),
                ("D-05", "Spiral end turns", "There are too few extra turns at the ends of the spiral."),
                ("D-06", "Spiral lap", "The typed spiral lap is shorter than the Class B splice."),
                ("D-07", "Concrete cover", "The cover falls below the reference minimum."),
                ("D-08", "Spiral pitch", "The main steel ratio is over 1 % and the pitch exceeds the reference limit."),
                ("C-01", "Missing cap name", "A cap has no name. Its row is left out."),
                ("C-02", "Repeated cap name", "Several caps have the same name. Only the first row is used."),
                ("C-03", "Unknown cap", "A pile names a cap that does not appear in Pile caps."),
                ("C-04", "Different cap thicknesses", "One pile type sits under caps of different thicknesses."),
                ("C-05", "Projection exceeds cap space", "The typed projection extends past the available space in the thinnest cap."),
                ("C-06", "Cap reinforcement cannot fit", "Cap steel lacks room, exceeds the projection or has no working spiral at the head."),
                ("K-13", "Automatic bar projection", "Bar projection is blank, so it is worked out. It may reach the top of the thinnest cap."),
                ("V-07", "Long project name", "The name extends beyond the title block."),
                ("V-08", "Missing letters", "The sheet's font can't print one or more characters."),
            };
            Assert.Equal(expected, Choices.Items.Select(i => (i.Id, i.Title, i.Words)));
        }
    }
}
