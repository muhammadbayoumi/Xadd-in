using System;
using mbiXaddin.Core;
using mbiXaddin.Core.UI;
using Xunit;

namespace UI.Tests
{
    /// <summary>
    /// The text progress bar. It was written twice by hand — once in StatusBarService, once in
    /// IconCommand — and both copies sat in files that carry COM, so neither had ever been executed by a
    /// test. It now has one implementation, and this is where it is proven.
    ///
    /// <para>
    /// The bar matters more than its size suggests: during a first run it is the only moving thing on an
    /// otherwise empty ribbon. A bar that throws takes the tooltip with it, and a bar that lies about
    /// being finished is worse than no bar at all.
    /// </para>
    /// </summary>
    public class ProgressBarTextTests
    {
        [Theory]
        [InlineData(0, "□□□□□□□□□□")]
        [InlineData(9, "□□□□□□□□□□")]   // one segment IS ten percent — 9% has not earned it
        [InlineData(10, "■□□□□□□□□□")]
        [InlineData(50, "■■■■■□□□□□")]
        [InlineData(99, "■■■■■■■■■□")]  // and 99% has not earned the last one either
        [InlineData(100, "■■■■■■■■■■")]
        public void The_bar_fills_one_segment_per_ten_percent(int percent, string expected)
            => Assert.Equal(expected, ProgressBarText.Bar(percent));

        [Fact]
        public void An_impossible_percent_neither_throws_nor_lies()
        {
            // done * 100 / total against a stale total really does produce these. Unclamped, 137 built
            // `new string(EmptyGlyph, -3)` and threw — inside the tooltip of the only visible control.
            Assert.Equal("■■■■■■■■■■", ProgressBarText.Bar(137));
            Assert.Equal("□□□□□□□□□□", ProgressBarText.Bar(-5));

            // And the NUMBER is clamped too, which the status bar's hand-written copy did not do: it
            // would print "137%" beside a bar that had been full for a while.
            Assert.Equal("[■■■■■■■■■■] 100%", ProgressBarText.Bracketed(137));
            Assert.Equal("[□□□□□□□□□□] 0%", ProgressBarText.Bracketed(-5));
        }

        [Fact]
        public void The_bar_is_always_exactly_ten_segments_wide()
        {
            // It is rendered inside a fixed-width tooltip line and beside other status-bar segments.
            // A bar that changes width as it fills makes the whole line jump.
            for (int p = -20; p <= 130; p++)
                Assert.Equal(ProgressBarText.Segments, ProgressBarText.Bar(p).Length);
        }

        [Fact]
        public void Full_means_finished_and_nothing_else_does()
        {
            // The one promise a progress bar makes. If any percent below 100 could render a full bar,
            // a first-run user would watch a completed bar sit there while the ribbon stayed empty.
            for (int p = 0; p < 100; p++)
                Assert.Contains(ProgressBarText.EmptyGlyph.ToString(), ProgressBarText.Bar(p));

            Assert.DoesNotContain(ProgressBarText.EmptyGlyph.ToString(), ProgressBarText.Bar(100));
        }

        // ── Where it is used ──
        //
        // The first-run bar moved from the icon button's label to the "Setup" group's status line
        // (issue #30). FirstRunSetupViewTests proves it there; this keeps the other half of the old rule:
        // no icon-button state may carry a bar, because its labels are StateIcons keys.

        [Fact]
        public void No_icon_button_state_puts_a_bar_on_its_label()
        {
            foreach (IconSyncStatus s in Enum.GetValues(typeof(IconSyncStatus)))
                foreach (ConnectivityStatus c in Enum.GetValues(typeof(ConnectivityStatus)))
                {
                    var view = IconButtonView.From(s, blocked: false,
                        connectivity: c, enabled: true, percent: 40, displayVersion: "1");

                    Assert.DoesNotContain(ProgressBarText.FilledGlyph.ToString(), view.Label);
                    Assert.DoesNotContain(ProgressBarText.EmptyGlyph.ToString(), view.Label);
                }
        }
    }
}
