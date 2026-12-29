using System;
using mbi.window.core;
using Xunit;

namespace Window.Core.Tests
{
    /// <summary>What the web window keeps of its parts (#1969, 2.11).</summary>
    public class KeptPartsTests
    {
        [Fact]
        public void A_window_nobody_changed_keeps_no_width_and_its_pane_on_the_right()
        {
            Assert.Null(KeptParts.Install.SidebarWidth);
            Assert.Null(KeptParts.Install.SidePaneWidth);
            Assert.False(KeptParts.Install.PaneOnLeft);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        public void A_width_under_1_is_refused_by_its_name(int width)
        {
            Assert.Equal("sidebarWidth", Assert.Throws<ArgumentOutOfRangeException>(() => new KeptParts(width, null, false)).ParamName);
            Assert.Equal("sidePaneWidth", Assert.Throws<ArgumentOutOfRangeException>(() => new KeptParts(null, width, false)).ParamName);
            Assert.Equal("sidePaneHeight", Assert.Throws<ArgumentOutOfRangeException>(() => new KeptParts(null, null, PaneDock.Top, width)).ParamName);
        }

        [Fact]
        public void A_width_of_1_is_taken()
        {
            var parts = new KeptParts(1, 1, true);

            Assert.Equal(1, parts.SidebarWidth);
            Assert.Equal(1, parts.SidePaneWidth);
            Assert.True(parts.PaneOnLeft);
        }

        [Fact]
        public void Two_are_equal_when_their_saved_values_are()
        {
            var parts = new KeptParts(300, 500, true);

            Same(parts, new KeptParts(300, 500, true));
            Same(KeptParts.Install, new KeptParts(null, null, false));
            Apart(parts, new KeptParts(301, 500, true));
            Apart(parts, new KeptParts(null, 500, true));
            Apart(parts, new KeptParts(300, 501, true));
            Apart(parts, new KeptParts(300, null, true));
            Apart(parts, new KeptParts(300, 500, false));
            Same(parts, new KeptParts(300, 500, PaneDock.Left, null));
            Apart(parts, new KeptParts(300, 500, PaneDock.Left, 260));
            Apart(new KeptParts(300, 500, PaneDock.Top, 200), new KeptParts(300, 500, PaneDock.Bottom, 200));
            Apart(parts, null);
            Assert.True((KeptParts)null == null);
            Assert.False(parts.Equals("300"));
        }

        private static void Same(KeptParts a, KeptParts b)
        {
            Assert.True(a.Equals(b) && a.Equals((object)b) && a == b && !(a != b));
            Assert.Equal(a.GetHashCode(), b.GetHashCode());
        }

        private static void Apart(KeptParts a, KeptParts b) => Assert.True(!a.Equals(b) && !a.Equals((object)b) && a != b && !(a == b) && b != a);
    }
}
