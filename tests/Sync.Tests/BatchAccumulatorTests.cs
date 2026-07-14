using System;
using System.Collections.Generic;
using Xunit;
using mbiXaddin.Infrastructure.Services;

namespace Sync.Tests
{
    /// <summary>
    /// Exhaustive verification of the batching engine behind the streamed map+write (defect #13). The
    /// contract: items are flushed in batches of exactly the configured size, the final partial batch is
    /// flushed by Complete, a failed flush aborts the accumulator (no further flushes), and the buffer is
    /// reused (only one batch alive at a time).
    /// </summary>
    public class BatchAccumulatorTests
    {
        private static (BatchAccumulator<int> acc, List<List<int>> flushed) Make(int batchSize, int failOnFlushIndex = -1)
        {
            var flushed = new List<List<int>>();
            var acc = new BatchAccumulator<int>(batchSize, batch =>
            {
                // Snapshot the batch (the accumulator reuses/clears its buffer after we return).
                flushed.Add(new List<int>(batch));
                return flushed.Count - 1 != failOnFlushIndex;   // fail exactly on the requested flush
            });
            return (acc, flushed);
        }

        [Fact]
        public void FlushesInExactBatchSizes_PlusPartialOnComplete()
        {
            var (acc, flushed) = Make(2);
            for (int i = 1; i <= 5; i++) Assert.True(acc.Add(i));
            Assert.True(acc.Complete());

            Assert.Equal(3, flushed.Count);
            Assert.Equal(new[] { 1, 2 }, flushed[0]);
            Assert.Equal(new[] { 3, 4 }, flushed[1]);
            Assert.Equal(new[] { 5 }, flushed[2]);   // partial batch flushed by Complete
        }

        [Fact]
        public void ExactMultiple_NoPartialBatch()
        {
            var (acc, flushed) = Make(2);
            for (int i = 1; i <= 4; i++) Assert.True(acc.Add(i));
            Assert.True(acc.Complete());

            Assert.Equal(2, flushed.Count);
            Assert.Equal(new[] { 1, 2 }, flushed[0]);
            Assert.Equal(new[] { 3, 4 }, flushed[1]);
        }

        [Fact]
        public void NoItems_CompleteFlushesNothing()
        {
            var (acc, flushed) = Make(5);
            Assert.True(acc.Complete());
            Assert.Empty(flushed);
        }

        [Fact]
        public void FewerThanBatchSize_SingleFlushOnComplete()
        {
            var (acc, flushed) = Make(100);
            Assert.True(acc.Add(1));
            Assert.True(acc.Add(2));
            Assert.True(acc.Complete());

            Assert.Single(flushed);
            Assert.Equal(new[] { 1, 2 }, flushed[0]);
        }

        [Fact]
        public void FlushFailure_AbortsAndStops()
        {
            // Fail on the SECOND flush (index 1): the third batch must never be flushed.
            var (acc, flushed) = Make(2, failOnFlushIndex: 1);

            Assert.True(acc.Add(1));   // batch not yet full
            Assert.True(acc.Add(2));   // flush 0 → ok
            Assert.True(acc.Add(3));
            Assert.False(acc.Add(4));  // flush 1 → fails → returns false
            Assert.True(acc.Aborted);

            // Further work is refused; no additional flushes happen.
            Assert.False(acc.Add(5));
            Assert.False(acc.Complete());
            Assert.Equal(2, flushed.Count);
        }

        [Fact]
        public void FlushFailureOnComplete_ReturnsFalse()
        {
            var (acc, flushed) = Make(10, failOnFlushIndex: 0);   // the only flush (partial) fails
            Assert.True(acc.Add(1));
            Assert.False(acc.Complete());
            Assert.True(acc.Aborted);
            Assert.Single(flushed);
        }

        [Fact]
        public void BatchSizeOfOne_FlushesEveryItem()
        {
            var (acc, flushed) = Make(1);
            Assert.True(acc.Add(7));
            Assert.True(acc.Add(8));
            Assert.True(acc.Complete());

            Assert.Equal(2, flushed.Count);
            Assert.Equal(new[] { 7 }, flushed[0]);
            Assert.Equal(new[] { 8 }, flushed[1]);
        }

        [Fact]
        public void InvalidArguments_Throw()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new BatchAccumulator<int>(0, _ => true));
            Assert.Throws<ArgumentNullException>(() => new BatchAccumulator<int>(5, null));
        }
    }
}
