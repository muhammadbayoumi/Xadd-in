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
    public interface IHttpClientService
    {
        Task<ApiResponse> GetAsync(string url, IStatusScope scope = null);
        Task<ApiResponse> PostAsync(string url, string jsonPayload, IStatusScope scope = null);
        Task<string> DownloadStringAsync(string url, IStatusScope scope = null);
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

    public sealed class HttpClientService : IHttpClientService
    {
        private const string SourceName = "Http";
        private static readonly HttpClient _client;
        private readonly ILoggerService _logger;
        private static readonly Random _jitter = new Random();

        static HttpClientService()
        {
            // Enable modern security protocols
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; // Tls12

            var handler = new HttpClientHandler
            {
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
                UseProxy = true,
                UseDefaultCredentials = true
            };

            _client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(100) };

            // Unified Identity in headers
            var agent = new ProductInfoHeaderValue(Identity.TechnicalName, Identity.Version);
            _client.DefaultRequestHeaders.UserAgent.Add(agent);
            _client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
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

        private async Task<ApiResponse> ExecuteAsync(HttpMethod method, string url, string payload, IStatusScope scope)
        {
            if (string.IsNullOrWhiteSpace(url)) return ApiResponse.Fail("Empty URL");

            const int maxRetries = 3;
            for (int i = 1; i <= maxRetries; i++)
            {
                try
                {
                    using (var request = new HttpRequestMessage(method, url))
                    {
                        if (!string.IsNullOrEmpty(payload))
                            request.Content = new StringContent(payload, Encoding.UTF8, "application/json");

                        using (var response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false))
                        {
                            if (response.IsSuccessStatusCode)
                            {
                                string data = await ReadStreamAsync(response.Content, scope).ConfigureAwait(false);
                                return ApiResponse.Ok(data, (int)response.StatusCode);
                            }

                            if (!IsRetryable(response.StatusCode) || i == maxRetries)
                            {
                                string err = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                                return ApiResponse.Fail($"Server Error ({response.StatusCode}): {err}", (int)response.StatusCode);
                            }
                        }
                    }
                }
                catch (Exception ex) when (i < maxRetries)
                {
                    _logger?.LogWarning($"Retry {i} for {url}: {ex.Message}");
                    int delay = (int)Math.Pow(2, i) * 1000 + _jitter.Next(0, 500);
                    scope?.Update($"Re-connecting in {delay / 1000}s...");
                    await Task.Delay(delay).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    _logger?.LogError($"Final failure for {url}", ex);
                    return ApiResponse.Fail($"Connection Failed: {ex.Message}");
                }
            }
            return ApiResponse.Fail("Max retries reached");
        }

        private async Task<string> ReadStreamAsync(HttpContent content, IStatusScope scope)
        {
            long? totalSize = content.Headers.ContentLength;
            using (var stream = await content.ReadAsStreamAsync().ConfigureAwait(false))
            using (var ms = new MemoryStream())
            {
                var buffer = new byte[8192];
                long totalRead = 0;
                int bytesRead;
                var lastUpdate = DateTime.MinValue;

                while ((bytesRead = await stream.ReadAsync(buffer, 0, buffer.Length).ConfigureAwait(false)) > 0)
                {
                    await ms.WriteAsync(buffer, 0, bytesRead).ConfigureAwait(false);
                    totalRead += bytesRead;

                    // UI Throttle: 250ms
                    if (scope != null && (DateTime.Now - lastUpdate).TotalMilliseconds > 250)
                    {
                        double mb = totalRead / (1024d * 1024d);
                        if (totalSize.HasValue)
                            scope.ReportProgress((int)((totalRead * 100) / totalSize.Value), $"{mb:F2} MB received");
                        else
                            scope.Update($"{mb:F2} MB received...");

                        lastUpdate = DateTime.Now;
                    }
                }
                return Encoding.UTF8.GetString(ms.ToArray());
            }
        }

        private bool IsRetryable(HttpStatusCode code)
            => (int)code == 408 || (int)code == 429 || (int)code >= 500;
    }
}