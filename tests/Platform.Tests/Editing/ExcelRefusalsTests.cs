using mbi.platform.editing;
using Xunit;

namespace Platform.Tests.Editing
{
    public class ExcelRefusalsTests
    {
        [Theory]
        [InlineData(unchecked((int)0x800A03EC), false, WriteOutcome.Busy)]
        [InlineData(unchecked((int)0x800A03EC), true, WriteOutcome.Locked)]
        [InlineData(unchecked((int)0x800AC472), false, WriteOutcome.Busy)]
        [InlineData(unchecked((int)0x800AC472), true, WriteOutcome.Busy)]
        [InlineData(unchecked((int)0x80010001), false, WriteOutcome.Busy)]
        [InlineData(unchecked((int)0x80010001), true, WriteOutcome.Busy)]
        [InlineData(unchecked((int)0x8001010A), false, WriteOutcome.Busy)]
        [InlineData(unchecked((int)0x8001010A), true, WriteOutcome.Busy)]
        [InlineData(unchecked((int)0x80004005), false, WriteOutcome.Failed)]
        [InlineData(unchecked((int)0x80004005), true, WriteOutcome.Failed)]
        [InlineData(0, false, WriteOutcome.Failed)]
        public void Excels_refusals_map_to_outcomes(int hresult, bool lockedCell, WriteOutcome expected)
        {
            Assert.Equal(expected, ExcelRefusals.OutcomeOf(hresult, lockedCell));
        }
    }
}
