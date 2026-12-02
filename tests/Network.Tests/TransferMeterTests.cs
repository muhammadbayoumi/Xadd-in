using System;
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
    /// is proven against each way the add-in reads a body: buffered (GetBytesAsync, icons), streamed
    /// (DownloadToFileAsync, data), and read in a loop (GetAsync, metadata).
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
            Assert.Equal(DateTime.MinValue, meter.LastActivityUtc);
        }

        [Fact]
        public void Every_byte_counts_and_stamps_the_time_it_arrived()
        {
            var now = new DateTime(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc);
            var meter = new TransferMeter(() => now);

            meter.Add(100);
            Assert.Equal(100, meter.TotalBytes);
            Assert.Equal(now, meter.LastActivityUtc);

            now = now.AddSeconds(5);
            meter.Add(1);
            Assert.Equal(101, meter.TotalBytes);
            Assert.Equal(now, meter.LastActivityUtc);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-5)]
        public void Nothing_is_not_progress(long bytes)
        {
            // An empty read is how a stalled stream looks. Stamping the clock on it would hide the stall.
            var meter = new TransferMeter(() => new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc));
            meter.Add(bytes);
            Assert.Equal(0, meter.TotalBytes);
            Assert.Equal(DateTime.MinValue, meter.LastActivityUtc);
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
            // GetBytesAsync (icons, assets) asks HttpClient to buffer the whole response.
            var meter = new TransferMeter();
            var body = Body(50_000);

            // The same calls GetBytesAsync makes: ResponseContentRead (HttpClient buffers the body inside
            // SendAsync), then ReadAsByteArrayAsync on the buffered content. Counted once, not twice.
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
    }
}
