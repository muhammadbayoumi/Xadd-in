using System.Drawing;
using mbi.gallery;
using Xunit;

namespace Gallery.Tests
{
    /// <summary>
    /// The decisions of the capture that composes windows on a desktop of its own (#648): which windows it draws, where,
    /// and when it is used instead of the screen. PrintWindow itself needs a window on a desktop: the manual check on #758.
    /// </summary>
    public class ComposeTests
    {
        [Theory]
        [InlineData("WindowsForms10.Window.8.app.0.141b42a_r9_ad1", true)]
        [InlineData("SysShadow", false)]                  // a menu's shadow, drawn solid black (#918)
        [InlineData("#32770", true)]                        // a native dialog: the confirmation's fallbacks (SX-367)
        [InlineData("ComboLBox", true)]                     // a combo box's open list: the TableEditor's choice list (#932)
        [InlineData("tooltips_class32", true)]              // a tooltip: a cut mark's whole words on Cage's row (#1299)
        [InlineData("UAC_InputIndicatorOverlayWnd", false)] // drawn as a black square (round 2, should 9)
        [InlineData("IME", false)]
        [InlineData("", false)]
        public void Only_the_gallery_s_own_windows_are_composed(string className, bool composed)
        {
            Assert.Equal(composed, Native.IsGalleryClass(className));
        }

        [Fact]
        public void A_window_is_cut_to_its_visible_frame_and_placed_relative_to_the_area()
        {
            var area = new Rectangle(100, 50, 1000, 700);
            var whole = new Rectangle(130, 70, 960, 660);   // with the invisible resize borders
            var frame = new Rectangle(137, 70, 946, 653);   // what Windows draws
            Rectangle source, target;
            Assert.True(Native.TryPlace(whole, frame, area, out source, out target));
            Assert.Equal(new Rectangle(7, 0, 946, 653), source);
            Assert.Equal(new Rectangle(37, 20, 946, 653), target);
        }

        [Fact]
        public void A_window_off_the_area_is_not_drawn()
        {
            Rectangle source, target;
            Assert.False(Native.TryPlace(new Rectangle(0, 0, 50, 50), new Rectangle(0, 0, 50, 50), new Rectangle(100, 100, 10, 10), out source, out target));
        }

        [Fact]
        public void The_backdrop_the_size_of_the_area_is_not_drawn_its_fill_is_the_cleared_colour()
        {
            var area = new Rectangle(100, 50, 1000, 700);
            Rectangle source, target;
            Assert.False(Native.TryPlace(area, area, area, out source, out target));
        }

        [Fact]
        public void A_window_with_no_size_is_not_drawn()
        {
            Rectangle source, target;
            Assert.False(Native.TryPlace(new Rectangle(10, 10, 0, 40), new Rectangle(10, 10, 0, 40), new Rectangle(0, 0, 100, 100), out source, out target));
        }

        [Fact]
        public void With_no_gallery_window_shown_the_composed_picture_is_the_backdrop()
        {
            Sta.Run(() =>
            {
                var area = new Rectangle(-32000, -32000, 40, 30);
                using (Bitmap picture = Native.ComposeWindows(area, CaptureRun.BackdropColour))
                {
                    Assert.Equal(area.Size, picture.Size);
                    Assert.Equal(CaptureRun.BackdropColour.ToArgb(), picture.GetPixel(0, 0).ToArgb());
                    Assert.Equal(CaptureRun.BackdropColour.ToArgb(), picture.GetPixel(39, 29).ToArgb());
                }
            });
        }

        [Fact]
        public void A_readable_screen_is_copied_and_named_screen()
        {
            string path;
            using (Bitmap picture = CaptureRun.CopyArea(new Rectangle(0, 0, 4, 3), a => new Bitmap(a.Width, a.Height),
                a => { throw new System.InvalidOperationException("composed"); }, true, out path))
            {
                Assert.Equal("screen", path);
                Assert.Equal(new Size(4, 3), picture.Size);
            }
        }

        [Fact]
        public void A_screen_refused_with_access_denied_is_composed_and_named_composed()
        {
            string path;
            using (Bitmap picture = CaptureRun.CopyArea(new Rectangle(0, 0, 4, 3), a => { throw new ScreenCopyException(5); },
                a => new Bitmap(a.Width, a.Height), true, out path))
            {
                Assert.Equal("composed", path);
            }
        }

        [Fact]
        public void Any_other_refusal_of_the_users_screen_is_a_failure_and_nothing_is_composed()
        {
            bool composed = false;
            string path = "unset";
            var ex = Assert.Throws<ScreenCopyException>(() => CaptureRun.CopyArea(new Rectangle(0, 0, 4, 3),
                a => { throw new ScreenCopyException(6); }, a => { composed = true; return new Bitmap(1, 1); }, true, out path));
            Assert.Equal(6, ex.Error);
            Assert.False(composed);
        }

        [Fact]
        public void On_a_desktop_of_its_own_any_refusal_is_composed_and_named_composed()
        {
            // #1369: a burst of ERROR_NOT_ENOUGH_MEMORY (8) on the capture's own desktop failed six states of a run.
            string path;
            using (Bitmap picture = CaptureRun.CopyArea(new Rectangle(0, 0, 4, 3), a => { throw new ScreenCopyException(8); },
                a => new Bitmap(a.Width, a.Height), false, out path))
            {
                Assert.Equal("composed", path);
            }
        }

        // On the user's desktop only the refusal a desktop of its own gives (ERROR_ACCESS_DENIED) switches to composing, so a
        // picture there never loses its shadows unseen; on a desktop of its own, where the screen is never read, any refusal.
        [Theory]
        [InlineData(5, true, true)]
        [InlineData(6, true, false)]
        [InlineData(0, true, false)]
        [InlineData(8, true, false)]
        [InlineData(5, false, true)]
        [InlineData(8, false, true)]
        [InlineData(6, false, true)]
        public void The_users_desktop_composes_only_on_access_denied_and_a_desktop_of_its_own_on_any_refusal(int error, bool onInputDesktop, bool composes)
        {
            Assert.Equal(composes, CaptureRun.ComposesInstead(new ScreenCopyException(error), onInputDesktop));
        }
    }
}
