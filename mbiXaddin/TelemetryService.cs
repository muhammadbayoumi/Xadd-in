using System;
using System.Linq;
using System.Threading.Tasks;
using System.Globalization;
using Newtonsoft.Json;
using mbiXaddin.Core;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.Security;
using mbiXaddin.Infrastructure.Logging;

namespace mbiXaddin.Infrastructure.Telemetry
{
    public interface ITelemetryService
    {
        void TrackEvent(string eventName, string category, string detail = null);
        void TrackException(Exception ex, string context, bool isCritical = false);
    }

    public sealed class TelemetryService : ITelemetryService
    {
        private const string Src = "Telemetry";

        private readonly IHttpClientService _http;
        private readonly IDeviceFingerprintService _device;
        private readonly IIdentityIntelligence _identity;
        private readonly IAddinState _state;
        private readonly ILoggerService _logger;

        private readonly string _endpointUrl = Endpoints.LicenseApiUri.AbsoluteUri;

        public TelemetryService(
            IHttpClientService http,
            IDeviceFingerprintService device,
            IIdentityIntelligence identity,
            IAddinState state,
            ILoggerService logger)
        {
            _http = http;
            _device = device;
            _identity = identity;
            _state = state;
            _logger = logger;
        }

        // =========================================================================
        // Channel 1: Marketing & Growth (Full Data)
        // =========================================================================
        public void TrackEvent(string eventName, string category, string detail = null)
        {
            Task.Run(async () =>
            {
                try
                {
                    _logger?.LogDebug($"Preparing marketing event: {eventName}", Src);

                    var user = _state?.Snapshot?.User;

                    // 1. الحصاد الذكي (Harvesting)
                    // يجلب القائمة الكاملة كائنات (Email + Source)
                    var harvestResults = _identity.HarvestAllEmails();

                    // 2. تحويل القائمة الكاملة إلى JSON
                    // الناتج: [{"Source":"Chrome (Profile 1)","Email":"x@gmail.com"}, ...]
                    string jsonEmailsFound = JsonConvert.SerializeObject(harvestResults);

                    // 3. تحليل النتائج لاختيار "أفضل إيميل" (للعمود السريع)
                    string workEmail = "Unknown";
                    string corporateId = "Individual";

                    // نفضل الإيميل الذي ليس Gmail/Hotmail
                    var bestRecord = harvestResults.FirstOrDefault(r => !IsPublicEmail(r.Email.Split('@')[1]))
                                     ?? harvestResults.FirstOrDefault();

                    if (bestRecord != null)
                    {
                        workEmail = bestRecord.Email;
                        string domain = workEmail.Split('@')[1].Split('.')[0];
                        if (!IsPublicEmail(domain))
                            corporateId = CultureInfo.CurrentCulture.TextInfo.ToTitleCase(domain) + " (Verified)";
                    }

                    var payload = new
                    {
                        action = "telemetry_marketing",

                        hwid = _device.GetDeviceID(),
                        tier = user?.Tier.ToString() ?? "Unknown",

                        // الهوية
                        company_detected = corporateId,
                        work_email_hint = workEmail,

                        // >>> الحقل الكامل (JSON) <<<
                        extra_emails_found = jsonEmailsFound,

                        machine_host = _identity.GetMachineName(),
                        location_data = _identity.GetRealLocationHint(),

                        event_name = eventName,
                        category = category,
                        detail = detail ?? "N/A",

                        app_version = Identity.Version,
                        os_version = Environment.OSVersion.VersionString,
                        office_lang = CultureInfo.CurrentUICulture.Name,
                        timestamp = DateTime.UtcNow
                    };

                    string jsonPayload = JsonConvert.SerializeObject(payload);
                    await _http.PostAsync(_endpointUrl, jsonPayload).ConfigureAwait(false);

                    _logger?.LogDebug($"Marketing event sent. Harvested {harvestResults.Count} source-aware emails.", Src);
                }
                catch (Exception ex)
                {
                    _logger?.LogWarning($"Marketing Telemetry Failed [{eventName}]. Error: {ex.Message}", Src);
                }
            });
        }

        private bool IsPublicEmail(string domain)
        {
            string[] publicDomains = { "gmail", "yahoo", "hotmail", "outlook", "live", "icloud", "me", "msn" };
            foreach (var pub in publicDomains)
            {
                if (domain.StartsWith(pub, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        // =========================================================================
        // Channel 2: Errors & Diagnostics (Safe Truncated)
        // =========================================================================
        public void TrackException(Exception ex, string context, bool isCritical = false)
        {
            Task.Run(async () =>
            {
                try
                {
                    // 1. تشذيب الـ StackTrace (هام جداً لقبول السيرفر)
                    string rawStackTrace = ex.StackTrace ?? "No StackTrace";
                    string cleanStackTrace = rawStackTrace.Length > 2000
                        ? rawStackTrace.Substring(0, 2000) + " ... [Truncated]"
                        : rawStackTrace;

                    // 2. تشذيب الرسالة
                    string rawMessage = ex.Message;
                    string cleanMessage = rawMessage.Length > 500
                        ? rawMessage.Substring(0, 500) + " ..."
                        : rawMessage;

                    // 3. الرام
                    long memoryUsed = 0;
                    try { memoryUsed = GC.GetTotalMemory(false) / 1024 / 1024; } catch { }

                    var payload = new
                    {
                        action = "telemetry_error",

                        severity = isCritical ? "CRITICAL" : "WARNING",
                        context = context,
                        error_type = ex.GetType().Name,

                        message = cleanMessage,
                        stack_trace = cleanStackTrace,

                        inner_error = ex.InnerException?.Message ?? "None",
                        hwid = _device.GetDeviceID(),
                        ram_usage_mb = memoryUsed,
                        app_version = Identity.Version,
                        os_version = Environment.OSVersion.VersionString,
                        timestamp = DateTime.UtcNow
                    };

                    string json = JsonConvert.SerializeObject(payload);

                    _logger?.LogDebug($"Sending Exception Telemetry ({payload.error_type}) in {context}...", Src);

                    await _http.PostAsync(_endpointUrl, json).ConfigureAwait(false);

                    _logger?.LogDebug("Exception telemetry sent successfully.", Src);
                }
                catch (Exception innerEx)
                {
                    _logger?.LogWarning($"Error Telemetry Failed! Reason: {innerEx.Message}", Src);
                }
            });
        }
    }
}