// HappyEyeballsHandler.cs — a custom HttpMessageHandler that connects with a per-connection
// Happy-Eyeballs (RFC 8305) race between IPv4 and IPv6, using whichever completes its TLS handshake
// first. It replaces the framework HttpClientHandler on networks whose IPv6 is INTERMITTENTLY
// black-holed (SYN accepted, TLS stalls): the black-holed family simply never wins the race, so the
// request neither stalls until timeout nor needs the noisy PreferIPv4 bind-delegate.
//
// Net48 has no SocketsHttpHandler/ConnectCallback and cannot accept a pre-connected socket, so the
// transport bits HttpClientHandler gave us for free are re-implemented here: TLS (SNI), a minimal
// HTTP/1.1 exchange, chunked de-framing, gzip/deflate decompression, and redirect following. Bodies
// are STREAMED (never fully buffered) so large downloads stay memory-safe on 32-bit Office.
//
// The type is intentionally dependency-free (System.* only) so the Network.Tests (net8.0) project can
// compile this source directly and exercise the race + parser through injectable resolve/connect seams.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace mbiXaddin.Infrastructure.Network
{
    /// <summary>
    /// HttpMessageHandler that establishes each connection via a Happy-Eyeballs IPv4/IPv6 race
    /// (winner = first completed TLS handshake) and then speaks a minimal HTTP/1.1 over the winning
    /// stream. Drop-in inner handler for the add-in's singleton HttpClient.
    /// </summary>
    public sealed class HappyEyeballsHandler : HttpMessageHandler
    {
        // Seams (real implementations by default; fakes injected by tests).
        private readonly Func<string, CancellationToken, Task<IPAddress[]>> _resolve;
        private readonly Func<string, IPAddress, int, CancellationToken, Task<Stream>> _connect;
        private readonly Action<string> _log;

        private readonly TimeSpan _connectBudget;   // overall connect+TLS budget per hop
        private readonly TimeSpan _familyStagger;   // delay before starting the second family
        private readonly SslProtocols _sslProtocols;
        private readonly int _maxRedirects;

        public HappyEyeballsHandler(
            Action<string> log = null,
            Func<string, CancellationToken, Task<IPAddress[]>> resolve = null,
            Func<string, IPAddress, int, CancellationToken, Task<Stream>> connect = null,
            TimeSpan? connectBudget = null,
            TimeSpan? familyStagger = null,
            SslProtocols sslProtocols = SslProtocols.Tls12 | (SslProtocols)12288, // + TLS 1.3
            int maxRedirects = 5)
        {
            _log = log;
            _resolve = resolve ?? ((host, ct) => Dns.GetHostAddressesAsync(host));
            _connect = connect ?? DefaultConnectAsync;
            _connectBudget = connectBudget ?? TimeSpan.FromSeconds(10);
            _familyStagger = familyStagger ?? TimeSpan.FromMilliseconds(250);
            _sslProtocols = sslProtocols;
            _maxRedirects = maxRedirects;
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            if (request.RequestUri == null) throw new InvalidOperationException("Request URI is null.");

            // Buffer any request body ONCE up front so it can be re-sent across 307/308 redirects.
            byte[] bodyBytes = null;
            string bodyContentType = null;
            if (request.Content != null)
            {
                bodyBytes = await request.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                bodyContentType = request.Content.Headers.ContentType?.ToString();
            }

            Uri uri = request.RequestUri;
            string method = request.Method.Method;
            var cookies = new List<string>(); // simple same-chain cookie relay (Apps Script is token-based, but be safe)

            for (int hop = 0; ; hop++)
            {
                ct.ThrowIfCancellationRequested();
                Stream stream = await ConnectHappyEyeballsAsync(uri, ct).ConfigureAwait(false);
                bool keepStream = false;
                try
                {
                    var parsed = await ExchangeAsync(stream, method, uri, request, bodyBytes, bodyContentType, cookies, ct)
                        .ConfigureAwait(false);
                    CollectCookies(parsed.Headers, cookies);

                    // ── Redirect handling ──
                    if (IsRedirect(parsed.StatusCode) && hop < _maxRedirects &&
                        TryGetHeader(parsed.Headers, "Location", out string location))
                    {
                        stream.Dispose();  // discard the redirect response body
                        uri = new Uri(uri, location);
                        // 301/302/303 → GET (drop body); 307/308 → preserve method + body.
                        if (parsed.StatusCode == 301 || parsed.StatusCode == 302 || parsed.StatusCode == 303)
                        {
                            method = "GET";
                            bodyBytes = null;
                            bodyContentType = null;
                        }
                        continue;
                    }

                    // ── Build the streaming response ──
                    var response = BuildResponse(parsed, stream);
                    keepStream = true;   // the response Content now owns the stream's lifetime
                    return response;
                }
                finally
                {
                    if (!keepStream) stream.Dispose();
                }
            }
        }

        // ════════════════════════════════════════════════════════════════════
        // Happy-Eyeballs connect: race IPv4 vs IPv6, winner = first completed TLS
        // ════════════════════════════════════════════════════════════════════

        private async Task<Stream> ConnectHappyEyeballsAsync(Uri uri, CancellationToken ct)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            int port = uri.Port;
            IPAddress[] ips;
            try { ips = await _resolve(uri.Host, ct).ConfigureAwait(false); }
            catch (Exception) when (ct.IsCancellationRequested) { throw new OperationCanceledException(ct); } // a cancel, as at the end of the race below (#213)
            catch (Exception ex) { throw new HttpRequestException($"DNS resolution failed for {uri.Host}: {ex.Message}", ex); }

            if (ips == null || ips.Length == 0)
                throw new HttpRequestException($"No addresses resolved for {uri.Host}.");

            // Order the attempts: first IPv6, then IPv4 (RFC 8305 preference), but they run CONCURRENTLY
            // with only a small stagger, so a black-holed IPv6 loses to IPv4 almost immediately instead of
            // stalling the whole request. Remaining addresses are tried if the first of a family faults.
            var v6 = ips.Where(a => a.AddressFamily == AddressFamily.InterNetworkV6).ToList();
            var v4 = ips.Where(a => a.AddressFamily == AddressFamily.InterNetwork).ToList();
            var ordered = Interleave(v6, v4);

            using (var budgetCts = CancellationTokenSource.CreateLinkedTokenSource(ct))
            {
                budgetCts.CancelAfter(_connectBudget);
                var attempts = new List<Task<Stream>>();
                int next = 0;

                try
                {
                    while (true)
                    {
                        // Start the next candidate attempt (if any remain to start).
                        if (next < ordered.Count)
                            attempts.Add(AttemptAsync(uri.Host, ordered[next++], port, budgetCts.Token));

                        if (attempts.Count == 0) break; // nothing left to try

                        // Wait for either an attempt to finish OR the stagger delay (to start the next family).
                        // The stagger carries NO token: an abandoned timer must complete normally — a cancelled
                        // stray task would later surface as an UnobservedTaskException.
                        Task stagger = next < ordered.Count ? Task.Delay(_familyStagger) : null;
                        Task finished = stagger == null
                            ? await Task.WhenAny(attempts).ConfigureAwait(false)
                            : await Task.WhenAny(Task.WhenAny(attempts), stagger).ConfigureAwait(false);

                        if (finished == stagger) continue; // stagger elapsed → loop to start the next candidate

                        // Reap completed attempts. AttemptAsync never faults (it returns null on any error),
                        // so reading .Result here is always safe.
                        for (int i = attempts.Count - 1; i >= 0; i--)
                        {
                            if (!attempts[i].IsCompleted) continue;
                            Stream s = attempts[i].Result;
                            attempts.RemoveAt(i);
                            if (s != null)
                            {
                                _log?.Invoke($"{uri.Host} connected via {DescribeStream(s)} in {sw.ElapsedMilliseconds}ms");
                                return s;   // WINNER — losing attempts are cancelled + disposed in finally
                            }
                        }

                        if (attempts.Count == 0 && next >= ordered.Count) break; // all attempts exhausted
                    }
                }
                finally
                {
                    // Cancel the losers and dispose any that still connect afterwards. Reads are safe
                    // (AttemptAsync completes with null-or-stream, never faults) → no unobserved exceptions.
                    budgetCts.Cancel();
                    foreach (var t in attempts)
                        _ = t.ContinueWith(x => { try { x.Result?.Dispose(); } catch { /* Disposing a losing socket. Nothing to report and no one to report to: the winner is already serving the request, and this continuation has no caller. */ } },
                            CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
                }

                // Every attempt ended without a stream. If the caller's token ended them (its own cancel, or
                // HttpClient.Timeout, which cancels the token it passes in), that is a cancellation, the answer
                // ExchangeAsync gives for the same cancel one phase later. Reported as a network failure, it was
                // retried by HttpClientService, whose [CANCELLED] and timeout branches never ran (#213). The race's
                // own budget expiring while the caller's token is live stays a failure: no address answered in time.
                ct.ThrowIfCancellationRequested();
                throw new HttpRequestException(
                    $"Happy-Eyeballs connect failed for {uri.Host}:{port} — all {ordered.Count} address(es) unreachable within the {_connectBudget.TotalSeconds:F0}s budget.");
            }
        }

        private async Task<Stream> AttemptAsync(string host, IPAddress ip, int port, CancellationToken ct)
        {
            try { return await _connect(host, ip, port, ct).ConfigureAwait(false); }
            catch (Exception ex)
            {
                // Losers (cancelled once a sibling wins) and genuine per-address errors both land here.
                // Return null so the task RAN-TO-COMPLETION — a faulted task left unawaited becomes an
                // UnobservedTaskException (observed in the 07-11 log). Log only GENUINE failures, never the
                // routine cancellation of a losing attempt.
                if (!ct.IsCancellationRequested)
                    _log?.Invoke($"attempt {ip} failed: {ex.GetType().Name}: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// Default connector: TCP connect + TLS handshake, returns the ready SslStream (which owns the socket).
        /// </summary>
        /// <remarks>
        /// EXPECTED DEBUGGER NOISE: net48's SslStream.AuthenticateAsClientAsync takes no CancellationToken,
        /// so the ONLY way to abort a LOSING Happy-Eyeballs attempt when its
        /// sibling wins is to Dispose the SslStream mid-handshake — which makes the pending handshake throw
        /// <see cref="ObjectDisposedException"/> ('SslStream'). That is a FIRST-CHANCE exception: it is
        /// caught here and in <see cref="AttemptAsync"/> (which returns null), the request still succeeds
        /// over the winning family, and it is never logged/telemetered or seen in the shipped (no-debugger)
        /// runtime. It appears "several times at startup" only because cold connections race both families.
        /// It is the deliberate, correct way to promptly free a black-holed loser's socket (the alternative —
        /// leaving the handshake to hang — strands a socket for minutes). To stop VS surfacing it while
        /// debugging: Debug ▸ Windows ▸ Exception Settings ▸ uncheck System.ObjectDisposedException, or
        /// Tools ▸ Options ▸ Debugging ▸ Output Window ▸ uncheck "Exception Messages".
        /// </remarks>
        private async Task<Stream> DefaultConnectAsync(string host, IPAddress ip, int port, CancellationToken ct)
        {
            var tcp = new TcpClient(ip.AddressFamily);
            try
            {
                using (ct.Register(() => { try { tcp.Close(); } catch { /* Closing a socket to abort a connect that is being cancelled. Any failure here is the socket already being dead, which is the outcome we wanted. */ } }))
                {
                    await tcp.ConnectAsync(ip, port).ConfigureAwait(false);
                }
                ct.ThrowIfCancellationRequested();

                var ssl = new SslStream(tcp.GetStream(), leaveInnerStreamOpen: false);
                try
                {
                    using (ct.Register(() => { try { ssl.Dispose(); } catch { /* Same as the TCP close above: tearing down a cancelled TLS handshake. A throw here means it is already torn down. */ } }))
                    {
                        await ssl.AuthenticateAsClientAsync(host, null, _sslProtocols, checkCertificateRevocation: false)
                            .ConfigureAwait(false);
                    }
                    // Wrap so disposing the returned stream also disposes the TcpClient (socket).
                    return new OwningStream(ssl, tcp);
                }
                catch { ssl.Dispose(); throw; }
            }
            catch { try { tcp.Close(); } catch { /* Best-effort cleanup on a failed connect. The ORIGINAL exception is rethrown below and is the one worth reporting - swallowing a close failure keeps it from masking the real cause. */ } throw; }
        }

        private static List<IPAddress> Interleave(List<IPAddress> a, List<IPAddress> b)
        {
            var result = new List<IPAddress>(a.Count + b.Count);
            int i = 0, j = 0;
            while (i < a.Count || j < b.Count)
            {
                if (i < a.Count) result.Add(a[i++]);
                if (j < b.Count) result.Add(b[j++]);
            }
            return result;
        }

        // ════════════════════════════════════════════════════════════════════
        // HTTP/1.1 request writer
        // ════════════════════════════════════════════════════════════════════

        private static async Task WriteRequestAsync(
            Stream stream, string method, Uri uri, HttpRequestMessage request,
            byte[] body, string bodyContentType, List<string> cookies, CancellationToken ct)
        {
            var sb = new StringBuilder(512);
            sb.Append(method).Append(' ').Append(uri.PathAndQuery).Append(" HTTP/1.1\r\n");
            sb.Append("Host: ").Append(uri.IdnHost).Append(uri.IsDefaultPort ? "" : ":" + uri.Port).Append("\r\n");
            sb.Append("Connection: close\r\n");                 // one connection per request (no keep-alive)
            sb.Append("Accept-Encoding: gzip, deflate\r\n");    // we decompress ourselves

            // Request headers (User-Agent, Accept, Cache-Control, Pragma, If-Modified-Since, MBI-Request-Id, …).
            foreach (var h in request.Headers)
                if (!IsHandledHeader(h.Key))
                    foreach (var v in h.Value)
                        sb.Append(h.Key).Append(": ").Append(v).Append("\r\n");

            if (cookies.Count > 0)
                sb.Append("Cookie: ").Append(string.Join("; ", cookies)).Append("\r\n");

            if (body != null)
            {
                if (!string.IsNullOrEmpty(bodyContentType))
                    sb.Append("Content-Type: ").Append(bodyContentType).Append("\r\n");
                sb.Append("Content-Length: ").Append(body.Length.ToString(CultureInfo.InvariantCulture)).Append("\r\n");
            }

            sb.Append("\r\n");
            byte[] head = Encoding.ASCII.GetBytes(sb.ToString());
            await stream.WriteAsync(head, 0, head.Length, ct).ConfigureAwait(false);
            if (body != null && body.Length > 0)
                await stream.WriteAsync(body, 0, body.Length, ct).ConfigureAwait(false);
            await stream.FlushAsync(ct).ConfigureAwait(false);
        }

        /// <summary>
        /// Sends the request and reads the response head, ending both when <paramref name="ct"/> is
        /// cancelled - by the caller, or by HttpClient.Timeout, which is how the client's limit on waiting
        /// for an answer reaches this handler.
        /// </summary>
        /// <remarks>
        /// net48's SslStream ignores the token once a write or read is pending, so before this a server
        /// that went silent after the TLS handshake held the request for ever: HttpClient.Timeout fired
        /// and nothing ended (issue #194, item 1). Disposing the connection is the one thing that ends a
        /// pending operation, as in DefaultConnectAsync. The fault it causes is reported as the
        /// cancellation it is, so HttpClient and the caller see a timeout or a cancel, never an IOException
        /// that the caller would retry.
        /// </remarks>
        private static async Task<ParsedHead> ExchangeAsync(
            Stream stream, string method, Uri uri, HttpRequestMessage request,
            byte[] body, string bodyContentType, List<string> cookies, CancellationToken ct)
        {
            using (ct.Register(() => { try { stream.Dispose(); } catch { /* Tearing down a cancelled exchange. A throw here means the connection is already gone, which is the outcome we wanted. */ } }))
            {
                try
                {
                    await WriteRequestAsync(stream, method, uri, request, body, bodyContentType, cookies, ct).ConfigureAwait(false);
                    return await ReadResponseHeadAsync(stream, ct).ConfigureAwait(false);
                }
                catch (Exception) when (ct.IsCancellationRequested)
                {
                    throw new OperationCanceledException(ct);
                }
            }
        }

        private static bool IsHandledHeader(string name) =>
            name.Equals("Host", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("Connection", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("Accept-Encoding", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("Cookie", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("Content-Length", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("Transfer-Encoding", StringComparison.OrdinalIgnoreCase);

        // ════════════════════════════════════════════════════════════════════
        // HTTP/1.1 response reader (streaming body — never fully buffered)
        // ════════════════════════════════════════════════════════════════════

        private sealed class ParsedHead
        {
            public int StatusCode;
            public string ReasonPhrase;
            public List<KeyValuePair<string, string>> Headers;
            public byte[] Leftover;   // bytes read past the header block (start of the body)
        }

        private static async Task<ParsedHead> ReadResponseHeadAsync(Stream stream, CancellationToken ct)
        {
            // Read until the CRLFCRLF that ends the header block, keeping any body bytes already read.
            var buf = new MemoryStream();
            var chunk = new byte[4096];
            int delim = -1;
            while (true)
            {
                int n = await stream.ReadAsync(chunk, 0, chunk.Length, ct).ConfigureAwait(false);
                if (n == 0) break; // EOF before end of headers
                buf.Write(chunk, 0, n);
                delim = FindHeaderEnd(buf.GetBuffer(), (int)buf.Length);
                if (delim >= 0) break;
                if (buf.Length > 256 * 1024) throw new HttpRequestException("Response header block too large.");
            }

            byte[] all = buf.GetBuffer();
            int total = (int)buf.Length;
            if (delim < 0) throw new HttpRequestException("Connection closed before response headers completed.");

            string headText = Encoding.ASCII.GetString(all, 0, delim); // excludes the trailing CRLFCRLF
            int bodyStart = delim + 4;
            var leftover = new byte[total - bodyStart];
            Buffer.BlockCopy(all, bodyStart, leftover, 0, leftover.Length);

            return ParseHead(headText, leftover);
        }

        private static ParsedHead ParseHead(string headText, byte[] leftover)
        {
            var lines = headText.Split(new[] { "\r\n" }, StringSplitOptions.None);
            if (lines.Length == 0) throw new HttpRequestException("Empty response.");

            // Status line: HTTP/1.1 <code> <reason>
            var status = lines[0].Split(new[] { ' ' }, 3);
            if (status.Length < 2 || !int.TryParse(status[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int code))
                throw new HttpRequestException($"Malformed status line: '{lines[0]}'.");

            var headers = new List<KeyValuePair<string, string>>();
            for (int i = 1; i < lines.Length; i++)
            {
                if (lines[i].Length == 0) continue;
                int c = lines[i].IndexOf(':');
                if (c <= 0) continue;
                headers.Add(new KeyValuePair<string, string>(
                    lines[i].Substring(0, c).Trim(), lines[i].Substring(c + 1).Trim()));
            }

            return new ParsedHead
            {
                StatusCode = code,
                ReasonPhrase = status.Length >= 3 ? status[2] : "",
                Headers = headers,
                Leftover = leftover
            };
        }

        private static HttpResponseMessage BuildResponse(ParsedHead head, Stream connection)
        {
            // The raw body source = leftover bytes already read, then the live connection.
            Stream source = new PrefixedStream(head.Leftover, connection);

            bool chunked = HeaderValueContains(head.Headers, "Transfer-Encoding", "chunked");
            long contentLength = -1;
            if (!chunked && TryGetHeader(head.Headers, "Content-Length", out string cl) &&
                long.TryParse(cl, NumberStyles.Integer, CultureInfo.InvariantCulture, out long clv))
                contentLength = clv;

            Stream framed =
                chunked ? new ChunkedReadStream(source) :
                contentLength >= 0 ? (Stream)new LengthLimitedStream(source, contentLength) :
                source; // Connection: close → read until EOF

            // Decompress per Content-Encoding (we requested gzip/deflate).
            string enc = GetHeader(head.Headers, "Content-Encoding");
            if (!string.IsNullOrEmpty(enc))
            {
                if (enc.IndexOf("gzip", StringComparison.OrdinalIgnoreCase) >= 0)
                    framed = new GZipStream(framed, CompressionMode.Decompress, leaveOpen: false);
                else if (enc.IndexOf("deflate", StringComparison.OrdinalIgnoreCase) >= 0)
                    framed = new DeflateStream(framed, CompressionMode.Decompress, leaveOpen: false);
            }

            var response = new HttpResponseMessage((HttpStatusCode)head.StatusCode)
            {
                ReasonPhrase = head.ReasonPhrase,
                Version = new Version(1, 1),
                Content = new StreamContent(framed)
            };

            // Route each header to the response or its content collection.
            foreach (var h in head.Headers)
            {
                if (h.Key.Equals("Content-Length", StringComparison.OrdinalIgnoreCase) && (chunked || enc != null))
                    continue; // stale once de-framed/decompressed
                if (h.Key.Equals("Transfer-Encoding", StringComparison.OrdinalIgnoreCase) ||
                    h.Key.Equals("Content-Encoding", StringComparison.OrdinalIgnoreCase))
                    continue; // consumed by de-framing/decompression
                if (!response.Headers.TryAddWithoutValidation(h.Key, h.Value))
                    response.Content.Headers.TryAddWithoutValidation(h.Key, h.Value);
            }

            return response;
        }

        // ════════════════════════════════════════════════════════════════════
        // Small helpers
        // ════════════════════════════════════════════════════════════════════

        private static bool IsRedirect(int code) => code == 301 || code == 302 || code == 303 || code == 307 || code == 308;

        private static int FindHeaderEnd(byte[] b, int len)
        {
            for (int i = 3; i < len; i++)
                if (b[i] == '\n' && b[i - 1] == '\r' && b[i - 2] == '\n' && b[i - 3] == '\r') return i - 3;
            return -1;
        }

        private static bool TryGetHeader(List<KeyValuePair<string, string>> headers, string name, out string value)
        {
            foreach (var h in headers)
                if (h.Key.Equals(name, StringComparison.OrdinalIgnoreCase)) { value = h.Value; return true; }
            value = null; return false;
        }

        private static string GetHeader(List<KeyValuePair<string, string>> headers, string name)
            => TryGetHeader(headers, name, out string v) ? v : null;

        private static bool HeaderValueContains(List<KeyValuePair<string, string>> headers, string name, string token)
        {
            string v = GetHeader(headers, name);
            return v != null && v.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static void CollectCookies(List<KeyValuePair<string, string>> headers, List<string> jar)
        {
            foreach (var h in headers)
                if (h.Key.Equals("Set-Cookie", StringComparison.OrdinalIgnoreCase))
                {
                    string nameValue = h.Value.Split(';')[0].Trim();
                    if (nameValue.Length > 0 && !jar.Contains(nameValue)) jar.Add(nameValue);
                }
        }

        private static string DescribeStream(Stream s) =>
            (s as OwningStream)?.RemoteDescription ?? s.GetType().Name;
    }

    // ────────────────────────────────────────────────────────────────────────
    // The three framing streams below are what GZipStream and DeflateStream read from. On .NET Framework
    // 4.8 a decompressor reads its base stream through BeginRead, which Stream runs as a task over the
    // synchronous Read. When a stall or a cancel closes the connection under that read (BodyRead in
    // TransferMeter.cs disposes the body), the Read fails, and the decompressor - disposed by then - never
    // calls EndRead. The task's fault would then reach TaskScheduler.UnobservedTaskException, which the
    // add-in logs and reports as an error, once for every stalled or cancelled compressed body. So each
    // framing stream marks that fault observed. A decompressor that is still open calls EndRead as before,
    // and EndRead still throws the fault to it.
    // ────────────────────────────────────────────────────────────────────────
    internal static class AbandonedRead
    {
        public static IAsyncResult Observe(IAsyncResult read)
        {
            if (read is Task task)
                _ = task.ContinueWith(t => { _ = t.Exception; }, CancellationToken.None,
                    TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
            return read;
        }
    }

    // ────────────────────────────────────────────────────────────────────────
    // Stream that serves a prefix buffer first, then reads from an inner stream.
    // Disposing it disposes the inner stream (and thus the underlying socket chain).
    // ────────────────────────────────────────────────────────────────────────
    internal sealed class PrefixedStream : Stream
    {
        private readonly byte[] _prefix;
        private int _prefixPos;
        private readonly Stream _inner;

        public PrefixedStream(byte[] prefix, Stream inner) { _prefix = prefix ?? Array.Empty<byte>(); _inner = inner; }

        public override IAsyncResult BeginRead(byte[] buffer, int offset, int count, AsyncCallback callback, object state)
            => AbandonedRead.Observe(base.BeginRead(buffer, offset, count, callback, state));

        public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken ct)
        {
            if (_prefixPos < _prefix.Length)
            {
                int n = Math.Min(count, _prefix.Length - _prefixPos);
                Buffer.BlockCopy(_prefix, _prefixPos, buffer, offset, n);
                _prefixPos += n;
                return n;
            }
            return await _inner.ReadAsync(buffer, offset, count, ct).ConfigureAwait(false);
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (_prefixPos < _prefix.Length)
            {
                int n = Math.Min(count, _prefix.Length - _prefixPos);
                Buffer.BlockCopy(_prefix, _prefixPos, buffer, offset, n);
                _prefixPos += n;
                return n;
            }
            return _inner.Read(buffer, offset, count);
        }

        protected override void Dispose(bool disposing) { if (disposing) _inner.Dispose(); base.Dispose(disposing); }

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override long Seek(long o, SeekOrigin r) => throw new NotSupportedException();
        public override void SetLength(long v) => throw new NotSupportedException();
        public override void Write(byte[] b, int o, int c) => throw new NotSupportedException();
    }

    // ────────────────────────────────────────────────────────────────────────
    // Reads at most N bytes from an inner stream (Content-Length framing).
    // ────────────────────────────────────────────────────────────────────────
    internal sealed class LengthLimitedStream : Stream
    {
        private readonly Stream _inner;
        private long _remaining;
        public LengthLimitedStream(Stream inner, long length) { _inner = inner; _remaining = length; }

        public override IAsyncResult BeginRead(byte[] buffer, int offset, int count, AsyncCallback callback, object state)
            => AbandonedRead.Observe(base.BeginRead(buffer, offset, count, callback, state));

        public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken ct)
        {
            if (_remaining <= 0) return 0;
            int want = (int)Math.Min(count, _remaining);
            int n = await _inner.ReadAsync(buffer, offset, want, ct).ConfigureAwait(false);
            _remaining -= n;
            return n;
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (_remaining <= 0) return 0;
            int want = (int)Math.Min(count, _remaining);
            int n = _inner.Read(buffer, offset, want);
            _remaining -= n;
            return n;
        }

        protected override void Dispose(bool disposing) { if (disposing) _inner.Dispose(); base.Dispose(disposing); }

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override long Seek(long o, SeekOrigin r) => throw new NotSupportedException();
        public override void SetLength(long v) => throw new NotSupportedException();
        public override void Write(byte[] b, int o, int c) => throw new NotSupportedException();
    }

    // ────────────────────────────────────────────────────────────────────────
    // De-frames HTTP/1.1 "Transfer-Encoding: chunked" on the fly (streaming).
    // ────────────────────────────────────────────────────────────────────────
    internal sealed class ChunkedReadStream : Stream
    {
        private readonly Stream _inner;
        private long _chunkRemaining;   // bytes left in the current chunk
        private bool _done;
        public ChunkedReadStream(Stream inner) { _inner = inner; }

        public override IAsyncResult BeginRead(byte[] buffer, int offset, int count, AsyncCallback callback, object state)
            => AbandonedRead.Observe(base.BeginRead(buffer, offset, count, callback, state));

        public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken ct)
        {
            if (_done) return 0;
            if (_chunkRemaining == 0)
            {
                string sizeLine = await ReadLineAsync(ct).ConfigureAwait(false);
                if (sizeLine == null) { _done = true; return 0; }
                int semi = sizeLine.IndexOf(';');           // strip chunk extensions
                if (semi >= 0) sizeLine = sizeLine.Substring(0, semi);
                if (!long.TryParse(sizeLine.Trim(), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out long size))
                    throw new IOException($"Invalid chunk size: '{sizeLine}'.");
                if (size == 0) { await DrainTrailersAsync(ct).ConfigureAwait(false); _done = true; return 0; }
                _chunkRemaining = size;
            }

            int want = (int)Math.Min(count, _chunkRemaining);
            int n = await _inner.ReadAsync(buffer, offset, want, ct).ConfigureAwait(false);
            if (n == 0) { _done = true; return 0; }
            _chunkRemaining -= n;
            if (_chunkRemaining == 0) await ReadCrlfAsync(ct).ConfigureAwait(false); // trailing CRLF after chunk data
            return n;
        }

        public override int Read(byte[] buffer, int offset, int count)
            => ReadAsync(buffer, offset, count, CancellationToken.None).GetAwaiter().GetResult();

        private async Task DrainTrailersAsync(CancellationToken ct)
        {
            // After the terminating 0-chunk, consume optional trailer headers up to the final blank line.
            while (true) { string line = await ReadLineAsync(ct).ConfigureAwait(false); if (string.IsNullOrEmpty(line)) break; }
        }

        private async Task ReadCrlfAsync(CancellationToken ct)
        {
            var b = new byte[1];
            // consume up to CR then LF
            while (await _inner.ReadAsync(b, 0, 1, ct).ConfigureAwait(false) == 1 && b[0] != (byte)'\n') { }
        }

        private async Task<string> ReadLineAsync(CancellationToken ct)
        {
            var sb = new StringBuilder(16);
            var b = new byte[1];
            while (true)
            {
                int n = await _inner.ReadAsync(b, 0, 1, ct).ConfigureAwait(false);
                if (n == 0) return sb.Length == 0 ? null : sb.ToString();
                if (b[0] == (byte)'\n') break;
                if (b[0] != (byte)'\r') sb.Append((char)b[0]);
            }
            return sb.ToString();
        }

        protected override void Dispose(bool disposing) { if (disposing) _inner.Dispose(); base.Dispose(disposing); }

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override long Seek(long o, SeekOrigin r) => throw new NotSupportedException();
        public override void SetLength(long v) => throw new NotSupportedException();
        public override void Write(byte[] b, int o, int c) => throw new NotSupportedException();
    }

    // ────────────────────────────────────────────────────────────────────────
    // Wraps an SslStream so disposing it also disposes the TcpClient (socket).
    // ────────────────────────────────────────────────────────────────────────
    internal sealed class OwningStream : Stream
    {
        private readonly Stream _ssl;
        private readonly TcpClient _tcp;
        public OwningStream(Stream ssl, TcpClient tcp) { _ssl = ssl; _tcp = tcp; }

        public string RemoteDescription
        {
            get { try { return _tcp.Client?.RemoteEndPoint?.ToString(); } catch { return null; } }
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken ct)
            => _ssl.ReadAsync(buffer, offset, count, ct);
        public override int Read(byte[] buffer, int offset, int count) => _ssl.Read(buffer, offset, count);
        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken ct)
            => _ssl.WriteAsync(buffer, offset, count, ct);
        public override void Write(byte[] buffer, int offset, int count) => _ssl.Write(buffer, offset, count);
        public override Task FlushAsync(CancellationToken ct) => _ssl.FlushAsync(ct);
        public override void Flush() => _ssl.Flush();

        protected override void Dispose(bool disposing)
        {
            if (disposing) { try { _ssl.Dispose(); } catch { /* Dispose must not throw. A stream that fails to close is already unusable, and there is no logger reachable from here. */ } try { _tcp.Close(); } catch { /* As above - the socket is being abandoned either way. */ } }
            base.Dispose(disposing);
        }

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override long Seek(long o, SeekOrigin r) => throw new NotSupportedException();
        public override void SetLength(long v) => throw new NotSupportedException();
    }
}
