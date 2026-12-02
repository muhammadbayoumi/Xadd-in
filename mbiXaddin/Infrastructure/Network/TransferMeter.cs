/* ========================================================================================================
 * FILE: TransferMeter.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Network
 * --------------------------------------------------------------------------------------------------------
 * Counts every response body byte that reaches the add-in, and when the last one arrived. It is what the
 * first-run setup watchdog reads to tell a slow download from a stalled one (issue #30, ruling 3: failure
 * is "no file or byte progress for N seconds").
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
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace mbiXaddin.Infrastructure.Network
{
    /// <summary>A thread-safe running total of body bytes, and the moment the latest one arrived.</summary>
    public sealed class TransferMeter
    {
        /// <summary>
        /// The meter behind the shared HttpClient. Static because the client is: HttpClientService builds
        /// its one HttpClient in a static constructor, before any container exists.
        /// </summary>
        public static TransferMeter Shared { get; } = new TransferMeter();

        private readonly Func<DateTime> _utcNow;
        private long _totalBytes;
        private long _lastActivityTicks;   // 0 = nothing has arrived yet

        /// <param name="utcNow">A clock for tests; the real one otherwise.</param>
        public TransferMeter(Func<DateTime> utcNow = null)
        {
            _utcNow = utcNow ?? (() => DateTime.UtcNow);
        }

        public long TotalBytes => Interlocked.Read(ref _totalBytes);

        /// <summary>When the latest byte arrived, or DateTime.MinValue when none has.</summary>
        public DateTime LastActivityUtc
        {
            get
            {
                long ticks = Interlocked.Read(ref _lastActivityTicks);
                return ticks == 0 ? DateTime.MinValue : new DateTime(ticks, DateTimeKind.Utc);
            }
        }

        /// <summary>
        /// Records bytes that arrived. Zero is not progress — an empty read is exactly how a stalled stream
        /// looks — so it neither counts nor stamps the clock.
        /// </summary>
        public void Add(long bytes)
        {
            if (bytes <= 0) return;
            Interlocked.Add(ref _totalBytes, bytes);
            Interlocked.Exchange(ref _lastActivityTicks, _utcNow().Ticks);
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
