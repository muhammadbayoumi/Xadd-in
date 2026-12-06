using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using mbiXaddin.Infrastructure.Network;
using Xunit;

namespace Network.Tests
{
    /// <summary>
    /// A connection the way .NET Framework 4.8 has it: a read that has started ignores its token and ends
    /// only when the stream is disposed - SslStream on the direct path, the stock handler's ConnectStream on
    /// the proxied one. It serves <c>prefix</c> first, then goes silent. Writes are accepted and kept.
    /// </summary>
    internal sealed class SilentStream : Stream
    {
        private readonly byte[] _prefix;
        private int _served;
        private readonly TaskCompletionSource<bool> _disposed =
            new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        public SilentStream(byte[] prefix = null) { _prefix = prefix ?? Array.Empty<byte>(); }

        public bool Disposed => _disposed.Task.IsCompleted;

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken ct)
        {
            if (_served < _prefix.Length)
            {
                int n = Math.Min(count, _prefix.Length - _served);
                Buffer.BlockCopy(_prefix, _served, buffer, offset, n);
                _served += n;
                return Task.FromResult(n);
            }

            // The token is ignored on purpose. Only Dispose ends the read, with the fault net48 gives.
            return _disposed.Task.ContinueWith<int>(_ => throw new ObjectDisposedException("SslStream"),
                CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
        }

        public override int Read(byte[] buffer, int offset, int count)
            => ReadAsync(buffer, offset, count, CancellationToken.None).GetAwaiter().GetResult();

        public override void Write(byte[] buffer, int offset, int count) { }
        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken ct) => Task.CompletedTask;
        public override void Flush() { }
        public override Task FlushAsync(CancellationToken ct) => Task.CompletedTask;

        protected override void Dispose(bool disposing)
        {
            _disposed.TrySetResult(true);
            base.Dispose(disposing);
        }

        public override bool CanRead => true;
        public override bool CanWrite => true;
        public override bool CanSeek => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
    }

    /// <summary>
    /// The no-data limit on a response body (issue #194, item 1): a body fails when nothing arrives for the
    /// limit, never because it is slow, and a cancel ends a pending read even where the stream underneath
    /// ignores its token, as both of net48's request paths do. Decision 3 on #30: a download fails "when
    /// progress stops".
    /// </summary>
    public class NoDataLimitTests
    {
        private static readonly TimeSpan Limit = TimeSpan.FromMilliseconds(300);

        /// <summary>How long a read may take here before the test calls it hung.</summary>
        private static readonly TimeSpan Hung = TimeSpan.FromSeconds(10);

        private sealed class StubHandler : HttpMessageHandler
        {
            private readonly Func<HttpResponseMessage> _respond;
            public StubHandler(Func<HttpResponseMessage> respond) { _respond = respond; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
                => Task.FromResult(_respond());
        }

        /// <summary>A body that arrives one piece at a time, with a gap before each piece.</summary>
        private sealed class TrickleStream : Stream
        {
            private readonly byte[] _data;
            private readonly int _piece;
            private readonly TimeSpan _gap;
            private int _position;

            public TrickleStream(byte[] data, int piece, TimeSpan gap) { _data = data; _piece = piece; _gap = gap; }

            public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken ct)
            {
                if (_position >= _data.Length) return 0;
                await Task.Delay(_gap, ct);
                int n = Math.Min(Math.Min(count, _piece), _data.Length - _position);
                Buffer.BlockCopy(_data, _position, buffer, offset, n);
                _position += n;
                return n;
            }

            public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
            public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
            public override void Flush() { }
            public override bool CanRead => true;
            public override bool CanWrite => false;
            public override bool CanSeek => false;
            public override long Length => throw new NotSupportedException();
            public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
            public override void SetLength(long value) => throw new NotSupportedException();
        }

        /// <summary>A body whose read fails by itself, the way a reset connection does.</summary>
        private sealed class FailingStream : Stream
        {
            public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken ct)
            {
                await Task.Delay(50, CancellationToken.None);
                throw new IOException("The connection was reset.");
            }

            public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
            public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
            public override void Flush() { }
            public override bool CanRead => true;
            public override bool CanWrite => false;
            public override bool CanSeek => false;
            public override long Length => throw new NotSupportedException();
            public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
            public override void SetLength(long value) => throw new NotSupportedException();
        }

        private static HttpClient Client(Stream body, TimeSpan? limit)
            => new HttpClient(new TransferCountingHandler(new TransferMeter(),
                new StubHandler(() => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(body) }), limit));

        private static async Task<Stream> OpenBody(HttpClient client)
        {
            var response = await client.GetAsync("https://raw.example/icons/a.png", HttpCompletionOption.ResponseHeadersRead);
            return await response.Content.ReadAsStreamAsync();
        }

        private static async Task<byte[]> ReadToEnd(Stream stream, CancellationToken ct = default)
        {
            var all = new MemoryStream();
            var buffer = new byte[8192];
            int n;
            while ((n = await stream.ReadAsync(buffer, 0, buffer.Length, ct)) > 0)
                all.Write(buffer, 0, n);
            return all.ToArray();
        }

        private static async Task Ended(Task task, string what)
        {
            var first = await Task.WhenAny(task, Task.Delay(Hung));
            Assert.True(first == task, $"{what} is still pending after {Hung.TotalSeconds:F0}s: nothing ended it.");
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task A_body_that_keeps_moving_is_read_in_full_however_long_it_takes(bool buffered)
        {
            // 20 pieces, 100 ms apart: about twice the limit in all, but never a gap near it. The rule is
            // about silence, so this body must arrive whole. The old 60s timeout cut such a body.
            var limit = TimeSpan.FromSeconds(1);
            byte[] data = Enumerable.Range(0, 20 * 50).Select(i => (byte)(i % 251)).ToArray();
            var sw = Stopwatch.StartNew();

            using (var client = Client(new TrickleStream(data, 50, TimeSpan.FromMilliseconds(100)), limit))
            {
                byte[] got;
                if (buffered)
                {
                    using (var response = await client.GetAsync("https://raw.example/icons/a.png", HttpCompletionOption.ResponseHeadersRead))
                        got = await response.Content.ReadAsByteArrayAsync();
                }
                else
                {
                    using (var body = await OpenBody(client))
                        got = await ReadToEnd(body);
                }

                Assert.Equal(data, got);
            }

            Assert.True(sw.Elapsed > limit, $"The body took {sw.Elapsed}, so it never outlasted the limit and proves nothing.");
        }

        [Fact]
        public async Task A_body_that_goes_silent_fails_at_the_limit_and_its_connection_is_closed()
        {
            var silent = new SilentStream(prefix: new byte[] { 1, 2, 3 });
            using (var client = Client(silent, Limit))
            using (var body = await OpenBody(client))
            {
                var buffer = new byte[8192];
                Assert.Equal(3, await body.ReadAsync(buffer, 0, buffer.Length));

                var sw = Stopwatch.StartNew();
                var read = body.ReadAsync(buffer, 0, buffer.Length);
                await Ended(read, "A read on a silent body");

                // An OperationCanceledException that the caller did not cause: HttpClientService's catch
                // logs it as a timeout and fails the request, without a retry.
                await Assert.ThrowsAsync<ResponseStalledException>(() => read);
                Assert.True(sw.Elapsed >= TimeSpan.FromMilliseconds(200), $"It failed after {sw.Elapsed}, before the limit.");
                Assert.True(silent.Disposed, "The stalled connection was left open.");
            }
        }

        [Fact]
        public async Task A_buffered_read_of_a_silent_body_fails_at_the_limit_too()
        {
            // ReadAsStringAsync and ReadAsByteArrayAsync take no token on net48. The limit is all that
            // ends them: HttpClientService reads an error body this way.
            var silent = new SilentStream(prefix: new byte[] { 1, 2, 3 });
            using (var client = Client(silent, Limit))
            using (var response = await client.GetAsync("https://raw.example/missing.png", HttpCompletionOption.ResponseHeadersRead))
            {
                var read = response.Content.ReadAsByteArrayAsync();
                await Ended(read, "A buffered read of a silent body");
                await Assert.ThrowsAnyAsync<OperationCanceledException>(() => read);
                Assert.True(silent.Disposed, "The stalled connection was left open.");
            }
        }

        [Fact]
        public async Task A_cancel_ends_a_pending_read_that_ignores_its_token()
        {
            // No limit at all: only the caller's cancel can end this read. It used to end nothing on the
            // direct path, so a stopped setup attempt left its downloads pending.
            var silent = new SilentStream();
            using (var client = Client(silent, limit: null))
            using (var body = await OpenBody(client))
            using (var cts = new CancellationTokenSource())
            {
                var read = body.ReadAsync(new byte[8192], 0, 8192, cts.Token);
                await Task.Delay(100);
                Assert.False(read.IsCompleted, "The read ended before the cancel, so the test proves nothing.");

                cts.Cancel();
                await Ended(read, "A read whose token was cancelled");

                var ex = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => read);
                Assert.Equal(cts.Token, ex.CancellationToken);
                Assert.False(ex is ResponseStalledException, "A cancel was reported as a stall.");
                Assert.True(silent.Disposed, "The cancelled connection was left open.");
            }
        }

        [Fact]
        public async Task A_read_that_fails_by_itself_keeps_its_own_exception()
        {
            // A reset is not a stall: HttpClientService retries an IOException, and must still get one.
            using (var client = Client(new FailingStream(), TimeSpan.FromSeconds(5)))
            using (var body = await OpenBody(client))
            {
                await Assert.ThrowsAsync<IOException>(() => body.ReadAsync(new byte[8192], 0, 8192));
            }
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-5)]
        public void A_limit_must_be_positive(int milliseconds)
            => Assert.Throws<ArgumentOutOfRangeException>(
                () => new TransferCountingHandler(new TransferMeter(), new StubHandler(() => null), TimeSpan.FromMilliseconds(milliseconds)));

        [Fact]
        public void No_limit_is_allowed()
        {
            using (new TransferCountingHandler(new TransferMeter(), new StubHandler(() => null), Timeout.InfiniteTimeSpan)) { }
            using (new TransferCountingHandler(new TransferMeter(), new StubHandler(() => null))) { }
        }
    }
}
