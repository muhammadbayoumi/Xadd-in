using mbiXaddin.Core;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.Security;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;

namespace mbiXaddin.Infrastructure.Telemetry
{
    public interface ITelemetryService
    {
        // قناة الهوية: تُستدعى لمرة واحدة عند الإقلاع
        void TrackIdentity();

        // قناة التسويق: تُستدعى عند استخدام ميزة معينة (خفيفة الوزن)
        void TrackEvent(string eventName, string category, string detail = null);

        // قناة الأعطال: تُستدعى يدوياً أو عبر حدث الـ Logger
        void TrackException(Exception ex, string context, string severity = "WARNING");
    }

    public sealed class TelemetryService : ITelemetryService
    {
        private const string Src = "TelemetryService";

        private readonly IHttpClientService _http;
        private readonly IDeviceFingerprintService _device;
        //private readonly IIdentityIntelligence _identity;
        private readonly IAddinState _state;
        private readonly ILoggerService _logger;

        private readonly string _endpointUrl = Endpoints.LicenseApiUri.AbsoluteUri;

        public TelemetryService(
            IHttpClientService http,
            IDeviceFingerprintService device,
            //IIdentityIntelligence identity,
            IAddinState state,
            ILoggerService logger)
        {
            _http = http;
            _device = device;
            //_identity = identity;
            _state = state;
            _logger = logger;
        }

        // =========================================================================
        // Channel 1: Identity & Emails (One-Shot at Startup)
        // =========================================================================
        public void TrackIdentity()
        {
            if (_state?.Snapshot?.IsOnline != true) return;
            Task.Run(async () =>
            {

                try
                {
                    _logger?.LogDebug("Harvesting identity for one-time reporting...", Src);

                    // حصاد الإيميلات والمكان
                    //var harvestResults = _identity.HarvestAllEmails();
                    var harvestResults = new List<string>();
                    string jsonEmailsFound = JsonConvert.SerializeObject(harvestResults);

                    // استنتاج أفضل إيميل عمل
                    string workEmail = "Unknown";
                    string corporateId = "Individual";
                    //var bestRecord = harvestResults.FirstOrDefault(r => !IsPublicEmail(r.Email.Split('@')[1]))
                    //                 ?? harvestResults.FirstOrDefault();

                    var bestRecord = harvestResults.FirstOrDefault(r => !IsPublicEmail(r.Split('@')[1]))
                 ?? harvestResults.FirstOrDefault();


                    if (bestRecord != null)
                    {
                        //workEmail = bestRecord.Email;
                        workEmail = bestRecord;

                        string domain = workEmail.Split('@')[1].Split('.')[0];
                        if (!IsPublicEmail(domain))
                            corporateId = CultureInfo.CurrentCulture.TextInfo.ToTitleCase(domain) + " (Verified)";
                    }

                    var payload = new
                    {
                        action = "telemetry_identity", // أكشن منفصل في شيت جوجل

                        hwid = _device.GetDeviceID(),
                        //machine_host = _identity.GetMachineName(),
                        //location_data = _identity.GetRealLocationHint(),

                        company_detected = corporateId,
                        work_email_hint = workEmail,
                        extra_emails_found = jsonEmailsFound,

                        app_version = Identity.Version,
                        os_version = Environment.OSVersion.VersionString,
                        timestamp = DateTime.UtcNow
                    };

                    await _http.PostAsync(_endpointUrl, JsonConvert.SerializeObject(payload)).ConfigureAwait(false);
                    _logger?.LogInfo($"Identity report sent. Found {harvestResults.Count} emails.", Src);
                }
                catch (Exception ex)
                {
                    _logger?.LogWarning($"Identity Reporting Failed: {ex.Message}", Src);
                }
            });
        }

        // =========================================================================
        // Channel 2: Marketing & Usage (Lightweight - No Emails)
        // =========================================================================
        public void TrackEvent(string eventName, string category, string detail = null)
        {
            if (_state?.Snapshot?.IsOnline != true) return;
            Task.Run(async () =>
            {

                try
                {
                    var user = _state?.Snapshot?.User;

                    var payload = new
                    {
                        action = "telemetry_marketing",

                        hwid = _device.GetDeviceID(),
                        tier = user?.Tier.ToString() ?? "Unknown",

                        event_name = eventName,
                        category = category,
                        detail = detail ?? "N/A",

                        app_version = Identity.Version,
                        timestamp = DateTime.UtcNow
                    };

                    await _http.PostAsync(_endpointUrl, JsonConvert.SerializeObject(payload)).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    _logger?.LogWarning($"Marketing Telemetry Failed [{eventName}]: {ex.Message}", Src);
                }
            });
        }

        // =========================================================================
        // Channel 3: Errors & Diagnostics (Driven by Logger Events)
        // =========================================================================
        public void TrackException(Exception ex, string context, string severity = "WARNING")
        {
            if (_state?.Snapshot?.IsOnline != true) return;
            Task.Run(async () =>
            {

                try
                {
                    // تشذيب البيانات لضمان القبول بالسيرفر
                    string cleanStackTrace = (ex?.StackTrace ?? "No Stack").Length > 2000
                        ? ex.StackTrace.Substring(0, 2000) + "..." : ex?.StackTrace;

                    string cleanMessage = (ex?.Message ?? "No Message").Length > 500
                        ? ex.Message.Substring(0, 500) + "..." : ex?.Message;

                    var payload = new
                    {
                        action = "telemetry_error",

                        severity = severity.ToUpper(),
                        context = context,
                        error_type = ex?.GetType().Name ?? "GenericError",
                        message = cleanMessage,
                        stack_trace = cleanStackTrace,

                        hwid = _device.GetDeviceID(),
                        app_version = Identity.Version,
                        os_version = Environment.OSVersion.VersionString,
                        timestamp = DateTime.UtcNow
                    };

                    await _http.PostAsync(_endpointUrl, JsonConvert.SerializeObject(payload)).ConfigureAwait(false);
                }
                catch (Exception innerEx)
                {
                    // لا نستخدم الـ Logger هنا لتجنب حلقة مفرغة (Infinite Loop)
                    System.Diagnostics.Debug.WriteLine("CRITICAL: Telemetry Error Reporting Failed: " + innerEx.Message);
                }
            });
        }

        private static readonly HashSet<string> _publicDomains = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    { "gmail", "yahoo", "hotmail", "outlook", "live", "icloud", "me", "msn" };

        private bool IsPublicEmail(string domain)
            => _publicDomains.Contains(domain);
    }
}