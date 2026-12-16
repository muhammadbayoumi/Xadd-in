using System;
using mbi.platform.hosting;
using mbi.platform.modules;
using Xunit;

namespace Platform.Tests.Hosting
{
    /// <summary>The anchor decision of design 3.2.2 step 2 (H1 task 5, #557).</summary>
    public class AnchorRulesTests
    {
        private static readonly WorkbookRef Book = new WorkbookRef("wb-1", "Piles.xlsx");
        private static readonly IntPtr Active = new IntPtr(0x1010);
        private static readonly IntPtr First = new IntPtr(0x2020);

        private static AnchorResult Decide(WorkbookRef workbook, bool protectedView = false, bool shared = false,
            IntPtr active = default(IntPtr), IntPtr first = default(IntPtr)) =>
            AnchorRules.Decide(new AnchorFacts(workbook, protectedView, shared, active, first));

        [Fact]
        public void No_workbook_is_refused_as_no_workbook()
        {
            Assert.Equal(AnchorRefusal.NoWorkbook, Decide(null).Refusal);
        }

        [Fact]
        public void No_workbook_with_Protected_View_in_front_is_refused_as_Protected_View()
        {
            Assert.Equal(AnchorRefusal.ProtectedView, Decide(null, protectedView: true, active: Active, first: First).Refusal);
        }

        [Fact]
        public void A_shared_workbook_is_refused_even_with_a_window()
        {
            Assert.Equal(AnchorRefusal.SharedWorkbook, Decide(Book, shared: true, active: Active, first: First).Refusal);
        }

        [Fact]
        public void The_active_window_owns_the_shell_when_it_shows_the_workbook()
        {
            var result = Decide(Book, active: Active, first: First);

            Assert.True(result.IsFound);
            Assert.Equal(Active, result.Owner);
            Assert.Same(Book, result.Workbook);
        }

        [Fact]
        public void The_active_window_owns_the_shell_even_when_no_first_visible_window_was_read()
        {
            var result = Decide(Book, active: Active);

            Assert.True(result.IsFound);
            Assert.Equal(Active, result.Owner);
        }

        [Fact]
        public void The_first_visible_window_owns_it_when_the_active_window_shows_another_workbook()
        {
            var result = Decide(Book, first: First);

            Assert.True(result.IsFound);
            Assert.Equal(First, result.Owner);
        }

        [Fact]
        public void A_workbook_with_no_visible_window_is_refused_as_no_workbook()
        {
            Assert.Equal(AnchorRefusal.NoWorkbook, Decide(Book).Refusal);
        }

        [Fact]
        public void Protected_View_in_front_does_not_refuse_a_held_workbook()
        {
            Assert.True(Decide(Book, protectedView: true, first: First).IsFound);
        }

        [Theory]
        [InlineData(unchecked((int)0x800A01A8))]
        [InlineData(unchecked((int)0x80010108))]
        public void A_disconnected_workbook_has_closed(int hresult)
        {
            Assert.True(AnchorRules.MeansClosed(hresult));
        }

        [Theory]
        [InlineData(unchecked((int)0x800AC472))]
        [InlineData(unchecked((int)0x80010001))]
        [InlineData(unchecked((int)0x800A03EC))]
        [InlineData(unchecked((int)0x80004005))]
        [InlineData(0)]
        public void A_passing_failure_keeps_the_workbook_held(int hresult)
        {
            Assert.False(AnchorRules.MeansClosed(hresult));
        }
    }
}
