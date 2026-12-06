using System;
using System.Linq;
using System.Windows.Forms;
using mbi.gallery;
using Xunit;

namespace Gallery.Tests
{
    /// <summary>
    /// The capture itself needs a real desktop (a screen copy), which CI does not promise (harness-study 5); what
    /// it decides without one is held here.
    /// </summary>
    public class CaptureNamingTests
    {
        private static Scenario Named(string surface, string state, params ScenarioSize[] sizes) =>
            new Scenario(surface, state, sizes.Length == 0 ? new[] { ScenarioSize.Content } : sizes, ShowMode.Modal,
                () => new Form(), f => true, f => Enumerable.Empty<Marker>());

        [Theory]
        [InlineData("ModernDialog", "Info", "ModernDialog-Info.png")]
        [InlineData("ModernDialog", "Confirm (Yes/No)", "ModernDialog-Confirm-Yes-No.png")]
        [InlineData("ModernDialog", "Arabic RTL", "ModernDialog-Arabic-RTL.png")]
        public void A_picture_is_named_after_its_surface_and_state(string surface, string state, string expected)
        {
            Scenario scenario = Named(surface, state);

            Assert.Equal(expected, CaptureRun.FileName(scenario, scenario.Sizes[0]));
        }

        /// <summary>One rule for the picker's entry, the picture's file and the marker sheet's heading.</summary>
        [Fact]
        public void A_scenario_is_labelled_by_its_state_and_by_its_size_only_when_it_has_several()
        {
            Scenario one = Named("ModernDialog", "Info");
            var minimum = new ScenarioSize("minimum", new System.Drawing.Size(800, 560));
            var typical = new ScenarioSize("typical", new System.Drawing.Size(1200, 760));
            Scenario two = Named("Window", "Sample 1", minimum, typical);

            Assert.Equal("Info", one.Label(one.Sizes[0]));
            Assert.Equal("Sample 1, minimum", two.Label(minimum));
            Assert.Equal("Sample 1, typical", two.Label(typical));
        }

        [Fact]
        public void A_scenario_drawn_at_several_sizes_names_the_size_too()
        {
            var minimum = new ScenarioSize("minimum", new System.Drawing.Size(800, 560));
            var typical = new ScenarioSize("typical", new System.Drawing.Size(1200, 760));
            Scenario scenario = Named("Window", "Sample 1", minimum, typical);

            Assert.Equal("Window-Sample-1-minimum.png", CaptureRun.FileName(scenario, minimum));
            Assert.Equal("Window-Sample-1-typical.png", CaptureRun.FileName(scenario, typical));
        }

        [Fact]
        public void Every_picture_in_the_catalogue_has_a_file_of_its_own()
        {
            var names = ScenarioCatalog.All.SelectMany(s => s.Sizes.Select(size => CaptureRun.FileName(s, size))).ToList();

            Assert.Equal(names.Count, names.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        }
    }
}
