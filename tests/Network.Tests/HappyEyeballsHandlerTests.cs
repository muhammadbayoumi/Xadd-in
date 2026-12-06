using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using mbiXaddin.Infrastructure.Network;
using Xunit;

namespace Network.Tests
{
    /// <summary>
    /// Exercises HappyEyeballsHandler through its injectable resolve/connect seams: the IPv4/IPv6 race
    /// (winner = first completed TLS, no hang on a stalled family) and the minimal HTTP/1.1 parser
    /// (Content-Length, chunked, gzip, redirects). No real sockets.
    /// </summary>
    public class HappyEyeballsHandlerTests
    {
        private static readonly IPAddress V4 = IPAddress.Parse("203.0.113.10");
        private static readonly IPAddress V6 = IPAddress.Parse("2001:db8::10");

        // ── Fake connected stream: serves canned response bytes on Read, captures writes. ──
        private sealed class FakeConn : Stream
        {
            private readonly MemoryStream _resp;
            public readonly MemoryStream Written = new MemoryStream();
            public FakeConn(byte[] response) { _resp = new MemoryStream(response); }
            public override int Read(byte[] b, int o, int c) => _resp.Read(b, o, c);
            public override Task<int> ReadAsync(byte[] b, int o, int c, CancellationToken ct) => Task.FromResult(_resp.Read(b, o, c));
            public override void Write(byte[] b, int o, int c) => Written.Write(b, o, c);
            public override Task WriteAsync(byte[] b, int o, int c, CancellationToken ct) { Written.Write(b, o, c); return Task.CompletedTask; }
            public override void Flush() { }
            public override Task FlushAsync(CancellationToken ct) => Task.CompletedTask;
            public override bool CanRead => true;
            public override bool CanWrite => true;
            public override bool CanSeek => false;
            public override long Length => throw new NotSupportedException();
            public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
            public override long Seek(long o, SeekOrigin r) => throw new NotSupportedException();
            public override void SetLength(long v) => throw new NotSupportedException();
        }

        private static byte[] Ascii(string s) => Encoding.ASCII.GetBytes(s);

        private static byte[] Response(string body, int status = 200)
            => Ascii($"HTTP/1.1 {status} OK\r\nContent-Length: {Encoding.UTF8.GetByteCount(body)}\r\n\r\n{body}");

        private static byte[] Gzipped(string body)
        {
            using var ms = new MemoryStream();
            using (var gz = new GZipStream(ms, CompressionLevel.Optimal, leaveOpen: true))
            {
                var raw = Encoding.UTF8.GetBytes(body);
                gz.Write(raw, 0, raw.Length);
            }
            return ms.ToArray();
        }

        // Build a handler whose DNS returns [V4, V6] and whose connect is provided by the test.
        private static HttpClient Client(
            Func<IPAddress, Task<Stream>> connect,
            TimeSpan? stagger = null,
            TimeSpan? budget = null)
        {
            var handler = new HappyEyeballsHandler(
                resolve: (host, ct) => Task.FromResult(new[] { V4, V6 }),
                connect: (host, ip, port, ct) => connect(ip),
                familyStagger: stagger ?? TimeSpan.FromMilliseconds(30),
                connectBudget: budget ?? TimeSpan.FromSeconds(2));
            return new HttpClient(handler);
        }

        [Fact]
        public async Task ContentLength_body_is_read()
        {
            using var client = Client(_ => Task.FromResult<Stream>(new FakeConn(Response("HELLO"))));
            var resp = await client.GetAsync("https://test.local/x");
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
            Assert.Equal("HELLO", await resp.Content.ReadAsStringAsync());
        }

        [Fact]
        public async Task Chunked_body_is_de_framed()
        {
            byte[] chunked = Ascii("HTTP/1.1 200 OK\r\nTransfer-Encoding: chunked\r\n\r\n5\r\nHELLO\r\n6\r\n WORLD\r\n0\r\n\r\n");
            using var client = Client(_ => Task.FromResult<Stream>(new FakeConn(chunked)));
            var resp = await client.GetAsync("https://test.local/x");
            Assert.Equal("HELLO WORLD", await resp.Content.ReadAsStringAsync());
        }

        [Fact]
        public async Task Gzip_body_is_decompressed()
        {
            byte[] gz = Gzipped("compressed-payload");
            byte[] head = Ascii($"HTTP/1.1 200 OK\r\nContent-Encoding: gzip\r\nContent-Length: {gz.Length}\r\n\r\n");
            byte[] full = new byte[head.Length + gz.Length];
            Buffer.BlockCopy(head, 0, full, 0, head.Length);
            Buffer.BlockCopy(gz, 0, full, head.Length, gz.Length);

            using var client = Client(_ => Task.FromResult<Stream>(new FakeConn(full)));
            var resp = await client.GetAsync("https://test.local/x");
            Assert.Equal("compressed-payload", await resp.Content.ReadAsStringAsync());
        }

        [Fact]
        public async Task Redirect_302_is_followed_as_GET()
        {
            var queue = new Queue<byte[]>();
            queue.Enqueue(Ascii("HTTP/1.1 302 Found\r\nLocation: https://other.local/final\r\nContent-Length: 0\r\n\r\n"));
            queue.Enqueue(Response("ARRIVED"));

            var handler = new HappyEyeballsHandler(
                resolve: (host, ct) => Task.FromResult(new[] { V4, V6 }),
                connect: (host, ip, port, ct) => Task.FromResult<Stream>(new FakeConn(queue.Dequeue())),
                familyStagger: TimeSpan.FromMilliseconds(30),
                connectBudget: TimeSpan.FromSeconds(2));
            using var client = new HttpClient(handler);

            var resp = await client.PostAsync("https://test.local/start", new StringContent("{}"));
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
            Assert.Equal("ARRIVED", await resp.Content.ReadAsStringAsync());
            Assert.Empty(queue); // both hops consumed
        }

        [Fact]
        public async Task Race_uses_IPv6_when_it_completes_first()
        {
            // Both families answer immediately; IPv6 is attempted first (RFC 8305 preference) and wins
            // before the stagger elapses, so IPv4 is never dialed — proves no wasted connection when healthy.
            using var client = Client(ip => Task.FromResult<Stream>(
                new FakeConn(Response(ip.AddressFamily == AddressFamily.InterNetworkV6 ? "IPV6" : "IPV4"))),
                stagger: TimeSpan.FromMilliseconds(200));
            var resp = await client.GetAsync("https://test.local/x");
            Assert.Equal("IPV6", await resp.Content.ReadAsStringAsync());
        }

        [Fact]
        public async Task Race_falls_over_to_IPv4_when_IPv6_stalls()
        {
            // IPv6 connect never completes (black-hole); IPv4 answers. The handler must NOT hang — it
            // starts IPv4 after the short stagger and wins with it well inside the connect budget.
            async Task<Stream> Connect(IPAddress ip)
            {
                if (ip.AddressFamily == AddressFamily.InterNetworkV6)
                {
                    await Task.Delay(TimeSpan.FromSeconds(30), CancellationToken.None); // stall
                    return new FakeConn(Response("IPV6"));
                }
                return new FakeConn(Response("IPV4"));
            }

            using var client = Client(Connect, stagger: TimeSpan.FromMilliseconds(30), budget: TimeSpan.FromSeconds(3));
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var resp = await client.GetAsync("https://test.local/x");
            sw.Stop();

            Assert.Equal("IPV4", await resp.Content.ReadAsStringAsync());
            Assert.True(sw.Elapsed < TimeSpan.FromSeconds(2), $"Should not hang on the stalled family (took {sw.Elapsed}).");
        }

        [Fact]
        public async Task Both_families_failing_throws()
        {
            using var client = Client(_ => throw new SocketException(10061 /* refused */));
            await Assert.ThrowsAnyAsync<HttpRequestException>(() => client.GetAsync("https://test.local/x"));
        }

        [Fact]
        public async Task Already_cancelled_token_aborts()
        {
            using var client = Client(_ => Task.FromResult<Stream>(new FakeConn(Response("HELLO"))));
            using var cts = new CancellationTokenSource();
            cts.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.GetAsync("https://test.local/x", cts.Token));
        }

        // ── A server that completes TLS, then never answers (issue #194, item 1) ──

        // One address, so the race dials once and the silent connection is the one the request uses.
        private static HttpClient SilentServer(SilentStream conn, TimeSpan timeout)
        {
            var handler = new HappyEyeballsHandler(
                resolve: (host, ct) => Task.FromResult(new[] { V4 }),
                connect: (host, ip, port, ct) => Task.FromResult<Stream>(conn),
                connectBudget: TimeSpan.FromSeconds(2));
            return new HttpClient(handler) { Timeout = timeout };
        }

        private static async Task Ended(Task task, string what)
        {
            var first = await Task.WhenAny(task, Task.Delay(TimeSpan.FromSeconds(10)));
            Assert.True(first == task, $"{what} is still pending after 10s: nothing ended it.");
        }

        [Fact]
        public async Task The_client_timeout_ends_a_request_whose_server_never_answers()
        {
            // net48's SslStream ignores the token once the head read is pending, so HttpClient.Timeout used
            // to fire and end nothing: the request waited for ever.
            var conn = new SilentStream();
            using var client = SilentServer(conn, TimeSpan.FromMilliseconds(300));

            var request = client.GetAsync("https://test.local/x", HttpCompletionOption.ResponseHeadersRead);
            await Ended(request, "A request to a server that never answers");

            // A timeout, which HttpClientService logs as one - never an IOException that it would retry.
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => request);
            Assert.True(conn.Disposed, "The silent connection was left open.");
        }

        [Fact]
        public async Task A_cancel_while_waiting_for_the_answer_ends_the_request()
        {
            var conn = new SilentStream();
            using var client = SilentServer(conn, Timeout.InfiniteTimeSpan);
            using var cts = new CancellationTokenSource();

            var request = client.GetAsync("https://test.local/x", HttpCompletionOption.ResponseHeadersRead, cts.Token);
            await Task.Delay(100);
            Assert.False(request.IsCompleted, "The request ended before the cancel, so the test proves nothing.");

            cts.Cancel();
            await Ended(request, "A request whose token was cancelled");

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => request);
            Assert.True(conn.Disposed, "The cancelled connection was left open.");
        }
    }
}
