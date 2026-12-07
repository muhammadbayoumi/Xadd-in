using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using mbiXaddin.Core;
using mbiXaddin.Core.Logging;
using mbiXaddin.Core.Network;
using mbiXaddin.Infrastructure.UI;

namespace mbiXaddin.Infrastructure.Network
{
    // ════════════════════════════════════════════════════════════════════════════
    // PHASE 1 CHANGES (Decisions 3-A1 + 11-A):
    //
    // 3-A1 ─ CancellationToken ct = default added to every async method.
    //        Token is propagated into SendAsync, stream reads, and retry delays.
    //        Existing call sites work unchanged because of the default value.
    //
    // 11-A ─ bool bypassCache = true added (default preserves current behavior).
    //        Callers that want CDN/proxy caching to work (e.g. static icons)
    //        pass bypassCache: false. Cache-busting reduced from {cb,sid} to {cb}
    //        only (sid was decorative — ticks alone already ensure uniqueness).
    // ════════════════════════════════════════════════════════════════════════════

    public interface IHttpClientService
    {
        /// <param name="quiet">
        /// A failure is logged as a warning instead of an error and starts no deep diagnostic. For the checks a failed
        /// setup runs every few minutes (#194 item 2): every error reaches telemetry, which takes 50 a session.
        /// </param>
        Task<ApiResponse> GetAsync(
            string url,
            IStatusScope scope = null,
            bool bypassCache = true,
            CancellationToken ct = default,
            TimeSpan? timeout = null,
            bool quiet = false);

        Task<ApiResponse> PostAsync(
            string url,
            string jsonPayload,
            IStatusScope scope = null,
            CancellationToken ct = default);

        Task<string> DownloadStringAsync(
            string url,
            IStatusScope scope = null,
            bool bypassCache = true,
            CancellationToken ct = default);

        Task<ApiBytesResponse> GetBytesAsync(
            string url,
            bool bypassCache = true,
            CancellationToken ct = default);

        /// <summary>
        /// Streams a URL's response body straight to a file on disk WITHOUT buffering the
        /// whole payload in memory. Use for large downloads (e.g. update packages, cached
        /// sheets) to avoid OutOfMemoryException on 32-bit Office. The caller decides the
        /// destination path; on failure the partial file is removed.
        /// </summary>
        Task<ApiResponse> DownloadToFileAsync(
            string url,
            string destinationPath,
            IStatusScope scope = null,
            bool bypassCache = true,
            CancellationToken ct = default);

        /// <summary>
        /// Drops idle pooled keep-alive connections to the known endpoints so the NEXT request
        /// re-resolves DNS and establishes a fresh connection. Called when the OS reports a network
        /// change, to recover immediately from a stale connection (the root cause of the
        /// "works only after a restart" connectivity bug) instead of waiting for the lease to expire.
        /// </summary>
        void DropPooledConnections();

        /// <summary>
        /// One-shot startup diagnostic (no polling, no behavior change): logs IPv4-vs-IPv6 TCP+TLS
        /// reachability per critical host, to pinpoint exactly where IPv6 breaks. Diagnostic builds only.
        /// </summary>
        Task RunStartupConnectivitySelfTestAsync();
    }
    public sealed class ApiResponse
    {
        public bool Success { get; }
        public string Data { get; }
        public string ErrorMessage { get; }
        public int StatusCode { get; }

        private ApiResponse(bool success, string data, string error, int code)
        {
            Success = success;
            Data = data ?? string.Empty;
            ErrorMessage = error;
            StatusCode = code;
        }

        public static ApiResponse Ok(string data, int code = 200) => new ApiResponse(true, data, null, code);
        public static ApiResponse Fail(string msg, int code = 0) => new ApiResponse(false, null, msg, code);
    }

    public sealed class ApiBytesResponse
    {
        public bool Success { get; }
        public byte[] Data { get; }
        public string ErrorMessage { get; }
        public int StatusCode { get; }

        private ApiBytesResponse(bool success, byte[] data, string error, int code)
        {
            Success = success;
            Data = data;
            ErrorMessage = error;
            StatusCode = code;
        }

        public static ApiBytesResponse Ok(byte[] data, int code = 200) => new ApiBytesResponse(true, data, null, code);
        public static ApiBytesResponse Fail(string msg, int code = 0) => new ApiBytesResponse(false, null, msg, code);
    }

    public sealed class HttpClientService : IHttpClientService, IRemoteTextFetcher
    {
        private const string SourceName = "HttpClientService";

        // Feature flag (mirrors LogMode's switch): route DIRECT connections through the Happy-Eyeballs
        // handler (races IPv4/IPv6 to first-completed TLS). Flip to false to fall back entirely to the
        // stock HttpClientHandler if a regression ever appears.
        private const bool EnableHappyEyeballs = true;

        // The HE handler is built in the static ctor (no logger yet); the instance ctor wires this hook so
        // the handler's per-connection decisions (which family won, how fast) land in the file log
        // (Developer mode) — the concrete evidence that a black-holed family is being raced past.
        internal static Action<string> HandlerLog;

        // The one patience number for a request (issue #194, item 1). The server must start answering
        // within it (HttpClient.Timeout - every call reads with ResponseHeadersRead, so on .NET Framework the
        // client's timeout ends at the headers), and no body may go this long without a byte (the byte
        // meter's no-data limit, TransferMeter.cs). A slow body that keeps moving is never cut, however long
        // it takes: decision 3 on #30 makes a download fail "when progress stops", not when it is slow.
        private const int NoDataSeconds = 60;
        private static readonly TimeSpan NoDataLimit = TimeSpan.FromSeconds(NoDataSeconds);
        private static readonly string NoDataTimeoutMessage =
            $"TIMEOUT ERROR: the server sent nothing for {NoDataSeconds}s. Possible Proxy or Firewall block.";

        private static readonly HttpClient _client;
        private readonly ILoggerService _logger;
        // ODC: every request outcome is reported here so connectivity is derived from real traffic
        // instead of a brittle synthetic DNS probe. May be null in tests / very early construction.
        private readonly ConnectivityLedger _ledger;
        // N3-A: Random is not thread-safe; parallel downloads call it concurrently. A per-thread
        // instance (seeded per thread) keeps jitter correct without a lock.
        [ThreadStatic] private static Random _jitter;
        private static Random Jitter =>
            _jitter ?? (_jitter = new Random(unchecked(Environment.TickCount * 31 + Thread.CurrentThread.ManagedThreadId)));

        static HttpClientService()
        {
            try
            {
                // 1. Modern security protocols + connection setup.
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | (SecurityProtocolType)12288;
                ServicePointManager.Expect100Continue = true;
                ServicePointManager.DefaultConnectionLimit = 50; // raise the limit for parallel sync
                ServicePointManager.DnsRefreshTimeout = 60000; // refresh DNS every minute

                // Recycle pooled keep-alive connections at least once a minute so a DNS/route change
                // is picked up WITHOUT a process restart. DnsRefreshTimeout alone is NOT enough: it
                // only affects NEW connections, while an established keep-alive connection is otherwise
                // reused indefinitely toward a now-dead path — the classic singleton-HttpClient
                // staleness that left this add-in offline until the machine was restarted.
                // 60s connection lease on each endpoint so a DNS/route change is picked up without a
                // restart. No IPv4 forcing: the self-tests proved this network's IPv6 is only INTERMITTENT
                // (Google healthy; the Fastly range recovered on its own), and P1 (short timeout) + P2
                // (verdict from Google only) handle any stall — see ConfigureEndpoint remarks.
                ConfigureEndpoint(Endpoints.LicenseApiUri);     // script.google.com
                ConfigureEndpoint(Endpoints.VersionCheckUri);   // raw.githubusercontent.com
                ConfigureEndpoint(Endpoints.SysDefinitionsUri); // docs.google.com

                // The stock handler stays as the PROXIED-request fallback (it handles proxy CONNECT
                // tunneling, decompression and redirects natively) and as the whole-client fallback when
                // Happy Eyeballs is disabled.
                var stock = new HttpClientHandler
                {
                    AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
                    UseProxy = true,
                    Proxy = WebRequest.GetSystemWebProxy(),
                    DefaultProxyCredentials = CredentialCache.DefaultNetworkCredentials,
                    AllowAutoRedirect = true,
                    SslProtocols = SslProtocols.Tls12 | (SslProtocols)12288
                };

                // Happy Eyeballs (RFC 8305) for DIRECT connections: races IPv4/IPv6 to first-completed TLS,
                // so an intermittently black-holed family never stalls the request (root fix for the
                // 2026-07-09 Google-IPv6 TLS stalls) — no PreferIPv4 bind-delegate, no first-chance noise.
                // Proxied requests fall through to the stock handler (proxy tunneling is not reimplemented).
                HttpMessageHandler inner = EnableHappyEyeballs
                    ? new ProxyAwareRouter(direct: new HappyEyeballsHandler(log: m => HandlerLog?.Invoke(m)), proxied: stock)
                    : (HttpMessageHandler)stock;

                // The byte meter goes in front of everything, so it sees every body whichever handler
                // fetched it and however the caller reads it. The first-run setup watchdog reads it to tell
                // a slow download from a stalled one (issue #30, ruling 6B; TransferMeter.cs), and it ends a
                // body that sends nothing for NoDataLimit.
                _client = new HttpClient(new TransferCountingHandler(TransferMeter.Shared, inner, NoDataLimit))
                {
                    Timeout = NoDataLimit
                };

                // NOTE: default CacheControl headers kept permissive-only here.
                // Per-request CacheControl is set inside CreateRequest(...) based on bypassCache.
                _client.DefaultRequestHeaders.Add("MBI-Request-Id", Guid.NewGuid().ToString("N"));
                var productValue = new ProductInfoHeaderValue(Identity.StorageKey, Identity.Version);
                _client.DefaultRequestHeaders.UserAgent.Add(productValue);
                _client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            }
            catch (Exception ex)
            {
                // Static ctor: no logger available yet; Debug.WriteLine instead of bare catch (Decision 6-A).
                System.Diagnostics.Debug.WriteLine($"[HttpClientService] static init failed: {ex.Message}");
            }
        }

        public HttpClientService(ILoggerService logger, ConnectivityLedger ledger)
        {
            _logger = logger;
            _ledger = ledger;
            // Route the (static) Happy-Eyeballs handler's diagnostics into the file log now that a logger
            // exists. Debug level → recorded only in Developer builds; silent in the public build.
            HandlerLog = m => logger?.LogDebug(m, "HappyEyeballs");
        }

        /// <summary>
        /// Routes each request to Happy Eyeballs (direct connections) or the stock HttpClientHandler
        /// (when a system proxy is configured for the target — proxy CONNECT tunneling is not
        /// reimplemented in the Happy-Eyeballs path). Detects the proxy once at construction.
        /// </summary>
        private sealed class ProxyAwareRouter : HttpMessageHandler
        {
            private readonly HttpMessageInvoker _direct;
            private readonly HttpMessageInvoker _proxied;
            private readonly IWebProxy _proxy;

            public ProxyAwareRouter(HttpMessageHandler direct, HttpMessageHandler proxied)
            {
                _direct = new HttpMessageInvoker(direct, disposeHandler: true);
                _proxied = new HttpMessageInvoker(proxied, disposeHandler: true);
                try { _proxy = WebRequest.GetSystemWebProxy(); } catch { _proxy = null; }
            }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
                => (IsProxied(request.RequestUri) ? _proxied : _direct).SendAsync(request, ct);

            private bool IsProxied(Uri uri)
            {
                if (_proxy == null || uri == null) return false;
                try
                {
                    if (_proxy.IsBypassed(uri)) return false;
                    Uri p = _proxy.GetProxy(uri);
                    return p != null && p != uri;
                }
                catch { return false; }
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing) { _direct.Dispose(); _proxied.Dispose(); }
                base.Dispose(disposing);
            }
        }

        /// <summary>
        /// Configures an endpoint's ServicePoint with a 60s connection lease, so a DNS/route change is
        /// picked up WITHOUT a process restart (DnsRefreshTimeout alone only affects NEW connections,
        /// while an established keep-alive socket would otherwise be reused toward a now-dead path).
        /// </summary>
        /// <remarks>
        /// NO IPv4 forcing (removed 2026-06-28). An earlier build pinned IPv4 via a BindIPEndPointDelegate
        /// to dodge a black-holed IPv6 path, but the startup self-tests proved this network's IPv6 is
        /// merely INTERMITTENT (Google healthy throughout; even the Fastly range that stalled on 06-27
        /// later connected in ~100ms), and forcing didn't reliably help GitHub anyway (it failed over IPv4
        /// too). The forcing's purpose — stopping a 60s stall from flipping the add-in Offline — is now
        /// served properly by the short per-request timeout (probe 8s) and by deriving the verdict only
        /// from the depended-on Google backend, so the band-aid (and its first-chance-exception noise) is
        /// gone. <see cref="RunStartupConnectivitySelfTestAsync"/> stays as the monitor if IPv6 regresses.
        /// </remarks>
        private static void ConfigureEndpoint(Uri uri)
        {
            try
            {
                ServicePointManager.FindServicePoint(uri).ConnectionLeaseTimeout = 60000;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[HttpClientService] endpoint setup failed for {uri?.Host}: {ex.Message}");
            }
        }

        /// <inheritdoc/>
        public void DropPooledConnections()
        {
            // CloseConnectionGroup(string.Empty) closes the default (unnamed) connection group's
            // sockets for that ServicePoint, forcing fresh DNS + TCP on the next request.
            foreach (var uri in new[] { Endpoints.LicenseApiUri, Endpoints.VersionCheckUri, Endpoints.SysDefinitionsUri })
            {
                try { ServicePointManager.FindServicePoint(uri).CloseConnectionGroup(string.Empty); }
                catch (Exception ex)
                {
                    _logger?.LogDebug($"DropPooledConnections({uri?.Host}) skipped: {ex.Message}", SourceName);
                }
            }
        }

        public Task<ApiResponse> GetAsync(
            string url, IStatusScope scope = null, bool bypassCache = true, CancellationToken ct = default, TimeSpan? timeout = null,
            bool quiet = false)
            => ExecuteAsync(HttpMethod.Get, url, null, scope, bypassCache, ct, timeout, quiet);

        public Task<ApiResponse> PostAsync(
            string url, string payload, IStatusScope scope = null, CancellationToken ct = default)
            // POST: caching irrelevant; always bypassCache:true (no-op for POST anyway).
            => ExecuteAsync(HttpMethod.Post, url, payload, scope, bypassCache: true, ct: ct, timeout: null, quiet: false);

        public async Task<string> DownloadStringAsync(
            string url, IStatusScope scope = null, bool bypassCache = true, CancellationToken ct = default)
        {
            var resp = await GetAsync(url, scope, bypassCache, ct).ConfigureAwait(false);
            if (!resp.Success) throw new HttpRequestException(resp.ErrorMessage);
            return resp.Data;
        }

        // Core-facing narrow fetch (ISP, IRemoteTextFetcher): Core depends only on this, never the full
        // IHttpClientService (which carries the UI IStatusScope + Api*Response types). Forwards to the full
        // method with no status scope and cache-busting on.
        Task<string> IRemoteTextFetcher.DownloadStringAsync(string url, CancellationToken ct)
            => DownloadStringAsync(url, scope: null, bypassCache: true, ct: ct);

        public async Task<ApiBytesResponse> GetBytesAsync(
            string url, bool bypassCache = true, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(url)) return ApiBytesResponse.Fail("Empty URL");

            if (bypassCache)
                url = AppendCacheBuster(url);

            LogProxyDiagnostic(url);
            for (int i = 1; i <= MaxRetries; i++)
            {
                ct.ThrowIfCancellationRequested();

                try
                {
                    int busyStatus;

                    // ResponseHeadersRead, never ResponseContentRead: buffering inside SendAsync puts the whole
                    // body under HttpClient.Timeout, and on the proxied path that cut an icon still arriving
                    // at 60s (issue #194, item 1). The body is read in a loop instead, where the no-data
                    // limit applies and ct ends a pending read.
                    using (var request = CreateRequest(HttpMethod.Get, url, payload: null, bypassCache: bypassCache))
                    using (var response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false))
                    {
                        // ODC: a response (any status, even 4xx/5xx) means the server was REACHED.
                        ReportReachableIfCritical(url);

                        if (response.IsSuccessStatusCode)
                        {
                            byte[] data;
                            using (var body = await ReadBodyAsync(response.Content, scope: null, ct: ct).ConfigureAwait(false))
                                data = body.ToArray();
                            return ApiBytesResponse.Ok(data, (int)response.StatusCode);
                        }

                        if (!IsRetryable(response.StatusCode) || i == MaxRetries)
                            return ApiBytesResponse.Fail($"Server Error ({response.StatusCode})", (int)response.StatusCode);

                        busyStatus = (int)response.StatusCode;
                    }

                    await BackOffAsync(i, busyStatus, url, scope: null, ct: ct).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    // 1. Occurs if the operation was manually canceled by the system or user
                    _logger?.LogWarning($"[CANCELLED] Bytes download was cancelled by the system/user. [{url}]");
                    throw;
                }
                catch (OperationCanceledException ex) when (!ct.IsCancellationRequested)
                {
                    // 2. No answer, or a body gone silent, for NoDataLimit. Often a proxy/firewall block in corporate networks.
                    _logger?.LogError($"[{NoDataTimeoutMessage}] URL: {url}", ex, SourceName);
                    await ReportTransportFailureAsync(url).ConfigureAwait(false);
                    return ApiBytesResponse.Fail($"Connection Timeout: {NoDataTimeoutMessage}");
                }
                catch (Exception ex)
                {
                    // 3. General network errors
                    string fullError = FormatError(ex);

                    if (i < MaxRetries && IsExceptionRetryable(ex))
                    {
                        int delay = ComputeRetryDelay(i);
                        _logger?.LogWarning($"Retry {i}/{MaxRetries} for bytes download: {url}. Reason: {fullError}");
                        await Task.Delay(delay, ct).ConfigureAwait(false);
                        continue;
                    }

                    _logger?.LogError($"Bytes Download Final Failure [{url}]", ex, SourceName);
                    await ReportTransportFailureAsync(url).ConfigureAwait(false);
                    return ApiBytesResponse.Fail($"Connection Failed: {fullError}");
                }
            }
            return ApiBytesResponse.Fail("Max retries reached");
        }

        public async Task<ApiResponse> DownloadToFileAsync(
    string url, string destinationPath, IStatusScope scope = null,
    bool bypassCache = true, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(url)) return ApiResponse.Fail("Empty URL");
            if (string.IsNullOrWhiteSpace(destinationPath)) return ApiResponse.Fail("Empty destination path");

            if (bypassCache) url = AppendCacheBuster(url);

            LogProxyDiagnostic(url);
            for (int i = 1; i <= MaxRetries; i++)
            {
                ct.ThrowIfCancellationRequested();

                try
                {
                    int busyStatus;

                    // ResponseHeadersRead → we start streaming the body before it is fully
                    // received, so the payload is written to disk chunk-by-chunk and never
                    // held in memory in its entirety.
                    using (var request = CreateRequest(HttpMethod.Get, url, payload: null, bypassCache: bypassCache))
                    using (var response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false))
                    {
                        // ODC: a response (any status, even 4xx/5xx) means the server was REACHED.
                        ReportReachableIfCritical(url);

                        if (response.IsSuccessStatusCode)
                        {
                            long written = await StreamToFileAsync(response.Content, destinationPath, scope, ct).ConfigureAwait(false);
                            _logger?.LogInfo($"Streamed {written / 1048576.0:F2} MB to disk.", SourceName);
                            return ApiResponse.Ok(string.Empty, (int)response.StatusCode);
                        }

                        if (!IsRetryable(response.StatusCode) || i == MaxRetries)
                            return ApiResponse.Fail($"Server Error ({response.StatusCode})", (int)response.StatusCode);

                        busyStatus = (int)response.StatusCode;
                    }

                    await BackOffAsync(i, busyStatus, url, scope, ct).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    TryDeletePartialFile(destinationPath);
                    _logger?.LogWarning($"[CANCELLED] File download was cancelled by the system/user. [{url}]");
                    throw;
                }
                catch (OperationCanceledException ex) when (!ct.IsCancellationRequested)
                {
                    TryDeletePartialFile(destinationPath);
                    _logger?.LogError($"[{NoDataTimeoutMessage}] URL: {url}", ex, SourceName);
                    await ReportTransportFailureAsync(url).ConfigureAwait(false);
                    return ApiResponse.Fail($"Connection Timeout: {NoDataTimeoutMessage}");
                }
                catch (Exception ex)
                {
                    // Remove the partial file before a retry or final return so a failed
                    // download never leaves a truncated artifact behind.
                    TryDeletePartialFile(destinationPath);
                    string fullError = FormatError(ex);

                    if (i < MaxRetries && IsExceptionRetryable(ex))
                    {
                        int delay = ComputeRetryDelay(i);
                        _logger?.LogWarning($"Retry {i}/{MaxRetries} for file download: {url}. Reason: {fullError}");
                        scope?.Update($"Connection weak. Retrying in {delay / 1000}s...");
                        await Task.Delay(delay, ct).ConfigureAwait(false);
                        continue;
                    }

                    _logger?.LogError($"File Download Final Failure [{url}]", ex, SourceName);
                    await ReportTransportFailureAsync(url).ConfigureAwait(false);
                    return ApiResponse.Fail($"Connection Failed: {fullError}");
                }
            }
            return ApiResponse.Fail("Max retries reached");
        }


        private async Task<ApiResponse> ExecuteAsync(
            HttpMethod method, string url, string payload, IStatusScope scope, bool bypassCache,
            CancellationToken ct, TimeSpan? timeout, bool quiet)
        {
            if (string.IsNullOrWhiteSpace(url)) return ApiResponse.Fail("Empty URL");

            if (method == HttpMethod.Get && bypassCache)
                url = AppendCacheBuster(url);

            LogProxyDiagnostic(url);

            // Per-request timeout: a connectivity probe / version-check must fail FAST instead of
            // inheriting the shared 60s HttpClient.Timeout — a single cold-start stall otherwise hangs
            // the full minute and flips the whole add-in Offline (see the 2026-06-28 cold-start race).
            // A LINKED CTS still honors the caller's ct; when ONLY this timeout fires the caller's ct
            // stays un-cancelled, so the catch routes it to the timeout (transport-failure) branch, not
            // the "caller cancelled → rethrow" branch. Task.Delay backoff stays on the caller's ct so a
            // retry wait isn't aborted mid-flight; the next SendAsync on opToken then fails fast.
            CancellationTokenSource timeoutCts = null;
            CancellationToken opToken = ct;
            if (timeout.HasValue)
            {
                timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                timeoutCts.CancelAfter(timeout.Value);
                opToken = timeoutCts.Token;
            }

            try
            {
                for (int i = 1; i <= MaxRetries; i++)
                {
                    ct.ThrowIfCancellationRequested();

                    try
                    {
                        int busyStatus;

                        using (var request = CreateRequest(method, url, payload, bypassCache))
                        using (var response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, opToken).ConfigureAwait(false))
                        {
                            // ODC: a response (any status, even 4xx/5xx) means the server was REACHED.
                            ReportReachableIfCritical(url);

                            if (response.IsSuccessStatusCode)
                            {
                                string data = await ReadStreamAsync(response.Content, scope, opToken).ConfigureAwait(false);
                                return ApiResponse.Ok(data, (int)response.StatusCode);
                            }

                            if (!IsRetryable(response.StatusCode) || i == MaxRetries)
                            {
                                // NOTE: ReadAsStringAsync has no CT overload on .NET FW 4.8, so ct cannot end this
                                // read; the byte meter's no-data limit still does if the server goes silent.
                                string err = await response.Content.ReadAsStringAsync().ConfigureAwait(false);

                                // The body is DIAGNOSTIC material and goes to the log; the caller gets a
                                // summary safe to show. This message can reach a dialog (LicenseService
                                // renders it verbatim), and an unpublished Google Apps Script answers 404
                                // with a full HTML page — which is how a wall of markup ended up in the
                                // License Security box.
                                _logger?.LogWarning(
                                    $"[HTTP {(int)response.StatusCode}] {url} returned a non-success body " +
                                    $"({(err == null ? 0 : err.Length)} chars): " +
                                    ApiErrorMessage.Clip(err, ApiErrorMessage.LogChars),
                                    SourceName);

                                return ApiResponse.Fail(
                                    $"Server Error ({response.StatusCode}){ApiErrorMessage.Describe(err)}",
                                    (int)response.StatusCode);
                            }

                            busyStatus = (int)response.StatusCode;
                        }

                        // opToken, NOT ct — deliberately the opposite of the exception path below, and the
                        // reason is worth spelling out because the obvious choice is wrong here.
                        //
                        // A caller that passed a timeout gave this request a BUDGET, and a backoff has to
                        // be spent inside it. NetworkMonitor's secondary probe is the case that proves it:
                        // it allows raw.githubusercontent.com 5 seconds, and that is precisely the host
                        // that answers 503 under load. Waiting ~2s then ~4s on the caller's ct would
                        // stretch a 5s budget to ~11s, and since the probe awaits BOTH endpoints that
                        // drags the whole probe past the boot's 10s gate — so a fix for a transient 503
                        // would itself have flipped the add-in offline on one. On opToken the wait is cut
                        // short, the loop exits, and the caller gets its answer within the budget it set.
                        await BackOffAsync(i, busyStatus, url, scope, opToken).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException) when (ct.IsCancellationRequested)
                    {
                        // 1. Occurs if the operation was manually canceled by the system or user
                        _logger?.LogWarning($"[CANCELLED] Request was cancelled by the system/user. [{url}]");
                        throw;
                    }
                    catch (OperationCanceledException ex) when (!ct.IsCancellationRequested)
                    {
                        // 2. Timed out — the short per-request timeout OR the shared no-data limit.
                        //    Often a proxy/firewall block on corporate networks, or a cold-start stall.
                        string timeoutMsg = timeoutCts != null && timeoutCts.IsCancellationRequested
                            ? $"TIMEOUT ERROR: no response within {(int)timeout.Value.TotalSeconds}s. Possible Proxy or Firewall block."
                            : NoDataTimeoutMessage;

                        LogRequestFailure(quiet, $"[{timeoutMsg}] URL: {url}", ex);
                        await ReportTransportFailureAsync(url, diagnose: !quiet).ConfigureAwait(false);
                        return ApiResponse.Fail($"Connection Timeout: {timeoutMsg}");
                    }
                    catch (Exception ex)
                    {
                        // 3. General network errors
                        string fullError = FormatError(ex);

                        if (i < MaxRetries && IsExceptionRetryable(ex))
                        {
                            int delay = ComputeRetryDelay(i);
                            _logger?.LogWarning($"Retry {i}/{MaxRetries} for {url}. Reason: {fullError}");
                            scope?.Update($"Connection weak. Retrying in {delay / 1000}s...");
                            await Task.Delay(delay, ct).ConfigureAwait(false);
                            continue;
                        }

                        LogRequestFailure(quiet, $"HTTP Request Final Failure [{url}]", ex);
                        await ReportTransportFailureAsync(url, diagnose: !quiet).ConfigureAwait(false);
                        return ApiResponse.Fail($"Connection Failed: {fullError}");
                    }
                }
                return ApiResponse.Fail("Max retries reached");
            }
            finally
            {
                timeoutCts?.Dispose();
            }
        }

        /// <summary>
        /// A failed request is an error, and every error reaches telemetry - except a quiet request's (#194 item 2). A
        /// failed setup checks the connection every few minutes, and through a long outage its failures would use up the
        /// 50 reports a session allows, so later real errors would never reach us.
        /// </summary>
        private void LogRequestFailure(bool quiet, string message, Exception ex)
        {
            if (quiet) _logger?.LogWarning($"{message} — {ex.GetType().Name}: {ex.Message}", SourceName);
            else _logger?.LogError(message, ex, SourceName);
        }

        // ════════════════════════════════════════════════════════════
        // SHARED HELPERS (DRY — used by both GetBytesAsync and ExecuteAsync)
        // ════════════════════════════════════════════════════════════

        private const int MaxRetries = 3;
        private const int PreSizeCapBytes = 100 * 1024 * 1024;  // 100 MB cap for pre-sizing

        /// <summary>
        /// Appends a cache-busting query parameter to prevent CDN/proxy caching.
        /// Uses ticks only — the previous 'sid' GUID fragment was decorative
        /// (ticks alone guarantee uniqueness to 100ns resolution).
        /// </summary>
        private static string AppendCacheBuster(string url)
        {
            string separator = url.Contains("?") ? "&" : "?";
            return $"{url}{separator}cb={DateTime.UtcNow.Ticks}";
        }

        /// <summary>
        /// Creates an HttpRequestMessage. When bypassCache is true, aggressive
        /// no-cache headers are attached; when false, the request is cacheable
        /// (no-cache headers omitted) so upstream CDN/proxy caches can serve it.
        /// </summary>
        private static HttpRequestMessage CreateRequest(HttpMethod method, string url, string payload, bool bypassCache)
        {
            var request = new HttpRequestMessage(method, url);

            if (bypassCache)
            {
                request.Headers.CacheControl = new CacheControlHeaderValue { NoCache = true, NoStore = true };
                request.Headers.Add("Pragma", "no-cache");
                request.Headers.IfModifiedSince = new DateTimeOffset(new DateTime(2000, 1, 1));
            }
            // else: no cache headers — let CDN/proxy cache according to server Cache-Control/ETag.

            if (!string.IsNullOrEmpty(payload))
                request.Content = new StringContent(payload, Encoding.UTF8, "application/json");

            return request;
        }

        private void LogProxyDiagnostic(string url)
        {
            try
            {
                // Try to read the Windows proxy settings for the given URL.
                var systemProxy = WebRequest.GetSystemWebProxy();
                Uri targetUri = new Uri(url);
                Uri proxyUri = systemProxy.GetProxy(targetUri);

                // If the resolved proxy differs from the target, a proxy is in use.
                if (proxyUri != null && proxyUri != targetUri)
                {
                    _logger?.LogDebug($"[Proxy Diagnostic] SUCCESS: System proxy resolved -> {proxyUri} for {targetUri.Host}", SourceName);
                }
                else
                {
                    _logger?.LogDebug($"[Proxy Diagnostic] SUCCESS: Direct connection (No Proxy) resolved for {targetUri.Host}", SourceName);
                }
            }
            catch (Exception ex)
            {
                // Windows failed to resolve the proxy (e.g. a hung WPAD lookup).
                _logger?.LogError($"[Proxy Diagnostic] FAILED: Could not resolve system proxy settings for {url}", ex, SourceName);
            }
        }

        /// <summary>
        /// Exponential backoff with jitter: 2^attempt seconds ± 500ms random.
        /// </summary>
        private static int ComputeRetryDelay(int attempt)
        {
            return (int)Math.Pow(2, attempt) * 1000 + Jitter.Next(0, 500);
        }

        /// <summary>
        /// Waits before re-sending, after the SERVER itself asked us to come back later — 408, 429, or
        /// any 5xx.
        /// <para>
        /// This path used to have no wait whatsoever. The status check fell straight through to the next
        /// loop iteration, so all three attempts fired within milliseconds, asked the SAME overloaded
        /// node the same question, and burned the entire retry budget inside a second. A
        /// raw.githubusercontent.com "Backend.max_conn reached" 503 — which clears on its own in a
        /// moment — reached the user as a red error dialog instead. Only the EXCEPTION path backed off,
        /// which is precisely the case where the server never answered at all.
        /// </para>
        /// <para>
        /// Same schedule as that path (<see cref="ComputeRetryDelay"/>): ~2s then ~4s, plus jitter so a
        /// fleet of clients that opened Excel together does not re-converge on the same instant and
        /// recreate the overload it is backing off from.
        /// </para>
        /// </summary>
        private async Task BackOffAsync(int attempt, int status, string url, IStatusScope scope, CancellationToken ct)
        {
            int delay = ComputeRetryDelay(attempt);
            _logger?.LogWarning(
                $"Retry {attempt}/{MaxRetries} for {url} after HTTP {status} — waiting {delay}ms.", SourceName);
            scope?.Update($"Server busy. Retrying in {delay / 1000}s...");
            await Task.Delay(delay, ct).ConfigureAwait(false);
        }

        /// <summary>
        /// Formats exception with inner exception root cause for consistent error messages.
        /// </summary>
        private static string FormatError(Exception ex)
        {
            return ex.InnerException != null
                ? $"{ex.Message} | Root Cause: {ex.InnerException.Message}"
                : ex.Message;
        }

        private async Task<string> ReadStreamAsync(HttpContent content, IStatusScope scope, CancellationToken ct)
        {
            using (var ms = await ReadBodyAsync(content, scope, ct).ConfigureAwait(false))
            {
                // GetBuffer() + Length avoids the full copy that ToArray() makes.
                // Safe here: MemoryStream is disposed by the using-block immediately after
                // this call, so no external code can hold a reference to the internal buffer.
                return Encoding.UTF8.GetString(ms.GetBuffer(), 0, (int)ms.Length);
            }
        }

        /// <summary>
        /// Reads a whole response body into memory in 8 KB reads. Each read goes through the byte meter's
        /// stream, so a body that goes silent fails at the no-data limit and ct ends a pending read.
        /// The caller disposes the returned stream.
        /// </summary>
        private async Task<MemoryStream> ReadBodyAsync(HttpContent content, IStatusScope scope, CancellationToken ct)
        {
            long? totalSize = content.Headers.ContentLength;

            // Pre-size MemoryStream if Content-Length is known — avoids O(log n) doubling
            // reallocations. For a 50MB TSV this saves ~6-7 buffer copies (GC pressure).
            // Capped at 100MB: any server advertising more falls back to default growth,
            // preventing a hostile Content-Length value from allocating gigabytes at once
            // (critical on 32-bit Office where address space is ~1.5GB).
            int initialCapacity = 0;
            if (totalSize.HasValue && totalSize.Value > 0 && totalSize.Value <= PreSizeCapBytes)
            {
                initialCapacity = (int)totalSize.Value;
                // From 1 MB only: GetBytesAsync reads every icon file through here, and a line per icon
                // reading "0.0 MB" would bury the log.
                if (initialCapacity >= 1024 * 1024)
                    _logger?.LogDebug(
                        $"Pre-sized response buffer: {initialCapacity / 1024d / 1024d:F1} MB",
                        SourceName);
            }

            var ms = initialCapacity > 0 ? new MemoryStream(initialCapacity) : new MemoryStream();
            using (var stream = await content.ReadAsStreamAsync().ConfigureAwait(false))
            {
                var buffer = new byte[8192];
                long totalRead = 0;
                int bytesRead;
                var lastUpdate = DateTime.MinValue;

                while ((bytesRead = await stream.ReadAsync(buffer, 0, buffer.Length, ct).ConfigureAwait(false)) > 0)
                {
                    await ms.WriteAsync(buffer, 0, bytesRead, ct).ConfigureAwait(false);
                    totalRead += bytesRead;

                    if (scope != null && (DateTime.Now - lastUpdate).TotalMilliseconds > 200)
                    {
                        if (totalSize.HasValue && totalSize.Value > 0)
                        {
                            int percent = (int)((totalRead * 100) / totalSize.Value);
                            scope.ReportProgress(percent, "Receiving data", $"{(totalRead / 1024d / 1024d):F2} MB");
                        }
                        else
                        {
                            scope.Update("Receiving data", $"{(totalRead / 1024d / 1024d):F2} MB...");
                        }
                        lastUpdate = DateTime.Now;
                    }
                }
            }
            return ms;
        }

        /// <summary>
        /// Copies an HTTP response body to a file in fixed-size chunks. Peak memory is the
        /// 8 KB buffer regardless of payload size — the antidote to ReadAsByteArrayAsync's
        /// full-payload allocation on 32-bit Office. Honors the cancellation token and
        /// reports progress through the optional status scope.
        /// </summary>
        private async Task<long> StreamToFileAsync(
            HttpContent content, string destinationPath, IStatusScope scope, CancellationToken ct)
        {
            long? totalSize = content.Headers.ContentLength;
            long totalRead = 0;
            var lastUpdate = DateTime.MinValue;
            var buffer = new byte[8192];

            using (var stream = await content.ReadAsStreamAsync().ConfigureAwait(false))
            using (var fs = new FileStream(destinationPath, FileMode.Create, FileAccess.Write,
                       FileShare.None, 8192, useAsync: true))
            {
                int bytesRead;
                while ((bytesRead = await stream.ReadAsync(buffer, 0, buffer.Length, ct).ConfigureAwait(false)) > 0)
                {
                    await fs.WriteAsync(buffer, 0, bytesRead, ct).ConfigureAwait(false);
                    totalRead += bytesRead;

                    if (scope != null && (DateTime.Now - lastUpdate).TotalMilliseconds > 200)
                    {
                        if (totalSize.HasValue && totalSize.Value > 0)
                        {
                            int percent = (int)((totalRead * 100) / totalSize.Value);
                            scope.ReportProgress(percent, "Receiving data", $"{(totalRead / 1048576.0):F2} MB");
                        }
                        else
                        {
                            scope.Update("Receiving data", $"{(totalRead / 1048576.0):F2} MB...");
                        }
                        lastUpdate = DateTime.Now;
                    }
                }
            }

            return totalRead;
        }

        /// <summary>
        /// Best-effort removal of a partially written download so a failed/cancelled
        /// transfer never leaves a truncated file behind. Never throws.
        /// </summary>
        private void TryDeletePartialFile(string path)
        {
            try
            {
                if (!string.IsNullOrEmpty(path) && File.Exists(path)) File.Delete(path);
            }
            catch (Exception ex)
            {
                _logger?.LogDebug($"Could not delete partial download '{path}': {ex.Message}", SourceName);
            }
        }

        /// <summary>
        /// True only for the data/license backend (Google) — the endpoints the add-in actually depends
        /// on. Connectivity is derived ONLY from these: a failure/stall on the non-critical GitHub
        /// endpoints (version-check, icon/sheet assets) must NOT condemn the whole add-in Offline — they
        /// routinely fail independently of the backend (2026-06-27/28 logs: the GitHub version-check
        /// timed out while Google data ops kept succeeding).
        /// </summary>
        private static bool ReportsConnectivity(string url)
        {
            try { return new Uri(url).Host.EndsWith("google.com", StringComparison.OrdinalIgnoreCase); }
            catch { return true; }   // unparseable → fail safe toward the old "report everything" behavior
        }

        /// <summary>
        /// ODC: a received response (any status, even 4xx/5xx) means the server was REACHED. Reported to
        /// the ledger ONLY for the critical backend, so reaching a non-critical GitHub asset does not by
        /// itself mark the add-in Online (connectivity must reflect the backend we depend on).
        /// </summary>
        private void ReportReachableIfCritical(string url)
        {
            if (ReportsConnectivity(url)) _ledger?.ReportReachable();
        }

        /// <summary>
        /// Single funnel for a confirmed transport failure: records it on the ledger, logs the building
        /// consecutive-failure streak, and runs the (throttled) deep network diagnostic. Called from
        /// EVERY final-failure path — the 60s timeout AND a general exception — so any route that can
        /// drive the add-in Offline captures the same per-family DNS/TCP picture. Only the critical
        /// backend counts toward Offline (see <see cref="ReportsConnectivity"/>); a non-critical GitHub
        /// failure still runs the diagnostic (useful) but does NOT flip the verdict.
        /// </summary>
        private async Task ReportTransportFailureAsync(string url, bool diagnose = true)
        {
            if (ReportsConnectivity(url))
            {
                int streak = _ledger?.ReportTransportFailure() ?? 0;
                _logger?.LogDebug(
                    $"Transport failure streak {streak}/{ConnectivityLedger.OfflineThreshold} (Offline declared at {ConnectivityLedger.OfflineThreshold}).",
                    SourceName);
            }
            else
            {
                _logger?.LogDebug($"Transport failure on non-critical endpoint — not counted toward Offline. [{url}]", SourceName);
            }

            // A quiet request still counts toward Offline above; it only skips the diagnostic, which logs errors of its own.
            if (diagnose) await RunDeepNetworkDiagnosticsAsync(url).ConfigureAwait(false);
        }

        /// <summary>
        /// Deep diagnostic: runs only on a connection failure to pinpoint the real cause.
        /// </summary>
        // Throttle the (heavy: proxy + DNS + TCP-connect) deep diagnostic so a burst of failures on
        // a bad network doesn't pile extra probes onto an already-struggling connection.
        private static long _lastDeepDiagUtcTicks;

        private async Task RunDeepNetworkDiagnosticsAsync(string url)
        {
            long now = DateTime.UtcNow.Ticks;
            long last = Interlocked.Read(ref _lastDeepDiagUtcTicks);
            if (now - last < TimeSpan.FromMinutes(5).Ticks) return;
            Interlocked.Exchange(ref _lastDeepDiagUtcTicks, now);

            _logger?.LogWarning($"[DIAGNOSTIC] Starting deep network diagnostics for: {url}", SourceName);

            try
            {
                Uri targetUri = new Uri(url);
                string host = targetUri.Host;
                int port = targetUri.Port;

                // 1. Proxy check.
                try
                {
                    var systemProxy = WebRequest.GetSystemWebProxy();
                    Uri proxyUri = systemProxy.GetProxy(targetUri);
                    if (proxyUri != null && proxyUri != targetUri)
                        _logger?.LogDebug($"[DIAGNOSTIC] PROXY: System uses proxy -> {proxyUri}", SourceName);
                    else
                        _logger?.LogDebug($"[DIAGNOSTIC] PROXY: Direct connection (No Proxy).", SourceName);
                }
                catch (Exception ex)
                {
                    _logger?.LogError($"[DIAGNOSTIC] PROXY: WPAD/Proxy resolution completely failed.", ex, SourceName);
                }

                // 2. DNS resolution — log EVERY address + family. The add-in's HttpClient may prefer
                //    IPv6; a dead IPv6 path is the classic "TCP SYN looks fine but the HTTPS GET hangs
                //    the full 60s timeout" symptom seen in the logs.
                System.Net.IPAddress[] ips;
                try
                {
                    ips = await Dns.GetHostAddressesAsync(host).ConfigureAwait(false);
                    _logger?.LogDebug(
                        $"[DIAGNOSTIC] DNS: {host} → {ips.Length} address(es): " +
                        string.Join(", ", ips.Select(ip => $"{ip} ({ip.AddressFamily})")),
                        SourceName);
                }
                catch (Exception ex)
                {
                    _logger?.LogError($"[DIAGNOSTIC] DNS: FAILED to resolve {host}. No internet, or DNS blocking the domain.", ex, SourceName);
                    return; // no point checking connectivity if DNS is down
                }

                // 3. TCP connect test PER ADDRESS FAMILY — pinpoints an IPv6 address that accepts the SYN
                //    but cannot carry TLS/data (prime suspect for the 60s hang). IPv4 and IPv6 are tested
                //    separately so the next recurrence states exactly which path stalls.
                await ProbeAddressAsync(ips.FirstOrDefault(a => a.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork), port, host, "IPv4").ConfigureAwait(false);
                await ProbeAddressAsync(ips.FirstOrDefault(a => a.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6), port, host, "IPv6").ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger?.LogError($"[DIAGNOSTIC] Diagnostic engine encountered an unexpected error.", ex, SourceName);
            }
        }
        /// <summary>
        /// One-shot startup self-test (NOT polling, NO behavior change): for each critical host it
        /// resolves DNS and probes IPv4 vs IPv6 at the TCP AND TLS layers, logging a per-host/per-family
        /// verdict. Purpose: pinpoint EXACTLY where IPv6 breaks — for the Google backend, or only for
        /// GitHub — so the decision to keep or drop forcing-IPv4 rests on evidence, not assumption. Runs
        /// once at startup in diagnostic builds only; fire-and-forget.
        /// </summary>
        public async Task RunStartupConnectivitySelfTestAsync()
        {
            try
            {
                _logger?.LogDebug("[SELFTEST] Startup IPv4-vs-IPv6 reachability (TCP+TLS) — diagnostic only, no behavior change.", SourceName);
                foreach (var probe in new[]
                {
                    new { Label = "Google-data",    Uri = Endpoints.SysDefinitionsUri },
                    new { Label = "Google-license", Uri = Endpoints.LicenseApiUri },
                    new { Label = "GitHub",         Uri = Endpoints.VersionCheckUri },
                })
                {
                    try
                    {
                        var ips = await Dns.GetHostAddressesAsync(probe.Uri.Host).ConfigureAwait(false);
                        var v4 = ips.FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork);
                        var v6 = ips.FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetworkV6);
                        _logger?.LogDebug($"[SELFTEST] {probe.Label} ({probe.Uri.Host}): IPv4={(v4 == null ? "none" : v4.ToString())}, IPv6={(v6 == null ? "none" : v6.ToString())}", SourceName);
                        await ProbeAddressAsync(v4, 443, probe.Uri.Host, $"SELFTEST {probe.Label} IPv4").ConfigureAwait(false);
                        await ProbeAddressAsync(v6, 443, probe.Uri.Host, $"SELFTEST {probe.Label} IPv6").ConfigureAwait(false);
                    }
                    catch (Exception ex)
                    {
                        _logger?.LogError($"[SELFTEST] {probe.Label} ({probe.Uri.Host}): DNS failed.", ex, SourceName);
                    }
                }
                _logger?.LogDebug("[SELFTEST] Done. If Google IPv6 is OK (TCP+TLS), forcing-IPv4 may be removable; if it TIMEOUTs, forcing stays justified.", SourceName);
            }
            catch (Exception ex)
            {
                _logger?.LogError("[SELFTEST] self-test engine error.", ex, SourceName);
            }
        }

        /// <summary>
        /// Probes ONE resolved address at TWO layers — TCP connect, then the TLS handshake — each on a 5s
        /// budget, logging the per-layer result. The TLS layer is decisive: a black-holed path often
        /// ACCEPTS the SYN (TCP "OK") yet stalls the TLS handshake, which is exactly what hangs the real
        /// HTTPS request — a TCP-only probe MISLEADS ("connected OK") while the GET dies. Uses a RAW socket
        /// (not the add-in's HttpClient), so it tests the requested family directly and as it really is.
        /// Never throws — diagnostics must not affect the request path.
        /// </summary>
        private async Task ProbeAddressAsync(System.Net.IPAddress ip, int port, string host, string label)
        {
            if (ip == null)
            {
                _logger?.LogDebug($"[DIAGNOSTIC] {label}: no address resolved.", SourceName);
                return;
            }
            var sw = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                using (var tcp = new System.Net.Sockets.TcpClient(ip.AddressFamily))
                {
                    var connect = tcp.ConnectAsync(ip, port);
                    if (await Task.WhenAny(connect, Task.Delay(5000)).ConfigureAwait(false) != connect)
                    {
                        ObserveAbandoned(connect);   // the TcpClient using-block below disposes the socket, faulting it
                        _logger?.LogError($"[DIAGNOSTIC] {label}: TCP TIMEOUT (5s) to {ip}:{port} — path black-holed (likely the request-hang cause).", null, SourceName);
                        return;
                    }
                    await connect.ConfigureAwait(false);   // observe success / surface a faulted connect
                    long tcpMs = sw.ElapsedMilliseconds;

                    // TLS handshake over the connected socket. leaveInnerStreamOpen:true → the TcpClient
                    // using-block owns the socket's disposal (no double-dispose). Default cert validation:
                    // a real path completes the handshake; a black-holed one stalls and we time it out.
                    using (var ssl = new SslStream(tcp.GetStream(), leaveInnerStreamOpen: true))
                    {
                        // Match the app's TLS (1.2/1.3) so the probe reflects the REAL request, not a
                        // default-protocol artifact (a default suite some CDNs reject → misleading "SSPI failed").
                        var tls = ssl.AuthenticateAsClientAsync(host, null, SslProtocols.Tls12 | (SslProtocols)12288, false);
                        if (await Task.WhenAny(tls, Task.Delay(5000)).ConfigureAwait(false) != tls)
                        {
                            ObserveAbandoned(tls);   // the SslStream using-block below disposes it, faulting the handshake
                            _logger?.LogError($"[DIAGNOSTIC] {label}: TCP {tcpMs}ms OK but TLS TIMEOUT (5s) to {ip} — SYN accepted, TLS stalls (the 60s-hang pattern).", null, SourceName);
                            return;
                        }
                        await tls.ConfigureAwait(false);   // observe success / surface a faulted handshake
                        _logger?.LogDebug($"[DIAGNOSTIC] {label}: OK to {ip}:{port} (TCP {tcpMs}ms, TLS {sw.ElapsedMilliseconds - tcpMs}ms).", SourceName);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger?.LogError($"[DIAGNOSTIC] {label}: connect/TLS to {ip}:{port} FAILED — {FormatError(ex)}", ex, SourceName);
            }
        }

        // Marks a timed-out probe task as observed so its post-dispose fault (the TcpClient/SslStream
        // using-block disposes the socket underneath it) does not reach the global unobserved-exception
        // handler and generate phantom error telemetry. Mirrors the HappyEyeballsHandler cleanup pattern.
        private static void ObserveAbandoned(Task task)
        {
            _ = task.ContinueWith(t => { _ = t.Exception; },
                CancellationToken.None,
                TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);
        }

        private bool IsRetryable(HttpStatusCode code)
            => (int)code == 408 || (int)code == 429 || (int)code >= 500;

        private bool IsExceptionRetryable(Exception ex)
            => ex is HttpRequestException || ex is TaskCanceledException || ex is IOException;
    }
}