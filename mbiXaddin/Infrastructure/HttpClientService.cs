using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Authentication;
using System.Text;
using System.Threading.Tasks;
using mbiXaddin.Core;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.UI;

namespace mbiXaddin.Infrastructure.Network
{
    public interface IHttpClientService
    {
        Task<ApiResponse> GetAsync(string url, IStatusScope scope = null);
        Task<ApiResponse> PostAsync(string url, string jsonPayload, IStatusScope scope = null);
        Task<string> DownloadStringAsync(string url, IStatusScope scope = null);
        Task<ApiBytesResponse> GetBytesAsync(string url);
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

    public sealed class HttpClientService : IHttpClientService
    {
        private const string SourceName = "HttpClientService";
        private static readonly HttpClient _client;
        private readonly ILoggerService _logger;
        private static readonly Random _jitter = new Random();

        static HttpClientService()
        {
            try
            {
                // 1. بروتوكولات الأمان الحديثة وتجهيز الاتصال (بدون إغلاق عشوائي)
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | (SecurityProtocolType)12288;
                ServicePointManager.Expect100Continue = true;
                ServicePointManager.DefaultConnectionLimit = 50; // رفع الحد للاستفادة من الـ Parallel Sync
                ServicePointManager.DnsRefreshTimeout = 60000; // تحديث DNS كل دقيقة آمن تماماً

                var handler = new HttpClientHandler
                {
                    AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
                    UseProxy = true,
                    Proxy = WebRequest.GetSystemWebProxy(),
                    DefaultProxyCredentials = CredentialCache.DefaultNetworkCredentials,
                    AllowAutoRedirect = true,
                    SslProtocols = SslProtocols.Tls12 | (SslProtocols)12288
                };

                _client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(60) };

                // 2. منع الكاش الافتراضي 
                _client.DefaultRequestHeaders.CacheControl = new CacheControlHeaderValue
                {
                    NoCache = true,
                    NoStore = true,
                    MustRevalidate = true,
                    Private = true,
                    MaxAge = TimeSpan.Zero
                };

                _client.DefaultRequestHeaders.Add("MBI-Request-Id", Guid.NewGuid().ToString("N"));
                var productValue = new ProductInfoHeaderValue(Identity.TechnicalName, Identity.Version);
                _client.DefaultRequestHeaders.UserAgent.Add(productValue);
                _client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            }
            catch { /* Protection against static init failure */ }
        }

        public HttpClientService(ILoggerService logger) => _logger = logger;

        public Task<ApiResponse> GetAsync(string url, IStatusScope scope = null)
            => ExecuteAsync(HttpMethod.Get, url, null, scope);

        public Task<ApiResponse> PostAsync(string url, string payload, IStatusScope scope = null)
            => ExecuteAsync(HttpMethod.Post, url, payload, scope);

        public async Task<string> DownloadStringAsync(string url, IStatusScope scope = null)
        {
            var resp = await GetAsync(url, scope).ConfigureAwait(false);
            if (!resp.Success) throw new HttpRequestException(resp.ErrorMessage);
            return resp.Data;
        }

        public async Task<ApiBytesResponse> GetBytesAsync(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return ApiBytesResponse.Fail("Empty URL");

            url = AppendCacheBuster(url);

            for (int i = 1; i <= MaxRetries; i++)
            {
                try
                {
                    using (var request = CreateNoCacheRequest(HttpMethod.Get, url))
                    using (var response = await _client.SendAsync(request, HttpCompletionOption.ResponseContentRead).ConfigureAwait(false))
                    {
                        if (response.IsSuccessStatusCode)
                        {
                            byte[] data = await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                            return ApiBytesResponse.Ok(data, (int)response.StatusCode);
                        }

                        if (!IsRetryable(response.StatusCode) || i == MaxRetries)
                            return ApiBytesResponse.Fail($"Server Error ({response.StatusCode})", (int)response.StatusCode);
                    }
                }
                catch (Exception ex)
                {
                    if (i < MaxRetries && IsExceptionRetryable(ex))
                    {
                        _logger?.LogWarning($"Retry {i}/{MaxRetries} for bytes download: {url}. Reason: {FormatError(ex)}");
                        await Task.Delay(ComputeRetryDelay(i)).ConfigureAwait(false);
                        continue;
                    }

                    _logger?.LogError($"Bytes Download Final Failure [{url}]", ex, SourceName);
                    return ApiBytesResponse.Fail($"Connection Failed: {FormatError(ex)}");
                }
            }
            return ApiBytesResponse.Fail("Max retries reached");
        }

        private async Task<ApiResponse> ExecuteAsync(HttpMethod method, string url, string payload, IStatusScope scope)
        {
            if (string.IsNullOrWhiteSpace(url)) return ApiResponse.Fail("Empty URL");

            if (method == HttpMethod.Get)
                url = AppendCacheBuster(url);

            for (int i = 1; i <= MaxRetries; i++)
            {
                try
                {
                    using (var request = CreateNoCacheRequest(method, url, payload))
                    using (var response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false))
                    {
                        if (response.IsSuccessStatusCode)
                        {
                            string data = await ReadStreamAsync(response.Content, scope).ConfigureAwait(false);
                            return ApiResponse.Ok(data, (int)response.StatusCode);
                        }

                        if (!IsRetryable(response.StatusCode) || i == MaxRetries)
                        {
                            string err = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                            return ApiResponse.Fail($"Server Error ({response.StatusCode}): {err}", (int)response.StatusCode);
                        }
                    }
                }
                catch (Exception ex)
                {
                    string fullError = FormatError(ex);

                    if (i < MaxRetries && IsExceptionRetryable(ex))
                    {
                        int delay = ComputeRetryDelay(i);
                        _logger?.LogWarning($"Retry {i}/{MaxRetries} for {url}. Reason: {fullError}");
                        scope?.Update($"Connection weak. Retrying in {delay / 1000}s...");
                        await Task.Delay(delay).ConfigureAwait(false);
                        continue;
                    }

                    _logger?.LogError($"HTTP Request Final Failure [{url}]", ex, SourceName);
                    return ApiResponse.Fail($"Connection Failed: {fullError}");
                }
            }
            return ApiResponse.Fail("Max retries reached");
        }

        // ════════════════════════════════════════════════════════════
        // SHARED HELPERS (DRY — used by both GetBytesAsync and ExecuteAsync)
        // ════════════════════════════════════════════════════════════

        private const int MaxRetries = 3;
        private const int PreSizeCapBytes = 100 * 1024 * 1024;  // 100 MB cap for pre-sizing

        /// <summary>
        /// Appends cache-busting query parameters to prevent CDN/proxy caching.
        /// </summary>
        private static string AppendCacheBuster(string url)
        {
            string separator = url.Contains("?") ? "&" : "?";
            return $"{url}{separator}cb={DateTime.UtcNow.Ticks}&sid={Guid.NewGuid().ToString("N").Substring(0, 4)}";
        }

        /// <summary>
        /// Creates an HttpRequestMessage with aggressive no-cache headers.
        /// </summary>
        private static HttpRequestMessage CreateNoCacheRequest(HttpMethod method, string url, string payload = null)
        {
            var request = new HttpRequestMessage(method, url);
            request.Headers.CacheControl = new CacheControlHeaderValue { NoCache = true, NoStore = true };
            request.Headers.Add("Pragma", "no-cache");
            request.Headers.IfModifiedSince = new DateTimeOffset(new DateTime(2000, 1, 1));

            if (!string.IsNullOrEmpty(payload))
                request.Content = new StringContent(payload, Encoding.UTF8, "application/json");

            return request;
        }

        /// <summary>
        /// Exponential backoff with jitter: 2^attempt seconds ± 500ms random.
        /// </summary>
        private static int ComputeRetryDelay(int attempt)
        {
            return (int)Math.Pow(2, attempt) * 1000 + _jitter.Next(0, 500);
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

        private async Task<string> ReadStreamAsync(HttpContent content, IStatusScope scope)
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
                _logger?.LogDebug(
                    $"Pre-sized response buffer: {initialCapacity / 1024d / 1024d:F1} MB",
                    SourceName);
            }

            using (var stream = await content.ReadAsStreamAsync().ConfigureAwait(false))
            using (var ms = initialCapacity > 0 ? new MemoryStream(initialCapacity) : new MemoryStream())
            {
                var buffer = new byte[8192];
                long totalRead = 0;
                int bytesRead;
                var lastUpdate = DateTime.MinValue;

                while ((bytesRead = await stream.ReadAsync(buffer, 0, buffer.Length).ConfigureAwait(false)) > 0)
                {
                    await ms.WriteAsync(buffer, 0, bytesRead).ConfigureAwait(false);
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

                // GetBuffer() + Length avoids the full copy that ToArray() makes.
                // Safe here: MemoryStream is disposed by the using-block immediately after
                // this call, so no external code can hold a reference to the internal buffer.
                return Encoding.UTF8.GetString(ms.GetBuffer(), 0, (int)ms.Length);
            }
        }

        private bool IsRetryable(HttpStatusCode code)
            => (int)code == 408 || (int)code == 429 || (int)code >= 500;

        private bool IsExceptionRetryable(Exception ex)
            => ex is HttpRequestException || ex is TaskCanceledException || ex is IOException;
    }
}