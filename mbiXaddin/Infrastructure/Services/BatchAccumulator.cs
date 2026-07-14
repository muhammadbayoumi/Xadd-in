/* ========================================================================================================
 * FILE: BatchAccumulator.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Services
 * --------------------------------------------------------------------------------------------------------
 * Accumulates items into fixed-size batches and flushes each full batch through a callback (defect #13's
 * streamed map+write). The single reused buffer means only ONE batch of items is alive at a time, so a
 * large source is never fully materialized in memory. Pure and dependency-free so the batching contract
 * (batch sizing, stop-on-failure, final partial flush) is exhaustively unit-testable in isolation,
 * mirroring IngestionSkipPolicy / MetadataFreshnessPolicy / DecisionFingerprint.
 * ======================================================================================================== */

using System;
using System.Collections.Generic;

namespace mbiXaddin.Infrastructure.Services
{
    /// <summary>
    /// Buffers items and flushes them in batches of a fixed size via <see cref="Add"/>; call
    /// <see cref="Complete"/> to flush the final partial batch. The flush callback returns false to signal
    /// a failure, which aborts the accumulator (subsequent calls are no-ops returning false) so the caller
    /// can stop and roll back. The buffer is reused across flushes — only one batch is ever in memory.
    /// </summary>
    public sealed class BatchAccumulator<T>
    {
        private readonly int _batchSize;
        private readonly Func<List<T>, bool> _flush;
        private readonly List<T> _buffer;
        private bool _aborted;

        public BatchAccumulator(int batchSize, Func<List<T>, bool> flush)
        {
            if (batchSize < 1) throw new ArgumentOutOfRangeException(nameof(batchSize), "Batch size must be >= 1.");
            _batchSize = batchSize;
            _flush = flush ?? throw new ArgumentNullException(nameof(flush));
            _buffer = new List<T>(batchSize);
        }

        /// <summary>True once a flush has failed — the accumulator then refuses further work.</summary>
        public bool Aborted => _aborted;

        /// <summary>
        /// Adds one item, flushing automatically when the batch fills. Returns false if that flush failed
        /// (the accumulator is then aborted); the caller must stop.
        /// </summary>
        public bool Add(T item)
        {
            if (_aborted) return false;

            _buffer.Add(item);
            if (_buffer.Count >= _batchSize)
                return FlushBuffer();

            return true;
        }

        /// <summary>Flushes the final partial batch. Returns false if any flush failed.</summary>
        public bool Complete()
        {
            if (_aborted) return false;
            if (_buffer.Count > 0)
                return FlushBuffer();

            return true;
        }

        private bool FlushBuffer()
        {
            if (!_flush(_buffer))
            {
                _aborted = true;
                return false;
            }
            _buffer.Clear();
            return true;
        }
    }
}
