using System;
using mbi.platform.hosting;
using mbi.platform.modules;
using Xunit;

namespace Platform.Tests.Hosting
{
    public class AnchorTests
    {
        private static readonly WorkbookRef Book = new WorkbookRef("wb-1", "Piles.xlsx");

        [Fact]
        public void Found_holds_the_owner_and_the_workbook()
        {
            var result = AnchorResult.Found(new IntPtr(0x1234), Book);
            Assert.True(result.IsFound);
            Assert.Equal(new IntPtr(0x1234), result.Owner);
            Assert.Same(Book, result.Workbook);
            Assert.Equal(AnchorRefusal.None, result.Refusal);
        }

        [Fact]
        public void Found_refuses_no_owner_and_no_workbook()
        {
            Assert.Throws<ArgumentException>(() => AnchorResult.Found(IntPtr.Zero, Book));
            Assert.Throws<ArgumentNullException>(() => AnchorResult.Found(new IntPtr(0x1234), null));
        }

        [Theory]
        [InlineData(AnchorRefusal.NoWorkbook)]
        [InlineData(AnchorRefusal.ProtectedView)]
        [InlineData(AnchorRefusal.SharedWorkbook)]
        public void A_refusal_has_its_reason_and_no_owner_or_workbook(AnchorRefusal reason)
        {
            var result = AnchorResult.Refused(reason);
            Assert.False(result.IsFound);
            Assert.Equal(reason, result.Refusal);
            Assert.Equal(IntPtr.Zero, result.Owner);
            Assert.Null(result.Workbook);
        }

        [Fact]
        public void A_refusal_without_a_reason_is_refused()
        {
            Assert.Throws<ArgumentException>(() => AnchorResult.Refused(AnchorRefusal.None));
        }
    }
}
