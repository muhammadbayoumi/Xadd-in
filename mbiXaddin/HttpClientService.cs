/* ========================================================================================================
 * FILE: HttpClientService.cs (Infrastructure.Network)
 * --------------------------------------------------------------------------------------------------------
 * RESPONSIBILITY:
 *   - Shared, resilient HTTP client for GET/POST.
 *   - Streaming GET with optional progress reporting via IStatusScope.
 *   - Professional User-Agent based on Identity (ToolName + Version).
 *   - Retries ONLY transient failures (timeouts, 429, 5xx, 408).
 *
 * NOTES:
 *   - No IAppConfiguration.
 *   - Interface is placed at the top of the file (per your rule).
 *   - This file includes ApiResponse to avoid missing-type build errors.
 * ======================================================================================================== */

using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;
using mbiXaddin.Core;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.UI;

namespace mbiXaddin.Infrastructure.Network
{
    // ====================================================================================================
    // SECTION 1: INTERFACE
    // ====================================================================================================
    public interface IHttpClientService
    {
        Task<string> DownloadStringAsync(string url, IStatusScope scope = null);
        Task<ApiResponse> GetAsync(string url, IStatusScope scope = null);
        Task<ApiResponse> PostAsync(string url, string jsonPayload, IStatusScope scope = null);
    }

    // ====================================================================================================
    // SECTION 2: MODEL
    // ====================================================================================================
    public sealed class ApiResponse
    {
        public bool Success { get; }
        public string Data { get; }
        public string ErrorMessage { get; }
        public int StatusCode { get; }

        private ApiResponse(bool success, string data, string errorMessage, int statusCode)
        {
            Success = success;
            Data = data;
            ErrorMessage = errorMessage;
            StatusCode = statusCode;
        }

        public static ApiResponse Ok(string data, int statusCode = 200)
            => new ApiResponse(true, data ?? string.Empty, null, statusCode);

        public static ApiResponse Fail(string errorMessage, int statusCode = 0)
            => new ApiResponse(false, null, string.IsNullOrWhiteSpace(errorMessage) ? "Request failed." : errorMessage, statusCode);
    }

    // ====================================================================================================
    // SECTION 3: IMPLEMENTATION
    // ====================================================================================================
    public sealed class HttpClientService : IHttpClientService
    {
        private const string SourceName = "HttpClient";

        private static readonly HttpClient _sharedClient;
        private static readonly object _jitterLock = new object();
        private static readonly Random _jitter = new Random();

        private readonly ILoggerService _logger;

        static HttpClientService()
        {
            // Ensure TLS 1.2 is enabled (important for .NET Framework)
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;

            var handler = new HttpClientHandler
            {
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
                UseProxy = true,
                UseDefaultCredentials = true
            };

            _sharedClient = new HttpClient(handler)
            {
                Timeout = TimeSpan.FromSeconds(100)
            };

            _sharedClient.DefaultRequestHeaders.Accept.Add(
                new MediaTypeWithQualityHeaderValue("application/json"));
        }

        public HttpClientService(ILoggerService logger)
        {
            _logger = logger;

            // Professional User-Agent
            // NOTE: Ensure Identity has ToolName + Version
            var tool = string.IsNullOrWhiteSpace(Identity.ToolName) ? "mbiXaddin" : Identity.ToolName;
            var ver = string.IsNullOrWhiteSpace(Identity.Version) ? "0.0.0" : Identity.Version;

            try
            {
                var agent = new ProductInfoHeaderValue(SanitizeUserAgentToken(tool), ver);
                if (!_sharedClient.DefaultRequestHeaders.UserAgent.Contains(agent))
                    _sharedClient.DefaultRequestHeaders.UserAgent.Add(agent);
            }
            catch
            {
                // ignore header issues
            }
        }

        public async Task<string> DownloadStringAsync(string url, IStatusScope scope = null)
        {
            var response = await GetAsync(url, scope).ConfigureAwait(false);
            if (!response.Success) throw new HttpRequestException(response.ErrorMessage ?? "Request failed.");
            return response.Data;
        }

        public Task<ApiResponse> GetAsync(string url, IStatusScope scope = null)
        {
            return ExecuteRequestAsync(
                method: HttpMethod.Get,
                url: url,
                buildContent: null,
                scope: scope);
        }

        public Task<ApiResponse> PostAsync(string url, string jsonPayload, IStatusScope scope = null)
        {
            return ExecuteRequestAsync(
                method: HttpMethod.Post,
                url: url,
                buildContent: () => new StringContent(jsonPayload ?? string.Empty, Encoding.UTF8, "application/json"),
                scope: scope);
        }

        // ------------------------------------------------------------------------------------------------
        // CORE EXECUTION WITH RETRY
        // ------------------------------------------------------------------------------------------------
        private async Task<ApiResponse> ExecuteRequestAsync(
            HttpMethod method,
            string url,
            Func<HttpContent> buildContent,
            IStatusScope scope)
        {
            if (string.IsNullOrWhiteSpace(url))
                return ApiResponse.Fail("Invalid URL.");

            const int maxRetries = 3;

            for (int attempt = 1; attempt <= maxRetries; attempt++)
            {
                HttpResponseMessage response = null;

                try
                {
                    _logger?.LogDebug($"HTTP {method.Method} started: {url} (Attempt {attempt}/{maxRetries})", SourceName);

                    using (var request = new HttpRequestMessage(method, url))
                    {
                        // IMPORTANT: content must be NEW per attempt (HttpContent is single-use)
                        if (buildContent != null)
                            request.Content = buildContent();

                        var option = (method == HttpMethod.Get)
                            ? HttpCompletionOption.ResponseHeadersRead
                            : HttpCompletionOption.ResponseContentRead;

                        response = await _sharedClient.SendAsync(request, option).ConfigureAwait(false);
                    }

                    if (response.IsSuccessStatusCode)
                    {
                        string data = (method == HttpMethod.Get)
                            ? await ReadStreamWithProgressAsync(response.Content, scope).ConfigureAwait(false)
                            : await response.Content.ReadAsStringAsync().ConfigureAwait(false);

                        return ApiResponse.Ok(data, (int)response.StatusCode);
                    }

                    // Non-success: decide retry vs fail
                    var status = response.StatusCode;

                    string body = null;
                    try
                    {
                        body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                        if (!string.IsNullOrWhiteSpace(body) && body.Length > 300)
                            body = body.Substring(0, 300) + "...";
                    }
                    catch { }

                    bool retryable = IsRetryableStatus(status);

                    if (!retryable || attempt == maxRetries)
                    {
                        var msg = $"Server error: {(int)status} {response.ReasonPhrase}";
                        if (!string.IsNullOrWhiteSpace(body)) msg += $" | {body}";
                        return ApiResponse.Fail(msg, (int)status);
                    }
                }
                catch (TaskCanceledException ex)
                {
                    // Timeout is often transient
                    if (attempt == maxRetries)
                    {
                        _logger?.LogError($"HTTP timeout/canceled: {url}", ex, SourceName);
                        return ApiResponse.Fail("Request timeout.");
                    }
                }
                catch (HttpRequestException ex)
                {
                    if (attempt == maxRetries)
                    {
                        _logger?.LogError($"Network failure at {url}", ex, SourceName);
                        return ApiResponse.Fail($"Connection failed: {ex.Message}");
                    }
                }
                catch (Exception ex)
                {
                    if (attempt == maxRetries)
                    {
                        _logger?.LogError($"Unexpected error at {url}", ex, SourceName);
                        return ApiResponse.Fail($"Unexpected error: {ex.Message}");
                    }
                }
                finally
                {
                    response?.Dispose();
                }

                // Backoff before retry
                int delayMs = ComputeBackoffMs(attempt);
                scope?.Update($"Connection unstable. Retrying ({attempt}/{maxRetries})...");
                await Task.Delay(delayMs).ConfigureAwait(false);
            }

            return ApiResponse.Fail("Request failed.");
        }

        private static bool IsRetryableStatus(HttpStatusCode code)
        {
            int c = (int)code;

            if (c >= 500) return true;                          // 5xx
            if (code == HttpStatusCode.RequestTimeout) return true; // 408
            if (c == 429) return true;                          // Too Many Requests
            if (code == HttpStatusCode.ServiceUnavailable) return true; // 503
            if (code == HttpStatusCode.GatewayTimeout) return true;     // 504

            return false;
        }

        private static int ComputeBackoffMs(int attempt)
        {
            // 1 -> 1000ms, 2 -> 2000ms, 3 -> 4000ms (+ jitter)
            int baseMs = 1000 * (int)Math.Pow(2, Math.Max(0, attempt - 1));
            int jitterMs;

            lock (_jitterLock)
            {
                jitterMs = _jitter.Next(0, 250);
            }

            return Math.Min(baseMs + jitterMs, 8000);
        }

        private static string SanitizeUserAgentToken(string token)
        {
            if (string.IsNullOrWhiteSpace(token)) return "mbiXaddin";
            return token.Trim().Replace(" ", "-");
        }

        // ------------------------------------------------------------------------------------------------
        // STREAM READER WITH OPTIONAL PROGRESS
        // ------------------------------------------------------------------------------------------------
        private static async Task<string> ReadStreamWithProgressAsync(HttpContent content, IStatusScope scope)
        {
            if (content == null) return string.Empty;

            long? length = null;
            try { length = content.Headers.ContentLength; } catch { }

            using (var stream = await content.ReadAsStreamAsync().ConfigureAwait(false))
            using (var ms = new MemoryStream(8192))
            {
                var buffer = new byte[8192];
                long totalRead = 0;
                int bytesRead;

                var lastUpdate = DateTime.MinValue;

                while ((bytesRead = await stream.ReadAsync(buffer, 0, buffer.Length).ConfigureAwait(false)) > 0)
                {
                    await ms.WriteAsync(buffer, 0, bytesRead).ConfigureAwait(false);
                    totalRead += bytesRead;

                    // Throttle UI updates to every 200ms
                    if (scope != null && (DateTime.Now - lastUpdate).TotalMilliseconds > 200)
                    {
                        double mb = totalRead / 1048576d;

                        if (length.HasValue && length.Value > 0)
                        {
                            int percent = (int)((totalRead * 100) / length.Value);
                            percent = Math.Max(0, Math.Min(100, percent));
                            scope.ReportProgress(percent, $"{mb:0.00} MB");
                        }
                        else
                        {
                            scope.Update($"Downloaded {mb:0.00} MB");
                        }

                        lastUpdate = DateTime.Now;
                    }
                }

                return Encoding.UTF8.GetString(ms.ToArray());
            }
        }
    }
}
