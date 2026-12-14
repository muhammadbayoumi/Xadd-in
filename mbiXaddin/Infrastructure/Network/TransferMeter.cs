/* ========================================================================================================
 * FILE: TransferMeter.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Network
 * --------------------------------------------------------------------------------------------------------
 * Counts every response body byte that reaches the add-in, and when the last one arrived. It is what the
 * first-run setup watchdog reads to tell a slow download from a stalled one (issue #30, ruling 3: failure
 * is "no file or byte progress for N seconds").
 *
 * WHEN, ON A MONOTONIC CLOCK. "When the last byte arrived" feeds an elapsed interval, so it is a Stopwatch
 * timestamp, never DateTime.UtcNow (.claude/mbi-review-profile.md section 2; the project shipped the wall-clock
 * version of this defect three times, issue #41). The first version of this file stamped UtcNow and exposed
 * a DateTime, which forced its one consumer to subtract it from the wall clock: a time sync stepping the
 * clock back an hour then made "seconds since the last byte" negative, and the setup watchdog stayed blind
 * for that hour. Nothing here reads the wall clock now, and nothing it exposes can be compared with one.
 *
 * WHY ONE COUNTER ON THE SHARED CLIENT (the owner's ruling 6B). Every network call in the add-in goes
 * through HttpClientService's single static HttpClient, so one DelegatingHandler in front of its handler
 * chain sees every body without touching a call site. The handler wraps each response's content; the
 * bytes are counted as they are READ, whichever way the caller reads them:
 *   • buffered (ReadAsStringAsync on an error body — HttpContent loads the whole body),
 *   • streamed (DownloadToFileAsync — ResponseHeadersRead, then an 8 KB loop),
 *   • looped into memory (GetAsync / DownloadStringAsync / GetBytesAsync).
 *
 * THE TRADE THE OWNER ACCEPTED. A global counter cannot tell setup's downloads from other traffic: a
 * telemetry reply or a connectivity probe also counts. So while bytes keep arriving from anywhere, the
 * "no progress" limit cannot fire; the setup ceiling (SetupWatchdog.Ceiling) is what bounds that case.
 *
 * THE NO-DATA LIMIT (issue #194, item 1). The same wrapper sees every read, so it is also where a body
 * that goes silent is ended: one read that brings nothing for the limit fails the body with
 * ResponseStalledException. A slow body that keeps moving is never cut, however long it takes. On .NET
 * Framework 4.8 a pending read ignores its token on both request paths - SslStream on the direct one, the
 * stock handler's ConnectStream on the proxied one - so before this a silent server held the read for
 * ever, and cancelling did not end it either. BodyRead ends it the one way net48 allows: it disposes the
 * stream, which closes the socket under the read.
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
    /// content with a wrapper that reports bytes to the meter as they are read, and that ends a body which
    /// sends nothing for the no-data limit.
    /// </summary>
    public sealed class TransferCountingHandler : DelegatingHandler
    {
        private readonly TransferMeter _meter;
        private readonly TimeSpan _noDataLimit;

        /// <param name="noDataLimit">
        /// How long one read of a body may wait for a byte before the body fails as stalled. Null means no
        /// limit; a cancelled token still ends a pending read either way.
        /// </param>
        public TransferCountingHandler(TransferMeter meter, HttpMessageHandler inner, TimeSpan? noDataLimit = null) : base(inner)
        {
            _meter = meter ?? throw new ArgumentNullException(nameof(meter));
            _noDataLimit = noDataLimit ?? Timeout.InfiniteTimeSpan;
            if (_noDataLimit <= TimeSpan.Zero && _noDataLimit != Timeout.InfiniteTimeSpan)
                throw new ArgumentOutOfRangeException(nameof(noDataLimit), "A no-data limit must be positive.");
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var response = await base.SendAsync(request, ct).ConfigureAwait(false);

            if (response?.Content != null)
                response.Content = new CountingContent(response.Content, _meter, _noDataLimit);

            return response;
        }
    }

    /// <summary>
    /// Wraps a response body so every read is counted and none can wait past the no-data limit. Copies the
    /// original content headers, so callers that read Content-Length or Content-Type see exactly what the
    /// server sent; disposes the original.
    /// </summary>
    internal sealed class CountingContent : HttpContent
    {
        private const int BufferSize = 81920;

        private readonly HttpContent _inner;
        private readonly TransferMeter _meter;
        private readonly TimeSpan _noDataLimit;

        public CountingContent(HttpContent inner, TransferMeter meter, TimeSpan noDataLimit)
        {
            _inner = inner;
            _meter = meter;
            _noDataLimit = noDataLimit;

            foreach (var header in inner.Headers)
                Headers.TryAddWithoutValidation(header.Key, header.Value);
        }

        /// <summary>
        /// The buffered path: ReadAsStringAsync or ReadAsByteArrayAsync on an unbuffered body lands here. It
        /// has no token to honour, so only the no-data limit ends a silent body.
        /// </summary>
        protected override async Task SerializeToStreamAsync(Stream stream, TransportContext context)
        {
            using (var source = await _inner.ReadAsStreamAsync().ConfigureAwait(false))
            {
                var buffer = new byte[BufferSize];
                int read;
                while ((read = await BodyRead.WithinAsync(source, buffer, 0, buffer.Length, _noDataLimit, CancellationToken.None).ConfigureAwait(false)) > 0)
                {
                    _meter.Add(read);
                    await stream.WriteAsync(buffer, 0, read).ConfigureAwait(false);
                }
            }
        }

        /// <summary>The streamed path: ReadAsStreamAsync on an unbuffered body hands out a counting stream.</summary>
        protected override async Task<Stream> CreateContentReadStreamAsync()
            => new CountingStream(await _inner.ReadAsStreamAsync().ConfigureAwait(false), _meter, _noDataLimit);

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

    /// <summary>
    /// A read-only pass-through stream that reports each read to the meter. Its asynchronous reads are
    /// bounded by the no-data limit and end when their token is cancelled; nothing in the add-in reads a
    /// body synchronously.
    /// </summary>
    internal sealed class CountingStream : Stream
    {
        private readonly Stream _inner;
        private readonly TransferMeter _meter;
        private readonly TimeSpan _noDataLimit;

        public CountingStream(Stream inner, TransferMeter meter, TimeSpan noDataLimit)
        {
            _inner = inner;
            _meter = meter;
            _noDataLimit = noDataLimit;
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            int read = _inner.Read(buffer, offset, count);
            _meter.Add(read);
            return read;
        }

        public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            int read = await BodyRead.WithinAsync(_inner, buffer, offset, count, _noDataLimit, cancellationToken).ConfigureAwait(false);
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

    /// <summary>
    /// A response body that sent nothing for the no-data limit. It is an OperationCanceledException, as
    /// HttpClient's own timeout is on .NET Framework, so every catch that reads "cancelled, but not by the
    /// caller" as a timeout reads a stalled body the same way.
    /// </summary>
    internal sealed class ResponseStalledException : OperationCanceledException
    {
        public ResponseStalledException(TimeSpan limit)
            : base("The server sent nothing for " + limit.TotalSeconds.ToString("F0", System.Globalization.CultureInfo.InvariantCulture) + "s.")
        {
        }
    }

    /// <summary>One read from a response body that cannot hang.</summary>
    internal static class BodyRead
    {
        /// <summary>
        /// Reads once from <paramref name="source"/>, and fails when nothing arrives within
        /// <paramref name="noDataLimit"/> (ResponseStalledException) or when <paramref name="ct"/> is
        /// cancelled (OperationCanceledException for that token). Either way the read is abandoned and the
        /// stream disposed: on .NET Framework 4.8 disposing is the only thing that ends a pending read on
        /// SslStream or on the stock handler's ConnectStream, because both ignore the token once the read
        /// has started. A read that fails by itself fails with its own exception.
        /// </summary>
        public static async Task<int> WithinAsync(
            Stream source, byte[] buffer, int offset, int count, TimeSpan noDataLimit, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            Task<int> read = source.ReadAsync(buffer, offset, count, ct);
            if (read.IsCompleted) return await read.ConfigureAwait(false);

            // The wait ends off the thread that cancels. A cancel can come from the UI thread, and disposing
            // the stock handler's stream drains a small remainder for up to half a second before it closes.
            var stopped = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            using (var stop = CancellationTokenSource.CreateLinkedTokenSource(ct))
            using (stop.Token.Register(() => stopped.TrySetResult(true)))
            {
                if (noDataLimit != Timeout.InfiniteTimeSpan) stop.CancelAfter(noDataLimit);
                if (await Task.WhenAny(read, stopped.Task).ConfigureAwait(false) == read)
                    return await read.ConfigureAwait(false);
            }

            // Bytes that arrived just as the wait ended are still bytes.
            if (read.IsCompleted) return await read.ConfigureAwait(false);

            // Abandon the read. Disposing the stream makes it fault, and that fault is observed here so it
            // never surfaces as an UnobservedTaskException.
            _ = read.ContinueWith(t => { _ = t.Exception; }, CancellationToken.None,
                TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
            try { source.Dispose(); }
            catch { /* The stream is being abandoned either way, and the caller is about to get the reason. */ }

            ct.ThrowIfCancellationRequested();
            throw new ResponseStalledException(noDataLimit);
        }
    }
}
