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
                // 1. بروتوكولات الأمان الحديثة
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | (SecurityProtocolType)12288;
                ServicePointManager.Expect100Continue = true;
                ServicePointManager.DefaultConnectionLimit = 20;
                ServicePointManager.DnsRefreshTimeout = 60000;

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

                // 2. منع الكاش (Cache-Control Headers) - المستوى الأول
                _client.DefaultRequestHeaders.CacheControl = new CacheControlHeaderValue
                {
                    NoCache = true,
                    NoStore = true,
                    MustRevalidate = true,
                    Private = true,
                    ProxyRevalidate = true,
                    MaxAge = TimeSpan.Zero
                };

                // 2. إضافة Header مخصص (كثيراً ما تطلبه شبكات الشركات)
                _client.DefaultRequestHeaders.Add("MBI-Request-Id", Guid.NewGuid().ToString("N"));
                // 3. الهوية (User-Agent)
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

            // Cache Buster لضمان عدم استخدام نسخة قديمة مخزنة
            string separator = url.Contains("?") ? "&" : "?";
            url = $"{url}{separator}cb={DateTime.UtcNow.Ticks}&sid={Guid.NewGuid().ToString("N").Substring(0, 4)}";

            const int maxRetries = 3;
            for (int i = 1; i <= maxRetries; i++)
            {
                try
                {
                    using (var request = new HttpRequestMessage(HttpMethod.Get, url))
                    {
                        request.Headers.CacheControl = new CacheControlHeaderValue { NoCache = true, NoStore = true };
                        request.Headers.Add("Pragma", "no-cache");
                        request.Headers.ConnectionClose = true;
                        request.Headers.IfModifiedSince = new DateTimeOffset(new DateTime(2000, 1, 1));

                        using (var response = await _client.SendAsync(request, HttpCompletionOption.ResponseContentRead).ConfigureAwait(false))
                        {
                            if (response.IsSuccessStatusCode)
                            {
                                byte[] data = await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                                return ApiBytesResponse.Ok(data, (int)response.StatusCode);
                            }

                            if (!IsRetryable(response.StatusCode) || i == maxRetries)
                                return ApiBytesResponse.Fail($"Server Error ({response.StatusCode})", (int)response.StatusCode);
                        }
                    }
                }
                catch (Exception ex)
                {
                    string innerMsg = ex.InnerException != null ? $" | Root Cause: {ex.InnerException.Message}" : "";

                    if (i < maxRetries && IsExceptionRetryable(ex))
                    {
                        _logger?.LogWarning($"Retry {i}/{maxRetries} for bytes download: {url}. Reason: {ex.Message}{innerMsg}");
                        int delay = (int)Math.Pow(2, i) * 1000 + _jitter.Next(0, 500);
                        await Task.Delay(delay).ConfigureAwait(false);
                        continue;
                    }

                    _logger?.LogError($"Bytes Download Final Failure [{url}]", ex, SourceName);
                    return ApiBytesResponse.Fail($"Connection Failed: {ex.Message}{innerMsg}");
                }
            }
            return ApiBytesResponse.Fail("Max retries reached");
        }

        private async Task<ApiResponse> ExecuteAsync(HttpMethod method, string url, string payload, IStatusScope scope)
        {
            if (string.IsNullOrWhiteSpace(url)) return ApiResponse.Fail("Empty URL");
            // 1. Cache Buster المتطور (إضافة عشوائية إضافية)
            if (method == HttpMethod.Get)
            {
                string separator = url.Contains("?") ? "&" : "?";
                //Ticks + GUID لضمان فرادة الرابط تماماً في كل أجزاء الشبكة
                url = $"{url}{separator}cb={DateTime.UtcNow.Ticks}&sid={Guid.NewGuid().ToString("N").Substring(0, 4)}";
            }

            // 2. ضبط مهلة الاتصال للسيرفر المحدد لضمان عدم بقاء القناة مفتوحة للأبد
            var sp = ServicePointManager.FindServicePoint(new Uri(url));
            sp.ConnectionLeaseTimeout = 0; // إغلاق الاتصال فور انتهاء الطلب لضمان طلب جديد في المرة القادمة



            const int maxRetries = 3;
            for (int i = 1; i <= maxRetries; i++)
            {
                try
                {
                    using (var request = new HttpRequestMessage(method, url))
                    {
                        // 3. إضافة رؤوس المنع مباشرة في "الطلب" وليس فقط في "العميل" لضمان تخطي أي بروكسي
                        request.Headers.CacheControl = new CacheControlHeaderValue { NoCache = true, NoStore = true };
                        request.Headers.Add("Pragma", "no-cache");
                        // إضافة Header يطلب من السيرفر إغلاق الاتصال بعد الرد
                        request.Headers.ConnectionClose = true;

                        // إضافة هذا السطر: يخبر السيرفر "أعطني الملف إذا تم تعديله منذ عام 2000" (يعني دائماً)
                        request.Headers.IfModifiedSince = new DateTimeOffset(new DateTime(2000, 1, 1));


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
                catch (Exception ex)
                {
                    // استخراج السبب الحقيقي للخطأ (SSL, DNS, Timeout...)
                    string innerMsg = ex.InnerException != null ? $" | Root Cause: {ex.InnerException.Message}" : "";
                    string fullError = $"{ex.Message}{innerMsg}";

                    if (i < maxRetries && IsExceptionRetryable(ex))
                    {
                        _logger?.LogWarning($"Retry {i}/{maxRetries} for {url}. Reason: {fullError}");

                        // انتظار تصاعدي (Exponential Backoff)
                        int delay = (int)Math.Pow(2, i) * 1000 + _jitter.Next(0, 500);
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

                    // UI Throttle: 200ms لتجنب تعليق واجهة إكسيل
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
                return Encoding.UTF8.GetString(ms.ToArray());
            }
        }

        private bool IsRetryable(HttpStatusCode code)
            => (int)code == 408 || (int)code == 429 || (int)code >= 500;

        private bool IsExceptionRetryable(Exception ex)
            => ex is HttpRequestException || ex is TaskCanceledException || ex is IOException;
    }
}