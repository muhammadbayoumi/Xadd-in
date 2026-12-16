using System;
using System.Drawing;
using System.Globalization;
using mbi.platform.hosting;
using Xunit;

namespace Platform.Tests.Hosting
{
    public class PlacementRulesTests
    {
        private const string Key = "0,0,1920x1080@96";

        private static MonitorInfo Monitor(int x, int y, int width, int height, int dpi) =>
            new MonitorInfo(new Rectangle(x, y, width, height + 40), new Rectangle(x, y, width, height), dpi, x == 0 && y == 0);

        private static readonly Point Origin = Point.Empty;

        private static readonly MonitorInfo FullHd = Monitor(0, 0, 1920, 1040, 96);

        // KeyOf

        [Fact]
        public void The_order_the_monitors_come_in_does_not_change_the_key()
        {
            var a = Monitor(0, 0, 1920, 1040, 96);
            var b = Monitor(1920, 0, 1280, 680, 144);
            Assert.Equal(MonitorLayout.KeyOf(new[] { a, b }), MonitorLayout.KeyOf(new[] { b, a }));
        }

        [Fact]
        public void A_dpi_change_gives_another_key()
        {
            Assert.NotEqual(
                MonitorLayout.KeyOf(new[] { Monitor(0, 0, 1920, 1040, 96) }),
                MonitorLayout.KeyOf(new[] { Monitor(0, 0, 1920, 1040, 120) }));
        }

        [Fact]
        public void A_monitor_left_of_the_primary_is_written_with_a_hyphen_minus_whatever_the_culture()
        {
            var saved = CultureInfo.CurrentCulture;
            try
            {
                var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
                culture.NumberFormat.NegativeSign = "−";
                CultureInfo.CurrentCulture = culture;
                var key = MonitorLayout.KeyOf(new[] { Monitor(-1280, 0, 1280, 680, 96) });
                Assert.Equal("-1280,0,1280x720@96", key);
            }
            finally
            {
                CultureInfo.CurrentCulture = saved;
            }
        }

        [Fact]
        public void An_empty_or_null_layout_is_refused()
        {
            Assert.Throws<ArgumentException>(() => MonitorLayout.KeyOf(new MonitorInfo[0]));
            Assert.Throws<ArgumentException>(() => MonitorLayout.KeyOf(null));
        }

        // IsUsable

        [Theory]
        [InlineData("", 100, 100, 96)]
        [InlineData(null, 100, 100, 96)]
        [InlineData(Key, 0, 100, 96)]
        [InlineData(Key, 100, 0, 96)]
        [InlineData(Key, 100, 100, 0)]
        public void A_record_without_a_key_a_size_or_a_dpi_is_not_usable(string key, int width, int height, int dpi)
        {
            Assert.False(new WindowPlacementRecord(key, new Rectangle(10, 10, width, height), false, dpi).IsUsable);
        }

        [Fact]
        public void A_complete_record_is_usable()
        {
            Assert.True(new WindowPlacementRecord(Key, new Rectangle(10, 10, 100, 100), false, 96).IsUsable);
        }

        // FirstOpen

        [Fact]
        public void First_open_takes_three_quarters_of_the_work_area_centred()
        {
            Assert.Equal(new Rectangle(240, 130, 1440, 780), PlacementRules.FirstOpen(FullHd, Origin, 600, 400));
        }

        [Fact]
        public void First_open_is_at_least_the_minimum_at_the_monitors_dpi()
        {
            // 1280 x 0.75 = 960 against 900; 680 x 0.75 = 510 against 600.
            var owners = Monitor(1920, 0, 1280, 680, 144);
            Assert.Equal(new Rectangle(2080, 40, 960, 600), PlacementRules.FirstOpen(owners, Origin, 600, 400));
        }

        [Fact]
        public void First_open_is_at_most_the_work_area()
        {
            Assert.Equal(new Rectangle(0, 0, 500, 300), PlacementRules.FirstOpen(Monitor(0, 0, 500, 300, 96), Origin, 600, 400));
        }

        [Fact]
        public void An_odd_remainder_is_halved_by_integer_division()
        {
            // 1001 x 0.75 = 750.75 -> 751; (1001 - 751) / 2 = 125.
            Assert.Equal(125, PlacementRules.FirstOpen(Monitor(0, 0, 1001, 1040, 96), Origin, 600, 400).Left);
        }

        [Fact]
        public void A_share_at_a_half_pixel_rounds_away_from_zero()
        {
            // 1006 x 0.75 = 754.5 -> 755, not the even 754.
            Assert.Equal(755, PlacementRules.FirstOpen(Monitor(0, 0, 1006, 1040, 96), Origin, 600, 400).Width);
        }

        [Fact]
        public void First_open_is_in_workspace_coordinates_when_the_taskbar_is_at_the_left_or_top()
        {
            // Primary work area (48,30)-(1920,1080): 1872 x 1050, so 1404 x 788 centred at screen (282,161).
            var primary = new MonitorInfo(new Rectangle(0, 0, 1920, 1080), new Rectangle(48, 30, 1872, 1050), 96, true);
            var origin = new Point(48, 30);
            Assert.Equal(new Rectangle(234, 131, 1404, 788), PlacementRules.FirstOpen(primary, origin, 600, 400));

            // A second monitor's first-open bounds shift by the same origin.
            var right = Monitor(1920, 0, 1280, 680, 144);
            Assert.Equal(new Rectangle(2032, 10, 960, 600), PlacementRules.FirstOpen(right, origin, 600, 400));
            Assert.Equal(new Rectangle(2032, 10, 960, 600), PlacementRules.ForOpen(null, Key, right, origin, 600, 400).Normal);
        }

        // ForOpen

        [Fact]
        public void No_record_opens_at_the_first_open_bounds()
        {
            var open = PlacementRules.ForOpen(null, Key, FullHd, Origin, 600, 400);
            Assert.Equal(PlacementRules.FirstOpen(FullHd, Origin, 600, 400), open.Normal);
            Assert.False(open.Maximized);
            Assert.False(open.Remembered);
        }

        [Fact]
        public void An_unusable_record_opens_at_the_first_open_bounds()
        {
            var saved = new WindowPlacementRecord(Key, new Rectangle(10, 10, 0, 500), true, 96);
            var open = PlacementRules.ForOpen(saved, Key, FullHd, Origin, 600, 400);
            Assert.Equal(PlacementRules.FirstOpen(FullHd, Origin, 600, 400), open.Normal);
            Assert.False(open.Maximized);
            Assert.False(open.Remembered);
        }

        [Fact]
        public void A_record_from_another_layout_opens_at_the_first_open_bounds()
        {
            var saved = new WindowPlacementRecord("0,0,2560x1440@144", new Rectangle(10, 10, 800, 500), true, 144);
            var open = PlacementRules.ForOpen(saved, Key, FullHd, Origin, 600, 400);
            Assert.Equal(PlacementRules.FirstOpen(FullHd, Origin, 600, 400), open.Normal);
            Assert.False(open.Maximized);
            Assert.False(open.Remembered);
        }

        [Fact]
        public void A_record_from_this_layout_is_restored_as_saved()
        {
            var saved = new WindowPlacementRecord(Key, new Rectangle(100, 50, 800, 500), true, 96);
            var open = PlacementRules.ForOpen(saved, Key, FullHd, Origin, 600, 400);
            Assert.Equal(new Rectangle(100, 50, 800, 500), open.Normal);
            Assert.True(open.Maximized);
            Assert.True(open.Remembered);
        }

        [Fact]
        public void A_record_under_the_minimum_at_its_own_dpi_grows_at_its_left_top_corner()
        {
            var saved = new WindowPlacementRecord(Key, new Rectangle(100, 50, 700, 450), false, 144);
            var open = PlacementRules.ForOpen(saved, Key, FullHd, Origin, 600, 400);
            Assert.Equal(new Rectangle(100, 50, 900, 600), open.Normal);
            Assert.False(open.Maximized);
            Assert.True(open.Remembered);
        }

        [Fact]
        public void A_record_at_a_negative_position_is_not_moved()
        {
            var saved = new WindowPlacementRecord(Key, new Rectangle(-1200, -20, 800, 500), false, 96);
            Assert.Equal(new Rectangle(-1200, -20, 800, 500), PlacementRules.ForOpen(saved, Key, FullHd, Origin, 600, 400).Normal);
        }
    }
}
