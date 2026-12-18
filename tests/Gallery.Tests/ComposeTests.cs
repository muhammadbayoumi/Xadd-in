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
        [InlineData("SysShadow", true)]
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

        // Only the refusal a desktop of its own gives (ERROR_ACCESS_DENIED) switches to composing; any other failure of the
        // screen copy stays a failure, so a picture on the user's desktop never loses its shadows unseen.
        [Theory]
        [InlineData(5, true)]
        [InlineData(6, false)]
        [InlineData(0, false)]
        public void Only_access_denied_composes_instead_of_copying_the_screen(int error, bool composes)
        {
            Assert.Equal(composes, CaptureRun.ComposesInstead(new ScreenCopyException(error)));
        }
    }
}
