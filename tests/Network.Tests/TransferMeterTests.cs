using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using mbiXaddin.Infrastructure.Network;
using Xunit;

namespace Network.Tests
{
    /// <summary>
    /// The byte meter the first-run stall watchdog reads (issue #30, the owner's decision 6B: one counter
    /// on the shared HttpClient). "No byte progress for 30 seconds" is only as true as this count, so it
    /// is proven against each way the add-in reads a body: buffered (ReadAsStringAsync on an error body),
    /// streamed (DownloadToFileAsync, data), and read in a loop (GetAsync, metadata; GetBytesAsync, icons).
    /// </summary>
    public class TransferMeterTests
    {
        private sealed class StubHandler : HttpMessageHandler
        {
            private readonly Func<HttpRequestMessage, HttpResponseMessage> _respond;
            public StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) { _respond = respond; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
                => Task.FromResult(_respond(request));
        }

        /// <summary>A body that arrives in fixed chunks, like a slow connection delivering it.</summary>
        private sealed class ChunkedStream : MemoryStream
        {
            private readonly int _chunk;
            public ChunkedStream(byte[] data, int chunk) : base(data) { _chunk = chunk; }
            public override int Read(byte[] buffer, int offset, int count) => base.Read(buffer, offset, Math.Min(count, _chunk));
            public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken ct)
                => Task.FromResult(Read(buffer, offset, count));
        }

        private static byte[] Body(int size) => Enumerable.Range(0, size).Select(i => (byte)(i % 251)).ToArray();

        private static HttpResponseMessage Ok(byte[] body, int chunk = 4096, HttpStatusCode status = HttpStatusCode.OK)
        {
            var content = new StreamContent(new ChunkedStream(body, chunk));
            content.Headers.ContentType = new MediaTypeHeaderValue("text/tab-separated-values");
            content.Headers.ContentLength = body.Length;
            return new HttpResponseMessage(status) { Content = content };
        }

        private static HttpClient Client(TransferMeter meter, Func<HttpRequestMessage, HttpResponseMessage> respond)
            => new HttpClient(new TransferCountingHandler(meter, new StubHandler(respond)));

        // ── The counter itself ──

        [Fact]
        public void A_new_meter_has_seen_nothing()
        {
            var meter = new TransferMeter();
            Assert.Equal(0, meter.TotalBytes);
            Assert.Equal(0, meter.LastActivityTimestamp);
        }

        [Fact]
        public void Every_byte_counts_and_stamps_the_time_it_arrived()
        {
            long now = 1_000_000;
            var meter = new TransferMeter(() => now);

            meter.Add(100);
            Assert.Equal(100, meter.TotalBytes);
            Assert.Equal(now, meter.LastActivityTimestamp);

            now += 5 * Stopwatch.Frequency;
            meter.Add(1);
            Assert.Equal(101, meter.TotalBytes);
            Assert.Equal(now, meter.LastActivityTimestamp);
        }

        [Fact]
        public void Time_since_the_last_byte_is_measured_on_the_monotonic_clock()
        {
            // The interval the watchdog needs is the span between two Stopwatch timestamps. A wall clock
            // stepped back an hour by a time sync used to make it negative and blind the watchdog for that
            // hour; a monotonic timestamp cannot step.
            long t0 = 50_000_000;
            var meter = new TransferMeter(() => t0);
            meter.Add(10);

            long later = t0 + 40 * Stopwatch.Frequency;
            Assert.Equal(40.0, MonotonicTime.Between(meter.LastActivityTimestamp, later).TotalSeconds, 6);
            Assert.True(MonotonicTime.Between(meter.LastActivityTimestamp, later) > TimeSpan.Zero);
        }

        [Fact]
        public void A_clock_reading_of_zero_still_records_an_arrival()
        {
            // 0 means "nothing has arrived"; a clock that happens to read 0 must not erase an arrival.
            var meter = new TransferMeter(() => 0);
            meter.Add(1);
            Assert.NotEqual(0, meter.LastActivityTimestamp);
        }

        [Fact]
        public void The_real_clock_moves_forward()
        {
            long a = MonotonicTime.Now();
            long b = MonotonicTime.Now();
            Assert.True(b >= a);
            Assert.Equal(TimeSpan.Zero, MonotonicTime.Between(a, a));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-5)]
        public void Nothing_is_not_progress(long bytes)
        {
            // An empty read is how a stalled stream looks. Stamping the clock on it would hide the stall.
            var meter = new TransferMeter(() => 123_456);
            meter.Add(bytes);
            Assert.Equal(0, meter.TotalBytes);
            Assert.Equal(0, meter.LastActivityTimestamp);
        }

        [Fact]
        public void Parallel_downloads_add_up_exactly()
        {
            // Icons download four at a time and data sources three at a time.
            var meter = new TransferMeter();
            Parallel.For(0, 1000, _ => meter.Add(3));
            Assert.Equal(3000, meter.TotalBytes);
        }

        // ── Through the shared client: every way the add-in reads a body ──

        [Fact]
        public async Task A_buffered_read_is_counted_and_the_body_is_intact()
        {
            // Nothing in the add-in buffers inside SendAsync any more (#194, item 1: it put the whole body
            // under HttpClient.Timeout), but a caller that does must still be counted, and only once.
            var meter = new TransferMeter();
            var body = Body(50_000);

            // ResponseContentRead (HttpClient buffers the body inside SendAsync), then ReadAsByteArrayAsync
            // on the buffered content. Counted once, not twice.
            using (var client = Client(meter, _ => Ok(body)))
            using (var response = await client.GetAsync("https://raw.example/icons/a.png", HttpCompletionOption.ResponseContentRead))
            {
                Assert.Equal(body.Length, meter.TotalBytes);

                byte[] got = await response.Content.ReadAsByteArrayAsync();
                Assert.Equal(body, got);
            }

            Assert.Equal(body.Length, meter.TotalBytes);
        }

        [Fact]
        public async Task A_streamed_read_is_counted_as_it_arrives_not_when_it_ends()
        {
            // DownloadToFileAsync (data) reads with ResponseHeadersRead in 8 KB chunks. The watchdog must see
            // the first half arrive while the second half is still on the wire.
            var meter = new TransferMeter();
            var body = Body(64 * 1024);

            using (var client = Client(meter, _ => Ok(body, chunk: 8192)))
            using (var response = await client.GetAsync("https://docs.example/src.tsv", HttpCompletionOption.ResponseHeadersRead))
            using (var stream = await response.Content.ReadAsStreamAsync())
            {
                var buffer = new byte[8192];
                int read = 0;
                while (read < body.Length / 2)
                    read += await stream.ReadAsync(buffer, 0, buffer.Length);

                Assert.Equal(read, meter.TotalBytes);
                Assert.True(meter.TotalBytes < body.Length);

                while (await stream.ReadAsync(buffer, 0, buffer.Length) > 0) { }
            }

            Assert.Equal(body.Length, meter.TotalBytes);
        }

        [Fact]
        public async Task A_string_read_is_counted()
        {
            var meter = new TransferMeter();
            var body = Encoding.UTF8.GetBytes(string.Join("\t", Enumerable.Repeat("ENTITY_KEY", 500)));

            using (var client = Client(meter, _ => Ok(body)))
            {
                string text = await client.GetStringAsync("https://docs.example/sys_definitions");
                Assert.StartsWith("ENTITY_KEY", text);
            }

            Assert.Equal(body.Length, meter.TotalBytes);
        }

        [Fact]
        public async Task The_content_headers_survive_the_wrapper()
        {
            // The ingestion code reads Content-Length to pre-size buffers, and the payload guard reads the
            // content type. Losing either would change what the add-in does with a download.
            var meter = new TransferMeter();
            var body = Body(1234);

            using (var client = Client(meter, _ => Ok(body)))
            using (var response = await client.GetAsync("https://docs.example/src.tsv", HttpCompletionOption.ResponseHeadersRead))
            {
                Assert.Equal(1234, response.Content.Headers.ContentLength);
                Assert.Equal("text/tab-separated-values", response.Content.Headers.ContentType.MediaType);
            }
        }

        [Fact]
        public async Task An_error_body_still_counts_as_bytes_arriving()
        {
            // A 404 page is bytes on the wire: the connection is alive. Whether the file is missing is the
            // lanes' decision (DownloadFailure.IsPermanent), not the meter's.
            var meter = new TransferMeter();
            var body = Encoding.UTF8.GetBytes("<html>Not Found</html>");

            using (var client = Client(meter, _ => Ok(body, status: HttpStatusCode.NotFound)))
            using (var response = await client.GetAsync("https://raw.example/icons/missing.png"))
            {
                Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            }

            Assert.Equal(body.Length, meter.TotalBytes);
        }

        [Fact]
        public async Task A_response_with_no_body_passes_through()
        {
            var meter = new TransferMeter();

            using (var client = Client(meter, _ => new HttpResponseMessage(HttpStatusCode.NoContent)))
            using (var response = await client.GetAsync("https://script.example/exec"))
            {
                Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
            }

            Assert.Equal(0, meter.TotalBytes);
        }

        [Fact]
        public void The_handler_refuses_to_run_without_a_meter()
            => Assert.Throws<ArgumentNullException>(() => new TransferCountingHandler(null, new StubHandler(_ => null)));

        // ── The wrapper releases what it wraps ──

        private sealed class TrackingStream : MemoryStream
        {
            public bool Disposed { get; private set; }
            public TrackingStream(byte[] data) : base(data) { }
            protected override void Dispose(bool disposing) { Disposed = true; base.Dispose(disposing); }
        }

        [Fact]
        public async Task Disposing_an_unread_response_disposes_the_original_body()
        {
            // DownloadToFileAsync returns on a 404 or 5xx without reading the body, then disposes the
            // response. On the direct path that body sits over a live connection, and the wrapper is the only
            // thing in front of it - if it stopped disposing the original, every such response leaked a socket
            // until a GC, and this part makes 404s an expected, repeated outcome (ruling 3A).
            var original = new TrackingStream(Encoding.UTF8.GetBytes("not found"));
            var meter = new TransferMeter();

            var client = Client(meter, _ => new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new StreamContent(original) });
            var response = await client.GetAsync("https://raw.example/missing.png", HttpCompletionOption.ResponseHeadersRead);
            response.Dispose();
            client.Dispose();

            Assert.True(original.Disposed);
        }

        [Fact]
        public async Task Disposing_the_counting_stream_disposes_the_inner_stream()
        {
            var original = new TrackingStream(Encoding.UTF8.GetBytes("abc"));
            var meter = new TransferMeter();

            using (var client = Client(meter, _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(original) }))
            using (var response = await client.GetAsync("https://raw.example/a.png", HttpCompletionOption.ResponseHeadersRead))
            {
                var stream = await response.Content.ReadAsStreamAsync();
                stream.Dispose();

                // Asserted BEFORE the response is disposed: disposing the response disposes the original
                // anyway, so an assertion after the using would pass even if the counting stream stopped
                // disposing what it wraps.
                Assert.True(original.Disposed);
            }
        }
    }
}
