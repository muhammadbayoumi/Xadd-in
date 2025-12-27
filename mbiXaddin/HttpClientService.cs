/* ========================================================================================================
 * CLASS: HttpClientService (Infrastructure.Network)
 * --------------------------------------------------------------------------------------------------------
 * الفلسفة التصميمية:
 * 1. Resource Resilience: استخدام HttpClient وحيد (Singleton) لمنع استنزاف موارد النظام.
 * 2. Smart Retries: سياسة إعادة محاولة ذكية (Jittered Backoff) للأخطاء العابرة (429, 503, 504).
 * 3. Memory-Safe Streaming: تحميل البيانات الكبيرة عبر Buffers لمنع انفجار استهلاك الرام.
 * 4. UX Awareness: تحديث الـ StatusBar لحظياً لإعلام المستخدم بحجم التحميل وحالة الاتصال.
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

        private ApiResponse(bool success, string data, string errorMessage, int statusCode)
        {
            Success = success;
            Data = data ?? string.Empty;
            ErrorMessage = errorMessage;
            StatusCode = statusCode;
        }

        public static ApiResponse Ok(string data, int code = 200) => new ApiResponse(true, data, null, code);
        public static ApiResponse Fail(string msg, int code = 0) => new ApiResponse(false, null, msg, code);
    }

    public sealed class HttpClientService : IHttpClientService
    {
        private const string SourceName = "HttpClient";
        private static readonly HttpClient _sharedClient;
        private readonly ILoggerService _logger;
        private static readonly Random _jitter = new Random();

        static HttpClientService()
        {
            // تفعيل بروتوكولات الأمان الحديثة (ضروري لـ .NET Framework)
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;

            var handler = new HttpClientHandler
            {
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
                UseProxy = true,
                UseDefaultCredentials = true
            };

            _sharedClient = new HttpClient(handler)
            {
                Timeout = TimeSpan.FromSeconds(100) // مهلة كافية للعمليات الضخمة
            };

            // تعريف الهوية الافتراضية للطلبات
            var agent = new ProductInfoHeaderValue(Identity.ToolNameSafe, Identity.Version);
            _sharedClient.DefaultRequestHeaders.UserAgent.Add(agent);
            _sharedClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        }

        public HttpClientService(ILoggerService logger)
        {
            _logger = logger;
        }

        public Task<ApiResponse> GetAsync(string url, IStatusScope scope = null)
            => ExecuteInternalAsync(HttpMethod.Get, url, null, scope);

        public Task<ApiResponse> PostAsync(string url, string jsonPayload, IStatusScope scope = null)
            => ExecuteInternalAsync(HttpMethod.Post, url, jsonPayload, scope);

        public async Task<string> DownloadStringAsync(string url, IStatusScope scope = null)
        {
            var resp = await GetAsync(url, scope).ConfigureAwait(false);
            if (!resp.Success) throw new HttpRequestException(resp.ErrorMessage);
            return resp.Data;
        }

        private async Task<ApiResponse> ExecuteInternalAsync(HttpMethod method, string url, string payload, IStatusScope scope)
        {
            if (string.IsNullOrWhiteSpace(url)) return ApiResponse.Fail("URL is empty.");

            const int maxRetries = 3;
            for (int attempt = 1; attempt <= maxRetries; attempt++)
            {
                try
                {
                    using (var request = new HttpRequestMessage(method, url))
                    {
                        if (!string.IsNullOrEmpty(payload))
                            request.Content = new StringContent(payload, Encoding.UTF8, "application/json");

                        // استخدام ResponseHeadersRead لبدء المعالجة قبل اكتمال تحميل كامل الجسم (يوفر الرام)
                        using (var response = await _sharedClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false))
                        {
                            if (response.IsSuccessStatusCode)
                            {
                                string content = await ReadStreamWithProgressAsync(response.Content, scope).ConfigureAwait(false);
                                return ApiResponse.Ok(content, (int)response.StatusCode);
                            }

                            // إذا فشل الطلب، نتحقق هل يستحق إعادة المحاولة؟
                            if (!IsRetryable(response.StatusCode) || attempt == maxRetries)
                            {
                                string errBody = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                                return ApiResponse.Fail($"Server error ({response.StatusCode}): {errBody}", (int)response.StatusCode);
                            }
                        }
                    }
                }
                catch (Exception ex) when (attempt < maxRetries)
                {
                    _logger?.LogWarning($"Attempt {attempt} failed for {url}: {ex.Message}", SourceName);
                }
                catch (Exception ex)
                {
                    _logger?.LogError($"Final attempt failed for {url}", ex, SourceName);
                    return ApiResponse.Fail($"Connection failed: {ex.Message}");
                }

                // انتظار تصاعدي قبل المحاولة القادمة مع لمسة عشوائية (Jitter) لمنع الضغط المتزامن على السيرفر
                int delay = (int)Math.Pow(2, attempt) * 1000 + _jitter.Next(0, 500);
                scope?.Update($"Unstable connection. Retrying in {delay / 1000}s...");
                await Task.Delay(delay).ConfigureAwait(false);
            }

            return ApiResponse.Fail("Request failed after retries.");
        }

        private async Task<string> ReadStreamWithProgressAsync(HttpContent content, IStatusScope scope)
        {
            long? totalSize = content.Headers.ContentLength;
            using (var stream = await content.ReadAsStreamAsync().ConfigureAwait(false))
            using (var ms = new MemoryStream())
            {
                var buffer = new byte[8192]; // 8KB buffer
                long totalRead = 0;
                int bytesRead;
                var lastUiUpdate = DateTime.MinValue;

                while ((bytesRead = await stream.ReadAsync(buffer, 0, buffer.Length).ConfigureAwait(false)) > 0)
                {
                    await ms.WriteAsync(buffer, 0, bytesRead).ConfigureAwait(false);
                    totalRead += bytesRead;

                    // تحديث الـ StatusBar كل 200ms فقط للحفاظ على أداء إكسل
                    if (scope != null && (DateTime.Now - lastUiUpdate).TotalMilliseconds > 200)
                    {
                        double mbRead = totalRead / (1024d * 1024d);
                        if (totalSize.HasValue)
                        {
                            int progress = (int)((totalRead * 100) / totalSize.Value);
                            scope.ReportProgress(progress, $"{mbRead:F2} MB received");
                        }
                        else
                        {
                            scope.Update($"Downloading: {mbRead:F2} MB received...");
                        }
                        lastUiUpdate = DateTime.Now;
                    }
                }
                return Encoding.UTF8.GetString(ms.ToArray());
            }
        }

        private bool IsRetryable(HttpStatusCode code)
        {
            int c = (int)code;
            return c == 408 || c == 429 || c >= 500;
        }
    }
}