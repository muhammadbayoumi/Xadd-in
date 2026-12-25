using System.Linq;
using mbi.platform.editing;
using Xunit;

namespace Platform.Tests.Editing
{
    public class RowChangeArrayTests
    {
        // Like HasArray and CurrentArray on a sheet. Asking for an ordinary cell fails the test.
        private static SheetRange[] Split(RowChange change, params SheetRange[] arrays)
        {
            return change.SplitArrays(RawTable.SheetColumns,
                (row, left, right) => arrays.Any(a => a.FirstRow <= row && row <= a.LastRow &&
                                                      a.FirstColumn <= right && left <= a.LastColumn),
                (row, column) => arrays.Single(a => a.FirstRow <= row && row <= a.LastRow &&
                                                    a.FirstColumn <= column && column <= a.LastColumn)).ToArray();
        }

        [Fact]
        public void GrowingAboveTheTotalOnlySplitsArraysThatStraddleTheInsertion()
        {
            var besideTotal = new SheetRange(35, 36, 16, 16);
            var wide = new SheetRange(32, 40, 18, 31);
            var farRight = new SheetRange(35, 36, RawTable.SheetColumns, RawTable.SheetColumns);
            Assert.Equal(new[] { besideTotal, wide, farRight }, Split(RowChange.Insert(36, 4),
                new SheetRange(34, 35, 1, 2), besideTotal, new SheetRange(36, 36, 17, 17),
                wide, new SheetRange(36, 39, 32, 33), new SheetRange(37, 40, 34, 35), farRight));
        }

        [Fact]
        public void ShrinkingChecksBothEdgesAndReturnsEachWholeArrayOnce()
        {
            var above = new SheetRange(34, 35, 2, 2);
            var both = new SheetRange(33, 41, 4, 11);
            var besideTotal = new SheetRange(37, 38, 16, 16);
            Assert.Equal(new[] { above, both, besideTotal }, Split(RowChange.Delete(35, 3),
                above, both, new SheetRange(35, 37, 12, 14), besideTotal, new SheetRange(38, 39, 17, 17)));
            Assert.Equal(new[] { besideTotal }, Split(RowChange.Delete(37, 1), besideTotal));
        }

        [Fact]
        public void NoArraysTakesOneRangeCheckPerInteriorBoundaryAndNoCellReads()
        {
            int checks = 0;
            foreach (RowChange change in new[] { RowChange.Insert(1, 5), RowChange.Insert(36, 5),
                                                  RowChange.Delete(37, 1), RowChange.Delete(RawTable.LastSheetRow, 1) })
                Assert.Empty(change.SplitArrays(16, (row, first, last) =>
                {
                    Assert.InRange(row, 2, RawTable.LastSheetRow);
                    Assert.Equal(1, first);
                    Assert.Equal(16, last);
                    checks++;
                    return false;
                }, (row, col) => throw new System.InvalidOperationException()));
            Assert.Equal(4, checks);
        }

        [Theory]
        [InlineData(1)]
        [InlineData(RawTable.SheetColumns)]
        public void OneArrayTakesOneCellReadAndAtMostFourteenHalvings(int firstColumn)
        {
            var array = new SheetRange(35, 36, firstColumn, RawTable.SheetColumns);
            int probes = 0, reads = 0;
            Assert.Equal(array, Assert.Single(RowChange.Insert(36, 1).SplitArrays(RawTable.SheetColumns,
                (row, left, right) => { probes++; return right >= firstColumn; },
                (row, column) => { reads++; Assert.Equal(firstColumn, column); return array; })));
            Assert.Equal(1, reads);
            Assert.InRange(probes, 1, 15);
        }

        [Fact]
        public void AnInconsistentReadCannotClearAnUnrelatedArrayOrRepeatTheSameColumn()
        {
            var elsewhere = new SheetRange(35, 36, 1, 1);
            Assert.Throws<System.InvalidOperationException>(() => RowChange.Insert(36, 1).SplitArrays(2,
                (row, left, right) => right == 2, (row, column) => elsewhere).First());
        }
    }
}
