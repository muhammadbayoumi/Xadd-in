/* ========================================================================================================
 * FILE: TransferMeter.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Network
 * --------------------------------------------------------------------------------------------------------
 * Counts every response body byte that reaches the add-in, and when the last one arrived. It is what the
 * first-run setup watchdog reads to tell a slow download from a stalled one (issue #30, ruling 3: failure
 * is "no file or byte progress for N seconds").
 *
 * WHEN, ON A MONOTONIC CLOCK. "When the last byte arrived" feeds an elapsed interval, so it is a Stopwatch
 * timestamp, never DateTime.UtcNow (.claude/review-profile.md section 2; the project shipped the wall-clock
 * version of this defect three times, issue #41). The first version of this file stamped UtcNow and exposed
 * a DateTime, which forced its one consumer to subtract it from the wall clock: a time sync stepping the
 * clock back an hour then made "seconds since the last byte" negative, and the setup watchdog stayed blind
 * for that hour. Nothing here reads the wall clock now, and nothing it exposes can be compared with one.
 *
 * WHY ONE COUNTER ON THE SHARED CLIENT (the owner's ruling 6B). Every network call in the add-in goes
 * through HttpClientService's single static HttpClient, so one DelegatingHandler in front of its handler
 * chain sees every body without touching a call site. The handler wraps each response's content; the
 * bytes are counted as they are READ, whichever way the caller reads them:
 *   • buffered (GetBytesAsync — HttpClient loads the body inside SendAsync),
 *   • streamed (DownloadToFileAsync — ResponseHeadersRead, then an 8 KB loop),
 *   • looped into memory (GetAsync / DownloadStringAsync).
 *
 * THE TRADE THE OWNER ACCEPTED. A global counter cannot tell setup's downloads from other traffic: a
 * telemetry reply or a connectivity probe also counts. So while bytes keep arriving from anywhere, the
 * "no progress" limit cannot fire; the setup ceiling (SetupWatchdog.Ceiling) is what bounds that case.
 *
 * Dependency-free beyond System.Net.Http, so Network.Tests compiles this file under net8 and proves it
 * against a stub inner handler.
 * ======================================================================================================== */

using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace mbiXaddin.Infrastructure.Network
{
    /// <summary>
    /// The one monotonic clock behind the setup's intervals. The meter stamps with it, and the setup
    /// coordinator times its attempt with it, so the two timestamps can be compared directly.
    /// </summary>
    public static class MonotonicTime
    {
        /// <summary>Now, as a Stopwatch timestamp. Unaffected by a time sync or a hand-set clock.</summary>
        public static long Now() => Stopwatch.GetTimestamp();

        /// <summary>The span between two Stopwatch timestamps.</summary>
        public static TimeSpan Between(long fromTimestamp, long toTimestamp)
            => TimeSpan.FromSeconds((toTimestamp - fromTimestamp) / (double)Stopwatch.Frequency);
    }

    /// <summary>A thread-safe running total of body bytes, and the moment the latest one arrived.</summary>
    public sealed class TransferMeter
    {
        /// <summary>
        /// The meter behind the shared HttpClient. Static because the client is: HttpClientService builds
        /// its one HttpClient in a static constructor, before any container exists.
        /// </summary>
        public static TransferMeter Shared { get; } = new TransferMeter();

        private readonly Func<long> _timestamp;
        private long _totalBytes;
        private long _lastActivity;   // a Stopwatch timestamp; 0 = nothing has arrived yet

        /// <param name="timestamp">A monotonic clock for tests; MonotonicTime.Now otherwise.</param>
        public TransferMeter(Func<long> timestamp = null)
        {
            _timestamp = timestamp ?? MonotonicTime.Now;
        }

        public long TotalBytes => Interlocked.Read(ref _totalBytes);

        /// <summary>
        /// The Stopwatch timestamp of the latest byte, or 0 when none has arrived. Compare it only with
        /// another MonotonicTime value - MonotonicTime.Between(LastActivityTimestamp, MonotonicTime.Now()) is
        /// "time since the last byte".
        /// </summary>
        public long LastActivityTimestamp => Interlocked.Read(ref _lastActivity);

        /// <summary>
        /// Records bytes that arrived. Zero is not progress — an empty read is exactly how a stalled stream
        /// looks — so it neither counts nor stamps the clock.
        /// </summary>
        public void Add(long bytes)
        {
            if (bytes <= 0) return;
            Interlocked.Add(ref _totalBytes, bytes);
            long now = _timestamp();
            Interlocked.Exchange(ref _lastActivity, now == 0 ? 1 : now);   // 0 is reserved for "none yet"
        }
    }

    /// <summary>
    /// The first handler on the shared client. It does nothing to the request; it replaces each response's
    /// content with a wrapper that reports bytes to the meter as they are read.
    /// </summary>
    public sealed class TransferCountingHandler : DelegatingHandler
    {
        private readonly TransferMeter _meter;

        public TransferCountingHandler(TransferMeter meter, HttpMessageHandler inner) : base(inner)
        {
            _meter = meter ?? throw new ArgumentNullException(nameof(meter));
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var response = await base.SendAsync(request, ct).ConfigureAwait(false);

            if (response?.Content != null)
                response.Content = new CountingContent(response.Content, _meter);

            return response;
        }
    }

    /// <summary>
    /// Wraps a response body so every read is counted. Copies the original content headers, so callers
    /// that read Content-Length or Content-Type see exactly what the server sent; disposes the original.
    /// </summary>
    internal sealed class CountingContent : HttpContent
    {
        private const int BufferSize = 81920;

        private readonly HttpContent _inner;
        private readonly TransferMeter _meter;

        public CountingContent(HttpContent inner, TransferMeter meter)
        {
            _inner = inner;
            _meter = meter;

            foreach (var header in inner.Headers)
                Headers.TryAddWithoutValidation(header.Key, header.Value);
        }

        /// <summary>The buffered path: HttpClient loading the body (ResponseContentRead) lands here.</summary>
        protected override async Task SerializeToStreamAsync(Stream stream, TransportContext context)
        {
            using (var source = await _inner.ReadAsStreamAsync().ConfigureAwait(false))
            {
                var buffer = new byte[BufferSize];
                int read;
                while ((read = await source.ReadAsync(buffer, 0, buffer.Length).ConfigureAwait(false)) > 0)
                {
                    _meter.Add(read);
                    await stream.WriteAsync(buffer, 0, read).ConfigureAwait(false);
                }
            }
        }

        /// <summary>The streamed path: ReadAsStreamAsync on an unbuffered body hands out a counting stream.</summary>
        protected override async Task<Stream> CreateContentReadStreamAsync()
            => new CountingStream(await _inner.ReadAsStreamAsync().ConfigureAwait(false), _meter);

        protected override bool TryComputeLength(out long length)
        {
            long? known = _inner.Headers.ContentLength;
            length = known ?? 0;
            return known.HasValue;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _inner.Dispose();
            base.Dispose(disposing);
        }
    }

    /// <summary>A read-only pass-through stream that reports each read to the meter.</summary>
    internal sealed class CountingStream : Stream
    {
        private readonly Stream _inner;
        private readonly TransferMeter _meter;

        public CountingStream(Stream inner, TransferMeter meter)
        {
            _inner = inner;
            _meter = meter;
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            int read = _inner.Read(buffer, offset, count);
            _meter.Add(read);
            return read;
        }

        public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            int read = await _inner.ReadAsync(buffer, offset, count, cancellationToken).ConfigureAwait(false);
            _meter.Add(read);
            return read;
        }

        public override bool CanRead => _inner.CanRead;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => _inner.Length;

        public override long Position
        {
            get => _inner.Position;
            set => throw new NotSupportedException();
        }

        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing) _inner.Dispose();
            base.Dispose(disposing);
        }
    }
}
