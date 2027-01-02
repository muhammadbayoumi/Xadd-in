using System;
using mbiXaddin.Infrastructure.UI;
using Xunit;

namespace UI.Tests
{
    public class DialogOwnerTests
    {
        private static readonly IntPtr Excel = new IntPtr(1);
        private static readonly IntPtr Current = new IntPtr(2);
        private static readonly IntPtr Web = new IntPtr(3);

        [Fact]
        public void Active_window_wins_even_when_another_opened_later()
            => Assert.Equal(Current, DialogOwner.Choose(Current, new[]
            {
                (Current, true, false, false), (Web, true, false, false)
            }, Excel, true));

        [Fact]
        public void Another_program_in_front_leaves_the_box_over_Excel_while_it_shows()
            => Assert.Equal(Excel, DialogOwner.Choose(IntPtr.Zero, new[] { (Web, true, false, false) }, Excel, false));

        [Fact]
        public void Active_window_wins_while_Excel_shows()
            => Assert.Equal(Web, DialogOwner.Choose(Web, new[] { (Web, true, false, false) }, Excel, false));

        [Fact]
        public void Another_program_in_front_leaves_the_newest_shown_window_as_owner()
            => Assert.Equal(Web, DialogOwner.Choose(IntPtr.Zero, new[]
            {
                (Current, true, false, false), (Web, true, false, false)
            }, Excel, true));

        [Theory]
        [InlineData(false, false, false)]
        [InlineData(true, true, false)]
        [InlineData(true, false, true)]
        public void Hidden_minimized_or_closing_window_cannot_own_a_dialog(bool shown, bool minimized, bool closing)
            => Assert.Equal(Excel, DialogOwner.Choose(Web, new[] { (Web, shown, minimized, closing) }, Excel, true));

        [Fact]
        public void Ineligible_newest_window_does_not_hide_an_older_owner()
            => Assert.Equal(Current, DialogOwner.Choose(Web, new[]
            {
                (Current, true, false, false), (Web, true, false, true)
            }, Excel, true));

        [Fact]
        public void No_open_window_uses_Excel()
            => Assert.Equal(Excel, DialogOwner.Choose(IntPtr.Zero, Array.Empty<(IntPtr, bool, bool, bool)>(), Excel, true));

        [Fact]
        public void Unreadable_Excel_handle_leaves_the_dialog_unowned()
            => Assert.Equal(IntPtr.Zero, DialogOwner.Choose(IntPtr.Zero, Array.Empty<(IntPtr, bool, bool, bool)>(), IntPtr.Zero, true));

        [Fact]
        public void Unreadable_Excel_handle_still_allows_an_open_window()
            => Assert.Equal(Web, DialogOwner.Choose(IntPtr.Zero, new[] { (Web, true, false, false) }, IntPtr.Zero, true));
    }
}
